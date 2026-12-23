using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
namespace ClickTalk;

// Only open the named VB-CABLE endpoints. Never fall back to speakers or the default mic.
sealed class Cable:IDisposable {
    [StructLayout(LayoutKind.Sequential,Pack=2)]struct Format{
        public ushort tag,channels;public uint rate,bytes;public ushort block,bits,extra;
    }
    [StructLayout(LayoutKind.Sequential)]struct Header{
        public IntPtr data;public uint size,recorded;public UIntPtr user;public uint flags,loops;public IntPtr next,reserved;
    }
    [DllImport("winmm.dll")]static extern uint waveOutGetNumDevs();
    [DllImport("winmm.dll")]static extern uint waveInGetNumDevs();
    [DllImport("winmm.dll")]static extern uint waveOutGetDevCapsW(UIntPtr id,[Out]byte[] caps,uint n);
    [DllImport("winmm.dll")]static extern uint waveInGetDevCapsW(UIntPtr id,[Out]byte[] caps,uint n);
    [DllImport("winmm.dll")]static extern uint waveOutOpen(out IntPtr h,uint id,ref Format f,IntPtr cb,IntPtr user,uint flags);
    [DllImport("winmm.dll")]static extern uint waveOutPrepareHeader(IntPtr h,IntPtr ptr,uint n);
    [DllImport("winmm.dll")]static extern uint waveOutUnprepareHeader(IntPtr h,IntPtr ptr,uint n);
    [DllImport("winmm.dll")]static extern uint waveOutWrite(IntPtr h,IntPtr ptr,uint n);
    [DllImport("winmm.dll")]static extern uint waveOutReset(IntPtr h);
    [DllImport("winmm.dll")]static extern uint waveOutClose(IntPtr h);
    [DllImport("winmm.dll")]static extern uint waveInOpen(out IntPtr h,uint id,ref Format f,IntPtr cb,IntPtr user,uint flags);
    [DllImport("winmm.dll")]static extern uint waveInPrepareHeader(IntPtr h,IntPtr ptr,uint n);
    [DllImport("winmm.dll")]static extern uint waveInUnprepareHeader(IntPtr h,IntPtr ptr,uint n);
    [DllImport("winmm.dll")]static extern uint waveInAddBuffer(IntPtr h,IntPtr ptr,uint n);
    [DllImport("winmm.dll")]static extern uint waveInStart(IntPtr h);
    [DllImport("winmm.dll")]static extern uint waveInReset(IntPtr h);
    [DllImport("winmm.dll")]static extern uint waveInClose(IntPtr h);
    static readonly uint size=(uint)Marshal.SizeOf<Header>();
    static Format Pcm()=>new(){tag=1,channels=1,rate=16000,bytes=32000,block=2,bits=16};
    public static int Find(bool output){
        uint count=output?waveOutGetNumDevs():waveInGetNumDevs();
        uint n=output?84u:80u;
        var caps=new byte[n];
        for(uint i=0;i<count;i++){
            uint status=output?waveOutGetDevCapsW(i,caps,n):waveInGetDevCapsW(i,caps,n);
            if(status!=0)continue;
            string name=System.Text.Encoding.Unicode.GetString(caps,8,64).TrimEnd('\0');
            if(name.StartsWith(output?"CABLE Input (VB-Audio":"CABLE Output (VB-Audio",StringComparison.OrdinalIgnoreCase))return (int)i;
        }
        return -1;
    }
    public static bool Present=>Find(true)>=0&&Find(false)>=0;
    static void Check(uint code){if(code!=0)throw new InvalidOperationException("VB-CABLE 音频错误 "+code);}
    IntPtr handle;
    readonly Queue<IntPtr> submitted=new();
    readonly short[] block=new short[480];int fill;
    public Cable(){
        var id=Find(true);if(id<0)throw new InvalidOperationException("没有找到 CABLE Input");
        var f=Pcm();Check(waveOutOpen(out handle,(uint)id,ref f,IntPtr.Zero,IntPtr.Zero,0));
    }
    static IntPtr Allocate(int count){
        var p=Marshal.AllocHGlobal(checked((int)size+2*count));
        Marshal.StructureToPtr(new Header{data=p+(int)size,size=(uint)(2*count)},p,false);return p;
    }
    void Reclaim(){
        while(submitted.TryPeek(out var p)){
            if((Marshal.PtrToStructure<Header>(p).flags&1)==0)break;
            if(waveOutUnprepareHeader(handle,p,size)!=0)break;
            submitted.Dequeue();Marshal.FreeHGlobal(p);
        }
    }
    void Submit(){
        if(fill==0||handle==IntPtr.Zero)return;
        Reclaim();
        if(submitted.Count>=20)throw new InvalidOperationException("虚拟声卡响应超时");
        var p=Allocate(fill);
        try{
            Marshal.Copy(block,0,p+(int)size,fill);fill=0;
            Check(waveOutPrepareHeader(handle,p,size));Check(waveOutWrite(handle,p,size));submitted.Enqueue(p);
        }catch{waveOutUnprepareHeader(handle,p,size);Marshal.FreeHGlobal(p);throw;}
    }
    public void Feed(List<float> samples,int begin,bool narrow){
        for(int i=begin;i<samples.Count;i++){
            short s=(short)Math.Clamp(samples[i]*49152f,-32768,32767);
            block[fill++]=s;if(fill==block.Length)Submit();
            if(narrow){block[fill++]=s;if(fill==block.Length)Submit();}
        }
    }
    public async Task Drain(){
        try{Submit();for(int i=0;submitted.Count>0&&i<80;i++){await Task.Delay(12);Reclaim();}}finally{Dispose();}
    }
    public void Dispose(){
        if(handle==IntPtr.Zero)return;
        waveOutReset(handle);
        while(submitted.TryDequeue(out var p))if(waveOutUnprepareHeader(handle,p,size)==0)Marshal.FreeHGlobal(p);
        waveOutClose(handle);handle=IntPtr.Zero;
    }
    public static string Loopback(){
        int id=Find(false);if(id<0)throw new Exception("没有找到 CABLE Output");
        using var cable=new Cable();
        var fmt=Pcm();Check(waveInOpen(out var input,(uint)id,ref fmt,IntPtr.Zero,IntPtr.Zero,0));
        var p=Allocate(32000);
        try{
            Check(waveInPrepareHeader(input,p,size));Check(waveInAddBuffer(input,p,size));Check(waveInStart(input));
            Thread.Sleep(160);
            var signal=new List<float>();
            for(int i=0;i<9600;i++)signal.Add((float)(.08*Math.Sin(2*Math.PI*733*i/16000)));
            for(int i=0;i<20;i++){cable.Feed(signal.GetRange(i*480,480),0,false);Thread.Sleep(28);}
            Thread.Sleep(480);Check(waveInReset(input));
            var head=Marshal.PtrToStructure<Header>(p);int n=(int)head.recorded/2;
            var rec=new short[n];Marshal.Copy(head.data,rec,0,n);
            double Amp(int hz){double a=0,b=0;for(int i=0;i<n;i++){double t=2*Math.PI*hz*i/16000;a+=rec[i]*Math.Cos(t);b+=rec[i]*Math.Sin(t);}return Math.Sqrt(a*a+b*b)/Math.Max(1,n);}
            double tone=Amp(733),other=Amp(937);
            if(tone<5||tone<other*5)throw new Exception($"未收到测试信号 ({n} samples, {tone:F1}, {other:F1})");
            return $"VB-CABLE OK: {n} samples, 733 Hz {tone:F1}, 937 Hz {other:F1}";
        }finally{waveInReset(input);waveInUnprepareHeader(input,p,size);waveInClose(input);Marshal.FreeHGlobal(p);}
    }
}
