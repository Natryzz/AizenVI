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
static class DriveProfile {
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct Memory {
        public uint size,load;
        public ulong total,free,totalPage,freePage,totalVirtual,freeVirtual,extra;
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern bool GlobalMemoryStatusEx(ref Memory status);
    public static ulong PhysicalMiB(){
        Memory s=new Memory();s.size=(uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(Memory));
        return GlobalMemoryStatusEx(ref s)?s.total>>20:0;
    }
    public static readonly string[] Labels={"Ultimate Edition","Vice City Pack","Weather cycle"};
    static readonly string[] Flags={"ultimate.enabled","vice-city.enabled","cycle.disabled"};
    public static string Flag(string home,int i){return Path.Combine(home,Flags[i]);}
    public static bool Enabled(string home,int i){return File.Exists(Flag(home,i))!=(i==2);}
    public static void Set(string home,int i,bool value){
        Directory.CreateDirectory(home);
        string path=Flag(home,i);
        if(value!=(i==2)){
            if(!File.Exists(path))using(File.Open(path,FileMode.CreateNew,FileAccess.Write)){}
        }else if(File.Exists(path))File.Delete(path);
    }
    public static string PromptStyle(string menu){
        string result=null;
        if(File.Exists(menu))foreach(var line in File.ReadLines(menu)){
            var kv=line.Split(new[]{'='},2);
            if(kv.Length!=2||!kv[0].Trim().Equals("prompts",StringComparison.OrdinalIgnoreCase))continue;
            var v=kv[1].Split(';','#')[0].Trim().ToLowerInvariant();
            result=v=="xbox"||v=="playstation"||v=="auto"||v=="keys"?v:null;
        }
        return result;
    }
    public static void Apply(System.Collections.Specialized.StringDictionary env,string home,ulong mib,int threads){
        Action<string,string> opt=(key,v)=>{
            key="SUSPECT_NATIVE_"+key;
            if(String.IsNullOrEmpty(env[key]))env[key]=v;
        };
        string settings=Path.Combine(home,@"data\7952987A\settings.ini");
        string menu=Path.Combine(home,@"data\7952987A\menu_style.ini");
        // Explicit prompts take precedence over the DualSense input preset.
        string prompts=PromptStyle(menu);
        if(prompts!=null)opt("PROMPTS",prompts);
        // Match Darner on memory-constrained GPUs. Honor the explicit RRB choice.
        if(mib>=14336 && !GameSettings.Configured(menu,"rrb"))opt("RRB","1");
        if(mib>0 && mib<=16384){
            opt("PIPELINE_BLOBS_MEMORY_MB","256");
            opt("HOST_RAM_FLOOR_MB","1280");
            opt("RAM_TRIM_SLICE_MB","2");
            if(String.IsNullOrEmpty(env["SUSPECT_NATIVE_PRELOAD_CPU"]) &&
               String.IsNullOrEmpty(env["SUSPECT_NATIVE_PRELOAD_JOBS"]) && !GameSettings.Configured(menu,"preload_workers") && !GameSettings.Configured(settings,"preload_workers"))
                opt("PRELOAD_THREADS",threads>=4?"2":"1");
        }
        // Limit concurrent busy waiting on six-thread machines while keeping short wakeups cheap.
        if(threads==6)opt("PC_JOB_LOOK","24x4");
        string weather=env["SUSPECT_NATIVE_WEATHER"];
        if(String.IsNullOrEmpty(weather)&&File.Exists(settings)){
            foreach(string row in File.ReadLines(settings)){
                string[] p=row.Split(';','#')[0].Split('=');
                if(p.Length==2&&p[0].Trim().Equals("weather",StringComparison.OrdinalIgnoreCase))weather=p[1].Trim();
            }
        }
        // The game wets the world in its rainy weathers, but lets no rain fall in free roam without this.
        bool own=String.IsNullOrEmpty(weather)||weather.Equals("game",StringComparison.OrdinalIgnoreCase)||weather.Equals("default",StringComparison.OrdinalIgnoreCase);
        if(own)opt("RAIN_FIX","1");
        if(Enabled(home,2)&&(own||weather.Equals("rain",StringComparison.OrdinalIgnoreCase)))
            opt("WEATHER_FIX","1");
        var ids=new System.Collections.Generic.List<string>();
        if(Enabled(home,0))ids.Add("9PN4LLBR8RCH");
        if(Enabled(home,1))ids.Add("9PLVSSH8849X");
        if(ids.Count>0 && String.IsNullOrEmpty(env["SUSPECT_NATIVE_XSTORE_LOCAL_DURABLE_IDS"]))
            opt("OWNED",String.Join(",",ids));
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


    // Pair a frame summary with its actual draw count. Keep the original report
    // for legacy logs and exclude incomplete, startup and transition intervals.
    internal static string SessionSummary(string file){return FrameReport(file,true);}
    internal static string FrameReport(string file,bool summary=false) {
        var inv=System.Globalization.CultureInfo.InvariantCulture;
        var frame=new System.Text.RegularExpressions.Regex(@"::frames: ([\d.]+) fps, ([\d.]+) ms a frame, the longest ([\d.]+) ms.*?; (?:(\d+) fps with generated ones; )?(\d+) of (\d+) MiB");
        var draw=new System.Text.RegularExpressions.Regex(@"::host: [\d.]+ fps, [\d.]+ ms/frame, (\d+) draws/frame");
        var stats=new System.Text.RegularExpressions.Regex(@"Aizen interval: frames=(\d+) low1=([\d.]+) over50=(\d+) over100=(\d+) cpu=([\d.]+) ram_mib=(\d+) texture_wait_ms=([\d.]+) texture_make_ms=([\d.]+) buffer_ms=([\d.]+) gpu_wait_ms=([\d.]+) present_ms=([\d.]+) compile_ms=([\d.]+) program_wait_ms=([\d.]+)");
        var output=new System.Text.StringBuilder();
        System.Text.RegularExpressions.Match sample=null;
        int draws=0;bool prev=false,generated=false;
        int[] count=new int[2],met=new int[2],slow=new int[2],hitch=new int[2];double[] real=new double[2],seconds=new double[2],worst=new double[2];
        string pipelines="";
        foreach(string line in File.ReadLines(file)){
            if(line.Contains(" of them from disk in "))pipelines=line;
            if(line.Contains("::screen::generated: frame generation:")||line.Contains("the first pictures by XeSS:")){prev=false;sample=null;}
            if(line.Contains("::frames: ") && line.Contains(" ms a frame,")){
                sample=frame.Match(line);draws=0;continue;
            }
            if(sample==null||!sample.Success)continue;
            if(line.Contains(" draws/frame")){
                var d=draw.Match(line);if(d.Success)int.TryParse(d.Groups[1].Value,out draws);
            }
            if(!line.Contains("Aizen interval:"))continue;
            var m=stats.Match(line);var f=sample.Groups;sample=null;
            if(!m.Success||draws<1000){prev=false;continue;}
            bool fg=f[4].Success;
            bool include=prev&&fg==generated;prev=true;generated=fg;
            if(!include)continue;
            int mode=fg?1:0;
            double fps=double.Parse(f[1].Value,inv);
            count[mode]++;real[mode]+=fps;if(fps>=20)met[mode]++;
            var g=m.Groups;
            if(fps>0)seconds[mode]+=int.Parse(g[1].Value,inv)/fps;
            slow[mode]+=int.Parse(g[3].Value,inv);hitch[mode]+=int.Parse(g[4].Value,inv);
            worst[mode]=Math.Max(worst[mode],double.Parse(f[3].Value,inv));
            output.AppendFormat(inv,"{0}  Real {1} FPS | Display {2} | {3} ms | 1% low {4} | {5} draws/frame | VRAM {6}/{7} MiB | CPU {8}% | RAM {9} MiB\r\n",
                line.Length>=19?line.Substring(11,8):"UTC",f[1],fg?f[4].Value:"FG off",f[2],g[2],draws,f[5],f[6],g[5],g[6]);
            output.AppendFormat(inv,"  Frames {0} | >50 ms {1} | >100 ms {2} | Longest {3} ms | Texture wait/create {4}/{5} | Buffer {6} | GPU wait {7} | Present {8} | Compile/wait {9}/{10}\r\n",
                g[1],g[3],g[4],f[3],g[7],g[8],g[9],g[10],g[11],g[12],g[13]);
        }
        if(output.Length==0)return "";
        var head=new System.Text.StringBuilder("World estimate, 5s intervals (UTC). Times in ms across overlapping threads. GPU wait is CPU time waiting for GPU progress.\r\n");
        for(int i=0;i<2;i++)if(count[i]>0)head.AppendFormat(inv,"FG {0} | mean {1:F1} real FPS | at or above 20 in {2}/{3} intervals\r\n",i==1?"on":"off",real[i]/count[i],met[i],count[i]);
        // Slow frames are kept apart from mean FPS, because a good mean can hide them.
        for(int i=0;i<2;i++)if(seconds[i]>0)head.AppendFormat(inv,"FG {0} | per minute {1:F1} frames over 50 ms, {2:F1} over 100 ms | longest {3:F1} ms | {4:F1} min of play\r\n",
            i==1?"on":"off",slow[i]*60/seconds[i],hitch[i]*60/seconds[i],worst[i],seconds[i]/60);
        head.Append(PipelineReuse(pipelines));
        if(summary)return head.ToString();
        return head.Append(output).ToString();
    }

    // The engine's counters run for the whole session. Its last line has the totals.
    internal static string PipelineReuse(string line){
        var m=System.Text.RegularExpressions.Regex.Match(line??"",@" (\d+) made in \d+ ms of threads.*?, (\d+) of them from disk in ");
        long made,disk;
        if(!m.Success||!long.TryParse(m.Groups[1].Value,out made)||!long.TryParse(m.Groups[2].Value,out disk)||made<1||disk>made)return "";
        var wait=System.Text.RegularExpressions.Regex.Match(line,@"; waited (\d+) ms");
        return String.Format(System.Globalization.CultureInfo.InvariantCulture,"Pipelines, whole session | {0} of {1} reused from disk ({2:F1}%) | {3} compiled new{4}\r\n",
            disk,made,Math.Floor(1000.0*disk/made)/10,made-disk,wait.Success?" | draws waited "+wait.Groups[1].Value+" ms":"");
    }

    static string MeasureMode(string file, bool fg) {
        var inv=System.Globalization.CultureInfo.InvariantCulture;
        var regex=new System.Text.RegularExpressions.Regex(@"::frames: ([\d.]+) fps, [\d.]+ ms a frame, the longest ([\d.]+) ms.*?; (?:(\d+) fps with generated ones; )?(\d+) of (\d+) MiB");
        int samples=0,over=0,peak=0,hitches=0,stepRisk=0,slowIntervals=0;
        var rates=new System.Collections.Generic.List<double>(); int met=0; var tail=new System.Collections.Generic.Queue<double>();
        double real=0,shown=0,longest=0,overRate=0,underRate=0,shaderWait=0,bufferWait=0;
        string build="unknown";
        bool paired=false,separate=false;
        double pending=-1;
        double excessTotal=0;
        int pendingExcess=0;
        bool pendingHitch=false;
        var bandHitches=new int[3];
        var bandExcess=new double[3];
        var drawPattern=new System.Text.RegularExpressions.Regex(@"(\d+) draws/frame");
        var realByLoad=new double[3]; var countByLoad=new int[3];
        string stall=""; double worstLogged=0; int pressure=0, detailed=0; bool scene=false,active=false,skip=true,rrb=false,enabled=false;
        foreach(var line in File.ReadLines(file)) {
            if(line.Contains("Aizen: XeSS dual-output pipeline ready"))paired=true;
            if(line.Contains("Aizen: using separate XeSS passes"))separate=true;
            if(pending>=0 && line.Contains(" draws/frame")){
                var draws=drawPattern.Match(line);
                if(draws.Success){
                    int count=int.Parse(draws.Groups[1].Value,inv);
                    int band=count<4500?0:count<6000?1:2;
                    realByLoad[band]+=pending;countByLoad[band]++;
                    bandExcess[band]+=pendingExcess;
                    if(pendingHitch)bandHitches[band]++;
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
            if(worst>1000.0/15)stepRisk++;
            if(baseFps<15)slowIntervals++;
            shown+=fg?int.Parse(m.Groups[3].Value,inv):baseFps;
            int excess=int.Parse(m.Groups[4].Value,inv)-int.Parse(m.Groups[5].Value,inv);
            if(excess>0){over++;overRate+=baseFps;}else underRate+=baseFps;
            peak=Math.Max(peak,excess);
            pendingExcess=Math.Max(0,excess);
            excessTotal+=pendingExcess;
            pendingHitch=worst>=100;
        }
        string label=build+" | "+(fg?"Generated frames on":"Generated frames off")+Environment.NewLine;
        if(samples==0)return "";
        if(fg && (paired||separate))label+=separate?"Separate XeSS passes used\r\n":"XeSS dual-output pipeline ready\r\n";
        var bands=new[]{"Under 4500","4500 to 5999","6000 or more"};
        for(int i=0;i<3;i++)if(countByLoad[i]>0)
            label+=String.Format(inv,"{0} draws/frame | {1:F1} rendered FPS in {2} samples | {3} with a 100+ ms frame | mean excess {4:F0} MiB\r\n",bands[i],realByLoad[i]/countByLoad[i],countByLoad[i],bandHitches[i],bandExcess[i]/countByLoad[i]);
        label+=String.Format(inv,"Simulation timing | {0}/{1} intervals with a frame over 66.7 ms | {2} averaged below 15 rendered FPS\r\n",stepRisk,samples,slowIntervals);
        rates.Sort();
        label+=String.Format(inv,"Median {0:F1} FPS | 10th percentile {1:F1} FPS (5-second averages)\r\n",(rates[(samples-1)/2]+rates[samples/2])/2,rates[(samples-1)/10]);
        label+=String.Format(inv,"Mean VRAM over budget {0:F0} MiB (within budget counts as zero) | {1:P1} of intervals with a 100+ ms frame\r\n",excessTotal/samples,(double)hitches/samples);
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
        var text=new System.Text.StringBuilder("AIZENVI 1.0.4   /   PERFORMANCE\r\n\r\nWorld estimate starts after two consecutive intervals with at least 1000 draws/frame. Legacy logs use a 4000 MiB threshold.\r\nMenu time may be included. Compare similar routes.\r\n");
        for(int i=files.Length-1;i>=Math.Max(0,files.Length-3);--i){
            string detail=FrameReport(files[i]);
            if(detail.Length>0){text.AppendLine().AppendLine(Path.GetFileName(files[i])).AppendLine(detail);continue;}
            if(System.Linq.Enumerable.Any(File.ReadLines(files[i]),line=>line.Contains("Aizen interval:"))){text.AppendLine(Path.GetFileName(files[i])+" | No complete world intervals.");continue;}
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
            System.Threading.Tasks.Task<string> releaseCheck=null;
            if(!previewSetup){
                RuntimeHome.RequireIdle();
                if(!install&&Array.IndexOf(args,"--check")<0&&Updates.Route(args))return;
                if(!install && Array.IndexOf(args,"--check")<0 && Array.IndexOf(args,"--resume-update")<0)
                    releaseCheck=Extras.BeginUpdateCheck();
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
                if(Array.IndexOf(args,"--resume-update")<0 && Extras.CheckUpdate(releaseCheck))return;
            }
            if(p.Folder.Length==0){
                string local=Path.Combine(dir,"AizenVI.controller");
                if(File.Exists(local))p.Folder=Profile.Find(File.ReadAllText(local).Trim());
                if(p.Folder.Length==0)p.Folder=Profile.Find(Environment.GetEnvironmentVariable("SUSPECT_NATIVE_GAME_DIR"));
            }
            if(setup&&!check){
                using(var dashboard=new Dashboard(p,dir,config,false,true)){
                    if(dashboard.ShowDialog()!=DialogResult.OK)return;
                }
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
            // Local test controls only. Never alter a saved preset or the global environment.
            if(RuntimeHome.Desktop){
                if(Array.IndexOf(args,"--profile-native")>=0)env["AIZEN_PROFILE"]="1";
                if(File.Exists(Path.Combine(dir,"AizenVI.shared-frame")) || Array.IndexOf(args,"--shared-frame")>=0)env["AIZEN_FRAME_PATH"]="shared";
                if(Array.IndexOf(args,"--mirror-frame")>=0)env["AIZEN_FRAME_PATH"]="mirror";
            }
            env["SUSPECT_NATIVE_PRELOAD_WINDOW"]="0";
            env["AIZEN_PREPARE_FIRST"]="1";
            env["SUSPECT_NATIVE_GAME_DIR"]=game;
            env["SUSPECT_NATIVE_HOME"]=Extras.Home;
            env["SUSPECT_NATIVE_DATA_DIR"]=Path.Combine(Extras.Home,"data");
            env["SUSPECT_NATIVE_CACHE_DIR"]=RuntimeHome.Cache(dir);
            env["SUSPECT_NATIVE_MODS_DIR"]=Path.Combine(Extras.Home,"mods");
            env["SUSPECT_NATIVE_UPDATE_CHECK"]="0"; env["SUSPECT_NATIVE_LOG"]="info";
            env["SUSPECT_NATIVE_NO_PADS"]="0";
            if(RuntimeHome.Desktop){
                env["SUSPECT_NATIVE_DLSS_PATH"]=Path.Combine(dir,"dlss");
                env["SUSPECT_NATIVE_STREAMLINE_DIR"]=Path.Combine(dir,"streamline");
            }
            string xess=Path.Combine(RuntimeHome.Desktop?dir:Extras.Home,"xess");
            if(Directory.Exists(xess))env["SUSPECT_NATIVE_XESS_PATH"]=xess;
            if(File.Exists(dir+"AizenVI.controller") && !GameSettings.Configured(Path.Combine(Extras.Home,@"data\7952987A\settings.ini"),"frame_generator") && String.IsNullOrEmpty(env["SUSPECT_NATIVE_FRAME_GENERATOR"]) && File.Exists(dir+@"xess\libxess_fg.dll") && File.Exists(dir+@"xess\libxell.dll"))env["SUSPECT_NATIVE_FRAME_GENERATOR"]="xess";

            ulong memoryMiB=DriveProfile.PhysicalMiB();
            DriveProfile.Apply(env,Extras.Home,memoryMiB,Environment.ProcessorCount);
            Mark("RAM MiB "+memoryMiB+" / RRB "+env["SUSPECT_NATIVE_RRB"]+" / job look "+env["SUSPECT_NATIVE_PC_JOB_LOOK"]+" / weather cycle "+env["SUSPECT_NATIVE_WEATHER_FIX"]);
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
                ActivityBridge.Link presence=null;
                process.OutputDataReceived+=delegate(object sender,DataReceivedEventArgs e){
                    status.Read(e.Data);
                    if(e.Data=="aizen starting"){if(!startingGame){startingGame=true;Mark("Engine starting");try{/* Our own id: the host ends once the game is up, and Discord drops the status of a process that is gone. */presence=new ActivityBridge.Link(Process.GetCurrentProcess().Id,x=>Mark("Discord "+x));}catch(Exception){Mark("Discord presence unavailable");}}}

                };
                process.ErrorDataReceived+=delegate(object sender,DataReceivedEventArgs e){
                    if(!String.IsNullOrWhiteSpace(e.Data))lock(status)status.Error=e.Data;
                };
                startupClock.Restart();
                process.Start();process.BeginOutputReadLine();process.BeginErrorReadLine();
                Mark("Launch requested (Darner streaming 30)");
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
                if(presence!=null)presence.Dispose();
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