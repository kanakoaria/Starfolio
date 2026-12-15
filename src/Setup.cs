using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
[assembly: AssemblyTitle("星笺 · 安装程序")]
[assembly: AssemblyProduct("Starfolio Setup")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.2")]

internal static class Setup {
 static string folder,desktop,menu;
 static string Target{get{return Path.Combine(folder,"Starfolio.exe");}}
 static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static string Digest(byte[] bytes){
  using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes));
 }
 static byte[] Payload(){
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("payload"))
  using(var output=new MemoryStream()){stream.CopyTo(output);return output.ToArray();}
 }
 static void Guard(string path){
  if((Directory.Exists(path)||File.Exists(path))&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
   throw new IOException("安装目标是目录联接或文件链接，请核对位置。");
 }
 static void CheckTarget(){
  Guard(Path.GetDirectoryName(folder));Guard(folder);Guard(Target);
  if(File.Exists(Target)&&FileVersionInfo.GetVersionInfo(Target).ProductName!="Starfolio")throw new IOException("存在同名文件，已保留。");
#if !TEST_INSTALL
  Mutex running;
  if(Mutex.TryOpenExisting(@"Local\Starfolio-Dragon-02"+System.Security.Principal.WindowsIdentity.GetCurrent().User.Value,out running)){
   running.Dispose();throw new IOException("请先正常退出正在运行的星笺，包括托盘中的窗口。无需关闭 Codex。");
  }
#endif
 }
 static void Shortcut(string link,bool checkOnly,bool remove=false){
  Guard(link);
  if(remove&&!File.Exists(link))return;
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  try{
   dynamic shortcut=shell.CreateShortcut(link);
   try{
    if(File.Exists(link)&&(!Same((string)shortcut.TargetPath,Target)||!String.IsNullOrEmpty((string)shortcut.Arguments))){
     if(remove)return;
     throw new IOException("存在指向其他程序的快捷方式，请先核对 "+link);
    }
    if(checkOnly)return;
    if(remove){File.Delete(link);return;}
    shortcut.TargetPath=Target;shortcut.WorkingDirectory=folder;
    shortcut.Description="星笺 · 白龙姐妹工作台";shortcut.Save();
   }finally{Marshal.FinalReleaseComObject(shortcut);}
  }finally{Marshal.FinalReleaseComObject(shell);}
 }
 static void Install(bool icon){
  CheckTarget();Shortcut(menu,true);if(icon)Shortcut(desktop,true);
  Directory.CreateDirectory(folder);
  string tmp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
  try{
   var data=Payload();
   using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    file.Write(data,0,data.Length);file.Flush(true);
   }
   if(Digest(data)!=Digest(File.ReadAllBytes(tmp)))throw new IOException("安装文件校验失败。");
   if(File.Exists(Target))File.Replace(tmp,Target,null);else File.Move(tmp,Target);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
  Shortcut(menu,false);if(icon)Shortcut(desktop,false);
 }
 static void Uninstall(){
  CheckTarget();
#if !TEST_INSTALL
  if(StartOption.Read()==StartOption.Command(Target))StartOption.Save(false,Target);
#endif
  Shortcut(desktop,false,true);Shortcut(menu,false,true);
  if(File.Exists(Target))File.Delete(Target);
 }
 [STAThread] static int Main(){
#if TEST_INSTALL
  try{
   var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"qa-install-"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(root);folder=Path.Combine(root,"程序");desktop=Path.Combine(root,"模拟桌面.lnk");menu=Path.Combine(root,"模拟菜单.lnk");
   Install(false);
   if(!File.Exists(menu)||File.Exists(desktop)||Digest(Payload())!=Digest(File.ReadAllBytes(Target)))throw new Exception("payload");
   Install(true);
   if(!File.Exists(desktop))throw new Exception("shortcut");
   var marker=Path.Combine(folder,"preserve.txt");File.WriteAllText(marker,"keep");
   Uninstall();
   if(File.Exists(menu)||File.Exists(desktop)||File.Exists(Target)||!File.Exists(marker))throw new Exception("cleanup");
   Console.WriteLine("Installer: private test folder, update, payload, shortcut targets, scoped removal and preserved files OK");return 0;
  }catch(Exception e){Console.WriteLine(e);return 1;}
#else
  Application.EnableVisualStyles();
  folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Starfolio","Desktop");
  desktop=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"星笺 Starfolio.lnk");
  menu=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"星笺 Starfolio.lnk");
  bool exists=File.Exists(Target);
  var dialog=new Form{Text="星笺 · Starfolio",Font=new Font("Microsoft YaHei UI",10),ClientSize=new Size(546,325),
   FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterScreen,
   AutoScaleMode=AutoScaleMode.Dpi,BackColor=Color.FromArgb(247,247,252),ForeColor=Color.FromArgb(41,36,65)};
  dialog.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  var purple=Color.FromArgb(103,82,185);
  dialog.Controls.Add(new Label{Text="✦   星笺工作台    /    v1.0 RC2",Font=new Font("Microsoft YaHei UI",17,FontStyle.Bold),ForeColor=purple,Location=new Point(25,23),AutoSize=true});
  dialog.Controls.Add(new Label{Text="安装到当前用户的目录，同时创建开始菜单快捷方式。\r\n旧版数据、工程文件和账号设置会保留。",Location=new Point(28,82),Size=new Size(488,51)});
  dialog.Controls.Add(new TextBox{Text=folder,ReadOnly=true,BackColor=Color.White,BorderStyle=BorderStyle.FixedSingle,Location=new Point(29,140),Width=486});
  var icon=new CheckBox{Text="创建桌面快捷方式",Checked=true,Location=new Point(30,185),AutoSize=true};dialog.Controls.Add(icon);
  var install=new Button{Text=exists?"更新或修复":"安装星笺",FlatStyle=FlatStyle.Flat,BackColor=purple,ForeColor=Color.White,Location=new Point(375,245),Size=new Size(140,43)};
  var remove=new Button{Text="卸载程序",Visible=exists,Location=new Point(28,245),Size=new Size(120,43)};
  var cancel=new Button{Text="取消",Location=new Point(248,245),Size=new Size(110,43),DialogResult=DialogResult.Cancel};
  dialog.Controls.AddRange(new Control[]{install,remove,cancel});dialog.CancelButton=cancel;
  install.Click+=(s,e)=>{
   try{Install(icon.Checked);MessageBox.Show(dialog,"安装完成。请从开始菜单或桌面打开星笺。\n再次运行此安装包可更新或卸载。");dialog.Close();}
   catch(Exception ex){MessageBox.Show(dialog,ex.Message,"未完成安装");}
  };
  remove.Click+=(s,e)=>{
   if(MessageBox.Show(dialog,"移除本版程序和它的快捷方式？本机数据、账号、自动记忆及已启用的 Hooks 均会保留。","卸载星笺",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
   try{Uninstall();MessageBox.Show(dialog,"程序已卸载，已保留用户数据。");dialog.Close();}catch(Exception ex){MessageBox.Show(dialog,ex.Message);}
  };
  dialog.ShowDialog();return 0;
#endif
 }
}
