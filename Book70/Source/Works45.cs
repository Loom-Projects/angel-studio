// 作品层记录与兼容约定。作品归集只建立 ProjectId 关联，旧版 Family、版本树、试听和
// 档案仍留在各自工程内。主工程切换或拆分不搬移任何素材，也不以文件名自动合并工程。
using System.IO;
namespace Angel;

public sealed class WorkFile45 {
 public string Path {get;set;}="";
 public string Label {get;set;}="";
}
public sealed class Credit45 {
 public string Name {get;set;}="";
 public string Role {get;set;}="";
 public string Signature {get;set;}="";
}
public sealed class ClientCard45 {
 public string Name {get;set;}="";
 public string Contact {get;set;}="";
 public string Memo {get;set;}="";
}
public sealed class Cue45 {
 public string Code {get;set;}="";
 public string Scene {get;set;}="";
 public double Seconds {get;set;}
 public string Version {get;set;}="";
 public string State {get;set;}="待写";
}
public sealed class GameEntry45 {
 public string Kind {get;set;}="BGM";
 public string Name {get;set;}="";
 public string Scene {get;set;}="";
 public string Note {get;set;}="";
 public string State {get;set;}="待写";
}
public sealed class AlbumCard45 {
 public string Name {get;set;}="";
 public string Artist {get;set;}="";
 public string Catalog {get;set;}="";
 public string Release {get;set;}="";
 public string CoverId {get;set;}="";
 public string Label {get;set;}="";
}
public sealed class Pipeline45 {
 public string Type {get;set;}="";
 public List<string> Steps {get;set;}=[];
}
public sealed record Revision45(DateTime Date,string Memo);
public sealed record NoPair45(string A,string B);
public sealed record DeliveryFile45(string Label,string File,string Sha256,long Bytes,string Specification);
public sealed class Shipment45 {
 public DateTime Created {get;set;}
 public string Version {get;set;}="";
 public string Folder {get;set;}="";
 public List<DeliveryFile45> Files {get;set;}=[];
}
public sealed class PublicWork45 {
 // 导出只允许这些手填字段。封面另行勾选；工程路径、委托资料、内部署名、试听音频均不进入作品集。
 public bool Include {get;set;}
 public bool Cover {get;set;}
 public string Title {get;set;}="";
 public string Credit {get;set;}="";
 public string Description {get;set;}="";
}
public sealed class Production45 {
 public string Branch {get;set;}="";
 public string Pipeline {get;set;}="";
 public string Step {get;set;}="";
 public string State {get;set;}="";
 public DateTime Touched {get;set;}
 public string Next {get;set;}="";
 public string Brief {get;set;}="";
 public string Commission {get;set;}="";
 public string License {get;set;}="";
 public int RevisionLimit {get;set;}
 public int Position {get;set;}
 public List<Revision45> Revisions {get;set;}=[];
 public List<WorkFile45> Files {get;set;}=[];
 public List<Credit45> Credits {get;set;}=[];
 public List<Cue45> Cues {get;set;}=[];
 public List<GameEntry45> Sounds {get;set;}=[];
 public List<Shipment45> Deliveries {get;set;}=[];
 public PublicWork45 Public {get;set;}=new();
}

public sealed partial class TrackFile {
 // 空 Anchor45 表示独立工程。关联后整组使用主工程的 ID，避免同名文件和换盘符造成误关联。
 public string Anchor45 {get;set;}="";
 // 未打开过管理页的旧工程只需一个空引用，避免数万条旧记录一次性膨胀。
 public Production45 Production {get;set;}
 // 主列表、看板与作品页共用搜索。联系方式与单独管理的客户备注不进入工程列表。
 public bool MatchesWorks45(string term){
  var p=Production;if(p==null)return false;
  bool Has(string value)=>value?.Contains(term,StringComparison.OrdinalIgnoreCase)==true;
  return Has(p.Branch)||Has(p.Pipeline)||Has(p.Step)||Has(p.Next)||Has(p.Brief)||Has(p.Commission)||
   p.Cues.Any(c=>Has(c.Code)||Has(c.Scene)||Has(c.Version))||p.Sounds.Any(c=>Has(c.Name)||Has(c.Scene)||Has(c.Kind))||
   p.Credits.Any(c=>Has(c.Name)||Has(c.Role)||Has(c.Signature))||p.Files.Any(f=>Has(f.Label)||Has(f.Path));
 }
}
public sealed partial class ShelfData {
 public int SleepDays45 {get;set;}=90;
 public List<NoPair45> IgnoredPairs45 {get;set;}=[];
 public List<Pipeline45> Pipelines45 {get;set;}=[];
 public List<ClientCard45> Clients45 {get;set;}=[];
 public List<AlbumCard45> Albums45 {get;set;}=[];
}

public partial class Study {
 static readonly string[] SoundKinds45=["BGM","SFX","Loop","UI","环境"];
 static readonly string[] StageList45=["待写","制作中","待反馈","返修","待交付","已交付"];
 static readonly Dictionary<string,string[]> DefaultPipelines45=new(StringComparer.OrdinalIgnoreCase){
  ["常规"]=["构思","创作","制作","审听","交付","完成"],
  ["管弦"]=["动机","短谱","配器","技法校对","混音","完成"],
  ["流行／术曲"]=["词曲","编曲","录唱或调声","修音","混音","母带","完成"],
  ["电子"]=["动机","音色设计","编排","混音","母带","完成"],
  ["影视配乐"]=["对片","Cue 分解","样稿","同步复核","交付","完成"],
  ["游戏音效"]=["需求","素材","分层设计","循环检查","引擎复核","完成"]
 };

 // 读取旧库和交换书房时调用。只校正结构与计数，不探测外接盘，不修改 RPP 或用户文件。
 static void NormalizeWorks45(ShelfData d){
  d.SleepDays45=Math.Clamp(d.SleepDays45,1,3650);
  d.IgnoredPairs45??=[];d.IgnoredPairs45.RemoveAll(p=>p==null||string.IsNullOrWhiteSpace(p.A)||string.IsNullOrWhiteSpace(p.B)||p.A==p.B);
  d.Pipelines45??=[];d.Clients45??=[];d.Albums45??=[];
  d.Clients45.RemoveAll(c=>string.IsNullOrWhiteSpace(c?.Name));d.Albums45.RemoveAll(c=>string.IsNullOrWhiteSpace(c?.Name));
  foreach(var flow in d.Pipelines45.Where(p=>p!=null)){
   flow.Steps=(flow.Steps??[]).Where(s=>!string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
  }
  d.Pipelines45.RemoveAll(p=>string.IsNullOrWhiteSpace(p?.Type)||p.Steps.Count<2);
  foreach(var x in d.Items){
   x.Anchor45??="";
   if(x.Production is not {} p)continue;
   p.Branch??="";p.State??="";p.Next??="";p.Step??="";p.Pipeline??="";
   p.Brief??="";p.Commission??="";p.License??="";p.Public??=new();
   p.Position=Math.Clamp(p.Position,0,9999);p.RevisionLimit=Math.Clamp(p.RevisionLimit,0,9999);
   p.Cues??=[];p.Sounds??=[];p.Deliveries??=[];p.Files??=[];p.Credits??=[];p.Revisions??=[];
   p.Cues.RemoveAll(c=>c==null);p.Sounds.RemoveAll(c=>c==null);
   p.Credits.RemoveAll(c=>c==null);p.Deliveries.RemoveAll(c=>c==null);p.Revisions.RemoveAll(c=>c==null);
   p.Files.RemoveAll(f=>string.IsNullOrWhiteSpace(f?.Path));
   foreach(var shipment in p.Deliveries){
    shipment.Files??=[];shipment.Folder??="";
    shipment.Files.RemoveAll(f=>f==null);
   }
  }
 }
 static IEnumerable<string> WorkAssets45(ShelfData d)=>d.Items.SelectMany(x=>x.Production?.Files??[]).Select(f=>f.Path);
 static void MapWorks45(ShelfData d,Func<string,string> map){
  foreach(var p in d.Items.Select(x=>x.Production).Where(p=>p!=null)){
   foreach(var f in p.Files)f.Path=map(f.Path);
   // 交付目录只做离线重定位。它不作为搬家附件，不应把已交给客户的全部内容复制进迁移包。
   foreach(var h in p.Deliveries)if(!string.IsNullOrEmpty(h.Folder))h.Folder=map(h.Folder);
  }
 }

 static string WorkKey45(TrackFile x)=>string.IsNullOrWhiteSpace(x.Anchor45)?x.ProjectId:x.Anchor45;
 static TrackFile Head45(IEnumerable<TrackFile> projects)=>projects.FirstOrDefault(x=>x.ProjectId==WorkKey45(x))??
  projects.FirstOrDefault(x=>x.IsMainVersion)??projects.First();
 static IEnumerable<TrackFile> WorkHeads45(ShelfData d)=>d.Items.GroupBy(WorkKey45).Select(g=>Head45(g));
 static TrackFile[] Members45(ShelfData d,TrackFile x)=>d.Items.Where(t=>WorkKey45(t)==WorkKey45(x))
  .OrderByDescending(t=>t.ProjectId==WorkKey45(t)).ThenByDescending(t=>t.IsMainVersion).ThenByDescending(t=>t.Modified).ToArray();
 static bool Combine45(ShelfData d,TrackFile host,TrackFile add){
  if(!d.Items.Contains(host)||!d.Items.Contains(add)||WorkKey45(host)==WorkKey45(add))return false;
  var head=Head45(Members45(d,host));
  foreach(var t in Members45(d,host).Concat(Members45(d,add)))t.Anchor45=head.ProjectId;
  return true;
 }
 static void Promote45(ShelfData d,TrackFile x){
  if(!d.Items.Contains(x))return;
  foreach(var t in Members45(d,x))t.Anchor45=x.ProjectId;
 }
 static void Detach45(ShelfData d,TrackFile x){
  if(!d.Items.Contains(x))return;
  // 拆出的恰好是主工程时必须先重定向其余成员，否则它们还会用旧的 ID 再次聚合。
  var keep=Members45(d,x).Where(t=>t!=x).ToArray();
  if(keep.Length>0){
   var head=Head45(keep);
   foreach(var t in keep)t.Anchor45=keep.Length==1?"":head.ProjectId;
  }
  x.Anchor45="";
 }
 static bool Ignored45(ShelfData d,TrackFile a,TrackFile b)=>d.IgnoredPairs45.Any(pair=>
  pair.A==a.ProjectId&&pair.B==b.ProjectId||pair.B==a.ProjectId&&pair.A==b.ProjectId);
 static string PipelineType45(TrackFile x){
  foreach(string type in new[]{x.Production?.Pipeline,x.Kind40,x.Domain40,x.Group})
   if(!string.IsNullOrEmpty(type)&&(type==x.Production?.Pipeline||DefaultPipelines45.ContainsKey(type)))return type;
  return "常规";
 }
 static string[] Steps45(ShelfData d,string type)=>d.Pipelines45.FirstOrDefault(p=>eq(p.Type,type))?.Steps.ToArray()??
  DefaultPipelines45.GetValueOrDefault(type)??DefaultPipelines45["常规"];
 static void SavePipeline45(ShelfData d,string type,string input){
  type=type.Trim();
  var steps=input.Split(['\n','\r','→','>','，',',','、'],StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
  if(type==""||steps.Length<2||steps.Length>24||steps.Any(s=>s.Length>24)||steps.Distinct(Paths30).Count()!=steps.Length)
   throw new InvalidDataException("请填入类型和 2 至 24 个不重复的阶段，每个阶段不超过 24 个字。");
  d.Pipelines45.RemoveAll(p=>eq(p.Type,type));d.Pipelines45.Add(new(){Type=type,Steps=steps.ToList()});
 }
 static DateTime LastWork45(TrackFile x)=>new[]{x.Modified,x.CachedModified30,x.Recent,x.Production?.Touched??default,x.Dossier?.Created??default}.Max();
 static bool Dormant45(TrackFile x,int days,DateTime today){
  var latest=LastWork45(x);
  return latest!=default&&latest.Date<=today.Date.AddDays(-days)&&!x.Finished30&&x.Production?.State is not ("搁置" or "封存" or "灵感");
 }
 static Idea AsIdea45(ShelfData d,TrackFile x){
  // 归入灵感时保留工程、版本与现有来源关系。再次归入时复用专门生成的那张卡片。
  var idea=d.Ideas.FirstOrDefault(i=>eq(i.Project,x.FileName)&&i.Title=="重拾 · "+x.CardTitle30);
  if(idea==null){
   idea=new Idea{Title="重拾 · "+x.CardTitle30,Text=First40(x.Production?.Next,x.Note,"下次从这里继续。"),Project=x.FileName};
   d.Ideas.Add(idea);
  }
  return idea;
 }
 void SetLife45(TrackFile x,string state){
  var p=x.Production??=new();
  p.State=state;p.Touched=DateTime.Now;
  if(state=="封存")x.Status="归档";
  if(state=="拾起"&&x.Status is "未分类" or "归档" or "已完成"){
   x.Status="制作中";
   // 恢复归档草稿要沿用上次进度。若上次已经收尾，应回到最后一个制作环节，避免一边制作一边显示已完成。
   var steps=Steps45(data,PipelineType45(x));
   if(eq(p.Step,steps[^1]))p.Step=steps[^2];
  }
  if(state=="灵感")AsIdea45(data,x);
  Log40(state,x);Save();
 }
 void OpenWorks45(TrackFile item=null)=>StartWorks45(item,0);
 void StartWorks45(TrackFile item,int tab){
  NormalizeVersions30();NormalizeWorks45(data);EndBoardWork30();DismissMenu();
  Go30(BoardRoot,WorksNav45,"作品管理只更新书房记录。归集、拆分和封存都会保留所有工程文件。");
  BoardRoot.Children.Clear();new WorksDesk45(this,item,tab).Show();
 }
}
