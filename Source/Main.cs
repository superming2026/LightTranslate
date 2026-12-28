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
  timeout.Tick+=(s,e)=>{if(!Bounds.Contains(Cursor.Position)&&CloseCard!=null)CloseCard();};
 }
 protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);using(var pen=new Pen(Color.FromArgb(182,209,204)))e.Graphics.DrawRectangle(pen,0,0,Width-1,Height-1);using(var b=new SolidBrush(green))e.Graphics.FillRectangle(b,0,0,Width,U(3));}
 public void ShowText(string top,string text,string note,bool restore=false,bool redo=false,int seconds=12,bool warn=false){
  timeout.Stop();label.Text=top;body.Text=text;hint.Text=note;hint.ForeColor=warn?Color.FromArgb(169,75,4):Color.FromArgb(83,107,113);
  int h=Math.Min(U(250),Math.Max(U(32),TextRenderer.MeasureText(text,body.Font,new Size(U(346),10000),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+U(7)));
  body.SetBounds(U(18),U(45),U(346),h);hint.SetBounds(U(18),body.Bottom+U(5),U(346),U(32));
  undo.Visible=restore;again.Visible=redo;undo.Top=again.Top=dismiss.Top=hint.Bottom+U(4);Height=dismiss.Bottom+U(15);
  var r=Screen.FromHandle(Field.GetForegroundWindow()).WorkingArea;
  Location=new Point(r.Right-Width-U(22),r.Bottom-Height-U(22));if(!Visible)Show();Invalidate();
  if(seconds>0){timeout.Interval=seconds*1000;timeout.Start();}
 }
 public void Clear(){timeout.Stop();Hide();body.Text="";label.Text="";hint.Text="";}
}
class Assistant:Form {
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
 readonly Engine engine=new Engine();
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
  if(!RegisterHotKey(h,1,0x4000,119)){
   if(!RegisterHotKey(h,1,0x4003,84))throw new Exception("F8 和 Ctrl + Alt + T 都已被占用，请释放一个快捷键后再启动。");
   engine.Key="Ctrl + Alt + T";
  }
  popup.CloseCard+=Clear;popup.Restore+=Undo;popup.Redo+=Retry;
  engine.OnReady=()=>{try{BeginInvoke((Action)(()=>{if(!busy)popup.ShowText("轻译   /   已就绪","在输入框按 "+Hot+" 翻译。","请最小化并保留引擎窗口。",false,false,6);}));}catch{}};
  tray.Icon=Logo();tray.Text="轻译 · "+Hot+" 中英互译";var menu=new ContextMenuStrip();
  status.Enabled=false;menu.Items.Add(status);
  menu.Opening+=(s,e)=>status.Text=(engine.Ready?"本地引擎已就绪":"等待引擎连接")+"  ·  "+Hot;
  menu.Items.Add("打开 / 重连引擎",null,(s,e)=>Launch());
  menu.Items.Add("使用说明",null,(s,e)=>MessageBox.Show("在可编辑输入框按 "+Hot+" 中英互译，选中时只翻选区。\n请在翻译时暂停输入，确认回译后自己发送。\n浮窗关闭后，仍可尝试在原软件里按 Ctrl + Z 撤销。\n\n最小化并保留 Chrome 引擎窗口。若连接断开，使用托盘菜单重新打开。","轻译 · 使用说明"));
  menu.Items.Add(new ToolStripSeparator());menu.Items.Add("退出轻译",null,(s,e)=>{Clear();Close();});
  tray.ContextMenuStrip=menu;tray.Visible=true;tray.DoubleClick+=(s,e)=>Launch();
  watch.Interval=35;watch.Tick+=(s,e)=>{if(watching&&(Field.GetForegroundWindow()!=target||Field.Editing()))interrupted=true;};
  BeginInvoke((Action)Launch);
 }
 void Launch(){Clear();try{engine.Launch();}catch(Exception e){MessageBox.Show(e.Message,"轻译 · 启动失败");}}
 void Clear(){serial++;busy=false;watching=false;watch.Stop();engine.Cancel();popup.Clear();original=null;output=null;canUndo=false;}
 protected override void OnFormClosed(FormClosedEventArgs e){UnregisterHotKey(Handle,1);tray.Visible=false;tray.Dispose();popup.Dispose();engine.Dispose();base.OnFormClosed(e);}
 protected override void WndProc(ref Message m){
  if(m.Msg==0x312&&m.WParam.ToInt32()==1){if(!busy)Start();return;}base.WndProc(ref m);
 }
 async Task Release(){
  for(int i=0;i<65&&Field.Modifiers();i++)await Task.Delay(16);
  if(Field.Modifiers())throw new Exception("请松开快捷键再试。");
 }
 void ShowError(string text){popup.ShowText("轻译   /   操作暂停",text,"请检查输入框，确认后再试。",false,false,10);}
 async void Start(){
  Clear();
  if(!engine.Ready){popup.ShowText("轻译   /   等待引擎","请先在轻译窗口完成双向自检。","如果窗口已关闭，双击托盘的「译」重新打开。");return;}
  int id=serial;busy=true;
  try{
   target=Field.GetForegroundWindow();await Release();if(id!=serial)return;
   interrupted=false;watching=true;watch.Start();
   var source=await Field.Snapshot(target);if(id!=serial)return;
   if(String.IsNullOrWhiteSpace(source.Source))throw new Exception("输入框里还没有可翻译的文字。");
   if(source.Source.Length>1600||source.Source.Split('\n').Length>36)throw new Exception("请分段翻译，每次最多 1600 个字符、36 行。");
   if(source.Source.Contains("\uFFFC"))throw new Exception("包含图片或附件，请只选中文字。");
   bool en=Field.Chinese(source.Source);original=source;
   popup.ShowText(en?"中文   →   英文":"英文   →   中文","正在本机翻译…","请暂时不要继续打字。关闭可取消。",false,false,0);
   string result=await engine.Translate(source.Source,en);if(id!=serial)return;
   if(en&&!System.Text.RegularExpressions.Regex.IsMatch(result,"[a-zA-Z]")||!en&&!System.Text.RegularExpressions.Regex.IsMatch(result,@"[\u3400-\u9fff]"))throw new Exception("译文语言不明确，请选中一句中文或英文重试。");
   var current=await Field.Snapshot(target);if(id!=serial)return;
   if(interrupted||!source.Same(current)){popup.ShowText("已取消替换   /   译文预览",result,"输入内容、选区或窗口已变化。");return;}
   output=result;watching=false;watch.Stop();
   await Field.Paste(source,result,()=>serial==id&&!interrupted);if(id!=serial)return;
   var actual=await Field.Snapshot(target);if(id!=serial)return;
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
   popup.ShowText(en?"中文回译   /   英 → 中":"英文回译   /   中 → 英",back,warn?"数字或百分比有变化，请核对原文和译文。":"回译仅供核对，发送前请确认金额和时间。",true,true,32,warn);
  }catch(Exception e){if(serial==id)popup.ShowText("已替换   /   回译未完成",e.Message,"原输入框已有译文，可恢复原文。",true,true,30);}
 }
 async void Retry(){
  if(busy||original==null||!canUndo)return;
  int id=serial;busy=true;
  try{
   var f=await Field.Snapshot(target);if(id!=serial)return;
   if(!original.ResultMatches(f,output))throw new Exception("内容已变化，已停止重试。");
   bool en=Field.Chinese(original.Source);
   var second=await engine.Translate(original.Source,en);if(id!=serial)return;
   if(second!=output){
    var now=await Field.Snapshot(target);if(id!=serial)return;
    if(original.Part||!f.Same(now))throw new Exception("为避免覆盖选区或新文字，请恢复原文后再翻译。");
    await Field.Paste(f,second,()=>serial==id);if(id!=serial)return;
    output=second;
   }
   await Back(id,en);
  }catch(Exception e){if(id==serial)popup.ShowText("未重新翻译",e.Message,"请先核对输入框。",true,false,15);}
  finally{if(id==serial)busy=false;}
 }
 async void Undo(){
  if(!canUndo||original==null)return;
  var old=original;string translated=output;int id=++serial;engine.Cancel();busy=true;canUndo=false;
  try{
   await Release();if(id!=serial)return;
   var f=await Field.Snapshot(old.window);if(id!=serial)return;
   if(!old.ResultMatches(f,translated))throw new Exception("输入框已变化，未覆盖新内容。");
   if(old.Part){Field.UndoPart(f);await Task.Delay(230);}
   else{f.selection="";await Field.Paste(f,old.whole,()=>serial==id);}
   if(id!=serial)return;var after=await Field.Snapshot(old.window);if(id!=serial)return;
   if(after.id!=old.id||after.whole.TrimEnd('\n')!=old.whole.TrimEnd('\n'))throw new Exception("未能确认恢复结果，请在原软件内检查。");
   Clear();popup.ShowText("轻译   /   已恢复","原文已恢复。","",false,false,3);
  }catch(Exception e){if(id==serial)ShowError(e.Message);}
  finally{if(id==serial)busy=false;}
 }
 [STAThread] public static void Main(){
  bool first;using(var mutex=new Mutex(true,@"Local\LightTranslateCNEN_174",out first)){
   if(!first){MessageBox.Show("轻译正在运行。请双击右下角托盘的「译」打开引擎。","轻译");return;}
   SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   try{using(var app=new Assistant())Application.Run(app);}catch(Exception e){MessageBox.Show(e.Message,"轻译无法启动");}
  }
 }
}
}
