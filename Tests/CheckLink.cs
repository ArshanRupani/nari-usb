using System;
class CheckLink{
 static double Test(double f,int level){
    var fx=new VirtualRoom.BassLink();
    float[] samples=new float[480*2];
    double before=0,after=0;
    for(int k=0;k<50;k++){
        for(int i=0;i<480;i++){
            var v=(float)(0.1*Math.Sin((k*480+i)*2*Math.PI*f/48000));
            samples[2*i]=v;samples[2*i+1]=0;
            if(k>9)before+=(double)v*v;
        }
        fx.Process(samples,480,level);
        for(int i=0;i<480;i++){
            double v=samples[2*i];
            if(double.IsNaN(v) || Math.Abs(v)>.87 || samples[2*i+1]!=0)throw new Exception("invalid output");
            if(k>9)after+=v*v;
        }
    }
    return 10*Math.Log10(after/before);
 }
 public static int Main(){try {Run();return 0;} catch(Exception e){Console.WriteLine(e.Message);return 1;}}
 static void Run(){
    foreach(int hz in new[]{50,75,95,140,250,500,1000,3000}){
        Console.Write(hz+" Hz");
        double prev=-100;
        foreach(int value in new[]{1,25,50,75,100}){
            double gain=Test(hz,value);
            Console.Write("  {0}%= {1:f2}dB",value,gain);
            if(gain>0.01 || gain<prev-.001 || (value==100 && gain!=0) || (hz>=500 && gain<-.6) || (hz<100 && value==1 && gain>-18))throw new Exception("gain");
            prev=gain;
        }
        Console.WriteLine();
    }
    var fx=new VirtualRoom.BassLink();var a=new float[2*512];
    for(int j=0;j<130;j++){
        for(int i=0;i<512;i++)a[2*i]=a[2*i+1]=(float)(.86*Math.Sin((j*512+i)*2*Math.PI*60/48000));
        fx.Process(a,512,j%12<6?100:1);
        for(int i=0;i<512;i++)if(Math.Abs(a[2*i])>.871 || float.IsNaN(a[2*i]) || a[2*i]!=a[2*i+1])throw new Exception("unstable");
    }
    Console.WriteLine("Sweeps and stereo isolation passed");
 }
}
