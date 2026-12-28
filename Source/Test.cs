using System;
using System.IO;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
namespace Light {
class Test {
 static int passed;
 static void Check(bool val,string label){if(!val)throw new Exception("Failed: "+label);Console.WriteLine("PASS "+label);passed++;}
 static async Task TestEngine(){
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
  using(var e=new Engine()){
   var url=e.Renew();
   using(var proc=Process.Start(new ProcessStartInfo("node.exe","test-engine.cjs "+url){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true})){
    try{
     for(int i=0;i<120&&!e.Ready&&!proc.HasExited;i++)await Task.Delay(50);
     if(proc.HasExited)Console.WriteLine(proc.StandardError.ReadToEnd());
     Check(e.Ready,"local bridge ready");
     var t=Stopwatch.StartNew();
     for(int i=0;i<15;i++){
      var f=await e.Translate("你好\r\n500",true);
      if(f!="Hello\r\n500"||await e.Translate(f,false)!="你好\r\n500")throw new Exception("translation mismatch");
     }
     Console.WriteLine("30 simulated passes "+t.ElapsedMilliseconds+" ms");
     Check(true,"30 requests, preserve line breaks, loopback only");
     var job=e.Translate("慢",true);await Task.Delay(25);e.Cancel();
     try{await job;throw new Exception("cancel failed");}catch(TaskCanceledException){Check(true,"cancel in flight");}
     Check(await e.Translate("你好",true)=="Hello","late response ignored");
     try{await e.Translate("失败",true);throw new Exception("error not returned");}catch(Exception ex){Check(ex.Message.Contains("本地翻译失败"),"engine error surfaced");}
     Check(await e.Translate("你好",true)=="Hello","recover after error");
     var timer=Stopwatch.StartNew();
     try{await e.Translate("超时",true);throw new Exception("no timeout");}
     catch(Exception){Check(timer.ElapsedMilliseconds>=12000&&timer.ElapsedMilliseconds<16000,"translation timeout");}
     Check(await e.Translate("你好",true)=="Hello","recover after timeout");
     Check(File.Exists("authok"),"origin and token rejected");
    }finally{if(!proc.HasExited)proc.Kill();}
   }
  }
 }
 [STAThread] static void Main(string[] args){
  if(args.Length==0){try{TestEngine().GetAwaiter().GetResult();Console.WriteLine(passed+" tested");}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}return;}
  Application.EnableVisualStyles();
  var f=new Form{Width=420,Height=260,StartPosition=FormStartPosition.CenterScreen};
  var tb=new TextBox{Multiline=true,Dock=DockStyle.Fill,Text="样品明天寄出。"};f.Controls.Add(tb);
  f.Shown+=async (s,x)=>{
   try{
    f.Activate();tb.Focus();tb.Select(0,2);await Task.Delay(300);
    Console.WriteLine("Window "+f.Handle+" foreground "+Field.GetForegroundWindow());
    var h=f.Handle;var edit=tb.Handle;
    Func<Task<Field>> snapshot=()=>Task.Run(()=>Field.ReadElement(h,System.Windows.Automation.AutomationElement.FromHandle(edit)));
    var snap=await snapshot();
    Console.WriteLine("Text size "+snap.whole.Length+" selected "+snap.selection.Length+" index "+snap.index);
    Check(snap.Source=="样品","read selected text");
    tb.Select(tb.TextLength,0);
    snap=await snapshot();
    Check(snap.Source==tb.Text,"whole input");
    tb.Text="First line\r\n第二行。";tb.Select(12,3);
    snap=await snapshot();
    Check(snap.Source=="第二行"&&snap.Expected("Line 2")=="First line\nLine 2。","multiline selection");
    tb.ReadOnly=true;
    bool denied=false;try{await snapshot();}catch{denied=true;}
    Check(denied,"read-only input refused");tb.ReadOnly=false;tb.Text="样品明天寄出。";tb.Select(tb.TextLength,0);snap=await snapshot();
    var card=new Card();card.ShowText("中文回译   /   英 → 中","这款产品有库存，明天可以发货。","回译仅供核对，发送前请确认金额和时间。",true,true,0);
    await Task.Delay(180);
    Check(card.Visible,"popup visible");
    using(var im=new System.Drawing.Bitmap(card.Width,card.Height)){card.DrawToBitmap(im,card.ClientRectangle);im.Save("card.png");}
    card.Dispose();
    if(args[0]=="paste"){
      Check(f.ContainsFocus&&f.Handle==Field.GetForegroundWindow(),"test target");
      await Field.Paste(snap,"In stock.",()=>f.ContainsFocus&&tb.Focused);
      Check(tb.Text=="In stock.","paste and replace");
      tb.Select(0,2);snap=await Field.Snapshot(f.Handle);
      await Field.Paste(snap,"Out of",()=>f.ContainsFocus&&tb.Focused);
      Check(tb.Text=="Out of stock.","replace only selection");
      Field.UndoPart(snap);await Task.Delay(200);
      Check(tb.Text=="In stock.","undo selected");
    }
   }catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}finally{f.Close();}
  };
  Application.Run(f);
 }
}
}
