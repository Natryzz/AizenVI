using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// Reads past play sessions out of the engine's own logs. Nothing is written and nothing leaves the PC.
static class Sessions {
    sealed class Reading {public DateTime At;public double Fps,Long,Cpu;public int Draws,Card,Room,Beside;}
    static readonly Regex Frames=new Regex(@"render::frames: ([\d.]+) fps.*?longest ([\d.]+) ms.*?(\d+) of (\d+) MiB on the card, (\d+) beside",RegexOptions.Compiled);
    static readonly Regex Draws=new Regex(@"(\d+) draws/frame",RegexOptions.Compiled),Cpu=new Regex(@"Aizen interval:.*? cpu=([\d.]+)",RegexOptions.Compiled);
    const int World=1500;     // fewer objects than this is a menu or a loading screen
    static double N(string s){return double.Parse(s,CultureInfo.InvariantCulture);}
    public static object[] Latest(string folder,int count){
        var found=new List<object>();
        if(!Directory.Exists(folder))return found.ToArray();
        foreach(var file in new DirectoryInfo(folder).GetFiles("*-play-*-native.log").OrderByDescending(f=>f.LastWriteTimeUtc).Take(30)){
            try{var one=Read(file.FullName);if(one!=null)found.Add(one);}catch(IOException){}catch(UnauthorizedAccessException){}
            if(found.Count==count)break;
        }
        return found.ToArray();
    }
    // Null when there is less than about 45 seconds of play. r: second, real FPS, objects, MiB on the card, MiB beside it, processor %, longest frame ms, 1 for a menu.
    public static object Read(string file){
        var all=new List<Reading>();Reading last=null;
        using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var text=new StreamReader(f)){
            string line;
            while((line=text.ReadLine())!=null){
                Match m;DateTime at;
                if(line.Contains("render::frames: ")&&(m=Frames.Match(line)).Success){
                    if(line.Length<27||!DateTime.TryParse(line.Substring(0,line.IndexOf(' ')),CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out at))continue;
                    last=new Reading{At=at,Fps=N(m.Groups[1].Value),Long=N(m.Groups[2].Value),Card=(int)N(m.Groups[3].Value),Room=(int)N(m.Groups[4].Value),Beside=(int)N(m.Groups[5].Value)};all.Add(last);
                }
                else if(last!=null&&last.Draws==0&&line.Contains(" draws/frame")&&(m=Draws.Match(line)).Success)last.Draws=(int)N(m.Groups[1].Value);
                else if(last!=null&&last.Cpu==0&&line.Contains("Aizen interval")&&(m=Cpu.Match(line)).Success)last.Cpu=N(m.Groups[1].Value);
            }
        }
        var world=all.Where(r=>r.Draws>=World&&r.Fps>0).ToArray();if(world.Length<9)return null;
        double draws=Middle(world.Select(r=>(double)r.Draws)),fps=Middle(world.Select(r=>r.Fps));
        // The map and the menu draw little and run fast. Measured against this session, not against a fixed FPS.
        Func<Reading,bool> menu=r=>r.Draws<World||r.Fps<=0||(r.Draws<draws*.45&&r.Fps>fps*1.4);
        int from=all.FindIndex(r=>!menu(r)),to=all.FindLastIndex(r=>!menu(r));if(from<0)return null;
        var part=all.GetRange(from,to-from+1);if(part.Count(r=>!menu(r))<9)return null;
        int room=part.Max(r=>r.Room);
        return new{at=part[0].At.ToLocalTime().ToString("s"),room,safe=room-Math.Max(room/10,512),
            r=part.Select(r=>new object[]{(int)(r.At-part[0].At).TotalSeconds,Math.Round(r.Fps,1),r.Draws,r.Card,r.Beside,Math.Round(r.Cpu),Math.Round(r.Long),menu(r)?1:0})};
    }
    static double Middle(IEnumerable<double> values){var v=values.OrderBy(x=>x).ToArray();return v[v.Length/2];}
}
