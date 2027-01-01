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

    void InstallEditor(){
        query.Font=new Font("Segoe UI",Math.Max(11,15*Width/1152),GraphicsUnit.Pixel);
        query.SetBounds(757*Width/1152,99*Height/686,152*Width/1152,22*Height/686);
        query.TextChanged+=delegate{offset=0;hot=focus=-1;Invalidate();};
        query.GotFocus+=delegate{Invalidate();};query.LostFocus+=delegate{if(query.Text.Length==0)query.Visible=false;Invalidate();};Controls.Add(query);
    }
    public void OpenSettings(){SettingsPage();}
    void SettingsPage(){
        if(editor==null||editor.Changes.Count==0){

            string root=Path.Combine(Extras.Home,@"data\7952987A");
            if(preview&&testRoot==null&&!File.Exists(Path.Combine(root,"settings.ini"))){
                var local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),@"AizenVI\engine\home\data\7952987A");
                if(File.Exists(Path.Combine(local,"settings.ini"))){root=local;}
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
        if(preview){Tell("Preview only. No settings were written.");return;}if(editor.Changes.Count==0){Tell("No pending changes.");return;}
        CommitOptions();
    }
    void CommitOptions(){
        try{editor.Save();Tell("Saved for next launch.");}
        catch(Exception ex){Tell("Not saved. "+ex.Message);}
    }
    // Per-setting sensitivity, not measured frame times. Order: GPU CPU VRAM Latency.
    static readonly System.Collections.Generic.Dictionary<string,string> costs=BuildCosts();
    static System.Collections.Generic.Dictionary<string,string> BuildCosts(){
        var map=new System.Collections.Generic.Dictionary<string,string>();
        Action<string,string> add=(levels,keys)=>{foreach(string key in keys.Split(' '))map.Add(key,levels);};
        add("3020","resolution supersampling ray_tracing");
        add("3010","upscaler_mode neural_rendering_scale");
        add("3030","neural_rendering");
        add("2000","upscaler taa scaling_mode fsr4_int8 water_light light_estimate reflection_estimate mirror_light");
        add("2020","ray_reconstruction");
        add("2010","rr_raw dlss_preset rr_preset distant_rt_shadows");
        add("1022","frame_generation frame_generator fg_backend");
        add("0003","reflex frame_warp");
        add("0002","frame_warp_reach sync_interval stay_under_screen");
        add("0001","pace tearing display_mode");
        add("2202","frame_rate");
        add("0030","texture_detail card_budget stream_budget");
        add("1020","mip_bias sharper_textures repainted_textures");
        add("2310","draw_distance");
        add("1210","crowd_density traffic_density");
        add("1000","motion_blur depth_of_field heat_haze upscaler_sharpening upscaler_sharpener aniso lens_flare vignette chroma_scrub hdr");
        add("0300","recording_threads preload_workers");
        add("0200","thin join_parts indirect_batch");
        add("1100","async_submit narrow_barriers early_depth");
        add("0120","ram_trim pipeline_release rrb texture_no_wait");
        add("3010","global_illumination_quality lighting_quality mirror_quality reflection_quality volumetrics_quality volumetrics_raymarch_resolution_unclamped rt_directional_shadows rt_local_shadows rt_dynamic_shadows");
        add("2020","directional_shadow_quality local_shadow_quality world_height_shadow_quality water_reflection_res_x water_reflection_res_y map_msaa");
        add("2110","particle_quality grass_lod tree_quality water_quality hair_simulation_quality");
        add("2210","object_detail_distance vehicle_lod_bias vehicle_hd_count");
        add("0030","texture_quality texture_streaming_quality");
        add("0020","people_texture_limit people_props_texture_limit hair_gpu_memory_budget vehicle_texture_limit weapon_texture_limit texture_level_bias decoration_texture_shift");
        add("2000","subsurface_scatter_quality tessellation volumetrics_lighting_quality ssro_sample_count water_reflection_ssr water_lighting_quality water_simulation_quality water_surface_wave_sim_quality water_tessellation_quality tree_tessellation_enabled pom_quality fur_display_quality shadow_soft_shadows shadow_long_shadows shadow_grass_shadows shadow_particle_shadows shadow_alpha_shadow_quality shadow_alpha_tinted_shadows rt_lod_light_shadows directional_screen_space_shadow_quality");
        add("1000","sharpen_intensity dark_edges aim_vignette screen_overlay");
        return map;
    }
    static string Impact(GameOption o){
        string v;
        if(costs.TryGetValue(o.Key,out v))return v;
        if(o.Key.StartsWith("texture_distance_"))return "0120";switch(o.Group){
            case "Input & vibration":case "DualSense":case "Overlay & HUD":return "0000";
            case "Display":case "Camera & effects":return "0000";
            default:return "";
        }
    }
    static string ImpactLine(GameOption o){
        string v=Impact(o);
        if(v=="")return "Impact unknown";
        if(v=="0000")return "Minimal rendering impact";
        string[] levels={"","Low","Medium","High"};
        return string.Join("   ",new[]{"GPU","CPU","VRAM","Latency"}.Select((n,i)=>v[i]=='0'?"":n+" "+levels[v[i]-'0']).Where(x=>x!=""));
    }
    GameOption[] Filtered(){
        string find=query.Text.Trim().Replace('_',' ');
        return editor.Options.Where(o=>changedOnly?editor.Changes.ContainsKey(o.Key):find==""?o.Group==category:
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
        menu.Show(this,new Point(463*Width/1152,(y+53)*Height/686));
    }
    static readonly string[] categoryIcons={"\uE7F4","\uE740","\uE945","\uE81E","\uE706","\uE722","\uE7FC","\uE8EA","\uE9D9","\uE770","\uE9E9","\uE7BA"};
    static readonly string[] summaries={
      "Screen output, brightness and color","Image reconstruction and render scale","Frame generation, pacing and response time",
      "Surface detail, draw distance and population","Shadows, reflections and ray tracing","Field of view and post-processing",
      "Controller feedback and input behavior","Triggers, light bar and touch controls","On-screen information and performance stats",
      "Startup, audio and background behavior","Engine and driver options","These options may have no visible effect"};
    static readonly System.Collections.Generic.Dictionary<string,string> hints=new System.Collections.Generic.Dictionary<string,string>{
        {"prompts","Choose in-game button icons without changing bindings. Auto follows the last device used."},{"resolution","Output size on your display"},{"display_mode","How the game fits your desktop"},{"hdr","High dynamic range on compatible screens"},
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
    const int TrackX=412,TrackWidth=184;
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
        bool pick=Zone(g,615,y+17,85,34,()=>Picker(o,y));
        Box(g,615,y+17,85,34,10,pick?Line:Raised,Color.Transparent);
        Center(g,o.Format(v),615,y+16,85,34,14,Night);
    }
    void ValueControl(Graphics g,GameOption o,int y){
        string v=editor.Current(o);
        if(CanSlide(o))Slider(g,o,y,v);
        else if(o.Values.Length<=3&&o.Values.All(t=>o.Format(t).Length<=11)&& (v=="default"||o.Values.Contains(v))){
            var picks=new[]{"default"}.Concat(o.Values).ToArray();
            int w=picks.Length==3?103:87,x=697-picks.Length*w;
            Box(g,x-3,y+13,w*picks.Length+6,42,13,Raised,Color.Transparent);
            foreach(string a in picks){
                string option=a;
                bool h=Zone(g,x,y+16,w,36,()=>ChooseValue(o,option)),sel=a==v;
                if(sel||h)Box(g,x,y+16,w,36,11,sel?Night:Line,Color.Transparent);
                Center(g,o.Format(a),x,y+15,w,36,o.Format(a).Length>8?12:13,sel?Paper:h?Night:Muted);
                x+=w;
            }
        }else{
            bool h=Zone(g,469,y+13,231,42,()=>Picker(o,y));
            Box(g,469,y+13,231,42,12,h?Line:Raised,Color.Transparent);
            Fit(g,o.Format(v),482,y+13,181,42,15,Night,true);Glyph(g,"\uE70D",670,y+28,13,Muted);
        }
        if(v!="default"){
            bool over=Zone(g,707,y+18,32,32,()=>ChooseValue(o,"default"));
            if(over)Box(g,707,y+18,32,32,16,Line,Color.Transparent);
            Glyph(g,"\uE777",716,y+27,14,over?Night:Muted);
        }
    }
    void SearchNow(){changedOnly=false;query.Visible=true;query.Focus();query.SelectAll();}

    static readonly string[][] buckets={
        new[]{"Upscaling","Frames & latency","Textures & world","Lighting & RT","Camera & effects"},
        new[]{"Display","Overlay & HUD"},new[]{"Input & vibration","DualSense"},new[]{"Advanced","Untested"},new[]{"System"}};
    void PickSection(string group){
        category=group;inspected="";changedOnly=false;query.Clear();query.Visible=false;offset=0;hot=focus=-1;message="";Invalidate();
    }
    void DrawEditor(Graphics g){
        int bucket=Math.Max(0,Array.FindIndex(buckets,a=>a.Contains(category)));
        var captions=new[]{"Graphics","Display","Controls","Advanced","Launcher"};
        int left=35;
        for(int k=0;k<5;k++){
            int i=k,w=new[]{100,86,100,110,106}[i];
            bool hover=Zone(g,left,89,w,43,()=>PickSection(buckets[i][0]));
            if(i==bucket)PaintKit.Rect(g,Ember,left,128,w,3);
            Fit(g,captions[i],left,87,w,42,15,i==bucket?Ember:hover?Night:Muted,true,false,true);left+=w;
        }
        PaintKit.Rect(g,Line,35,132,1080,1);
        bool sh=Zone(g,719,90,195,36,SearchNow);
        Box(g,718,90,221,36,7,White,query.Focused||sh?Ember:Line);
        Glyph(g,"\uE721",731,100,16,Muted);
        if(!query.Visible)Fit(g,"Find a setting",753,90,158,35,14,Muted);
        if(query.Text.Length!=0){Zone(g,914,90,26,36,()=>{query.Clear();query.Visible=false;});Glyph(g,"\uE711",919,102,11,Muted);}
        Cmd(g,profile.Model+" / "+Profile.Names[profile.Tier],951,90,164,36,GraphicsPage);
        int x=35;
        foreach(var section in buckets[bucket]){
            string key=section;
            int w=(int)Math.Min(177,section.Length*7.4+25);
            bool hover=Zone(g,x,142,w,33,()=>PickSection(key));
            bool selected=key==category&&query.Text==""&&!changedOnly;
            if(hover||selected)Box(g,x,142,w,33,6,selected?Raised:White,selected?Line:Color.Transparent);
            Fit(g,section,x,141,w,33,13,selected?Ember:Muted,true,false,true);
            x+=w+4;
        }
        var list=Filtered();
        offset=Math.Max(0,Math.Min(offset,list.Length-Rows));
        int total=list.Length;
        var near=list.Skip(offset).FirstOrDefault();
        var pt=PointToClient(Cursor.Position);
        int mx=pt.X*1152/Math.Max(1,Width),my=pt.Y*686/Math.Max(1,Height);
        if(mx>=36&&mx<742&&my>=184&&my<592&&focus<0&&offset+(my-184)/68<total)
            inspected=list[offset+(my-184)/68].Key;
        for(int i=0;i<Rows&&offset+i<total;i++){
            var o=list[i+offset];int y=184+i*68;
            bool active=o.Key==inspected;
            PaintKit.Rect(g,Line,36,y,706,1);
            if(active)Box(g,35,y+1,707,66,6,White,Color.Transparent);
            if(editor.Changes.ContainsKey(o.Key))PaintKit.Rect(g,Ember,35,y+16,3,37);
            int start=zones.Count;
            Zone(g,40,y+2,329,63,()=>{inspected=o.Key;Picker(o,y);});
            string hint;
            if(!hints.TryGetValue(o.Key,out hint))hint=query.Text!=""||changedOnly?o.Group:"";
            Fit(g,o.Title,48,y+(hint==""?0:9),315,hint==""?66:27,15,active?Ember:Night,true);
            if(hint!="")Fit(g,hint,48,y+34,318,25,13,Muted);
            ValueControl(g,o,y);
            if((hot>=start&&hot<zones.Count)||(focus>=start&&focus<zones.Count))inspected=o.Key;
        }
        if(total==0)Center(g,changedOnly?"No pending changes":"No matching settings",35,285,706,65,18,Muted);
        var picked=list.Skip(offset).Take(Rows).FirstOrDefault(o=>o.Key==inspected)??near;
        if(total>Rows){
            scrollZone=zones.Count;Zone(g,746,190,20,393,()=>ScrollOptions(Rows));
            Box(g,754,194,4,384,2,Line,Color.Transparent);
            int len=Math.Max(26,384*Rows/total);
            Box(g,754,194+(384-len)*offset/(total-Rows),4,len,2,Muted,Color.Transparent);
        }
        Box(g,784,148,331,131,10,White,Line);
        Fit(g,"Video memory",804,160,200,28,17,Night,true);
        Fit(g,"LAST RUN",1005,162,95,23,11,Muted,true,false,true);
        bool over=sampled>budget;
        Fit(g,budget>0?sampled+" / "+budget+" MiB":"No recent reading",804,190,293,26,16,over?Ember:Night,true);
        Box(g,805,225,287,6,3,Line,Color.Transparent);
        if(budget>0)PaintKit.Rect(g,over?Ember:Color.FromArgb(55,181,130),805,225,(int)Math.Min(287,287.0*sampled/budget),6);
        Fit(g,budget>0?when+"    /    "+(over?(sampled-budget)+" MiB over budget":(budget-sampled)+" MiB free"):"Available after a game session",804,237,296,27,13,Muted);
        if(picked!=null){
            string text;int j=Array.IndexOf(editor.Options.Select(o=>o.Group).Distinct().ToArray(),picked.Group);
            if(!hints.TryGetValue(picked.Key,out text))text=j>=0&&j<summaries.Length?summaries[j]:picked.Group;
            Fit(g,picked.Title,787,292,326,50,18,Night,true,false,false,true);
            Fit(g,text,787,341,326,46,14,Muted,false,false,false,true);
            Fit(g,picked.Format(editor.Current(picked)),787,389,326,27,15,Ember,true);
            Fit(g,ImpactLine(picked)+" (est.)",787,414,326,44,13,Muted,false,false,false,true);
        }
        PaintKit.Rect(g,Line,784,460,331,1);
        Cmd(g,(changedOnly?"Show all":"Show changed")+"  "+editor.Changes.Count,784,476,168,37,()=>{changedOnly=!changedOnly;offset=0;query.Clear();query.Visible=false;},changedOnly);
        Cmd(g,"Reset section",961,476,154,37,()=>{
            if(MessageBox.Show(this,"Restore defaults for "+category+"? Review before saving.","AizenVI",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            foreach(var o in editor.Options.Where(row=>row.Group==category))editor.Choose(o,"default");
            PickSection(category);
        });
        Cmd(g,"‹",784,535,45,36,()=>ScrollOptions(-Rows));
        Fit(g,total==0?"0":(offset+1)+" – "+Math.Min(total,offset+Rows)+"  /  "+total,830,535,239,36,14,Muted,true,false,true);
        Cmd(g,"›",1070,535,45,36,()=>ScrollOptions(Rows));
    }
}