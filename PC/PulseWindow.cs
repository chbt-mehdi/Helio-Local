internal sealed class PulseWindow {
    readonly List<PointData> buffer=new();
    ulong source;
    int sourceType;
    public static bool Valid(int n)=>n is 1 or 5 or 15 or 30;
    public void Clear(){buffer.Clear();source=0;}
    public void Trim(long t){
        if(buffer.Count==0)return;
        if(t<buffer[^1].Time){Clear();return;}
        int i=0;
        while(i<buffer.Count && t-buffer[i].Time>1800000L)i++;
        if(i>0)buffer.RemoveRange(0,i);
    }
    public void Add(ulong address,int type,long t,int bpm){
        Trim(t);
        if(address!=source||type!=sourceType)Clear();
        source=address;sourceType=type;
        if(buffer.Count>=14400)buffer.RemoveRange(0,100);
        buffer.Add(new("HR",t,bpm));
    }
    public List<PointData> Slice(int minutes){
        if(!Valid(minutes))throw new ArgumentOutOfRangeException(nameof(minutes));
        if(buffer.Count==0)return new();
        long start=buffer[^1].Time-minutes*60000L;
        int i=buffer.FindIndex(x=>x.Time>=start);
        return buffer.GetRange(i,buffer.Count-i);
    }
    public static int Read(string file){
        try{if(int.TryParse(System.IO.File.ReadAllText(file),out int n)&&Valid(n))return n;}catch{}
        return 5;
    }
}
