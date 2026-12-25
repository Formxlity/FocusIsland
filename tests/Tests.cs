using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Linq;
using FocusIsland;

static class Tests {
    static void Check(bool good,string name){
        if(!good)throw new Exception(name);Console.WriteLine("PASS "+name);
    }
    static void Export(Border root,string name,int w,int h){
        root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();
        var bitmap=new RenderTargetBitmap(w*2,h*2,192,192,PixelFormats.Pbgra32);
        bitmap.Render(root);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bitmap));
        using(var stream=File.Create("bin/"+name+".png"))enc.Save(stream);
    }
    [STAThread]static void Main(){
        try{
            var input=new float[1024];
            for(int n=0;n<input.Length;n++)input[n]=(float)(.02*Math.Sin(2*Math.PI*65*Math.Pow(1.55,6)*n/48000));
            var band=Spectrum.Analyse(input,48000);
            Check(band[6]>0 && band[6]==band.Max(),"spectrum filter bank");
            Check(Spectrum.Analyse(new float[1024],48000).All(v=>v==0),"silence");
            string folder=Path.Combine("bin","fixture");
            Directory.CreateDirectory(folder);
            string log=Path.Combine(folder,"frames.csv");
            File.WriteAllText(log,"Application,MsBetweenPresents\nsim,10\nsim,10\nsim,10\n");
            Check(Sensors.ReadFps(log)==100,"CSV conversion");
            File.SetLastWriteTimeUtc(log,DateTime.UtcNow.AddMinutes(-1));
            Check(Sensors.ReadFps(log)==-1,"no stale FPS");
            File.WriteAllText(Path.Combine(folder,"sample.json"),"{\"label\":\"设备\",\"value\":\"运行\"}");
            Check(Sensors.ReadCard(folder)=="设备  ·  运行","card");
            File.WriteAllText(Path.Combine(folder,"sample.json"),"[]broken");
            Check(Sensors.ReadCard(folder)=="","bad card");
            Sample s;
            using(var hw=new Sensors()){
                hw.Read();Thread.Sleep(650);s=hw.Read();
                Console.WriteLine("CPU {0}, RAM {1}, GPU {2}%, GPU {3} C, CPU {4} C",s.Cpu,s.Memory,s.Gpu,s.GpuTemp,s.CpuTemp);
                Check(s.Cpu>=0 && s.Cpu<=100 && s.Memory>0 && s.Memory<=100,"hardware");
            }
            var reading=Task.Run(()=>new Player().Read());
            Check(reading.Wait(6000),"media probe without playback");
            Console.WriteLine("Media session "+reading.Result.Available);
            var island=new Island(null,null);
            var root=(Border)island.Win.Content;
            island.Win.Content=null;
            root.Resources=island.Win.Resources;root.UseLayoutRounding=true;
            System.Windows.Documents.TextElement.SetForeground(root,Brushes.White);
            System.Windows.Documents.TextElement.SetFontFamily(root,island.Win.FontFamily);
            System.Windows.Documents.TextElement.SetFontSize(root,13);
            island.Preview(s);Export(root,"open",396,250);
            island.Get<Button>("Timer").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(island.Get<Button>("Timer").Content.ToString().StartsWith("Pause"),"focus");
            island.Flash("Codex turn ended");
            Check(island.Get<TextBlock>("Center").Text=="Codex turn ended","notification");
            island.Win.Close();
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\FocusIsland.Codex.Done.1"))
            using(var wake=new EventWaitHandle(false,EventResetMode.AutoReset)){
                var app=new Application();var live=new Island(signal,wake);
                live.Win.Opacity=0;live.Win.IsHitTestVisible=false;
                var watch=System.Diagnostics.Stopwatch.StartNew();
                var cycle=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
                int phase=0;
                cycle.Tick+=delegate {
                    if(watch.ElapsedMilliseconds>9000)throw new TimeoutException("UI cycle");
                    if(phase==0 && live.Get<TextBlock>("Cpu").Text.EndsWith("%")){
                        Check(live.Win.ActualWidth==244,"compact window");
                        var visual=(Border)live.Win.Content;
                        var data=new RenderTargetBitmap(488,88,192,192,PixelFormats.Pbgra32);
                        data.Render(visual);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(data));
                        using(var stream=File.Create("bin/small.png"))enc.Save(stream);
                        live.Get<Button>("Pin").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));phase++;
                    }else if(phase==1 && live.Win.ActualWidth>=395 && live.Win.ActualHeight>=249){
                        Check(true,"expanded window");
                        using(var p=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("bin/FocusIsland.exe","--codex-done"){UseShellExecute=false,CreateNoWindow=true})){
                            Check(p.WaitForExit(3000) && p.ExitCode==0,"Codex hook process");
                        }
                        phase++;
                    }else if(phase==2 && live.Get<TextBlock>("Center").Text=="Codex turn ended"){
                        Check(true,"hook received");live.TestHide();wake.Set();phase++;
                    }else if(phase==3 && live.Win.IsVisible){
                        Check(true,"restore from tray");cycle.Stop();live.Win.Close();
                    }
                };
                cycle.Start();app.Run(live.Win);
                Check(live.IsTrayClosed(),"tray closed");
            }
        }catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}
    }
}
