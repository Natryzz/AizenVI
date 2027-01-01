using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

// One readable text file for bug reports. It stays on this PC: nothing here opens a connection.
// Saves, dumps, screenshots and game files are never read.
static class SupportReport {
    const int Kept=10,LogBytes=4*1024*1024;

    internal sealed class Redactor {
        readonly List<KeyValuePair<Regex,string>> rules=new List<KeyValuePair<Regex,string>>();
        static Regex Word(string text){return new Regex(@"(?<![\p{L}\p{N}])"+Regex.Escape(text)+@"(?![\p{L}\p{N}])",RegexOptions.IgnoreCase);}
        void Add(Regex rule,string with){rules.Add(new KeyValuePair<Regex,string>(rule,with));}
        internal Redactor(string profile,string user,string machine,string game){
            // Longest and most specific first.
            foreach(var known in new[]{new[]{game,"<GAME>"},new[]{profile,"<USER>"}})
                if(!String.IsNullOrEmpty(known[0])&&known[0].Length>3)foreach(string form in new[]{known[0],known[0].Replace('\\','/')})
                    Add(new Regex(Regex.Escape(form.TrimEnd('\\','/'))+@"(?![\p{L}\p{N}])",RegexOptions.IgnoreCase),known[1]);
            Add(new Regex(@"(?i)\b(token|secret|password|passwd|authorization|api[_-]?key|webhook)\b(\s*[=:]\s*)(bearer\s+)?\S+"),"$1$2<REDACTED>");
            Add(new Regex(@"(?i)\bbearer\s+\S+"),"<REDACTED>");
            Add(new Regex(@"https?://\S+"),"<URL>");
            Add(new Regex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}"),"<EMAIL>");
            // Any other absolute path keeps only its last part.
            Add(new Regex(@"(?<![A-Za-z])[A-Za-z]:[\\/](?:[^\\/:*?""<>|;,\r\n]+[\\/])*"),@"<PATH>\");
            Add(new Regex(@"(?<![\\\w>])\\\\[^\\/:*?""<>|;,\s]+\\(?:[^\\/:*?""<>|;,\r\n]+\\)*"),@"<PATH>\");
            Add(new Regex(@"(?<![\d.])(?:(?:25[0-5]|2[0-4]\d|1?\d?\d)\.){3}(?:25[0-5]|2[0-4]\d|1?\d?\d)(?![\d.])"),"<IP>");
            foreach(var name in new[]{new[]{user,"<USER>"},new[]{machine,"<PC>"}})
                if(!String.IsNullOrEmpty(name[0]))Add(Word(name[0]),name[1]);
        }
        internal string Clean(string text){
            foreach(var rule in rules)text=rule.Key.Replace(text,rule.Value);
            return text;
        }
    }

    static string Tail(string path){
        using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            bool cut=f.Length>LogBytes;
            if(cut)f.Seek(-LogBytes,SeekOrigin.End);
            using(var reader=new StreamReader(f,Encoding.UTF8)){
                if(cut)reader.ReadLine();
                return reader.ReadToEnd();
            }
        }
    }
    // Repeated messages become one line with a count. Numbers are ignored when comparing.
    internal static IEnumerable<string> Problems(IEnumerable<string> lines){
        var count=new Dictionary<string,int>();var first=new List<KeyValuePair<string,string>>();
        foreach(string line in lines){
            var m=Regex.Match(line,@"\s(WARN|ERROR)\s+(.*)$");
            if(!m.Success)continue;
            string text=m.Groups[1].Value+" "+m.Groups[2].Value,shape=Regex.Replace(text,@"0x[0-9A-Fa-f]+|\d+","#");
            int n;count.TryGetValue(shape,out n);count[shape]=n+1;
            if(n==0)first.Add(new KeyValuePair<string,string>(shape,text.Length>500?text.Substring(0,500)+"…":text));
        }
        return first.OrderByDescending(x=>x.Key.StartsWith("ERROR")).Take(80).Select(x=>count[x.Key]+"x  "+x.Value);
    }
    static IEnumerable<string> Cards(){
        var found=new List<string>();
        try{
            using(var root=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                if(root!=null)foreach(string name in root.GetSubKeyNames().Where(n=>Regex.IsMatch(n,@"\A\d{4}\z")))
                    using(var key=root.OpenSubKey(name))if(key!=null&&key.GetValue("DriverDesc")!=null){
                        object memory=key.GetValue("HardwareInformation.qwMemorySize");
                        found.Add(key.GetValue("DriverDesc")+"   driver "+key.GetValue("DriverVersion")+(memory is long?"   "+((long)memory>>20)+" MiB":""));
                    }
        }catch(Exception e){found.Add("Not readable ("+e.GetType().Name+")");}
        return found.Distinct();
    }
    static string Value(string key,string name){
        try{return Convert.ToString(Registry.GetValue(key,name,"unknown")??"unknown").Trim();}catch(Exception){return "unknown";}
    }
    static string Space(string path){
        try{return (new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace>>30)+" GiB free";}catch(Exception){return "unknown";}
    }

    internal static string Build(Profile profile,string dir,string home,Redactor redactor){
        var s=new StringBuilder();
        Action<string> head=t=>s.AppendLine().AppendLine("== "+t);
        s.AppendLine("AizenVI support report   "+DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm")+" UTC");
        s.AppendLine("Personal names, paths, addresses and tokens are removed automatically. Read it before you share it.");
        head("Version");
        s.AppendLine("Launcher "+typeof(SupportReport).Assembly.GetName().Version.ToString(3));
        string engine=Path.Combine(dir,"suspect-native.exe");
        s.AppendLine("Engine SHA-256 "+(File.Exists(engine)?Extras.Hash(engine):"missing"));
        s.AppendLine("Preset "+profile.Label+"   Game folder "+(Profile.Find(profile.Folder)==""?"not found":"found"));
        head("PC");
        const string windows=@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
        s.AppendLine("Windows build "+Value(windows,"CurrentBuildNumber")+"."+Value(windows,"UBR"));
        s.AppendLine("CPU "+Value(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString")+"   "+Environment.ProcessorCount+" threads");
        s.AppendLine("Memory "+DriveProfile.PhysicalMiB()+" MiB");
        foreach(string card in Cards())s.AppendLine("GPU "+card);
        s.AppendLine("Cache drive "+Space(dir)+"   Save drive "+Space(home));
        head("Changed settings");
        try{
            var settings=new GameSettings(Path.Combine(home,@"data\7952987A"));
            foreach(var o in settings.Options.Where(o=>settings.Current(o)!="default"))s.AppendLine(o.Key+" = "+settings.Current(o));
        }catch(Exception e){s.AppendLine("Not readable. "+e.Message);}
        string logs=Path.Combine(home,"logs");
        Func<string,IEnumerable<string>> newest=pattern=>Directory.Exists(logs)?
            Directory.GetFiles(logs,pattern).OrderByDescending(f=>File.GetLastWriteTimeUtc(f)).Take(1):new string[0];
        head("Recent launches");
        foreach(string file in newest("Aizen-startup.log")){
            var rows=Tail(file).Split('\n');
            foreach(string row in rows.Skip(Math.Max(0,rows.Length-40)))s.AppendLine(row.TrimEnd());
        }
        foreach(string file in newest("suspect-native-play-*-native.log")){
            head("Last session");
            s.AppendLine(Path.GetFileName(file));
            string summary=Play.SessionSummary(file);
            s.AppendLine(summary==""?"No complete world intervals.":summary.TrimEnd());
            head("Warnings and errors");
            string last=Tail(file);
            foreach(string row in Problems(last.Split('\n').Select(x=>x.TrimEnd())))s.AppendLine(row);
        }
        return redactor.Clean(s.ToString());
    }
    internal static string Create(Profile profile,string dir,string home){
        string folder=Path.Combine(home,"reports");Directory.CreateDirectory(folder);
        if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new IOException("Check the reports folder.");
        var redactor=new Redactor(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),Environment.UserName,Environment.MachineName,profile.Folder);
        string file=Path.Combine(folder,"AizenVI-report-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".txt");
        File.WriteAllText(file,Build(profile,dir,home,redactor),new UTF8Encoding(true));
        foreach(var old in new DirectoryInfo(folder).GetFiles("AizenVI-report-*.txt").OrderByDescending(f=>f.Name,StringComparer.Ordinal).Skip(Kept))
            try{old.Delete();}catch(IOException){}catch(UnauthorizedAccessException){}
        return file;
    }
}
