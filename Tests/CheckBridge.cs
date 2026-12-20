using System;
using System.Threading;
class RunTest {
 [STAThread] static int Main() {
 var ports=AudioRoute.Read();
 if(ports.Cable==null || ports.Selected(ports.Cable))return 2;
 using(var b=new AudioRoute.Bridge(ports,VirtualRoom.Profiles[0],true)){
   b.Start();
   Console.WriteLine("Running silent sink");
   Thread.Sleep(200);
   AudioRoute.Stream71(ports.Cable,delegate(int i) {},CancellationToken.None);
   Thread.Sleep(250);
   b.Dispose();
   Console.WriteLine("framesets {0} dropped {1} energy {2:f2} error {3}",b.Packets,b.ClippedPackets,b.RenderEnergy,b.Error);
   Console.WriteLine(String.Join(" ",Array.ConvertAll(b.Energy,x=>x.ToString("F2"))));
   if(b.Error!=null || b.RenderEnergy<0.00001 || Array.Exists(b.Energy,x=>x<0.00001))return 3;
 }
 return 0;
 }
}
