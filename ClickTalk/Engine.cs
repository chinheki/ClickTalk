#if !LITE
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.IO;
using System.Text;
using System.Threading;
namespace ClickTalk;
// A private child process keeps the model's native allocations out of the idle UI.
sealed class Engine:IDisposable {
    Process? worker;
    BinaryReader? rx;
    BinaryWriter? tx;
    int generation;
    public static void Serve(){
        using var input=new BinaryReader(Console.OpenStandardInput(),Encoding.UTF8);
        using var output=new BinaryWriter(Console.OpenStandardOutput(),Encoding.UTF8);
        Options.Folder=Environment.GetEnvironmentVariable("CLICKTALK_CACHE")??Options.Folder;
        var voice=new Voice();
        try{
            while(true){
                int n=input.ReadInt32();
                if(n<=0||n>1000000)break;
                bool traditional=input.ReadBoolean();
                var data=input.ReadBytes(n*sizeof(float));
                if(data.Length!=n*sizeof(float))break;
                var samples=new float[n];Buffer.BlockCopy(data,0,samples,0,data.Length);
                output.Write(voice.Text(samples,traditional));output.Flush();
            }
        }catch(EndOfStreamException){}catch(Exception){Environment.ExitCode=1;}
    }
    public string Text(float[] samples,bool traditional){
        lock(this){
            try{
                if(worker==null||worker.HasExited){
                    Dispose();
                    var start=new ProcessStartInfo(Environment.ProcessPath!,"--recognizer"){
                        UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
                    };start.Environment["CLICKTALK_CACHE"]=Options.Folder;worker=Process.Start(start)??throw new IOException();
                    tx=new BinaryWriter(worker.StandardInput.BaseStream,Encoding.UTF8,true);
                    rx=new BinaryReader(worker.StandardOutput.BaseStream,Encoding.UTF8,true);
                }
                var data=new byte[samples.Length*sizeof(float)];
                Buffer.BlockCopy(samples,0,data,0,data.Length);
                tx!.Write(samples.Length);tx.Write(traditional);tx.Write(data);tx.Flush();
                var response=Task.Run(rx!.ReadString).WaitAsync(TimeSpan.FromSeconds(45)).GetAwaiter().GetResult();
                _=Timeout(++generation);
                return response;
            }catch{Dispose();throw;}
        }
    }
    async Task Timeout(int ticket){
        await Task.Delay(30000).ConfigureAwait(false);
        lock(this){if(ticket==generation)Dispose();}
    }
    public void Dispose(){
        lock(this){
            generation++;
            try{worker?.StandardInput.BaseStream.Close();}catch{}
            try{worker?.Dispose();}catch{}
            worker=null;tx=null;rx=null;
        }
    }
}
#endif
