using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.Json;
#if !LITE
using SherpaOnnx;
#endif
using System.Runtime.InteropServices;
namespace ClickTalk;

sealed class Options {
    public string Model {get;set;}="";
    public string Device {get;set;}="";
    public bool CableMode {get;set;}
    public bool Hotkey {get;set;}=true;
    public int OverlaySize {get;set;}=1;
    public int OverlayPlace {get;set;}=4;
    public bool WhitePanel {get;set;}=true;
    public bool EnglishOverlay {get;set;}
    public bool Wave {get;set;}=true;
    public bool VoiceOn {get;set;}=true;
    public bool Traditional {get;set;}=false;
    public bool Insert {get;set;}=true;
    public bool Enabled {get;set;}=true;
    public Dictionary<string,string> Keys {get;set;}=new();
    public static string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClickTalk");
    static string FileName=>Path.Combine(Folder,"settings.json");
    public static Options Read(){
        try{var o=JsonSerializer.Deserialize<Options>(File.ReadAllText(FileName));if(o?.Keys!=null && o.Device!=null && o.Model!=null)return o;}catch{}
        return new();
    }
    public void Save(){
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FileName+".tmp",JsonSerializer.Serialize(this));
        File.Move(FileName+".tmp",FileName,true);
    }
}
sealed class Voice {
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int LCMapStringEx(string locale,uint flags,string src,int n,[Out] char[] dest,int size,IntPtr a,IntPtr b,IntPtr c);
    public static string Traditional(string s){
        if(s.Length==0)return s;
        var output=new char[s.Length*2];
        int n=LCMapStringEx("zh-CN",0x04000000,s,s.Length,output,output.Length,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
        return n>0?new string(output,0,n):s;
    }
    public static Stream Resource(string file)=>Assembly.GetExecutingAssembly().GetManifestResourceStream(file)??throw new IOException("缺少 "+file);
#if !LITE
    OfflineRecognizer? engine;
    static string Extract(string name,string sha){
        Directory.CreateDirectory(Options.Folder);
        var path=Path.Combine(Options.Folder,name);
        bool Valid(string p){using var f=File.OpenRead(p);return Convert.ToHexString(SHA256.HashData(f))==sha;}
        if(name.EndsWith(".onnx")){
            var model=Path.Combine(AppContext.BaseDirectory,name);
            if(File.Exists(model)&&Valid(model))return model;
            throw new IOException("请重新获取完整程序。");
        }
        if(File.Exists(path)&&Valid(path))return path;
        using(var src=Resource(name))using(var dest=File.Create(path+".tmp"))src.CopyTo(dest);
        if(!Valid(path+".tmp"))throw new IOException("模型文件不完整，请重新获取软件。");
        File.Move(path+".tmp",path,true);
        return path;
    }
    public string Text(float[] pcm,bool traditional){
        lock(this){
            if(engine==null){
                var c=new OfflineRecognizerConfig();
                c.ModelConfig.SenseVoice.Model=Extract("model.int8.onnx","C71F0CE00BEC95B07744E116345E33D8CBBE08CEF896382CF907BF4B51A2CD51");
                c.ModelConfig.Tokens=Extract("tokens.txt","F449EB28DC567533D7FA59BE34E2ABCA8784F771850C78A47FB731A31429A1DC");
                c.ModelConfig.SenseVoice.Language="auto";
                c.ModelConfig.SenseVoice.UseInverseTextNormalization=1;
                c.ModelConfig.NumThreads=Math.Clamp(Environment.ProcessorCount/2,1,4);
                c.ModelConfig.Provider="cpu";
                engine=new OfflineRecognizer(c);
            }
            using var stream=engine.CreateStream();
            stream.AcceptWaveform(16000,pcm);
            engine.Decode(stream);
            var s=stream.Result.Text.Trim().Replace("\n"," ").Replace("\r"," ");
            return traditional?Traditional(s):s;
        }
    }
    public static float[] Sample(){
        using var f=Resource("zh.wav");using var r=new BinaryReader(f);
        r.ReadBytes(12);
        while(f.Position<f.Length){
            var id=new string(r.ReadChars(4));int len=r.ReadInt32();
            if(id=="data")return Enumerable.Range(0,len/2).Select(_=>r.ReadInt16()/32768f).ToArray();
            r.ReadBytes(len+(len&1));
        }
        throw new InvalidDataException();
    }
#endif
}
sealed class Decoder {
    static readonly int[] Steps={7,8,9,10,11,12,13,14,16,17,19,21,23,25,28,31,34,37,41,45,50,55,60,66,73,80,88,97,107,118,130,143,157,173,190,209,230,253,279,307,337,371,408,449,494,544,598,658,724,796,876,963,1060,1166,1282,1411,1552,1707,1878,2066,2272,2499,2749,3024,3327,3660,4026,4428,4871,5358,5894,6484,7132,7845,8630,9493,10442,11487,12635,13899,15289,16818,18500,20350,22385,24623,27086,29794,32767};
    static readonly int[] Index={-1,-1,-1,-1,2,4,6,8};
    int predictor,index;
    public readonly List<float> Samples=new();
    public void Sync(short pred=0,int ix=0){predictor=pred;index=Math.Clamp(ix,0,88);}
    void Nibble(int n){
        int step=Steps[index];
        int d=(step>>3)+((n&4)>0?step:0)+((n&2)>0?step>>1:0)+((n&1)>0?step>>2:0);
        predictor=Math.Clamp(predictor+((n&8)!=0?-d:d),-32768,32767);
        index=Math.Clamp(index+Index[n&7],0,88);
        Samples.Add(predictor/32768f);
    }
    public void Feed(byte[] bytes){foreach(byte b in bytes){Nibble(b>>4);Nibble(b&15);}}
    public float[] Finish(bool narrow){
        if(Samples.Count<1600)return Array.Empty<float>();
        float peak=Samples.Max(s=>Math.Abs(s));
        if(peak<.003f)return Array.Empty<float>();
        float g=Math.Min(.88f/peak,8);
        return narrow?Samples.SelectMany(s=>new[]{s*g,s*g}).ToArray():Samples.Select(s=>s*g).ToArray();
    }
}


