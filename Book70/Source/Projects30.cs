// 彼岸书房 3.0 工程元数据。整个模块只修改书房索引，从不写入 RPP、音频和工程目录。
// 存盘字段沿用 ShelfData / TrackFile；界面派生值不序列化，旧版索引缺字段时走初值。
using System.IO;
using System.Text.Json.Serialization;
namespace Angel;

public sealed class ProjectTask30 {
 public string Name {get;set;}="";
 public bool Done {get;set;}
}

// 单独保留可手填的作品名、创作时间和速度。文件名、修改时间和 RPP 读数不相互覆盖。
public sealed class WorkInfo30 {
 public string Title {get;set;}="";
 public string Alias {get;set;}="";
 public DateTime? Created {get;set;}
 public string Tempo {get;set;}="";
 public string Key {get;set;}="";
 public string Meter {get;set;}="";
 public string Genre {get;set;}="";
 public string Mood {get;set;}="";
 public string Use {get;set;}="";
 public string Music {get;set;}="";
 public string Arrangement {get;set;}="";
 public string Mix {get;set;}="";
 public string Client {get;set;}="";
 public string Reference {get;set;}="";
 public string Delivery {get;set;}="";
 public string Note {get;set;}="";
}

public sealed partial class TrackFile {
 // 关联只存稳定 ID，改名或迁移后仍能找到父版本。交付锁只是标记，不改文件的只读属性。
 public string ProjectId {get;set;}=Guid.NewGuid().ToString("N");
 public string ParentVersionId {get;set;}="";
 public bool IsMainVersion {get;set;}
 public bool DeliveryLocked {get;set;}
 public string RevisionNote {get;set;}="";
 public DateTime? DueDate {get;set;}
 public int Priority {get;set;}
 public List<ProjectTask30> ProjectTasks {get;set;}=new();
 public WorkInfo30 Dossier {get;set;}=new();
 [JsonIgnore] public bool Finished30=>Status is "已完成" or "归档";
 [JsonIgnore] public bool Urgent30=>!Finished30&&DueDate.HasValue&&DueDate.Value.Date<=DateTime.Today.AddDays(3);
 [JsonIgnore] public int TaskCount30=>ProjectTasks.Count(t=>t.Done);
 [JsonIgnore] public double Progress30=>ProjectTasks.Count==0?0:(double)TaskCount30/ProjectTasks.Count;
 [JsonIgnore] public string CardTitle30=>string.IsNullOrWhiteSpace(Dossier.Title)?Title:Dossier.Title;
 [JsonIgnore] public string CardFlag30=>string.Join("  ",new[]{Pinned?"★":"",IsMainVersion?"主版":"",DeliveryLocked?"交付锁":"",Priority switch{1=>"重要",2=>"紧急",_=>""}}.Where(t=>t!=""));
 [JsonIgnore] public string CardGroup30=>string.Join("  /  ",new[]{Status,!string.IsNullOrEmpty(Dossier.Client)?Dossier.Client:Group}.Where(t=>!string.IsNullOrEmpty(t)));
 [JsonIgnore] public string CardShortGroup30=>Status is "未分类" or "归档"?Status:!string.IsNullOrEmpty(Dossier.Client)?Dossier.Client:Group!=""?Group:Status;
 [JsonIgnore] public string DueText30 {
  get {
   if(Modified==default)return "文件离线";
   if(!DueDate.HasValue||Finished30)return DateLabel;
   int days=(DueDate.Value.Date-DateTime.Today).Days;
   return days switch{<0=>$"逾期 {-days} 天",0=>"今天到期",1=>"明天到期",_=>DueDate.Value.ToString("MM.dd")+" 截止"};
  }
 }
 [JsonIgnore] public string ShortDue30=>Modified==default?"离线":!DueDate.HasValue||Finished30?Modified.ToString("MM.dd"):
  DueDate.Value.Date>DateTime.Today.AddDays(1)?DueDate.Value.ToString("MM.dd")+" 到期":DueText30;
 [JsonIgnore] public string TaskText30=>ProjectTasks.Count==0?"":$"{TaskCount30}/{ProjectTasks.Count}";
 [JsonIgnore] public string CardHint30=>FileName+(RevisionNote==""?"":"\n"+RevisionNote)+
  (ProjectTasks.FirstOrDefault(t=>!t.Done) is ProjectTask30 t?"\n待办　"+t.Name:"");
 // 与主列表共用搜索词；不把完整路径以外的磁盘内容或音频读进内存。
 public bool MatchesText30(string term){
  if(string.IsNullOrWhiteSpace(term))return true;
  var d=Dossier;
  // 单个关键词不能跨空格分隔的字段，直接短路匹配以减少万条记录下的临时字符串。
  // 多词短语保留旧的跨字段搜索行为。
  if(!term.Contains(' ')){
   bool Hit(string value)=>value?.Contains(term,StringComparison.OrdinalIgnoreCase)==true;
   return Hit(FileName)||Hit(Tags)||Hit(Group)||Hit(Purpose60)||Hit(Status)||Hit(Note)||Hit(RevisionNote)||Hit(Domain40)||
    Hit(Kind40)||Hit(Style40)||Hit(Client40)||(Year40!=0&&Hit(Year40.ToString()))||Hit(Album40)||Hit(Series40)||
    Hit(d.Title)||Hit(d.Alias)||Hit(d.Key)||Hit(d.Genre)||Hit(d.Mood)||Hit(d.Tempo)||Hit(d.Meter)||Hit(d.Use)||
    Hit(d.Music)||Hit(d.Arrangement)||Hit(d.Mix)||Hit(d.Client)||Hit(d.Delivery)||Hit(d.Note)||Hit(d.Reference)||
    ProjectTasks.Any(t=>Hit(t?.Name))||MatchesWorks45(term);
  }
  return string.Join(" ",FileName,Tags,Group,Status,Note,RevisionNote,Domain40,Kind40,Style40,Client40,Year40==0?"":Year40.ToString(),Album40,Series40,d.Title,d.Alias,d.Key,d.Genre,d.Mood,d.Tempo,d.Meter,
   d.Use,d.Music,d.Arrangement,d.Mix,d.Client,d.Delivery,d.Note,d.Reference).Contains(term,StringComparison.OrdinalIgnoreCase)||
   ProjectTasks.Any(t=>t?.Name?.Contains(term,StringComparison.OrdinalIgnoreCase)==true)||MatchesWorks45(term);
 }
}

// 智能收藏夹只存条件。Preset 使用稳定代码而非用户可改的中文显示名。
// ModifiedDays 与 DueDays 是相对天数，重新打开或刷新看板会按当天重新计算。
public sealed class SmartFolder30 {
 public string Name {get;set;}="";
 public string Preset {get;set;}="all";
 public string Keyword {get;set;}="";
 public string Status {get;set;}="";
 public string Group {get;set;}="";
 public string Tag {get;set;}="";
 public int ModifiedDays {get;set;}
 public int? DueDays {get;set;}
 public int Priority {get;set;}
 public bool OnlyPinned {get;set;}
}

public sealed partial class ShelfData {
 public List<SmartFolder30> SmartFolders {get;set;}=new();
}

public partial class Study {
 static readonly (string Key,string Title,string Hint)[] Presets30={
  ("all","全部工程","按优先级、截止日期和修改时间排序"),
  ("recent","最近在写","7 天内修改且尚未完成"),
  ("soon","即将到期","今天至 3 天内截止，已完成的项目不计入"),
  ("late","已经逾期","超过截止日且尚未完成"),
  ("tasks","还有待办","至少一项任务尚未完成"),
  ("backup","待备份","缺少对应当前修改时间的可用书房备份"),
  ("fault","需要整理","离线、引用异常或本地素材缺失"),
  ("quiet","沉睡的草稿","至少 90 天未修改的在线草稿"),
  ("ready","已有成品","已完成或归档，且本地有可用试听文件"),
  ("oldmix","试听待更新","工程修改时间晚于试听文件"),
  ("star","我的收藏","已在工程库收藏"),
  ("main","主版本","指定为主版本的工程"),
  ("locked","交付锁定","带有最终交付标记的工程")
 };
 static readonly string[] Priorities30={"普通","重要","紧急"};

 // 对当前快照做纯内存筛选。昂贵的磁盘条件由 BoardDiskMatches30 异步求值，
 // 避免每输入一个字就扫描一次大工程。任务和修改时间过滤均可单独用于自定义收藏夹。
 static bool Meets30(TrackFile x,SmartFolder30 f,DateTime now){
  if(f.Status!=""&&x.Status!=f.Status||f.Group!=""&&!eq(x.Group,f.Group)||f.OnlyPinned&&!x.Pinned||x.Priority<f.Priority)return false;
  if(f.Tag!=""&&!x.Tags.Split([' ','\t','#',',','，','、',';','；'],StringSplitOptions.RemoveEmptyEntries).Contains(f.Tag,StringComparer.OrdinalIgnoreCase))return false;
  if(!x.MatchesText30(f.Keyword))return false;
  var due=x.DueDate?.Date;
  bool within(int days)=>!x.Finished30&&due>=now.Date&&due<=now.Date.AddDays(Math.Clamp(days,0,36500));
  if(f.DueDays.HasValue&&!within(f.DueDays.Value))return false;
  if(f.ModifiedDays>0&&x.Modified<now.AddDays(-Math.Min(36500,f.ModifiedDays)))return false;
  return f.Preset switch{
   "recent"=>!x.Finished30&&x.Modified>=now.AddDays(-7),
   "soon"=>within(3),"late"=>!x.Finished30&&due<now.Date,
   "tasks"=>x.ProjectTasks.Any(t=>!t.Done),
   "quiet"=>x.Status=="草稿"&&x.Modified!=default&&x.Modified<=now.AddDays(-90),
   "backup"=>x.Modified!=default,"ready"=>x.Finished30,"oldmix"=>x.Modified!=default,
   "star"=>x.Pinned,"main"=>x.IsMainVersion,"locked"=>x.DeliveryLocked,
   _=>true
  };
 }

 // 将磁盘判定与 UI 对象隔离。外接盘断开、只读目录和目录中途移动均按未命中处理，
 // 备份失联时仍保留待备份状态。核验口径与工程整理页的 SetProtection 保持一致。
 static async Task<HashSet<string>> BoardDiskMatches30(string key,IEnumerable<TrackFile> source,IEnumerable<BookCopy> copies,CancellationToken ct){
  var files=source.Select(x=>new TrackFile{FileName=x.FileName,Modified=x.Modified,Audio=x.Audio,Cover=x.Cover}).ToArray();
  var backups=copies.Where(c=>!c.Native&&c.Checked!=default&&c.Failure=="").Select(c=>(c.Origin,c.SourceUtc,c.PathName)).ToArray();
  return await Task.Run(async()=>{
   var hits=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   var stamps=backups.ToLookup(c=>c.Origin,StringComparer.OrdinalIgnoreCase);
   foreach(var file in files){
    ct.ThrowIfCancellationRequested();
    var path=file.FileName;
    if(key=="backup"){
     if(!stamps[path].Any(c=>c.SourceUtc==file.Modified.ToUniversalTime()&&File.Exists(c.PathName)))hits.Add(path);
    }else if(key=="fault"){
     if(file.Modified==default||new[]{file.Audio,file.Cover}.Any(f=>!string.IsNullOrEmpty(f)&&f!="!"&&!File.Exists(f))){hits.Add(path);continue;}
     var r=await Scan(path,ct).ConfigureAwait(false);
     if(!r.Ok||r.Missing+r.Problems.Count+r.Remote>0)hits.Add(path);
    }else if(key=="ready"||key=="oldmix"){
     string audio=AudioPath(file);
     if(!File.Exists(audio))continue;
     // 导出可能仍在写入或被外部程序替换。空文件及本轮无法读到的文件不算可用成品。
     try{
      var info=new FileInfo(audio);
      if(info.Length>0&&(key=="ready"||info.LastWriteTime<file.Modified))hits.Add(path);
     }catch(IOException){}catch(UnauthorizedAccessException){}
    }
   }
   return hits;
  },ct);
 }

 // 维护旧库与手动关联产生的版本关系。一个 ID 只能对应一个工程，一个作品最多有一个主版本。
 // 移除父版本、合并两个作品、分离版本后出现的孤儿只断开关联，绝不重写其工程或说明。
 void NormalizeVersions30(ShelfData book=null){
  // 导入时先在预览副本生成稳定 ID，避免首次扫描没有变化时重启丢失这些标识。
  var data=book??this.data;
  data.SmartFolders??=new();
  // 不能因手工编辑过的索引中有空项而让其余收藏规则失效。
  data.SmartFolders.RemoveAll(f=>f==null||string.IsNullOrWhiteSpace(f.Name));
  foreach(var rule in data.SmartFolders){
   rule.Group??="";rule.Tag??="";rule.Status??="";rule.Keyword??="";
   rule.Priority=Math.Clamp(rule.Priority,0,2);
   if(!Presets30.Any(p=>p.Key==rule.Preset))rule.Preset="all";
  }
  var index=new Dictionary<string,TrackFile>();
  var primary=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var keys=new Dictionary<TrackFile,string>();
  foreach(var x in data.Items){
   x.Dossier??=new();x.ProjectTasks??=new();x.ProjectTasks.RemoveAll(t=>t==null||string.IsNullOrWhiteSpace(t.Name));
   x.Priority=Math.Clamp(x.Priority,0,2);
   if(string.IsNullOrWhiteSpace(x.ProjectId)||index.ContainsKey(x.ProjectId))
    x.ProjectId=Guid.NewGuid().ToString("N");
   index.Add(x.ProjectId,x);
   if(x.IsMainVersion||!string.IsNullOrEmpty(x.ParentVersionId))keys[x]=FamilyKey(x);
   if(x.IsMainVersion&&!primary.Add(keys[x]))x.IsMainVersion=false;
  }
  // 一次线性走访即可修正导入索引中的循环。绝不根据文件日期猜测派生关系。
  var visited=new HashSet<TrackFile>();
  foreach(var x in data.Items){
   if(visited.Contains(x)||string.IsNullOrEmpty(x.ParentVersionId))continue;
   var pending=new HashSet<TrackFile>();
   var y=x;
   while(!visited.Contains(y)&&!string.IsNullOrEmpty(y.ParentVersionId)){
    pending.Add(y);
    if(!index.TryGetValue(y.ParentVersionId,out var parent)||pending.Contains(parent)||
       !eq(keys[y],keys.TryGetValue(parent,out string key)?key:FamilyKey(parent))){
     y.ParentVersionId="";break;
    }
    y=parent;
   }
   visited.UnionWith(pending);
  }
 }

 // 往候选父节点的上游查找；进入当前项目、跨组、悬空或已有环都不能继续写入。
 static bool CanParent30(TrackFile item,TrackFile parent,IReadOnlyDictionary<string,TrackFile> family){
  var seen=new HashSet<string>{item.ProjectId};
  for(var p=parent;p!=null;){
   if(!seen.Add(p.ProjectId)||!family.TryGetValue(p.ProjectId,out var peer)||peer!=p)return false;
   if(string.IsNullOrEmpty(p.ParentVersionId))return true;
   if(!family.TryGetValue(p.ParentVersionId,out p))return false;
  }
  return true;
 }
 bool SetParent30(TrackFile item,TrackFile parent){
  if(!data.Items.Contains(item)||!CanParent30(item,parent,Versions(item).ToDictionary(x=>x.ProjectId)))return false;
  item.ParentVersionId=parent?.ProjectId??"";Save();return true;
 }
 void MainVersion30(TrackFile item){
  if(!data.Items.Contains(item))return;
  bool make=!item.IsMainVersion;
  foreach(var version in Versions(item))version.IsMainVersion=make&&version==item;
  Save();
 }

 // 显示基于显式父子关系的森林。无关联的旧文件平级显示；栈遍历防止深版本链耗尽调用栈。
 static IEnumerable<(TrackFile Item,int Depth)> Branches30(IReadOnlyList<TrackFile> family){
  var children=family.OrderBy(x=>x.Modified).ThenBy(x=>x.Title).ToLookup(x=>x.ParentVersionId??"");
  var pending=new Stack<(TrackFile Item,int Depth)>();
  var seen=new HashSet<TrackFile>();
  foreach(var rootItem in children[""].Reverse())pending.Push((rootItem,0));
  while(pending.TryPop(out var node)){
   if(!seen.Add(node.Item))continue;
   yield return node;
   foreach(var x in children[node.Item.ProjectId].Reverse())pending.Push((x,node.Depth+1));
  }
  foreach(var x in family.Where(x=>!seen.Contains(x)))yield return (x,0);
 }
}
