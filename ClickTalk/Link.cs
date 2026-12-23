using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Storage.Streams;
using Windows.Security.Cryptography;
namespace ClickTalk;

static class Search {
    public static bool Known(string name){
        var s=name.Trim().Replace(" ","").ToLowerInvariant().Replace("藍","蓝").Replace("遙","遥").Replace("語","语");
        return s is "mirc" or "arn9" or "xiaomibluetoothremote2" or "xiaomibluetoothremote2pro" or "小米蓝牙语音遥控器" or "小米蓝牙遥控器" or "小米蓝牙语音遥控器2" or "小米蓝牙遥控器2" or "小米蓝牙语音遥控器2pro" or "小米蓝牙遥控器2pro";
    }
    public static async Task<DeviceInformation[]> Paired(){
        var list=await DeviceInformation.FindAllAsync(BluetoothLEDevice.GetDeviceSelectorFromPairingState(true));
        return list.Where(x=>Known(x.Name)).ToArray();
    }
    public static DeviceWatcher Nearby()=>DeviceInformation.CreateWatcher(BluetoothLEDevice.GetDeviceSelectorFromPairingState(false),new[]{"System.Devices.Aep.DeviceAddress"},DeviceInformationKind.AssociationEndpoint);
}
sealed class Link:IDisposable {
    public Action<System.Collections.Generic.List<float>,int,bool>? Samples;
    public Action<double> Level=_=>{};
    public Action Started=()=>{};
    public Action<float[]> Ended=_=>{};
    public Action Lost=()=>{};
    public Action Ready=()=>{};
    public bool Muted;
    public bool Disconnected=>device?.ConnectionStatus==BluetoothConnectionStatus.Disconnected;
    public bool Online{get;private set;}
    public bool Recording=>audio!=null;
    public string Address="";
    public string Model="";
    static Guid Id(int n)=>new($"AB5E{n:X4}-5A21-4F05-BC7D-AF01F617B664");
    readonly Dispatcher ui=Dispatcher.CurrentDispatcher;
    readonly DispatcherTimer tick=new(){Interval=TimeSpan.FromMilliseconds(400)};
    BluetoothLEDevice? device;
    GattDeviceService? service;
    GattCharacteristic? tx,ctl,rx;
    bool closed,modern=true,narrow,writing;
    byte session;
    Decoder? audio;
    long lastAudio,lastExtend,start;
    static long Now=>Environment.TickCount64;
    public async Task Open(string id){
        var d=await BluetoothLEDevice.FromIdAsync(id);
        if(closed){d?.Dispose();return;}
        device=d??throw new Exception("无法访问遥控器。请检查蓝牙，按一下方向键再重试。");
        Address=d.BluetoothAddress.ToString("X12");
        var r=await d.GetGattServicesForUuidAsync(Id(1),BluetoothCacheMode.Cached);
        if(closed){foreach(var s in r.Services)s.Dispose();return;}
        if(r.Status!=GattCommunicationStatus.Success||r.Services.Count==0)
            throw new Exception("找不到语音通道。请唤醒遥控器并关闭其他遥控器工具。");
        service=r.Services[0];
        var cs=await service.GetCharacteristicsAsync();
        if(closed)return;
        GattCharacteristic Get(int n)=>cs.Characteristics.FirstOrDefault(c=>c.Uuid==Id(n))??throw new Exception("遥控器没有提供完整的语音功能。");
        tx=Get(2);rx=Get(3);ctl=Get(4);
        rx.ValueChanged+=Receive;ctl.ValueChanged+=Receive;
        await Listen(rx);if(closed)return;
        await Listen(ctl);if(closed)return;
        d.ConnectionStatusChanged+=Connection;
        await Write(new byte[]{10,1,0,0,3,3});
        if(closed)return;
        tick.Tick+=Tick;tick.Start();
        _=ReadModel(d);
    }
    async Task ReadModel(BluetoothLEDevice d){
        try{
            var info=await d.GetGattServicesForUuidAsync(GattServiceUuids.DeviceInformation);
            foreach(var s in info.Services)using(s){
                if(closed)continue;
                var q=await s.GetCharacteristicsForUuidAsync(GattCharacteristicUuids.ModelNumberString);
                if(q.Characteristics.Count==0||closed)continue;
                var data=await q.Characteristics[0].ReadValueAsync();
                if(data.Status==GattCommunicationStatus.Success&&!closed){
                    var name=CryptographicBuffer.ConvertBinaryToString(BinaryStringEncoding.Utf8,data.Value);
                    Model=name.Contains("RC003")?"RC003":name.Contains("RC001")?"RC001":"";
                    if(Online)Ready();
                }
            }
        }catch{}
    }
    static async Task Listen(GattCharacteristic c){
        var mode=c.CharacteristicProperties.HasFlag(GattCharacteristicProperties.Notify)?GattClientCharacteristicConfigurationDescriptorValue.Notify:GattClientCharacteristicConfigurationDescriptorValue.Indicate;
        if(await c.WriteClientCharacteristicConfigurationDescriptorAsync(mode)!=GattCommunicationStatus.Success)
            throw new Exception("接收语音失败，请唤醒遥控器再试。");
    }
    async Task Write(byte[] b){
        if(tx==null||closed)return;
        var mode=tx.CharacteristicProperties.HasFlag(GattCharacteristicProperties.WriteWithoutResponse)?GattWriteOption.WriteWithoutResponse:GattWriteOption.WriteWithResponse;
        var result=await tx.WriteValueAsync(CryptographicBuffer.CreateFromByteArray(b),mode);
        if(result!=GattCommunicationStatus.Success&&!closed)throw new Exception("遥控器没有回应，请靠近电脑。");
    }
    void Connection(BluetoothLEDevice sender,object args)=>ui.InvokeAsync(()=>{if(!closed&&sender.ConnectionStatus==BluetoothConnectionStatus.Disconnected)Lost();});
    void Receive(GattCharacteristic c,GattValueChangedEventArgs args){
        try{
            CryptographicBuffer.CopyToByteArray(args.CharacteristicValue,out byte[] bytes);
            bool control=c.Uuid==Id(4);
            ui.InvokeAsync(()=>{if(!closed)Packet(control,bytes);});
        }catch{}
    }
    public void Packet(bool control,byte[] b){
        if(b.Length==0)return;
        if(!control){
            if(!Muted&&audio!=null&&audio.Samples.Count<16000*60){int begin=audio.Samples.Count;audio.Feed(b);lastAudio=Now;
                double sum=0;for(int i=begin;i<audio.Samples.Count;i++){double v=audio.Samples[i];sum+=v*v;}
                Samples?.Invoke(audio.Samples,begin,narrow);
                Level(Math.Sqrt(sum/(audio.Samples.Count-begin)));}
            return;
        }
        switch(b[0]){
            case 11 when b.Length>=7:
                modern=b[1]>=1;
                narrow=(((modern&&b[3]!=0)?b[3]:b[4])&2)==0;
                Online=true;Ready();break;
            case 8:
                if(Muted)return;
                _=Command(modern?new byte[]{12,0}:new byte[]{12,0,(byte)(narrow?1:2)});break;
            case 4:
                if(!Online){Online=true;Ready();}
                if(b.Length>=3)narrow=b[2]==1;
                session=b.Length>=4?b[3]:(byte)0;
                if(Muted){_=Command(modern?new byte[]{13,session}:new byte[]{13});return;}
                start=lastAudio=lastExtend=Now;audio=new();Started();break;
            case 10 when b.Length>=7:
                audio?.Sync(unchecked((short)((b[4]<<8)|b[5])),b[6]);break;
            case 0:Finish();break;
        }
    }
    async Task Command(byte[] b){
        try{writing=true;await Write(b);}catch{if(!closed)Lost();}finally{writing=false;}
    }
    void Finish(){
        var a=audio;audio=null;
        if(a!=null)Ended(a.Finish(narrow));
    }
    void Tick(object? sender,EventArgs args){
        if(audio==null)return;
        if(Now-lastAudio>2200||Now-start>=60000){
            _=Command(modern?new byte[]{13,session}:new byte[]{13});Finish();
        }else if(modern&&!writing&&Now-lastExtend>=2400){lastExtend=Now;_=Command(new byte[]{14,session});}
    }
    public void Dispose(){
        closed=true;Online=false;audio=null;tick.Stop();
        try{if(rx!=null)rx.ValueChanged-=Receive;if(ctl!=null)ctl.ValueChanged-=Receive;
            if(device!=null)device.ConnectionStatusChanged-=Connection;
            service?.Dispose();device?.Dispose();}catch{}
    }
}

