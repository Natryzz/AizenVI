using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

// Lists, creates and restores the two backup layouts AizenVI writes:
//   backups\AizenVI-<time>.zip   made by "Back up"
//   backups\<id>\saves           made when an import or a restore replaces a profile
static class SaveBackups {
    const int MaxEntries=30000;
    const long MaxBytes=2147483648L;
    internal sealed class Item {
        public string Path;public DateTime Time;public long Bytes;public bool Zip;
        public override string ToString(){
            return Time.ToString("g")+"     "+(Zip?"Archive":"Replaced profile")+"     "+(Bytes/1048576.0).ToString("F1")+" MB";
        }
    }
    static string Folder(string home){return System.IO.Path.Combine(home,"backups");}
    static bool Linked(string path){return (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0;}

    internal static List<Item> List(string home){
        var found=new List<Item>();
        string root=Folder(home);
        if(!Directory.Exists(root)||Linked(root))return found;
        foreach(var zip in new DirectoryInfo(root).GetFiles("AizenVI-*.zip"))
            if((zip.Attributes&FileAttributes.ReparsePoint)==0)
                found.Add(new Item{Path=zip.FullName,Time=zip.LastWriteTime,Bytes=zip.Length,Zip=true});
        foreach(var dir in new DirectoryInfo(root).GetDirectories()){
            string saves=System.IO.Path.Combine(dir.FullName,"saves");
            if((dir.Attributes&FileAttributes.ReparsePoint)!=0||!Directory.Exists(saves)||Linked(saves))continue;
            try{
                long bytes=new DirectoryInfo(saves).EnumerateFiles("*",SearchOption.AllDirectories).Sum(f=>f.Length);
                // The id holds the UTC time of the replacement. This also skips an interrupted restore.
                DateTime time;
                if(!Regex.IsMatch(dir.Name,@"\A\d{8}-\d{6}-[a-f0-9]{8}\z")||!DateTime.TryParseExact(dir.Name.Substring(0,15),"yyyyMMdd-HHmmss",
                    System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AssumeUniversal,out time))continue;
                found.Add(new Item{Path=saves,Time=time,Bytes=bytes});
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return found.OrderByDescending(x=>x.Time).ToList();
    }

    // The archive gets its final name only after every entry was read back and matched its source.
    internal static string Create(string home){
        string saves=System.IO.Path.Combine(home,@"data\7952987A\saves");
        if(!Directory.Exists(saves))return null;
        string root=Folder(home);Directory.CreateDirectory(root);
        if(Linked(root)||Linked(saves))throw new IOException("Linked save or backup folders are not supported.");
        string file=System.IO.Path.Combine(root,"AizenVI-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".zip"),temp=file+".partial";
        try{
            var hashes=new Dictionary<string,string>();
            using(var archive=ZipFile.Open(temp,ZipArchiveMode.Create)){
                var queue=new Queue<string>();queue.Enqueue(saves);
                while(queue.Count>0)foreach(string path in Directory.GetFileSystemEntries(queue.Dequeue())){
                    if(Linked(path))throw new IOException("Save directory contains a link.");
                    if(Directory.Exists(path)){queue.Enqueue(path);continue;}
                    string name="saves/"+path.Substring(saves.Length+1).Replace('\\','/');
                    hashes[name]=Extras.Hash(path);
                    archive.CreateEntryFromFile(path,name);
                }
            }
            if(hashes.Count==0)throw new IOException("No save files found.");
            using(var archive=ZipFile.OpenRead(temp)){
                if(archive.Entries.Count!=hashes.Count)throw new IOException("Backup verification failed.");
                foreach(var entry in archive.Entries)using(var data=entry.Open())
                    if(!hashes.ContainsKey(entry.FullName)||Extras.Hash(data)!=hashes[entry.FullName])
                        throw new IOException("A save changed during backup. Close the game and try again.");
            }
            File.Move(temp,file);
            return file;
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }

    // Archives can come from anywhere, so names and real sizes are checked before anything is written.
    static void Extract(string zip,string stage){
        long total=0;var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var buffer=new byte[81920];
        using(var archive=ZipFile.OpenRead(zip)){
            if(archive.Entries.Count>MaxEntries)throw new InvalidDataException("Too many files in this backup.");
            foreach(var entry in archive.Entries){
                string name=entry.FullName.Replace('\\','/');
                if(!Regex.IsMatch(name,@"\Asaves(/[A-Za-z0-9~_-]+)+\z")||name.Length>200||!names.Add(name))
                    throw new InvalidDataException("Unexpected file in this backup. Nothing was changed.");
                string dest=System.IO.Path.Combine(stage,name.Replace('/','\\'));
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(dest));
                using(var input=entry.Open())using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write)){
                    int n;
                    while((n=input.Read(buffer,0,buffer.Length))>0){
                        if((total+=n)>MaxBytes)throw new InvalidDataException("This backup exceeds 2 GiB.");
                        output.Write(buffer,0,n);
                    }
                }
            }
        }
    }

    // Import validates the slots, verifies the copy and keeps the replaced profile as a new backup,
    // so a restore can itself be undone.
    internal static string Restore(string path,string home){
        if(!List(home).Any(x=>String.Equals(x.Path,path,StringComparison.OrdinalIgnoreCase)))
            throw new IOException("This backup is no longer available.");
        if(Directory.Exists(path))return Extras.Import(path,home);
        string stage=System.IO.Path.Combine(Folder(home),"restore-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try{Extract(path,stage);return Extras.Import(stage,home);}
        finally{Directory.Delete(stage,true);}
    }

    // Antivirus and sync tools can hold a save for a moment. Windows refuses the move while they do.
    internal static void Move(string from,string to,int patience){
        var clock=System.Diagnostics.Stopwatch.StartNew();
        for(;;){
            try{Directory.Move(from,to);return;}
            catch(Exception e){
                if(!(e is IOException||e is UnauthorizedAccessException)||Directory.Exists(to)||!Directory.Exists(from)||clock.ElapsedMilliseconds>=patience)throw;
            }
            System.Threading.Thread.Sleep(100);
        }
    }

    internal static string RestoreDialog(Form owner,string home){
        var items=List(home);
        if(items.Count==0)return "No backups found.";
        using(var f=Extras.Panel("Restore saves",330)){
            var list=new ListBox{IntegralHeight=false,BorderStyle=BorderStyle.FixedSingle,BackColor=System.Drawing.SystemColors.Window,ForeColor=System.Drawing.SystemColors.WindowText};
            list.SetBounds(22,22,428,220);list.Items.AddRange(items.ToArray());list.SelectedIndex=0;f.Controls.Add(list);
            var cancel=Extras.ButtonAt(f,"Cancel",22,262,142,0);var restore=Extras.ButtonAt(f,"Restore",280,262,170,1);
            cancel.DialogResult=DialogResult.Cancel;restore.DialogResult=DialogResult.OK;f.CancelButton=cancel;
            if(f.ShowDialog(owner)!=DialogResult.OK||list.SelectedItem==null)return "";
            var item=(Item)list.SelectedItem;
            if(MessageBox.Show(owner,"Replace all current saves with the backup from "+item.Time.ToString("g")+"?\n\nYour current saves are kept as a new backup.","Restore saves",
                MessageBoxButtons.OKCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return "";
            owner.UseWaitCursor=true;
            try{Restore(item.Path,home);}finally{owner.UseWaitCursor=false;}
            return "Saves restored. Previous saves were kept as a backup.";
        }
    }
}
