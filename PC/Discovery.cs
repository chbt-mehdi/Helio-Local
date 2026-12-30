using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;

partial class Dashboard {
    string bleDiagnostic="";
    static string StatusCode(GattCommunicationStatus state,byte? error)=>
        state.ToString()+(error.HasValue?$" ATT 0x{error.Value:X2}":"");
    void DropHandles(){
        var c=measure;var s=heartService;var d=sensor;
        measure=null;heartService=null;sensor=null;
        try{if(c!=null)c.ValueChanged-=Beat;}catch{}
        try{if(d!=null)d.ConnectionStatusChanged-=ConnectionChanged;}catch{}
        try{s?.Dispose();}catch{}
        try{d?.Dispose();}catch{}
    }
    async Task ConnectSensor(Candidate target){
        ResetLive("",false);
        bleDiagnostic="";currentBand=target;int id=session;since=Environment.TickCount64;
        bleMode="connecting";deviceLabel=target.Name;tick.Start();
        var log=new List<string>();
        for(int pass=0;pass<3;pass++){
            if(id!=session)return;
            string step="Ouverture";
            string failure="";
            bool restricted=false;
            var cache=pass==1?BluetoothCacheMode.Cached:BluetoothCacheMode.Uncached;
            var services=new List<GattDeviceService>();
            try{
                bleNote=$"Connexion au bracelet · {pass+1}/3";PublishLive();
                var d=pass==1?await BluetoothLEDevice.FromBluetoothAddressAsync(target.Address)
                             :await BluetoothLEDevice.FromBluetoothAddressAsync(target.Address,target.Kind);
                if(id!=session){d?.Dispose();return;}
                if(d==null){failure="appareil non joignable";throw new InvalidOperationException();}
                sensor=d;
                if(d.BluetoothAddress!=target.Address || (pass==1 && d.BluetoothAddressType!=target.Kind && target.Kind!=BluetoothAddressType.Unspecified && d.BluetoothAddressType!=BluetoothAddressType.Unspecified)){
                    failure="adresse incohérente";throw new InvalidOperationException();
                }
                step="Services";
                bleNote=$"Lecture des services · {pass+1}/3";PublishLive();
                var result=pass==2?await d.GetGattServicesForUuidAsync(GattServiceUuids.HeartRate,cache)
                                  :await d.GetGattServicesAsync(cache);
                if(result.Status!=GattCommunicationStatus.Success){
                    failure=StatusCode(result.Status,result.ProtocolError);
                    restricted=result.Status==GattCommunicationStatus.AccessDenied;
                    throw new InvalidOperationException();
                }
                foreach(var service in result.Services)services.Add(service);
                if(id!=session)return;
                var hearts=services.Where(x=>x.Uuid==GattServiceUuids.HeartRate).ToList();
                if(hearts.Count==0){failure=$"180D absent ({services.Count} services)";throw new InvalidOperationException();}
                foreach(var service in hearts){
                    step="Ouverture 180D";failure="";
                    if(pass==0){
                        var opened=await service.OpenAsync(GattSharingMode.SharedReadAndWrite);
                        if(id!=session)return;
                        if(opened!=GattOpenStatus.Success&&opened!=GattOpenStatus.AlreadyOpened){failure=opened.ToString();continue;}
                    }
                    step="Mesure 2A37";
                    var chars=pass==2?await service.GetCharacteristicsForUuidAsync(GattCharacteristicUuids.HeartRateMeasurement,cache)
                                     :await service.GetCharacteristicsAsync(cache);
                    if(id!=session)return;
                    if(chars.Status!=GattCommunicationStatus.Success){
                        failure=StatusCode(chars.Status,chars.ProtocolError);
                        restricted=chars.Status==GattCommunicationStatus.AccessDenied;
                        if(restricted)break;
                        continue;
                    }
                    var value=chars.Characteristics.FirstOrDefault(x=>x.Uuid==GattCharacteristicUuids.HeartRateMeasurement);
                    if(value==null){failure="2A37 absente";continue;}
                    var flags=value.CharacteristicProperties;
                    var mode=flags.HasFlag(GattCharacteristicProperties.Notify)?GattClientCharacteristicConfigurationDescriptorValue.Notify:
                        flags.HasFlag(GattCharacteristicProperties.Indicate)?GattClientCharacteristicConfigurationDescriptorValue.Indicate:
                        GattClientCharacteristicConfigurationDescriptorValue.None;
                    if(mode==GattClientCharacteristicConfigurationDescriptorValue.None){failure="aucune notification";continue;}
                    step="Notifications";failure="";
                    heartService=service;services.Remove(service);measure=value;
                    measure.ValueChanged+=Beat;
                    var notify=await value.WriteClientCharacteristicConfigurationDescriptorWithResultAsync(mode);
                    if(id!=session)return;
                    if(notify.Status!=GattCommunicationStatus.Success){
                        failure=StatusCode(notify.Status,notify.ProtocolError);
                        restricted=notify.Status==GattCommunicationStatus.AccessDenied;
                        throw new InvalidOperationException();
                    }
                    d.ConnectionStatusChanged+=ConnectionChanged;
                    lastPacket=Environment.TickCount64;bleDiagnostic="";
                    if(bleMode=="connecting"){bleMode="waiting";bleNote="En attente du pouls";}
                    PublishLive();return;
                }
                throw new InvalidOperationException();
            }catch(Exception ex){
                if(session!=id)return;
                if(failure=="")failure=$"{ex.GetType().Name} 0x{ex.HResult:X8}";
                restricted|=ex is UnauthorizedAccessException;
                log.Add($"{pass+1} · {step} · {failure}");
                bleDiagnostic=string.Join("  /  ",log);
                DropHandles();beats.Clear();bleMode="connecting";
            }finally{foreach(var s in services)try{s.Dispose();}catch{}}
            if(restricted||pass==2)break;
            await Task.Delay(pass==0?900:1400);
        }
        if(id==session)LinkLost("Connexion impossible · "+bleDiagnostic);
    }
}
