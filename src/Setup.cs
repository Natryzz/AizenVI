using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.Text;
using System.Globalization;
using System.Text.RegularExpressions;

sealed class Profile {
    public string Folder="";
    public const string Game="game_scarlett_master.exe";
    public static string Find(string path){
        try {
            if(String.IsNullOrWhiteSpace(path))return "";
            path=Path.GetFullPath(path.Trim().Trim('"'));
            if(File.Exists(path))path=Path.GetDirectoryName(path);
            foreach(string d in new[]{path,Path.Combine(path,"game")})
                if(File.Exists(Path.Combine(d,Game)) && File.Exists(Path.Combine(d,"common.rpf")) && Directory.Exists(Path.Combine(d,"data")))return d;
        }catch(Exception){}
        return "";
    }
    public string ConsoleModel="series-s";
    public int Tier=1;
    public string Model {get{return ConsoleModel=="series-s"?"Series S":"Series X";}}
    public string Label {get{return Model+"  /  "+Names[Tier];}}
    public static readonly string[] Names={"Performance","Balanced","Quality"};
    // What a preset sets, and nothing else. Not the upscaler's maker, frame generation, the resolution or the language: those go by the PC and the player.
    // The first five belong to [picture], the others to [untested]. A Series S by itself has medium sun shadows, low lamp shadows, low reflections and all of its world.
    public static readonly string[] Keys={"upscaler_mode","texture_detail","draw_distance","crowd_density","traffic_density","directional_shadow_quality","local_shadow_quality","reflection_quality","volumetrics_quality"};
    const int PictureKeys=5;
    static readonly string[][] SeriesS={
        new[]{"performance","1 level down","40%","40%","40%","medium","low","low","low"},
        new[]{"balanced","1 level down","50%","40%","40%","high","high","medium","low"},
        new[]{"quality","full","100%","100%","100%","high","high","high","medium"}};
    static readonly string[][] SeriesX={
        new[]{"performance","1 level down","60%","50%","50%","medium","medium","medium","low"},
        new[]{"balanced","full","80%","75%","75%","high","high","high","medium"},
        new[]{"quality","full","100%","100%","100%","high","high","ultra","medium"}};
    public string[] Values(int i){return (ConsoleModel=="series-s"?SeriesS:SeriesX)[i];}
    public string About(int i){
        var v=Values(i);
        return new[]{"Most FPS. ","Good picture and good FPS. ","Best picture, for strong graphics cards. "}[i]+(v[1]=="full"?"Full textures":"Textures "+v[1])+", "+v[2]+" draw distance, "+v[3]+" crowd and traffic, "+v[5]+" sun shadows, "+v[7]+" reflections.";
    }
    public static Profile Load(string file){
        var p=new Profile();
        if(!File.Exists(file))return p;
        var a=File.ReadAllLines(file);
        if(a.Length==2 && (a[0]=="series-s"||a[0]=="series-x"||a[0]=="ultra")){
            if(a[0]=="series-x"){p.ConsoleModel=a[0];p.Tier=2;}
            if(a[0]=="ultra")p.Tier=0;
            p.Folder=Find(a[1]);
        }else if(a.Length==3 && (a[0]=="series-s"||a[0]=="series-x") && Array.IndexOf(Names,a[1])>=0){
            p.ConsoleModel=a[0];p.Tier=Array.IndexOf(Names,a[1]);p.Folder=Find(a[2]);
        }
        return p;
    }
    public void ApplyMode(string dir){ApplyTo(Path.Combine(Extras.Home,@"data\7952987A\settings.ini"));}
    public void ApplyTo(string file){
        bool exists=File.Exists(file);
        string ini=exists?File.ReadAllText(file,new UTF8Encoding(false,true)):"",before=ini;
        var values=Values(Tier);
        ini=Write(ini,"picture",0,PictureKeys,values);
        ini=Write(ini,"untested",PictureKeys,Keys.Length,values);
        if(ini==before)return;
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllText(tmp,ini,new UTF8Encoding(false));
        if(exists)File.Replace(tmp,file,null);else File.Move(tmp,file);
    }
    // Writes some keys of one section. Other lines, comments and sections stay as they are.
    static string Write(string ini,string section,int from,int to,string[] values){
        string nl=ini.Contains("\r\n")||ini.Length==0?"\r\n":"\n";
        var head=new Regex(@"(?im)^[ \t]*\["+section+@"\][^\n]*(?:\n|$)");
        var found=head.Match(ini);
        if(!found.Success){if(ini.Length>0&&!ini.EndsWith("\n"))ini+=nl;ini+="["+section+"]"+nl;}
        else if(!found.Value.EndsWith("\n"))ini+=nl;
        found=head.Match(ini);
        int start=found.Index+found.Length;
        var next=new Regex(@"(?m)^[ \t]*\[").Match(ini,start);
        string body=ini.Substring(start,(next.Success?next.Index:ini.Length)-start),updated=body;
        for(int i=from;i<to;i++){
            var key=new Regex(@"(?im)^([ \t]*"+Keys[i]+@"[ \t]*=[ \t]*)[^;#\r\n]*?(?=[ \t]*(?:[;#]|\r?$))");
            updated=key.IsMatch(updated)?key.Replace(updated,"${1}"+values[i],1):Keys[i]+" = "+values[i]+nl+updated;
        }
        return updated==body?ini:ini.Remove(start,body.Length).Insert(start,updated);
    }
    public void Save(string file){
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllLines(tmp,new[]{ConsoleModel,Names[Tier],Folder},new UTF8Encoding(false));
        if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
    }
}
sealed class ProgressInfo {
    public string Title="Checking files", Detail="Looking for prepared shaders and pipelines", Error="";
    public double Fraction=-1;
    public bool First,Busy; public volatile bool Started;
    public void Read(string line){
        if(String.IsNullOrEmpty(line))return;
        lock(this){
            if(line=="aizen first-list")First=true;
            if(line=="aizen starting"){Started=true;Busy=false;Title="Starting the game";Detail="Waiting for the game window";Fraction=-1;}
            if(line=="steps done"){Busy=false;Title="Finishing this stage";Detail="Checking the next step";Fraction=1;}
            if(line.StartsWith("failed: ")||line.StartsWith("Error:"))Error=line;
            if(!line.StartsWith("step "))return;
            var m=Regex.Match(line,@"^step (\d+) (\d+) (\S+) (\d+) (\d+)(?: (\d+) (\d+))?$");
            if(!m.Success)return;
            Busy=true;
            bool build=m.Groups[3].Value=="preload.step.build";
            Title=build?"Compiling pipelines":"Translating shaders";
            double n=double.Parse(m.Groups[4].Value,CultureInfo.InvariantCulture),total=double.Parse(m.Groups[5].Value,CultureInfo.InvariantCulture);
            Fraction=total>0?Math.Min(1,n/total):-1;
            Detail=m.Groups[7].Success?m.Groups[6].Value+" of "+m.Groups[7].Value+" pipelines":total>0?n.ToString("N0")+" of "+total.ToString("N0")+" work units":"Preparing this stage";
        }
    }
}
static class PaintKit {
    public static Color Hex(string hex){return ColorTranslator.FromHtml("#"+hex);}
    public static readonly Color Ink=Hex("F8F9FB"),Paper=Hex("141519"),Faint=Hex("555962"),Peach=Hex("18191D"),Pink=Hex("292B30");
    public static void Write(Graphics g,string text,int x,int y,int size,Color color,bool bold=false){
        using(var f=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(color))g.DrawString(text,f,b,x,y);
    }
    public static GraphicsPath Shape(int x,int y,int w,int h,int r){
        var p=new GraphicsPath();int d=r*2;
        p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
        p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
    }
    public static void Rect(Graphics g,Color c,int x,int y,int w,int h){using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,w,h);}
    public static Bitmap Header(Image photo){
        var bmp=new Bitmap(800,310,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(bmp)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.DrawImage(photo,new Rectangle(0,-54,800,450));
            using(var shade=new LinearGradientBrush(new Rectangle(0,0,355,310),Color.FromArgb(155,0,0,0),Color.Transparent,0f))g.FillRectangle(shade,0,0,355,310);
            // Ease into the panel colour once per decoded frame.
            const int fadeTop=183, fadeEnd=308;
            for(int y=fadeTop;y<310;y++){
                double t=Math.Min(1.0,(y-fadeTop)/(double)(fadeEnd-fadeTop));
                double opacity=t*t*t*(10+t*(-15+6*t));
                Rect(g,Color.FromArgb((int)Math.Round(255*opacity),Ink),0,y,800,1);
            }
            var tr=g.Save();g.TranslateTransform(41,29);g.ScaleTransform(.74f,.74f);
            g.FillPolygon(Brushes.White,new Point[]{new Point(0,16),new Point(14,2),new Point(41,2),new Point(12,31),new Point(2,31),new Point(23,10),new Point(18,10)});
            g.FillPolygon(Brushes.White,new Point[]{new Point(48,28),new Point(34,42),new Point(7,42),new Point(36,13),new Point(46,13),new Point(25,34),new Point(30,34)});g.Restore(tr);
            Write(g,"A I Z E N",85,30,20,Color.White,true);Write(g,"VI",177,30,20,Color.White,true);
        }
        return bmp;
    }
}
sealed class ActionTile : Button {
    public bool Active;
    public string Sub="";
    public int Kind;
    bool hover,down;
    float warmth;
    readonly Timer fade=new Timer{Interval=16};
    public ActionTile(){
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;DoubleBuffered=true;BackColor=PaintKit.Ink;
        fade.Tick+=delegate{
            warmth=Math.Min(1f,Math.Max(0f,warmth+(hover?.17f:-.17f)));
            if(warmth==0||warmth==1)fade.Stop();
            Invalidate();
        };
    }
    protected override void Dispose(bool d){if(d)fade.Dispose();base.Dispose(d);}
    protected override void OnMouseEnter(EventArgs e){hover=true;fade.Start();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hover=false;down=false;fade.Start();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){down=e.Button==MouseButtons.Left;Invalidate();base.OnMouseDown(e);}
    protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        bool card=Kind==2,cta=Kind==1,dark=cta||Active||Kind==3;
        g.Clear(Kind==3?Color.FromArgb(19,19,20):BackColor);
        if(down)g.TranslateTransform(0,1);
        int r=card?20:Kind==3?14:Math.Min(23,(Height-6)/2);
        Color fg=dark?Color.White:PaintKit.Paper;
        int k=(int)(warmth*18);
        using(var shape=PaintKit.Shape(2,2,Width-5,Height-6,r)){
            using(var b=new LinearGradientBrush(ClientRectangle,dark?Color.FromArgb(51+k,52+k,58+k):Color.White,dark?Color.FromArgb(13+k,14+k,18+k):Color.FromArgb(251-k,252-k,254-k),75f))g.FillPath(b,shape);
            using(var pen=new Pen(dark?Color.FromArgb(35,36,39):Color.FromArgb(210-k*4,212-k*4,218-k*4)))g.DrawPath(pen,shape);
            if(Focused&&ShowFocusCues)using(var pen=new Pen(dark?Color.White:Color.Black,2){DashStyle=DashStyle.Dot})g.DrawPath(pen,shape);
        }
        if(card){
            PaintKit.Write(g,Text,17,16,18,fg,true);PaintKit.Write(g,Sub,18,48,14,Active?PaintKit.Hex("D8DAE0"):PaintKit.Faint);
            int cx=Width-42;
            if(Active){
                g.FillEllipse(Brushes.White,cx,19,21,21);
                using(var pen=new Pen(Color.Black,2){LineJoin=LineJoin.Round})g.DrawLines(pen,new[]{new Point(cx+5,29),new Point(cx+9,33),new Point(cx+16,26)});
            }else using(var pen=new Pen(PaintKit.Hex("B1B5BD"),1.5f))g.DrawEllipse(pen,cx,19,20,20);
        }else if(Kind==3){
            using(var pen=new Pen(fg,1.6f)){g.DrawLine(pen,12,12,22,22);g.DrawLine(pen,12,22,22,12);}
        }else if(cta){
            PaintKit.Write(g,Text,21,14,16,fg,true);
            int x=Width-44;
            g.FillEllipse(Brushes.White,x,8,35,35);
            if(Text.StartsWith("Prepare"))g.FillPolygon(Brushes.Black,new[]{new Point(x+14,18),new Point(x+14,33),new Point(x+26,25)});
            else using(var pen=new Pen(Color.Black,2){LineJoin=LineJoin.Round}){
                x+=(int)(warmth*2);g.DrawLine(pen,x+9,25,x+24,25);
                g.DrawLines(pen,new[]{new Point(x+18,19),new Point(x+24,25),new Point(x+18,31)});
            }
        }else{
            using(var f=new Font("Segoe UI",15,FontStyle.Bold,GraphicsUnit.Pixel))
            TextRenderer.DrawText(g,Text,f,ClientRectangle,Enabled?fg:Color.Gray,TextFormatFlags.NoPrefix|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        }
    }
}
sealed class Setup:Form{
    readonly Profile p;readonly ProgressInfo info;readonly Process child;readonly string dir;
    readonly Timer timer=new Timer{Interval=100};
    readonly Stopwatch clock=Stopwatch.StartNew();
    const int Offset=108;
    readonly Timer animation=new Timer{Interval=32};
    readonly Bitmap[] images=LoadBanner();
    static Bitmap[] LoadBanner(){
        using(var stream=typeof(PaintKit).Assembly.GetManifestResourceStream("Skyline.gif"))
        using(var gif=Image.FromStream(stream)){
            var dim=System.Drawing.Imaging.FrameDimension.Time;
            int count=SystemInformation.UIEffectsEnabled?gif.GetFrameCount(dim):1;
            var frames=new Bitmap[count];
            for(int i=0;i<count;i++){
                gif.SelectActiveFrame(dim,i);
                frames[i]=PaintKit.Header(gif);
            }
            return frames;
        }
    }
    static readonly Stopwatch timeline=Stopwatch.StartNew();
    void DrawBanner(Graphics g){
        if(!g.IsVisible(0,0,800,310))return;
        double phase=timeline.Elapsed.TotalSeconds*Math.PI/3.5;
        double pos=(images.Length-1)*(.5-.5*Math.Cos(phase));
        int index=(int)pos;
        g.DrawImageUnscaled(images[index],0,0);
        if(index+1<images.Length){
            using(var fx=new System.Drawing.Imaging.ImageAttributes()){
                var matrix=new System.Drawing.Imaging.ColorMatrix();
                matrix.Matrix33=(float)(pos-index);fx.SetColorMatrix(matrix);
                g.DrawImage(images[index+1],new Rectangle(0,0,800,310),0,0,800,310,GraphicsUnit.Pixel,fx);
            }
        }
    }
    readonly TextBox path=new TextBox();
    readonly ActionTile go=new ActionTile(),pick=new ActionTile(),u=new ActionTile(),s=new ActionTile(),x=new ActionTile(),close=new ActionTile(),mini=new ActionTile();
    string warning="";bool cancelled;
    public bool Cancelled{get{return cancelled;}}
    void Add(ActionTile a,string text,int kind,int left,int top,int w,int h){
        a.Text=text;a.AccessibleName=text;a.Kind=kind;a.SetBounds(left,top+(kind==3?0:Offset),w,h);Controls.Add(a);
    }
    readonly ActionTile back=new ActionTile(),import=new ActionTile(),runtimes=new ActionTile();
    int page;
    readonly Timer motion=new Timer{Interval=15};
    readonly Stopwatch elapsed=new Stopwatch();
    Bitmap frame;
    Bitmap previous;
    int previousPage;
    const int Duration=340;
    static float Smooth(double t){
        t=Math.Max(0,Math.Min(1,t));return (float)(t*t*(3-2*t));
    }
    void Blend(Graphics g,Bitmap layer,int top,int bottom,float alpha){
        if(layer==null||alpha<=0)return;
        var area=new Rectangle(0,top,Width,bottom-top);
        using(var fx=new System.Drawing.Imaging.ImageAttributes()){
            var matrix=new System.Drawing.Imaging.ColorMatrix();matrix.Matrix33=alpha;fx.SetColorMatrix(matrix);
            g.DrawImage(layer,area,0,top,Width,area.Height,GraphicsUnit.Pixel,fx);
        }
    }
    void Dissolve(Graphics g,int top,int bottom,double time){
        Blend(g,previous,top,bottom,1-Smooth(time/132));
        Blend(g,frame,top,bottom,Smooth((time-72)/192));
    }
    void PaintTransition(Graphics g){
        double ms=elapsed.Elapsed.TotalMilliseconds;
        float completed=previousPage+1+(page-previousPage)*Smooth(ms/Duration);
        for(int i=0;i<4;i++){
            using(var bar=PaintKit.Shape(40+i*182,327,174,4,2)){
                using(var fill=new SolidBrush(PaintKit.Hex("DCDDE1")))g.FillPath(fill,bar);
                var state=g.Save();
                g.SetClip(new RectangleF(40+i*182,326,174*Math.Max(0,Math.Min(1,completed-i)),6),CombineMode.Intersect);
                using(var fill=new SolidBrush(PaintKit.Paper))g.FillPath(fill,bar);
                g.Restore(state);
            }
        }
        Dissolve(g,340,407,ms);
        Dissolve(g,407,516,ms-42);
        if(previous==null)Blend(g,frame,516,Height,Smooth((ms-72)/240));
        else{
            Blend(g,previous,516,Height,1);
            Blend(g,frame,516,Height,Smooth(ms/Duration));
        }
    }
    bool preview;
    void Choose(int index){
        if(page==2)p.ConsoleModel=index==0?"series-s":"series-x";
        else p.Tier=index;
        var cards=new[]{u,s,x};
        for(int i=0;i<cards.Length;i++){
            var card=cards[i];
            card.Active=i==index;
            card.AccessibleName=card.Text+", "+card.Sub+(card.Active?", selected":"");
            card.Invalidate();
        }
        Invalidate();
    }
    void LayoutPage(int n){
        dashboardChoice.Visible=n==3;go.Visible=true;page=n;warning="";
        path.Visible=pick.Visible=n==1;
        back.Visible=n>0;import.Visible=runtimes.Visible=n==0;
        u.Visible=s.Visible=n>=2;x.Visible=n==3;
        go.Text=n==0?"Get started":n==3?"Prepare & play":"Continue";
        go.AccessibleName=go.Text;
        if(n==2){
            u.SetBounds(40,305+Offset,354,90);s.SetBounds(406,305+Offset,354,90);
            u.Text="Series S";s.Text="Series X";
            u.Sub="Lighter on the GPU";s.Sub="Richer environments";
            Choose(p.ConsoleModel=="series-s"?0:1);
        }
        if(n==3){
            var cards=new[]{u,s,x};
            for(int i=0;i<3;i++){
                cards[i].SetBounds(40+244*i,305+Offset,232,90);cards[i].Text=Profile.Names[i];
                cards[i].Sub=new[]{"50","58","67"}[i]+"% scale  /  "+p.Values(i)[2]+" draw";
            }
            Choose(p.Tier);
        }
        ActiveControl=n==1?(Control)path:go;
        path.DeselectAll();Invalidate();
    }
    // Composite the incoming page offscreen so native input controls move with the artwork.
    void Navigate(int n){
        if(frame!=null)return;
        previousPage=n==page?-1:page;
        if(previousPage>=0&&!preview&&SystemInformation.UIEffectsEnabled){
            previous=new Bitmap(Width,Height);
            DrawToBitmap(previous,ClientRectangle);
        }
        LayoutPage(n);
        if(preview||!SystemInformation.UIEffectsEnabled)return;
        var bitmap=new Bitmap(Width,Height);
        DrawToBitmap(bitmap,ClientRectangle);
        frame=bitmap;
        foreach(Control c in Controls)if(c!=close)c.Visible=false;
        elapsed.Restart();motion.Start();Invalidate();
    }
    void FinishMotion(){
        motion.Stop();if(previous!=null){previous.Dispose();previous=null;}frame.Dispose();frame=null;LayoutPage(page);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(info==null&&frame==null){
            if(key==(Keys.Alt|Keys.Left)&&page>0){Navigate(page-1);return true;}
            if(page>=2&&(key==Keys.Left||key==Keys.Right)){
                int count=page==2?2:3;
                int current=page==2?(u.Active?0:1):p.Tier;
                int target=(current+(key==Keys.Left?-1:1)+count)%count;
                Choose(target);new[]{u,s,x}[target].Focus();return true;
            }
            if(page>=2&&key==Keys.Enter&&!back.Focused&&!close.Focused){Advance();return true;}
        }
        return base.ProcessCmdKey(ref msg,key);
    }
    void SupportDrop(Control target){
        target.AllowDrop=true;
        target.DragEnter+=delegate(object sender,DragEventArgs args){
            if(page==1&&frame==null&&args.Data.GetDataPresent(DataFormats.FileDrop))args.Effect=DragDropEffects.Copy;
        };
        target.DragDrop+=delegate(object sender,DragEventArgs args){
            if(page!=1||frame!=null)return;
            var files=args.Data.GetData(DataFormats.FileDrop) as string[];
            if(files==null||files.Length!=1){warning="Drop one game folder at a time.";Invalidate();return;}
            string found=Profile.Find(files[0]);path.Text=found==""?files[0]:found;
            warning=found==""?"Game files not found. Try the folder containing common.rpf.":"";
            verified=found!="";Invalidate();
        };
    }
    readonly CheckBox dashboardChoice=new CheckBox();
    public bool ShowDashboard {get{return dashboardChoice.Checked;}}
    bool verified;
    void Advance(){
        if(frame!=null)return;
        if(page==1){
            string found=Profile.Find(path.Text);
            if(found==""){warning="Choose the folder with common.rpf, the game executable and data.";Invalidate();path.Focus();return;}
            p.Folder=found;path.Text=found;
        }
        if(page<3){Navigate(page+1);return;}
        DialogResult=DialogResult.OK;Close();
    }
    public Setup(Profile profile,ProgressInfo data,Process proc,string folder){
        p=profile;dir=folder;info=data;child=proc;Text="AizenVI";BackColor=PaintKit.Ink;DoubleBuffered=true;
        AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(800,Offset+(info==null?508:418));
        animation.Tick+=delegate{if(WindowState!=FormWindowState.Minimized)Invalidate(new Rectangle(0,0,800,310));};
        Shown+=delegate{
            if(preview)return;
            if(images.Length>1)animation.Start();
            if(info!=null){
                // Raise preparation once, and release the topmost flag immediately.
                TopMost=true;
                try{BringToFront();Activate();}
                finally{TopMost=false;}
            }
        };
        using(var outline=PaintKit.Shape(0,0,Width,Height,26))Region=new Region(outline);
        if(info==null){
            path.SetBounds(91,334+Offset,519,24);path.BackColor=Color.White;path.ForeColor=PaintKit.Paper;path.BorderStyle=BorderStyle.None;
            path.Font=new Font("Segoe UI",15,FontStyle.Regular,GraphicsUnit.Pixel);path.Text=p.Folder;path.AccessibleName="Game folder";Controls.Add(path);
            SupportDrop(this);SupportDrop(path);SupportDrop(pick);
            path.TextChanged+=delegate{warning="";verified=false;Invalidate();};
            path.Enter+=delegate{Invalidate();};path.Leave+=delegate{Invalidate();};
            Add(pick,"Browse",0,638,318,122,55);
            Add(u,"",2,40,305+Offset,232,90);Add(s,"",2,284,305+Offset,232,90);Add(x,"",2,528,305+Offset,232,90);
            u.Click+=delegate{Choose(0);};s.Click+=delegate{Choose(1);};x.Click+=delegate{Choose(2);};
            Add(import,"Import saves",0,40,428,153,52);Add(runtimes,"Runtimes",0,202,428,132,52);
            import.Click+=delegate{Extras.ImportDialog(this);};runtimes.Click+=delegate{Extras.Runtimes(this,dir);};
            Add(back,"\u2190    Back",0,40,428,122,52);
            dashboardChoice.SetBounds(192,440+Offset,324,28);
            dashboardChoice.Text="Show dashboard on future launches";
            dashboardChoice.Checked=Dashboard.EnabledOnLaunch;
            dashboardChoice.ForeColor=PaintKit.Paper;
            dashboardChoice.Font=new Font("Segoe UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
            Controls.Add(dashboardChoice);
            Add(go,"Continue",1,535,428,225,52);Add(close,"Close",3,747,16,35,35);
            using(var circle=new GraphicsPath()){circle.AddEllipse(1,1,33,33);close.Region=new Region(circle);}
            back.Click+=delegate{if(page>0)Navigate(page-1);};
            go.Click+=delegate{Advance();};
            motion.Tick+=delegate{if(elapsed.ElapsedMilliseconds>=Duration)FinishMotion();else Invalidate();};
            LayoutPage(0);
            Shown+=delegate{if(!preview)Navigate(0);};
            pick.Click+=delegate{using(var f=new FolderBrowserDialog{Description="Select the game folder or its parent",ShowNewFolderButton=false}){
                if(Directory.Exists(path.Text))f.SelectedPath=path.Text;
                if(f.ShowDialog(this)==DialogResult.OK){path.Text=f.SelectedPath;verified=Profile.Find(path.Text)!="";warning=verified?"":"Game files not found in this folder.";Invalidate();}
            }};
            close.Click+=delegate{Close();};CancelButton=close;AcceptButton=go;
        }else{
            Add(mini,"Minimize",0,492,341,130,46);Add(go,"Cancel",0,632,341,128,46);
            mini.Click+=delegate{WindowState=FormWindowState.Minimized;};go.Click+=delegate{CancelBuild();};
            go.Enabled=info.Busy;
            timer.Tick+=delegate{
                if(child!=null&&(info.Started||Play.ready||child.HasExited)){timer.Stop();Close();return;}
                lock(info)go.Enabled=info.Busy&&!cancelled;
                Invalidate(new Rectangle(25,202+Offset,742,221));
            };timer.Start();
        }
    }
    void CancelBuild(){
        lock(info){
            if(!info.Busy||cancelled)return;
            try{File.WriteAllText(Path.Combine(dir,@"native\preload.quit"),"");cancelled=true;go.Enabled=false;}
            catch(Exception e){MessageBox.Show(e.Message,"AizenVI");}
        }
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        if(child!=null&&!child.HasExited&&!info.Started&&!Play.ready&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;WindowState=FormWindowState.Minimized;}
        base.OnFormClosing(e);
    }
    protected override void Dispose(bool d){if(d){motion.Dispose();if(previous!=null)previous.Dispose();if(frame!=null)frame.Dispose();timer.Dispose();animation.Dispose();foreach(var img in images)img.Dispose();}base.Dispose(d);}
    Point anchor;bool dragging;
    protected override void OnMouseDown(MouseEventArgs e){dragging=true;anchor=e.Location;}
    protected override void OnMouseMove(MouseEventArgs e){if(dragging&&e.Button==MouseButtons.Left)Location=new Point(Left+e.X-anchor.X,Top+e.Y-anchor.Y);}
    protected override void OnMouseUp(MouseEventArgs e){dragging=false;}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;DrawBanner(g);
        var text=PaintKit.Paper;var hint=PaintKit.Faint;
        if(frame!=null){PaintTransition(g);return;}
        g.TranslateTransform(0,Offset);
        if(info==null){
            string[] titles={"Welcome to AizenVI","Where is your game?","Choose a console profile","Choose a graphics preset"};
            for(int i=0;i<4;i++)using(var bar=PaintKit.Shape(40+i*182,219,174,4,2))using(var fill=new SolidBrush(i<=page?text:PaintKit.Hex("DCDDE1")))g.FillPath(fill,bar);
            PaintKit.Write(g,titles[page],37,241,31,text,true);
            if(page==0){
                string[] steps={"Game folder","Console profile","Graphics preset"};
                for(int i=0;i<3;i++){
                    int pos=40+i*246;
                    var state=g.Save();g.TranslateTransform(pos,325);
                    using(var bg=PaintKit.Shape(0,0,48,48,15))
                    using(var fill=new SolidBrush(PaintKit.Hex("E8EAF0")))g.FillPath(fill,bg);
                    using(var pen=new Pen(text,1.8f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round}){
                        if(i==0){
                            g.DrawPolygon(pen,new[]{new Point(12,15),new Point(21,15),new Point(24,18),new Point(36,18),new Point(36,33),new Point(12,33)});
                            g.DrawLine(pen,12,21,36,21);
                        }else if(i==1){
                            using(var monitor=PaintKit.Shape(12,14,24,17,3))g.DrawPath(pen,monitor);
                            g.DrawLine(pen,24,31,24,35);g.DrawLine(pen,18,35,30,35);
                        }else for(int j=0;j<3;j++){
                            int y=16+j*8,x=j==1?29:18;
                            g.DrawLine(pen,13,y,x-3,y);g.DrawLine(pen,x+3,y,35,y);g.DrawEllipse(pen,x-2.5f,y-2.5f,5,5);
                        }
                    }
                    PaintKit.Write(g,steps[i],59,12,16,text,true);
                    g.Restore(state);
                }
            }else if(page==1){
                using(var q=PaintKit.Shape(41,319,584,52,20)){
                    g.FillPath(Brushes.White,q);
                    using(var pen=new Pen(path.Focused?text:PaintKit.Hex("CCCDD1")))g.DrawPath(pen,q);
                }
                using(var pen=new Pen(text,1.8f))g.DrawPolygon(pen,new Point[]{new Point(59,337),new Point(67,337),new Point(70,340),new Point(80,340),new Point(80,354),new Point(59,354)});
                PaintKit.Write(g,verified?"Game files found":warning,39,377,14,verified?text:PaintKit.Hex("982828"),true);
            }
            PaintKit.Rect(g,PaintKit.Hex("DDDEE2"),40,410,720,1);
        }else lock(info){
            PaintKit.Write(g,cancelled?"Stopping preparation":info.Title,38,213,25,text,true);
            PaintKit.Write(g,info.Detail,39,256,15,hint);
            PaintKit.Write(g,info.Fraction<0?"":Math.Floor(100*info.Fraction)+"%",686,217,20,PaintKit.Peach,true);
            PaintKit.Rect(g,PaintKit.Hex("DADCE1"),40,298,720,7);
            int left=40,width=(int)(720*info.Fraction);
            if(info.Fraction<0){left+=(int)(280+280*Math.Sin(clock.ElapsedMilliseconds*.0018));width=160;}
            using(var b=new LinearGradientBrush(new Rectangle(40,298,720,7),PaintKit.Peach,PaintKit.Pink,0f))g.FillRectangle(b,left,298,width,7);
            PaintKit.Write(g,clock.Elapsed.ToString(@"hh\:mm\:ss")+"   /   "+p.Label,39,353,14,text,true);
        }
        g.ResetTransform();using(var pen=new Pen(PaintKit.Hex("38393D")))using(var edge=PaintKit.Shape(0,0,799,Height-1,26))g.DrawPath(pen,edge);
    }
    public void Snapshot(string file,int n){
        ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new Point(-5000,-5000);Opacity=0;preview=true;Show();
        if(info==null){LayoutPage(n);ActiveControl=null;path.DeselectAll();}
        Update();using(var b=new Bitmap(Width,Height)){DrawToBitmap(b,ClientRectangle);using(var mask=Graphics.FromImage(b)){mask.CompositingMode=CompositingMode.SourceCopy;mask.ExcludeClip(Region);mask.FillRectangle(Brushes.Transparent,ClientRectangle);}b.Save(file,System.Drawing.Imaging.ImageFormat.Png);}
    }
}