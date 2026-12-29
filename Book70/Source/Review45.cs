// 4.5 审听持久层。依赖 Handoff45 的原始 print 行和书房索引，不直接访问工作台配置。
// 路径用来定位，字节数与 UTC 写入时间用来判断是不是当初确认的版本，与 MCP 的定稿条件一致。
using System.IO;
using System.Text.RegularExpressions;
namespace Angel;
public sealed class ReviewDraft45 {
 public string Revision50 {get;set;}="";
 public string PathName {get;set;}="";
 public string Stamp {get;set;}="";
 public string Text {get;set;}="";
 public double Time {get;set;}
 public double Start {get;set;}
}
public sealed class ReviewVersion45 {
 public string Fingerprint50 {get;set;}="";
 public string Pcm50 {get;set;}="";
 public string Id {get;set;}=Guid.NewGuid().ToString("N");
 public string PathName {get;set;}="";
 public string Stamp {get;set;}="";
 public int Preferred {get;set;}
 public int Trials {get;set;}
}
public sealed partial class TrackFile {
 public List<ReviewDraft45> AudioDrafts45 {get;set;}=[];
 public List<ReviewVersion45> ReviewVersions45 {get;set;}=[];
 public Dictionary<string,string> OriginStamps45 {get;set;}=new(StringComparer.OrdinalIgnoreCase);
}
public partial class Study {
 static void NormalizeReview45(ShelfData book){
  book.Listening40??=new();book.Listening40.LocalDrafts45??=[];book.Listening40.LocalVotes45??=[];
  foreach(var x in book.Items){
   x.AudioDrafts45??=[];x.ReviewVersions45??=[];x.OriginStamps45??=new();
   x.ListenNotes??=[];x.Origins??=new();x.Approved??="";x.ApprovedStamp??="";x.Prints??=[];x.Bundle??=[];
   x.AudioDrafts45.RemoveAll(d=>d==null||string.IsNullOrEmpty(d.PathName)||string.IsNullOrEmpty(d.Text));
   x.ReviewVersions45.RemoveAll(v=>v==null||string.IsNullOrEmpty(v.Id)||string.IsNullOrEmpty(v.PathName));
   foreach(var n in x.ListenNotes){
    if(n.Done)n.Stage45="已完成";
    else if(n.Stage45 is not ("待处理" or "已修改" or "待复核"))n.Stage45="待处理";
   }
  }
 }
 // 迁移仅改变路径，不用新位置的时间戳替代旧指纹。否则碰巧同名的文件会被误认为已经确认。
 static void MapReview45(ShelfData book,Func<string,string> map){
  foreach(var d in book.Listening40?.LocalDrafts45??[])d.PathName=map(d.PathName);
  foreach(var v in book.Listening40?.LocalVotes45??[])v.PathName=map(v.PathName);
  foreach(var x in book.Items){
   foreach(var d in x.AudioDrafts45??[])d.PathName=map(d.PathName);
   foreach(var v in x.ReviewVersions45??[])v.PathName=map(v.PathName);
   var paths=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   foreach(var entry in x.OriginStamps45??new()){
    string key=map(entry.Key);if(!string.IsNullOrEmpty(key))paths[key]=entry.Value;
   }
   x.OriginStamps45=paths;
  }
 }
 static bool Online45(string path)=>!string.IsNullOrWhiteSpace(path)&&LocalPath(path)&&File.Exists(path);
 static string PrintStamp(string path){
  if(!Online45(path))return "";
  try{var f=new FileInfo(path);return f.Length+"@"+f.LastWriteTimeUtc.Ticks;}
  catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException){return "";}
 }
 static string FinalState45(TrackFile x){
  if(string.IsNullOrWhiteSpace(x?.Approved))return "none";
  if(!Online45(x.Approved))return "offline";
  string stamp=PrintStamp(x.Approved);
  if(stamp==""||string.IsNullOrWhiteSpace(x.ApprovedStamp))return "unverified";
  if(stamp!=x.ApprovedStamp)return "changed";
  var state=HashState50(x.Approved,x.ApprovedFingerprint50);
  return state=="legacy"?"unverified":state;
 }
 static string FinalTitle45(TrackFile x)=>FinalState45(x) switch{
  "current"=>"定稿有效","changed"=>"定稿已变化","offline"=>"定稿离线","unverified"=>"定稿未核实",_=>"尚未定稿"
 };
 // 2.3 生成的旧批注仅有 stamp，继续遵守旧回执协议。5.0 新记录还必须通过内容核验。
 static bool CurrentNote45(ListenNote n)=>n!=null&&!string.IsNullOrWhiteSpace(n.Stamp)&&PrintStamp(n.PathName)==n.Stamp&&
   HashState50(n.PathName,n.Fingerprint50) is "current" or "legacy";
 // 简单“完成”回写不能覆盖用户稍后重开、编辑、换版或改状态的决定。消费一次后换令牌防止迟到应答。
 static bool Receipt45(TrackFile x,string id,string token,bool done){
  if(string.IsNullOrWhiteSpace(id)||string.IsNullOrWhiteSpace(token))return false;
  var n=x.ListenNotes.FirstOrDefault(a=>a.Id==id&&a.Token==token);
  if(n==null||n.Done==done||!CurrentNote45(n))return false;
  SetStage45(n,done?"已完成":"待处理");return true;
 }
 static void SetStage45(ListenNote n,string stage){
  n.Done=stage=="已完成";n.Stage45=stage;n.Token=Guid.NewGuid().ToString("N");
 }
 static string HomeAudio(TrackFile x)=>AudioPath(x);
 string HomeListen45(TrackFile x){
  if(x==null)return "";
  string audio=HomeAudio(x);
  string text=x.Audio=="!"?"试听已停用":audio==""?"尚无试听":!Online45(audio)?"试听离线":Path.GetFileName(audio);
  var final=string.IsNullOrEmpty(x.Approved)?"":"    ·    "+FinalTitle45(x);
  int count=x.ListenNotes?.Count(n=>!n.Done)??0;
  return text+final+"    ·    "+count+" 条待听";
 }
 // 仅用于动态查询。显式指定的路径可以保持离线，便于重新定位，自动选择严格跳过分轨。
 static List<string> MixList45(TrackFile x,bool explore){
  if(x==null||string.IsNullOrWhiteSpace(x.FileName))return [];
  var rows=Exports45(x);
  var stems=rows.Where(r=>r.Kind=="stems").Select(r=>r.File)
    .Concat((x.Bundle??[]).Where(r=>r.Kind=="stems").Select(r=>r.File))
    .Concat(x.Stems50??[]).Concat(x.References50??[]).ToHashSet(StringComparer.OrdinalIgnoreCase);
  bool Accept(string p)=>!string.IsNullOrWhiteSpace(p)&&!stems.Contains(p)&&LocalPath(p)&&IsAudio(p);
  var list=new List<string>();
  var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  void Add(string path){if(Accept(path)&&used.Add(path))list.Add(path);}
  if(explore&&x.Audio!="!")Add(x.Audio);
  // 工作台按登记先后倒排，复制作业会改变 mtime，不能据此打乱 print 行的次序。
  foreach(var entry in rows.Where(e=>e.Kind=="mix"))Add(entry.File);
  foreach(var file in (x.Prints??[]).Concat((x.Bundle??[]).Where(p=>p.Kind=="mix").Select(p=>p.File)).Append(x.Approved))Add(file);
  if(!explore&&list.Any(Online45))return list;
  var dirs=new[]{x.Dir,Path.Combine(x.Dir,"Renders"),Path.Combine(x.Dir,"Render"),Path.Combine(x.Dir,"Mixdown")};
  foreach(var dir in dirs)foreach(var ext in audioTypes){
   string file=Path.Combine(dir,x.Title+ext);
   if(File.Exists(file))Add(file);
  }
  if(!explore)return list;
  // 文件名模糊匹配只出现在用户打开版本页时，不在首页逐个枚举工程目录。
  var pattern=new Regex("^"+Regex.Escape(x.Title)+@"(?: - (?:MIX|MASTER)(?:[ _-]*(?:v|rev)?[0-9]+(?:[._-][0-9]+)*)?)?$",
   RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
  foreach(var dir in dirs)try{
   if(!Directory.Exists(dir))continue;
   foreach(var f in Directory.EnumerateFiles(dir,x.Title+"*").Take(1024).Where(f=>IsAudio(f)&&pattern.IsMatch(Path.GetFileNameWithoutExtension(f)))
    .OrderByDescending(LastAudioTime45).Take(64))Add(f);
  }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException){}
  return list;
 }
 static DateTime LastAudioTime45(string path){
  try{return File.GetLastWriteTimeUtc(path);}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException){return default;}
 }
 static bool HasChangedOrigin45(TrackFile x,string path){
  var saved=x.OriginStamps45.FirstOrDefault(v=>eq(path,v.Key)).Value;
  var revision=x.OriginRevisions50.FirstOrDefault(v=>eq(path,v.Key)).Value;
  return !string.IsNullOrEmpty(saved)&&saved!=PrintStamp(path)||!string.IsNullOrEmpty(revision)&&revision!=Revision50(path);
 }
 static double PrintStart45(TrackFile x,string path){
  if(x==null||string.IsNullOrEmpty(path))return 0;
  var manual=(x.Origins??new()).FirstOrDefault(v=>eq(v.Key,path));
  if(manual.Key!=null&&manual.Value is >=0 and <=8640000&&!HasChangedOrigin45(x,path))return manual.Value;
  var raw=Exports45(x).FirstOrDefault(v=>eq(path,v.File));
  if(raw.File!=null)return raw.Start;
  return (x.Bundle??[]).FirstOrDefault(v=>eq(v.File,path)&&v.Stamp==PrintStamp(path))?.Start??0;
 }
 static bool Calibrate45(TrackFile x,string path,string stamp,double origin){
  if(string.IsNullOrEmpty(stamp)||PrintStamp(path)!=stamp||!(origin is >=0 and <=8640000))return false;
  string key=x.Origins.Keys.FirstOrDefault(k=>eq(k,path))??path;
  string current=Revision50(path);if(current=="")return false;
  x.Origins[key]=origin;x.OriginStamps45[key]=stamp;x.OriginRevisions50[key]=current;return true;
 }
 // 定稿与首选互相独立。旧批注保留自己的 Start 和 Stamp，不因定稿改变而重新解释。
 static bool Approve45(TrackFile x,string path,string stamp){
  if(string.IsNullOrEmpty(stamp)||PrintStamp(path)!=stamp)return false;
  string fingerprint=SigningHash50(path);
  if(fingerprint==""||PrintStamp(path)!=stamp)return false;
  x.Approved=path;x.ApprovedStamp=stamp;x.ApprovedFingerprint50=fingerprint;return true;
 }
 static ReviewVersion45 RememberVersion45(TrackFile x,string path,string stamp){
  string digest=CachedHash50(path,Revision50(path));
  var found=x.ReviewVersions45.FirstOrDefault(v=>eq(v.PathName,path)&&v.Stamp==stamp&&
   (digest==""||string.IsNullOrEmpty(v.Fingerprint50)||digest==v.Fingerprint50));
  if(found!=null)return found;
  var created=new ReviewVersion45{PathName=path,Stamp=stamp,Fingerprint50=digest};x.ReviewVersions45.Add(created);return created;
 }
 void OpenReview45(TrackFile x){
  if(x==null){OpenListen40(null,false);room30.OpenTools45();return;}
  OpenListen40(x,false);room30.OpenTools45();
 }
}
