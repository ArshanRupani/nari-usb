using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading;

internal static class Spatial {
    const string SonicGuid = "{B53D940C-B846-4831-9F76-D102B9B725A0}";
    const string DisabledGuid = "{00000000-0000-0000-0000-000000000000}";
    const string HelperSha = "0C4738296D253495BC995DA7B5938E27B306C8F204DC9F7D4D5D455F1D8D3E38";
    internal enum Mode { Unknown, Off, Sonic, Other, Pending }
    internal sealed class Status {
        public Mode Mode;
        public bool Supported;
    }
    static bool Is(string a,string b) { return String.Equals(a,b,StringComparison.OrdinalIgnoreCase); }
    // WinRT expects the full audio interface path, not the Core Audio endpoint ID.
    public static Status Read(string id) {
        if(id==null) return new Status();
        try {
            var t=Type.GetType("Windows.Media.Audio.SpatialAudioDeviceConfiguration, Windows.Media.Audio, ContentType=WindowsRuntime",true);
            string path=@"\\?\SWD#MMDEVAPI#"+id+"#{e6327cad-dcec-4949-ae8a-991e976a79d2}";
            var config=t.GetMethod("GetForDeviceId").Invoke(null,new object[]{path});
            string active=(string)t.GetProperty("ActiveSpatialAudioFormat").GetValue(config,null);
            string saved=(string)t.GetProperty("DefaultSpatialAudioFormat").GetValue(config,null);
            bool supported=(bool)t.GetMethod("IsSpatialAudioFormatSupported").Invoke(config,new object[]{SonicGuid});
            Mode mode=!Is(active,saved)?Mode.Pending:Is(active,SonicGuid)?Mode.Sonic:
                Is(active,DisabledGuid)?Mode.Off:Mode.Other;
            return new Status { Mode=mode, Supported=supported };
        } catch(Exception) { return new Status(); }
    }

    internal enum Choice { Stereo, Sonic, Thx, Nari }

    internal static void Set(string id,Mode desired) {
        const string prefix="{0.0.0.00000000}.";
        Guid endpoint;
        if(!id.StartsWith(prefix,StringComparison.Ordinal) ||
           !Guid.TryParseExact(id.Substring(prefix.Length),"B",out endpoint))
            throw new InvalidOperationException("Could not verify the AUX output.");
        string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Spatial","svcl.exe");
        if(!File.Exists(file)) throw new InvalidOperationException("Missing Spatial\\svcl.exe. See the setup notes.");
        // Only run the checked x64 release. Keep the file locked while launching it.
        using(var stream=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read))
        using(var sha=SHA256.Create()) {
            if(stream.Length!=166400 || BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")!=HelperSha)
                throw new InvalidOperationException("Sound helper failed verification. See the setup notes.");
            string format=desired==Mode.Sonic?"Windows Sonic for Headphones":"";
            var info=new ProcessStartInfo(file,"/SetSpatial \""+id+"\" \""+format+"\"") {
                WorkingDirectory=Environment.SystemDirectory,UseShellExecute=false,CreateNoWindow=true
            };
            using(var process=Process.Start(info)) {
                if(!process.WaitForExit(7000)) throw new InvalidOperationException("Sound settings timed out. Check Windows Sound.");
            }
        }
        for(int i=0;i<24;i++) {
            if(Read(id).Mode==desired) return;
            Thread.Sleep(100);
        }
        throw new InvalidOperationException("Windows did not apply the spatial format. Check Sound settings.");
    }
    public static void Select(Choice choice) {
        var before=AudioRoute.Read();
        bool thx=choice==Choice.Thx;
        string issue=thx?before.SurroundIssue:before.StereoIssue;
        if(issue!=null) throw new InvalidOperationException(issue);
        string id=before.Stereo;
        var spatial=Read(id);
        bool sonic=choice==Choice.Sonic;
        if(sonic && !spatial.Supported) throw new InvalidOperationException("Windows Sonic unavailable for this output.");
        if(spatial.Mode==Mode.Pending || spatial.Mode==Mode.Other)
            throw new InvalidOperationException("Turn off the other spatial format in Windows Sound first.");
        Mode wanted=sonic?Mode.Sonic:Mode.Off;
        bool change=spatial.Mode!=Mode.Unknown && spatial.Mode!=wanted;
        try {
            // Disable Sonic first when returning to THX to avoid double processing.
            if(change) Set(id,wanted);
            if(sonic) {
                if(Read(id).Mode!=Mode.Sonic) throw new InvalidOperationException("Sonic could not be confirmed.");
                try {AudioRoute.Stream71(id,null,CancellationToken.None);}
                catch(Exception) {throw new InvalidOperationException("Windows could not open a 7.1 stream. Close exclusive audio apps and retry.");}
            }
            AudioRoute.Select(thx,id);
        } catch {
            if(change && Read(id).Mode==wanted) {
                try {Set(id,spatial.Mode);}
                catch(Exception) {throw new InvalidOperationException("Could not restore the AUX format. Check Windows Sound.");}
            }
            throw;
        }
    }
}
