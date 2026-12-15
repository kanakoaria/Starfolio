#if !V031
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;

public partial class Starfolio {
 Action<DateTime> gardenStatus;
 static void FollowPointer(FrameworkElement hit,DragonScene scene){
  hit.PreviewMouseMove+=(s,e)=>scene.Track(e.GetPosition(scene));
  hit.MouseLeave+=(s,e)=>scene.Track(new Point(-1,-1));
 }
 string GardenLine(int role,int action,int variant){
  var tones=new[]{
   new[]{"风正好，陪我在湖边看一会儿星星吧。","你来啦！小云朵可等你好久了。","欢迎回来，来看看星星吧。"},
   new[]{"月光落在水面上，像散开的一页银笺。","看，我一眨眼，云朵就跳起来了！","一起休息片刻吧。"},
   new[]{"星光收到了。我会好好珍藏。","接住啦！轮到我把星星送回去喽。","星星收到，下一颗交给我。"},
   new[]{"等流星划过天际，愿你的心愿慢慢实现。","快许愿！我帮你把最亮的那颗留住了。","愿你所想，皆有回应。"}
  };
  return (look.Address==""?"":look.Address+"，")+tones[action==0?variant:action+1][look.Tones[role]];
 }
 Window GardenWindow(){
  var d=Dialog("姐妹庭院",1060,772);
  var desk=SystemParameters.WorkArea;
  d.MinWidth=Math.Min(800,desk.Width);d.MinHeight=Math.Min(560,desk.Height);
  d.Width=Math.Min(d.Width,desk.Width);d.Height=Math.Min(d.Height,desk.Height);
  var root=new DockPanel{Margin=new Thickness(20,15,20,18)};d.Content=root;
  var title=new DockPanel{Margin=new Thickness(2,0,0,14)};DockPanel.SetDock(title,Dock.Top);root.Children.Add(title);
  var back=ActionButton("返回");back.Margin=new Thickness(9,0,0,0);back.IsCancel=true;back.Click+=(s,e)=>d.Close();
  DockPanel.SetDock(back,Dock.Right);title.Children.Add(back);
  var play=ActionButton("");play.Margin=new Thickness(0);play.Name="PlayPause";DockPanel.SetDock(play,Dock.Right);title.Children.Add(play);
  var heading=DisplayType.Label("姐妹庭院",Swatch("Ink"));heading.Margin=new Thickness(0,0,18,0);title.Children.Add(heading);
  var tip=Block("点立绘问好，移动鼠标逗逗云朵。",13,"#736F82");tip.VerticalAlignment=VerticalAlignment.Center;title.Children.Add(tip);
  var alert=new Border{Name="GardenAlert",Background=Swatch("Warning"),Padding=new Thickness(13,8,13,8),CornerRadius=new CornerRadius(10),Margin=new Thickness(0,0,0,11)};
  var notice=new TextBlock{FontSize=13,Foreground=Swatch("WarningInk"),TextWrapping=TextWrapping.Wrap};
  alert.Child=notice;DockPanel.SetDock(alert,Dock.Top);root.Children.Add(alert);
  var panel=new Border{Background=Surface,Padding=new Thickness(16,13,16,13),Margin=new Thickness(0,12,0,0),CornerRadius=new CornerRadius(14)};
  DockPanel.SetDock(panel,Dock.Bottom);root.Children.Add(panel);
  var actions=new DockPanel();panel.Child=actions;
  var wish=ActionButton("一起许愿");wish.Margin=new Thickness(10,0,0,0);wish.Name="Wish";wish.ToolTip="在庭院中洒下一阵流星雨  (W)";
  DockPanel.SetDock(wish,Dock.Right);actions.Children.Add(wish);
  var pass=ActionButton("",true);pass.Name="Pass";pass.Margin=new Thickness(10,0,0,0);pass.ToolTip="只在庭院里传递星光，保留当前账号和项目进度  (S)";
  DockPanel.SetDock(pass,Dock.Right);actions.Children.Add(pass);
  var avatar=new Border{Width=51,Height=51,CornerRadius=new CornerRadius(15),Margin=new Thickness(0,0,13,0)};
  RenderOptions.SetBitmapScalingMode(avatar,BitmapScalingMode.HighQuality);actions.Children.Add(avatar);
  var speech=new StackPanel{VerticalAlignment=VerticalAlignment.Center};actions.Children.Add(speech);
  var by=DisplayType.Role("",Swatch("AccentText"),0);by.Margin=new Thickness(0,0,0,4);speech.Children.Add(by);
  var line=Block("",14,"#353448");line.Name="Response";speech.Children.Add(line);
  var stage=new Grid();root.Children.Add(stage);
  var scene=new DragonScene(look.Theme){Name="StarLake",Motion=look.Motion};
  stage.Children.Add(scene);FollowPointer(stage,scene);
  var hits=new UniformGrid{Columns=2,Rows=1};stage.Children.Add(hits);
  var labels=new RoleCaption[2];var status=new TextBlock[2];var icons=new Image[2];var greetings=new int[2];
  bool awaitingStar=false;
  Action<int,int> respond=(i,action)=>{
   awaitingStar=false;
   avatar.Background=new ImageBrush(faces[i]){Stretch=Stretch.UniformToFill};
   by.Caption.Foreground=Swatch(i==0?"AccentText":"Rose");
   by.Caption.SetResourceReference(FrameworkElement.StyleProperty,i==0?"sfName":"sfNamePlus");by.Caption.Text=RoleName(i);
   line.Text=look.Lines?GardenLine(i,action,greetings[i]%2):
    (action==0?"已向"+look.Names[i]+"问好。":action==1?"星光已传给"+look.Names[i]+"。":"已许愿，愿你心想事成。");
  };
  scene.Notice+=message=>line.Text=message;
  Action<int> greet=i=>{scene.Greet(i);respond(i,0);greetings[i]++;};
  for(int i=0;i<2;i++){
   int id=i;
   var target=new Button{Name="Greet"+i,Padding=new Thickness(0),Background=Brushes.Transparent,Cursor=Cursors.Hand};
   AutomationProperties.SetName(target,"向"+RoleName(i)+"问好");target.Click+=(s,e)=>greet(id);hits.Children.Add(target);
   var tag=new Border{CornerRadius=new CornerRadius(12),Padding=new Thickness(11,9,12,9),Margin=new Thickness(15),
     HorizontalAlignment=i==0?HorizontalAlignment.Left:HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,
     Background=Palette.Raw("#B6272145"),IsHitTestVisible=false};
   var info=new DockPanel();tag.Child=info;
   stage.SizeChanged+=(s,e)=>{
    double room=stage.ActualWidth*.275-stage.ActualHeight*.085-18;
    tag.MaxWidth=Math.Max(119,room);
    icons[id].Width=room<170?22:33;
    icons[id].Margin=new Thickness(0,0,room<170?4:7,0);
   };
   icons[i]=new Image{Width=33,Height=30,Margin=new Thickness(0,0,7,0)};info.Children.Add(icons[i]);
   var caption=new StackPanel();info.Children.Add(caption);
   labels[i]=DisplayType.Role(RoleName(i),Brushes.White,i);labels[i].MaxWidth=154;labels[i].ToolTip=RoleName(i);
   status[i]=new TextBlock{Name="LakeState"+i,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=12,Margin=new Thickness(0,3,0,0),Foreground=Palette.Raw(i==0?"#C6F1FF":"#FFD4E9")};
   caption.Children.Add(labels[i]);caption.Children.Add(status[i]);stage.Children.Add(tag);
  }
  Action passTitle=()=>pass.Content=scene.Carrier==0?"✦   传星给妹妹":"✦   传星给姐姐";
  passTitle();respond(0,0);greetings[0]++;
  scene.Landed+=()=>{if(awaitingStar)respond(scene.Carrier,1);};
  pass.Click+=(s,e)=>{
   scene.Pass();passTitle();
   if(!scene.InFlight){respond(scene.Carrier,1);return;}
   awaitingStar=true;
   int sender=1-scene.Carrier;
   avatar.Background=new ImageBrush(faces[sender]){Stretch=Stretch.UniformToFill};
   by.Caption.Foreground=Swatch(sender==0?"AccentText":"Rose");by.Caption.SetResourceReference(FrameworkElement.StyleProperty,sender==0?"sfName":"sfNamePlus");by.Caption.Text=RoleName(sender);
   line.Text=look.Lines?(look.Tones[sender]==1?"接好啦，星星来咯！":"把这颗星送给"+look.Names[scene.Carrier]+"。"):"正在传递星光…";
  };
  wish.Click+=(s,e)=>{scene.Wish();respond(scene.Carrier,2);};
  d.PreviewKeyDown+=(s,e)=>{
   if(Keyboard.Modifiers!=ModifierKeys.None||e.IsRepeat)return;
   if(e.Key==Key.D1||e.Key==Key.D2)greet(e.Key==Key.D1?0:1);
   else if(e.Key==Key.S||e.Key==Key.W)(e.Key==Key.S?pass:wish).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   else return;
   e.Handled=true;
  };
  Action controls=()=>{
   bool allowed=SystemParameters.ClientAreaAnimation;
   play.IsEnabled=look.Motion&&allowed;
   play.Content=!look.Motion?"动效已关闭":!allowed?"系统已减弱动画":scene.Motion?"暂停动画":"继续动画";
   play.ToolTip="本次庭院的动画开关。长期设置请到「角色与主题」。";
   tip.Text=scene.Motion&&allowed?"点立绘问好，移动鼠标逗逗云朵。":"点立绘问好。静态模式下仍可传星和许愿。";
  };
  controls();play.Click+=(s,e)=>{
   scene.Motion=!scene.Motion;
   if(awaitingStar&&!scene.Motion)respond(scene.Carrier,1);
   controls();
  };
  d.Activated+=(s,e)=>controls();
  Action<DateTime> update=now=>{
   string warning=faceReports==null?"":QuotaReport.Advice(faceReports[0],faceReports[1],now);
   notice.Text=warning;alert.Visibility=warning==""?Visibility.Collapsed:Visibility.Visible;
   bool same=presence.Root==project&&presence.Mode==nativeOwner;
   for(int i=0;i<2;i++){
    var report=faceReports==null?null:faceReports[i];
    int count=same?presence.Pending[i]:0;
    Mood state=ResolveMood(report,same?presence.Started[i]:0,count,now);
    scene.Rest(i,state==Mood.Rest);
    icons[i].Source=look.Faces?CloudFace.Art(i,state):null;
    icons[i].Visibility=look.Faces?Visibility.Visible:Visibility.Collapsed;
    var q=report==null||report.Error!=""?null:report.Weakest(now);
    status[i].Text=CloudFace.Names[(int)state]+(state==Mood.Relay?"  ·  "+count+" 条待补读":q!=null&&!report.Blocked?"  ·  "+q.Name+" "+q.Remaining+"%":"");
   }
  };
  gardenStatus=update;update(DateTime.UtcNow);
  d.Closed+=(s,e)=>{if(gardenStatus==update)gardenStatus=null;};
  return d;
 }
}
#endif
