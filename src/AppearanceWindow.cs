#if !V031
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;

public partial class Starfolio {
 void ShowFontLicenses(Window owner){
  var d=Dialog("字体许可",690,520);d.Owner=owner;
  Palette.Apply(d,look.Theme);
  var box=new TextBox{IsReadOnly=true,IsUndoEnabled=false,TextWrapping=TextWrapping.Wrap,
    Padding=new Thickness(18),Background=Surface,Foreground=Swatch("Ink"),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  box.Text=DisplayType.License();
  box.ScrollToHome();d.Content=box;d.ShowDialog();
 }
 Window AppearanceWindow(){
  var d=Dialog("角色与主题",922,698);
  Appearance saved=look, draft=look.Copy();
  bool filling=false,applied=false;
  int sample=0;
  var shell=new DockPanel{Margin=new Thickness(24,18,24,19)};d.Content=shell;
  d.SetResourceReference(Control.BackgroundProperty,"sfCanvas");
  d.SetResourceReference(Control.ForegroundProperty,"sfInk");
  Func<string,double,string,TextBlock> text=(s,size,key)=>{
   var t=new TextBlock{Text=s,FontSize=size,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
   t.SetResourceReference(TextBlock.ForegroundProperty,"sf"+key);return t;
  };
  Func<string,string,Button> button=(key,label)=>new Button{Name=key,Content=label,Padding=new Thickness(12,8,12,8)};
  Func<string,TextBox> field=key=>{
   var box=new TextBox{Name=key,MaxLength=16,Padding=new Thickness(9,4,9,4),Height=33,VerticalContentAlignment=VerticalAlignment.Center};
   box.SetResourceReference(Control.BackgroundProperty,"sfSubtle");box.SetResourceReference(Control.ForegroundProperty,"sfInk");
   box.SetResourceReference(Control.BorderBrushProperty,"sfRule");box.SetResourceReference(TextBoxBase.CaretBrushProperty,"sfInk");return box;
  };
  Func<string,string,CheckBox> toggle=(key,label)=>{
   var b=new CheckBox{Name=key,Content=label,VerticalAlignment=VerticalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(20,0,0,0)};
   b.SetResourceReference(Control.ForegroundProperty,"sfInk");return b;
  };
  var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);shell.Children.Add(top);
  var title=new DockPanel{Margin=new Thickness(0,0,0,15)};top.Children.Add(title);
  var restore=button("DefaultStyle","恢复默认");DockPanel.SetDock(restore,Dock.Right);title.Children.Add(restore);
  var fontRow=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,18,0)};
  DockPanel.SetDock(fontRow,Dock.Right);title.Children.Add(fontRow);
  fontRow.Children.Add(text("标题与按钮",13,"Muted"));
  var fontChoices=new Button[DisplayType.Names.Length];
  for(int i=0;i<fontChoices.Length;i++){
   var b=button("DisplayFont"+i,DisplayType.Names[i]);fontChoices[i]=b;
   b.Margin=new Thickness(6,0,0,0);b.Padding=new Thickness(6,4,6,4);b.Width=i==DisplayType.Plain?64:98;b.Height=36;
   if(i!=DisplayType.Plain){
    b.FontFamily=DisplayType.Yozai;b.FontSize=19;TextOptions.SetTextFormattingMode(b,TextFormattingMode.Ideal);
    b.ToolTip=DisplayType.Qinggua!=null?"姐姐、标题和按钮使用悠哉，妹妹使用微加粗青呱。":"此版本未加载青呱，姐妹和标题均使用悠哉。";
   }else{b.FontFamily=DisplayType.Standard;b.FontSize=13;b.ToolTip="使用原来的界面字体";}
   fontRow.Children.Add(b);
  }
  var heading=DisplayType.Label("角色与主题",Swatch("Ink"));
  heading.SetResourceReference(TextBlock.ForegroundProperty,"sfInk");title.Children.Add(heading);
  var themes=new UniformGrid{Rows=1,Columns=4,Margin=new Thickness(-5,0,-5,0)};top.Children.Add(themes);
  var themeButtons=new Button[4];var selections=new TextBlock[4];
  for(int i=0;i<4;i++){
   var b=button("Theme"+i,"");themeButtons[i]=b;b.Margin=new Thickness(5,0,5,0);b.Height=71;
   b.Padding=new Thickness(7,8,7,8);
   var row=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};b.Content=row;
   var tile=new Grid{Width=65,Height=44,Margin=new Thickness(0,0,10,0)};
   tile.Children.Add(new Border{CornerRadius=new CornerRadius(6),Background=Palette.Pick(i,"Canvas"),BorderThickness=new Thickness(1),BorderBrush=Palette.Pick(i,"Rule")});
   tile.Children.Add(new Border{Width=17,HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new CornerRadius(6,0,0,6),Background=Palette.Pick(i,"Rail")});
   tile.Children.Add(new Border{Margin=new Thickness(23,7,8,28),CornerRadius=new CornerRadius(3),Background=Palette.Pick(i,"Accent")});
   tile.Children.Add(new Border{Margin=new Thickness(23,21,8,7),CornerRadius=new CornerRadius(3),Background=Palette.Pick(i,"SelectionEdge")});
   row.Children.Add(tile);
   var label=new TextBlock{Text=Palette.Names[i],FontSize=15,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center};
   row.Children.Add(label);
   var check=new TextBlock{Text="✓",FontSize=14,Width=20,TextAlignment=TextAlignment.Right,VerticalAlignment=VerticalAlignment.Center};selections[i]=check;row.Children.Add(check);
   themes.Children.Add(b);
  }
  var preview=new DockPanel{Margin=new Thickness(0,19,0,12)};top.Children.Add(preview);
  var previewTitle=text("表情预览",16,"Ink");previewTitle.FontWeight=FontWeights.SemiBold;previewTitle.Margin=new Thickness(0,0,15,0);preview.Children.Add(previewTitle);
  var tabs=new UniformGrid{Columns=CloudFace.Names.Length,Rows=1};preview.Children.Add(tabs);
  var moods=new Button[CloudFace.Names.Length];
  for(int i=0;i<moods.Length;i++){
   var b=button("Mood"+i,CloudFace.Names[i]);moods[i]=b;
   b.Margin=new Thickness(6,0,0,0);b.Padding=new Thickness(5,7,5,7);tabs.Children.Add(b);
  }
  var bottom=new StackPanel{Margin=new Thickness(0,14,0,0)};
  DockPanel.SetDock(bottom,Dock.Bottom);shell.Children.Add(bottom);
  var opts=new DockPanel();bottom.Children.Add(opts);
  var face=toggle("UseFaces","显示云朵表情");var line=toggle("UseLines","显示角色气泡");
  DockPanel.SetDock(line,Dock.Right);opts.Children.Add(line);DockPanel.SetDock(face,Dock.Right);opts.Children.Add(face);
  var motion=toggle("UseMotion","动态立绘");motion.ToolTip="启用姐妹庭院和双账号启动台里的立绘动画，遵循 Windows 动画设置。";
  DockPanel.SetDock(motion,Dock.Right);opts.Children.Add(motion);
  var address=field("Address");address.Width=125;address.Margin=new Thickness(11,0,10,0);
  opts.Children.Add(text("怎么称呼我",14,"Ink"));opts.Children.Add(address);opts.Children.Add(text("留空时不加称呼",12,"Muted"));
  var rule=new Border{Height=1,Margin=new Thickness(0,16,0,14)};rule.SetResourceReference(Border.BackgroundProperty,"sfRule");bottom.Children.Add(rule);
  var foot=new DockPanel();bottom.Children.Add(foot);
  var ok=button("ApplyStyle","保存设置");ok.Padding=new Thickness(23,9,23,9);ok.IsDefault=true;
  ok.SetResourceReference(Control.BackgroundProperty,"sfAccent");ok.Foreground=Brushes.White;
  var cancel=button("CancelStyle","取消");cancel.Margin=new Thickness(0,0,10,0);cancel.IsCancel=true;
  DockPanel.SetDock(ok,Dock.Right);foot.Children.Add(ok);DockPanel.SetDock(cancel,Dock.Right);foot.Children.Add(cancel);
  var license=button("FontLicenses","字体许可");license.Margin=new Thickness(0,0,10,0);
  license.Click+=(s,e)=>ShowFontLicenses(d);DockPanel.SetDock(license,Dock.Right);foot.Children.Add(license);
  var note=text(DisplayType.Qinggua!=null?"姐姐和标题用悠哉，妹妹用微加粗青呱。正文保持常规。":"此版本未加载青呱，妹妹暂用悠哉。正文保持常规。",12,"Muted");
  note.Margin=new Thickness(0,0,10,0);foot.Children.Add(note);
  var cards=new Grid();shell.Children.Add(cards);
  cards.ColumnDefinitions.Add(new ColumnDefinition());cards.ColumnDefinitions.Add(new ColumnDefinition());
  var names=new TextBox[2];var modes=new Button[2,3];var clouds=new Image[2];
  var quotes=new TextBlock[2];var titles=new TextBlock[2];
  var sampleCards=new Border[2];
  for(int i=0;i<2;i++){
   var stack=new DockPanel();
   var card=new Border{Padding=new Thickness(18,16,18,16),CornerRadius=new CornerRadius(15),Child=stack,
     Margin=new Thickness(i==0?0:7,0,i==0?7:0,0),BorderThickness=new Thickness(1)};
   card.SetResourceReference(Border.BackgroundProperty,"sfSheet");card.SetResourceReference(Border.BorderBrushProperty,"sfRule");
   Grid.SetColumn(card,i);cards.Children.Add(card);
   var info=new DockPanel{Margin=new Thickness(0,0,0,13)};
   DockPanel.SetDock(info,Dock.Top);stack.Children.Add(info);
   var portrait=new Border{Background=new ImageBrush(faces[i]){Stretch=Stretch.UniformToFill},CornerRadius=new CornerRadius(16),Height=78,Width=78,Margin=new Thickness(0,0,14,0)};
   RenderOptions.SetBitmapScalingMode(portrait,BitmapScalingMode.HighQuality);info.Children.Add(portrait);
   var fields=new StackPanel{VerticalAlignment=VerticalAlignment.Center};info.Children.Add(fields);
   var name=text(i==0?"PRO    /    姐姐的昵称":"PLUS    /    妹妹的昵称",13,i==0?"AccentText":"Rose");name.FontWeight=FontWeights.SemiBold;
   name.Margin=new Thickness(0,0,0,8);fields.Children.Add(name);
   fields.Children.Add(names[i]=field("Nick"+i));
   var mode=new UniformGrid{Columns=3,Rows=1,Margin=new Thickness(-3,0,-3,13)};
   DockPanel.SetDock(mode,Dock.Top);stack.Children.Add(mode);
   for(int j=0;j<3;j++){
    var option=button("Tone"+i+j,new[]{"从容","活泼","简洁"}[j]);modes[i,j]=option;
    option.Margin=new Thickness(3,0,3,0);option.Padding=new Thickness(5,7,5,7);mode.Children.Add(option);
   }
   var speech=new DockPanel{VerticalAlignment=VerticalAlignment.Center};
   var box=new Border{CornerRadius=new CornerRadius(12),Padding=new Thickness(13,5,13,5),Child=speech};
   sampleCards[i]=box;stack.Children.Add(box);
   var art=new Image{Width=76,Height=64,Margin=new Thickness(0,0,13,0),VerticalAlignment=VerticalAlignment.Center};clouds[i]=art;speech.Children.Add(art);
   var copy=new StackPanel{VerticalAlignment=VerticalAlignment.Center};speech.Children.Add(copy);
   var by=DisplayType.Role("",Swatch("Ink"),i);by.Caption.SetResourceReference(TextBlock.ForegroundProperty,i==0?"sfAccentText":"sfRose");
   by.Margin=new Thickness(0,0,0,5);titles[i]=by.Caption;copy.Children.Add(by);
   var saying=text("",13,"Ink");saying.LineHeight=20;quotes[i]=saying;copy.Children.Add(saying);
  }
  Action<Button,bool> select=(b,on)=>{
   b.Background=Palette.Pick(draft.Theme,on?"Accent":"Soft");
   b.Foreground=on?Brushes.White:Palette.Pick(draft.Theme,"AccentText");
  };
  Action paint=()=>{
   if(filling)return;
   draft.Motion=motion.IsChecked==true;draft.Faces=face.IsChecked==true;draft.Lines=line.IsChecked==true;draft.Address=address.Text.Trim();
   for(int i=0;i<2;i++)draft.Names[i]=String.IsNullOrWhiteSpace(names[i].Text)?(i==0?"白龙姐姐":"白龙妹妹"):names[i].Text.Trim();
   for(int i=0;i<4;i++){select(themeButtons[i],i==draft.Theme);selections[i].Visibility=i==draft.Theme?Visibility.Visible:Visibility.Hidden;}
   for(int i=0;i<fontChoices.Length;i++){
    select(fontChoices[i],i==draft.Lettering);
    System.Windows.Automation.AutomationProperties.SetItemStatus(fontChoices[i],i==draft.Lettering?"已选中":"");
   }
   for(int i=0;i<moods.Length;i++)select(moods[i],i==sample);
   for(int i=0;i<2;i++){
    for(int j=0;j<3;j++)select(modes[i,j],j==draft.Tones[i]);
    clouds[i].Source=CloudFace.Art(i,(Mood)sample);
    clouds[i].Visibility=draft.Faces?Visibility.Visible:Visibility.Collapsed;
    titles[i].Text=draft.Names[i]+"    ·    "+CloudFace.Names[sample];
    quotes[i].Text=draft.Lines?RoleLine(draft,i,(Mood)sample,Here.Pending[i],false):"角色气泡已关闭，额度提醒仍会显示。";
    sampleCards[i].Background=Palette.Pick(draft.Theme,i==0?"Soft":"Subtle");
   }
  };
  Action fill=()=>{
   filling=true;
   motion.IsChecked=draft.Motion;address.Text=draft.Address;face.IsChecked=draft.Faces;line.IsChecked=draft.Lines;
   for(int i=0;i<2;i++)names[i].Text=draft.Names[i];
   filling=false;
   Palette.Apply(d,draft.Theme);DisplayType.Apply(d,draft.Lettering);paint();
  };
  for(int i=0;i<fontChoices.Length;i++){
   int id=i; fontChoices[i].Click+=(s,e)=>{
    draft.Lettering=id;DisplayType.Apply(d,id);DisplayType.Apply(w,id);paint();
   };
  }
  for(int i=0;i<4;i++){
   int id=i;themeButtons[i].Click+=(s,e)=>{
    draft.Theme=id;Palette.Apply(d,id);paint();
    var previewLook=saved.Copy();previewLook.Theme=id;previewLook.Lettering=draft.Lettering;ApplyAppearance(previewLook);
   };
  }
  for(int i=0;i<moods.Length;i++){int id=i;moods[i].Click+=(s,e)=>{sample=id;paint();};}
  for(int i=0;i<2;i++){
   int id=i;names[i].TextChanged+=(s,e)=>paint();
   for(int j=0;j<3;j++){int tone=j;modes[i,j].Click+=(s,e)=>{draft.Tones[id]=tone;paint();};}
  }
  address.TextChanged+=(s,e)=>paint();
  foreach(var toggleBox in new[]{face,line,motion}){toggleBox.Checked+=(s,e)=>paint();toggleBox.Unchecked+=(s,e)=>paint();}
  restore.Click+=(s,e)=>{draft=new Appearance();sample=0;fill();ApplyAppearance(draft.Copy());};
  ok.Click+=(s,e)=>{
   try{
    if(styleReadError)throw new InvalidDataException("原设置无法解密，已保留原文件。");
    var next=draft.Copy();next.Write();ApplyAppearance(next);applied=true;d.Close();
   }catch(Exception ex){note.Text=ex.Message;note.Foreground=LabelBrush("#AE354E");}
  };
  cancel.Click+=(s,e)=>d.Close();
  d.Closed+=(s,e)=>{
   if(applied)return;
   if(!Object.ReferenceEquals(look,saved))ApplyAppearance(saved);
   else DisplayType.Apply(w,saved.Lettering);
  };
  fill();return d;
 }
}
#endif
