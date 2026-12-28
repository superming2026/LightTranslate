using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Text;
using System.Linq;
namespace Light {
class Card:Form {
 public event Action Restore,CloseCard,Redo;
 readonly Label label=new Label(),body=new Label(),hint=new Label();
 readonly Button undo=new Button(),again=new Button(),dismiss=new Button();
 readonly Color dark=Color.FromArgb(19,48,54),green=Color.FromArgb(12,108,89);
 readonly System.Windows.Forms.Timer timeout=new System.Windows.Forms.Timer();
 float scale;
 Point anchor;
 int remaining,previous;
 internal static int Duration(string text,bool warning){
  int n=text.Length+text.Count(c=>c=='\n')*24;
  return n>110?12:n>36||warning?8:5;
 }
 internal static Point Near(Rectangle r,Point p,Size size,int gap){
  int x=p.X+gap,y=p.Y+gap;
  if(x+size.Width>r.Right)x=p.X-gap-size.Width;
  if(p.Y-gap-size.Height>=r.Top)y=p.Y-gap-size.Height;
  return new Point(Math.Max(r.Left,Math.Min(x,r.Right-size.Width)),Math.Max(r.Top,Math.Min(y,r.Bottom-size.Height)));
 }
 internal static int TimeLeft(int left,int elapsed,bool hover){return hover?left:Math.Max(0,left-Math.Max(0,elapsed));}
 protected override void Dispose(bool disposing){if(disposing)timeout.Dispose();base.Dispose(disposing);}
 int U(int px){return (int)Math.Round(px*scale);}
 Font Face(float px,bool bold){return new Font("Microsoft YaHei UI",px*scale,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000080;p.ClassStyle|=0x20000;return p;}}
 protected override void WndProc(ref Message m){if(m.Msg==0x21){m.Result=(IntPtr)3;return;}base.WndProc(ref m);}
 void ButtonStyle(Button b,string caption,int x,int width,bool primary){
  b.Text=caption;b.Font=Face(13,false);b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.BackColor=primary?green:Color.FromArgb(236,245,243);b.ForeColor=primary?Color.White:green;b.Cursor=Cursors.Hand;b.TabStop=false;
  b.SetBounds(U(x),0,U(width),U(31));Controls.Add(b);
 }
 internal Card(){
  using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=Math.Max(1,g.DpiX/96f);
  AutoScaleMode=AutoScaleMode.None;TopMost=true;Text="轻译";StartPosition=FormStartPosition.Manual;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;BackColor=Color.White;
  Width=U(382);label.Font=Face(14,true);label.ForeColor=green;label.SetBounds(U(18),U(13),U(348),U(24));label.TextAlign=ContentAlignment.MiddleLeft;
  body.Font=Face(16,false);body.ForeColor=dark;body.AutoEllipsis=true;body.UseMnemonic=false;
  hint.Font=Face(12,false);hint.ForeColor=Color.FromArgb(83,107,113);hint.UseMnemonic=false;
  Controls.AddRange(new Control[]{label,body,hint});
  ButtonStyle(undo,"恢复原文",18,94,true);ButtonStyle(again,"重新翻译",121,94,false);ButtonStyle(dismiss,"关闭",296,68,false);
  dismiss.Click+=(s,e)=>{if(CloseCard!=null)CloseCard();};
  undo.Click+=(s,e)=>{if(Restore!=null)Restore();};
  again.Click+=(s,e)=>{if(Redo!=null)Redo();};
  timeout.Interval=100;
  timeout.Tick+=(s,e)=>{
   int now=Environment.TickCount;
   remaining=TimeLeft(remaining,unchecked(now-previous),Bounds.Contains(Cursor.Position));previous=now;
   if(remaining==0){timeout.Stop();if(CloseCard!=null)CloseCard();else Clear();}
  };
 }
 protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);using(var pen=new Pen(Color.FromArgb(182,209,204)))e.Graphics.DrawRectangle(pen,0,0,Width-1,Height-1);using(var b=new SolidBrush(green))e.Graphics.FillRectangle(b,0,0,Width,U(3));}
 public void ShowText(string top,string text,string note,bool restore=false,bool redo=false,int seconds=7,bool warn=false){
  timeout.Stop();label.Text=top;body.Text=text;hint.Text=note;hint.ForeColor=warn?Color.FromArgb(169,75,4):Color.FromArgb(83,107,113);
  int h=Math.Min(U(250),Math.Max(U(32),TextRenderer.MeasureText(text,body.Font,new Size(U(346),10000),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+U(7)));
  body.SetBounds(U(18),U(45),U(346),h);hint.SetBounds(U(18),body.Bottom+U(5),U(346),U(32));
  undo.Visible=restore;again.Visible=redo;undo.Top=again.Top=dismiss.Top=hint.Bottom+U(4);Height=dismiss.Bottom+U(15);
  if(!Visible)anchor=Cursor.Position;
  var r=Screen.FromPoint(anchor).WorkingArea;
  Location=Near(r,anchor,Size,U(22));if(!Visible)Show();Invalidate();
  remaining=(seconds==0?45:seconds)*1000;previous=Environment.TickCount;timeout.Start();
 }
 public void Clear(){timeout.Stop();Hide();body.Text="";label.Text="";hint.Text="";}
}
class Assistant:Form {
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
 readonly Engine engine=new Engine();
 readonly Setup setup;
 readonly Card popup=new Card();
 readonly NotifyIcon tray=new NotifyIcon();
 readonly System.Windows.Forms.Timer watch=new System.Windows.Forms.Timer();
 Field original;string output;
 bool busy,interrupted,canUndo,watching;
 int serial;
 IntPtr target;
 readonly ToolStripMenuItem status=new ToolStripMenuItem("正在准备");
 string Hot{get{return engine.Key;}}
 protected override void SetVisibleCore(bool v){base.SetVisibleCore(false);}
 static Icon Logo(){
  using(var b=new Bitmap(48,48))using(var g=Graphics.FromImage(b))using(var font=new Font("Microsoft YaHei UI",31,FontStyle.Bold,GraphicsUnit.Pixel)){
   g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Color.FromArgb(12,108,89));g.DrawString("译",font,Brushes.White,new RectangleF(0,0,48,48),new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center});
   IntPtr h=b.GetHicon();try{return (Icon)Icon.FromHandle(h).Clone();}finally{DestroyIcon(h);}
  }
 }
 public Assistant(){
  ShowInTaskbar=false;var h=Handle;
  engine.Key="未注册";
  uint[] mods={0,2,1,6,3,3,3,3};
  uint[] keys={119,119,119,119,84,89,72,85};
  string[] labels={"F8","Ctrl + F8","Alt + F8","Ctrl + Shift + F8","Ctrl + Alt + T","Ctrl + Alt + Y","Ctrl + Alt + H","Ctrl + Alt + U"};
  for(int i=0;i<keys.Length;i++)if(RegisterHotKey(h,1,0x4000|mods[i],keys[i])){engine.Key=labels[i];break;}
  popup.CloseCard+=Clear;popup.Restore+=Undo;popup.Redo+=Retry;
  tray.Icon=Logo();tray.Text="轻译 · "+Hot+" 中英互译";var menu=new ContextMenuStrip();
  status.Enabled=false;menu.Items.Add(status);
  menu.Opening+=(s,e)=>status.Text=(engine.Ready?"本地引擎已就绪":"等待引擎连接")+"  ·  "+Hot;
  var root=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LightTranslate","offline-110");
  setup=new Setup(engine,new Packages(root),tray.Icon);
  setup.ExitRequested+=()=>{Clear();Close();};
  setup.TryText+=()=>{if(!busy)Start();};
  menu.Items.Add("打开配置中心",null,(s,e)=>Launch());
  var signIn=new ToolStripMenuItem("开机自动启动");
  menu.Items.Add(signIn);
  menu.Opening+=(s,e)=>{
   try{signIn.Checked=Startup.Enabled();signIn.Enabled=true;}
   catch{signIn.Enabled=false;}
  };
  signIn.Click+=(s,e)=>{
   try{bool on=!signIn.Checked;Startup.Set(on);signIn.Checked=on;
    tray.ShowBalloonTip(2500,"轻译",on?"下次登录 Windows 后，轻译会自动在后台运行。":"已关闭开机自动启动。",ToolTipIcon.Info);}
   catch(Exception ex){MessageBox.Show(ex.Message,"轻译 · 无法更改自启设置");}
  };
  menu.Items.Add("重新尝试使用 F8",null,(s,e)=>{
   if(Hot=="F8")return;
   if(RegisterHotKey(Handle,2,0x4000,119)){UnregisterHotKey(Handle,1);engine.Key="F8";tray.Text="轻译 · F8 中英互译";setup.RefreshKey();popup.ShowText("快捷键","已切换到 F8。","",false,false,3);}
   else ShowError("F8 正由其他程序使用。现有快捷键为 "+Hot+"。");
  });
  menu.Items.Add("打开离线包文件夹",null,(s,e)=>{try{var path=System.IO.Path.Combine(root,"Packages");System.IO.Directory.CreateDirectory(path);System.Diagnostics.Process.Start("explorer.exe","\""+path+"\"");}catch(Exception ex){ShowError(ex.Message);}});
  menu.Items.Add(new ToolStripSeparator());menu.Items.Add("退出轻译",null,(s,e)=>{Clear();Close();});
  tray.ContextMenuStrip=menu;tray.Visible=true;tray.DoubleClick+=(s,e)=>Launch();
  watch.Interval=35;watch.Tick+=(s,e)=>{if(watching&&(Field.GetForegroundWindow()!=target||Field.Editing()))interrupted=true;};
  if(Environment.GetCommandLineArgs().Skip(1).Contains("--startup"))BeginInvoke((Action)setup.StartSilent);
  else BeginInvoke((Action)Launch);
 }
 void Launch(){Clear();try{setup.Open();}catch(Exception e){MessageBox.Show(e.Message,"轻译 · 启动失败");}}
 void Clear(){serial++;busy=false;watching=false;watch.Stop();engine.Cancel();popup.Clear();original=null;output=null;canUndo=false;}
 protected override void OnFormClosed(FormClosedEventArgs e){UnregisterHotKey(Handle,1);UnregisterHotKey(Handle,2);setup.Terminate();tray.Visible=false;tray.Dispose();popup.Dispose();engine.Dispose();base.OnFormClosed(e);}
 protected override void WndProc(ref Message m){
  if(m.Msg==0x312&&(m.WParam.ToInt32()==1||m.WParam.ToInt32()==2)){if(!busy)Start();return;}base.WndProc(ref m);
 }
 async Task Release(){
  for(int i=0;i<65&&Field.Modifiers();i++)await Task.Delay(16);
  if(Field.Modifiers())throw new Exception("请松开快捷键再试。");
 }
 void ShowError(string text){popup.ShowText("轻译   /   操作暂停",text,"请检查输入框，确认后再试。",false,false,4);}
 async void Start(){
  Clear();
  if(setup.Running||(!engine.Ready&&!engine.CanStart)){setup.Open();return;}
  if(setup.ContainsFocus&&!setup.IsTrial)return;
  int id=serial;busy=true;
  try{
   target=Field.GetForegroundWindow();await Release();if(id!=serial)return;
   interrupted=false;watching=true;watch.Start();
   var source=await Field.Snapshot(target,()=>id==serial&&!interrupted);if(id!=serial)return;
   if(String.IsNullOrWhiteSpace(source.Source))throw new Exception("输入框里还没有可翻译的文字。");
   if(source.Source.Length>1600||source.Source.Split('\n').Length>36)throw new Exception("请分段翻译，每次最多 1600 个字符、36 行。");
   if(source.Source.Contains("\uFFFC"))throw new Exception("包含图片或附件，请只选中文字。");
   bool en=Field.Chinese(source.Source);original=source;
   popup.ShowText(en?"中文   →   英文":"英文   →   中文","正在本机翻译…","请暂时不要继续打字。关闭可取消。",false,false,0);
   string result=await engine.Translate(source.Source,en);if(id!=serial)return;
   if(en&&!System.Text.RegularExpressions.Regex.IsMatch(result,"[a-zA-Z]")||!en&&!System.Text.RegularExpressions.Regex.IsMatch(result,@"[\u3400-\u9fff]"))throw new Exception("译文语言不明确，请选中一句中文或英文重试。");
   if(interrupted){popup.ShowText("已取消替换   /   译文预览",result,"输入内容或窗口已变化。");return;}
   var current=await Field.Snapshot(target,()=>id==serial&&!interrupted);if(id!=serial)return;
   if(interrupted||!source.Same(current)){popup.ShowText("已取消替换   /   译文预览",result,"输入内容、选区或窗口已变化。");return;}
   output=result;watching=false;watch.Stop();
   await Field.Paste(source,result,()=>serial==id&&!interrupted);if(id!=serial)return;
   var actual=await Field.Snapshot(target,()=>id==serial);if(id!=serial)return;
   canUndo=source.ResultMatches(actual,result);
   if(!canUndo){popup.ShowText("请核对输入框   /   译文预览",result,"无法确认替换结果，未再次写入。");return;}
   await Back(id,en);
  }catch(Exception e){if(id==serial)ShowError(e.Message);}
  finally{if(id==serial){watch.Stop();watching=false;busy=false;}}
 }
 async Task Back(int id,bool en){
  popup.ShowText("已替换   /   本地回译","正在回译…","请核对后再发送。",true,false,0);
  try{
   var back=await engine.Translate(output,!en);if(serial!=id)return;
   bool warn=Field.Mismatch(original.Source,output)||Field.Mismatch(original.Source,back);
   popup.ShowText(en?"中文回译   /   英 → 中":"英文回译   /   中 → 英",back,warn?"数字或百分比有变化，请核对原文和译文。":"回译仅供核对，发送前请确认金额和时间。",true,true,Card.Duration(back,warn),warn);
  }catch(Exception e){if(serial==id)popup.ShowText("已替换   /   回译未完成",e.Message,"原输入框已有译文，可恢复原文。",true,true,8);}
 }
 async Task ReturnToDraft(IntPtr draft){
  await Release();
  var active=Field.GetForegroundWindow();
  if(active==draft)return;
  if(active==popup.Handle||(setup.IsHandleCreated&&active==setup.Handle)){
   if(SetForegroundWindow(draft))await Task.Delay(100);
  }
  if(Field.GetForegroundWindow()!=draft)throw new Exception("窗口已切换，已停止操作。");
 }
 async void Retry(){
  if(busy||original==null||!canUndo)return;
  int id=serial;busy=true;
  try{
   await ReturnToDraft(target);if(id!=serial)return;
   var f=await Field.Snapshot(target,()=>id==serial);if(id!=serial)return;
   if(!original.ResultMatches(f,output))throw new Exception("内容已变化，已停止重试。");
   bool en=Field.Chinese(original.Source);
   var second=await engine.Translate(original.Source,en);if(id!=serial)return;
   if(second!=output){
    var now=await Field.Snapshot(target,()=>id==serial);if(id!=serial)return;
    if(original.Part||!f.Same(now))throw new Exception("为避免覆盖选区或新文字，请恢复原文后再翻译。");
    await Field.Paste(f,second,()=>serial==id);if(id!=serial)return;
    output=second;
   }
   await Back(id,en);
  }catch(Exception e){if(id==serial)popup.ShowText("未重新翻译",e.Message,"请先核对输入框。",true,false,5);}
  finally{if(id==serial)busy=false;}
 }
 async void Undo(){
  if(!canUndo||original==null)return;
  var old=original;string translated=output;int id=++serial;engine.Cancel();busy=true;canUndo=false;
  try{
   await ReturnToDraft(old.window);if(id!=serial)return;
   var f=await Field.Snapshot(old.window,()=>id==serial);if(id!=serial)return;
   if(!old.ResultMatches(f,translated))throw new Exception("输入框已变化，未覆盖新内容。");
   if(old.Part){Field.UndoPart(f);await Task.Delay(230);}
   else{f.selection="";await Field.Paste(f,old.whole,()=>serial==id);}
   if(id!=serial)return;var after=await Field.Snapshot(old.window,()=>id==serial);if(id!=serial)return;
   if(after.id!=old.id||after.whole.TrimEnd('\n')!=old.whole.TrimEnd('\n'))throw new Exception("未能确认恢复结果，请在原软件内检查。");
   Clear();popup.ShowText("轻译   /   已恢复","原文已恢复。","",false,false,3);
  }catch(Exception e){if(id==serial)ShowError(e.Message);}
  finally{if(id==serial)busy=false;}
 }
 [STAThread] public static void Main(){
  bool first,newEvent;using(var mutex=new Mutex(true,@"Local\LightTranslateCNEN_110_offline",out first))
  using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\LightTranslateCNEN_open111",out newEvent)){
   if(!first){if(!Environment.GetCommandLineArgs().Contains("--startup")){if(newEvent)MessageBox.Show("请先右键托盘的「译」，退出旧版轻译后再打开新版。","轻译");else show.Set();}return;}
   SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   try{using(var app=new Assistant()){
    var listener=ThreadPool.RegisterWaitForSingleObject(show,(s,b)=>{try{app.BeginInvoke((Action)(()=>{if(!app.busy)app.Launch();}));}catch(InvalidOperationException){}},null,-1,false);
    try{Application.Run(app);}finally{listener.Unregister(null);}
   }}catch(Exception e){MessageBox.Show(e.Message,"轻译无法启动");}
  }
 }
}
}
