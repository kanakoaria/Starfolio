#if !V031
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Threading;
using Forms=System.Windows.Forms;

// The star's centre follows the exact percentage. Extra padding lets it reach either end.
internal sealed class QuotaTrail:FrameworkElement {
 static readonly Geometry star=Star();
 static Geometry Star(){
  var points=new Point[10];
  for(int i=0;i<10;i++){
   double a=Math.PI*(.2*i-.5),radius=i%2==0?6.15:3.36;
   points[i]=new Point(Math.Cos(a)*radius,Math.Sin(a)*radius);
  }
  var figure=new PathFigure{StartPoint=points[0],IsClosed=true,IsFilled=true};
  figure.Segments.Add(new PolyLineSegment(points.Skip(1),true));
  var geometry=new PathGeometry(new[]{figure});geometry.Freeze();return geometry;
 }
 internal readonly int Value;
 readonly Brush fill,tip;
 public QuotaTrail(int value,string start,string end){
  Value=Math.Max(0,Math.Min(100,value));
  Height=14;Margin=new Thickness(-5,0,-5,0);IsHitTestVisible=false;
  tip=Palette.Raw(end);
  var gradient=new LinearGradientBrush(Palette.Raw(start).Color,((SolidColorBrush)tip).Color,0);
  gradient.Freeze();fill=gradient;
 }
 protected override void OnRender(DrawingContext dc){
  double full=ActualWidth-14,mid=ActualHeight/2;
  if(full<=0)return;
  double width=full*Value/100;
  dc.DrawRoundedRectangle(Palette.Raw("#5A536E"),null,new Rect(7,mid-3,full,6),3,3);
  if(width>0)dc.DrawRoundedRectangle(fill,null,new Rect(7,mid-3,width,6),3,3);
  for(int i=1;i<4;i++){
   double mark=full*i/4;
   if(Math.Abs(mark-width)>8)
    dc.DrawEllipse(Palette.Raw(mark<width?"#D8FFFFFF":"#609C92B8"),null,new Point(7+mark,mid),1,1);
  }
  if(Value==0)return;
  dc.PushTransform(new TranslateTransform(7+width,mid));
  dc.DrawEllipse(Palette.Raw("#58FFFFFF"),null,new Point(),7,7);
  dc.DrawGeometry(null,new Pen(Palette.Raw("#80564579"),2){LineJoin=PenLineJoin.Round},star);
  var border=new Pen(Palette.Raw("#FFF9E9"),1.15){LineJoin=PenLineJoin.Round};
  dc.DrawGeometry(tip,border,star);
  dc.DrawEllipse(Brushes.White,null,new Point(-1.15,-1.3),.86,.86);
  dc.Pop();
 }
}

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
  var t=new TextBlock{Text=text,Foreground=Color(color),FontSize=size,TextTrimming=TextTrimming.CharacterEllipsis,
   FontFamily=(FontFamily)w.Resources["sfNumbers"],TextWrapping=TextWrapping.NoWrap,VerticalAlignment=VerticalAlignment.Center};
  System.Windows.Documents.Typography.SetNumeralAlignment(t,FontNumeralAlignment.Tabular);
  return t;
 }
 void DrawMeter(QuotaReport report,DateTime now){
  var panel=C<Grid>(report.Owner==1?"ProQuota":"PlusQuota");
  panel.Children.Clear();panel.RowDefinitions.Clear();panel.ToolTip=null;
  if(report.Error!=""||report.Windows.Count==0){
   var body=new DockPanel{VerticalAlignment=VerticalAlignment.Center};
   bool waiting=report.Error=="正在查询额度…";
   var stamp=MeterText(waiting?"✦":"!",waiting?"#E2D8FF":"#FFDEAD",16);
   stamp.TextAlignment=TextAlignment.Center;stamp.FontWeight=FontWeights.SemiBold;
   body.Children.Add(new Border{Width=27,Height=27,CornerRadius=new CornerRadius(14),Background=Color("#534966"),
    Child=stamp,Margin=new Thickness(1,0,9,0)});
   var copy=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   var msg=report.Error==""?"当前额度受限":report.Error;
   copy.Children.Add(MeterText(msg,waiting?"#F7F4FF":"#FFE9C7",13));
   var sub=MeterText(report.Tip==""?"请核对官方用量页":report.Tip,"#D8D0EC",11.5);
   sub.Margin=new Thickness(0,4,0,0);copy.Children.Add(sub);
   panel.ToolTip=msg+"\n"+sub.Text;body.Children.Add(copy);panel.Children.Add(body);return;
  }
  bool single=report.Windows.Count==1;
  foreach(var data in report.Windows){
   int row=panel.RowDefinitions.Count;
   panel.RowDefinitions.Add(new RowDefinition());
   var group=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   Grid.SetRow(group,row);panel.Children.Add(group);
   bool expired=data.Expired(now),low=data.Level>0;
   string tint=expired?"#CECAE3":data.Level>=2?"#FFAA9D":low?"#FFD08F":report.Owner==1?"#9EF1E2":"#FFCAE1";
   string start=low?"#FF839B":report.Owner==1?"#AD98FF":"#F495CC";
   string end=low?"#FFC77B":report.Owner==1?"#8FE9E0":"#FFC6AB";
   var line=new Grid();
   line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(48)});
   line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(56)});
   line.ColumnDefinitions.Add(new ColumnDefinition());
   var name=MeterText(data.Name,"#F1ECFF",12);line.Children.Add(name);
   var percent=MeterText(expired?"—":data.Remaining.ToString(),tint,single?20:17);
   percent.FontWeight=FontWeights.SemiBold;
   if(!expired)percent.Inlines.Add(new System.Windows.Documents.Run("%"){FontSize=single?14:12});
   Grid.SetColumn(percent,1);line.Children.Add(percent);
   var reset=MeterText(data.ResetText(now),"#E2DEEF",12);
   reset.TextAlignment=TextAlignment.Right;Grid.SetColumn(reset,2);line.Children.Add(reset);
   group.Children.Add(line);
   group.Children.Add(new QuotaTrail(expired?0:data.Remaining,start,end));
   if(single){
    string text=report.Blocked?"官方提示当前用量受限":(data.ResetUtc.HasValue&&!expired?data.Countdown(now):"以官方用量页为准");
    var more=MeterText(text,"#DCD6EE",11.5);more.Margin=new Thickness(0,1,0,0);group.Children.Add(more);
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
