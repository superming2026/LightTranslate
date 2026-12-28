using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Reflection;
using System.Web.Script.Serialization;
namespace Light {
class Engine : IDisposable {
 public string Key="F8",En,Back;
 public int ForwardMs,BackMs;
 Process process;
 string active;
 int generation;
 bool tested;
 bool disposed;
 readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
 public bool Ready{get{return tested&&Alive;}}
 public bool CanStart{get{return !String.IsNullOrEmpty(active);}}
 bool Alive{get{try{return process!=null&&!process.HasExited;}catch{return false;}}}
 public void Cancel(){Interlocked.Increment(ref generation);}
 internal static string Script(){
  using(var r=Assembly.GetExecutingAssembly().GetManifestResourceStream("worker.py"))
  using(var m=new MemoryStream()){r.CopyTo(m);return Convert.ToBase64String(m.ToArray());}
 }
 internal static Process Spawn(string dir){
  var si=new ProcessStartInfo(Path.Combine(dir,"python.exe"),"-I -B -u -c \"import sys,base64;exec(compile(base64.b64decode(sys.stdin.buffer.readline()),'local_worker','exec'))\""){
   UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=dir,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
  var p=new Process{StartInfo=si};
  p.ErrorDataReceived+=(s,a)=>{};p.Start();p.BeginErrorReadLine();p.StandardInput.AutoFlush=true;return p;
 }
 internal static async Task<object[]> Read(Process p,int ms){
  var line=p.StandardOutput.ReadLineAsync();
  if(await Task.WhenAny(line,Task.Delay(ms))!=line)throw new TimeoutException("本地翻译超时，请分段重试。");
  var s=await line;if(String.IsNullOrWhiteSpace(s))throw new IOException("引擎已退出。请检查运行组件或点修复。");
  return new JavaScriptSerializer().Deserialize<object[]>(s);
 }
 async Task Warm(string dir){
  Stop();if(disposed)throw new ObjectDisposedException("engine");
  process=Spawn(dir);
  await process.StandardInput.WriteLineAsync(Script());
  var a=await Read(process,55000);
  if(a.Length<5||(string)a[0]!="ready"){
   if(a.Length>=3){
    var part=(string)a[1];
    if(part=="runtime")throw new IOException("运行组件未加载。请检查 VC++ x64 运行库，再点修复。");
    throw new IOException((part=="zh_en"?"中译英":part=="en_zh"?"英译中":"双向自检")+"未通过（"+a[2]+"），请点修复。");
   }
   throw new IOException("引擎响应异常。");
  }
  En=(string)a[1];Back=(string)a[2];ForwardMs=Convert.ToInt32(a[3]);BackMs=Convert.ToInt32(a[4]);
  active=dir;tested=true;
 }
 public async Task Launch(string dir){
  await gate.WaitAsync();
  try{await Warm(dir);}catch{Stop();throw;}finally{gate.Release();}
 }
 public async Task<string> Translate(string text,bool en){
  int g=generation;await gate.WaitAsync();
  try{
   if(g!=generation)throw new OperationCanceledException();
   if(!Ready){
    if(!CanStart)throw new Exception("请先完成离线配置。");
    await Task.Run(()=>Packages.Check(active));await Warm(active);
   }
   var p=process;
   await p.StandardInput.WriteLineAsync((en?"E ":"C ")+Convert.ToBase64String(Encoding.UTF8.GetBytes(text)));
   object[] result=await Read(p,24000);
   if(g!=generation)throw new OperationCanceledException();
   if(result.Length<2||(string)result[0]!="result")throw new InvalidDataException("本句无法完整翻译，请分段重试。");
   string s=(string)result[1];
   if(String.IsNullOrWhiteSpace(s)||s.Length>30000||s.IndexOf('\0')>=0)throw new InvalidDataException("译文无效。");
   return s;
  }catch(OperationCanceledException){throw;}catch(InvalidDataException){throw;}catch{Stop();throw;}finally{gate.Release();}
 }
 void Stop(){
  tested=false;var p=process;process=null;
  if(p==null)return;
  try{p.StandardInput.Close();if(!p.WaitForExit(120))p.Kill();}catch{}finally{p.Dispose();}
 }
 public void Dispose(){disposed=true;Cancel();Stop();}
}
}
