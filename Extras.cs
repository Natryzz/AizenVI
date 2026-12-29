using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Drawing;
using System.Net;
using System.Windows.Forms;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Collections.Generic;

static class Extras {
#if LOCAL_DESKTOP
    public static readonly string Home=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"home");
#else
    public static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"app.aizeniv.build");
#endif
    public static string Hash(string path){
        using(var sha=SHA256.Create())using(var f=File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant();
    }
    static void Regular(string path){
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked folders and files are not supported.");
    }
    public static string FindSaves(string picked){
        foreach(string rel in new[]{"","saves","Save",@"7952987A\saves",@"data\7952987A\saves",@"home\data\7952987A\saves"}){
            string dir=Path.GetFullPath(Path.Combine(picked,rel)).TrimEnd('\\');
            if(Directory.Exists(Path.Combine(dir,@"0009000000000001\00000000-0000-0000-0000-00007952987a")))return dir;
        }
        throw new IOException("Select the original Save or saves folder with a compatible 7952987A profile.");
    }
    public static string Import(string source,string home){
        source=FindSaves(source);
        string parent=Path.Combine(home,@"data\7952987A"),dest=Path.Combine(parent,"saves");
        if((dest+"\\").StartsWith(source+"\\",StringComparison.OrdinalIgnoreCase)||(source+"\\").StartsWith(dest+"\\",StringComparison.OrdinalIgnoreCase))
            throw new IOException("Select a different source folder.");
        Directory.CreateDirectory(parent);
        Regular(home);Regular(Path.Combine(home,"data"));Regular(parent);Regular(source);
        if(Directory.Exists(dest))Regular(dest);
        string id=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8);
        string stage=Path.Combine(parent,"import-"+id),backup=Path.Combine(home,"backups",id,"saves");
        var queue=new Queue<string>();queue.Enqueue(source);
        var files=new List<string>();long total=0;int entries=0;bool slot=false;
        while(queue.Count>0){
            foreach(string file in Directory.EnumerateFileSystemEntries(queue.Dequeue())){
                Regular(file);
                string rel=file.Substring(source.Length+1);
                if(++entries>30000||rel.Length>180)throw new IOException("Unexpected save folder structure.");
                if(Directory.Exists(file)){queue.Enqueue(file);continue;}
                if(!Regex.IsMatch(Path.GetFileName(file),@"^(manifest|blobs|[0-9]+)$",RegexOptions.IgnoreCase))throw new IOException("Unexpected file in save folder. Import cancelled.");
                if((total+=new FileInfo(file).Length)>2147483648L)throw new IOException("Save folder exceeds 2 GiB.");
                if(Regex.IsMatch(rel,@"^0009000000000001\\00000000-0000-0000-0000-00007952987a\\SARC\d+~[a-f0-9]+\\v\d+\\manifest$",RegexOptions.IgnoreCase)
                    &&new FileInfo(file).Length>0&&File.Exists(Path.Combine(Path.GetDirectoryName(file),"0")))slot=true;
                files.Add(rel);
            }
        }
        if(!slot)throw new IOException("No compatible save slot was found. Current saves are unchanged.");
        bool moved=false;
        try{
            foreach(string rel in files){
                string a=Path.Combine(source,rel),b=Path.Combine(stage,rel);
                Directory.CreateDirectory(Path.GetDirectoryName(b));File.Copy(a,b,false);
                if(Hash(a)!=Hash(b))throw new IOException("Save verification failed. Close the other launcher and try again.");
            }
            if(Directory.Exists(dest)){
                Directory.CreateDirectory(Path.GetDirectoryName(backup));Regular(Path.Combine(home,"backups"));
                Directory.Move(dest,backup);moved=true;
            }
            try{Directory.Move(stage,dest);}
            catch{if(moved&&!Directory.Exists(dest))Directory.Move(backup,dest);throw;}
            return moved?backup:null;
        }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
    }
    public static void ImportDialog(Form owner){
        try{
            using(var picker=new FolderBrowserDialog{Description="Choose your previous launcher's saves folder",ShowNewFolderButton=false}){
                if(picker.ShowDialog(owner)!=DialogResult.OK)return;
                string src=FindSaves(picker.SelectedPath);
                if(MessageBox.Show(owner,"Import the entire save profile from\n"+src+"?\n\nExisting AizenVI saves will be backed up and replaced. Close other launchers first.","Import saves",MessageBoxButtons.OKCancel,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
                owner.UseWaitCursor=true;
                string backup=Import(src,Home);
                MessageBox.Show(owner,backup==null?"Saves imported.":"Saves imported.\nPrevious saves backed up at\n"+backup,"AizenVI");
            }
        }catch(Exception e){MessageBox.Show(owner,e.Message,"Save import");}
        finally{owner.UseWaitCursor=false;}
    }
    public static Button ButtonAt(Form f,string title,int left,int top,int width,int kind){
        var b=new ActionTile{Text=title,Kind=kind};b.SetBounds(left,top,width,50);f.Controls.Add(b);return b;
    }
    static Form Panel(string name,int h){
        return new Form{Text="AizenVI  /  "+name,ClientSize=new Size(472,h),StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false,BackColor=PaintKit.Ink,Font=new Font("Segoe UI",10)};
    }
    static Label Line(Form f,string title,int top,int width){
        var label=new Label{Text=title,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};label.SetBounds(22,top,width,48);f.Controls.Add(label);return label;
    }
    static void Browse(string url){Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
    static void Intel(){
        string temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".zip");
        string target=Path.Combine(Home,"xess"),stage=target+"-"+Guid.NewGuid().ToString("N");
        try{
            using(var web=new WebClient()){web.Headers["User-Agent"]="AizenVI";web.DownloadFile("https://github.com/intel/xess/releases/download/v3.0.2/XeSS_SDK_3.0.2.zip",temp);}
            if(Hash(temp)!="88b8a373f30e33f3558a77a93e634f11b8132fc3047ea1a8edeead32b8471990")throw new IOException("XeSS archive checksum mismatch.");
            Directory.CreateDirectory(stage);
            using(var zip=ZipFile.OpenRead(temp)){
                foreach(var name in new[]{"bin/libxell.dll","bin/libxess.dll","bin/libxess_fg.dll","LICENSE.txt","third-party-programs.txt"}){
                    var e=zip.Entries.FirstOrDefault(x=>("/"+x.FullName.Replace('\\','/')).EndsWith("/"+name,StringComparison.OrdinalIgnoreCase));
                    if(e==null){if(name=="third-party-programs.txt")continue;throw new IOException("Missing "+name);}
                    e.ExtractToFile(Path.Combine(stage,Path.GetFileName(name)));
                }
            }
            string old=target+".previous-"+Guid.NewGuid().ToString("N");
            if(Directory.Exists(target))Directory.Move(target,old);
            try{Directory.Move(stage,target);}catch{if(Directory.Exists(old)&&!Directory.Exists(target))Directory.Move(old,target);throw;}
        }finally{if(File.Exists(temp))File.Delete(temp);if(Directory.Exists(stage))Directory.Delete(stage,true);}
    }
    public static void Runtimes(Form owner,string dir){
        using(var f=Panel("Runtimes",356)){
            Line(f,"Direct3D 12 and SDL3 are bundled.",4,420);
            string[] names={"Microsoft Visual C++ x64","NVIDIA DLSS","AMD FSR","Intel XeSS"};
            string[] markers={Path.Combine(Environment.SystemDirectory,"vcruntime140_1.dll"),Path.Combine(Home,@"nvidia-sdk\Streamline\bin\x64\nvngx_dlss.dll"),Path.Combine(Home,@"amd-fidelityfx\amd_fidelityfx_loader_dx12.dll"),Path.Combine(Home,@"xess\libxess_fg.dll")};
            var status=Line(f,"GPU runtimes are optional.",299,430);
            bool busy=false;
            f.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy)e.Cancel=true;};
            for(int i=0;i<4;i++){
                int idx=i;
                Line(f,names[i],54+i*60,245);
                var btn=ButtonAt(f,i==0?"Get installer":File.Exists(markers[i])?"Repair":"Install",275,54+i*60,170,0);
                btn.Click+=async delegate{
                    if(busy)return;
                    try{
                        if(idx==0){Browse("https://aka.ms/vs/17/release/vc_redist.x64.exe");return;}
                        busy=true;status.Text="Installing "+names[idx]+"...";btn.Enabled=false;
                        await Task.Run(delegate{
                            if(idx==3){Intel();return;}
                            var psi=new ProcessStartInfo(Path.Combine(dir,"suspect-native.exe"),idx==1?"get-dlss":"get-fsr"){WorkingDirectory=dir,CreateNoWindow=true,UseShellExecute=false};
                            psi.EnvironmentVariables["SUSPECT_NATIVE_HOME"]=Home;
                            using(var proc=Process.Start(psi)){proc.WaitForExit();if(proc.ExitCode!=0)throw new IOException("Download failed. Check your connection and try again.");}
                        });
                        if(!File.Exists(markers[idx]))throw new IOException("Installation could not be verified.");
                        btn.Text="Repair";status.Text=names[idx]+" installed.";
                    }catch(Exception e){MessageBox.Show(f,e.Message,"Runtime installation");status.Text="Installation failed.";}
                    finally{btn.Enabled=true;busy=false;}
                };
            }
            f.ShowDialog(owner);
        }
    }
    const string Repo="https://github.com/Natryzz/AizenVI";
    public static string Newer(string json){
        var js=new JavaScriptSerializer();
        var data=js.Deserialize<Dictionary<string,object>>(json);
        if(!object.Equals(data["draft"],false)||!object.Equals(data["prerelease"],false))return null;
        string tag=data["tag_name"] as string;
        Version next;
        if(tag==null||!Regex.IsMatch(tag,@"^v\d+\.\d+\.\d+$")||!Version.TryParse(tag.Substring(1),out next)||next<=typeof(Extras).Assembly.GetName().Version)return null;
        return tag;
    }
    public static string AssetHash(string json,string tag){
        var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
        if(!object.Equals(data["tag_name"],tag)||!data.ContainsKey("assets"))return null;
        string name="AizenVI-"+tag.Substring(1)+"-win-x64.exe";
        foreach(var obj in (System.Collections.IEnumerable)data["assets"]){
            var asset=obj as Dictionary<string,object>;
            if(asset==null||!object.Equals(asset["name"],name)||!asset.ContainsKey("digest"))continue;
            string digest=asset["digest"] as string;
            if(digest!=null&&Regex.IsMatch(digest,@"^sha256:[a-fA-F0-9]{64}$"))return digest.Substring(7).ToLowerInvariant();
        }
        return null;
    }
    static async Task DownloadUpdate(Form owner,Label status,string tag,string expected){
        string name="AizenVI-"+tag.Substring(1)+"-win-x64.exe";
        string url=Repo+"/releases/download/"+tag+"/"+name;
        using(var dialog=new SaveFileDialog{FileName=name,Filter="AizenVI application|*.exe",OverwritePrompt=true}){
            if(dialog.ShowDialog(owner)!=DialogResult.OK)return;
            string final=dialog.FileName;
            if(File.Exists(final))throw new IOException("Choose a new filename. The running copy will stay intact.");
            string temp=final+"."+Guid.NewGuid().ToString("N")+".partial";
            try{
                using(var web=new WebClient()){
                    web.Headers["User-Agent"]="AizenVI";
                    web.DownloadProgressChanged+=delegate(object sender,DownloadProgressChangedEventArgs e){status.Text="Downloading    "+e.ProgressPercentage+"%";};
                    await web.DownloadFileTaskAsync(new Uri(url),temp);
                }
                if(await Task.Run(()=>Hash(temp))!=expected)throw new IOException("Download verification failed.");
                File.WriteAllText(temp+":Zone.Identifier","[ZoneTransfer]\r\nZoneId=3\r\nHostUrl="+url+"\r\n");
                File.Move(temp,final);
                MessageBox.Show(owner,"Verified download. Open this file to use the update:\n"+final,"AizenVI");
                owner.DialogResult=DialogResult.OK;
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
    public static bool CheckUpdate(){
        try{
            var task=Task.Run(delegate{
                var req=(HttpWebRequest)WebRequest.Create("https://api.github.com/repos/Natryzz/AizenVI/releases/latest");
                req.UserAgent="AizenVI/1.0.0";req.Timeout=2500;req.ReadWriteTimeout=2500;
                using(var res=req.GetResponse())using(var sr=new StreamReader(res.GetResponseStream()))return sr.ReadToEnd();
            });
            if(!task.Wait(2800))return false;
            string tag=Newer(task.Result);
            if(tag==null)return false;
            string digest=AssetHash(task.Result,tag);
            using(var f=Panel("Update",176)){
                Line(f,"AizenVI "+tag.Substring(1)+" is available.",8,430).Font=new Font("Segoe UI",14,FontStyle.Bold);
                var status=Line(f,digest==null?"Open the official release page on GitHub.":"Download the new version or keep playing.",50,430);
                var skip=ButtonAt(f,"Skip",21,105,142,0);
                var update=ButtonAt(f,"Update",265,105,185,1);
                skip.DialogResult=DialogResult.Cancel;
                bool busy=false;
                f.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy)e.Cancel=true;};
                update.Click+=async delegate{
                    try{
                        if(digest==null){Browse(Repo+"/releases/tag/"+tag);f.DialogResult=DialogResult.OK;return;}
                        busy=true;update.Enabled=skip.Enabled=false;
                        await DownloadUpdate(f,status,tag,digest);
                    }catch(Exception e){status.Text="Update failed. You can still skip.";MessageBox.Show(f,e.Message,"AizenVI");}
                    finally{busy=false;update.Enabled=skip.Enabled=true;}
                };
                f.CancelButton=skip;f.AcceptButton=update;
                return f.ShowDialog()==DialogResult.OK;
            }
        }catch(Exception){return false;}
    }
}