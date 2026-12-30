using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading.Tasks;
using static Design;

partial class MainWindow {
    readonly CodexProvider codex=new();
    readonly DispatcherTimer quotaTimer=new(){Interval=TimeSpan.FromMinutes(1)};
    void EnableCodex(){
        if(test||quotaTimer.IsEnabled||closed)return;
        quotaTimer.Tick+=async(_,_)=>await RefreshCodex();
        quotaTimer.Start();
        _=QueueInitialCodexRefresh(codex.Refresh);
    }
    // The constructor builds pinned tiles before WPF installs its synchronization context.
    Task QueueInitialCodexRefresh(Func<Task> fetch)=>
        Dispatcher.InvokeAsync(()=>RefreshCodex(fetch),DispatcherPriority.Loaded).Task.Unwrap();
    Task RefreshCodex()=>RefreshCodex(codex.Refresh);
    async Task RefreshCodex(Func<Task> fetch){
        if(closed||codex.Busy)return;
        var previousPlan=Metric.ReadPlan(codex).Text;
        var request=fetch();
        UpdateView();
        await request;
        if(closed)return;
        if(opt.BarMode&&(Pins.Contains("codex.plan")||watching.Contains("codex.plan"))&&previousPlan!=Metric.ReadPlan(codex).Text){
            RenderResident();
            ClampPosition();
        }
        if(panelName=="Codex")RenderPanel();else UpdateView();
    }
    Grid CodexHeader(){
        var refresh=IconButton("M20,5 V11 H14 M20,11 A8,8 0 1 0 18,18","Refresh Codex",()=>_=RefreshCodex());
        updates.Add(()=>{
            refresh.IsEnabled=!codex.Busy;
            refresh.Opacity=codex.Busy?.45:1;
        });
        var dot=new System.Windows.Shapes.Ellipse{Width=7,Height=7,Fill=B("green"),Margin=new(0,0,7,0)};
        return Row(Inline(dot,Text("Codex Usage",12,"text",true)),
            Inline(refresh,IconButton(Cross,"Close panel",ClosePanel)),26);
    }
    FrameworkElement CodexFooter(){
        var limits=codex.Limits;
        var usage=codex.Activity;
        var updated=new[]{limits.Updated,usage.Updated}.Max()?.ToLocalTime();
        var failed=limits.Error!=null||usage.Error!=null;
        var label=updated==null?failed?"Official · Unavailable":"Official · Loading…":$"Official · Updated {updated:HH:mm}";
        string details="Limits · "+limits.Status+"\nUsage · "+usage.Status;
        var account=limits.Value;
        var warnings=account?.Warnings.Count>0;
        var credits=account?.Credits.Count>0;
        if(warnings)details+="\n"+string.Join(" · ",account!.Warnings);
        if(credits)details+="\n"+string.Join(" · ",account!.Credits);
        if(!failed&&!warnings&&!credits){
            var footer=Row(Text(label,12,"muted"),Text("1 min refresh",12,"muted"),22);
            footer.ToolTip=details;
            return footer;
        }
        var message=Text(details,11,"muted");
        message.TextWrapping=TextWrapping.Wrap;
        message.Visibility=Visibility.Collapsed;
        var extra=new ScrollViewer{Content=message,MaxHeight=80,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden};
        var action=Btn(failed?"Refresh failed":warnings?"Limit reached":"Credits","Show account details",()=>{
            message.Visibility=message.IsVisible?Visibility.Collapsed:Visibility.Visible;
        });
        action.Height=22;
        ((TextBlock)action.Content).Foreground=B(failed||warnings?"warning":"blue");
        var row=Row(Text(label,12,"muted"),action,22);
        row.ToolTip=details;
        action.ToolTip=details;
        return Stack(extra,row);
    }
    static TextBlock Centered(string label,double size,string color="text",bool bold=false){
        var t=Text(label,size,color,bold);
        t.TextAlignment=TextAlignment.Center;
        return t;
    }
    Border QuotaCard(Quota quota,bool multiple){
        var limits=codex.Limits;
        var r=Metric.ReadQuota(codex,quota);
        var title=Centered(quota.Label+" remaining",13,"text",true);
        var heading=new Grid{Height=19};
        heading.Children.Add(title);
        if(quota.Main&&quota.Minutes is 300 or 10080){
            var action=WatchAction(quota.Minutes==300?"codex.5h":"codex.weekly");
            action.HorizontalAlignment=HorizontalAlignment.Right;
            action.Height=19;
            if(action is Button){
                title.Margin=new(0,0,18,0);
                title.FontSize=12;
            }
            heading.Children.Add(action);
        }
        var meter=new Meter(true,true);
        var ring=new Grid{Width=86,Height=86,Margin=new(0,3,0,3)};
        ring.Children.Add(meter);
        var percent=$"{quota.Remaining:0.#}%";
        string state=limits.Stale?"Last known":r.Status.Split('·')[0].Trim();
        var values=Stack(Centered(percent,percent.Length>4?20:24,"text",true),
            Centered(state,11,r.Tone,true));
        values.VerticalAlignment=VerticalAlignment.Center;
        ring.Children.Add(values);
        var hint=Centered("",12,"muted");
        var content=Stack(heading,ring,hint);
        if(multiple)content.Children.Add(Centered(quota.Bucket,11,"muted"));
        var card=Card(content);
        updates.Add(()=>{
            var now=DateTimeOffset.Now;
            meter.Set(r.Value,r.Tone,limits.Stale?null:quota.Marker(now));
            hint.Text=quota.ResetText(now);
            card.ToolTip=title.Text+"\n"+quota.Hint(now,limits.Stale);
        });
        return card;
    }
    StackPanel CodexPage(){
        var panel=Stack();
        var windows=codex.Limits.Value?.Windows;
        if(windows is not {Count:>0}){
            var empty=Stack(Centered(codex.Limits.Updated==null&&codex.Limits.Error==null?"Loading limits…":"Limits unavailable",13,"muted"));
            foreach(string id in new[]{"codex.5h","codex.weekly"})
                empty.Children.Add(Row(Text(Catalog.All[id].Name+"   —"),WatchAction(id),32));
            panel.Children.Add(Card(empty));
        }else{
            var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=Math.Min(2,windows.Count)};
            bool multiple=windows.Any(q=>q.Bucket!=windows[0].Bucket);
            foreach(var quota in windows){
                var card=QuotaCard(quota,multiple);
                if(windows.Count>1)card.Margin=grid.Children.Count%2==0?new(0,8,4,0):new(4,8,0,0);
                grid.Children.Add(card);
            }
            panel.Children.Add(grid);
        }
        AddUsage(panel);
        return panel;
    }
}
