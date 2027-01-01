using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Diagnostics;
using System.Text;
using System.Web.Script.Serialization;
using System.Collections.Generic;
class PresenceTests {
 static void Check(bool b){if(!b)throw new Exception("Unexpected response");}
 static void Write(Stream s,byte[] b){s.Write(b,0,b.Length);}
 static Dictionary<string,object> Read(BinaryReader r,int opcode){
    Check(r.ReadInt32()==opcode);int n=r.ReadInt32();Check(n>0&&n<=65536);
    return new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(r.ReadBytes(n)));
 }
 static void Fake(bool bad){
    var name="aizen-test-"+Guid.NewGuid().ToString("N");
    using(var stop=new CancellationTokenSource())
    using(var s=new NamedPipeServerStream(name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,65536,65536))
    using(var p=new NamedPipeClientStream(".",name,PipeDirection.InOut,PipeOptions.Asynchronous)){
      var conn=s.BeginWaitForConnection(null,null);p.Connect(1000);s.EndWaitForConnection(conn);
      int ack=0;Exception error=null;
      var t=new Thread(delegate(){
       try{using(p)ActivityBridge.Session(p,ActivityBridge.AppId,123,12345,stop.Token,x=>{if(x=="acknowledged")Interlocked.Increment(ref ack);},false);}
       catch(Exception ex){error=ex;}
      });t.IsBackground=true;t.Start();
      var reader=new BinaryReader(s);Check((string)Read(reader,0)["client_id"]==ActivityBridge.AppId);
      if(bad){Write(s,new byte[]{1,0,0,0,1,0,1,0});Check(t.Join(1500)&&error is InvalidDataException);return;}
      Write(s,ActivityBridge.Message(3,new{test=123}));Check((int)Read(reader,4)["test"]==123);
      var ready=ActivityBridge.Message(1,new{evt="READY"});s.Write(ready,0,3);Thread.Sleep(20);s.Write(ready,3,ready.Length-3);
      var a=Read(reader,1);Check((string)a["cmd"]=="SET_ACTIVITY");
      Write(s,ActivityBridge.Message(1,new{cmd="SET_ACTIVITY",nonce="wrong"}));Thread.Sleep(50);Check(ack==0);
      Write(s,ActivityBridge.Message(1,new{cmd="SET_ACTIVITY",nonce=a["nonce"]}));
      Check(SpinWait.SpinUntil(()=>ack==1,1500));stop.Cancel();
      Check(t.Join(1500));Check(((Dictionary<string,object>)Read(reader,1)["args"])["activity"]==null);
      Check(reader.BaseStream.ReadByte()==-1&&error is OperationCanceledException);
    }
 }
 static int Main(string[] args){try{return Run(args);}catch(Exception e){Console.WriteLine(e.GetType().Name+" "+e.Message);return 1;}}
 static int Run(string[] args){
   if(args.Length==0){Fake(true);Fake(false);Console.WriteLine("PASS oversized frame, ping/pong, split READY, nonce match, cancellation, clear and EOF");return 0;}
   if(args[0]!="--live")return 2;
   using(var p=ActivityBridge.Pipe(0)){
     p.Connect(1000);
     ActivityBridge.Session(p,ActivityBridge.AppId,Process.GetCurrentProcess().Id,DateTimeOffset.UtcNow.ToUnixTimeSeconds(),CancellationToken.None,Console.WriteLine,true);
   }
   Console.WriteLine("IPC closed");return 0;
 }
}