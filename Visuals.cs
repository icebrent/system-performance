using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Text.Json;
using System.Windows.Controls;

static class Design {
    public static readonly JsonElement Data=JsonDocument.Parse(Application.GetResourceStream(new Uri("assets/design-tokens.json",UriKind.Relative)).Stream).RootElement;
    public static double Size(string group,string key)=>Data.GetProperty(group).GetProperty(key).GetDouble();
    public static bool Light;
    static readonly Dictionary<string,SolidColorBrush> cache=[];
    public static SolidColorBrush B(string name){
        string key=(Light?"light":"dark");
        if(cache.TryGetValue(key+name,out var brush))return brush;
        // Local category accents supplement the shared Monitor v1 palette.
        string hex=name switch{
            "cpu"=>Light?"#7952C7":"#B69CFF",
            "memory"=>Light?"#087F96":"#58D3E8",
            _=>Data.GetProperty(key).GetProperty(name).GetString()!
        };
        var c=(Color)ColorConverter.ConvertFromString(hex);
        if(name=="bg")c.A=255;
        brush=new(c);brush.Freeze();
        return cache[key+name]=brush;
    }
    public static string Tone(int level)=>level switch {3=>"danger",1 or 2=>"warning",_=>"green"};
}
sealed class Meter(bool ring=false,bool quota=false):FrameworkElement {
    double value;
    double? marker;
    string color="blue";
    public void Set(double? pct,string tone="blue",double? tick=null){
        marker=tick;
        Visibility=pct==null?Visibility.Hidden:Visibility.Visible;
        value=Math.Clamp(pct??0,0,100);color=tone;InvalidateVisual();
    }
    protected override void OnRender(DrawingContext d){
        double w=ActualWidth,h=ActualHeight;
        if(w<=0||h<=0)return;
        if(!ring){
            d.DrawRoundedRectangle(Design.B("line"),null,new Rect(0,0,w,h),h/2,h/2);
            if(value>0)d.DrawRoundedRectangle(Design.B(color),null,new Rect(0,0,w*value/100,h),h/2,h/2);
            if(marker is double p){
                double x=Math.Clamp(w*p/100,1,Math.Max(1,w-1));
                d.DrawLine(new(Design.B("text"),2),new(x,-2),new(x,h+2));
            }
            return;
        }
        double thickness=quota?7:9;
        double r=Math.Min(w,h)/2-(quota?3.5:6);
        if(r<=0)return;
        var center=new Point(w/2,h/2);
        d.DrawEllipse(null,new(Design.B("line"),thickness),center,r,r);
        var pen=new Pen(Design.B(color),thickness);
        if(!quota)pen.StartLineCap=pen.EndLineCap=PenLineCap.Round;
        if(value==100)d.DrawEllipse(null,pen,center,r,r);
        else if(value>0){
            var a=value*Math.PI/50;
            var path=new StreamGeometry();
            using(var g=path.Open()){
                g.BeginFigure(new(center.X,center.Y-r),false,false);
                g.ArcTo(new(center.X+r*Math.Sin(a),center.Y-r*Math.Cos(a)),new(r,r),0,value>50,SweepDirection.Clockwise,true,false);
            }
            d.DrawGeometry(null,pen,path);
        }
        if(marker is double time){
            double angle=time*Math.PI/50;
            var radial=new Vector(Math.Sin(angle),-Math.Cos(angle));
            d.DrawLine(new(Design.B("text"),2),center+radial*(r-7),center+radial*(r+5));
        }
    }
}
record Sample(DateTime At,double? Ram,double? CpuTemp,double? GpuTemp,double? CpuLoad,double? Power=null,double? Hot=null,double? Load=null,double? Commit=null,double? Vram=null);
sealed class Trend(List<Sample> history,Func<Sample,double?> get,string tone,string unit):FrameworkElement {
    public Trend EnableHover(){
        MouseMove+=(_,e)=>{
            double x=e.GetPosition(this).X;
            if(history.Count==0)return;
            var s=history.MinBy(a=>Math.Abs(X(a)-x))!;
            ToolTip=Math.Abs(X(s)-x)<5 && get(s) is double y?$"{s.At.ToLocalTime():HH:mm:ss}   {y:0.0}{unit}":null;
        };
        return this;
    }
    double X(Sample s)=>3+(ActualWidth-6)*(1-(history[^1].At-s.At).TotalSeconds/300);
    protected override void OnRender(DrawingContext d){
        double w=ActualWidth,h=ActualHeight;
        if(w<8 || h<10)return;
        d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,w,h));
        for(int i=1;i<=3;i++)d.DrawLine(new(Design.B("line"),1),new(0,h*i/3),new(w,h*i/3));
        var stroke=Design.B(tone);
        var top=stroke.Color;top.A=82;
        var bottom=top;bottom.A=2;
        var fill=new LinearGradientBrush(top,bottom,90);
        var points=new List<Point>();
        var pen=new Pen(stroke,1.8){LineJoin=PenLineJoin.Round};
        void Flush(){
            if(points.Count>1){
                var shape=new StreamGeometry();
                using(var g=shape.Open()){
                    g.BeginFigure(new(points[0].X,h),true,false);
                    g.LineTo(points[0],false,false);
                    for(int i=1;i<points.Count;i++)g.LineTo(points[i],true,true);
                    g.LineTo(new(points[^1].X,h),false,false);
                }
                d.DrawGeometry(fill,pen,shape);
            }else if(points.Count==1)d.DrawEllipse(stroke,null,points[0],1.5,1.5);
            points.Clear();
        }
        double ceiling=unit==" W"?Math.Max(1,history.Select(get).Max()??1):unit=="%"?100:120;
        DateTime time=default;
        foreach(var s in history){
            if((s.At-time).TotalSeconds>=4)Flush();
            if(get(s) is not double n){Flush();continue;}
            points.Add(new(X(s),4+(h-8)*(1-Math.Clamp(n/ceiling,0,1))));
            time=s.At;
        }
        var last=points.LastOrDefault();
        bool current=points.Count>0;
        Flush();
        if(current)d.DrawEllipse(stroke,null,last,3,3);
    }
}
