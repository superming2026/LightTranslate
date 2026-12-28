using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Reflection;
using System.Collections.Generic;
using System.Text;
using System.Diagnostics;
namespace Light {
class Part {
 public readonly string Name,Title,Hash,Folder; public readonly string[] Links;
 public Part(string t,string file,string hash,string folder,params string[] urls){Title=t;Name=file;Hash=hash;Links=urls;Folder=folder;}
}
class Packages {
 public static readonly Part[] Items={
 new Part("运行组件","python-3.12.10-embed-amd64.zip","4acbed6dd1c744b0376e3b1cf57ce906f9dc9e95e68824584c8099a63025a3c3","",
 "https://www.python.org/ftp/python/3.12.10/python-3.12.10-embed-amd64.zip"),
 new Part("翻译引擎","ctranslate2-4.6.0-cp312-cp312-win_amd64.whl","511cdf810a5bf6a2cec735799e5cd47966e63f8f7688fdee1b97fed621abda00","",
 "https://files.pythonhosted.org/packages/ec/4c/0ecd260233290bee4b2facec4d8e755e57d8781d68f276e1248433993c9f/ctranslate2-4.6.0-cp312-cp312-win_amd64.whl"),
 new Part("分词组件","sentencepiece-0.2.0-cp312-cp312-win_amd64.whl","7a673a72aab81fef5ebe755c6e0cc60087d1f3a4700835d40537183c1703a45f","",
 "https://files.pythonhosted.org/packages/c6/97/d159c32642306ee2b70732077632895438867b3b6df282354bd550cf2a67/sentencepiece-0.2.0-cp312-cp312-win_amd64.whl"),
 new Part("中译英","translate-zh_en-1_9.argosmodel","62e7af5a3a48b530e47b7b3e5c78c2de79073ecd815750d2bf3ab35b4a67da2d","zh_en",
 "https://argos-net.com/v1/translate-zh_en-1_9.argosmodel",
 "https://huggingface.co/TiberiuCristianLeon/Argostranslate/resolve/b0826990a0a0b8201592928284a98365a154c00b/translate-zh_en-1_9.argosmodel?download=true"),
 new Part("英译中","translate-en_zh-1_9.argosmodel","433e7c4f034d87fbe2353161e05f18646d7999452f801a4e1f0378522b9850ab","en_zh",
 "https://argos-net.com/v1/translate-en_zh-1_9.argosmodel",
 "https://huggingface.co/TiberiuCristianLeon/Argostranslate/resolve/5943ac1866209da4a4d265445285a934b31d392b/translate-en_zh-1_9.argosmodel?download=true")};
 public readonly string Root,Cache;
 public Packages(string root){Root=root;Cache=Path.Combine(root,"Packages");}
 public static string Digest(Stream stream){
  using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
 }
 public static string Digest(string file){using(var st=File.OpenRead(file))return Digest(st);}
 public static bool Good(Part p,string file){return File.Exists(file)&&Digest(file)==p.Hash;}
 public string Current(){
  string flag=Path.Combine(Root,"active-110.txt");
  if(!File.Exists(flag))return null;
  string id=File.ReadAllText(flag).Trim();Guid g;
  if(!Guid.TryParseExact(id,"N",out g))return null;
  var dir=Path.Combine(Root,id);
  return File.Exists(Path.Combine(dir,"python.exe"))&&File.Exists(Path.Combine(dir,"files.txt"))?dir:null;
 }
 public static void Check(string dir){
  var lines=File.ReadAllLines(Path.Combine(dir,"files.txt"));
  if(lines.Length<10)throw new InvalidDataException("组件不完整，请点修复。");
  foreach(string line in lines){
   var parts=line.Split('|');if(parts.Length!=2||parts[1].Contains("..")||Path.IsPathRooted(parts[1]))throw new InvalidDataException("清单异常，请点修复。");
   var f=Path.Combine(dir,parts[1]);if(!File.Exists(f)||Digest(f)!=parts[0])throw new InvalidDataException("离线文件缺失或已改动，请点修复。");
  }
 }
 public void Activate(string dir){
  string flag=Path.Combine(Root,"active-110.txt"),temp=flag+"."+Guid.NewGuid().ToString("N");
  File.WriteAllText(temp,Path.GetFileName(dir));
  ReplaceLocal(temp,flag);
 }
 static void ReplaceLocal(string temp,string file){
  if(!File.Exists(file)){File.Move(temp,file);return;}
  try{File.Replace(temp,file,null);}
  catch(UnauthorizedAccessException){File.Copy(temp,file,true);File.Delete(temp);}
 }
 public static void Extract(Part part,string src,string dir,CancellationToken ct){
  using(var st=File.OpenRead(src)){
   if(Digest(st)!=part.Hash)throw new InvalidDataException(part.Title+"文件未通过校验。");
   st.Position=0;
   using(var zip=new ZipArchive(st,ZipArchiveMode.Read)){
    string prefix="";
    if(part.Folder.Length!=0){
     var m=zip.Entries.FirstOrDefault(a=>a.FullName.EndsWith("/metadata.json")||a.FullName=="metadata.json");
     if(m==null)throw new InvalidDataException("语言包没有版本信息。");
     prefix=m.FullName.Substring(0,m.FullName.Length-"metadata.json".Length);
    }
    long total=0;
    foreach(var e in zip.Entries){
     ct.ThrowIfCancellationRequested();
     if(e.Name.Length==0||!e.FullName.StartsWith(prefix,StringComparison.Ordinal))continue;
     var sub=e.FullName.Substring(prefix.Length);
     if(part.Folder.Length>0&&sub!="metadata.json"&&sub!="sentencepiece.model"&&!sub.StartsWith("model/")&&!sub.StartsWith("LICENSE")&&!sub.StartsWith("README"))continue;
     if(sub.Contains(":")||sub.Contains("..")||Path.IsPathRooted(sub))throw new InvalidDataException("压缩包路径无效。");
     total+=e.Length;if(total>600000000)throw new InvalidDataException("压缩包超出大小限制。");
     var file=Path.GetFullPath(Path.Combine(dir,part.Folder,sub));
     if(!file.StartsWith(Path.GetFullPath(dir)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
     Directory.CreateDirectory(Path.GetDirectoryName(file));e.ExtractToFile(file);
    }
   }
  }
 }
 static void Fetch(Part part,string url,string tmp,Action<string> report,CancellationToken ct){
  var r=(HttpWebRequest)WebRequest.Create(url);
  r.UserAgent="LightTranslate/1.1 (Windows)";r.Timeout=45000;r.ReadWriteTimeout=45000;r.MaximumAutomaticRedirections=7;
  using(ct.Register(()=>r.Abort()))
  using(var res=(HttpWebResponse)r.GetResponse()){
   if(res.ResponseUri.Scheme!="https"||res.StatusCode!=HttpStatusCode.OK)throw new IOException("下载链接无效。");
   using(var input=res.GetResponseStream())using(var outFile=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    byte[] b=new byte[81920];int n;long pos=0;var watch=Stopwatch.StartNew();
    while((n=input.Read(b,0,b.Length))>0){
     ct.ThrowIfCancellationRequested();pos+=n;if(pos>150000000)throw new InvalidDataException("下载文件超出限制。");
     outFile.Write(b,0,n);if(watch.ElapsedMilliseconds>180){report(String.Format("{0:F1} MB",pos/1000000.0)+(res.ContentLength>0?String.Format(" / {0:F1} MB",res.ContentLength/1000000.0):""));watch.Restart();}
    }
   }
  }
  if(!Good(part,tmp))throw new InvalidDataException("校验未通过。");
 }
 string Acquire(Part p,string from,bool online,Action<string> report,CancellationToken ct){
  string dst=Path.Combine(Cache,p.Name);if(Good(p,dst))return dst;
  string tmp=dst+"."+Guid.NewGuid().ToString("N")+".partial";
  try{
   var locations=new[]{from,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Packages")};
   foreach(string loc in locations){
    if(String.IsNullOrEmpty(loc))continue;
    var src=Path.Combine(loc,p.Name);
    if(Good(p,src)){File.Copy(src,tmp);break;}
   }
   if(!File.Exists(tmp)){
    if(!online)throw new IOException("还缺少 "+p.Name+"。已导入的文件会保留。");
    string error="";int attempt=0;
    foreach(string url in p.Links.Concat(new[]{p.Links[0]})){
     ct.ThrowIfCancellationRequested();
     try{
      string label=(attempt++==0?"下载":"重试")+" · "+p.Title;report(label);
      Fetch(p,url,tmp,s=>report(label+"  "+s),ct);break;
     }catch(Exception e){
      if(File.Exists(tmp))File.Delete(tmp);ct.ThrowIfCancellationRequested();
      error=e is WebException?((WebException)e).Status.ToString():e.Message;
     }
    }
    if(!File.Exists(tmp))throw new IOException(p.Title+"下载失败（"+error+"）。可重试或导入离线包。");
   }
   if(!Good(p,tmp))throw new InvalidDataException("文件损坏，请重试。");
   ReplaceLocal(tmp,dst);return dst;
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 public string Prepare(string from,bool online,Action<int,string> progress,CancellationToken ct){
  Directory.CreateDirectory(Cache);
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  string dir=Path.Combine(Root,Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(dir);
  try{
   for(int i=0;i<Items.Length;i++){
    ct.ThrowIfCancellationRequested();var p=Items[i];progress(i,"检查 · "+p.Title);
    var path=Acquire(p,from,online,x=>progress(i,x),ct);
    progress(i,"校验并展开 · "+p.Title);Extract(p,path,dir,ct);
   }
   var lines=Directory.GetFiles(dir,"*",SearchOption.AllDirectories).Select(f=>Digest(f)+"|"+f.Substring(dir.Length+1)).ToArray();
   File.WriteAllLines(Path.Combine(dir,"files.txt"),lines);return dir;
  }catch{Discard(dir);throw;}
 }
 public void Discard(string dir){
  Guid id;if(dir==null||!Guid.TryParseExact(Path.GetFileName(dir),"N",out id)||Path.GetDirectoryName(dir)!=Root||dir==Current())return;
  try{if(Directory.Exists(dir)&&!File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint))Directory.Delete(dir,true);}catch{}
 }
}
}
