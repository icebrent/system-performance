using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Forms=System.Windows.Forms;
using static Design;

partial class MainWindow {
    Window? side;
    string? panelName;
    Rect WorkArea(){
        var dpi=VisualTreeHelper.GetDpi(this);
        if(!double.IsFinite(Left)||!double.IsFinite(Top))return SystemParameters.WorkArea;
        var bounds=Forms.Screen.FromPoint(new((int)((Left+12)*dpi.DpiScaleX),(int)((Top+12)*dpi.DpiScaleY))).WorkingArea;
        return new(bounds.Left/dpi.DpiScaleX,bounds.Top/dpi.DpiScaleY,bounds.Width/dpi.DpiScaleX,bounds.Height/dpi.DpiScaleY);
    }
    void ClampPosition(){
        var area=WorkArea();
        Left=Math.Clamp(Left,area.Left,Math.Max(area.Left,area.Right-Width));
        Top=Math.Clamp(Top,area.Top,Math.Max(area.Top,area.Bottom-Height));
        PlacePanel();
    }
    void Remember(){
        opt=opt.BarMode?opt with{BarX=Left,BarY=Top}:opt with{X=Left,Y=Top};
        Save("settings.json",opt);
    }
    void RestorePosition(){
        var area=WorkArea();
        double x=opt.BarMode?opt.BarX:opt.X,y=opt.BarMode?opt.BarY:opt.Y;
        Left=x==-1e5?area.Right-Width-24:x;
        Top=y==-1e5?area.Top+44:y;
        ClampPosition();
    }
    void Restore(){Show();WindowState=WindowState.Normal;Activate();ClampPosition();}
    void ToggleCompact(){
        Remember();
        opt=opt with{BarMode=!opt.BarMode};
        RenderResident();
        RestorePosition();
        RenderResident();
        ClampPosition();
        Remember();
    }
    void Escape(object sender,KeyEventArgs e){
        if(e.Key!=Key.Escape)return;
        if(cancelDrag!=null)cancelDrag();else ClosePanel();
        e.Handled=true;
    }
    void ChangePage(bool sensors){
        opt=opt with{Sensors=sensors};
        OpenPanel(sensors?"Sensors":"Memory");
    }
    void ClosePanel(){
        side?.Close();
    }
    void OpenPanel(string name){
        if(name is "Edit Metrics" or "Preferences")selected=null;
        panelName=name;
        if(side==null){
            side=new Window{Owner=this,ShowInTaskbar=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                AllowsTransparency=true,Background=Brushes.Transparent,FontFamily=FontFamily,UseLayoutRounding=true,
                ShowActivated=!test};
            side.PreviewKeyDown+=Escape;
            side.Closed+=(_,_)=>{cancelDrag?.Invoke();side=null;panelName=null;selected=null;updates.Clear();};
            side.Deactivated+=(_,_)=>{if(settingsOpen)Dispatcher.InvokeAsync(()=>{if(settingsOpen&&side?.IsActive==false)ClosePanel();});};
        }
        RenderPanel();
        side.Show();
        if(!test)side.Activate();
    }
    void RenderPanel(){
        if(side==null)return;
        cancelDrag?.Invoke();
        updates.Clear();
        side.Title=panelName!;
        side.Topmost=Topmost;
        side.Opacity=Opacity;
        var body=Stack();
        if(settingsOpen)body=Preferences();
        else if(panelName=="Codex")body=CodexPage();
        else if(panelName=="Edit Metrics")body=Editor();
        else {
            var tabs=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
            tabs.Children.Add(Btn("Memory","Memory",()=>{selected=null;ChangePage(false);},!opt.Sensors));
            tabs.Children.Add(Btn("Sensors","Sensors",()=>{selected=null;ChangePage(true);},opt.Sensors));
            body.Children.Add(tabs);
            if(opt.Sensors)Sensors(body);else MemoryPage(body);
        }
        var head=Row(Text(selected==null?panelName!:Catalog.All[selected].Name,14,"text",true),IconButton(Cross,settingsOpen?"Close preferences":"Close panel",ClosePanel),28);
        var frame=new DockPanel();
        DockPanel.SetDock(head,Dock.Top);
        frame.Children.Add(head);
        frame.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden});
        side.Content=new Border{Child=frame,Padding=new(14),Background=B("bg"),BorderThickness=new(1),
            BorderBrush=B("line"),CornerRadius=new(20)};
        UpdateView();
        PlacePanel();
    }
    void PlacePanel(){
        if(side==null||!double.IsFinite(Left))return;
        var area=WorkArea();
        double w=Math.Min(area.Width,settingsOpen?246:panelName=="Edit Metrics"?300:378);
        double h=Math.Min(area.Height,settingsOpen?228:panelName=="Edit Metrics"?130+Catalog.All.Count*36:676);
        double x=Left,y=Top;
        if(opt.BarMode){
            double above=Top-area.Top-8,below=area.Bottom-Top-Height-8;
            h=Math.Min(h,Math.Max(100,Math.Max(above,below)));
            y=above>below?Top-h-8:Top+Height+8;
        }else x=Left-area.Left>=w+8?Left-w-8:Left+Width+8;
        side.Width=w;side.Height=h;
        side.Left=Math.Clamp(x,area.Left,Math.Max(area.Left,area.Right-w));
        side.Top=Math.Clamp(y,area.Top,Math.Max(area.Top,area.Bottom-h));
    }
}
