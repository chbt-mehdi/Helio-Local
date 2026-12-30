internal static class Pulse {
    public static int Decode(byte[] raw){
        if(raw.Length<2 || ((raw[0]&1)!=0 && raw.Length<3))return -1;
        if((raw[0]&6)==4)return 0;
        return raw[1]+((raw[0]&1)==0?0:256*raw[2]);
    }
    public static bool Expired(long now,long last)=>now-last>=8000;
}
