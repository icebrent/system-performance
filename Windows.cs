using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Forms=System.Windows.Forms;
using static Design;

partial class MainWindow {
    Window? side;
    ScrollViewer? panelScroll;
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
        double scale=VisualTreeHelper.GetDpi(this).DpiScaleX;
        opt=opt.BarMode?opt with{BarX=Left,BarY=Top,BarScale=scale}:opt with{X=Left,Y=Top,DashboardScale=scale};
        Save("settings.json",opt);
    }
    void RestorePosition(){
        var area=WorkArea();
        double x=opt.BarMode?opt.BarX:opt.X,y=opt.BarMode?opt.BarY:opt.Y;
        double scale=opt.BarMode?opt.BarScale:opt.DashboardScale;
        var dpi=VisualTreeHelper.GetDpi(this);
        double ratio=scale>0?scale/dpi.DpiScaleX:1;
        Left=x==-1e5?area.Right-Width-24:x*ratio;
        Top=y==-1e5?area.Top+44:y*ratio;
        ClampPosition();
    }
    void Restore(){
        Show();WindowState=WindowState.Normal;Activate();ClampPosition();UpdateView();
        if(quotaTimer.IsEnabled&&(codex.Limits.Updated==null||DateTime.UtcNow-codex.Limits.Updated>TimeSpan.FromMinutes(2)))
            _=RefreshCodex();
    }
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
        if(panelName!=name)panelScroll=null;
        panelName=name;
        if(side==null){
            side=new Window{Owner=this,ShowInTaskbar=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                AllowsTransparency=true,Background=Brushes.Transparent,FontFamily=FontFamily,UseLayoutRounding=true,
                ShowActivated=!test};
            side.PreviewKeyDown+=Escape;
            side.DpiChanged+=(_,_)=>Dispatcher.InvokeAsync(PlacePanel);
            side.Closed+=(_,_)=>{cancelDrag?.Invoke();side=null;panelScroll=null;handles.Clear();panelName=null;selected=null;updates.Clear();};
            side.Deactivated+=(_,_)=>{if(settingsOpen)Dispatcher.InvokeAsync(()=>{if(settingsOpen&&side?.IsActive==false)ClosePanel();});};
        }
        RenderPanel();
        side.Show();
        PlacePanel();
        if(!test)side.Activate();
    }
    void RenderPanel(){
        if(side==null)return;
        cancelDrag?.Invoke();
        updates.Clear();
        handles.Clear();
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
        double offset=panelScroll?.VerticalOffset??0;
        panelScroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden};
        panelScroll.ScrollToVerticalOffset(offset);
        frame.Children.Add(panelScroll);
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
        var bounds=PanelBounds(area,new(Left,Top,Width,Height),new(w,h),opt.BarMode);
        side.Width=bounds.Width;side.Height=bounds.Height;
        // Translate through device pixels while the owned HWND is still on the previous screen.
        double scale=VisualTreeHelper.GetDpi(this).DpiScaleX/VisualTreeHelper.GetDpi(side).DpiScaleX;
        side.Left=bounds.Left*scale;
        side.Top=bounds.Top*scale;
    }
    static Rect PanelBounds(Rect area,Rect owner,Size desired,bool bar){
        double w=Math.Min(desired.Width,area.Width),h=Math.Min(desired.Height,area.Height);
        double x=owner.Left,y=owner.Top;
        double left=owner.Left-area.Left-8,right=area.Right-owner.Right-8;
        double above=owner.Top-area.Top-8,below=area.Bottom-owner.Bottom-8;
        if(bar||Math.Max(left,right)<w&&Math.Max(above,below)>=h){
            h=Math.Min(h,Math.Max(100,Math.Max(above,below)));
            y=above>below?owner.Top-h-8:owner.Bottom+8;
        }else x=left>=w||left>right?owner.Left-w-8:owner.Right+8;
        return new(Math.Clamp(x,area.Left,area.Right-w),Math.Clamp(y,area.Top,area.Bottom-h),w,h);
    }
}
