using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Windows.Input;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Linq;
using System.Text.Json;

partial class MainWindow {
    // Optional live smoke test. Never render or persist account data or process names.
    async Task Soak(){
        SetPins(["cpu.temp","gpu.temp","ram","vram","codex.5h","codex.weekly"]);
        timer.Start();
        using var p=Process.GetCurrentProcess();
        var clock=Stopwatch.StartNew();
        var pending=codex.Refresh();
        File.WriteAllText("checks/soak.txt","seconds samples cpu_ms private_bytes working_set handles limits usage\n");
        for(int i=1;i<=14;i++){
            await Task.Delay(5000);
            p.Refresh();
            File.AppendAllText("checks/soak.txt",$"{clock.Elapsed.TotalSeconds:F1} {tick} {p.TotalProcessorTime.TotalMilliseconds:F0} {p.PrivateMemorySize64} {p.WorkingSet64} {p.HandleCount} {codex.Limits.Updated!=null} {codex.Activity.Updated!=null}\n");
            if(i==12)pending=codex.Refresh();
        }
        await pending;
        timer.Stop();
        if(tick<60||history.Count>320||codex.Activity.Error!=null||codex.Limits.Error!=null)throw new Exception("Live smoke failed");
    }
    async Task Test(bool testHelper){
        File.WriteAllText("checks/layout.txt","");
        File.WriteAllText("checks/result.txt","Running");
        void Assert(bool valid,string msg,[System.Runtime.CompilerServices.CallerLineNumber] int line=0){
            if(!valid)throw new CheckFailure(msg,line);
        }
        const string synthetic="private-example/fixture.json?token=synthetic";
        Assert(FailureSummary(new IOException(synthetic,new Exception(synthetic)))=="I/O error","private file name");
        Assert(FailureSummary(new Exception(synthetic))=="Unexpected error","private message");
        Assert(FailureSummary(new CheckFailure(synthetic,42))=="Assertion failed at Tests.cs line 42","private assertion");
        void AssertTrayTheme(ContextMenu menu,bool light){
            var palette=Design.Data.GetProperty("trayMenu").GetProperty(light?"light":"dark");
            Color Expected(string key)=>(Color)ColorConverter.ConvertFromString(palette.GetProperty(key).GetString()!);
            Assert(Design.Light==light && ((SolidColorBrush)menu.Background).Color==Expected("bg")
                && ((SolidColorBrush)menu.Foreground).Color==Expected("text"),"tray follows window theme");
        }
        foreach(bool light in new[]{true,false}){
            Click(light?"Switch to light theme":"Switch to dark theme");
            ApplySystemTheme(!light);
            var menu=CreateTrayMenu();
            AssertTrayTheme(menu,light);
            menu.IsOpen=true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            menu.UpdateLayout();
            Assert(menu.Items.Count==4 && menu.Items[2] is Separator,"tray groups");
            var mode=(MenuItem)menu.Items[1];
            Assert((string)mode.Header=="Switch to Status Bar" && mode.ActualHeight==28,"tray mode");
            SaveFrame(menu,light?"tray-light":"tray-dark",menu.ActualWidth,menu.ActualHeight,1);
            menu.IsOpen=false;
        }
        void TrayClick(int index){
            var item=(MenuItem)CreateTrayMenu().Items[index];
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }
        TrayClick(0);Assert(!IsVisible,"tray hide");
        TrayClick(0);Assert(IsVisible,"tray show");
        TrayClick(1);Assert(opt.BarMode && (string)((MenuItem)CreateTrayMenu().Items[1]).Header=="Switch to Dashboard","tray compact");
        TrayClick(1);Assert(!opt.BarMode,"tray expand");
        var area=new Rect(-1536,-100,1536,864);
        var edge=new Rect(-280,400,268,200);
        var desired=new Size(378,676);
        var placed=PanelBounds(area,edge,desired,false);
        Assert(placed.Right<edge.Left&&area.Contains(placed),"left detail on negative screen");
        edge.X=area.Left;
        Assert(PanelBounds(area,edge,desired,false).Left>edge.Right,"right fallback");
        edge.Y=area.Bottom-200;
        placed=PanelBounds(area,edge,desired,true);
        Assert(placed.Bottom<edge.Top&&area.Contains(placed),"bar at bottom");
        edge.Y=area.Top;
        Assert(PanelBounds(area,edge,desired,true).Top>edge.Bottom,"bar at top");
        int drags=0;
        var left=MouseButtonState.Released;
        void Press(int clicks)=>HandleTitlePress(clicks,()=>left,()=>drags++);
        Press(1);Assert(drags==0,"ignore stale title press");
        left=MouseButtonState.Pressed;
        Press(1);Assert(drags==1,"start title drag");
        HandleTitlePress(1,()=>left,()=>{
            left=MouseButtonState.Released;
            throw new InvalidOperationException("released during DragMove");
        });
        left=MouseButtonState.Pressed;
        Press(2);Assert(opt.BarMode&&drags==1,"double-click to compact");
        Press(2);Assert(!opt.BarMode&&drags==1,"double-click to expand");
        Assert(Memory.Level(85,true)==1&&Memory.Level(95,true)==2&&Memory.Level(98,true)==3&&Memory.Level(95,false)==3,"threshold");
        var mock=new[]{new Proc("alpha",1,2,5),new Proc("Alpha",2,3,6),new Proc("beta",3,7,8)};
        Assert(Metrics.Rank(mock,true)[0].Bytes==11&&Metrics.Rank(mock,false)[0].Name=="beta","rank");
        var icons=BitmapDecoder.Create(Application.GetResourceStream(new Uri("assets/monitor.ico",UriKind.Relative)).Stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
        Assert(icons.Frames.Count==9,"icons");
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            for(int row=0;row<2;row++){
                dc.DrawRectangle(row==0?Brushes.White:Brushes.Black,null,new(0,row*60,220,60));
                int x=6;
                foreach(int n in new[]{16,20,24,32,48}){
                    dc.DrawImage(icons.Frames.Single(f=>f.PixelWidth==n),new(x,row*60+(60-n)/2,n,n));x+=n+14;
                }
            }
        }
        SaveFrame(visual,"icons",220,120,1);
        void Click(string name){
            Button? Find(DependencyObject node){
                if(node is Button b && System.Windows.Automation.AutomationProperties.GetName(b)==name)return b;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++){
                    var match=Find(VisualTreeHelper.GetChild(node,i));
                    if(match!=null)return match;
                }
                return null;
            }
            UpdateLayout();
            side?.UpdateLayout();
            var target=Find(this)??(side==null?null:Find(side))??throw new Exception("Missing button "+name);
            target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        Inspect(Catalog.All["ram"]);
        Click("Private bytes");Assert(byCommit,"private commit switch");
        Click("Private working set");Assert(!byCommit,"RAM switch");
        Inspect(Catalog.All["cpu.temp"]);Assert(panelName=="CPU","cpu detail");
        Click("Switch to Status Bar");Assert(opt.BarMode,"compact");
        Click("Switch to Dashboard");Click("RAM");Assert(panelName=="Memory"&&!opt.BarMode,"memory detail");
        for(int i=0;i<5;i++){await SampleNow();await Task.Delay(1000);}
        var process=Process.GetCurrentProcess();
        var self=tasks.Single(p=>p.Id==Environment.ProcessId);
        File.WriteAllText("checks/live.txt",$"{mem}\n{hw}\nHelper {helper.Value} {helper.Status}\n{self}\nPrivate bytes {process.PrivateMemorySize64}\n{metrics.PageFile}\n"+device.Dump());
        Assert(mem is {Ram:>0,Free:>0,Cpu:>=0 and <=100} && mem.Commit<mem.Limit,"memory");
        Assert(self.Commit>0&&Math.Abs(self.Commit-process.PrivateMemorySize64)<67108864,"private");
        async Task Shot(string name,double scale=1){
            Build();await Dispatcher.InvokeAsync(()=>{UpdateLayout();side?.UpdateLayout();},DispatcherPriority.ApplicationIdle);
            var root=(FrameworkElement)(side??this).Content;
            var scroll=panelScroll??(ScrollViewer)((DockPanel)((Border)root).Child).Children[1];
            File.AppendAllText("checks/layout.txt",$"{name}: overflow {scroll.ScrollableHeight}  width {root.ActualWidth} height {root.ActualHeight}\n");
            SaveFrame(root,name,root.ActualWidth,root.ActualHeight,scale);
            if(SystemParameters.WorkArea.Height>=676)Assert(scroll.ScrollableHeight==0,"overflow "+name);
        }
        void SettingsShot(string name){
            Click("Preferences");UpdateLayout();
            Assert(settingsOpen,"settings open");
            var view=(FrameworkElement)side!.Content;
            Assert(((ScrollViewer)((DockPanel)((Border)view).Child).Children[1]).ScrollableHeight==0,"settings clipping");
            SaveFrame(view,name,view.ActualWidth,view.ActualHeight,1);
            Click("Always on top");Assert(opt.Pin,"pin on");Click("Always on top");
            Click("90% opacity");Assert(opt.Translucent,"opacity");Click("90% opacity");
            Click("Close preferences");Assert(!settingsOpen,"settings close");
        }
        Assert(Catalog.All.Values.Where(m=>m.Source!=Source.Codex).All(x=>x.Read(data,codex).At!=null),"sample timestamps");
        Assert(Catalog.All["gpu.power"].Read(new Sampling(),codex).Text=="—","missing metric");
        data.tasks=mock.ToList();
        await Shot("memory");
        SettingsShot("settings-dark");
        Click("Switch to light theme");Assert(opt.Light,"light theme");
        SettingsShot("settings-light");
        Click("Switch to Status Bar");SettingsShot("settings-compact");
        Click("Switch to Dashboard");Click("Switch to dark theme");Assert(!opt.Light,"dark theme");
        Click("Preferences");Click("System theme");
        Assert(opt.SystemTheme&&opt.Light==SystemLight(false)&&settingsOpen,"follow system");
        ApplySystemTheme(true);Assert(Design.Light&&settingsOpen,"system light");
        AssertTrayTheme(CreateTrayMenu(),true);
        ApplySystemTheme(false);Assert(!Design.Light&&settingsOpen,"system dark");
        AssertTrayTheme(CreateTrayMenu(),false);
        Click("System theme");ApplySystemTheme(true);
        Assert(!opt.SystemTheme&&!opt.Light,"lock current theme");
        Click("System theme");Click("Close preferences");
        bool previous=opt.Light;
        Click(previous?"Switch to dark theme":"Switch to light theme");
        Assert(!opt.SystemTheme&&opt.Light!=previous,"manual override");
        if(opt.Light)Click("Switch to dark theme");
        Inspect(Catalog.All["cpu.temp"]);await Shot("cpu-detail");
        if(testHelper){
            if(hw?.Package==null)Click("Allow administrator access for this session");
            for(int i=0;i<15&&helper.Value==null;i++)await Task.Delay(500);
            for(int i=0;i<4;i++){await SampleNow();await Task.Delay(1000);}
            await Shot("sensors-elevated");
            Assert(CurrentPackage!=null && CurrentPackage==history[^1].CpuTemp,"temperature snapshot");
            File.AppendAllText("checks/live.txt",$"\nhelper after {helper.Value} {helper.Status}");
            Assert((hw?.Package??helper.Value)!=null,"CPU pipe");
        }
        data.tasks=mock.ToList();
        ClosePanel();
        var legacy=Migrate(new Options(Sensors:true));
        Assert(legacy.Pinned!.Length==5,"legacy");
        var interleaved=Migrate(new Options(Pinned:["cpu.temp","ram","gpu.temp","codex.weekly","gpu.power","commit"]));
        Assert(interleaved.Pinned!.SequenceEqual(new[]{"cpu.temp","ram","commit","gpu.temp","gpu.power","codex.weekly"}),"stable migration");
        opt=legacy;
        SetPins(legacy.Pinned);
        await Shot("compact-sensors");
        var dock=(DockPanel)((Border)Content).Child;
        dock.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=Mouse.MouseEnterEvent});
        UpdateLayout();SaveFrame((Visual)Content,"hover",Width,Height,1);
        var bounds=new Rect(Left,Top,Width,Height);
        Click("GPU temperature");
        Assert(bounds==new Rect(Left,Top,Width,Height),"stable resident");
        Click("Watch VRAM");Assert(watching.Count==1&&!Pins.Contains("vram"),"watch");
        await Shot("gpu-detail");
        ToggleCompact();Assert(selected=="gpu.temp"&&watching.Count==1,"keep detail");
        Click("GPU temperature");Assert(side==null,"toggle detail");
        await Shot("watch-bar");
        ToggleCompact();await Shot("watch");
        Click("Pin VRAM");Assert(watching.Count==0&&Pins.Last()=="vram","promote");
        SetPins(legacy.Pinned);
        var origin=Left;
        ToggleCompact();await Shot("status");
        ToggleCompact();Assert(Left==origin,"position");
        SetPins([..legacy.Pinned,"cpu.load"]);
        Assert(Pins[1]=="cpu.load","new pin appended inside category");
        Click("Edit Metrics");await Shot("editor");
        void Drag(double delta,string id="cpu.temp"){
            var handle=handles[id];
            simulatedPointer=new Point(10,10);
            handle.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=UIElement.PreviewMouseLeftButtonDownEvent});
            simulatedPointer=new Point(10,10+delta);
            // ButtonBase consumes captured moves while the physical left button is down.
            handle.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){
                RoutedEvent=UIElement.MouseMoveEvent,Handled=true
            });
            Assert(cancelDrag!=null,"handle capture");
        }
        void Release(string id="cpu.temp"){
            handles[id].RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=UIElement.PreviewMouseLeftButtonUpEvent});
            simulatedPointer=null;
        }
        Drag(1);Release();Assert(Pins[0]=="cpu.temp","drag threshold");
        Drag(80);
        var content=side!.Content;
        UpdateView();await Task.Delay(160);
        Assert(content==side.Content&&cancelDrag!=null,"drag survives update");
        var moving=handles["cpu.temp"];
        var outer=(Canvas)((StackPanel)panelScroll!.Content).Children[1];
        var canvas=(Canvas)((StackPanel)((Border)outer.Children[0]).Child).Children[1];
        Assert(moving.IsMouseCaptured&&((TranslateTransform)((Border)canvas.Children[0]).RenderTransform).Y==32,
            "captured drag must preview even when ButtonBase handled the move");
        SaveFrame((Visual)content,"drag",side.Width,side.Height,1);
        cancelDrag!();Assert(Pins[0]=="cpu.temp","cancel drag");
        Drag(800);Release();
        Assert(Pins[1]=="cpu.temp"&&Pins[2]=="gpu.temp","item clamped to CPU");
        side.UpdateLayout();
        Drag(130,"CPU");await Task.Delay(160);
        SaveFrame((Visual)side.Content,"drag-group",side.Width,side.Height,1);
        Release("CPU");
        Assert(Pins.Take(4).All(id=>Catalog.Category(id)=="GPU")&&Pins[^2]=="cpu.load"&&Pins[^1]=="cpu.temp","move group intact");
        Click("Pin RAM");Assert(Pins.Last()=="ram","pin");
        Click("Watch VRAM");Click("Pin VRAM");
        Assert(Pins[4]=="vram"&&!watching.Contains("vram"),"promote into GPU");
        var savedOrder=opt.CategoryOrder!.ToArray();
        SetPins(Pins.Where(id=>Catalog.Category(id)!="GPU").ToArray());
        SetPins([..Pins,"gpu.power"]);
        Assert(Pins[0]=="gpu.power"&&opt.CategoryOrder!.SequenceEqual(savedOrder),"restore hidden GPU");
        RenderPanel();
        Click("Unpin RAM");ClosePanel();
        opt=opt with{Light=true,Sensors=false,Pinned=["ram","commit"]};await Shot("compact-memory");
        Inspect(Catalog.All["ram"]);byCommit=true;await Shot("light",1.25);
        // Extended history fixture is kept separate from the live captures.
        history.Clear();
        for(int i=0;i<=300;i++)history.Add(new(DateTime.UtcNow.AddSeconds(i-300),58+8*Math.Sin(i*.07),42,52,10));
        await Shot("fixture",1.5);
        data.hw=null;history.Clear();Inspect(Catalog.All["gpu.temp"]);await Shot("empty");
        var limits=codex.Limits;
        var plan=Catalog.All["codex.plan"];
        Assert(plan.Read(data,codex).Text=="—","plan before loading");
        var reset=DateTimeOffset.UtcNow.AddDays(3.5).ToUnixTimeSeconds();
        limits.Accept(JsonSerializer.SerializeToElement(new{rateLimits=new{planType="plus",credits=new{balance="0"},
            primary=new{usedPercent=17,windowDurationMins=300,resetsAt=reset},
            secondary=new{usedPercent=72,windowDurationMins=10080,resetsAt=reset}}}));
        Assert(codex.Find("codex.weekly")!.Marker(DateTimeOffset.UtcNow) is >49 and <51,"weekly time");
        Assert(codex.Find("codex.5h")!.Remaining==83,"5h");
        ClosePanel();SetPins(["codex.5h","codex.weekly"]);await Shot("quota");
        Assert(plan.Read(data,codex).Text=="Plus"&&codex.Find(plan.Id)==null,"plan independent of weekly");
        Click("Codex Weekly");await Shot("limits");
        Click("Watch Codex Plan");
        Assert(watching.Contains(plan.Id),"plan watch");
        ClosePanel();Click("Pin Codex Plan");
        Assert(Pins.Last()==plan.Id&&!watching.Contains(plan.Id),"plan pin");
        SetPins([plan.Id,"codex.5h","codex.weekly"]);
        await Shot("plan-dashboard");
        ToggleCompact();await Shot("plan-bar");
        var planStrip=(StackPanel)((ScrollViewer)((DockPanel)((Border)Content).Child).Children[1]).Content;
        var planBody=(StackPanel)((Button)planStrip.Children[0]).Content;
        Assert(planBody.Children.Count==1&&planBody.Children[0] is Border {Child:TextBlock {Text:"Plus"}},"status plan badge only");
        ToggleCompact();
        Click("Codex Plan");Assert(panelName=="Codex","plan details");
        var today=DateOnly.FromDateTime(DateTime.Today);
        var daily=Enumerable.Range(0,230).Where(i=>i%9!=1).Select(i=>new{
            startDate=today.AddDays(-i).ToString("yyyy-MM-dd"),tokens=i%7==0?0:i*i*1234}).ToArray();
        var summary=new{lifetimeTokens=1234567890,peakDailyTokens=92345678,currentStreakDays=3,longestStreakDays=21,longestRunningTurnSec=1234};
        codex.Activity.Accept(JsonSerializer.SerializeToElement(new{summary,dailyUsageBuckets=daily}));
        var usage=codex.Activity.Value!;
        Assert(usage.Lifetime==1234567890&&usage.Daily[today]==0&&!usage.Daily.ContainsKey(today.AddDays(-1)),"official daily gaps");
        Assert(usage.Month(today).Partial==(today.Day>1),"partial month");
        Assert(CompactTokens(660241234)=="660.24M"&&CompactTokens(6470000000)=="6.47B","token display");
        await Shot("usage");
        opt=opt with{Light=false};
        limits.Accept(JsonSerializer.SerializeToElement(new{rateLimits=new{planType="prolite",credits=new{balance="0"},
            secondary=new{usedPercent=14,windowDurationMins=10080,resetsAt=reset}}}));
        Assert(plan.Read(data,codex).Text=="Prolite","plan refresh");
        await Shot("weekly");
        SetPins(["ram"]);RenderPanel();
        Click("Watch Codex Weekly");Assert(watching.Contains("codex.weekly"),"quota watch");
        await Shot("weekly-watch");
        Click("Stop watching Codex Weekly");
        SetPins(["codex.5h","codex.weekly"]);
        limits.Accept(JsonSerializer.SerializeToElement(new{rateLimits=new{planType="plus",credits=new{balance="0"},
            primary=new{usedPercent=17,windowDurationMins=300,resetsAt=reset},
            secondary=new{usedPercent=72,windowDurationMins=10080,resetsAt=reset}}}));
        RenderPanel();
        Click("Previous six months");Assert(monthsBack==6,"earlier");
        Click("Next six months");Assert(monthsBack==0,"later");
        codex.Activity.Accept(JsonSerializer.SerializeToElement(new{summary,dailyUsageBuckets=new[]{daily[0],daily[0]}}));
        Assert(codex.Activity.Stale&&!limits.Stale,"independent invalid usage");
        limits.Accept(JsonSerializer.SerializeToElement(new{}));
        Assert(limits.Stale&&codex.Find("codex.5h")!.Remaining==83,"last known");
        Assert(plan.Read(data,codex).Text=="~ Plus","last known plan");
        await Shot("stale");
        Click("Show account details");side!.UpdateLayout();
        Assert(panelScroll!.ScrollableHeight>0,"expanded diagnostics");
        Click("Show account details");
        Assert(limits.Value!.Credits.Count==0&&limits.Value.Plan=="Plus","hide zero balance");
        var bucket=new{primary=new{usedPercent=110,windowDurationMins=300,resetsAt=(long?)null}};
        limits.Accept(JsonSerializer.SerializeToElement(new{rateLimits=new{},rateLimitsByLimitId=new{codex=bucket,other=bucket},
            rateLimitResetCredits=new{availableCount=1},ordinaryUsageAllowed=false}));
        Assert(!limits.Stale&&limits.Value!.Credits.Count==1&&limits.Value.Warnings.Count==1&&codex.Find("codex.5h")!.Remaining==0,"credits and buckets");
        Assert(codex.Find("codex.weekly")==null,"no invented window");
        var bad=JsonSerializer.SerializeToElement(new{summary,dailyUsageBuckets=new[]{new{startDate="2025-02-29",tokens=0}}});
        codex.Activity.Accept(bad);
        Assert(codex.Activity.Stale&&codex.Activity.Value==usage,"invalid date preserves snapshot");
        ClosePanel();
        SetPins([]);await Shot("none");
        Watch("ram");Watch("ram");Watch("vram");
        Assert(watching.Count==2,"deduplicate");
        Click("Clear Watching");Assert(watching.Count==0&&Pins.Length==0,"clear watching");
        var saved=JsonSerializer.Deserialize<Options>(JsonSerializer.Serialize(opt))!;
        Assert(Migrate(saved).Pinned!.Length==0,"persist empty layout");
        opt=opt with{CategoryOrder=Catalog.Categories};
        SetPins(["cpu.temp","gpu.temp","ram","codex.5h","codex.weekly"]);
        data.hw=new("CPU","GPU",45,67,77,89,42,1800,8192);
        for(int i=0;i<=300;i++)history.Add(new(DateTime.UtcNow.AddSeconds(i-300),63,45+12*Math.Sin(i*.07),67+16*Math.Cos(i*.1),35,90+30*Math.Sin(i*.1),77,42+20*Math.Sin(i*.08),Vram:100d*1800/8192));
        opt=opt with{Light=false};
        limits.Accept(JsonSerializer.SerializeToElement(new{rateLimits=new{
            primary=new{usedPercent=17,windowDurationMins=300,resetsAt=reset},
            secondary=new{usedPercent=72,windowDurationMins=10080,resetsAt=reset}}}));
        Assert(plan.Read(data,codex).Text=="—","missing plan clears previous");
        await Shot("dashboard");
        Click("CPU Package");await Shot("cpu-fixture");
        Click("GPU temperature");await Shot("gpu-fixture");
        ClosePanel();Click("Edit Metrics");await Shot("editor-groups");
        Assert(!handles["ram"].IsEnabled&&handles["Memory"].IsEnabled,"singleton item and group");
        Click("Watch VRAM");ClosePanel();await Shot("watch-example");
        Click("Clear Watching");
        ToggleCompact();await Shot("bar");
        var frame=(DockPanel)((Border)Content).Child;
        Assert(((Grid)frame.Children[0]).ActualWidth==176,"status title width");
        var strip=(StackPanel)((ScrollViewer)frame.Children[1]).Content;
        var gaps=strip.Children.OfType<Border>().ToArray();
        Assert(gaps.Count(g=>g.Width==1&&g.Height==18&&g.Margin.Left+g.Margin.Right==20)==3
            &&gaps.Count(g=>g.Width==12)==1,"status category gaps");
        double barWidth=Width;
        history.Add(new(DateTime.UtcNow,100,100,100,100,999.9,100,100,100,100));
        UpdateView();UpdateLayout();
        Assert(Width==barWidth,"stable status width");
        foreach(var button in strip.Children.OfType<Button>()){
            var line=(Grid)((StackPanel)button.Content).Children[0];
            var label=(TextBlock)line.Children[0];
            var number=(TextBlock)line.Children[1];
            var gap=number.TranslatePoint(new Point(),line).X-label.TranslatePoint(new Point(),line).X-label.ActualWidth;
            Assert(Math.Abs(gap-5)<1&&number.ActualWidth>=number.DesiredSize.Width-1,"status label spacing");
        }
        opt=opt with{Light=true};
        SetPins(Catalog.All.Keys.ToArray());
        limits.Accept(JsonSerializer.SerializeToElement(new{rateLimits=new{planType="enterprise",
            primary=new{usedPercent=17,windowDurationMins=300,resetsAt=reset},
            secondary=new{usedPercent=72,windowDurationMins=10080,resetsAt=reset}}}));
        codex.Limits.Fail("Offline");
        await Shot("bar-all-light");
        var allStrip=(StackPanel)((ScrollViewer)((DockPanel)((Border)Content).Child).Children[1]).Content;
        foreach(var button in allStrip.Children.OfType<Button>()){
            var line=((StackPanel)button.Content).Children[0];
            var number=(TextBlock)(line is Border badge?badge.Child:((Grid)line).Children[1]);
            var probe=Text(number.Text,12,"text",true);
            probe.FontFamily=FontFamily;
            probe.UseLayoutRounding=number.UseLayoutRounding;
            probe.Measure(new System.Windows.Size(double.PositiveInfinity,double.PositiveInfinity));
            Assert(number.ActualWidth>=probe.DesiredSize.Width,$"status value clipped: {number.Text} {number.ActualWidth}/{probe.DesiredSize.Width}");
        }
        // Simulate startup without a WPF synchronization context, then a delayed reply.
        limits.Accept(JsonSerializer.SerializeToElement(new{rateLimits=new{}}));
        history.Clear();
        opt=opt with{CategoryOrder=["Codex","CPU"]};
        SetPins(["codex.plan","codex.weekly","cpu.temp","cpu.load"]);
        var firstBar=Content;
        async Task FirstReply(){
            Dispatcher.VerifyAccess();
            await Task.Yield();
            Dispatcher.VerifyAccess();
            limits.Accept(JsonSerializer.SerializeToElement(new{rateLimits=new{planType="plus",
                secondary=new{usedPercent=27,windowDurationMins=10080,resetsAt=reset}}}));
        }
        await Task.Run(()=>QueueInitialCodexRefresh(FirstReply));
        Assert(Content!=firstBar&&residentUpdates.Count==4,"startup plan rebuilt all tiles");
        var readyBar=Content;
        var startupStrip=(StackPanel)((ScrollViewer)((DockPanel)((Border)Content).Child).Children[1]).Content;
        var tiles=startupStrip.Children.OfType<Button>().Select(b=>((StackPanel)b.Content).Children[0]).ToArray();
        string ReadingAt(int i)=>((TextBlock)(tiles[i] is Border badge?badge.Child:((Grid)tiles[i]).Children[1])).Text;
        Assert(ReadingAt(0)=="Plus"&&ReadingAt(1)=="73%"&&ReadingAt(2)=="—","startup quota before CPU");
        foreach(int value in new[]{42,53}){
            history.Add(new(DateTime.UtcNow,null,value,null,value));
            UpdateView();
            Assert(Content==readyBar&&ReadingAt(2)==$"{value}.0 °C"&&ReadingAt(3)==$"{value}%","live bar after plan");
        }
        UpdateLayout();
        SaveFrame((Visual)Content,"bar-startup",Width,Height,1);
        File.WriteAllText("checks/result.txt","Passed");
    }
    static void SaveFrame(Visual visual,string name,double w,double h,double scale){
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(w*scale),(int)Math.Ceiling(h*scale),96*scale,96*scale,PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file=File.Create("checks/"+name+".png");encoder.Save(file);
    }
}
