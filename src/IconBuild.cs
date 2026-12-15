using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
internal static class IconBuild {
 [STAThread] static void Main(){
  var sizes=new[]{16,24,32,48,64,128,256};
  var pngs=new List<byte[]>();
  foreach(var size in sizes){
   var drawing=new DrawingVisual();
   using(var dc=drawing.RenderOpen()){
    double scale=size/64.0;
    dc.PushTransform(new ScaleTransform(scale,scale));
    dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(134,96,211),Color.FromRgb(59,42,108),55),null,new Rect(0,0,64,64),15,15);
    dc.DrawGeometry(Brushes.White,null,Geometry.Parse("M28,6 C30,24 34,30 51,33 C34,36 30,41 28,58 C25,41 21,36 5,33 C21,30 25,24 28,6Z"));
    dc.DrawGeometry(Brushes.MistyRose,null,Geometry.Parse("M49,5 Q50,14 58,16 Q50,17 49,26 Q47,17 39,16 Q47,14 49,5Z"));
    dc.DrawEllipse(Brushes.LightPink,null,new Point(48,49),3.7,3.7);dc.Pop();
   }
   var img=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);img.Render(drawing);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(img));
   using(var mem=new MemoryStream()){png.Save(mem);pngs.Add(mem.ToArray());}
  }
  using(var output=new BinaryWriter(File.Create(Path.Combine("obj","star.ico")))){
   output.Write((short)0);output.Write((short)1);output.Write((short)sizes.Length);
   int offset=6+sizes.Length*16;
   for(int i=0;i<sizes.Length;i++){
    output.Write((byte)sizes[i]);output.Write((byte)sizes[i]);output.Write((short)0);
    output.Write((short)1);output.Write((short)32);output.Write(pngs[i].Length);output.Write(offset);offset+=pngs[i].Length;
   }
   foreach(var image in pngs)output.Write(image);
  }
 }
}
