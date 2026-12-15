#if !V031
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

public class Relay {
 public string Root,Note,Revision;
 public readonly string[] Links=new string[4];
 public string Target{get{return Path.Combine(Root,"CODEX_HANDOFF.md");}}
 public const string Template="# 当前任务\r\n\r\n## 已完成与验证\r\n\r\n## 下一步\r\n\r\n## 未解决问题\r\n";
 static string Hash(byte[] b){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(b)).Replace("-","");}
 public string Id{get{return Hash(Encoding.UTF8.GetBytes(Root.ToUpperInvariant())).Substring(0,24);}}
 string DirectoryName{get{return Path.Combine(Vault.Root,"relay",Id);}}
 string Settings{get{return Path.Combine(DirectoryName,"links.sf2");}}
 public static string Thread(string value){
  var s=(value??"").Trim();
  if(s!=""&&!Regex.IsMatch(s,@"\Acodex://threads/[A-Za-z0-9_-]{12,100}\z"))throw new InvalidDataException("请粘贴本账号的本地对话深链接（codex://threads/…），或留空。");
  return s;
 }
 public static int Slot(int owner,int native){return owner-1+(owner==native?2:0);}
 public Relay(string root){
  Root=Bridge.Resolve(root);Reload();
  if(File.Exists(Settings))Vault.Read(Settings,r=>{if(r.ReadString()!="SFL1")throw new InvalidDataException();for(int i=0;i<4;i++)Links[i]=Thread(r.ReadString());return 1;});
 }
 public void Bind(int slot,string url){
  string value=Thread(url);
  Vault.Write(Settings,b=>{b.Write("SFL1");for(int i=0;i<4;i++)b.Write(i==slot?value:Links[i]??"");});
  Links[slot]=value;
 }
 public string Link(int slot,bool fresh){
  if(!fresh&&!string.IsNullOrEmpty(Links[slot]))return Thread(Links[slot]);
  return "codex://new?path="+Uri.EscapeDataString(Root)+"&prompt="+Uri.EscapeDataString(Instruction);
 }
 public string Instruction{get{return "接手本机工程「"+Root+"」。备注版本 "+Version+"。核对工程路径和文件状态，上一位仍在写入时先只读。已收到星笺增量记忆时沿用新进度，否则按需补读 CODEX_HANDOFF.md 的变化。";}}
 public string Version{get{return Revision==""?"未创建":Revision.Substring(0,8);}}
 public string Current(){
  if(Bridge.Resolve(Root)!=Root)throw new IOException("工程位置已变更。");
  if(!File.Exists(Target))return "";
  var f=new FileInfo(Target);
  if((f.Attributes&FileAttributes.ReparsePoint)!=0||f.Length>256*1024)throw new IOException("交接文件是链接或大于 256 KB，请手动检查。");
  return Hash(File.ReadAllBytes(Target));
 }
 public void Reload(){
  string v=Current();string body=v==""?Template:File.ReadAllText(Target,new UTF8Encoding(false,true));
  if(Current()!=v)throw new IOException("读取期间文件发生变化，请重新载入。");
  Revision=v;Note=body;
 }
 public void Commit(string text){
  if(String.IsNullOrWhiteSpace(text)||text.Trim()==Template.Trim())throw new IOException("请填写任务和下一步。");
  if(Encoding.UTF8.GetByteCount(text)>240000)throw new IOException("请精简交接内容。");
  using(var mutex=new System.Threading.Mutex(false,@"Local\Starfolio-Relay-"+Id)){
   bool acquired=false;
   try{
    try{acquired=mutex.WaitOne(1500);}catch(System.Threading.AbandonedMutexException){acquired=true;}
    if(!acquired||Current()!=Revision)throw new IOException("检测到另一处更新。已停止写入，请保留草稿并重新载入。");
    if(text==Note&&Revision!="")return;
    if(Revision!=""){
     string backup=Path.Combine(DirectoryName,"previous.sf2");
     Vault.Write(backup,b=>{b.Write("SFH1");b.Write(Note);});
    }
    string tmp=Path.Combine(Root,".starfolio-"+Guid.NewGuid().ToString("N")+".tmp");
    try{
     using(var fs=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
     using(var writer=new StreamWriter(fs,new UTF8Encoding(false))){writer.Write(text);writer.Flush();fs.Flush(true);}
     if(Current()!=Revision)throw new IOException("进度已变化，请重新载入。");
     if(Revision=="")File.Move(tmp,Target);else File.Replace(tmp,Target,null);
    }finally{if(File.Exists(tmp))File.Delete(tmp);}
    Reload();
   }finally{if(acquired)mutex.ReleaseMutex();}
  }
 }
 public string Previous(){
  var p=Path.Combine(DirectoryName,"previous.sf2");
  if(!File.Exists(p))throw new IOException("还没有由星笺保存的上一版。");
  return Vault.Read(p,r=>{if(r.ReadString()!="SFH1")throw new InvalidDataException();return r.ReadString();});
 }
}
public partial class Starfolio {
 Window RelayWindow(){
  var d=Dialog("项目接力",930,693);
  var container=new DockPanel{Margin=new Thickness(23,17,23,20)};d.Content=container;
  var heading=new DockPanel();DockPanel.SetDock(heading,Dock.Top);container.Children.Add(heading);
  var memory=ActionButton("自动记忆",true);memory.Margin=new Thickness(0);DockPanel.SetDock(memory,Dock.Right);heading.Children.Add(memory);
  var choose=ActionButton("选择项目");DockPanel.SetDock(choose,Dock.Right);heading.Children.Add(choose);
  var copy=ActionButton("复制路径");DockPanel.SetDock(copy,Dock.Right);heading.Children.Add(copy);
  heading.Children.Add(Block("项目接力",23,"#302B45"));
  var dir=Caption("");dir.TextTrimming=TextTrimming.CharacterEllipsis;dir.TextWrapping=TextWrapping.NoWrap;DockPanel.SetDock(dir,Dock.Top);container.Children.Add(dir);
  var status=Caption("");status.Margin=new Thickness(0,10,0,0);DockPanel.SetDock(status,Dock.Bottom);container.Children.Add(status);
  var columns=new Grid();container.Children.Add(columns);
  columns.ColumnDefinitions.Add(new ColumnDefinition());columns.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(316)});
  var body=new DockPanel{Margin=new Thickness(18)};
  columns.Children.Add(new Border{Child=body,Background=Surface,CornerRadius=new CornerRadius(14),Margin=new Thickness(0,0,14,0)});
  var title=Block("工程备注",17,"#302B45");DockPanel.SetDock(title,Dock.Top);body.Children.Add(title);
  var help=Caption("可选的共用备注，明文保存在 CODEX_HANDOFF.md。自动摘录在右上角「自动记忆」中查看。");DockPanel.SetDock(help,Dock.Top);body.Children.Add(help);
  var actions=new WrapPanel{Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(actions,Dock.Bottom);body.Children.Add(actions);
  var save=ActionButton("更新进度",true);var reload=ActionButton("重新载入");var previous=ActionButton("取回上一版");var append=ActionButton("加对话摘录");
  foreach(var b in new[]{save,reload,previous,append}){b.Padding=new Thickness(10,8,10,8);actions.Children.Add(b);}
  var editor=new TextBox{AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,BorderThickness=new Thickness(0),Background=Color("#F8F8FD"),Foreground=Color("#37344A"),Padding=new Thickness(13),FontSize=14,MaxLength=90000};
  TextBlock.SetLineHeight(editor,24);body.Children.Add(editor);
  var side=new Grid();Grid.SetColumn(side,1);columns.Children.Add(side);
  side.RowDefinitions.Add(new RowDefinition());side.RowDefinitions.Add(new RowDefinition());
  Relay state=null;string baseline="";var labels=new TextBlock[2];var jumps=new Button[2];
  Func<bool> changed=()=>editor.Text!=baseline;
  Action<Exception> issue=ex=>{status.Text=ex.Message;status.Foreground=LabelBrush("#AE354E");};
  Action<string> say=message=>{status.Text=message;status.Foreground=LabelBrush("#5F537E");};
  Func<bool> discard=()=>!changed()||MessageBox.Show(d,"放弃当前未保存的草稿？","项目接力",MessageBoxButton.YesNo)==MessageBoxResult.Yes;
  ProjectMemory book=null;DateTime memoryDate=DateTime.MinValue;
  Action update=()=>{
   memory.IsEnabled=state!=null;
   book=null;
   if(state!=null)try{
    ProjectMemory.Sync(state);
    memoryDate=File.GetLastWriteTimeUtc(ProjectMemory.FileName(state.Id));
    book=ProjectMemory.Load(state.Id);
   }catch(Exception e){issue(e);}
   dir.Text=state==null?"先选一个共同工程，两个账号均可从此目录接手。":state.Root;dir.ToolTip=dir.Text;
   title.Text="工程备注"+(state==null?"":"    /    "+state.Version);
   editor.IsEnabled=save.IsEnabled=reload.IsEnabled=previous.IsEnabled=copy.IsEnabled=state!=null;
   append.IsEnabled=state!=null&&Selected!=null;
   for(int i=0;i<2;i++){
    var link=state==null?"":state.Links[Relay.Slot(i+1,nativeOwner)];
    labels[i].Text=state==null?"尚未选择项目":MemoryStatus(state,book,Relay.Slot(i+1,nativeOwner));
    jumps[i].Content=string.IsNullOrEmpty(link)?"打开接手草稿":"回到本账号原对话";
   }
  };
  Action fill=()=>{editor.Text=state==null?"":state.Note;baseline=editor.Text;editor.ScrollToHome();update();};
  Func<bool> ready=()=>{
   if(state==null){say("请先选择项目。");return false;}
   if(changed()){say("有未保存的草稿。请先更新进度。");return false;}
   if(state.Current()!=state.Revision){state.Reload();fill();say("检测到新进度，已载入。请确认后再接手。");return false;}
   return true;
  };
  for(int k=0;k<2;k++){
   int i=k,n=k+1;string accent=i==0?"#6445AE":"#AC4467";
   var p=new StackPanel{VerticalAlignment=VerticalAlignment.Center};var box=new Border{Background=Surface,Child=p,CornerRadius=new CornerRadius(14),Padding=new Thickness(16,8,16,8),Margin=new Thickness(0,i==0?0:6,0,i==0?6:0)};
   Grid.SetRow(box,i);side.Children.Add(box);
   var top=new StackPanel{Orientation=Orientation.Horizontal};p.Children.Add(top);
   var avatar=new Image{Source=faces[i],Width=61,Height=61};RenderOptions.SetBitmapScalingMode(avatar,BitmapScalingMode.HighQuality);
   top.Children.Add(avatar);
   var name=new StackPanel{Margin=new Thickness(12,4,0,0)};
   top.Children.Add(name);var roleTitle=Block(RoleName(i),16,accent);roleTitle.MaxWidth=196;roleTitle.TextWrapping=TextWrapping.NoWrap;roleTitle.TextTrimming=TextTrimming.CharacterEllipsis;roleTitle.ToolTip=RoleName(i);name.Children.Add(roleTitle);
   labels[i]=Block("",12,"#706F80");name.Children.Add(labels[i]);
   var jump=ActionButton("打开接手草稿",true);jump.Background=Color(accent);jump.Margin=new Thickness(0,12,0,7);p.Children.Add(jump);jumps[i]=jump;
   var row=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};p.Children.Add(row);
   var bind=ActionButton("绑定对话");var prompt=ActionButton("复制接手指令");
   bind.Margin=new Thickness(0,0,4,0);prompt.Margin=new Thickness(4,0,0,0);row.Children.Add(bind);row.Children.Add(prompt);
   var hint=Block("请在官方窗口核对账号后再发消息。",12,"#78738A");hint.Margin=new Thickness(0,8,0,0);p.Children.Add(hint);
   bind.Click+=(s,e)=>{
    if(state==null){say("请先选择项目。");return;}
    int slot=Relay.Slot(n,nativeOwner);
    var sub=Dialog("绑定"+(n==1?" Pro ":" Plus ")+"的本地对话",570,275);sub.Owner=d;
    var panel=new StackPanel{Margin=new Thickness(20)};sub.Content=panel;
    panel.Children.Add(Block("绑定当前角色自己的对话",17,accent));
    panel.Children.Add(Caption("在该账号的 Codex 项目对话中选择「复制对话深链接」，粘贴到下方。留空保存即可取消绑定。链接只在本机加密保存。"));
    var t=new TextBox{Background=Surface,Foreground=Swatch("Ink"),Text=state.Links[slot]??"",Padding=new Thickness(8),MaxLength=150};panel.Children.Add(t);
    var ok=ActionButton("保存绑定",true);ok.Margin=new Thickness(0,12,0,0);panel.Children.Add(ok);
    ok.Click+=(a,b)=>{try{
     string target=Relay.Thread(t.Text);
     if((state.Links[slot]??"")!=target){
      var existing=ProjectMemory.Load(state.Id);
      if(existing!=null&&existing.Readers[slot].Binding!=""){
       if(MessageBox.Show(sub,"更换或清除绑定会停用该角色的自动记忆。新绑定需要重新启用，是否继续？","变更绑定",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
       MemorySetup.Set(state,slot,false);
      }
      state.Bind(slot,target);
     }
     update();sub.Close();
    }catch(Exception ex){MessageBox.Show(sub,ex.Message);}};
    sub.ShowDialog();
   };
   prompt.Click+=(s,e)=>{try{if(!ready())return;Clipboard.SetText(state.Instruction);say("已复制工程路径、进度版本和接手指令，不含对话正文。请粘贴到对应账号。");}catch(Exception ex){issue(ex);}};
   jump.Click+=(s,e)=>{
    try{
     if(!ready())return;
     int slot=Relay.Slot(n,nativeOwner);OpenThread(state,n-1,false);
     bool automatic=book!=null&&book.Readers[slot].Matches(state.Links[slot]);
     say(automatic?"已请求回到绑定对话。审核 Hooks 后正常发消息即可，未发送的草稿不会推进补读进度。":String.IsNullOrEmpty(state.Links[slot])?"已请求打开新对话并预填指令。若未预填，请点「复制接手指令」。":"已请求回到原对话。可在「自动记忆」中为本账号启用增量补读。");
    }catch(Exception ex){issue(ex);}
   };
  }
  memory.Click+=(s,e)=>{if(state!=null)try{MemoryWindow(state,d).ShowDialog();update();}catch(Exception ex){issue(ex);}};
  choose.Click+=(s,e)=>{
   if(!discard())return;
   using(var f=new Forms.FolderBrowserDialog{Description="选择两个账号共同使用的工程目录",ShowNewFolderButton=false}){
    if(f.ShowDialog()!=Forms.DialogResult.OK)return;
    try{state=new Relay(f.SelectedPath);project=state.Root;Remember();fill();say("已记住工程目录。尚未写入项目文件。");}catch(Exception ex){issue(ex);}
   }
  };
  copy.Click+=(s,e)=>{try{Clipboard.SetText(state.Root);say("已复制项目路径。");}catch(Exception ex){issue(ex);}};
  append.Click+=(s,e)=>{if(Selected!=null){editor.AppendText("\r\n\r\n"+Selected.Markdown(true));editor.ScrollToEnd();say("已加入摘录草稿，请删去敏感内容并核对后再保存。");}};
  reload.Click+=(s,e)=>{if(discard())try{state.Reload();fill();say("已载入磁盘上的进度。");}catch(Exception ex){issue(ex);}};
  previous.Click+=(s,e)=>{if(discard())try{editor.Text=state.Previous();say("已取回上一次星笺保存前的草稿，尚未写入。");}catch(Exception ex){issue(ex);}};
  save.Click+=(s,e)=>{try{if(changed()||state.Revision=="")state.Commit(editor.Text);else state.Reload();fill();say("进度已保存。两边打开同一个项目即可读取。");}catch(Exception ex){issue(ex);}};
  if(project!="")try{state=new Relay(project);}catch(Exception ex){issue(ex);}
  fill();if(status.Text=="")say("绑定双方的项目对话，再点「自动记忆」。启用后无需手写交接单。");
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
  DateTime last=DateTime.MinValue;
  timer.Tick+=(s,e)=>{
   try{
    if(state==null||!d.IsActive)return;
    if(memoryDate!=File.GetLastWriteTimeUtc(ProjectMemory.FileName(state.Id)))update();
    DateTime tick=File.GetLastWriteTimeUtc(state.Target);
    if(tick==last)return;last=tick;
    if(state.Current()==state.Revision)return;
    if(changed()){say("磁盘已有新进度。请先复制未保存的草稿，再重新载入。");return;}
    state.Reload();fill();say("已自动载入外部更新，版本 "+state.Version);
   }catch(Exception ex){issue(ex);}
  };
  d.Loaded+=(s,e)=>timer.Start();d.Closing+=(s,e)=>{if(!discard())e.Cancel=true;};d.Closed+=(s,e)=>timer.Stop();return d;
 }
}
#endif
