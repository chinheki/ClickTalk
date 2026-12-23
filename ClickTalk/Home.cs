using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Controls;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
namespace ClickTalk;
sealed partial class Home{
    readonly Options cfg=Options.Read();
    readonly Buttons keys=new();
#if LITE
    const string Edition="轻量版";
    bool AudioOnly=>true;
#else
    const string Edition="完整版";
    readonly Engine voice=new();
    bool AudioOnly=>cfg.CableMode;
#endif
    Cable? cable;
    bool routed;
    string RouteNote()=>Cable.Present?"接收应用的麦克风请选择 CABLE Output。":"未检测到 VB-CABLE，当前只显示波形。";
    void OpenCable(){
        cable?.Dispose();cable=null;routed=false;
        try{cable=new Cable();routed=true;}
        catch{message.Text="未连接虚拟麦克风，仅显示波形。";}
    }
    async void FinishCable(float[] pcm){
        var stream=cable;cable=null;
        meter?.Stop();heard=pcm.Length>0;
        message.Text=!heard?"未检测到清晰声音。":routed?"已送至 CABLE Input":"仅显示波形，请检查 VB-CABLE。";
        note.Text="";Update();
        if(stream!=null)try{await stream.Drain();}catch{if(AudioOnly)message.Text="虚拟麦克风连接中断。";}
    }
    void StopCable(){cable?.Dispose();cable=null;routed=false;}
    readonly DispatcherTimer retry=new(){Interval=TimeSpan.FromSeconds(12)};
    Link? link;
    Meter? meter;
    void BeginMeter(){
        if(!cfg.Wave)return;
        try{meter??=new Meter(cfg);meter.Begin(target.window);}catch{note.Text="浮窗不可用，仍可正常听写。";}
    }
    bool busy,closed,recognizing;
    DeviceInformation[] paired=Array.Empty<DeviceInformation>();
    DeviceWatcher? watcher;
    readonly Dictionary<string,DeviceInformation> nearby=new();
    IntPtr hwnd;
    (IntPtr window,IntPtr focus) target;
    public Home(bool preview=false){
#if !LITE
        Buttons.Actions["切换收音／识别"]=SwitchAction;
#endif
        cfg.OverlaySize=Math.Clamp(cfg.OverlaySize,0,2);cfg.OverlayPlace=Math.Clamp(cfg.OverlayPlace,0,8);
        Layout();Title+="   ·   "+Edition;
        if(AudioOnly)message.Text=RouteNote();
        Go(5);
        if(preview)return;
        SourceInitialized+=(_,_)=>{
            hwnd=new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(hwnd).AddHook(keys.Message);
            if(!keys.Register(hwnd))keyInfo.Text="无法接收按键，请关闭其他遥控器程序再打开。";
            keys.Press=OnButton;
            InitTray();
        };
        bool started=false;
        Loaded+=(_,_)=>{if(started)return;started=true;if(cfg.VoiceOn)CheckVoice();Refresh(false);retry.Tick+=(_,_)=>{if(link==null&&watcher==null)Refresh(false);else if(link?.Disconnected==true){Disconnect();Banner("连接已断开","请按方向键唤醒");}};retry.Start();};
        Closed+=(_,_)=>{closed=true;retry.Stop();meter?.Close();meter=null;StopSearch();Disconnect();};
    }
    void Save(){
        try{cfg.Save();}catch{MessageBox.Show(this,"无法保存到本机，请检查可用空间和文件权限。","轻按");}
    }
    void OnButton(string key){
        string action=cfg.Keys.GetValueOrDefault(key,"");
        if(action==SwitchAction){
#if !LITE
            if(cfg.Enabled){ToggleMode();keyInfo.Text="已收到  ·  "+key+"  →  切换模式";return;}
#else
            keyInfo.Text="已收到  ·  "+key+"  ·  切换模式需完整版";return;
#endif
        }
        bool send=cfg.Enabled&&action!=""&&key!="语音"&&!IsActive&&Buttons.GetForegroundWindow()!=hwnd&&Application.Current.Windows.OfType<Window>().All(w=>!w.IsActive);
        keyInfo.Text="已收到  ·  "+key+(action.Length>0?"  →  "+action:"");
        if(send&&!Buttons.Chord(action))keyInfo.Text="发送失败，请在普通权限窗口重试。";
        lastPressed=key;note.Text=keyInfo.Text;Update();
    }
    void Banner(string title,string sub,bool ok=false){
        state.Text=title;detail.Text=sub;summary.Text=(ok?"●   ":"○   ")+title+(ok?"   ·   "+sub:"");summary.Foreground=B(ok?teal:muted);Update();
    }
    void Disconnect(){
        StopCable();
        epoch++;heard=false;meter?.Stop();link?.Dispose();link=null;keys.Dispose();
    }
    void ListDevices(){
        devices.Children.Clear();
        if(link?.Online==true){
            scanMsg.Text="已配对  ·  "+(link.Model==""?"小米蓝牙语音遥控器":link.Model)+"  ·  连接正常。";
        }else scanMsg.Text=paired.Length==0?"还没有找到已配对的遥控器。":"已配对设备  ·  "+state.Text;
        if(paired.Length>1||paired.Length==1&&cfg.Device!=""&&paired[0].Id!=cfg.Device)
            foreach(var item in paired){
                devices.Children.Add(Btn(item.Name+"   "+Suffix(item.Id)+(item.Id==cfg.Device?"    已选":"    选用"),()=>{
                    cfg.Device=item.Id;Save();Refresh(true);
                }));
            }
    }
    static string Suffix(string id)=>id.Length<5?id:id[^5..].ToUpperInvariant();
    async void Refresh(bool restart){
        if(busy||closed){if(!closed)note.Text="正在检测，请稍等。";return;}
        if(link?.Recording==true){note.Text="请先松开语音键。";return;}
        StopSearch();
        if(!restart&&link?.Online==true){ListDevices();return;}
        if(restart&&cfg.VoiceOn)CheckVoice();busy=true;Disconnect();Banner("正在检测蓝牙","请稍候");
        try{
            var adapter=await BluetoothAdapter.GetDefaultAsync();
            if(adapter==null||!adapter.IsLowEnergySupported){Banner("未找到低功耗蓝牙","检查蓝牙适配器和驱动");return;}
            var radio=await adapter.GetRadioAsync();
            if(radio?.State==RadioState.Off){Banner("蓝牙未打开","在设置中打开蓝牙");return;}
            paired=await Search.Paired();
            if(closed)return;
            if(paired.Length==0){Banner("等待配对","请先连接遥控器");return;}
            var d=paired.FirstOrDefault(x=>x.Id==cfg.Device)??(paired.Length==1&&cfg.Device==""?paired[0]:null);
            if(d==null){Banner("请选择遥控器","在蓝牙配对页点选");return;}
            Banner("已配对，正在连接","按方向键唤醒遥控器");
            var current=link=new Link{Muted=!cfg.VoiceOn};
            keys.Active=paired.Length==1;
            current.Lost=()=>{
                if(link!=current)return;
                bool was=current.Recording;
                Disconnect();Banner("已断开，等待重连","按方向键唤醒");
                message.Text=was?"连接中断，本次录音已丢弃。":"已断开，等待重新连接。";
                ListDevices();ApplyPending();
            };
            current.Ready=()=>{
                if(link!=current||closed)return;
                bool update=current.Model!=""&&current.Model!=cfg.Model;
                if(current.Model!="")cfg.Model=current.Model;
                if(cfg.Device!=d.Id||update){cfg.Device=d.Id;Save();}
                keys.Active=true;keys.Address=current.Address;
                Banner("遥控器已连接",current.Model!=""?current.Model:d.Name,true);
                if(message.Text.StartsWith("已断开"))message.Text=AudioOnly?RouteNote():"试说结果";if(page==5 || (update&&page==1))Go(page);
                ListDevices();
            };
            current.Samples=(pcm,begin,narrow)=>{
                meter?.PushSamples(pcm,begin,narrow);
                if(cable!=null)try{cable.Feed(pcm,begin,narrow);}catch{StopCable();message.Text="虚拟麦克风连接中断。";}
            };
            current.Started=()=>{
                ignore=!cfg.VoiceOn;if(ignore)return;Update();target=Buttons.Target();keys.VoiceGuard();BeginMeter();message.Text="正在收音… 说完松开麦克风键";note.Text=message.Text;
                if(AudioOnly)OpenCable();
            };
            current.Ended=pcm=>{
                keys.StopGuard();Update();if(ignore||!cfg.VoiceOn){ApplyPending();return;}
                if(AudioOnly){FinishCable(pcm);ApplyPending();return;}
#if !LITE
                Transcribe(pcm,target,false);
#endif
            };
            await current.Open(d.Id).WaitAsync(TimeSpan.FromSeconds(14));
            for(int i=0;i<55&&current==link&&!current.Online;i++)await Task.Delay(100);
            if(current==link&&!current.Online){Disconnect();Banner("已配对，语音未响应","请唤醒后重新检测");}
        }catch(Exception e){
            Disconnect();Banner(paired.Length==0?"蓝牙检测失败":"已配对，暂未连通","请唤醒后重新检测");
            note.Text=e.GetType()==typeof(Exception)?e.Message:"请确认蓝牙已开启，按方向键唤醒后再点「重新检测」。";
        }finally{busy=false;if(watcher==null)ListDevices();}
    }
    void StopSearch(){
        var old=watcher;watcher=null;
        if(old!=null){try{old.Stop();}catch{}}
    }
    void NearbyList(){
        devices.Children.Clear();
        foreach(var item in nearby.Values.Where(x=>Search.Known(x.Name))){
            devices.Children.Add(Btn(item.Name+"  ·  "+Suffix(item.Id)+"     配对",()=>PairDevice(item)));
        }
        if(devices.Children.Count>0)scanMsg.Text="找到了！请选择你的遥控器，再按 Windows 提示确认。";
    }
    async void StartSearch(){
        StopSearch();nearby.Clear();devices.Children.Clear();
        scanMsg.Text="正在搜索，请同时按住主页和菜单 3–5 秒。";
        try{
            var watch=watcher=Search.Nearby();
            watch.Added+=(_,d)=>Dispatcher.InvokeAsync(()=>{if(watch==watcher){nearby[d.Id]=d;NearbyList();}});
            watch.Updated+=(_,u)=>Dispatcher.InvokeAsync(()=>{if(watch==watcher&&nearby.TryGetValue(u.Id,out var d)){d.Update(u);NearbyList();}});
            watch.Removed+=(_,u)=>Dispatcher.InvokeAsync(()=>{if(watch==watcher){nearby.Remove(u.Id);NearbyList();}});
            watch.Start();
            await Task.Delay(22000);
            if(watch!=watcher)return;
            StopSearch();
            if(devices.Children.Count==0)scanMsg.Text="未发现新的小米遥控器。已配对请点「重新检测」，否则点「没反应 / 找不到」。";
        }catch{StopSearch();scanMsg.Text="无法直接搜索，请打开蓝牙设置，点击「添加设备 → 蓝牙」。";}
    }
    async void PairDevice(DeviceInformation d){
        StopSearch();devices.Children.Clear();scanMsg.Text="正在配对，请查看 Windows 的确认提示。";
        try{
            var r=await d.Pairing.PairAsync();
            if(r.Status is DevicePairingResultStatus.Paired or DevicePairingResultStatus.AlreadyPaired){
                cfg.Device=d.Id;Save();
                scanMsg.Text="已配对，正在检测语音…";await Task.Delay(1200);Refresh(true);return;
            }
        }catch{}
        scanMsg.Text="配对未完成，请在蓝牙设置中点「添加设备 → 蓝牙」，再返回检测。";
    }
#if !LITE
    void Demo(){if(!recognizing)Transcribe(Voice.Sample(),default,true);}
    async void Transcribe(float[] pcm,(IntPtr window,IntPtr focus) destination,bool demo){
        int e0=epoch;if(recognizing){meter?.ShowProgress("请稍后再说",850);note.Text="上一次还在识别，请稍后再说。";return;}
        if(pcm.Length==0){meter?.ShowProgress("没听清，请再试一次",1100);heard=false;Update();note.Text=message.Text="没收到清晰语音，请靠近麦克风再说长一点。";ApplyPending();return;}
        recognizing=true;Update();if(!demo)meter?.ShowProgress("识别中…");
        message.Text=demo?"正在识别示例音频…":"正在本机识别…";note.Text=message.Text;
        try{
            string text=await Task.Run(()=>voice.Text(pcm,cfg.Traditional));
            if(closed||(!demo&&e0!=epoch))return;
            if(!demo)heard=text.Length>0;engineState="已通过";
            result.Text=text;
            if(text.Length==0)message.Text="没听清，请按住语音键说一句完整的话。";
            else if(demo)message.Text="示例识别成功。请再用遥控器试说一句。";
            else if(!cfg.Insert||destination.window==hwnd||destination.window==IntPtr.Zero)message.Text="已识别，可复制下方文字。";
            else if(destination!=Buttons.Target()||IsActive||link?.Recording==true)message.Text="窗口或焦点已改变，文字保留在这里，请手动复制。";
            else message.Text=Buttons.TypeText(text)?"已向原窗口发送文字。":"未能输入，请手动复制。";
        }catch(Exception e){engineState="检查失败";heard=false;message.Text="识别失败，请检查磁盘空间和运行环境。"+e.GetType().Name;}
        finally{if(!demo&&link?.Recording!=true&&e0==epoch){if(!heard)meter?.ShowProgress("没听清，请再试一次",900);else if(message.Text.StartsWith("窗口")||message.Text.StartsWith("未能"))meter?.ShowProgress("文字已保留在轻按",1100);else meter?.Stop();}recognizing=false;Update();note.Text=page==5||page==2?"":message.Text;ApplyPending();}
    }
#endif
}
