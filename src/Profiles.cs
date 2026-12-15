
#if !V02
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Security.Cryptography.X509Certificates;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;
public static class Launch {
 // Validate installed CLI using WinTrust, cache-only, plus the publisher name.
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 class FileTrust {
  public uint size=(uint)Marshal.SizeOf(typeof(FileTrust));
  [MarshalAs(UnmanagedType.LPWStr)] public string path;
  public IntPtr file=IntPtr.Zero,subject=IntPtr.Zero;
 }
 [StructLayout(LayoutKind.Sequential)]
 class TrustData {
  public uint size=(uint)Marshal.SizeOf(typeof(TrustData));
  public IntPtr policy=IntPtr.Zero,client=IntPtr.Zero;
  public uint ui=2,checks=0,choice=1;
  public IntPtr file;
  public uint state=0;
  public IntPtr stateData=IntPtr.Zero,url=IntPtr.Zero;
  public uint flags=0x1000,context=0;
  public IntPtr settings=IntPtr.Zero;
 }
 [DllImport("wintrust.dll",ExactSpelling=true)]
 static extern int WinVerifyTrust(IntPtr h,[In]ref Guid action,[In]TrustData data);
 static bool Signed(string p){
  if(!File.Exists(p))return false;
  IntPtr mem=IntPtr.Zero;
  try{
   var trust=new FileTrust{path=p};mem=Marshal.AllocHGlobal(Marshal.SizeOf(trust));Marshal.StructureToPtr(trust,mem,false);
   var guid=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
   if(WinVerifyTrust(new IntPtr(-1),ref guid,new TrustData{file=mem})!=0)return false;
   using(var cert=new X509Certificate2(X509Certificate.CreateFromSignedFile(p))){
    string name=cert.GetNameInfo(X509NameType.SimpleName,false);
    return name=="OpenAI OpCo, LLC"||name=="OpenAI, L.L.C."||name=="OpenAI, Inc.";
   }
  }catch{return false;}
  finally{if(mem!=IntPtr.Zero){Marshal.DestroyStructure(mem,typeof(FileTrust));Marshal.FreeHGlobal(mem);}}
 }
 static string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
 public static string Desktop(){
  string root=Path.Combine(Local,"Microsoft","WindowsApps");
  foreach(var exe in new[]{"chatgpt-desktop.exe","codex-app.exe"}){
   string path=Path.Combine(root,"OpenAI.Codex_2p2nqsd0c76g0",exe);
   if(File.Exists(path))return path;
  }
  return null;
 }
 static string cli;
 public static string Cli(){
  if(cli!=null&&Signed(cli))return cli;
  var dir=Path.Combine(Local,"OpenAI","Codex","bin");
  if(Directory.Exists(dir)){
   foreach(var d in new DirectoryInfo(dir).GetDirectories().OrderByDescending(p=>p.LastWriteTimeUtc)){
    string p=Path.Combine(d.FullName,"codex.exe");if(Signed(p))return cli=p;
   }
  }
  return null;
 }
 public static string Web(int n){return Path.Combine(Path.GetDirectoryName(LogRoot.Home(n)),"desktop");}
 public static void ProfileEnvironment(ProcessStartInfo opt,string home,string web){
  foreach(string key in new[]{"OPENAI_API_KEY","CODEX_API_KEY","CODEX_ACCESS_TOKEN","OPENAI_BASE_URL","CODEX_CLI_PATH","CODEX_THREAD_ID","CODEX_INTERNAL_ORIGINATOR_OVERRIDE","ELECTRON_RUN_AS_NODE","CODEX_ELECTRON_USER_DATA_PATH"})opt.EnvironmentVariables.Remove(key);
  opt.EnvironmentVariables["CODEX_HOME"]=home;
  if(web!=null)opt.EnvironmentVariables["CODEX_ELECTRON_USER_DATA_PATH"]=web;
 }
 public static ProcessStartInfo Plan(int n,string file,string action,string project){
  if(n!=1&&n!=2)throw new ArgumentOutOfRangeException();
  if(action=="relay"&&project=="")throw new ArgumentException("请先选择项目");
  string home=LogRoot.Home(n),web=Web(n);
  if(!LogRoot.Local(home)||!LogRoot.Local(web))throw new IOException("空间目录必须在本机，不能为链接。");
  Directory.CreateDirectory(home);Directory.CreateDirectory(web);
  string dir=Path.GetDirectoryName(home);
  if(action=="cli"&&project=="")dir=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
  if((action=="cli"||action=="relay")&&project!=""){
   if(!LogRoot.Local(project)||!Directory.Exists(project))throw new IOException("请重新选择可访问的本机项目。");
   dir=project;
  }
  var opt=new ProcessStartInfo(file){UseShellExecute=false,WorkingDirectory=dir};
  ProfileEnvironment(opt,home,web);
  if(action=="desktop")opt.Arguments="--user-data-dir=\""+web+"\"";
  else if(action=="status"){
   opt.Arguments="login status";opt.CreateNoWindow=true;
   opt.RedirectStandardError=true;opt.RedirectStandardOutput=true;
  }else if(action=="login")opt.Arguments="login";
  else if(action=="relay")opt.Arguments="\""+Bridge.Prompt+"\"";
  else if(action!="cli")throw new ArgumentException();
  return opt;
 }
 public static string Check(int owner){
  try{
   var file=Cli();if(file==null)return "未找到受支持的已签名 CLI";
   if(!Directory.Exists(LogRoot.Home(owner)))return "尚未建立空间";
   using(var p=Process.Start(Plan(owner,file,"status",""))){
    if(!p.WaitForExit(9000))return "检查超时";
    var msg=p.StandardError.ReadToEnd()+" "+p.StandardOutput.ReadToEnd();
    if(p.ExitCode==0&&msg.IndexOf("ChatGPT",StringComparison.OrdinalIgnoreCase)>=0)return "CLI 已登录 · 请核对套餐";
    if(msg.IndexOf("not logged in",StringComparison.OrdinalIgnoreCase)>=0)return "CLI 尚未登录";
    return "CLI 登录情况未知";
   }
  }catch{return "CLI 检查失败";}
 }
}
public partial class Starfolio {
 string project="";
 Dictionary<int,Process> clients=new Dictionary<int,Process>();
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int how);
 bool Activate(int owner){
  Process p;
  if(!clients.TryGetValue(owner,out p))return false;
  try{
   if(p.HasExited)return false;p.Refresh();var handle=p.MainWindowHandle;
   if(handle==IntPtr.Zero)return false;
   if(IsIconic(handle))ShowWindowAsync(handle,9);
   return SetForegroundWindow(handle);
  }catch{return false;}
 }
 async void OpenProfile(int n,string mode,TextBlock note,Button trigger){
  trigger.IsEnabled=false;
  try{
   bool desktop=mode=="desktop";
   if(desktop&&nativeOwner==n){Native(note);return;}
   if(desktop&&Activate(n)){note.Text="已切到上次启动的窗口，请核对账号。";return;}
   if((!Directory.Exists(LogRoot.Home(n))||(desktop&&!clients.ContainsKey(n)))&&MessageBox.Show(Window.GetWindow(trigger),
    "将请求使用独立的本地空间。请只在官方界面登录 "+(n==1?"Pro":"Plus")+"。\n\n如果桌面端跳回原窗口或已显示另一个账号，请勿退出原账号。改用下方的 CLI 登录。","首次使用",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
   string file=desktop?Launch.Desktop():await Task.Run(()=>Launch.Cli());
   if(file==null){note.Text=desktop?"未发现受支持的桌面入口，可使用 CLI。":"未检测到官方签名的内置 CLI。";return;}
   var proc=Process.Start(Launch.Plan(n,file,mode,project));
   if(proc==null)throw new IOException("系统未能启动客户端。");
   if(desktop){
    clients[n]=proc;note.Text="已请求启动。请在官方窗口确认身份。";
    await Task.Delay(2300);
    note.Text=Instance(n);
   }else{
    note.Text=mode=="login"?"请在官方浏览器登录，随后检查状态。":"已启动 CLI，请核对当前身份。";
   }
  }catch(Exception e){MessageBox.Show(Window.GetWindow(trigger),e.Message,"启动提示");}
  finally{trigger.IsEnabled=true;}
 }
 Window AccountWindow(){
  Window d=Dialog("双账号启动台",928,686);
  var grid=new Grid{Margin=new Thickness(24,18,24,18)};d.Content=grid;
  grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  grid.RowDefinitions.Add(new RowDefinition());
  grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  var intro=new StackPanel();grid.Children.Add(intro);
  var top=new DockPanel();
  var original=ActionButton("打开原版 ChatGPT");DockPanel.SetDock(original,Dock.Right);top.Children.Add(original);
  var map=new ComboBox{Style=(Style)w.FindResource("sfChoice"),ItemsSource=new[]{"两边均独立","Pro 使用原版","Plus 使用原版"},SelectedIndex=nativeOwner,MinWidth=147,Margin=new Thickness(0,0,10,0),VerticalContentAlignment=VerticalAlignment.Center};
  DockPanel.SetDock(map,Dock.Right);top.Children.Add(map);
  top.Children.Add(Block("双账号启动台",23,"#312947"));intro.Children.Add(top);
  var expl=Caption("点立绘即可启动。原版沿用开始菜单的登录，独立模式保留原有目录。角色标签不验证账号身份。");
  original.Click+=(s,e)=>Native(expl);intro.Children.Add(expl);
  var notes=new TextBlock[2];var labels=new Button[2];
  Action refresh=()=>{for(int i=0;i<2;i++){notes[i].Text=Instance(i+1);labels[i].Content=nativeOwner==i+1?"打开原版":"打开独立窗口";}};
  map.SelectionChanged+=(s,e)=>{
   if(map.SelectedIndex<0)return;
   nativeOwner=map.SelectedIndex;Remember();refresh();
#if !V031
   QuotaMappingChanged();
#endif
  };
  var columns=new Grid();RenderOptions.SetBitmapScalingMode(columns,BitmapScalingMode.HighQuality);Grid.SetRow(columns,1);grid.Children.Add(columns);
  columns.ColumnDefinitions.Add(new ColumnDefinition());columns.ColumnDefinitions.Add(new ColumnDefinition());
  var art=new[]{ImageAsset("ProBody.png"),ImageAsset("PlusBody.png")};
  for(int i=0;i<2;i++){
   int k=i,owner=i+1;
   var card=new Border{Background=Surface,Margin=new Thickness(i==0?0:8,0,i==0?8:0,0),CornerRadius=new CornerRadius(14),Padding=new Thickness(13,14,13,14)};
   Grid.SetColumn(card,i);columns.Children.Add(card);
   var inside=new Grid();card.Child=inside;
   inside.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(0.47,GridUnitType.Star)});inside.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(0.53,GridUnitType.Star)});
   var portrait=new Button{Background=Surface,Padding=new Thickness(0),ToolTip="点击立绘启动对应桌面环境",Content=new Image{Source=art[i],Stretch=Stretch.Uniform,Margin=new Thickness(0,0,6,0),MaxHeight=333}};
#if !V031
   if(look.Motion){
    var motion=new DragonScene(look.Theme,i){Width=165,Height=290};
    FollowPointer(portrait,motion);
    motion.Notice+=message=>portrait.Content=new Image{Source=art[k],Stretch=Stretch.Uniform,MaxHeight=333};
    portrait.Content=motion;
   }
#endif
   inside.Children.Add(portrait);
   var p=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,0,0)};Grid.SetColumn(p,1);inside.Children.Add(p);
   string accent=i==0?"#6544B0":"#B1486B";
   var badge=Block(i==0?"PRO  /  01":"PLUS  /  02",13,accent);badge.FontWeight=FontWeights.Bold;p.Children.Add(badge);
   var nickname=Block(look.Names[i],19,"#2D283A");nickname.TextWrapping=TextWrapping.NoWrap;nickname.TextTrimming=TextTrimming.CharacterEllipsis;nickname.ToolTip=RoleName(i);p.Children.Add(nickname);
   var note=Caption(Instance(owner));notes[k]=note;note.MinHeight=41;note.ToolTip=LogRoot.Home(owner);p.Children.Add(note);
   var menu=new StackPanel();
   var advanced=new Expander{Foreground=Swatch("Ink"),Header=Block("高级选项 · 独立 CLI",12,"#37344A"),FontSize=12,Content=menu,Margin=new Thickness(0,7,0,0)};
   foreach(string mode in new[]{"desktop","login","cli","status","read"}){
    string label=mode=="desktop"?"打开或切回桌面版":mode=="login"?"CLI 官方登录":mode=="cli"?"在项目中打开 CLI":mode=="status"?"检查 CLI 状态":"查看已标记的对话";
    var b=ActionButton(label,mode=="desktop");b.FontSize=13;b.Margin=new Thickness(0,0,0,7);
    if(mode=="desktop"){
     labels[k]=b;b.Background=Color(accent);p.Children.Add(b);
     portrait.Click+=(ss,ee)=>{if(b.IsEnabled)b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));};
    }else if(mode=="read")p.Children.Add(b);else menu.Children.Add(b);
    b.Click+=async(s,e)=>{
     if(mode=="status"){b.IsEnabled=false;note.Text="正在检查…";note.Text=await Task.Run(()=>Launch.Check(owner));b.IsEnabled=true;return;}
     if(mode=="read"){d.Close();search.Clear();Rebuild(null);Filter(owner);return;}
     OpenProfile(owner,mode,note,b);
    };
   }
#if !V031
   var take=ActionButton("CLI 发送接手指令");
   take.Margin=new Thickness(0,0,0,4);menu.Children.Add(take);
   take.Click+=(s,e)=>{
    try{
     var state=new Relay(project);
     CheckHandoff(state,owner-1);
     if(state.Revision=="")throw new IOException("请先在项目接力中更新进度。");
     if(MessageBox.Show(d,"将向此角色的独立 CLI 发送接手指令并启动任务。请确认原任务已暂停、CLI 登录正确。\n\n"+state.Root+"\n"+Bridge.Prompt,"确认交接",MessageBoxButton.OKCancel)==MessageBoxResult.OK){CheckHandoff(state,owner-1);OpenProfile(owner,"relay",note,take);}
    }catch(Exception ex){MessageBox.Show(d,ex.Message);}
   };
#endif
   p.Children.Add(advanced);
  }
  refresh();
  var bottom=new StackPanel();Grid.SetRow(bottom,2);grid.Children.Add(bottom);
  var line=new DockPanel{Margin=new Thickness(0,15,0,0)};bottom.Children.Add(line);
  var choose=ActionButton("选择共同项目");line.Children.Add(choose);
  var reset=ActionButton("重置");DockPanel.SetDock(reset,Dock.Right);line.Children.Add(reset);
  var location=Block(project==""?"选择后，两个账号会从同一个本地工程目录启动 CLI。":project,13,"#514973");location.TextTrimming=TextTrimming.CharacterEllipsis;location.TextWrapping=TextWrapping.NoWrap;location.VerticalAlignment=VerticalAlignment.Center;line.Children.Add(location);
  choose.Click+=(s,e)=>{
   using(var f=new Forms.FolderBrowserDialog{Description="选择双方共用的本地工程目录。请先确认上一位已停止编辑。",ShowNewFolderButton=false}){
    if(f.ShowDialog()!=Forms.DialogResult.OK)return;
    try{project=Bridge.Resolve(f.SelectedPath);Remember();}catch(Exception ex){MessageBox.Show(d,ex.Message);return;}
    location.Text=project;location.ToolTip=project;
   }
  };
  reset.Click+=(s,e)=>{project="";Remember();location.Text="已恢复为用户主目录。";location.ToolTip=null;};
  bottom.Children.Add(Caption("映射只改变下次启动方式，不迁移数据。CLI 始终使用独立空间。星笺只能确认本次启动并能定位的窗口，登录账号请以官方界面为准。"));
  return d;
 }
}
#endif
