// build.ps1 replaces Headset.cs with this in-memory device.
using System;
using System.Windows.Forms;
using System.Drawing;
using System.Threading;
using System.Linq;
class Headset : IDisposable {
    public static bool Cable=true, Busy=true;
    public static int Writes, Frames;
    public static Color Last;
    bool open;
    public bool Connected { get {return open && Cable;} }
    public bool Receiver { get {return false;} }
    public bool Connect(){open=Cable;return open;}
    public bool Readable(){return Connected;}
    public bool IsClient0106(){return true;}
    public static int HapticWrites;
    public static bool Active=true;
    public bool ReadHaptics(out bool enabled,out int level){enabled=Active;level=50;return Connected;}
    public bool SetHaptics(bool expected,int previous,bool enabled,int level){HapticWrites++;Active=enabled;return Connected && level==50;}
    public bool HapticsReady(bool enabled,int level){return Connected && enabled==Active && level==50;}
    public bool BeginStatic(Color c){Last=c;Writes++;Console.WriteLine("Profile "+c);return Cable;}
    public bool StaticReady(Color c){return !Busy && c==Last;}
    public bool Send(Color c){Frames++;return Cable;}
    public void Dispose(){}
    public static byte[] Report(Color c,bool r){throw new NotImplementedException();}
    public static bool Matches(string p,bool r){return false;}
}
class ProfileTest {
    static void Check(bool valid,string title) {
        if(!valid) throw new Exception(title);
        Console.WriteLine("PASS  "+title);
    }
    static void Wait(int ms) {
        var sw=System.Diagnostics.Stopwatch.StartNew();
        while(sw.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(20);}
    }
    [STAThread] static int Main() {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try {
            using(var form=(Form)Activator.CreateInstance(typeof(Lighting),true)) {
                form.Opacity=0; form.ShowInTaskbar=false; form.Show();
                var buttons=form.Controls.OfType<Button>();
                var labels=form.Controls.OfType<Label>();
                int launches=0,routes=0;
                var controller=(Lighting)form;
                Action launch=delegate {launches++;};
                Action route=delegate {routes++;};
                controller.ChooseThx(message=>{
                    Check(message.Contains("your own Razer ID"),"THX directs users to their own account");
                    return DialogResult.Cancel;
                },launch,route);
                Check(launches==0 && routes==0,"Cancel leaves playback alone");
                controller.ChooseThx(message=>DialogResult.No,launch,route);
                Check(launches==1 && routes==0,"THX setup only opens the vendor app");
                controller.ChooseThx(message=>DialogResult.Yes,launch,route);
                Check(launches==1 && routes==1,"Confirmed THX setup allows routing");
                Wait(1200);Check(Headset.Writes==0 && Headset.Frames==0,"No lighting changes on first launch");
                buttons.Single(b=>b.Text=="Static").PerformClick();
                buttons.Single(b=>b.AccessibleName=="#0000FF").PerformClick();
                buttons.Single(b=>b.AccessibleName=="#00BAFF").PerformClick();
                form.Controls.OfType<TrackBar>().Single(t=>t.AccessibleName=="Brightness").Value=100;
                Wait(2800);
                Console.WriteLine("Writes {0}, frames {1}",Headset.Writes,Headset.Frames);
                Check(Headset.Writes==1 && Headset.Frames==0,"Rapid choices produce one profile request");
                Check(labels.Any(l=>l.Text.StartsWith("Saving #00BAFF")),"No premature save status");
                Headset.Busy=false; Wait(950);
                Check(labels.Any(l=>l.Text.StartsWith("Saved #00BAFF")),"Static confirmed");
                var h=buttons.Single(b=>b.Text=="Haptics on");
                Check(Headset.HapticWrites==0,"No automatic haptic writes");
                h.PerformClick();
                Check(!h.Enabled && h.Text=="Saving...","Pending haptic save");
                Wait(1900);
                Check(h.Enabled && h.Text=="Haptics off" && Headset.HapticWrites==1,"Verified toggle");
                buttons.Single(b=>b.Text=="Spectrum").PerformClick();
                Wait(900);
                Check(Headset.Frames>2 && Headset.Writes==1,"Animated frames never write the profile");
                buttons.Single(b=>b.Text=="Off").PerformClick();
                Wait(2700);
                Check(Headset.Writes==2 && Headset.Last.ToArgb()==Color.Black.ToArgb(),"Off stores black");
                Headset.Cable=false; Wait(2800);
                Check(labels.Any(l=>l.Text.Contains("Micro-USB unplugged")),"Cable removed");
                Check(buttons.Single(b=>b.Text=="Save for USB").Enabled,"Offline queue available");
                Check(h.Text=="Use Nari 7.1" && buttons.Single(b=>b.Text=="Test haptics").Enabled,"AUX test works without USB control");
            }
            return 0;
        } catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
