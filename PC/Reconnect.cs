using System.IO;
using System.Text.Json;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Microsoft.Win32;

partial class Dashboard {
    static string SavedBandFile=>Path.Combine(folder,"bracelet.bin");
    Candidate savedBand,currentBand;
    bool paused;
    long retryAt,lastPacket;
    int attempts;
    bool AutoActive=>savedBand!=null&&!paused&&!done;
    void LoadBand(){
        SystemEvents.PowerModeChanged+=PowerChanged;
        Closed+=(_,_)=>SystemEvents.PowerModeChanged-=PowerChanged;
        try{
            if(!File.Exists(SavedBandFile))return;
            var item=JsonSerializer.Deserialize<Candidate>(Load(SavedBandFile));
            if(item==null||item.Address==0||item.Address>0xFFFFFFFFFFFF||item.Name==null||item.Name.Length>100||!Enum.IsDefined(item.Kind))throw new InvalidDataException();
            savedBand=item;ListenForBand();
        }catch{bleNote="Mémoire Bluetooth illisible. Choisis à nouveau ton bracelet.";}
    }
    void PowerChanged(object sender,PowerModeChangedEventArgs e){
        if(e.Mode!=PowerModes.Resume||Dispatcher.HasShutdownStarted)return;
        Dispatcher.InvokeAsync(()=>{
            if(AutoActive && bleMode!="connecting" && (bleMode!="live" || Pulse.Expired(Environment.TickCount64,lastBeat))){
                attempts=0;ListenForBand();
            }
        });
    }
    void RememberBand(){
        if(currentBand==null||measure==null||bleMode is not ("waiting" or "live"))return;
        try{
            Store(SavedBandFile,JsonSerializer.SerializeToUtf8Bytes(currentBand));
            savedBand=currentBand;paused=false;attempts=0;
            PublishLive();Tell("Reconnexion activée pour ce bracelet.");
        }catch{Tell("Impossible de mémoriser le bracelet.");}
    }
    void ForgetBand(){
        try{File.Delete(SavedBandFile);}
        catch{Tell("Impossible de supprimer le bracelet mémorisé.");return;}
        pulseHistory.Clear();savedBand=null;paused=false;attempts=0;
        if(bleMode is "standby" or "retry" or "connecting")ResetLive("Reconnexion désactivée");
        else PublishLive();
        Tell("Bracelet oublié. Reconnexion désactivée.");
    }
    void PauseBand(){
        pulseHistory.Clear();
        paused=savedBand!=null;
        ResetLive(paused?"Reconnexion en pause jusqu’à la prochaine ouverture":"Bluetooth arrêté");
    }
    void ListenForBand(){
        if(!AutoActive)return;
        ResetLive("",false);
        bleMode="standby";deviceLabel=savedBand.Name;bleNote="En attente du bracelet à proximité";since=Environment.TickCount64;
        try{
            watcher=new BluetoothLEAdvertisementWatcher{ScanningMode=BluetoothLEScanningMode.Passive};
            watcher.Received+=Seen;watcher.Stopped+=Stopped;watcher.Start();tick.Start();PublishLive();
        }catch{LinkLost("Bluetooth indisponible");}
    }
    void LinkLost(string reason){
        if(!AutoActive){ResetLive(reason);return;}
        ResetLive("",false);
        int seconds=RetryPlan.Delay(attempts++);
        bleMode="retry";deviceLabel=savedBand.Name;bleNote=reason+" · Nouvel essai dans "+seconds+" s";
        retryAt=Environment.TickCount64+seconds*1000;tick.Start();PublishLive();
    }
}
