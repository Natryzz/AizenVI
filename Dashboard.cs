using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;

sealed partial class Dashboard:Form {
    readonly Bitmap scene=Coast.Draw();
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
    bool ReadDark(){
        try{return !File.Exists(themeFile)||!File.ReadAllText(themeFile).Trim().Equals("light",StringComparison.OrdinalIgnoreCase);}
        catch(IOException){return true;}
        catch(UnauthorizedAccessException){return true;}
    }
    void Palette(bool black){
        dark=black;
        Paper=dark?PaintKit.Hex("080809"):PaintKit.Ink;
        White=dark?PaintKit.Hex("171719"):Color.White;
        Night=dark?PaintKit.Hex("FAFAFB"):PaintKit.Paper;
        Muted=dark?PaintKit.Hex("B4B4BA"):PaintKit.Hex("57585D");
        Line=dark?PaintKit.Hex("37373B"):PaintKit.Hex("DADCE1");
        BackColor=Paper;query.BackColor=White;query.ForeColor=Night;
        Invalidate();
    }
    void ToggleTheme(){
        Directory.CreateDirectory(Path.GetDirectoryName(themeFile));
        File.WriteAllText(themeFile,dark?"light":"dark");
        Palette(!dark);
    }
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
    public Dashboard(Profile p,string folder,string path,bool demo){
        profile=p;ready=!demo&&Profile.Find(p.Folder)!="";dir=folder;config=path;preview=demo;always=!preview&&File.Exists(Preference);
        Text=demo?"AizenVI  /  Dashboard preview":"AizenVI";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterScreen;
        DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;Palette(ReadDark());
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        float scale=Math.Min(1.12f,Math.Min((area.Width-24)/1152f,(area.Height-24)/686f));
        ClientSize=new Size((int)(1152*scale),(int)(686*scale));
        fadeTimer.Tick+=delegate{if(fadeTime.ElapsedMilliseconds>=FadeMs)FinishFade();Invalidate();};
        hoverTimer.Tick+=HoverFrame;InstallEditor();using(var shape=PaintKit.Shape(0,0,Width,Height,19))Region=new Region(shape);
    }
    protected override void Dispose(bool disposing){if(disposing){hoverTimer.Dispose();FinishFade();fadeTimer.Dispose();scene.Dispose();skyline.Dispose();}base.Dispose(disposing);}
    void Go(int i){if(page==5&&i!=5&&!DiscardChanges())return;if(i!=page)BeginFade(i==0||page==0?0:88);query.Visible=i==5&&query.Text.Length>0;page=i;hot=focus=down=-1;message="";Invalidate();}
    void Tell(string s){message=s;Invalidate();}
    void Play(){
        if(preview){if(Visible){Hide();try{using(var splash=new Startup(null))splash.ShowDialog();}finally{Show();Activate();}}Tell("Preview only   /   Your game and settings are unchanged.");return;}
        if(Profile.Find(profile.Folder)==""){Go(2);Tell("Choose a valid game folder before playing.");return;}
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
            if(!preview){var next=new Profile{Folder=found,Tier=profile.Tier,ConsoleModel=profile.ConsoleModel};next.Save(config);}
            profile.Folder=found;ready=true;Tell(preview?"Folder verified for this preview.":"Game folder updated.");
        }
    }
    string model;
    int tier;
    void GraphicsPage(){model=profile.ConsoleModel;tier=profile.Tier;Go(1);}
    void Apply(){
        var next=new Profile{ConsoleModel=model,Tier=tier,Folder=profile.Folder};
        if(!preview){
            if(MessageBox.Show(this,"Replace upscaler mode, texture detail, draw distance, crowd and traffic density with "+next.Label+"?","Apply graphics preset",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
            next.ApplyMode(dir);next.Save(config);Changed=true;
        }
        profile.ConsoleModel=model;profile.Tier=tier;Go(0);Tell(preview?"Preset applied to preview only.":"Preset saved.");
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
        if(key==(Keys.Control|Keys.T)){Do(actions.IndexOf(ToggleTheme));return true;}
        if(page==0&&(key==Keys.Left||key==Keys.Right||key==Keys.Up||key==Keys.Down)){
            int current=focus>=6&&focus<=10?focus:6;
            if(key==Keys.Up||key==Keys.Down)focus=current<=7?8:6;
            else focus=current<=7?(current==6?7:6):8+(current-8+(key==Keys.Right?1:2))%3;
            Invalidate();return true;
        }
        if(page==5&&key==(Keys.Control|Keys.F)){SearchNow();return true;}
        if(page==5&&key==(Keys.Control|Keys.S)){try{SaveOptions();}catch(Exception ex){MessageBox.Show(this,ex.Message);}return true;}
        if(page==5&&key==Keys.PageDown){ScrollOptions(Rows);return true;}
        if(page==5&&key==Keys.PageUp){ScrollOptions(-Rows);return true;}
        if(page==5&&query.Focused&&focus<0&&key==Keys.Space)return base.ProcessCmdKey(ref m,key);
        if(key==Keys.Escape&&page==5&&query.Visible){query.Clear();query.Visible=false;return true;}
        if(key==Keys.Escape){if(page==0)Close();else Go(0);return true;}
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
        if(i==focus&&page!=0)Box(g,x-3,y-3,w+6,h+6,14,Color.Transparent,Muted);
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
    void ButtonBox(Graphics g,string title,int x,int y,int w,Action a,bool active=false){

        bool hover=Zone(g,x,y,w,48,a);
        Box(g,x,y,w,48,15,active?(hover?Muted:Night):hover?Line:White,active?Night:Line);
        Center(g,title,x,y,w,48,15,active?White:Night);
    }
    static void Word(Graphics g,string s,int x,int y,int w,int h,bool outline){
        using(var path=new GraphicsPath())
        using(var font=new FontFamily("Impact"))
        using(var transform=new Matrix()){
            path.AddString(s,font,0,120,Point.Empty,StringFormat.GenericTypographic);
            var b=path.GetBounds();
            transform.Translate(x,y);transform.Scale(w/b.Width,h/b.Height);
            transform.Translate(-b.X,-b.Y);path.Transform(transform);
            if(outline){
                using(var p=new Pen(Color.White,3.4f){LineJoin=LineJoin.Round})g.DrawPath(p,path);
            }else g.FillPath(Brushes.White,path);
        }
    }
    readonly Bitmap skyline=Skyline();
    static Bitmap Skyline(){
        var b=new Bitmap(1090,188);
        using(var s=typeof(Dashboard).Assembly.GetManifestResourceStream("Skyline.gif"))
        using(var im=Image.FromStream(s))
        using(var g=Graphics.FromImage(b)){
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(im,new Rectangle(0,0,1090,188),new Rectangle(0,im.Height*30/100,im.Width,im.Width*188/1090),GraphicsUnit.Pixel);
            using(var gradient=new LinearGradientBrush(new Rectangle(-1,0,1092,188),Color.FromArgb(255,12,12,14),Color.FromArgb(0,12,12,14),0f)){
                gradient.Blend=new Blend{Positions=new[]{0f,.25f,.65f,1f},Factors=new[]{0f,.04f,.72f,1f}};
                g.FillRectangle(gradient,0,0,1090,188);
            }
            using(var gradient=new LinearGradientBrush(new Rectangle(0,-1,1090,190),Color.FromArgb(18,0,0,0),Color.FromArgb(140,0,0,0),90f))g.FillRectangle(gradient,0,0,1090,188);
        }
        return b;
    }
    Color Raised {get{return dark?Color.FromArgb(36,36,40):Color.FromArgb(238,238,241);}}
    Color Side {get{return dark?Color.FromArgb(17,17,19):Color.FromArgb(242,243,245);}}
    void GlyphButton(Graphics g,int x,int y,string glyph,Action a){
        bool h=Zone(g,x,y,36,36,a);
        Box(g,x,y,36,36,18,Color.FromArgb(h?215:125,0,0,0),Color.FromArgb(56,Color.White));
        Glyph(g,glyph,x+11,y+11,14,Color.White);
    }
    // Draw the rail on one 24-unit grid. Cutouts use the actual tile surface.
    static void RailMark(Graphics g,int id,int centerY,Color ink,Color surface){
        var saved=g.Save();
        try{
            g.TranslateTransform(44,centerY);
            g.ScaleTransform(1.13f,1.13f);
            g.TranslateTransform(-12,-12);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var face=new SolidBrush(ink))
            using(var back=new SolidBrush(surface))
            using(var shade=new SolidBrush(Color.FromArgb(134,ink)))
            using(var stroke=new Pen(ink,2.1f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
            using(var cut=new Pen(surface,1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round})
            using(var p=new GraphicsPath()){
                switch(id){
                case 0: // controller
                    p.AddBezier(1,17,1,13,2,6,5,5);
                    p.AddBezier(5,5,7,4,9,5,12,5);
                    p.AddBezier(12,5,15,5,17,4,19,5);
                    p.AddBezier(19,5,22,6,23,13,23,17);
                    p.AddBezier(23,17,23,21,19,21,17,18);
                    p.AddLine(17,18,15.5f,16.5f);p.AddLine(15.5f,16.5f,8.5f,16.5f);
                    p.AddLine(8.5f,16.5f,7,18);p.AddBezier(7,18,5,21,1,21,1,17);
                    g.FillPath(face,p);
                    g.DrawLine(cut,5,11,9,11);g.DrawLine(cut,7,9,7,13);
                    g.FillEllipse(back,14.3f,10.9f,2.6f,2.6f);g.FillEllipse(back,17.4f,8,2.6f,2.6f);
                    break;
                case 5: // faders
                    for(int i=0;i<3;i++){
                        int y=5+i*7,x=i==0?8:i==1?16:10;
                        g.DrawLine(stroke,3,y,21,y);
                        g.FillEllipse(back,x-4,y-4,8,8);
                        g.FillEllipse(face,x-3.15f,y-3.15f,6.3f,6.3f);
                        g.FillEllipse(back,x-1.15f,y-1.15f,2.3f,2.3f);
                    }
                    break;
                case 2: // folder with raised tab
                    p.AddBezier(2,10,2,5,1.5f,3.5f,5,3.5f);
                    p.AddLine(5,3.5f,9,3.5f);p.AddLine(9,3.5f,12,6);
                    p.AddLine(12,6,19,6);p.AddBezier(19,6,21,6,22,7,22,9);p.AddLine(22,9,2,9);
                    g.FillPath(shade,p);
                    using(var lid=PaintKit.Shape(2,10,20,11,3))g.FillPath(face,lid);
                    break;
                case 3: // tool case
                    using(var handle=PaintKit.Shape(8,3,8,6,2))g.DrawPath(stroke,handle);
                    using(var box=PaintKit.Shape(1,7,22,14,3))g.FillPath(face,box);
                    g.FillRectangle(back,1,12,22,1.5f);
                    foreach(int x in new[]{6,18}){
                        g.DrawLine(cut,x,11,x,15);
                    }
                    break;
                case 4: // launch
                    p.AddBezier(6,13,9,6,14,2,21,2);
                    p.AddBezier(21,2,22,2,22,2,22,3);
                    p.AddBezier(22,3,22,10,18,15,11,18);
                    p.CloseFigure();g.FillPath(face,p);
                    g.FillEllipse(back,13.2f,6.6f,4.2f,4.2f);
                    g.FillPolygon(shade,new[]{new Point(1,12),new Point(6,7),new Point(8,7),new Point(5,12)});
                    g.FillPolygon(shade,new[]{new Point(12,23),new Point(17,18),new Point(17,16),new Point(12,19)});
                    p.Reset();p.AddBezier(2,22,2,19,3,16,6,16);p.AddLine(6,16,8,18);p.AddBezier(8,18,8,21,5,22,2,22);
                    g.FillPath(face,p);break;
                case -1: // community
                    p.AddBezier(1,17,1,12,2.5f,8,5,5);
                    p.AddLine(5,5,9,3.8f);p.AddLine(9,3.8f,10,5.6f);
                    p.AddLine(10,5.6f,14,5.6f);p.AddLine(14,5.6f,15,3.8f);
                    p.AddLine(15,3.8f,19,5);p.AddBezier(19,5,21.5f,8,23,12,23,17);
                    p.AddBezier(23,17,22,18,20,19.5f,17,20);
                    p.AddLine(17,20,15.6f,18);p.AddLine(15.6f,18,18,16.5f);
                    p.AddBezier(18,16.5f,14,18,10,18,6,16.5f);
                    p.AddLine(6,16.5f,8.4f,18);p.AddLine(8.4f,18,7,20);
                    p.AddBezier(7,20,4,19.5f,2,18,1,17);g.FillPath(face,p);
                    g.FillEllipse(back,6,10,4,4.8f);g.FillEllipse(back,14,10,4,4.8f);break;
                case -2:
                    g.FillEllipse(face,6.5f,6.5f,11,11);
                    for(int i=0;i<8;i++){
                        float x=(float)Math.Cos(i*Math.PI/4),y=(float)Math.Sin(i*Math.PI/4);
                        g.DrawLine(stroke,12+8*x,12+8*y,12+10*x,12+10*y);
                    }
                    break;
                case -3:
                    p.AddBezier(10,2,1,3,0,15,6,20);
                    p.AddBezier(6,20,12,25,21,21,22,14);
                    p.AddBezier(22,14,15,17,7,10,10,2);
                    g.FillPath(face,p);
                    g.FillPolygon(shade,new[]{new Point(17,2),new Point(18,5),new Point(21,6),new Point(18,7),new Point(17,10),new Point(16,7),new Point(13,6),new Point(16,5)});
                    break;
                }
            }
        }finally{g.Restore(saved);}
    }

    void Rail(Graphics g,int i,string name,int y,Action action){
        bool sel=page==i||(page==1&&i==5);
        bool h=Zone(g,10,y,68,64,action);
        if(sel||h)Box(g,10,y,68,64,16,sel?Night:Raised,Color.Transparent);
        RailMark(g,i,y+22,sel?Paper:h?Night:dark?Color.FromArgb(220,220,225):Color.FromArgb(61,61,67),sel?Night:h?Raised:Side);
        Center(g,name,10,y+37,68,22,12,sel?Paper:h?Night:Muted);
    }
    void Logo(Graphics g,int x,int y,float scale,Brush ink){
        var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(scale,scale);
        g.FillPolygon(ink,new[]{new Point(0,16),new Point(14,2),new Point(41,2),new Point(12,31),new Point(2,31),new Point(23,10),new Point(18,10)});
        g.FillPolygon(ink,new[]{new Point(48,28),new Point(34,42),new Point(7,42),new Point(36,13),new Point(46,13),new Point(25,34),new Point(30,34)});
        g.Restore(st);
    }
    void Header(Graphics g,int left,string title,string sub){
        int x=left+18,w=1134-x;
        using(var p=PaintKit.Shape(x,16,w,143,22)){
            var state=g.Save();g.SetClip(p);
            g.DrawImage(skyline,new Rectangle(x,16,w,143),new Rectangle(0,0,1090,188),GraphicsUnit.Pixel);
            g.Restore(state);
        }
        Label(g,title,x+25,54,34,Color.White,true);
        Label(g,sub,x+27,102,15,Color.Gainsboro);
    }
    void Navigation(Graphics g){
        PaintKit.Rect(g,Side,0,0,88,686);
        PaintKit.Rect(g,Line,87,0,1,686);
        Logo(g,24,22,.84f,dark?Brushes.White:Brushes.Black);
        Rail(g,0,"Play",110,()=>Go(0));
        Rail(g,5,"Settings",185,SettingsPage);
        Rail(g,2,"Files",260,()=>Go(2));
        Rail(g,3,"Tools",335,()=>Go(3));
        Rail(g,4,"Startup",410,()=>Go(4));
        Rail(g,-1,"Discord",527,()=>Process.Start(new ProcessStartInfo("https://discord.gg/XrKPNMmcdT"){UseShellExecute=true}));
    }
    void ThemeButton(Graphics g){
        bool over=Zone(g,10,605,68,65,ToggleTheme);
        if(over)Box(g,10,605,68,65,16,Raised,Color.Transparent);
        RailMark(g,dark?-2:-3,626,Night,over?Raised:Side);
        Center(g,dark?"Light":"Dark",10,641,68,21,12,Muted);
    }
    readonly Timer hoverTimer=new Timer{Interval=16};
    readonly float[] motion=new float[5];
    int aiming=-1;
    void AnimateHome(){
        int id=page==0?(focus>=0?focus:hot)-6:-1;
        if(id==aiming)return;
        aiming=id;
        if(Visible&&SystemInformation.IsMenuAnimationEnabled)hoverTimer.Start();
        else for(int i=0;i<motion.Length;i++)motion[i]=i==id?1:0;
    }
    void HoverFrame(object sender,EventArgs args){
        bool done=true;
        for(int i=0;i<motion.Length;i++){
            float goal=i==aiming?1:0;
            motion[i]+=(goal-motion[i])*.32f;
            if(Math.Abs(goal-motion[i])<.02f)motion[i]=goal;else done=false;
        }
        if(done||page!=0)hoverTimer.Stop();
        if(page==0)Invalidate(new Rectangle(0,Height/2,Width,Height-Height/2));
    }
    static Color BlendInk(Color a,Color b,float t){
        return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
    }
    static void ShortcutIcon(Graphics g,int id,Color ink){
        using(var pen=new Pen(ink,1.9f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
            if(id==0){
                using(var p=new GraphicsPath()){
                    p.AddBezier(2,18,2,14,3,7,6,6);
                    p.AddBezier(6,6,9,5,10,6,14,6);
                    p.AddBezier(14,6,18,6,19,5,22,6);
                    p.AddBezier(22,6,25,7,26,14,26,18);
                    p.AddBezier(26,18,26,23,23,24,19,18);
                    p.AddLine(19,18,9,18);
                    p.AddBezier(9,18,5,24,2,23,2,18);
                    g.DrawPath(pen,p);
                }
                g.DrawLine(pen,6,12,11,12);g.DrawLine(pen,8.5f,9.5f,8.5f,14.5f);
                using(var fill=new SolidBrush(ink)){
                    g.FillEllipse(fill,16,12,2.6f,2.6f);g.FillEllipse(fill,19,9,2.6f,2.6f);
                }
            }else if(id==1){
                using(var display=PaintKit.Shape(3,4,22,16,3))g.DrawPath(pen,display);
                g.DrawLine(pen,14,20,14,24);g.DrawLine(pen,9,24,19,24);
            }else{
                g.DrawArc(pen,4,4,20,20,-53,286);
                g.DrawLine(pen,14,2,14,13);
            }
        }
    }
    bool ready;
    static readonly string buildVersion=typeof(Dashboard).Assembly.GetName().Version.ToString(3);
    static void Caps(Graphics g,string text,int x,int y,int width,int height,int size,Color ink,bool slant=false,bool center=false){
        var state=g.Save();
        g.TranslateTransform(x+(slant?4:0),y);
        if(slant)using(var shear=new Matrix(1,0,-.14f,1,0,0))g.MultiplyTransform(shear);
        using(var font=new Font("Bahnschrift Condensed",size,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(ink))
        using(var fmt=new StringFormat(StringFormat.GenericTypographic){LineAlignment=StringAlignment.Center,Alignment=center?StringAlignment.Center:StringAlignment.Near,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
            g.DrawString(text.ToUpperInvariant(),font,brush,new RectangleF(0,0,width,height),fmt);
        g.Restore(state);
    }
    static void Plate(Graphics g,int x,int y,int w,int h,Color fill,Color edge){
        int cut=h/6;
        var pts=new[]{new Point(x+cut,y),new Point(x+w,y),new Point(x+w-cut,y+h),new Point(x,y+h)};
        using(var b=new SolidBrush(fill))g.FillPolygon(b,pts);
        using(var p=new Pen(edge,1.15f))g.DrawPolygon(p,pts);
    }
    void MenuTab(Graphics g,int x,int w,string title,Action action,bool active=false){
        bool over=Zone(g,x,10,w,47,action)||focus==zones.Count-1;
        if(active&&focus==0)Plate(g,x-3,14,w+6,39,Color.Transparent,Night);
        if(active||over)Plate(g,x,17,w,33,active?Night:Color.FromArgb(52,Night),Color.Transparent);
        Caps(g,title,x,19,w,33,active?24:22,active?Paper:Night,active,true);
    }
    void SmallControl(Graphics g,int x,string symbol,Action action){
        bool over=Zone(g,x,10,43,46,action)||focus==zones.Count-1;
        if(over)Plate(g,x,15,43,36,Color.FromArgb(48,Night),Color.Transparent);
        Glyph(g,symbol,x+13,25,17,Night);
    }
    void Cycle(int id,int direction){
        if(id==2){Toggle();return;}
        tier=profile.Tier;model=profile.ConsoleModel;
        if(id==0)model=model=="series-s"?"series-x":"series-s";
        else tier=(tier+direction+3)%3;
        Apply();
    }
    void Card(Graphics g,int id,string title,string value,Action choose){
        int x=49+355*id;
        float t=motion[id+2];
        Zone(g,x,548,252,73,choose);
        var state=g.Save();g.TranslateTransform(x,548-2*t);
        bool selected=focus==id+8||hot==id+8;
        Plate(g,0,0,349,73,Color.FromArgb(dark?200:232,Paper),Color.FromArgb(selected?250:115,Night));
        var icon=g.Save();g.TranslateTransform(33,20);g.ScaleTransform(1.22f,1.22f);
        ShortcutIcon(g,id,Night);g.Restore(icon);
        Caps(g,title,95,11,157,23,15,Muted);
        Caps(g,value,93,32,160,33,25,Night,true);
        for(int side=0;side<2;side++){
            int z=11+2*id+side, cx=270+side*31;
            bool hit=hot==z||focus==z;
            if(hit)Plate(g,cx-14,20,29,33,Night,Color.Transparent);
            int dir=side==0?-1:1;
            using(var pen=new Pen(hit?Paper:Night,2))g.DrawLines(pen,new[]{new Point(cx-dir*2,31),new Point(cx+dir*3,36),new Point(cx-dir*2,41)});
        }
        g.Restore(state);
    }
    void Home(Graphics g){
        g.DrawImage(scene,new Rectangle(0,0,1152,686));
        PaintKit.Rect(g,Color.FromArgb(dark?164:232,Paper),0,0,1152,67);
        PaintKit.Rect(g,Color.FromArgb(135,Night),0,66,1152,1);
        Logo(g,31,15,.83f,dark?Brushes.White:Brushes.Black);
        Label(g,"A I Z E N   V I",87,13,15,Night,true);
        Label(g,"L A U N C H E R",88,36,11,Night);
        MenuTab(g,233,98,"Play",()=>Go(0),true);
        MenuTab(g,349,118,"Settings",SettingsPage);
        MenuTab(g,485,90,"Files",()=>Go(2));
        MenuTab(g,592,93,"Tools",()=>Go(3));
        MenuTab(g,704,111,"Startup",()=>Go(4));
        MenuTab(g,839,106,"Discord",()=>Process.Start(new ProcessStartInfo("https://discord.gg/XrKPNMmcdT"){UseShellExecute=true}));
        Zone(g,105,456,285,58,Play);
        if(focus==6)Plate(g,101,452,293,66,Color.Transparent,Color.White);
        Zone(g,397,456,64,58,SettingsPage);
        int cy=456-(int)(motion[0]*3)+(down==6?3:0);
        Plate(g,105,cy,285,58,BlendInk(Color.White,Color.FromArgb(216,216,220),motion[0]),Color.White);
        g.FillPolygon(Brushes.Black,new[]{new Point(163,cy+16),new Point(163,cy+42),new Point(185,cy+29)});
        Caps(g,"Play game",203,cy+4,175,58,34,Color.Black,true);
        Plate(g,397,456,64,58,Color.FromArgb(focus==7?255:135+(int)(115*motion[1]),0,0,0),Color.White);
        if(focus==7)Plate(g,393,452,72,66,Color.Transparent,Color.White);
        Glyph(g,"\uE713",416,472,26,Color.White);
        Card(g,0,"Console profile",profile.Model,GraphicsPage);
        Card(g,1,"Graphics preset",Profile.Names[profile.Tier],GraphicsPage);
        Card(g,2,"On startup",always?"Dashboard":"Direct launch",()=>Go(4));
        for(int i=0;i<3;i++)for(int side=0;side<2;side++){
            int id=i,dir=side==0?-1:1;
            Zone(g,304+355*i+31*side,558,31,53,()=>Cycle(id,dir));
        }
        PaintKit.Rect(g,Paper,0,646,1152,40);
        PaintKit.Rect(g,Color.FromArgb(140,Night),34,645,1084,1);
        Glyph(g,ready?"\uE930":"\uE946",36,656,19,Night);
        Caps(g,message!=""?message:preview?"GTA VI  /  Preview":ready?"GTA VI  -  Ready to play":"GTA VI  -  Select game folder",70,646,820,39,15,Night);
        Caps(g,"Aizen VI   /   v"+buildVersion,958,646,122,39,15,Muted,false,true);
        Logo(g,1092,655,.49f,dark?Brushes.White:Brushes.Black);
        SmallControl(g,977,dark?"\uE706":"\uE708",ToggleTheme);
        SmallControl(g,1052,"\uE921",()=>WindowState=FormWindowState.Minimized);
        SmallControl(g,1096,"\uE8BB",Close);
    }
    void Tile(Graphics g,int x,int y,int w,int h,string icon,string title,string sub,Action action,bool selected=false,bool choice=false){
        bool over=Zone(g,x,y,w,h,action);
        Color text=selected?Paper:Night;
        Box(g,x,y,w,h,19,selected?Night:over?Raised:White,over?Muted:Line);
        Glyph(g,icon,x+22,y+20,23,text);
        Label(g,title,x+19,y+h-63,19,text,true);
        Label(g,sub,x+19,y+h-34,14,selected?Paper:Muted);
        if(choice){
            using(var pen=new Pen(selected?Paper:Muted,1.5f))g.DrawEllipse(pen,x+w-43,y+20,19,19);
            if(selected)using(var brush=new SolidBrush(Paper))g.FillEllipse(brush,x+w-39,y+24,11,11);
        }else Glyph(g,"\uE8A7",x+w-43,y+22,17,text);
    }
    void Panel(Graphics g){
        Header(g,88,new[]{"","Console & presets","Game files","Saves & tools","Startup"}[page],
           new[]{"","Choose a starting point for your graphics settings.","Manage your game installation.","Manage saved games and runtime components.","Choose what happens when you open AizenVI."}[page]);
        if(page==1){
            Tile(g,127,184,480,126,"\uE7FC","Series S","Lower GPU demand",()=>model="series-s",model=="series-s",true);
            Tile(g,625,184,480,126,"\uE7FC","Series X","More environmental detail",()=>model="series-x",model=="series-x",true);
            var p=new Profile{ConsoleModel=model,Tier=tier};
            for(int k=0;k<3;k++){
                int i=k;var sample=new Profile{ConsoleModel=model,Tier=i};
                Tile(g,127+332*i,330,314,138,new[]{"\uE945","\uE9D9","\uE7F4"}[i],Profile.Names[i],
                    sample.Distance(i)+"% draw distance   ·   "+sample.Density+"% crowd",()=>tier=i,tier==i,true);
            }
            Label(g,"Textures    "+p.Texture+"      /      Traffic    "+p.Density+"%      /      Upscaling    "+Profile.Names[tier],127,495,15,Muted);
            ButtonBox(g,"Apply preset",127,604,212,Apply,true);
        }else if(page==2){
            Label(g,"Installation folder",127,206,19,Night,true);
            Box(g,127,251,978,70,17,White,Line);Glyph(g,"\uE8B7",149,274,23,Muted);
            using(var font=new Font("Segoe UI",17,GraphicsUnit.Pixel))
            using(var brush=new SolidBrush(Night))
            using(var fmt=new StringFormat{Trimming=StringTrimming.EllipsisPath,FormatFlags=StringFormatFlags.NoWrap})
                g.DrawString(profile.Folder,font,brush,new RectangleF(191,273,887,34),fmt);
            Tile(g,127,362,314,142,"\uE8AC","Change folder","Select a different installation",Pick);
            Tile(g,459,362,314,142,"\uE8A7","Open folder","View files in Explorer",()=>Open(profile.Folder));
            Tile(g,791,362,314,142,"\uE73E","Check files","Verify the required game files",()=>Tell(preview&&profile.Folder=="Sample game folder"?"Select a real folder to verify files.":Profile.Find(profile.Folder)!=""?"Game files found.":"Game folder incomplete."));
        }else if(page==3){
            Tile(g,127,196,480,155,"\uE8B5","Import saves","Bring a save profile from another launcher",()=>{if(preview)Tell("Imports are disabled in preview.");else Extras.ImportDialog(this);});
            Tile(g,625,196,480,155,"\uE74E","Open saves","View your current save folder",()=>Open(Path.Combine(Extras.Home,@"data\7952987A\saves")));
            Tile(g,127,369,480,155,"\uE896","Runtimes","Manage graphics and system dependencies",()=>{if(preview)Tell("Installers are disabled in preview.");else Extras.Runtimes(this,dir);});
            Tile(g,625,369,480,155,"\uE9D9","Open logs","Inspect recent engine logs in Explorer",()=>Open(Path.Combine(Extras.Home,"logs")));
        }else{
            Tile(g,127,207,480,164,"\uE768","Direct launch","Go straight to the game",()=>{if(always)Toggle();},!always,true);
            Tile(g,625,207,480,164,"\uE80F","Dashboard","Review your settings before playing",()=>{if(!always)Toggle();},always,true);
            Label(g,"Startup shortcuts",126,418,18,Night,true);
            for(int i=0;i<2;i++){
                Box(g,128+463*i,463,62,34,10,White,Line);Center(g,i==0?"Ctrl":"Shift",128+463*i,463,62,34,14,Night);
                Label(g,i==0?"Open dashboard once":"Run setup again",202+463*i,468,15,Muted);
            }
            if(preview)Label(g,"Startup choices reset when the preview closes.",126,535,14,Muted);
        }
        PaintKit.Rect(g,Line,127,580,978,1);
        if(message!="")Label(g,message,127,616,15,Muted,true);
        ButtonBox(g,"Back to play",912,604,193,()=>Go(0));
    }
    protected override void OnPaint(PaintEventArgs e){
        zones.Clear();actions.Clear();tracks.Clear();scrollZone=-1;var g=e.Graphics;g.Clear(Paper);g.ScaleTransform(Width/1152f,Height/686f);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        AnimateHome();if(page==0){Home(g);FadeContent(g);return;}Navigation(g);
        if(page==5)DrawEditor(g);else Panel(g);
        FadeContent(g);ThemeButton(g);
        GlyphButton(g,1039,29,"\uE921",()=>WindowState=FormWindowState.Minimized);
        GlyphButton(g,1084,29,"\uE8BB",Close);
    }
#if PREVIEW
    public void Test(){
        using(var img=new Bitmap(Width,Height)){
            Action paint=()=>DrawToBitmap(img,ClientRectangle);
            Action<int> click=i=>{Do(i);paint();};
            Action<bool> check=ok=>{if(!ok)throw new Exception("Dashboard self-test failed");};
            paint();CapturePage(88);paint();CapturePage(336);paint();check(previousPage!=null);FinishFade();paint();img.Save("Home.png");check(Hit(new Point(240*Width/1152,485*Height/686))==6);click(10);check(page==4);click(8);click(11);check(profile.ConsoleModel=="series-x");click(12);click(14);click(13);click(16);check(always);click(15);check(!always);click(9);check(page==1);click(12);click(6);check(message.StartsWith("Preview"));
            testRoot=Path.Combine(Path.GetTempPath(),"AizenVI-check-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(testRoot);
            string path=Path.Combine(testRoot,"settings.ini");
            string local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),@"AizenVI\engine\home\data\7952987A\settings.ini");
            if(File.Exists(local))File.Copy(local,path);
            File.AppendAllText(path,"\r\n; keep this\r\n[custom]\r\nuntouched = 5 ; note\r\n");
            click(1);check(page==5&&editor.Options.Count==283);img.Save("Settings.png");
            ScrollTo(582);check(offset==6);ScrollTo(191);check(offset==0);
            int firstTrack=System.Linq.Enumerable.First(tracks.Keys);
            sliding=tracks[firstTrack];Slide(TrackX);check(editor.Current(sliding)==sliding.Values[0]);
            Slide(TrackX+TrackWidth);check(editor.Current(sliding)==sliding.Values[sliding.Values.Length-1]);sliding=null;editor.Changes.Clear();
            foreach(string group in System.Linq.Enumerable.Distinct(System.Linq.Enumerable.Select(editor.Options,o=>o.Group))){category=group;offset=0;paint();while(offset+Rows<Filtered().Length){ScrollOptions(Rows);paint();} }
            category="Display";offset=0;paint();
            category="Frames & latency";paint();img.Save("Latency.png");
            query.Text="reflex";check(Filtered().Length==1);query.Clear();
            foreach(var row in editor.Options)editor.Choose(row,row.Values[0]);
            editor.Save();
            foreach(var row in editor.Options)check(editor.Current(row)==row.Values[0]);
            check(GameSettings.Configured(path,"frame_generator"));
            check(File.ReadAllText(path).Contains("untouched = 5 ; note"));
            foreach(var row in editor.Options)editor.Choose(row,"default");
            editor.Save();
            foreach(var row in editor.Options)check(editor.Current(row)=="default");
            editor.Choose(editor.Options[0],editor.Options[0].Values[0]);
            check(!GameSettings.Configured(path,"frame_generator"));
            File.AppendAllText(path,"; edited externally\r\n");
            bool blocked=false;try{editor.Save();}catch(IOException){blocked=true;}
            check(blocked&&File.ReadAllText(path).Contains("edited externally"));editor.Read();
            click(6);img.Save("Graphics.png");
            for(int m=0;m<2;m++)for(int i=0;i<3;i++){
                click(8);click(6+m);click(8+i);click(11);
                check(profile.Tier==i&&profile.ConsoleModel==(m==0?"series-s":"series-x")&&page==0);
            }
            click(2);img.Save("Files.png");click(8);check(message.StartsWith("Select"));
            click(3);img.Save("Tools.png");click(6);check(message.Contains("disabled"));click(8);check(message.Contains("disabled"));
            click(4);img.Save("Startup.png");click(7);check(always);click(6);check(!always);click(8);check(page==0);
            themeFile=Path.Combine(testRoot,"theme-test.txt");
            foreach(var black in new[]{false,true}){
                Go(0);paint();if(dark!=black)click(zones.Count-3);
                check(dark==black&&ReadDark()==black&&query.ForeColor==Night&&query.BackColor==White);
                string prefix=black?"Dark":"Light";
                foreach(int tab in new[]{0,1,2,3,4,5}){
                    if(tab==1)GraphicsPage();else Go(tab);
                    paint();if(tab!=0)check(img.GetPixel(25,12).ToArgb()==Side.ToArgb());
                    img.Save(prefix+tab+".png");
                }
            }
            editor.Choose(editor.Options[0],editor.Options[0].Values[0]);
            click(zones.Count-3);check(!dark&&editor.Changes.Count==1);
            click(zones.Count-3);check(dark&&editor.Changes.Count==1);
            File.WriteAllText("test.txt","PASS: both themes, six pages each, persisted choice and unsaved edits, all 283 settings round trips, reset, search, external edit guard, home, preview play, all six profiles, game check, saves and runtime guards, startup modes.");
        }
    }
#endif
}
