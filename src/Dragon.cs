#if !V031
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;

// Source coordinates belong to the two embedded final drawings. No disk cache or writes to the assets.
internal sealed class Dragon {
 static readonly Lazy<Task<Dragon[]>> shared=new Lazy<Task<Dragon[]>>(()=>Task.Run(()=>new[]{new Dragon(0),new Dragon(1)}));
 public static Task<Dragon[]> Load(){return shared.Value;}
 internal readonly int Role,Width,Height;
 internal readonly Point Palm;
 readonly BitmapSource body,cloud;
 readonly Rect bounds,puff;
 readonly Wing[] wings;
 sealed class Wing {
  public BitmapSource Image;
  public Rect Crop;
  public Point Joint;
  public int[] Edge;
  // Only the outer membranes move. The root overlaps the sleeve to hide the hinge.
  public bool Contains(int x,int y,bool left){
   if(!Crop.Contains(x,y))return false;
   int n=2;
   while(n<Edge.Length-2&&y>Edge[n+1])n+=2;
   double split=Edge[n-2]+(Edge[n]-Edge[n-2])*(y-Edge[n-1])/(double)(Edge[n+1]-Edge[n-1]);
   return left?x<split:x>split;
  }
 }
 static Wing Membrane(int x,int y,int w,int h,int jx,int jy,params int[] border){
  return new Wing{Crop=new Rect(x,y,w,h),Joint=new Point(jx,jy),Edge=border};
 }
 Dragon(int role){
  Role=role;
  BitmapFrame frame;
  using(var input=typeof(Dragon).Assembly.GetManifestResourceStream(role==0?"ProBody.png":"PlusBody.png"))
   frame=BitmapFrame.Create(input,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
  Width=frame.PixelWidth;Height=frame.PixelHeight;
  if((role==0&&(Width!=809||Height!=1450))||(role==1&&(Width!=991||Height!=1587)))throw new InvalidOperationException("立绘尺寸与动作坐标不符。");
  bounds=new Rect(0,0,Width,Height);
  puff=role==0?new Rect(671,195,94,91):new Rect(107,134,129,148);
  Palm=role==0?new Point(717,240):new Point(173,226);
  wings=role==0?new[]{
   Membrane(31,512,204,312,196,565,150,512,152,524,191,540,201,552,197,600,182,638,158,662,152,700,90,795,83,824),
   Membrane(588,476,216,323,612,550,631,476,608,504,607,566,603,609,605,639,662,688,740,720,758,799)
  }:new[]{
   Membrane(14,590,270,312,230,693,224,590,219,641,244,673,222,707,201,742,190,797,141,818,66,902),
   Membrane(700,596,267,308,752,675,757,596,750,618,728,679,756,723,786,755,828,779,866,822,927,904)
  };
  int[] pixels=new int[Width*Height];
  var image=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);
  image.CopyPixels(pixels,Width*4,0);
  // Treat only white connected to the paper as background. Whites in the dress stay opaque.
  Paper(pixels);
  // Trim the printed motion ticks but leave the outline of each cloud intact.
  for(int y=236;y<321;y++)for(int x=0;x<Width;x++){
   if(Role==0?(x>632&&x<677&&y>250&&y<=320||x>=677&&x<683&&y>265&&y<302)
             :(x>221&&x<=270&&y>239&&y<304))pixels[y*Width+x]=0;
  }
  cloud=Part(pixels,puff);
  foreach(var wing in wings)wing.Image=Part(pixels,wing.Crop);
  for(int y=0;y<Height;y++)for(int x=0;x<Width;x++){
   int off=y*Width+x;
   if(pixels[off]==0)continue;
   int overlap=y<(role==0?620:737)?8:0;
   if(puff.Contains(x,y)||wings[0].Contains(x+overlap,y,true)||wings[1].Contains(x-overlap,y,false))pixels[off]=0;
  }
  body=Part(pixels,bounds);
 }
 void Paper(int[] p){
  var q=new int[p.Length];int end=0;
  Action<int> add=i=>{
   int c=p[i];
   if((c&255)<241||((c>>8)&255)<241||((c>>16)&255)<241)return;
   p[i]=0;q[end++]=i;
  };
  add(0);add(Width-1);add(p.Length-1);add(p.Length-Width);
  if(Role==0){
   foreach(var pt in new[]{new Point(165,522),new Point(184,507),new Point(173,529),new Point(190,516),new Point(203,503),new Point(611,431),new Point(581,1045),new Point(592,1010),new Point(589,418),new Point(192,419),new Point(267,232),new Point(536,195),new Point(551,273)})add((int)pt.Y*Width+(int)pt.X);
  }else{
   foreach(var pt in new[]{new Point(745,643),new Point(641,322),new Point(451,491),new Point(698,632),new Point(233,435),new Point(366,293),new Point(376,333),new Point(660,186)})add((int)pt.Y*Width+(int)pt.X);
  }
  for(int i=0;i<end;i++){
   int a=q[i];
   if(a%Width!=0)add(a-1);
   if((a+1)%Width!=0)add(a+1);
   if(a>=Width)add(a-Width);
   if(a+Width<p.Length)add(a+Width);
  }
  for(int i=Width;i<p.Length-Width;i++){
   int c=p[i];
   if(c==0||(p[i-1]!=0&&p[i+1]!=0&&p[i-Width]!=0&&p[i+Width]!=0))continue;
   int b=c&255,g=(c>>8)&255,r=(c>>16)&255;
   int paper=Math.Max(0,Math.Min(b,Math.Min(g,r))-42);
   p[i]=((255-paper)<<24)|((r-paper)<<16)|((g-paper)<<8)|(b-paper);
  }
 }
 BitmapSource Part(int[] p,Rect area){
  int w=(int)area.Width,h=(int)area.Height;
  var region=new int[w*h];
  for(int y=0;y<h;y++)for(int x=0;x<w;x++){
   int sx=(int)area.X+x,sy=(int)area.Y+y;
   if(area==wings[0].Crop&&!wings[0].Contains(sx,sy,true)||area==wings[1].Crop&&!wings[1].Contains(sx,sy,false))continue;
   region[y*w+x]=p[sy*Width+sx];
  }
  var result=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,region,w*4);result.Freeze();return result;
 }
 static readonly Brush skin=Palette.Raw("#FBE6E5"),lash=Palette.Raw("#643953"),flush=Palette.Raw("#65F08093");
 static void Eyelid(DrawingContext dc,double x,double y,double size,double angle,double close){
  if(close<=0)return;
  dc.PushTransform(new RotateTransform(angle,x,y));
  var r=new Rect(x-size*.53,y-size*.32,size*1.06,size*.68);
  double edge=r.Y+close*r.Height;
  var lid=new StreamGeometry();
  using(var p=lid.Open()){
   p.BeginFigure(new Point(r.Left,edge-size*.13),true,true);
   p.LineTo(new Point(r.Left+size*.04,r.Top),false,false);
   p.LineTo(r.TopRight,false,false);
   p.LineTo(new Point(r.Right,edge-size*.13),false,false);
   p.QuadraticBezierTo(new Point(x,edge+size*.06),new Point(r.Left,edge-size*.13),false,false);
  }
  dc.DrawGeometry(skin,null,lid);
  var line=new StreamGeometry();
  using(var p=line.Open()){
   p.BeginFigure(new Point(r.Left-size*.05,edge-size*.22),true,true);
   p.QuadraticBezierTo(new Point(x,edge+size*.02),new Point(r.Right,edge-size*.15),false,false);
   p.QuadraticBezierTo(new Point(x,edge+size*.16),new Point(r.Left-size*.05,edge-size*.22),false,false);
  }
  dc.DrawGeometry(lash,null,line);dc.Pop();
 }
 static double Blink(double t){
  return t<0||t>.21?0:Math.Min(1,Math.Min(t/.065,(.21-t)/.098));
 }
 internal void Draw(DrawingContext dc,double time,Vector offset,double greeting,double hover,bool live,bool sleeping){
  double phase=Role==0?0:2.2;
  double beat=Math.Sin(time*1.65+phase);
  for(int k=0;k<2;k++){
   var wing=wings[k];
   double angle=live?(.85*beat+hover*1.15+greeting*3.4)*(k==0?1:-1):0;
   dc.PushTransform(new RotateTransform(angle,wing.Joint.X,wing.Joint.Y));
   dc.DrawImage(wing.Image,wing.Crop);dc.Pop();
  }
  dc.DrawImage(body,bounds);
  double blink=0;
  if(live){
   double t=(time+phase)%(Role==0?5.3:4.25);
   blink=Math.Max(Blink(t-1.25),Role==1?Blink(t-1.56):0);
   if(sleeping)blink=Math.Max(blink,Math.Min(1,Math.Max(0,(beat+.28)*6)));
  }
  if(greeting>.01){
   dc.PushOpacity(greeting);
   dc.DrawEllipse(flush,null,Role==0?new Point(366,243):new Point(470,256),15,6);
   dc.DrawEllipse(flush,null,Role==0?new Point(427,225):new Point(547,225),15,6);
   dc.Pop();
  }
  if(Role==0){
   Eyelid(dc,356,225,36,-9,blink);Eyelid(dc,425,205,36,-15,blink);
  }else{
   Eyelid(dc,465,232,43,-18,Math.Max(blink,Math.Max(0,(greeting-.64)/.36)));
   Eyelid(dc,549,201,44,-16,blink);
  }
  dc.PushTransform(new TranslateTransform(offset.X,offset.Y));
  dc.PushTransform(new RotateTransform(live?beat*6-greeting*14:0,Palm.X,Palm.Y));
  dc.DrawImage(cloud,puff);dc.Pop();dc.Pop();
 }
}
#endif
