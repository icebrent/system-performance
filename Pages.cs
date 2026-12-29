using System;
using System.Windows;
using System.Windows.Controls;
using System.Linq;
using static Design;

partial class MainWindow {
    double? CurrentPackage=>history.Count==0?null:history[^1].CpuTemp;
    void MemoryPage(StackPanel panel){
        var ring=new Meter(true);
        var gauge=new Grid{Width=100,Height=100,Margin=new(0,0,18,0)};
        var percent=Live(()=>Pct(mem?.RamPct),24,"text",true);
        percent.HorizontalAlignment=HorizontalAlignment.Center;
        gauge.Children.Add(ring);gauge.Children.Add(percent);
        updates.Add(()=>ring.Set(mem?.RamPct,RamTone()=="green"?"memory":RamTone()));
        var summary=Stack(Row(Live(RamFree,25,"text",true),WatchAction("ram"),36),
            Live(()=>mem==null?"Reading memory…":$"{mem.Used:F1} of {mem.Ram:F1} GiB in use",13,"muted"),
            Live(()=>mem==null?"—":Memory.Level(mem.RamPct,false) switch{0=>"●  Healthy",1=>"●  Elevated",2=>"●  High",_=>"●  Critical"},13,"green",true,RamTone));
        summary.VerticalAlignment=VerticalAlignment.Center;
        summary.Children[2].SetValue(MarginProperty,new Thickness(0,6,0,0));
        panel.Children.Add(Card(Stack(Row(gauge,summary,100,true),Chart(s=>s.Ram,"memory","%",49),
            Row(Text("5 min ago",11,"muted"),Text("Now",11,"muted"),18))));
        var committed=Bar(()=>mem?.CommitPct,()=>CommitTone()=="green"?"memory":CommitTone());
        committed.Margin=new(0,6,0,5);
        var commitCard=Card(Stack(Row(Inline(Text("Committed   ",14,"text",true),Live(()=>mem==null?"—":$"{mem.CommitPct:F1}%",14,"text",true,CommitTone)),
            Inline(Live(()=>mem==null?"—":$"{mem.Commit:F1} / {mem.Limit:F1} GiB",12,"muted"),WatchAction("commit")),26),committed,
            Row(Live(CommitFree,12,"muted"),Live(()=>mem==null?"":Memory.Level(mem.CommitPct,true) switch{0=>"Healthy",1=>"Elevated",2=>"High",_=>"Critical"},12,"green",true,CommitTone),17)));
        panel.Children.Add(commitCard);
        updates.Add(()=>commitCard.ToolTip=metrics.PageFile);
        var list=Stack();
        var scroll=new ScrollViewer{Content=list,Height=174,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden};
        var head=Row(Text("Top apps",15,"text",true),Inline(
            Btn("RAM","Private working set",()=>{byCommit=false;RenderPanel();},!byCommit,58),
            Btn("Committed","Private bytes",()=>{byCommit=true;RenderPanel();},byCommit,92)),30);
        panel.Children.Add(Card(Stack(head,scroll)));
        object? previous=null;
        Group[] groups=[];
        int start=0;
        void DrawList(){
            list.Children.Clear();
            if(groups.Length==0)list.Children.Add(Text(tick==0?"Loading…":"Process data unavailable",13,"muted"));
            foreach(var g in groups.Skip(start).Take(6)){
                var label=Text(g.Name,12,"text",true);
                var name=Row(label,Text(g.Items.Length>1?$"   ×{g.Items.Length}   ":" ",11,"muted"),20);
                var value=Text($"{g.Bytes/1048576d:N0} MiB",12);
                value.MinWidth=78;value.TextAlignment=TextAlignment.Right;
                var line=Row(name,value,20);
                var meter=new Meter{Height=3};meter.Set(100d*g.Bytes/groups[0].Bytes,"memory");
                var item=Stack(line,meter);
                item.Height=29;
                item.ToolTip=g.Name+"  ·  "+(byCommit?"Private bytes":"Private working set")+"\n"+
                    string.Join("\n",g.Items.Take(15).Select(p=>$"PID {p.Id}     {(byCommit?p.Commit:p.Ram)/1048576d:N1} MiB"));
                list.Children.Add(item);
            }
        }
        void Move(int delta){
            start=Math.Clamp(start+delta,0,Math.Max(0,groups.Length-6));
            DrawList();
        }
        scroll.PreviewMouseWheel+=(_,e)=>{
            int old=start;Move(-Math.Sign(e.Delta)*3);e.Handled=old!=start;
        };
        scroll.Focusable=true;
        scroll.PreviewKeyDown+=(_,e)=>{
            if(e.Key is System.Windows.Input.Key.Up or System.Windows.Input.Key.Down){
                Move(e.Key==System.Windows.Input.Key.Up?-1:1);e.Handled=true;
            }
        };
        updates.Add(()=>{
            if(previous==tasks)return;
            previous=tasks;
            groups=Metrics.Rank(tasks,byCommit);
            Move(0);
        });
        var footer=Row(Live(()=>$"Peak   RAM {peakRam:0.0}%   ·   Committed {peakCommit:0.0}%",11,"muted"),
            Text("1 s refresh",11,"muted"),30);
        panel.Children.Add(footer);
        footer.ToolTip="Scroll to see more apps. Hover over an app to see process IDs.";
    }
    string Power()=>hw?.Power is float n?$"{n:F1} W":"—";
    Grid SensorRow(string id,string name,Func<string> get)=>Row(Text(name,13,"muted"),Inline(Live(get,14,"text",true),WatchAction(id)),28);
    Grid ProcessorValue(string prefix,Func<string> temp,Func<string> usage)=>Row(
        Inline(Live(temp,26,"text",true),WatchAction(prefix+".temp")),
        Inline(Live(usage,14,"text",true),WatchAction(prefix+".load")),40);
    string TemperatureStats(Func<Sample,double?> select){
        var values=history.Select(select).OfType<double>().ToArray();
        return values.Length==0?"No temperature data":$"Min {values.Min():0.#}°     Avg {values.Average():0.#}°     Max {values.Max():0.#}°";
    }
    void CpuPage(StackPanel panel){
        var access=Btn("Enable CPU temperature  ↗","Allow administrator access for this session",()=>_ = helper.Start());
        var info=Live(()=>helper.Status.Length>0?helper.Status:"Admin access required",11,"warning");
        var prompt=Stack(info,access);
        prompt.VerticalAlignment=VerticalAlignment.Center;
        var stats=Live(()=>TemperatureStats(s=>s.CpuTemp),11,"muted");
        var temp=Stack(Chart(s=>s.CpuTemp,"cpu","°C",61),stats);
        var plot=new Grid{Height=88};
        plot.Children.Add(temp);plot.Children.Add(prompt);
        updates.Add(()=>{
            prompt.Visibility=CurrentPackage==null?Visibility.Visible:Visibility.Collapsed;
            temp.Visibility=CurrentPackage==null?Visibility.Collapsed:Visibility.Visible;
        });
        panel.Children.Add(Card(Stack(
            Live(()=>hw?.Cpu??"Detecting…",13,"text",true),
            ProcessorValue("cpu",()=>Temp(CurrentPackage),()=>"Usage  "+Pct(mem?.Cpu)),
            Text("CPU Package · 5 min",12,"muted"),plot)));
        panel.Children.Add(Card(Stack(Text("CPU usage · 5 min",12,"muted"),Chart(s=>s.CpuLoad,"cpu","%",55))));
        panel.Children.Add(Row(Text("Usage · 1 s",11,"muted"),Text("Temperature · 2 s",11,"muted"),24));
    }
    void GpuPage(StackPanel panel){
        panel.Children.Add(Card(Stack(
            Live(()=>hw?.Gpu??"Detecting…",13,"text",true),
            ProcessorValue("gpu",()=>Temp(hw?.Core),()=>"Usage  "+Pct(hw?.Load)),
            Text("GPU temperature · 5 min",12,"muted"),
            Chart(s=>s.GpuTemp,"blue","°C",52),
            Live(()=>TemperatureStats(s=>s.GpuTemp),11,"muted"),
            SensorRow("gpu.hot","GPU Hot Spot",()=>Temp(hw?.Hot)))));
        var vram=Bar(()=>hw?.Total>0?100d*hw.Used/hw.Total.Value:null,()=>"blue");
        vram.Margin=new(0,4,0,4);
        panel.Children.Add(Card(Stack(
            Text("GPU usage · 5 min",12,"muted"),Chart(s=>s.Load,"blue","%",37),
            SensorRow("gpu.power","GPU power · 5 min",Power),Chart(s=>s.Power,"blue"," W",37),
            SensorRow("vram","VRAM",()=>hw?.Used!=null&&hw.Total!=null?$"{hw.Used/1024:F2} / {hw.Total/1024:F1} GiB":"—"),vram)));
        panel.Children.Add(Row(Live(()=>hw==null?"Loading…":hw.Error.Length>0?"Sensor error · "+hw.Error:
            hw.Core==null?"No NVIDIA sensors detected":hw.Hot==null?"Hot spot unavailable":"LibreHardwareMonitor",11,"muted"),
            Text("2 s refresh",11,"muted"),24));
    }
}
