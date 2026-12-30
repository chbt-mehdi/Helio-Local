using System.IO;
using QRCoder;
using System.Windows.Media.Imaging;
using System.Text;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Path=System.IO.Path;

record State(DateTimeOffset Sync,List<PointData> Rows);
partial class Dashboard:Window {
    static readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HelioLocal");
    // Resolve dependent paths on demand across all parts of Dashboard.
    static string db=>Path.Combine(folder,"mesures.bin");
    static string identity=>Path.Combine(folder,"pc.bin");
    static string link=>Path.Combine(folder,"redmi.bin");
    static string deskfile=>Path.Combine(folder,"bureau.json");
    static byte[] Load(string file)=>ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
    static void Store(string file,byte[] b){
        File.WriteAllBytes(file+".tmp",ProtectedData.Protect(b,null,DataProtectionScope.CurrentUser));
        File.Move(file+".tmp",file,true);
    }
    static X509Certificate2 Certificate(){
        if(!File.Exists(identity)){
            using var fresh=Protocol.Create();
            Store(identity,fresh.Export(X509ContentType.Pfx));
        }
        return X509CertificateLoader.LoadPkcs12(Load(identity),null,X509KeyStorageFlags.UserKeySet);
    }
    State state=new(default,new());
    readonly StackPanel main=new(){Margin=new Thickness(32,22,32,22)}, report=new();
    readonly ComboBox ips=new(){MinWidth=160,FontSize=16,Padding=new Thickness(8)};
    readonly Button start=new(){Content="Ouvrir la réception",Padding=new Thickness(16,9,16,9),Margin=new Thickness(12,0,12,0)};
    readonly Button clear=new(){Content="Effacer les mesures",Padding=new Thickness(12,9,12,9)};
    readonly TextBlock status=Label("",16,"75E6C2");
    CancellationTokenSource waiting;
    static Brush B(string c)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+c));
    static TextBlock Label(string s,double size=15,string color="D8E6F4")=>new(){
        Text=s,FontSize=size,Foreground=B(color),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,6)};
    static Border Card(UIElement child)=>new(){Background=B("162536"),CornerRadius=new CornerRadius(12),Padding=new Thickness(16),Margin=new Thickness(0,6,8,6),Child=child};
    static bool Local(IPAddress ip){
        var a=ip.GetAddressBytes();
        return a.Length==4 && (a[0]==10||a[0]==192&&a[1]==168||a[0]==172&&a[1]>=16&&a[1]<=31);
    }
    public Dashboard(){
        Title="Helio Local  •  Version 1.0";Width=1400;Height=940;MinWidth=780;MinHeight=560;
        Background=B("0B1420");FontFamily=new FontFamily("Segoe UI");WindowStartupLocation=WindowStartupLocation.CenterScreen;WindowState=WindowState.Maximized;
        Content=browser;InitLive();
        Directory.CreateDirectory(folder);
        if(File.Exists(db)) state=JsonSerializer.Deserialize<State>(Load(db))??throw new InvalidDataException();
        if(Environment.GetCommandLineArgs().Contains("--bureau"))WindowState=WindowState.Minimized;
        Loaded+=async (_,_)=>{StartGlass();await Boot();};
        main.Children.Add(report);
        main.Children.Add(Label("Transfert depuis le téléphone",21));
        main.Children.Add(Label("Sélectionne Ethernet. Après association, laisse Helio ouvert ou réduit pour recevoir les mesures.",14,"A8BCD2"));
        var bar=new WrapPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,8,0,6)};
        foreach(var nic in NetworkInterface.GetAllNetworkInterfaces().Where(x=>x.OperationalStatus==OperationalStatus.Up)
            .OrderByDescending(n=>n.NetworkInterfaceType==NetworkInterfaceType.Ethernet))
            foreach(var x in nic.GetIPProperties().UnicastAddresses.Where(x=>Local(x.Address)))
                ips.Items.Add(new ComboBoxItem{Content=nic.Name.Substring(0,Math.Min(18,nic.Name.Length))+"   "+x.Address,Tag=x.Address});
        if(ips.Items.Count>0)ips.SelectedIndex=0;
        bar.Children.Add(ips);bar.Children.Add(pair);bar.Children.Add(start);bar.Children.Add(clear);
        main.Children.Add(bar);main.Children.Add(status);
        main.Children.Add(forget);
        forget.IsEnabled=File.Exists(link);
        pair.IsEnabled=ips.Items.Count>0;
        pair.Click+=(_,_)=>{ if(waiting==null) _=Listen(true); else if(auto) ShowCode(); };
        forget.Click+=(_,_)=>{
            if(MessageBox.Show("Révoquer le téléphone et arrêter la réception ?","Helio",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            waiting?.Cancel();qr?.Close();
            try{File.Delete(link);forget.IsEnabled=false;status.Text="Téléphone dissocié.";}
            catch{status.Text="Impossible de supprimer l’association.";}
        };
        Loaded+=(_,_)=>{
            if(!File.Exists(link))return;
            try{
                var ip=ReadLink()[0];
                foreach(ComboBoxItem item in ips.Items)if(item.Tag.ToString()==ip){ips.SelectedItem=item;_=Listen(true);return;}
                status.Text="Adresse Ethernet modifiée. Refais l’association.";
            }catch{status.Text="Association illisible. Refais l’association.";}
        };
        status.Text=ips.Items.Count>0?"Réception fermée  •  consultation hors ligne":"Aucune IPv4 privée. Vérifie Ethernet et relance.";
        start.IsEnabled=ips.Items.Count>0;
        start.Click+=async (_,_)=>{if(waiting!=null)waiting.Cancel();else await Listen(File.Exists(link));};
        Closing+=(_,_)=>waiting?.Cancel();
        clear.Click+=(_,_)=>{
            if(MessageBox.Show("Supprimer tout l’historique de ce PC ?","Helio Local",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            try{File.Delete(db+".tmp");File.Delete(db);state=new(default,new());Render();status.Text="Historique supprimé.";}
            catch{status.Text="Suppression impossible. Vérifie le dossier local.";}
        };
        Render();
    }
    static string Date(long t)=>DateTimeOffset.FromUnixTimeMilliseconds(t).ToLocalTime().ToString("dd/MM HH:mm");
    string[] ReadLink()=>Encoding.ASCII.GetString(Load(link)).Split('|');
    Button pair=new(){Content="Associer par QR",Margin=new Thickness(8,0,0,0),Padding=new Thickness(10,7,10,7)};
    Button forget=new(){Content="Dissocier le téléphone",HorizontalAlignment=HorizontalAlignment.Left,Padding=new Thickness(8,4,8,4)};
    bool auto;
    Window qr;
    string ticket,key,endpoint;
    DateTimeOffset until;
    void ShowCode(){
        qr?.Close();
        ticket=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        until=DateTimeOffset.UtcNow.AddMinutes(3);
        using var maker=new QRCodeGenerator();
        using var data=maker.CreateQrCode(endpoint+"|"+ticket,QRCodeGenerator.ECCLevel.M);
        using var encoder=new PngByteQRCode(data);
        using var stream=new MemoryStream(encoder.GetGraphic(8));
        var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
        image.StreamSource=stream;image.EndInit();
        var area=new StackPanel{Margin=new Thickness(20)};
        area.Children.Add(Label("Association  •  3 minutes",21,"75E6C2"));
        area.Children.Add(Label("Dans Helio Local, touche « Scanner le QR du PC ». Garde ce code privé. Un nouveau lien remplace le précédent."));
        area.Children.Add(new Image{Source=image,Width=340,Height=340});
        var w=new Window{Owner=this,Title="Helio Local",Content=area,Width=430,Height=535,Background=Background,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        qr=w;
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMinutes(3)};
        timer.Tick+=(_,_)=>w.Close();
        w.Closed+=(_,_)=>{timer.Stop();ticket=null;qr=null;if(key==null)waiting?.Cancel();};
        w.Show();timer.Start();
    }
    async Task Listen(bool continuous){
        using var cancel=new CancellationTokenSource();
        waiting=cancel;auto=continuous;ips.IsEnabled=false;start.Content="Arrêter";pair.IsEnabled=auto;
        if(!auto)cancel.CancelAfter(TimeSpan.FromMinutes(3));
        try{
            var ip=(IPAddress)((ComboBoxItem)ips.SelectedItem).Tag;
            using var cert=Certificate();
            string hex=cert.GetCertHashString(HashAlgorithmName.SHA256);
            endpoint="HELIO2|"+ip+"|"+hex;
            key=null;
            if(continuous && File.Exists(link)){
                try{var saved=ReadLink();if(saved[0]==ip.ToString())key=saved[1];}catch{}
            }
            using var server=new TcpListener(ip,47651);
            server.Start(3);
            string code=RandomNumberGenerator.GetInt32(1000000).ToString("D6");
            if(!auto)status.Text=$"Manuel  •  {ip}  •  Code {code}  •  Empreinte {hex[..24]}";
            else {
                status.Text="Réception active  •  "+ip;
                if(key==null)ShowCode();
            }
            do{
                using var client=await server.AcceptTcpClientAsync(cancel.Token);
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel.Token);
                timeout.CancelAfter(TimeSpan.FromSeconds(20));
                try{
                    if(!Local(((IPEndPoint)client.Client.RemoteEndPoint).Address))throw new UnauthorizedAccessException();
                    void Save(List<PointData> rows){
                        var next=new State(DateTimeOffset.Now,Protocol.Merge(state.Rows,rows));
                        Store(db,JsonSerializer.SerializeToUtf8Bytes(next));state=next;pending=default;Tell("Réception confirmée à "+DateTime.Now.ToString("HH:mm:ss"));Render();
                        status.Text=auto?"Transfert enregistré  •  réception active":"Transfert enregistré  •  réception fermée";
                    }
                    if(auto)await Protocol.Paired(client.GetStream(),cert,()=>DateTimeOffset.UtcNow<until?ticket:null,()=>key,
                        fresh=>{
                            Store(link,Encoding.ASCII.GetBytes(ip+"|"+fresh));key=fresh;ticket=null;
                            qr?.Close();forget.IsEnabled=true;
                            status.Text="Téléphone associé  •  réception active";
                        },Save,timeout.Token,Asked);
                    else await Protocol.Receive(client.GetStream(),cert,code,Save,timeout.Token);
                }catch(Exception e) when(auto && !cancel.IsCancellationRequested){
                    status.Text="Tentative interrompue • "+e.GetType().Name+" • réception active";
                }
            }while(auto && !cancel.IsCancellationRequested);
        }catch(OperationCanceledException){status.Text="Réception fermée.";}
        catch(Exception e){status.Text="Réception interrompue • "+e.GetType().Name;}
        finally{pending=default;qr?.Close();waiting=null;ips.IsEnabled=pair.IsEnabled=true;start.Content=File.Exists(link)?"Reprendre":"Ouvrir la réception";}
    }
    [STAThread] static void Main(){
        using var mutex=new Mutex(true,@"Local\HelioLocal01",out var first);
        if(!first)return;
        try{new Application().Run(new Dashboard());}
        catch(Exception e){
            var cause=e.GetBaseException();
            string origin=e is TypeInitializationException init ? init.TypeName : e.GetType().Name;
            MessageBox.Show($"Conserve le dossier HelioLocal.\n{origin} · {cause.GetType().Name} (0x{cause.HResult:X8})","Helio Local 1.0 • Démarrage impossible");
        }
    }
}
