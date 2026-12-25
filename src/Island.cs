using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Path=System.IO.Path;

namespace FocusIsland {
    sealed class Island {
        public readonly Window Win;
        readonly Border shell;
        readonly Grid body;
        readonly ContextMenu menu=new ContextMenu();
        readonly Sensors sensors=new Sensors();
        readonly Player player=new Player();
        readonly Stopwatch focus=new Stopwatch();
        readonly DispatcherTimer tick=new DispatcherTimer(), waveTick=new DispatcherTimer();
        readonly Stopwatch age=Stopwatch.StartNew();
        readonly Border[] bars=new Border[12];
        readonly Brush defaultArt;
        readonly string petPath=FindPet();
        static string FindPet(){
            var desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var english=Path.Combine(desktop,"Bailong.lnk");
            return File.Exists(english) ? english : Path.Combine(desktop,"白龙桌宠.lnk");
        }
        readonly EventWaitHandle notify,wake;
        Forms.NotifyIcon tray;
        Spectrum spectrum;
        Sample sample=new Sample();
        Song song=new Song();
        bool expanded,pinned,hover=true,loading,mediaBusy,dragging,quit,hidden,quiet,showFps;
        bool? plugged;
        long toastUntil,nextRead,nextMedia,collapseAt,expandAt;
        string toast="";
        Point start;
        double anchor,delta,top;
        MenuItem stay,audio;
        public T Get<T>(string id) where T:class {return Win.FindName(id) as T;}
        TextBlock Text(string id){return Get<TextBlock>(id);}
        Button Btn(string id){return Get<Button>(id);}
        static Brush Paint(string color){var b=(Brush)new BrushConverter().ConvertFromString(color);b.Freeze();return b;}
        static readonly Brush mint=Paint("#83F3C3"),muted=Paint("#AFB6C9"),red=Paint("#FF9F8A");
        public Island(EventWaitHandle notice, EventWaitHandle bring) {
            notify=notice;wake=bring;
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Island.xaml"))
                Win=(Window)XamlReader.Load(stream);
            shell=Get<Border>("Shell");body=Get<Grid>("Body");
            defaultArt=Get<Border>("Artwork").Background;
            for(int i=0;i<bars.Length;i++){
                bars[i]=new Border {Width=3,Height=3,Background=i<6?mint:Paint("#B7A1F7"),CornerRadius=new CornerRadius(2),
                   VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(1.3,0,1.3,0)};
                Get<StackPanel>("Wave").Children.Add(bars[i]);
            }
            var head=Get<Grid>("Head");
            head.MouseLeftButtonDown+=(o,e)=>{
                if(e.ClickCount==2){Home();return;}
                dragging=true;start=Win.PointToScreen(e.GetPosition(Win));delta=anchor;head.CaptureMouse();
            };
            head.MouseMove+=(o,e)=>{
                if(!dragging || e.LeftButton!=MouseButtonState.Pressed)return;
                var now=Win.PointToScreen(e.GetPosition(Win));anchor=delta+(now.X-start.X)/Scale();Place();
            };
            head.MouseLeftButtonUp+=(o,e)=>{
                if(!dragging)return;
                var end=Win.PointToScreen(e.GetPosition(Win));dragging=false;head.ReleaseMouseCapture();
                if(Math.Abs(end.X-start.X)<5)Lock(!pinned);
            };
            head.LostMouseCapture+=delegate{dragging=false;};
            Win.SizeChanged+=delegate{Place();};
            Win.MouseEnter+=delegate {collapseAt=0;if(hover && !expanded)expandAt=age.ElapsedMilliseconds+160;};
            Win.MouseLeave+=delegate {expandAt=0;collapseAt=age.ElapsedMilliseconds+480;};
            Win.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Escape)Lock(false);};
            Btn("Play").Click+=delegate{Control(0);};
            Btn("Prev").Click+=delegate{Control(-1);};
            Btn("Next").Click+=delegate{Control(1);};
            Btn("Timer").Click+=delegate{if(focus.IsRunning)focus.Stop();else focus.Start();Render();};
            Btn("Pin").Click+=delegate{Lock(!pinned);};
            Btn("Options").Click+=delegate{OpenMenu();};
            Btn("Pet").Visibility=File.Exists(petPath)?Visibility.Visible:Visibility.Collapsed;
            Btn("Pet").ToolTip="Open your installed Bailong desktop pet";
            Btn("Pet").Click+=delegate{
                try {
                    var running=Process.GetProcessesByName("BailongEnhanced");
                    bool already=running.Length>0;
                    foreach(var p in running)p.Dispose();
                    if(already){Flash("Bailong is running");return;}
                    Process.Start(new ProcessStartInfo(petPath){UseShellExecute=true});
                    Flash("Opening Bailong");
                }catch{Flash("Bailong unavailable");}
            };
            BuildMenu(); Win.ContextMenu=menu;
            Win.Loaded+=delegate{Home();Start();};
            Win.Closed+=delegate{Cleanup();};
            Home();
        }
        double Scale(){
            var src=PresentationSource.FromVisual(Win);return src==null ? 1 : src.CompositionTarget.TransformToDevice.M11;
        }
        void Home(){
            anchor=SystemParameters.WorkArea.Left+SystemParameters.WorkArea.Width/2;
            top=SystemParameters.WorkArea.Top+9;Place();
        }
        void Place(){
            double width=Win.ActualWidth>0 ? Win.ActualWidth : 244;
            var rect=SystemParameters.WorkArea;
            anchor=Math.Max(rect.Left+122,Math.Min(rect.Right-122,anchor));
            Win.Left=Math.Round(Math.Max(rect.Left,Math.Min(rect.Right-width,anchor-width/2)));Win.Top=top;
        }
        void Lock(bool on){
            pinned=on;stay.IsChecked=on;Btn("Pin").Content=on?"Collapse":"Pin";expandAt=0;Expand(on);
        }
        void Expand(bool open){
            if(expanded==open)return;
            expanded=open;
            if(open){body.Visibility=Visibility.Visible;nextRead=nextMedia=0;}
            var duration=TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation?210:0);
            Action<DependencyProperty,double> animate=(prop,to)=>{
                double from=(double)shell.GetValue(prop);
                shell.SetValue(prop,to);
                var motion=new DoubleAnimation(from,to,duration){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
                if(prop==FrameworkElement.HeightProperty)motion.Completed+=delegate{
                    if(!expanded)body.Visibility=Visibility.Collapsed;
                };
                shell.BeginAnimation(prop,motion);
            };
            animate(FrameworkElement.WidthProperty,open?396:244);
            animate(FrameworkElement.HeightProperty,open?250:44);
            body.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(open?0:1,open?1:0,duration));
            Render();
        }
        MenuItem Option(string title,Action fn,bool? initial=null){
            var item=new MenuItem {Header=title,IsCheckable=initial.HasValue,IsChecked=initial??false};
            item.Click+=delegate{fn();};menu.Items.Add(item);return item;
        }
        void BuildMenu(){
            stay=Option("Pin expanded view",()=>Lock(!pinned),false);
            Option("Expand on hover",()=>hover=!hover,true);
            Option("Center on screen",Home);
            Option("Reset 25-minute timer",()=>{focus.Reset();Render();});
            menu.Items.Add(new Separator());
            audio=Option("Audio spectrum (local system output)",()=>{
                if(spectrum!=null){spectrum.Dispose();spectrum=null;waveTick.Stop();}
                else{spectrum=new Spectrum();spectrum.Start();waveTick.Start();}
            },false);
            Option("Show NVIDIA metrics",()=>{sensors.Graphics=!sensors.Graphics;nextRead=0;},true);
            Option("Show FPS in compact view",()=>{showFps=!showFps;Render();},false);
            Option("Choose PresentMon CSV…",()=>{
                var file=new Microsoft.Win32.OpenFileDialog{Filter="PresentMon CSV|*.csv"};
                if(file.ShowDialog(Win)==true){sensors.CsvPath=file.FileName;nextRead=0;Flash("FPS source selected");}
            });
            Option("Hide track details",()=>{quiet=!quiet;nextMedia=0;ShowSong();},false);
            menu.Items.Add(new Separator());
            Option("Preview power alert",()=>Flash("Preview: plugged in"));
            Option("Preview Codex alert",()=>Flash("Preview: Codex done"));
            Option("Open cards folder",()=>{
                try{Directory.CreateDirectory(Sensors.DirectoryPath);Process.Start(new ProcessStartInfo(Sensors.DirectoryPath){UseShellExecute=true});}
                catch{Flash("Cards unavailable");}
            });
            Option("Hide to tray",Hide);Option("Quit FocusIsland",()=>Win.Close());
            menu.Closed+=delegate{collapseAt=age.ElapsedMilliseconds+500;};
        }
        void OpenMenu(){menu.PlacementTarget=shell;menu.IsOpen=true;}
        void Hide(){hidden=true;Win.Hide();waveTick.Stop();if(spectrum!=null){spectrum.Dispose();spectrum=null;audio.IsChecked=false;}}
        void Show(){hidden=false;Win.Show();Home();nextRead=nextMedia=0;}
        void Start(){
            tray=new Forms.NotifyIcon {Text="FocusIsland · Click to show or hide",Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),Visible=true};
            tray.MouseClick+=(o,e)=>{
                if(e.Button==Forms.MouseButtons.Left){if(hidden)Show();else Hide();}
                else if(e.Button==Forms.MouseButtons.Right){if(hidden)Show();OpenMenu();}
            };
            waveTick.Interval=TimeSpan.FromMilliseconds(48);
            waveTick.Tick+=delegate{
                if(spectrum==null)return;
                if(spectrum.Failed){spectrum.Dispose();spectrum=null;audio.IsChecked=false;waveTick.Stop();Flash("Audio unavailable");return;}
                var levels=spectrum.Levels;
                for(int i=0;i<bars.Length;i++)bars[i].Height=Math.Max(3,0.55*bars[i].Height+0.45*(3+20*levels[i]));
            };
            tick.Interval=TimeSpan.FromMilliseconds(160);
            tick.Tick+=delegate{Update();};tick.Start();Update();
        }
        void Cleanup(){
            quit=true;tick.Stop();waveTick.Stop();
            if(spectrum!=null)spectrum.Dispose();
            if(!loading)sensors.Dispose();
            if(tray!=null){tray.Visible=false;tray.Dispose();}
        }
        async void ReadSensors(){
            loading=true;
            try{sample=await Task.Run(()=>sensors.Read());}
            catch{}finally{loading=false;if(quit)sensors.Dispose();}
        }
        async void ReadMedia(){
            mediaBusy=true;
            try{song=await Task.Run(()=>player.Read());if(!quit)ShowSong();}
            catch{}finally{mediaBusy=false;}
        }
        async void Control(int direction){
            if(!await player.Command(direction))Flash("Control unavailable");
            nextMedia=0;
        }
        public void ShowSong(){
            Text("Title").Text=quiet?"Media controls":String.IsNullOrWhiteSpace(song.Title)?(song.Available?"System media":"Not playing"):song.Title;
            Text("Artist").Text=quiet?"Track details hidden":String.IsNullOrWhiteSpace(song.Artist)?(song.Available?(song.Playing?"Playing":"Paused"):"Start a media app"):song.Artist;
            bool art=song.Art!=null && !quiet;
            Get<Border>("Artwork").Background=art?new ImageBrush(song.Art){Stretch=Stretch.UniformToFill}:defaultArt;
            Get<Grid>("Disc").Visibility=art?Visibility.Collapsed:Visibility.Visible;
            Btn("Play").Content=song.Playing?"\uE769":"\uE768";
            Btn("Play").IsEnabled=Btn("Prev").IsEnabled=Btn("Next").IsEnabled=song.Available;
            Get<Border>("Progress").Width=song.Progress*165;
        }
        public void Flash(string message) {
            toast=message;toastUntil=age.ElapsedMilliseconds+3800;
            Text("Center").BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.05,1,TimeSpan.FromMilliseconds(310)));
            Render();
        }
        void Update(){
            long now=age.ElapsedMilliseconds;
            if(wake.WaitOne(0))Show();
            if(notify.WaitOne(0) && !hidden)Flash("Codex turn ended");
            if(focus.Elapsed.TotalSeconds>=1500){focus.Reset();if(!hidden)Flash("Time for a break");}
            if(hidden)return;
            if(expandAt!=0 && now>=expandAt && !dragging && Win.IsMouseOver){expandAt=0;Expand(true);}
            if(collapseAt!=0 && now>=collapseAt && !pinned && !dragging && !menu.IsOpen && !Win.IsMouseOver){collapseAt=0;Expand(false);}
            if(now>=nextRead && !loading){nextRead=now+(sample.Cpu<0?950:expanded?1550:4500);ReadSensors();}
            if(now>=nextMedia && !mediaBusy){nextMedia=now+(expanded?1300:3300);ReadMedia();}
            var current=Forms.SystemInformation.PowerStatus.PowerLineStatus;
            if(current!=Forms.PowerLineStatus.Unknown){
                bool ac=current==Forms.PowerLineStatus.Online;
                if(plugged.HasValue && plugged.Value!=ac)Flash(ac?"Plugged in":"On battery");
                plugged=ac;
            }
            Render();
        }
        static string Value(int n,string suffix){return n<0?"—":n+suffix;}
        void Metric(string key,int n){
            Text(key).Text=Value(n,"%");Get<Border>(key+"Bar").Width=Math.Max(0,Math.Min(100,n))*.94;
        }
        public void Render(){
            var p=Forms.SystemInformation.PowerStatus;
            int level=(int)Math.Round(p.BatteryLifePercent*100);
            bool battery=level>=0 && level<=100 && (p.BatteryChargeStatus&Forms.BatteryChargeStatus.NoSystemBattery)==0;
            Text("Time").Text=DateTime.Now.ToString("HH:mm");
            Text("Percent").Text=battery?level+"%":"AC";
            Get<Grid>("Cell").Visibility=battery?Visibility.Visible:Visibility.Collapsed;
            Get<Border>("Fill").Width=battery?level*.15:0;
            Get<Border>("Fill").Background=level<=20?red:mint;
            Text("Charge").Visibility=plugged==true?Visibility.Visible:Visibility.Collapsed;
            string left=TimeSpan.FromSeconds(Math.Ceiling(Math.Max(0,1500-focus.Elapsed.TotalSeconds))).ToString(@"mm\:ss");
            Btn("Timer").Content=(focus.IsRunning?"Pause":focus.ElapsedTicks>0?"Resume":"Focus")+"  "+left;
            bool toastOn=age.ElapsedMilliseconds<toastUntil;
            Get<StackPanel>("Power").Visibility=!expanded && (toastOn || focus.IsRunning) ? Visibility.Collapsed:Visibility.Visible;
            bool wave=!toastOn && !focus.IsRunning && spectrum!=null && !showFps;
            Get<StackPanel>("Wave").Visibility=wave?Visibility.Visible:Visibility.Collapsed;
            var center=Text("Center");
            center.Foreground=toastOn || focus.IsRunning?mint:muted;
            center.Text=toastOn?toast:focus.IsRunning?"Focus "+left:showFps?Value(sample.Fps,"")+" FPS":wave?"":sample.Card.Length>0?sample.Card:
                !expanded && song.Playing && !quiet && song.Title.Length>0?song.Title:
                expanded || sample.Cpu<0?"FocusIsland":"CPU "+Value(sample.Cpu,"%");
            if(!Object.Equals(center.ToolTip,center.Text))center.ToolTip=center.Text;
            Metric("Cpu",sample.Cpu);Metric("Gpu",sample.Gpu);Metric("Ram",sample.Memory);
            Text("CpuT").Text=Value(sample.CpuTemp,"°C");Text("GpuT").Text=Value(sample.GpuTemp,"°C");
            Text("Fps").Text=Value(sample.Fps,"")+" FPS";
        }
        #if TEST
        public void TestHide(){Hide();}
        public bool IsTrayClosed(){return tray!=null && !tray.Visible;}
        public void Preview(Sample data){sample=data;body.Visibility=Visibility.Visible;shell.Width=396;shell.Height=250;expanded=true;ShowSong();Render();}
        #endif
    }

    static class Program {
        const string Notice=@"Local\FocusIsland.Codex.Done.1", Wake=@"Local\FocusIsland.Show.1";
        [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
        [STAThread]public static void Main(string[] args){
            if(args.Length==1 && args[0]=="--codex-done"){
                try{using(var evt=EventWaitHandle.OpenExisting(Notice))evt.Set();}catch{}
                try{Console.WriteLine("{}");}catch{}return;
            }
            bool fresh;
            using(var mutex=new Mutex(true,@"Local\FocusIsland.App.1",out fresh))
            using(var wake=new EventWaitHandle(false,EventResetMode.AutoReset,Wake)){
                if(!fresh){wake.Set();return;}
                using(var done=new EventWaitHandle(false,EventResetMode.AutoReset,Notice)){
                    SetProcessDPIAware();var app=new Application();
                    var island=new Island(done,wake);
                    app.Run(island.Win);
                }
            }
        }
    }
}
