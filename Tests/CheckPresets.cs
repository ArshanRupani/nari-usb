using System;
class CheckPresets {
 static double Response(int p,int f) {
    var eq=new VirtualRoom.Equalizer(p);
    double sum=0;
    for(int i=0;i<48000;i++){
        float l=(float)Math.Sin(2*Math.PI*i*f/48000),r=0;
        eq.Apply(ref l,ref r);
        if(r!=0 || float.IsNaN(l))throw new Exception("Invalid channel");
        if(i>=24000) sum+=(double)l*l;
    }
    return 10*Math.Log10(sum/12000);
 }
 static double Energy(int trim,int channel){
    var settings=VirtualRoom.Factory(0);
    if(trim>=0)settings.Trim[trim]=6;
    var room=new VirtualRoom(settings);
    float[] x=new float[2048*8],y=new float[4096]; x[channel]=0.05f;
    room.Process(x,2048,y);
    double e=0;foreach(var v in y)e+=v*v;
    if(!(e>0))throw new Exception("Missing signal");
    return e;
 }
 public static int Main(){
  try {
    double max=0;
    for(int p=0;p<4;p++){
        Console.Write("Preset "+p+"  ");
        for(int i=0;i<10;i++){
            double gain=Response(p,VirtualRoom.Frequencies[i]);
            max=Math.Max(max,Math.Abs(gain-VirtualRoom.Targets[p][i]));
            Console.Write("{0:F2} ",gain);
        }Console.WriteLine();
    }
    if(!(max<0.05)) throw new Exception("Center gain error");
    Console.WriteLine("Max center error {0:F5} dB",max);
    for(int c=0;c<8;c++){
        double flat=Energy(-1,c);
        for(int trim=0;trim<8;trim++){
            var db=10*Math.Log10(Energy(trim,c)/flat);
            if(Math.Abs(db-(c==trim?6:0))>0.001)throw new Exception("Wrong channel trim "+c);
        }
    }
    Console.WriteLine("64 trim / input routing assertions passed");
    for(int p=0;p<4;p++) {
        var cfg=VirtualRoom.Factory(p);for(int c=0;c<8;c++)cfg.Trim[c]=12;
        var room=new VirtualRoom(cfg);var noise=new Random(152);
        var x=new float[8*480];var y=new float[480*2];
        for(int i=0;i<x.Length;i++)x[i]=(float)(2*noise.NextDouble()-1);
        for(int j=0;j<25;j++){
            room.Process(x,480,y);
            foreach(float v in y)if(Math.Abs(v)>.871 || float.IsNaN(v))throw new Exception("Limiter");
        }
        room.Reset();Array.Clear(x,0,x.Length);room.Process(x,480,y);
        foreach(float v in y)if(v!=0)throw new Exception("Reset");
    }
    Console.WriteLine("Peak ceiling and reset passed");
    return 0;
  }catch(Exception e){Console.WriteLine(e.Message);return 1;}
 }
}
