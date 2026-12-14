using System;
using System.Text;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Net.Sockets;
using System.Net;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Linq;

sealed class Relay : IDisposable {
 public static readonly byte[] Gif=Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7");
 public static string Hex(byte[] b){return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();}
 public static string Token(){byte[] b=new byte[20];using(var r=RandomNumberGenerator.Create())r.GetBytes(b);return Hex(b);}
 public static string Sign(string secret,string id){using(var h=new HMACSHA256(Encoding.UTF8.GetBytes(secret)))return Hex(h.ComputeHash(Encoding.ASCII.GetBytes(id)));}
 public static string Pixel(string host,string secret,string id){return host+"/i/"+id+(secret==""?"":"-"+Sign(secret,id))+".gif";}
 public static Dictionary<string,string> Read(string host,string secret,string[] ids){
  if(!Regex.IsMatch(host,@"\Ahttps://(?:[a-zA-Z0-9-]+\.)+[a-zA-Z]{2,32}\z")||!Regex.IsMatch(secret,@"\A[a-zA-Z0-9_-]{32,128}\z"))throw new Exception("请填写固定 HTTPS 域名和 32 至 128 位服务密钥。");
  var js=new JavaScriptSerializer();
  var req=(HttpWebRequest)WebRequest.Create(host+"/poll");
  req.Method="POST";req.AllowAutoRedirect=false;req.Timeout=15000;req.ReadWriteTimeout=15000;
  req.Headers["Authorization"]="Bearer "+secret;req.ContentType="application/json";
  var b=Encoding.UTF8.GetBytes(js.Serialize(ids));req.ContentLength=b.Length;
  using(var s=req.GetRequestStream())s.Write(b,0,b.Length);
  using(var res=(HttpWebResponse)req.GetResponse())using(var rd=new StreamReader(res.GetResponseStream())){
   if(res.StatusCode!=HttpStatusCode.OK || res.Headers["X-MailTrace"]!="1")throw new Exception("服务响应无效。");
   char[] buf=new char[16000];int n=rd.ReadBlock(buf,0,buf.Length);
   if(n==buf.Length)throw new Exception("服务响应过长。");
   return js.Deserialize<Dictionary<string,string>>(new string(buf,0,n));
  }
 }
 TcpListener server;
 Process proc;
 volatile bool closed;
 public string Local,Host;
 public Action<string> OnEvent;
 public Action OnExit;
 readonly string probe=Token();
 readonly SemaphoreSlim slots=new SemaphoreSlim(12);
 public string Probe {get{return "/check/"+probe;}}
 public void Listen(){
  server=new TcpListener(IPAddress.Loopback,0);server.Start(16);
  Local="http://127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port;
  Task.Run((Func<Task>)Accept);
 }
 async Task Accept(){
  while(!closed){
   try{
    var c=await server.AcceptTcpClientAsync().ConfigureAwait(false);
    if(!slots.Wait(0)){c.Close();continue;}
    ServeAsync(c);
   }catch{if(!closed)Thread.Sleep(100);}
  }
 }
 async void ServeAsync(TcpClient c){
  try{
   using(c)using(var timer=new Timer(_=>c.Close(),null,5000,Timeout.Infinite))using(var s=c.GetStream()){
    var buf=new byte[8192];int used=0;
    while(used<buf.Length){
     int count=await s.ReadAsync(buf,used,buf.Length-used).ConfigureAwait(false);if(count==0)return;
     used+=count;
     string header=Encoding.ASCII.GetString(buf,0,used);if(!header.Contains("\r\n\r\n"))continue;
     string line=header.Substring(0,header.IndexOf("\r\n",StringComparison.Ordinal));
     var m=Regex.Match(line,@"^GET /i/([0-9a-f]{40})\.gif HTTP/1\.[01]$");
     bool check=line.StartsWith("GET "+Probe+" HTTP/1.",StringComparison.Ordinal);
     bool ok=m.Success||check;
     var body=check?Encoding.ASCII.GetBytes(probe):(ok?Gif:new byte[0]);
     var h=Encoding.ASCII.GetBytes("HTTP/1.1 "+(ok?"200 OK":"404 Not Found")+"\r\nContent-Type: "+(check?"text/plain":"image/gif")+"\r\nContent-Length: "+body.Length+"\r\nCache-Control: no-store, private\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n");
     await s.WriteAsync(h,0,h.Length).ConfigureAwait(false);await s.WriteAsync(body,0,body.Length).ConfigureAwait(false);
     if(m.Success&&!closed&&OnEvent!=null)OnEvent(m.Groups[1].Value);
     return;
    }
   }
  }catch{}finally{slots.Release();}
 }
 const string CloudHash="d0e5ea55d46d0d28e5b55029f5a960b08751594634eb75e43652aeeb0082bcba";
 static void ValidateTool(string path){
  using(var sha=SHA256.Create())using(var f=File.OpenRead(path))
   if(Hex(sha.ComputeHash(f))!=CloudHash)throw new Exception("临时连接组件校验失败，请使用完整、未经修改的官方组件。");
 }
 public static string BundledTool(string root){
  var exe=Path.Combine(root,@"tools\cloudflared.exe");
  if(!File.Exists(exe)){
   using(var payload=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("cloudflared.gz")){
    if(payload==null)throw new Exception("此构建缺少临时连接组件，请安装完整运行包。");
    Directory.CreateDirectory(Path.GetDirectoryName(exe));
    string tmp=exe+"."+Guid.NewGuid().ToString("N")+".tmp";
    try{
     using(var zip=new System.IO.Compression.GZipStream(payload,System.IO.Compression.CompressionMode.Decompress))
     using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write))zip.CopyTo(f);
     ValidateTool(tmp);
     File.Move(tmp,exe);
    }finally{if(File.Exists(tmp))File.Delete(tmp);}
   }
  }
  ValidateTool(exe);
  return exe;
 }
 public void Open(string root){
  string exe=BundledTool(root);


  Listen();
  var got=new TaskCompletionSource<string>(); bool limited=false;
  var psi=new ProcessStartInfo(exe,"tunnel --no-autoupdate --protocol http2 --metrics 127.0.0.1:0 --url "+Local){UseShellExecute=false,RedirectStandardError=true,RedirectStandardOutput=true,CreateNoWindow=true,WorkingDirectory=root};
  var dir=Path.Combine(root,"data","temp");Directory.CreateDirectory(dir);
  foreach(var k in new[]{"TEMP","TMP","HOME","USERPROFILE","APPDATA","LOCALAPPDATA"})psi.EnvironmentVariables[k]=dir;
  proc=new Process{StartInfo=psi,EnableRaisingEvents=true};
  DataReceivedEventHandler line=(o,e)=>{if(e.Data==null)return;if(e.Data.Contains("status 429"))limited=true;var m=Regex.Match(e.Data,@"https://[a-z0-9-]+\.trycloudflare\.com\b");if(m.Success)got.TrySetResult(m.Value);};
  proc.ErrorDataReceived+=line;proc.OutputDataReceived+=line;
  proc.Exited+=(o,e)=>{if(!closed&&Host!=null&&OnExit!=null)OnExit();};
  proc.ErrorDataReceived+=(o,e)=>{if(e.Data==null)got.TrySetResult(null);};
  if(closed)throw new OperationCanceledException();
  proc.Start();proc.BeginOutputReadLine();proc.BeginErrorReadLine();
  if(!got.Task.Wait(38000)||got.Task.Result==null)throw new Exception(limited?"Cloudflare 暂时限流（429），请稍后再试或使用固定服务。":"无法建立临时连接，请检查网络或使用固定服务。");
  Host=got.Task.Result;
  for(int i=0;i<9&&!closed;i++){
   try{
    var r=(HttpWebRequest)WebRequest.Create(Host+Probe);r.Timeout=3800;r.ReadWriteTimeout=4000;r.AllowAutoRedirect=false;
    using(var res=r.GetResponse())using(var rd=new StreamReader(res.GetResponseStream())){
     var chars=new char[41];if(rd.ReadBlock(chars,0,41)==40&&new string(chars,0,40)==probe)return;
    }
   }catch(WebException ex){if(ex.Response!=null)ex.Response.Dispose();}
   Thread.Sleep(950);
  }
  throw new Exception("公网验证未通过。请检查网络或使用固定服务。");
 }
 public void Dispose(){closed=true;try{if(proc!=null&&!proc.HasExited)proc.Kill();}catch{}if(server!=null)server.Stop();}
}
