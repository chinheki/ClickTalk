using System;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using Forms=System.Windows.Forms;
namespace ClickTalk;
sealed partial class Home {
    static string RestoreEvent=>@"Local\ClickTalk.Show."+Edition;
    Forms.NotifyIcon? tray;
    bool quitting,firstHide=true;
    public static bool RestoreRunning(){
        try{
            if(!EventWaitHandle.TryOpenExisting(RestoreEvent,out var ev))return false;
            using(ev)return ev.Set();
        }catch{return false;}
    }
    void RefreshTray(){
        if(tray==null)return;
#if LITE
        tray.Text="轻按  ·  轻量版"+(cfg.VoiceOn?"  ·  仅收音":"  ·  收音已关闭");
#else
        tray.Text="轻按  ·  "+CurrentMode+(cfg.VoiceOn?"":"  ·  语音已关闭")+(pending.HasValue?"  ·  等待切换":"");
        micOption!.Checked=AudioOnly;textOption!.Checked=!AudioOnly;
        shortcutOption!.Checked=registered;
        shortcutOption.Text=cfg.Hotkey&&!registered?"Ctrl + Alt + F9 已占用，点击重试":"切换快捷键    Ctrl + Alt + F9";
#endif
    }
    void ShowPanel(){
        if(quitting||closed)return;
        if(!IsVisible)Show();
        if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        Activate();
    }
    void ExitApp(){
        if(quitting||closed)return;
        quitting=true;
        Close();
    }
    void HideToTray(){
        if(quitting||closed||tray?.Visible!=true)return;
        Hide();
        if(firstHide){
            firstHide=false;
            tray.ShowBalloonTip(2500,"轻按正在后台运行","双击绿色波形图标恢复窗口，右键可退出。",Forms.ToolTipIcon.Info);
        }
    }
    void InitTray(){
        var menu=new Forms.ContextMenuStrip();
        Forms.ToolStripMenuItem Item(string name,Action click){
            var m=new Forms.ToolStripMenuItem(name);
            m.Click+=(_,_)=>Dispatcher.InvokeAsync(click);
            menu.Items.Add(m);return m;
        }
        Item("打开轻按",ShowPanel);
        menu.Items.Add(new Forms.ToolStripSeparator());
#if !LITE
        HwndSource.FromHwnd(hwnd).AddHook(ShortcutMessage);
        micOption=Item("仅收音   ·   VB-CABLE",()=>SelectMode(true));
        textOption=Item("自动识别   ·   松开出字",()=>SelectMode(false));
        menu.Items.Add(new Forms.ToolStripSeparator());
        shortcutOption=Item("切换快捷键",()=>{SetShortcut(!registered);Save();});
#endif
        Item("语音设置",()=>{ShowPanel();Go(2);});
        Item("浮窗外观",()=>{ShowPanel();Go(6);});
        Item("按键设置",()=>{ShowPanel();Go(3);});
        menu.Items.Add(new Forms.ToolStripSeparator());
        Item(FeedbackLabel,OpenFeedback);
        Item("退出轻按",ExitApp);
        var icon=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!)??System.Drawing.SystemIcons.Application;
        tray=new Forms.NotifyIcon{Icon=icon,ContextMenuStrip=menu,Text="轻按",Visible=true};
        tray.MouseDoubleClick+=(_,e)=>{if(e.Button==Forms.MouseButtons.Left)Dispatcher.InvokeAsync(ShowPanel);};
        tray.BalloonTipClicked+=(_,_)=>Dispatcher.InvokeAsync(ShowPanel);
#if !LITE
        SetShortcut(cfg.Hotkey);
#endif
        RefreshTray();
        var signal=new EventWaitHandle(false,EventResetMode.AutoReset,RestoreEvent);
        var listener=ThreadPool.RegisterWaitForSingleObject(signal,(_,_)=>Dispatcher.InvokeAsync(ShowPanel),null,Timeout.Infinite,false);
        StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized)HideToTray();};
        Closing+=(_,e)=>{
            if(!quitting&&!Dispatcher.HasShutdownStarted&&tray?.Visible==true){
                e.Cancel=true;HideToTray();
            }
        };
        Application.Current.SessionEnding+=(_,_)=>quitting=true;
        Closed+=(_,_)=>{
            listener.Unregister(null);signal.Dispose();
#if !LITE
            if(registered)UnregisterHotKey(hwnd,HotkeyId);
#endif
            if(tray!=null){tray.Visible=false;tray.Dispose();tray=null;}
            menu.Dispose();icon.Dispose();
        };
    }
}
