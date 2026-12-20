using System;
using System.IO;
using System.Reflection;

// FIRs derived from Gardner & Martin's MIT KEMAR diffuse-field measurements.
// 48 kHz WAVEFORMATEXTENSIBLE order: FL FR FC LFE BL BR SL SR.
internal sealed class VirtualRoom {
    public sealed class Settings {
        public readonly int Front, Side, Back, Surround, Bass, Voice, Space;
        public readonly int Curve;
        public readonly int[] Trim=new int[8];
        public Settings(int front,int side,int back,int surround,int bass,int voice,int space,int curve=-1,int[] trim=null) {
            Curve=Clamp(curve,-1,3);
            if(trim!=null && trim.Length==8)
                for(int c=0;c<8;c++) Trim[c]=Clamp(trim[c],-6,12);
            Front=Clamp(front,15,60); Side=Clamp(side,65,115); Back=Clamp(back,120,175);
            Surround=Clamp(surround,-6,6); Bass=Clamp(bass,-6,6);
            Voice=Clamp(voice,-6,6); Space=Clamp(space,0,100);
        }
        static int Clamp(int x,int lo,int hi) {return Math.Max(lo,Math.Min(hi,x));}
    }
    public static readonly Settings[] Profiles={
        new Settings(35,90,145,2,1,1,18),
        new Settings(30,95,150,1,4,2,50),
        new Settings(25,85,140,0,0,0,8)
    };
    // Numeric EQ targets from the local THX Spatial Audio 2.0.1.21 preset table.
    // Speaker trims are independent and stored in Windows 0x63f order.
    public static readonly int[] Frequencies={31,63,125,250,500,1000,2000,4000,8000,16000};
    public static readonly int[][] Targets={
        new int[]{0,0,0,0,0,0,0,0,0,0},
        new int[]{3,4,5,0,0,0,4,3,4,2},
        new int[]{3,3,3,1,4,3,3,1,3,3},
        new int[]{4,4,4,0,0,1,2,3,4,0}
    };
    internal static Settings Factory(int curve) {
        return new Settings(30,90,150,0,0,0,0,curve);
    }
    // Original stereo IIR implementation. Fit the cascaded response at all ten
    // centers so overlapping bands do not multiply the requested boosts.
    internal sealed class Equalizer {
        struct Peak {
            double b0,b1,b2,a1,a2;
            double l1,l2,r1,r2;
            public Peak(int hz,double db) {
                double w=2*Math.PI*hz/48000.0;
                double a=Math.Pow(10,db/40),alpha=Math.Sin(w)/(2*(hz==16000?0.95:1.45));
                double d=1+alpha/a;
                b0=(1+alpha*a)/d; b1=-2*Math.Cos(w)/d; b2=(1-alpha*a)/d;
                a1=b1; a2=(1-alpha/a)/d;
                l1=l2=r1=r2=0;
            }
            static double Power(double x,double y,double z,double w) {
                double re=x+y*Math.Cos(w)+z*Math.Cos(2*w);
                double im=y*Math.Sin(w)+z*Math.Sin(2*w);
                return re*re+im*im;
            }
            public double Response(int hz) {
                double w=2*Math.PI*hz/48000;
                return 10*Math.Log10(Power(b0,b1,b2,w)/Power(1,a1,a2,w));
            }
            public void Step(ref double left,ref double right) {
                double l=b0*left+l1,r=b0*right+r1;
                l1=b1*left-a1*l+l2;l2=b2*left-a2*l;
                r1=b1*right-a1*r+r2;r2=b2*right-a2*r;
                if(Math.Abs(l1)+Math.Abs(l2)<1e-25)l1=l2=0;
                if(Math.Abs(r1)+Math.Abs(r2)<1e-25)r1=r2=0;
                left=l;right=r;
            }
        }
        static readonly Peak[][] filters=Fit();
        readonly Peak[] chain;
        readonly int profile;
        static Peak[][] Fit() {
            Peak[][] result=new Peak[Targets.Length][];
            result[0]=new Peak[0];
            for(int p=1;p<Targets.Length;p++){
                var band=new Peak[10];
                for(int i=0;i<10;i++)band[i]=new Peak(Frequencies[i],Targets[p][i]);
                for(int pass=0;pass<10;pass++){
                    for(int i=0;i<10;i++){
                        double db=Targets[p][i];
                        for(int j=0;j<10;j++)if(j!=i)db-=band[j].Response(Frequencies[i]);
                        band[i]=new Peak(Frequencies[i],db);
                    }
                }
                result[p]=band;
            }
            return result;
        }
        public Equalizer(int curve) {
            profile=curve<0?0:curve;
            chain=(Peak[])filters[profile].Clone();
        }
        public void Reset(){Array.Copy(filters[profile],chain,chain.Length);}
        public void Apply(ref float l,ref float r) {
            double left=l,right=r;
            for(int i=0;i<chain.Length;i++)chain[i].Step(ref left,ref right);
            l=(float)left; r=(float)right;
        }
    }
    const int Taps=144;
    readonly Equalizer eq;
    static readonly float[] bank=Load();
    static float[] Load() {
        var values=new float[37*2*Taps];
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Nari.Kemar48")) {
            if(s==null || s.Length!=values.Length*4) throw new InvalidDataException("Missing ear measurements.");
            using(var reader=new BinaryReader(s))
                for(int i=0;i<values.Length;i++) values[i]=reader.ReadSingle();
        }
        return values;
    }
    readonly float[] history=new float[8*Taps*2], refL=new float[2048],refR=new float[2048];
    readonly int[] left=new int[8],right=new int[8],remaining=new int[8];
    readonly float[] gain=new float[8];
    int ptr,delay;
    float lowL,lowR,sub,bass,space,limiter=1;
    public VirtualRoom(Settings s) {
        int[] az={-s.Front,s.Front,0,0,-s.Back,s.Back,-s.Side,s.Side};
        for(int c=0;c<8;c++) {
            int angle=(Math.Abs(az[c])+2)/5;
            left[c]=(2*angle+(az[c]<0?1:0))*Taps;
            right[c]=(2*angle+(az[c]<0?0:1))*Taps;
            gain[c]=Db(s.Trim[c]+(c>=4?s.Surround:c==2?s.Voice:0));
        }
        eq=new Equalizer(s.Curve);
        // Leave the legacy bass compensation on the original profiles only.
        bass=Db(s.Bass+(s.Curve<0?4:0))-1; space=s.Space*0.0025f;
    }
    public void Reset(){
        eq.Reset();
        Array.Clear(history,0,history.Length); Array.Clear(remaining,0,remaining.Length);
        Array.Clear(refL,0,refL.Length); Array.Clear(refR,0,refR.Length);
        lowL=lowR=sub=0; limiter=1;
    }
    static float Db(int d) {return (float)Math.Pow(10.0,d/20.0);}
    // State carries across packets. No allocations in the sample loop.
    public void Process(float[] input,int frames,float[] output) {
        if(frames<0 || frames>input.Length/8 || frames>output.Length/2) throw new ArgumentException();
        for(int n=0;n<frames;n++) {
            float l=0,r=0;
            for(int c=0;c<8;c++) {
                float x=input[n*8+c];
                if(!(x>=-4 && x<=4)) x=0;
                if(c==3) {sub+=0.0156f*(x*gain[3]-sub); continue;}
                int k=c*Taps*2+ptr;
                history[k]=history[k+Taps]=x*gain[c];
                if(x!=0) remaining[c]=Taps;
                if(remaining[c]==0) continue;
                remaining[c]--;
                int a=left[c],b=right[c];
                float dl=0,dr=0;
                for(int j=0;j<Taps;j++) {
                    float u=history[k+j];
                    dl+=bank[a+j]*u; dr+=bank[b+j]*u;
                }
                l+=dl; r+=dr;
            }
            if(--ptr<0) ptr=Taps-1;
            // Bass is omnidirectional. Match the sign of the low-frequency KEMAR response.
            l-=0.46f*sub; r-=0.46f*sub;
            lowL+=0.0207f*(l-lowL); lowR+=0.0207f*(r-lowR);
            l+=bass*lowL; r+=bass*lowR;
            refL[delay]=l; refR[delay]=r;
            l+=space*(refR[(delay-373)&2047]+0.48f*refL[(delay-773)&2047]);
            r+=space*(refL[(delay-373)&2047]+0.48f*refR[(delay-773)&2047]);
            delay=(delay+1)&2047;
            eq.Apply(ref l,ref r);
            float peak=Math.Max(Math.Abs(l),Math.Abs(r))*0.51f;
            limiter=Math.Min(limiter+0.00009f,0.87f/Math.Max(0.87f,peak));
            output[n*2]=0.51f*limiter*l; output[n*2+1]=0.51f*limiter*r;
        }
    }

    // AUX carries audio only. Linked mode reduces the motor-driving band on
    // the two rendered channels. It never claims to measure vibration.
    internal sealed class BassLink {
        struct Coeff {
            public double B0,B1,B2,A1,A2;
            public Coeff(int level) {
                double cut=-30*Math.Pow((100-level)/99.0,1.45);
                double a=Math.Pow(10,cut/80.0); // Half the shelf in each of two stages.
                double w=2*Math.PI*150/48000, c=Math.Cos(w), s=Math.Sqrt(2*a)*Math.Sin(w);
                double d=a+1+(a-1)*c+s;
                B0=a*(a+1-(a-1)*c+s)/d;
                B1=2*a*(a-1-(a+1)*c)/d;
                B2=a*(a+1-(a-1)*c-s)/d;
                A1=-2*(a-1+(a+1)*c)/d;
                A2=(a+1+(a-1)*c-s)/d;
            }
        }
        struct Section {
            double x1,x2,y1,y2;
            public double Step(double x,ref Coeff q) {
                double y=q.B0*x+q.B1*x1+q.B2*x2-q.A1*y1-q.A2*y2;
                x2=x1; x1=x; y2=y1; y1=Math.Abs(y)<1e-22?0:y;
                return y1;
            }
        }
        static readonly Coeff[] table=CreateTable();
        static Coeff[] CreateTable(){
            var a=new Coeff[101];
            for(int i=1;i<=100;i++)a[i]=new Coeff(i);
            return a;
        }
        Section l1,l2,r1,r2;
        int last=100,phase;
        bool cold=true;
        public void Reset(){
            l1=l2=r1=r2=new Section();
            phase=0;cold=true;
        }
        public void Process(float[] pcm,int frames,int level) {
            level=Math.Max(1,Math.Min(level,100));
            if(cold){last=level;cold=false;}
            if(level==100 && last==100)return;
            for(int i=0;i<frames*2;i+=2) {
                // Slew the frequency response over at most 66 ms when dragging.
                if(++phase>=32) {
                    phase=0;
                    if(last!=level) last+=Math.Sign(level-last);
                    if(last==100 && level==100){Reset();cold=false;return;}
                }
                double l=l2.Step(l1.Step(pcm[i],ref table[last]),ref table[last]);
                double r=r2.Step(r1.Step(pcm[i+1],ref table[last]),ref table[last]);
                double trim=Math.Max(1,Math.Max(Math.Abs(l),Math.Abs(r))/0.87);
                pcm[i]=(float)(l/trim);pcm[i+1]=(float)(r/trim);
            }
        }
    }
}
