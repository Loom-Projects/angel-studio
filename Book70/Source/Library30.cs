// 3.0 数据层。所有库操作仅限当前独立目录的 Library。项目文件和媒体永远不是保存目标。
// 读取旧库时保留原记录，缺失的 3.0 字段依赖属性初值。导入不自动启用后台写盘或连接程序。
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Win32;
namespace Angel;

public sealed partial class TrackFile {
 public DateTime CachedModified30 {get;set;}
 public long CachedSize30 {get;set;}
 public string Identity30 {get;set;}="";
}
public sealed partial class ShelfData {
 public int Schema30 {get;set;}=6;
 public string Base30 {get;set;}="";
 public string Program30 {get;set;}="";
 public string Workspace30 {get;set;}="";
 public bool ImportRecent30 {get;set;}
 public List<string> Watch30 {get;set;}=new();
 public bool Paused30 {get;set;}
 public bool Daily30 {get;set;}
 public bool Milestone30 {get;set;}
 public bool Verify30 {get;set;}
 public string Mirror30 {get;set;}="";
 public int Keep30 {get;set;}=10;
 public DateTime Verified30 {get;set;}
}
public partial class Study {
 static string LibraryDir30=>Path.GetDirectoryName(library);
 static string History30=>Path.Combine(LibraryDir30,"History");
 static readonly StringComparer Paths30=StringComparer.OrdinalIgnoreCase;
 static readonly JsonSerializerOptions Compact30=new(){Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
 string welcome30="";
 (long Size,long Utc) lastIndex30;
 static (long,long) Stamp30(string p){
  var f=new FileInfo(p);return f.Exists?(f.Length,f.LastWriteTimeUtc.Ticks):default;
 }
 // 不将缺失 Items 的 {} 当作有效空库。坏条目不能拖到 UI 绑定期间才抛出空引用。
 static ShelfData Parse30(byte[] raw){
  using var doc=JsonDocument.Parse(raw);
  if(doc.RootElement.ValueKind!=JsonValueKind.Object||!doc.RootElement.TryGetProperty("Items",out var items)||items.ValueKind!=JsonValueKind.Array)
   throw new InvalidDataException("文件缺少工程列表。");
  var d=JsonSerializer.Deserialize<ShelfData>(raw)??throw new InvalidDataException("索引内容为空。");
  if(d.Schema30>8)throw new NotSupportedException("这是更新版本的书房索引，请使用对应版本打开。");
  NormalizeDesk70(d);d.Ideas??=[];d.Hidden??=[];d.Watch30??=[];d.SavedCopies??=[];d.SmartFolders??=[];
  // 旧版可以没有规则，已有规则或任务的结构损坏则进入恢复流程，避免静默丢失用户输入。
  foreach(var rule in d.SmartFolders){
   if(rule==null||string.IsNullOrWhiteSpace(rule.Name))throw new InvalidDataException("智能收藏夹记录不完整。");
   rule.Preset??="all";rule.Group??="";rule.Tag??="";rule.Status??="";rule.Keyword??="";
  }
  var seen=new HashSet<string>(Paths30);
  foreach(var i in d.Items){
   if(i==null||!Allowed(i.FileName)||!seen.Add(Norm(i.FileName)))throw new InvalidDataException("索引中含重复或无效的工程路径。");
   i.Note??="";i.Tags??="";i.Group??="";i.Status??="未分类";i.Audio??="";i.Cover??="";i.Family??="";i.Space??="";
   i.ProjectTasks??=[];i.Dossier??=new();i.SourceIdeaId??="";i.Modified=i.CachedModified30;
   if(i.ProjectTasks.Any(t=>t==null||t.Name==null))throw new InvalidDataException("工程任务记录不完整。");
  }
  if(d.Ideas.Any(i=>i==null)||d.SavedCopies.Any(c=>c==null||string.IsNullOrWhiteSpace(c.PathName)))throw new InvalidDataException("灵感或副本记录不完整。");
  foreach(var n in d.Ideas){
   n.Files??=[];n.Files.RemoveAll(string.IsNullOrWhiteSpace);n.Project??="";n.Title??="";n.Text??="";
   n.Links??=[];n.RelatedIds??=[];n.Links.RemoveAll(string.IsNullOrWhiteSpace);n.RelatedIds.RemoveAll(string.IsNullOrWhiteSpace);
   if(string.IsNullOrWhiteSpace(n.Id))n.Id=Guid.NewGuid().ToString("N");
  }
  d.Watch30.RemoveAll(p=>string.IsNullOrWhiteSpace(p)||!LocalPath(p));
  d.Hidden.RemoveAll(string.IsNullOrWhiteSpace);
  d.Base30??="";d.Program30??="";d.Workspace30??="";d.Mirror30??="";d.BackupFolder??="";
  d.Keep30=Math.Clamp(d.Keep30,1,100);d.Volume=Math.Clamp(d.Volume,0,1);
  Normalize40(d);
  NormalizeFlow45(d);NormalizeReview45(d);NormalizeWorks45(d);NormalizeMemory50(d);NormalizeInbox50(d);NormalizeWalls60(d);NormalizeListen50(d);
  return d;
 }
 static ShelfData CopyData30(ShelfData d)=>Parse30(JsonSerializer.SerializeToUtf8Bytes(d,Compact30));
 static ShelfData ReadData30(string file){
  if(new FileInfo(file).Length>128L*1024*1024)throw new InvalidDataException("索引大于 128 MiB，请检查文件。");
  return Parse30(File.ReadAllBytes(file));
 }
 static IEnumerable<string> HistoryFiles30(){
  if(Directory.Exists(History30)){
   foreach(var f in Directory.GetFiles(History30,"s-*.json").Where(f=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f),@"^s-\d{21}-[0-9a-f]{8}\.json$")).OrderDescending())yield return f;
  }
  if(File.Exists(library+".bak"))yield return library+".bak";
 }
 // 读损坏索引时绝不先写默认对象。只有用户同意后才把原始字节移入隔离文件。
 static (ShelfData Book,string Source) Best30(){
  foreach(var f in HistoryFiles30())try{return (ReadData30(f),f);}catch(Exception e)when(e is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException){}
  return (null,"");
 }
 ShelfData LoadLibrary30(){
  Directory.CreateDirectory(LibraryDir30);
  // 先收尾上次被中断的附属文件操作，再决定是否需要从历史索引恢复。
  RecoverTransfer301();
  lastIndex30=Stamp30(library);
  ShelfData read=null;string error="";bool recovered=false;
  if(File.Exists(library)){
   try{read=ReadData30(library);}
   catch(Exception e)when(e is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or ArgumentException){error=e.Message;}
  }else if(!HistoryFiles30().Any())return new ShelfData{Base30=root};
  if(read==null){
   var (fallback,path)=Best30();
   string detail=fallback==null?"没有可用快照。是否保留故障文件并新建空库？":$"找到 {File.GetLastWriteTime(path):yyyy-MM-dd HH:mm} 的可用快照，含 {fallback.Items.Count} 个工程、{fallback.Ideas.Count} 条灵感。是否恢复？";
   if(MessageBox.Show("当前索引无法读取。"+error+"\n\n"+detail+"\n取消将直接退出，不改动原文件。","彼岸书房 · 恢复索引",MessageBoxButton.OKCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel)!=MessageBoxResult.OK)
    throw new OperationCanceledException("已取消恢复。");
   if(File.Exists(library))File.Move(library,library+".damaged-"+Guid.NewGuid().ToString("N"));
   lastIndex30=default;read=fallback??new ShelfData();recovered=true;
   welcome30="已恢复书房，原故障文件保留在 Library 目录。";
  }
  // 跨盘恢复必须先使用旧锚点再保存，否则 Persist30 会把尚未迁移的路径当作新路径。
  bool relocated=Rebase30(read,root);
  if(relocated)welcome30="检测到目录变动，已暂停自动备份和目录关注。请在设置里核对路径。";
  // 无编辑直接退出时也必须保留暂停状态。否则下次回到原盘符会误用之前的启动和备份目标。
  if(recovered||relocated){Unbind30(read);Persist30(read);}
  return read;
 }
 static bool Rebase30(ShelfData read,string destination){
  // 整个携带目录搬走时只自动重定向确实随库移动的内部资源，外部盘符需要预览确认。
  if(!string.IsNullOrEmpty(read.Base30)&&!eq(destination,read.Base30)){
   var old=read.Base30;
   string Shift(string path){
    if(string.IsNullOrEmpty(path)||!LocalPath(path)||!LocalPath(old)||!Within(old,path))return path;
    var local=Path.Combine(destination,Path.GetRelativePath(old,path));
    return File.Exists(local)||Directory.Exists(local)?local:path;
   }
   MapLocations30(read,Shift);
   Unbind30(read);read.Base30=destination;
   return true;
  }
  return false;
 }
 // 先写入同卷私有临时文件，再原子替换。失败则保留内存中的未保存状态，不能吞掉外部改动。
 void Persist30(ShelfData next){
  Directory.CreateDirectory(History30);
  if(Stamp30(library)!=lastIndex30)throw new IOException("索引被外部修改。请先导出个人数据，避免覆盖其他版本。");
  next.Base30=root;
  next.Schema30=8;
  // 仅跟踪当前库的变化。迁移/恢复不是“今天创作了整个旧库”。
  if(ReferenceEquals(data,next))Observe40(next);
  foreach(var item in next.Items)item.CachedModified30=item.Modified;
  string token=Guid.NewGuid().ToString("N"),temp=Path.Combine(LibraryDir30,".writing-"+token);
  try{
   using(var fs=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    JsonSerializer.Serialize(fs,next,Compact30);
    if(fs.Length>128L*1024*1024)throw new IOException("索引超过可读取的大小限制。");
    fs.Flush(true);
   }
   if(Stamp30(library)!=lastIndex30)throw new IOException("保存期间索引被修改，请先导出个人数据。");
   if(File.Exists(library)){
    var snapshot=Path.Combine(History30,$"s-{DateTime.UtcNow:yyyyMMddHHmmssfffffff}-{token[..8]}.json");
    File.Replace(temp,library,snapshot);
   }else File.Move(temp,library);
   lastIndex30=Stamp30(library);
   Index45(next,ReferenceEquals(next,data)||undoing45);
   // 保留最近十次原始索引。只淘汰自行命名的历史副本，不清理旧版 .bak 或项目备份。
   try{foreach(var old in HistoryFiles30().Where(f=>f!=library+".bak").Skip(10))File.Delete(old);}
   catch(Exception e)when(e is UnauthorizedAccessException or IOException){welcome30="旧索引快照暂时无法清理。";}
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 // 在已核对的新数据完整落盘后才切换视图。未同步完成时禁止覆盖目录任务的结果。
 void CommitLibrary30(ShelfData next,string message){
  if(worker30!=null||scanning){Say("请先停止后台任务，完成后再试。");return;}
  try{
   if(!Write())return;
   Rebase30(next,root);
   Persist30(next);
   ActivateLibrary301(next,message);
  }catch(Exception e){Dialog("未能切换工程库",e.GetBaseException().Message);}
 }
 // 手动恢复、迁移和批量重新定位共用一处界面重载入口。调用前必须已完成磁盘提交。
 void ActivateLibrary301(ShelfData next,string message){
   EndSession50();timelineId50="";batch50.Clear();pendingIdeas50.Clear();ideaSearch50="";ResetRoute45();
   delay.Stop();modified=false;
   StopAudio();LeaveListen30();checkJob?.Cancel();analysis?.Cancel();heroRead?.Cancel();
   data=next;selected=null;idea=null;renames30.Clear();NormalizeVersions30();night=data.Theme!="day";
   SeedJournal40();ForgetAnalysis40();
   current=profiles.FirstOrDefault(p=>p.id==data.DefaultSpace)??profiles.First();
   Paint();ShowTarget();UpdateMotion();ViewMode();Volume.Value=data.Volume;
   ResetView();UpdateVisual30();HomePage(null,null);Say(message);
   _=RunServices30(false,false);
 }
 void Closing30(object sender,CancelEventArgs e){
  if(copyJob!=null){copyJob.Cancel();e.Cancel=true;return;}
  if(worker30!=null){closeAfter30=true;worker30.Cancel();e.Cancel=true;return;}
  checkJob?.Cancel();LeaveFinder();DismissMenu();
  if(!Write()&&MessageBox.Show(this,"索引更新失败，仍然退出吗？","书房",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes){e.Cancel=true;return;}
  servicesTimer30.Stop();LeaveListen30();
  // 退出缓存清理为本机可选项。复用双重核对，不清除未识别文件或离线副本。清理失败不阻止退出。
  if(data.CleanOnExit60)try{Purge40(LibraryDir30,CacheEntries40(LibraryDir30));}catch(Exception ex){Error40("退出清理",ex);}
 }
 void Go30(Grid page,Button nav,string title){ShowPage(page,nav,page==ListenRoot?"loop":"reading");Say(title);}
 void DossierClick(object s,RoutedEventArgs e){if(selected!=null)OpenDossier(selected);}
 void ListenClick(object s,RoutedEventArgs e){if(selected!=null)ListenFrom(selected);}
 void PickTarget30(string choice){
  try{
   if(choice.StartsWith("选择")){
    var picker=new OpenFileDialog{Title="选择已有的主程序",Filter="REAPER 程序|reaper.exe"};
    if(picker.ShowDialog(this)!=true)return;
    ReaperLocation.Validate(picker.FileName);data.Program30=picker.FileName;data.Workspace30="";
   }else if(choice.StartsWith("连接")){
    var picker=new OpenFolderDialog{Title="选择已有工作台根目录（包含 Open.lua 和 Profile）"};
    if(picker.ShowDialog(this)!=true)return;
    var path=picker.FolderName;
    foreach(var relative in new[]{"Open.lua",@"Profile\reaper.ini",@"Profile\Scripts\AngelWorkspace\main.lua"})
     if(!File.Exists(Path.Combine(path,relative)))throw new IOException("目录中未找到 "+relative);
    ReaperLocation.Validate(ReaperLocation.Resolve(path));data.Workspace30=path;data.Program30="";
   }else{data.Workspace30=data.Program30="";data.ImportRecent30=false;}
   ShowTarget();Save();Say("启动目标已更新。整理、试听和备份不需要启动外部程序。");
   if(activePage==SettingsRoot)DrawSettings30();
  }catch(Exception ex){Dialog("无法连接所选程序",ex.Message);}
 }
}
