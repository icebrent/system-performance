using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;

class Program {
    [STAThread] static int Main(string[] args){
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture=System.Globalization.CultureInfo.GetCultureInfo("en-US");
        if(args is ["--cpu",var key] && Guid.TryParse(key,out Guid id)){
            try{CpuHelper.Run(id);return 0;}catch(IOException){return 0;}catch{return 1;}
        }
        if(args is ["--check-codex"]){
            using var provider=new CodexProvider();
            provider.Refresh().GetAwaiter().GetResult();
            Directory.CreateDirectory("checks");
            File.WriteAllText("checks/codex.txt",$"Limits {provider.Limits.Error??"OK"} · Usage {provider.Activity.Error??"OK"}");
            return provider.Limits.Error==null&&provider.Activity.Error==null?0:1;
        }
        bool check=args.Contains("--test");
        using var mutex=new Mutex(true,"Local\\SystemPerformance.Monitor.v1",out bool first);
        if(!first && !check){MessageBox.Show("System Performance is already running. Open it from the system tray.");return 0;}
        var app=new Application();
        if(check)Directory.CreateDirectory("checks");
        var window=new MainWindow(check,args.Contains("--test-helper"),args.Contains("--soak"));
        return app.Run(window);
    }
}
record Options(bool Light=false,bool Pin=false,bool Sensors=false,bool Compact=false,double X=-1e5,double Y=-1e5,bool Translucent=false,bool SystemTheme=false,
    bool BarMode=false,double BarX=-1e5,double BarY=-1e5,string[]? Pinned=null,double DashboardScale=0,double BarScale=0,string[]? CategoryOrder=null);
partial class MainWindow:Window {
    static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SystemPerformance");
    readonly bool test;
    readonly Sampling data=new();
    Metrics metrics=>data.metrics;
    Hardware device=>data.device;
    CpuHelper helper=>data.helper;
    List<Sample> history=>data.history;
    Memory? mem=>data.mem;
    HardwareReading? hw=>data.hw;
    List<Proc> tasks=>data.tasks;
    double peakRam=>data.peakRam;
    double peakCommit=>data.peakCommit;
    int tick=>data.tick;
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    readonly Forms.NotifyIcon? tray;
    Options opt;
    bool closed,byCommit;
    static T Load<T>(string name,T fallback){
        try{return JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(Home,name)))??fallback;}
        catch{return fallback;}
    }
    sealed class CheckFailure(string description,int line):Exception(description){
        public int Line {get;}=line;
    }
    // Messages, file names, inner exceptions and stacks may contain private data.
    static string FailureSummary(Exception error)=>error switch{
        CheckFailure check=>$"Assertion failed at Tests.cs line {check.Line}",
        UnauthorizedAccessException or System.Security.SecurityException=>"Access denied",
        IOException=>"I/O error",
        JsonException=>"Invalid JSON",
        OperationCanceledException=>"Operation canceled",
        TimeoutException=>"Timeout",
        _=>"Unexpected error"
    };
    void Save(string name,object obj){
        if(test)return;
        try{
            Directory.CreateDirectory(Home);
            var file=Path.Combine(Home,name);
            File.WriteAllText(file+".tmp",JsonSerializer.Serialize(obj));
            File.Move(file+".tmp",file,true);
        }catch(Exception ex){Trace.TraceWarning("Settings save failed: "+FailureSummary(ex));}
    }
    static bool SystemLight(bool fallback){
        try{
            return Microsoft.Win32.Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme",null) is int value ? value!=0 : fallback;
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException){
            return fallback;
        }
    }
    void ApplySystemTheme(bool light){
        if(!opt.SystemTheme||opt.Light==light)return;
        opt=opt with{Light=light};
        Build();
    }
    public MainWindow(bool testing,bool testHelper,bool soak){
        test=testing;
        opt=test?new():Load("settings.json",new Options(SystemTheme:true));
        opt=Migrate(opt);
        Title="System Performance";
        Icon=System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/assets/monitor.ico"));
        FontFamily=new("Segoe UI, Microsoft YaHei UI, Yu Gothic UI");
        WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true;Background=System.Windows.Media.Brushes.Transparent;
        UseLayoutRounding=true;
        if(!test){
            tray=new Forms.NotifyIcon{Text=Title,Icon=new System.Drawing.Icon(Application.GetResourceStream(new Uri("assets/monitor.ico",UriKind.Relative)).Stream,32,32),Visible=true};
            tray.MouseClick+=(_,e)=>{
                if(e.Button==Forms.MouseButtons.Left)Restore();
                if(e.Button==Forms.MouseButtons.Right)CreateTrayMenu().IsOpen=true;
            };
        }else{ShowInTaskbar=false;ShowActivated=false;Opacity=0;}
        if(opt.SystemTheme)opt=opt with{Light=SystemLight(opt.Light)};
        if(!test)SourceInitialized+=(_,_)=>{
            const int WM_SETTINGCHANGE=0x001A;
            var source=(System.Windows.Interop.HwndSource)PresentationSource.FromVisual(this);
            source.AddHook((IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled)=>{
                if(msg==WM_SETTINGCHANGE&&opt.SystemTheme)
                    Dispatcher.InvokeAsync(()=>ApplySystemTheme(SystemLight(opt.Light)));
                if(msg==0x007E || msg==WM_SETTINGCHANGE && wParam==47)
                    Dispatcher.InvokeAsync(()=>{RenderResident();ClampPosition();});
                return IntPtr.Zero;
            });
        };
        Build();
        RestorePosition();
        Loaded+=(_,_)=>{RestorePosition();Build();ClampPosition();};
        DpiChanged+=(_,_)=>Dispatcher.InvokeAsync(()=>{Build();ClampPosition();});
        LocationChanged+=(_,_)=>PlacePanel();
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)ClosePanel();};
        StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized)Hide();};
        PreviewKeyDown+=Escape;
        timer.Tick+=async(_,_)=>await SampleNow();
        Loaded+=async(_,_)=>{
            if(test){
                try{if(soak)await Soak();else await Test(testHelper);Application.Current.Shutdown(0);}
                catch(Exception ex){
                    var stage=soak?"Soak":"Self-test";
                    File.WriteAllText("checks/failure.txt",stage+": "+FailureSummary(ex));
                    Application.Current.Shutdown(1);
                }
            }else{timer.Start();await SampleNow();}
        };
        Closed+=(_,_)=>{
            closed=true;timer.Stop();quotaTimer.Stop();codex.Dispose();
            Remember();
            tray?.Dispose();data.Dispose();
        };
    }
    async Task SampleNow(){
        await data.Refresh();
        if(closed)return;
        if(mem is {} m && tray!=null)tray.Text=$"RAM {m.RamPct:0}%  ·  Committed {m.CommitPct:0}%  ·  GPU {Temp(hw?.Core)}";
        if(IsVisible)UpdateView();
    }
}
