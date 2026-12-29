using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

partial class MainWindow {
    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr hwnd);

    ContextMenu CreateTrayMenu(){
        var menu=(ContextMenu)Application.LoadComponent(new Uri("/SystemPerformance;component/TrayMenu.xaml",UriKind.Relative));
        var colors=Design.Data.GetProperty("trayMenu").GetProperty(opt.Light?"light":"dark");
        SolidColorBrush Brush(string key)=>new((Color)ColorConverter.ConvertFromString(colors.GetProperty(key).GetString()!));
        static double Size(string key)=>Design.Size("trayMenu",key);
        menu.FontSize=Size("fontSize");
        menu.Background=Brush("bg");
        menu.Foreground=Brush("text");
        menu.Resources["Divider"]=Brush("divider");
        menu.Resources["Hover"]=Brush("hover");
        menu.Resources["Radius"]=new CornerRadius(Size("radius"));
        menu.Resources["PanelPadding"]=new Thickness(0,Size("paddingY"),0,Size("paddingY"));
        menu.Resources["RowPadding"]=new Thickness(Size("paddingX"),0,Size("paddingX"),0);
        menu.Resources["RowHeight"]=Size("rowHeight");
        menu.Resources["DividerMargin"]=new Thickness(0,Size("dividerGap"),0,Size("dividerGap"));
        var toggle=(MenuItem)menu.Items[0];
        var mode=(MenuItem)menu.Items[1];
        var quit=(MenuItem)menu.Items[3];
        if(quotaTimer.IsEnabled){
            var refresh=new MenuItem{Header="Refresh Codex",IsEnabled=!codex.Busy};
            refresh.Click+=async(_,_)=>await RefreshCodex();
            menu.Items.Insert(2,refresh);
        }
        toggle.Click+=(_,_)=>{if(IsVisible && WindowState!=WindowState.Minimized)Hide();else Restore();};
        mode.Header=opt.BarMode?"Switch to Dashboard":"Switch to Status Bar";
        mode.Click+=(_,_)=>{ToggleCompact();Restore();};
        quit.Click+=(_,_)=>Close();
        // The main window can be hidden. Give the popup foreground ownership for outside clicks.
        menu.Opened+=(_,_)=>{
            if(PresentationSource.FromVisual(menu) is HwndSource source)SetForegroundWindow(source.Handle);
        };
        return menu;
    }
}
