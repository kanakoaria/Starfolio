
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
public partial class Starfolio {
 bool enabled,blocked,changing;
 ComboBox cats;
 string CurrentProject{get{return cats==null||cats.SelectedIndex<=0?null:cats.SelectedItem as string;}}
 BitmapSource ImageAsset(string name){
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)){
   var b=BitmapFrame.Create(s,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);b.Freeze();return b;
  }
 }
 Window Dialog(string title,int width,int height){
  var d=new Window{Title="星笺   /   "+title,Owner=w,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=width,Height=height,MinWidth=width-50,MinHeight=height-35,Background=Color("#F6F6FC"),FontFamily=w.FontFamily,FontSize=14,Foreground=w.Foreground,Icon=w.Icon};
  Palette.Apply(d,look.Theme);DisplayType.Apply(d,look.Lettering);d.Resources[typeof(Button)]=w.FindResource(typeof(Button));return d;
 }
 Button ActionButton(string label,bool dark=false){
  var b=new Button{Content=label,Margin=new Thickness(0,0,8,0),Padding=new Thickness(14,9,14,9)};
  if(dark){b.Foreground=Brushes.White;b.Background=Color("#6651BE");}
  return b;
 }
 TextBlock Caption(string t){var b=Block(t,13,"#66657F");b.Margin=new Thickness(0,4,0,12);return b;}
 void Configure(){
  cats=C<ComboBox>("Categories");cats.SelectionChanged+=(s,e)=>{if(!changing)Refresh(null);};
  Btn("Diagnose").Click+=(s,e)=>Diagnose();
  Btn("Classify").Click+=(s,e)=>Classify();
  Btn("Backups").Click+=(s,e)=>BackupDialog();
  ReadPreferences();
#if V031
  Btn("Relay").Visibility=Visibility.Collapsed;Say("Version","●   本地档案   /   v0.3.1");
#else
  Btn("Relay").Click+=(s,e)=>{RelayWindow().ShowDialog();ProjectChanged();};
#endif
  Btn("Vault").Click+=(s,e)=>ManageVault();
#if V02
  Btn("Profiles").Visibility=Visibility.Collapsed;Say("Version","●   本地档案   /   v0.2");
#else
  Btn("Profiles").Click+=(s,e)=>{
   AccountWindow().ShowDialog();
#if !V031
   ProjectChanged();
#endif
  };
#endif
  Status("默认仅在内存中查看。开启「加密保存」后，下次启动会恢复已导入的对话。");
  if(File.Exists(Vault.Index)){
   try{
    all=Vault.Load();enabled=true;Status("已从 Windows 当前用户的加密索引恢复，原始日志不受影响。");
   }catch{
    blocked=true;all.Clear();Status("索引无法解密，已禁止覆盖。请核对 Windows 用户，或从备份恢复。");
   }
  }
  VaultState();Rebuild(null);Filter(-1);
 }
 void Rebuild(string choice){
  changing=true;var options=all.Select(t=>t.Project).Distinct().OrderBy(v=>v).ToList();options.Insert(0,"全部项目");
  cats.ItemsSource=options;cats.SelectedIndex=choice==null?0:Math.Max(0,options.IndexOf(choice));changing=false;
 }
 void Classify(){
  Chat c=Selected;if(c==null)return;
  var d=Dialog("调整项目分类",470,246);
  var panel=new StackPanel{Margin=new Thickness(24)};d.Content=panel;
  panel.Children.Add(Block("将这条对话归入哪个项目？",17,"#322F4C"));
  panel.Children.Add(Caption("可输入新名称或选择已有项目。留空则恢复为原目录分类。"));
  var box=new ComboBox{Foreground=Palette.Raw("#292637"),IsEditable=true,Height=32,ItemsSource=all.Select(z=>z.Project).Distinct().ToArray(),Text=c.Category,VerticalContentAlignment=VerticalAlignment.Center};
  panel.Children.Add(box);var apply=ActionButton("确认分类",true);apply.Margin=new Thickness(0,17,0,0);panel.Children.Add(apply);
  apply.Click+=(s,e)=>{c.Category=Chat.Short(box.Text.Trim(),160);d.Close();Rebuild(null);Refresh(c);Changed();};d.ShowDialog();
 }
 void VaultState(){
  Btn("Vault").Content=blocked?"索引异常":enabled?"已加密 ✓":"加密保存";
  Btn("Vault").ToolTip="包含文本、来源标记与项目分类。"+Vault.Index;
 }
 void Changed(){
  if(enabled)Persist();else Status("已更新本次列表。若需下次保留，请点击“加密保存”。");
 }
 void Persist(){
  if(blocked||!enabled)return;
  try{Vault.Save(all);Status("已加密保存 "+all.Count+" 条对话、来源标签和项目分类。使用当前 Windows 用户的 DPAPI。");}
  catch(Exception ex){Status("保存失败，当前更改仅在内存中。");MessageBox.Show(w,"索引保存失败，原文件未改变。\n"+ex.Message);}
 }
 void ManageVault(){
  if(blocked){MessageBox.Show(w,"无法解密旧索引，请保留该文件并检查 Windows 用户。\n"+Vault.Index);return;}
  if(!enabled){
   if(all.Count==0){MessageBox.Show(w,"请先导入对话。");return;}
   if(MessageBox.Show(w,"启用后，将在此电脑加密保存已导入的对话正文、路径和标签，并自动更新。\n\n"+Vault.Index+"\n\n同一 Windows 用户的程序仍可能解密。确认开启？","加密索引",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   enabled=true;Persist();if(!File.Exists(Vault.Index))enabled=false;
  }else{
   if(MessageBox.Show(w,"关闭加密保存并删除星笺的本地索引？当前列表留在内存中，原始日志和账号目录不受影响。","管理索引",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   try{File.Delete(Vault.Index);enabled=false;Status("已移除本地索引，当前列表仅在内存中。");}catch(Exception e){MessageBox.Show(w,e.Message);}
  }
  VaultState();
 }
 void ClearList(){
  if(all.Count==0)return;
  if(MessageBox.Show(w,enabled?"清空列表和已加密保存的对话副本？原始日志不受影响。":"清空当前列表及标签？原始日志不受影响。","清空列表",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
  if(enabled){try{File.Delete(Vault.Index);enabled=false;}catch(Exception ex){MessageBox.Show(w,ex.Message);return;}}
  all.Clear();Rebuild(null);search.Clear();Filter(-1);VaultState();Status("已清空列表，原始文件未改变。");
 }
 async void Diagnose(){
  var d=Dialog("历史记录诊断",810,639);
  var outer=new DockPanel{Margin=new Thickness(23)};
  var head=new StackPanel();DockPanel.SetDock(head,Dock.Top);outer.Children.Add(head);
  head.Children.Add(DisplayType.Label("本地会话位置",LabelBrush("#302C4B")));
  head.Children.Add(Caption("按路径比较原生与独立目录。点“收录”才读取正文和标题，原生目录不推断套餐。"));
  var foot=Caption("侧栏缺少项目时，请检查官方客户端的账号、工作区以及 ChatGPT / Codex 视图和归档。这里无法检测云端、已删除或仅保存在其他数据库中的记录。");
  DockPanel.SetDock(foot,Dock.Bottom);outer.Children.Add(foot);
  var list=new StackPanel();outer.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  d.Content=outer;var known=new HashSet<string>(all.Select(c=>c.Source),StringComparer.OrdinalIgnoreCase);
  var scan=Caption("正在统计文件…");list.Children.Add(scan);
  d.Loaded+=async(s,e)=>{
   try{
    var roots=await Task.Run(()=>LogRoot.Locations().Select(r=>new{Root=r,Text=r.Diagnose(known)}).ToList());
    list.Children.Clear();
    foreach(var row in roots){
     var root=row.Root;
     var card=new DockPanel();
     var button=ActionButton("收录",true);button.IsEnabled=root.Files.Count>0;button.VerticalAlignment=VerticalAlignment.Center;
     DockPanel.SetDock(button,Dock.Right);card.Children.Add(button);
     var lines=new StackPanel();card.Children.Add(lines);
     lines.Children.Add(Block(root.Label,15,"#4E388B"));lines.Children.Add(Block(row.Text,13,"#312F47"));
     var ix=Path.Combine(Path.GetDirectoryName(root.PathName),"session_index.jsonl");
     if(LogRoot.Local(root.PathName)&&File.Exists(ix))lines.Children.Add(Block("本地标题索引可见",11,"#397468"));
     var path=Block(root.PathName,11,"#76728D");path.ToolTip=root.PathName;lines.Children.Add(path);
     list.Children.Add(new Border{Background=Surface,CornerRadius=new CornerRadius(10),Padding=new Thickness(14,9,9,9),Margin=new Thickness(0,0,4,6),Child=card});
     button.Click+=(o,ev)=>{
      d.Tag=root;d.DialogResult=true;
     };
    }
   }catch(Exception ex){scan.Text="无法完成统计。"+ex.Message;}
  };
  if(d.ShowDialog()==true){
   var chosen=(LogRoot)d.Tag;
   var ordered=chosen.Files.OrderBy(f=>known.Contains(f.FullName)).ThenByDescending(f=>f.LastWriteTime).ToList();
   await LoadFiles(null,ordered.Select(f=>f.FullName).ToArray(),chosen.Owner,true);
  }
 }
}
