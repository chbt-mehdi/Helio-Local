using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
await Dashboard.Check();
partial class Dashboard {
    record Candidate(ulong Address,BluetoothAddressType Kind,string Name);
    Candidate currentBand;
    int session;
    long since,lastPacket;
    string bleMode,bleNote,deviceLabel;
    BluetoothLEDevice sensor;
    GattDeviceService heartService;
    GattCharacteristic measure;
    List<int> beats=new();
    class Timer{public void Start(){}}
    Timer tick=new();
    void ResetLive(string s,bool unused){session++;DropHandles();}
    void LinkLost(string s){bleMode="failed";bleNote=s;}
    void Beat(){} void ConnectionChanged(){} void PublishLive(){}
    internal static async Task Check(){
       foreach(string test in new[]{"full","cached","targeted","denied","missing","cancel"}){
          BluetoothLEDevice.test=test;BluetoothLEDevice.count=0;
          var app=new Dashboard();
          var request=app.ConnectSensor(new Candidate(5,BluetoothAddressType.Public,"demo"));
          if(test=="cancel")app.ResetLive("",false);
          await request;
          var attempts=BluetoothLEDevice.count;
          if(attempts!=(test switch{"cached"=>2,"missing" or "targeted"=>3,_=>1}))throw new Exception(test+" attempts "+attempts);
          if(test=="cancel"){if(app.sensor!=null||app.measure!=null)throw new Exception(test);}
          else if(test is "denied" or "missing"){
            if(app.bleMode!="failed"||!app.bleNote.Contains(test=="missing"?"180D absent":"AccessDenied"))throw new Exception(test);
          }else if(app.bleMode!="waiting"||app.measure==null)throw new Exception(test);
          Console.WriteLine(test+" PASS");
       }
    }
}
namespace Windows.Devices.Bluetooth {
    enum BluetoothCacheMode{Cached,Uncached}
    enum BluetoothAddressType{Public,Unspecified}
    class BluetoothLEDevice {
       public static int count;public static string test;
       public ulong BluetoothAddress=>5;
       public BluetoothAddressType BluetoothAddressType=>BluetoothAddressType.Public;
       public Action ConnectionStatusChanged;
       public static Task<BluetoothLEDevice> FromBluetoothAddressAsync(ulong addr,BluetoothAddressType kind=BluetoothAddressType.Public){count++;return Task.FromResult(new BluetoothLEDevice());}
       public void Dispose(){}
       public Task<Reply> GetGattServicesAsync(BluetoothCacheMode cache)=>Task.FromResult(new Reply());
       public Task<Reply> GetGattServicesForUuidAsync(int id,BluetoothCacheMode cache)=>Task.FromResult(new Reply());
    }
}
namespace Windows.Devices.Bluetooth.GenericAttributeProfile {
    enum GattSharingMode{SharedReadAndWrite}
    enum GattOpenStatus{Success,AlreadyOpened}
    enum GattCommunicationStatus{Success,AccessDenied}
    enum GattCharacteristicProperties{Notify=1,Indicate=2}
    enum GattClientCharacteristicConfigurationDescriptorValue{Notify,Indicate,None}
    class GattServiceUuids{public const int HeartRate=1;}
    class GattCharacteristicUuids{public const int HeartRateMeasurement=2;}
    class Reply{
       public GattCommunicationStatus Status=>BluetoothLEDevice.test=="denied"?GattCommunicationStatus.AccessDenied:GattCommunicationStatus.Success;
       public byte? ProtocolError=>null;
       public GattDeviceService[] Services=>BluetoothLEDevice.test=="full"||BluetoothLEDevice.test=="cached"&&BluetoothLEDevice.count==2||BluetoothLEDevice.test=="targeted"&&BluetoothLEDevice.count==3?[new()]:[];
       public GattCharacteristic[] Characteristics=>[new()];
    }
    class GattDeviceService{
       public int Uuid=>1;
       public Task<GattOpenStatus> OpenAsync(GattSharingMode mode)=>Task.FromResult(GattOpenStatus.Success);
       public Task<Reply> GetCharacteristicsAsync(BluetoothCacheMode cache)=>Task.FromResult(new Reply());
       public Task<Reply> GetCharacteristicsForUuidAsync(int id,BluetoothCacheMode cache)=>Task.FromResult(new Reply());
       public void Dispose(){}
    }
    class GattCharacteristic{
       public int Uuid=>2;
       public GattCharacteristicProperties CharacteristicProperties=>GattCharacteristicProperties.Notify;
       public Action ValueChanged;
       public Task<Reply> WriteClientCharacteristicConfigurationDescriptorWithResultAsync(GattClientCharacteristicConfigurationDescriptorValue mode)=>Task.FromResult(new Reply());
    }
}
