using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls.Primitives;
using static Design;

partial class MainWindow {
    bool settingsOpen;
    Grid surface=null!;
    Button settingsButton=null!;
    const string Cross="M5,5 L19,19 M5,19 L19,5";
    const string Sun="M17,12 A5,5 0 1 1 7,12 A5,5 0 1 1 17,12 M12,1 V4 M12,20 V23 M1,12 H4 M20,12 H23 M4,4 L6,6 M18,18 L20,20 M4,20 L6,18 M18,6 L20,4";
    const string Moon="M20.8,14 A9,9 0 0 1 10,3.2 A8,8 0 0 0 20.8,14 Z";
    const string Settings="M3,7 H7 M13,7 H21 M3,17 H11 M17,17 H21 M13,7 A3,3 0 1 1 7,7 A3,3 0 1 1 13,7 M17,17 A3,3 0 1 1 11,17 A3,3 0 1 1 17,17";
    static Button IconButton(string data,string name,Action action){
        var b=Btn("",name,action);
        b.Width=Size("size","actionWidth");
        b.Height=Size("size","actionHeight");
        b.Margin=new(2,0,0,0);
        b.Padding=new(0);
        var glyph=new System.Windows.Shapes.Path{
            Data=Geometry.Parse(data),Stroke=B("text"),StrokeThickness=1.8,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
            StrokeLineJoin=PenLineJoin.Round,Width=24,Height=24,Stretch=Stretch.None
        };
        b.Content=new Viewbox{Width=15,Height=15,Child=glyph};
        return b;
    }
    StackPanel Toolbar(){
        var a=Inline();
        void Add(string path,string title,Action run)=>a.Children.Add(IconButton(path,title,run));
        if(opt.Compact)Add("M3,7 H21 L17,3 M21,17 H3 L7,21","Switch tabs",()=>ChangePage(!opt.Sensors));
        Add(opt.Compact?"M3,9 V3 H9 M15,3 H21 V9 M21,15 V21 H15 M9,21 H3 V15":
            "M3,9 H9 V3 M15,3 V9 H21 M21,15 H15 V21 M9,21 V15 H3",opt.Compact?"Expand window":"Switch to mini mode",ToggleCompact);
        Add(opt.Light?Moon:Sun,opt.Light?"Switch to dark theme":"Switch to light theme",()=>{
            opt=opt with{Light=!opt.Light,SystemTheme=false};Build();
        });
        settingsButton=IconButton(Settings,"Preferences",ToggleSettings);
        a.Children.Add(settingsButton);
        Add("M4,12 H20","Minimize to system tray",Hide);
        Add(Cross,"Quit application",Close);
        return a;
    }
    void ToggleSettings(){
        if(settingsOpen){
            surface.Children.RemoveAt(1);
            surface.Children[0].IsEnabled=true;
            surface.Children[0].Visibility=Visibility.Visible;
            settingsOpen=false;
            Height=NormalHeight();
            settingsButton.Focus();
            return;
        }
        settingsOpen=true;
        var mask=new Grid{Background=Brushes.Transparent};
        mask.MouseLeftButtonDown+=(_,e)=>{if(e.OriginalSource==mask){ToggleSettings();e.Handled=true;}};
        var dismiss=IconButton(Cross,"Close preferences",ToggleSettings);
        var list=Stack(Row(Text("Preferences",14,"text",true),dismiss,26));
        void Switch(string label,Func<bool> read,Action change){
            var knob=new Border{Width=12,Height=12,CornerRadius=new(6),Margin=new(3)};
            var track=new Border{Width=32,Height=18,CornerRadius=new(9),Child=knob};
            void Paint(){
                bool on=read();
                track.Background=B(on?"green":"line");
                knob.Background=B(on?"bg":"muted");
                knob.HorizontalAlignment=on?HorizontalAlignment.Right:HorizontalAlignment.Left;
                System.Windows.Automation.AutomationProperties.SetItemStatus(track,on?"On":"Off");
            }
            Paint();
            var b=Btn("",label,()=>{change();Paint();});
            b.Height=36;b.Padding=new(0);
            b.Content=Row(Text(label),track,36);
            ((Grid)b.Content).Width=190;
            list.Children.Add(b);
        }
        Switch("Always on top",()=>opt.Pin,()=>{opt=opt with{Pin=!opt.Pin};Topmost=opt.Pin;});
        Switch("System theme",()=>opt.SystemTheme,()=>{
            opt=opt with{SystemTheme=!opt.SystemTheme};
            if(opt.SystemTheme)ApplySystemTheme(SystemLight(opt.Light));
        });
        Switch("90% opacity",()=>opt.Translucent,()=>{
            opt=opt with{Translucent=!opt.Translucent};if(!test)Opacity=opt.Translucent?0.90:1;
        });
        list.Children.Add(new Border{Height=1,Background=B("line"),Margin=new(0,4,0,6)});
        if(CurrentPackage==null&&!helper.Active)
            list.Children.Add(Btn("Enable CPU temperature  ↗","Allow administrator access for this session",()=>{ToggleSettings();_ = helper.Start();},true));
        else list.Children.Add(Row(Text("CPU temperature"),Text(CurrentPackage==null?"Connecting…":"Enabled",12,"green"),28));
        var sheetColor=B("sheet").Color;
        sheetColor.A=255;
        var card=new Border{Background=new SolidColorBrush(sheetColor),BorderBrush=B("line"),BorderThickness=new(1),
            CornerRadius=new(Size("radius","card")),Padding=new(14,10,14,12),
            HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,
            Margin=new(0,5,0,0),Child=list,Width=opt.Compact?246:224,
            Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=16,ShadowDepth=4,Opacity=0.24}};
        KeyboardNavigation.SetTabNavigation(card,KeyboardNavigationMode.Cycle);
        mask.Children.Add(card);
        if(opt.Compact){
            Height=Math.Min(256,SystemParameters.WorkArea.Height);
            surface.Children[0].Visibility=Visibility.Hidden;
        }
        ClampPosition();
        surface.Children[0].IsEnabled=false;
        surface.Children.Add(mask);
        dismiss.Focus();
    }
    double NormalHeight()=>Math.Min(SystemParameters.WorkArea.Height,opt.Compact?(opt.Sensors?199:136):676);
}
