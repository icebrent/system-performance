using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using static Design;

partial class MainWindow {
    Action? cancelDrag;
    readonly System.Collections.Generic.Dictionary<string,Button> handles=[];
    Point? simulatedPointer;
    static string[] MovePin(string[] original,int from,int to){
        var list=original.ToList();
        list.RemoveAt(from);list.Insert(to,original[from]);
        return list.ToArray();
    }
    double editorHeight;
    StackPanel Editor(){
        handles.Clear();
        var original=Pins;
        var order=opt.CategoryOrder!;
        var groups=original.GroupBy(Catalog.Category).ToArray();
        var list=Stack(Row(Text("Pinned Metrics",12,"text",true),Text("Drag groups or items",11,"muted"),30));
        void Change(string[] pins){SetPins(pins);RenderPanel();}
        var visible=groups.Select(g=>g.Key).ToArray();
        void MoveGroup(int from,int to){
            var moved=MovePin(visible,from,to);
            int next=0;
            // Empty groups retain their slot so pinning a metric can restore them.
            opt=opt with{CategoryOrder=order.Select(key=>visible.Contains(key)?moved[next++]:key).ToArray()};
            Change(original);
        }
        list.Children.Add(Sortable(visible,266,MoveGroup,(key,handle)=>{
            var ids=groups.Single(g=>g.Key==key).ToArray();
            var accent=Catalog.All[ids[0]].Detail.Accent();
            var heading=Inline(handle,Text("  "+key,13,accent,true));
            heading.Height=30;
            var items=Sortable(ids,246,(from,to)=>{
                var pins=original.ToArray();
                MovePin(ids,from,to).CopyTo(pins,Array.IndexOf(original,ids[0]));
                Change(pins);
            },(id,grip)=>{
                var name=Catalog.All[id].Name;
                var remove=Btn("−","Unpin "+name,()=>Change(original.Where(x=>x!=id).ToArray()),false,36);
                return Row(Inline(grip,Text("  "+name)),remove,32);
            });
            items.Margin=new(20,0,0,0);
            return Stack(heading,items);
        }));
        if(original.Length==0)list.Children.Add(Text("Pin a metric below to get started.",12,"muted"));
        list.Children.Add(Row(Text("Available Metrics",12,"text",true),Text("Watch or pin",11,"muted"),30));
        foreach(string key in order){
            var available=Catalog.All.Values.Where(m=>m.Detail.Label()==key&&!original.Contains(m.Id)).ToArray();
            if(available.Length==0)continue;
            var label=Text(key,13,available[0].Detail.Accent(),true);
            label.Margin=new(8,5,0,3);
            list.Children.Add(label);
            foreach(var metric in available){
                var inspect=Btn(metric.Name,"Inspect "+metric.Name,()=>Inspect(metric));
                inspect.HorizontalAlignment=HorizontalAlignment.Left;
                inspect.Margin=new(16,0,0,0);
                var watch=WatchAction(metric.Id,true);
                watch.Margin=new(0,0,4,0);
                var pin=Btn("Pin","Pin "+metric.Name,()=>Change([..original,metric.Id]),true,42);
                list.Children.Add(Row(inspect,Inline(watch,pin),32));
            }
        }
        if(original.Length==Catalog.All.Count)list.Children.Add(Text("All metrics are pinned.",12,"muted"));
        list.Measure(new System.Windows.Size(268,double.PositiveInfinity));
        editorHeight=Math.Ceiling(list.DesiredSize.Height)+62;
        return list;
    }
    Canvas Sortable(string[] ids,double width,Action<int,int> move,Func<string,Button,FrameworkElement> create){
        var canvas=new Canvas{Height=0,Width=width};
        var rows=new Border[ids.Length];
        foreach(var id in ids){
            int index=Array.IndexOf(ids,id);
            string label=Catalog.All.TryGetValue(id,out var metric)?metric.Name:id+" group";
            var handle=Btn("","Reorder "+label+" · Alt + Up / Down",()=>{},false,28);
            handles[id]=handle;
            handle.Cursor=Cursors.SizeNS;
            var dots=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Rows=3,Width=12,Height=18};
            for(int i=0;i<6;i++)dots.Children.Add(new System.Windows.Shapes.Ellipse{Fill=B("muted"),Width=3,Height=3});
            handle.Content=dots;
            var child=create(id,handle);
            child.Measure(new System.Windows.Size(width,double.PositiveInfinity));
            var row=rows[index]=new Border{Width=width,Height=Math.Ceiling(child.DesiredSize.Height),
                Background=Brushes.Transparent,CornerRadius=new(8),Child=child,RenderTransform=new TranslateTransform()};
            canvas.Children.Add(row);
            Canvas.SetTop(row,canvas.Height);
            canvas.Height+=row.Height;
            if(rows.Length==1){
                handle.IsEnabled=false;handle.Opacity=.3;handle.Cursor=Cursors.Arrow;
                continue;
            }
            handle.PreviewKeyDown+=(_,e)=>{
                var key=e.Key==Key.System?e.SystemKey:e.Key;
                if(Keyboard.Modifiers!=ModifierKeys.Alt||key is not (Key.Up or Key.Down)||cancelDrag!=null)return;
                e.Handled=true;
                int target=Math.Clamp(index+(key==Key.Up?-1:1),0,rows.Length-1);
                move(index,target);
                side!.UpdateLayout();
                handles[id].Focus();
                handles[id].BringIntoView();
            };
            Point start=default;
            int slot=index;
            bool active=false;
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(24)};
            var marker=new Border{Background=B("blue"),Height=2,Width=canvas.Width,IsHitTestVisible=false};
            void Finish(bool commit){
                cancelDrag=null;
                timer.Stop();
                handle.ReleaseMouseCapture();
                canvas.Children.Remove(marker);
                row.Effect=null;row.Background=Brushes.Transparent;Panel.SetZIndex(row,0);
                foreach(Border item in canvas.Children)item.RenderTransform=new TranslateTransform();
                if(active&&commit&&slot!=index)move(index,slot);
                active=false;slot=index;
            }
            Point Pointer()=>test&&simulatedPointer.HasValue?simulatedPointer.Value:Mouse.GetPosition(canvas);
            void Preview(){
                var pos=Pointer();
                double origin=Canvas.GetTop(row);
                double top=Math.Clamp(origin+pos.Y-start.Y,0,canvas.Height-row.Height);
                ((TranslateTransform)row.RenderTransform).Y=top-origin;
                // Compare the moving edge to each neighbour's midpoint, including unequal groups.
                int target=index;
                for(int i=index+1;i<rows.Length;i++)
                    if(top+row.Height>=Canvas.GetTop(rows[i])+rows[i].Height/2)target=i;
                for(int i=index-1;i>=0;i--)
                    if(top<=Canvas.GetTop(rows[i])+rows[i].Height/2)target=i;
                Canvas.SetTop(marker,Canvas.GetTop(rows[target])+(target>index?rows[target].Height-row.Height:0));
                if(slot==target)return;
                slot=target;
                for(int i=0;i<rows.Length;i++){
                    if(i==index)continue;
                    int shift=i>index&&i<=slot?-1:i<index&&i>=slot?1:0;
                    var transform=(TranslateTransform)canvas.Children[i].RenderTransform;
                    transform.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(shift*row.Height,TimeSpan.FromMilliseconds(105)));
                }
            }
            timer.Tick+=(_,_)=>{
                if(panelScroll is not {} scroll||test)return;
                double y=Mouse.GetPosition(scroll).Y;
                if(y<28)scroll.ScrollToVerticalOffset(scroll.VerticalOffset-7);
                else if(y>scroll.ActualHeight-28)scroll.ScrollToVerticalOffset(scroll.VerticalOffset+7);
                else return;
                Preview();
            };
            handle.PreviewMouseLeftButtonDown+=(_,e)=>{
                e.Handled=true;handle.Focus();
                start=Pointer();
                if(handle.CaptureMouse())cancelDrag=()=>Finish(false);
            };
            // ButtonBase marks captured left-button moves handled before instance handlers run.
            handle.AddHandler(Mouse.MouseMoveEvent,new MouseEventHandler((_,e)=>{
                if(!handle.IsMouseCaptured)return;
                var delta=Pointer()-start;
                if(!active){
                    if(Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance&&Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance)return;
                    active=true;timer.Start();
                    // The shared panel brush is translucent. Keep passing rows out of the drag preview.
                    var color=B("sheet").Color;
                    color.A=255;
                    row.Background=new SolidColorBrush(color);
                    row.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=10,ShadowDepth=3,Opacity=.22};
                    Panel.SetZIndex(row,2);Panel.SetZIndex(marker,3);canvas.Children.Add(marker);
                }
                Preview();
            }),handledEventsToo:true);
            handle.PreviewMouseLeftButtonUp+=(_,e)=>{if(handle.IsMouseCaptured){Finish(true);e.Handled=true;}};
            handle.LostMouseCapture+=(_,_)=>cancelDrag?.Invoke();
        }
        return canvas;
    }
}
