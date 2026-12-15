
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.IO.Compression;

public static class Vault {
 public static string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Starfolio","Dragons");
 public static string Index {get{return Path.Combine(Root,"library.sf2");}}
 static byte[] salt=Encoding.UTF8.GetBytes("Starfolio.archive.2");
 public static void Write(string path,Action<BinaryWriter> callback,bool checksum=false,bool createOnly=false){
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   byte[] cipher;
   using(var buffer=new MemoryStream()){
    using(var zip=new DeflateStream(buffer,CompressionMode.Compress,true))
    using(var stream=new BinaryWriter(zip,Encoding.UTF8)){callback(stream);}
    cipher=ProtectedData.Protect(buffer.ToArray(),salt,DataProtectionScope.CurrentUser);
   }
   using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    if(checksum)using(var hash=SHA256.Create())f.Write(hash.ComputeHash(cipher),0,32);
    f.Write(cipher,0,cipher.Length);f.Flush(true);
   }
   if(!createOnly&&File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 public static T Read<T>(string path,Func<BinaryReader,T> read,bool checksum=false){
  byte[] bytes=File.ReadAllBytes(path);
  if(checksum){
   using(var hash=SHA256.Create()){
    if(bytes.Length<33||!bytes.Take(32).SequenceEqual(hash.ComputeHash(bytes,32,bytes.Length-32)))throw new InvalidDataException("文件完整性校验未通过。");
   }
   var dataOnly=new byte[bytes.Length-32];Buffer.BlockCopy(bytes,32,dataOnly,0,dataOnly.Length);bytes=dataOnly;
  }
  byte[] data=ProtectedData.Unprotect(bytes,salt,DataProtectionScope.CurrentUser);
  using(var zip=new DeflateStream(new MemoryStream(data),CompressionMode.Decompress))
  using(var br=new BinaryReader(zip,Encoding.UTF8))return read(br);
 }
 public static void Save(List<Chat> entries){SaveAs(Index,entries);}
 public static void SaveAs(string path,List<Chat> entries){
  Write(path,w=>{
   w.Write("SF02");w.Write(entries.Count);
   foreach(var c in entries){
    w.Write(c.Title);w.Write(c.Key);w.Write(c.Source);w.Write(c.Where);w.Write(c.Category);w.Write(c.Kind);
    w.Write(c.Stamp.ToBinary());w.Write(c.Tag);w.Write(c.Lines.Count);
    foreach(var t in c.Lines){w.Write(t.Role);w.Write(t.Body);}
   }
  });
 }
 public static List<Chat> Load(){return LoadFrom(Index);}
 public static List<Chat> LoadFrom(string path){
  return Read(path,r=>{
   if(r.ReadString()!="SF02")throw new InvalidDataException();
   int count=r.ReadInt32();if(count<0||count>500000)throw new InvalidDataException();var list=new List<Chat>();
   for(int i=0;i<count;i++){
    var c=new Chat{Title=r.ReadString(),Key=r.ReadString(),Source=r.ReadString(),Where=r.ReadString(),Category=r.ReadString(),Kind=r.ReadString(),Stamp=DateTime.FromBinary(r.ReadInt64()),Tag=r.ReadInt32()};
    int n=r.ReadInt32();
    if(n<=0||n>1000000||c.Tag<0||c.Tag>2)throw new InvalidDataException();
    for(int j=0;j<n;j++)c.Lines.Add(new Turn(r.ReadString(),r.ReadString()));
    c.Init();list.Add(c);
   }
   return list;
  });
 }
}
public class LogRoot {
 public string Label,PathName;
 public int Owner;
 public static string Home(int owner){
  if(owner>0)return Path.Combine(Vault.Root,"profiles",owner==1?"Pro":"Plus","codex");
  return Environment.GetEnvironmentVariable("CODEX_HOME")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
 }
 public static IEnumerable<LogRoot> Locations(){
  var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  for(int i=3;i>=0;i--){
   string folder=i==3?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex"):Home(i);
   if(!System.IO.Path.IsPathRooted(folder)||folder.StartsWith(@"\\")||!paths.Add(folder))continue;
   foreach(var kind in new[]{"sessions","archived_sessions"})
    yield return new LogRoot{Label=new[]{"自定义目录","Pro 独立","Plus 独立","原生默认"}[i]+(kind=="sessions"?" · 活跃":" · 归档"),Owner=i==3?0:i,PathName=Path.Combine(folder,kind)};
  }
 }
 public static bool Local(string p){
  try{
   if(string.IsNullOrWhiteSpace(p)||p.StartsWith(@"\\")||!Path.IsPathRooted(p)||new DriveInfo(Path.GetPathRoot(p)).DriveType==DriveType.Network)return false;
   for(DirectoryInfo d=new DirectoryInfo(p);d!=null;d=d.Parent)
    if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)return false;
   return true;
  }catch{return false;}
 }
 public List<FileInfo> Files=new List<FileInfo>();public int Denied;
 public void Collect(string p,int level=0){
  try{
   if(level>7||!Local(p)){Denied++;return;}
   foreach(var f in new DirectoryInfo(p).EnumerateFiles("*.jsonl"))
    if((f.Attributes&FileAttributes.ReparsePoint)==0)Files.Add(f);
   foreach(var d in Directory.EnumerateDirectories(p))Collect(d,level+1);
  }catch{Denied++;}
 }
 public string Diagnose(HashSet<string> known){
  if(!Local(PathName))return "跳过网络路径或链接";
  if(!Directory.Exists(PathName))return "未发现目录或不可访问";
  Collect(PathName);
  var fresh=Files.Count(f=>!known.Contains(f.FullName));
  return Files.Count+" 个日志   /   "+fresh+" 个尚未收录   /   "+(Files.Sum(f=>(double)f.Length)/1048576).ToString("0.0")+" MB"+(Files.Any()?"   /   最近 "+Files.Max(f=>f.LastWriteTime).ToString("yyyy-MM-dd HH:mm"):"")+(Denied==0?"":"   /   跳过 "+Denied+" 目录");
 }
}
