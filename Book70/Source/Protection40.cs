// 4.0 本机维护。只读检查本地卷、容量及用户指定的离线更新目录。不会自动获取、运行安装包或发送报告。
// 原工程和备份永不作为写入目标；清理只接受可再生缓存的严格文件名和本次已预览的路径。
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
namespace Angel;
public sealed record Disk40(string Root,string Key,string Label);
public sealed partial class ShelfData {
 public List<Disk40> Disks40 {get;set;}=[];
 public string UpdateDir40 {get;set;}="";
 public bool AutoCheck40 {get;set;}
 public bool CleanOnExit60 {get;set;}
 public int SpaceLimit40 {get;set;}=2;
}
public partial class Study {
 const long GiB40=1024L*1024*1024;
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool GetVolumeInformationW(string root,StringBuilder label,int labelSize,out uint serial,out uint maxName,out uint flags,StringBuilder fs,int fsSize);
 // 卷序号可能重复或因格式化而改变，只能用作候选排序线索。索引只保存加摘要后的标识。
 static Disk40 ReadDisk40(string location){
  try{
   string drive=Path.GetPathRoot(location);
   if(new DriveInfo(drive).DriveType is not (DriveType.Fixed or DriveType.Removable))return null;
   var label=new StringBuilder(261);var fs=new StringBuilder(64);
   if(!GetVolumeInformationW(drive,label,label.Capacity,out var number,out _,out _,fs,fs.Capacity)||number==0)return null;
   var key=Digest30(Encoding.UTF8.GetBytes(number.ToString("X8")+"/"+fs));
   return new(drive,key,label.Length==0?"本地卷":label.ToString());
  }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException){return null;}
 }
 bool SameDisk40(string old,string current){
  var disk=ReadDisk40(current);
  return disk!=null&&data.Disks40.Any(d=>eq(d.Root,Path.GetPathRoot(old))&&d.Key==disk.Key);
 }
 string[] Roots40()=>data.Items.Select(x=>x.FileName).Concat(data.Watch30).Concat([root,data.Mirror30,data.BackupFolder])
  .Where(s=>!string.IsNullOrWhiteSpace(s)&&LocalPath(s)).Select(Path.GetPathRoot).Distinct(Paths30).ToArray();
 static string Space40(string location,int limit,out bool low){
  low=false;
  try{
   var drive=new DriveInfo(Path.GetPathRoot(location));
   if(drive.DriveType is not (DriveType.Fixed or DriveType.Removable)||!drive.IsReady)return drive.Name+"  未连接";
   var free=drive.AvailableFreeSpace;low=free<Math.Max(1,limit)*GiB40;
   return drive.Name+"  "+(low?"空间不足 · ":"")+"可用 "+Bytes(free)+"  /  "+Bytes(drive.TotalSize);
  }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException){return "无法读取磁盘信息";}
 }
 // 日志仅记录本地时间、操作和异常类型，省略工程绝对路径、用户备注、插件清单和灵感正文。
 static string MaintenanceLog40=>Path.Combine(LibraryDir30,"maintenance.log");
 static void Error40(string area,Exception e){
  try{
   if(!Directory.Exists(LibraryDir30))return;
   var f=new FileInfo(MaintenanceLog40);
   if(f.Exists&&(f.Attributes.HasFlag(FileAttributes.ReparsePoint)||f.Length>1024*1024))return;
   File.AppendAllText(f.FullName,$"{DateTime.Now:s}   {area}   {e.GetBaseException().GetType().Name}   {e.GetBaseException().HResult:X8}\n");
  }catch(Exception){/* 日志不能覆盖原错误。 */}
 }
 string Diagnostics40(){
  var report=new StringBuilder();
  report.AppendLine("彼岸书房 7.0 · 本地诊断").AppendLine(DateTime.Now.ToString("s")).AppendLine(Environment.OSVersion.ToString());
  report.AppendLine("运行时 "+Environment.Version+"  "+RuntimeInformation.ProcessArchitecture);
  report.AppendLine($"工程 {data.Items.Count}，离线 {data.Items.Count(x=>x.Modified==default)}，灵感 {data.Ideas.Count}，备份登记 {data.SavedCopies.Count}");
  report.AppendLine($"索引版本 {data.Schema30}，自动任务暂停 {data.Paused30}，外部目标已设 {host!=""}");
  report.AppendLine($"窗口 {(int)ActualWidth} × {(int)ActualHeight}，主题 {data.Theme}，动效 {data.Motion}");
  foreach(var s in Roots40())report.AppendLine(Space40(s,data.SpaceLimit40,out _));
  if(File.Exists(MaintenanceLog40)&&new FileInfo(MaintenanceLog40).Length<=1100000)
   foreach(var line in File.ReadLines(MaintenanceLog40).Where(l=>Regex.IsMatch(l,@"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d   [\p{L}]+   [\w]+   [0-9A-F]{8}$")).TakeLast(40))report.AppendLine(line);
  return report.ToString();
 }
 void DiagPreview40(){
  var summary=Diagnostics40();
  Dialog("诊断报告","只在本机保存。请先检查下方内容。",summary,"保存报告",()=>{
   var d=new SaveFileDialog{FileName="书房诊断-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt",Filter="纯文本|*.txt"};
   if(d.ShowDialog(this)!=true)return;
   try{WriteBytes301(d.FileName,Encoding.UTF8.GetBytes(summary));Say("诊断报告已保存。");}
   catch(Exception ex){Dialog("无法保存，请选择新文件名",ex.Message);}
  });
 }
 sealed record Cache40(string PathName,long Length,DateTime Date);
 static List<Cache40> CacheEntries40(string libraryFolder){
  var list=new List<Cache40>();
  var parent=Path.Combine(libraryFolder,"Cache");
  if(!Directory.Exists(libraryFolder)||new DirectoryInfo(libraryFolder).Attributes.HasFlag(FileAttributes.ReparsePoint)||!Directory.Exists(parent)||new DirectoryInfo(parent).Attributes.HasFlag(FileAttributes.ReparsePoint))return list;
  foreach(var (sub,ext) in new[]{("Jackets","png"),("Peaks","bin")}){
   var dir=new DirectoryInfo(Path.Combine(parent,sub));
   if(!dir.Exists||dir.Attributes.HasFlag(FileAttributes.ReparsePoint))continue;
   foreach(var f in dir.EnumerateFiles()){
    if(Regex.IsMatch(f.Name,@"^[0-9a-fA-F]{64}\."+ext+"$")&&(f.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))==0)
     list.Add(new(f.FullName,f.Length,f.LastWriteTimeUtc));
   }
  }
  return list;
 }
 static int Purge40(string folder,List<Cache40> preview){
  // 只清理同时出现在两次枚举中、时间和大小均未变化的文件。Covers、Voice 和 Imported 从不进入枚举。
  var planned=preview.ToHashSet();int count=0;
  foreach(var p in CacheEntries40(folder).Where(planned.Contains))
   try{File.Delete(p.PathName);count++;}catch(Exception e)when(e is IOException or UnauthorizedAccessException){Error40("缓存",e);}
  return count;
 }
 static long Footprint40(string folder){
  if(!Directory.Exists(folder))return 0;
  var settings=new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint|FileAttributes.Offline};
  return new DirectoryInfo(folder).EnumerateFiles("*",settings).Sum(f=>f.Length);
 }
 async Task SpacePreview40(){
  await Busy("统计个人资料空间",async ct=>{
   var sizes=await Task.Run(()=>{
    var stats=new List<string>{"当前索引　"+Bytes(Stamp30(library).Item1)};
    foreach(var folder in new[]{"History","Migrations","Cache","Voice","Covers","Imported"}){
     ct.ThrowIfCancellationRequested();stats.Add(folder+"　"+Bytes(Footprint40(Path.Combine(LibraryDir30,folder))));
    }
    return(stats,cache:CacheEntries40(LibraryDir30));
   },ct);
   return ()=>Dialog("个人资料占用",$"可再生缩略图和波形缓存共 {sizes.cache.Count} 项，约 {Bytes(sizes.cache.Sum(x=>x.Length))}。不清理封面原图、录音、备份及导入资料。",
    string.Join("\n",sizes.stats),sizes.cache.Count>0?"清理已列缓存":"",()=>{
     try{Say("已清理 "+Purge40(LibraryDir30,sizes.cache)+" 项缓存。");}catch(Exception ex){Dialog("部分清理未完成",ex.Message);}
    });
  });
 }
 // 更新源是用户选择的本地文件夹，可由用户的同步工具维护。只认版本清单，不执行其中任何命令。
 sealed record Release40(string Version,string Installer,string Sha256);
 static string CheckFeed40(string folder,CancellationToken ct){
  if(string.IsNullOrEmpty(folder)||!LocalPath(folder)||!Directory.Exists(folder))return "请先选择包含书房版本清单的本地目录。";
  var file=Path.Combine(folder,"书房版本.json");
  if(!File.Exists(file))return "更新目录中没有书房版本.json。";
  var release=JsonSerializer.Deserialize<Release40>(Small301(file,16384));
  if(!Version.TryParse(release?.Version,out var v)||!Regex.IsMatch(release.Installer??"",@"^彼岸书房\d+\.\d+(\.\d+)?-安装程序\.exe$"))
   throw new InvalidDataException("版本清单无效。");
  if(v<=typeof(Study).Assembly.GetName().Version)return "当前已是该目录中的最新版本。";
  string package=Path.Combine(folder,release.Installer);
  if(!Readable301(package,out _)||!eq(Fingerprint30(package,ct),release.Sha256))throw new InvalidDataException("新安装包缺失或摘要不符。");
  return "发现新版 "+v+"，摘要与清单相符。请在确认来源后退出书房，手动运行安装程序。";
 }
 string updateText40="";
 async Task CheckUpdates40(bool manual){
  var book=data;var dir=book.UpdateDir40;
  try{updateText40=await Task.Run(()=>CheckFeed40(dir,default));}
  catch(Exception ex){Error40("更新",ex);updateText40="无法检查版本，请核对更新目录和清单。";}
  if(data!=book||dir!=data.UpdateDir40)return;
  if(manual)Dialog("本地版本检查",updateText40,dir,Directory.Exists(dir)?"打开更新目录":"",()=>FolderView30(dir));
  else if(updateText40.StartsWith("发现新版"))Say(updateText40);
 }
 readonly DispatcherTimer maintenance40=new(){Interval=TimeSpan.FromMinutes(30)};
 void StartMaintenance40(){
  void Tick(){
   if(copyJob!=null||Sheet.IsVisible)return;
   foreach(var drive in Roots40()){
    var label=Space40(drive,data.SpaceLimit40,out var low);
    if(low){Say(label);break;}
   }
   if(data.AutoCheck40)_=CheckUpdates40(false);
   _=MaintainCache70();
  }
#if !DEBUG
  maintenance40.Tick+=(_,_)=>Tick();maintenance40.Start();
#endif
  Tick();
 }
 void Maintenance40(StackPanel panel){
  var c=SGroup30(panel,"可再生成的缓存","只清理缩略封面、波形和技术测量缓存。离线试听、原图、录音、备份、索引和迁移资料保留。再次浏览时会按需生成。");
  c.Children.Add(SBar30(SButton30("查看占用与清理",()=>_=SpacePreview40()),SButton30("清理策略与运行偏好",Runtime70)));
  var disk=SGroup30(panel,"磁盘与容量","记住本机卷标识后，迁移向导会优先推荐同一卷的新盘符。仍需核对相对路径，书房不会自行更改位置。");
  foreach(var root40 in Roots40()){
   var s=Space40(root40,data.SpaceLimit40,out bool low);
   var t=SText30(s+(SameDisk40(root40,root40)?"   ·   已记住":""));if(low)t.SetResourceReference(ForegroundProperty,"coral");disk.Children.Add(t);
  }
  Button threshold=null;threshold=SButton30("低于 "+data.SpaceLimit40+" GB 提醒",()=>Menu(threshold,["1","2","5","10","20","50"],value=>{
   data.SpaceLimit40=int.Parse(value);Save();DrawSettings30();
  }));
  disk.Children.Add(SBar30(threshold,SButton30("记住当前磁盘",()=>{
   var ready=Roots40().Select(ReadDisk40).Where(d=>d!=null).ToList();
   foreach(var d in ready){data.Disks40.RemoveAll(old=>eq(d.Root,old.Root));data.Disks40.Add(d);}
   Save();DrawSettings30();Say("已记住 "+ready.Count+" 个本机卷。");
  }),SButton30("忘记标识",()=>{data.Disks40.Clear();Save();DrawSettings30();})));
  var tools=SGroup30(panel,"数据保护","点击归档与备份中的「恢复演练」，将所选副本实际解开到新目录并检查路径。隐私遮屏只隐藏本窗口，不提供密码保护。");
  tools.Children.Add(SBar30(SButton30("归档与备份",()=>EnterVault(null)),SButton30("空间与缓存",()=>_=SpacePreview40()),
   SButton30("导出诊断报告",DiagPreview40),SButton30("隐私遮屏",TogglePrivacy40)));
  var updates=SGroup30(panel,"本地更新源","选择包含「书房版本.json」的目录。自动检查只在书房运行时进行，启动时及每 30 分钟各检查一次。不会联网下载或自动安装。");
  if(!string.IsNullOrEmpty(data.UpdateDir40))updates.Children.Add(SText30(data.UpdateDir40));
  updates.Children.Add(SBar30(SButton30("选择更新目录",()=>{
   var pick=new OpenFolderDialog{Title="选择可信的本地发行目录"};if(pick.ShowDialog(this)!=true)return;
   SafeDestination(pick.FolderName);data.UpdateDir40=pick.FolderName;Save();DrawSettings30();
  }),SButton30("检查更新",()=>_=CheckUpdates40(true)),SCheck30("自动检查",data.AutoCheck40,b=>data.AutoCheck40=b)));
 }
 sealed record Drill40(string Folder,string Message,bool Complete);
 static async Task<Drill40> Practice40(BookCopy copy,string folder,CancellationToken ct){
  // Recover 内置清单及逐文件校验，创建唯一目录。演练不调用 AddFile，不登记副本，也不打开工程。
  var restored=await Recover(copy,folder,ct);ct.ThrowIfCancellationRequested();
  var report=await Scan(restored.PathName,ct);ct.ThrowIfCancellationRequested();
  var success=report.Ok&&report.Missing==0&&report.Remote==0&&report.Problems.Count==0&&(copy.Kind!=Full||report.External==0);
  var text=report.Ok?$"{report.Tracks} 轨，{report.Items} 个片段，缺失 {report.Missing} 项，目录外 {report.External} 项，未核实 {report.Remote} 项。":report.Error;
  if(copy.Kind!=Full)text+="\n这是工程备份，可能仍依赖原来的素材位置。";
  else text+="\n已核对媒体归档的内部路径。";
  return new(Path.GetDirectoryName(restored.PathName),text+"\n未加载插件或音色库。演练结果保留在新目录，未收录到书房。",success);
 }
 void DrillClick40(object sender,RoutedEventArgs args){
  var copy=currentCopy;if(copy==null){Say("请先选择一个副本。");return;}
  var folder=PickFolder("选择演练结果位置，自动新建独立目录",null);if(folder==null)return;
  Dialog("恢复演练","校验并解开副本，扫描还原工程的媒体引用，不修改原件。",copy.Title+"\n"+folder,"开始演练",async()=>{
   await Busy("正在还原并核对工程",async ct=>{
    var result=await Task.Run(()=>Practice40(copy,folder,ct),ct);
    // 仅在解包及路径检查通过后记录本次演练，不把演练目录登记为原工程。
    return ()=>{
     if(result.Complete&&data.Items.FirstOrDefault(t=>eq(t.FileName,copy.Origin)) is {} target){target.LastPractice45=DateTime.Now;target.PracticeDigest50=copy.Digest;Save();}
     Dialog(result.Complete?"演练通过":"已恢复，仍需核对",result.Message,result.Folder,"查看目录",()=>FolderView30(result.Folder));
    };
   });
  });
 }
}
