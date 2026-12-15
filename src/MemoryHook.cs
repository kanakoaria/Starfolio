#if !V031
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using Map=System.Collections.Generic.Dictionary<string,object>;

public static class MemoryHook {
 static string Field(Map data,string key){
  object x;return data.TryGetValue(key,out x)?x as string??"":"";
 }
 public static readonly string[] Events={"UserPromptSubmit","Stop","Interrupt"};
 public static string Handle(string id,int slot,string input){
  if(slot<0||slot>3||input.Length>4*1024*1024)return "{}";
  var json=ProjectMemory.Json();
  var d=json.Deserialize<Map>(input);if(d==null)return "{}";
  string evt=Field(d,"hook_event_name"),session=Field(d,"session_id"),turn=Field(d,"turn_id");
  if(!Events.Contains(evt)||Field(d,"agent_id")!=""||turn.Length==0||turn.Length>150||!Regex.IsMatch(session,@"\A[A-Za-z0-9_-]{12,100}\z"))return "{}";
  string link="codex://threads/"+session;
  // Check the thread before reading the project. Never open transcript_path or account databases.
  string linkPath=Path.Combine(ProjectMemory.Folder(id),"links.sf2");
  if(!File.Exists(linkPath)||(File.GetAttributes(linkPath)&FileAttributes.ReparsePoint)!=0)return "{}";
  bool match=Vault.Read(linkPath,r=>{
   if(r.ReadString()!="SFL1")return false;
   for(int i=0;i<slot;i++)r.ReadString();
   return r.ReadString()==link;
  });
  if(!match)return "{}";
  return ProjectMemory.Locked(id,()=>{
   var book=ProjectMemory.Load(id);
   if(book==null||!book.Readers[slot].Matches(link))return "{}";
   var relay=new Relay(book.Root);
   if(relay.Id!=id||relay.Links[slot]!=link)return "{}";
   string text=book.Apply(relay,slot,evt,turn,Field(d,"prompt"),Field(d,"last_assistant_message"));
   book.Save(id);
   return text==""?"{}":json.Serialize(new{hookSpecificOutput=new{hookEventName="UserPromptSubmit",additionalContext=text}});
  });
 }
#if MEMORY_HELPER
 // The helper runs without the WPF window. Strictly one JSON result, never a blocking decision.
 public static int Main(string[] args){
  string output="{}";
  try{
   var install=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
   if(install.Parent==null||install.Parent.Name!="memory-v05"||install.Parent.Parent==null||
      !Regex.IsMatch(install.Name,@"\A[A-F0-9]{16}\z"))throw new InvalidDataException();
   Vault.Root=install.Parent.Parent.FullName;
   int slot;
   if(args.Length==3&&args[0]=="--memory-v05"&&Int32.TryParse(args[2],out slot)){
    using(var stream=Console.OpenStandardInput())
    using(var reader=new StreamReader(stream,new UTF8Encoding(false,true))){
     var data=new StringBuilder();var buf=new char[8192];int n;
     while((n=reader.Read(buf,0,buf.Length))>0){
      data.Append(buf,0,n);
      if(data.Length>4*1024*1024)throw new InvalidDataException();
     }
     output=Handle(args[1],slot,data.ToString());
    }
   }
  }catch{
   output="{\"systemMessage\":\"Starfolio: memory unavailable. Check project and hook settings.\"}";
  }
  // ASCII JSON also survives code page conversions by Windows command shells.
  Console.WriteLine(Regex.Replace(output,@"[^\u0000-\u007f]",m=>"\\u"+((int)m.Value[0]).ToString("x4")));
  return 0;
 }
#endif
}

public static class MemorySetup {
 public static string Home(int slot){
  if(slot<2)return LogRoot.Home(slot+1);
#if TEST
  return Path.Combine(Vault.Root,"test-native");
#else
  return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
#endif
 }
 public static string Config(int slot){return Path.Combine(Home(slot),"hooks.json");}
 static string Digest(byte[] data){
  using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(data)).Replace("-","");
 }
 public static string InstallHelper(){
  byte[] bytes;
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Starfolio.Memory.exe")){
   if(s==null)throw new IOException("找不到内置的星笺记忆组件。");
   using(var buf=new MemoryStream()){s.CopyTo(buf);bytes=buf.ToArray();}
  }
  string key=Digest(bytes);
  var dir=Path.Combine(Vault.Root,"memory-v05",key.Substring(0,16));
  if(!LogRoot.Local(dir))throw new IOException("组件目录必须在本机。");
  Directory.CreateDirectory(dir);
  var path=Path.Combine(dir,"Starfolio.Memory.exe");
  if(!File.Exists(path)){
   using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes,0,bytes.Length);f.Flush(true);}
  }
  if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0||Digest(File.ReadAllBytes(path))!=key)throw new IOException("记忆组件校验未通过。");
  return path;
 }
 public static string Command(string helper,string id,int slot){
  if(!Regex.IsMatch(id,@"\A[A-F0-9]{24}\z")||slot<0||slot>3||
   !Regex.IsMatch(helper,@"\A[A-Za-z]:\\[\p{L}\p{M}\p{N}\-_. +\\()]+\\Starfolio\.Memory\.exe\z"))
   throw new IOException("记忆组件路径含有不支持的字符。");
  // Avoid an extra shell on ordinary installation paths.
  if(Regex.IsMatch(helper,@"\A[A-Za-z]:\\[A-Za-z0-9_.\\-]+\z"))return helper+" --memory-v05 "+id+" "+slot;
  // No project path, session ID or user-controlled message in the command.
  return "powershell.exe -NoLogo -NoProfile -NonInteractive -Command \"& '"+helper+"' --memory-v05 "+id+" "+slot+"\"";
 }
 static object[] ArrayValue(object value){
  if(!(value is object[]))throw new InvalidDataException("现有 Hooks 配置格式不符，已保留原文件。");
  return (object[])value;
 }
 static bool Owned(object group,string command){
  var g=group as Map;
  if(g==null||g.Count!=1||!g.ContainsKey("hooks")||command=="")return false;
  var a=ArrayValue(g["hooks"]);if(a.Length!=1)return false;
  var item=a[0] as Map;
  return item!=null&&item.ContainsKey("type")&&item.ContainsKey("command")&&
   (string)item["type"]=="command"&&(string)item["command"]==command;
 }
 static byte[] ReadConfig(string file){
  if(!LogRoot.Local(Path.GetDirectoryName(file)))throw new IOException("只支持本机配置目录。");
  if(!File.Exists(file))return null;
  var info=new FileInfo(file);
  if((info.Attributes&FileAttributes.ReparsePoint)!=0||info.Length>1024*1024)throw new IOException("现有 hooks.json 是链接或过大，未作更改。");
  return File.ReadAllBytes(file);
 }
 static void Put(string file,byte[] before,byte[] updated){
  Directory.CreateDirectory(Path.GetDirectoryName(file));
  string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(updated,0,updated.Length);f.Flush(true);}
   if(before==null)File.Move(tmp,file);
   else{
    var check=ReadConfig(file);
    if(check==null||!before.SequenceEqual(check))throw new IOException("配置刚发生变化，已停止写入。");
    File.Replace(tmp,file,null);
   }
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static Map Parse(byte[] input){
  if(input==null)return new Map();
  string text=new UTF8Encoding(false,true).GetString(input).TrimStart('\uFEFF');
  var parsed=ProjectMemory.Json().DeserializeObject(text) as Map;
  if(parsed==null)throw new InvalidDataException("现有配置不可读。");
  return parsed;
 }
 static byte[] EditConfig(byte[] input,string oldCommand,string command){
  var root=Parse(input);
  if(!root.ContainsKey("hooks"))root["hooks"]=new Map();
  var hooks=root["hooks"] as Map;
  if(hooks==null)throw new InvalidDataException("现有配置格式不符。");
  foreach(string name in MemoryHook.Events){
   var groups=hooks.ContainsKey(name)?ArrayValue(hooks[name]).ToList():new List<object>();
   groups.RemoveAll(g=>Owned(g,oldCommand)||Owned(g,command));
   if(command!=""){
    var handler=new Map{{"type","command"},{"command",command},{"timeout",name=="Interrupt"?3:10}};
    if(name=="UserPromptSubmit")handler.Add("additionalContextLimit",4500);
    groups.Add(new Map{{"hooks",new object[]{handler}}});
   }
   if(groups.Count==0)hooks.Remove(name);else hooks[name]=groups.ToArray();
  }
  return new UTF8Encoding(false).GetBytes(ProjectMemory.Json().Serialize(root));
 }
 public static void Set(Relay relay,int slot,bool enabled){
  ProjectMemory.Locked("Config",()=>ProjectMemory.Locked(relay.Id,()=>{
   var fresh=new Relay(relay.Root);string link=fresh.Links[slot];
   var book=ProjectMemory.Load(relay.Id)??new ProjectMemory{Root=fresh.Root};
   var r=book.Readers[slot];
   if(enabled){
    if(String.IsNullOrEmpty(link)||link!=relay.Links[slot])throw new IOException("请先为当前角色绑定专用的工程对话。");
    if(fresh.Links.Count(x=>x==link)>1)throw new IOException("同一条对话不能同时交给两个角色。");
    string parent=Path.GetDirectoryName(ProjectMemory.Folder(relay.Id));
    if(Directory.Exists(parent))foreach(var dir in Directory.EnumerateDirectories(parent)){
     string other=Path.GetFileName(dir);
     if(other==relay.Id||!Regex.IsMatch(other,@"\A[A-F0-9]{24}\z")||!LogRoot.Local(dir))continue;
     var record=ProjectMemory.Load(other);
     if(record!=null&&record.Readers.Any(c=>c.Matches(link)))throw new IOException("此对话已用于另一工程。请先停用原工程的自动记忆。");
    }
   }
   string path=Config(slot),helper=enabled?InstallHelper():"";
   string old=r.Helper==""?"":Command(r.Helper,relay.Id,slot);
   if(!enabled&&old=="")return 0;
   var before=ReadConfig(path);
   byte[] next=EditConfig(before,old,enabled?Command(helper,relay.Id,slot):"");
   if(before!=null)Vault.Write(Path.Combine(ProjectMemory.Folder(relay.Id),"hooks-before-"+slot+".sf2"),w=>{w.Write(before.Length);w.Write(before);});
   if(enabled){
    if(r.LastBinding!=ProjectMemory.Hash(link))r=book.Readers[slot]=new ReaderState();
    r.Binding=r.LastBinding=ProjectMemory.Hash(link);r.Helper=helper;
    book.Observe(fresh);book.ObserveFiles(0);
   }else{
    r.End();r.Binding="";r.Helper="";r.LastStart=0;
   }
   // The helper waits for this project's mutex until both files are in sync.
   Put(path,before,next);
   try{book.Save(relay.Id);}
   catch{
    Put(path,next,before??Encoding.UTF8.GetBytes("{\"hooks\":{}}"));throw;
   }
   return 0;
  }));
 }
}
#endif
