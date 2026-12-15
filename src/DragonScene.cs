#if !V031
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using System.Diagnostics;

// A single scene also fits each launch button. Gestures are local and have no account permissions.
internal sealed class DragonScene:FrameworkElement {
 readonly int solo,theme;
 static readonly Brush shade=Palette.Raw("#633E285F");
 static readonly Pen ripple=new Pen(Palette.Raw("#95FFF9CF"),1.2),rim=new Pen(Palette.Raw("#5AFEF8FF"),1);
 readonly DispatcherTimer clock=new DispatcherTimer(DispatcherPriority.Background);
 readonly Stopwatch elapsed=new Stopwatch();
 Window host;
 Dragon[] art;
 readonly Vector[] offset={new Vector(),new Vector()};
 readonly double[] over={0,0},greet={-10,-10};
 readonly bool[] asleep={false,false};
 readonly Point[] palm=new Point[2];
 readonly double[] scale=new double[2];
 Point pointer=new Point(-1,-1);
 DrawingGroup sky;
 Size skySize;
 double passed=-10,wish=-10,last;
 int carrier,from;
 bool motion=true;
 internal event Action<string> Notice;
 internal event Action Landed;
 internal bool InFlight{get{return Motion&&Time-passed<1.25;}}
 internal int Carrier{get{return carrier;}}
 internal bool Running{get{return clock.IsEnabled;}}
 internal double Time{get;private set;}
 internal bool Motion{
  get{return motion;}
  set{
   if(motion==value)return;
   motion=value;
   if(!value){
    for(int i=0;i<2;i++){offset[i]=new Vector();over[i]=0;greet[i]=-10;}
    passed=wish=-10;
   }
   Schedule();InvalidateVisual();
  }
 }
 internal DragonScene(int palette,int single=-1){
  theme=palette;solo=single;ClipToBounds=true;IsHitTestVisible=false;
  RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
  clock.Interval=TimeSpan.FromMilliseconds(33);
  clock.Tick+=(s,e)=>{double t=elapsed.Elapsed.TotalSeconds;Step(Math.Min(.08,t-last));last=t;};
  Loaded+=(s,e)=>Connect();
  Unloaded+=(s,e)=>Disconnect();
  IsVisibleChanged+=(s,e)=>Schedule();
 }
 void Connect(){
  if(host!=null)return;
  host=Window.GetWindow(this);if(host==null)return;
  host.Activated+=Schedule;host.Deactivated+=Schedule;host.StateChanged+=Schedule;
  host.Closed+=OnClose;
  SystemParameters.StaticPropertyChanged+=SystemMotion;
  var owner=host;
  var dispatch=Dispatcher;
  var images=Dragon.Load();
  Action bind=()=>{
   if(host!=owner)return;
   if(images.IsFaulted){
    GC.KeepAlive(images.Exception);
    if(Notice!=null)Notice("立绘加载失败，请重新打开庭院。");
   }else Attach(images.Result);
  };
  if(images.IsCompleted)bind();
  else images.ContinueWith(_=>{if(!dispatch.HasShutdownStarted)dispatch.BeginInvoke(bind);});
 }
 void SystemMotion(object sender,System.ComponentModel.PropertyChangedEventArgs e){
  if(e.PropertyName=="ClientAreaAnimation")Schedule();
 }
 void OnClose(object sender,EventArgs e){Disconnect();}
 void Disconnect(){
  if(host==null)return;
  host.Activated-=Schedule;host.Deactivated-=Schedule;host.StateChanged-=Schedule;
  host.Closed-=OnClose;
  SystemParameters.StaticPropertyChanged-=SystemMotion;
  host=null;Schedule();
 }
 void Schedule(object sender=null,EventArgs args=null){
  bool on=motion&&art!=null&&host!=null&&host.IsActive&&IsVisible&&host.WindowState!=WindowState.Minimized&&SystemParameters.ClientAreaAnimation;
  if(on==Running)return;
  if(on){last=elapsed.Elapsed.TotalSeconds;elapsed.Start();clock.Start();}
  else{clock.Stop();elapsed.Stop();}
  InvalidateVisual();
 }
 internal void Attach(Dragon[] assets){art=assets;Schedule();InvalidateVisual();}
 internal void Track(Point value){pointer=value;}
 internal void Rest(int i,bool value){asleep[i]=value;}
 internal void Greet(int i){
  if(motion)greet[i]=Time;
  InvalidateVisual();
 }
 internal void Pass(){
  from=carrier;carrier=1-carrier;
  bool fly=motion&&(host==null||SystemParameters.ClientAreaAnimation);
  passed=fly?Time:-10;
  if(fly){greet[from]=Time;greet[carrier]=Time+1.1;}
  InvalidateVisual();
 }
 internal void Wish(){
  if(motion){wish=Time;greet[0]=Time;greet[1]=Time+.14;}
  InvalidateVisual();
 }
 internal void Step(double dt){
  if(!motion||dt<=0)return;
  bool flying=InFlight;
  Time+=dt;
  if(flying&&!InFlight&&Landed!=null)Landed();
  for(int i=0;i<2;i++){
   if(solo>=0&&i!=solo)continue;
   bool near=pointer.X>=0&&(solo>=0||(pointer.X<ActualWidth*.5)==(i==0));
   double lerp=1-Math.Exp(-dt*8);
   over[i]+=((near?1:0)-over[i])*lerp;
   var wanted=new Vector();
   if(near&&scale[i]>.001){
    wanted=(pointer-palm[i])/scale[i];
    wanted=new Vector(Math.Max(-57,Math.Min(57,wanted.X*.32)),Math.Max(-56,Math.Min(14,wanted.Y*.22)));
   }
   offset[i]+=(wanted-offset[i])*lerp;
  }
  InvalidateVisual();
 }
 static double Pulse(double t){return t<=0||t>=1.22?0:Math.Pow(Math.Sin(t/1.22*Math.PI),2);}
 internal static Point Flight(Point a,Point b,double fraction,double rise){
  double u=Math.Max(0,Math.Min(1,fraction));
  return a+(b-a)*u-new Vector(0,4*rise*u*(1-u));
 }
 static void Burst(DrawingContext dc,Point origin,double age,double radius,Brush ink){
  if(age<0||age>=1.25)return;
  double u=age/1.25;
  dc.PushOpacity(1-u*u);
  for(int k=0;k<12;k++){
   double angle=k*2.3999;
   double len=(.52+.48*Math.Sin(k*7.62))*.65+.45;
   double v=len*radius*(1-Math.Pow(1-u,2));
   var p=origin+new Vector(Math.Cos(angle)*v,Math.Sin(angle)*v+radius*(.55*u*u-.36*u));
   Sky.Spark(dc,p,(k%3+2)*1.63*(1-u*.55),k%2==0?ink:Sky.Pearl);
  }
  dc.Pop();
 }
 void ShowStar(DrawingContext dc,Point[] clouds,double h,double w,bool live){
  double clockTime=live?Time:0;
  var end=clouds[carrier]+new Vector(carrier==0?23:-23,6);
  var start=clouds[from]+new Vector(from==0?23:-23,6);
  double age=Time-passed;
  bool flight=live&&age<1.25;
  double rise=Math.Max(0,Math.Min(end.Y,start.Y)-h*.07);
  if(flight){
   for(int k=23;k>0;k--){
    double t=age/1.25-k*.016;
    if(t<0)continue;
    var a=Flight(start,end,t,rise);
    dc.PushOpacity(1-k/24.0);
    dc.DrawEllipse(Sky.Light,null,a,3-k*.1,3-k*.1);
    if(k%4==2)Sky.Spark(dc,a+new Vector(0,Math.Sin(k)*10),5,Sky.Gold);
    dc.Pop();
   }
  }
  var point=flight?Flight(start,end,age/1.25,rise):end;
  double r=flight?16:9+1.4*Math.Sin(clockTime*3);
  dc.DrawEllipse(Sky.StarGlow,null,point,2.7*r,2.7*r);
  Sky.Spark(dc,point,r*1.23,Sky.Gold);Sky.Spark(dc,point,r*.82,Sky.Light);
  if(!live)return;
  Burst(dc,end,age-1.24,h*.135,Sky.Gold);
  double u=Time-wish;
  if(u>=0&&u<3.6){
   for(int j=0;j<50;j++){
    double f=(u-j*.037)/1.65;
    if(f<0||f>1)continue;
    double x=w*((j*.618034)%1.0+.11-.24*f);
    double y=h*(.13*f+.87*f*f);
    dc.PushOpacity(Math.Sin(f*Math.PI)*.94);
    var p=new Point(x,y);var tail=p+new Vector(4+j%5,-12-j%13);
    dc.DrawLine(new Pen(Sky.Light,.8),tail,p);
    Sky.Spark(dc,p,4+(j%4)*1.7,j%3==0?Sky.Gold:Sky.Pearl);
    dc.Pop();
   }
  }
 }
 protected override void OnRender(DrawingContext dc){
  double w=ActualWidth,h=ActualHeight;
  if(w<=1||h<=1)return;
  bool pair=solo<0;
  bool live=motion&&(host==null||SystemParameters.ClientAreaAnimation);
  double t=live?Time:0;
  if(pair){
   dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h),17,17));
   if(sky==null||skySize!=RenderSize){sky=Sky.Landscape(w,h,theme);skySize=RenderSize;}
   dc.DrawDrawing(sky);
   for(int i=0;i<22;i++){
    var p=new Point(w*((.07+i*.38196)%1),h*(.09+(i*.7398)% .8)+7*Math.Sin(t*.66+i));
    Sky.Spark(dc,p,2.4+Math.Sin(i+t*1.8)*2.2,Sky.Pearl);
   }
  }
  if(art!=null){
   var clouds=new Point[2];
   for(int i=0;i<2;i++){
    if(!pair&&solo!=i)continue;
    var a=art[i];
    double size=pair?Math.Min(h*.90,w*.69):Math.Min(h*.96,w*1.5);
    double s=scale[i]=size/a.Height;
    double centerX=pair?w*(i==0?.275:.725):w*.5;
    double baseline=pair?h*.935:(h+size)*.5;
    double left=centerX-s*a.Width*.5,top=baseline-size;
    var feet=new Point(centerX,baseline-h*.028);
    if(pair){
     dc.DrawEllipse(Sky.Haze[i],null,new Point(centerX,top+size*.38),size*.48,size*.67);
     dc.DrawEllipse(shade,null,feet,.284*size,.038*size);
     dc.DrawEllipse(null,ripple,feet,.323*size,.056*size);
     dc.DrawEllipse(null,rim,feet,.355*size,.071*size);
    }
    double hello=live?Pulse(t-greet[i]):0;
    var shift=live?offset[i]+new Vector(8*Math.Sin(t*1.36+i*2),19*Math.Sin(t*2+i*3)-hello*48):new Vector();
    palm[i]=new Point(left+a.Palm.X*s,top+a.Palm.Y*s);
    clouds[i]=palm[i]+shift*s;
    dc.DrawEllipse(Sky.Haze[i],null,clouds[i],s*167,s*160);
    dc.PushTransform(new MatrixTransform(s,0,0,s,left,top));
    a.Draw(dc,t,shift,hello,live?over[i]:0,live,asleep[i]);dc.Pop();
    if(live)Burst(dc,clouds[i],Time-greet[i],size*.13,i==0?Sky.Pearl:Sky.Gold);
   }
   if(pair)ShowStar(dc,clouds,h,w,live);
  }
  if(pair)dc.Pop();
 }
}
#endif
