#if !V031
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

public partial class Starfolio {
 static string ShortTime(long ticks){return new DateTime(ticks,DateTimeKind.Utc).ToLocalTime().ToString("MM-dd HH:mm");}
 static string MemoryStatus(Relay relay,ProjectMemory book,int slot){
  var r=book==null?null:book.Readers[slot];var link=relay.Links[slot];
  if(r!=null&&r.Binding!=""){
   if(!r.Matches(link))return "绑定已变更，请重新设置";
   if(r.LastStart==0)return "待审核或首次发消息";
   string count=book.Pending(slot).Count()+" 条待补读";
   return r.Turn!=""?"回合已开始  ·  "+count:"已连接  ·  "+count;
  }
  return String.IsNullOrEmpty(link)?"尚未绑定对话":"已绑定  ·  未启用";
 }
 Window MemoryWindow(Relay relay,Window owner){
  var d=Dialog("自动项目记忆",920,695);d.Owner=owner;
  var shell=new DockPanel{Margin=new Thickness(24,18,24,18)};d.Content=shell;
  var head=new StackPanel();DockPanel.SetDock(head,Dock.Top);shell.Children.Add(head);
  var title=new DockPanel();head.Children.Add(title);
  var close=ActionButton("返回接力");close.Margin=new Thickness(0,0,0,0);close.Click+=(s,e)=>d.Close();
  DockPanel.SetDock(close,Dock.Right);title.Children.Add(close);
  title.Children.Add(DisplayType.Label("自动项目记忆",Swatch("Ink")));
  var location=Caption(relay.Root);location.TextTrimming=TextTrimming.CharacterEllipsis;location.TextWrapping=TextWrapping.NoWrap;location.ToolTip=relay.Root;head.Children.Add(location);
  var roles=new Grid();head.Children.Add(roles);
  roles.ColumnDefinitions.Add(new ColumnDefinition());roles.ColumnDefinitions.Add(new ColumnDefinition());
  var toggle=new Button[2];var summaries=new TextBlock[2];var dates=new TextBlock[2];
  for(int i=0;i<2;i++){
   var color=i==0?"#674AB6":"#AC4467";
   var body=new DockPanel{LastChildFill=true};
   var card=new Border{Background=Surface,CornerRadius=new CornerRadius(14),Padding=new Thickness(15,13,15,13),Child=body,Margin=new Thickness(i==0?0:6,0,i==0?6:0,0)};
   Grid.SetColumn(card,i);roles.Children.Add(card);
   var avatar=new Image{Source=faces[i],Height=55,Width=55,Margin=new Thickness(0,0,13,0)};
   RenderOptions.SetBitmapScalingMode(avatar,BitmapScalingMode.HighQuality);body.Children.Add(avatar);
   var btn=ActionButton("启用",true);toggle[i]=btn;btn.VerticalAlignment=VerticalAlignment.Center;
   btn.Margin=new Thickness(5,0,0,0);btn.Background=Color(color);btn.MinWidth=68;DockPanel.SetDock(btn,Dock.Right);body.Children.Add(btn);
   var text=new StackPanel();body.Children.Add(text);
   text.Children.Add(DisplayType.Role(RoleName(i),LabelBrush(color),i));text.Children.Add(summaries[i]=Block("",13,"#413B56"));
   text.Children.Add(dates[i]=Block("",12,"#756E87"));
  }
  var hint=Block("每个角色先绑定专用的工程对话。点「启用」后，在相应 Codex 的设置 → Hooks 中审核星笺。之后照常发消息，回复结束时自动记下进展。",13,"#504674");
  head.Children.Add(new Border{Child=hint,CornerRadius=new CornerRadius(11),Background=Color("#EDE9FB"),Padding=new Thickness(14,8,14,8),Margin=new Thickness(0,12,0,14)});
  var row=new DockPanel();head.Children.Add(row);
  var filter=new ComboBox{Style=(Style)w.FindResource("sfChoice"),ItemsSource=new[]{"全部记忆",ProjectMemory.LongTerm,ProjectMemory.Development,ProjectMemory.Current,ProjectMemory.Decision},MinWidth=125,Height=30,SelectedIndex=0,VerticalContentAlignment=VerticalAlignment.Center};
  DockPanel.SetDock(filter,Dock.Right);row.Children.Add(filter);
  var label=Block("记忆时间线",17,"#302B45");row.Children.Add(label);
  var footer=Block("",12,"#6D6680");footer.Margin=new Thickness(0,10,0,0);DockPanel.SetDock(footer,Dock.Bottom);shell.Children.Add(footer);
  var list=new StackPanel();
  var scroller=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=new Thickness(0,10,0,0)};
  shell.Children.Add(scroller);
  string[] tones={"#5D5386","#6346AC","#A53D65"};
  DateTime written=DateTime.MinValue;
  Action refresh=()=>{
   try{
    var book=ProjectMemory.Load(relay.Id);
    for(int i=0;i<2;i++){
     int slot=Relay.Slot(i+1,nativeOwner);
     var r=book==null?null:book.Readers[slot];bool active=r!=null&&r.Binding!="";
     bool linked=!String.IsNullOrEmpty(relay.Links[slot]);
     toggle[i].Content=active?"停用":linked?"启用":"未绑定";
     toggle[i].IsEnabled=linked||active;
     toggle[i].ToolTip=MemorySetup.Config(slot);
     summaries[i].Text=MemoryStatus(relay,book,slot);
     dates[i].Text=(slot<2?"独立":"原版")+"  ·  "+(active&&r.LastFinish!=0?"最近完成 "+ShortTime(r.LastFinish):linked?"仅限已绑定的对话":"返回接力页绑定");
    }
    list.Children.Clear();
    var entries=book==null?new MemoryItem[0]:book.Entries.Where(x=>filter.SelectedIndex==0||x.Kind==(string)filter.SelectedItem).Reverse().ToArray();
    label.Text="记忆时间线    /    "+entries.Length;
    foreach(var item in entries.Take(80)){
     var box=new StackPanel();
     box.Children.Add(Block(item.Kind+"     ·     "+item.Label+"     /     "+ShortTime(item.Utc)+"     #"+item.Seq,12,tones[item.Author]));
     var body=Block(item.Text,14,"#343045");body.Margin=new Thickness(0,4,0,0);box.Children.Add(body);
     list.Children.Add(new Border{Background=Surface,Child=box,CornerRadius=new CornerRadius(11),Padding=new Thickness(15,10,15,10),Margin=new Thickness(0,0,5,8)});
    }
    if(entries.Length==0){
     var empty=new StackPanel{Margin=new Thickness(23,22,23,22)};
     empty.Children.Add(Block(filter.SelectedIndex==0?"等候第一条项目记忆":"这一类还没有记忆",17,"#4A3F74"));
     empty.Children.Add(Caption("这里会显示按关键词整理的偏好、进展、任务和决策摘录。打开对话或只预填草稿不会改变补读进度。"));
     list.Children.Add(new Border{Background=Surface,CornerRadius=new CornerRadius(13),Child=empty});
    }
    footer.Foreground=LabelBrush("#6D6680");footer.Text="本机加密保存  ·  显示最近 80 条  ·  摘录会提供给另一账号的绑定对话。请勿在专用对话中发送秘密或无关内容。";
    written=File.GetLastWriteTimeUtc(ProjectMemory.FileName(relay.Id));
   }catch(Exception ex){footer.Foreground=LabelBrush("#AC3557");footer.Text=ex.Message;}
  };
  for(int k=0;k<2;k++){
   int i=k;
   toggle[i].Click+=(s,e)=>{
    try{
     int slot=Relay.Slot(i+1,nativeOwner);
     bool enable=(string)toggle[i].Content=="启用";
     string msg=enable?
      "为 "+RoleName(i)+" 配置当前项目的自动记忆？\n\n将向以下账号配置加入星笺的三个本地 Hooks。只有匹配本项目已绑定的对话才记录和补读。请确保这是项目专用对话。\n\n"+
      MemorySetup.Config(slot)+"\n\n将本地加密保存工程备注、常见源码文件的相对路径与变动、请求和最终回复的短摘录，供另一账号在正常发消息时读取。自动过滤不能识别所有敏感信息。不会读取历史聊天库，也不会代你发消息。\n\n确认后请在此账号的 Codex 设置 → Hooks 中审核。":
      "停用 "+RoleName(i)+" 的自动记忆并移除本项目对应的 Hooks？已加密的项目记忆仍会保留。";
     if(MessageBox.Show(d,msg,enable?"启用自动记忆":"停用自动记忆",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
     MemorySetup.Set(relay,slot,enable);refresh();
     hint.Text=enable?"已写入配置。请在对应 Codex 的设置 → Hooks 中审核星笺的三个事件。如未显示，请重新打开客户端。首次正常发消息后，这里会显示连接状态。":"该角色已停用。其他角色和已有工程文件均保留。";
    }catch(Exception ex){MessageBox.Show(d,ex.Message,"自动记忆");}
   };
  }
  filter.SelectionChanged+=(s,e)=>{refresh();scroller.ScrollToTop();};
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
  timer.Tick+=(s,e)=>{
   try{
    var fresh=new Relay(relay.Root);ProjectMemory.Sync(fresh);
    if(written!=File.GetLastWriteTimeUtc(ProjectMemory.FileName(relay.Id)))refresh();
   }catch(Exception ex){footer.Text=ex.Message;}
  };
  refresh();d.Loaded+=(s,e)=>timer.Start();d.Closed+=(s,e)=>timer.Stop();return d;
 }
}
#endif
