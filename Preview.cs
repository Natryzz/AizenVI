using System;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
static class DashboardPreview {
    [STAThread] static void Main(string[] args){
        Application.EnableVisualStyles();
        using(var window=new Dashboard(new Profile{Folder="Sample game folder"},"","",true)){
            if(args.Length==1&&args[0]=="--test"){try{window.Test();}catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;return;}using(var setup=new Setup(new Profile(),null,null,AppDomain.CurrentDomain.BaseDirectory))setup.Snapshot("Preset.png",3);return;}
            if(Array.IndexOf(args,"--settings")>=0)window.OpenSettings();
            Application.Run(window);
        }
    }
}