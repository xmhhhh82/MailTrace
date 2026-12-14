using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Threading;
class Verify{
 static int Main(){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  try{
   using(var r=new Relay())using(var ok=new ManualResetEventSlim(false)){
    var id=Relay.Token();
    r.OnEvent=s=>{if(s==id)ok.Set();};
    r.Open(Environment.CurrentDirectory);
    Console.WriteLine("PASS temporary HTTPS public health check");
    var req=(HttpWebRequest)WebRequest.Create(Relay.Pixel(r.Host,"",id));
    req.Timeout=7000;req.ReadWriteTimeout=7000;req.AllowAutoRedirect=false;
    using(var resp=req.GetResponse())using(var stream=resp.GetResponseStream())using(var ms=new MemoryStream()){
     stream.CopyTo(ms);
     if(!ms.ToArray().SequenceEqual(Relay.Gif)||!ok.Wait(3000))throw new Exception("image event was not received");
     Console.WriteLine("PASS public GIF request and event delivered");
    }
   }
   Console.WriteLine("Temporary service stopped");
   return 0;
  }catch(Exception e){Console.WriteLine(e.Message);return 1;}
 }
}
