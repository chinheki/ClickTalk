using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;
namespace ClickTalk;

sealed class Meter:Window {
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]static extern IntPtr GetStyle(IntPtr h,int i);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")]static extern IntPtr SetStyle(IntPtr h,int i,IntPtr v);
    [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr order,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr h);
    const int Count=39;
    internal const string WaveInk="#B36EBD8D";
    readonly Rectangle[] bars=new Rectangle[Count];
    readonly double[] levels=new double[Count];
    readonly StackPanel wave=new(){Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Height=50};
    readonly TextBlock label=new(){Foreground=ColorOf(TextInk),FontSize=19,FontWeight=FontWeights.Bold,
        HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    readonly DispatcherTimer clock=new(){Interval=TimeSpan.FromMilliseconds(34)};
    readonly double[] bands=new double[Count];
    readonly float[] buffer=new float[512];
    readonly Options prefs=new();
    bool english=>prefs.EnglishOverlay;
    internal static int FontFor(int index)=>index switch{0=>15,2=>24,_=>19};
    internal const string PanelFill="#A6FFFFFF", TextInk="#21573C";
    bool preview;
    internal static double Example(int i)=>6+Math.Abs(32*Math.Sin(i*.243+.4)*Math.Cos(i*.475))+4*Math.Cos(i*.81);
    public void Preview(IntPtr foreground){
        Begin(foreground);preview=true;deadline=Environment.TickCount64+2400;Frame();
    }
    int used;
    public Meter(Options settings):this(){prefs=settings;}
    long deadline;
    bool listening;
    static SolidColorBrush ColorOf(string hex)=>new((Color)ColorConverter.ConvertFromString(hex));
    public Meter(){
        Width=304;Height=122;AllowsTransparency=true;WindowStyle=WindowStyle.None;Background=Brushes.Transparent;
        ShowActivated=false;ShowInTaskbar=false;Topmost=true;ResizeMode=ResizeMode.NoResize;
        Focusable=false;IsHitTestVisible=false;WindowStartupLocation=WindowStartupLocation.Manual;
        var v=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var fill=ColorOf(WaveInk);fill.Freeze();
        for(int i=0;i<Count;i++){
            bars[i]=new Rectangle{Width=4,Height=4,RadiusX=2,RadiusY=2,Margin=new Thickness(1,0,1,0),Fill=fill,VerticalAlignment=VerticalAlignment.Center};
            wave.Children.Add(bars[i]);
        }
        v.Children.Add(wave);v.Children.Add(label);
        Content=new Border{
            Background=ColorOf(PanelFill),CornerRadius=new CornerRadius(20),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Padding=new Thickness(15,7,15,9),Child=v};
        SourceInitialized+=(_,_)=>{
            var handle=new WindowInteropHelper(this).Handle;
            // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT
            SetStyle(handle,-20,new IntPtr(GetStyle(handle,-20).ToInt64()|0x080000A0L));
        };
        clock.Tick+=(_,_)=>Frame();
        Closed+=(_,_)=>clock.Stop();
    }
    public void ShowMode(IntPtr foreground,bool audioOnly){
        Begin(foreground,english?(audioOnly?"Microphone only":"Auto transcribe"):(audioOnly?"仅收音":"自动识别"));
    }
    public void Begin(IntPtr foreground,string? mode=null){
        wave.Visibility=mode==null?Visibility.Visible:Visibility.Collapsed;
        preview=false;
        label.FontSize=FontFor(prefs.OverlaySize);
        ((Border)Content).Background=prefs.WhitePanel?ColorOf(PanelFill):Brushes.Transparent;
        int pos=Math.Clamp(prefs.OverlayPlace,0,8);
        var monitor=Forms.Screen.FromHandle(foreground);
        var screen=pos==4?monitor.Bounds:monitor.WorkingArea;
        var h=new WindowInteropHelper(this).EnsureHandle();
        double scale=GetDpiForWindow(h)/96d;
        void Center(){
            int w=(int)Math.Round(Width*scale),ht=(int)Math.Round(Height*scale);
            int margin=(int)(scale*12);
            int Offset(int axis,int space)=>space<=2*margin?space/2:axis==0?margin:axis==2?space-margin:space/2;
            SetWindowPos(h,(IntPtr)(-1),screen.X+Offset(pos%3,screen.Width-w),screen.Y+Offset(pos/3,screen.Height-ht),w,ht,0x10);
        }
        Center();scale=GetDpiForWindow(h)/96d;Center();
        used=0;deadline=mode==null?0:Environment.TickCount64+1100;
        Array.Clear(bands);Array.Clear(levels);listening=mode==null;label.Text=mode??(english?"Listening":"收音中");
        Frame();Show();Center();clock.Start();
    }
    public void PushSamples(System.Collections.Generic.List<float> data,int begin,bool narrow){
        if(!listening)return;
        int n=narrow?256:512;
        for(int i=begin;i<data.Count;i++){
            buffer[used++]=data[i];
            if(used<n)continue;
            used=0;
            // Fixed frequency bins, with independent attack/release and no horizontal motion.
            for(int k=0;k<Count;k++){
                double hz=110*Math.Pow(narrow?32:52,k/(Count-1.0));
                double c=2*Math.Cos(2*Math.PI*hz/(narrow?8000:16000)),p=0,q=0;
                for(int j=0;j<n;j++){
                    double y=buffer[j]+c*p-q;q=p;p=y;
                }
                double db=10*Math.Log10(Math.Max(1e-12,(p*p+q*q-c*p*q)/(n*n)));
                bands[k]=Math.Max(bands[k],Math.Clamp((db+70)/45,0,1));
            }
        }
    }
    void Frame(){
        if(deadline>0&&Environment.TickCount64>=deadline){Stop();return;}
        for(int i=0;i<Count;i++){
            if(preview){
                bars[i].Height=4+Example(i)*(.70+.25*Math.Sin(Environment.TickCount64*.011+i*i*.14));
                continue;
            }
            levels[i]+=(bands[i]-levels[i])*(bands[i]>levels[i]?.85:.24);
            bands[i]=0;
            bars[i].Height=listening?4+44*levels[i]:deadline>0?4:4+7*(.5+.5*Math.Cos(Environment.TickCount64*.01));
        }
    }
    public void ShowProgress(string text,int ms=0){
        if(!IsVisible)return;
        wave.Visibility=Visibility.Collapsed;
        listening=false;label.Text=english?(text switch{"识别中…"=>"Transcribing…","请稍后再说"=>"Please try again","文字已保留在轻按"=>"Text saved in ClickTalk",_=>"Please speak again"}):text;deadline=ms>0?Environment.TickCount64+ms:0;Frame();
    }
    public static void Test(string path){
        var m=new Meter();
        IntPtr before=Buttons.GetForegroundWindow();
        m.Begin(before);
        m.bands[7]=1;m.Frame();m.Frame();
        Program.Assert(m.levels[7]>0&&m.levels[6]==0&&m.levels[8]==0,"stationary");
#if !LITE
        var f=Voice.Sample();
        for(int i=0;i<30;i++){
            m.PushSamples(new System.Collections.Generic.List<float>(f[(19000+i*512)..(19512+i*512)]),0,false);m.Frame();
        }
#endif
        m.UpdateLayout();
        var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(304,122,96,96,PixelFormats.Pbgra32);
        bmp.Render(m);
        var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
        using(var s=System.IO.File.Create(path+".png"))png.Save(s);
        bool stayed=Buttons.GetForegroundWindow()==before;
        var centre=m.PointToScreen(new Point(m.Width/2,m.Height/2));var screen=Forms.Screen.FromHandle(before).Bounds;
        var card=(Border)m.Content;
        Program.Assert(((SolidColorBrush)card.Background).Color.A==166&&((SolidColorBrush)m.label.Foreground).Color.A==255,"independent alpha");
        double height=card.ActualHeight;
        m.ShowProgress("识别中…");m.UpdateLayout();
        Program.Assert(card.ActualHeight<height,"compact progress");
        m.ShowMode(before,true);m.UpdateLayout();
        Program.Assert(card.ActualHeight<height&&m.label.Text=="仅收音","compact mode");
        m.Begin(before);m.UpdateLayout();
        Program.Assert(card.ActualHeight==height&&m.wave.IsVisible,"wave returns");
        for(int pos=0;pos<9;pos++){
            m.prefs.OverlayPlace=pos;m.prefs.OverlaySize=pos%3;m.prefs.WhitePanel=pos%2==0;
            m.Preview(before);m.UpdateLayout();
            var point=m.PointToScreen(new Point(m.Width/2,m.Height/2));
            int col=(int)((point.X-screen.Left)*3/screen.Width),row=(int)((point.Y-screen.Top)*3/screen.Height);
            Program.Assert(row*3+col==pos&&m.label.FontSize==FontFor(pos%3)&&((SolidColorBrush)card.Background).Color.A==(pos%2==0?166:0),"appearance "+pos);
        }
        m.Stop();m.Close();
        System.IO.File.WriteAllText(path+".txt",$"3 sizes, 9 positions, 2 backgrounds, stationary bars passed, focus unchanged {stayed&&Buttons.GetForegroundWindow()==before}, centre {centre}, screen {screen}");
    }
    public void Stop(){listening=false;clock.Stop();if(IsVisible)Hide();}
}
