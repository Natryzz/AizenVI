using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;

static class RuntimeHome {
    internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AizenVI");
    internal static bool Desktop;
    internal static readonly string Local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"AizenVI","engine");
    internal static string Shared {get{return Desktop?Local:Path.Combine(Root,"shared");}}
    // Darner's own cache where this PC has one: the same engine has the same use for it, and nothing is compiled twice.
    static readonly string Theirs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"darner\cache-next");
    internal static string Cache(string runtime){return Desktop&&Directory.Exists(Theirs)?Theirs:Path.Combine(runtime,@"home\cache-darner");}
    internal static void RequireClosed(){
        foreach(var running in Process.GetProcessesByName("darner"))using(running)
            if(!running.HasExited)throw new IOException("Close the game before replacing saves.");
    }
    internal static void RequireIdle(){
        foreach(var name in new[]{"darner","darner-native"})
            foreach(var running in Process.GetProcessesByName(name))using(running)
                if(!running.HasExited)throw new IOException("Close the game and wait for preparation to finish before opening AizenVI.");
    }
    static void Plain(string path){
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Cannot migrate a linked cache. "+path);
    }
    // All writes go into a staging tree. The legacy installation remains usable.
    static void CopyFile(string from,string to){
        Plain(from);
        if(File.Exists(to)){
            Plain(to);
            if(new FileInfo(from).Length==new FileInfo(to).Length && Extras.Hash(from)==Extras.Hash(to))return;
        }
        File.Copy(from,to,true);
        if(new FileInfo(from).Length!=new FileInfo(to).Length || Extras.Hash(from)!=Extras.Hash(to))
            throw new IOException("Cache changed during migration. Close the game and retry.");
    }
    static void CopyTree(string from,string to){
        Plain(from);
        Directory.CreateDirectory(to);
        Plain(to);
        foreach(var item in Directory.GetFileSystemEntries(from)){
            Plain(item);
            var target=Path.Combine(to,Path.GetFileName(item));
            if(Directory.Exists(item))CopyTree(item,target);
            else if(!new[]{".exe",".dll",".cmd",".bat",".ps1",".lnk",".tmp",".lock"}.Contains(Path.GetExtension(item),StringComparer.OrdinalIgnoreCase))
                CopyFile(item,target);
        }
    }
    internal static void Migrate(string root){
        string shared=Path.Combine(root,"shared");
        if(Directory.Exists(shared)){Plain(shared);return;}
        string old=Path.Combine(root,"1.0.0");
        if(!Directory.Exists(old)){Directory.CreateDirectory(shared);return;}
        Plain(old);
        string work=Path.Combine(root,"migration-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try{
            var home=Path.Combine(old,"home");
            if(Directory.Exists(home))Plain(home);
            if(Directory.Exists(Cache(old)))CopyTree(Cache(old),Cache(work));
            var native=Path.Combine(old,"native");
            if(Directory.Exists(native)){
                Plain(native);
                Directory.CreateDirectory(Path.Combine(work,"native"));
                foreach(var name in new[]{"render.pack","render.raw.pack","render.pipelines"}){
                    string path=Path.Combine(native,name);
                    if(!File.Exists(path)||!File.Exists(path+".from")||File.Exists(path+".damaged"))continue;
                    var dest=Path.Combine(work,"native",name);
                    CopyFile(path,dest);
                    CopyFile(path+".from",dest+".from");
                }
            }
            // prepared.txt is path-bound. Let the engine check the new location once.
            Directory.Move(work,shared);
        }finally{
            if(Directory.Exists(work))Directory.Delete(work,true);
        }
    }
    internal static void Ensure(){
        if(Desktop){
            if(!File.Exists(Path.Combine(Local,"AizenVI.local"))||!File.Exists(Path.Combine(Local,"AizenVI.controller")))
                throw new IOException("Local desktop profile missing.");
            return;
        }
        if(!Directory.Exists(Path.Combine(Root,"1.0.0"))||Directory.Exists(Shared)){Migrate(Root);return;}
        using(var dialog=new Form{Text="AizenVI",Width=420,Height=140,StartPosition=FormStartPosition.CenterScreen,
            FormBorderStyle=FormBorderStyle.FixedDialog,ControlBox=false}){
            dialog.Controls.Add(new Label{Text="Bringing your shader and pipeline cache forward…",AutoSize=true,Left=22,Top=20});
            dialog.Controls.Add(new ProgressBar{Style=ProgressBarStyle.Marquee,Left=22,Width=356,Top=54,Height=10});
            Exception error=null;
            dialog.Shown+=async delegate{
                try{await Task.Run(()=>Migrate(Root));}catch(Exception e){error=e;}finally{dialog.Close();}
            };
            dialog.ShowDialog();
            if(error!=null)throw new IOException("Cache migration failed. Your original files are still in place. "+error.Message,error);
        }
    }
}
