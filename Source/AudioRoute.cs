using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using Microsoft.Win32;

// The AUX jack belongs to Realtek. Windows keeps the selected playback
// endpoints even when the lighting HID is removed or this process exits.
internal static partial class AudioRoute {
    [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class Enumerator {}
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices {
        void EnumAudioEndpoints(int flow,int state,out IntPtr result);
        void GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)]string id,out IDevice device);
    }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice {
        void Activate(ref Guid guid,int context,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)]out object instance);
        void OpenPropertyStore();
        void GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);
    }
    [ComImport,Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IClient {
        void Initialize(int mode,int flags,long duration,long period,ref Format format,IntPtr session);
        void GetBufferSize(out int frames); void GetStreamLatency();
        void GetCurrentPadding(out int frames); void IsFormatSupported();
        void GetMixFormat(out IntPtr format);
        void GetDevicePeriod(); void Start(); void Stop(); void Reset(); void SetEventHandle();
        void GetService(ref Guid guid,[MarshalAs(UnmanagedType.IUnknown)]out object service);
    }
    // Windows 10 PolicyConfig. Preserve the vtable slots before SetDefaultEndpoint.
    [ComImport,Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
    class Policy {}
    [ComImport,Guid("f8679f50-850a-41cf-9c72-430f290290c8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicy {
        void GetMixFormat(); void GetDeviceFormat(); void ResetDeviceFormat();
        void SetDeviceFormat(); void GetProcessingPeriod(); void SetProcessingPeriod();
        void GetShareMode(); void SetShareMode(); void GetPropertyValue(); void SetPropertyValue();
        void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)]string id,int role);
    }
    internal sealed class State {
        public string Stereo, Cable, Surround, ConsoleId, MediaId, StereoIssue, SurroundIssue;
        public bool Selected(string id) {
            return id!=null && Same(ConsoleId,id) && Same(MediaId,id);
        }
    }
    static bool Same(string a,string b) {return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    static string Default(IDevices devices,int role,int flow=0) {
        IDevice device=null;
        try {
            devices.GetDefaultAudioEndpoint(flow,role,out device);
            string id; device.GetId(out id); return id;
        } finally { if(device!=null) Marshal.ReleaseComObject(device); }
    }
    static bool IsSurround(IDevices devices,string id) {
        IDevice d=null;
        object obj=null;
        IntPtr f=IntPtr.Zero;
        try {
            devices.GetDevice(id,out d);
            Guid guid=typeof(IClient).GUID;
            d.Activate(ref guid,23,IntPtr.Zero,out obj);
            ((IClient)obj).GetMixFormat(out f);
            if(f==IntPtr.Zero || Marshal.ReadInt16(f,0)!=-2 || Marshal.ReadInt16(f,2)!=8 || Marshal.ReadInt16(f,16)<22) return false;
            int mask=Marshal.ReadInt32(f,20);
            return mask==0x63f || mask==0xff;
        } finally {
            if(f!=IntPtr.Zero) Marshal.FreeCoTaskMem(f);
            if(obj!=null) Marshal.ReleaseComObject(obj);
            if(d!=null) Marshal.ReleaseComObject(d);
        }
    }
    static bool ServiceReady() {
        try {
            using(var service=new ServiceController("RzThxSrv"))
                return service.Status==ServiceControllerStatus.Running;
        } catch(InvalidOperationException) {return false;}
    }
    sealed class Port {
        public string Id, Driver, Name;
        public bool Realtek { get { return Driver!=null && Driver.StartsWith("Realtek",StringComparison.OrdinalIgnoreCase); } }
    }
    static IEnumerable<Port> ActivePorts(bool capture) {
        string path=@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\"+(capture?"Capture":"Render");
        using(var root=Registry.LocalMachine.OpenSubKey(path)) {
            if(root==null) throw new InvalidOperationException("Windows audio devices are unavailable.");
            foreach(string name in root.GetSubKeyNames()) {
                Guid endpoint;
                if(!Guid.TryParseExact(name,"B",out endpoint)) continue;
                using(var key=root.OpenSubKey(name)) {
                    if(key==null || !Object.Equals(key.GetValue("DeviceState"),1)) continue;
                    using(var props=key.OpenSubKey("Properties")) {
                        if(props==null) continue;
                        string driver=props.GetValue("{b3f8fa53-0004-438e-9003-51a46e139bfc},6") as string;
                        string port=props.GetValue("{a45c254e-df1c-4efd-8020-67d146a850e0},2") as string;
                        string id=(capture?"{0.0.1.00000000}.":"{0.0.0.00000000}.")+name;
                        yield return new Port {Id=id, Driver=driver, Name=port};
                    }
                }
            }
        }
    }
    internal sealed class MicState {
        public string Laptop, Jack;
        public readonly string[] Defaults=new string[3];
        public bool Selected(string id) {
            return id!=null && Same(Defaults[0],id) && Same(Defaults[1],id) && Same(Defaults[2],id);
        }
    }
    static MicState InspectMic(IDevices devices) {
        var s=new MicState();
        var laptop=new List<string>(); var jack=new List<string>();
        foreach(var p in ActivePorts(true)) {
            if(!p.Realtek) continue;
            if(Same(p.Name,"Microphone Array")) laptop.Add(p.Id);
            if(Same(p.Name,"Jack Mic") || Same(p.Name,"Headset Microphone")) jack.Add(p.Id);
        }
        if(laptop.Count==1) s.Laptop=laptop[0];
        if(jack.Count==1) s.Jack=jack[0];
        for(int i=0;i<3;i++) s.Defaults[i]=Default(devices,i,1);
        return s;
    }
    public static MicState ReadMic() {
        var devices=(IDevices)new Enumerator();
        try {return InspectMic(devices);}
        finally {Marshal.ReleaseComObject(devices);}
    }
    public static void SelectMic(bool useJack) {
        var devices=(IDevices)new Enumerator();
        IPolicy policy=null;
        try {
            var before=InspectMic(devices);
            string target=useJack?before.Jack:before.Laptop;
            if(target==null) throw new InvalidOperationException("Microphone unavailable. Check Windows Sound.");
            if(before.Selected(target)) return;
            policy=(IPolicy)new Policy();
            try {
                // Capture roles include calls. Playback defaults are independent.
                for(int i=0;i<3;i++) policy.SetDefaultEndpoint(target,i);
                if(!InspectMic(devices).Selected(target))
                    throw new InvalidOperationException("Windows could not switch the microphone.");
            } catch {
                for(int i=0;i<3;i++) {
                    try {policy.SetDefaultEndpoint(before.Defaults[i],i);}
                    catch(COMException) { /* A device may have been unplugged. */ }
                }
                throw;
            }
        } finally {
            if(policy!=null) Marshal.ReleaseComObject(policy);
            Marshal.ReleaseComObject(devices);
        }
    }
    static State Inspect(IDevices devices) {
        var s=new State();
        var cables=new List<string>(); var thx=new List<string>(); var aux=new List<string>();
        foreach(var p in ActivePorts(false)) {
            if(Same(p.Driver,"VB-Audio Virtual Cable") && Same(p.Name,"CABLE Input")) cables.Add(p.Id);
            if(Same(p.Driver,"THX Spatial")) thx.Add(p.Id);
            if(p.Realtek && p.Name!=null && (p.Name.IndexOf("Headphone",StringComparison.OrdinalIgnoreCase)>=0 ||
                Same(p.Name,"Speakers"))) aux.Add(p.Id);
        }
        if(cables.Count==1) s.Cable=cables[0];
        if(aux.Count==1) s.Stereo=aux[0];
        else s.StereoIssue=aux.Count==0?"Realtek AUX is unavailable. Check Windows Sound.":"Multiple Realtek outputs. Check Windows Sound.";
        if(thx.Count==1) s.Surround=thx[0];
        else s.SurroundIssue="Check the THX Spatial playback device.";
        if(s.StereoIssue!=null) s.SurroundIssue=s.StereoIssue;
        if(s.SurroundIssue==null && !ServiceReady()) s.SurroundIssue="THX service is stopped. Open THX to check it.";
        if(s.SurroundIssue==null) {
            try {
                if(!IsSurround(devices,s.Surround)) s.SurroundIssue="THX needs an eight-channel playback format.";
            } catch(COMException) { s.SurroundIssue="THX format unavailable. Check THX settings."; }
        }
        s.ConsoleId=Default(devices,0);
        s.MediaId=Default(devices,1);
        return s;
    }
    public static void ReleaseCable() {
        var d=(IDevices)new Enumerator();
        IPolicy policy=null;
        try {
            var s=Inspect(d);
            if(s.Cable==null || s.Stereo==null) return;
            var calls=Default(d,2);
            policy=(IPolicy)new Policy();
            for(int role=0;role<2;role++) if(Same(Default(d,role),s.Cable))
                policy.SetDefaultEndpoint(s.Stereo,role);
            if(!Same(calls,Default(d,2))) policy.SetDefaultEndpoint(calls,2);
        } finally {
            if(policy!=null) Marshal.ReleaseComObject(policy);
            Marshal.ReleaseComObject(d);
        }
    }
    public static State Read() {
        var devices=(IDevices)new Enumerator();
        try {return Inspect(devices);}
        finally {Marshal.ReleaseComObject(devices);}
    }
    public static void Select(bool surround,string expectedAux,string cable=null) {
        var devices=(IDevices)new Enumerator();
        IPolicy policy=null;
        try {
            var before=Inspect(devices);
            if(!Same(expectedAux,before.Stereo)) throw new InvalidOperationException("AUX output changed. Please retry.");
            string issue=surround?before.SurroundIssue:before.StereoIssue;
            if(issue!=null) throw new InvalidOperationException(issue);
            if(cable!=null && !Same(cable,before.Cable))throw new InvalidOperationException("VB-CABLE changed.");
            string target=cable??(surround?before.Surround:before.Stereo);
            if(before.Selected(target)) return;
            string communications=Default(devices,2);
            policy=(IPolicy)new Policy();
            try {
                policy.SetDefaultEndpoint(target,0);
                policy.SetDefaultEndpoint(target,1);
                if(!Same(Default(devices,2),communications)) policy.SetDefaultEndpoint(communications,2);
                if(!Same(Default(devices,0),target) || !Same(Default(devices,1),target) || !Same(Default(devices,2),communications))
                    throw new InvalidOperationException("Windows did not switch outputs. Check Sound settings.");
            } catch {
                string[] previous={before.ConsoleId,before.MediaId,communications};
                for(int i=0;i<3;i++) {
                    try {if(!Same(Default(devices,i),previous[i])) policy.SetDefaultEndpoint(previous[i],i);}
                    catch(COMException) { /* Device removed during the switch. */ }
                }
                throw;
            }
        } finally {
            if(policy!=null) Marshal.ReleaseComObject(policy);
            Marshal.ReleaseComObject(devices);
        }
    }
}
