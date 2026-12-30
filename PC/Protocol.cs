using System.IO;
using System.Buffers.Binary;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;

public record PointData(string Kind,long Time,double Value);
public static class Protocol {
    public static X509Certificate2 Create(){
        using var key=RSA.Create(3072);
        var req=new CertificateRequest("CN=Helio Local",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow.AddYears(3));
    }
    public static List<PointData> Parse(byte[] data){
        using var doc=JsonDocument.Parse(data,new JsonDocumentOptions{MaxDepth=3});
        var rows=new List<PointData>();
        long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        foreach(var a in doc.RootElement.EnumerateArray()){
            if(a.GetArrayLength()!=3 || rows.Count>=200000)throw new InvalidDataException();
            var k=a[0].GetString();long t=a[1].GetInt64();double v=a[2].GetDouble();
            if(t<now-7*86400000L || t>now+3600000 || !double.IsFinite(v) || !(k switch {
                "HR"=>v>0 && v<=500,"O2"=>v>=0 && v<=100,"VFC"=>v>=0 && v<=10000,
                "STEPS" or "DIST" or "TOTAL" or "ACTIVE"=>v>=0 && v<=10000000,
                "RHR" or "VO2" or "BR"=>v>=0 && v<=500,
                "NUIT" or "EX" or "LIGHT" or "DEEP" or "REM" or "WAKE" or "UNKNOWN" or "ASLEEP"=>v>t && v<=now+3600000 && v-t<=172800000 && v==Math.Truncate(v),_=>false
            }))throw new InvalidDataException();
            rows.Add(new(k,t,v));
        }
        if(rows.Count==0)throw new InvalidDataException();
        return rows;
    }
    public static List<PointData> Merge(IEnumerable<PointData> history,List<PointData> rows)=>
        history.Concat(rows).GroupBy(r=>(Stats.Stage(r)?"STAGE":r.Kind,r.Time)).Select(g=>g.Last()).OrderByDescending(r=>r.Time).ToList();
    public static async Task Paired(Stream stream,X509Certificate2 cert,Func<string> ticket,Func<string> key,Action<string> bind,Action<List<PointData>> save,CancellationToken token,Func<bool> request=null){
        using var ssl=new SslStream(stream,false);
        await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions{
            ServerCertificate=cert,EnabledSslProtocols=SslProtocols.Tls13},token);
        byte[] header=new byte[65];await ssl.ReadExactlyAsync(header,token);
        bool pairing=header[0]=='P';
        var expected=pairing?ticket():key();
        if(expected?.Length!=64 || (!pairing && header[0]!='D' && header[0]!='W') ||
           !CryptographicOperations.FixedTimeEquals(header.AsSpan(1),Encoding.ASCII.GetBytes(expected)))
            throw new UnauthorizedAccessException();
        token.ThrowIfCancellationRequested();
        if(header[0]=='W'){
            await ssl.WriteAsync(new byte[]{(byte)(request?.Invoke()==true?3:4)},token);
            return;
        }
        if(pairing){
            string fresh=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            bind(fresh);
            await ssl.WriteAsync(Encoding.ASCII.GetBytes(fresh),token);
            return;
        }
        await Payload(ssl,save,token);
    }
    public static async Task Receive(Stream stream,X509Certificate2 cert,string code,Action<List<PointData>> save,CancellationToken token){
        using var ssl=new SslStream(stream,false);
        await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions{
            ServerCertificate=cert,EnabledSslProtocols=SslProtocols.Tls13},token);
        var pin=new byte[6];await ssl.ReadExactlyAsync(pin,token);
        if(!CryptographicOperations.FixedTimeEquals(pin,Encoding.ASCII.GetBytes(code)))throw new UnauthorizedAccessException();
        await Payload(ssl,save,token);
    }
    static async Task Payload(SslStream ssl,Action<List<PointData>> save,CancellationToken token){
        await ssl.WriteAsync(new byte[]{1},token);
        var len=new byte[4];await ssl.ReadExactlyAsync(len,token);
        int n=BinaryPrimitives.ReadInt32BigEndian(len);
        if(n<2||n>8*1024*1024)throw new InvalidDataException();
        var data=new byte[n];await ssl.ReadExactlyAsync(data,token);
        var rows=Parse(data);
        token.ThrowIfCancellationRequested();
        save(rows);
        await ssl.WriteAsync(new byte[]{2},token);
    }
}
