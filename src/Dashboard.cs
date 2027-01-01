using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;

sealed partial class Dashboard:Form {
    readonly bool firstSetup;
    readonly Profile profile;
    readonly string dir,config;
    readonly bool preview;
    bool always;
    int page,hot=-1,focus=-1,down=-1;
    Point drag;
    bool dragging;
    readonly Timer fadeTimer=new Timer{Interval=16};
    readonly Stopwatch fadeTime=new Stopwatch();
    const int FadeMs=210;
    Bitmap previousPage;
    int fadeLeft;
    void FinishFade(){
        fadeTimer.Stop();
        if(previousPage!=null){previousPage.Dispose();previousPage=null;}
    }
    void BeginFade(int left=88){
        if(!Visible||!SystemInformation.IsMenuAnimationEnabled){FinishFade();return;}
        CapturePage(left);
    }
    void CapturePage(int left){
        // On a second click, dissolve from the current composite.
        var frame=new Bitmap(ClientSize.Width,ClientSize.Height);
        try{DrawToBitmap(frame,ClientRectangle);}
        catch{frame.Dispose();FinishFade();return;}
        FinishFade();
        previousPage=frame;fadeLeft=left;
        fadeTime.Restart();fadeTimer.Start();
    }
    void FadeContent(Graphics g){
        if(previousPage==null)return;
        float t=Math.Min(1f,(float)fadeTime.Elapsed.TotalMilliseconds/FadeMs);
        var matrix=new System.Drawing.Imaging.ColorMatrix();
        matrix.Matrix33=1f-t*t*(3f-2f*t);
        using(var attr=new System.Drawing.Imaging.ImageAttributes()){
            attr.SetColorMatrix(matrix);
            var state=g.Save();
            g.SetClip(new Rectangle(fadeLeft,0,1152-fadeLeft,686));
            g.ResetTransform();
            g.DrawImage(previousPage,ClientRectangle,0,0,previousPage.Width,previousPage.Height,GraphicsUnit.Pixel,attr);
            g.Restore(state);
        }
    }
    string message="";
    readonly List<Rectangle> zones=new List<Rectangle>();
    readonly List<Action> actions=new List<Action>();
    bool dark;
    Color White,Muted,Line,Paper,Night;
    string themeFile=Path.Combine(Extras.Home,"dashboard-theme.txt");
    bool vice;
    string ReadTheme(){
        try{
            var name=File.ReadAllText(themeFile).Trim().ToLowerInvariant();
            if(name=="light"||name=="vice")return name;
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return "dark";
    }
    string NextTheme(){return vice?"dark":dark?"light":"vice";}
    void SetTheme(string name,bool persist){
        if(name!="dark"&&name!="light"&&name!="vice")return;
        if(persist){
            Directory.CreateDirectory(Path.GetDirectoryName(themeFile));
            File.WriteAllText(themeFile,name);
        }
        vice=name=="vice";
        Palette(name!="light");
    }
    void Palette(bool black){
        dark=black;
        Paper=dark?PaintKit.Hex("0C0C0E"):PaintKit.Hex("F7F7FA");
        White=dark?PaintKit.Hex("19191B"):Color.White;
        Night=dark?PaintKit.Hex("FFFFFF"):PaintKit.Hex("231910");
        Muted=dark?PaintKit.Hex("B5B5B8"):PaintKit.Hex("675B52");
        Line=dark?PaintKit.Hex("333337"):PaintKit.Hex("DFD3C8");
        if(vice){Paper=PaintKit.Hex("160E24");White=PaintKit.Hex("30203F");Muted=PaintKit.Hex("DCC4EB");Line=PaintKit.Hex("553862");}BackColor=Paper;query.BackColor=White;query.ForeColor=Night;
        Invalidate();
    }
    void ToggleTheme(){SetTheme(NextTheme(),true);}
    sealed class OptionRenderer:ToolStripRenderer {
        readonly Dashboard host;
        public OptionRenderer(Dashboard window){host=window;}
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(host.White);}
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
            using(var p=new Pen(host.Line))e.Graphics.DrawRectangle(p,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
            if(e.Item.Selected)PaintKit.Rect(e.Graphics,host.Line,0,0,e.Item.Width,e.Item.Height);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
            e.TextColor=host.Night;base.OnRenderItemText(e);
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e){
            using(var p=new Pen(host.Night,2))e.Graphics.DrawLines(p,new[]{new Point(8,14),new Point(12,18),new Point(20,10)});
        }
    }
    static string Preference {get{return Path.Combine(Extras.Home,"dashboard.enabled");}}
    public static bool EnabledOnLaunch {
        get{return File.Exists(Preference);}
        set{if(value==EnabledOnLaunch)return;if(value)File.WriteAllText(Preference,"1");else File.Delete(Preference);}
    }
    public static bool Requested(string[] args){
        return Array.IndexOf(args,"--dashboard")>=0 || (Control.ModifierKeys&Keys.Control)!=0 ||
            (File.Exists(Preference)&&Array.IndexOf(args,"--direct")<0);
    }
    public bool Changed {get;private set;}
    readonly bool[] driveChoices=new bool[3];
    void PickDrive(int i){
        bool next=!driveChoices[i];
        if(!preview){
            if(next&&i<2&&MessageBox.Show(this,"Enable "+DriveProfile.Labels[i]+" for this local profile? Only select content you already own. No files will be downloaded.","AizenVI",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
            try{DriveProfile.Set(Extras.Home,i,next);}
            catch(Exception error){MessageBox.Show(this,error.Message,"AizenVI");return;}
        }
        driveChoices[i]=next;
        Tell(preview?"Preview only":i==2?"Applies on next launch with Weather set to Game.":"Applies on next launch.");
    }
    public Dashboard(Profile p,string folder,string path,bool demo,bool first=false){
        firstSetup=first;
        profile=p;ready=!demo&&Profile.Find(p.Folder)!="";dir=folder;config=path;preview=demo;always=!preview&&File.Exists(Preference);
        for(int i=0;i<3;i++)driveChoices[i]=demo?i==2:DriveProfile.Enabled(Extras.Home,i);
        Text=demo?"AizenVI  /  Dashboard preview":"AizenVI";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterScreen;
        DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;SetTheme(ReadTheme(),false);
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        float scale=Math.Min(1.12f,Math.Min((area.Width-24)/1152f,(area.Height-24)/686f));
        ClientSize=new Size((int)(1152*scale),(int)(686*scale));

        fadeTimer.Tick+=delegate{if(fadeTime.ElapsedMilliseconds>=FadeMs)FinishFade();Invalidate();};
        InstallEditor();LastRun();using(var shape=PaintKit.Shape(0,0,Width,Height,10))Region=new Region(shape);
        if(!firstSetup&&(ready||preview)){category="Upscaling";SettingsPage();}
    }
    protected override void Dispose(bool disposing){if(disposing){FinishFade();fadeTimer.Dispose();}base.Dispose(disposing);}
    void Go(int i){if(page==5&&i!=5&&!DiscardChanges())return;if(i!=page)BeginFade(0);query.Visible=i==5&&query.Text.Length>0;page=i;hot=focus=down=-1;message="";Invalidate();}
    void Tell(string s){message=s;Invalidate();}
    void Play(){
        if(preview){if(Visible){Hide();try{using(var splash=new Startup(null))splash.ShowDialog();}finally{Show();Activate();}}Tell("Preview only   /   Your game and settings are unchanged.");return;}
        if(Profile.Find(profile.Folder)==""){Go(0);Tell("Choose a valid game folder before playing.");return;}
        if(firstSetup){
            if(!Changed&&!File.Exists(Path.Combine(Extras.Home,@"data\7952987A\settings.ini")))profile.ApplyMode(dir);
            profile.Save(config);
        }
        DialogResult=DialogResult.OK;
    }
    void Toggle(){
        if(!preview){
            EnabledOnLaunch=!always;
        }
        always=!always;Invalidate();
    }
    void Open(string path){
        if(preview){Tell("Available with your installed game.");return;}
        if(!Directory.Exists(path)){Tell("This folder hasn't been created yet.");return;}
        Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
    }
    void Pick(){
        using(var d=new FolderBrowserDialog{Description="Choose the game folder",ShowNewFolderButton=false}){
            if(d.ShowDialog(this)!=DialogResult.OK)return;
            string found=Profile.Find(d.SelectedPath);
            if(found==""){Tell("Game files not found. Try the folder containing common.rpf.");return;}
            if(!preview&&!firstSetup){var next=new Profile{Folder=found,Tier=profile.Tier,ConsoleModel=profile.ConsoleModel};next.Save(config);}
            profile.Folder=found;ready=true;Tell(preview?"Folder verified for this preview.":"Game folder updated.");
        }
    }
    string model;
    int tier;
    void GraphicsPage(){model=profile.ConsoleModel;tier=profile.Tier;Go(1);}
    void Apply(){
        var next=new Profile{ConsoleModel=model,Tier=tier,Folder=profile.Folder};string kept="";
        if(!preview){
            if(MessageBox.Show(this,"Apply "+next.Label+"?\n\n"+next.About(tier)+"\n\nIt replaces those settings, the upscaler mode, lamp shadows and fog.\nYour current settings are kept as a profile you can load again.","Apply graphics preset",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
            kept=KeepBeforePreset();next.ApplyMode(dir);if(!firstSetup)next.Save(config);Changed=true;
        }
        profile.ConsoleModel=model;profile.Tier=tier;SettingsPage();Tell(preview?"Preset applied to preview only.":"Preset saved. Previous settings: "+kept);
    }
    void Do(int i){
        if(i<0||i>=actions.Count)return;
        try{actions[i]();}catch(Exception e){MessageBox.Show(this,e.Message,"AizenVI");}
        Invalidate();
    }
    int Hit(Point p){
        return zones.FindIndex(z=>z.Contains(p.X*1152/Width,p.Y*686/Height));
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(scrollDrag){ScrollTo(e.Y*686/Height);return;}
        if(sliding!=null){Slide(e.X*1152/Width);return;}
        if(dragging){Location=new Point(Left+e.X-drag.X,Top+e.Y-drag.Y);return;}
        int i=Hit(e.Location);if(hot!=i){hot=i;Cursor=i<0?Cursors.Default:Cursors.Hand;Invalidate();}
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        if(!Capture){sliding=null;scrollDrag=false;dragging=false;down=-1;}
        base.OnMouseCaptureChanged(e);
    }
    protected override void OnMouseLeave(EventArgs e){hot=-1;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left)return;
        focus=-1;down=Hit(e.Location);
        if(page==5&&down==scrollZone&&down>=0){
            scrollDrag=true;Capture=true;ScrollTo(e.Y*686/Height);return;
        }
        if(page==5&&tracks.TryGetValue(down,out sliding)){
            slideIndex=-1;Capture=true;Slide(e.X*1152/Width);return;
        }
        dragging=down<0&&e.Y<145;drag=e.Location;Capture=true;
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(scrollDrag){scrollDrag=false;down=-1;Capture=false;return;}
        if(sliding!=null){sliding=null;down=-1;Capture=false;return;}
        int i=down;dragging=false;down=-1;Capture=false;
        if(e.Button==MouseButtons.Left&&Hit(e.Location)==i)Do(i);
    }
    protected override bool ProcessCmdKey(ref Message m,Keys key){
        if(Controls.Count>1)return base.ProcessCmdKey(ref m,key);if(key==(Keys.Control|Keys.T)){Do(actions.IndexOf(ToggleTheme));return true;}
        if((key==Keys.Left||key==Keys.Right)&&!query.Focused&&zones.Count>0){focus=(focus+(key==Keys.Right?1:zones.Count-1))%zones.Count;Invalidate();return true;}
        if(page==5&&key==(Keys.Control|Keys.F)){SearchNow();return true;}
        if(page==5&&key==(Keys.Control|Keys.S)){SaveOptions();return true;}
        if(page==5&&key==Keys.PageDown){ScrollOptions(Rows);return true;}
        if(page==5&&key==Keys.PageUp){ScrollOptions(-Rows);return true;}
        if(page==5&&query.Focused&&focus<0&&key==Keys.Space)return base.ProcessCmdKey(ref m,key);
        if(key==Keys.Escape&&page==5&&query.Visible){query.Clear();query.Visible=false;return true;}
        if(key==Keys.Escape){if(page==0||page==5&&!firstSetup)Close();else if(firstSetup)Go(0);else NavigateSettings();return true;}
        if((key&Keys.KeyCode)==Keys.Tab&&zones.Count>0){
            focus=(focus+((key&Keys.Shift)!=0?-1:1)+zones.Count)%zones.Count;Invalidate();return true;}
        if(key==Keys.Enter||key==Keys.Space){if(focus>=0)Do(focus);else if(page==0)Play();return true;}
        return base.ProcessCmdKey(ref m,key);
    }
    static void Label(Graphics g,string s,int x,int y,int size,Color c,bool bold=false){
        PaintKit.Write(g,s,x,y,size,c,bold);
    }
    static void Box(Graphics g,int x,int y,int w,int h,int radius,Color fill,Color edge){
        using(var p=PaintKit.Shape(x,y,w,h,radius))using(var b=new SolidBrush(fill))using(var pen=new Pen(edge)){
            g.FillPath(b,p);g.DrawPath(pen,p);
        }
    }
    bool Zone(Graphics g,int x,int y,int w,int h,Action action){
        int i=zones.Count;zones.Add(new Rectangle(x,y,w,h));actions.Add(action);
        if(i==focus)Box(g,x-3,y-3,w+6,h+6,14,Color.Transparent,Muted);
        return hot==i;
    }
    static void Glyph(Graphics g,string s,int x,int y,int size,Color color){
        using(var f=new Font("Segoe MDL2 Assets",size,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(color))g.DrawString(s,f,b,x,y,StringFormat.GenericTypographic);
    }
    static void Center(Graphics g,string title,int x,int y,int w,int h,int size,Color color){
        using(var f=new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(color))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
            g.DrawString(title,f,b,new RectangleF(x,y,w,h),fmt);
    }
    bool ready;
    Color Raised {get{return dark?Color.FromArgb(44,37,32):Color.FromArgb(251,229,210);}}

    void Logo(Graphics g,int x,int y,float scale,Brush ink){
        var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(scale,scale);
        g.FillPolygon(ink,new[]{new Point(0,16),new Point(14,2),new Point(41,2),new Point(12,31),new Point(2,31),new Point(23,10),new Point(18,10)});
        g.FillPolygon(ink,new[]{new Point(48,28),new Point(34,42),new Point(7,42),new Point(36,13),new Point(46,13),new Point(25,34),new Point(30,34)});
        g.Restore(st);
    }

    protected override void OnPaint(PaintEventArgs e){
        zones.Clear();actions.Clear();tracks.Clear();scrollZone=-1;var g=e.Graphics;g.Clear(Paper);g.ScaleTransform(Width/1152f,Height/686f);
        // The built-in dashboard is the fallback. It stays out of sight while the page loads.
        if(webLoading){Waiting(g);return;}
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        DrawTop(g);if(page==5)DrawEditor(g);else Other(g);Footer(g);FadeContent(g);
    }
#if PREVIEW
    public void Test(){webLoading=false;
        using(var img=new Bitmap(Width,Height)){
            Action paint=()=>DrawToBitmap(img,ClientRectangle);
            Action<int> click=i=>{Do(i);paint();};
            Action<bool> check=ok=>{if(!ok)throw new Exception("Dashboard self-test failed");};
            paint();CapturePage(0);paint();check(previousPage!=null);FinishFade();paint();img.Save("Home.png");
            testRoot=Path.Combine(Path.GetTempPath(),"AizenVI-check-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(testRoot);
            string path=Path.Combine(testRoot,"settings.ini");
            string local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),@"AizenVI\engine\home\data\7952987A\settings.ini");
            if(File.Exists(local))File.Copy(local,path);
            File.AppendAllText(path,"\r\n; keep this\r\n[custom]\r\nuntouched = 5 ; note\r\n");
            category="Display";SettingsPage();paint();check(page==5&&editor.Options.Count==283);img.Save("Settings.png");
            ScrollTo(582);check(offset==6);ScrollTo(191);check(offset==0);
            int firstTrack=System.Linq.Enumerable.First(tracks.Keys);
            sliding=tracks[firstTrack];Slide(TrackX);check(editor.Current(sliding)==sliding.Values[0]);
            Slide(TrackX+TrackWidth);check(editor.Current(sliding)==sliding.Values[sliding.Values.Length-1]);sliding=null;editor.Changes.Clear();
            foreach(string group in System.Linq.Enumerable.Distinct(System.Linq.Enumerable.Select(editor.Options,o=>o.Group))){category=group;offset=0;paint();while(offset+Rows<Filtered().Length){ScrollOptions(Rows);paint();} }
            category="Display";offset=0;paint();
            category="Frames & latency";paint();img.Save("Latency.png");
            query.Text="reflex";check(Filtered().Length==1);query.Clear();
            foreach(var row in editor.Options)editor.Choose(row,row.Values[0]);
            CommitOptions();
            check(message=="Saved for next launch."&&editor.Changes.Count==0&&Directory.GetFiles(testRoot,"*.bak").Length>0);
            foreach(var row in editor.Options)check(editor.Current(row)==row.Values[0]);
            check(GameSettings.Configured(path,"frame_generator"));
            check(File.ReadAllText(path).Contains("untouched = 5 ; note"));
            foreach(var row in editor.Options)editor.Choose(row,"default");
            CommitOptions();
            check(message=="Saved for next launch."&&editor.Changes.Count==0&&Directory.GetFiles(testRoot,"*.bak").Length>0);
            foreach(var row in editor.Options)check(editor.Current(row)=="default");
            editor.Choose(editor.Options[0],editor.Options[0].Values[0]);
            check(!GameSettings.Configured(path,"frame_generator"));
            editor.Changes.Clear();
            var prompt=editor.Options.Find(o=>o.Key=="prompts");
            var menuPath=Path.Combine(testRoot,"menu_style.ini");
            File.AppendAllText(menuPath,"\r\ncontrols = dualsense\r\n");editor.Read();
            foreach(string style in new[]{"xbox","playstation","auto","keys","default"}){
                editor.Choose(prompt,style);CommitOptions();
                check(editor.Current(prompt)==style&&DriveProfile.PromptStyle(menuPath)==(style=="default"?null:style));
                check(File.ReadAllText(menuPath).Contains("controls = dualsense"));
            }
            editor.Choose(editor.Options[0],editor.Options[0].Values[0]);
            File.AppendAllText(path,"; edited externally\r\n");
            CommitOptions();bool blocked=message.StartsWith("Not saved.")&&editor.Changes.Count==1;
            check(blocked&&File.ReadAllText(path).Contains("edited externally"));editor.Read();
            Action<int,int> tap=(x,y)=>{int index=Hit(new Point(x*Width/1152,y*Height/686));check(index>=0);click(index);};
            tap(380,55);check(page==3);tap(960,230);check(message.Contains("disabled"));
            tap(500,55);check(page==2);
            for(int n=0;n<3;n++){bool old=driveChoices[n];tap(965,300+78*n);check(driveChoices[n]!=old);tap(965,300+78*n);}
            tap(604,55);check(page==4);tap(971,282);check(always);tap(971,282);check(!always);
            tap(971,442);check(message.Contains("disabled"));tap(804,525);check(page==0);
            for(int m=0;m<2;m++)for(int i=0;i<3;i++){
                GraphicsPage();paint();tap(101+187*m,227);tap(980,314+76*i);tap(994,559);
                check(profile.Tier==i&&profile.ConsoleModel==(m==0?"series-s":"series-x")&&page==5);
            }
            check(!ActivityBridge.Valid("secret")&&ActivityBridge.Valid("123456789012345678"));
            var wire=ActivityBridge.Activity(123,12345);
            check(BitConverter.ToInt32(wire,0)==1&&BitConverter.ToInt32(wire,4)==wire.Length-8&&System.Text.Encoding.UTF8.GetString(wire).Contains("Playing GTA VI"));
            themeFile=Path.Combine(testRoot,"theme-test.txt");
            SetTheme("dark",true);
            foreach(var theme in new[]{"light","vice","dark"}){
                Go(0);paint();tap(1097,52);
                check(dark==(theme!="light")&&vice==(theme=="vice")&&ReadTheme()==theme&&query.ForeColor==Night&&query.BackColor==White);
                string prefix=theme;
                foreach(int tab in new[]{0,1,2,3,4,5}){
                    if(tab==1)GraphicsPage();else Go(tab);
                    paint();check(img.GetPixel(25,12).ToArgb()==Paper.ToArgb());
                    img.Save(prefix+tab+".png");
                }
            }
            editor.Choose(editor.Options[0],editor.Options[0].Values[0]);
            tap(1097,52);check(!dark&&editor.Changes.Count==1);
            tap(1097,52);check(vice&&editor.Changes.Count==1);tap(1097,52);check(dark&&!vice&&editor.Changes.Count==1);
            File.WriteAllText("test.txt","PASS: three themes, six pages each, persisted choice and unsaved edits, all 283 settings round trips, reset, search, external edit guard, home, Discord payload, all six profiles, game check, saves and runtime guards, startup modes.");
        }
    }
#endif
}


