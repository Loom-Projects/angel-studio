// 3.0.1 迁移预检与本机回退。由 MigrationWizard301 发起，写入范围只有当前应用的 Library。
// 不把源路径当成写入目标。工程只用于只读扫描，候选缓存不代表用户已授权关联任何音频。
using System.IO;
using System.Text.Json;
using System.Windows;
namespace Angel;

public sealed partial class ShelfData {
 // 只保存随机编号。外来索引中的编号在导入时重建，任何时候都不能接受索引提供的恢复路径。
 public string MigrationKey301 {get;set;}="";
}
public partial class Study {
 sealed class Extra301(string label,string path){
  public string Name=label,PathName=path,Info="未找到",Hash="";
  public bool Selected;
  public bool Available=>Hash!="";
 }
 sealed class Migration301 {
  public string Source,Stamp;
  public int Assets;
  public ShelfData Preview;
  public Review301 Review;
  public Extra301 History,Cache;
  public int Applied;
  public bool Zip=>Source.EndsWith(".zip",StringComparison.OrdinalIgnoreCase);
 }
 static string Migrations301=>Path.Combine(LibraryDir30,"Migrations");
 static string Journal301=>Path.Combine(Migrations301,"pending.json");
 static string[] Managed301=>[library+".bak",memoryFile];
 static string Name301(string id){
  if(!Guid.TryParseExact(id,"N",out _))throw new IOException("回退记录编号无效。");
  return Path.Combine(Migrations301,id);
 }
 // 检查上限后再次核对实际读取量。来源可能是只读旧盘，不能在源目录创建锁或临时文件。
 static byte[] Small301(string file,long max){
  using var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
  if(f.Length==0||f.Length>max)throw new InvalidDataException("大小超出可读取范围。");
  var raw=new byte[(int)f.Length];f.ReadExactly(raw);return raw;
 }
 static byte[] ReadExtra301(string path,bool history)=>Small301(path,(history?128L:4L)*1024*1024);
 static Extra301 ExtraCheck301(string path,bool history,HashSet<string> projects,CancellationToken ct){
  var extra=new Extra301(history?"上一版索引":"素材搜索记录",path);
  if(!File.Exists(path))return extra;
  try{
   if((File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)throw new IOException("链接或离线文件");
   var raw=ReadExtra301(path,history);
   if(history){
    var old=Parse30(raw);
    extra.Info=$"{old.Items.Count} 个工程  ·  恢复时另行确认";
    // 允许旧版相差若干新增或移出的项目。若两套非空库完全无交集，不替用户勾选。
    extra.Selected=old.Items.Count==0||projects.Count==0||old.Items.Any(x=>projects.Contains(x.FileName));
    if(!extra.Selected)extra.Info+="  ·  未发现同一工程";
   }else{
    var saved=JsonSerializer.Deserialize<PreviousSearch>(raw);
    if(saved?.Hits==null||saved.Hits.Count==0)throw new IOException("没有可用记录");
    if(saved.When<DateTime.Now.AddDays(-7)||saved.When>DateTime.Now.AddMinutes(10))throw new IOException("已超出七天有效期或时间异常");
    var count=0;
    // 仅验证数据结构、所属工程和本地路径。真正查找时 RecallSearch 会再检查文件是否存在、格式及长度。
    foreach(var pair in saved.Hits){
     ct.ThrowIfCancellationRequested();
     var parts=pair.Key.Split('|');
     if(parts.Length!=2||!projects.Contains(parts[0])||!LocalPath(parts[1])||pair.Value==null||
        pair.Value.Length is 0 or >200||pair.Value.Any(x=>string.IsNullOrWhiteSpace(x)||!LocalPath(x)||!MediaExtension(x)))
      throw new IOException("记录无效或对应其他工程");
     count+=pair.Value.Length;
    }
    extra.Info=$"{saved.Hits.Count} 个缺失路径  ·  {count} 个候选  ·  不自动关联";
    extra.Selected=true;
   }
   extra.Hash=Digest30(raw);
  }catch(OperationCanceledException){throw;}
   catch(Exception e){extra.Info="已跳过  ·  "+e.GetBaseException().Message;}
  return extra;
 }
 static Migration301 Preflight301(string path,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  if(eq(Norm(path),Norm(library)))throw new IOException("请选择另一份书房索引。");
  // ZIP 已有清单摘要；普通索引必须对同一批字节预览和提交，以免迁移途中读到被旧版替换的文件。
  (ShelfData book,int count,string digest) r;
  if(path.EndsWith(".zip",StringComparison.OrdinalIgnoreCase))r=ReadBundle30(path,false,ct);
  else{
   var bytes=Small301(path,128L*1024*1024);
   r=(Parse30(bytes),0,Digest30(bytes));Unbind30(r.book);
  }
  string stamp=r.digest;
  r.book.MigrationKey301="";
  var plan=new Migration301{Source=path,Preview=r.book,Stamp=stamp,Assets=r.count};
  // 仅对标准旧库文件探测相邻文件，不推测任意 ZIP 或手选历史快照的来源。
  if(eq(Path.GetFileName(path),"projects.json")){
   var set=r.book.Items.Select(x=>x.FileName).ToHashSet(Paths30);
   plan.History=ExtraCheck301(path+".bak",true,set,ct);
   plan.Cache=ExtraCheck301(Path.Combine(Path.GetDirectoryName(path),"media-search.json"),false,set,ct);
  }
  Rebase30(r.book,root);
  return plan;
 }
 static byte[] Selected301(Extra301 extra,bool history){
  if(extra?.Selected!=true)return null;
  var bytes=ReadExtra301(extra.PathName,history);
  if(extra.Hash!=Digest30(bytes))throw new IOException(extra.Name+"在预览后已改变，请重新检查。");
  return bytes;
 }
 sealed record Incoming301(ShelfData Book,byte[] History,byte[] Cache);
 static Incoming301 Prepare301(Migration301 plan,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  var history=Selected301(plan.History,true);var cache=Selected301(plan.Cache,false);
  ShelfData imported;
  if(plan.Zip)imported=ReadBundle30(plan.Source,true,ct,plan.Stamp).book;
  else{
   var bytes=Small301(plan.Source,128L*1024*1024);
   if(Digest30(bytes)!=plan.Stamp)throw new IOException("索引在预览后已更新，请重新预览。");
   imported=Parse30(bytes);
  }
  Unbind30(imported);Rebase30(imported,root);
  return new(imported,history,cache);
 }

 // 独立回退点不会被日常十次索引轮换淘汰。文件名限定为当前产品自己的三个数据文件。
 sealed record Checkpoint301(string Key,string IndexHash,string HistoryHash,string CacheHash);
 static void WriteBytes301(string file,byte[] bytes){
  using var f=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None);
  f.Write(bytes);f.Flush(true);
 }
 static void GuardDir301(string folder){
  Directory.CreateDirectory(folder);
  if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new IOException("不允许把迁移数据写到链接目录。");
 }
 static void ReplaceExtra301(string file,byte[] bytes){
  if(!Managed301.Contains(file,Paths30))throw new IOException("未知附属文件。");
  if(bytes==null){if(File.Exists(file))File.Delete(file);return;}
  string temp=Path.Combine(LibraryDir30,".transfer-"+Guid.NewGuid().ToString("N"));
  try{WriteBytes301(temp,bytes);File.Move(temp,file,true);}
  finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static Checkpoint301 Capture301(ShelfData before){
  GuardDir301(LibraryDir30);GuardDir301(Migrations301);
  var key=Guid.NewGuid().ToString("N");var folder=Name301(key);GuardDir301(folder);
  string Put(string path,byte[] raw){
   if(raw==null)return "";
   WriteBytes301(Path.Combine(folder,Path.GetFileName(path)),raw);return Digest30(raw);
  }
  // 第一次启动还没有 projects.json，也应能恢复成原本的空书房（含原主题、音量）。
  var raw=File.Exists(library)?Small301(library,128L*1024*1024):JsonSerializer.SerializeToUtf8Bytes(before,Compact30);
  Parse30(raw);
  var stamp=new Checkpoint301(key,Put(library,raw),
    Put(library+".bak",File.Exists(library+".bak")?ReadExtra301(library+".bak",true):null),
    Put(memoryFile,File.Exists(memoryFile)?ReadExtra301(memoryFile,false):null));
  WriteBytes301(Path.Combine(folder,"manifest.json"),JsonSerializer.SerializeToUtf8Bytes(stamp));
  return stamp;
 }
 static Incoming301 ReadCheckpoint301(string key){
  var folder=Name301(key);
  var stamp=JsonSerializer.Deserialize<Checkpoint301>(Small301(Path.Combine(folder,"manifest.json"),16384));
  if(stamp?.Key!=key)throw new InvalidDataException("回退点无效。");
  byte[] Get(string original,string hash,long limit){
   if(hash=="")return null;
   var raw=Small301(Path.Combine(folder,Path.GetFileName(original)),limit);
   if(Digest30(raw)!=hash)throw new InvalidDataException("回退文件校验未通过。");
   return raw;
  }
  var old=Parse30(Get(library,stamp.IndexHash,128L*1024*1024));
  return new(old,Get(library+".bak",stamp.HistoryHash,128L*1024*1024),Get(memoryFile,stamp.CacheHash,4L*1024*1024));
 }
 static void RestoreExtras301(Incoming301 state){
  ReplaceExtra301(library+".bak",state.History);
  ReplaceExtra301(memoryFile,state.Cache);
 }
 // 以主索引的原子替换为提交点。中途退出时，下次启动只需核对主索引上的本地提交编号。
 sealed record Pending301(string Backup,string Commit);
 static void RecoverTransfer301(){
  if(!File.Exists(Journal301))return;
  var ticket=JsonSerializer.Deserialize<Pending301>(Small301(Journal301,16384));
  if(ticket==null||!Guid.TryParseExact(ticket.Commit,"N",out _))throw new IOException("迁移日志不完整，请保留 Library 目录。");
  if(!File.Exists(library)||ReadData30(library).LastCommit301!=ticket.Commit)
   RestoreExtras301(ReadCheckpoint301(ticket.Backup));
  File.Delete(Journal301);
 }
 void Install301(Incoming301 incoming,bool undo){
  if(worker30!=null||scanning||copyJob!=null||!Write())throw new IOException("请等待当前任务完成后再试。");
  if(File.Exists(Journal301))throw new IOException("上次迁移尚未收尾，请重启后重试。");
  if(Stamp30(library)!=lastIndex30)throw new IOException("书房索引已在外部改变，请重新打开。");
  var before=Capture301(data);
  var next=incoming.Book;
  // 回退前同样给当前资料留一份独立副本。恢复时不重绑可能已过时的启动器或自动写盘目标。
  Unbind30(next);Rebase30(next,root);NormalizeVersions30(next);
  next.MigrationKey301=undo?"":before.Key;
  next.LastCommit301=Guid.NewGuid().ToString("N");
  var temp=Path.Combine(Migrations301,before.Key,"pending.tmp");
  WriteBytes301(temp,JsonSerializer.SerializeToUtf8Bytes(new Pending301(before.Key,next.LastCommit301)));
  File.Move(temp,Journal301);
  try{
   RestoreExtras301(incoming);
   Persist30(next);
  }catch{
   RecoverTransfer301();throw;
  }
  // 若日志清理失败，重启时按已提交编号收尾，不因清理失败把成功的索引误回滚。
  try{File.Delete(Journal301);}catch(IOException){}catch(UnauthorizedAccessException){}
  ActivateLibrary301(next,undo?"已回到迁移前，自动任务暂停。":"迁移完成，自动任务暂停。");
 }
}
public sealed partial class ShelfData {
 public string LastCommit301 {get;set;}="";
}
