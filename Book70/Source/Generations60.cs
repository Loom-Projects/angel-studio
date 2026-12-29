// 6.0 增量仓。沿用工程搬家的只读扫描、FILE 行重写、路径保护与落盘复核；保留原始 RPP 字节，
// 另建可移植 RPP。每代都是完整清单，内容对象之间没有父子链。重复媒体只复用实际复核通过的对象。
// 仓内不写绝对脚本、启动命令或密码。保留策略仅移入旧代区，避免静默删除任何历史备份。
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Angel;
public partial class Study {
 const string StoreHeader60="Angel/Pool/1",StoreMark60="版本仓.angel",Pool60="彼岸增量仓";
 sealed record Part60(string Relative,string Source,string Hash,long Size,long Utc,string[] Links=null);
 sealed record Generation60(string Id,DateTime UTC,string[] Projects,List<Part60> Files){
  public long Size=>Files.Sum(e=>e.Size);
  public string Summary=>$"{UTC.ToLocalTime():yyyy.MM.dd HH:mm:ss}    {Projects.Length} 份工程   ·   {Files.Count} 份文件   ·   {Bytes(Size)}";
 }
 sealed record PoolItem60(Generation60 Index,bool Retired);
 sealed record Proposal60(string Store,Route50 Route,Generation60 Generation,long Bytes,int Reused,string Diff,string Previous,string Mark);
 static string ObjectFile60(string store,Seal60 key,string hash)=>Path.Combine(store,"内容",key.ObjectName(hash)+".bin");
 static string GenerationPath60(string store,string id,bool retired=false){
  RequireVault60(Guid.TryParseExact(id,"N",out _));return Path.Combine(store,retired?"旧代":"存档",id+".book");
 }
 static void CheckGeneration60(Generation60 g){
  RequireVault60(g?.Files is {Count:>0 and <=150000}&&Guid.TryParseExact(g.Id,"N",out _)&&g.Projects is {Length:>0}&&g.Projects.Distinct().Count()==g.Projects.Length);
  var seen=new HashSet<string>(Paths30);
  foreach(var p in g.Files){
   RequireVault60(p!=null&&p.Size>0&&HashOk60(p.Hash)&&p.Utc>=0&&p.Utc<=DateTime.MaxValue.Ticks&&
    p.Relative!=null&&p.Relative.Length<=240&&Regex.IsMatch(p.Relative,@"^(Projects|Originals|Media|Extras)\\[0-9]{4,8}-[^\\/:]+$")&&
    !p.Relative.EndsWith(' ')&&!p.Relative.EndsWith('.')&&Path.GetFileName(p.Relative).IndexOfAny(Path.GetInvalidFileNameChars())<0&&
    seen.Add(p.Relative),"备份中包含异常或重复路径。");
   bool project=p.Relative.StartsWith("Projects\\",StringComparison.Ordinal);
   bool original=p.Relative.StartsWith("Originals\\",StringComparison.Ordinal);
   RequireVault60((project||original?eq(Path.GetExtension(p.Relative),".rpp"):TransferKind30(p.Relative)||MediaExtension(p.Relative))&&project==(p.Links!=null),
    "此文件格式不允许从增量仓恢复。");
  }
  var linked=g.Files.Where(p=>p.Links!=null).ToArray();
  RequireVault60(linked.Length==g.Projects.Length&&linked.All(p=>p.Links.All(l=>l!=null&&(l.StartsWith("Media\\",StringComparison.Ordinal)||l.StartsWith("Extras\\",StringComparison.Ordinal)&&MediaExtension(l))&&seen.Contains(l))));
  RequireVault60(g.Size>0&&g.Size<64*1024*GiB40);
 }
 static Seal60 Unlock60(string store,string secret){
  SafeDestination(store);using var s=InputVault60(Path.Combine(store,StoreMark60));
  var seal=Seal60.Open(s,StoreHeader60,secret);
  try{NoMore60(s);return seal;}catch{seal.Dispose();throw;}
 }
 // 创建时只接受不存在的专用子目录。半途断电的临时目录不当成已建成的仓，也不合并用户资料。
 static void NewPool60(string store,string secret,CancellationToken ct){
  var parent=Path.GetDirectoryName(store);SafeDestination(parent);
  RequireVault60(!Directory.Exists(store),"目标目录已存在，请重新预览。");
  string temporary=Path.Combine(parent,".angel-restore-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(temporary);SafeDestination(temporary);
  foreach(var name in new[]{"内容","存档","旧代"})Directory.CreateDirectory(Path.Combine(temporary,name));
  Publish60(Path.Combine(temporary,StoreMark60),s=>{using var key=Seal60.Create(s,StoreHeader60,secret);},
   s=>{using var key=Seal60.Open(s,StoreHeader60,secret);},ct);
  ct.ThrowIfCancellationRequested();Directory.Move(temporary,store);
 }
 static List<PoolItem60> Generations60(string store,Seal60 key,CancellationToken ct){
  List<PoolItem60> list=[];var seen=new HashSet<string>(Paths30);
  foreach(bool old in new[]{false,true}){
   var directory=Path.Combine(store,old?"旧代":"存档");SafeDestination(directory);
   foreach(string path in Directory.EnumerateFiles(directory,"*.book")){
    ct.ThrowIfCancellationRequested();
    var id=Path.GetFileNameWithoutExtension(path);RequireVault60(Guid.TryParseExact(id,"N",out _)&&seen.Add(id));
    using var s=InputVault60(path);var gen=key.ReadIndex<Generation60>(s,id);NoMore60(s);
    CheckGeneration60(gen);RequireVault60(gen.Id==id);
    list.Add(new(gen,old));
   }
  }
  return list.OrderByDescending(x=>x.Index.UTC).ToList();
 }
 // 差异按源文件路径比较，避免一条 FILE 改变导致储存编号移动时把所有音频算作新文件。
 static string Delta60(Generation60 current,Generation60 prior){
  static Dictionary<string,Part60> Table(Generation60 g)=>(g?.Files??[]).Where(p=>p.Links==null).GroupBy(p=>p.Source,Paths30).ToDictionary(x=>x.Key,x=>x.First(),Paths30);
  var a=Table(prior);var b=Table(current);
  var add=b.Keys.Except(a.Keys,Paths30).ToList();var gone=a.Keys.Except(b.Keys,Paths30).ToList();
  var changed=b.Keys.Intersect(a.Keys,Paths30).Where(k=>b[k].Hash!=a[k].Hash).ToList();
  return (prior==null?"首代":$"相比 {prior.UTC.ToLocalTime():MM.dd HH:mm:ss}")+$"    新增 {add.Count}    改变 {changed.Count}    不再引用 {gone.Count}\n"+
   string.Join("\n",changed.Select(s=>"修改    "+s).Concat(add.Select(s=>"新增    "+s)).Concat(gone.Select(s=>"移出    "+s)).Take(100));
 }
 static Generation60 Previous60(List<PoolItem60> list,Generation60 current)=>list.Select(p=>p.Index)
  .FirstOrDefault(g=>g.Id!=current.Id&&g.UTC<=current.UTC&&g.Projects.SequenceEqual(current.Projects));
 static async Task<Proposal60> Propose60(TrackFile[] tracks,string store,string secret,bool include,CancellationToken ct,Action<string> progress=null){
  var route=await PlanMove50(tracks,Path.GetDirectoryName(store),include,ct,progress).ConfigureAwait(false);
  var index=new Generation60(route.Id,DateTime.UtcNow,tracks.Select(x=>x.ProjectId).Order().ToArray(),[]);
  // 每次只在内存中持有一份工程的重写结果。提交时按原映射重建并核对预览摘要，不常驻所有 RPP。
  foreach(var asset in route.Unique.Values)
   index.Files.Add(new(asset.Target,asset.Path,asset.Digest,asset.Length,File.GetLastWriteTimeUtc(asset.Path).Ticks));
  foreach(var item in route.Projects){
   ct.ThrowIfCancellationRequested();var source=item.File;
   using var stream=InputVault60(source.Path);RequireVault60(FileDigest(stream,ct)==source.Digest,"工程已变化。");
   var links=item.Scan.References.Select(r=>route.Assets[r.Actual].Target).ToArray();
   var stamp=File.GetLastWriteTimeUtc(source.Path).Ticks;
   using var target=new MemoryStream();
   RewriteMove50(stream,target,item.Scan,links.Select(x=>Path.Combine("..",x)).ToArray(),ct);
   long count=target.Length;string hash=FileDigest(target,ct);
   index.Files.Add(new(Path.Combine("Originals",Path.GetFileName(source.Target)),source.Path,source.Digest,source.Length,stamp));
   index.Files.Add(new(source.Target,source.Path,hash,count,stamp,links));
  }
  CheckGeneration60(index);long bytes=0;int reused=0;
  using var key=Directory.Exists(store)?Unlock60(store,secret):null;
  Generation60 previous=key==null?null:Previous60(Generations60(store,key,ct),index);
  foreach(var part in index.Files.DistinctBy(f=>f.Hash)){
   ct.ThrowIfCancellationRequested();
   if(key!=null&&File.Exists(ObjectFile60(store,key,part.Hash))){
    progress?.Invoke("复核已有内容    "+part.Relative);
    ReadPart60(store,key,part,Stream.Null,ct);reused++;
   }else bytes=checked(bytes+part.Size+4096+36*(part.Size/BlockSize60+1));
  }
  long overhead=JsonSerializer.SerializeToUtf8Bytes(index,Compact30).LongLength+1048576;
  return new(store,route,index,checked(bytes+overhead),reused,Delta60(index,previous),previous?.Id,
   key==null?null:Fingerprint30(Path.Combine(store,StoreMark60),ct));
 }
 static void ReadPart60(string store,Seal60 key,Part60 part,Stream target,CancellationToken ct){
  var path=ObjectFile60(store,key,part.Hash);
  RequireVault60(File.Exists(path),"缺少备份内容    "+part.Relative);
  using var src=InputVault60(path);key.ReadFile(src,target,part.Size,part.Hash,ct);NoMore60(src);
 }
 static void VerifyAll60(string store,Seal60 key,IEnumerable<PoolItem60> items,CancellationToken ct,Action<string> progress=null){
  int n=0;
  foreach(var entry in items.SelectMany(x=>x.Index.Files).DistinctBy(x=>x.Hash)){
   ct.ThrowIfCancellationRequested();progress?.Invoke("复核对象   "+(++n)+"    "+entry.Relative);
   ReadPart60(store,key,entry,Stream.Null,ct);
  }
 }
 // 每个项目只计入与其同组选项的代次。将旧清单转移到旧代区，不清除共享对象及旧代，
 // 在多实例意外中断后仍可恢复完整的任一代。
 static void Retain60(string store,List<PoolItem60> items,int keep,CancellationToken ct){
  RequireVault60(keep is >=1 and <=120);
  foreach(var group in items.Where(x=>!x.Retired).GroupBy(x=>JsonSerializer.Serialize(x.Index.Projects))){
   foreach(var item in group.OrderByDescending(p=>p.Index.UTC).Skip(keep)){
    ct.ThrowIfCancellationRequested();
    var old=GenerationPath60(store,item.Index.Id);var next=GenerationPath60(store,item.Index.Id,true);
    SafeDestination(Path.GetDirectoryName(old));SafeDestination(Path.GetDirectoryName(next));
    GuardNode60(old);File.Move(old,next);
   }
  }
 }
 static void CommitVersion60(Proposal60 proposal,string secret,int keep,CancellationToken ct,Action<string> progress=null){
  ct.ThrowIfCancellationRequested();string store=proposal.Store;
  // 不允许预览后丢失的仓以原路径重建；同盘符换盘、目录被替换时先要求重新预览。
  bool exists=Directory.Exists(store);
  RequireVault60(exists==(proposal.Mark!=null),"仓的位置已改变，请重新预览。");
  if(!exists)NewPool60(store,secret,ct);
  using var key=Unlock60(store,secret);
  // 锁实际仓标识文件，仅禁止第二个提交者同时换代。读取和恢复使用短时只读句柄。
  using var locker=new FileStream(Path.Combine(store,StoreMark60),FileMode.Open,FileAccess.Read,FileShare.None);
  var gen=proposal.Generation;
  if(proposal.Mark!=null)RequireVault60(FileDigest(locker,ct)==proposal.Mark,"仓标识已改变，请重新预览。");
  var latest=Generations60(store,key,ct).Select(t=>t.Index).FirstOrDefault(x=>x.Projects.SequenceEqual(gen.Projects));
  RequireVault60(latest?.Id==proposal.Previous,"代次已更新，请重新预览。");
  FreeSpace(store,proposal.Bytes);
  foreach(var source in proposal.Route.Assets.Values.Concat(proposal.Route.Projects.Select(p=>p.File))){
   ct.ThrowIfCancellationRequested();using var src=InputVault60(source.Path);
   RequireVault60(FileDigest(src,ct)==source.Digest,"源工程或媒体在预览后改变，请重新扫描。");
  }
  var projects=proposal.Route.Projects.ToDictionary(p=>p.File.Target,Paths30);
  Stream SourceFor(Part60 part){
   if(!projects.TryGetValue(part.Relative,out var project))return InputVault60(part.Source);
   using var source=InputVault60(project.File.Path);
   RequireVault60(FileDigest(source,ct)==project.File.Digest,"工程已更新，请重新预览。");
   var buffer=new MemoryStream();
   try{
    RewriteMove50(source,buffer,project.Scan,part.Links.Select(x=>Path.Combine("..",x)).ToArray(),ct);
    buffer.Position=0;return buffer;
   }catch{buffer.Dispose();throw;}
  }
  foreach(var part in gen.Files.DistinctBy(f=>f.Hash)){
   ct.ThrowIfCancellationRequested();var target=ObjectFile60(store,key,part.Hash);
   progress?.Invoke("写入及复核    "+part.Relative);
   if(File.Exists(target)){ReadPart60(store,key,part,Stream.Null,ct);continue;}
   using Stream src=SourceFor(part);
   Publish60(target,dst=>key.WriteFile(src,dst,part.Size,part.Hash,ct),f=>key.ReadFile(f,Stream.Null,part.Size,part.Hash,ct),ct);
  }
  // 提交点只有清单发布。此前取消可能保留可供下次复用的完整对象，不会冒充一份完整备份。
  Publish60(GenerationPath60(store,gen.Id),f=>key.WriteIndex(f,gen,gen.Id),f=>{
   var copy=key.ReadIndex<Generation60>(f,gen.Id);CheckGeneration60(copy);
   RequireVault60(JsonSerializer.Serialize(gen,Compact30)==JsonSerializer.Serialize(copy,Compact30));
  },ct);
  try{Retain60(store,Generations60(store,key,ct),keep,ct);}
  catch(Exception e)when(e is IOException or UnauthorizedAccessException or OperationCanceledException){
   throw new IOException("当前代已经保存。保留策略尚未完成，旧代仍可在查看代次中找到。");
  }
 }
 static async Task<string> RestoreGeneration60(string store,string secret,Generation60 expected,string parent,CancellationToken ct,Action<string> progress=null){
  SafeDestination(parent);RequireVault60(!Under30(store,parent)&&!eq(Norm(parent),Norm(store)),"请选择增量仓以外的目录。");
  using var key=Unlock60(store,secret);var g=Generations60(store,key,ct).Single(i=>i.Index.Id==expected.Id).Index;
  RequireVault60(JsonSerializer.Serialize(expected,Compact30)==JsonSerializer.Serialize(g,Compact30),"清单已变化，请重新选择。");
  FreeSpace(parent,g.Size+g.Files.Count*4096L);
  string tag=Guid.NewGuid().ToString("N");var final=Path.Combine(parent,"恢复工程-"+tag);
  var temp=Path.Combine(parent,".angel-restore-"+tag);RequireVault60(!Directory.Exists(temp));Directory.CreateDirectory(temp);
  var made=new List<string>();
  try{
   foreach(var part in g.Files){
    ct.ThrowIfCancellationRequested();var path=Path.GetFullPath(part.Relative,temp);
    RequireVault60(Under30(temp,path));string dir=Path.GetDirectoryName(path);
    SafeDestination(temp);Directory.CreateDirectory(dir);SafeDestination(dir);
    progress?.Invoke("恢复副本    "+part.Relative);
    using(var dst=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     made.Add(path);ReadPart60(store,key,part,dst,ct);
    }
    SafeDestination(dir);GuardNode60(path);File.SetLastWriteTimeUtc(path,new DateTime(part.Utc,DateTimeKind.Utc));
   }
   foreach(var part in g.Files.Where(p=>p.Links!=null)){
    // 解析副本以确认其引用逐条落在本次恢复目录，不打开原始工程或实例化插件。
    var scan=await Scan(Path.Combine(temp,part.Relative),ct).ConfigureAwait(false);
    RequireVault60(scan.Ok&&scan.Missing+scan.Remote+scan.Problems.Count==0&&scan.References.Select(r=>r.Actual)
     .SequenceEqual(part.Links.Select(f=>Path.GetFullPath(f,temp)),Paths30)&&scan.Files.All(f=>Under30(temp,f)),"恢复后的媒体引用不完整。");
   }
   ct.ThrowIfCancellationRequested();Directory.Move(temp,final);return final;
  }catch{
   foreach(var f in made)try{SafeDestination(Path.GetDirectoryName(f));File.Delete(f);}catch{}
   foreach(var dir in made.Select(Path.GetDirectoryName).Distinct().Append(temp))try{SafeDestination(dir);Directory.Delete(dir,false);}catch{}
   throw;
  }
 }
}
