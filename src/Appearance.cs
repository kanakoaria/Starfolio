using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Globalization;

// Display preferences are independent of the launch profiles and encrypted conversation index.
public sealed class Appearance {
 public int Theme;
 public string Address="";
 public string[] Names={"白龙姐姐","白龙妹妹"};
 public int[] Tones={0,1};
 public bool Faces=true,Lines=true,Motion=true;
 public Appearance Copy(){
  return new Appearance{Theme=Theme,Address=Address,Names=(string[])Names.Clone(),Tones=(int[])Tones.Clone(),Faces=Faces,Lines=Lines,Motion=Motion};
 }
 public static string FileName{get{return Path.Combine(Vault.Root,"appearance.sf2");}}
 static string CheckName(string name,string fallback){
  name=(name??"").Trim();
  if(name=="")return fallback;
  if(new StringInfo(name).LengthInTextElements>8||name.Length>24||name.Any(c=>char.IsControl(c)||Char.GetUnicodeCategory(c)==UnicodeCategory.Format))
    throw new InvalidDataException("昵称和称呼请使用 1 至 8 个可见字符。");
  new UTF8Encoding(false,true).GetByteCount(name);
  return name;
 }
 public void Validate(){
  if(Theme<0||Theme>=Palette.Names.Length||Tones.Any(v=>v<0||v>2))throw new InvalidDataException("无法识别的主题或语气。");
  Names[0]=CheckName(Names[0],"白龙姐姐");Names[1]=CheckName(Names[1],"白龙妹妹");Address=CheckName(Address,"");
 }
 public static Appearance Read(){
  if(!File.Exists(FileName))return new Appearance();
  if((File.GetAttributes(FileName)&FileAttributes.ReparsePoint)!=0||new FileInfo(FileName).Length>8192)
    throw new InvalidDataException("设置文件异常。");
  return Vault.Read(FileName,r=>{
   if(r.ReadString()!="SF-STYLE-1")throw new InvalidDataException("未知的设置格式。");
   var a=new Appearance{Theme=r.ReadInt32(),Faces=r.ReadBoolean(),Lines=r.ReadBoolean(),Address=r.ReadString()};
   for(int k=0;k<2;k++){a.Names[k]=r.ReadString();a.Tones[k]=r.ReadInt32();}
   // v0.7 has no trailing option. Retain its format so the older reader still works.
   int motion=r.BaseStream.ReadByte();
   if(motion>1)throw new InvalidDataException("立绘选项无效。");
   a.Motion=motion!=0;
   a.Validate();return a;
  });
 }
 public void Write(){
  Validate();
  if(File.Exists(FileName))Read(); // Never overwrite unreadable preferences.
  Vault.Write(FileName,w=>{
   w.Write("SF-STYLE-1");w.Write(Theme);w.Write(Faces);w.Write(Lines);w.Write(Address);
   for(int k=0;k<2;k++){w.Write(Names[k]);w.Write(Tones[k]);}
   w.Write(Motion);
  });
 }
}

public static class Palette {
 public static readonly string[] Names={"紫藤","樱云","薄荷","月夜"};
 public static readonly string[] Keys={"Canvas","Sheet","Ink","Muted","Rule","Accent","AccentText","Soft","Subtle","Selection","SelectionEdge","Rail","Tile","Nav","NavSoft","NavInk","Find","Rose","Cool","Warm"};
 static readonly string[][] colors={
  "F7F7FC FFFFFF 262538 6C687F E4E2EF 6651BE 574293 EFEDFA F5F5FA F0EDFF C1B4F6 252239 39334F 6853B6 D3C5FF 33285D FFF0C9 AC4467 D3C5FF F7DEEE".Split(' '),
  "FFF7FA FFFFFF 392437 806377 F1DBE5 AE4678 983866 FCE7F1 FCF4F8 FDEBF3 F0A9C9 372236 52334C A84673 FBC7E2 622748 FFEFD1 A93862 E1D1FF FBC7E2".Split(' '),
  "F2FAF9 FFFFFF 18383B 536F75 D7E9E8 14716E 146762 DBF1ED EEF7F5 E2F5EE 80CCBC 172F36 264750 226C69 A4E5D8 134544 FEECC9 AC406D B4E8E6 F7DDEB".Split(' '),
  "191925 252537 F3F1FB B8B8D3 3C3B54 7253B8 CFB7FF 393452 302F44 41345A 967ACA 11111F 2A2942 59458C C6B8FE 322960 5C4024 FCA6CE C6B8FE F2C9E0".Split(' ')
 };
 public static SolidColorBrush Raw(string hex){
  var b=new SolidColorBrush((System.Windows.Media.Color)ColorConverter.ConvertFromString(hex));b.Freeze();return b;
 }
 public static Brush Pick(int theme,string key){
  return Raw("#"+colors[theme][Array.IndexOf(Keys,key)]);
 }
 public static void Apply(Window win,int theme){
  foreach(string key in Keys)win.Resources["sf"+key]=Pick(theme,key);
  win.Resources["sfWarning"]=Raw(theme==3?"#432F2F":"#FFF1DB");
  win.Resources["sfWarningEdge"]=Raw(theme==3?"#78503B":"#F5DBAC");
  win.Resources["sfWarningButton"]=Raw(theme==3?"#694235":"#FFE0A9");
  win.Resources["sfWarningInk"]=Raw(theme==3?"#FFD7A7":"#774213");
 }
}
public partial class Starfolio {
 Appearance look=new Appearance();
#if !V031
 bool styleReadError;
#endif
 Brush Swatch(string name){return (Brush)w.Resources["sf"+name];}
 Brush Surface{get{return Swatch("Sheet");}}
 string RoleName(int i){return (i==0?"Pro":"Plus")+"  ·  "+look.Names[i];}
 void ReadLook(){
#if !V031
  try{look=Appearance.Read();}catch{styleReadError=true;}
#endif
  Palette.Apply(w,look.Theme);
 }
 Brush ThemeColor(string c){
  // Dialog text, archive messages and the main-window XAML use the same palette.
  switch(c){
   case "#F6F6FC":return Swatch("Canvas");
   case "#F5F5FA":case "#F8F8FD":return Swatch("Subtle");
   case "#F0EEFD":case "#EDE9FB":return Swatch("Soft");
   case "#FFF0C9":return Swatch("Find");
   case "#6651BE":return Swatch("Accent");
   case "#6950AE":case "#4E388B":case "#4A3F74":case "#504674":case "#5F537E":return Swatch("AccentText");
   case "#79778B":case "#736F82":case "#66657F":case "#6D6680":case "#78738A":case "#706F80":case "#756E87":case "#76728D":return Swatch("Muted");
   case "#302B45":case "#37344A":case "#312947":case "#342A4F":case "#353448":case "#2D283A":case "#514973":case "#322F4C":
   case "#302C4B":case "#312F47":case "#413B56":case "#343045":case "#312F42":return Swatch("Ink");
  }
  return Palette.Raw(c);
 }
 Brush LabelBrush(string color){
  if(look.Theme==3){
   switch(color){
    case "#6544B0":case "#6445AE":case "#674AB6":case "#6346AC":case "#5D5386":return Swatch("AccentText");
    case "#AC4467":case "#B1486B":case "#A53D65":case "#AC3557":case "#AE354E":return Swatch("Rose");
    case "#397468":return Palette.Raw("#83DFCE");
   }
  }
  return ThemeColor(color);
 }
 void PaintFilters(){
  Btn("All").Background=Swatch(filter<0?"Nav":"Tile");
  Btn("Pro").Background=filter==1?Palette.Raw("#6348AA"):Swatch("Tile");
  Btn("Plus").Background=filter==2?Palette.Raw("#8F3B61"):Swatch("Tile");
 }
 void PaintNames(){
  Say("ProName",look.Names[0]);Say("PlusName",look.Names[1]);
  for(int i=0;i<2;i++){
   var b=Btn(i==0?"Pro":"Plus");
   b.ToolTip="只看 "+RoleName(i)+" 的对话";
   System.Windows.Automation.AutomationProperties.SetName(b,RoleName(i));
  }
  Say("Group",filter<0?"全部来源":RoleName(filter-1));
 }
}
