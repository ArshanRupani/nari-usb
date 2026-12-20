using System;
using System.Drawing;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

// The cable and wireless receiver have separate HID device IDs.
sealed class Headset : IDisposable {
    [StructLayout(LayoutKind.Sequential)]
    struct Interface { public int size; public Guid guid; public int flags; public IntPtr reserved; }
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("setupapi.dll", CharSet=CharSet.Unicode)]
    static extern IntPtr SetupDiGetClassDevs(ref Guid guid, string enumerator, IntPtr parent, int flags);
    [DllImport("setupapi.dll")]
    static extern bool SetupDiEnumDeviceInterfaces(IntPtr list, IntPtr info, ref Guid guid, int index, ref Interface entry);
    [DllImport("setupapi.dll", CharSet=CharSet.Unicode)]
    static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr list, ref Interface entry, IntPtr data, int size, out int required, IntPtr info);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr list);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
    static extern SafeFileHandle CreateFile(string name, uint access, int share, IntPtr security, int mode, int attributes, IntPtr template);
    [DllImport("hid.dll")] static extern bool HidD_SetFeature(SafeFileHandle handle, byte[] report, int length);
    [DllImport("hid.dll")] static extern bool HidD_GetFeature(SafeFileHandle handle, [In, Out] byte[] report, int length);
    [StructLayout(LayoutKind.Sequential)]
    struct Attributes { public int Size; public ushort Vendor, Product, Version; }
    [StructLayout(LayoutKind.Sequential, Size=64)]
    struct Caps { public ushort Usage, Page, InputBytes, OutputBytes, FeatureBytes; }
    [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle h,ref Attributes attributes);
    [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h,out IntPtr data);
    [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data,out Caps caps);
    SafeFileHandle handle;
    bool verified;
    public bool Connected { get { return handle != null && !handle.IsInvalid && !handle.IsClosed; } }
    public bool Receiver { get; private set; }
    public void Dispose() { if(handle != null) handle.Dispose(); handle = null; Receiver=false; verified=false; }
    bool CheckInterface(bool receiver) {
        var a=new Attributes { Size=Marshal.SizeOf(typeof(Attributes)) };
        if(!HidD_GetAttributes(handle,ref a) || a.Vendor!=0x1532 || a.Product!=(receiver?0x051a:0x051b))
            return false;
        IntPtr data;
        if(!HidD_GetPreparsedData(handle,out data)) return false;
        try {
            Caps caps;
            return HidP_GetCaps(data,out caps)==0x110000 && caps.FeatureBytes==64 &&
                (receiver || (caps.Page==0xff00 && caps.Usage==1));
        } finally { HidD_FreePreparsedData(data); }
    }
    public static bool Matches(string path, bool receiver) {
        return path.StartsWith(receiver ? @"\\?\hid#vid_1532&pid_051a&mi_05&col03#" :
                                          @"\\?\hid#vid_1532&pid_051b#",StringComparison.OrdinalIgnoreCase);
    }
    public bool Connect() { return Open(false) || Open(true); }
    bool Open(bool receiver) {
        Dispose();
        Guid guid;
        HidD_GetHidGuid(out guid);
        IntPtr list=SetupDiGetClassDevs(ref guid,null,IntPtr.Zero,18);
        if(list==new IntPtr(-1)) return false;
        try {
            var entry = new Interface { size=Marshal.SizeOf(typeof(Interface)) };
            for(int i=0;SetupDiEnumDeviceInterfaces(list,IntPtr.Zero,ref guid,i,ref entry);i++) {
                int size;
                SetupDiGetDeviceInterfaceDetail(list,ref entry,IntPtr.Zero,0,out size,IntPtr.Zero);
                if(size<8 || size>65536) continue;
                int capacity=size;
                var buf=Marshal.AllocHGlobal(size);
                try {
                    Marshal.WriteInt32(buf,IntPtr.Size==8?8:6);
                    if(!SetupDiGetDeviceInterfaceDetail(list,ref entry,buf,size,out size,IntPtr.Zero)) continue;
                    if(size<8 || size>capacity || size%2!=0) continue;
                    string path=Marshal.PtrToStringUni(IntPtr.Add(buf,4),(size-4)/2);
                    int end=path.IndexOf('\0');
                    if(end<=0) continue;
                    path=path.Substring(0,end);
                    if(!Matches(path,receiver)) continue;
                    handle=CreateFile(path,0xc0000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
                    if(Connected && CheckInterface(receiver) && Readable()) { Receiver=receiver; return true; }
                    Dispose();
                } finally { Marshal.FreeHGlobal(buf); }
            }
            return false;
        } finally { SetupDiDestroyDeviceInfoList(list); }
    }
    public bool Readable() {
        byte[] b=new byte[64]; b[0]=255;
        return Connected && HidD_GetFeature(handle,b,b.Length) && b[0]==255;
    }
    public static byte[] Report(Color c, bool receiver) {
        // Receiver capture (pieromarini) routes to F1. HeadsetDll.GetFWVER
        // uses the local address 00. On 051B the same change routes RGB locally.
        byte[] b=new byte[64];
        byte target=receiver?(byte)0xf1:(byte)0;
        byte[] prefix={0xff,0x0a,0,0xff,4,0x12,target,5,0x72,c.R,c.G,c.B};
        Array.Copy(prefix,b,prefix.Length);
        return b;
    }
    public bool Send(Color c) {
        byte[] report=Report(c,Receiver);
        return Connected && (Receiver || verified) && HidD_SetFeature(handle,report,report.Length);
    }
    // 0106 client firmware: 70 controls onboard mode and RGB, 71 controls
    // intensity, and 72 streams volatile RGB frames. Never persist a frame.
    static byte[] LightingPacket(byte command,params byte[] value) {
        if(command!=0x70 && command!=0x71) throw new ArgumentException("Lighting command");
        byte[] report=new byte[64];
        report[0]=0xff; report[1]=(byte)(7+value.Length);
        report[3]=value.Length==0?(byte)0xfd:(byte)0xff;
        report[4]=4; report[5]=0x12; report[7]=(byte)(2+value.Length);
        report[8]=command;
        Array.Copy(value,0,report,9,value.Length);
        return report;
    }
    bool Transfer(byte[] report) {
        return Connected && !Receiver && report.Length==64 && report[0]==255 &&
            (report[3]==0xfd || (verified && report[3]==0xff)) &&
            HidD_SetFeature(handle,report,report.Length);
    }
    byte[] Query(byte command) {
        if(!Transfer(LightingPacket(command))) return null;
        int size=command==0x70?6:3;
        for(int i=0;i<5;i++) {
            System.Threading.Thread.Sleep(20);
            var reply=new byte[64]; reply[0]=0xff;
            if(!HidD_GetFeature(handle,reply,reply.Length)) return null;
            if(reply[0]==0xff && reply[1]==7+size && reply[2]==5 && reply[3]==0xfe &&
               reply[4]==0x12 && reply[5]==4 && reply[6]==0 && reply[7]==size &&
               reply[8]==command) return reply;
        }
        return null;
    }
    public bool ReadLighting(out byte mode,out Color color,out byte level) {
        mode=0; color=Color.Empty; level=0;
        var rgb=Query(0x70);
        var intensity=Query(0x71);
        if(rgb==null || intensity==null) return false;
        mode=rgb[9]; color=Color.FromArgb(rgb[10],rgb[11],rgb[12]); level=intensity[9];
        return true;
    }
    public bool BeginStatic(Color color) {
        byte mode,level;
        Color current;
        if(!verified || !ReadLighting(out mode,out current,out level)) return false;
        if(mode==1 && current.ToArgb()==color.ToArgb()) return true;
        return Transfer(LightingPacket(0x70,1,color.R,color.G,color.B));
    }
    // Check the 0106 client build before consulting its settings-pending byte.
    // This is a read-only status check.
    internal static bool VersionMatches(byte[] info) {
        return info!=null && info.Length==64 && info[0]==0xff && info[1]>=20 && info[1]<=62 &&
            info[3]==0xfe && info[4]==7 && info[5]==4 && info[6]==0 && info[7]==20 && info[8]==2 &&
            System.Text.Encoding.ASCII.GetString(info,9,12)=="0106,client,";
    }
    public bool IsClient0106() {return CheckVersion() || (Connected && !Receiver && CheckVersion());}
    bool CheckVersion() {
        verified=false;
        var version=new byte[64];
        byte[] request={0xff,10,0,0xfd,4,7,0,5,2,5,0,0};
        Array.Copy(request,version,request.Length);
        if(!Transfer(version)) return false;
        for(int i=0;i<5;i++) {
            System.Threading.Thread.Sleep(40);
            var info=new byte[64]; info[0]=0xff;
            if(!HidD_GetFeature(handle,info,info.Length)) break;
            if(VersionMatches(info)) {verified=true; return true;}
        }
        return false;
    }
    public bool StaticReady(Color wanted) {
        var check=Query(0x70);
        if(check==null || check[9]!=1 || check[10]!=wanted.R || check[11]!=wanted.G ||
           check[12]!=wanted.B) return false;
        return ProfileByte(0x2e)==0;
    }
    int ProfileByte(byte field) {
        int value=ReadByteOnce(field);
        return value<0 && Connected && !Receiver?ReadByteOnce(field):value;
    }
    int ReadByteOnce(byte field) {
        if(field!=0x2e && field!=0xf3 && field!=0xf4 && field!=0xf5) return -1;
        byte[] packet=new byte[64];
        byte[] request={0xff,0x19,0,0xfd,4,0,0,5,0x81,field,0xeb,1};
        Array.Copy(request,packet,request.Length);
        if(!Transfer(packet)) return -1;
        System.Threading.Thread.Sleep(45);
        var status=new byte[64]; status[0]=0xff;
        return HidD_GetFeature(handle,status,status.Length) && status[1]==12 && status[2]==5 &&
            status[3]==0xfe && status[4]==0 && status[5]==4 && status[6]==0 && status[7]==5 &&
            status[8]==0x81 && status[9]==field && status[10]==0xeb ? (int)status[11] : -1;
    }
    // The local audio processor uses destination 02. A short GET has no reply.
    public bool ReadHaptics(out bool enabled,out int intensity) {
        // Only retry unanswered reads. Never repeat a settings write blindly.
        return QueryHaptics(out enabled,out intensity) ||
            (Connected && !Receiver && QueryHaptics(out enabled,out intensity));
    }
    bool QueryHaptics(out bool enabled,out int intensity) {
        enabled=false; intensity=0;
        var query=new byte[64];
        byte[] header={0xff,11,0,0xfd,4,2,0,6,0x20};
        Array.Copy(header,query,header.Length);
        if(!Transfer(query)) return false;
        for(int i=0;i<6;i++) {
            System.Threading.Thread.Sleep(50);
            var reply=new byte[64]; reply[0]=0xff;
            if(!HidD_GetFeature(handle,reply,reply.Length)) return false;
            if(reply[0]!=255 || reply[1]!=13 || reply[2]!=5 || reply[3]!=0xfe || reply[4]!=2 ||
               reply[5]!=4 || reply[6]!=0 || reply[7]!=6 || reply[8]!=0x20) continue;
            if(reply[9]>1 || reply[11]!=0 || reply[10]<1 || reply[10]>100) continue;
            enabled=reply[9]==1; intensity=reply[10];
            return true;
        }
        return false;
    }
    public bool SetHaptics(bool expectedOn,int expectedLevel,bool enabled,int intensity) {
        if(intensity<1 || intensity>100 || !IsClient0106()) return false;
        bool active; int oldLevel;
        // Refuse stale input after a reconnect. Change one setting per action.
        if(!ReadHaptics(out active,out oldLevel) || oldLevel!=expectedLevel || active!=expectedOn) return false;
        if(oldLevel!=intensity && (!active || !enabled)) return false;
        if(active==enabled && oldLevel==intensity) return true;
        var packet=new byte[64];
        byte[] header={0xff,11,0,0xff,4,2,0,6,0x20,(byte)(enabled?1:0),(byte)intensity,0,0};
        Array.Copy(header,packet,header.Length);
        return Transfer(packet);
    }
    public bool HapticsReady(bool enabled,int intensity) {
        bool active; int level;
        return ReadHaptics(out active,out level) && active==enabled && level==intensity &&
            ProfileByte(0xf3)==(enabled?1:0) && ProfileByte(0xf4)==level &&
            ProfileByte(0xf5)==0 && ProfileByte(0x2e)==0;
    }
}
