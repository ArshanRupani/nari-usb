using System;
using System.Diagnostics;
class ValidateRoom {
 static int Peak(float[] a,int c){
   int peak=c;for(int j=c;j<a.Length;j+=2)if(Math.Abs(a[j])>Math.Abs(a[peak]))peak=j;
   return peak/2;
 }
 public static void Main() {
    for(int ch=0;ch<8;ch++) {
        float[] a=new float[8*2048],b=new float[2*2048];a[ch]=1;
        new VirtualRoom(VirtualRoom.Profiles[0]).Process(a,2048,b);
        int l=Peak(b,0),r=Peak(b,1);Console.WriteLine("{0} peaks {1}/{2}",ch,l,r);
        if((ch==0||ch==4||ch==6) && l>=r || (ch==1||ch==5||ch==7) && l<=r || (ch==2||ch==3) && l!=r || Math.Abs(b[2*l])<0.0001) throw new Exception("Direction");
    }
    var x=new float[8*480];var y=new float[2*480];var room=new VirtualRoom(VirtualRoom.Profiles[1]);
    var rng=new Random(5);for(int i=0;i<x.Length;i++) x[i]=(float)(rng.NextDouble()*4-2);
    var clock=Stopwatch.StartNew();
    for(int block=0;block<400;block++) {
      room.Process(x,480,y);
      foreach(float sample in y) if(float.IsNaN(sample)||Math.Abs(sample)>0.871)throw new Exception("Limiter");
    }
    Console.WriteLine("4 seconds all channels processed in "+clock.ElapsedMilliseconds+" ms");
 }
}
