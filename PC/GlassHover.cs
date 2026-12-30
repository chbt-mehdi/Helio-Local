using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

sealed partial class Glass {
 [StructLayout(LayoutKind.Sequential)] struct CursorPosition {public int x,y;}
 [DllImport("user32.dll")] static extern bool GetCursorPos(out CursorPosition point);
 readonly Canvas view=new(),overlay=new(){IsHitTestVisible=false};
 readonly DispatcherTimer pointer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(150)};
 GlassTrace trace;
 bool hover=true;
 PointData shown;
 void Arm(){
    if(!IsVisible||!hover||trace==null){pointer.Stop();ClearHint();return;}
    pointer.Start();Probe();
 }
 void ClearHint(){
    if(shown!=null){overlay.Children.Clear();shown=null;}
 }
 void Probe(){
    Point p;
    try{
       if(!IsVisible||!overlay.IsLoaded||!GetCursorPos(out var pos)){ClearHint();return;}
       p=overlay.PointFromScreen(new Point(pos.x,pos.y));
    }catch(InvalidOperationException){ClearHint();return;}
    bool near=p.X>=0&&p.X<=GlassFace.W&&p.Y>=124&&p.Y<=218;
    int ms=near?33:150;
    if(pointer.Interval.TotalMilliseconds!=ms)pointer.Interval=TimeSpan.FromMilliseconds(ms);
    var sample=trace?.Nearest(p.X,p.Y);
    if(sample==null){ClearHint();return;}
    double x=trace.X(sample),y=trace.Y(sample);
    if(shown==sample && overlay.Children[0] is Line old && old.X1==x && Canvas.GetTop(overlay.Children[1])==y-5)return;
    ClearHint();
    var ink=new SolidColorBrush(Color.FromRgb(255,135,156));
    overlay.Children.Add(new Line{X1=x,X2=x,Y1=146,Y2=202,Stroke=ink,Opacity=.65,StrokeDashArray=new DoubleCollection{3,3}});
    var dot=new Ellipse{Width=10,Height=10,Fill=ink,Stroke=Brushes.White,StrokeThickness=2};
    Canvas.SetLeft(dot,x-5);Canvas.SetTop(dot,y-5);overlay.Children.Add(dot);
    var label=new TextBlock{FontSize=13,FontFamily=new FontFamily("Segoe UI"),FontWeight=FontWeights.SemiBold,Foreground=Brushes.White};
    label.Inlines.Add(Stats.Local(sample.Time).ToString("HH:mm:ss")+"   ");
    label.Inlines.Add(new System.Windows.Documents.Run($"{sample.Value:0} bpm"){Foreground=ink});
    var pill=new Border{Background=new SolidColorBrush(Color.FromRgb(13,19,30)),BorderBrush=new SolidColorBrush(Color.FromRgb(80,86,105)),BorderThickness=new(1),CornerRadius=new(11),Padding=new(10,6,10,6),Child=label};
    pill.Measure(new Size(300,60));
    Canvas.SetLeft(pill,x>188?x-pill.DesiredSize.Width-12:x+12);Canvas.SetTop(pill,156);
    overlay.Children.Add(pill);shown=sample;
 }
}
