using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Web.Script.Serialization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Collections.Generic;
using Microsoft.Win32;

namespace Light {
class Engine : IDisposable {
 readonly object gate=new object();
 readonly TcpListener server;
 readonly string html,host;
 string token;
 public string Key="F8";
 volatile bool closed;
 DateTime seen=DateTime.MinValue;
 bool ready;
 class Request {
  internal string id=Guid.NewGuid().ToString("N"),text;
  internal bool en,claimed;
  internal TaskCompletionSource<string> answer=new TaskCompletionSource<string>();
 }
 Request job;
 public Action OnReady;
 public bool Ready { get { lock(gate)return ready&&(DateTime.UtcNow-seen).TotalSeconds<24; } }
 public Engine(){
  using(var sr=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("engine.html")))html=sr.ReadToEnd();
  for(int i=0;i<10;i++){
   try{server=new TcpListener(IPAddress.Loopback,37941+i);server.ExclusiveAddressUse=true;server.Start(12);break;}
   catch(SocketException){if(i==9)throw;}
  }
  host="127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port;Renew();
  var thread=new Thread(Accept){IsBackground=true};thread.Start();
 }
 internal string Renew(){
  lock(gate){ready=false;token=Guid.NewGuid().ToString("N");Cancel();return "http://"+host+"/#"+token;}
 }
 public void Launch(){
  string pf=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
  string x86=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
  string app=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  string path=new[]{pf,x86,app}.Select(x=>Path.Combine(x,@"Google\Chrome\Application\chrome.exe")).FirstOrDefault(File.Exists);
  if(path==null)throw new Exception("没有找到桌面版 Google Chrome。请安装或更新 Chrome 后重试。");
  Process.Start(new ProcessStartInfo(path,"--app="+Renew()+" --window-size=580,660"){UseShellExecute=true});
 }
 public void Cancel(){lock(gate){if(job!=null)job.answer.TrySetCanceled();job=null;Monitor.PulseAll(gate);}}
 public async Task<string> Translate(string text,bool en){
  Request req=new Request{text=text,en=en};
  lock(gate){if(!Ready||job!=null)throw new Exception("引擎未就绪，请从托盘菜单重连。");job=req;Monitor.PulseAll(gate);}
  try{
   var t=req.answer.Task;
   if(await Task.WhenAny(t,Task.Delay(15000))!=t)throw new TimeoutException("翻译超时。请按 "+Key+" 重试，或从托盘重连。");
   string output=await t;
   if(String.IsNullOrWhiteSpace(output)||output.Length>30000||output.Contains("\0"))throw new Exception("没有得到有效译文，请分段重试。");
   return output;
  }finally{lock(gate)if(job==req)job=null;}
 }
 void Accept(){
  var slots=new SemaphoreSlim(10);
  while(!closed){
   try{var c=server.AcceptTcpClient();if(!slots.Wait(0)){c.Close();continue;}
    ThreadPool.QueueUserWorkItem(_=>{try{using(c)Serve(c);}catch{}finally{slots.Release();}});
   }catch{if(!closed)Thread.Sleep(80);}
  }
 }
 static void Send(Stream s,string status,string mime,string data){
  byte[] bytes=Encoding.UTF8.GetBytes(data);
  string header="HTTP/1.1 "+status+"\r\nContent-Type: "+mime+"; charset=utf-8\r\nContent-Length: "+bytes.Length+
   "\r\nCache-Control: no-store\r\nConnection: close\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nContent-Security-Policy: default-src 'none'; frame-ancestors 'none'; base-uri 'none'; connect-src 'self'; script-src 'unsafe-inline'; style-src 'unsafe-inline'\r\n\r\n";
  byte[] h=Encoding.ASCII.GetBytes(header);s.Write(h,0,h.Length);s.Write(bytes,0,bytes.Length);
 }
 void Serve(TcpClient c){
  c.NoDelay=true;c.ReceiveTimeout=3000;c.SendTimeout=2000;
  var s=c.GetStream();var buf=new byte[16384];int n=0;
  while(n<buf.Length){int b=s.ReadByte();if(b<0)return;buf[n++]=(byte)b;if(n>=4&&buf[n-4]==13&&buf[n-3]==10&&buf[n-2]==13&&b==10)break;}
  if(n==buf.Length)return;
  var lines=Encoding.ASCII.GetString(buf,0,n).Split(new[]{"\r\n"},StringSplitOptions.RemoveEmptyEntries);
  string[] line=lines[0].Split(' ');if(line.Length!=3)return;
  var hdr=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var l in lines.Skip(1)){int at=l.IndexOf(':');if(at>0)hdr[l.Substring(0,at)]=l.Substring(at+1).Trim();}
  if(hdr["Host"]!=host)return;
  if(line[0]=="GET"&&line[1]=="/"){Send(s,"200 OK","text/html",html);return;}
  if(line[0]!="POST"||!hdr.ContainsKey("Content-Length")){Send(s,"403 Forbidden","application/json","{}");return;}
  int size;if(!int.TryParse(hdr["Content-Length"],out size)||size<0||size>200000)return;
  byte[] data=new byte[size];int count=0;
  while(count<size){int got=s.Read(data,count,size-count);if(got==0)return;count+=got;}
  string key;
  if(!hdr.TryGetValue("X-Light",out key)||key!=token||!hdr.ContainsKey("Origin")||hdr["Origin"]!="http://"+host){
   Send(s,"403 Forbidden","application/json","{}");return;}
  var json=new JavaScriptSerializer();var reply=ProcessMessage(line[1],key,json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(data)));
  Send(s,"200 OK","application/json",json.Serialize(reply));
 }
 object ProcessMessage(string route,string key,Dictionary<string,object> body){
  lock(gate){
   if(key!=token)return new{stop=true};
   seen=DateTime.UtcNow;
   if(route=="/hello")return new{key=Key};
   if(route=="/ready"){
    ready=true;if(OnReady!=null)ThreadPool.QueueUserWorkItem(_=>OnReady());return new{key=Key};
   }
   if(route=="/take"){
    if(job==null||job.claimed)Monitor.Wait(gate,5500);
    if(key!=token||closed)return new{stop=true};
    seen=DateTime.UtcNow;
    if(job!=null&&!job.claimed){job.claimed=true;return new{id=job.id,text=job.text,toEnglish=job.en};}
   }
   if(route=="/done"&&job!=null&&job.claimed&&job.id==(string)body["id"]){
    var done=job;job=null;
    if((bool)body["error"])done.answer.TrySetException(new Exception("本地翻译失败，请缩短句子或重连引擎。"));
    else done.answer.TrySetResult((string)body["output"]);
   }
   return new{};
  }
 }
 public void Dispose(){closed=true;Cancel();server.Stop();}
}
}
