if(Pulse.Decode([0,78])!=78||Pulse.Decode([1,34,1])!=290||Pulse.Decode([4,92])!=0||Pulse.Decode([6,87,1,2])!=87||Pulse.Decode([1,80])!=-1||Pulse.Decode([])!=-1)throw new Exception("Decode");
if(Pulse.Expired(7999,0)||!Pulse.Expired(8000,0))throw new Exception("Timeout");
var now=DateTimeOffset.Now;
long t=now.ToUnixTimeMilliseconds();
List<PointData> rows=[new("HR",t,71)];
var s=new Stats(rows,now.LocalDateTime);
foreach(int mode in new[]{0,1,2}){
 var parts=GlassFace.Draw(rows,now,now.LocalDateTime,s,mode==0?null:mode==1?[new("HR",t-11000,81),new("HR",t,90)]:[]);
 if(!parts.Any(x=>x.text==new[]{"71","90","En attente"}[mode])||rows.Count!=1||s.Last("HR")!=71)throw new Exception("Display");
}
Console.WriteLine("Pulse, timeout, desktop and history OK");
if(RetryPlan.Match(123,1,124,1)||RetryPlan.Match(123,0,123,1)||!RetryPlan.Match(123,1,123,1)||RetryPlan.Match(0,0,0,0))throw new Exception("Wrong device");
if(!Enumerable.Range(0,7).Select(RetryPlan.Delay).SequenceEqual(new[]{2,5,10,20,30,30,30}))throw new Exception("Backoff");
if(!RetryPlan.Silent(26000,1000)||RetryPlan.Silent(25999,1000))throw new Exception("Silent");
Console.WriteLine("Selection, backoff and silence OK");
var hist=new PulseWindow();
for(int i=0;i<=3600;i++)hist.Add(99,1,t+i*1000L,60+i%15);
foreach(int m in new[]{30,1,15,5,30}){
 var set=hist.Slice(m);
 if(set.Count!=60*m+1||set[^1].Time-set[0].Time!=m*60000L)throw new Exception("Rolling window");
 var face=GlassFace.Draw(rows,now,now.LocalDateTime,s,set,m);
 if(!face.Any(mark=>mark.text==m+" min"))throw new Exception("Panel");
}
hist.Add(99,1,t+3650000,89);
if(hist.Slice(30)[^2].Time!=t+3600000)throw new Exception("Reconnect");
hist.Add(100,1,t+3651000,88);
if(hist.Slice(30).Count!=1)throw new Exception("Changed band");
hist.Trim(t+6000000);
if(hist.Slice(30).Count!=0)throw new Exception("Expiry");
var temp=System.IO.Path.GetTempFileName();
try{
 foreach(var m in new[]{1,5,15,30,0,70}){
   File.WriteAllText(temp,m.ToString());
   if(PulseWindow.Read(temp)!=(PulseWindow.Valid(m)?m:5))throw new Exception("Persistence");
 }
}finally{File.Delete(temp);}
Console.WriteLine("Live ranges, desktop, expiry, source isolation and preferences OK");

var panelReadout=GlassFace.Draw(rows,now,now.LocalDateTime,s,[new("HR",t-1000,70),new("HR",t,75)],5);
if(!panelReadout.Any(mark=>mark.text=="Min 70   Moy. 72,5   Max 75"))throw new Exception("Pulse stats");
Console.WriteLine("Desktop min/mean/max OK");
foreach(int m in new[]{1,5,15,30}){
 GlassTrace trace=null;
 List<PointData> sample=[new("HR",t-60000,60),new("HR",t-59000,70),new("HR",t,80)];
 var marks=GlassFace.Draw(rows,now,now.LocalDateTime,s,sample,m,q=>trace=q);
 if(!marks.Any(a=>a.text.Contains("Moy. 70")))throw new Exception("Average");
 foreach(var pt in sample)if(trace.Nearest(trace.X(pt),trace.Y(pt))!=pt)throw new Exception("Snap");
 if(trace.Nearest((trace.X(sample[1])+346)/2,172)!=null||trace.Nearest(346,220)!=null||trace.Nearest(22,170)!=null)throw new Exception("Empty");
}
GlassTrace fallback=null;
GlassFace.Draw(rows,now,now.LocalDateTime,s,null,1,q=>fallback=q);
if(fallback.Nearest(346,172)?.Time!=t||fallback.Nearest(140,172)!=null)throw new Exception("Zepp");
Console.WriteLine("Widget hover OK");
