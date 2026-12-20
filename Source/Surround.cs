using System;
using System.Runtime.InteropServices;
using System.Threading;

// Shared-mode WASAPI, with a real 7.1 surround mask. Never use the auto-convert
// flag in the probe. A generic stereo downmix should not pass for spatial audio.
internal static partial class AudioRoute {
    [ComImport,Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IRender {
        void GetBuffer(int frames,out IntPtr buffer);
        void ReleaseBuffer(int frames,int flags);
    }
    [StructLayout(LayoutKind.Sequential,Pack=2)]
    struct Format {
        public ushort Tag,Channels;
        public int Rate,BytesPerSecond;
        public ushort Block,Bits,Size,Valid;
        public int Mask;
        public Guid Subtype;
    }
    const int Rate=48000, Step=Rate*9/10;
    static readonly int[] Order={0,2,1,7,5,4,6,3};
    internal static readonly string[] Locations={"Front left","Center","Front right",
        "Side right","Rear right","Rear left","Side left","Bass (LFE)"};

    internal static void Fill(float[] samples,int start,int count,Random noise) {
        Array.Clear(samples,0,count*8);
        for(int i=0;i<count;i++) {
            int frame=start+i;
            int channel=Order[frame/Step];
            double t=(frame%Step)/(double)Rate;
            if(t<0.09 || t>=0.69) continue;
            double fade=Math.Min(1, Math.Min(t-0.09,0.69-t)/0.04);
            double signal=channel==3?Math.Sin(2*Math.PI*72*t):
                (noise.NextDouble()-0.5)*1.2+0.4*Math.Sin(2*Math.PI*(470*t+390*t*t));
            samples[8*i+channel]=(float)(signal*fade*0.065);
        }
    }
    // Null progress is a short, silent stream to validate the format and buffer.
    public static void Stream71(string id,Action<int> progress,CancellationToken token) {
        var devs=(IDevices)new Enumerator();
        IDevice dev=null;
        object clientRef=null,renderRef=null;
        bool started=false;
        try {
            devs.GetDevice(id,out dev);
            Guid iid=typeof(IClient).GUID;
            dev.Activate(ref iid,23,IntPtr.Zero,out clientRef);
            var client=(IClient)clientRef;
            Format fmt=new Format {Tag=0xfffe,Channels=8,Rate=Rate,BytesPerSecond=Rate*32,
                Block=32,Bits=32,Size=22,Valid=32,Mask=0x63f,
                Subtype=new Guid("00000003-0000-0010-8000-00aa00389b71")};
            client.Initialize(0,0,1000000,0,ref fmt,IntPtr.Zero);
            int size;
            client.GetBufferSize(out size);
            if(size<=0 || size>Rate) throw new InvalidOperationException("AUX returned an invalid buffer.");
            iid=typeof(IRender).GUID;
            client.GetService(ref iid,out renderRef);
            var render=(IRender)renderRef;
            int total=progress==null?size:Step*8, queued=0, last=-1;
            var samples=new float[size*8];
            var noise=new Random(71);
            var timeout=System.Diagnostics.Stopwatch.StartNew();
            while(!token.IsCancellationRequested) {
                if(timeout.ElapsedMilliseconds>14000) throw new TimeoutException();
                int padding;
                client.GetCurrentPadding(out padding);
                if(queued==total && padding==0) break;
                int pos=(queued-padding)/Step;
                if(progress!=null && pos!=last && pos>=0 && pos<8) {last=pos;progress(pos);}
                int frames=Math.Min(total-queued,size-padding);
                if(frames>0) {
                    if(progress!=null) Fill(samples,queued,frames,noise);
                    IntPtr dest; render.GetBuffer(frames,out dest);
                    if(progress!=null) Marshal.Copy(samples,0,dest,frames*8);
                    render.ReleaseBuffer(frames,progress==null?2:0);
                    queued+=frames;
                    if(!started) {client.Start();started=true;}
                }
                Thread.Sleep(6);
            }
        } finally {
            if(started) try {((IClient)clientRef).Stop();} catch(COMException) {}
            if(renderRef!=null) Marshal.ReleaseComObject(renderRef);
            if(clientRef!=null) Marshal.ReleaseComObject(clientRef);
            if(dev!=null) Marshal.ReleaseComObject(dev);
            Marshal.ReleaseComObject(devs);
        }
    }
}
