using System;
using System.IO;
using System.Diagnostics;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
class Startup : Form {
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Timer tick=new Timer {Interval=40};
    readonly Process child;
    readonly Font brand=new Font("Segoe UI",21,FontStyle.Bold,GraphicsUnit.Pixel);
    readonly Font caption=new Font("Segoe UI",13,FontStyle.Regular,GraphicsUnit.Pixel);
    long poll;
    readonly ProgressInfo status; public Startup(Process p,ProgressInfo live=null){status=live;
        child=p; Text="Aizen VI"; FormBorderStyle=FormBorderStyle.None;
        ClientSize=new Size(376,132);using(var outline=PaintKit.Shape(0,0,376,132,20))Region=new Region(outline);StartPosition=FormStartPosition.CenterScreen;
        ShowInTaskbar=false; DoubleBuffered=true; BackColor=Color.FromArgb(16,17,20);
        tick.Tick+=delegate {
            long now=clock.ElapsedMilliseconds;
            if(Play.ready){Close();return;}
            if(now>=poll){
                poll=now+240;
                if(child==null){if(now>=1200){Close();return;}}
                else {
                    child.Refresh();
                    if(child.HasExited || child.MainWindowHandle!=IntPtr.Zero){Close();return;}
                }
            }
            Invalidate(new Rectangle(0,66,376,66));
        };
    }
    protected override void OnShown(EventArgs e){base.OnShown(e);tick.Start();}
    protected override void Dispose(bool disposing){
        if(disposing){tick.Dispose();brand.Dispose();caption.Dispose();}base.Dispose(disposing);
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        using(var edge=new Pen(Color.FromArgb(58,60,66)))using(var outline=PaintKit.Shape(0,0,375,131,20))g.DrawPath(edge,outline);
        if(e.ClipRectangle.Top<120){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(33,42);
            g.FillPolygon(Brushes.White,new Point[]{new Point(0,16),new Point(14,2),new Point(41,2),new Point(12,31),new Point(2,31),new Point(23,10),new Point(18,10)});
            g.FillPolygon(Brushes.White,new Point[]{new Point(48,28),new Point(34,42),new Point(7,42),new Point(36,13),new Point(46,13),new Point(25,34),new Point(30,34)});
            g.ResetTransform();
            g.DrawString("A I Z E N   VI",brand,Brushes.White,106,36);
            string message="Launching game";
            if(status!=null)lock(status)if(!status.Started&&!status.Busy)message="Checking game files";else if(status.Busy)message=status.Title+(status.Fraction>=0?"   "+Math.Floor(status.Fraction*100)+"%":"");
            g.DrawString(message,caption,Brushes.Silver,108,70);
        }
        int x=(int)(142-142*Math.Cos(clock.ElapsedMilliseconds*Math.PI/1400.0));
        g.FillRectangle(Brushes.White,x,129,92,3);
    }
}
class Play {
    public static volatile bool ready;
    static readonly Stopwatch startupClock=new Stopwatch();
    static readonly object startupLog=new object();
    static volatile bool startingGame;
    static void Mark(string phase){
        if(!startupClock.IsRunning)return;
        try{
            lock(startupLog){
                var folder=Path.Combine(Extras.Home,"logs");
                Directory.CreateDirectory(folder);
                File.AppendAllText(Path.Combine(folder,"Aizen-startup.log"),
                    DateTime.Now.ToString("s")+"  "+startupClock.ElapsedMilliseconds+" ms  "+phase+Environment.NewLine);
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    // Read small startup indexes and local SDK files while the host verifies the
    // game. Never load code, edit caches or wait for the worker before playing.
    static void WarmStartup(string dir,ProgressInfo status){
        if(Environment.GetEnvironmentVariable("AIZEN_READ_AHEAD")=="0")return;
        var timer=Stopwatch.StartNew();
        byte[] buffer=new byte[256*1024];
        int bytes=0;
        Action<string,int> warm=(file,limit)=>{
            try{
                if(!File.Exists(file)||ready||timer.ElapsedMilliseconds>5500)return;
                using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,4096,FileOptions.None)){
                    int left=limit*1024*1024;
                    while(left>0&&!ready&&timer.ElapsedMilliseconds<5500){
                        lock(status)if(status.Busy)return;
                        int n=stream.Read(buffer,0,Math.Min(left,buffer.Length));
                        if(n==0)break;
                        left-=n;bytes+=n;
                    }
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        };
        warm(Path.Combine(dir,@"native\render.pack"),3);
        warm(Path.Combine(dir,@"home\cache-next\pipelines\pc\pipelines.list"),8);
        warm(Path.Combine(dir,@"home\cache-next\pipelines\pc\drawn.bin"),4);
        warm(Path.Combine(dir,@"dlss\nvngx_dlss.dll"),64);
        warm(Path.Combine(RuntimeHome.Desktop?dir:Extras.Home,@"xess\libxess_fg.dll"),24);
        warm(Path.Combine(dir,@"native\render.pipelines"),64);
        Mark("Read ahead "+(bytes/1048576)+" MiB in "+timer.ElapsedMilliseconds+" ms");
    }


    static string MeasureMode(string file, bool fg) {
        var inv=System.Globalization.CultureInfo.InvariantCulture;
        var regex=new System.Text.RegularExpressions.Regex(@"::frames: ([\d.]+) fps, [\d.]+ ms a frame, the longest ([\d.]+) ms.*?; (?:(\d+) fps with generated ones; )?(\d+) of (\d+) MiB");
        int samples=0,over=0,peak=0,hitches=0;
        var rates=new System.Collections.Generic.List<double>(); int met=0; var tail=new System.Collections.Generic.Queue<double>();
        double real=0,shown=0,longest=0,overRate=0,underRate=0,shaderWait=0,bufferWait=0;
        string build="unknown";
        bool paired=false,separate=false;
        double pending=-1;
        var realByLoad=new double[3]; var countByLoad=new int[3];
        string stall=""; double worstLogged=0; int pressure=0, detailed=0; bool scene=false,active=false,skip=true,rrb=false,enabled=false;
        foreach(var line in File.ReadLines(file)) {
            if(line.Contains("Aizen: XeSS dual-output pipeline ready"))paired=true;
            if(line.Contains("Aizen: using separate XeSS passes"))separate=true;
            if(pending>=0 && line.Contains(" draws/frame")){
                var draws=System.Text.RegularExpressions.Regex.Match(line,@"(\d+) draws/frame");
                if(draws.Success){
                    int count=int.Parse(draws.Groups[1].Value,inv);
                    int band=count<4500?0:count<6000?1:2;
                    realByLoad[band]+=pending;countByLoad[band]++;
                }
                pending=-1;
            }
            if(line.Contains("::start: this version: "))build=line.Substring(line.IndexOf("this version: ")+14).Trim();
            if(line.Contains("textures go beside the card when its memory comes near the limit: yes"))rrb=true;
            if(line.Contains("::screen::generated: frame generation:")) {
                enabled=line.Contains("generation: on");
                skip=true;
            }
            if(line.Contains("restored object_detail_distance") || line.Contains("the first pictures by XeSS:")) {active=true;skip=true;}
            if(!active)continue;
            if(scene && !skip && enabled==fg && line.Contains("::frames: long frame ")){
                foreach(System.Text.RegularExpressions.Match msec in System.Text.RegularExpressions.Regex.Matches(line,@"(waiting for graphics programs|buffers) ([\d.]+) ms")){
                    double ms=double.Parse(msec.Groups[2].Value,inv);
                    if(msec.Groups[1].Value=="buffers")bufferWait=Math.Max(bufferWait,ms);
                    else shaderWait=Math.Max(shaderWait,ms);
                }
                var detail=System.Text.RegularExpressions.Regex.Match(line,@"long frame \d+: ([\d.]+) ms,.*?this program had ([\d.]+) of (\d+) processors");
                if(detail.Success){
                    double duration=double.Parse(detail.Groups[1].Value,inv);
                    if(duration>=100){
                        detailed++;
                        if(double.Parse(detail.Groups[2].Value,inv)>=0.95*int.Parse(detail.Groups[3].Value,inv))pressure++;
                        if(duration>worstLogged){
                            worstLogged=duration;
                            stall=String.Format(inv,"{0:F1} ms at {1} UTC | CPU use {2} of {3} logical processors",duration,line.Substring(11,8),detail.Groups[2].Value,detail.Groups[3].Value);
                        }
                    }
                }
            }
            if(!line.Contains("::frames: "))continue; var m=regex.Match(line);
            if(!m.Success)continue; pending=-1;
            if(!scene){
                if(int.Parse(m.Groups[4].Value,inv)<4000)continue;
                scene=true; skip=true;
            }
            if(skip){skip=false;continue;}
            if(enabled!=fg || m.Groups[3].Success!=fg)continue;
            samples++;
            double baseFps=double.Parse(m.Groups[1].Value,inv); real+=baseFps;pending=baseFps; rates.Add(baseFps);
            if(baseFps>=20) met++;
            tail.Enqueue(baseFps); if(tail.Count>8)tail.Dequeue();
            double worst=double.Parse(m.Groups[2].Value,inv);
            longest=Math.Max(longest,worst);
            if(worst>=100)hitches++;
            shown+=fg?int.Parse(m.Groups[3].Value,inv):baseFps;
            int excess=int.Parse(m.Groups[4].Value,inv)-int.Parse(m.Groups[5].Value,inv);
            if(excess>0){over++;overRate+=baseFps;}else underRate+=baseFps;
            peak=Math.Max(peak,excess);
        }
        string label=build+" | "+(fg?"Generated frames on":"Generated frames off")+Environment.NewLine;
        if(samples==0)return "";
        if(fg && (paired||separate))label+=separate?"Separate XeSS passes used\r\n":"XeSS dual-output pipeline ready\r\n";
        var bands=new[]{"Under 4500","4500 to 5999","6000 or more"};
        for(int i=0;i<3;i++)if(countByLoad[i]>0)
            label+=String.Format(inv,"{0} draws/frame | {1:F1} rendered FPS in {2} samples\r\n",bands[i],realByLoad[i]/countByLoad[i],countByLoad[i]);
        rates.Sort();
        label+=String.Format(inv,"Median {0:F1} FPS | 10th percentile {1:F1} FPS (5-second averages)\r\n",(rates[(samples-1)/2]+rates[samples/2])/2,rates[(samples-1)/10]);
        if(over>0 && over<samples)label+=String.Format(inv,"Average rendered FPS within budget {0:F1} ({1} samples), above budget {2:F1} ({3} samples)\r\n",underRate/(samples-over),samples-over,overRate/over,over);
        if(shaderWait>0 || bufferWait>0)label+=String.Format(inv,"Largest recorded times in long frames | graphics program wait {0:F1} ms | buffers {1:F1} ms\r\n",shaderWait,bufferWait);
        if(detailed>0)label+=String.Format(inv,"Process CPU use reached 95% in {0}/{1} detailed stalls of 100 ms or more. Longest detailed stall {2}\r\n",pressure,detailed,stall);
        double sum=0; foreach(var fps in tail)sum+=fps;
        label+=String.Format(inv,"20+ rendered FPS in {0}/{1} samples | last {2} samples averaged {3:F1} rendered FPS\r\n",met,samples,tail.Count,sum/tail.Count);
        return label+String.Format(inv,"{0} samples | {1:F1} rendered FPS | {2:F1} displayed FPS\r\nOver budget in {3}/{0} samples | peak excess {4} MiB\r\nWorst frame {5:F1} ms | {6}/{0} intervals with a frame >= 100 ms\r\nTexture fallback enabled in log: {7}", samples,real/samples,shown/samples,over,peak,longest,hitches,rrb);
    }
    static void Report(string dir) {
        string logs=Path.Combine(Extras.Home,"logs");
        if(!Directory.Exists(logs))return;
        var files=Directory.GetFiles(logs,"suspect-native-play-*-native.log");
        Array.Sort(files,StringComparer.Ordinal);
        var text=new System.Text.StringBuilder("AIZENVI 1.0.2   /   PERFORMANCE\r\n\r\nEstimated gameplay from the first full interval after 4000 MiB GPU use. Partial intervals at mode switches excluded.\r\nMenu time may be included. Compare similar routes.\r\n");
        for(int i=files.Length-1;i>=Math.Max(0,files.Length-3);--i){
            string off=MeasureMode(files[i],false),on=MeasureMode(files[i],true);
            text.AppendLine().AppendLine(Path.GetFileName(files[i]));
            if(off.Length>0)text.AppendLine(off);
            if(on.Length>0)text.AppendLine(on);
            if(on.Length+off.Length==0)text.AppendLine("No complete intervals available.");
        }
        File.WriteAllText(Path.Combine(dir,"Aizen performance.txt"),text.ToString());
    }
    static void Update(string dir) {
        for(int retry=0;retry<4;retry++){
            try { Report(dir);return; }
            catch(IOException){if(retry<3)System.Threading.Thread.Sleep(400);}
            catch(Exception){return;}
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr kind,IntPtr icon,uint flags,uint time,out IntPtr result);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    static IntPtr IconMessage(IntPtr h,uint m,int k,IntPtr v){
        IntPtr result;
        if(SendMessageTimeout(h,m,new IntPtr(k),v,2,1500,out result)==IntPtr.Zero)return IntPtr.Zero;
        return result;
    }
    static void MatchIcon(string dir,DateTime earliest){
        string target=Path.Combine(dir,@"native\suspect-native.exe");
        string ico=Path.Combine(dir,"GTA VI.ico");
        if(!File.Exists(ico))ico=Path.Combine(dir,"AizenVI.ico");
        DateTime until=DateTime.UtcNow.AddMinutes(45);
        while(DateTime.UtcNow<until){
            foreach(var p in Process.GetProcessesByName("suspect-native"))using(p){
                try {
                    if(p.MainWindowHandle==IntPtr.Zero || p.StartTime.ToUniversalTime()<earliest ||
                        !String.Equals(p.MainModule.FileName,target,StringComparison.OrdinalIgnoreCase))continue;
                    if(!ready){ready=true;Mark("Game window visible");} if(
                        !(p.MainWindowTitle.StartsWith("SUSPECT NATIVE",StringComparison.OrdinalIgnoreCase)||p.MainWindowTitle=="Aizen"))continue;
                    IntPtr h=p.MainWindowHandle;
                    using(var large=new System.Drawing.Icon(ico,48,48))
                    using(var small=new System.Drawing.Icon(ico,16,16)){
                        for(int i=0;i<15;i++){
                            uint pid;
                            GetWindowThreadProcessId(h,out pid);
                            if(pid!=p.Id || p.HasExited)return;
                            bool ok=true;
                            for(int k=0;k<2;k++){
                                IntPtr icon=k==1?large.Handle:small.Handle;
                                if(IconMessage(h,127,k,IntPtr.Zero)!=icon)IconMessage(h,128,k,icon);
                                ok &= IconMessage(h,127,k,IntPtr.Zero)==icon;
                            }
                            if(i==1 || i==14)File.WriteAllText(Path.Combine(dir,"Aizen-icon.log"), DateTime.Now.ToString("s")+" PID "+pid+" Both window icons verified = "+ok);
                            if(p.WaitForExit(1000))return;
                        }
                        p.WaitForExit();return;
                    }
                }catch(Exception){continue;}
            }
            System.Threading.Thread.Sleep(startingGame && !ready ? 100 : 750);
        }
    }

    [STAThread] static void Main(string[] args) {
        try {
            System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
            var dir=AppDomain.CurrentDomain.BaseDirectory;
            if(args.Length==1 && args[0]=="--preview"){
                using(var splash=new Startup(null))using(var img=new Bitmap(376,132)){
                    splash.DrawToBitmap(img,splash.ClientRectangle);
                    img.Save(Path.Combine(dir,"Startup.png"),System.Drawing.Imaging.ImageFormat.Png);
                    Application.Run(splash);
                }
                return;
            }
            if(args.Length==1 && args[0]=="--live-icon"){MatchIcon(dir,DateTime.MinValue);return;}
            bool previewSetup=Array.IndexOf(args,"--preview-setup")>=0;
            bool probe=args.Length==1&&args[0]=="--update-probe";
            bool portable=args.Length==1&&args[0]=="--portable-check";
            if(probe||portable){Distribution.Prepare(args);return;}
            RuntimeHome.Desktop=Array.IndexOf(args,"--local-profile")>=0;
            bool install=Array.IndexOf(args,"--install-update")>=0;
            if(!previewSetup){
                RuntimeHome.RequireIdle();
                if(!install&&Array.IndexOf(args,"--check")<0&&Updates.Route(args))return;
                dir=Distribution.Prepare(args);
                if(install)return;
            }
            string exe=Path.Combine(dir,"suspect-native.exe");
            string config=Path.Combine(RuntimeHome.Desktop?dir:Extras.Home,"AizenVI.local");
            var p=Profile.Load(config);
            bool check=Array.IndexOf(args,"--check")>=0;
            if(Array.IndexOf(args,"--preview-setup")>=0){
                p.Folder=@"D:\Games\Grand Theft Auto VI\game";
                using(var window=new Setup(p,null,null,dir)){
                    window.Snapshot(dir+"Setup.png",0);
                    window.Snapshot(dir+"Folder.png",1);
                    window.Snapshot(dir+"Console.png",2);
                    window.Snapshot(dir+"Preset.png",3);
                }
                var demo=new ProgressInfo();demo.Read("step 1 1 preload.step.build 620 1000 3224 5200");
                using(var window=new Setup(p,demo,null,dir))window.Snapshot(dir+"Preparation.png",2);
                return;
            }
            if(!File.Exists(exe)) throw new FileNotFoundException(exe);
            foreach(var running in Process.GetProcessesByName("suspect-native"))using(running){
                if(!running.HasExited)throw new Exception("A session is already running. Wait for it to finish.");
            }
            bool setup=p.Folder.Length==0 || Array.IndexOf(args,"--setup")>=0 || (Control.ModifierKeys&Keys.Shift)!=0;
            if(!check){
                Directory.CreateDirectory(Extras.Home);
                if(Array.IndexOf(args,"--resume-update")<0 && Extras.CheckUpdate())return;
            }
            if(p.Folder.Length==0){
                string local=Path.Combine(dir,"AizenVI.controller");
                if(File.Exists(local))p.Folder=Profile.Find(File.ReadAllText(local).Trim());
                if(p.Folder.Length==0)p.Folder=Profile.Find(Environment.GetEnvironmentVariable("SUSPECT_NATIVE_GAME_DIR"));
            }
            if(setup&&!check){
                using(var form=new Setup(p,null,null,dir)){
                    if(form.ShowDialog()!=DialogResult.OK)return;
                    Dashboard.EnabledOnLaunch=form.ShowDashboard;
                }
                p.ApplyMode(dir);
                p.Save(config);
            }
            if(p.Folder.Length==0)throw new Exception("Select the game folder in setup.");
            if(!setup&&!check&&Dashboard.Requested(args)){
                using(var dashboard=new Dashboard(p,dir,config,false)){
                    if(dashboard.ShowDialog()!=DialogResult.OK)return;
                    setup=dashboard.Changed;
                }
            }
            string game=p.Folder;
            string file=Path.Combine(game,Profile.Game);
            var info=new ProcessStartInfo(exe,"run \""+file+"\" --console "+p.ConsoleModel);
            info.WorkingDirectory=dir;
            info.UseShellExecute=false; info.CreateNoWindow=true;
            info.RedirectStandardOutput=true;
            info.RedirectStandardError=true;
            var env=info.EnvironmentVariables;
            env["SUSPECT_NATIVE_PRELOAD_WINDOW"]="0";
            env["AIZEN_PREPARE_FIRST"]="1";
            env["SUSPECT_NATIVE_GAME_DIR"]=game;
            env["SUSPECT_NATIVE_HOME"]=Extras.Home;
            env["SUSPECT_NATIVE_DATA_DIR"]=Path.Combine(Extras.Home,"data");
            env["SUSPECT_NATIVE_CACHE_DIR"]=RuntimeHome.Cache(dir);
            env["SUSPECT_NATIVE_MODS_DIR"]=Path.Combine(Extras.Home,"mods");
            env["SUSPECT_NATIVE_UPDATE_CHECK"]="0"; env["SUSPECT_NATIVE_LOG"]="info";
            if(File.Exists(dir+"AizenVI.controller"))env["SUSPECT_NATIVE_MNK"]="0";
            env["SUSPECT_NATIVE_NO_PADS"]="0";
            if(RuntimeHome.Desktop){
                env["SUSPECT_NATIVE_DLSS_PATH"]=Path.Combine(dir,"dlss");
                env["SUSPECT_NATIVE_STREAMLINE_DIR"]=Path.Combine(dir,"streamline");
            }
            string xess=Path.Combine(RuntimeHome.Desktop?dir:Extras.Home,"xess");
            if(Directory.Exists(xess))env["SUSPECT_NATIVE_XESS_PATH"]=xess;
            if(File.Exists(dir+"AizenVI.controller") && !GameSettings.Configured(Path.Combine(Extras.Home,@"data\7952987A\settings.ini"),"frame_generator") && String.IsNullOrEmpty(env["SUSPECT_NATIVE_FRAME_GENERATOR"]) && File.Exists(dir+@"xess\libxess_fg.dll") && File.Exists(dir+@"xess\libxell.dll"))env["SUSPECT_NATIVE_FRAME_GENERATOR"]="xess";
            if(File.Exists(dir+"AizenVI.controller") && !GameSettings.Configured(Path.Combine(Extras.Home,@"data\7952987A\menu_style.ini"),"rrb") && String.IsNullOrEmpty(env["SUSPECT_NATIVE_RRB"]))env["SUSPECT_NATIVE_RRB"]="0";
            const string workers="SUSPECT_NATIVE_SUBRENDER_WORKERS";
            if(File.Exists(dir+"AizenVI.controller") && Environment.ProcessorCount==6 && String.IsNullOrEmpty(env[workers]) && Array.IndexOf(args,"--auto-workers")<0)env[workers]="5";
            if(check){
                if(!File.Exists(file) || !info.CreateNoWindow || env["AIZEN_PREPARE_FIRST"]!="1") {Environment.ExitCode=2;return;}
                if(Profile.Find(game)==""||!File.Exists(exe)){Environment.ExitCode=2;return;}
                return;
            }
            DateTime launch=DateTime.UtcNow.AddSeconds(-2);
            var status=new ProgressInfo();
            using(var process=new Process{StartInfo=info}){
                process.OutputDataReceived+=delegate(object sender,DataReceivedEventArgs e){
                    status.Read(e.Data);
                    if(e.Data=="aizen starting"){startingGame=true;Mark("Engine starting");}

                };
                process.ErrorDataReceived+=delegate(object sender,DataReceivedEventArgs e){
                    if(!String.IsNullOrWhiteSpace(e.Data))lock(status)status.Error=e.Data;
                };
                startupClock.Restart();
                process.Start();process.BeginOutputReadLine();process.BeginErrorReadLine();
                Mark("Launch requested");
                var warmer=new System.Threading.Thread(()=>WarmStartup(dir,status)){
                    IsBackground=true,Name="Aizen startup reads",Priority=System.Threading.ThreadPriority.BelowNormal
                };
                warmer.Start();
                var iconThread=new System.Threading.Thread(()=>{try{MatchIcon(dir,launch);}catch(Exception){}});
                iconThread.IsBackground=true;iconThread.Start();

                bool cancelled=false;
                if(setup&&!ready&&!process.HasExited){
                    using(var prep=new Setup(p,status,process,dir)){prep.ShowDialog();cancelled=prep.Cancelled;}
                }
                if(!cancelled&&!ready&&!process.HasExited&&(!setup||status.Started))
                    using(var splash=new Startup(process,status))splash.ShowDialog();
                process.WaitForExit();
                Mark("Host pid="+process.Id+" exit="+process.ExitCode+" (0x"+process.ExitCode.ToString("X8")+") cancelled="+cancelled);
                iconThread.Join(1500);Update(dir);
                if(!cancelled&&process.ExitCode!=0)throw new Exception("Aizen exited with code "+process.ExitCode+".\n"+status.Error+"\nLogs are in "+Path.Combine(Extras.Home,"logs"));
            }
        } catch(Exception e){
            Environment.ExitCode=3;
            if(Array.IndexOf(args,"--install-update")<0 && Array.IndexOf(args,"--check")<0 && Array.IndexOf(args,"--update-probe")<0 && Array.IndexOf(args,"--preview-setup")<0)
                MessageBox.Show(e.Message,"AizenVI",MessageBoxButtons.OK,MessageBoxIcon.Error);
        }
    }
}