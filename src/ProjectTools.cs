#if !V031
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms=System.Windows.Forms;

public partial class Starfolio {
 Action<Window> displayTool=window=>window.ShowDialog();
 StackPanel ToolPane(Window d,string label,string body){
  var panel=new StackPanel{Margin=new Thickness(22,17,22,16)};
  d.Content=panel;
  var title=Block(label,20,"#312947");title.FontWeight=FontWeights.Bold;title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;title.ToolTip=label;panel.Children.Add(title);
  panel.Children.Add(Caption(body));return panel;
 }
 TextBox ToolField(string text,int max){
  return new TextBox{Text=text,MaxLength=max,Background=Swatch("Subtle"),Foreground=Swatch("Ink"),CaretBrush=Swatch("Ink"),BorderBrush=Swatch("Rule"),
    Padding=new Thickness(9,7,9,7),Margin=new Thickness(0,3,0,10),TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
 }
 Button ToolAction(Panel panel,string label,Action act,bool main=false){
  var b=ActionButton(label,main);b.Click+=(s,e)=>act();panel.Children.Add(b);return b;
 }
 void ChooseProject(){
  using(var f=new Forms.FolderBrowserDialog{Description="选择项目的本机工程目录。不会改动目录内的文件。",ShowNewFolderButton=false}){
   if(f.ShowDialog()==Forms.DialogResult.OK)SwitchTo(f.SelectedPath);
  }
 }
 void SwitchTo(string path){
  try{
   string dir=Bridge.Resolve(path);
   if(prefError)throw new IOException("启动设置无法读取，已保留原文件。");
   if(!ChangeDesk(b=>b.Keep(dir))){Repaint();return;}
   project=dir;Remember();ProjectChanged();Tip("已切换到 "+dir+"，当前账号和已有对话不变。");
  }catch(Exception e){Repaint();MessageBox.Show(w,e.Message,"切换工程");}
 }
 void ManageProjects(){
  var d=Dialog("项目管理",700,472);
  var panel=ToolPane(d,"项目管理","同一目录及其目录联接只保留一项。切换项目会更新工作台、项目接力和启动台的共同目录。");
  var list=new ListBox{Height=230,Background=Surface,Foreground=Swatch("Ink"),BorderBrush=Swatch("Rule"),Padding=new Thickness(4),Margin=new Thickness(0,0,0,13)};
  ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
  panel.Children.Add(list);
  Action populate=()=>{
   list.Items.Clear();
   foreach(var p in desk.Projects){
    var item=new ListBoxItem{Content=p.Label+"   ·   "+p.Done+" / "+p.Tasks.Count+" 项完成\n"+p.Root,Tag=p.Root,ToolTip=p.Root,Padding=new Thickness(9),Background=Swatch("Soft"),Foreground=Swatch("Ink")};
    item.SetResourceReference(FrameworkElement.StyleProperty,typeof(ListBoxItem));list.Items.Add(item);
    if(p==current)list.SelectedItem=item;
   }
  };
  d.Resources[typeof(ListBoxItem)]=w.FindResource(typeof(ListBoxItem));populate();
  Func<string> path=()=>list.SelectedItem==null?"":(string)((ListBoxItem)list.SelectedItem).Tag;
  var row=new StackPanel{Orientation=Orientation.Horizontal};panel.Children.Add(row);
  Action choose=()=>{string root=path();if(root=="")return;d.Close();SwitchTo(root);};
  ToolAction(row,"切换项目",choose,true);
  list.MouseDoubleClick+=(s,e)=>choose();
  ToolAction(row,"添加项目",()=>{d.Close();ChooseProject();});
  ToolAction(row,"从工作台移除",()=>{
   var dir=path();if(dir=="")return;
   if(MessageBox.Show(d,"移除本机清单中的项目、任务和任务历史？工程目录、自动记忆、对话绑定与 Hooks 都将保留。\n\n"+dir,"移除前请确认",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   if(!ChangeDesk(book=>book.Projects.Remove(book.Find(dir))))return;
   if(project==dir){project="";Remember();ProjectChanged();}
   populate();
  });
  panel.Children.Add(Caption("双击切换。需要导出或补回任务时，打开工作台的「设置与备份」。"));
  displayTool(d);
 }
 void TaskDialog(DeskTask selected){
  var dir=project;var d=Dialog("任务",540,356);
  var p=ToolPane(d,selected==null?"新建任务":"编辑任务",current.Label+"   ·   任务保存在本机工作台，不会发往账号。");
  var edit=ToolField(selected==null?"":selected.Title,140);edit.Height=69;p.Children.Add(edit);
  var state=new ComboBox{ItemsSource=DeskTask.States,SelectedIndex=selected==null?0:selected.State,Height=32,Style=(Style)w.FindResource("sfChoice"),Margin=new Thickness(0,0,0,17)};
  p.Children.Add(state);
  var row=new StackPanel{Orientation=Orientation.Horizontal};p.Children.Add(row);
  var save=ToolAction(row,"保存任务",()=>{
   if(ChangeDesk(book=>book.Find(dir).Edit(selected==null?null:selected.Id,edit.Text,state.SelectedIndex)))d.Close();
  },true);save.IsDefault=true;save.IsEnabled=!String.IsNullOrWhiteSpace(edit.Text);
  edit.TextChanged+=(s,e)=>save.IsEnabled=!String.IsNullOrWhiteSpace(edit.Text);
  ToolAction(row,"取消",()=>d.Close()).IsCancel=true;
  if(selected!=null)ToolAction(row,"删除任务",()=>{
   if(MessageBox.Show(d,"删除这项任务？进度时间线将保留记录。","删除任务",MessageBoxButton.YesNo)==MessageBoxResult.Yes&&
    ChangeDesk(book=>book.Find(dir).Remove(selected.Id)))d.Close();
  });
  d.Loaded+=(s,e)=>edit.Focus();displayTool(d);
 }
 void MemoryShelf(){
  if(!OnBoard){ChooseProject();return;}
  try{
   var r=new Relay(project);var b=ProjectMemory.Load(r.Id);
   var d=Dialog("长期记忆",670,532);
   var p=ToolPane(d,"长期记忆  ·  "+current.Label,"添加的内容会进入本机共享记忆。已启用自动记忆的绑定对话在下次发消息时按进度补读。请勿保存密码等敏感内容。");
   var list=new StackPanel();var scroll=new ScrollViewer{Height=195,Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
   p.Children.Add(scroll);
   if(b!=null)foreach(var m in b.Entries.Where(x=>x.Kind==ProjectMemory.LongTerm).Reverse()){
    list.Children.Add(Tiny(m.Label+"  ·  "+ShortTime(m.Utc),12,"AccentText"));list.Children.Add(Block(m.Text,14,"#353448"));
   }
   if(list.Children.Count==0)EmptyDesk(list,"还没有长期记忆","可以写下长期偏好、项目约定或需要双方持续遵守的设计决定。");
   var edit=ToolField("",220);edit.Height=70;p.Children.Add(edit);
   var row=new StackPanel{Orientation=Orientation.Horizontal};p.Children.Add(row);
   var save=ToolAction(row,"加入共享记忆",()=>{
    try{AddSharedNote(r,edit.Text);d.Close();RefreshCompanions();Tip("已保存到本工程的共享记忆。");}
    catch(Exception ex){MessageBox.Show(d,ex.Message);}
   },true);
   save.IsEnabled=false;edit.TextChanged+=(s,e)=>save.IsEnabled=!String.IsNullOrWhiteSpace(edit.Text);
   ToolAction(row,"查看自动记忆",()=>{d.Close();MemoryWindow(r,w).ShowDialog();RefreshCompanions();});
   displayTool(d);
  }catch(Exception ex){MessageBox.Show(w,ex.Message);}
 }
 static void AddSharedNote(Relay state,string value){
  string body=value.Trim();if(body.Length==0||body.Length>220||!ProjectMemory.Excerpts(body).Any()||body.Contains("://")||body.Contains("\n")||body.Contains("\r"))
   throw new IOException("请使用一条不含敏感信息、链接或代码的简短描述。");
  ProjectMemory.Locked(state.Id,()=>{
   var book=ProjectMemory.Load(state.Id)??new ProjectMemory{Root=state.Root};
   book.Add(0,ProjectMemory.LongTerm,body);book.Save(state.Id);return 0;
  });
 }
 static bool OtherBusy(ProjectMemory book,int role,DateTime now){
  if(book==null)return false;
  for(int slot=0;slot<4;slot++){
   var r=book.Readers[slot];
   if(slot%2!=role&&r.Binding!=""&&r.Turn!=""&&Recent(r.LastStart,now))return true;
  }
  return false;
 }
 static void CheckHandoff(Relay r,int role){
  if(OtherBusy(ProjectMemory.Load(r.Id),role,DateTime.UtcNow))
   throw new IOException("检测到另一角色的回合仍在进行。请等它结束或在原窗口中断后再接力。");
 }
 void OpenThread(Relay r,int role,bool requireBound){
  CheckHandoff(r,role);
  int slot=Relay.Slot(role+1,nativeOwner);
  var fresh=new Relay(r.Root);
  if(fresh.Links[slot]!=r.Links[slot]||fresh.Root!=project)throw new IOException("项目或绑定已变化，请核对后重新打开。");
  if(requireBound&&String.IsNullOrEmpty(fresh.Links[slot]))throw new IOException("请先绑定本工程的专用对话。");
  string url=fresh.Link(slot,false);
  if(role+1==nativeOwner)Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
  else{
   var file=Launch.Desktop();if(file==null)throw new IOException("找不到桌面版，请从项目接力复制指令。");
   var opt=Launch.Plan(role+1,file,"desktop","");opt.Arguments+=" \""+url+"\"";
   clients[role+1]=Process.Start(opt);
  }
  if(OnBoard&&deskReady)ChangeDesk(b=>b.Find(project).LastRole=role+1);
  Tip("已请求打开 "+RoleName(role)+" 的项目对话。请在官方窗口核对账号，尚未发送任何消息。");
 }
 void ContinueWork(){
  if(!OnBoard){if(desk.Projects.Count>0)ManageProjects();else ChooseProject();return;}
  var now=DateTime.UtcNow;
  int role=Suggested(Here,current.LastRole,faceReports,now);
  if(!Here.Bound[role]||Here.Error){ClickDesk("Relay");return;}
  if((faceReports==null||!faceReports[role].Healthy(now))&&!Recent(Here.Started[role],now)){ShowAssistant();return;}
  try{OpenThread(new Relay(project),role,true);}catch(Exception e){MessageBox.Show(w,e.Message);RefreshCompanions();}
 }
 void ShowAssistant(){
  if(!OnBoard){if(desk.Projects.Count>0)ManageProjects();else ChooseProject();return;}
  try{
   var relay=new Relay(project);
   var p=ReadPresence(project,nativeOwner,new Presence());
   var memory=ProjectMemory.Load(relay.Id);var now=DateTime.UtcNow;
   int best=Suggested(p,current.LastRole,faceReports,now);
   var d=Dialog("接力助手",804,556);
   var pane=ToolPane(d,"接力助手  ·  "+current.Label,"打开绑定对话后，请在官方窗口核对账号再发消息。工作台只能检测已启用自动记忆的回合。");
   var cards=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=2,Height=305};pane.Children.Add(cards);
   for(int i=0;i<2;i++){
    int k=i;
    var column=new DockPanel();
    var card=new Border{Child=column,Padding=new Thickness(16),Margin=new Thickness(i*6,0,(1-i)*6,0),CornerRadius=new CornerRadius(13),Background=Surface};
    cards.Children.Add(card);
    bool occupied=OtherBusy(memory,i,now);
    var report=faceReports==null?null:faceReports[i];
    bool good=report!=null&&report.Healthy(now);
    bool busy=Recent(p.Started[i],now);
    var title=Tiny(RoleName(i)+(busy?"    ·   进行中":i==best&&good&&!occupied?"    ·   建议接手":""),16,i==0?"AccentText":"Rose");
    title.FontWeight=FontWeights.Bold;DockPanel.SetDock(title,Dock.Top);column.Children.Add(title);
    string quota=report==null?"额度查询中":report.Error!=""?report.Error:report.Blocked?"额度受限":String.Join("    ",report.Windows.Select(q=>q.Name+" "+(q.Expired(now)?"待更新":q.Remaining+"%")));
    var sub=Caption(quota+"\n"+MemoryStatus(relay,memory,Relay.Slot(i+1,nativeOwner)));
    DockPanel.SetDock(sub,Dock.Top);column.Children.Add(sub);
    var jump=ActionButton(occupied?"等待另一角色完成":p.Bound[i]?"回到绑定对话  ↗":"去绑定对话",i==best&&good);
    DockPanel.SetDock(jump,Dock.Bottom);jump.Margin=new Thickness(0,12,0,0);jump.IsEnabled=!occupied;column.Children.Add(jump);
    jump.Click+=(s,e)=>{
     if(!p.Bound[k]){d.Close();ClickDesk("Relay");return;}
     try{OpenThread(relay,k,true);d.Close();}
     catch(Exception ex){MessageBox.Show(d,ex.Message);}
    };
    var recent=new StackPanel();
    var entries=p.Events.Where(m=>m.Author==k+1).Reverse().Take(3);
    if(!entries.Any())recent.Children.Add(Block("尚无这个角色的进度摘录。",13,"#79778B"));
    foreach(var m in entries){
     recent.Children.Add(Tiny(ShortTime(m.Utc)+"  /  "+m.Kind,12,"AccentText"));
     var note=Block(m.Text,13,"#353448");note.Margin=new Thickness(0,3,6,9);recent.Children.Add(note);
    }
    column.Children.Add(new ScrollViewer{Content=recent,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
   }
   var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,13,0,0)};pane.Children.Add(row);
   ToolAction(row,"项目接力",()=>{d.Close();ClickDesk("Relay");});
   ToolAction(row,"自动记忆",()=>{d.Close();MemoryWindow(relay,w).ShowDialog();RefreshCompanions();});
   ToolAction(row,"打开启动台",()=>{d.Close();ClickDesk("Profiles");});
   pane.Children.Add(Caption("提醒只覆盖星笺内的接手操作。请避免在外部同时编辑同一个工程。"));
   displayTool(d);
  }catch(Exception ex){MessageBox.Show(w,ex.Message,"接力检查");}
 }
}
#endif
