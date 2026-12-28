using System;
using System.Windows.Forms;
using Microsoft.Win32;
[assembly:System.Reflection.AssemblyVersion("1.1.1.0")]
[assembly:System.Reflection.AssemblyInformationalVersion("1.1.1-beta")]
namespace Light {
static class Startup {
 const string Key=@"Software\Microsoft\Windows\CurrentVersion\Run",Name="LightTranslate";
 internal static string Command(string path){return "\""+path+"\" --startup";}
 internal static bool Enabled(){
  using(var key=Registry.CurrentUser.OpenSubKey(Key)){
   return key!=null&&String.Equals(key.GetValue(Name) as string,Command(Application.ExecutablePath),StringComparison.OrdinalIgnoreCase);
  }
 }
 internal static void Set(bool enabled){
  string path=Application.ExecutablePath;
  if(enabled&&path.StartsWith(System.IO.Path.GetTempPath(),StringComparison.OrdinalIgnoreCase))
   throw new Exception("请先把轻译解压到固定文件夹，再打开程序设置自启。");
  if(enabled&&Command(path).Length>260)throw new Exception("文件路径过长，请移到较短的固定路径再试。");
  using(var key=Registry.CurrentUser.CreateSubKey(Key)){
   if(enabled)key.SetValue(Name,Command(path),RegistryValueKind.String);
   else if(String.Equals(key.GetValue(Name) as string,Command(path),StringComparison.OrdinalIgnoreCase))key.DeleteValue(Name,false);
  }
  if(Enabled()!=enabled)throw new Exception("Windows 未保存设置，请检查启动应用权限。");
 }
}
}
