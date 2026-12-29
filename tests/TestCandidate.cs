using System;
using System.IO;
using System.Reflection;
[assembly: AssemblyVersion("1.0.2.0")]
[assembly: AssemblyInformationalVersion("1.0.2")]
class TestCandidate {
    static int Main(string[] args){
        string root=Environment.GetEnvironmentVariable("AIZEN_TEST_ROOT");
        if(String.IsNullOrEmpty(root)||!Path.GetFileName(root).StartsWith("AizenVI-tests-"))return 4;
        if(args[0]=="--update-probe")return File.Exists(Path.Combine(root,"fail-probe"))?1:0;
        if(args[0]=="--install-update")File.WriteAllText(Path.Combine(root,"installed"),"ok");
        else if(args[0]=="--resume-update")File.WriteAllText(Path.Combine(root,"resumed"),"ok");
        else return 3;
        return 0;
    }
}