// 目录关注与后台备份在书房运行期间生效。默认不监控、不备份。
// 工作者只处理文件路径或数据快照；所有 UI 集合修改回到 Dispatcher。取消后保留已核验的副本。
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Threading;
namespace Angel;

public sealed partial class TrackFile{
 public string Milestone30 {get;set;}="";
}
public partial class Study {
 readonly DispatcherTimer servicesTimer30=new(){Interval=TimeSpan.FromMinutes(2)};
 CancellationTokenSource worker30;
 bool closeAfter30;
 string serviceInfo30="目录变更和备份任务只在书房运行时检查。";
 DateTime lastScan30;
 // 大库若每两分钟为每首曲子探测 4 个目录 × 所有后缀，会持续唤醒离线盘。
 // 显式关联每轮都核对。未关联的自动发现分批轮转，手动请求则完整刷新。
 int autoAudioCursor40;
 static TrackFile[] AudioBatch40(List<TrackFile> items,bool all,ref int cursor){
  var pending=items.Where(x=>string.IsNullOrEmpty(x.Audio)).ToArray();
  if(all||pending.Length<=200){cursor=0;return items.Where(x=>x.Audio!="!").ToArray();}
  var result=items.Where(x=>!string.IsNullOrEmpty(x.Audio)&&x.Audio!="!").ToList();
  cursor%=pending.Length;
  for(int i=0;i<200;i++)result.Add(pending[(cursor+i)%pending.Length]);
  cursor=(cursor+200)%pending.Length;
  return result.ToArray();
 }
 List<string> serviceLog30=new();
 Dictionary<string,string> renames30=new(Paths30);
 static string Fingerprint30(string file,CancellationToken ct){
  using var fs=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read,131072,FileOptions.SequentialScan);
  using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  byte[] buffer=System.Buffers.ArrayPool<byte>.Shared.Rent(131072);
  try{int n;while((n=fs.Read(buffer,0,buffer.Length))>0){ct.ThrowIfCancellationRequested();hash.AppendData(buffer,0,n);}return Convert.ToHexString(hash.GetHashAndReset());}
  finally{System.Buffers.ArrayPool<byte>.Shared.Return(buffer);}
 }
 TrackFile MergeNew30(IEnumerable<TrackFile> items,bool manual){
  var existing=data.Items.ToDictionary(i=>i.FileName,Paths30);
  var hidden=data.Hidden.ToHashSet(Paths30);
  int start=existing.Count;TrackFile first=null;
  foreach(var entry in items){
   var path=entry.FileName;
   if(!Allowed(path)||(!manual&&hidden.Contains(path)))continue;
   if(!existing.TryGetValue(path,out var x)){existing[path]=x=entry;data.Items.Add(x);if(manual)hidden.Remove(path);}
   first??=x;
  }
  if(existing.Count!=start){data.Hidden=hidden.ToList();Save();}
  return first;
 }
 // 不跟随卷联接、不扫描内部资料和备份目录。显式选择的根也遵守目录边界。
 static HashSet<string> DirectorySet30(string[] roots,CancellationToken ct){
  var result=new HashSet<string>(Paths30);var visited=new HashSet<string>(Paths30);
  var dirs=new Stack<string>(roots);
  var options=new EnumerationOptions{IgnoreInaccessible=true,AttributesToSkip=FileAttributes.Hidden|FileAttributes.ReparsePoint|FileAttributes.System};
  while(dirs.TryPop(out var dir)){
   ct.ThrowIfCancellationRequested();
   try{
    if(!LocalPath(dir)||!visited.Add(dir)||!Directory.Exists(dir)||Under30(home,dir)||eq(home,dir)||eq(LibraryDir30,dir)||Under30(LibraryDir30,dir)
       ||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;
    foreach(var sub in Directory.EnumerateDirectories(dir,"*",options)){
     ct.ThrowIfCancellationRequested();
     if(!Regex.IsMatch(Path.GetFileName(sub),@"^(Backups?|备份|PeakCache|ReaPeaks|ProjectTemplates|AngelSpiderLilyStage_1\.0_Win64|\.angel-restore-.*)$",RegexOptions.IgnoreCase))dirs.Push(sub);
    }
    foreach(var file in Directory.EnumerateFiles(dir,"*.rpp",options)){ct.ThrowIfCancellationRequested();if(Allowed(file))result.Add(Norm(file));}
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  return result;
 }
 sealed record IndexRow30(string File,DateTime Date,long Length,string Hash);
 sealed record IndexResult30(List<IndexRow30> Rows,Dictionary<string,string> Moves,int Reads,int Errors);
 // 仅尺寸或修改时间发生变化时重新散列。离线工程保持旧指纹，可在下次插盘后识别。
 static IndexResult30 Diff30(IndexRow30[] previous,string[] dirs,string[] hidden,CancellationToken ct){
  var files=DirectorySet30(dirs,ct);files.ExceptWith(hidden);
  var prior=previous.ToDictionary(r=>r.File,Paths30);
  files.UnionWith(prior.Keys);
  int reads=0,errors=0;
  var changed=new List<IndexRow30>();var missing=new List<IndexRow30>();
  foreach(var file in files){
   ct.ThrowIfCancellationRequested();prior.TryGetValue(file,out var old);
   try{
    var f=new FileInfo(file);
    if(!f.Exists){
     if(old!=null){
      missing.Add(old);
      if(old.Date!=default)changed.Add(old with {Date=default});
     }
     continue;
    }
    if((f.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)continue;
    if(old!=null&&old.Date==f.LastWriteTime&&old.Length==f.Length&&!string.IsNullOrEmpty(old.Hash))continue;
    var hash=Fingerprint30(file,ct);reads++;
    var date=f.LastWriteTime;var length=f.Length;f.Refresh();
    if(!f.Exists||date!=f.LastWriteTime||length!=f.Length){errors++;continue;}
    changed.Add(new(file,date,length,hash));
   }catch(IOException){errors++;}catch(UnauthorizedAccessException){errors++;}
  }
  // 两份完全相同的副本没有唯一身份，只给一对一命中的改名建议，未经确认绝不合并备注。
  var fresh=changed.Where(c=>!prior.ContainsKey(c.File)).ToLookup(c=>c.Hash);
  var moves=new Dictionary<string,string>(Paths30);
  foreach(var group in missing.Where(i=>!string.IsNullOrEmpty(i.Hash)).GroupBy(i=>i.Hash)){
   if(group.Count()!=1||fresh[group.Key].Count()!=1)continue;
   moves[group.First().File]=fresh[group.Key].First().File;
  }
  return new(changed,moves,reads,errors);
 }
 int ApplyDiff30(IndexResult30 result){
  var map=data.Items.ToDictionary(x=>x.FileName,Paths30);
  int initial=map.Count;renames30=result.Moves;
  var pending=renames30.Values.ToHashSet(Paths30);
  foreach(var row in result.Rows){
   if(pending.Contains(row.File))continue;
   if(!map.TryGetValue(row.File,out var x)){
    if(data.Hidden.Contains(row.File,Paths30))continue;
    data.Items.Add(x=new TrackFile{FileName=row.File});map[x.FileName]=x;
   }
   x.Modified=row.Date;x.CachedModified30=row.Date;x.CachedSize30=row.Length;x.Identity30=row.Hash;
  }
  // 首屏通常停留在首页。此时列表可以保留同一个对象，WPF 不会再次派发选中变化事件。
  if(selected!=null&&result.Rows.Any(row=>eq(row.File,selected.FileName)))RefreshAvailability30(selected);
  if(result.Rows.Count>pending.Count){
   Save();
   if(activePage==Library&&!Memo.IsKeyboardFocused&&!Category.IsKeyboardFocused)RefreshList(selected);
   else if(activePage==Landing)HomePage(null,null);
  }
  return map.Count-initial;
 }
 void StartServices30(){
  if(welcome30!="")Say(welcome30);
#if !DEBUG
  servicesTimer30.Tick+=async(_,_)=>{if(!data.Paused30&&copyJob==null&&!Sheet.IsVisible&&!scanning)await RunServices30(false,false);};
  servicesTimer30.Start();
  Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(async()=>await RunServices30(false,false)));
#endif
 }
 // 手动刷新不隐式打开自动备份。运行中更换目录会在下次检查生效。
 async Task RunServices30(bool manual,bool verifyOnly){
  if(worker30!=null||copyJob!=null||scanning||closeAfter30)return;
  worker30=new();RefreshBell60();var ct=worker30.Token;var book=data;
  var logs=new List<string>();serviceInfo30=verifyOnly?"正在校验备份…":"正在检查工程目录…";ServiceLabel30();
  try{
   if(!verifyOnly){
    var previous=book.Items.Select(i=>new IndexRow30(i.FileName,i.Modified,i.CachedSize30,i.Identity30)).ToArray();
    var roots=(manual||!book.Paused30)?book.Watch30.ToArray():Array.Empty<string>();var hidden=book.Hidden.ToArray();
    var audioWatch=AudioBatch40(book.Items,manual,ref autoAudioCursor40).Select(x=>(item:x,path:x.FileName,audio:x.Audio)).ToArray();
    var result=await Task.Run(()=>Diff30(previous,roots,hidden,ct),ct);
    // 工作线程不访问绑定中的对象；只跟踪已明确关联或按文件名找到的导出。不会解析音频正文。
    var stamps=await Task.Run(()=>ExportDates40(audioWatch.Select(v=>(v.path,v.audio)),ct),ct);
    ct.ThrowIfCancellationRequested();if(book!=data)return;
    int fresh=ApplyDiff30(result);
    if((manual||!book.Paused30)&&book.WatchFolders70.Count!=0)await ProbeWatch70(book,ct);
    if(book!=data)return;
    if(fresh>0||result.Reads>0)InvalidateInbox50();lastScan30=DateTime.Now;
    for(int i=0;i<audioWatch.Length;i++){
     var v=audioWatch[i];
     if(stamps[i]!=default&&v.item.FileName==v.path&&v.item.Audio==v.audio&&v.item.ExportStamp40!=stamps[i]){
      v.item.ExportStamp40=stamps[i];Save();
     }
    }
    await WatchIdeas50(ct);if(pendingIdeas50.Count>0)logs.Add($"灵感阁有 {pendingIdeas50.Count} 条候选。");
    logs.Add($"新增 {fresh} 个工程，读取 {result.Reads} 个变化文件，待核对改名 {result.Moves.Count} 项，暂时跳过 {result.Errors} 项。");
    foreach(var dir in roots)if(!Directory.Exists(dir))logs.Add("关注目录离线　"+dir);
   }
   if(!data.Paused30||manual||verifyOnly){
    if(!verifyOnly&&(book.Daily30||book.Milestone30))await AutoBackup30(logs,ct);
    if(verifyOnly||book.Verify30&&book.Verified30<DateTime.Now.AddDays(-7))await VerifyArchives30(logs,ct);
   }
   serviceInfo30=DateTime.Now.ToString("HH:mm")+"   "+string.Join("  ",logs.Take(2));
   if(renames30.Count>0&&!Sheet.IsVisible)Say("找到 "+renames30.Count+" 项可能改名或移动的工程，请到设置里核对。");
  }catch(OperationCanceledException){serviceInfo30="任务已停止。已完成的副本保留，可再次运行。";}
  catch(Exception ex){Error40("索引检查",ex);serviceInfo30="本次检查未完成　"+ex.GetBaseException().Message;logs.Add(serviceInfo30);}
  finally{
   worker30.Dispose();worker30=null;RefreshBell60();serviceLog30=logs;ServiceLabel30();
   if(closeAfter30){closeAfter30=false;_=Dispatcher.BeginInvoke(new Action(Close));}
  }
 }
 // 每日只处理发生变化且今天未建立过副本的工程。待交付为独立触发点，同一份文件不会重复打包。
 async Task AutoBackup30(List<string> log,CancellationToken ct){
  var dirs=new[]{data.BackupFolder,data.Mirror30}.Where(f=>!string.IsNullOrWhiteSpace(f)).Distinct(Paths30).ToArray();
  if(string.IsNullOrWhiteSpace(data.BackupFolder)){log.Add("请先设置自动备份目录。");return;}
  var live=new List<string>();
  foreach(var dir in dirs){
   ct.ThrowIfCancellationRequested();
   try{
    SafeDestination(dir);
    if(new DriveInfo(Path.GetPathRoot(dir)).AvailableFreeSpace<512L*1024*1024){log.Add("可用空间低于 512 MiB，暂停写入　"+dir);continue;}
    live.Add(dir);
   }catch(Exception e){log.Add(dir+"　"+e.Message);}
  }
  var initial=data.Items.ToArray();int made=0;
  var copies=data.SavedCopies.Where(c=>!c.Native&&c.Failure==""&&File.Exists(c.PathName)).ToLookup(c=>c.Origin,Paths30);
  foreach(var item in initial){
   ct.ThrowIfCancellationRequested();if(item.Modified==default)continue;
   bool pending=data.Milestone30&&item.Status=="待交付"&&item.Milestone30!="待交付";
   if(item.Status!="待交付"&&item.Milestone30!=""){item.Milestone30="";Save();}
   bool complete=live.Count==dirs.Length;
   foreach(var dir in live){
    var recent=copies[item.FileName].Where(c=>eq(Path.GetDirectoryName(c.PathName),dir)).OrderByDescending(c=>c.Created).FirstOrDefault();
    // 恢复较旧的 RPP 也是一次变化，不能因为备份时间较新就永久跳过。
    if(recent!=null&&recent.SourceUtc==item.Modified.ToUniversalTime()&&(!pending||recent.Created.ToLocalTime().Date==DateTime.Today))continue;
    if(!pending&&(!data.Daily30||recent?.Created.ToLocalTime().Date==DateTime.Today))continue;
    if(!data.Items.Contains(item))break;
    try{
     var job=CopyData30(new ShelfData{Items=[item]}).Items[0];
     var plan=await PlanCopy(job,Snapshot,ct);
     var completed=await Task.Run(()=>Build(plan,dir,ct),ct);
     RememberCopy(completed);made++;
    }catch(Exception ex)when(ex is not OperationCanceledException){log.Add(item.Title+"　"+ex.Message);complete=false;}
   }
   if(pending&&complete){item.Milestone30="待交付";Save();}
  }
  log.Insert(1<=log.Count?1:0,$"新建并校验 {made} 份工程备份。");
 }
 async Task VerifyArchives30(List<string> log,CancellationToken ct){
  int ok=0,bad=0;
  foreach(var c in data.SavedCopies.Where(x=>!x.Native).ToArray()){
   ct.ThrowIfCancellationRequested();
   try{
    var path=c.PathName;var digest=c.Digest;
    var verified=await Task.Run(()=>Validate(path,digest,ct),ct);
    c.ArchiveUtc50=verified.ArchiveUtc50;c.SourceHash50=verified.SourceHash50;c.MediaStamp50=verified.MediaStamp50;
    c.Failure="";c.Online=true;ok++;
   }catch(Exception ex)when(ex is not OperationCanceledException){bad++;c.Online=File.Exists(c.PathName);c.Failure=ex.Message;log.Add(c.Title+"　"+c.Failure);}
   c.Checked=DateTime.Now;Save();
  }
  data.Verified30=DateTime.Now;Save();log.Insert(0,$"通过 {ok} 份，异常或离线 {bad} 份。");
 }
 // 超出保留数时仅转移已登记且摘要未变的工程快照。归档、原生备份和未登记 ZIP 不在范围内。
 List<BookCopy> Retention30()=>data.SavedCopies.Where(c=>c.Kind==Snapshot&&c.Digest!=""&&c.Failure==""&&File.Exists(c.PathName))
  .GroupBy(c=>c.Origin+"\n"+Path.GetDirectoryName(c.PathName),Paths30)
  .SelectMany(g=>g.OrderByDescending(c=>c.Created).Skip(data.Keep30)).ToList();
 async Task Retire30(List<BookCopy> group,CancellationToken ct){
  foreach(var c in group){
   ct.ThrowIfCancellationRequested();
   if(!Retention30().Contains(c))continue;
   var folder=Path.Combine(Path.GetDirectoryName(c.PathName),"待清理");
   await Task.Run(()=>{
    Validate(c.PathName,c.Digest,ct);ct.ThrowIfCancellationRequested();
    Directory.CreateDirectory(folder);SafeDestination(folder);
    File.Move(c.PathName,Path.Combine(folder,Path.GetFileName(c.PathName)));
   },ct);
   data.SavedCopies.Remove(c);Save();
  }
 }
}
