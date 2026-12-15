#if !V031
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

public sealed class QuotaWindow {
 public int Remaining, Minutes;
 public DateTime? ResetUtc;
 public string Name{
  get{
   if(Minutes==10080)return "周额度";
   if(Minutes==1440)return "日额度";
   if(Minutes<=0)return "额度";
   if(Minutes%1440==0)return (Minutes/1440)+" 天";
   if(Minutes%60==0)return (Minutes/60)+" 小时";
   return Minutes+" 分钟";
  }
 }
 public bool Expired(DateTime now){return ResetUtc.HasValue&&ResetUtc.Value<=now;}
 public string ResetText(DateTime now){
  if(!ResetUtc.HasValue)return "重置时间未知";
  if(Expired(now))return "等待更新";
  var local=ResetUtc.Value.ToLocalTime();
  var day=local.Date-now.ToLocalTime().Date;
  return day.Days==0?"今天 "+local.ToString("HH:mm"):day.Days==1?"明天 "+local.ToString("HH:mm"):local.ToString("MM/dd HH:mm");
 }
 public string Countdown(DateTime now){
  if(!ResetUtc.HasValue||Expired(now))return ResetText(now);
  var diff=ResetUtc.Value-now;
  if(diff.Days>0)return diff.Days+" 天 "+diff.Hours+" 小时后重置";
  if(diff.TotalMinutes<1)return "不到 1 分钟后重置";
  return (diff.Hours>0?diff.Hours+" 小时 ":"")+diff.Minutes+" 分钟后重置";
 }
 public int Level{get{return Remaining==0?3:Remaining<=5?2:Remaining<=20?1:0;}}
}
public sealed class QuotaReport {
 public int Owner;
 public string Error="",Tip="";
 public bool Blocked;
 internal string Account="",User="";
 public List<QuotaWindow> Windows=new List<QuotaWindow>();
 public static QuotaReport Problem(int n,string error,string tip){
  return new QuotaReport{Owner=n,Error=error,Tip=tip};
 }
 public QuotaWindow Weakest(DateTime now){
  return Windows.Where(x=>!x.Expired(now)).OrderBy(x=>x.Remaining).FirstOrDefault();
 }
 public bool Low(DateTime now){
  var w=Weakest(now);return Error==""&&(Blocked||(w!=null&&w.Level>0));
 }
 public bool Healthy(DateTime now){
  return Error==""&&!Blocked&&Windows.Count>0&&Windows.All(x=>!x.Expired(now)&&x.Level==0);
 }
 public string Warning(DateTime now){
  var w=Weakest(now);string role=Owner==1?"姐姐 Pro":"妹妹 Plus";
  if(Blocked&&(w==null||w.Remaining>0))return role+" 当前可用额度受限";
  string period=w.Name.EndsWith("额度")?w.Name:" "+w.Name+"额度";
  return role+" 的"+period+(w.Remaining==0?"已用尽":"只剩 "+w.Remaining+"%");
 }
 public static string Advice(QuotaReport a,QuotaReport b,DateTime now){
  bool first=a.Low(now),second=b.Low(now);
  if(!first&&!second)return "";
  if(first&&second)return "两个账号的额度都已偏低或受限。建议保存进度，查看各自的重置时间。";
  var low=first?a:b;var other=first?b:a;
  return low.Warning(now)+(other.Healthy(now)?"，建议切换到"+(first?"妹妹 Plus。":"姐姐 Pro。"):"。请先保存进度，核对另一账号的额度。");
 }
}
public sealed class QuotaAlerts {
 // One reminder per level and quota window. A failed refresh cannot rearm it.
 readonly Dictionary<string,int> delivered=new Dictionary<string,int>();
 public bool Advance(QuotaReport q,DateTime now){
  if(q.Error!="")return false;
  string prefix=q.Owner+"|"+q.User+"|"+q.Account+"|";
  bool alert=false;
  foreach(var w in q.Windows){
   if(w.Expired(now))continue;
   var key=prefix+w.Minutes+"|"+(w.ResetUtc.HasValue?w.ResetUtc.Value.Ticks:0);
   int prior;delivered.TryGetValue(key,out prior);
   if(w.Level==0){delivered.Remove(key);continue;}
   if(w.Level>prior){delivered[key]=w.Level;alert=true;}
  }
  string stop=prefix+"blocked";
  if(!q.Blocked)delivered.Remove(stop);
  else if(!delivered.ContainsKey(stop)){delivered[stop]=1;alert=true;}
  return alert;
 }
}
public static class QuotaSource {
 static readonly DateTime Epoch=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
 static object Field(Map o,string k){object v;return o!=null&&o.TryGetValue(k,out v)?v:null;}
 static string Text(Map o,string k){return Field(o,k) as string??"";}
 static Map Child(Map o,string k){return Field(o,k) as Map;}
 static long Number(Map o,string k,long fallback){
  object v=Field(o,k);return v is int||v is long?Convert.ToInt64(v):fallback;
 }
 static string Key(string value){return value==""?"":ProjectMemory.Hash(value);}
 static bool Expected(int n,string plan){
  return n==1?(plan=="pro"||plan=="prolite"||plan=="promax"):plan=="plus";
 }
 static QuotaReport WrongPlan(int n){
  return QuotaReport.Problem(n,"套餐与角色不符","请到双账号启动台核对登录及原版映射。");
 }
 static QuotaReport CheckAccount(int n,Map auth){
  var acct=Child(auth,"account");
  if(acct==null)return QuotaReport.Problem(n,"尚未登录","请在双账号启动台核对对应角色的登录。");
  if(Text(acct,"type")!="chatgpt")return QuotaReport.Problem(n,"需要 ChatGPT 登录","当前登录类型不提供订阅额度。");
  if(!Expected(n,Text(acct,"planType")))return WrongPlan(n);
  return null;
 }
 public static QuotaReport Parse(int owner,Map auth,Map result){
  var bad=CheckAccount(owner,auth);if(bad!=null)return bad;
  var bucket=Child(Child(result,"rateLimitsByLimitId"),"codex")??Child(result,"rateLimits");
  if(bucket==null||(Text(bucket,"limitId")!=""&&Text(bucket,"limitId")!="codex"))
   return QuotaReport.Problem(owner,"未提供 Codex 额度","请稍后刷新，或查看官方用量页。");
  var plan=Text(bucket,"planType");
  if(plan!=""&&plan!="unknown"&&!Expected(owner,plan))return WrongPlan(owner);
  var q=new QuotaReport{Owner=owner,Account=Key(Text(result,"accountId")),User=Key(Text(auth,"userId")),
   Blocked=false.Equals(Field(result,"ordinaryUsageAllowed"))||Text(bucket,"rateLimitReachedType")!=""||true.Equals(Field(bucket,"spendControlReached"))};
  foreach(string part in new[]{"primary","secondary"}){
   var w=Child(bucket,part);if(w==null)continue;
   long used=Number(w,"usedPercent",-1),mins=Number(w,"windowDurationMins",0),reset=Number(w,"resetsAt",0);
   if(used<0||used>100)return QuotaReport.Problem(owner,"返回的用量异常","等待下一次官方查询，未使用推算值。");
   var window=new QuotaWindow{Minutes=mins>0&&mins<1000000?(int)mins:0,Remaining=100-(int)used};
   if(reset>0&&reset<253402300799L)window.ResetUtc=Epoch.AddSeconds(reset);
   q.Windows.Add(window);
  }
  q.Windows.Sort((a,b)=>a.Minutes.CompareTo(b.Minutes));
  if(q.Windows.Count==0&&!q.Blocked)return QuotaReport.Problem(owner,"暂无额度数据","官方尚未返回用量周期。");
  return q;
 }
 public static QuotaReport[] Pair(QuotaReport a,QuotaReport b){
  if((a.Account!=""&&a.Account==b.Account)||(a.User!=""&&a.User==b.User)){
   string why="两个角色指向同一账号，请核对双账号启动台。";
   return new[]{QuotaReport.Problem(1,"账号重复",why),QuotaReport.Problem(2,"账号重复",why)};
  }
  return new[]{a,b};
 }
 public static ProcessStartInfo Plan(int owner,int native,string file){
  if(owner!=1&&owner!=2)throw new ArgumentOutOfRangeException();
  string home=MemorySetup.Home(Relay.Slot(owner,native));
  if(!LogRoot.Local(home)||!Directory.Exists(home))throw new DirectoryNotFoundException();
  var opt=new ProcessStartInfo(file,"app-server --listen stdio://"){
   UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(home),CreateNoWindow=true,
   RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8
  };
  Launch.ProfileEnvironment(opt,home,owner==native?null:Launch.Web(owner));
  return opt;
 }
 static Map Read(Process p,int id,Stopwatch clock,CancellationToken token){
  var js=new JavaScriptSerializer{MaxJsonLength=1024*1024,RecursionLimit=48};
  for(int i=0;i<150;i++){
   token.ThrowIfCancellationRequested();
   var ms=30000-(int)clock.ElapsedMilliseconds;
   if(ms<1)throw new TimeoutException();
   var read=p.StandardOutput.ReadLineAsync();
   if(!read.Wait(ms,token))throw new TimeoutException();
   var line=read.Result;if(line==null)throw new EndOfStreamException();
   var message=js.DeserializeObject(line) as Map;
   if(Number(message,"id",-1)!=id)continue;
   if(Field(message,"error")!=null)throw new IOException("Official query failed.");
   return Child(message,"result")??new Map();
  }
  throw new IOException("Too many events.");
 }
 public static QuotaReport ReadOne(int owner,int native,CancellationToken token){
  try{
   token.ThrowIfCancellationRequested();
   string file=Launch.Cli();
   if(file==null)return QuotaReport.Problem(owner,"未找到官方 CLI","请检查官方 Codex 是否安装或已更新。");
   var opt=Plan(owner,native,file);
   using(var p=new Process{StartInfo=opt}){
    var clock=Stopwatch.StartNew();
    p.Start();
    try{
     p.BeginErrorReadLine();
     p.StandardInput.WriteLine(@"{""id"":1,""method"":""initialize"",""params"":{""clientInfo"":{""name"":""starfolio"",""title"":""Starfolio"",""version"":""0.6.0""}}}");
     Read(p,1,clock,token);
     p.StandardInput.WriteLine(@"{""method"":""initialized"",""params"":{}}");
     p.StandardInput.WriteLine(@"{""id"":2,""method"":""account/read"",""params"":{""refreshToken"":false}}");
     var auth=Read(p,2,clock,token);
     var bad=CheckAccount(owner,auth);if(bad!=null)return bad;
     p.StandardInput.WriteLine(@"{""id"":3,""method"":""account/rateLimits/read"",""params"":{}}");
     return Parse(owner,auth,Read(p,3,clock,token));
    }finally{
     // End only this short-lived stdio child. Never touch desktop clients.
     try{p.StandardInput.Close();}catch{}
     try{if(!p.WaitForExit(1800))p.Kill();}catch{}
    }
   }
  }catch(OperationCanceledException){throw;}
  catch(DirectoryNotFoundException){return QuotaReport.Problem(owner,"尚未建立账号空间","请从双账号启动台打开并登录对应角色。");}
  catch(TimeoutException){return QuotaReport.Problem(owner,"额度查询超时","请检查网络，稍后会自动重试。");}
  catch{return QuotaReport.Problem(owner,"暂时无法刷新","请检查登录和网络，稍后会自动重试。");}
 }
 public static async Task<QuotaReport[]> ReadBoth(int native,CancellationToken token){
  var pair=await Task.WhenAll(Task.Run(()=>ReadOne(1,native,token),token),Task.Run(()=>ReadOne(2,native,token),token)).ConfigureAwait(false);
  return Pair(pair[0],pair[1]);
 }
}
#endif
