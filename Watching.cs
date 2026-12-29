using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using static Design;

partial class MainWindow {
    readonly List<string> watching=[];
    string? selected;
    void Inspect(Metric m){
        if(selected==m.Id&&side!=null){ClosePanel();return;}
        selected=m.Id;
        if(m.Detail==Detail.Codex)EnableCodex();
        byCommit=m.Id=="commit";
        OpenPanel(m.Detail.Label());
    }
    void Watch(string id){
        if(Pins.Contains(id)||watching.Contains(id))return;
        watching.Add(id);
        RefreshWatching();
    }
    void RefreshWatching(){
        RenderResident();ClampPosition();RenderPanel();
    }
    FrameworkElement WatchAction(string id,bool editor=false){
        var metric=Catalog.All[id];
        if(Pins.Contains(id))return new Border();
        if(watching.Contains(id))return Btn(editor?"Stop":"−","Stop watching "+metric.Name,()=>{watching.Remove(id);RefreshWatching();},true,editor?54:24);
        return Btn(editor?"Watch":"+","Watch "+metric.Name,()=>Watch(id),false,editor?54:24);
    }
    void AppendWatching(StackPanel list,bool bar){
        if(watching.Count==0)return;
        var clear=Btn("Clear","Clear Watching",()=>{watching.Clear();RefreshWatching();});
        if(bar)list.Children.Add(BarGap(true));
        list.Children.Add(Row(Text("Watching",12,"blue",true),clear,30));
        Detail? previous=null;
        foreach(string id in watching){
            var m=Catalog.All[id];
            if(bar)list.Children.Add(BarGap(previous!=null&&previous!=m.Detail));
            previous=m.Detail;
            var pin=IconButton("M8,3 H16 M9,3 V10 L5,15 H19 L15,10 V3 M12,15 V22","Pin "+m.Name,()=>{
                SetPins([..Pins,id]);RenderPanel();
            });
            var item=Inline(Tile(m,true),pin,WatchAction(id));
            list.Children.Add(item);
        }
    }
}
