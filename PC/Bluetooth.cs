using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Storage.Streams;
using System.Windows.Threading;

partial class Dashboard {
    sealed record Candidate(ulong Address,BluetoothAddressType Kind,string Name,bool Heart);
    readonly List<Candidate> found=new();
    readonly List<PointData> beats=new();
    readonly PulseWindow pulseHistory=new();
    static string MinutesPath=>System.IO.Path.Combine(folder,"duree-direct.txt");
    int liveMinutes=5;
    void ChangeMinutes(int minutes){
        if(!PulseWindow.Valid(minutes))return;
        liveMinutes=minutes;
        if(bleMode=="live"){beats.Clear();beats.AddRange(pulseHistory.Slice(minutes));}
        PublishLive();
        try{System.IO.File.WriteAllText(MinutesPath,minutes.ToString());}
        catch{Tell("Durée modifiée pour cette session uniquement.");}
    }
    BluetoothLEAdvertisementWatcher watcher;
    BluetoothLEDevice sensor;
    GattDeviceService heartService;
    GattCharacteristic measure;
    int session;
    string bleMode="idle",bleNote="Diffusion du pouls",deviceLabel="";
    long since,lastBeat;
    bool pickingDirty;
    readonly DispatcherTimer tick=new(){Interval=TimeSpan.FromSeconds(1)};
    void InitLive(){
        liveMinutes=PulseWindow.Read(MinutesPath);
        tick.Tick+=(_,_)=>{
            long now=Environment.TickCount64;
            if(bleMode=="retry"&&now>=retryAt)ListenForBand();
            else if(bleMode=="standby"&&now-since>=120000)ListenForBand();
            else if(bleMode=="waiting"&&AutoActive&&RetryPlan.Silent(now,lastPacket))LinkLost("Signal absent");
            else if(bleMode=="scan" && now-since>=25000)EndScan();
            else if(bleMode=="connecting" && now-since>=48000)LinkLost("Délai dépassé · "+bleNote+" "+bleDiagnostic);
            else if(bleMode=="live" && Pulse.Expired(now,lastBeat)){
                beats.Clear();bleMode="waiting";bleNote="Signal interrompu";PublishLive();
            }else if(pickingDirty)PublishLive();
        };
        Closed+=(_,_)=>ResetLive("",false);
        Loaded+=(_,_)=>LoadBand();
    }
    void PublishLive(){
        pickingDirty=false;
        if(done||!ready)return;
        Post(new {kind="ble",minutes=liveMinutes,diagnostic=bleDiagnostic,remembered=savedBand!=null,paused,matched=currentBand!=null&&currentBand.Address==savedBand?.Address&&currentBand.Kind==savedBand?.Kind,mode=bleMode,note=bleNote,device=deviceLabel,
            choices=found.Select((x,i)=>new {id=i,label=x.Name+" · "+(x.Address&65535).ToString("X4")+(x.Heart?" · ♥":""),heart=x.Heart}),
            samples=beats.Select(x=>new double[]{x.Time,x.Value})});
        if(panel?.IsVisible==true&&!privacy)PaintGlass();
    }
    void ReleaseScan(){
        var w=watcher;watcher=null;
        if(w!=null){try{w.Received-=Seen;w.Stopped-=Stopped;w.Stop();}catch{}}
    }
    void ResetLive(string note,bool publish=true){
        session++;currentBand=null;tick.Stop();ReleaseScan();
        DropHandles();
        found.Clear();beats.Clear();deviceLabel="";bleNote=note;bleMode="idle";
        if(publish)PublishLive();
    }
    void BeginScan(){
        pulseHistory.Clear();
        bleDiagnostic="";
        paused=savedBand!=null;
        ResetLive("",false);
        try{
            watcher=new BluetoothLEAdvertisementWatcher{ScanningMode=BluetoothLEScanningMode.Active};
            watcher.Received+=Seen;watcher.Stopped+=Stopped;
            since=Environment.TickCount64;bleMode="scan";bleNote="Recherche Bluetooth…";
            watcher.Start();tick.Start();PublishLive();
        }catch{ResetLive("Recherche indisponible. Vérifie le Bluetooth de Windows.");}
    }
    void Stopped(BluetoothLEAdvertisementWatcher w,BluetoothLEAdvertisementWatcherStoppedEventArgs e){
        Dispatcher.InvokeAsync(()=>{if(w==watcher)LinkLost("Recherche arrêtée. Vérifie le Bluetooth de Windows.");});
    }
    void EndScan(){
        ReleaseScan();tick.Stop();bleMode="pick";
        bleNote=found.Count==0?"Aucun appareil. Active la diffusion dans Zepp.":"Sélectionne ton bracelet.";
        PublishLive();
    }
    void Seen(BluetoothLEAdvertisementWatcher w,BluetoothLEAdvertisementReceivedEventArgs e){
        try{
            var name=new string(e.Advertisement.LocalName.Where(ch=>!char.IsControl(ch)&&char.GetUnicodeCategory(ch)!=System.Globalization.UnicodeCategory.Format).Take(48).ToArray()).Trim();
            var heart=e.Advertisement.ServiceUuids.Contains(GattServiceUuids.HeartRate);
            var addr=e.BluetoothAddress;var type=e.BluetoothAddressType;
            Dispatcher.InvokeAsync(()=>{
                if(w!=watcher)return;
                if(bleMode=="standby"&&AutoActive){
                    if(RetryPlan.Match(savedBand.Address,(int)savedBand.Kind,addr,(int)type))_=ConnectSensor(savedBand);
                    return;
                }
                if(bleMode!="scan")return;
                var idx=found.FindIndex(x=>x.Address==addr);
                if(idx<0){
                    if(found.Count>=160)return;
                    found.Add(new(addr,type,name==""?"Sans nom":name,heart));
                }else{
                    var old=found[idx];var updated=old with{Name=name==""?old.Name:name,Heart=heart||old.Heart};
                    if(old==updated)return;
                    found[idx]=updated;
                }
                pickingDirty=true;
            });
        }catch{}
    }
    async Task StartSensor(int index){
        if(bleMode is not ("scan" or "pick")||index<0||index>=found.Count)return;
        var target=found[index];
        if(savedBand!=null&&RetryPlan.Match(savedBand.Address,(int)savedBand.Kind,target.Address,(int)target.Kind))paused=false;
        await ConnectSensor(target);
    }
    void ConnectionChanged(BluetoothLEDevice d,object e){
        Dispatcher.InvokeAsync(()=>{if(d==sensor&&d.ConnectionStatus==BluetoothConnectionStatus.Disconnected)LinkLost("Bracelet déconnecté");});
    }
    void Beat(GattCharacteristic c,GattValueChangedEventArgs e){
        try{
            using var reader=DataReader.FromBuffer(e.CharacteristicValue);
            var buf=new byte[Math.Min(3u,reader.UnconsumedBufferLength)];reader.ReadBytes(buf);
            int bpm=Pulse.Decode(buf);
            long arrival=Environment.TickCount64,time=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            Dispatcher.InvokeAsync(()=>{
                if(c!=measure||bpm<0||Pulse.Expired(Environment.TickCount64,arrival))return;
                lastPacket=arrival;attempts=0;
                if(bpm==0){beats.Clear();bleMode="waiting";bleNote="Vérifie le contact au poignet";PublishLive();return;}
                if(currentBand==null)return;
                pulseHistory.Add(currentBand.Address,(int)currentBand.Kind,time,bpm);
                beats.Clear();beats.AddRange(pulseHistory.Slice(liveMinutes));
                lastBeat=arrival;bleMode="live";bleNote="En direct";PublishLive();
            });
        }catch{}
    }
}
