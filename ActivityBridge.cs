using System;
using System.IO;
using System.IO.Pipes;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Collections.Generic;

internal static class ActivityBridge {
    static string FilePath {get{return Path.Combine(Extras.Home,"discord-app-id.txt");}}
    internal static bool Valid(string id){
        ulong number;
        return id!=null && id.Length>=17 && id.Length<=20 && id[0]!='0' && System.Text.RegularExpressions.Regex.IsMatch(id,@"\A[0-9]+\z") && UInt64.TryParse(id,out number);
    }
    internal static string ReadId(){
        try{string s=File.ReadAllText(FilePath).Trim();return Valid(s)?s:"";}catch(Exception){return "";}
    }
    internal static void Configure(Form owner){
        using(var f=new Form{Text="Discord Rich Presence",StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ClientSize=new System.Drawing.Size(437,202)}){
            f.Controls.Add(new Label{Text="Public application ID",Left=20,Top=16,Width=395});
            var box=new TextBox{Left=20,Top=42,Width=396,Text=ReadId()==""?AppId:ReadId(),MaxLength=20};
            f.Controls.Add(box);
            f.Controls.Add(new Label{Left=20,Top=76,Width=395,Height=64,Text="Discord shows the registered app name, Playing GTA VI and elapsed time. Save to enable. Leave blank to turn off. Never enter a token. Applies next launch."});
            var ok=new Button{Text="Save",Left=326,Top=151,Height=30,Width=90};
            var cancel=new Button{Text="Cancel",Left=222,Top=151,Height=30,Width=96,DialogResult=DialogResult.Cancel};
            ok.Click+=delegate{
                string id=box.Text.Trim();
                if(id!=""&&!Valid(id)){MessageBox.Show(f,"Enter a valid numeric Discord application ID.");return;}
                try{Directory.CreateDirectory(Extras.Home);File.WriteAllText(FilePath,id);f.DialogResult=DialogResult.OK;}
                catch(IOException e){MessageBox.Show(f,e.Message);}
                catch(UnauthorizedAccessException e){MessageBox.Show(f,e.Message);}
            };
            f.Controls.AddRange(new Control[]{ok,cancel});f.AcceptButton=ok;f.CancelButton=cancel;f.ShowDialog(owner);
        }
    }
    internal static byte[] Message(int opcode,object data){
        byte[] payload=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(data));
        using(var ms=new MemoryStream())using(var b=new BinaryWriter(ms)){b.Write(opcode);b.Write(payload.Length);b.Write(payload);return ms.ToArray();}
    }
    internal const string AppId="1588182743756312598";
    internal static byte[] Activity(int pid,long start){
        return Message(1,Payload(pid,start,"Playing GTA VI","AizenVI","preview"));
    }
    static object Payload(int pid,long start,string details,string state,string nonce){
        object activity=details==null?null:(object)new{type=0,details=details,state=state,timestamps=new{start=start}};
        return new{cmd="SET_ACTIVITY",args=new{pid=pid,activity=activity},nonce=nonce};
    }
    static void Send(Stream pipe,byte[] data){
        var task=System.Threading.Tasks.Task.Factory.FromAsync(pipe.BeginWrite(data,0,data.Length,null,null),pipe.EndWrite);
        if(!task.Wait(350))throw new TimeoutException();
    }
    static byte[] Read(Stream pipe,int size,Stopwatch clock,int limit,CancellationToken stop){
        if(size<0||size>65536)throw new InvalidDataException();
        byte[] data=new byte[size];
        for(int at=0;at<size;){
            int left=limit-(int)clock.ElapsedMilliseconds;
            if(left<=0)throw new TimeoutException();
            var read=System.Threading.Tasks.Task<int>.Factory.FromAsync(pipe.BeginRead(data,at,size-at,null,null),pipe.EndRead);
            if(!read.Wait(left,stop))throw new TimeoutException();
            if(read.Result==0)throw new EndOfStreamException();
            at+=read.Result;
        }
        return data;
    }
    static string Field(Dictionary<string,object> p,string key){
        object value;return p!=null&&p.TryGetValue(key,out value)?value as string:null;
    }
    static void Reply(Stream p,string nonce,CancellationToken stop,bool idle){
        var json=new JavaScriptSerializer{MaxJsonLength=65536,RecursionLimit=24};
        var clock=Stopwatch.StartNew();
        while(true){
            stop.ThrowIfCancellationRequested();
            var head=Read(p,8,clock,idle?86400000:4000,stop);
            int op=BitConverter.ToInt32(head,0);
            if(idle)clock.Restart();
            var body=Read(p,BitConverter.ToInt32(head,4),clock,4000,stop);
            if(op==2)throw new IOException("Discord closed the pipe");
            if(op==3){head[0]=4;Send(p,head);Send(p,body);continue;}
            if(op==4)continue;
            if(op!=1)throw new InvalidDataException();
            var packet=json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(body));
            string evt=Field(packet,"evt");
            if(evt=="ERROR")throw new InvalidDataException("Discord rejected the RPC request");
            if(idle)continue;
            if(nonce==null?evt=="READY":Field(packet,"cmd")=="SET_ACTIVITY"&&Field(packet,"nonce")==nonce)return;
        }
    }
    internal static void Session(Stream p,string id,int pid,long start,CancellationToken stop,Action<string> status,bool test){
        Send(p,Message(0,new{v=1,client_id=id}));
        Reply(p,null,stop,false);status("ready");
        bool sent=false;
        try{
            for(int i=0;i<(test?2:1);i++){
                stop.ThrowIfCancellationRequested();
                string nonce=Guid.NewGuid().ToString("N");
                Send(p,Message(1,Payload(pid,start,test?"AizenVI connection test":"Playing GTA VI",test?"Check "+(i+1):"AizenVI",nonce)));
                sent=true;Reply(p,nonce,stop,false);status("acknowledged");
                if(test&&stop.WaitHandle.WaitOne(2200))break;
            }
            if(!test)Reply(p,null,stop,true);
        }finally{
            if(sent&&p.CanWrite){
                string nonce=Guid.NewGuid().ToString("N");
                Send(p,Message(1,Payload(pid,start,null,null,nonce)));
                if(test)Reply(p,nonce,CancellationToken.None,false);
                status(test?"clear acknowledged":"clear sent");
            }
        }
    }
    internal static NamedPipeClientStream Pipe(int n){
        return new NamedPipeClientStream(".","discord-ipc-"+n,PipeDirection.InOut,PipeOptions.Asynchronous,System.Security.Principal.TokenImpersonationLevel.Anonymous);
    }
    internal sealed class Link : IDisposable {
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        readonly Thread worker;
        internal Link(int pid,Action<string> log){
            worker=new Thread(delegate(){
                try{
                    string id=ReadId();if(id=="")return;
                    long start=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    int delay=2000;
                    while(!stop.IsCancellationRequested){
                        for(int n=0;n<10&&!stop.IsCancellationRequested;n++){
                            try{
                                using(var pipe=Pipe(n)){
                                    pipe.Connect(60);
                                    Session(pipe,id,pid,start,stop.Token,log,false);
                                }
                            }catch(OperationCanceledException){return;}
                            catch(Exception){if(stop.IsCancellationRequested)return;}
                        }
                        if(stop.Token.WaitHandle.WaitOne(delay))return;
                        delay=Math.Min(30000,delay*2);
                    }
                }catch(Exception){ /* Presence is optional. Never propagate to the game. */ }
            });
            worker.IsBackground=true;worker.Name="AizenVI Discord";worker.Start();
        }
        public void Dispose(){
            try{stop.Cancel();if(worker.Join(500))stop.Dispose();}catch(Exception){}
        }
    }
}
