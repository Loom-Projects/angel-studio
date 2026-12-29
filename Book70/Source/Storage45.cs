// 全库媒体地图与备份状态。复用工程整理的文本解析器，仅读取已收录的工程和实际引用文件。
// 离线盘保留最后一次成功扫描的结果，并始终标明时间；不把过期清单当作现场可用性证明。
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
namespace Angel;
public sealed partial class TrackFile {
 public DateTime LastPractice45 {get;set;}
 public string PracticeDigest50 {get;set;}="";
}
public partial class Study {
 sealed record Asset45(string File,long Bytes,bool External,bool Missing,bool Temporary);
 sealed record Dependency45(string Id,string File,DateTime Stamp,DateTime Time,string Tempo,string[] Plugins,List<Asset45> Files,int Remote,string SourceHash50="",string MediaStamp50="");
 Dictionary<string,Dependency45> mapRows45=new();
 static string Volume45(string s)=>!string.IsNullOrEmpty(s)&&LocalPath(s)?Path.GetPathRoot(s):"未识别";
 static bool Temporary45(string file)=>file.Split(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar).Any(s=>
  new[]{"Temp","Tmp","Downloads","临时","下载","$Recycle.Bin"}.Contains(s,Paths30));
 // 扫描结果只认本工程、当前路径和当前时间戳。缓存不携带插件状态数据和工程正文。
 async Task RefreshMap45(Action done){
  var owner=data;var list=data.Items.Select(x=>(Id:x.ProjectId,File:x.FileName)).ToArray();
  var volumes=list.Select(t=>Volume45(t.File)).Concat(data.SavedCopies.Select(c=>Volume45(c.PathName))).Distinct(Paths30).ToArray();
  await Busy("读取已收录工程的素材与插件清单",async ct=>{
   var disks=await Task.Run(()=>volumes.ToDictionary(v=>v,DiskNumbers50,Paths30),ct);
   var pending=new List<Dependency45>();
   foreach(var t in list){
    ct.ThrowIfCancellationRequested();
    var r=await Scan(t.File,ct);if(!r.Ok)continue;
    var row=await Task.Run(()=>{
     var outside=r.Outside.ToHashSet(Paths30);var missing=r.Lost.ToHashSet(Paths30);
     var files=new List<Asset45>();
     foreach(var f in r.Files){
      ct.ThrowIfCancellationRequested();
      long bytes=0;bool absent=missing.Contains(f);
      if(!absent)try{bytes=new FileInfo(f).Length;}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){absent=true;}
      files.Add(new(f,bytes,outside.Contains(f),absent,Temporary45(f)));
     }
     return new Dependency45(t.Id,t.File,r.Stamp,DateTime.Now,r.Tempo,r.Instruments40.ToArray(),files,r.Remote,Fingerprint30(t.File,ct),MediaMark50(t.File,r.Files));
    },ct);
    pending.Add(row);
   }
   return ()=>{
    if(owner!=data)return;
    disks50=disks;
    var paths=data.Items.ToDictionary(x=>x.ProjectId,x=>x.FileName);
    pending.RemoveAll(r=>!paths.TryGetValue(r.Id,out var f)||!eq(f,r.File)||File.GetLastWriteTimeUtc(f)!=r.Stamp);
    foreach(var p in pending)mapRows45[p.Id]=p;
    try{db45?.Transaction(()=>{foreach(var p in pending)db45.Query("INSERT OR REPLACE INTO media VALUES(?,?)",p.Id,JsonSerializer.Serialize(p,Compact30));});}
    catch(Exception ex){DbFailure45(ex);}
    done();Say($"已检查 {pending.Count} / {list.Length} 份工程，离线或变化的工程仅保留上次清单。");
   };
  });
 }
 void RestoreMap45(){
  if(mapRows45.Count!=0||db45==null)return;
  try{
   var valid=data.Items.ToDictionary(t=>t.ProjectId,t=>t.FileName);
   foreach(var row in db45.Query("SELECT id,rules FROM media")){
    if(!valid.TryGetValue(row[0],out string file))continue;
    var entry=JsonSerializer.Deserialize<Dependency45>(row[1]);
    if(entry!=null&&entry.Id==row[0]&&entry.Files!=null&&entry.Plugins!=null&&eq(entry.File,file))mapRows45[row[0]]=entry;
   }
  }catch(Exception e){Error40("读取素材索引",e);}
 }
 Dependency45 Cached45(TrackFile x)=>mapRows45.TryGetValue(x.ProjectId,out var row)&&eq(row.File,x.FileName)?row:null;
 bool Latest45(TrackFile x)=>Cached45(x) is {} row&&x.Modified!=default&&x.Modified.ToUniversalTime()==row.Stamp;
 // 所有数量按不同绝对路径计算，工程数使用持有引用的作品身份去重，不累加重复片段。
 List<(Asset45 Asset,List<TrackFile> List)> Links45(){
  RestoreMap45();
  return data.Items.SelectMany(t=>(Cached45(t)?.Files??[]).Select(f=>(f,t))).GroupBy(p=>p.f.File,Paths30)
   .Select(g=>(new Asset45(g.Key,g.Max(k=>k.f.Bytes),g.Any(k=>k.f.External),g.Any(k=>k.f.Missing),g.Any(k=>k.f.Temporary)),g.Select(p=>p.t).Distinct().ToList()))
   .OrderByDescending(g=>g.Item1.Missing).ThenByDescending(g=>g.Item2.Count).ToList();
 }
 StackPanel StorageHeader45(string name,Action refresh,string description){
  Panel45(name,description);
  var head=Head40(SettingsRoot,name,SButton30("重新扫描",()=>_=RefreshMap45(refresh),true),SButton30("返回管理",Manage45));
  var panel=new StackPanel();head.Children.Add(Scroll40(panel));
  RestoreMap45();
  var dates=data.Items.Select(Cached45).Where(r=>r!=null).Select(r=>r.Time).ToList();
  var summary=dates.Count==0?"首次使用请点「重新扫描」。只分析已收录工程。":
   $"已有 {dates.Count} / {data.Items.Count} 份清单　·　最近扫描 {dates.Max():yyyy.MM.dd HH:mm}　·　离线或旧记录 {dates.Count-data.Items.Count(Latest45)}";
  panel.Children.Add(SText30(summary));
  var nav=SBar30(SButton30("存储地图",DiskPage45,name=="存储地图"),SButton30("素材依赖",DependencyPage45,name=="素材依赖"),SButton30("备份体检",SafetyPage45,name=="备份体检"));
  nav.Margin=new Thickness(0,8,0,10);panel.Children.Add(nav);return panel;
 }
 void DiskPage45(){
  var list=StorageHeader45("存储地图",DiskPage45,"盘符反映记录中的位置，重接或换盘后请核对路径再更新。");
  var links=Links45();
  var drives=data.Items.Select(t=>t.FileName).Concat(links.Select(l=>l.Asset.File)).Concat(data.SavedCopies.Select(b=>b.PathName)).Append(root)
   .Select(Volume45).Distinct(Paths30).OrderBy(v=>v).ToList();
  foreach(var drive in drives){
   var media=links.Where(x=>eq(Volume45(x.Asset.File),drive)).ToList();
   var titles=data.Items.Where(t=>eq(Volume45(t.FileName),drive)).ToList();
   var available=Directory.Exists(drive);var count=data.SavedCopies.Count(x=>eq(Volume45(x.PathName),drive));
   var g=SGroup30(list,drive+"    "+(available?Space40(drive,data.SpaceLimit40,out _):"离线"),
    $"{titles.Count} 份工程　 ·　{media.Count} 个依赖文件　 ·　{Bytes(media.Sum(x=>x.Asset.Bytes))}　 ·　{count} 份备份");
   if(disks50.TryGetValue(drive,out var extents)&&extents.Length>0)g.Children.Add(SText30("Windows 磁盘号　"+string.Join("、",extents)));
   var affected=media.SelectMany(m=>m.List).Distinct().ToList();
   g.Children.Add(SText30("此盘媒体影响 "+affected.Count+" 份工程　"+string.Join("、",affected.Take(6).Select(x=>x.CardTitle30))));
   g.Children.Add(SBar30(SButton30("查看引用",()=>ShowAssets45(drive)),SButton30("迁移与恢复",()=>{section30=1;SettingsPage(null,null);})));
  }
 }
 void DependencyPage45()=>ShowAssets45("");
 void ShowAssets45(string filter){
  var list=StorageHeader45("素材依赖",()=>ShowAssets45(filter),"单击文件查看引用它的全部工程。书房不会移动或重新关联素材。");
  var source=Links45();
  var query=Input40(filter,"文件名、目录或工程",240);
  query.Width=220;query.MinWidth=140;
  bool risk=false,shared=false;
  var summary=SText30($"{source.Count} 项媒体　·　共用 {source.Count(g=>g.List.Count>1)}　·　外部 {source.Count(g=>g.Asset.External)}　·　临时目录 {source.Count(g=>g.Asset.Temporary)}　·　缺失 {source.Count(g=>g.Asset.Missing)}");
  var result=new StackPanel();int limit=45;
  void Show(){
   result.Children.Clear();
   var hits=source.Where(p=>(!risk||p.Asset.Missing||p.Asset.Temporary||p.Asset.External)&&(!shared||p.List.Count>1)&&
    (p.Asset.File.Contains(query.Text,StringComparison.OrdinalIgnoreCase)||p.List.Any(x=>x.CardTitle30.Contains(query.Text,StringComparison.OrdinalIgnoreCase)))).ToList();
   foreach(var p in hits.Take(limit)){
    string badge=(p.Asset.Missing?"缺失　":"")+(p.Asset.Temporary?"临时　":"")+(p.Asset.External?"外部　":"");
    var label=badge+Path.GetFileName(p.Asset.File)+"    ·    "+p.List.Count+" 部    /    "+Bytes(p.Asset.Bytes);
    var card=SGroup30(result,label,p.Asset.File);
    var t=SText30("↳  "+string.Join("　·　",p.List.Select(x=>x.CardTitle30+(Latest45(x)?"":"（上次记录）"))));card.Children.Add(t);
    card.Children.Add(SBar30(SButton30("查看引用工程",()=>Dialog(Path.GetFileName(p.Asset.File),"素材引用关系",string.Join("\n",p.List.Select(x=>x.FileName)),"检查工程",()=>EnterJobs(p.List[0])))));
   }
   if(hits.Count>limit)result.Children.Add(SButton30("更多结果",()=>{limit+=45;Show();}));
   if(!hits.Any())result.Children.Add(SText30("没有符合条件的素材记录。"));
  }
  list.Children.Add(summary);
  list.Children.Add(SBar30(query,SButton30("全部",()=>{shared=risk=false;query.Text="";Show();}),SButton30("多工程共用",()=>{shared=true;risk=false;Show();}),SButton30("风险与外部",()=>{shared=false;risk=true;Show();})));
  list.Children.Add(result);query.TextChanged+=(_,_)=>{limit=45;Show();};Show();
 }
 // 评分只反映可核实的条件，避免把「文件存在」当成已验证的备份。完整性仍需用户发起恢复演练。
 (int Score,string Text) Safety45(TrackFile x)=>ScoreBackup50(x);
 void SafetyPage45(){
  var list=StorageHeader45("备份体检",SafetyPage45,"重新扫描后核对源摘要、媒体元数据、Windows 磁盘号和演练版本。未知盘、旧版清单和过期演练不获对应分。");
  var scores=data.Items.Select(t=>(t,info:Safety45(t))).OrderBy(p=>p.info.Score).ToList();int shown=0;
  var more=SButton30("查看更多",null);
  void Next(){
   list.Children.Remove(more);
   foreach(var p in scores.Skip(shown).Take(40)){
    var group=SGroup30(list,p.info.Score+" / 100     "+p.t.CardTitle30,p.info.Text);
    group.Children.Add(SBar30(SButton30("归档与备份",()=>EnterVault(p.t.FileName)),SButton30("作品档案",()=>GoTo(p.t))));
   }
   shown+=40;if(shown<scores.Count)list.Children.Add(more);
  }
  more.Click+=(_,_)=>Next();Next();
 }
}
