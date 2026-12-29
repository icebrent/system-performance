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
    static string[] MovePin(string[] original,int from,int to){
        var list=original.ToList();
        list.RemoveAt(from);list.Insert(to,original[from]);
        return list.ToArray();
    }
    StackPanel Editor(){
        const int step=36;
        var original=Pins;
        var canvas=new Canvas{Height=original.Length*step};
        var list=Stack(Row(Text("Pinned Metrics",12,"blue",true),Text("Drag to reorder",11,"muted"),32),canvas);
        void Change(string[] pins){SetPins(pins);RenderPanel();}
        foreach(var id in original){
            int index=Array.IndexOf(original,id);
            var metric=Catalog.All[id];
            var handle=Btn("","Reorder "+metric.Name+" · Alt + Up / Down",()=>{},false,28);
            handle.Cursor=Cursors.SizeNS;
            var dots=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Rows=3,Width=12,Height=18};
            for(int i=0;i<6;i++)dots.Children.Add(new System.Windows.Shapes.Ellipse{Fill=B("muted"),Width=3,Height=3});
            handle.Content=dots;
            var remove=Btn("−","Unpin "+metric.Name,()=>Change(original.Where(x=>x!=id).ToArray()),false,32);
            var row=new Border{Width=266,Height=34,Background=B("bg"),CornerRadius=new(8),
                Child=Row(Inline(handle,Text("  "+metric.Name)),remove,34),RenderTransform=new TranslateTransform()};
            canvas.Children.Add(row);Canvas.SetTop(row,index*step);
            handle.PreviewKeyDown+=(_,e)=>{
                var key=e.Key==Key.System?e.SystemKey:e.Key;
                if(Keyboard.Modifiers!=ModifierKeys.Alt||key is not (Key.Up or Key.Down)||cancelDrag!=null)return;
                e.Handled=true;
                int target=Math.Clamp(index+(key==Key.Up?-1:1),0,original.Length-1);
                Change(MovePin(original,index,target));
                side!.UpdateLayout();
                var next=(StackPanel)((ScrollViewer)((DockPanel)((Border)side.Content).Child).Children[1]).Content;
                var moved=(Border)((Canvas)next.Children[1]).Children[target];
                ((StackPanel)((Grid)moved.Child).Children[0]).Children[0].Focus();
            };
            Point start=default;
            int slot=index;
            bool active=false;
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(24)};
            var marker=new Border{Background=B("blue"),Height=2,Width=266,IsHitTestVisible=false};
            void Finish(bool commit){
                cancelDrag=null;
                timer.Stop();
                handle.ReleaseMouseCapture();
                canvas.Children.Remove(marker);
                row.Effect=null;row.Background=B("bg");Panel.SetZIndex(row,0);
                foreach(Border item in canvas.Children)item.RenderTransform=new TranslateTransform();
                if(active&&commit&&slot!=index)Change(MovePin(original,index,slot));
                active=false;slot=index;
            }
            void Preview(){
                var pos=Mouse.GetPosition(canvas);
                double dy=Math.Clamp(pos.Y-start.Y,-index*step,(original.Length-1-index)*step);
                ((TranslateTransform)row.RenderTransform).Y=dy;
                int target=index+(int)Math.Round(dy/step);
                Canvas.SetTop(marker,target*step);
                if(slot==target)return;
                slot=target;
                for(int i=0;i<original.Length;i++){
                    if(i==index)continue;
                    int shift=i>index&&i<=slot?-1:i<index&&i>=slot?1:0;
                    var transform=(TranslateTransform)canvas.Children[i].RenderTransform;
                    transform.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(shift*step,TimeSpan.FromMilliseconds(105)));
                }
            }
            timer.Tick+=(_,_)=>{
                if(side==null)return;
                var scroll=(ScrollViewer)((DockPanel)((Border)side.Content).Child).Children[1];
                double y=Mouse.GetPosition(scroll).Y;
                if(y<28)scroll.ScrollToVerticalOffset(scroll.VerticalOffset-7);
                else if(y>scroll.ActualHeight-28)scroll.ScrollToVerticalOffset(scroll.VerticalOffset+7);
                else return;
                Preview();
            };
            handle.PreviewMouseLeftButtonDown+=(_,e)=>{
                e.Handled=true;handle.Focus();
                start=e.GetPosition(canvas);
                if(handle.CaptureMouse())cancelDrag=()=>Finish(false);
            };
            handle.MouseMove+=(_,e)=>{
                if(!handle.IsMouseCaptured)return;
                var delta=e.GetPosition(canvas)-start;
                if(!active){
                    if(Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance&&Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance)return;
                    active=true;timer.Start();row.Background=B("panel");
                    row.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=10,ShadowDepth=3,Opacity=.22};
                    Panel.SetZIndex(row,2);Panel.SetZIndex(marker,3);canvas.Children.Add(marker);
                }
                Preview();
            };
            handle.PreviewMouseLeftButtonUp+=(_,e)=>{if(handle.IsMouseCaptured){Finish(true);e.Handled=true;}};
            handle.LostMouseCapture+=(_,_)=>cancelDrag?.Invoke();
        }
        list.Children.Add(Row(Text("Available Metrics",12,"blue",true),Text("",11),34));
        foreach(var metric in Catalog.All.Values.Where(m=>!original.Contains(m.Id))){
            list.Children.Add(Row(Btn(metric.Name,"Inspect "+metric.Name,()=>Inspect(metric)),Inline(WatchAction(metric.Id),Btn("Pin","Pin "+metric.Name,()=>Change([..original,metric.Id]),true,40)),36));
        }
        return list;
    }
}
