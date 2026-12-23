using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Windows.Devices.Bluetooth;
namespace ClickTalk;
static class Program {
    [STAThread] static void Main(string[] args){
#if LITE
        if(args.Length==2&&args[0]=="--cable-test"){
            try{File.WriteAllText(args[1],Cable.Loopback());}
            catch(Exception e){File.WriteAllText(args[1],e.ToString());Environment.ExitCode=1;}
            return;
        }
#else
        if(args.Length==1&&args[0]=="--recognizer"){Engine.Serve();return;}
#endif
        if(args.Length>=2&&args[0]=="--test"){
            try{
                Options.Folder=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[1]))!,"test-data");
                string results=Tests();
                File.WriteAllText(args[1],results);
            }catch(Exception e){File.WriteAllText(args[1],e.ToString());Environment.ExitCode=1;}return;
        }
        if(args.Length>=2&&args[0]=="--probe"){
            try{File.WriteAllText(args[1],Task.Run(Probe).GetAwaiter().GetResult());}
            catch(Exception e){File.WriteAllText(args[1],e.ToString());}return;
        }
        Run(args);
    }
    static async Task<string> Probe(){
        var a=await BluetoothAdapter.GetDefaultAsync();
        var found=await Search.Paired();
        return $"BLE {a?.IsLowEnergySupported}, {found.Length} paired Xiaomi remote(s): "+string.Join(", ",found.Select(x=>x.Name));
    }
    public static void Assert(bool ok,string label){if(!ok)throw new Exception("失敗 "+label);}
    static string Tests(){
        var feedback=Home.FeedbackLink();
        Assert(feedback.UseShellExecute && feedback.FileName=="https://github.com/chinheki/ClickTalk/issues/1"
            && feedback.Arguments.Length==0 && feedback.ArgumentList.Count==0,"公开反馈帖链接");
        var d=new Decoder(); d.Feed(new byte[]{0x11,0x70});
        Assert(d.Samples[1]*32768==2&&d.Samples[2]*32768==13,"ADPCM");
        Assert(Search.Known("MI RC")&&Search.Known("小米蓝牙语音遥控器")&&!Search.Known("MI Mouse"),"裝置過濾");
        using var l=new Link();float[]? seen=null;
        double level=0;l.Level=s=>level=Math.Max(level,s);l.Ended=s=>seen=s;
        l.Packet(true,new byte[]{11,1,0,2,3,0,120});l.Packet(true,new byte[]{4,3,2,7});
        l.Packet(true,new byte[]{10,0,0,0,3,40,10});
        for(int i=0;i<20;i++){l.Packet(false,new byte[40]);l.Packet(false,new byte[80]);}
        l.Packet(true,new byte[]{0});
        Assert(level>0&&seen?.Length==4800&&!l.Recording,"ATVV");
        var o=new Options();o.Keys["TV"]="复制";o.OverlayPlace=7;o.OverlaySize=2;o.WhitePanel=false;o.Save();Assert(Options.Read() is {OverlayPlace:7,OverlaySize:2,WhitePanel:false},"浮窗外观");Assert(Options.Read().Keys["TV"]=="复制","設定");
        foreach(var a in Buttons.Actions.Values.Where(s=>s!=""&&s!="Custom"))Assert(Buttons.Parse(a).Length>0,"按键 "+a);
        Assert(Buttons.Name(0x27,0)=="右" && Buttons.Xiaomi(@"HID#DEV_VID&012717_PID&32B8_REV","")&&!Buttons.Xiaomi("HID#VID_1234&PID_5678",""),"HID");
#if LITE
        Assert(!File.Exists(Path.Combine(AppContext.BaseDirectory,"model.int8.onnx"))&&!File.Exists(Path.Combine(AppContext.BaseDirectory,"sherpa-onnx-c-api.dll")),"Lite");
        return "Lite: ADPCM/ATVV, HID and settings OK. No speech model or engine.";
#else
        using var voice=new Engine();var text=voice.Text(Voice.Sample(),false);
        Assert(voice.Text(Voice.Sample(),true).Length>4,"second pass");Assert(!o.Traditional&&o.VoiceOn&&text.Length>4,"语音辨識");
        var testApp=new Application();
        var testHome=new Home(true);
        testHome.VerifySwitch();
        return "ADPCM/ATVV, device filter, options, mode mapping, deferred mode switch OK. SenseVoice zh.wav: "+text;
#endif
    }
    static void Run(string[] args){
        if(args.Length==2&&args[0]=="--meter-test"){Meter.Test(args[1]);return;}
        using var mutex=new Mutex(true,"Local\\ClickTalk-1-User",out var first);
        if(!first&&args.FirstOrDefault()!="--preview"){
            if(!Home.RestoreRunning())MessageBox.Show("请先右键任务栏里的轻按图标，选择「退出轻按」，再打开另一个版本。","轻按");
            return;
        }
        var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
        if(args.Length==2&&args[0]=="--preview"){
            try{Options.Folder=Path.GetFullPath(args[1]);new Home(true).RenderPreview(Options.Folder);}
            catch(Exception e){File.WriteAllText(Path.Combine(args[1],"error.txt"),e.ToString());Environment.ExitCode=1;}
            return;
        }
        var home=new Home();app.MainWindow=home;app.Run(home);
    }
}




