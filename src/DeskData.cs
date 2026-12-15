#if !V031
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;

public sealed class DeskTask {
 public string Id=Guid.NewGuid().ToString("N"),Title="";
 public int State;
 public long Updated;
 public static readonly string[] States={"待办","进行中","已完成"};
}
public sealed class DeskEvent {
 public long At;
 public string Text="";
}
public sealed class DeskProject {
 public string Root="";
 public List<DeskTask> Tasks=new List<DeskTask>();
 public List<DeskEvent> History=new List<DeskEvent>();
 public int LastRole;
 public string Label{get{return Path.GetFileName(Root);}}
 public int Done{get{return Tasks.Count(x=>x.State==2);}}
 public override string ToString(){return Label+"    ·    "+Root;}
 public void Note(string text){
  History.Insert(0,new DeskEvent{At=DateTime.UtcNow.Ticks,Text=text});
  if(History.Count>300)History.RemoveRange(300,History.Count-300);
 }
 public void Edit(string id,string title,int state){
  title=(title??"").Trim();
  if(title.Length==0||title.Length>140||title.Any(Char.IsControl)||state<0||state>2)
   throw new InvalidDataException("请输入 1 至 140 个字符的任务。");
  DeskTask item;
  if(id==null){
   if(Tasks.Count>=500)throw new IOException("这个工程已记录 500 项任务，请先整理已完成的任务。");
   item=new DeskTask();Tasks.Add(item);
  }else item=Tasks.Single(x=>x.Id==id);
  if(title==item.Title&&state==item.State)return;
  item.Title=title;item.State=state;item.Updated=DateTime.UtcNow.Ticks;
  Note(DeskTask.States[state]+" · "+title);
 }
 public void Remove(string id){
  var task=Tasks.Single(t=>t.Id==id);Tasks.Remove(task);Note("移除任务 · "+task.Title);
 }
}
public sealed class DeskBook {
 public List<DeskProject> Projects=new List<DeskProject>();
 public bool ToTray=true;
 public static string FileName{get{return Path.Combine(Vault.Root,"desk-v1.sf2");}}
 public DeskProject Find(string path){return Projects.FirstOrDefault(x=>String.Equals(x.Root,path,StringComparison.OrdinalIgnoreCase));}
 public DeskProject Keep(string root){
  var item=Find(root);
  if(item==null){
   if(Projects.Count>=100)throw new IOException("已收录 100 个项目，请先整理项目列表。");
   item=new DeskProject{Root=root};item.Note("加入工作台");
  }else Projects.Remove(item);
  Projects.Insert(0,item);return item;
 }
 public void Validate(){
  if(Projects==null||Projects.Count>100||Projects.Select(p=>p.Root).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=Projects.Count)throw new InvalidDataException("项目清单无效。");
  foreach(var p in Projects){
   if(p==null||String.IsNullOrWhiteSpace(p.Root)||p.Root.Length<4||p.Root[1]!=':'||p.Root[2]!='\\'||p.Root.Any(Char.IsControl)||p.LastRole<0||p.LastRole>2||
     p.Tasks==null||p.Tasks.Count>500||p.History==null||p.History.Count>300||p.Tasks.Select(x=>x.Id).Distinct().Count()!=p.Tasks.Count)
    throw new InvalidDataException("项目资料不完整。");
   foreach(var t in p.Tasks){
    Guid guid;
    if(t.State<0||t.State>2||String.IsNullOrWhiteSpace(t.Title)||t.Title.Length>140||!Guid.TryParseExact(t.Id,"N",out guid)||t.Updated<=0||t.Updated>DateTime.MaxValue.Ticks)
     throw new InvalidDataException("任务记录无效。");
   }
   if(p.History.Any(x=>x.At<=0||x.At>DateTime.MaxValue.Ticks||x.Text==null||x.Text.Length>300))throw new InvalidDataException("进度时间无效。");
  }
 }
 public DeskBook Copy(){var j=ProjectMemory.Json();return j.Deserialize<DeskBook>(j.Serialize(this));}
 public static DeskBook Read(string file){
  if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0||new FileInfo(file).Length>24*1024*1024)throw new InvalidDataException("工作台备份文件无效。");
  return Vault.Read(file,r=>{
   if(r.ReadString()!="SF-DESK-1")throw new InvalidDataException("备份版本不匹配。");
   var book=ProjectMemory.Json().Deserialize<DeskBook>(r.ReadString());book.Validate();return book;
  },true);
 }
 public void Save(string file,bool backup=false){
  Validate();
  if(backup){
   if(File.Exists(file)||!file.EndsWith(".sfw",StringComparison.OrdinalIgnoreCase))throw new IOException("请选择一个新的 .sfw 文件。");
  }else if(File.Exists(file))Read(file);
  string data=ProjectMemory.Json().Serialize(this);
  if(data.Length>12000000)throw new IOException("项目清单过大，请先整理任务。");
  Vault.Write(file,w=>{w.Write("SF-DESK-1");w.Write(data);},true,backup);
  if(backup&&ProjectMemory.Json().Serialize(Read(file))!=data)throw new IOException("备份回读校验失败。");
 }
 public int Merge(DeskBook other){
  other.Validate();int count=0;
  foreach(var p in other.Copy().Projects){
   var current=Find(p.Root);
   if(current==null){Projects.Add(p);count+=p.Tasks.Count;continue;}
   int before=current.Tasks.Count;
   foreach(var task in p.Tasks)if(current.Tasks.All(x=>x.Id!=task.Id))current.Tasks.Add(task);
   int extra=current.Tasks.Count-before;
   if(extra!=0){current.Note("从备份补回 "+extra+" 项任务");count+=extra;}
  }
  Validate();return count;
 }
}
#endif
