using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Reflection;
using System.Runtime.InteropServices;
namespace ClickTalk;
sealed partial class Home{
    readonly TextBlock headline=T("",27,ink,true,8), hint=T("",17,muted,false,17);
    readonly Button voiceButton=Btn("",()=>{},true);
    string engineState="准备中",lastPressed="";
    bool checking,heard,ignore;
    int epoch;
    readonly Button pairButton=Btn("去配对",()=>{});
    void Dashboard(){
        Detach(headline,hint,voiceButton,pairButton);
        var info=AudioOnly?V(headline,hint,voiceButton,T(" ",10),message):V(headline,hint,voiceButton,T(" ",8),message,T(" ",4),result);
#if !LITE
        info.Children.Insert(0,Switcher());
#endif
        info.VerticalAlignment=VerticalAlignment.Center;
        message.FontSize=15;message.LineHeight=23;
        var remote=Box(Photo(337,Picture,"语音"),tint,8,0,false,24);
        Add(Pair(remote,info,151,23),T(" ",13),
            Pair(Btn("按键设置",()=>Go(3),false,true),pairButton));
        Update();
    }
    void Update(){
        bool online=link?.Online==true;
        bool allowed=cfg.VoiceOn;
        bool ready=allowed&&online&&(AudioOnly?routed:engineState=="已通过")&&heard;
        pairButton.Content=online?"连接帮助":"去配对";
        var name=Picture=="RC003"?"小米遥控器 2 Pro":Picture=="RC001"?"小米遥控器 2":"小米遥控器";
        summary.Text=online?"●  "+name+"   已连接":"○  "+state.Text;
        summary.Foreground=B(online?teal:muted);
        voiceButton.Content=allowed?"语音输入已开启    ✓":"开启语音输入";
        voiceButton.ToolTip=allowed?"点击关闭语音输入":"点击开启语音输入";
        voiceButton.Background=B(allowed?mint:teal);voiceButton.Foreground=B(allowed?teal:paper);
        voiceButton.BorderBrush=voiceButton.Background;voiceButton.FontSize=17;
        headline.Text=!online?"等待连接":!allowed?"语音输入已关闭":checking?"正在检查语音":engineState!="已通过"?"语音检查未通过":link?.Recording==true?"收音中":recognizing?"正在识别…":ready?"语音输入可用":"按住麦克风试说";
        hint.Text=!online?"首次使用请点下方「去配对」。已配对可以按方向键唤醒。":!allowed?"开启后，按住麦克风键说话。":engineState=="检查失败"?"请检查磁盘空间，点右上角重新检测。":ready?(cfg.Insert?"点击其他应用的输入框，按住说话，松开出字。":"文字只在这里显示，可在语音设置中开启自动输入。"):"按住图中橙圈里的键，说一句话，松开后看下方文字。";
        if(AudioOnly){
        voiceButton.Content=allowed?"收音已开启    ✓":"开启收音";
        if(online){
            headline.Text=!allowed?"收音已关闭":link?.Recording==true?"收音中":heard&&routed?"已收到声音":"按住麦克风说话";
            hint.Text="先打开目标应用的录音，再按住遥控器说话。只传声音，不输入文字。";
        }
        }
        headline.Foreground=B(ready?teal:ink);
    }
    void SetVoice(){
        cfg.VoiceOn=!cfg.VoiceOn;epoch++;
        if(link!=null)link.Muted=!cfg.VoiceOn;
        if(!cfg.VoiceOn){ignore=true;meter?.Stop();heard=false;keys.Clear();message.Text="语音已关闭，不会转写遥控器声音。";}
        else{message.Text="语音已开启，请按住麦克风键试说。";CheckVoice();}
        if(!cfg.VoiceOn)StopCable();
        if(AudioOnly)message.Text=RouteNote();
        RefreshTray();
        Save();Update();
    }
#if LITE
    void CheckVoice(){engineState="已通过";checking=false;recognizing=false;message.Text=RouteNote();}
    static string ExePath=>Path.Combine(Options.Folder,"ClickTalkLite.exe");
    static string Shortcut=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"轻按 - 轻量版.lnk");
#else
    async void CheckVoice(){
        if(AudioOnly){message.Text=RouteNote();return;}
        if(checking||engineState=="已通过")return;
        checking=true;engineState="正在用内置样本检查…";Update();
        try{
            var test=await Task.Run(()=>voice.Text(Voice.Sample(),false));
            engineState=test.Length>3?"已通过":"检查失败";
        }catch{engineState="检查失败";}
        finally{checking=false;if(AudioOnly)voice.Dispose();Update();}
    }
    static string ExePath=>Path.Combine(Options.Folder,"ClickTalk.exe");
    static string Shortcut=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"轻按 - 小米遥控器助手.lnk");
#endif
    static bool Installed()=>File.Exists(ExePath)&&File.Exists(Shortcut);
    void Install(){
        try{
            Directory.CreateDirectory(Options.Folder);
            if(!String.Equals(ExePath,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase)){
                if(File.Exists(ExePath)){note.Text="本机已有安装文件，请从开始菜单打开轻按。";return;}
                File.Copy(Environment.ProcessPath!,ExePath);
            }
            if(!File.Exists(Shortcut)){
                dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
                dynamic shortcut=shell.CreateShortcut(Shortcut);
                shortcut.TargetPath=ExePath;shortcut.WorkingDirectory=Options.Folder;shortcut.Save();
            }
            Go(5);note.Text="安装完成。下次从开始菜单搜索「轻按」即可。";
        }catch{note.Text="安装未完成，你仍可以直接使用这个程序。";}
    }
}

