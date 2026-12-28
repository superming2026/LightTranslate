using System;
using System.Diagnostics;
using System.Text;
using System.Windows.Forms;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
namespace Light {
partial class Field {
 sealed class UnsupportedField:Exception {
  public UnsupportedField():base("无法确认是可编辑的输入框。请点进输入区后再试。"){}
 }
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder text,int count);
 [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
 [StructLayout(LayoutKind.Sequential)] struct GuiInfo{
  public int size,flags;
  public IntPtr active,focus,capture,menu,move,caret;
  public int left,top,right,bottom;
 }
 [DllImport("user32.dll")]static extern bool GetGUIThreadInfo(uint thread,ref GuiInfo info);
 internal static bool ChatWindow(string exe,string title){
  return (String.Equals(exe,"Weixin",StringComparison.OrdinalIgnoreCase)||String.Equals(exe,"WeChat",StringComparison.OrdinalIgnoreCase))
    &&(title=="微信"||title=="Weixin"||title=="WeChat"||title=="微信电脑版");
 }
 static bool WeChatAllowed(IntPtr h,AutomationElement el){
  int pid;GetWindowThreadProcessId(h,out pid);
  if(pid<=0||el.Current.ProcessId!=pid||el.Current.IsPassword||!el.Current.IsEnabled)return false;
  object vp;
  if(el.TryGetCurrentPattern(ValuePattern.Pattern,out vp)&&((ValuePattern)vp).Current.IsReadOnly)return false;
  var t=el.Current.ControlType;
  if(t==ControlType.Button||t==ControlType.ListItem||t==ControlType.MenuItem||t==ControlType.Hyperlink)return false;
  var caption=new StringBuilder(128);GetWindowText(h,caption,caption.Capacity);
  using(var p=Process.GetProcessById(pid))return ChatWindow(p.ProcessName,caption.ToString().Trim());
 }
 static string ChatFocus(IntPtr h){
  int pid;uint thread=GetWindowThreadProcessId(h,out pid);
  var g=new GuiInfo{size=Marshal.SizeOf(typeof(GuiInfo))};
  if(thread==0||h!=GetForegroundWindow()||!GetGUIThreadInfo(thread,ref g)||g.active!=h||g.focus==IntPtr.Zero||g.menu!=IntPtr.Zero)
   throw new Exception("请先点进微信聊天输入框再翻译。");
  return "wx:"+pid+":"+h+":"+g.focus;
 }
 static void Guard(Field f,Func<bool> valid){
  if(!valid()||Modifiers()||ChatFocus(f.window)!=f.id)throw new Exception("微信输入位置已变，已停止操作。");
 }
 static bool OwnedCopy(IntPtr h){
  int a,b;var owner=GetClipboardOwner();
  if(owner==IntPtr.Zero)return false;
  GetWindowThreadProcessId(h,out a);GetWindowThreadProcessId(owner,out b);
  return a>0&&a==b;
 }
 internal static string Draft(string selected,string all){
  if(String.IsNullOrWhiteSpace(all))throw new Exception("未读到微信草稿。请点进输入框，选中整段纯文字再试。");
  if(!String.IsNullOrEmpty(selected)&&selected!=all)throw new Exception("微信兼容模式仅支持整段翻译，请取消局部选中再试。");
  if(all.Contains("\uFFFC")||all.Contains("\0")||all.Length>1600||all.Split('\n').Length>36)
   throw new Exception("微信请分段翻译纯文字，勿混入图片或文件。");
  return all;
 }
 static async Task<string> CopyChat(Field f,Func<bool> valid,bool all){
  Guard(f,valid);
  uint initial=GetClipboardSequenceNumber();
  var saved=SaveClipboard();
  if(saved==null||GetClipboardSequenceNumber()!=initial)
   throw new Exception("为保留剪贴板中的特殊内容，请先复制一小段纯文字，再试微信翻译。");
  Guard(f,valid);
  if(all)Shortcut(65,67);else Shortcut(67);
  uint owned=0;
  try{
   for(int i=0;i<(all?26:9);i++){
    await Task.Delay(14);
    uint now=GetClipboardSequenceNumber();
    if(now==initial)continue;
    if(!OwnedCopy(f.window))throw new Exception("剪贴板正被其他程序使用，已停止。");
    owned=now;
    try{
     var data=Clipboard.GetDataObject();
     if(data==null)continue;
     if(data.GetDataPresent(DataFormats.Bitmap)||data.GetDataPresent(DataFormats.FileDrop))
      throw new Exception("微信兼容模式仅支持纯文字。");
     string text=data.GetData(DataFormats.UnicodeText,true) as string;
     if(text==null||now!=GetClipboardSequenceNumber())continue;
     Guard(f,valid);return Plain(text);
    }catch(ExternalException){}
   }
   if(owned!=0)throw new Exception("微信内容无法作为纯文字读取。");
   return "";
  }finally{
   bool failed=false;
   if(owned!=0&&owned==GetClipboardSequenceNumber()&&OwnedCopy(f.window)){
    try{if(saved.GetFormats(false).Length==0)Clipboard.Clear();else Clipboard.SetDataObject(saved,true,4,18);}catch{failed=true;}
   }
   if(all&&owned!=0&&valid()&&!Modifiers()&&GetForegroundWindow()==f.window&&ChatFocus(f.window)==f.id){
    var right=new[]{Stroke.Key(39,false),Stroke.Key(39,true)};
    SendInput(2,right,40);
   }
   if(failed)throw new Exception("剪贴板恢复失败，已暂停微信翻译。");
  }
 }
 static async Task ChatRead(Field f,Func<bool> valid){
  string selected=await CopyChat(f,valid,false);
  string all=await CopyChat(f,valid,true);
  await Task.Delay(24);
  Guard(f,valid);
  f.whole=Draft(selected,all);
 }
}
}
