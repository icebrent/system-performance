using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Linq;
using System.Collections.Generic;
using static Design;

partial class MainWindow {
    readonly List<Action> updates=[];
    static string Temp(double? n)=>n is double t?$"{t:0.0} °C":"—";
    static string Pct(double? n)=>n is double t?$"{t:0}%":"—";
    static TextBlock Text(string value,double size=13,string color="text",bool bold=false){
        var t=new TextBlock{Text=value,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
        System.Windows.Documents.Typography.SetNumeralAlignment(t,FontNumeralAlignment.Tabular);
        return t;
    }
    TextBlock Live(Func<string> get,double size=13,string color="text",bool bold=false,Func<string>? paint=null){
        var t=Text("",size,color,bold);
        updates.Add(()=>{t.Text=get();if(paint!=null)t.Foreground=B(paint());});
        return t;
    }
    static Grid Row(FrameworkElement left,FrameworkElement right,double height,bool fixLeft=false){
        var row=new Grid{Height=height};
        var star=new GridLength(1,GridUnitType.Star);
        row.ColumnDefinitions.Add(new(){Width=fixLeft?GridLength.Auto:star});
        row.ColumnDefinitions.Add(new(){Width=fixLeft?star:GridLength.Auto});
        Grid.SetColumn(right,1);row.Children.Add(left);row.Children.Add(right);return row;
    }
    static StackPanel Stack(params UIElement[] children){
        var p=new StackPanel();
        foreach(var v in children)p.Children.Add(v);
        return p;
    }
    static StackPanel Inline(params UIElement[] children){
        var p=Stack(children);p.Orientation=Orientation.Horizontal;return p;
    }
    static Border Card(UIElement ui,double? inset=null){
        return new Border{Child=ui,Padding=new(inset??Size("spacing","card")),Background=B("panel"),BorderBrush=B("line"),BorderThickness=new(1),
            CornerRadius=new(Size("radius","card")),Margin=new(0,Size("spacing","gap"),0,0)};
    }
    static Button Btn(string label,string tip,Action run,bool selected=false,double width=0){
        var b=new Button{Content=Text(label,12,selected?"blue":"muted",selected),ToolTip=tip,Height=28,
            Padding=new Thickness(6,0,6,0),BorderThickness=new(0),Background=selected?B("line"):Brushes.Transparent,Cursor=Cursors.Hand};
        System.Windows.Automation.AutomationProperties.SetName(b,tip);
        if(width>0)b.Width=width;
        var border=new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty,new CornerRadius(Size("radius","button")));
        border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));
        border.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Button.PaddingProperty));
        var cp=new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
        cp.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);border.AppendChild(cp);
        b.Template=new ControlTemplate(typeof(Button)){VisualTree=border};
        b.MouseEnter+=(_,_)=>b.Background=B("line");
        b.MouseLeave+=(_,_)=>b.Background=selected?B("line"):Brushes.Transparent;
        b.Click+=(_,_)=>run();
        return b;
    }
    Meter Bar(Func<double> get,Func<string> tone,double height=6){
        var bar=new Meter{Height=height};updates.Add(()=>bar.Set(get(),tone()));return bar;
    }
    Trend Chart(Func<Sample,double?> get,string tone,string unit,double height){
        var chart=new Trend(history,get,tone,unit){Height=height,Margin=new(0,6,0,0)};
        updates.Add(chart.InvalidateVisual);return chart.EnableHover();
    }
    void HandleTitlePress(int clicks,Func<MouseButtonState> leftButton,Action dragMove){
        if(clicks==2){ToggleCompact();return;}
        if(leftButton()!=MouseButtonState.Pressed)return;
        // The button can be released between our check and WPF's own check.
        try{dragMove();}
        catch(InvalidOperationException) when(leftButton()==MouseButtonState.Released){ }
    }
    void Build(){
        settingsOpen=false;
        updates.Clear();
        Light=opt.Light;Topmost=opt.Pin;
        if(!test)Opacity=opt.Translucent?0.90:1;
        Width=opt.Compact?268:378;
        Height=NormalHeight();
        var title=Inline(new System.Windows.Shapes.Ellipse{Width=7,Height=7,Fill=B("green"),Margin=new(0,0,7,0)},
            Text(opt.Compact?(opt.Sensors?"Sensors":"Memory"):Title,12,"text",true));
        var actions=Toolbar();
        var drag=Row(title,actions,28);
        title.Background=Brushes.Transparent;
        title.MouseLeftButtonDown+=(_,e)=>HandleTitlePress(e.ClickCount,()=>Mouse.LeftButton,DragMove);
        var panel=Stack();
        if(opt.Compact) Compact(panel);
        else {
            var tabs=new UniformGrid{Columns=2};
            tabs.Children.Add(Btn("Memory","Memory",()=>ChangePage(false),!opt.Sensors));
            tabs.Children.Add(Btn("Sensors","Sensors",()=>ChangePage(true),opt.Sensors));
            panel.Children.Add(Card(tabs,3));
            if(opt.Sensors)Sensors(panel);else MemoryPage(panel);
        }
        var scroller=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        surface=new Grid();
        surface.Children.Add(scroller);
        var frame=new DockPanel();
        DockPanel.SetDock(drag,Dock.Top);
        frame.Children.Add(drag);
        frame.Children.Add(surface);
        Content=new Border{Background=B("bg"),BorderBrush=B("line"),BorderThickness=new(1),Padding=new(opt.Compact?10:Size("spacing","window")),
            CornerRadius=new(Size("radius",opt.Compact?"compact":"window")),Child=frame};
        UpdateView();
    }
    void ChangePage(bool sensors){opt=opt with{Sensors=sensors};Build();ClampPosition();}
    void UpdateView(){foreach(var action in updates)action();}
    string RamTone()=>mem==null?"muted":Tone(Memory.Level(mem.RamPct,false));
    string CommitTone()=>mem==null?"muted":Tone(Memory.Level(mem.CommitPct,true));
    string RamFree()=>mem==null?"—":$"{mem.Free:F1} GiB free";
    string CommitFree()=>mem==null?"—":$"{mem.Limit-mem.Commit:F2} GiB remaining";
    void Compact(StackPanel panel){
        if(opt.Sensors){
            panel.Children.Add(SensorRow("CPU Package",()=>Temp(CurrentPackage)));
            panel.Children.Add(SensorRow("GPU",()=>Temp(hw?.Core)));
            panel.Children.Add(SensorRow("GPU Hot Spot",()=>Temp(hw?.Hot)));
            panel.Children.Add(SensorRow("GPU power",Power));
            panel.Children.Add(SensorRow("GPU usage",()=>Pct(hw?.Load)));
        }else{
            panel.Children.Add(Row(Live(()=>"RAM  "+Pct(mem?.RamPct),13,"text",true),Live(RamFree,12,"muted"),32));
            panel.Children.Add(Bar(()=>mem?.RamPct??0,()=>"blue"));
            panel.Children.Add(Row(Live(()=>"Committed  "+Pct(mem?.CommitPct),13,"text",true),Live(CommitFree,12,"muted"),32));
            panel.Children.Add(Bar(()=>mem?.CommitPct??0,CommitTone));
        }
    }
}
