internal static class RetryPlan{
    public static int Delay(int failures)=>failures switch{0=>2,1=>5,2=>10,3=>20,_=>30};
    public static bool Match(ulong saved,int kind,ulong seen,int other)=>saved!=0&&saved==seen&&kind==other;
    public static bool Silent(long now,long lastPacket)=>now-lastPacket>=25000;
}
