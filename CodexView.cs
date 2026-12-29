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
        _=RefreshCodex();
    }
    async Task RefreshCodex(){
        if(codex.Busy)return;
        await codex.Refresh();
        if(closed)return;
        if(panelName=="Codex")RenderPanel();else UpdateView();
    }
    static string QuotaTone(double? value)=>value switch{null=>"muted",>30=>"green",>10=>"warning",_=>"danger"};
    Reading ReadQuota(Quota? quota){
        var value=quota?.Remaining;
        var limits=codex.Limits;
        string status=value==null?"Unavailable":value>30?"Healthy":value>10?"Low":"Critical";
        return new(value,limits.Updated,(limits.Stale&&value!=null?"~ ":"")+Pct(value),
            limits.Stale?"muted":QuotaTone(value),status+" · "+limits.Status+"\n"+quota?.Hint(DateTimeOffset.Now,limits.Stale));
    }
    StackPanel CodexPage(){
        var limits=codex.Limits;
        var panel=Stack(Row(Text("Remaining",14,"text",true),Btn("Refresh","Refresh Codex",()=>_=RefreshCodex()),30),
            Text(limits.Status,11,limits.Error==null?"muted":"warning"));
        if(limits.Value is not {Count:>0}){
            foreach(string id in new[]{"codex.5h","codex.weekly"})
                panel.Children.Add(Row(Text(Catalog.All[id].Name+"   —"),WatchAction(id),36));
        }
        foreach(var quota in limits.Value??[]){
            var meter=new Meter{Height=6,Margin=new(0,5,0,5)};
            var hint=Text("",12,"muted");
            var r=ReadQuota(quota);
            var name=(limits.Value!.Any(q=>q.Bucket!=quota.Bucket)?quota.Bucket+" · ":"")+quota.Label;
            var title=Inline(Text(name,14,"text",true));
            if(quota.Main&&quota.Minutes is 300 or 10080)title.Children.Add(WatchAction(quota.Minutes==300?"codex.5h":"codex.weekly"));
            var card=Card(Stack(Row(title,Text(r.Text,22,r.Tone,true),32),meter,
                Row(hint,Text(r.Status.Split('·')[0],12,r.Tone,true),22)));
            updates.Add(()=>{
                var now=DateTimeOffset.Now;
                meter.Set(r.Value,r.Tone,limits.Stale?null:quota.Marker(now));
                hint.Text=quota.ResetText(now);
                card.ToolTip=quota.Hint(now,limits.Stale);
            });
            panel.Children.Add(card);
        }
        return panel;
    }
}
