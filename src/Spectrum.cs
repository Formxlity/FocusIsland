using System;
using System.Runtime.InteropServices;
using System.Threading;
namespace FocusIsland {
    // WASAPI render endpoint only. Audio stays in memory for one analysis window.
    sealed class Spectrum : IDisposable {
        [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
        [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Devices { void Skip(); void GetDefaultAudioEndpoint(int flow,int role,out Device device); }
        [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Device { void Activate(ref Guid id,int context,IntPtr param,[MarshalAs(UnmanagedType.Interface)]out Audio client); }
        [ComImport,Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Audio {
            void Initialize(int mode,uint flags,long duration,long period,IntPtr format,IntPtr session);
            void GetBufferSize(); void GetStreamLatency(); void GetCurrentPadding(); void IsFormatSupported();
            void GetMixFormat(out IntPtr format); void GetDevicePeriod();
            void Start(); void Stop(); void Reset(); void SetEventHandle();
            void GetService(ref Guid id,[MarshalAs(UnmanagedType.Interface)]out Capture capture);
        }
        [ComImport,Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Capture {
            void GetBuffer(out IntPtr data,out uint frames,out uint flags,IntPtr device,IntPtr time);
            void ReleaseBuffer(uint frames);void GetNextPacketSize(out uint frames);
        }
        const int N=1024;
        public volatile double[] Levels=new double[12];
        public volatile bool Failed;
        volatile bool done;
        public void Start(){
            var t=new Thread(Run){IsBackground=true};
            t.SetApartmentState(ApartmentState.MTA);t.Start();
        }
        public static double[] Analyse(float[] samples,int rate) {
            var result=new double[12];
            // Goertzel filters for 12 logarithmically spaced frequency bands.
            for(int i=0;i<result.Length;i++) {
                double hz=65*Math.Pow(1.55,i), a=2*Math.Cos(2*Math.PI*hz/rate), p=0,q=0;
                for(int j=0;j<N;j++){
                    double v=samples[j]+a*p-q; q=p;p=v;
                }
                double amp=Math.Sqrt(Math.Max(0,p*p+q*q-a*p*q))/N;
                result[i]=Math.Min(1,Math.Log10(1+amp*400)/1.65);
            }
            return result;
        }
        void Run(){
            Devices devices=null;Device device=null;Audio audio=null;Capture capture=null;
            IntPtr fmt=IntPtr.Zero;
            try {
                devices=(Devices)new Enumerator();devices.GetDefaultAudioEndpoint(0,1,out device);
                Guid id=typeof(Audio).GUID;
                device.Activate(ref id,23,IntPtr.Zero,out audio);
                audio.GetMixFormat(out fmt);
                int tag=(ushort)Marshal.ReadInt16(fmt),channels=Marshal.ReadInt16(fmt,2);
                int rate=Marshal.ReadInt32(fmt,4),bits=Marshal.ReadInt16(fmt,14);
                if(tag==65534 && Marshal.ReadInt16(fmt,16)>=22)tag=Marshal.ReadInt32(fmt,24);
                if(tag!=3 || bits!=32 || channels<1 || channels>32)throw new NotSupportedException();
                audio.Initialize(0,0x20000,2000000,0,fmt,IntPtr.Zero);
                id=typeof(Capture).GUID;audio.GetService(ref id,out capture);
                audio.Start();
                var raw=new float[rate*channels];var window=new float[N];
                int cursor=0;
                while(!done) {
                    Thread.Sleep(40);
                    uint count;capture.GetNextPacketSize(out count);
                    bool any=false;
                    while(count>0 && !done){
                        IntPtr buffer;uint flags;
                        capture.GetBuffer(out buffer,out count,out flags,IntPtr.Zero,IntPtr.Zero);
                        try{
                            if((flags&2)==0 && count>0 && count<=rate && buffer!=IntPtr.Zero){
                                any=true;
                                Marshal.Copy(buffer,raw,0,(int)count*channels);
                                for(int i=0;i<count;i++){
                                    window[cursor++]=raw[i*channels];
                                    if(cursor==N){Levels=Analyse(window,rate);cursor=0;}
                                }
                            }
                        }finally{capture.ReleaseBuffer(count);}
                        capture.GetNextPacketSize(out count);
                    }
                    if(!any){cursor=0;Levels=new double[12];}
                }
                audio.Stop();
            }catch{Failed=true;}
            finally{
                if(fmt!=IntPtr.Zero)Marshal.FreeCoTaskMem(fmt);
                foreach(object o in new object[]{capture,audio,device,devices})if(o!=null)Marshal.ReleaseComObject(o);
            }
        }
        public void Dispose(){done=true;}
    }
}
