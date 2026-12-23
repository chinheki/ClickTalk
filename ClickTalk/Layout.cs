using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Shapes;
using System.Windows.Automation;
using System.Collections.Generic;
using System.Windows.Controls.Primitives;
namespace ClickTalk;
sealed partial class Home:Window{
    const string ink="#152D3A", teal="#007462", muted="#516774", mint="#DDF5EA", line="#DAE4E5", tint="#F4F8F8", paper="#FFFFFF", orange="#B34418";
    static SolidColorBrush B(string code){var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(code));brush.Freeze();return brush;}
    static TextBlock T(string s,double size=14,string color=ink,bool bold=false,double bottom=0)=>new(){
        Text=s,TextWrapping=TextWrapping.Wrap,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Foreground=B(color),
        Margin=new Thickness(0,0,0,bottom),VerticalAlignment=VerticalAlignment.Center,LineHeight=size*1.52};
    static StackPanel V(params UIElement[] items){StackPanel p=new();foreach(var i in items)p.Children.Add(i);return p;}
    static StackPanel H(params UIElement[] items){var p=V(items);p.Orientation=Orientation.Horizontal;return p;}
    static Border Box(UIElement content,string color=paper,double pad=18,double bottom=12,bool edge=true,double radius=14)=>new(){
        Background=B(color),CornerRadius=new CornerRadius(radius),Padding=new Thickness(pad),Margin=new Thickness(0,0,0,bottom),Child=content,
        BorderThickness=new Thickness(edge?1:0),BorderBrush=B(line)};
    static Grid Pair(UIElement a,UIElement b,int width=0,double gap=16){
        Grid g=new();
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=width==0?new GridLength(1,GridUnitType.Star):new GridLength(width)});
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(gap)});g.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(b,2);g.Children.Add(a);g.Children.Add(b);return g;
    }
    static ControlTemplate template=(ControlTemplate)XamlReader.Parse("""
    <ControlTemplate TargetType="Button" xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
      <Border x:Name="face" CornerRadius="10" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" Padding="{TemplateBinding Padding}">
        <ContentPresenter HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="Center" />
      </Border>
      <ControlTemplate.Triggers>
        <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="face" Property="BorderBrush" Value="#39AE91"/><Setter TargetName="face" Property="Opacity" Value=".87"/></Trigger>
        <Trigger Property="IsPressed" Value="True"><Setter TargetName="face" Property="Opacity" Value=".68"/></Trigger>
        <Trigger Property="IsEnabled" Value="False"><Setter TargetName="face" Property="Opacity" Value=".55"/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate>
    """);
    static Button Btn(object title,Action action,bool primary=false,bool stretch=false){
        Button b=new(){Content=title,Cursor=Cursors.Hand,Template=template,Background=B(primary?teal:paper),Foreground=B(primary?paper:teal),
            BorderBrush=B(primary?teal:line),BorderThickness=new Thickness(1),Padding=new Thickness(15,9,15,9),MinHeight=39,
            FontSize=16,FontWeight=FontWeights.SemiBold,HorizontalAlignment=stretch?HorizontalAlignment.Stretch:HorizontalAlignment.Left,Margin=new Thickness(0,0,stretch?0:8,0)};
        b.Click+=(_,_)=>action();return b;
    }
    static TextBlock Center(string s,int n,string color,bool bold=false){
        var t=T(s,n,color,bold);t.TextAlignment=TextAlignment.Center;return t;
    }
    static TextBlock Glyph(string code,double size,string color){
        var t=T(code,size,color);t.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");t.LineHeight=size+3;t.Width=size+10;return t;
    }
    static readonly Dictionary<string,(int x,int y,int d)> Spots=new(){
        ["语音"]=(419,124,73),["上"]=(357,219,55),["下"]=(357,358,55),["左"]=(282,286,55),["右"]=(434,286,55),
        ["确认"]=(357,286,94),["返回"]=(304,448,83),["主页"]=(304,540,83),["菜单"]=(304,634,83),
        ["音量＋"]=(410,448,83),["音量－"]=(410,540,83),["TV"]=(410,634,83)};
    UIElement Photo(double height,string model,string selected="",bool clickable=false){
        var bmp=new BitmapImage(new Uri("pack://application:,,,/assets/"+(model=="RC003"?"RC003":"RC001")+"-remote-photo.png"));
        Canvas c=new(){Width=505,Height=1070,ClipToBounds=true};
        var img=new Image{Source=bmp,Width=716,Stretch=Stretch.Uniform};
        RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.HighQuality);Canvas.SetLeft(img,-105);c.Children.Add(img);
        foreach(var (key,pos) in Spots){
            bool hot=selected=="配对"?key is "主页" or "菜单":selected==key;
            if(!hot&&!clickable)continue;
            var ring=new Ellipse{Stroke=B(hot?"#FF852F":"#01000000"),Fill=B(hot?"#25FF852F":"#01000000"),StrokeThickness=hot?11:0,
                Width=pos.d+15,Height=pos.d+15};
            Canvas.SetLeft(ring,pos.x-105-ring.Width/2);Canvas.SetTop(ring,pos.y-ring.Height/2);
            if(clickable){
                ring.Cursor=Cursors.Hand;ring.ToolTip=key;
                ring.MouseEnter+=(_,_)=>{ring.StrokeThickness=9;ring.Stroke=B("#42D5B4");};
                ring.MouseLeave+=(_,_)=>{ring.StrokeThickness=hot?11:0;ring.Stroke=B("#FF852F");};
                ring.MouseLeftButtonDown+=(_,_)=>SelectKey(key);
            }
            c.Children.Add(ring);
        }
        return new Viewbox{Child=c,Height=height,HorizontalAlignment=HorizontalAlignment.Center};
    }
    readonly StackPanel main=new(), nav=new(),devices=new();
    readonly ScrollViewer scroll=new(){HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    readonly TextBlock state=T("正在检查蓝牙…",13,teal,true),detail=T("",13,muted),summary=T("",13,teal,true),note=T("",14,muted),
        keyInfo=T("按一下遥控器方向键试试",14,teal,true),message=T("试说结果",14,muted),scanMsg=T("",13,muted);
    readonly TextBox result=new(){IsReadOnly=true,MinHeight=66,MaxHeight=145,Padding=new Thickness(10),BorderBrush=B(line),Background=B(tint),TextWrapping=TextWrapping.Wrap,
        FontSize=19,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    int page;
    static void Detach(params FrameworkElement[] es){foreach(var e in es)if(e.Parent is Panel p)p.Children.Remove(e);else if(e.Parent is Border b)b.Child=null;}
    readonly DockPanel top=new();
    void Layout(){
        Title="轻按   ·   小米遥控器";FontFamily=new FontFamily("Microsoft YaHei UI, Segoe UI");FontSize=16;
        Width=Math.Min(608,SystemParameters.WorkArea.Width);Height=Math.Min(602,SystemParameters.WorkArea.Height);
        MinWidth=Math.Min(540,Width);MinHeight=Math.Min(490,Height);Background=B(paper);WindowStartupLocation=WindowStartupLocation.CenterScreen;
        UseLayoutRounding=true;
        var body=new DockPanel{Margin=new Thickness(26,18,22,16)};
        top.Margin=new Thickness(0,0,4,16);DockPanel.SetDock(top,Dock.Top);body.Children.Add(top);
        note.Margin=new Thickness(0,5,0,0);note.Visibility=Visibility.Collapsed;System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty,typeof(TextBlock)).AddValueChanged(note,(_,_)=>note.Visibility=note.Text.Length==0?Visibility.Collapsed:Visibility.Visible);DockPanel.SetDock(note,Dock.Bottom);body.Children.Add(note);
        main.Margin=new Thickness(0,0,4,0);scroll.Content=main;body.Children.Add(scroll);
        Content=body;
        pairButton.HorizontalAlignment=HorizontalAlignment.Stretch;pairButton.Margin=new Thickness(0);pairButton.Click+=(_,_)=>Go(link?.Online==true?1:0);
        voiceButton.Click+=(_,_)=>SetVoice();
        summary.FontSize=16;summary.LineHeight=26;
    }
    void Go(int n){
        if(n!=1)StopSearch();
        page=n;top.Children.Clear();main.Children.Clear();scroll.ScrollToTop();
        Detach(message,result,keyInfo,scanMsg,devices,summary,voiceButton);
        var more=Btn("•••",Menu);more.ToolTip="更多设置";more.Margin=new Thickness(0);
        DockPanel.SetDock(more,Dock.Right);top.Children.Add(more);
        var back=Btn("‹  返回",()=>Go(5));back.BorderThickness=new Thickness(0);back.Padding=new Thickness(2,3,12,3);
        if(n!=5){DockPanel.SetDock(back,Dock.Left);top.Children.Add(back);}
        top.Children.Add(summary);
        note.Text="";
        switch(n){case 0:Models();break;case 1:Pairing();break;case 2:Speech();break;case 3:Keys();break;case 5:Dashboard();break;case 6:Appearance();break;default:Help();break;}
        Update();
    }
    void Menu(){
        var m=new ContextMenu{FontSize=16,Placement=PlacementMode.MousePoint};
        void Item(string text,Action action){var i=new MenuItem{Header=text,Padding=new Thickness(10,7,12,7)};i.Click+=(_,_)=>action();m.Items.Add(i);}
        Item("重新检测",()=>Refresh(true));Item("选择遥控器",()=>Go(0));Item("语音设置",()=>Go(2));Item("浮窗外观",()=>Go(6));
        Item("遇到问题",()=>Go(4));Item(FeedbackLabel,OpenFeedback);
        if(!Installed())Item("安装到此电脑",Install);
        Item("关于与许可",About);Item("退出轻按",ExitApp);m.IsOpen=true;
    }
    void Add(params UIElement[] elements){foreach(var e in elements)main.Children.Add(e);}
    void Head(string title,string subtitle)=>Add(T(title,25,ink,true,5),T(subtitle,16,muted,false,14));
    void Models(){
        Add(T("哪一款和你的一样？",26,ink,true,14));
        Button Card(string m,string title,string tip){
            bool chosen=cfg.Model==m;
            var c=V(Center(chosen?"已选择  ·  "+m:m,13,teal,true),Photo(194,m),Center(title,18,ink,true),Center(tip,14,muted),T(" ",3));
            var b=Btn(c,()=>Choose(m),false,true);b.Padding=new Thickness(10,14,10,16);
            b.BorderBrush=B(chosen?teal:line);b.BorderThickness=new Thickness(chosen?2:1);AutomationProperties.SetName(b,title);return b;
        }
        Add(Pair(Card("RC001","小米蓝牙遥控器 2","黑色按键  ·  两节 7 号电池"),Card("RC003","小米蓝牙遥控器 2 Pro","浅色按键  ·  USB-C 充电")),T(" ",10),
            Btn("不知道型号，帮我自动查找",()=>Choose("auto"),false,true),T(" ",6),
            T("仅红外遥控器无法通过蓝牙配对。",13,muted));
    }
    public void RenderPreview(string path){
        for(int i=0;i<7;i++){
            Go(i);
            var el=(FrameworkElement)Content;
            el.Width=542;el.Height=516;el.Measure(new Size(590,550));el.Arrange(new Rect(0,0,590,550));el.UpdateLayout();
            System.IO.File.AppendAllText(System.IO.Path.Combine(path,"layout.txt"),$"{i} body {el.RenderSize} main {main.RenderSize} viewport {scroll.ViewportWidth}x{scroll.ViewportHeight}\n");
            var bitmap=new RenderTargetBitmap(1180,1100,192,192,PixelFormats.Pbgra32);
            var dv=new DrawingVisual();
            using(var dc=dv.RenderOpen()){dc.DrawRectangle(B(paper),null,new Rect(0,0,590,550));dc.DrawRectangle(new VisualBrush(el){Stretch=Stretch.None,AlignmentX=AlignmentX.Center,AlignmentY=AlignmentY.Center,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,590,550)},null,new Rect(0,0,590,550));}
            bitmap.Render(dv);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using var output=System.IO.File.Create(System.IO.Path.Combine(path,i+".png"));png.Save(output);
        }
    }
    void Choose(string m){cfg.Model=m;Save();Go(1);Refresh(false);}
}

