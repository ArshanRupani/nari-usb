using System;
using System.Threading;
using System.Runtime.InteropServices;

internal static partial class AudioRoute {
    [ComImport,Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICapture {
        void GetBuffer(out IntPtr data,out int frames,out int flags,IntPtr position,IntPtr time);
        void ReleaseBuffer(int frames);
        void GetNextPacketSize(out int frames);
    }
    [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume {
        void RegisterControlChangeNotify();void UnregisterControlChangeNotify();void GetChannelCount();
        void SetMasterVolumeLevel();void SetMasterVolumeLevelScalar();
        void GetMasterVolumeLevel(out float db);
        void GetMasterVolumeLevelScalar(out float scalar);
        void SetChannelVolumeLevel();void SetChannelVolumeLevelScalar();
        void GetChannelVolumeLevel();void GetChannelVolumeLevelScalar();void SetMute();
        void GetMute([MarshalAs(UnmanagedType.Bool)]out bool muted);
    }
    sealed class Stream : IDisposable {
        IDevice device;
        object client,service;
        public IClient Audio {get{return (IClient)client;}}
        IVolume volume;
        public float Gain() {
            bool muted; float db,value;
            volume.GetMute(out muted);
            if(muted)return 0;
            volume.GetMasterVolumeLevelScalar(out value);
            if(!(value>0))return 0;
            volume.GetMasterVolumeLevel(out db);
            if(float.IsNaN(db))return 0;
            return Math.Min(value,(float)Math.Pow(10,Math.Min(0,db)/20));
        }
        public int Size;
        bool started;
        public void Open(IDevices devs,string id,bool source) {
            devs.GetDevice(id,out device);
            Guid guid=typeof(IClient).GUID;
            device.Activate(ref guid,23,IntPtr.Zero,out client);
            IntPtr ptr;
            Audio.GetMixFormat(out ptr);
            Format fmt;
            try {
                if(Marshal.ReadInt16(ptr,16)<22) throw new InvalidOperationException("Unsupported audio format.");
                fmt=(Format)Marshal.PtrToStructure(ptr,typeof(Format));
            } finally { Marshal.FreeCoTaskMem(ptr); }
            if(fmt.Rate!=Rate || fmt.Bits!=32 || fmt.Tag!=0xfffe ||
               fmt.Subtype!=new Guid("00000003-0000-0010-8000-00aa00389b71") ||
               fmt.Channels!=(source?8:2) || fmt.Mask!=(source?0x63f:3) || fmt.Block!=fmt.Channels*4)
                throw new InvalidOperationException(source?"Set CABLE Input to 7.1 at 48 kHz.":"Set Realtek to stereo at 48 kHz.");
            // WASAPI loopback on the virtual playback endpoint only. Never open a microphone.
            if(source){
                Guid vg=typeof(IVolume).GUID;
                object instance;
                device.Activate(ref vg,23,IntPtr.Zero,out instance);
                volume=(IVolume)instance;
            }
            Audio.Initialize(0,source?0x20000:0,1000000,0,ref fmt,IntPtr.Zero);
            Audio.GetBufferSize(out Size);
            if(Size<480 || Size>Rate) throw new InvalidOperationException("Unsupported audio buffer.");
            guid=source?typeof(ICapture).GUID:typeof(IRender).GUID;
            Audio.GetService(ref guid,out service);
        }
        public ICapture Input {get{return (ICapture)service;}}
        public IRender Output {get{return (IRender)service;}}
        public void Start(){Audio.Start();started=true;}
        public void Dispose(){
            if(started) try{Audio.Stop();}catch(COMException){}
            if(volume!=null) Marshal.ReleaseComObject(volume);
            if(service!=null) Marshal.ReleaseComObject(service);
            if(client!=null) Marshal.ReleaseComObject(client);
            if(device!=null) Marshal.ReleaseComObject(device);
        }
    }
    internal sealed class Bridge : IDisposable {
        readonly string cable,aux;
        public volatile VirtualRoom Next;
        public volatile int BassLevel=100;
        public volatile bool Running;
        public volatile string Error;
        readonly Thread thread;
        volatile bool stop;
        readonly bool verify;
        public readonly double[] Energy=new double[8];
        public double RenderEnergy;
        public int Packets,ClippedPackets;
        public Bridge(State ports,VirtualRoom.Settings settings,bool silentTest=false) {
            cable=ports.Cable; aux=ports.Stereo;
            if(cable==null || aux==null || Same(cable,aux))
                throw new InvalidOperationException("Connect VB-CABLE and Realtek before starting.");
            verify=silentTest; Next=new VirtualRoom(settings);
            thread=new Thread(Run){Name="Nari 7.1",IsBackground=true,Priority=ThreadPriority.AboveNormal};
        }
        public void Start() {
            thread.Start();
            for(int i=0;i<500 && !Running && Error==null;i++) Thread.Sleep(10);
            if(!Running){Dispose();throw new InvalidOperationException(Error??"Audio devices timed out.");}
        }
        public void Dispose() {
            stop=true;
            if(thread.IsAlive) thread.Join(1800);
        }
        void Run() {
            try {
                var d=(IDevices)new Enumerator();
                try {
                    using(var input=new Stream())
                    using(var output=new Stream()) {
                        input.Open(d,cable,true);
                        output.Open(d,aux,false);
                        Pump(input,output);
                    }
                } finally{Marshal.ReleaseComObject(d);}
            } catch(InvalidOperationException ex){Error=ex.Message;}
            catch(Exception ex){Error="Audio interrupted. Recheck AUX and VB-CABLE ("+ex.HResult.ToString("X8")+").";}
            finally{Running=false;}
        }
        void Pump(Stream input,Stream output) {
            var capture=input.Input;var render=output.Output;
            var data=new float[input.Size*8];
            var stereo=new float[input.Size*2];
            var adjusted=new float[(input.Size+2)*2];
            var room=Next;
            var bassLink=new VirtualRoom.BassLink();
            float[] old=new float[stereo.Length];
            bool start=true;
            double drift=0;
            int idle=0;
            float master=0;
            input.Start();
            Running=true;
            while(!stop) {
                int n;
                capture.GetNextPacketSize(out n);
                if(n==0) {
                    if(++idle==80){room.Reset();bassLink.Reset();drift=0;}
                    Thread.Sleep(2);continue;
                }
                idle=0;
                IntPtr src; int flags;
                capture.GetBuffer(out src,out n,out flags,IntPtr.Zero,IntPtr.Zero);
                try {
                    if(n<0 || n>input.Size)throw new InvalidOperationException("Invalid audio packet.");
                    if((flags&2)!=0) Array.Clear(data,0,n*8);
                    else if(n>0)Marshal.Copy(src,data,0,n*8);
                } finally{capture.ReleaseBuffer(n);}
                if(n==0) continue;
                if(verify) for(int j=0;j<n*8;j++)Energy[j%8]+=data[j]*data[j];
                var next=Next;
                if(room!=next) {
                    room.Process(data,n,old);
                    room=next;
                    room.Process(data,n,stereo);
                    for(int j=0;j<n*2;j+=2) {
                        float t=(float)j/(2*n);
                        stereo[j]=t*stereo[j]+(1-t)*old[j];
                        stereo[j+1]=t*stereo[j+1]+(1-t)*old[j+1];
                    }
                } else room.Process(data,n,stereo);
                // This virtual endpoint supplies pre-master loopback samples.
                // Honor its Windows volume and mute before sending anything to AUX.
                bassLink.Process(stereo,n,BassLevel);
                float target=input.Gain();
                if(target<master)master=target;
                for(int j=0;j<n*2;j+=2) {
                    master=Math.Min(target,master+0.001f);
                    stereo[j]*=master;stereo[j+1]*=master;
                }
                if(verify) for(int j=0;j<n*2;j++)RenderEnergy+=stereo[j]*stereo[j];
                int queued; output.Audio.GetCurrentPadding(out queued);
                if(queued==0) {
                    // Prime one small silent block after idle. Accommodate distinct driver clocks.
                    int pad=Math.Min(720,output.Size-n);
                    if(pad>0) {IntPtr z;render.GetBuffer(pad,out z);render.ReleaseBuffer(pad,2);queued=pad;}
                    drift=0;
                }
                drift+=Math.Max(-0.4,Math.Min(0.4,(720-queued)*0.0008));
                int count=n;
                if(n>=128 && Math.Abs(drift)>=1){count+=Math.Sign(drift);drift-=Math.Sign(drift);}
                float[] pcm=stereo;
                if(count!=n) {
                    pcm=adjusted;
                    for(int k=0;k<count;k++) {
                        double pos=k*(n-1.0)/(count-1);
                        int j=(int)pos*2,b=Math.Min(j+2,n*2-2);
                        float t=(float)(pos-j/2);
                        pcm[2*k]=stereo[j]*(1-t)+stereo[b]*t;
                        pcm[2*k+1]=stereo[j+1]*(1-t)+stereo[b+1]*t;
                    }
                }
                if(count>output.Size-queued){ClippedPackets++;continue;}
                IntPtr dest;render.GetBuffer(count,out dest);
                if(!verify) Marshal.Copy(pcm,0,dest,count*2);
                render.ReleaseBuffer(count,verify?2:0);
                if(start){output.Start();start=false;}
                Packets++;
            }
        }
    }
}
