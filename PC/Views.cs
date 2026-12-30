using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System.Windows;
using System.Windows.Controls;
using System.Reflection;
using System.IO;
using System.Text.Json;

partial class Dashboard{
    readonly WebView2 browser=new(){DefaultBackgroundColor=System.Drawing.Color.FromArgb(13,15,19)};
    DateTime pending,lastDesk;
    bool ready;
    string lastStatus="";
    async Task Boot(){
        try{
            if(File.Exists(Path.Combine(AppContext.BaseDirectory,"WebView2Loader.dll")))CoreWebView2Environment.SetLoaderDllFolderPath(AppContext.BaseDirectory);
            var options=new CoreWebView2EnvironmentOptions("--disable-background-networking --disable-sync");
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(folder,"Interface"),options);
            await browser.EnsureCoreWebView2Async(env);
            var core=browser.CoreWebView2;
            core.Settings.AreDevToolsEnabled=false;
            core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.AreHostObjectsAllowed=false;
            core.Settings.IsGeneralAutofillEnabled=false;
            core.Settings.IsPasswordAutosaveEnabled=false;
            core.Settings.IsStatusBarEnabled=false;
            core.Settings.IsWebMessageEnabled=true;
            core.NewWindowRequested+=(_,e)=>e.Handled=true;
            core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
            core.DownloadStarting+=(_,e)=>e.Cancel=true;
            core.NavigationStarting+=(_,e)=>{if(e.Uri!="about:blank" && !e.Uri.StartsWith("data:text/html",StringComparison.OrdinalIgnoreCase))e.Cancel=true;};
            core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
            core.WebResourceRequested+=(_,e)=>{
                if(e.Request.Uri.StartsWith("http",StringComparison.OrdinalIgnoreCase)||e.Request.Uri.StartsWith("file:",StringComparison.OrdinalIgnoreCase))
                    e.Response=env.CreateWebResourceResponse(null,403,"Local only","");
            };
            core.WebMessageReceived+=(_,e)=>{
                try{
                    var cmd=e.TryGetWebMessageAsString();
                    if(cmd=="ready"){ready=true;RefreshGlass();Render();Connection();PublishLive();return;}
                    if(!ready)return;
                    if(cmd.StartsWith("glass:")||cmd is "mask" or "reveal" or "deskMin" or "loginOn" or "loginOff"){GlassCommand(cmd);return;}
                    if(cmd=="bleRemember"){RememberBand();return;}
                    if(cmd=="bleForget"){ForgetBand();return;}
                    if(cmd=="bleResume"){paused=false;attempts=0;ListenForBand();return;}
                    if(cmd.StartsWith("minutes:")&&int.TryParse(cmd[8..],out var mins)){ChangeMinutes(mins);return;}
                    if(cmd=="bleScan"){BeginScan();return;}
                    if(cmd=="bleStop"){PauseBand();return;}
                    if(cmd.StartsWith("blePick:")&&int.TryParse(cmd[8..],out int choice)){_=StartSensor(choice);return;}
                    if(cmd=="mini"){ToggleMini();return;}
                    if(cmd=="backup"){Archive();return;}
                    if(cmd=="restore"){Recover();return;}
                    if(cmd=="refresh"){
                        if(waiting==null || !auto || key==null){Tell("Active la réception et associe le téléphone dans Réglages.");return;}
                        pending=DateTime.Now.AddMinutes(2);
                        Tell("Demande en attente • garde Helio affiché sur le téléphone en mode bureau.");
                    }
                    if(cmd.StartsWith("ip:") && waiting==null && int.TryParse(cmd[3..],out var id) && id>=0 && id<ips.Items.Count)ips.SelectedIndex=id;
                    Button button=cmd switch{"pair"=>pair,"toggle"=>start,"forget"=>forget,"clear"=>clear,_=>null};
                    if(button?.IsEnabled==true)button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if(cmd.StartsWith("copy:") && cmd.Length<=50000){
                        if(MessageBox.Show(this,"Copier cet aperçu dans le presse-papiers Windows ? Si la synchronisation du presse-papiers est active, Windows peut le partager avec tes autres appareils.","Copie du bilan",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes){
                            Clipboard.SetText(cmd[5..]);Tell("Bilan copié. Aucun envoi effectué par Helio.");
                        }
                    }
                    Connection();
                }catch{Tell("Action impossible. Réessaie dans quelques secondes.");}
            };
            var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
            timer.Tick+=(_,_)=>{
                if(bleMode!="live")pulseHistory.Trim(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                if(panel?.IsVisible==true&&painted.Date!=DateTime.Today)PaintGlass();
                if(pending!=default && pending<DateTime.Now){pending=default;Tell("Demande expirée • vérifie le mode bureau.");}
                Connection();
            };
            Closed+=(_,_)=>{timer.Stop();ready=false;browser.Dispose();};
            timer.Start();
            using var resource=Assembly.GetExecutingAssembly().GetManifestResourceStream("Helio.html");
            core.NavigateToString(new StreamReader(resource).ReadToEnd());
        }catch(Exception e){MessageBox.Show("Interface indisponible. Vérifie Microsoft Edge WebView2 Runtime. "+e.GetType().Name+" "+e.Message);Close();}
    }
    void Post(object data){if(ready)browser.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(data));}
    void Tell(string text)=>Post(new {kind="note",text});
    bool Asked(){
        lastDesk=DateTime.Now;
        if(pending>DateTime.Now){pending=default;Tell("Demande reçue par le téléphone • lecture en cours");return true;}
        return false;
    }
    void Connection(){
        if(!ready)return;
        var json=JsonSerializer.Serialize(new {kind="net",active=waiting!=null,paired=File.Exists(link),desk=lastDesk>DateTime.Now.AddSeconds(-40)&&waiting!=null,
            msg=status.Text,addresses=ips.Items.Cast<ComboBoxItem>().Select(i=>i.Content.ToString()),idx=ips.SelectedIndex,canPair=pair.IsEnabled,canStart=start.IsEnabled});
        if(json!=lastStatus){browser.CoreWebView2.PostWebMessageAsJson(json);lastStatus=json;}
    }
    void Render(){
        PaintGlass();
        if(!ready)return;
        Post(new {kind="data",sync=state.Sync==default?0:state.Sync.ToUnixTimeMilliseconds(),rows=state.Rows.Select(r=>new object[]{r.Kind,r.Time,r.Value})});
    }
}
