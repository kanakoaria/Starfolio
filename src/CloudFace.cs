#if !V031
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// The two small clouds are vector controls. The user's original portrait bitmaps are never modified.
public enum Mood { Ready, Focus, Relay, Tired, Rest, Unknown, Checking }
public static class CloudFace {
 public static readonly string[] Names={"就绪","专注","待接力","疲惫","休息","待确认","查询中"};
 static readonly ImageSource[,] cache=new ImageSource[2,7];
 static Brush Paint(string value){return Palette.Raw(value);}
 static Pen Line(Brush color,double width){
  return new Pen(color,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
 }
 static Geometry G(string path){return Geometry.Parse(path);}
 static ImageSource Draw(int role,Mood state){
  var shape=new DrawingGroup();
  var edge=Paint(role==0?"#36346F":"#712F67");
  var eye=Paint(role==0?"#323466":"#67285D");
  var shine=Paint("#FFFEFF");
  var tail=Paint(role==0?"#8DABFC":"#F998C9");
  var fill=new LinearGradientBrush(Colors.White,((SolidColorBrush)tail).Color,90);
  fill.GradientStops.Add(new GradientStop(role==0?System.Windows.Media.Color.FromRgb(220,234,255):System.Windows.Media.Color.FromRgb(255,224,243),.56));
  var cloud=G("M 15,67 C 1,60 5,37 22,36 C 23,21 37,14 49,20 C 59,5 82,9 87,26 C 102,24 111,39 107,50 C 124,67 104,85 89,80 C 84,95 64,94 57,87 C 44,96 28,91 26,82 C 14,83 8,75 15,67 Z");
  using(var d=shape.Open()){
   d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,120,98));
   d.DrawGeometry(shine,Line(shine,9),cloud);
   d.DrawGeometry(fill,Line(edge,3.8),cloud);
   d.DrawGeometry(null,Line(shine,4),G("M 31,33 Q 36,25 44,27 M 56,23 Q 64,15 74,21"));
   if(role==0){
    d.DrawGeometry(Paint("#8C83F8"),Line(edge,2.2),G("M 30,10 C 17,28 40,34 46,21 C 44,37 22,40 17,26 C 14,18 19,11 30,10 Z"));
   }else{
    d.DrawGeometry(Paint("#FFCD71"),Line(edge,2.3),G("M 93,9 Q 95,21 106,23 Q 95,25 93,36 Q 90,25 80,23 Q 90,21 93,9 Z"));
   }
   d.DrawEllipse(Paint("#F9A0B8"),null,new Point(29,65),9,4);
   d.DrawEllipse(Paint("#F9A0B8"),null,new Point(91,65),9,4);
   var stroke=Line(eye,5.1);
   switch(state){
    case Mood.Focus:
     d.DrawGeometry(null,stroke,G("M 34,43 L 49,48 M 71,48 L 86,43 M 54,70 Q 60,65 66,70"));
     foreach(int x in new[]{42,78})d.DrawEllipse(eye,null,new Point(x,54),5,7);
     break;
    case Mood.Rest:
     d.DrawGeometry(null,stroke,G("M 30,51 Q 41,63 51,51 M 69,51 Q 79,63 90,51"));
     d.DrawEllipse(eye,null,new Point(60,68),4,3.5);
     d.DrawGeometry(null,Line(shine,8),G("M 4,37 H 17 L 6,48 H 18 M 4,12 H 14 L 4,21 H 14"));
     d.DrawGeometry(null,Line(edge,3.4),G("M 4,37 H 17 L 6,48 H 18 M 4,12 H 14 L 4,21 H 14"));
     break;
    case Mood.Tired:
     d.DrawGeometry(null,stroke,G("M 33,46 L 48,53 L 33,58 M 87,46 L 72,53 L 87,58 M 53,71 Q 60,62 67,71"));
     d.DrawGeometry(Paint("#79D9FF"),Line(edge,2.6),G("M 104,34 Q 88,54 104,56 Q 118,54 104,34 Z"));
     break;
    case Mood.Relay:
     d.DrawGeometry(null,stroke,G("M 34,47 L 48,53 L 34,59 M 53,66 Q 60,76 67,66"));
     d.DrawEllipse(eye,null,new Point(78,53),7,10);
     d.DrawEllipse(shine,null,new Point(80,49),2.8,3);
     d.DrawGeometry(Paint("#FFD46B"),Line(edge,2),G("M 11,19 L 14,28 L 23,31 L 14,34 L 11,43 L 8,34 L 0,31 L 8,28 Z"));
     break;
    case Mood.Unknown:
     d.DrawGeometry(null,Line(eye,3.4),G("M 34,41 L 44,36 M 76,43 L 86,46"));
     d.DrawEllipse(eye,null,new Point(41,53),6,8);
     d.DrawEllipse(eye,null,new Point(79,55),5,6);
     d.DrawEllipse(null,Line(eye,3.6),new Point(60,69),4.5,5);
     break;
    case Mood.Checking:
     foreach(int x in new[]{41,60,79})d.DrawEllipse(eye,null,new Point(x,56),4.6,5);
     break;
    default:
     if(role==0){
      foreach(int x in new[]{42,78}){
       d.DrawEllipse(eye,null,new Point(x,52),7.5,10.5);
       d.DrawEllipse(shine,null,new Point(x+2,48),3,3.5);
      }
      d.DrawGeometry(null,Line(eye,3.6),G("M 53,66 Q 60,74 67,66"));
     }else{
      d.DrawGeometry(null,stroke,G("M 31,55 Q 41,39 50,55 M 70,55 Q 79,39 89,55"));
      d.DrawGeometry(Paint("#FF739A"),Line(eye,3.4),G("M 50,62 Q 60,65 70,62 Q 60,87 50,62 Z"));
     }
     break;
   }
  }
  var image=new DrawingImage(shape);image.Freeze();return image;
 }
 public static ImageSource Art(int role,Mood mood){
  return cache[role,(int)mood]??(cache[role,(int)mood]=Draw(role,mood));
 }
}
#endif
