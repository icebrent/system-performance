using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static Design;

partial class MainWindow {
    int monthsBack;
    static string CompactTokens(long n){
        decimal value=n;
        string[] units=["","K","M","B","T"];
        int i=0;
        while(i<units.Length-1&&Math.Round(value,2,MidpointRounding.AwayFromZero)>=1000){
            value/=1000;i++;
        }
        return Math.Round(value,2,MidpointRounding.AwayFromZero).ToString("#,0.##")+units[i];
    }
    static Border PlanBadge(TextBlock value)=>new(){
        Background=B("line"),CornerRadius=new(6),Padding=new(7,1,7,1),
        VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,Child=value
    };
    void AddUsage(StackPanel panel){
        var account=codex.Limits.Value;
        var endpoint=codex.Activity;
        var today=DateOnly.FromDateTime(DateTime.Today);
        var reading=Metric.ReadPlan(codex);
        var plan=PlanBadge(Text(reading.Text,11,reading.Tone,true));
        plan.ToolTip=reading.Status;
        plan.MaxWidth=130;
        var tokens=Stack(Row(Text(endpoint.Stale?"Token usage · Last known":"Token usage",13,
            endpoint.Stale?"warning":"text",true),Inline(plan,WatchAction("codex.plan")),28));
        panel.Children.Add(Card(tokens));
        if(endpoint.Value is not {} usage){
            tokens.Children.Add(Text(endpoint.Error==null?"Loading usage…":"Usage unavailable",12,"muted"));
            return;
        }
        var month=usage.Month(today);
        var summary=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Margin=new(0,6,0,0)};
        void Total(string label,long value,bool right=false){
            var column=Stack(Text(label,12,"muted"),Text(CompactTokens(value),20,"text",true));
            if(right)column.HorizontalAlignment=HorizontalAlignment.Right;
            foreach(TextBlock t in column.Children)t.TextAlignment=right?TextAlignment.Right:TextAlignment.Left;
            column.ToolTip=$"{value:N0} tokens"+(right?"":"\nCalculated from official daily activity");
            summary.Children.Add(column);
        }
        if(month.Total is long total)Total(month.Partial?"Month to date · partial":"Month to date",total);
        if(usage.Lifetime is long lifetime)Total("Lifetime",lifetime,true);
        if(summary.Children.Count>0)tokens.Children.Add(summary);
        if(usage.Available){
            var days=Enumerable.Range(0,28).Select(i=>today.AddDays(i-27)).ToArray();
            long peak=days.Max(day=>usage.Daily.GetValueOrDefault(day));
            string Tip(DateOnly day)=>day.ToString("MMM d, yyyy")+" · "+
                (usage.Daily.TryGetValue(day,out var n)?$"{n:N0} tokens":"Not provided");
            var bars=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Margin=new(0,7,0,0)};
            foreach(var day in days){
                var cell=new Grid{Height=36,ToolTip=Tip(day),Background=Brushes.Transparent};
                if(usage.Daily.TryGetValue(day,out long value)){
                    cell.Children.Add(new Border{Height=value==0?2:Math.Max(4,36*Math.Sqrt((double)value/peak)),
                        Margin=new(1.5,0,1.5,0),CornerRadius=new(2),Background=B(value==0?"line":"blue"),VerticalAlignment=VerticalAlignment.Bottom});
                }
                bars.Children.Add(cell);
            }
            tokens.Children.Add(bars);
            var axis=Row(Text(days[0].ToString("MMM d"),11,"muted"),Text("Today",11,"muted"),18);
            var scale=Centered("Last 28 days · √ scale",11,"muted");
            Grid.SetColumnSpan(scale,2);
            axis.Children.Add(scale);
            tokens.Children.Add(axis);
            var first=today.AddDays(1-today.Day);
            var earliest=usage.Daily.Keys.DefaultIfEmpty(today).Min();
            int distance=(first.Year-earliest.Year)*12+first.Month-earliest.Month;
            monthsBack=Math.Clamp(monthsBack,0,Math.Max(0,distance/6*6));
            var start=first.AddMonths(-5-monthsBack);
            var end=monthsBack==0?today:start.AddMonths(6).AddDays(-1);
            var page=usage.Daily.Where(k=>k.Key>=start&&k.Key<=end&&k.Value>0).ToArray();
            var prev=Btn("‹","Previous six months",()=>{monthsBack+=6;RenderPanel();},false,26);
            var next=Btn("›","Next six months",()=>{monthsBack-=6;RenderPanel();},false,26);
            prev.IsEnabled=earliest<start;next.IsEnabled=monthsBack>0;
            if(!prev.IsEnabled)prev.Opacity=.35;
            if(!next.IsEnabled)next.Opacity=.35;
            prev.Width=next.Width=24;
            ((TextBlock)prev.Content).FontSize=((TextBlock)next.Content).FontSize=16;
            prev.Height=next.Height=20;
            var range=Text($"{start:MMM}–{end:MMM yyyy}",11,"muted");
            range.ToolTip=$"{start:MMM d, yyyy} – {end:MMM d, yyyy}";
            var active=Centered(usage.Daily.Count==0?"":$"{page.Length} active days",11,"muted");
            active.ToolTip=range.ToolTip;
            var activity=Stack(Row(Inline(Text("Activity",13,"text",true),
                new Border{Margin=new(30,0,0,0),Child=active}),Inline(prev,range,next),20));
            var heat=new Canvas{Height=96,Width=322,Margin=new(0,7,0,0)};
            int weeks=(end.DayNumber-start.DayNumber+(int)start.DayOfWeek)/7+1;
            double step=322d/weeks;
            var max=page.Select(k=>k.Value).DefaultIfEmpty().Max();
            int offset=(int)start.DayOfWeek;
            for(var day=start;day<=end;day=day.AddDays(1)){
                int i=day.DayNumber-start.DayNumber+offset;
                bool known=usage.Daily.TryGetValue(day,out var n);
                var cell=new Border{Width=step-2,Height=9,CornerRadius=new(2),ToolTip=Tip(day),
                    Background=known?B(n>0?"green":"line"):Brushes.Transparent,
                    Opacity=n==0?1:((double)n/max) switch{>=.75=>1,>=.5=>.78,>=.25=>.56,_=>.34},
                    BorderBrush=B("line"),BorderThickness=new(known?0:1)};
                Canvas.SetLeft(cell,i/7*step);Canvas.SetTop(cell,i%7*11);
                heat.Children.Add(cell);
                if(day.Day==1){
                    var label=Text(day.ToString("MMM"),10,"muted");
                    Canvas.SetLeft(label,Math.Min(296,i/7*step));Canvas.SetTop(label,78);
                    heat.Children.Add(label);
                }
            }
            activity.Children.Add(heat);
            panel.Children.Add(Card(activity));
        }else tokens.Children.Add(Text("Daily activity unavailable",12,"muted"));
        var stats=Stack();
        void Stat(string name,long? value,string? formatted=null){
            if(value is not long n)return;
            var row=Row(Text(name,12,"muted"),Text(formatted??CompactTokens(n),12,"text",true),17);
            if(formatted==null)row.ToolTip=$"{n:N0} tokens";
            stats.Children.Add(row);
        }
        Stat("Peak day",usage.Peak);
        Stat("Streak",usage.Current,$"{usage.Current:N0} days");
        Stat("Longest streak",usage.Longest,$"{usage.Longest:N0} days");
        if(usage.Turn is long turn)Stat("Longest turn",turn,Usage.Duration(turn));
        if(stats.Children.Count>0)panel.Children.Add(Card(stats));
        if(account?.Models.Count>0)tokens.ToolTip=string.Join(" · ",account.Models);
    }
}
