#if !V031
using System;
using System.Windows;
using System.Windows.Media;

// The sky is static vector artwork cached per size. The scene animates only foreground objects.
internal static class Sky {
 static readonly string[][] tones={
  new[]{"52458E","9E98DE","FFCEDD","7773BC","514987","F5E5FF"},
  new[]{"883E75","E88BA8","FFE6CA","BD698F","764569","FFE5DB"},
  new[]{"155569","4DA6B7","F1F8D2","5095A7","215670","D4FCF2"},
  new[]{"13142E","3A3A78","A992D9","464383","292752","C9C3FF"}
 };
 static readonly Geometry diamond=Geometry.Parse("M 0,-1 C .1,-.32 .22,-.12 .78,0 C .22,.12 .1,.32 0,1 C -.1,.32 -.22,.12 -.78,0 C -.22,-.12 -.1,-.32 0,-1 Z");
 public static readonly Brush Light=B("FFF8CF"),Gold=B("FFD889"),StarGlow=Glow("A0FFE5AC"),Pearl=B("FAF5FF");
 public static readonly Brush[] Haze={Glow("BAB7F5FF"),Glow("BEFFBADA")};
 static SolidColorBrush B(string hex){return Palette.Raw("#"+hex);}
 static RadialGradientBrush Glow(string hex){
  var b=new RadialGradientBrush(B(hex).Color,Color.FromArgb(0,255,248,252));b.Freeze();return b;
 }
 public static void Spark(DrawingContext dc,Point p,double r,Brush color){
  if(r<.1)return;
  dc.PushTransform(new MatrixTransform(r,0,0,r,p.X,p.Y));
  dc.DrawGeometry(color,null,diamond);dc.Pop();
 }
 static void Hang(DrawingContext dc,double x,double y,double r){
  var gold=new Pen(B("AAFFF0CE"),1);
  dc.DrawLine(gold,new Point(x,0),new Point(x,y-r));
  dc.DrawEllipse(Light,null,new Point(x,y*.47),1.8,1.8);
  dc.DrawEllipse(Light,null,new Point(x,y-r-4),2.5,2.5);
  dc.DrawEllipse(StarGlow,null,new Point(x,y),r*1.9,r*1.9);
  Spark(dc,new Point(x,y),r,Light);
 }
 internal static DrawingGroup Landscape(double w,double h,int theme){
  var scene=new DrawingGroup();
  using(var dc=scene.Open()){
   var t=tones[theme];var gradient=new LinearGradientBrush(B(t[0]).Color,B(t[3]).Color,90);
   gradient.GradientStops.Add(new GradientStop(B(t[1]).Color,.45));
   gradient.GradientStops.Add(new GradientStop(B(t[2]).Color,.73));
   dc.DrawRectangle(gradient,null,new Rect(0,0,w,h));
   var rand=new Random(819);
   var mist=Glow("48FFF4FF");
   dc.DrawEllipse(mist,null,new Point(.23*w,.2*h),.41*w,h*.56);
   dc.DrawEllipse(Glow("39FFC6BD"),null,new Point(.88*w,.45*h),.46*w,h*.52);
   var small=B("92FFFFFF");
   for(int k=0;k<164;k++){
    var a=new Point(rand.NextDouble()*w,rand.NextDouble()*h*.68);
    double radius=.38+rand.NextDouble();
    dc.DrawEllipse(k%3==0?Light:small,null,a,radius,radius);
    if(k%9==3)Spark(dc,a,3.7,Light);
   }
   double moon=Math.Min(h*.084,w*.045);
   var center=new Point(w*.5,h*.39);
   dc.DrawEllipse(StarGlow,null,center,moon*2.7,moon*2.7);
   var c=new CombinedGeometry(GeometryCombineMode.Exclude,new EllipseGeometry(center,moon,moon),
    new EllipseGeometry(center+new Vector(.37*moon,-.39*moon),.95*moon,.95*moon));
   dc.DrawGeometry(B("F4FFF3CC"),null,c);
   Spark(dc,center+new Vector(moon*.38,-moon*.28),moon*.27,Light);
   dc.DrawEllipse(null,new Pen(B("55FFF1B3"),1),center,moon*1.33,moon*1.33);
   dc.DrawEllipse(null,new Pen(B("35FFFFEE"),1),center,moon*1.51,moon*1.51);
   dc.PushTransform(new ScaleTransform(w/1000,h/560));
   var rope=new Pen(B("80FFE7B5"),1);
   dc.DrawGeometry(null,rope,Geometry.Parse("M -5,34 Q 100,147 235,-5 M 765,-5 Q 905,147 1005,34 M 337,-5 Q 500,102 663,-5"));
   dc.DrawGeometry(null,new Pen(B("66F1E8FF"),1),Geometry.Parse("M -5,28 Q 75,152 255,-8 M 745,-8 Q 925,152 1005,28"));
   Hang(dc,44,143,10);Hang(dc,108,104,6);Hang(dc,155,55,4);
   Hang(dc,500,68,8);Hang(dc,957,144,10);Hang(dc,892,104,6);Hang(dc,845,55,4);
   // Distant mist, folded mountain silhouettes and a moonlit lake.
   dc.DrawGeometry(B("48FFF5F1"),null,Geometry.Parse("M0,275 Q12,273 41,287 Q92,266 120,306 Q163,285 187,316 Q260,287 353,332 L0,351 Z M1000,230 Q953,210 926,245 Q870,231 843,270 Q815,252 758,293 L1000,319Z"));
   dc.DrawGeometry(B("69"+t[3]),null,Geometry.Parse("M0,348 L80,329 125,356 210,313 308,346 364,328 449,374 506,351 561,375 618,312 711,333 822,304 884,349 934,319 1000,327 V487 H0Z"));
   dc.DrawGeometry(B("BF"+t[3]),null,Geometry.Parse("M0,354 L61,364 105,341 157,388 239,358 328,379 370,367 490,411 555,394 636,348 763,381 848,363 926,378 1000,329 V468 H0Z"));
   dc.DrawGeometry(B(t[4]),null,Geometry.Parse("M0,374 L32,381 63,375 151,419 237,393 356,423 415,418 508,437 634,406 729,428 847,389 904,414 955,381 1000,371 V485 H0Z"));
   var lake=new LinearGradientBrush(B(t[3]).Color,B(t[4]).Color,90);
   dc.DrawRectangle(lake,null,new Rect(0,442,1000,118));
   dc.DrawEllipse(Glow("93FFF1D4"),null,new Point(500,441),131,143);
   var ripple=new Pen(B("81FFE9D2"),1.1);var pale=new Pen(B("4DEDEEFF"),.9);
   for(int i=0;i<120;i++){
    double d=rand.NextDouble(),x=i%3==0?500+(rand.NextDouble()-.5)*(48+98*d):rand.NextDouble()*1000;
    double y=443+d*118;
    dc.DrawLine(i%3==0?ripple:pale,new Point(x,y),new Point(x+rand.NextDouble()*34,y));
   }
   dc.Pop();
  }
  scene.Freeze();return scene;
 }
}
#endif
