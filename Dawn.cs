using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Text.RegularExpressions;

sealed partial class Dashboard {
    bool changedOnly;
    string inspected="";
    int sampled, budget;
    string when="";
    Color Ember {get{return vice?PaintKit.Hex("FF91BA"):dark?PaintKit.Hex("FFFFFF"):PaintKit.Hex("111114");}}
    Color Coal {get{return PaintKit.Hex("111111");}}
    void LastRun(){
        try{
            var folder=Path.Combine(Extras.Home,"logs");
            if(!Directory.Exists(folder)&&preview)folder=Path.Combine(RuntimeHome.Local,"home","logs");
            if(!Directory.Exists(folder))return;
            var file=new DirectoryInfo(folder).GetFiles("*-native.log").OrderByDescending(x=>x.LastWriteTimeUtc).FirstOrDefault();
            if(file==null)return;
            using(var f=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                f.Position=Math.Max(0,f.Length-131072);
                using(var r=new StreamReader(f)){
                    var matches=Regex.Matches(r.ReadToEnd(),@"(\d+) of (\d+) MiB on the card");
                    if(matches.Count>0){
                        var item=matches[matches.Count-1];
                        sampled=int.Parse(item.Groups[1].Value);budget=int.Parse(item.Groups[2].Value);
                        when=file.LastWriteTime.ToString("dd MMM  HH:mm");
                    }
                }
            }
        }catch(Exception){sampled=budget=0;}
    }
    void Fit(Graphics g,string text,int x,int y,int w,int h,int size,Color color,bool bold=false,bool italic=false,bool center=false,bool wrap=false){
        using(var font=new Font("Segoe UI",size,(bold?FontStyle.Bold:FontStyle.Regular)|(italic?FontStyle.Italic:FontStyle.Regular),GraphicsUnit.Pixel))
        using(var ink=new SolidBrush(color))
        using(var fmt=new StringFormat{Trimming=StringTrimming.EllipsisCharacter,FormatFlags=wrap?0:StringFormatFlags.NoWrap,LineAlignment=StringAlignment.Center,Alignment=center?StringAlignment.Center:StringAlignment.Near})
            g.DrawString(text,font,ink,new RectangleF(x,y,w,h),fmt);
    }
    void Flame(Graphics g,int x,int y,int w,int h,bool hover){
        var points=new[]{new Point(x+7,y),new Point(x+w,y),new Point(x+w-7,y+h),new Point(x,y+h)};
        using(var b=new LinearGradientBrush(new Rectangle(x,y,w,h),PaintKit.Hex(hover?"EAEAEA":"FFFFFF"),PaintKit.Hex(hover?"DDDDDD":"EEEEEE"),90f))g.FillPolygon(b,points);
    }
    void NavItem(Graphics g,string name,int x,int w,bool active,Action act){
        bool over=Zone(g,x,33,w,39,act);
        if(active)Flame(g,x,33,w,39,over);
        Fit(g,name,x,32,w,39,17,active?Coal:over?Night:Muted,true,true,true);
    }
    void LinkButton(Graphics g,int x,string symbol,Action act,string tip){
        bool h=Zone(g,x,34,36,36,act);
        Box(g,x,34,36,36,7,h?Line:White,Line);
        Glyph(g,symbol,x+9,43,17,h?Ember:Night);
        if(h)Fit(g,tip,786,4,220,23,13,Muted,false,false,true);
    }
    void DrawTop(Graphics g){
        using(var b=new SolidBrush(Ember))Logo(g,35,36,.73f,b);
        Fit(g,"AIZENVI",80,30,130,42,23,Night,true,true);
        NavItem(g,"SETTINGS",211,136,page==5||page==1||page==0,SettingsPage);
        NavItem(g,"SAVES",351,99,page==3,()=>Go(3));
        NavItem(g,"MODS",454,96,page==2,()=>Go(2));
        NavItem(g,"SYSTEM",554,112,page==4,()=>Go(4));
        LinkButton(g,991,"\uE774",()=>Process.Start(new ProcessStartInfo("https://github.com/Natryzz/AizenVI"){UseShellExecute=true}),"GitHub");
        LinkButton(g,1035,"\uE8F2",()=>Process.Start(new ProcessStartInfo("https://discord.gg/XrKPNMmcdT"){UseShellExecute=true}),"Join Discord");
        LinkButton(g,1079,dark?"\uE706":"\uE708",ToggleTheme,vice?"Black theme":dark?"White theme":"Vice Sunset theme");
        if(Zone(g,1026,0,38,28,()=>WindowState=FormWindowState.Minimized))PaintKit.Rect(g,Line,1026,0,38,28);
        Glyph(g,"\uE921",1039,7,12,Muted);
        if(Zone(g,1065,0,38,28,Maximize))PaintKit.Rect(g,Line,1065,0,38,28);
        Glyph(g,WindowState==FormWindowState.Maximized?"\uE923":"\uE922",1078,7,12,Muted);
        if(Zone(g,1104,0,48,28,Close))PaintKit.Rect(g,Color.Firebrick,1104,0,48,28);
        Glyph(g,"\uE8BB",1121,7,12,Night);
    }
    void Maximize(){
        MaximizedBounds=Screen.FromControl(this).WorkingArea;
        WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;
    }
    protected override void OnResize(EventArgs e){
        base.OnResize(e);if(Width<100||Height<100||WindowState==FormWindowState.Minimized)return;
        if(query!=null)query.SetBounds(757*Width/1152,99*Height/686,156*Width/1152,22*Height/686);
        if(IsHandleCreated){using(var p=PaintKit.Shape(0,0,Width,Height,WindowState==FormWindowState.Maximized?1:10))Region=new Region(p);}
        Invalidate();
    }
    void NavigateSettings(){
        if(page==5)return;
        SettingsPage();
    }
    void SafeLaunch(){
        if(page==1&&(model!=profile.ConsoleModel||tier!=profile.Tier)){Tell("Apply your preset or cancel before playing.");return;}
        if(editor!=null&&editor.Changes.Count>0){SaveOptions();if(editor.Changes.Count!=0)return;}
        Play();
    }
    void MoreLaunch(){
        var m=new ContextMenuStrip();
        m.Items.Add("Prepare & play",null,(s,e)=>SafeLaunch());
        m.Items.Add("Console & presets",null,(s,e)=>GraphicsPage());
        m.Items.Add("Launch options",null,(s,e)=>Go(4));
        m.Items.Add("Mods",null,(s,e)=>Go(2));
        m.Closed+=delegate{if(IsHandleCreated)BeginInvoke(new Action(m.Dispose));};
        m.Show(this,new Point(1108*Width/1152,617*Height/686),ToolStripDropDownDirection.AboveLeft);
    }
    void Footer(Graphics g){
        PaintKit.Rect(g,Line,35,602,1080,1);
        bool version=Zone(g,35,617,134,51,()=>Process.Start(new ProcessStartInfo("https://github.com/Natryzz/AizenVI/releases"){UseShellExecute=true}));
        Fit(g,"v"+Application.ProductVersion,35,618,130,26,15,version?Ember:Night,true);
        Fit(g,"View releases",35,643,130,21,12,Muted);
        int n=editor==null?0:editor.Changes.Count;
        Fit(g,message!=""?message:n>0?n+" pending changes":preview?"Preview mode":ready?"Ready to play":"Choose your game folder",178,616,490,28,15,Night,true);
        Fit(g,profile.Label+"    /    "+(always?"Dashboard":"Direct launch"),178,644,485,20,13,Muted);
        if(page==5){
            Cmd(g,n==0?"Reload":"Discard",657,623,102,37,()=>{if(DiscardChanges()){editor.Read();changedOnly=false;Tell("Reloaded.");}});
            Cmd(g,"Save changes",768,623,134,37,SaveOptions);
        }
        bool over=Zone(g,925,619,143,46,SafeLaunch);
        Flame(g,920,619,152,46,over);Glyph(g,"\uE768",946,633,18,Coal);Fit(g,"PLAY",968,618,83,46,20,Coal,true,true,true);
        bool more=Zone(g,1072,619,43,46,MoreLaunch);
        Flame(g,1068,619,50,46,more);Glyph(g,"\uE70E",1085,635,15,Coal);
    }
    void Cmd(Graphics g,string text,int x,int y,int w,int h,Action a,bool chosen=false){
        bool hover=Zone(g,x,y,w,h,a);
        Box(g,x,y,w,h,7,chosen?Ember:hover?Raised:White,hover?Ember:Line);
        Fit(g,text,x+4,y-1,w-8,h,14,chosen?Paper:Night,true,false,true);
    }
    void Row(Graphics g,int y,string title,string sub,string action,Action act,bool picked=false){
        PaintKit.Rect(g,Line,36,y,1078,1);
        Fit(g,title,47,y+12,775,28,17,picked?Ember:Night,true);
        Fit(g,sub,47,y+41,770,23,14,Muted);
        Cmd(g,action,917,y+20,184,36,act,picked);
    }
    void Section(Graphics g,string heading,string sub){
        PaintKit.Rect(g,Line,35,89,1080,1);
        Fit(g,heading,33,105,990,39,25,Night,true);
        Fit(g,sub,34,146,1055,28,15,Muted);
    }
    void Other(Graphics g){
        if(page==0){
            Section(g,"Set up AizenVI","Choose your game folder and check the components before playing.");
            Row(g,194,"1    Game folder",ready?profile.Folder:"Select the folder containing common.rpf","Choose folder",Pick);
            Row(g,272,"2    AizenVI engine",File.Exists(Path.Combine(dir,"suspect-native.exe"))?"Installed":"Check installation","Open folder",()=>Open(dir));
            Row(g,350,"3    Import saves","Optional","Import",Import);
            Row(g,428,"4    Shader preparation","Prepared automatically before play","View logs",Logs);
            Row(g,506,"5    Console & graphics",profile.Label,"Choose preset",GraphicsPage);
            Cmd(g,"Runtimes",760,448,145,36,()=>{if(preview)Tell("Preview only");else Extras.Runtimes(this,dir);});
        }else if(page==1){
            Section(g,"Console & presets","Selecting a preset replaces its graphics options when you apply it.");
            for(int k=0;k<2;k++){int i=k;string key=i==0?"series-s":"series-x";Cmd(g,i==0?"Series S":"Series X",36+i*187,203,175,47,()=>model=key,model==key);}
            for(int k=0;k<3;k++){int i=k;var sample=new Profile{ConsoleModel=model,Tier=i};Row(g,278+76*i,Profile.Names[i],sample.Values(i)[2]+" draw distance   /   "+sample.Values(i)[3]+" crowd   /   "+(sample.Values(i)[1]=="full"?"full textures":"textures "+sample.Values(i)[1]),tier==i?"Selected":"Select",()=>tier=i,tier==i);}
            Cmd(g,"Cancel",798,535,120,42,NavigateSettings);
            Cmd(g,"Apply preset",928,535,185,42,Apply,true);
        }else if(page==2){
            Section(g,"Mods","Manage local modifications and installed content.");
            Row(g,195,"Mods folder",Path.Combine(Extras.Home,"mods"),"Open folder",()=>{if(!preview)Directory.CreateDirectory(Path.Combine(Extras.Home,"mods"));Open(Path.Combine(Extras.Home,"mods"));});
            for(int k=0;k<3;k++){int i=k;Row(g,273+78*i,DriveProfile.Labels[i],i==2?"Uses the game weather cycle.":"Requires the corresponding installed content.",driveChoices[i]?"Enabled":"Disabled",()=>PickDrive(i),driveChoices[i]);}
        }else if(page==3){
            Section(g,"Saves","Manage your local AizenVI saves.");
            Row(g,195,"Import saves","Choose a save from another launcher.","Import",Import);
            Row(g,273,"Active save folder",Path.Combine(Extras.Home,@"data\7952987A\saves"),"Open saves",()=>Open(Path.Combine(Extras.Home,@"data\7952987A\saves")));
        }else{
            Section(g,"System","Installation, launch preferences and diagnostics.");
            Row(g,181,"Game folder",profile.Folder,"Change folder",Pick);
            Row(g,259,"Startup",always?"Show the dashboard before playing.":"Hold Ctrl to open this dashboard once.",always?"Dashboard":"Direct launch",Toggle,always);
            Row(g,337,"Discord Rich Presence",ActivityBridge.ReadId()==""?"Off   /   Requires your Discord application ID":"Enabled for your next game session","Configure",()=>{if(preview)Tell("Preview only");else ActivityBridge.Configure(this);});
            Row(g,415,"Runtimes","Check graphics and system dependencies.","Manage",()=>{if(preview)Tell("Installers are disabled in preview.");else Extras.Runtimes(this,dir);});
            Row(g,493,"Diagnostics","Inspect recent performance logs or review setup.","Open logs",Logs);
            Cmd(g,"Review setup",756,513,150,36,()=>Go(0));
        }
    }
    void Logs(){Open(Path.Combine(Extras.Home,"logs"));}
    void Import(){if(preview)Tell("Imports are disabled in preview.");else Extras.ImportDialog(this);}
}
