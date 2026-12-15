#if !V031
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

public partial class Starfolio {
 bool companionsReady,readingPresence;
 QuotaReport[] faceReports;
 sealed class Presence {
  public int[] Pending={0,0};
  public long[] Started={0,0};
  public int Mode;
  public string Root="";
  public DateTime BookStamp,LinksStamp,NoteStamp;
  public bool[] Bound={false,false},Auto={false,false};
  public long[] Finish={0,0};
  public MemoryItem[] Events=new MemoryItem[0];
  public bool Error;
  public string Hint="";
 }
 Presence presence=new Presence();

 void SetupCompanions(){
  companionsReady=true;
  Btn("Garden").Click+=(s,e)=>GardenWindow().ShowDialog();
  Btn("Appearance").Click+=(s,e)=>AppearanceWindow().ShowDialog();
  Btn("MoodAction").Click+=(s,e)=>Btn("Relay").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(styleReadError)Status("角色设置无法读取。已暂用默认外观并保留原文件。");
  w.ContentRendered+=(s,e)=>RefreshCompanions();
  PaintCompanions(DateTime.UtcNow);
 }
 // This indicator only reads existing metadata. Opening a view never acknowledges a turn.
 static Presence ReadPresence(string dir,int mode,Presence prior){
  var p=new Presence{Root=dir,Mode=mode};
  if(String.IsNullOrEmpty(dir))return p;
  try{
   string id=ProjectMemory.Hash(dir.ToUpperInvariant()).Substring(0,24);
   p.BookStamp=File.GetLastWriteTimeUtc(ProjectMemory.FileName(id));
   p.LinksStamp=File.GetLastWriteTimeUtc(Path.Combine(ProjectMemory.Folder(id),"links.sf2"));
   if(!prior.Error&&prior.Root==dir&&prior.Mode==mode&&prior.BookStamp==p.BookStamp&&prior.LinksStamp==p.LinksStamp&&prior.NoteStamp==File.GetLastWriteTimeUtc(Path.Combine(dir,"CODEX_HANDOFF.md")))return prior;
   p.NoteStamp=File.GetLastWriteTimeUtc(Path.Combine(dir,"CODEX_HANDOFF.md"));
   var memory=ProjectMemory.Load(id);
   if(memory!=null)p.Events=memory.Entries.ToArray();
   var relay=new Relay(dir);
   if(relay.Id!=id)throw new IOException();
   p.Hint=ProjectMemory.Excerpts(relay.Note).FirstOrDefault(x=>x.Length>16)??"";
   for(int i=0;i<2;i++){
    int slot=Relay.Slot(i+1,mode);
    p.Bound[i]=!String.IsNullOrEmpty(relay.Links[slot]);
    if(memory==null)continue;
    var reader=memory.Readers[slot];
    if(!reader.Matches(relay.Links[slot]))continue;
    p.Auto[i]=true;p.Finish[i]=reader.LastFinish;
    p.Pending[i]=memory.Pending(slot).Count();
    if(reader.Turn!="")p.Started[i]=reader.LastStart;
   }
   return p;
  }catch{return new Presence{Root=dir,Mode=mode,Error=true};}
 }
 void RefreshCompanions(){
  if(!companionsReady||quotaClosed||readingPresence)return;
  string dir=project;int mode=nativeOwner;
  if(dir!=presence.Root||mode!=presence.Mode)presence=new Presence();
  var old=presence;
  var dispatcher=w.Dispatcher;
  readingPresence=true;
  Task.Run(()=>{
   var next=ReadPresence(dir,mode,old);
   // A refresh may start before WPF has installed a synchronization context.
   if(dispatcher.HasShutdownStarted)return;
   dispatcher.BeginInvoke(new Action(()=>{
    readingPresence=false;
    if(quotaClosed)return;
    if(dir!=project||nativeOwner!=mode){RefreshCompanions();return;}
    presence=next;
    PaintCompanions(DateTime.UtcNow);
   }));
  });
 }
 static Mood ResolveMood(QuotaReport report,long started,int pending,DateTime now){
  if(report!=null&&report.Low(now)){
   var w0=report.Weakest(now);
   return report.Blocked||w0==null||w0.Remaining==0?Mood.Rest:Mood.Tired;
  }
  if(started>now.AddHours(-2).Ticks&&started<=now.Ticks)return Mood.Focus;
  if(pending>0)return Mood.Relay;
  if(report==null)return Mood.Checking;
  return report.Healthy(now)?Mood.Ready:Mood.Unknown;
 }
 static string RoleLine(Appearance settings,int role,Mood mood,int pending,bool alternative){
  int style=settings.Tones[role];string sentence;
  string count=pending>0?pending+" 条":"";
  string swap=alternative?"换"+settings.Names[1-role]+"接手吧。":"先看看另一边的额度吧。";
  switch(mood){
   case Mood.Focus:
    sentence=style==0?"这轮还在进行中，我会守好进度。":style==1?"我还在忙这轮任务，稍等一下哦！":"当前回合尚未结束，请先避免并行编辑。";break;
   case Mood.Relay:
    sentence=style==0?"还有 "+count+"进度待补读。发来下一条消息，我就能接着看。":style==1?"轮到我啦！下次发消息时，我会补读 "+count+"新进度。":"待补读 "+count+"项目记忆，下一轮自动载入。";break;
   case Mood.Tired:
    sentence=style==0?"额度快到上限了，先把手头的工作保存好。":style==1?"我的力气快用完啦，先把进度存好吧！":"额度偏低，请保存当前进度。";break;
   case Mood.Rest:
    sentence=style==0?"我先休息一会儿，等额度恢复再继续。":style==1?"让我打个盹，"+swap:"当前额度受限，请核对重置时间。";break;
   case Mood.Unknown:
    sentence=style==0?"额度暂时还没确认，稍后我会再查一次。":style==1?"云朵还没捎来额度，等我再查查！":"等待额度更新，请核对网络和登录。";break;
   case Mood.Checking:
    sentence=style==0?"我在核对额度，稍等片刻。":style==1?"我去看看今天还有多少力气！":"正在查询账号额度。";break;
   default:
    sentence=style==0?"我准备好了。今天想先推进哪个项目？":style==1?"元气满满！今天我们从哪里开始呀？":"额度充足，可以继续工作。";break;
  }
  return (string.IsNullOrEmpty(settings.Address)?"":settings.Address+"，")+sentence;
 }
 void PaintCompanions(DateTime now){
  if(!companionsReady)return;
  var states=new Mood[2];var speech=new string[2];
  bool same=presence.Root==project&&presence.Mode==nativeOwner;
  for(int i=0;i<2;i++){
   int pending=same?presence.Pending[i]:0;
   var state=states[i]=ResolveMood(faceReports==null?null:faceReports[i],same?presence.Started[i]:0,pending,now);
   bool canSwitch=faceReports!=null&&faceReports[1-i].Healthy(now);
   speech[i]=RoleLine(look,i,state,pending,canSwitch);
   string prefix=i==0?"Pro":"Plus";
   var group=C<StackPanel>(prefix+"State");
   group.Visibility=look.Faces?Visibility.Visible:Visibility.Collapsed;
   var face=C<Image>(prefix+"Face");face.Source=look.Faces?CloudFace.Art(i,state):null;
   var mood=C<TextBlock>(prefix+"Mood");mood.Text=CloudFace.Names[(int)state];
   mood.Foreground=Palette.Raw(state==Mood.Tired||state==Mood.Rest?"#FFD19F":state==Mood.Ready?"#AAEFDD":"#EEE8FF");
   group.ToolTip=look.Lines?speech[i]:mood.Text;
   System.Windows.Automation.AutomationProperties.SetName(face,RoleName(i)+" · "+mood.Text);
  }
  bool warning=faceReports!=null&&faceReports.Any(q=>q.Low(now));
  int active=filter==2?1:0;
  if(warning){
   active=faceReports[0].Low(now)?0:1;
   if(faceReports[1].Low(now)&&states[1]==Mood.Rest)active=1;
  }else if(filter<0){
   foreach(var state in new[]{Mood.Focus,Mood.Relay,Mood.Unknown}){
    int index=Array.IndexOf(states,state);
    if(index>=0){active=index;break;}
   }
  }
  string by=look.Names[active]+"  ·  "+(active==0?"Pro":"Plus");
  var art=CloudFace.Art(active,states[active]);
  var show=C<Border>("MoodBubble");
  show.Visibility=!warning&&look.Lines&&states[active]!=Mood.Checking?Visibility.Visible:Visibility.Collapsed;
  var large=C<Image>("MoodIcon");large.Source=art;large.Visibility=look.Faces?Visibility.Visible:Visibility.Collapsed;
  Say("MoodBy",by+(look.Faces?"    /    "+CloudFace.Names[(int)states[active]]:""));
  Say("MoodLine",speech[active]);
  Btn("MoodAction").Visibility=states[active]==Mood.Relay?Visibility.Visible:Visibility.Collapsed;
  var warn=C<Image>("WarnFace");warn.Source=art;warn.Visibility=look.Faces?Visibility.Visible:Visibility.Collapsed;
  C<Border>("WarnMark").Visibility=look.Faces?Visibility.Collapsed:Visibility.Visible;
  C<TextBlock>("WarnSpeech").Visibility=look.Lines?Visibility.Visible:Visibility.Collapsed;
  Say("WarnSpeech",look.Names[active]+"   ·   "+speech[active]);
  if(gardenStatus!=null)gardenStatus(now);
  if(deskReady)PaintDesk(now);
 }
 void ApplyAppearance(Appearance next){
  look=next;Palette.Apply(w,look.Theme);DisplayType.Apply(w,look.Lettering);PaintFilters();PaintNames();
  if(deskReady)StyleDesk();
  // Keep the current search, paginated messages, selection and scroll position.
  foreach(var header in C<StackPanel>("Talk").Children.OfType<TextBlock>()){
   var meta=header.Tag as Tuple<int,int>;
   if(meta!=null)header.Text=look.Names[meta.Item1-1]+"  /  "+(meta.Item1==1?"Pro":"Plus")+"     ·     "+meta.Item2;
  }
  PaintCompanions(DateTime.UtcNow);
 }
}
#endif
