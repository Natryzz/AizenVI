using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;

class FeatureTests {
    const string Slot=@"0009000000000001\00000000-0000-0000-0000-00007952987a\SARC0001~f3a9b5e1a0576e49\v1";
    static void Check(bool value,string title){
        if(!value)throw new Exception("FAIL "+title);
        Console.WriteLine("PASS "+title);
    }
    static void Put(string file,string text){Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllText(file,text);}
    static bool Throws(Action action){try{action();return false;}catch(IOException){return true;}catch(InvalidDataException){return true;}catch(UnauthorizedAccessException){return true;}}
    static string Tree(string dir){
        return String.Join("|",Directory.GetFiles(dir,"*",SearchOption.AllDirectories).OrderBy(x=>x,StringComparer.Ordinal).Select(x=>x.Substring(dir.Length)+"="+Extras.Hash(x)));
    }
    static string Saves(string home){return Path.Combine(home,@"data\7952987A\saves");}
    static void Fill(string home,string value){
        string slot=Path.Combine(Saves(home),Slot);
        Put(Path.Combine(slot,"0"),value);Put(Path.Combine(slot,"manifest"),"m "+value);Put(Path.Combine(slot,"blobs"),"b");
    }
    static string Zip(string home,string name,params string[] entries){
        string file=Path.Combine(home,"backups",name);Directory.CreateDirectory(Path.GetDirectoryName(file));
        using(var a=ZipFile.Open(file,ZipArchiveMode.Create))foreach(string entry in entries)
            using(var w=new StreamWriter(a.CreateEntry(entry).Open()))w.Write("x");
        return file;
    }
    static int Main(string[] args){
        string root=Path.Combine(Path.GetTempPath(),"AizenVI-features-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try{
            Backups(root);Metrics(root);Redaction(root);Presets(root);Rain(root);PastSessions(root);
            if(args.Length==2)Real(root,args[0],args[1]);
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally{Directory.Delete(root,true);}
    }
    static void Backups(string root){
        string home=Path.Combine(root,"home"),saves=Saves(home);
        Check(SaveBackups.List(home).Count==0&&SaveBackups.Create(home)==null,"no saves and no backups");
        Fill(home,"first");string first=Tree(saves);
        string zip=SaveBackups.Create(home);
        Check(File.Exists(zip)&&!Directory.GetFiles(Path.GetDirectoryName(zip),"*.partial").Any()&&SaveBackups.List(home).Single().Zip,"verified archive created and listed");
        Fill(home,"second");string second=Tree(saves);
        string replaced=SaveBackups.Restore(zip,home);
        Check(Tree(saves)==first&&Tree(replaced)==second,"archive restored byte for byte and current profile kept");
        var kept=SaveBackups.List(home).Single(x=>!x.Zip);
        Check(kept.Path==replaced&&Math.Abs((DateTime.Now-kept.Time).TotalMinutes)<2,"replaced profile listed with local time");
        SaveBackups.Restore(kept.Path,home);
        Check(Tree(saves)==second,"a restore can be undone");

        string before=Tree(saves);
        foreach(var bad in new[]{
            new[]{"saves/../../escape"},new[]{"saves/..\\..\\escape"},new[]{"C:/escape"},new[]{"/saves/x"},new[]{"saves/a:stream"},
            new[]{"saves/run.exe"},new[]{"other/x"},new[]{"saves/A/0","saves/a/0"}}){
            string file=Zip(home,"AizenVI-bad-"+Guid.NewGuid().ToString("N")+".zip",bad);
            Check(Throws(()=>SaveBackups.Restore(file,home))&&Tree(saves)==before,"unsafe archive refused   "+bad[0]);
            File.Delete(file);
        }
        string empty=Zip(home,"AizenVI-noslot.zip","saves/x/0");
        Check(Throws(()=>SaveBackups.Restore(empty,home))&&Tree(saves)==before,"archive without a save slot refused");File.Delete(empty);
        string broken=Path.Combine(home,@"backups\AizenVI-broken.zip");
        var bytes=File.ReadAllBytes(zip);File.WriteAllBytes(broken,bytes.Take(bytes.Length/2).ToArray());
        Check(Throws(()=>SaveBackups.Restore(broken,home))&&Tree(saves)==before,"truncated archive refused");File.Delete(broken);
        string outside=Path.Combine(root,"AizenVI-outside.zip");File.Copy(zip,outside);
        Check(Throws(()=>SaveBackups.Restore(outside,home)),"only listed backups can be restored");
        Put(Path.Combine(home,@"backups\restore-0123\saves\x"),"partial");
        Check(!SaveBackups.List(home).Any(x=>x.Path.Contains("restore-")),"interrupted restore is not offered");
        Directory.Delete(Path.Combine(home,@"backups\restore-0123"),true);

        // Something else holds a save. A short hold is waited for, a long one leaves everything in place.
        string live=Path.Combine(saves,Slot,"0");
        var hold=new FileStream(live,FileMode.Open,FileAccess.Read,FileShare.Read);
        var release=new Thread(()=>{Thread.Sleep(700);hold.Dispose();});release.Start();
        SaveBackups.Restore(zip,home);release.Join();
        Check(Tree(saves)==first,"brief lock by another program is waited for");
        using(new FileStream(live,FileMode.Open,FileAccess.Read,FileShare.Read)){
            Check(Throws(()=>SaveBackups.Restore(kept.Path,home)),"long lock reported");
        }
        Check(Tree(saves)==first&&!Directory.GetDirectories(Path.GetDirectoryName(saves),"import-*").Any(),"long lock leaves saves unchanged and no staging folder");
        using(new FileStream(live,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            Check(Throws(()=>SaveBackups.Create(home))&&!Directory.GetFiles(Path.Combine(home,"backups"),"*.partial").Any(),"unreadable save leaves no archive behind");
    }
    static string Interval(string fps,int frames,int over50,int over100,string longest,bool generated){
        return "2026-12-31T10:15:10Z INFO suspect_pc::render::frames: "+fps+" fps, 50.0 ms a frame, the longest "+longest+" ms; "+(generated?"40 fps with generated ones; ":"")+"3041 of 3234 MiB on the card\n"+
            "INFO suspect_gpu::host: "+fps+" fps, 50.0 ms/frame, 5501 draws/frame\n"+
            "INFO suspect_pc::render::frames: Aizen interval: frames="+frames+" low1=11.70 over50="+over50+" over100="+over100+" cpu=91.2 ram_mib=13622 texture_wait_ms=2.40 texture_make_ms=35.90 buffer_ms=12.00 gpu_wait_ms=0.75 present_ms=23.50 compile_ms=0.00 program_wait_ms=0.00\n";
    }
    static void Metrics(string root){
        string file=Path.Combine(root,"metrics.log");
        string line="INFO x: PC renderer: pipelines: 9 objects of the engine's (0 not understood), 200 made in 500 ms of threads (longest 9 ms), 150 of them from disk in 400 ms, 0 gone again; waited 47 ms; 5 root signatures\n";
        // First interval of each run is a transition and is left out. Two of 5 s remain.
        Put(file,Interval("20.0",100,50,50,"900.0",false)+Interval("20.0",100,4,1,"120.0",false)+Interval("20.0",100,2,0,"70.0",false)+line.Replace("200 made","10 made").Replace("150 of","1 of")+line);
        string text=Play.SessionSummary(file);
        Check(text.Contains("FG off | per minute 36.0 frames over 50 ms, 6.0 over 100 ms | longest 120.0 ms | 0.2 min"),"hitch rates over play time, transitions excluded");
        Check(text.Contains("150 of 200 reused from disk (75.0%) | 50 compiled new | draws waited 47 ms"),"pipeline reuse from the last totals");
        Check(Play.PipelineReuse(line.Replace("200 made","5843 made").Replace("150 of","5841 of")).Contains("(99.9%) | 2 compiled new"),"near-complete reuse is not rounded up");
        Check(!text.Contains("draws/frame"),"summary leaves interval rows out");
        Check(Play.PipelineReuse("")==""&&Play.PipelineReuse(null)==""&&Play.PipelineReuse(line.Replace("200 made","100 made"))==""&&Play.PipelineReuse(line.Replace("200 made","0 made"))=="","missing or impossible counters give no figure");
        Put(file,line);Check(Play.SessionSummary(file)=="","no world intervals, no figure");
    }
    static void Redaction(string root){
        var r=new SupportReport.Redactor(@"C:\Users\Jo Ann","Jo Ann","DESK-77",@"E:\My Games\GTA\game");
        string raw=@"files E:\My Games\GTA\game\data; c:\users\jo ann\Documents\x.log, C:/Users/Jo Ann/y D:\Private Stuff\Secret Project\file.txt; \\nas\share\Family Photos\a.png "+
            "by jo ann on desk-77 mail a.b@example.com at 192.168.1.44:80 token=abc123 Authorization: Bearer zzz.yyy https://discord.com/api/webhooks/1/abc driver 32.0.15.6094 joanna";
        string clean=r.Clean(raw);
        foreach(string secret in new[]{"Jo Ann","jo ann","My Games","Private Stuff","Secret Project","nas","Family","desk-77","example.com","192.168","abc123","zzz","webhooks"})
            Check(clean.IndexOf(secret,StringComparison.OrdinalIgnoreCase)<0,"removed   "+secret);
        Check(clean.Contains(@"<GAME>\data")&&clean.Contains("file.txt")&&clean.Contains("a.png")&&clean.Contains("32.0.15.6094")&&clean.Contains("joanna"),"useful parts and longer words kept");
        var rows=SupportReport.Problems(new[]{"t  WARN a: slot 5 failed","t  WARN a: slot 9 failed","t  INFO a: ok","t ERROR b: 0xAB lost"}).ToArray();
        Check(rows.Length==2&&rows[0]=="1x  ERROR b: 0xAB lost"&&rows[1]=="2x  WARN a: slot 5 failed","repeats counted, errors first");
        string home=Path.Combine(root,"report");
        string file=SupportReport.Create(new Profile{Folder=@"E:\nowhere\game"},root+"\\",home);
        Check(File.ReadAllText(file).Contains("Engine SHA-256 missing"),"report works on a fresh profile");
        for(int i=0;i<12;i++)Put(Path.Combine(home,"reports","AizenVI-report-20200101-0000"+i.ToString("00")+"-000.txt"),"old");
        Put(Path.Combine(home,"reports","notes.txt"),"mine");
        file=SupportReport.Create(new Profile(),root+"\\",home);
        Check(Directory.GetFiles(Path.Combine(home,"reports"),"AizenVI-report-*").Length==10&&File.Exists(file)&&File.Exists(Path.Combine(home,"reports","notes.txt")),"ten newest reports kept, other files untouched");
    }
    // A preset replaces its own values and nothing else, whatever the PC. Only a scratch file is written.
    static void Rain(string root){
        string home=Path.Combine(root,"rain"),file=Path.Combine(home,@"data\7952987A\settings.ini");Directory.CreateDirectory(Path.GetDirectoryName(file));
        Func<string,string> with=weather=>{
            File.WriteAllText(file,weather==null?"[picture]\r\n":"[effects]\r\nweather = "+weather+" ; mine\r\n");
            var env=new System.Collections.Specialized.StringDictionary();DriveProfile.Apply(env,home,24576,6);
            return env["SUSPECT_NATIVE_RAIN_FIX"]+"/"+env["SUSPECT_NATIVE_WEATHER_FIX"];
        };
        Check(with(null)=="1/1"&&with("game")=="1/1","rain falls with the game's own weather");
        Check(with("classic")=="/"&&with("rain")=="/1","a chosen weather keeps its own rain");
        var off=new System.Collections.Specialized.StringDictionary();off["SUSPECT_NATIVE_RAIN_FIX"]="0";DriveProfile.Apply(off,home,24576,6);
        Check(off["SUSPECT_NATIVE_RAIN_FIX"]=="0","rain that was turned off stays off");
    }
    static void Presets(string root){
        string file=Path.Combine(root,"preset.ini"),tail="[menu]\r\nvolumetrics_quality = mine\r\n";
        Put(file,"[picture]\r\nlanguage = fr\r\nframe_generation = 2x ; mine\r\nupscaler = fsr\r\nupscaler_mode = quality\r\ntexture_detail = full\r\ndraw_distance = 90% # far\r\ncrowd_density = 65%\r\ntraffic_density = 65%\r\n[untested]\r\ngrass_lod = 1\r\nvolumetrics_quality = high\r\n"+tail);
        new Profile{Tier=1}.ApplyTo(file);string text=File.ReadAllText(file);
        Check(text.Contains("upscaler_mode = balanced")&&text.Contains("texture_detail = 1 level down")&&text.Contains("draw_distance = 50% # far")&&text.Contains("crowd_density = 40%")&&text.Contains("local_shadow_quality = high")&&text.Contains("volumetrics_quality = low"),"Balanced Series S is written");
        Check(text.Contains("frame_generation = 2x ; mine")&&text.Contains("upscaler = fsr")&&text.Contains("language = fr")&&text.Contains("grass_lod = 1")&&text.EndsWith(tail),"a preset leaves other settings alone");
        new Profile{Tier=1}.ApplyTo(file);Check(File.ReadAllText(file)==text,"applying a preset twice changes nothing more");
        string fresh=Path.Combine(root,"fresh","settings.ini");new Profile{Tier=2,ConsoleModel="series-x"}.ApplyTo(fresh);text=File.ReadAllText(fresh);
        Check(text.IndexOf("draw_distance = 100%")>text.IndexOf("[picture]")&&text.IndexOf("reflection_quality = ultra")>text.IndexOf("[untested]")&&text.IndexOf("[untested]")>text.IndexOf("draw_distance"),"a preset makes both sections on a fresh profile");
        // Every value must be one the settings page offers, and a higher preset is never below a lower one.
        string home=Path.Combine(root,"offered");Directory.CreateDirectory(home);var offered=new GameSettings(home).Options;bool known=true,rising=true;
        foreach(var console in new[]{"series-s","series-x"}){var p=new Profile{ConsoleModel=console};
            for(int i=0;i<3;i++)for(int k=0;k<Profile.Keys.Length;k++){
                var option=offered.Single(o=>o.Key==Profile.Keys[k]);known&=option.Values.Contains(p.Values(i)[k])&&option.FileName=="settings.ini";
                if(i>0){int a=Array.IndexOf(option.Values,p.Values(i-1)[k]),b=Array.IndexOf(option.Values,p.Values(i)[k]);rising&=k<2?b<=a:b>=a;}
            }
        }
        Check(known,"every preset value is offered by the settings page");Check(rising,"each preset is at least as good as the one below");
    }
    static string Lines(int second,double fps,int draws,int card,int room){
        string t="2027-01-01T10:"+(second/60).ToString("00")+":"+(second%60).ToString("00")+".500000Z  INFO ";var c=System.Globalization.CultureInfo.InvariantCulture;
        return t+"suspect_pc::render::frames: "+fps.ToString("F1",c)+" fps, 1.0 ms a frame, the longest 52.7 ms; "+card+" of "+room+" MiB on the card, 2078 beside it\r\n"+t+"suspect_gpu::host: "+fps.ToString("F1",c)+" fps, 1.0 ms/frame, "+draws+" draws/frame\r\n"+t+"suspect_pc::render::frames: Aizen interval: frames=109 low1=15.01 cpu=88.5 ram_mib=10011\r\n";
    }
    // What the launcher shows of past play comes from logs of any PC, and from logs that end anywhere.
    static void PastSessions(string root){
        string folder=Path.Combine(root,"sessions");Directory.CreateDirectory(folder);
        Check(Sessions.Latest(Path.Combine(root,"no such folder"),6).Length==0&&Sessions.Latest(folder,6).Length==0,"no logs, no sessions");
        var json=new System.Web.Script.Serialization.JavaScriptSerializer();var all=new StringBuilder("noise\r\n");
        for(int i=0;i<24;i++)all.Append(Lines(i*5,i<2?240:i==12?230:i>21?235:92.4,i<2?300:i==12?1700:i>21?200:5200,9000,15000));
        string fast=Path.Combine(folder,"suspect-native-play-20270101-100000-1-native.log");Put(fast,all+"2027-01-01T10:02:00.5Z  INFO suspect_pc::render::frames: 91");
        var one=(System.Collections.Generic.Dictionary<string,object>)json.DeserializeObject(json.Serialize(Sessions.Read(fast)));var r=((object[])one["r"]).Cast<object[]>().ToArray();
        Check(r.Length==20&&Convert.ToDouble(r[0][1])==92.4&&Convert.ToInt32(r[0][0])==0,"a fast PC keeps its FPS, loading and the closing menu are cut off");
        Check(r.Count(x=>Convert.ToInt32(x[7])==1)==1&&Convert.ToInt32(r[10][7])==1,"the map in the middle is told from play");
        Check(Convert.ToInt32(one["safe"])==13500&&Convert.ToInt32(r[3][5])==88&&Convert.ToInt32(r[3][4])==2078,"card limit, processor and memory are read");
        Put(Path.Combine(folder,"suspect-native-play-20270101-090000-2-native.log"),Lines(0,20,5000,1,2));Put(Path.Combine(folder,"suspect-native-play-20270101-080000-3-native.log"),"");
        using(new FileStream(fast,FileMode.Open,FileAccess.Write,FileShare.ReadWrite))Check(Sessions.Latest(folder,6).Length==1,"too short logs are left out, a log in use is readable");
    }
    // Copies of the real profile. The originals are only read.
    static void Real(string root,string saves,string logs){
        string home=Path.Combine(root,"real"),source=Tree(saves);
        Extras.Import(saves,home);
        Check(Tree(Saves(home))==source,"real saves imported into the test profile");
        string zip=SaveBackups.Create(home);SaveBackups.Restore(zip,home);
        Check(Tree(Saves(home))==source&&Tree(saves)==source,"real saves survive backup and restore, originals unchanged");
        Directory.CreateDirectory(Path.Combine(home,"logs"));
        foreach(string file in Directory.GetFiles(logs,"*.log").Where(f=>Path.GetFileName(f)=="Aizen-startup.log"||f.EndsWith("-native.log")))
            {string copy=Path.Combine(home,"logs",Path.GetFileName(file));File.Copy(file,copy);File.SetLastWriteTimeUtc(copy,File.GetLastWriteTimeUtc(file));}
        var clock=System.Diagnostics.Stopwatch.StartNew();
        string report=File.ReadAllText(SupportReport.Create(new Profile(),root+"\\",home));
        Console.WriteLine("Real report "+report.Length+" characters in "+clock.ElapsedMilliseconds+" ms");
        Check(report.IndexOf(Environment.UserName,StringComparison.OrdinalIgnoreCase)<0&&report.IndexOf(Environment.MachineName,StringComparison.OrdinalIgnoreCase)<0&&
            !System.Text.RegularExpressions.Regex.IsMatch(report,@"[A-Za-z]:\\"),"no user name, PC name or absolute path in the real report");
        foreach(string file in Directory.GetFiles(Path.Combine(home,"logs"),"*-native.log").OrderBy(x=>x))Console.WriteLine(Path.GetFileName(file)+"\n"+Play.SessionSummary(file));
        string outFile=Environment.GetEnvironmentVariable("AIZEN_REPORT_COPY");
        if(!String.IsNullOrEmpty(outFile))File.WriteAllText(outFile,report);
    }
}
