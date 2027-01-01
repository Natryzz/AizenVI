using System;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

sealed partial class Dashboard {
    static byte[] Asset(string name){
        using(var f=Assembly.GetExecutingAssembly().GetManifestResourceStream("white."+name))
        using(var b=new MemoryStream()){f.CopyTo(b);return b.ToArray();}
    }
    static Assembly ResolveWeb(object sender,ResolveEventArgs e){
        var n=new AssemblyName(e.Name).Name;
        if(n!="Microsoft.Web.WebView2.Core"&&n!="Microsoft.Web.WebView2.WinForms")return null;
        return Assembly.Load(Asset(n+".dll"));
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr window);
    // Raise once on startup. Never restore a window the user minimizes while WebView loads.
    void RaiseDashboard(){
        if(IsDisposed||Disposing||!Visible)return;
        if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        if(!Screen.AllScreens.Any(s=>s.WorkingArea.IntersectsWith(new System.Drawing.Rectangle(Left,Top,Width,35))))
            Location=new System.Drawing.Point(area.Left+Math.Max(0,(area.Width-Width)/2),area.Top+Math.Max(0,(area.Height-Height)/2));
        BringToFront();Activate();
        if(Form.ActiveForm!=this&&!SetForegroundWindow(Handle)){
            try{TopMost=true;Activate();}finally{TopMost=false;}
        }
    }
    protected override void OnShown(EventArgs e){
        base.OnShown(e);if(!preview)RaiseDashboard();
        try{AppDomain.CurrentDomain.AssemblyResolve-=ResolveWeb;AppDomain.CurrentDomain.AssemblyResolve+=ResolveWeb;
            BeginWeb();
        }catch(Exception ex){UseFallback("Native dashboard   /   "+ex.Message);}
    }
    // A folder keeps its own date when a save inside it is written again.
    static DateTime Newest(FileSystemInfo f){var d=f as DirectoryInfo;return d==null?f.LastWriteTime:d.EnumerateFiles("*",SearchOption.AllDirectories).Select(x=>x.LastWriteTime).DefaultIfEmpty(d.LastWriteTime).Max();}
    string WebData(){
        var json=new JavaScriptSerializer();
        var rows=editor.Options.Select(o=>new{k=o.Key,impact=Impact(o),g=o.Group,t=o.Title,f=o.FileName,d=hints.ContainsKey(o.Key)?hints[o.Key]:"",
            v=editor.Current(o),c=editor.Changes.ContainsKey(o.Key),slider=CanSlide(o),a=new[]{"default"}.Concat(o.Values).Select(v=>new[]{v,o.Format(v)})});
        var saves=Path.Combine(Extras.Home,@"data\7952987A\saves");
        var mods=Path.Combine(Extras.Home,"mods");
        Func<string,string[]> entries=p=>Directory.Exists(p)?new DirectoryInfo(p).EnumerateFileSystemInfos().Select(f=>new{f.Name,At=Newest(f)}).OrderByDescending(f=>f.At).Take(100).Select(f=>f.Name+"    ·    "+f.At.ToString("g")).ToArray():new string[0];
        int scale; if(!int.TryParse(File.Exists(themeFile+".scale")?File.ReadAllText(themeFile+".scale"):"100",out scale)||scale<85||scale>115)scale=100;
        return json.Serialize(new{scale,capture=preview&&Environment.GetCommandLineArgs().Contains("--capture"),rows,dark,vice,always,ready,preview,first=firstSetup,model=profile.ConsoleModel,tier=profile.Tier,names=Profile.Names,about=new[]{0,1,2}.Select(i=>profile.About(i)),
            folder=profile.Folder,dir,home=Extras.Home,version=Application.ProductVersion,driveChoices,labels=DriveProfile.Labels,
            runs,discord=ActivityBridge.ReadId()!="",sampled,budget,when,message,saves=entries(saves),mods=entries(mods),screens=Screen.AllScreens.Select(s=>s.DeviceName+"   "+s.Bounds.Width+" × "+s.Bounds.Height)});
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ReleaseCapture();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
    int ExportProfile(string file){
        var values=editor.Options.Where(o=>editor.Current(o)=="default"||o.Values.Contains(editor.Current(o))).ToDictionary(o=>o.Key,o=>editor.Current(o));
        File.WriteAllText(file,new JavaScriptSerializer().Serialize(values));return values.Count;
    }
    // What a preset replaces stays loadable from Load profile.
    string KeepBeforePreset(){
        string folder=Path.Combine(Extras.Home,"profiles");Directory.CreateDirectory(folder);
        string file=Path.Combine(folder,"Before preset "+DateTime.Now.ToString("yyyy-MM-dd HHmmss")+".json");
        editor.Read();ExportProfile(file);return Path.GetFileName(file);
    }
    void ProfileFile(bool save){
        if(preview){Tell("Preview only");return;}
        string folder=Path.Combine(Extras.Home,"profiles");Directory.CreateDirectory(folder);
        var json=new JavaScriptSerializer();
        if(save){
            using(var d=new SaveFileDialog{InitialDirectory=folder,FileName="AizenVI profile.json",Filter="AizenVI settings|*.json",OverwritePrompt=true}){
                if(d.ShowDialog(this)!=DialogResult.OK)return;
                Tell("Exported "+ExportProfile(d.FileName)+" settings.");
            }
        }else using(var d=new OpenFileDialog{InitialDirectory=folder,Filter="AizenVI settings|*.json"}){
            if(d.ShowDialog(this)!=DialogResult.OK)return;
            if(new FileInfo(d.FileName).Length>262144)throw new InvalidDataException("Profile too large.");
            var values=json.Deserialize<System.Collections.Generic.Dictionary<string,string>>(File.ReadAllText(d.FileName));
            if(values==null||values.Count==0||values.Any(pair=>!editor.Options.Any(o=>o.Key==pair.Key&&(pair.Value=="default"||o.Values.Contains(pair.Value)))))throw new InvalidDataException("Incompatible profile.");
            foreach(var o in editor.Options.Where(o=>values.ContainsKey(o.Key)))editor.Choose(o,values[o.Key]);
            Tell("Profile loaded. Review changes before saving.");
        }
    }
    void BackupSaves(){
        if(preview){Tell("Preview only");return;}
        string file=SaveBackups.Create(Extras.Home);
        Tell(file==null?"No saves found.":"Backup verified and saved to "+Path.GetFileName(file));
    }
    void RestoreSaves(){
        if(preview){Tell("Preview only");return;}
        string result=SaveBackups.RestoreDialog(this,Extras.Home);
        if(result!="")Tell(result);
    }
    void MakeReport(){
        if(preview){Tell("Preview only");return;}
        string file=SupportReport.Create(profile,dir,Extras.Home);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe","/select,\""+file+"\""){UseShellExecute=true});
        Tell("Report saved on this PC. Read it before sharing.");
    }
    bool webBusy;
    void HandleWeb(string cmd){
        var a=cmd.Split('|');
        message="";
        switch(a[0]){
        case "close":Close();break;
        case "min":WindowState=FormWindowState.Minimized;break;
        case "max":Maximize();break;
        case "drag":ReleaseCapture();SendMessage(Handle,161,(IntPtr)2,IntPtr.Zero);break;
        case "set":editor.Choose(editor.Options.Single(o=>o.Key==a[1]),a[2]);break;
        case "reset":foreach(var o in editor.Options.Where(o=>a.Skip(1).Contains(o.Key)))editor.Choose(o,"default");break;
        case "reload":if(DiscardChanges()){editor.Read();Tell("Reloaded");}break;
        case "save":SaveOptions();break;
        case "play":SafeLaunch();break;
        case "profile":
            if(!DiscardChanges())break;
            if(!new[]{"series-s","series-x"}.Contains(a[1])||!new[]{"0","1","2"}.Contains(a[2]))break;
            model=a[1];tier=int.Parse(a[2]);Apply();break;
        case "pick":Pick();break;
        case "theme":SetTheme(a.Length>1?a[1]:NextTheme(),!preview);break;
        case "startup":Toggle();break;
        case "scale":if(!preview&&new[]{"85","90","95","100","105","110","115"}.Contains(a[1])){Directory.CreateDirectory(Path.GetDirectoryName(themeFile));File.WriteAllText(themeFile+".scale",a[1]);}break;
        case "license":MessageBox.Show(this,"AizenVI dashboard adapted from VODKA launcher 0.9.2 (GPL v3).\nArchivo by Omnibus-Type (SIL OFL).\nMicrosoft Edge WebView2 SDK. License texts included in the application resources.\nhttps://git.gtahub.st/github/git.vodka.build--skuza--vodka","Licenses");break;
        case "rpc":if(!preview)ActivityBridge.Configure(this);break;
        case "runtime":if(!preview)Extras.Runtimes(this,dir);break;
        case "backup":BackupSaves();break;
        case "restore":RestoreSaves();break;
        case "report":MakeReport();break;
        case "backups":Open(Path.Combine(Extras.Home,"backups"));break;
        case "exportProfile":ProfileFile(true);break;
        case "loadProfile":ProfileFile(false);break;
        case "import":Import();break;
        case "saves":Open(Path.Combine(Extras.Home,@"data\7952987A\saves"));break;
        case "mods":var p=Path.Combine(Extras.Home,"mods");if(!preview)Directory.CreateDirectory(p);Open(p);break;
        case "logs":Logs();break;
        case "folder":Open(profile.Folder);break;
        case "home":Open(Extras.Home);break;
        case "core":Open(dir);break;
        case "drive":if(new[]{"0","1","2"}.Contains(a[1]))PickDrive(int.Parse(a[1]));break;
        case "github":case "discord":case "updates":
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(a[0]=="discord"?"https://discord.gg/XrKPNMmcdT":"https://github.com/Natryzz/AizenVI"+(a[0]=="updates"?"/releases":"")){UseShellExecute=true});break;
        }
    }
    // Past sessions, read away from the window's thread. Null until the first reading is done.
    object[] runs;string runsOf;
    async void ReadRuns(CoreWebView2 core){
        try{
            string folder=Path.Combine(Extras.Home,"logs");
            var newest=Directory.Exists(folder)?new DirectoryInfo(folder).GetFiles("*-play-*-native.log").OrderByDescending(f=>f.LastWriteTimeUtc).FirstOrDefault():null;
            string now=newest==null?"none":newest.Name+newest.Length;if(now==runsOf)return;runsOf=now;
            var found=await System.Threading.Tasks.Task.Run(()=>Sessions.Latest(folder,6));
            if(IsDisposed)return;runs=found;core.PostWebMessageAsJson(WebData());
        }catch(Exception){if(!IsDisposed&&runs==null)runs=new object[0];}
    }
    bool webLoading=true;Cover cover;
    // Lies over the page until the page says that it is drawn.
    sealed class Cover:Panel{
        readonly Dashboard host;
        public Cover(Dashboard d){host=d;DoubleBuffered=true;}
        protected override void OnPaint(PaintEventArgs e){e.Graphics.Clear(host.Paper);e.Graphics.ScaleTransform(Width/1152f,Height/686f);host.Waiting(e.Graphics);}
    }
    void Uncover(){if(cover==null)return;var c=cover;cover=null;Controls.Remove(c);c.Dispose();}
    void Waiting(System.Drawing.Graphics g){
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using(var b=new System.Drawing.SolidBrush(vice?PaintKit.Hex("FF93AD"):dark?System.Drawing.Color.White:PaintKit.Hex("111114"))){
            var s=g.Save();g.TranslateTransform(576-48,343-44);g.ScaleTransform(2,2);
            g.FillPolygon(b,new[]{P(0,16),P(14,2),P(41,2),P(12,31),P(2,31),P(23,10),P(18,10)});
            g.FillPolygon(b,new[]{P(48,28),P(34,42),P(7,42),P(36,13),P(46,13),P(25,34),P(30,34)});
            g.Restore(s);
        }
    }
    static System.Drawing.PointF P(float x,float y){return new System.Drawing.PointF(x,y);}
    void UseFallback(string why){webLoading=false;Uncover();Tell(why);}
    async void BeginWeb(){
        var view=new WebView2();
        try{
            if(editor==null){editor=new GameSettings(Path.Combine(Extras.Home,@"data\7952987A"));}
            string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AizenVI","Dashboard");
            string lib=Path.Combine(root,"1.0.2903.40");Directory.CreateDirectory(lib);
            string loader=Path.Combine(lib,"WebView2Loader.dll");
            byte[] data=Asset("WebView2Loader.dll");
            if(!File.Exists(loader))File.WriteAllBytes(loader,data);
            if(!File.ReadAllBytes(loader).SequenceEqual(data))throw new InvalidDataException("WebView loader mismatch");
            CoreWebView2Environment.SetLoaderDllFolderPath(lib);
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(root,"View"));
            if(IsDisposed||Disposing){view.Dispose();return;}
            view.Dock=DockStyle.Fill;view.DefaultBackgroundColor=Paper;Controls.Add(view);view.BringToFront();
            cover=new Cover(this){Dock=DockStyle.Fill,BackColor=Paper};Controls.Add(cover);cover.BringToFront();
            await view.EnsureCoreWebView2Async(env);
            var core=view.CoreWebView2;
            core.Settings.AreDevToolsEnabled=false;core.Settings.AreDefaultContextMenusEnabled=false;core.Settings.AreHostObjectsAllowed=false;
            core.Settings.IsZoomControlEnabled=false;core.Settings.AreBrowserAcceleratorKeysEnabled=false;
            core.NewWindowRequested+=(s,e)=>e.Handled=true;
            core.NavigationStarting+=(s,e)=>{if(e.Uri!="about:blank"&&!e.Uri.StartsWith("data:text/html"))e.Cancel=true;};
            bool capture=preview&&Environment.GetCommandLineArgs().Contains("--capture");
            core.WebMessageReceived+=(s,e)=>{var cmd=e.TryGetWebMessageAsString();if(cmd=="drawn"){Uncover();return;}BeginInvoke(new Action(async()=>{
                if(webBusy||IsDisposed)return;webBusy=true;
                try{

                    if(capture&&cmd=="capture"){
                        SetTheme("vice",false);await core.ExecuteScriptAsync("S.vice=true;S.dark=true;draw()");foreach(var name in new[]{"Home","Graphics","Sessions","Display","Controls","Game","Launcher","Advanced","Saves","Mods","System","Setup"}){
                            await core.ExecuteScriptAsync("window.showPage('"+name+"')");
                            await System.Threading.Tasks.Task.Delay(name=="Sessions"||name=="Home"?1600:320);
                            using(var stream=File.Create("White"+name+".png"))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream);
                        }
                        // Real mouse clicks: what lies over a button swallows them.
                        var clicks=new StringBuilder();
                        foreach(var target in new[]{"Settings","Home","Sessions","Home","Saves","Home","Mods","Home","System","Home","Setup","Home","Settings","Display","Controls","Game","Launcher","Advanced","Graphics"}){
                            string from=await core.ExecuteScriptAsync("page");
                            var at=new JavaScriptSerializer().Deserialize<double[]>(await core.ExecuteScriptAsync("(()=>{const e=all('.top [data-nav="+target+"],.tabs [data-nav="+target+"]').find(x=>x.offsetWidth);if(!e)return [-1,-1];const r=e.getBoundingClientRect();return [r.x+r.width/2,r.y+r.height/2]})()"));
                            foreach(var type in new[]{"mousePressed","mouseReleased"})await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\""+type+"\",\"button\":\"left\",\"clickCount\":1,\"x\":"+at[0].ToString(System.Globalization.CultureInfo.InvariantCulture)+",\"y\":"+at[1].ToString(System.Globalization.CultureInfo.InvariantCulture)+"}");
                            await System.Threading.Tasks.Task.Delay(120);
                            string now=await core.ExecuteScriptAsync("page"),want=target=="Settings"?"Graphics":target;
                            clicks.AppendLine((now=="\""+want+"\""?"PASS ":"FAIL ")+from+" click "+target+" shows "+now);
                        }
                        foreach(var name in new[]{"Home","Graphics","Sessions","Display","Controls","Game","Launcher","Advanced","Saves","Mods","System","Setup","Profiles"}){
                            await core.ExecuteScriptAsync("window.showPage('"+name+"')");await System.Threading.Tasks.Task.Delay(700);
                            string covered=await core.ExecuteScriptAsync("(()=>{let n=0;const bad=[];for(const e of all('button,select,input')){const r=e.getBoundingClientRect(),x=r.x+r.width/2,y=r.y+r.height/2,box=e.closest('.settings-scroll')?.getBoundingClientRect();if(!e.offsetWidth||x<0||y<0||x>innerWidth||y>innerHeight||box&&(y<box.top+2||y>box.bottom-2))continue;n++;const h=document.elementFromPoint(x,y);if(!h||!e.contains(h))bad.push((e.innerText||e.title||e.id||e.className).trim())}return n+' buttons, covered: '+(bad.join(', ')||'none')})()");
                            clicks.AppendLine((covered.Contains("covered: none")?"PASS ":"FAIL ")+name+" "+covered);
                        }
                        File.WriteAllText("clicktest.txt",clicks.ToString());
                        File.WriteAllText("webtest.txt",await core.ExecuteScriptAsync("window.testUI()"));editor.Changes.Clear();Close();return;
                    }
                    try{HandleWeb(cmd);}catch(Exception ex){Tell(ex.Message);}
                    if(!IsDisposed&&Visible&&cmd!="drag"&&cmd!="min"&&cmd!="max"&&cmd!="close")core.PostWebMessageAsJson(WebData());
                }catch(Exception ex){if(!IsDisposed)Tell(ex.Message);}finally{webBusy=false;}
                }));
            };
            core.NavigationCompleted+=(s,e)=>{if(e.IsSuccess){webLoading=false;var late=new Timer{Interval=3000};late.Tick+=delegate{late.Dispose();if(!IsDisposed)Uncover();};late.Start();core.PostWebMessageAsJson(WebData());ReadRuns(core);Activated+=delegate{if(!IsDisposed)ReadRuns(core);};if(ContainsFocus||Form.ActiveForm==this)view.Focus();}else{view.Dispose();UseFallback("Native dashboard");}};
            view.NavigateToString(Encoding.UTF8.GetString(Asset("index.html")));
        }catch(Exception ex){view.Dispose();if(!IsDisposed)UseFallback("Native dashboard   /   "+ex.Message);}
    }
}