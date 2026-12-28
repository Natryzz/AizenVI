using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

[assembly: AssemblyTitle("AizenVI")]
[assembly: AssemblyProduct("AizenVI")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: AssemblyInformationalVersion("1.0.0")]

static class Distribution {
    static byte[] Digest(Stream s){using(var h=SHA256.Create())return h.ComputeHash(s);}
    static bool Matches(string file,byte[] expected){
        if(!File.Exists(file))return false;
        using(var f=File.OpenRead(file))return Convert.ToBase64String(Digest(f))==Convert.ToBase64String(expected);
    }
    static void Install(string root,string name){
        string dest=Path.Combine(root,name);
        Directory.CreateDirectory(Path.GetDirectoryName(dest));
        using(var input=typeof(Distribution).Assembly.GetManifestResourceStream("bundle."+name.Replace('\\','/'))){
            if(input==null)throw new InvalidDataException("Missing component: "+name);
            byte[] expected=Digest(input);
            if(Matches(dest,expected))return;
            string temp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                input.Position=0;
                using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))input.CopyTo(output);
                if(!Matches(temp,expected))throw new IOException("Unable to verify "+name);
                if(File.Exists(dest))File.Replace(temp,dest,null);else File.Move(temp,dest);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
    public static string Prepare(string[] args){
        if(!Environment.Is64BitOperatingSystem)throw new PlatformNotSupportedException("AizenVI requires 64-bit Windows.");
        string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AizenVI","1.0.0");
        if(args.Length==1&&args[0]=="--portable-check")root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"AizenVI-test");
        foreach(var file in new[]{"suspect-native.exe","AizenVI.ico","SDL3.dll","sdl3-license.txt","LICENSE","NOTICE.md","CREDITS.md","THIRD-PARTY-NOTICES.md","microsoft-d3d12-license.txt","README.md"})Install(root,file);
        foreach(string path in new[]{"home","home\\logs","home\\data","home\\cache-next","native"})Directory.CreateDirectory(Path.Combine(root,path));
        return root+Path.DirectorySeparatorChar;
    }
}