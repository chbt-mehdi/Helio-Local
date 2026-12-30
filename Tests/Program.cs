using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Authentication;
using var cert=Protocol.Create();
using var listener=new TcpListener(IPAddress.Loopback,47651);
listener.Start();
string qrPin=cert.GetCertHashString(HashAlgorithmName.SHA256);
string ticket=Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),link=null;
using var gen=new QRCoder.QRCodeGenerator();
using var data=gen.CreateQrCode("HELIO2|192.0.2.42|"+qrPin+"|"+ticket,QRCoder.QRCodeGenerator.ECCLevel.M);
using var encoder=new QRCoder.PngByteQRCode(data);
File.WriteAllBytes("test.png",encoder.GetGraphic(8));
Console.WriteLine(cert.GetCertHashString(HashAlgorithmName.SHA256)[..24]);
var history=new List<PointData>();
using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(50));
for(int i=0;i<5;i++){
    using var client=await listener.AcceptTcpClientAsync(timeout.Token);
    try{
        await Protocol.Receive(client.GetStream(),cert,"012345",rows=>{
            history=Protocol.Merge(history,rows);
        },timeout.Token);
        if(i<3||history.Count!=4) throw new Exception("Invalid merge or acceptance");
    }
    catch(Exception e) when (i==0 && (e is AuthenticationException || e is IOException) ||
        i==1 && e is UnauthorizedAccessException || i==2 && e is InvalidDataException){}
    if(i<3 && history.Count!=0)throw new Exception("Unexpected write");
    Console.WriteLine("PASS "+i);
}
for(int i=0;i<8;i++){
    using var client=await listener.AcceptTcpClientAsync(timeout.Token);
    if(i==7)link=null;
    bool wrote=false;
    try {
        await Protocol.Paired(client.GetStream(),cert,()=>ticket,()=>link,
           k=>{ticket=null;link=k;},rows=>{wrote=true;history=Protocol.Merge(history,rows);},timeout.Token,()=>i==5);
        if(i!=0 && i!=3 && i!=4 && i!=5 && i!=6)throw new Exception("Unexpected acceptance");
    }catch(UnauthorizedAccessException) when(i==1||i==2||i==7){}
    if(wrote!=(i==3||i==4)||history.Count!=4)throw new Exception("Unexpected state");
    Console.WriteLine("QR PASS "+i);
}
long t=DateTimeOffset.UtcNow.AddMinutes(-15).ToUnixTimeMilliseconds();
var sample=Protocol.Parse(System.Text.Encoding.UTF8.GetBytes($"""[["NUIT",{t-27000000},{t}],["WAKE",{t-27000000},{t-25200000}],["LIGHT",{t-25200000},{t-10800000}],["DEEP",{t-10800000},{t-3600000}],["REM",{t-3600000},{t}],["RHR",{t},63],["STEPS",{t},756],["DIST",{t},560],["TOTAL",{t},2300],["ACTIVE",{t},200],["BR",{t},14],["VO2",{t},40],["EX",{t-600000},{t}]]"""));
var stats=new Stats(Protocol.Merge(sample,sample),Stats.Local(t).Date);
if(stats.Sleep!=25200000||stats.Session!=27000000||stats.Phase("WAKE")!=1800000||stats.Rest!=2100||stats.Sum("STEPS")!=756|| stats.Duration("EX")!=600000)throw new Exception("Stats error");
if(new Stats(history,Stats.Local(history.First().Time).Date).Sleep!=null)throw new Exception("Unknown sleep");
Console.WriteLine("STATS PASS");
var restored=Protocol.Merge(new List<PointData>{new("HR",t,70),new("O2",t,98)},new List<PointData>{new("HR",t,81)});
if(restored.Count!=2||restored.Single(x=>x.Kind=="HR").Value!=81)throw new Exception("Restore error");
Console.WriteLine("RESTORE MERGE PASS");
