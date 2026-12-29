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
    Meter Bar(Func<double?> get,Func<string> tone,double height=6){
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
    void UpdateView(){
        foreach(var action in residentUpdates)action();
        foreach(var action in updates)action();
    }
    string RamTone()=>mem==null?"muted":Tone(Memory.Level(mem.RamPct,false));
    string CommitTone()=>mem==null?"muted":Tone(Memory.Level(mem.CommitPct,true));
    string RamFree()=>mem==null?"—":$"{mem.Free:F1} GiB free";
    string CommitFree()=>mem==null?"—":$"{mem.Limit-mem.Commit:F2} GiB remaining";
}
