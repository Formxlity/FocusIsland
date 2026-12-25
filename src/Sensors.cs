using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

namespace FocusIsland {
    sealed class Sample {
        public int Cpu=-1,Memory=-1,Gpu=-1,GpuTemp=-1,CpuTemp=-1,Fps=-1;
        public string Card="";
    }
    sealed class Sensors : IDisposable {
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out ulong idle,out ulong kernel,out ulong user);
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryInfo m);
        [StructLayout(LayoutKind.Sequential)]
        struct MemoryInfo { public uint length,load; public ulong total,free,page,pageFree,virt,virtFree,ext; }
        [StructLayout(LayoutKind.Sequential)]
        struct Usage { public uint gpu,memory; }
        [DllImport("nvml.dll",CallingConvention=CallingConvention.Cdecl),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlInit_v2();
        [DllImport("nvml.dll",CallingConvention=CallingConvention.Cdecl),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetHandleByIndex_v2(uint index,out IntPtr card);
        [DllImport("nvml.dll",CallingConvention=CallingConvention.Cdecl),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetUtilizationRates(IntPtr card,out Usage data);
        [DllImport("nvml.dll",CallingConvention=CallingConvention.Cdecl),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetTemperature(IntPtr card,int sensor,out uint degrees);
        [DllImport("nvml.dll",CallingConvention=CallingConvention.Cdecl),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlShutdown();
        ulong prevIdle,prevTotal;
        bool init,tried,failedTemp;
        int cpuT=-1;
        DateTime lastTemp;
        IntPtr gpu;
        public volatile string CsvPath;
        public volatile bool Graphics=true;
        public const string CardFolder="cards";
        public static string DirectoryPath { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,CardFolder); } }
        public static string ReadCard(string dir) {
            if(!Directory.Exists(dir)) return "";
            try {
                var json=new JavaScriptSerializer {MaxJsonLength=4096,RecursionLimit=3};
                foreach(var file in new DirectoryInfo(dir).EnumerateFiles("*.json").Take(16).OrderByDescending(f=>f.LastWriteTimeUtc)) {
                    try {
                        if((file.Attributes&FileAttributes.ReparsePoint)!=0 || file.Length>4096) continue;
                        var data=json.Deserialize<System.Collections.Generic.Dictionary<string,string>>(File.ReadAllText(file.FullName,Encoding.UTF8));
                        string v=(data["label"]+"  ·  "+data["value"]).Trim();
                        if(v.Length<=60 && !v.Any(c=>char.IsControl(c))) return v;
                    } catch {}
                }
            } catch {}
            return "";
        }
        public static int ReadFps(string path) {
            if(String.IsNullOrEmpty(path) || !File.Exists(path) || DateTime.UtcNow-File.GetLastWriteTimeUtc(path)>TimeSpan.FromSeconds(5)) return -1;
            using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var reader=new StreamReader(stream)) {
                var header=(reader.ReadLine()??"").Split(',');
                int field=Array.FindIndex(header,h=>h.Trim('"',' ').Equals("MsBetweenPresents",StringComparison.OrdinalIgnoreCase));
                if(field<0) field=Array.FindIndex(header,h=>h.Trim('"',' ').Equals("FrameTime",StringComparison.OrdinalIgnoreCase));
                if(field<0)return -1;
                if(stream.Length>65536) {reader.DiscardBufferedData();stream.Seek(-65536,SeekOrigin.End);reader.ReadLine();}
                var rows=reader.ReadToEnd().Split('\n').Reverse();
                double sum=0;int n=0;string app=null;
                foreach(string row in rows) {
                    var cells=row.Trim().Split(',');
                    double d;
                    if(cells.Length!=header.Length || !Double.TryParse(cells[field],NumberStyles.Float,CultureInfo.InvariantCulture,out d) || !(d>0 && d<3000)) continue;
                    if(app==null)app=cells[0];
                    if(cells[0]!=app) continue;
                    sum+=d;n++;
                    if(sum>=1000 || n>=360)break;
                }
                return n>=2 ? (int)Math.Round(1000*n/sum) : -1;
            }
        }
        int PackageTemp(){
            foreach(string ns in new[]{"LibreHardwareMonitor","OpenHardwareMonitor"}) {
                try {
                    using(var query=new ManagementObjectSearcher(@"root\"+ns,"SELECT Name,Value FROM Sensor WHERE SensorType='Temperature'"))
                    using(var result=query.Get()){
                        foreach(ManagementObject row in result) {
                            var name=Convert.ToString(row["Name"]);
                            if(name.IndexOf("CPU Package",StringComparison.OrdinalIgnoreCase)<0 && !name.Contains("Tctl/Tdie"))continue;
                            int t=Convert.ToInt32(row["Value"]);
                            if(t>0 && t<150)return t;
                        }
                    }
                }catch {}
            }
            failedTemp=true;
            return -1;
        }
        public Sample Read(){
            var s=new Sample();
            ulong idle,kernel,user;
            if(GetSystemTimes(out idle,out kernel,out user)){
                ulong total=kernel+user;
                if(prevTotal>0 && total>prevTotal && idle>=prevIdle)
                    s.Cpu=(int)Math.Max(0,Math.Round(100-(idle-prevIdle)*100.0/(total-prevTotal)));
                prevIdle=idle;prevTotal=total;
            }
            MemoryInfo m=new MemoryInfo();m.length=(uint)Marshal.SizeOf(m);
            if(GlobalMemoryStatusEx(ref m))s.Memory=(int)m.load;
            if(!Graphics && init) Dispose();
            if(Graphics)try {
                if(!tried) {
                    tried=true;
                    init=nvmlInit_v2()==0;
                    if(init && nvmlDeviceGetHandleByIndex_v2(0,out gpu)!=0)gpu=IntPtr.Zero;
                }
                if(gpu!=IntPtr.Zero) {
                    uint temp; Usage u;
                    if(nvmlDeviceGetTemperature(gpu,0,out temp)==0)s.GpuTemp=(int)temp;
                    if(nvmlDeviceGetUtilizationRates(gpu,out u)==0)s.Gpu=(int)u.gpu;
                }
            }catch {}
            if((DateTime.UtcNow-lastTemp).TotalSeconds>(failedTemp?90:5)){
                lastTemp=DateTime.UtcNow;failedTemp=false;cpuT=PackageTemp();
            }
            s.CpuTemp=cpuT;
            try{s.Fps=ReadFps(CsvPath);}catch{}
            s.Card=ReadCard(DirectoryPath);
            return s;
        }
        public void Dispose(){
            try{if(init)nvmlShutdown();}catch{}
            gpu=IntPtr.Zero;init=tried=false;
        }
    }
}
