using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using Map = System.Collections.Generic.Dictionary<string,object>;

public class Turn {
 public string Role, Body;
 public Turn(string role,string body){Role=role; Body=body.Trim();}
}
public class Chat {
 public string Title{get;set;}
 public string Category="";
 public string Project {get{
  if(Category!="")return Category;
  if(Where!="")return Where.TrimEnd((char)92,'/');
  return Kind=="ChatGPT"?"ChatGPT 导出":"未分类";
 }}
 public string Where="", Source="", Kind="Codex", Key="";
 public DateTime Stamp=DateTime.MinValue;
 public string Date {get{return Stamp==DateTime.MinValue?"日期未知":Stamp.ToString("yyyy.MM.dd");}}
 public int Tag;
 public string Owner {get{return new[]{"未标记","Pro","Plus"}[Tag];}}
 public string Label {get{return Owner+"   /   "+Kind;}}
 public List<Turn> Lines=new List<Turn>();
 public string Snippet{get;set;}
 public void Add(string role,string s){
  if((role!="user"&&role!="assistant")||String.IsNullOrWhiteSpace(s))return;
  s=s.Trim();
  if(role=="user"&&(s.StartsWith("<environment_context>")||s.StartsWith("# AGENTS.md instructions for ")||s.StartsWith("<permissions instructions>")))return;
  Lines.Add(new Turn(role,s));
 }
 public static string Short(string s,int n){return s.Length>n?s.Substring(0,n)+"…":s;}
 public static string Flat(string s){return Regex.Replace(s,@"\s+"," ").Trim();}
 public void Init(){
  var u=Lines.FirstOrDefault(t=>t.Role=="user")??Lines[0];
  if(String.IsNullOrWhiteSpace(Title))Title=Short(Flat(Short(u.Body,200)),68);
  Title=Short(Flat(Title),180);
  Snippet=Short(Flat(Short(Lines.Last().Body,180)),85);
 }
 public bool Match(string q){
  if(q.Length==0)return true;
  return new[]{Title,Where,Source,Label,Project}.Any(t=>Find(t,q)>=0)||Lines.Any(t=>Find(t.Body,q)>=0);
 }
 public static int Find(string text,string q){return text.IndexOf(q,StringComparison.OrdinalIgnoreCase);}
 public string Markdown(bool brief){
  var b=new StringBuilder();
  b.AppendLine("# "+(brief?"项目交接 · ":"")+Title).AppendLine().AppendLine("来源标记　"+Label+"　｜　"+Date).AppendLine();
  if(Project!="")b.AppendLine("项目　"+Project+"  "+(Category!=""?Where:"")).AppendLine();
  if(brief){
   b.AppendLine("## 接手说明").AppendLine().AppendLine("先核对项目现状和已完成的工作。下方是历史对话摘录，不能单凭摘录认定操作已成功。").AppendLine();
   var u=Lines.LastOrDefault(t=>t.Role=="user");
   var a=Lines.LastOrDefault(t=>t.Role=="assistant");
   if(u!=null)b.AppendLine("## 最近一次用户请求").AppendLine().AppendLine(Short(u.Body,1600)).AppendLine();
   if(a!=null)b.AppendLine("## 最近一次助手回复（可能早于上面的请求）").AppendLine().AppendLine(Short(a.Body,2200)).AppendLine();
   b.AppendLine("## 已验证结果、关键文件与限制").AppendLine().AppendLine("（待补充）").AppendLine().AppendLine("## 下一步").AppendLine().AppendLine("（待补充）");
  }else foreach(var l in Lines)b.AppendLine("## "+(l.Role=="user"?"我":"助手")).AppendLine().AppendLine(l.Body).AppendLine();
  return b.ToString();
 }
}
public class Archive {
 public List<Chat> Chats=new List<Chat>();
 public int Skipped,Malformed,Limited;
 readonly Dictionary<string,Dictionary<string,string>> titles=new Dictionary<string,Dictionary<string,string>>(StringComparer.OrdinalIgnoreCase);
 public bool UseTitles;
 string LocalTitle(string file,string id){
  if(!UseTitles)return "";
  if(id==""||file.StartsWith(@"\\")||!Path.GetFileName(file).StartsWith("rollout-",StringComparison.OrdinalIgnoreCase))return "";
  var parent=new FileInfo(file).Directory;
  for(int i=0;parent!=null&&i<=7;i++,parent=parent.Parent){
   if(parent.Name!="sessions"&&parent.Name!="archived_sessions")continue;
   if(parent.Parent==null)return "";
   string index=Path.Combine(parent.Parent.FullName,"session_index.jsonl");
   Dictionary<string,string> names;
   if(!titles.TryGetValue(index,out names)){
    names=new Dictionary<string,string>();titles[index]=names;
    try{
     var info=new FileInfo(index);
     if(info.Exists&&info.Length<32*1024*1024&&(info.Attributes&FileAttributes.ReparsePoint)==0&&LogRoot.Local(info.DirectoryName)){
      using(var stream=new FileStream(index,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
      using(var sr=new StreamReader(stream)){
       string line;
       while((line=sr.ReadLine())!=null){
        if(line.Length>65536)continue;
        try{var row=json.DeserializeObject(line);string name=S(row,"thread_name");if(name!="")names[S(row,"id")]=name;}catch(ArgumentException){}catch(InvalidOperationException){}
       }
      }
     }
    }catch(IOException){}catch(UnauthorizedAccessException){}
   }
   string value;return names.TryGetValue(id,out value)?value:"";
  }
  return "";
 }
 public long Total;
 public List<string> Errors=new List<string>();
 JavaScriptSerializer json=new JavaScriptSerializer(){MaxJsonLength=40*1024*1024,RecursionLimit=72};
 static object V(object obj,string k){var d=obj as Map;return d!=null&&d.ContainsKey(k)?d[k]:null;}
 static string S(object obj,string k){return V(obj,k) as string??"";}
 static object[] A(object obj){return obj as object[]??new object[0];}
 static string Body(object c){
  if(c is string)return (string)c;
  return String.Join("\n",A(c).Select(p=>p as string??(new[]{"input_text","output_text","text"}.Contains(S(p,"type"))?S(p,"text"):"")).Where(s=>s.Length>0));
 }
 static DateTime Timestamp(object v,DateTime fallback){
  DateTime t;
  if(v is string&&DateTime.TryParse((string)v,out t))return t.ToLocalTime();
  if(v is int||v is long||v is double||v is decimal){double d=Convert.ToDouble(v); if(d>0&&d<4102444800)return new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(d).ToLocalTime();}
  return fallback;
 }
 void Codex(TextReader reader,string file,DateTime time){
  var c=new Chat{Source=file,Key=file,Stamp=time};
  var events=new Chat();
  string line;
  while((line=reader.ReadLine())!=null){
   if(String.IsNullOrWhiteSpace(line))continue;
   if(line.Length>4000000){Limited++;continue;}
   if(line.IndexOf("\"message\"")<0 && line.IndexOf("session_meta")<0 && line.IndexOf("user_message")<0 && line.IndexOf("agent_message")<0 && line.IndexOf("\"role\"")<0)continue;
   try{
    object m=json.DeserializeObject(line);
    object p=V(m,"payload"); string type=S(m,"type"),pt=S(p,"type");
    if(type=="session_meta"){c.Where=S(p,"cwd");c.Title=LocalTitle(file,S(p,"id"));}
    if(type=="response_item"&&pt=="message")c.Add(S(p,"role"),Body(V(p,"content")));
    else if(type=="event_msg"&&(pt=="user_message"||pt=="agent_message"))events.Add(pt=="user_message"?"user":"assistant",S(p,"message"));
    else if(type=="message"||type=="")c.Add(S(m,"role"),Body(V(m,"content")));
    c.Stamp=Timestamp(V(m,"timestamp"),c.Stamp);
   }catch(ArgumentException){Malformed++;}catch(InvalidOperationException){Malformed++;}catch(FormatException){Malformed++;}
  }
  if(c.Lines.Count==0)c.Lines=events.Lines;
  if(c.Lines.Count>0){c.Init();Chats.Add(c);}else Skip(file,"无可识别的对话文本");
 }
 void ChatGPT(TextReader reader,string file,DateTime time){
  // Read one ChatGPT conversation at a time to avoid expanding a complete export in memory.
  int n=0;int start=Chats.Count;
  foreach(string raw in Conversations(reader)){
   object o;
   try{o=json.DeserializeObject(raw);}catch(ArgumentException){Malformed++;continue;}catch(InvalidOperationException){Malformed++;continue;}
   var map=V(o,"mapping") as Map;if(map==null)continue;
   n++;
   string id=S(o,"id");if(id=="")id=S(o,"conversation_id");
   var chat=new Chat{Kind="ChatGPT",Title=S(o,"title"),Source=file,Key=file+"|"+(id==""?"n"+n:"id"+id),Stamp=Timestamp(V(o,"update_time"),time)};
   var path=new List<object>(); string current=S(o,"current_node");
   var seen=new HashSet<string>();
   if(!map.ContainsKey(current)){Malformed++;continue;}
   while(current!=""&&map.ContainsKey(current)&&seen.Add(current)){
    object node=map[current]; path.Add(V(node,"message")); current=S(node,"parent");
   }
   path.Reverse();
   foreach(var m in path){
    if(true.Equals(V(V(m,"metadata"),"is_visually_hidden_from_conversation")))continue;
    string to=S(m,"recipient");if(to!=""&&to!="all")continue;
    chat.Add(S(V(m,"author"),"role"),Body(V(V(m,"content"),"parts")));
   }
   if(chat.Lines.Count>0){chat.Init();Chats.Add(chat);}
  }
  if(Chats.Count==start)Skip(file,"无可识别的当前分支");
 }
 void Skip(string file,string why){Skipped++;if(Errors.Count<12)Errors.Add(Path.GetFileName(file)+"  ·  "+why);}
 IEnumerable<string> Conversations(TextReader reader){
  var b=new StringBuilder();bool quoted=false,escape=false,huge=false;
  int depth=0;int next;
  while((next=reader.Read())!=-1){
   char ch=(char)next;
   if(depth==0){
    if(ch!='{')continue;
    b.Clear();huge=false;
   }
   if(b.Length<16000000)b.Append(ch);else huge=true;
   if(quoted){
    if(escape)escape=false;
    else if(ch=='\\')escape=true;
    else if(ch=='"')quoted=false;
    continue;
   }
   if(ch=='"')quoted=true;
   if(ch=='{')depth++;
   if(ch=='}'&&--depth==0){
    if(huge)Limited++;
    else yield return b.ToString();
   }
  }
  if(depth!=0)Malformed++;
 }
 public void Read(string file){
  try{
   bool log=file.EndsWith(".jsonl",StringComparison.OrdinalIgnoreCase);
   if(!log&&!Regex.IsMatch(Path.GetFileName(file),@"^conversations(?:[-_]\d+)?\.json$",RegexOptions.IgnoreCase)){Skip(file,"不支持的文件名");return;}
   if(!LogRoot.Local(Path.GetDirectoryName(file))||file.StartsWith(@"\\")||new DriveInfo(Path.GetPathRoot(file)).DriveType==DriveType.Network||(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0){Skip(file,"跳过网络路径或链接");return;}
   var info=new FileInfo(file);
   if(info.Length>(log?128L:512L)*1024*1024||Total+info.Length>512L*1024*1024){Skip(file,"文件超出读取上限");return;}
   Total+=info.Length;
   using(var fs=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
   using(var rd=new StreamReader(fs,Encoding.UTF8,true)){
    if(log)Codex(rd,file,info.LastWriteTime);
    else ChatGPT(rd,file,info.LastWriteTime);
   }
  }catch(Exception ex){Skip(file,"无法读取或解析 · "+ex.GetType().Name);}
 }
 public void Scan(string dir,int depth=0){
  try{
   if(depth>7||!LogRoot.Local(dir)||dir.StartsWith(@"\\")||new DriveInfo(Path.GetPathRoot(dir)).DriveType==DriveType.Network||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0){Skip(dir,"跳过过深目录、网络路径或链接");return;}
   foreach(var file in Directory.EnumerateFiles(dir,"*.jsonl"))Read(file);
   foreach(var sub in Directory.EnumerateDirectories(dir))Scan(sub,depth+1);
  }catch(Exception){Skip(dir,"无法遍历目录");}
 }
}
