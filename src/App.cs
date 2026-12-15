using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;
using Microsoft.Win32;

#if !V031
[assembly: AssemblyTitle("星笺 · Starfolio")]
[assembly: AssemblyProduct("Starfolio")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.3")]
[assembly: AssemblyInformationalVersion("1.0.0-rc.3")]
#endif

public partial class Starfolio {
 Window w;
 List<Chat> all=new List<Chat>();
 ListBox items;
 TextBox search;
 ComboBox tag;
 bool updating;
 int filter=-1;
 BitmapSource[] faces;
 Brush Color(string x){return ThemeColor(x);}
 T C<T>(string name) where T:class {return w.FindName(name) as T;}
 Button Btn(string n){return C<Button>(n);}
 void Say(string n,string text){C<TextBlock>(n).Text=text;}
 void Status(string text){Say("Status",text);C<TextBlock>("Status").ToolTip=text;}
 Chat Selected{get{return items.SelectedItem as Chat;}}
 public Starfolio(){
  var asm=Assembly.GetExecutingAssembly();
  using(var s=asm.GetManifestResourceStream("Main.xaml"))w=(Window)XamlReader.Load(s);
  ReadLook();
  faces=new[]{ImageAsset("Pro.png"),ImageAsset("Plus.png")};
  C<ImageBrush>("Night").ImageSource=faces[0];C<ImageBrush>("Day").ImageSource=faces[1];w.Icon=faces[0];
  items=C<ListBox>("Items");search=C<TextBox>("Search");tag=C<ComboBox>("Tag");
  Btn("All").Click+=(s,e)=>Filter(-1);Btn("Pro").Click+=(s,e)=>Filter(1);Btn("Plus").Click+=(s,e)=>Filter(2);
  Btn("Import").Click+=(s,e)=>Import(false);Btn("Folder").Click+=(s,e)=>Import(true);
  Btn("Clear").Click+=(s,e)=>ClearList();
  Btn("Avatar").Click+=(s,e)=>SaveAvatar();
  Btn("Export").Click+=(s,e)=>SaveText(false);
  Btn("Handoff").Click+=(s,e)=>SaveText(true);
  items.SelectionChanged+=(s,e)=>ShowChat();
  var delay=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(190)};
  delay.Tick+=(s,e)=>{delay.Stop();Refresh(null);};
  search.TextChanged+=(s,e)=>{delay.Stop();if(all.Count<100)Refresh(null);else delay.Start();};
  tag.SelectionChanged+=(s,e)=>{
   if(updating||Selected==null||tag.SelectedIndex<0)return;
   Chat c=Selected;c.Tag=tag.SelectedIndex;Refresh(c);Changed();
  };
  Configure();
#if !V031
  SetupCompanions();SetupQuotas();SetupDesk();
#else
  Btn("Home").Visibility=Visibility.Collapsed;
  Btn("Garden").Visibility=Visibility.Collapsed;
  Btn("Appearance").Visibility=Visibility.Collapsed;
  Btn("QuotaRefresh").Visibility=Visibility.Collapsed;Say("QuotaTitle","按来源筛选");
  C<Grid>("ProQuota").Visibility=C<Grid>("PlusQuota").Visibility=Visibility.Collapsed;
#endif
 }
 void Filter(int k){
#if !V031
  if(deskReady)Page(false);
#endif
  filter=k;
  PaintFilters();
#if !V031
  if(companionsReady)PaintCompanions(DateTime.UtcNow);
#endif
  Refresh(null);
 }
 void Refresh(Chat keep){
  string q=search.Text.Trim();
  C<TextBlock>("Hint").Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
  var list=all.Where(c=>(filter<0||filter==c.Tag)&&(CurrentProject==null||c.Project==CurrentProject)&&c.Match(q)).ToList();
  Say("Info",all.Count==0?"只显示已导入或已加密保存的对话":"本次载入 "+all.Count+" 条对话   ·   原始文件只读");
  Btn("Clear").IsEnabled=all.Count>0;
  Btn("Vault").IsEnabled=blocked||enabled||all.Count>0;
  cats.IsEnabled=all.Count>0;
  PaintNames();
  Say("Count",list.Count+" 条结果");
  items.ItemsSource=list;items.SelectedItem=keep!=null&&list.Contains(keep)?keep:list.FirstOrDefault();
  if(Selected==null)ShowChat();
 }
 TextBlock Block(string value,double size,string color){
  return new TextBlock{Text=value,FontSize=size,Foreground=LabelBrush(color),TextWrapping=TextWrapping.Wrap,LineHeight=size*1.65};
 }
 void ShowChat(){
  var c=Selected;var panel=C<StackPanel>("Talk");panel.Children.Clear();
  updating=true;tag.SelectedIndex=c==null?-1:c.Tag;updating=false;
  tag.IsEnabled=Btn("Classify").IsEnabled=Btn("Export").IsEnabled=Btn("Handoff").IsEnabled=c!=null;
  Say("TitleText",c==null?"暂无对话":c.Title);
  C<TextBlock>("TitleText").ToolTip=c==null?"":c.Title;
  if(c==null){
   C<TextBlock>("PathText").ToolTip=null;
   Say("PathText","");var empty=Block(all.Count==0?"点击右上角「导入对话」选择文件，或用「选目录」读取本机记录。":"没有找到匹配项。请修改关键词或选择全部对话。",14,"#79778B");empty.SetResourceReference(TextBlock.ForegroundProperty,"sfMuted");panel.Children.Add(empty);return;
  }
  Say("PathText",c.Project+"   ·   "+c.Lines.Count+" 条消息");
  C<TextBlock>("PathText").ToolTip=c.Where+"\n"+c.Source;
  string q=search.Text.Trim();int idx=q==""?-1:c.Lines.FindIndex(l=>Chat.Find(l.Body,q)>=0);
  int first=idx>=0?Math.Max(0,idx-1):Math.Max(0,c.Lines.Count-18);
  Fill(c,first,idx,q);
 }
 void Fill(Chat c,int start,int match,string q){
  var panel=C<StackPanel>("Talk");panel.Children.Clear();
  int end=Math.Min(start+18,c.Lines.Count);
  if(start>0)More(panel,"↑  较早消息",()=>Fill(c,Math.Max(0,start-18),-1,q));
  Border target=null;
  for(int i=start;i<end;i++){
   Turn l=c.Lines[i];bool u=l.Role=="user";string title=u?"我":c.Tag==1?look.Names[0]+"  /  Pro":c.Tag==2?look.Names[1]+"  /  Plus":"助手";
   var h=Block(title+"     ·     "+(i+1),12,u?"#736F82":"#6950AE");h.FontWeight=FontWeights.Bold;h.Margin=new Thickness(0,10,0,5);panel.Children.Add(h);
   h.SetResourceReference(TextBlock.ForegroundProperty,u?"sfMuted":"sfAccentText");
   if(!u&&(c.Tag==1||c.Tag==2))h.Tag=Tuple.Create(c.Tag,i+1);
   int at=q.Length==0?-1:Chat.Find(l.Body,q);
   string text=l.Body;
   if(text.Length>5000){int off=at<0?0:Math.Max(0,at-400);text=(off==0?"":"…")+Chat.Short(text.Substring(off),5000)+"\n（长消息节选，导出可读全文）";}
   var t=new TextBox{Text=text,TextWrapping=TextWrapping.Wrap,IsReadOnly=true,BorderThickness=new Thickness(0),Background=Brushes.Transparent,Foreground=Color("#353448"),FontSize=14,Padding=new Thickness(0),IsUndoEnabled=false};
   TextBlock.SetLineHeight(t,24);t.SetResourceReference(Control.ForegroundProperty,"sfInk");
   var b=new Border{Child=t,Padding=new Thickness(13,10,13,11),Background=Color(at>=0?"#FFF0C9":u?"#F5F5FA":"#F0EEFD"),CornerRadius=new CornerRadius(9)};
   b.SetResourceReference(Border.BackgroundProperty,at>=0?"sfFind":u?"sfSubtle":"sfSoft");
   panel.Children.Add(b);if(i==match)target=b;
  }
  if(end<c.Lines.Count)More(panel,"↓  较新消息",()=>Fill(c,end,-1,q));
  C<ScrollViewer>("Scroll").ScrollToTop();
  if(target!=null)w.Dispatcher.BeginInvoke(new Action(()=>target.BringIntoView()),System.Windows.Threading.DispatcherPriority.Loaded);
 }
 void More(Panel panel,string title,Action go){
  var b=new Button{Content=title,Margin=new Thickness(0,8,0,8)};b.Click+=(s,e)=>go();panel.Children.Add(b);
 }
 async void Import(bool folder){
  string dir=null;string[] files=null;
  if(folder){
   using(var d=new Forms.FolderBrowserDialog{Description="选择 Codex 的 sessions、archived_sessions 或其中的年月目录。仅查找 JSONL。",ShowNewFolderButton=false}){
    string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex","sessions");
    if(Directory.Exists(root))d.SelectedPath=root;
    if(d.ShowDialog()!=Forms.DialogResult.OK)return;
    dir=d.SelectedPath;
    if(!dir.Split('\\').Any(s=>new[]{"sessions","archived_sessions"}.Contains(s,StringComparer.OrdinalIgnoreCase))){
     MessageBox.Show(w,"请选择 sessions 或 archived_sessions 及其子目录。其他位置请用“导入对话”选取单个或多个文件。");return;
    }
   }
  }else{
   var d=new OpenFileDialog{Title="选择 Codex JSONL 或 ChatGPT 导出的 conversations.json 文件",Multiselect=true,Filter="对话文件|*.jsonl;conversations*.json"};
   if(d.ShowDialog(w)!=true)return;files=d.FileNames;
  }
  await LoadFiles(dir,files,0);
 }
 async Task LoadFiles(string dir,string[] files,int owner,bool titles=false){
  Status("正在本机读取…");w.IsEnabled=false;
  try{
   var a=await Task.Run(()=>{var x=new Archive{UseTitles=titles};if(dir!=null)x.Scan(dir);else foreach(string p in files)x.Read(p);return x;});
   if(a.Chats.Count>0){
    var existing=all.ToDictionary(c=>c.Key,StringComparer.OrdinalIgnoreCase);
    foreach(var c in a.Chats){Chat old;c.Tag=owner;if(existing.TryGetValue(c.Key,out old)){c.Tag=old.Tag!=0?old.Tag:owner;c.Category=old.Category;}existing[c.Key]=c;}
    all=existing.Values.OrderByDescending(c=>c.Stamp).ToList();Rebuild(null);search.Clear();Filter(-1);
   }
   Status(String.Format("本次读取 {0} 条对话，跳过 {1} 个文件或目录、{2} 条异常记录、{3} 条超长记录。",a.Chats.Count,a.Skipped,a.Malformed,a.Limited));
   if(a.Chats.Count>0&&enabled){Persist();if(a.Skipped+a.Malformed+a.Limited>0)Status(C<TextBlock>("Status").Text+"  跳过项或异常记录 "+(a.Skipped+a.Malformed+a.Limited)+" 条。");}
   if(a.Errors.Any())MessageBox.Show(w,"以下项目未导入（最多列出 12 项）\n\n"+String.Join("\n",a.Errors),"导入提示");
  }catch(Exception ex){MessageBox.Show(w,"读取失败，请选择较小的目录或文件。\n"+ex.Message);Status("本次读取中断。");}
  finally{w.IsEnabled=true;}
 }
 void SaveAvatar(){
  var d=MessageBox.Show(w,"选择要另存为 PNG 的头像。\n\n是　"+look.Names[0]+"（Pro）\n否　"+look.Names[1]+"（Plus）","保存角色头像",MessageBoxButton.YesNoCancel);
  if(d==MessageBoxResult.Cancel)return;
  int n=d==MessageBoxResult.Yes?0:1;
  var pick=new SaveFileDialog{FileName=n==0?"Dragon-Pro.png":"Dragon-Plus.png",Filter="PNG|*.png"};
  if(pick.ShowDialog(w)!=true)return;
  try{
   WriteFace(n,pick.FileName);
   Status("头像已保存。");
  }catch(IOException){MessageBox.Show(w,"请选择一个新的、可写的文件名。");}catch(Exception ex){MessageBox.Show(w,ex.Message);}
 }
 void WriteFace(int n,string path){
  PngBitmapEncoder enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(faces[n]));
  using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write))enc.Save(f);
 }
 void SaveText(bool brief){
  var c=Selected;if(c==null)return;
  string data=c.Markdown(brief);
  if(brief){
   var edit=new Window{Title="交接单草稿   /   请核对摘录并删除敏感内容",Width=680,Height=570,WindowStartupLocation=WindowStartupLocation.CenterOwner,Owner=w,FontFamily=w.FontFamily};
   Palette.Apply(edit,look.Theme);DisplayType.Apply(edit,look.Lettering);edit.Background=Swatch("Canvas");edit.Foreground=Swatch("Ink");
   var p=new DockPanel{Margin=new Thickness(20)};
   var save=new Button{Content="保存为 Markdown",Style=(Style)w.FindResource(typeof(Button)),HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,0,0)};
   DockPanel.SetDock(save,Dock.Bottom);p.Children.Add(save);
   var t=new TextBox{Background=Surface,Foreground=Swatch("Ink"),Text=data,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,TextWrapping=TextWrapping.Wrap,FontSize=14,Padding=new Thickness(12)};
   p.Children.Add(t);edit.Content=p;save.Click+=(s,e)=>edit.DialogResult=true;
   if(edit.ShowDialog()!=true)return;data=t.Text;
  }
  var pick=new SaveFileDialog{FileName=(brief?"HANDOFF-":"Chat-")+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".md",Filter="Markdown|*.md",Title="保存为新的本地文件（明文）"};
  if(pick.ShowDialog(w)!=true)return;
  try{
   using(var fs=new FileStream(pick.FileName,FileMode.CreateNew,FileAccess.Write))
   using(var writer=new StreamWriter(fs,new UTF8Encoding(true)))writer.Write(data);
   Status("已保存到 "+pick.FileName);
  }catch(IOException){MessageBox.Show(w,"请选择一个新的文件名。已有文件不会被覆盖。");}catch(Exception ex){MessageBox.Show(w,ex.Message);}
 }
 [STAThread] public static void Main(string[] args){
  var app=new Application();
#if TEST
  Vault.Root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"qa-"+Guid.NewGuid().ToString("N"));
#endif
  string suffix="";
#if TEST
  suffix=Guid.NewGuid().ToString("N");
#endif
  bool first; var mutex=new System.Threading.Mutex(true,@"Local\Starfolio-Dragon-02"+System.Security.Principal.WindowsIdentity.GetCurrent().User.Value+suffix,out first);
  if(!first){
#if !V031
   if(WakeDesk())return;
#endif
   MessageBox.Show("星笺已打开。请回到现有窗口，避免覆盖索引。");return;}
  var ui=new Starfolio();
#if TEST
  if(args.Length==1&&args[0]=="--test"){try{ui.Test();}catch(Exception ex){Console.Error.WriteLine(ex);Environment.ExitCode=1;}return;}
#endif
#if !V031
  ui.RunDesk(app);
#else
  app.Run(ui.w);
#endif
  GC.KeepAlive(mutex);
 }
}
