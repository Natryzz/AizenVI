using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

static class Updates {
    internal static string Store=Path.Combine(RuntimeHome.Root,"updates");
    static string State {get{return Path.Combine(Store,RuntimeHome.Desktop?"desktop.txt":"active.txt");}}
    static readonly string VersionHere=typeof(Updates).Assembly.GetName().Version.ToString(3);
    internal static string Managed(string entry){
        if(entry==null||!Regex.IsMatch(entry,@"\A\d{1,5}\.\d{1,5}\.\d{1,5} [a-f0-9]{64}\z"))throw new InvalidDataException("Invalid update record.");
        return Path.Combine(Store,entry.Replace(' ','-'),"AizenVI.exe");
    }
    static string Verify(string entry){
        string path=Managed(entry);
        if(!File.Exists(path)||Extras.Hash(path)!=entry.Split(' ')[1]||
            FileVersionInfo.GetVersionInfo(path).ProductVersion!=entry.Split(' ')[0])
            throw new InvalidDataException("AizenVI update verification failed.");
        return path;
    }
    internal static string Stage(string source,string version,string digest){
        var entry=version+" "+digest;
        string dest=Managed(entry);
        if(Extras.Hash(source)!=digest || FileVersionInfo.GetVersionInfo(source).ProductVersion!=version)
            throw new InvalidDataException("Downloaded version or checksum did not match.");
        if(!String.Equals(source,dest,StringComparison.OrdinalIgnoreCase)){
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            if(!File.Exists(dest)||Extras.Hash(dest)!=digest){
                string temp=dest+"."+Guid.NewGuid().ToString("N")+".partial";
                try{
                    File.Copy(source,temp);
                    if(Extras.Hash(temp)!=digest)throw new InvalidDataException("Staging verification failed.");
                    if(File.Exists(dest))File.Replace(temp,dest,null);else File.Move(temp,dest);
                }finally{if(File.Exists(temp))File.Delete(temp);}
            }
        }
        Verify(entry);
        return entry;
    }
    internal static void Commit(string active,string previous){
        Verify(active);
        if(!String.IsNullOrEmpty(previous))Verify(previous);
        string temp=State+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllLines(temp,new[]{active,previous??""});
            if(File.Exists(State))File.Replace(temp,State,null);else File.Move(temp,State);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static string[] Read(){
        var lines=File.Exists(State)?File.ReadAllLines(State):new[]{"",""};
        if(lines.Length!=2)throw new InvalidDataException("Invalid AizenVI update state.");
        return lines;
    }
    internal static string Restore(){
        var pair=Read();
        if(pair[1]=="")throw new IOException("No previous automatic update is available.");
        Commit(pair[1],"");
        return pair[1];
    }
    static Process Open(string path,string args){
        var p=Process.Start(new ProcessStartInfo(path,args){WorkingDirectory=Path.GetDirectoryName(path),UseShellExecute=true});
        if(p==null)throw new IOException("Could not open the verified version.");
        return p;
    }
    internal static void Probe(string entry){
        using(var p=Open(Verify(entry),"--update-probe")){
            if(!p.WaitForExit(60000)||p.ExitCode!=0)throw new IOException("Runtime installation check failed. Your current launcher is still selected.");
        }
    }
    internal static string Flags(string[] args,bool forwarded){
        return (forwarded?"--forwarded":"--resume-update")+(RuntimeHome.Desktop?" --local-profile":"")+
            String.Concat(new[]{"--setup","--dashboard","--direct","--auto-workers"}.Where(x=>Array.IndexOf(args,x)>=0).Select(x=>" "+x));
    }
    internal static string[] Arguments=new string[0];
    static void Launch(string entry,bool forwarded=false){
        using(var p=Open(Verify(entry),Flags(Arguments,forwarded))){
            if(p.WaitForExit(1200)&&p.ExitCode!=0)throw new IOException("The new launcher could not start.");
        }
    }
    internal static async Task Install(string temp,string tag,string digest){
        string old=null,next=null;
        await Task.Run(delegate{
            RuntimeHome.RequireIdle();
            next=Stage(temp,tag.Substring(1),digest);
            string here=Application.ExecutablePath;
            old=Stage(here,VersionHere,Extras.Hash(here));
            Probe(next);
            try{
                using(var p=Open(Verify(next),"--install-update"+(RuntimeHome.Desktop?" --local-profile":""))){
                    if(!p.WaitForExit(90000)||p.ExitCode!=0)throw new IOException("Runtime installation failed.");
                }
                Commit(next,old);
            }catch{
                Distribution.Prepare(new string[0]);
                throw;
            }
        });
        try{Launch(next);}
        catch{Commit(old,"");Distribution.Prepare(new string[0]);throw;}
    }
    internal static bool Route(string[] args){
        Arguments=args;
        if(args.Contains("--resume-update")||args.Contains("--forwarded"))return false;
        bool undo=args.Contains("--rollback") || (Control.ModifierKeys&(Keys.Control|Keys.Shift))==(Keys.Control|Keys.Shift);
        if(undo){
            if(Read()[1]==""){MessageBox.Show("There is no earlier automatic update to restore.","AizenVI");return true;}
            if(MessageBox.Show("Restore the previous launcher? Your saves and settings will stay in place.","AizenVI",MessageBoxButtons.YesNo)==DialogResult.Yes)
                Launch(Restore());
            return true;
        }
        var pair=Read();
        if(pair[0]=="")return false;
        string active=pair[0].Split(' ')[0];
        if(active==VersionHere)return false;
        if(new Version(VersionHere)>new Version(active) && !String.Equals(Application.ExecutablePath,Managed(pair[0]),StringComparison.OrdinalIgnoreCase)){
            // A newer version was opened manually. A managed rollback leaves the old shortcut pointing at a higher build.
            if(!Application.ExecutablePath.StartsWith(Store+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return false;
        }
        try{Launch(pair[0],true);return true;}
        catch(Exception){
            if(pair[1]=="")throw;
            string earlier=Restore();
            MessageBox.Show("The selected build failed verification or startup. Restored the previous launcher.","AizenVI");
            Launch(earlier);
            return true;
        }
    }
}
