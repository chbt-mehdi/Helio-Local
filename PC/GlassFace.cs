using System.Globalization;
record GlassMark(string shape,string ink,double x,double y,string text,double size=0,bool bold=false,double width=0);
static class GlassFace {
 public const int W=376,H=420;
 public static List<GlassMark> Draw(List<PointData> rows,DateTimeOffset sync,DateTime now,Stats cached=null,List<PointData> direct=null,int minutes=1,Action<GlassTrace> plot=null){
    List<GlassMark> a=new();
    const string white="#FAFCFF",grey="#CBD5E4",green="#C3F497",pink="#FF879C",blue="#A7BFFF",cyan="#68DBEF",orange="#FFBF80";
    void T(int x,int y,string text,int size,string color=white,bool bold=false,int width=0)=>a.Add(new("text",color,x,y,text,size,bold,width));
    void P(string path,string color,double size=1.6)=>a.Add(new("path",color,0,0,path,size));
    void Dot(double x,double y,string color,double radius=3)=>a.Add(new("dot",color,x,y,"",radius));
    var fr=CultureInfo.GetCultureInfo("fr-FR");
    var s=cached??new Stats(rows,now.Date);
    string val(double? v)=>v?.ToString("N0",fr)??"—";
    var live=direct!=null;var hr=direct??s.Get("HR");
    T(26,22,"HELIO",14,green,true);T(87,23,"/   LOCAL",12,grey);
    T(202,20,now.ToString("ddd d MMM",fr),14,white,false,146);
    P("M26 55 H350 M26 210 H350 M26 368 H350","#425466",1);
    P("M34 90 C15 77 32 68 34 78 C41 68 52 77 34 90 Z",pink,2);
    T(54,72,live?"Pouls Bluetooth":"Fréquence cardiaque",14,live?green:white,true);
    T(25,94,val(hr.LastOrDefault()?.Value),43,white,true);T(110,119,"bpm",14,pink,true);
    T(202,73,live?(hr.Count==0?"En attente":"● En direct"):hr.Count==0?"Aujourd’hui":"Relevé à "+Stats.Local(hr.Last().Time).ToString("HH:mm"),12,grey,false,146);
    if(hr.Count>0){
       long length=live?minutes*60000L:10800000,right=hr.Last().Time,left=right-length;
       var points=hr.Where(p=>p.Time>=left).ToList();
       var lo=points.Min(r=>r.Value);var hi=points.Max(r=>r.Value);
       T(156,100,$"{(live?minutes+" min":"3 h")}",12,grey,false,192);
       string avg=points.Average(r=>r.Value).ToString("0.#",fr);
       T(143,123,$"Min {lo:0}   Moy. {avg}   Max {hi:0}",11,grey,false,205);
       var trace=new GlassTrace(points,left,length,lo,hi,live);plot?.Invoke(trace);
       var line=new System.Text.StringBuilder();
       long prev=0;double x=0,y=0;
       foreach(var p in points){
          x=trace.X(p);
          y=trace.Y(p);
          bool gap=prev==0||p.Time-prev>trace.Gap;
          if(gap)Dot(x,y,pink,1.6);
          line.Append(FormattableString.Invariant($"{(gap?"M":"L")}{x:F1},{y:F1} "));prev=p.Time;
       }
       if(points.Count>1)P(line.ToString(),pink,2);
       Dot(x,y,pink,3.6);
    }else T(26,161,live?"En attente du bracelet":"Aucun relevé cardiaque aujourd’hui",13,grey);
    string rest=Stats.Span(s.Sleep??s.Session);
    void Metric(int x,int y,string label,string v,string color){
       Dot(x+4,y+10,color);T(x+16,y,label,13,grey);T(x,y+21,v,22,color,true);
    }
    Metric(26,226,"Pas",val(s.Sum("STEPS")),green);
    Metric(201,226,s.Sleep==null&&s.Session!=null?"Session (avec éveils)":"Sommeil",rest,blue);
    Metric(26,298,"SpO₂",val(s.Last("O2"))+(s.Last("O2")!=null?" %":""),cyan);
    Metric(201,298,"Calories actives",val(s.Sum("ACTIVE"))+(s.Sum("ACTIVE")!=null?" kcal":""),orange);
    Dot(30,393,sync==default?grey:green);
    T(42,384,sync==default?"En attente de réception":"Reçu le "+sync.ToLocalTime().ToString("dd/MM à HH:mm"),12,grey);
    T(214,384,"VFC   "+val(s.Last("VFC"))+(s.Last("VFC")!=null?" ms":""),12,white,true,134);
    return a;
 }
}

sealed class GlassTrace(List<PointData> data,long left,long length,double low,double high,bool live){
 internal long Gap=>live?8000:1800000;
 internal double X(PointData p)=>28+318d*(p.Time-left)/length;
 internal double Y(PointData p)=>172-35*(p.Value-(low+high)/2)/Math.Max(high-low,8);
 internal PointData Nearest(double x,double y){
    if(y<145||y>203||x<23||x>351||data.Count==0)return null;
    int a=0,b=data.Count;
    while(a<b){
       int mid=(a+b)/2;
       if(X(data[mid])<x)a=mid+1;else b=mid;
    }
    var before=a>0?data[a-1]:null;
    var after=a<data.Count?data[a]:null;
    var best=before==null?after:after==null||x-X(before)<X(after)-x?before:after;
    double distance=Math.Abs(X(best)-x);
    if(before==null||after==null)return distance<=5?best:null;
    if(after.Time-before.Time>Gap && distance>0.5)return null;
    return best;
 }
}
