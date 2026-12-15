using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

public static class Bridge {
 public const string Prompt="接手这个项目。首次仅阅读 CODEX_HANDOFF.md 最新进度，不要重读背景。核对当前工程与未完成项后直接继续；如上一位还在写入，请先只读。";
 public static string Config{get{return Path.Combine(Vault.Root,"launcher.sf2");}}
 public const string NativeTarget=@"shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App";
 public static ProcessStartInfo NativePlan(){
  return new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),NativeTarget){UseShellExecute=false};
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr sa,uint mode,uint flags,IntPtr template);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern uint GetFinalPathNameByHandle(SafeFileHandle h,StringBuilder b,uint size,uint flags);
 public static string Resolve(string p){
  if(String.IsNullOrWhiteSpace(p)||!Path.IsPathRooted(p)||p.StartsWith(@"\\")||!Directory.Exists(p))throw new IOException("请选择存在的本机目录。");
  using(var h=CreateFile(p,0,7,IntPtr.Zero,3,0x02000000,IntPtr.Zero)){
   var b=new StringBuilder(4096);uint n=h.IsInvalid?0:GetFinalPathNameByHandle(h,b,(uint)b.Capacity,0);
   if(n==0||n>=b.Capacity)throw new IOException("无法核对实际目录。");
   string s=b.ToString();if(s.StartsWith(@"\\?\"))s=s.Substring(4);
   if(s.Length<4||s[1]!=':'||!LogRoot.Local(s)||!Directory.Exists(s))throw new IOException("请选择本机的工程子目录。");
   return s;
  }
 }
 public static int Merge(List<Chat> current,List<Chat> incoming){
  var keys=new HashSet<string>(current.Select(c=>c.Key),StringComparer.OrdinalIgnoreCase);
  int count=current.Count;foreach(var c in incoming)if(keys.Add(c.Key))current.Add(c);return current.Count-count;
 }
}
public partial class Starfolio {
 int nativeOwner;
 bool prefError;
 void ReadPreferences(){
  if(File.Exists(Bridge.Config)){
   try{Vault.Read(Bridge.Config,r=>{if(r.ReadString()!="SF-PREF1")throw new InvalidDataException();int who=r.ReadInt32();string dir=r.ReadString();if(who<0||who>2)throw new InvalidDataException();nativeOwner=who;project=dir;return true;});}
   catch{prefError=true;project="";nativeOwner=0;}
  }
 }
 void Remember(){
  try{
   if(prefError)throw new IOException("旧设置不能读取，已保留原文件。");
   Vault.Write(Bridge.Config,b=>{b.Write("SF-PREF1");b.Write(nativeOwner);b.Write(project);});
  }catch(Exception e){MessageBox.Show(w,"本次设置仅临时生效。"+e.Message);}
 }
 void Native(TextBlock note){
  try{Process.Start(Bridge.NativePlan());note.Text="已请求打开开始菜单版本，请核对原登录。";}
  catch(Exception e){MessageBox.Show(w,e.Message,"请用开始菜单打开 ChatGPT");}
 }
 string Instance(int n){
  if(nativeOwner==n)return "原生窗口 · 沿用原登录";
  Process p;
  if(clients.TryGetValue(n,out p))try{
   if(!p.HasExited){p.Refresh();if(p.MainWindowHandle!=IntPtr.Zero)return "独立窗口 · PID "+p.Id;return "已启动 · 窗口待确认";}
   return "可能已转交已有窗口";
  }catch{}
  return Directory.Exists(Launch.Web(n))?"独立目录已存在":"独立目录尚未创建";
 }
 void BackupDialog(){
  var d=Dialog("档案备份",540,310);var p=new StackPanel{Margin=new Thickness(23)};d.Content=p;
  p.Children.Add(DisplayType.Label("备份与合并",LabelBrush("#342A4F")));
  p.Children.Add(Caption("备份收录的文字、来源、路径和分类。仅当前 Windows 用户在本机可恢复，不含登录信息、附件或原始数据库。"));
  var save=ActionButton("新建加密备份",true);save.IsEnabled=all.Count>0;p.Children.Add(save);
  var open=ActionButton("从备份补回缺少的记录");open.Margin=new Thickness(0,10,8,6);p.Children.Add(open);
  p.Children.Add(Caption("按来源键去重，保留已有条目。恢复时先预览数量，再确认合并。"));
  save.Click+=(s,e)=>{
   var pick=new SaveFileDialog{FileName="Starfolio-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".sfb",Filter="星笺备份|*.sfb"};
   if(pick.ShowDialog(d)!=true)return;
   try{
    if(File.Exists(pick.FileName)||!pick.FileName.EndsWith(".sfb",StringComparison.OrdinalIgnoreCase))throw new IOException("请另选一个新的 .sfb 文件名。");
    Vault.SaveAs(pick.FileName,all);
    if(Vault.LoadFrom(pick.FileName).Count!=all.Count)throw new IOException("备份核对失败。");
    Status("备份已验证，共 "+all.Count+" 条。");d.Close();
   }catch(Exception ex){MessageBox.Show(d,ex.Message);}
  };
  open.Click+=(s,e)=>{
   var pick=new OpenFileDialog{Filter="星笺备份|*.sfb"};
   if(pick.ShowDialog(d)!=true)return;
   try{
    var data=Vault.LoadFrom(pick.FileName);
    var merged=all.ToList();int count=Bridge.Merge(merged,data);
    if(count==0){MessageBox.Show(d,"没有需要补回的记录。");return;}
    if(MessageBox.Show(d,"备份共 "+data.Count+" 条，将补回 "+count+" 条。"+(enabled?"加密索引会一同更新。":"仅在内存中载入。"),"合并确认",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
    all=merged.OrderByDescending(c=>c.Stamp).ToList();search.Clear();Rebuild(null);Filter(-1);Status("已补回 "+count+" 条。");if(enabled)Persist();d.Close();
   }catch(Exception ex){MessageBox.Show(d,"未能恢复。"+ex.Message);}
  };
  d.ShowDialog();
 }
}
