using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
namespace ClickTalk;
sealed partial class Home {
    void PreviewOverlay(){
        if(link?.Recording==true||recognizing){note.Text="本次语音结束后再试显。";return;}
        meter??=new Meter(cfg);
        meter.Preview(hwnd);
    }
    void Appearance(){
        void Pick(Action change){
            change();Save();Go(6);
        }
        Button Sample(bool white){
            bool selected=cfg.WhitePanel==white;
            var caption=white?"半透明白底":"无底色";
            var wave=H();wave.Height=50;wave.HorizontalAlignment=HorizontalAlignment.Center;
            var fill=B(Meter.WaveInk);
            for(int i=0;i<39;i++)wave.Children.Add(new Rectangle{Width=4,Height=Meter.Example(i),Margin=new Thickness(1,0,1,0),
                RadiusX=2,RadiusY=2,Fill=fill,VerticalAlignment=VerticalAlignment.Center});
            var title=Center(cfg.EnglishOverlay?"Listening":"收音中",Meter.FontFor(cfg.OverlaySize),Meter.TextInk,true);
            title.FontWeight=FontWeights.Bold;title.LineHeight=title.FontSize*1.3;
            var surface=Box(V(wave,title),white?Meter.PanelFill:"#00000000",0,0,false,20);
            surface.Padding=new Thickness(15,7,15,9);
            var backdrop=new Border{Height=98,CornerRadius=new CornerRadius(7),
                Background=new LinearGradientBrush(Color.FromRgb(188,209,225),Color.FromRgb(237,223,197),24),
                Child=new Viewbox{Width=202,Height=89,Child=surface,Stretch=Stretch.Uniform}};
            var b=Btn(V(backdrop,T(" ",3),Center((selected?"✓  ":"")+caption,16,selected?teal:ink,selected)),
                ()=>Pick(()=>cfg.WhitePanel=white),false,true);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.BorderThickness=new Thickness(2);b.Padding=new Thickness(5);
            b.BorderBrush=B(selected?teal:line);b.Background=B(selected?mint:paper);
            AutomationProperties.SetName(b,caption);return b;
        }
        UniformGrid Choices(string[] names,int current,Action<int> apply){
            var grid=new UniformGrid{Columns=3,Margin=new Thickness(-4,0,-4,0)};
            for(int i=0;i<names.Length;i++){
                int index=i;
                var b=Btn(names[i],()=>Pick(()=>apply(index)),current==i,true);
                b.Padding=new Thickness(3);b.MinHeight=34;b.Margin=new Thickness(4,3,4,3);
                grid.Children.Add(b);
            }
            return grid;
        }
        var header=new DockPanel{Margin=new Thickness(0,0,0,9)};
        var test=Btn("屏幕试显",PreviewOverlay,true);test.Margin=new Thickness(0);
        DockPanel.SetDock(test,Dock.Right);header.Children.Add(test);header.Children.Add(T("浮窗外观",23,ink,true));
        Add(header,Pair(Sample(true),Sample(false),0,12),
            T(" ",6),T("提示文字大小",16,ink,true),
            Choices(new[]{"小","中","大"},cfg.OverlaySize,x=>cfg.OverlaySize=x),
            T(" ",5),T("出现位置",16,ink,true),
            Choices(new[]{"左上","顶部居中","右上","左侧居中","正中央","右侧居中","左下","底部居中","右下"},cfg.OverlayPlace,x=>cfg.OverlayPlace=x),
            T(" ",4),T("选择后自动保存，收音和模式提示共用此设置。",13,muted));
    }
}
