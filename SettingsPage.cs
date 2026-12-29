using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Linq;

sealed partial class Dashboard {
    GameSettings editor;
    readonly TextBox query=new TextBox{BorderStyle=BorderStyle.None,BackColor=Color.White,Visible=false,AccessibleName="Search F10 settings"};
    string category="Display";
    int offset;
    const int Rows=6;
    string testRoot=null;
    bool localProfile;
    void InstallEditor(){
        query.Font=new Font("Segoe UI",Math.Max(11,15*Width/1152),GraphicsUnit.Pixel);
        query.SetBounds(141*Width/1152,81*Height/686,145*Width/1152,22);
        query.TextChanged+=delegate{offset=0;hot=focus=-1;Invalidate();};
        query.GotFocus+=delegate{Invalidate();};query.LostFocus+=delegate{if(query.Text.Length==0)query.Visible=false;Invalidate();};Controls.Add(query);
    }
    public void OpenSettings(){SettingsPage();}
    void SettingsPage(){
        if(editor==null||editor.Changes.Count==0){
            localProfile=false;
            string root=Path.Combine(Extras.Home,@"data\7952987A");
            if(preview&&testRoot==null&&!File.Exists(Path.Combine(root,"settings.ini"))){
                var local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),@"Suspect-XeSS-Test\engine\home\data\7952987A");
                if(File.Exists(Path.Combine(local,"settings.ini"))){root=local;localProfile=true;}
            }
            editor=new GameSettings(testRoot??root);
        }
        Go(5);
    }
    bool DiscardChanges(){
        if(editor==null||editor.Changes.Count==0)return true;
        if(MessageBox.Show(this,"Discard unsaved F10 changes?","AizenVI",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return false;
        editor.Changes.Clear();return true;
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        if(!DiscardChanges())e.Cancel=true;
        base.OnFormClosing(e);
    }
    void SaveOptions(){
        if(editor.Changes.Count==0){Tell("No pending changes.");return;}
        var files=editor.Options.Where(o=>editor.Changes.ContainsKey(o.Key)).Select(o=>o.FileName).Distinct();
        string prompt="Save "+editor.Changes.Count+" changes to your actual AizenVI profile?\n\n"+editor.Root+"\n"+string.Join(", ",files)+"\n\nExisting files will be backed up. Changes apply on the next game launch.";
        if(localProfile&&(editor.Changes.ContainsKey("frame_generator")||editor.Changes.ContainsKey("rrb")))prompt+="\n\nOlder launchers can override the saved frame generator or RRB at startup.";
        if(MessageBox.Show(this,prompt,"Save F10 settings",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
        editor.Save();Tell("Saved for next launch.");
    }
    GameOption[] Filtered(){
        string find=query.Text.Trim().Replace('_',' ');
        return editor.Options.Where(o=>find==""?o.Group==category:
          (o.Title+" "+o.Key.Replace('_',' ')+" "+string.Join(" ",o.Values)).IndexOf(find,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
    }
    void ScrollOptions(int step){
        offset=Math.Max(0,Math.Min(Filtered().Length-Rows,offset+step));hot=focus=-1;Invalidate();
    }
    protected override void OnMouseWheel(MouseEventArgs e){
        if(page==5)ScrollOptions(e.Delta>0?-3:3);else base.OnMouseWheel(e);
    }
    void Picker(GameOption o,int y){
        var menu=new ContextMenuStrip{Renderer=new OptionRenderer(this),ShowImageMargin=false,ShowCheckMargin=true,Font=new Font("Segoe UI",10),BackColor=White,ForeColor=Night};
        var current=editor.Current(o);
        foreach(string val in new[]{"default"}.Concat(o.Values)){
            string v=val;
            var item=new ToolStripMenuItem(o.Format(v)){Checked=v==current,AutoSize=false,Size=new Size(242,29)};
            item.Click+=delegate{ChooseValue(o,v);};menu.Items.Add(item);
        }
        menu.Closed+=delegate{if(IsHandleCreated)BeginInvoke(new Action(menu.Dispose));};
        menu.Show(this,new Point(823*Width/1152,(y+53)*Height/686));
    }
    static readonly string[] categoryIcons={"\uE7F4","\uE740","\uE945","\uE81E","\uE706","\uE722","\uE7FC","\uE8EA","\uE9D9","\uE770","\uE9E9","\uE7BA"};
    static readonly string[] summaries={
      "Screen output, brightness and color","Image reconstruction and render scale","Frame generation, pacing and response time",
      "Surface detail, draw distance and population","Shadows, reflections and ray tracing","Field of view and post-processing",
      "Controller feedback and input behavior","Triggers, light bar and touch controls","On-screen information and performance stats",
      "Startup, audio and background behavior","Engine and driver options","These options may have no visible effect"};
    static readonly System.Collections.Generic.Dictionary<string,string> hints=new System.Collections.Generic.Dictionary<string,string>{
        {"resolution","Output size on your display"},{"display_mode","How the game fits your desktop"},{"hdr","High dynamic range on compatible screens"},
        {"color_temperature","Shift the picture cooler or warmer"},{"exposure","Adjust the overall brightness"},{"gamma","Adjust brightness in the midtones"},
        {"aspect_ratio","Width and height of the picture"},{"stretch","Fill the available display area"},{"hdr_paper_white","Brightness of standard white in HDR"},
        {"hdr_max_nits","Peak brightness of your HDR display"},{"upscaler","Reconstruct the image from a smaller frame"},
        {"upscaler_mode","Balance clarity and rendering speed"},{"upscaler_sharpening","Increase contrast along edges"},
        {"upscaler_sharpener","Filter used after upscaling"},{"frame_rate","Limit the number of rendered frames"},
        {"frame_generation","Add frames between rendered frames"},{"frame_generator","Technology used for generated frames"},
        {"stay_under_screen","Keep output below the display refresh rate"},{"reflex","Reduce the render queue on NVIDIA GPUs"},
        {"frame_warp","Adjust the camera just before display"},{"frame_warp_reach","Maximum amount of camera correction"},
        {"texture_detail","Choose the texture level to stream"},{"mip_bias","Fine-tune which texture levels appear"},
        {"stream_budget","Memory reserved for streaming textures"},{"crowd_density","Number of pedestrians in the world"},
        {"traffic_density","Number of vehicles on the roads"},{"draw_distance","How far away fine detail appears"},
        {"motion_blur","Blur objects as they move"},{"first_person_fov","Viewing angle in first person"},
        {"vibration_strength","Overall controller motor strength"},{"preload_workers","Workers for shader preparation"}
    };
    bool scrollDrag;
    int scrollZone=-1;
    void ScrollTo(int y){
        int n=Filtered().Length;
        if(n<=Rows)return;
        int len=Math.Max(26,384*Rows/n);
        int position=(int)Math.Round((y-194-len/2.0)*(n-Rows)/(384-len));
        ScrollOptions(position-offset);
    }
    GameOption sliding;
    int slideIndex=-1;
    const int TrackX=782,TrackWidth=184;
    void ChooseValue(GameOption o,string v){
        editor.Choose(o,v);message="";Invalidate();
    }
    void Slide(int x){
        int i=Math.Max(0,Math.Min(sliding.Values.Length-1,(int)Math.Round((x-TrackX)*(sliding.Values.Length-1.0)/TrackWidth)));
        if(i!=slideIndex){slideIndex=i;ChooseValue(sliding,sliding.Values[i]);}
    }
    bool CanSlide(GameOption o){
        if(o.Values.Length<5||o.Key=="resolution")return false;
        double last=0;int dir=0,n=0;
        foreach(string v in o.Values){
            double x;
            if(v=="off"&&n==0)x=0;
            else if(!Double.TryParse(v.TrimEnd('%','°'),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out x))return false;
            if(n++>0){int d=Math.Sign(x-last);if(d==0||dir!=0&&dir!=d)return false;dir=d;}
            last=x;
        }
        return true;
    }
    readonly System.Collections.Generic.Dictionary<int,GameOption> tracks=new System.Collections.Generic.Dictionary<int,GameOption>();
    void Slider(Graphics g,GameOption o,int y,string v){
        int idx=Array.IndexOf(o.Values,v),cy=y+34;
        tracks[zones.Count]=o;
        bool h=Zone(g,TrackX-9,cy-18,TrackWidth+18,36,()=>Picker(o,y));
        using(var p=new Pen(Line,5){StartCap=System.Drawing.Drawing2D.LineCap.Round,EndCap=System.Drawing.Drawing2D.LineCap.Round}){
            g.DrawLine(p,TrackX,cy,TrackX+TrackWidth,cy);
            if(idx>=0){
                int end=TrackX+idx*TrackWidth/(o.Values.Length-1);p.Color=Night;
                g.DrawLine(p,TrackX,cy,end,cy);
                using(var brush=new SolidBrush(Night))g.FillEllipse(brush,end-7,cy-7,14,14);
            }else{
                using(var pen=new Pen(h?Night:Muted,1.5f))
                    for(int i=0;i<=4;i++)g.DrawLine(pen,TrackX+i*TrackWidth/4,cy-3,TrackX+i*TrackWidth/4,cy+3);
            }
        }
        bool pick=Zone(g,985,y+17,85,34,()=>Picker(o,y));
        Box(g,985,y+17,85,34,10,pick?Line:Raised,Color.Transparent);
        Center(g,o.Format(v),985,y+16,85,34,14,Night);
    }
    void ValueControl(Graphics g,GameOption o,int y){
        string v=editor.Current(o);
        if(CanSlide(o))Slider(g,o,y,v);
        else if(o.Values.Length<=3&&o.Values.All(t=>o.Format(t).Length<=11)&& (v=="default"||o.Values.Contains(v))){
            var picks=new[]{"default"}.Concat(o.Values).ToArray();
            int w=picks.Length==3?103:87,x=1067-picks.Length*w;
            Box(g,x-3,y+13,w*picks.Length+6,42,13,Raised,Color.Transparent);
            foreach(string a in picks){
                string option=a;
                bool h=Zone(g,x,y+16,w,36,()=>ChooseValue(o,option)),sel=a==v;
                if(sel||h)Box(g,x,y+16,w,36,11,sel?Night:Line,Color.Transparent);
                Center(g,o.Format(a),x,y+15,w,36,o.Format(a).Length>8?12:13,sel?Paper:h?Night:Muted);
                x+=w;
            }
        }else{
            bool h=Zone(g,839,y+13,231,42,()=>Picker(o,y));
            Box(g,839,y+13,231,42,12,h?Line:Raised,Color.Transparent);
            Label(g,o.Format(v),852,y+23,15,Night,true);Glyph(g,"\uE70D",1040,y+28,13,Muted);
        }
        if(v!="default"){
            bool over=Zone(g,1077,y+18,32,32,()=>ChooseValue(o,"default"));
            if(over)Box(g,1077,y+18,32,32,16,Line,Color.Transparent);
            Glyph(g,"\uE777",1086,y+27,14,over?Night:Muted);
        }
    }
    void SearchNow(){query.Visible=true;query.Focus();query.SelectAll();}
    void Mini(Graphics g,string text,int x,int y,int w,Action action,bool selected=false){
        bool h=Zone(g,x,y,w,42,action);
        Box(g,x,y,w,42,14,selected?(h?Muted:Night):h?Raised:White,selected?Color.Transparent:Line);
        Center(g,text,x,y-1,w,42,14,selected?Paper:Night);
    }
    void DrawEditor(Graphics g){
        PaintKit.Rect(g,Side,88,0,248,686);PaintKit.Rect(g,Line,335,0,1,686);
        Label(g,"Settings",105,20,26,Night,true);
        Box(g,248,27,64,23,9,Color.Transparent,Line);Center(g,"F10",248,26,64,23,12,Muted);
        bool presets=Zone(g,104,610,214,53,GraphicsPage);
        Box(g,104,610,214,53,14,presets?Raised:White,Line);
        Glyph(g,"\uE8FD",120,628,17,Night);Label(g,"Console & presets",144,626,14,Night,true);Glyph(g,"\uE76C",294,630,12,Muted);
        bool h=Zone(g,104,71,184,41,SearchNow);
        Box(g,104,71,214,41,12,White,query.Focused||h?Muted:Line);Glyph(g,"\uE721",117,84,16,Muted);
        if(!query.Visible)Label(g,"Search settings",140,81,14,Muted);
        if(query.Text.Length>0){
            Zone(g,287,71,32,41,()=>{query.Clear();query.Visible=false;});
            Glyph(g,"\uE711",297,85,12,Muted);
        }else if(!query.Focused)Label(g,"Ctrl F",273,82,12,Muted);
        var groups=editor.Options.Select(o=>o.Group).Distinct().ToArray();
        bool searching=query.Text.Trim()!="";
        for(int j=0;j<groups.Length;j++){
            string value=groups[j];int y=132+38*j+(j>5?7:0);
            bool hover=Zone(g,104,y,214,36,()=>{if(category!=value)BeginFade(336);category=value;query.Clear();query.Visible=false;offset=0;message="";hot=focus=-1;});
            bool picked=category==value&&!searching;
            if(picked||hover)Box(g,104,y,214,36,11,picked?Night:Raised,Color.Transparent);
            Color c=picked?Paper:hover?Night:Muted;
            Glyph(g,categoryIcons[j],118,y+10,16,c);Label(g,value,145,y+7,15,picked?Paper:Night,picked);
            if(picked)Glyph(g,"\uE76C",292,y+12,12,c);
            else if(editor.Options.Any(o=>o.Group==value&&editor.Changes.ContainsKey(o.Key)))using(var b=new SolidBrush(Night))g.FillEllipse(b,296,y+15,6,6);
        }
        var list=Filtered();offset=Math.Max(0,Math.Min(offset,list.Length-Rows));
        Header(g,336,searching?"Search results":category,searching?list.Length+" matching settings":summaries[Array.IndexOf(groups,category)]);
        Box(g,354,174,780,424,20,White,Line);
        for(int i=0;i<Rows&&i+offset<list.Length;i++){
            var o=list[offset+i];int y=181+i*68;
            if(i>0)PaintKit.Rect(g,Line,378,y-1,728,1);
            bool changed=editor.Changes.ContainsKey(o.Key);
            if(changed)Box(g,362,y+21,4,26,2,Night,Color.Transparent);
            string hint;
            if(!hints.TryGetValue(o.Key,out hint))hint=searching?o.Group:"";
            if(o.Section=="untested")hint="Experimental · effect unverified";
            Label(g,o.Title,377,y+(hint==""?22:10),16,Night,true);
            if(hint!="")Label(g,hint,377,y+35,13,Muted);
            ValueControl(g,o,y);
        }
        if(list.Length==0)Center(g,"No results. Try a shorter search.",354,299,780,60,17,Muted);
        if(list.Length>Rows){
            scrollZone=zones.Count;Zone(g,1111,193,22,386,()=>ScrollOptions(Rows));
            Box(g,1121,194,4,384,2,Raised,Color.Transparent);
            int len=Math.Max(26,384*Rows/list.Length);
            Box(g,1121,194+(384-len)*offset/(list.Length-Rows),4,len,2,Muted,Color.Transparent);
        }
        int count=editor.Changes.Count;
        string status=message!=""?message:count>0?count+(count==1?" change":" changes")+" pending":localProfile?"Local game profile":"AizenVI profile";
        Label(g,status,355,628,14,Muted,true);
        foreach(int d in new[]{-1,1}){
            int step=d,x=d<0?557:715;
            bool over=Zone(g,x,620,37,38,()=>ScrollOptions(step*Rows));
            if(over)Box(g,x,620,37,38,13,Raised,Color.Transparent);
            Glyph(g,d<0?"\uE76B":"\uE76C",x+12,632,14,Night);
        }
        Center(g,list.Length==0?"0":(offset+1)+"–"+Math.Min(offset+Rows,list.Length)+" / "+list.Length,594,619,121,38,14,Muted);
        Mini(g,count>0?"Discard":"Reload",833,617,111,()=>{if(DiscardChanges()){editor.Read();Tell("Reloaded.");}},false);
        Mini(g,"Save changes",958,617,176,SaveOptions,true);
    }
}