using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;
namespace ClickTalk;
sealed partial class Home {
    const string SwitchAction="@mode";
    void ApplyPending(){
#if !LITE
        if(pending is bool next)SelectMode(next);
#endif
    }
#if !LITE
    public void VerifySwitch(){
        engineState="已通过";
        cfg.Enabled=true;
        cfg.CableMode=false;
        Go(5);
        cfg.Keys["TV"]=SwitchAction;
        OnButton("TV");
        Program.Assert(AudioOnly&&Options.Read().CableMode,"mode mapping");
        Go(2);ToggleMode();Program.Assert(!AudioOnly,"settings mode");
        Go(5);recognizing=true;ToggleMode();
        Program.Assert(!AudioOnly&&pending==true,"queued mode");
        recognizing=false;ApplyPending();
        Program.Assert(AudioOnly&&pending==null,"applied mode");
        SelectMode(false);Program.Assert(!AudioOnly&&!Options.Read().CableMode,"mode persistence");
    }
    bool? pending;
    const int HotkeyId=0x51ac;
    [DllImport("user32",SetLastError=true)]static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint vk);
    [DllImport("user32")]static extern bool UnregisterHotKey(IntPtr h,int id);
    Forms.ToolStripMenuItem? micOption,textOption,shortcutOption;
    bool registered;
    string CurrentMode=>AudioOnly?"仅收音":"自动识别";
    void SelectMode(bool audioOnly){
        if(closed)return;
        if(AudioOnly==audioOnly){pending=null;note.Text="";RefreshTray();return;}
        if(link?.Recording==true||recognizing){
            pending=audioOnly;note.Text="本次结束后切换到"+(audioOnly?"仅收音":"自动识别");RefreshTray();return;
        }
        pending=null;epoch++;heard=false;meter?.Stop();StopCable();
        cfg.CableMode=audioOnly;Save();
        if(audioOnly){
            message.Text=RouteNote();
            if(!checking)voice.Dispose();
        }else{
            message.Text=result.Text.Length==0?"试说结果":"上次识别结果";
            if(cfg.VoiceOn)CheckVoice();
        }
        if(page is 5 or 2)Go(page);else Update();
        RefreshTray();
        if(hwnd!=IntPtr.Zero){
            try{
                meter??=new Meter(cfg);
                meter.ShowMode(Buttons.GetForegroundWindow(),audioOnly);
            }catch{note.Text="当前模式  ·  "+CurrentMode;}
        }
    }
    void ToggleMode()=>SelectMode(!(pending??AudioOnly));
    UIElement Switcher(){
        Button Choice(string title,bool audioOnly){
            bool active=AudioOnly==audioOnly;
            var b=Btn(title,()=>SelectMode(audioOnly),active,true);
            b.ToolTip=audioOnly?"把声音传给使用 CABLE Output 的应用":"松开后在本机转为文字";
            b.FontSize=17;return b;
        }
        var row=Pair(Choice("仅收音",true),Choice("自动识别",false),0,6);
        row.Margin=new Thickness(0,0,0,12);return row;
    }
    void SetShortcut(bool enable){
        cfg.Hotkey=enable;
        if(registered)UnregisterHotKey(hwnd,HotkeyId);
        registered=enable&&RegisterHotKey(hwnd,HotkeyId,0x4003,0x78);
        if(enable&&!registered)note.Text="Ctrl + Alt + F9 已被占用。仍可用托盘或遥控器切换。";
        RefreshTray();
    }
    IntPtr ShortcutMessage(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
        if(msg==0x0312&&w.ToInt32()==HotkeyId&&registered){
            handled=true;Dispatcher.InvokeAsync(ToggleMode);
        }
        return IntPtr.Zero;
    }
#endif
}
