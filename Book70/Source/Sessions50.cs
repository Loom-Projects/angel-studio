// 作品记忆的采样器。仅在用户为一个工程开始会话后读取该 RPP 和已连接的 ANGEL22 交接。
// 不操作制作端、不读取键盘或其他进程。初次读取只建立基线。程序休眠、挂机及暂停均不补时间。
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace Angel;
public sealed partial class ShelfData {
 public bool SessionAfterOpen50 {get;set;}
 public List<WorkSession50> Sessions50 {get;set;}=[];
 public List<string> IdeaRoots50 {get;set;}=[];
}
public sealed class WorkSession50 {
 public string Id {get;set;}=Guid.NewGuid().ToString("N");
 public string Project {get;set;}="";
 public DateTime Began {get;set;}
 public DateTime Seen {get;set;}
 public double Seconds {get;set;}
 public int Saves {get;set;}
 public int Added {get;set;}
 public int Edited {get;set;}
 public int Removed {get;set;}
 public int Exports {get;set;}
 public string Page {get;set;}="";
 public string Next {get;set;}="";
 public string Memo {get;set;}="";
}
public partial class Study {
 static void NormalizeMemory50(ShelfData d){
  d.Sessions50??=[];d.IdeaRoots50??=[];
  d.IdeaRoots50=d.IdeaRoots50.Where(x=>!string.IsNullOrWhiteSpace(x)&&LocalPath(x)).Distinct(Paths30).ToList();
  d.Sessions50.RemoveAll(s=>s==null||s.Began==default||string.IsNullOrEmpty(s.Project));
  foreach(var s in d.Sessions50){s.Memo??="";s.Next??="";s.Page??="";s.Seconds=Math.Max(0,s.Seconds);}
  foreach(var idea in d.Ideas){idea.Mood50??="";idea.Instrument50??="";idea.Key50??="";idea.Rate50??="";}
 }
 sealed record Activity50((long,long) Stamp,Dictionary<string,string> Tracks,string State,string[] Prints,string Page,string Next);
 sealed class Live50 {
  public TrackFile Item;
  public WorkSession50 Session;
  public Activity50 Last;
  public DateTime LastAction;
  public bool Busy;
  public string Message="建立基线…";
  public CancellationTokenSource Stop=new();
 }
 Live50 live50;
 DispatcherTimer pulse50;
 // 大型管弦模板中插件状态可能很长，单向逐行摘要，不缓存正文或音源参数。
 // 轨道 GUID 优先，缺少 GUID 的早期模板按次序近似。排除纯视图变动，仍保留自动化与 MIDI。
 static Dictionary<string,string> LaneHashes50(string file,CancellationToken ct){
  var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  using var fs=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
  using var reader=new StreamReader(fs,true);
  if(reader.ReadLine()?.TrimStart().StartsWith("<REAPER_PROJECT ")!=true)throw new InvalidDataException("未读到工程头");
  using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  int level=1,track=0;string id="";
  while(reader.ReadLine() is {} line){
   ct.ThrowIfCancellationRequested();
   string text=line.Trim();
   if(level==1&&(text=="<TRACK"||text.StartsWith("<TRACK "))){
    track=level+1;id=text.Length>7?text[7..].Trim():"";
   }
   if(track!=0){
    if(level==track&&text.StartsWith("TRACKID "))id=text[8..].Trim();
    if(!text.StartsWith("SEL ")&&!text.StartsWith("TRACKHEIGHT ")&&!text.StartsWith("VU ")){
     hash.AppendData(Encoding.UTF8.GetBytes(text));hash.AppendData("\n"u8);
    }
   }
   if(text.StartsWith('<'))level++;
   if(text!=">")continue;
   if(track!=0&&level==track){
    var key=id==""||result.ContainsKey(id)?"#"+result.Count:id;
    result[key]=Convert.ToHexString(hash.GetHashAndReset());track=0;
   }
   if(--level==0)return result;
  }
  throw new InvalidDataException("工程保存尚未完成。");
 }
 static Activity50 ObserveActivity50(string path,Activity50 last,CancellationToken ct){
  var start=Stamp30(path);
  if(start==default||!LocalPath(path))throw new IOException("工程暂时离线。");
  var lanes=start==last?.Stamp?last.Tracks:LaneHashes50(path,ct);
  if(Stamp30(path)!=start)throw new IOException("工程正在写入。");
  var rows=Snapshot45(new TrackFile{FileName=path});
  var state=rows.FirstOrDefault(r=>r.Length==4&&r[0]=="state");
  // 不以序号或进程运行时间推断创作。双槽暂时不可用时保留上次可信快照。
  var exports=rows.Length==0?last?.Prints??[]:rows.Where(r=>r.Length==4&&r[0]=="print").Select(r=>string.Join("|",r)).Distinct().ToArray();
  string page=state==null?last?.Page??"":state[1] switch{
   "idea"=>"灵感","patterns"=>"乐段","write"=>"构思","sound"=>"音色","arrange"=>"编曲","detail"=>"细化","mix"=>"混音","finish"=>"成品",_=>""};
  return new(start,lanes,state==null?last?.State??"":string.Join("|",state),exports,page,state?[3]??last?.Next??"");
 }
 // 活跃时间取连续可见动作的间隔下界。两个信号之间超过 75 秒即中断；首个孤立动作没有时长。
 static bool ApplySample50(Live50 live,Activity50 sample,DateTime now){
  var prev=live.Last;var entry=live.Session;
  live.Last=sample;
  if(prev==null){entry.Page=sample.Page;entry.Next=sample.Next;return false;}
  int exports=sample.Prints.Except(prev.Prints).Count();
  bool saved=sample.Stamp!=prev.Stamp;
  if(!saved&&exports==0&&sample.State==prev.State)return false;
  if(saved){
   entry.Saves++;entry.Added+=sample.Tracks.Keys.Except(prev.Tracks.Keys,Paths30).Count();
   entry.Removed+=prev.Tracks.Keys.Except(sample.Tracks.Keys,Paths30).Count();
   entry.Edited+=sample.Tracks.Count(p=>prev.Tracks.TryGetValue(p.Key,out var old)&&old!=p.Value);
  }
  double gap=(now-live.LastAction).TotalSeconds;if(gap>0&&gap<=75)entry.Seconds+=gap;
  live.LastAction=now;entry.Seen=now;entry.Exports+=exports;entry.Next=sample.Next;entry.Page=sample.Page;
  return true;
 }
 void EndSession50(){
  if(live50==null)return;
  var old=live50;live50=null;pulse50?.Stop();old.Stop.Cancel();old.Stop.Dispose();
 }
 void BeginSession50(TrackFile x){
  if(x==null||!data.Items.Contains(x)||!Allowed(x.FileName)||!File.Exists(x.FileName)){Say("请先选择一个在线工程。");return;}
  if(live50?.Item==x)return;
  EndSession50();
  live50=new(){Item=x,Session=new(){Project=x.ProjectId,Began=DateTime.Now}};
  if(pulse50==null){
   pulse50=new(){Interval=TimeSpan.FromSeconds(8)};
   pulse50.Tick+=(_,_)=>_=PulseSession50();
  }
  pulse50.Start();_=PulseSession50();
 }
 async Task PulseSession50(){
  var live=live50;
  if(live==null||live.Busy)return;
  if(!data.Items.Contains(live.Item)){EndSession50();return;}
  live.Busy=true;
  var file=live.Item.FileName;var ct=live.Stop.Token;
  try{
   var sample=await Task.Run(()=>ObserveActivity50(file,live.Last,ct),ct);
   if(live!=live50||ct.IsCancellationRequested||file!=live.Item.FileName)return;
   bool changed=ApplySample50(live,sample,DateTime.Now);
   if(changed){
    if(!data.Sessions50.Contains(live.Session))data.Sessions50.Add(live.Session);
    Save();
   }
   live.Message="记录中 · "+SessionLabel50(live.Session);
  }catch(OperationCanceledException){}
  catch(Exception ex){live.Message="暂缓采样 · "+ex.GetBaseException().Message;live.LastAction=default;}
  finally{
   live.Busy=false;
   if(live==live50&&section45=="作品时间线"&&sessionText50!=null)sessionText50.Text=live.Message;
  }
 }
 static string SessionLabel50(WorkSession50 s){
  var t=TimeSpan.FromSeconds(Math.Clamp(s.Seconds,0,315360000));
  return $"观察活跃 {(int)t.TotalMinutes}分{t.Seconds:00}秒   ·   {s.Saves} 次保存   ·   轨道 +{s.Added} / 改 {s.Edited} / −{s.Removed}   ·   {s.Exports} 次新导出登记";
 }
}
