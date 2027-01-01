using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

sealed class GameOption {
    public string Group,Section,Key,Title;
    public string[] Values;
    public string FileName {get{return Section=="menu"?"menu_style.ini":Section=="controls"?"controls.ini":"settings.ini";}}
    public GameOption(string line){
        var a=line.Split('\t');Group=a[0];Section=a[1];Key=a[2];Title=a[3];Values=a[4].Split('|');
        if(Values.Any(string.IsNullOrEmpty)||!Regex.IsMatch(Key,@"^\w+$"))throw new InvalidDataException(Key);
    }
    public string Format(string v){
        if(v=="default"||v=="")return "Default";
        if(Key=="prompts"){
            if(v=="xbox")return "Xbox";
            if(v=="playstation")return "PlayStation";
            if(v=="keys")return "Keyboard";
        }
        if(Key=="upscaler"&&v=="off")return "Game default (TAAU)";
        if(Key=="reflex"&&v=="boost")return "On + Boost";
        if(Key=="frame_generator"&&v=="xess")return "XeSS";
        if(v=="dlss"||v=="fsr"||v=="taa")return v.ToUpperInvariant();
        if(Values.Length<=3&&Values.Contains("0")&&Values.Contains("1")&&Values.All(t=>t=="0"||t=="1"||t=="auto")&&v!="auto")return v=="1"?"On":"Off";
        if(Key=="frame_rate"&&v!="unlimited")return v+" FPS";
        if(Key=="stream_budget"||Key=="card_budget")return v+" MB";
        if(Key=="aniso")return v+"x";
        if(Key=="resolution")return v.Replace("x"," × ");
        if(Key=="vibration_strength"||Key=="trigger_vibration_strength"||Key=="lt_strength"||Key=="rt_strength")return v+"%";
        return char.ToUpperInvariant(v[0])+v.Substring(1);
    }
}
sealed class GameSettings {
    public readonly string Root;
    public readonly List<GameOption> Options=new List<GameOption>();
    public readonly Dictionary<string,string> Changes=new Dictionary<string,string>();
    readonly Dictionary<string,string> originals=new Dictionary<string,string>(),values=new Dictionary<string,string>();
    readonly Dictionary<string,bool> bom=new Dictionary<string,bool>();
    static readonly UTF8Encoding Utf=new UTF8Encoding(false,true);
    public GameSettings(string folder){
        Root=folder;
        using(var reader=new StreamReader(typeof(GameSettings).Assembly.GetManifestResourceStream("Options.tsv"),Utf)){
            string line;while((line=reader.ReadLine())!=null)if(line.Length>0)Options.Add(new GameOption(line));
        }
        Read();
    }
    static string ReadFile(string path,out bool marked){
        marked=false;if(!File.Exists(path))return null;
        var bytes=File.ReadAllBytes(path);
        if(bytes.Length>4194304)throw new IOException("The settings file is unexpectedly large.");
        string s=Utf.GetString(bytes);if(s.Contains("\0"))throw new IOException("Only UTF-8 settings can be edited.");
        marked=s.StartsWith("\uFEFF",StringComparison.Ordinal);
        return marked?s.Substring(1):s;
    }
    public static bool Configured(string path,string key){
        if(!File.Exists(path))return false;
        var line=File.ReadLines(path).Select(l=>l.Split(';','#')[0].Split('=')).LastOrDefault(a=>a.Length==2&&a[0].Trim().Equals(key,StringComparison.OrdinalIgnoreCase));
        return line!=null&&line[1].Trim()!=""&&!line[1].Trim().Equals("default",StringComparison.OrdinalIgnoreCase);
    }
    public void Read(){
        values.Clear();originals.Clear();Changes.Clear();
        foreach(string file in Options.Select(o=>o.FileName).Distinct()){
            bool marker;string s=ReadFile(Path.Combine(Root,file),out marker);
            originals[file]=s;bom[file]=marker;
            foreach(string row in (s??"").Split('\n')){
                string t=row.Trim();int pos=t.IndexOf('=');
                if(pos<1||t.StartsWith(";")||t.StartsWith("#"))continue;
                string val=t.Substring(pos+1).Trim();
                if(file!="menu_style.ini")val=val.Split(';','#')[0].Trim();
                values[file+"/"+t.Substring(0,pos).Trim().ToLowerInvariant()]=val;
            }
        }
    }
    public string Current(GameOption option){
        string v;if(Changes.TryGetValue(option.Key,out v))return v;
        return values.TryGetValue(option.FileName+"/"+option.Key,out v)&&v!=""?v:"default";
    }
    public void Choose(GameOption option,string v){
        if(v!="default"&&!option.Values.Contains(v))throw new InvalidDataException(option.Key);
        Changes.Remove(option.Key);if(Current(option)!=v)Changes.Add(option.Key,v);
    }
    static string Update(string text,GameOption option,string v){
        string nl=text.Contains("\r\n")?"\r\n":"\n";
        var lines=text.Split('\n').ToList();
        int index=-1,at=-1;bool inside=false;
        for(int i=0;i<lines.Count;i++){
            var line=lines[i].Trim();
            if(line.StartsWith("["))inside=line.Equals("["+option.Section+"]",StringComparison.OrdinalIgnoreCase);
            if(inside)at=i+1;
            int eq=line.IndexOf('=');
            if(eq<1||!line.Substring(0,eq).Trim().Equals(option.Key,StringComparison.OrdinalIgnoreCase))continue;
            if(index>=0)throw new IOException("Duplicate key in "+option.FileName+" — "+option.Key);
            index=i;
        }
        bool main=option.FileName=="settings.ini";
        if(index>=0){
            string row=lines[index];int start=row.IndexOf('=')+1;
            int end=option.Section=="menu"?-1:row.IndexOfAny(new[]{';','#'},start);
            if(end<0)end=row.TrimEnd('\r').Length;
            if(!main&&v=="default"){
                if(end<row.TrimEnd('\r').Length)lines[index]=row.Substring(end);else lines.RemoveAt(index);
            }else{
                while(start<end&&char.IsWhiteSpace(row[start]))start++;
                while(end>start&&char.IsWhiteSpace(row[end-1]))end--;
                lines[index]=row.Substring(0,start)+v+row.Substring(end);
            }
            return string.Join("\n",lines);
        }
        string entry=option.Key+" = "+v;
        if(main&&at>0&&at<lines.Count){
            lines.Insert(at,entry+nl.TrimEnd('\n'));return string.Join("\n",lines);
        }
        if(text.Length>0&&!text.EndsWith("\n"))text+=nl;
        if(main&&at<0)text+="["+option.Section+"]"+nl;
        return text+entry+nl;
    }
    public void Save(){
        if(Changes.Count==0)return;
        if(Process.GetProcessesByName("suspect-native").Length>0)throw new IOException("Close the game before saving.");
        Directory.CreateDirectory(Root);
        var pending=new Dictionary<string,string>();var applied=new List<string>();
        string suffix=".aizen-"+Guid.NewGuid().ToString("N");
        try{
            foreach(var opt in Options.Where(o=>Changes.ContainsKey(o.Key))){
                string f=opt.FileName,current;
                if(!pending.TryGetValue(f,out current))current=originals[f]??"";
                pending[f]=Update(current,opt,Changes[opt.Key]);
            }
            foreach(var item in pending){
                string p=Path.Combine(Root,item.Key);
                File.WriteAllText(p+suffix,item.Value,new UTF8Encoding(bom[item.Key],true));
            }
            foreach(string name in pending.Keys){
                string p=Path.Combine(Root,name);bool marked;
                if(ReadFile(p,out marked)!=originals[name]||marked!=bom[name])throw new IOException(name+" changed outside the dashboard. Reload before saving.");
                if(originals[name]==null)File.Move(p+suffix,p);
                else File.Replace(p+suffix,p,p+suffix+".bak");
                applied.Add(name);
            }
        }catch{
            foreach(string name in applied){
                string p=Path.Combine(Root,name);
                if(originals[name]!=null)File.Replace(p+suffix+".bak",p,null);
                else if(File.ReadAllText(p)==pending[name])File.Delete(p);
            }
            throw;
        }finally{foreach(string name in pending.Keys){string p=Path.Combine(Root,name)+suffix;if(File.Exists(p))File.Delete(p);}}
        Read();
    }
}