using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Linq;
using System.ComponentModel;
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
        bool check=args.Contains("--test");
        using var mutex=new Mutex(true,"Local\\SystemPerformance.Monitor.v1",out bool first);
        if(!first && !check){MessageBox.Show("System Performance is already running. Open it from the system tray.");return 0;}
        var app=new Application();
        if(check)Directory.CreateDirectory("checks");
        var window=new MainWindow(check,args.Contains("--test-helper"));
        return app.Run(window);
    }
}
record Options(bool Light=false,bool Pin=false,bool Sensors=false,bool Compact=false,double X=-1e5,double Y=-1e5,bool Translucent=false,bool SystemTheme=false);
partial class MainWindow:Window {
    static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SystemPerformance");
    readonly bool test;
    readonly Metrics metrics=new();
    readonly Hardware device=new();
    readonly CpuHelper helper=new();
    readonly List<Sample> history=[];
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    readonly Forms.NotifyIcon? tray;
    Options opt;
    bool busy,closed,byCommit;
    int tick;
    Memory? mem;
    HardwareReading? hw;
    List<Proc> tasks=[];
    double peakRam,peakCommit;
    static T Load<T>(string name,T fallback){
        try{return JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(Home,name)))??fallback;}
        catch{return fallback;}
    }
    void Save(string name,object obj){
        if(test)return;
        try{
            Directory.CreateDirectory(Home);
            var file=Path.Combine(Home,name);
            File.WriteAllText(file+".tmp",JsonSerializer.Serialize(obj));
            File.Move(file+".tmp",file,true);
        }catch(Exception ex){Trace.TraceWarning(ex.Message);}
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
        bool reopen=settingsOpen;
        opt=opt with{Light=light};
        Build();
        if(reopen)ToggleSettings();
    }
    public MainWindow(bool testing,bool testHelper){
        test=testing;
        opt=test?new():Load("settings.json",new Options(SystemTheme:true));
        Title="System Performance";
        Icon=System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/assets/monitor.ico"));
        FontFamily=new("Segoe UI, Microsoft YaHei UI, Yu Gothic UI");
        WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true;Background=System.Windows.Media.Brushes.Transparent;
        UseLayoutRounding=true;
        if(!test){
            tray=new Forms.NotifyIcon{Text=Title,Icon=new System.Drawing.Icon(Application.GetResourceStream(new Uri("assets/monitor.ico",UriKind.Relative)).Stream,32,32),Visible=true};
            tray.MouseClick+=(_,e)=>{if(e.Button==Forms.MouseButtons.Left)Restore();};
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("Show",null,(_,_)=>Restore());
            var mode=menu.Items.Add("Mini mode",null,(_,_)=>{ToggleCompact();Restore();});
            menu.Items.Add("Quit",null,(_,_)=>Close());
            menu.Opening+=(_,_)=>mode.Text=opt.Compact?"Expand window":"Switch to mini mode";
            tray.ContextMenuStrip=menu;
        }else{ShowInTaskbar=false;ShowActivated=false;Opacity=0;}
        if(opt.SystemTheme)opt=opt with{Light=SystemLight(opt.Light)};
        if(!test)SourceInitialized+=(_,_)=>{
            const int WM_SETTINGCHANGE=0x001A;
            var source=(System.Windows.Interop.HwndSource)PresentationSource.FromVisual(this);
            source.AddHook((IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled)=>{
                if(msg==WM_SETTINGCHANGE&&opt.SystemTheme)
                    Dispatcher.InvokeAsync(()=>ApplySystemTheme(SystemLight(opt.Light)));
                return IntPtr.Zero;
            });
        };
        Build();
        Left=opt.X;Top=opt.Y;
        if(opt.X==-1e5){Left=SystemParameters.WorkArea.Right-Width-24;Top=SystemParameters.WorkArea.Top+44;}
        ClampPosition();
        Deactivated+=(_,_)=>{if(settingsOpen)ToggleSettings();};
        StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized)Hide();};
        PreviewKeyDown+=(_,e)=>{if(e.Key!=System.Windows.Input.Key.Escape)return;
            if(settingsOpen){ToggleSettings();e.Handled=true;}
            else if(opt.Compact)ToggleCompact();};
        timer.Tick+=async(_,_)=>await SampleNow();
        Loaded+=async(_,_)=>{
            if(test){
                try{await Test(testHelper);Application.Current.Shutdown(0);}
                catch(Exception ex){File.WriteAllText("checks/failure.txt",ex.ToString());Application.Current.Shutdown(1);}
            }else{timer.Start();await SampleNow();}
        };
        Closed+=(_,_)=>{
            closed=true;timer.Stop();
            Save("settings.json",opt with{X=Left,Y=Top});
            tray?.Dispose();helper.Dispose();
            if(!busy)device.Dispose();
        };
    }
    void ClampPosition(){
        var area=SystemParameters.WorkArea;
        var dpi=System.Windows.Media.VisualTreeHelper.GetDpi(this);
        foreach(var screen in Forms.Screen.AllScreens){
            var b=screen.WorkingArea;
            var candidate=new Rect(b.X/dpi.DpiScaleX,b.Y/dpi.DpiScaleY,b.Width/dpi.DpiScaleX,b.Height/dpi.DpiScaleY);
            if(candidate.Contains(Left+Width/2,Top+20)){area=candidate;break;}
        }
        Height=Math.Min(Height,area.Height);
        Left=Math.Clamp(Left,area.Left,Math.Max(area.Left,area.Right-Width));
        Top=Math.Clamp(Top,area.Top,Math.Max(area.Top,area.Bottom-Height));
    }
    void Restore(){Show();WindowState=WindowState.Normal;Activate();}
    void ToggleCompact(){opt=opt with{Compact=!opt.Compact};Build();ClampPosition();}
    async Task SampleNow(){
        if(busy||closed)return;
        busy=true;
        try {
            var instant=DateTime.UtcNow;
            bool refresh=history.Count==0 || (instant-history[^1].At).TotalSeconds>3;
            var reading=await Task.Run(()=>{
                Memory? m=null;
                try{m=metrics.Read();}catch(Win32Exception){}
                var h=tick%2==0||refresh?device.Read():hw;
                List<Proc> apps=tasks;
                if(tick%3==0||refresh){
                    metrics.ReadPages();
                    try{apps=Metrics.Processes();}catch{apps=[];}
                }
                return (m,h,apps);
            });
            if(closed){device.Dispose();return;}
            (mem,hw,tasks)=reading;
            tick++;
            if(mem is {} m){
                peakRam=Math.Max(peakRam,m.RamPct);peakCommit=Math.Max(peakCommit,m.CommitPct);
                if(tray!=null)tray.Text=$"RAM {m.RamPct:0}%  ·  Committed {m.CommitPct:0}%  ·  GPU {Temp(hw?.Core)}";
            }
            var now=DateTime.UtcNow;
            history.RemoveAll(s=>(now-s.At).TotalSeconds>300 || now<s.At);
            history.Add(new(now,mem?.RamPct,hw?.Package??helper.Value,hw?.Core,mem?.Cpu));
            if(history.Count>320)history.RemoveAt(0);
            UpdateView();
        }finally{busy=false;}
    }
}
