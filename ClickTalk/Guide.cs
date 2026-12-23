using System;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Collections.Generic;
namespace ClickTalk;
sealed partial class Home {
    string Picture=>link?.Model is "RC003" or "RC001"?link.Model:cfg.Model;
    void Pairing(){
        Add(T("同时按住主页和菜单",26,ink,true,12));
        var photo=Box(Photo(267,Picture,"配对"),tint,6,0,false,18);
        var steps=V(T(Picture=="RC003"?"遥控器先充电，然后打开电脑蓝牙。":Picture=="RC001"?"装入两节 7 号电池，打开电脑蓝牙。":"打开电脑蓝牙，连接后自动识别型号。",16,muted,false,9),
            T("靠近电脑，按住小房子和下方的三条线约 3–5 秒。",17,ink,true,9),
            T("没有灯光、没有声音也没关系。\n只看蓝牙列表里是否出现遥控器。",17,teal,true,9),
            T("点「搜索附近」，选择 MI RC 或「小米蓝牙语音遥控器」。",16,muted,false,12),
            H(Btn("搜索附近",StartSearch,true),Btn("打开蓝牙设置",OpenSettings)));
        Add(Pair(photo,steps,145,20),T(" ",8),scanMsg,devices,T(" ",8),
            H(Btn("没反应 / 找不到",()=>Go(4)),Btn("已配对，去试说",()=>{Go(5);Refresh(false);},true)));
    }
    void OpenSettings(){
        try{Process.Start(new ProcessStartInfo("ms-settings:bluetooth"){UseShellExecute=true});}
        catch{note.Text="按 Win + I 打开设置，选择「蓝牙和设备」，再点「添加设备」。";}
    }
    static CheckBox Toggle(string label,bool current,Action<bool> changed){
        var c=new CheckBox{Content=label,IsChecked=current,Margin=new Thickness(0,6,0,6),FontSize=17,Foreground=B(ink),VerticalContentAlignment=VerticalAlignment.Center};
        c.Click+=(_,_)=>changed(c.IsChecked==true);return c;
    }
    void Speech(){
        Detach(voiceButton);
#if !LITE
        Add(Switcher());
#endif
        if(AudioOnly){
        Add(T("收音设置",26,ink,true,12),voiceButton,T(" ",8),
            Toggle("收音时显示语音波形",cfg.Wave,x=>{cfg.Wave=x;if(!x)meter?.Stop();Save();}),
            Toggle("英文浮窗 / English overlay",cfg.EnglishOverlay,x=>{cfg.EnglishOverlay=x;meter?.Close();meter=null;Save();}),
            T(" ",8),T(RouteNote(),17,teal,true,12),
            T("在 GPT 等应用里选择 CABLE Output 作为麦克风。先点应用的录音键，再按住遥控器说话。轻按会将声音实时送到 CABLE Input。",16,muted,false,14),
            T("没有设备选择项时，可在 Windows 声音设置中手动选择输入设备。使用期间，其他正在监听此设备的应用也可能收到声音。",15,muted,false,14),
            Btn("打开声音设置",()=>Process.Start(new ProcessStartInfo("ms-settings:sound"){UseShellExecute=true})),
            T(" ",8),Btn("VB-CABLE 官网",()=>Process.Start(new ProcessStartInfo("https://vb-audio.com/Cable/"){UseShellExecute=true})));
        }
#if !LITE
        else Add(T("语音设置",26,ink,true,12),voiceButton,T(" ",8),
            Toggle("收音时显示语音波形",cfg.Wave,x=>{cfg.Wave=x;if(!x)meter?.Stop();Save();}),
            Toggle("英文浮窗 / English overlay",cfg.EnglishOverlay,x=>{cfg.EnglishOverlay=x;meter?.Close();meter=null;Save();}),
            Toggle("在其他窗口自动输入文字",cfg.Insert,x=>{cfg.Insert=x;Save();Update();}),
            Toggle("中文结果转为繁体（默认简体）",cfg.Traditional,x=>{cfg.Traditional=x;Save();}),
            T(" ",8),T("只使用遥控器麦克风。按住说话，松开出字，每次最多 60 秒。点 × 后继续运行。要停止，请右键托盘图标退出。",16,muted,false,16),
            message,T(" ",4),result,T(" ",8),
            H(Btn("复制",Copy),Btn("清空",()=>result.Clear()),Btn("测试离线识别",Demo)));
#endif
    }
    void Copy(){
        try{if(result.Text.Length>0){Clipboard.SetText(result.Text);note.Text="已复制到剪贴板";}else note.Text="还没有可复制的文字。";}catch{note.Text="剪贴板正在使用，请稍后重试。";}
    }
    static string ActionName(string value)=>value==SwitchAction?"切换收音／识别":value;
    string selected="菜单";
    void SelectKey(string k){if(k=="语音"){Go(2);return;}selected=k;Go(3);}
    void Keys(){
        Add(T("点图选键，设置快捷动作",23,ink,true,12));
        var which=new ComboBox{ItemsSource=Spots.Keys.Where(k=>k!="语音").ToList(),SelectedItem=selected,Padding=new Thickness(9,7,9,7)};
        which.SelectionChanged+=(_,_)=>{if(which.SelectedItem is string k)SelectKey(k);};
        var bind=cfg.Keys.GetValueOrDefault(selected,"");
#if LITE
        if(bind==SwitchAction)bind="";
#endif
        var act=new ComboBox{ItemsSource=Buttons.Actions.Keys.ToList(),Padding=new Thickness(9,7,9,7)};
        act.SelectedItem=Buttons.Actions.FirstOrDefault(p=>p.Value==bind).Key??"自定义快捷键";
        var custom=new TextBox{Padding=new Thickness(8),Text=bind,ToolTip="例如 Ctrl+Shift+S、Alt+Tab 或 F9"};
        var extra=V(T(" ",5),custom,T("例如 Ctrl+Shift+S、Alt+Tab 或 F9",13,muted));
        void Visible()=>extra.Visibility=act.SelectedItem as string=="自定义快捷键"?Visibility.Visible:Visibility.Collapsed;
        act.SelectionChanged+=(_,_)=>Visible();Visible();
        void Apply(){
            var value=Buttons.Actions[(string)act.SelectedItem];
            if(value=="Custom"){
                value=custom.Text.Trim();
                if(Buttons.Parse(value).Length==0){note.Text="快捷键无效。请使用 Ctrl、Shift、Alt 或 Win 加一个按键，例如 Ctrl+C。";return;}
            }
            if(value=="")cfg.Keys.Remove(selected);else cfg.Keys[selected]=value;
            Save();Go(3);note.Text=selected+"  ·  "+(value==""?"已恢复默认":ActionName(value));
        }
        var config=V(keyInfo,T(" ",8),T("遥控器按键",14,ink,true,4),which,T(" ",7),T("附加动作",14,ink,true,4),act,extra,T(" ",9),
            H(Btn("保存映射",Apply,true),Btn("恢复此键",()=>{cfg.Keys.Remove(selected);Save();Go(3);})),T(" ",6),
            Toggle("启用按键映射",cfg.Enabled,x=>{cfg.Enabled=x;Save();}),
            T(cfg.Keys.Count==0?"尚未添加映射。":string.Join("     ",cfg.Keys.Select(p=>p.Key+" → "+ActionName(p.Value))),13,teal,true,10),
            Box(T("免驱动模式会保留 Windows 原按键功能。返回和音量键在部分电脑上无法读取，请先看上方按键反馈。",13,muted),tint,11,0,false));
        Add(Pair(Box(V(Photo(340,Picture,selected,true),Center("当前选择  ·  "+selected,14,teal,true)),tint,3,0,false),Box(config,paper,6,0,false),157),
            T("",1));
    }
    static Expander FAQ(string q,string a,bool expanded=false){
        var e=new Expander{Header=T(q,17,ink,true),Content=Box(T(a,16,muted),tint,12,0,false,8),IsExpanded=expanded,
            Background=B(paper),BorderBrush=B(line),BorderThickness=new Thickness(1),Padding=new Thickness(10),Margin=new Thickness(0,0,0,8)};
        return e;
    }
    const string FeedbackLabel="反馈问题（GitHub）";
    const string FeedbackUrl="https://github.com/chinheki/ClickTalk/issues/1";
    internal static ProcessStartInfo FeedbackLink()=>new(FeedbackUrl){UseShellExecute=true};
    static void OpenFeedback(){
        try { Process.Start(FeedbackLink())?.Dispose(); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException) {
            if(MessageBox.Show("无法打开浏览器。要复制反馈帖链接吗？\n\n"+FeedbackUrl,
                FeedbackLabel,MessageBoxButton.YesNo,MessageBoxImage.Information)!=MessageBoxResult.Yes)return;
            try { Clipboard.SetText(FeedbackUrl); }
            catch (System.Runtime.InteropServices.ExternalException) {
                MessageBox.Show("剪贴板暂时不可用。请在浏览器里打开\n"+FeedbackUrl,FeedbackLabel);
            }
        }
    }
    void Help(){
        var feedback=Btn("去 GitHub 反馈",OpenFeedback);
        feedback.HorizontalAlignment=HorizontalAlignment.Right;
        feedback.Margin=new Thickness(0,0,0,12);
        feedback.ToolTip="在浏览器中打开公开反馈帖，登录 GitHub 后可留言";
        Add(Pair(T("哪里遇到了问题？",24,ink,true,12),feedback,275));
        Add(FAQ("装了电池，按键没反应，也没有灯光或声音","RC001 无需按电源键开机。没有灯光、没有声音也能配对，只看蓝牙列表。先点「搜索附近」，再同时按住主页和菜单约 3–5 秒。仍未出现时，取出两节电池等 3–5 分钟，按槽内正负极换上两节新 AAA 电池重试。2 Pro 请用 USB-C 充电。",true),
            FAQ("不知道型号，找不到主页和菜单","点右上角「••• → 选择遥控器」，黑色电源键是电池款，浅色是充电款。不确定就选自动查找。看大圆盘下方左侧一列，第二颗小房子是主页，第三颗三条线是菜单。图片上有两个橙色圆圈。"),
            FAQ("不知道怎么打开蓝牙设置","点下方「打开蓝牙设置」。也可按住键盘 Windows 徽标键，再按 I。Windows 11 选「蓝牙和设备」，Windows 10 选「设备 → 蓝牙和其他设备」。打开 Bluetooth，点「添加设备 / Add device」，再选第一项 Bluetooth。没有蓝牙开关时，检查蓝牙适配器及驱动。"),
            FAQ("蓝牙列表没有 MI RC，或者不知道选哪个","把遥控器移到电脑旁，先让原电视或盒子停止连接。在「蓝牙配对」点搜索，再按住主页和菜单。名称还可能是「小米蓝牙语音遥控器」、Xiaomi Bluetooth Remote 2 或 ARN9。先检查是否已经配对。多支同名设备请只唤醒要用的那一支，核对编号后再选。"),
            FAQ("点关闭后，怎样找回窗口或退出？","点 × 或最小化后，轻按会在后台运行。在时钟旁边找绿色波形图标。如果没有看到，点向上的小箭头。双击图标或再次打开同一版本可以恢复窗口。要完全停止，右键图标选「退出轻按」。"),
            FAQ("已经配对，但语音没有就绪","按一下方向键唤醒，退出其他遥控器软件，点「重新检测」。首次连接等十几秒。仍失败时，确认型号是 RC001 或 RC003。仅在确定是哪支遥控器时才在 Windows 中移除它并重新配对。"),
#if LITE
            FAQ("有波形，但应用没收到声音","请先确认系统安装了 VB-CABLE。目标应用使用 CABLE Output 作为麦克风。点击它的录音按钮再按遥控器说话。轻量版不生成文字。"),
#else
            FAQ("怎样快速切换模式？","右键右下角轻按图标，或按 Ctrl + Alt + F9。也可以在按键设置里选一颗按键，把附加动作设为「切换收音／识别」。正在听写时，将在本句结束后切换。最小化会收进托盘，双击图标打开。"),
            FAQ("按住说话没有文字，或文字没进输入框","先点「••• → 语音设置 → 测试离线识别」。示例通过只能说明离线识别正常。再按住语音键读一句话，松开后看结果。初次解压需要一些时间和约 300 MB 空间。请在普通权限的记事本测试并打开自动输入。切换窗口后请手动复制结果。"),
#endif
            FAQ("按一次有两个动作，或者按键检测不到","免驱动模式只添加快捷键。原来的方向、菜单或回车也可能同时生效，可点「恢复此键」。返回、音量等信号可能被 Windows 过滤。请用有反馈的其他键。语音开始时会短暂过滤 F5 以减少误刷新，避免同时按键盘 F5。"),
            H(Btn("打开蓝牙设置",OpenSettings),Btn("回到配对",()=>Go(1),true),Btn("回到语音",()=>Go(5))));
    }
    void About(){
        var version=typeof(Home).Assembly.GetName().Version?.ToString(3);
        var p=V(T("轻按 "+Edition+"  "+version+"   ·   Windows x64",20,ink,true,8),
#if LITE
            T("小米蓝牙遥控器 2 / 2 Pro 的非官方助手。只在按住时向 VB-CABLE 传输声音，不保存录音，不包含语音识别模型。",14,muted,false,10),
#else
            T("小米蓝牙遥控器 2 / 2 Pro 的非官方助手。按住收音，本地识别。不保存录音和转写历史。最近一条结果留在窗口中，退出或清空后消失。",14,muted,false,10),

#endif
            T("设置保存在 %LocalAppData%\\ClickTalk。卸载请先退出，再删除此目录、开始菜单快捷方式及软件文件。软件不安装驱动或服务。",14,muted,false,12),
            T("开源项目与许可",16,ink,true,6));
        foreach(var f in new[]{"Sources","GPL3","Apache2","Model","SenseVoice","ONNXRuntime","ONNXNotices","DotNet","DotNetNotices"}){
            try{using var sr=new StreamReader(Voice.Resource(f+".txt"));var txt=sr.ReadToEnd();
                p.Children.Add(FAQ(f,txt));}catch{}
        }
        new Window{Content=new ScrollViewer{Content=p,Margin=new Thickness(20)},Owner=this,Width=620,Height=530,Title="关于轻按",WindowStartupLocation=WindowStartupLocation.CenterOwner}.ShowDialog();
    }
}





