using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Text.Json;
using System.IO;
using Path=System.IO.Path;

record Layout(bool Enabled=false,string Target="",int X=100,int Y=50,int Scale=100,int Shade=72,bool? Hover=null);
sealed partial class Glass:Window {
 [StructLayout(LayoutKind.Sequential)] internal struct Box{public int left,top,right,bottom;}
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] internal struct Display{
    public int cb;public Box full,work;public int flags;
    [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string device;
    public string Name=>device.Replace(@"\\.\DISPLAY","Écran ")+((flags&1)==0?" · secondaire":" · principal")+$" · {full.right-full.left} × {full.bottom-full.top}";
 }
 delegate bool Each(IntPtr monitor,IntPtr dc,IntPtr rect,IntPtr data);
 [DllImport("user32")] static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr rect,Each cb,IntPtr data);
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern bool GetMonitorInfo(IntPtr monitor,ref Display info);
 [DllImport("user32")]static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int cx,int cy,uint flags);
 [DllImport("user32",EntryPoint="GetWindowLongW")]static extern int GetStyle(IntPtr w,int i);
 [DllImport("user32",EntryPoint="SetWindowLongW")]static extern int SetStyle(IntPtr w,int i,int flags);
 [DllImport("shcore")]static extern int GetDpiForMonitor(IntPtr m,int type,out uint x,out uint y);
 internal record Screen(Display Info,uint Dpi);
 internal static List<Screen> All(){
    List<Screen> list=new();
    EnumDisplayMonitors(0,0,(m,_,_,_)=>{
       Display info=new(){cb=Marshal.SizeOf<Display>()};
       if(GetMonitorInfo(m,ref info)){
         if(GetDpiForMonitor(m,0,out var dpi,out _)!=0||dpi==0)dpi=96;
         list.Add(new(info,dpi));
       }
       return true;
    },0);
    return list.OrderBy(e=>e.Info.device).ToList();
 }
 readonly Border shell=new(){CornerRadius=new(28),BorderThickness=new(1),BorderBrush=new SolidColorBrush(Color.FromArgb(95,222,239,255))};
 readonly IntPtr handle;
 static readonly IntPtr Bottom=new(1);
 public Glass(){
    WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
    Background=Brushes.Transparent;ShowActivated=false;ShowInTaskbar=false;Focusable=false;IsHitTestVisible=false;
    WindowStartupLocation=WindowStartupLocation.Manual;Width=GlassFace.W;Height=GlassFace.H;
    Content=shell;
    var layers=new Grid{Width=GlassFace.W,Height=GlassFace.H};
    layers.Children.Add(view);layers.Children.Add(overlay);
    shell.Child=new Viewbox{Child=layers};
    pointer.Tick+=(_,_)=>Probe();
    IsVisibleChanged+=(_,_)=>Arm();
    Closed+=(_,_)=>pointer.Stop();
    handle=new WindowInteropHelper(this).EnsureHandle();
    SetStyle(handle,-20,GetStyle(handle,-20)|0x08000000|0x80|0x20);
    if((GetStyle(handle,-20)&0x080000A0)!=0x080000A0)throw new InvalidOperationException();
    HwndSource.FromHwnd(handle).AddHook(Hook);
 }
 IntPtr Hook(IntPtr w,int msg,IntPtr wp,IntPtr lp,ref bool handled){
    if(msg==0x84){handled=true;return new IntPtr(-1);}
    if(msg==0x21){handled=true;return new IntPtr(3);}
    if(msg==0x46&&lp!=0){
       int offset=IntPtr.Size*2+16;
       int flags=Marshal.ReadInt32(lp,offset);
       if((flags&4)==0)Marshal.WriteIntPtr(lp,IntPtr.Size,Bottom);
       Marshal.WriteInt32(lp,offset,flags|0x10);
    }
    return 0;
 }
 internal void Place(Screen screen,Layout p){
    hover=p.Hover!=false;Arm();
    var box=screen.Info.work;
    int width=box.right-box.left,height=box.bottom-box.top;
    if(width<160||height<180){Hide();return;}
    double scale=Math.Min(screen.Dpi/96d*p.Scale/100,Math.Min((width-32d)/GlassFace.W,(height-32d)/GlassFace.H));
    int w=(int)Math.Round(GlassFace.W*scale),h=(int)Math.Round(GlassFace.H*scale);
    int x=box.left+16+(width-w-32)*p.X/100,y=box.top+16+(height-h-32)*p.Y/100;
    byte alpha=(byte)(p.Shade*255/100);
    shell.Background=new LinearGradientBrush(Color.FromArgb(alpha,38,49,68),Color.FromArgb(alpha,10,16,27),65);
    if(!SetWindowPos(handle,Bottom,x,y,w,h,0x10))throw new InvalidOperationException();
    if(!IsVisible)Show();
    if(!SetWindowPos(handle,Bottom,x,y,w,h,0x10))Hide();
 }
 internal void Paint(List<GlassMark> marks,GlassTrace current){
    view.Children.Clear();
    foreach(var m in marks){
       Brush ink=new SolidColorBrush((Color)ColorConverter.ConvertFromString(m.ink));
       FrameworkElement e;
       double x=m.x,y=m.y;
       if(m.shape=="text"){
         var t=new TextBlock{Text=m.text,FontSize=m.size,FontFamily=new FontFamily("Segoe UI"),Foreground=ink,FontWeight=m.bold?FontWeights.SemiBold:FontWeights.Normal};
         if(m.width>0){t.Width=m.width;t.TextAlignment=TextAlignment.Right;}
         e=t;
       }else if(m.shape=="dot"){
         e=new Ellipse{Width=m.size*2,Height=m.size*2,Fill=ink};x-=m.size;y-=m.size;
       }else e=new System.Windows.Shapes.Path{Data=Geometry.Parse(m.text),Stroke=ink,StrokeThickness=m.size,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
       Canvas.SetLeft(e,x);Canvas.SetTop(e,y);view.Children.Add(e);
    }
    trace=current;Arm();
 }
}

partial class Dashboard {
 Glass panel;
 Layout layout=new();
 bool privacy,done;
 DateTime painted;
 List<Glass.Screen> monitors=new();
 const string runPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
 static string runValue=>"\""+Environment.ProcessPath+"\" --bureau";
 static bool AtLogin(){
   try{using var k=Registry.CurrentUser.OpenSubKey(runPath);return k?.GetValue("HelioLocal") as string==runValue;}catch{return false;}
 }
 void StartGlass(){
    try{if(File.Exists(deskfile))layout=Checked(JsonSerializer.Deserialize<Layout>(File.ReadAllText(deskfile)));}catch{layout=new();}
    SystemEvents.DisplaySettingsChanged+=Changed;
    SystemEvents.UserPreferenceChanged+=Prefs;
    Closed+=(_,_)=>{
       done=true;SystemEvents.DisplaySettingsChanged-=Changed;SystemEvents.UserPreferenceChanged-=Prefs;
       panel?.Close();
    };
    RefreshGlass();
 }
 void Changed(object o,EventArgs e)=>QueueGlass();
 void Prefs(object o,UserPreferenceChangedEventArgs e){if(e.Category==UserPreferenceCategory.Desktop)QueueGlass();}
 void QueueGlass(){if(!Dispatcher.HasShutdownStarted)Dispatcher.InvokeAsync(()=>{if(!done){panel?.Hide();RefreshGlass();}});}
 static Layout Checked(Layout p){
    if(p==null||p.Target==null||p.Target.Length>40||p.X<0||p.X>100||p.Y<0||p.Y>100||p.Scale<65||p.Scale>150||p.Shade<25||p.Shade>95)throw new InvalidDataException();
    return p;
 }
 void GlassCommand(string cmd){
    if(cmd=="mask"||cmd=="reveal"){privacy=cmd=="mask";RefreshGlass();return;}
    if(cmd=="deskMin"){WindowState=WindowState.Minimized;return;}
    if(cmd=="loginOn"||cmd=="loginOff"){
        try{
            using var k=Registry.CurrentUser.CreateSubKey(runPath);
            if(cmd=="loginOn")k.SetValue("HelioLocal",runValue);
            else if(AtLogin())k.DeleteValue("HelioLocal",false);
        }catch{Tell("Impossible de modifier le démarrage Windows.");}
        RefreshGlass();return;
    }
    if(cmd.StartsWith("glass:")&&cmd.Length<500){
       var p=Checked(JsonSerializer.Deserialize<Layout>(cmd[6..]));
       if(p.Target!=layout.Target&&p.Target!=""&&!monitors.Any(x=>x.Info.device==p.Target))return;
       File.WriteAllText(deskfile+".tmp",JsonSerializer.Serialize(p));File.Move(deskfile+".tmp",deskfile,true);
       layout=p;RefreshGlass();
    }
 }
 void RefreshGlass(){
    if(done)return;
    try{
       monitors=Glass.All();
       var chosen=monitors.FirstOrDefault(x=>layout.Target==""?(x.Info.flags&1)==0:x.Info.device==layout.Target);
       if(!layout.Enabled||chosen==null||privacy)panel?.Hide();
       else{
          panel??=new Glass();
          if(!panel.IsVisible||painted.Date!=DateTime.Today)PaintGlass();
          panel.Place(chosen,layout);
       }
       Post(new {kind="glass",layout,login=AtLogin(),active=panel?.IsVisible==true,
          screens=monitors.Select(x=>new {id=x.Info.device,name=x.Info.Name})});
    }catch{panel?.Hide();Tell("Panneau du bureau indisponible. Vérifie la configuration des écrans.");}
 }
 Stats panelStats; State panelState;
 void PaintGlass(){
   if(done||panel==null||privacy||!layout.Enabled)return;
   try{
     var at=DateTime.Now;
     if(panelStats==null||!ReferenceEquals(panelState,state)||at.Date!=painted.Date){
        panelStats=new Stats(state.Rows,at.Date);panelState=state;
     }
     painted=at;GlassTrace next=null;panel.Paint(GlassFace.Draw(state.Rows,state.Sync,painted,panelStats,bleMode is "live" or "waiting"?beats:null,liveMinutes,t=>next=t),next);
   }
   catch{panel.Hide();Tell("Affichage du bureau suspendu.");}
 }
}
