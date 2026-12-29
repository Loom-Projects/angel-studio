// 7.0 增量仓的独立检查和旧代迁出。复用 Generations60 的完整清单、读回校验及本机路径约束。
// 所有工作方法由 SafeDesk70/AutoCheckPool60 调用。除 MoveRetired70 及明确确认的恢复演练外均只读。
// 预测按新增唯一对象的逻辑字节估算，不把同盘不同分区计作独立的备份介质。
using System.IO;
using System.Text.Json;
namespace Angel;
public sealed partial class ShelfData {
 public bool AutoSample70{get;set;}
 public DateTime LastSample70{get;set;}
}
public partial class Study {
 sealed record Audit70(string Anchor,List<PoolItem60> Pool,int Sampled,int Total,long Unique,long Exclusive,
  long MoveBytes,long Weekly,long Free,string Devices,string Forecast){
  public Generation60 Latest=>Pool.First().Index;
  public int Retired=>Pool.Count(x=>x.Retired);
  public string Summary=>$"已核对 {Pool.Count} 份清单，回读 {Sampled} / {Total} 个对象。"+(Sampled==Total?"本次覆盖全部对象。":"抽样通过不能证明未抽检内容完好。");
 }
 // 一周内同一组样本可重复。按排序后的槽位轮换，存量稳定时八周覆盖一轮，并始终附上最新便携工程。
 static HashSet<string> SelectSample70(Part60[] all,Generation60 latest,DateTime utc,bool full){
  var hashes=all.Select(p=>p.Hash).Distinct().Order(StringComparer.Ordinal).ToArray();
  if(full)return hashes.ToHashSet();
  var result=latest.Files.Where(p=>p.Links!=null).Select(p=>p.Hash).ToHashSet();
  int start=(int)(utc.Date.Ticks/TimeSpan.TicksPerDay/7%8);
  // 少于八个对象也至少抽一个非固定槽，保证小仓不会整周跳过媒体。
  for(int i=start%hashes.Length;i<hashes.Length;i+=8)result.Add(hashes[i]);
  return result;
 }
 static string DiskEvidence70(string store,IEnumerable<string> sources){
  var destination=Path.GetPathRoot(store);var physical=DiskNumbers50(destination);
  bool unknown=false;var volumes=new HashSet<string>(Paths30);
  foreach(string file in sources){
   if(string.IsNullOrEmpty(file)||!LocalPath(file)){unknown=true;continue;}
   volumes.Add(Path.GetPathRoot(file));
  }
  foreach(var source in volumes){
   if(eq(source,destination))return "备份与部分源文件同卷。建议另存异盘。";
   var ids=DiskNumbers50(source);
   if(ids.Length==0||physical.Length==0)unknown=true;
   else if(!Separate50(ids,physical))return "不同卷共享物理磁盘。单盘故障可能同时影响两份资料。";
  }
  return unknown||volumes.Count==0?"未能证实磁盘独立。请核对原盘与备份位置。":"按原路径当前盘符核实，物理磁盘无重叠。请另行确认卷未换号。";
 }
 static string Anchor70(string store,List<PoolItem60> rows,CancellationToken ct,Stream lockedHeader=null){
  // 包含每份清单的内容及所属区。预览后即使文件名不变，只要源仓、时间或引用变了都要求重新预览。
  var tags=rows.OrderBy(p=>p.Index.Id,StringComparer.Ordinal).Select(p=>p.Index.Id+":"+p.Retired+":"+
   Fingerprint30(GenerationPath60(store,p.Index.Id,p.Retired),ct)).ToList();
  tags.Add(lockedHeader==null?Fingerprint30(Path.Combine(store,StoreMark60),ct):FileDigest(lockedHeader,ct));
  return Digest30(JsonSerializer.SerializeToUtf8Bytes(tags));
 }
 static Audit70 AuditStore70(string store,string pass,bool full,CancellationToken ct,Action<string> notify=null){
  using var key=Unlock60(store,pass);
  using var holder=InputVault60(Path.Combine(store,StoreMark60));
  var pool=Generations60(store,key,ct);RequireVault60(pool.Count>0,"请先保存至少一代备份。");
  var all=pool.SelectMany(p=>p.Index.Files).DistinctBy(p=>p.Hash).ToArray();
  var selection=SelectSample70(all,pool.First().Index,DateTime.UtcNow,full);int number=0;
  foreach(var f in all.Where(p=>selection.Contains(p.Hash))){
   ct.ThrowIfCancellationRequested();number++; // 后台抽样没有进度回调，计数必须独立递增。
   notify?.Invoke($"回读对象    {number} / {selection.Count}    "+f.Relative);
   ReadPart60(store,key,f,Stream.Null,ct);
  }
  var current=pool.Where(p=>!p.Retired).SelectMany(p=>p.Index.Files).Select(p=>p.Hash).ToHashSet();
  var old=pool.Where(p=>p.Retired).SelectMany(p=>p.Index.Files).DistinctBy(p=>p.Hash).ToList();
  long move=0,exclusive=0;
  foreach(var part in old){
   var path=ObjectFile60(store,key,part.Hash);GuardNode60(path);
   long bytes=new FileInfo(path).Length;move+=bytes;if(!current.Contains(part.Hash))exclusive+=bytes;
  }
  // 首代相当于全量迁入，不当成日常增长。生成时间相距不足一天时只报样本不足，避免夸大短时写入。
  long unique=all.Sum(p=>p.Size),baseSize=pool.Last().Index.Files.DistinctBy(p=>p.Hash).Sum(p=>p.Size);
  double days=(pool[0].Index.UTC-pool[^1].Index.UTC).TotalDays;
  long free=new DriveInfo(Path.GetPathRoot(store)).AvailableFreeSpace;
  long weekly=days>=1?(long)Math.Ceiling((unique-baseSize)*7d/days):0;
  var forecast=days<1?"至少需要相隔一天的两代记录。":weekly==0?"记录期内没有新增唯一内容。":
   $"约 {Bytes(weekly)} / 周，按当前余量约可用 {Math.Floor(free/(double)weekly):0} 周。";
  return new(Anchor70(store,pool,ct),pool,number,all.Length,unique,exclusive,move,weekly,free,
   DiskEvidence70(store,pool.SelectMany(p=>p.Index.Files).Select(p=>p.Source)),forecast);
 }
 static void CopyChecked70(string from,string to,string digest,CancellationToken ct){
  using var src=InputVault60(from);
  Publish60(to,dst=>RequireVault60(Pump(src,dst,"",ct).Hash==digest,"复制过程中源文件已变化。"),
   dst=>RequireVault60(Pump(dst,null,"",ct).Hash==digest,"写入复核未通过。"),ct);
 }
 // 先复制旧代与全部依赖（包括仍在被新代复用的对象）。目标保留原仓加密头和口令，不解密写盘。
 // 先在新仓做独立校验，再从源仓撤下旧代清单，最后只移除旧代独占对象。中途失败最多留下重复数据。
 static string MoveRetired70(Audit70 plan,string store,string pass,string parent,CancellationToken ct,Action<string> notify=null){
  SafeDestination(parent);RequireVault60(!Under30(store,parent)&&!eq(Norm(store),Norm(parent)),"请另选增量仓以外的位置。");
  using var key=Unlock60(store,pass);
  string header=Path.Combine(store,StoreMark60);
  using var guard=new FileStream(header,FileMode.Open,FileAccess.Read,FileShare.None);
  var rows=Generations60(store,key,ct);
  string Stamp()=>Anchor70(store,Generations60(store,key,ct),ct,guard);
  RequireVault60(plan.Retired>0&&rows.Any(r=>!r.Retired)&&Stamp()==plan.Anchor,"没有旧代或增量仓已更新，请重新检查。");
  // 源仓正在使用的内容有损坏时暂停迁出，防止减少可供修复的副本。
  VerifyAll60(store,key,rows,ct,notify);
  var old=rows.Where(r=>r.Retired).ToList();
  var shared=rows.Where(r=>!r.Retired).SelectMany(p=>p.Index.Files).Select(p=>p.Hash).ToHashSet();
  var objects=old.SelectMany(p=>p.Index.Files).DistinctBy(p=>p.Hash).ToList();
  var mark=FileDigest(guard,ct);long extra=old.Sum(r=>new FileInfo(GenerationPath60(store,r.Index.Id,true)).Length);
  FreeSpace(parent,plan.MoveBytes+extra+4096L*(old.Count+objects.Count+8));
  var final=Path.Combine(parent,"旧代保留-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..8]);
  var pending=Path.Combine(parent,".angel-restore-"+Guid.NewGuid().ToString("N"));
  RequireVault60(!Directory.Exists(pending));var dest=Path.Combine(pending,Pool60);
  // 取消或目标离线时，尽力收回本次生成且摘要未变化的暂存文件。不接管同一目录的其它内容。
  var staged=new List<(string file,string hash)>();
  var clear=new List<(string file,string hash)>();
  var subdirs=new[]{"内容","存档","旧代"}.Select(n=>Path.Combine(dest,n)).ToArray();
  try{
   foreach(var sub in subdirs)Directory.CreateDirectory(sub);
   SafeDestination(dest);
   Publish60(Path.Combine(dest,StoreMark60),dst=>{guard.Position=0;guard.CopyTo(dst);},dst=>RequireVault60(Pump(dst,null,"",ct).Hash==mark),ct);
   staged.Add((Path.Combine(dest,StoreMark60),mark));
   void Copy(string source,string to,bool detachable){
    ct.ThrowIfCancellationRequested();var hash=Fingerprint30(source,ct);
    CopyChecked70(source,to,hash,ct);staged.Add((to,hash));if(detachable)clear.Add((source,hash));
   }
   foreach(var item in old)Copy(GenerationPath60(store,item.Index.Id,true),GenerationPath60(dest,item.Index.Id),true);
   foreach(var f in objects){
    notify?.Invoke("迁出并复核    "+f.Relative);
    Copy(ObjectFile60(store,key,f.Hash),ObjectFile60(dest,key,f.Hash),!shared.Contains(f.Hash));
   }
   using(var remote=Unlock60(dest,pass)){
    var copy=Generations60(dest,remote,ct);RequireVault60(copy.Count==old.Count);
    VerifyAll60(dest,remote,copy,ct,notify);
   }
   RequireVault60(Stamp()==plan.Anchor,"源清单发生改变，未撤下任何旧代。");
   ct.ThrowIfCancellationRequested();SafeDestination(parent);Directory.Move(pending,final);
  }catch{
   foreach(var (file,hash) in staged)try{
    SafeDestination(Path.GetDirectoryName(file));GuardNode60(file);
    if(Under30(pending,file)&&Fingerprint30(file,default)==hash)File.Delete(file);
   }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidDataException){}
   foreach(var dir in subdirs.Append(dest).Append(pending))try{SafeDestination(dir);Directory.Delete(dir,false);}catch(IOException){}catch(UnauthorizedAccessException){}
   throw;
  }
  // 发布后不再响应取消。先锁定目标仓标识，逐个确认对应副本仍可读后再撤下源对象。
  // 只处理已验证清单和独占文件，目标中途断开时后续源文件继续保留。
  try{
   string destination=Path.Combine(final,Pool60);
   using var frozen=InputVault60(Path.Combine(destination,StoreMark60));
   RequireVault60(FileDigest(frozen,default)==mark,"目标仓的标识已改变。");
   foreach(var (path,hash) in clear){
    GuardTree60(Path.GetDirectoryName(path));GuardNode60(path);
    string sub=eq(Path.GetExtension(path),".book")?"存档":"内容";
    using var available=InputVault60(Path.Combine(destination,sub,Path.GetFileName(path)));
    RequireVault60(FileDigest(available,default)==hash&&Fingerprint30(path,default)==hash,"迁出内容发生变化。");File.Delete(path);
   }
  }catch(Exception ex){throw new IOException("旧代已保存在 "+final+" 。源仓仍有重复内容，请重新核对。"+ex.Message);}
  return Path.Combine(final,Pool60);
 }
}
