using System;
using System.Text;

internal class CheckInputs {
    static void Require(bool ok, string name) {
        if(!ok) throw new Exception(name);
    }
    public static void Main() {
        int rgb,mode,brightness;
        Require(Preferences.Parse("16777215,3,100",out rgb,out mode,out brightness)
            && rgb==0xffffff && mode==3 && brightness==100,"Upper bounds");
        Require(Preferences.Parse("0,0,0",out rgb,out mode,out brightness),"Lower bounds");
        foreach(string bad in new string[]{null,"","-1,0,0","16777216,0,0","0,4,0","0,0,101",
            "1,2","1,2,3,4","0, 2,3","0,2,3\n",new string('1',33)}) {
            Require(!Preferences.Parse(bad,out rgb,out mode,out brightness),"Malformed preference");
        }
        string cable=@"\\?\hid#vid_1532&pid_051b#example";
        Require(Headset.Matches(cable,false) && !Headset.Matches(cable,true),"Device type");
        Require(!Headset.Matches(cable.Replace("051b","051b0"),false),"Partial match");
        byte[] report=new byte[64];
        byte[] prefix={0xff,27,0,0xfe,7,4,0,20,2};
        prefix.CopyTo(report,0);
        Encoding.ASCII.GetBytes("0106,client,").CopyTo(report,9);
        Require(Headset.VersionMatches(report),"Expected firmware");
        report[12]=(byte)'7';
        Require(!Headset.VersionMatches(report),"Different firmware");
        Require(!Headset.VersionMatches(null) && !Headset.VersionMatches(new byte[12]),"Truncated input");
        Console.WriteLine("Preferences, USB identity and firmware checks passed.");
    }
}
