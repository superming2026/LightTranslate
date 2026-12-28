using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using System.Runtime.InteropServices;
namespace Light {
class Setup:Form {
 readonly Engine engine;readonly Packages packs;
 readonly Color bg=Color.FromArgb(243,247,246),white=Color.White,ink=Color.FromArgb(23,49,55),muted=Color.FromArgb(76,102,106),teal=Color.FromArgb(8,105,89),warn=Color.FromArgb(166,80,14);
 readonly Label[] values=new Label[5];
 Label head,sub,foot,info; Button primary,import,fix,vc;
 Panel card,bar,track;TextBox exercise;
 float scale;
 bool running=false,quitting=false,first=true;
 CancellationTokenSource cancel;
 bool readyState=false;public bool Running{get{return running;}}
 public event Action TryText,ExitRequested;
 Button exit;
 readonly CheckBox autostart=new CheckBox();
 void ReadStartup(){
  try{autostart.Checked=Startup.Enabled();autostart.Enabled=true;}
  catch{autostart.Checked=false;autostart.Enabled=false;}
 }
 public void RefreshKey(){
  Row(4,engine.Key,engine.Key=="未注册"?-1:1);
  if(readyState)head.Text=engine.Key=="未注册"?"已就绪，请点击试译":"已就绪，按 "+engine.Key+" 翻译";
 }
 public string Trial{get{return exercise.Text;}}
 public bool IsTrial{get{return exercise.Focused;}}
 int S(int v){return (int)Math.Round(scale*v);}
 Font F(int size,bool bold=false){return new Font("Microsoft YaHei UI",S(size),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
 T Place<T>(Control parent,T control,int x,int y,int w,int h) where T:Control{
  control.SetBounds(S(x),S(y),S(w),S(h));parent.Controls.Add(control);return control;
 }
 Label TextAt(Control parent,string t,int x,int y,int w,int h,int size,Color col,bool bold=false){
  var l=Place(parent,new Label{Text=t,AutoSize=false,Font=F(size,bold),TextAlign=ContentAlignment.MiddleLeft,ForeColor=col,BackColor=Color.Transparent,UseMnemonic=false},x,y,w,h);return l;
 }
 Button Btn(string t,int x,int y,int w,int h,bool strong){
  var b=Place(this,new Button{Text=t,FlatStyle=FlatStyle.Flat,BackColor=strong?teal:bg,ForeColor=strong?white:teal,Font=F(strong?16:13,true),Cursor=Cursors.Hand},x,y,w,h);
  b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=strong?Color.FromArgb(5,85,70):Color.FromArgb(224,238,233);return b;
 }
 public Setup(Engine e,Packages p,Icon icon){
  engine=e;packs=p;Icon=icon;Text="轻译  ·  离线配置";BackColor=bg;
  using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=Math.Max(1f,Math.Min(g.DpiX/96f,(Screen.PrimaryScreen.WorkingArea.Height-52)/593f));
  AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(S(490),S(590));StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
  var badge=TextAt(this,"译",26,23,40,40,23,white,true);badge.BackColor=teal;badge.TextAlign=ContentAlignment.MiddleCenter;
  TextAt(this,"轻译",77,22,140,42,21,ink,true);
  var ver=TextAt(this,"离线版    1.1.1 Beta",235,25,229,36,13,muted);ver.TextAlign=ContentAlignment.MiddleRight;
  head=TextAt(this,"准备离线翻译",26,78,438,44,25,ink,true);
  sub=TextAt(this,"一次配置，以后直接按 "+engine.Key+" 翻译。",26,122,440,31,14,muted);
  card=Place(this,new Panel{BackColor=white},26,166,438,208);
  string[] titles={"系统与运行环境","本地翻译引擎","中文  →  英文","英文  →  中文","翻译快捷键"};
  for(int i=0;i<5;i++){
   TextAt(card,titles[i],16,2+41*i,182,39,14,ink);
   values[i]=TextAt(card,"待检查",194,2+41*i,226,39,14,muted,true);values[i].TextAlign=ContentAlignment.MiddleRight;
   if(i<4)Place(card,new Panel{BackColor=bg},16,41+i*41,404,1);
  }
  track=Place(this,new Panel{BackColor=Color.FromArgb(218,230,226)},26,389,438,5);
  bar=Place(track,new Panel{BackColor=teal},0,0,3,5);
  info=TextAt(this,"",26,402,438,56,13,muted);
  exercise=Place(this,new TextBox{Visible=false,Multiline=true,Font=F(15),ForeColor=ink,BorderStyle=BorderStyle.FixedSingle,Text="你好，请问明天可以发货吗？"},26,404,438,52);
  primary=Btn("一键配置",26,467,438,48,true);import=Btn("导入本地组件",26,520,145,34,false);fix=Btn("重新检测",178,520,133,34,false);vc=Btn("运行库帮助",316,520,148,34,false);
  foot=TextAt(this,"无需账号或密钥   ·   翻译内容留在本机",26,554,438,26,12,muted);foot.TextAlign=ContentAlignment.MiddleCenter;
  foot.Text="无需账号或密钥   ·   本机翻译   ·   手动发送";
  Place(this,autostart,26,554,168,30);
  autostart.AutoCheck=false;autostart.Text="开机自动启动";autostart.ForeColor=teal;autostart.Font=F(13);autostart.Visible=false;autostart.Cursor=Cursors.Hand;
  autostart.Click+=(s,a)=>{
   try{Startup.Set(!autostart.Checked);}catch(Exception ex){MessageBox.Show(ex.Message,"轻译 · 无法更改自启设置");}
   ReadStartup();
  };
  Activated+=(s,a)=>ReadStartup();
  exit=Btn("退出轻译",365,554,99,30,false);exit.Visible=false;
  exit.Click+=(s,a)=>{if(ExitRequested!=null)ExitRequested();};

  primary.Click+=(s,a)=>{if(running){cancel.Cancel();primary.Enabled=false;return;}if(readyState){Hide();return;}Begin(true,null,false);};
  import.Click+=(s,a)=>{if(readyState){exercise.Focus();exercise.Select(exercise.TextLength,0);if(TryText!=null)TryText();return;}using(var f=new FolderBrowserDialog{Description="选择存放 5 个原始组件文件的文件夹"})if(f.ShowDialog(this)==DialogResult.OK)Begin(false,f.SelectedPath,false);};
  fix.Click+=(s,a)=>{if(readyState||needsRepair)Begin(true,null,false);else Inspect();};
  vc.Click+=(s,a)=>{if(!VC()){
   if(MessageBox.Show("将打开微软官方 VC++ x64 运行库下载页。安装完成后回到轻译点「重新检测」。","轻译",MessageBoxButtons.OKCancel)==DialogResult.OK)
   try{Process.Start("https://learn.microsoft.com/zh-cn/cpp/windows/latest-supported-vc-redist");}catch{MessageBox.Show("请在微软官网下载 Visual C++ x64 运行库。");}
  }else{MessageBox.Show("按 "+engine.Key+" 翻译，选中文字时只翻选区。\n请在出现回译后核对再发送。\n\n关闭配置窗口会收至托盘。双击绿色「译」重新打开，右键可设置开机自动启动或退出。\n回译显示 5～12 秒，鼠标移上去暂停。微信请在输入框内翻译整段纯文字。\n\n离线包文件夹\n"+packs.Cache,"轻译 · 使用说明");}};
  FormClosing+=(s,a)=>{if(!quitting&&a.CloseReason==CloseReason.UserClosing){a.Cancel=true;Hide();}};
  Resize+=(s,a)=>{if(WindowState==FormWindowState.Minimized)Hide();};
  Shown+=(s,a)=>{if(first){first=false;Inspect();}};
 }
 bool needsRepair;
 internal static bool VC(){return new[]{"msvcp140.dll","vcruntime140.dll"}.All(f=>File.Exists(Path.Combine(Environment.SystemDirectory,f)));}
 static int Framework(){try{return Convert.ToInt32(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full","Release",0));}catch{return 0;}}
 void Row(int i,string t,int state){values[i].Text=t;values[i].ForeColor=state>0?teal:state<0?warn:muted;}
 public void StartSilent(){first=false;Inspect();if(!running&&!readyState&&!Visible)Open();}
 public void Open(){if(IsDisposed)return;Show();WindowState=FormWindowState.Normal;Activate();if(readyState&&!engine.Ready&&!running)Inspect();}
 public void Terminate(){quitting=true;if(cancel!=null)cancel.Cancel();Close();Dispose();}
 public void Inspect(){
  if(running)return;
  needsRepair=false;readyState=false;foot.Visible=true;autostart.Visible=false;exit.Visible=false;exercise.Visible=false;info.Visible=true;info.ForeColor=muted;
  fix.Text="重新检测";vc.Text=VC()?"使用说明":"运行库帮助";
  bool ok=Environment.Is64BitOperatingSystem&&Framework()>=528040&&VC();
  Row(0,!VC()?"缺少 VC++ x64":Framework()<528040?"需 .NET 4.8":"Windows x64  ·  正常",ok?1:-1);
  RefreshKey();bar.Width=S(3);primary.Enabled=ok;primary.Text="一键配置";import.Enabled=ok;import.Text="导入本地组件";
  for(int i=1;i<=3;i++)Row(i,"待准备",0);
  if(!ok){head.Text="请先补齐运行组件";sub.Text="系统环境暂时不满足离线翻译要求。";info.Text=!VC()?"点击「运行库帮助」安装微软 VC++ x64 运行库，然后重新检测。":"请通过 Windows 更新安装 .NET Framework 4.8 后重试。";return;}
  try{
   if(packs.Current()!=null){Begin(false,null,true);return;}
   head.Text="准备离线翻译";sub.Text="首次配置需要联网，之后可以断网使用。";
   info.Text="共 5 个组件，约 177 MB。自动下载、校验并试译。\n只保存在当前用户目录，不修改系统环境。";
  }catch(Exception ex){Error(ex);}
 }
 void UpdateStep(int i,string s){
  int n=i<3?1:i==3?2:3;
  for(int j=1;j<n;j++)Row(j,"已校验",1);
  Row(n,i>=5?"自检中":"准备中",0);bar.Width=S(Math.Min(435,12+76*i));info.Text=s;
 }
 void Error(Exception ex){
  head.Text="配置尚未完成";sub.Text="已保留校验通过的组件，可以继续。";
  info.Text=ex is OperationCanceledException?"已取消。点击下方按钮继续，或选择本地组件文件夹。":ex.Message;
  info.ForeColor=warn;primary.Text="继续配置";needsRepair=true;fix.Text="修复组件";exercise.Visible=false;info.Visible=true;import.Text="导入本地组件";
  if(!Visible&&!quitting)Open();
 }
 async void Begin(bool online,string source,bool existing){
  if(running)return;
  running=true;readyState=false;foot.Visible=true;autostart.Visible=false;exit.Visible=false;cancel=new CancellationTokenSource();var ct=cancel.Token;
  primary.Text="取消准备";fix.Enabled=import.Enabled=false;info.Visible=true;info.ForeColor=muted;exercise.Visible=false;
  head.Text=existing?"正在启动离线翻译":"正在准备离线翻译";sub.Text=existing?"核对本地文件并预热模型，无需联网。":"可以最小化窗口，轻译会在后台继续。";
  string old=null,dir=null;
  try{
   old=packs.Current();
   if(!existing){
    var disk=new DriveInfo(Path.GetPathRoot(packs.Root));if(disk.AvailableFreeSpace<750000000L)throw new IOException("请至少留出 750 MB 可用空间再试。");
    dir=await Task.Run(()=>packs.Prepare(source,online,(i,s)=>{if(!quitting)BeginInvoke((Action)(()=>{if(running&&!quitting&&ct==cancel.Token)UpdateStep(i,s);}));},ct));
   }else{
    info.Text="检查本地模型完整性…";dir=old;await Task.Run(()=>Packages.Check(dir));
   }
   ct.ThrowIfCancellationRequested();UpdateStep(5,"正在用内置例句测试翻译与回译…");primary.Enabled=false;
   await engine.Launch(dir);if(quitting)return;
   if(!existing){packs.Activate(dir);if(old!=null&&old!=dir)await Task.Run(()=>packs.Discard(old));}
   if(quitting)return;
   bar.Width=track.Width;Row(1,"已启动  ·  本机 CPU",1);Row(2,"自检通过    "+engine.ForwardMs+" ms",1);Row(3,"自检通过    "+engine.BackMs+" ms",1);
   head.Text="已就绪，按 "+engine.Key+" 翻译";sub.Text="点下面的练习框试一下。关闭此窗口后仍能翻译。";
   readyState=true;RefreshKey();needsRepair=false;primary.Text="收起到系统托盘";fix.Text="修复组件";info.Visible=false;exercise.Visible=true;import.Text="试译这句话";
   foot.Visible=false;autostart.Visible=exit.Visible=true;ReadStartup();exercise.Focus();exercise.Select(exercise.TextLength,0);
   // Launching manually keeps settings visible. Sign-in startup stays hidden.
  }catch(Exception ex){
   if(!existing&&dir!=null&&!engine.Ready)packs.Discard(dir);
   if(!quitting)Error(ex);
  }finally{if(!quitting){running=false;primary.Enabled=import.Enabled=fix.Enabled=true;cancel.Dispose();cancel=null;}}
 }
}
}
