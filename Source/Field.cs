using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Automation;

namespace Light {
partial class Field {
 [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int code);
 [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
 [DllImport("user32.dll")] static extern uint SendInput(uint n,Stroke[] data,int size);
 [StructLayout(LayoutKind.Explicit, Size=40)]
 struct Stroke {
  [FieldOffset(0)]public uint type;
  [FieldOffset(8)]public ushort vk;
  [FieldOffset(12)]public uint flags;
  public static Stroke Key(int k,bool up){return new Stroke{type=1,vk=(ushort)k,flags=up?2u:0u};}
  [FieldOffset(10)]public ushort scan;
  public static Stroke Unicode(char c,bool up){return new Stroke{type=1,scan=c,flags=up?6u:4u};}
 }
 public static bool Down(params int[] keys){return keys.Any(k=>GetAsyncKeyState(k)<0);}
 public static bool Modifiers(){return Down(0x10,0x11,0x12,0x5b,0x5c,0x77,0x01,0x02);}
 public static bool Editing(){return Down(8,9,13,27,32,33,34,35,36,37,38,39,40,45,46,1,2,16,17,18,91,92,229)||Enumerable.Range(48,43).Any(x=>GetAsyncKeyState(x)<0);}
 static void Shortcut(params int[] keys){
  var strokes=new List<Stroke>{Stroke.Key(17,false)};
  foreach(int k in keys){strokes.Add(Stroke.Key(k,false));strokes.Add(Stroke.Key(k,true));}
  strokes.Add(Stroke.Key(17,true));var data=strokes.ToArray();
  if(SendInput((uint)data.Length,data,40)!=data.Length)throw new Exception("无法写入。请检查目标程序的权限。");
 }
 static void TypeLine(Field f,string text,Func<bool> valid){
  if(text.Any(Char.IsControl)||text.Length>3200)throw new Exception("剪贴板包含特殊内容，多行翻译前请先复制一段纯文字。");
  var strokes=new List<Stroke>();
  if(!f.Part)strokes.AddRange(new[]{Stroke.Key(17,false),Stroke.Key(65,false),Stroke.Key(65,true),Stroke.Key(17,true)});
  foreach(var c in text){strokes.Add(Stroke.Unicode(c,false));strokes.Add(Stroke.Unicode(c,true));}
  if(!valid()||Modifiers()||GetForegroundWindow()!=f.window)throw new Exception("目标已变化，取消写入。");
  var data=strokes.ToArray();if(SendInput((uint)data.Length,data,40)!=data.Length)throw new Exception("目标程序未完整接收文字，请检查。");
 }
 internal IntPtr window;
 internal string id,whole,selection;
 internal int index=-1;
 internal bool Part{get{return !String.IsNullOrEmpty(selection);}}
 internal string Source{get{return Part?selection:whole;}}
 internal string Expected(string output){return Part?whole.Substring(0,index)+output+whole.Substring(index+selection.Length):output;}
 internal static string Plain(string s){return (s??"").Replace("\r\n","\n").Replace("\r","\n").TrimEnd('\0');}
 internal static bool Chinese(string s){
  var stripped=Regex.Replace(s,@"https?://\S+|[a-z0-9._%+-]+@[a-z0-9.-]+\.[a-z]{2,}","",RegexOptions.IgnoreCase);
  int cn=Regex.Matches(stripped,@"[\u3400-\u9FFF\uF900-\uFAFF]").Count;
  int words=Regex.Matches(stripped,@"[a-zA-Z]{2,}").Count;
  if(cn==0&&words==0&&!Regex.IsMatch(stripped,"[a-zA-Z]"))throw new Exception("请先输入中文或英文。");
  return cn>0&&(cn*2>=words||words<=3);
 }
 static string Digits(string s){
  return String.Join("|",Regex.Matches(s.Normalize(System.Text.NormalizationForm.FormKC).Replace(",",""),@"\d+(?:\.\d+)?%?").Cast<Match>().Select(m=>m.Value).OrderBy(x=>x));
 }
 internal static bool Mismatch(string a,string b){return Digits(a)!=Digits(b);}
 internal bool Same(Field f){return f!=null&&window==f.window&&id==f.id&&whole==f.whole&&selection==f.selection&&index==f.index;}
 internal bool ResultMatches(Field f,string output){
  return f!=null&&window==f.window&&id==f.id&&Expected(output).TrimEnd('\n')==f.whole.TrimEnd('\n');
 }
 internal static Field Read(IntPtr target){
  if(GetForegroundWindow()!=target||target==IntPtr.Zero)throw new Exception("窗口已切换，已停止操作。");
  var element=AutomationElement.FocusedElement;
  Field f;
  try{f=ReadElement(target,element);}
  catch(UnsupportedField){
   if(!WeChatAllowed(target,element))throw;
   return new Field{window=target,id=ChatFocus(target),selection=""};
  }
  if(GetForegroundWindow()!=target)throw new Exception("窗口已切换，已停止操作。");
  return f;
 }
 internal static Field ReadElement(IntPtr target,AutomationElement el){
  if(el==null||el.Current.IsPassword||!el.Current.IsEnabled)throw new Exception("请选择可编辑的非密码输入框。");
  var kind=el.Current.ControlType;
  object obj;
  var vp=el.TryGetCurrentPattern(ValuePattern.Pattern,out obj)?obj as ValuePattern:null;
  var tp=el.TryGetCurrentPattern(TextPattern.Pattern,out obj)?obj as TextPattern:null;
  bool editable=vp!=null&&!vp.Current.IsReadOnly;
  if(tp!=null){
   var readOnly=tp.DocumentRange.GetAttributeValue(TextPattern.IsReadOnlyAttribute);
   if(readOnly is bool&&!(bool)readOnly)editable=true;
  }
  if((kind!=ControlType.Edit&&kind!=ControlType.Document&&kind!=ControlType.ComboBox&&!(editable&&tp!=null))||!editable)
   throw new UnsupportedField();
  var f=new Field{window=target,id=el.Current.ProcessId+"-"+String.Join(".",el.GetRuntimeId()),selection=""};
  if(tp!=null){
   var doc=tp.DocumentRange;
   f.whole=Plain(doc.GetText(24001));
   if(tp.SupportedTextSelection!=SupportedTextSelection.None){
    var ranges=tp.GetSelection();
    if(ranges.Length>1)throw new Exception("请只选择一段文字。");
    if(ranges.Length==1){
     var sel=ranges[0];
     f.selection=Plain(sel.GetText(24001));
     if(f.Part){
      f.index=f.whole.IndexOf(f.selection,StringComparison.Ordinal);
      if(f.index<0)throw new Exception("选区位置不明确，已保留原文。");
      if(f.index!=f.whole.LastIndexOf(f.selection,StringComparison.Ordinal)){
       var before=doc.Clone();
       before.MoveEndpointByRange(System.Windows.Automation.Text.TextPatternRangeEndpoint.End,sel,System.Windows.Automation.Text.TextPatternRangeEndpoint.Start);
       f.index=Plain(before.GetText(24001)).Length;
       if(f.index+f.selection.Length>f.whole.Length||!f.whole.Substring(f.index).StartsWith(f.selection,StringComparison.Ordinal))
        throw new Exception("选区位置不明确，已保留原文。");
      }
     }
    }
   }
   if(f.whole.Length==0&&vp!=null)f.whole=Plain(vp.Current.Value);
  }else if(vp!=null)f.whole=Plain(vp.Current.Value);
  else throw new Exception("读不到这个输入框，请换一个普通输入框试试。");
  if(f.whole.Length>24000)throw new Exception("输入框过长，请先分段处理。");
  return f;
 }
 static readonly SemaphoreSlim reading=new SemaphoreSlim(1,1);
 internal static async Task<Field> Snapshot(IntPtr target,Func<bool> valid=null){
  if(!reading.Wait(0))throw new Exception("上一个输入框暂时没有响应，请稍后再试。");
  var task=Task.Run(()=>{try{return Read(target);}finally{reading.Release();}});
  if(await Task.WhenAny(task,Task.Delay(1800))!=task)throw new Exception("读取输入框超时，原文保持不变。");
  var result=await task;
  if(result.whole==null)await ChatRead(result,valid??(()=>true));
  return result;
 }
 static DataObject SaveClipboard(){
  var saved=new DataObject();var cur=Clipboard.GetDataObject();
  if(cur==null)return saved;
  foreach(var fmt in cur.GetFormats(false)){
   if(fmt=="Locale"||fmt=="OEMText"||fmt=="Text"||fmt=="CanUploadToCloudClipboard"||fmt=="CanIncludeInClipboardHistory"||fmt=="ExcludeClipboardContentFromMonitorProcessing")continue;
   if(fmt!=DataFormats.UnicodeText&&fmt!=DataFormats.Html&&fmt!=DataFormats.Rtf&&fmt!=DataFormats.CommaSeparatedValue&&fmt!=DataFormats.StringFormat)return null;
   var val=cur.GetData(fmt,false) as string;
   if(val!=null)saved.SetData(fmt,false,val);
  }
  if(cur.GetDataPresent(DataFormats.UnicodeText,true))saved.SetText(cur.GetData(DataFormats.UnicodeText,true) as string??"");
  return saved;
 }
 internal static async Task Paste(Field f,string output,Func<bool> valid){
  if(Modifiers())throw new Exception("请松开按键再试。");
  uint first=GetClipboardSequenceNumber();
  var saved=SaveClipboard();
  if(!valid()||first!=GetClipboardSequenceNumber()||GetForegroundWindow()!=f.window)throw new Exception("输入或剪贴板已变化，未替换。");
  if(saved==null){if(f.id.StartsWith("wx:"))throw new Exception("剪贴板已变化，微信原文保留。");TypeLine(f,output,valid);await Task.Delay(200);return;}
  var obj=new DataObject();obj.SetText(Plain(output).Replace("\n","\r\n"));
  obj.SetData("ExcludeClipboardContentFromMonitorProcessing",false,new System.IO.MemoryStream(new byte[]{1,0,0,0}));
  Clipboard.SetDataObject(obj,true,3,15);
  uint seq=GetClipboardSequenceNumber();
  try{
   if(!valid()||Modifiers()||GetForegroundWindow()!=f.window)throw new Exception("目标已变化，取消写入。");
   if(f.id.StartsWith("wx:")&&ChatFocus(f.window)!=f.id)throw new Exception("微信焦点已变，取消写入。");
   if(f.Part)Shortcut(86);else Shortcut(65,86);
   await Task.Delay(260);
  }finally{
   if(seq==GetClipboardSequenceNumber()){
    try{if(saved.GetFormats(false).Length==0)Clipboard.Clear();else Clipboard.SetDataObject(saved,true,4,20);}catch{}
   }
  }
 }
 internal static void UndoPart(Field f){
  if(Modifiers()||GetForegroundWindow()!=f.window)throw new Exception("请回到原窗口手动撤销。");
  Shortcut(90);
 }
}
}
