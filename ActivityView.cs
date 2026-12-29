using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static Design;

partial class MainWindow {
    int monthsBack;
    void AddUsage(StackPanel panel){
        var account=codex.Limits.Value;
        var endpoint=codex.Activity;
        var today=DateOnly.FromDateTime(DateTime.Today);
        void Note(string text,string color="muted"){
            var note=Text(text,11,color);
            note.TextWrapping=TextWrapping.Wrap;
            note.Margin=new(0,4,0,0);
            panel.Children.Add(note);
        }
        if(account!=null){
            if(account.Warnings.Count>0)Note(string.Join(" · ",account.Warnings),"warning");
            if(account.Credits.Count>0)Note(string.Join(" · ",account.Credits));
        }
        panel.Children.Add(Row(Text("Token usage",14,"text",true),Text(account?.Plan??"",12,"blue",true),32));
        var status=Text(endpoint.Status,11,endpoint.Error==null?"muted":"warning");
        status.ToolTip="Official · account/usage/read\n"+endpoint.Status;
        status.TextWrapping=TextWrapping.Wrap;
        panel.Children.Add(status);
        if(endpoint.Value is not {} usage)return;
        var month=usage.Month(today);
        var summary=Stack();
        void Stat(string label,string value,string? tip=null){
            var row=Row(Text(label,12,"muted"),Text(value,13,"text",true),21);
            row.ToolTip=tip;
            summary.Children.Add(row);
        }
        if(usage.Daily.TryGetValue(today,out long current))Stat("Today",current.ToString("N0"));
        if(month.Total!=null)Stat(month.Partial?"Month to date · partial":"Month to date",$"{month.Total:N0}","Calculated from official daily activity");
        if(usage.Lifetime!=null)Stat("Lifetime",$"{usage.Lifetime:N0}");
        panel.Children.Add(summary);
        if(usage.Available){
            var days=Enumerable.Range(0,28).Select(i=>today.AddDays(i-27)).ToArray();
            long peak=days.Max(day=>usage.Daily.GetValueOrDefault(day));
            string Tip(DateOnly day)=>day.ToString("MMM d, yyyy")+" · "+
                (usage.Daily.TryGetValue(day,out var n)?$"{n:N0} tokens":"Not provided");
            var bars=Inline();
            foreach(var day in days){
                var cell=new Grid{Height=44,Width=12,ToolTip=Tip(day),Background=Brushes.Transparent};
                if(usage.Daily.TryGetValue(day,out long value)){
                    cell.Children.Add(new Border{Height=value==0?2:Math.Max(4,44*Math.Sqrt((double)value/peak)),
                        Width=9,CornerRadius=new(2),Background=B(value==0?"line":"blue"),VerticalAlignment=VerticalAlignment.Bottom});
                }
                bars.Children.Add(cell);
            }
            panel.Children.Add(Row(Text("Last 28 days",11,"muted"),Text("Tokens",11,"muted"),24));
            panel.Children.Add(bars);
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
            panel.Children.Add(Row(Text("Activity",14,"text",true),
                Inline(prev,Text($"{start:MMM yyyy} – {end:MMM yyyy}",11,"muted"),next),34));
            var heat=new Canvas{Height=94,Width=336};
            var max=page.Select(k=>k.Value).DefaultIfEmpty().Max();
            int offset=(int)start.DayOfWeek;
            for(var day=start;day<=end;day=day.AddDays(1)){
                int i=day.DayNumber-start.DayNumber+offset;
                bool known=usage.Daily.TryGetValue(day,out var n);
                var cell=new Border{Width=10,Height=9,CornerRadius=new(2),ToolTip=Tip(day),
                    Background=known?B(n>0?"green":"line"):Brushes.Transparent,
                    Opacity=n==0?1:((double)n/max) switch{>=.75=>1,>=.5=>.78,>=.25=>.56,_=>.34},
                    BorderBrush=B("line"),BorderThickness=new(known?0:1)};
                Canvas.SetLeft(cell,i/7*12);Canvas.SetTop(cell,i%7*11);
                heat.Children.Add(cell);
                if(day.Day==1){
                    var label=Text(day.ToString("MMM"),10,"muted");
                    Canvas.SetLeft(label,i/7*12);Canvas.SetTop(label,78);
                    heat.Children.Add(label);
                }
            }
            panel.Children.Add(heat);
            Note($"{page.Length} active days · {start:MMM d, yyyy} – {end:MMM d, yyyy}");
        }else Note("Daily activity unavailable");
        var stats=new[]{
            usage.Peak==null?null:$"Peak day {usage.Peak:N0}",
            usage.Current==null?null:$"Streak {usage.Current:N0}d",
            usage.Longest==null?null:$"Best {usage.Longest:N0}d",
            usage.Turn==null?null:"Longest turn "+Usage.Duration(usage.Turn.Value)};
        Note(string.Join(" · ",stats.Where(x=>x!=null)));
        if(account?.Models.Count>0)Note(string.Join(" · ",account.Models));
    }
}
