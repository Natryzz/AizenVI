using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

class ReleaseTests {
    static void Check(bool value,string title){
        if(!value)throw new Exception(title);
        Console.WriteLine("PASS "+title);
    }
    static void Put(string file,string contents){
        Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllText(file,contents);
    }
    [STAThread] static int Main(string[] args){
        if(args.Length!=1)return 2;
        try{
            string root=Path.Combine(Path.GetTempPath(),"AizenVI-tests-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try{Run(root,args[0]);}finally{Directory.Delete(root,true);}
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    static void Run(string root,string candidate){
        string trace=Path.Combine(root,"fixture.log");
        string row="2026-12-31T10:15:10Z INFO darner_pc::render::frames: 17.2 fps, 58.3 ms a frame, the longest 85.5 ms; 38 fps with generated ones; 3041 of 3234 MiB on the card, 2812 beside it\n"+
            "INFO darner_gpu::host: 17.2 fps, 58.3 ms/frame, 5501 draws/frame\n"+
            "INFO darner_pc::render::frames: Aizen interval: frames=86 low1=11.70 over50=60 over100=0 cpu=91.2 ram_mib=13622 texture_wait_ms=2.40 texture_make_ms=35.90 buffer_ms=12.00 gpu_wait_ms=0.75 present_ms=23.50 compile_ms=0.00 program_wait_ms=0.00\n";
        string offRow=row.Replace(" 38 fps with generated ones;","").Replace("17.2 fps","21.3 fps");
        Put(trace,row+row+row.Replace("5501 draws","100 draws")+offRow+offRow);
        string detail=Play.FrameReport(trace);
        Check(detail.Contains("FG on | mean 17.2 real FPS | at or above 20 in 0/1")&&detail.Contains("FG off | mean 21.3 real FPS | at or above 20 in 1/1")&&detail.Contains("1% low 11.70")&&detail.Contains("Display 38"),"native, generated, low memory, transitions and menu exclusion");
        Put(trace,row+row.Substring(0,132));
        Check(Play.FrameReport(trace)=="","partial interval excluded");
        string old=Path.Combine(root,"1.0.0"),shared=Path.Combine(root,"shared");
        string list=@"home\cache-darner\pipelines\pc\pipelines.list";
        Put(Path.Combine(old,list),"cached");
        Put(Path.Combine(old,@"home\cache-darner\bad.dll"),"skip");
        Put(Path.Combine(old,@"native\render.pack"),"pack");
        Put(Path.Combine(old,@"native\render.pack.from"),"compatibility");
        Put(Path.Combine(old,@"native\render.raw.pack"),"broken");
        Put(Path.Combine(old,@"native\render.raw.pack.from"),"compatibility");
        Put(Path.Combine(old,@"native\render.raw.pack.damaged"),"1");
        Put(Path.Combine(old,@"native\prepared.txt"),"old path");
        Put(Path.Combine(old,@"home\data\saves\slot"),"keep");
        bool failed=false;
        using(var busy=new FileStream(Path.Combine(old,list),FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
            try{RuntimeHome.Migrate(root);}catch(IOException){failed=true;}
        }
        Check(failed&&!Directory.Exists(shared)&&!Directory.GetDirectories(root,"migration-*").Any(),"interrupted migration remains retryable");
        RuntimeHome.Migrate(root);
        Check(File.ReadAllText(Path.Combine(shared,list))=="cached"&&File.ReadAllText(Path.Combine(old,list))=="cached","cache copied and original preserved");
        Check(File.Exists(Path.Combine(shared,@"native\render.pack.from"))&&File.Exists(Path.Combine(shared,@"native\render.pack"))&&!File.Exists(Path.Combine(shared,@"native\render.raw.pack"))&&!File.Exists(Path.Combine(shared,@"native\prepared.txt")),"only undamaged shader packs with metadata");
        Check(!File.Exists(Path.Combine(shared,@"home\cache-darner\bad.dll"))&&!Directory.Exists(Path.Combine(shared,@"home\data"))&&File.ReadAllText(Path.Combine(old,@"home\data\saves\slot"))=="keep","saves and binaries excluded");
        Put(Path.Combine(shared,list),"new");RuntimeHome.Migrate(root);
        Check(File.ReadAllText(Path.Combine(shared,list))=="new","repeat launch keeps newer cache");
        string clean=Path.Combine(root,"clean");RuntimeHome.Migrate(clean);
        Check(Directory.Exists(Path.Combine(clean,"shared")),"fresh installation");
        string json="{\"tag_name\":\"v1.0.6\",\"draft\":false,\"prerelease\":false}";
        Check(Extras.Newer(json)=="v1.0.6"&&Extras.Newer(json.Replace("1.0.6","1.0.5"))==null&&Extras.Newer(json.Replace("false","true"))==null,"stable newer releases only");
        Updates.Store=Path.Combine(root,"updates");
        string hash=Extras.Hash(candidate);
        failed=false;try{Updates.Stage(candidate,"1.0.6",new string('0',64));}catch(InvalidDataException){failed=true;}
        Check(failed&&!Directory.Exists(Updates.Store),"bad digest rejected before activation");
        failed=false;try{Updates.Stage(candidate,"1.0.7",hash);}catch(InvalidDataException){failed=true;}
        Check(failed,"wrong file version rejected");
        string oldExe=Application.ExecutablePath;
        string oldEntry=Updates.Stage(oldExe,"1.0.5",Extras.Hash(oldExe));
        string next=Updates.Stage(candidate,"1.0.6",hash);
        Updates.Commit(oldEntry,"");
        string temp=Path.Combine(root,"download.partial");File.Copy(candidate,temp);
        Environment.SetEnvironmentVariable("AIZEN_TEST_ROOT",root);
        Updates.Install(temp,"v1.0.6",hash).GetAwaiter().GetResult();
        Check(Updates.Read().SequenceEqual(new[]{next,oldEntry})&&File.Exists(Path.Combine(root,"installed"))&&File.Exists(Path.Combine(root,"resumed")),"automatic install, startup and backup");
        Check(Updates.Flags(new[]{"--dashboard"},true)=="--forwarded --dashboard","forwarding preserves dashboard and future update checks");
        Check(Updates.Restore()==oldEntry&&Updates.Read()[0]==oldEntry,"previous version restored");
        Updates.Commit(next,oldEntry);
        File.AppendAllText(Updates.Managed(next),"modified");
        failed=false;try{Updates.Commit(next,oldEntry);}catch(InvalidDataException){failed=true;}
        Check(failed&&Updates.Restore()==oldEntry,"modified candidate rejected and rollback still works");
        Updates.Stage(candidate,"1.0.6",hash);
        Check(Extras.Hash(Updates.Managed(next))==hash,"fresh verified download repairs corrupted staging");
        Put(Path.Combine(root,"fail-probe"),"1");failed=false;
        try{Updates.Install(temp,"v1.0.6",hash).GetAwaiter().GetResult();}catch(IOException){failed=true;}
        Check(failed&&Updates.Read()[0]==oldEntry,"failed extraction preserves active version");
    }
}