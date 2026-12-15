#if !V031
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using System.Reflection;
using Forms=System.Windows.Forms;

internal static class StartOption {
 const string key=@"Software\Microsoft\Windows\CurrentVersion\Run",name="Starfolio";
 public static string Command(string path){return "\""+path+"\" --tray";}
 public static string Read(){
  using(var reg=Registry.CurrentUser.OpenSubKey(key))return reg==null?"":(reg.GetValue(name) as string??"");
 }
 public static void Save(bool enabled,string path){
  string before=Read(),current=Command(path);
  if(!enabled&&before=="")return;
  if(before!=""&&before!=current&&(!enabled||!before.EndsWith("\" --tray",StringComparison.OrdinalIgnoreCase)))throw new IOException("开机启动项属于其他程序或版本，请先在对应版本中取消。");
  using(var reg=Registry.CurrentUser.CreateSubKey(key)){
   if(enabled)reg.SetValue(name,current,RegistryValueKind.String);
   else reg.DeleteValue(name,false);
  }
 }
}
#if !INSTALLER
public partial class Starfolio {
 static string WakeName{get{return @"Local\Starfolio-Desk-Wake-"+System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;}}
 static bool WakeDesk(){
  try{using(var handle=EventWaitHandle.OpenExisting(WakeName))return handle.Set();}catch{return false;}
 }
#if !TEST
 Forms.NotifyIcon tray;
#endif
 void BringBack(){
  if(quotaClosed)return;
  w.Show();w.ShowInTaskbar=true;
  if(w.WindowState==WindowState.Minimized)w.WindowState=WindowState.Normal;
  var dialog=w.OwnedWindows.Cast<Window>().LastOrDefault(x=>x.IsVisible);
  (dialog??w).Activate();
 }
 void SetupDesktop(){
#if !TEST
  w.ContentRendered+=(s,e)=>{
   if(tray!=null)return;
   try{
    var menu=new Forms.ContextMenuStrip();
    menu.Items.Add("打开星笺",null,(a,b)=>BringBack());
    menu.Items.Add("刷新额度",null,(a,b)=>RefreshQuotas());
    menu.Items.Add("退出星笺",null,(a,b)=>{if(w.IsEnabled)w.Close();else BringBack();});
    tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),Text="星笺 · 双账号工作台",ContextMenuStrip=menu,Visible=true};
    tray.MouseClick+=(a,b)=>{if(b.Button==Forms.MouseButtons.Left)BringBack();};
    if(Environment.GetCommandLineArgs().Skip(1).Contains("--tray"))w.WindowState=WindowState.Minimized;
   }catch{if(tray!=null)tray.Dispose();tray=null;Tip("托盘不可用，最小化后可从任务栏恢复。");}
  };
  w.StateChanged+=(s,e)=>{
   if(tray==null||quotaClosed)return;
   if(w.WindowState==WindowState.Minimized&&desk.ToTray){
    w.ShowInTaskbar=false;
   }else w.ShowInTaskbar=true;
  };
  w.Closed+=(s,e)=>{
   if(tray!=null){tray.Visible=false;tray.ContextMenuStrip.Dispose();var icon=tray.Icon;tray.Dispose();if(icon!=null)icon.Dispose();tray=null;}
  };
#endif
 }
 void RunDesk(Application app){
  using(var request=new EventWaitHandle(false,EventResetMode.AutoReset,WakeName)){
   var listener=ThreadPool.RegisterWaitForSingleObject(request,(state,timeout)=>{
    if(!w.Dispatcher.HasShutdownStarted)w.Dispatcher.BeginInvoke(new Action(BringBack));
   },null,Timeout.Infinite,false);
   try{app.Run(w);}finally{listener.Unregister(null);}
  }
 }
 void ExportDesk(Window parent){
  var pick=new SaveFileDialog{FileName="Starfolio-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".sfw",Filter="工作台备份|*.sfw"};
  if(pick.ShowDialog(parent)!=true)return;
  try{desk.Save(pick.FileName,true);MessageBox.Show(parent,"已完成加密备份并回读验证。");}
  catch(Exception ex){MessageBox.Show(parent,ex.Message);}
 }
 void ImportDesk(Window parent){
  var pick=new OpenFileDialog{Filter="工作台备份|*.sfw"};
  if(pick.ShowDialog(parent)!=true)return;
  try{
   var backup=DeskBook.Read(pick.FileName);
   var merged=desk.Copy();int tasks=merged.Merge(backup);int add=merged.Projects.Count-desk.Projects.Count;
   if(add==0&&tasks==0){MessageBox.Show(parent,"没有需要补回的项目和任务。");return;}
   if(MessageBox.Show(parent,"将补回 "+add+" 个项目和 "+tasks+" 项任务。保留已有任务和当前工程。","确认合并",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
   if(ChangeDesk(b=>b.Merge(backup)))Tip("已合并工作台备份。请在项目管理中核对工程路径。");
  }catch(Exception ex){MessageBox.Show(parent,ex.Message);}
 }
 void DesktopPreferences(){
  var d=Dialog("设置与备份",636,537);
  var p=ToolPane(d,"设置与备份","仅在当前 Windows 用户下生效。关闭主窗口会退出星笺，最小化时仍可监测额度。");
  var minimize=new CheckBox{Content="最小化到系统托盘",Foreground=Swatch("Ink"),IsChecked=desk.ToTray,Margin=new Thickness(0,4,0,11)};
  var startup=new CheckBox{Content="登录 Windows 时自动启动星笺",Foreground=Swatch("Ink")};
  string path=Assembly.GetExecutingAssembly().Location;
  bool initial=false;
  try{initial=StartOption.Read()==StartOption.Command(path);startup.IsChecked=initial;}catch{startup.IsEnabled=false;}
  p.Children.Add(minimize);p.Children.Add(startup);
  p.Children.Add(Caption("启动位置会固定为当前程序。移动或更新程序后，请重新核对开机启动选项。"));
  p.Children.Add(Tiny("本机加密备份",16,"Ink"));
  p.Children.Add(Caption("工作台备份包含工程路径、任务和任务时间线。档案备份另存对话。仅当前 Windows 用户在本机可恢复，不包含登录、Hooks、共享记忆和工程文件。"));
  var row=new StackPanel{Orientation=Orientation.Horizontal};p.Children.Add(row);
  ToolAction(row,"备份工作台",()=>ExportDesk(d));
  ToolAction(row,"补回项目与任务",()=>ImportDesk(d));
  ToolAction(row,"对话档案备份",()=>{d.Close();ClickDesk("Backups");});
  p.Children.Add(Caption("恢复时补齐缺少的项目或任务，保留同一编号的已有记录。请定期单独备份自己的工程目录。"));
  var last=new StackPanel{Orientation=Orientation.Horizontal};p.Children.Add(last);
  ToolAction(last,"保存设置",()=>{
   try{
    bool enabled=startup.IsChecked==true;
    if(enabled!=initial)StartOption.Save(enabled,path);
    if(!ChangeDesk(b=>b.ToTray=minimize.IsChecked==true))return;
    d.Close();Tip("已保存系统设置。");
   }catch(Exception ex){MessageBox.Show(d,ex.Message);}
  },true);
  ToolAction(last,"取消",()=>d.Close()).IsCancel=true;displayTool(d);
 }
}
#endif
#endif
