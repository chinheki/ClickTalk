using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Text;
namespace ClickTalk;
sealed class Buttons:IDisposable {
    [StructLayout(LayoutKind.Sequential)]struct RawDevice{public ushort Page,Usage; public uint Flags;public IntPtr Hwnd;}
    [DllImport("user32")]static extern bool RegisterRawInputDevices(RawDevice[] d,uint n,uint size);
    [DllImport("user32")]static extern uint GetRawInputData(IntPtr h,uint command,byte[]? bytes,ref uint n,uint hsize);
    [DllImport("user32",CharSet=CharSet.Unicode)]static extern uint GetRawInputDeviceInfo(IntPtr device,uint command,StringBuilder? value,ref uint n);
    [StructLayout(LayoutKind.Explicit,Size=40)]struct Input{
        [FieldOffset(0)] public int Type;
        [FieldOffset(8)]public ushort Key;
        [FieldOffset(10)]public ushort Scan;
        [FieldOffset(12)]public uint Flags;
    }
    [DllImport("user32")]static extern uint SendInput(uint count,Input[] data,int size);
    [DllImport("user32")]public static extern IntPtr GetForegroundWindow();
    [StructLayout(LayoutKind.Sequential)]struct GuiInfo{public int size,flags;public IntPtr active,focus,capture,menu,move,caret;public int l,t,r,b;}
    [DllImport("user32")]static extern bool GetGUIThreadInfo(uint thread,ref GuiInfo data);
    public static (IntPtr,IntPtr) Target(){
        GuiInfo g=new(){size=Marshal.SizeOf<GuiInfo>()};
        return (GetForegroundWindow(),GetGUIThreadInfo(0,ref g)?g.focus:IntPtr.Zero);
    }
    public static readonly Dictionary<string,string> Actions=new(){
        ["保留原来的功能"]="",["复制"]="Ctrl+C",["粘贴"]="Ctrl+V",["撤销"]="Ctrl+Z",["全选"]="Ctrl+A",
        ["播放 / 暂停"]="MediaPlayPause",["上一首"]="MediaPreviousTrack",["下一首"]="MediaNextTrack",
        ["音量大"]="VolumeUp",["音量小"]="VolumeDown",["静音"]="VolumeMute",["空格"]="Space",
        ["回车"]="Enter",["取消"]="Escape",["退格"]="Back",["上一页"]="PageUp",["下一页"]="PageDown",
        ["切换窗口"]="Alt+Tab",["显示桌面"]="Win+D",["截图"]="Win+Shift+S",["自定义快捷键"]="Custom"};
    public static ushort[] Parse(string s){
        if(string.IsNullOrWhiteSpace(s))return Array.Empty<ushort>();
        var parts=s.Split('+',StringSplitOptions.TrimEntries);
        if(parts.Length>5)return Array.Empty<ushort>();
        List<ushort> values=new();
        for(int i=0;i<parts.Length;i++){
            var p=parts[i].ToUpperInvariant();
            int v=p switch{"CTRL"=>17,"ALT"=>18,"SHIFT"=>16,"WIN"=>91,"ENTER"=>13,"ESC"=>27,"PGUP"=>33,"PGDN"=>34,
                _=>p.Length==1&&char.IsAsciiDigit(p[0])?p[0]:
                (p.Length>0&&char.IsAsciiLetter(p[0])&&Enum.TryParse<Key>(p,true,out var k)?KeyInterop.VirtualKeyFromKey(k):0)};
            bool mod=v is 16 or 17 or 18 or 91;
            if(v<=0||v>254||v is >=160 and <=165||mod!=(i<parts.Length-1)||values.Contains((ushort)v))return Array.Empty<ushort>();
            values.Add((ushort)v);
        }
        return values.ToArray();
    }
    static bool Send(Input[] items)=>items.Length>0&&SendInput((uint)items.Length,items,40)==items.Length;
    public static bool Chord(string s){
        var keys=Parse(s);
        var down=keys.Select(k=>new Input{Type=1,Key=k,Flags=k is >=33 and <=46 or >=166 and <=183 or 91?1u:0u}).ToArray();
        var up=down.Reverse().Select(i=>{i.Flags|=2;return i;}).ToArray();
        return Send(down.Concat(up).ToArray());
    }
    public static bool TypeText(string text)=>Send(text.SelectMany(c=>new[]{new Input{Type=1,Scan=c,Flags=4},new Input{Type=1,Scan=c,Flags=6}}).ToArray());
    public static string Name(int v,int scan)=>v switch{
        0x26=>"上",0x28=>"下",0x25=>"左",0x27=>"右",13=>"确认",36=>"主页",93=>"菜单",192=>"TV",
        0xA6=>"返回",0xAF=>"音量＋",0xAE=>"音量－",0x74=>"语音",
        255=>scan switch{106=>"返回",48=>"音量＋",46=>"音量－",_=>""},_=>""};
    public static bool Xiaomi(string path,string address)=>(
        path.Contains("VID&012717_PID&32B8")||path.Contains("VID_2717&PID_32B8")||path.Contains("VID&022717_PID&32B8"))&&
        (address.Length==0||path.Contains(address)||!System.Text.RegularExpressions.Regex.IsMatch(path,@"_[0-9A-F]{12}[#\\]"));
    public Action<string> Press=_=>{};
    public string Address="";
    public bool Active;
    public bool Register(IntPtr w)=>RegisterRawInputDevices(new[]{new RawDevice{Page=1,Usage=6,Flags=0x2100,Hwnd=w}},1,(uint)Marshal.SizeOf<RawDevice>());
    readonly HashSet<string> held=new();
    public IntPtr Message(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
        if(msg==0xfe){held.Clear();return IntPtr.Zero;}
        if(msg!=0xff||!Active)return IntPtr.Zero;
        uint n=0;
        if(GetRawInputData(l,0x10000003,null,ref n,24)!=0||n<40||n>1024)return IntPtr.Zero;
        var bytes=new byte[n];
        if(GetRawInputData(l,0x10000003,bytes,ref n,24)!=n||BitConverter.ToUInt32(bytes)!=1)return IntPtr.Zero;
        var dev=(IntPtr)BitConverter.ToInt64(bytes,8);
        if(dev==IntPtr.Zero)return IntPtr.Zero;
        StringBuilder path=new(1024); n=1024;
        if(GetRawInputDeviceInfo(dev,0x20000007,path,ref n)==uint.MaxValue||!Xiaomi(path.ToString().ToUpperInvariant(),Address))return IntPtr.Zero;
        var key=Name(BitConverter.ToUInt16(bytes,30),BitConverter.ToUInt16(bytes,24));
        if(key.Length>0){
            if((bytes[26]&1)!=0)held.Remove(key);
            else if(held.Add(key))Press(key);
        }
        return IntPtr.Zero;
    }
    // Only guard the brief F5 signal associated with an actual ATVV start event.
    delegate IntPtr Hook(int code,IntPtr w,IntPtr data);
    [DllImport("user32")]static extern IntPtr SetWindowsHookExW(int kind,Hook hook,IntPtr module,uint thread);
    [DllImport("user32")]static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32")]static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr w,IntPtr data);
    [DllImport("kernel32")]static extern IntPtr GetModuleHandleW(IntPtr n);
    Hook? hook; IntPtr token;
    readonly System.Windows.Threading.DispatcherTimer guard=new(){Interval=TimeSpan.FromMilliseconds(300)};
    public Buttons(){guard.Tick+=(_,_)=>Clear();}
    public void VoiceGuard(){
        Clear();hook=(code,w,data)=>{
            if(code==0&&Marshal.ReadInt32(data)==116&&(Marshal.ReadInt32(data,8)&16)==0){
                if((Marshal.ReadInt32(data,8)&128)!=0)Clear();
                else{guard.Stop();guard.Interval=TimeSpan.FromSeconds(62);guard.Start();}
                return (IntPtr)1;
            }
            return CallNextHookEx(token,code,w,data);
        };
        token=SetWindowsHookExW(13,hook,GetModuleHandleW(IntPtr.Zero),0);
        guard.Interval=TimeSpan.FromMilliseconds(350);guard.Start();
    }
    public void StopGuard(){guard.Stop();guard.Interval=TimeSpan.FromMilliseconds(160);guard.Start();}
    public void Clear(){guard.Stop();if(token!=IntPtr.Zero)UnhookWindowsHookEx(token);token=IntPtr.Zero;}
    public void Dispose(){Clear();held.Clear();Active=false;}
}


