public class Stats{
    public static bool Stage(PointData r)=>r.Kind is "WAKE" or "UNKNOWN" or "LIGHT" or "DEEP" or "REM" or "ASLEEP";
    public static DateTime Local(long t)=>DateTimeOffset.FromUnixTimeMilliseconds(t).LocalDateTime;
    public static DateTime Day(PointData r)=>Local(r.Kind=="NUIT"?(long)r.Value:r.Time).Date;
    public readonly List<PointData> DayRows,Nights,Phases;
    public PointData Night=>Nights.FirstOrDefault();
    public Stats(List<PointData> all,DateTime day){
        DayRows=all.Where(x=>Day(x)==day.Date).OrderBy(x=>x.Time).ToList();
        Nights=Get("NUIT").OrderByDescending(x=>x.Value-x.Time).ToList();
        Phases=Night==null?new():all.Where(x=>Stage(x)&&x.Time>=Night.Time&&x.Value<=Night.Value).OrderBy(x=>x.Time).ToList();
    }
    public List<PointData> Get(string kind)=>DayRows.Where(x=>x.Kind==kind).ToList();
    public double? Last(string k)=>Get(k).LastOrDefault()?.Value;
    public double? Sum(string k)=>Last(k)==null?null:Get(k).Sum(x=>x.Value);
    public double? Duration(string k)=>Last(k)==null?null:Get(k).Sum(x=>x.Value-x.Time);
    public double? Phase(string k)=>Phases.Count==0?null:Phases.Where(x=>x.Kind==k).Sum(x=>x.Value-x.Time);
    public double? Sleep=>!Phases.Any(r=>r.Kind is "LIGHT" or "DEEP" or "REM" or "ASLEEP")?null:Phase("LIGHT")+Phase("DEEP")+Phase("REM")+Phase("ASLEEP");
    public double? Session=>Night==null?null:Night.Value-Night.Time;
    public double? Rest=>Sum("TOTAL")>=Sum("ACTIVE")?Sum("TOTAL")-Sum("ACTIVE"):null;
    public static string Span(double? ms){
        if(ms==null)return "—";
        var minutes=(int)Math.Round(ms.Value/60000);
        return $"{minutes/60} h {minutes%60:00}";
    }
}
