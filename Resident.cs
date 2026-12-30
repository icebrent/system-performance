using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Design;

partial class MainWindow {
    readonly List<Action> residentUpdates=[];
    string[] Pins=>opt.Pinned!;
    static Options Migrate(Options o){
        string[] defaults=o.Sensors?["cpu.temp","gpu.temp","gpu.hot","gpu.power","gpu.load"]:["ram","commit"];
        var pins=(o.Pinned??defaults).Where(id=>id!=null&&Catalog.All.ContainsKey(id)).Distinct().ToArray();
        // Old interleaved lists determine category order by first appearance.
        var order=(o.CategoryOrder??[]).Where(Catalog.Categories.Contains)
            .Concat(pins.Select(Catalog.Category)).Concat(Catalog.Categories).Distinct().ToArray();
        return o with{CategoryOrder=order,Pinned=pins.OrderBy(id=>Array.IndexOf(order,Catalog.Category(id))).ToArray()};
    }
    void SetPins(string[] ids){
        opt=Migrate(opt with{Pinned=ids});
        watching.RemoveAll(ids.Contains);
        RenderResident();
        ClampPosition();
        Remember();
    }
    void Build(){
        Light=opt.Light;
        Topmost=opt.Pin;
        if(!test)Opacity=opt.Translucent?0.90:1;
        RenderResident();
        RenderPanel();
    }
    void RenderResident(){
        Dispatcher.VerifyAccess();
        residentUpdates.Clear();
        bool bar=opt.BarMode;
        var area=WorkArea();
        var toolbar=Toolbar();
        var title=Inline(new System.Windows.Shapes.Ellipse{Width=7,Height=7,Fill=B("green"),Margin=new(0,0,6,0)},
            Text("System Performance",11,"text",true));
        title.Background=Brushes.Transparent;
        title.Cursor=Cursors.SizeAll;
        title.MouseLeftButtonDown+=(_,e)=>HandleTitlePress(e.ClickCount,()=>Mouse.LeftButton,()=>{
            var before=WorkArea();
            DragMove();
            if(before!=WorkArea())RenderResident();
            ClampPosition();Remember();
        });
        var header=new Grid{Height=28,Width=bar?176:double.NaN};
        toolbar.HorizontalAlignment=HorizontalAlignment.Right;
        header.Children.Add(title);header.Children.Add(toolbar);
        void Reveal(bool show){
            toolbar.Opacity=show?1:0;
            toolbar.IsHitTestVisible=show;
            if(bar)title.Children[1].Opacity=show?0:1;
            else ((TextBlock)title.Children[1]).Text=show?"System":"System Performance";
        }
        header.IsKeyboardFocusWithinChanged+=(_,_)=>Reveal(IsMouseOver||header.IsKeyboardFocusWithin);
        var frame=new DockPanel{Background=Brushes.Transparent};
        frame.MouseEnter+=(_,_)=>Reveal(true);
        frame.MouseLeave+=(_,_)=>Reveal(header.IsKeyboardFocusWithin);
        Reveal(IsMouseOver);
        DockPanel.SetDock(header,bar?Dock.Left:Dock.Top);
        frame.Children.Add(header);
        var list=Stack();
        if(bar){
            list.Orientation=Orientation.Horizontal;
            list.Margin=new(7,0,7,0);
        }
        for(int i=0;i<Pins.Length;i++){
            var metric=Catalog.All[Pins[i]];
            if(i>0){
                bool boundary=Catalog.All[Pins[i-1]].Detail!=metric.Detail;
                if(bar)list.Children.Add(BarGap(boundary));
                else if(boundary)list.Children.Add(new Border{Height=5});
            }
            if(!bar&&metric.IsQuota&&i+1<Pins.Length&&Catalog.All[Pins[i+1]].IsQuota){
                list.Children.Add(Inline(Tile(metric,paired:true),Tile(Catalog.All[Pins[++i]],paired:true)));
            }else list.Children.Add(Tile(metric));
        }
        if(Pins.Length==0)list.Children.Add(Btn("Edit Metrics","Choose metrics",()=>OpenPanel("Edit Metrics")));
        AppendWatching(list,bar);
        var scroll=new ScrollViewer{Content=list,VerticalScrollBarVisibility=bar?ScrollBarVisibility.Disabled:ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility=bar?ScrollBarVisibility.Hidden:ScrollBarVisibility.Disabled};
        if(bar)scroll.PreviewMouseWheel+=(_,e)=>{scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset-Math.Sign(e.Delta)*112);e.Handled=true;};
        frame.Children.Add(scroll);
        var root=new Border{Background=B("bg"),BorderBrush=B("line"),BorderThickness=new(1),
            Padding=bar?new(9,5,9,5):new(10,8,10,10),CornerRadius=new(Size("radius","compact")),Child=frame};
        root.Measure(new(bar?double.PositiveInfinity:268,double.PositiveInfinity));
        Width=Math.Min(area.Width,bar?Math.Ceiling(root.DesiredSize.Width):268);
        Height=Math.Min(area.Height,Math.Ceiling(root.DesiredSize.Height));
        Content=root;
        UpdateView();
        PlacePanel();
    }
    static Border BarGap(bool boundary)=>boundary
        ? new Border{Width=1,Height=18,Margin=new(10,0,10,0),Background=B("muted"),Opacity=.35,
            VerticalAlignment=VerticalAlignment.Center,SnapsToDevicePixels=true}
        : new Border{Width=12};

    double StatusWidth(Metric metric,TextBlock label,TextBlock value){
        // Reserve a typical maximum once. Extra space follows the number, never the label.
        value.Text=metric.Unit switch{
            " °C"=>"100.0 °C"," W"=>"999.9 W",
            _=>metric.Source==Source.Codex?"~ 100%":"100%"
        };
        var available=new System.Windows.Size(double.PositiveInfinity,double.PositiveInfinity);
        label.FontFamily=value.FontFamily=FontFamily;
        label.Measure(available);
        value.Measure(available);
        return Math.Ceiling(label.DesiredSize.Width)+Math.Ceiling(value.DesiredSize.Width)+2;
    }
    FrameworkElement Tile(Metric m,bool temporary=false,bool paired=false){
        bool bar=opt.BarMode;
        if(m.Source==Source.Codex)EnableCodex();
        var b=Btn("",m.Name,()=>Inspect(m));
        b.Padding=new(0);
        b.Height=bar?34:40;
        if(paired)b.Margin=new(7,0,7,0);
        var value=Text("",bar?12:14,"text",true);
        var title=Text(bar||temporary||paired?m.Short:m.Name,12,m.Detail.Accent());

        if(bar)title.Margin=new(0,0,5,0);
        var meter=new Meter{Height=6};
        Trend? trend=null;
        var body=Stack();
        if(m.Plot==Plot.Badge){
            var badge=PlanBadge(value);
            if(bar){
                value.Text=m.Read(data,codex).Text;
                body.Children.Add(badge);
            }else{
                badge.MaxWidth=temporary?116:160;
                body.Children.Add(Row(title,badge,28));
            }
        }else if(m.Plot==Plot.Trend&&!bar){
            trend=new Trend(history,m.Select,m.Detail.Accent(),m.Unit){Height=24,Width=60};
            body=Stack(Row(title,
                Inline(trend,new Border{Width=76,Child=value}),34));
            value.TextAlignment=TextAlignment.Right;
        }else {
            body.Children.Add(Row(title,value,bar?20:25,fixLeft:bar));
            if(m.Plot==Plot.Meter)body.Children.Add(meter);
        }
        if(!bar)body.Width=paired?108:temporary?188:238;
        else if(m.Plot!=Plot.Badge)body.Width=StatusWidth(m,title,value);
        b.Content=body;
        residentUpdates.Add(()=>{
            var q=m.IsQuota?codex.Find(m.Id):null;
            var r=m.Read(data,codex);
            value.Text=r.Text;
            value.Foreground=B(m.Source==Source.Codex||r.Tone is "warning" or "danger"?r.Tone:"text");
            if(m.Plot==Plot.Meter)meter.Set(r.Value,r.Tone,codex.Limits.Stale?null:q?.Marker(DateTimeOffset.Now));
            else trend?.InvalidateVisual();
            b.ToolTip=$"{m.Name} · {r.Status}\n{m.Source}  {r.At?.ToLocalTime():HH:mm:ss}";
        });
        return b;
    }
}
