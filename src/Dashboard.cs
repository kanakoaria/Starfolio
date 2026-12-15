#if !V031
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

public partial class Starfolio {
 DeskBook desk=new DeskBook();
 DeskProject current{get{return desk.Find(project);}}
 DragonScene homeStage;
 bool deskReady,onHome,deskError,picking;
 Presence rendered;
 bool OnBoard{get{return !String.IsNullOrEmpty(project)&&current!=null;}}
 void Tip(string message){Say("DeskStatus",message);C<TextBlock>("DeskStatus").ToolTip=message;}
 void SetupDesk(){
  if(File.Exists(DeskBook.FileName))try{desk=DeskBook.Read(DeskBook.FileName);}catch{deskError=true;}
  Btn("Home").Click+=(s,e)=>Page(true);
  Btn("VisitGarden").Click+=(s,e)=>ClickDesk("Garden");
  Btn("DeskQuotaAction").Click+=(s,e)=>ShowAssistant();
  Btn("Assist").Click+=(s,e)=>ShowAssistant();
  Btn("Projects").Click+=(s,e)=>ManageProjects();
  Btn("AddProject").Click+=(s,e)=>ChooseProject();
  Btn("Resume").Click+=(s,e)=>ContinueWork();
  Btn("PickRole").Click+=(s,e)=>ShowAssistant();
  Btn("NewTask").Click+=(s,e)=>{if(OnBoard)TaskDialog(null);else ChooseProject();};
  Btn("LongTerm").Click+=(s,e)=>MemoryShelf();
  Btn("DeskSettings").Click+=(s,e)=>DesktopPreferences();
  var selector=C<ComboBox>("ProjectPick");
  selector.SelectionChanged+=(s,e)=>{
   if(picking||selector.SelectedIndex<0||selector.SelectedIndex>=desk.Projects.Count)return;
   var selected=desk.Projects[selector.SelectedIndex];
   if(selected!=current)SwitchTo(selected.Root);
  };
  var filterBox=C<ComboBox>("TaskFilter");
  filterBox.ItemsSource=new[]{"全部","待办","进行中","已完成"};filterBox.SelectedIndex=0;
  filterBox.SelectionChanged+=(s,e)=>DrawTasks();
  var stage=C<Grid>("Stage");
  stage.PreviewMouseMove+=(s,e)=>homeStage.Track(e.GetPosition(homeStage));
  stage.MouseLeave+=(s,e)=>homeStage.Track(new Point(-1,-1));
  deskReady=true;
  ProjectChanged();StyleDesk();Page(true);
  SetupDesktop();
 }
 void ClickDesk(string id){Btn(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
 void Page(bool home){
  onHome=home;
  C<Grid>("Desk").Visibility=home?Visibility.Visible:Visibility.Collapsed;
  C<Grid>("ArchiveView").Visibility=home?Visibility.Collapsed:Visibility.Visible;
  PaintFilters();
  Btn("Home").Background=Swatch(home?"Nav":"Tile");
  if(home){
   Btn("Pro").Background=Btn("Plus").Background=Btn("All").Background=Swatch("Tile");
   PaintDesk(DateTime.UtcNow);RefreshCompanions();
  }
 }
 void StyleDesk(){
  homeStage=new DragonScene(look.Theme){Motion=look.Motion};
  homeStage.Notice+=Tip;C<Border>("HomeArt").Child=homeStage;
  DrawTasks();DrawHistory();Page(onHome);
 }
 bool ChangeDesk(Action<DeskBook> change){
  try{
   if(deskError)throw new IOException("旧工作台数据无法读取，已保护原文件。");
   var draft=desk.Copy();change(draft);draft.Save(DeskBook.FileName);
   desk=draft;Repaint();return true;
  }catch(Exception ex){MessageBox.Show(w,ex.Message,"工作台未保存");return false;}
 }
 void Repaint(){
  var selector=C<ComboBox>("ProjectPick");
  picking=true;
  try{
   selector.ItemsSource=desk.Projects.Select(p=>desk.Projects.Count(x=>x.Label==p.Label)>1?p.Label+"  ·  "+Path.GetDirectoryName(p.Root):p.Label).ToList();
   selector.SelectedIndex=desk.Projects.IndexOf(current);selector.Visibility=desk.Projects.Count>0?Visibility.Visible:Visibility.Hidden;
   selector.ToolTip=String.IsNullOrEmpty(project)?"切换工程":project;
  }
  finally{picking=false;}
  DrawTasks();DrawHistory();PaintDesk(DateTime.UtcNow);
 }
 void ProjectChanged(){
  if(!deskReady)return;
  if(!deskError&&project!=""&&current==null&&Directory.Exists(project)){
   try{var copy=desk.Copy();copy.Keep(Bridge.Resolve(project));copy.Save(DeskBook.FileName);desk=copy;}
   catch{Tip("无法加入当前工程，请在项目管理中核对路径。");}
  }
  if(presence.Root!=project||presence.Mode!=nativeOwner)presence=new Presence();
  if(deskError)Tip("工作台数据无法读取，已保护原文件。仍可查看对话档案。");
  else if(styleReadError)Tip("外观设置无法读取，已保留原文件。");
  else Tip("本机加密保存   ·   点击头像查看该角色的对话，点庭院可与姐妹互动。");
  Repaint();RefreshCompanions();
 }
 static bool Recent(long ticks,DateTime now){return ticks>now.AddHours(-2).Ticks&&ticks<=now.Ticks;}
 Presence Here{get{return presence.Root==project&&presence.Mode==nativeOwner?presence:new Presence();}}
 static int Suggested(Presence p,int last,QuotaReport[] q,DateTime now){
  for(int i=0;i<2;i++)if(Recent(p.Started[i],now))return i;
  int n=last!=0?last-1:p.Finish[1]>p.Finish[0]?1:0;
  if(!p.Bound[n]&&p.Bound[1-n])n=1-n;
  if(q!=null&&q[n].Low(now)&&q[1-n].Healthy(now))n=1-n;
  return n;
 }
 void PaintDesk(DateTime now){
  if(!deskReady||!onHome||homeStage==null)return;
  var p=Here;var proj=current;
  if(rendered!=presence)DrawHistory();
  Say("Today",now.ToLocalTime().ToString("yyyy 年 M 月 d 日  dddd",new System.Globalization.CultureInfo("zh-CN"))+"    /    "+desk.Projects.Count+" 个项目");
  string advice=faceReports==null?"":QuotaReport.Advice(faceReports[0],faceReports[1],now);
  C<Border>("DeskAlert").Visibility=advice==""?Visibility.Collapsed:Visibility.Visible;
  Say("DeskAdvice",advice);
  string root=proj==null?"选择本机目录，沿用已有的接力记录。":project;
  Say("ProjectTitle",proj==null?(desk.Projects.Count==0?"添加你的第一个项目":"选择要继续的项目"):proj.Label);
  Say("ProjectRoot",root);C<TextBlock>("ProjectRoot").ToolTip=root;
  int total=proj==null?0:proj.Tasks.Count,done=proj==null?0:proj.Done;
  int active=proj==null?0:proj.Tasks.Count(x=>x.State==1);
  Say("TaskPercent",total==0?"—":Math.Round(100.0*done/total)+"%");
  Say("TaskProgress",total==0?"还没有任务":done+" / "+total+" 已完成     ·     "+active+" 进行中");
  var meter=C<Grid>("Meter");meter.ColumnDefinitions[0].Width=new GridLength(done,GridUnitType.Star);
  meter.ColumnDefinitions[1].Width=new GridLength(Math.Max(total,1)-done,GridUnitType.Star);
  int lead=Suggested(p,proj==null?0:proj.LastRole,faceReports,now);
  bool busy=p.Started.Any(x=>Recent(x,now));
  bool health=faceReports!=null&&faceReports[lead].Healthy(now);
  bool resume=proj!=null&&p.Bound[lead]&&!p.Error;
  var button=Btn("Resume");Btn("PickRole").IsEnabled=proj!=null;
  string badge=lead==0?"Pro":"Plus";
  button.Content=proj==null?(desk.Projects.Count==0?"选择工程目录":"打开项目管理"):!resume?"配置项目接力  ↗":busy?"回到 "+badge+" 进行中的对话":!health?"核对接力状态  ↗":"继续上次工作  ·  "+badge+"  ↗";
  button.ToolTip="只请求打开绑定对话，不自动发送任务。";
  var state=ResolveMood(faceReports==null?null:faceReports[lead],p.Started[lead],p.Pending[lead],now);
  for(int i=0;i<2;i++)homeStage.Rest(i,ResolveMood(faceReports==null?null:faceReports[i],0,0,now)==Mood.Rest);
  var icon=C<Image>("GuideFace");icon.Visibility=look.Faces?Visibility.Visible:Visibility.Collapsed;icon.Source=CloudFace.Art(lead,state);
  string title=proj==null?"从一个工程开始":p.Error?"工程或记忆暂时无法读取":busy?badge+" 正在工作，暂缓换手":advice!=""&&health?"建议由 "+RoleName(lead)+" 接手":"接力进度    /    "+RoleName(lead);
  string info=proj==null?"添加项目后，可以跟踪任务、查看双方进度和继续原对话。":
   p.Error?"请核对工程目录和本机账号空间。":
   busy?"上一轮尚未结束，请等待完成后再交接。":
   !p.Bound.Any(x=>x)?"当前项目还没绑定对话。打开「项目接力」为两位角色分别绑定。":
   String.Join("     ·     ",new[]{0,1}.Select(i=>(i==0?"Pro  ":"Plus  ")+(!p.Bound[i]?"未绑定":!p.Auto[i]?"未启用自动记忆":p.Pending[i]+" 条待补读")));
  Say("GuideTitle",title);Say("GuideLine",info);C<TextBlock>("GuideLine").ToolTip=info;
 }
 TextBlock Tiny(string label,int size=13,string key="Muted"){
  return new TextBlock{Text=label,FontSize=size,Foreground=Swatch(key),TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center,ToolTip=label};
 }
 void EmptyDesk(Panel list,string heading,string body){
  var panel=new StackPanel{Margin=new Thickness(2,4,3,0)};
  var text=Tiny(heading,14,"AccentText");text.FontWeight=FontWeights.SemiBold;panel.Children.Add(text);
  var help=Tiny(body);help.TextWrapping=TextWrapping.Wrap;help.Margin=new Thickness(0,6,0,0);help.LineHeight=21;panel.Children.Add(help);
  list.Children.Add(new Border{Background=Swatch("Subtle"),CornerRadius=new CornerRadius(11),Padding=new Thickness(14,12,14,14),Child=panel});
 }
 void DrawTasks(){
  var list=C<StackPanel>("TaskRows");list.Children.Clear();var proj=current;
  int view=C<ComboBox>("TaskFilter").SelectedIndex;
  if(proj!=null)foreach(var item in proj.Tasks.Where(x=>view<=0||x.State==view-1).OrderBy(x=>x.State==1?0:x.State==0?1:2).ThenByDescending(x=>x.Updated)){
   var row=new DockPanel{Margin=new Thickness(0,0,3,8)};
   var change=ActionButton(DeskTask.States[item.State]);change.FontSize=12;change.Width=65;change.Padding=new Thickness(4,6,4,6);
   change.ToolTip="切换到「"+DeskTask.States[(item.State+1)%3]+"」";change.Click+=(s,e)=>ChangeDesk(b=>b.Find(proj.Root).Edit(item.Id,item.Title,(item.State+1)%3));
   if(item.State==2){change.Foreground=Palette.Raw("#116356");change.Background=Palette.Raw("#D9F2E9");}
   if(item.State==0){change.Foreground=Swatch("Muted");change.Background=Swatch("Subtle");}
   row.Children.Add(change);
   var edit=ActionButton("编辑");edit.Background=Brushes.Transparent;edit.FontSize=12;edit.Margin=new Thickness(0);edit.Padding=new Thickness(5,6,5,6);DockPanel.SetDock(edit,Dock.Right);
   edit.Click+=(s,e)=>TaskDialog(item);row.Children.Add(edit);
   var label=Tiny(item.Title,14,item.State==2?"Muted":"Ink");label.Cursor=Cursors.Hand;
   if(item.State==2)label.TextDecorations=TextDecorations.Strikethrough;
   label.MouseLeftButtonUp+=(s,e)=>TaskDialog(item);row.Children.Add(label);list.Children.Add(row);
  }
  if(list.Children.Count==0)EmptyDesk(list,proj==null?"把进度留在项目里":view>0?"这里还没有相应任务":"记下下一步",proj==null?"选好目录后，任务会按工程分开保存。":"点「新建任务」记录工作，点状态可依次切换待办、进行中和已完成。");
 }
 void DrawHistory(){
  rendered=presence;
  var list=C<StackPanel>("ActivityRows");list.Children.Clear();var proj=current;
  if(proj!=null){
   var events=Here.Events.AsEnumerable();
   if(!String.IsNullOrEmpty(Here.Hint)&&Here.NoteStamp.Year>1601)
    events=events.Concat(new[]{new MemoryItem{Utc=Here.NoteStamp.Ticks,Text=Here.Hint,Kind="备注"}});
   var records=proj.History.Select(x=>new MemoryItem{Utc=x.At,Text=x.Text,Kind="任务"}).Concat(events).OrderByDescending(x=>x.Utc);
   foreach(var item in records.Take(60)){
    var stack=new StackPanel{Margin=new Thickness(0,0,3,12)};
    var head=Tiny("●  "+(item.Kind=="任务"?"工作台":item.Label+" / "+item.Kind)+"    ·    "+ShortTime(item.Utc),12,item.Author==2?"Rose":"AccentText");
    head.FontWeight=FontWeights.SemiBold;stack.Children.Add(head);
    var text=Tiny(item.Text,13,"Ink");text.Margin=new Thickness(12,3,0,0);stack.Children.Add(text);list.Children.Add(stack);
   }
  }
  if(list.Children.Count==0)EmptyDesk(list,"和姐妹一起记录进展","这里会汇集任务变化和已启用的自动记忆。查看时间线不会把进度标成已读。");
 }
}
#endif
