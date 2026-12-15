#if !V031
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Threading;
using Forms=System.Windows.Forms;

public partial class Starfolio {
 readonly QuotaAlerts reminders=new QuotaAlerts();
 readonly DispatcherTimer quotaTick=new DispatcherTimer{Interval=TimeSpan.FromSeconds(15)};
 readonly DispatcherTimer hideNotice=new DispatcherTimer{Interval=TimeSpan.FromSeconds(25)};
 Forms.NotifyIcon quotaNotice;
 QuotaReport[] lastLimits;
 CancellationTokenSource query;
 DateTime due=DateTime.MinValue,refreshed,lastDraw;
 Func<int,CancellationToken,System.Threading.Tasks.Task<QuotaReport[]>> readQuotas=QuotaSource.ReadBoth;
 bool quotaClosed,quotaStarted,openRelay;
 static readonly TimeSpan Interval=TimeSpan.FromMinutes(5);

 void SetupQuotas(){
  WaitingQuotas();
  Btn("QuotaAction").Click+=(s,e)=>Btn(openRelay?"Relay":"Profiles").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Btn("QuotaRefresh").Click+=(s,e)=>RefreshQuotas();
  hideNotice.Tick+=(s,e)=>DismissQuotaNotice();
  quotaTick.Tick+=(s,e)=>{
   var now=DateTime.UtcNow;
   if(!quotaClosed)RefreshCompanions();
   if(lastLimits!=null&&(now.Minute!=lastDraw.Minute||lastLimits.Any(q=>q.Windows.Any(item=>item.Expired(now)&&!item.Expired(lastDraw)))))DrawQuotas(lastLimits,now,false);
   if((now>=due||now<refreshed)&&query==null)RefreshQuotas();
  };
#if !TEST
  w.Loaded+=(s,e)=>{
   if(quotaStarted||!w.IsVisible)return;
   quotaStarted=true;quotaTick.Start();RefreshQuotas();
  };
#endif
  w.Closed+=(s,e)=>{
   quotaClosed=true;quotaTick.Stop();DismissQuotaNotice();
   if(query!=null)query.Cancel();
  };
 }
 void WaitingQuotas(){
  for(int i=1;i<=2;i++)DrawMeter(QuotaReport.Problem(i,"正在查询额度…","核对登录账号与用量周期"),DateTime.UtcNow);
  C<Border>("QuotaBanner").Visibility=Visibility.Collapsed;
  faceReports=null;PaintCompanions(DateTime.UtcNow);
 }
 void QuotaMappingChanged(){
  if(!quotaStarted)return;
  if(query!=null){query.Cancel();query=null;}
  lastLimits=null;RefreshCompanions();WaitingQuotas();DismissQuotaNotice();RefreshQuotas();
 }
 static DateTime NextQuotaCheck(QuotaReport[] pair,DateTime now){
  var next=now.Add(Interval);
  foreach(var item in pair.SelectMany(q=>q.Windows)){
   if(!item.ResetUtc.HasValue)continue;
   var candidate=item.Expired(now)?now.AddMinutes(1):item.ResetUtc.Value.AddSeconds(2);
   if(candidate<next)next=candidate;
  }
  return next;
 }
 async void RefreshQuotas(){
  if(quotaClosed||query!=null)return;
  var source=query=new CancellationTokenSource();
  var button=Btn("QuotaRefresh");button.IsEnabled=false;button.Content="更新中…";
  try{
   int mode=nativeOwner;
   var pair=await readQuotas(mode,source.Token);
   if(quotaClosed||query!=source||mode!=nativeOwner)return;
   DateTime now=DateTime.UtcNow;
   lastLimits=pair;refreshed=now;due=NextQuotaCheck(pair,now);
   DrawQuotas(pair,now,true);
   button.Content=pair.All(x=>x.Error!="")?"重试  ↻":"更新 "+now.ToLocalTime().ToString("HH:mm")+"  ↻";
   button.ToolTip="立即刷新。每 5 分钟自动查询，时间按本机时区显示。";
  }catch(OperationCanceledException){}
  catch{
   if(!quotaClosed&&query==source){
    due=DateTime.UtcNow.AddMinutes(1);lastLimits=null;button.Content="重试  ↻";
    C<Border>("QuotaBanner").Visibility=Visibility.Collapsed;
    var failed=new[]{QuotaReport.Problem(1,"刷新失败","稍后自动重试"),QuotaReport.Problem(2,"刷新失败","稍后自动重试")};
    DrawQuotas(failed,DateTime.UtcNow,false);
   }
  }finally{
   if(query==source){query=null;button.IsEnabled=true;}
   source.Dispose();
  }
 }
 TextBlock MeterText(string text,string color,double size){
  return new TextBlock{Text=text,Foreground=Color(color),FontSize=size,TextTrimming=TextTrimming.CharacterEllipsis,
   TextWrapping=TextWrapping.NoWrap,VerticalAlignment=VerticalAlignment.Center};
 }
 void DrawMeter(QuotaReport report,DateTime now){
  var panel=C<Grid>(report.Owner==1?"ProQuota":"PlusQuota");
  panel.Children.Clear();panel.RowDefinitions.Clear();panel.ToolTip=null;
  if(report.Error!=""||report.Windows.Count==0){
   var body=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   var msg=report.Error==""?"当前额度受限":report.Error;
   body.Children.Add(MeterText(msg,"#FFF0CE",13));
   var sub=MeterText(report.Tip==""?"请核对官方用量页":report.Tip,"#D8D0EC",11.5);sub.Margin=new Thickness(0,4,0,0);
   body.Children.Add(sub);panel.ToolTip=report.Tip;panel.Children.Add(body);return;
  }
  bool single=report.Windows.Count==1;
  foreach(var data in report.Windows){
   int row=panel.RowDefinitions.Count;
   panel.RowDefinitions.Add(new RowDefinition());
   var group=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   Grid.SetRow(group,row);panel.Children.Add(group);
   bool expired=data.Expired(now);
   string tint=expired?"#CECAE3":data.Level>=2?"#FFAC9C":data.Level==1?"#FFD08F":(report.Owner==1?"#95E8D5":"#FFBEDC");
   var line=new DockPanel{LastChildFill=true};
   var reset=MeterText(data.ResetText(now),"#E1DDF1",12);DockPanel.SetDock(reset,Dock.Right);line.Children.Add(reset);
   var name=MeterText(data.Name,"#FAF9FE",12);name.Margin=new Thickness(0,0,7,0);name.MaxWidth=68;line.Children.Add(name);
   var percent=MeterText(expired?"—":data.Remaining+"%",tint,13);percent.FontWeight=FontWeights.Bold;line.Children.Add(percent);
   group.Children.Add(line);
   var track=new Grid{Height=4,Margin=new Thickness(0,3,0,0)};
   int value=expired?0:data.Remaining;
   track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(value,GridUnitType.Star)});
   track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(100-value,GridUnitType.Star)});
   var rail=new Border{Background=Color("#615A79"),CornerRadius=new CornerRadius(2)};
   Grid.SetColumnSpan(rail,2);track.Children.Add(rail);
   if(value>0)track.Children.Add(new Border{Background=Color(tint),CornerRadius=new CornerRadius(2)});
   group.Children.Add(track);
   if(single){
    string text=report.Blocked?"官方提示当前用量受限":(data.ResetUtc.HasValue&&!expired?data.Countdown(now):"以官方用量页为准");
    var more=MeterText(text,"#D1CBE7",11.5);more.Margin=new Thickness(0,6,0,0);group.Children.Add(more);
   }
   group.ToolTipOpening+=(s,e)=>{group.ToolTip=data.Name+"  ·  "+data.Countdown(DateTime.UtcNow);};
   group.ToolTip=data.Countdown(now);
   System.Windows.Automation.AutomationProperties.SetName(group,data.Name+" "+(expired?"等待更新":"剩余 "+data.Remaining+"%")+"，"+data.ResetText(now));
  }
 }
 void DrawQuotas(QuotaReport[] pair,DateTime now,bool notify){
  lastDraw=now;DrawMeter(pair[0],now);DrawMeter(pair[1],now);
  string message=QuotaReport.Advice(pair[0],pair[1],now);
  var banner=C<Border>("QuotaBanner");
  banner.Visibility=message==""?Visibility.Collapsed:Visibility.Visible;
  Say("QuotaAdvice",message);
  openRelay=pair.Any(x=>x.Healthy(now))&&!String.IsNullOrEmpty(project);
  Btn("QuotaAction").Content=openRelay?"打开接力  ↗":"打开启动台  ↗";
  faceReports=pair;PaintCompanions(now);
  if(!notify)return;
  bool changed=reminders.Advance(pair[0],now)|reminders.Advance(pair[1],now);
  if(message==""){DismissQuotaNotice();return;}
  if(changed&&(!w.IsActive||w.WindowState==WindowState.Minimized))ShowQuotaNotice(message);
 }
 void DismissQuotaNotice(){
  hideNotice.Stop();
  if(quotaNotice!=null){quotaNotice.Visible=false;quotaNotice.Dispose();quotaNotice=null;}
 }
 void ShowQuotaNotice(string text){
  DismissQuotaNotice();
  try{
   quotaNotice=new Forms.NotifyIcon{Icon=System.Drawing.SystemIcons.Warning,Text="星笺 · 额度提醒",Visible=true};
   EventHandler show=(s,e)=>{if(!quotaClosed)BringBack();};
   quotaNotice.BalloonTipClicked+=show;quotaNotice.Click+=show;
   quotaNotice.ShowBalloonTip(12000,"星笺 · 额度提醒",text,Forms.ToolTipIcon.Warning);
   hideNotice.Start();
  }catch{DismissQuotaNotice();}
 }
}
#endif
