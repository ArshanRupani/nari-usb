using System;
internal class Test71 {
    public static int Main() {
        int[] layout={0,2,1,7,5,4,6,3};
        var random=new Random(71);
        var samples=new float[1343*8];
        int[] active=new int[8];
        int length=43200*8;
        if(AudioRoute.Locations.Length!=8)return 1;
        for(int offset=0;offset<length;offset+=1343) {
            int frames=Math.Min(1343,length-offset);
            AudioRoute.Fill(samples,offset,frames,random);
            for(int n=0;n<frames;n++) {
                int frame=n+offset, expected=layout[frame/43200];
                for(int c=0;c<8;c++) {
                    float value=samples[n*8+c];
                    if(float.IsNaN(value) || Math.Abs(value)>0.06501)return 2;
                    if(value!=0) {
                        if(c!=expected || frame%43200<4320 || frame%43200>=33120)return 3;
                        active[c]++;
                    }
                }
            }
        }
        foreach(int count in active) if(count<27000)return 4;
        Console.WriteLine("All 8 channels isolated, fades and gaps checked. Peak under -23 dBFS.");
        return 0;
    }
}
