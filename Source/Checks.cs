using System;
using System.IO;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Linq;
namespace Light {
class Checks {
 static int passed;
 static void Check(bool ok,string t){if(!ok)throw new Exception("Failed: "+t);Console.WriteLine("PASS "+t);passed++;}
 static async Task Verify(string folder,string src){
  Check(Startup.Command(@"C:\My Apps\轻译.exe")=="\"C:\\My Apps\\轻译.exe\" --startup","startup quoted path");
  Check(Field.ChatWindow("Weixin","微信")&&Field.ChatWindow("WeChat","WeChat"),"known WeChat main windows");
  Check(!Field.ChatWindow("chrome","微信")&&!Field.ChatWindow("Weixin","登录")&&!Field.ChatWindow("Weixin","文件预览"),"reject unrelated windows");
  Check(Field.Draft("","你好")=="你好"&&Field.Draft("你好","你好")=="你好","WeChat whole draft");
  foreach(string sel in new[]{"你","你好啊","x"}){bool refused=false;try{Field.Draft(sel,"你好");}catch{refused=true;}Check(refused,"WeChat inconsistent selection rejected");}
  foreach(string txt in new[]{"","\uFFFC","1\0x",new string('a',1601)}){bool refused=false;try{Field.Draft("",txt);}catch{refused=true;}Check(refused,"WeChat invalid draft rejected");}
  Check(Card.Duration("你好",false)==5&&Card.Duration("2",true)==8&&Card.Duration(new string('x',45),false)==8&&Card.Duration(new string('x',120),false)==12,"read time");
  Check(Card.TimeLeft(100,1000,true)==100&&Card.TimeLeft(100,300,false)==0,"hover pause and expiry");
  Check(Card.Near(new Rectangle(0,0,1920,1080),new Point(500,750),new Size(382,180),22)==new Point(522,548),"prefer above chat toolbar");
  foreach(var area in new[]{new Rectangle(-1920,-140,1920,1040),new Rectangle(0,0,1280,680),new Rectangle(0,0,2560,1440)}){
   var size=new Size(480,250);
   foreach(int x in new[]{area.Left,area.Left+area.Width/2,area.Right-1})
   foreach(int y in new[]{area.Top,area.Top+area.Height/2,area.Bottom-1}){
    var pt=new Point(x,y);var rect=new Rectangle(Card.Near(area,pt,size,22),size);
    if(!area.Contains(rect)||rect.Contains(pt))throw new Exception("popup outside monitor");
   }
   Check(true,"9 cursor locations on "+area);
  }
  using(var card=new Card()){
   card.ShowText("回译","明天可以发货。","供核对",true,true,1);
   Check(card.Visible,"card opened");await Task.Delay(1300);Check(!card.Visible,"card auto hide");
  }
  Check(Field.Chinese("我想采购500件 SKU-A29"),"mixed to en");
  Check(!Field.Chinese("Please send me 10 samples of 滑板 by Friday."),"mixed to zh");
  Check(Field.Chinese("你好 jane@example.com"),"email detection");
  Check(Field.Mismatch("500 件","50 items"),"changed number");
  Check(!Field.Mismatch("12.99 美元 共 1,000 件","1,000 units at $12.99"),"number order");
  Check(Field.Mismatch("降价 10%","10 off"),"percentage");
  var a=new Field{whole="a你好z",id="1",selection="你好",index=1,window=(IntPtr)1};
  var b=new Field{whole="aHelloz",id="1",selection="",window=(IntPtr)1};
  Check(a.ResultMatches(b,"Hello"),"partial replace");b.whole+="x";Check(!a.ResultMatches(b,"Hello"),"refuse changed draft");b.whole="aHelloz";b.id="2";Check(!a.ResultMatches(b,"Hello"),"refuse wrong box");
  b.id="1";b.window=(IntPtr)2;Check(!a.ResultMatches(b,"Hello"),"refuse wrong window");
  var packs=new Packages(folder);
  Check(packs.Current()==null,"clean profile");
  var cts=new CancellationTokenSource();cts.Cancel();
  try{packs.Prepare(src,false,(i,s)=>{},cts.Token);throw new Exception("cancel failed");}catch(OperationCanceledException){Check(true,"cancel preparation");}
  File.WriteAllText(Path.Combine(packs.Cache,Packages.Items[0].Name),"damaged");
  Check(!Packages.Good(Packages.Items[0],Path.Combine(packs.Cache,Packages.Items[0].Name)),"reject corrupt component");
  if(!Directory.Exists(src)){Console.WriteLine("No local component folder. Skipping integration checks.");return;}
  string dir=null;
  try{dir=await Task.Run(()=>packs.Prepare(src,false,(i,s)=>{},CancellationToken.None));}
  catch(IOException ex){Console.WriteLine("Incomplete local asset set: "+ex.GetType().Name);Check(packs.Current()==null,"incomplete setup never marked ready");}
  for(int j=0;j<3;j++){var part=Packages.Items[j];Check(Packages.Good(part,Path.Combine(packs.Cache,part.Name)),"verified cache "+j);}
  if(dir==null){
   dir=Path.Combine(folder,"probe");Directory.CreateDirectory(dir);
   for(int j=0;j<3;j++){var p=Packages.Items[j];Packages.Extract(p,Path.Combine(packs.Cache,p.Name),dir,CancellationToken.None);}
   using(var proc=Engine.Spawn(dir)){
    await proc.StandardInput.WriteLineAsync(Engine.Script());
    var x=await Engine.Read(proc,20000);
    Console.WriteLine(String.Join(",",x));Check((string)x[0]=="error"&&(string)x[1]=="zh_en","native runtime and tokenizer loaded before missing model");
   }
   Check(!Directory.GetDirectories(folder).Any(x=>Path.GetFileName(x).Length==32),"incomplete temp files removed");
   return;
  }
  using(var engine=new Engine()){
   Packages.Check(dir);await engine.Launch(dir);Check(engine.Ready,"real engine online");packs.Activate(dir);
   Console.WriteLine(engine.En+" / "+engine.Back+" "+engine.ForwardMs+" + "+engine.BackMs+"ms");
   foreach(string inp in new[]{"这款产品有库存，明天可以发货。","如果您订购500件，我们可以承担运费。","Could you send me two samples?","你好\n谢谢"}){
    var sw=Stopwatch.StartNew();bool en=Field.Chinese(inp);string t=await engine.Translate(inp,en);long first=sw.ElapsedMilliseconds;string rev=await engine.Translate(t,!en);
    Console.WriteLine(t+" / "+rev+" "+first+" + "+(sw.ElapsedMilliseconds-first)+"ms");
    Check(t.Length>0&&rev.Length>0,"round trip");}
  }
 }
 [STAThread] public static void Main(string[] args){
  Console.OutputEncoding=System.Text.Encoding.UTF8;Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  var folder=Path.Combine(Path.GetTempPath(),"light-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
  var packs=new Packages(folder);var eng=new Engine();
  var form=new Setup(eng,packs,SystemIcons.Application);
  form.Shown+=async (s,e)=>{
   try{
    await Task.Delay(200);
    using(var img=new Bitmap(form.ClientSize.Width,form.ClientSize.Height)){
     using(var big=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(big,new Rectangle(Point.Empty,form.Size));big.Save(Path.Combine(folder,"preview.png"));}
    }
    Console.WriteLine(folder);Check(form.Controls.OfType<Button>().Any(k=>k.Text=="一键配置"&&k.Enabled),"config CTA active");
    var tb=form.Controls.OfType<TextBox>().Single();tb.Visible=true;tb.Text="样品明天寄出。";tb.Select(0,2);var h=form.Handle;var edit=tb.Handle;
    Func<Task<Field>> snapshot=()=>Task.Run(()=>Field.ReadElement(h,System.Windows.Automation.AutomationElement.FromHandle(edit)));
    var snap=await snapshot();Check(snap.Source=="样品","selected range");
    tb.Select(tb.TextLength,0);snap=await snapshot();Check(snap.Source==tb.Text,"whole field");
    tb.Text="First line\r\n第二行。";tb.Select(12,3);snap=await snapshot();Check(snap.Source=="第二行"&&snap.Expected("Line 2")=="First line\nLine 2。","multiline selection");
    tb.ReadOnly=true;bool blocked=false;try{await snapshot();}catch{blocked=true;}Check(blocked,"read-only refused");
    form.Close();Check(!form.Visible&&!form.IsDisposed,"close to tray");form.Open();Check(form.Visible,"restore config");
    await Verify(folder,args.Length==0?"":args[0]);Console.WriteLine("TOTAL "+passed);
   }catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}
   finally{eng.Dispose();form.Terminate();Application.ExitThread();}
  };
  Application.Run(form);
 }
}
}
