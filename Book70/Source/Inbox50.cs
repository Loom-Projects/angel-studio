// 收件箱数据契约与扫描。所有建议均为本轮临时数据，打开页面时只读生成。保存到索引的只有用户采用、
// 忽略、建立规则和搬家后确认的记录。后台读取的是轻量快照，不修改 WPF 绑定对象或用户工程。
using System.IO;
using System.Text.RegularExpressions;
namespace Angel;

public sealed class Rule50 {
 public string Folder {get;set;}="";
 public string Keyword {get;set;}="";
 public string Group {get;set;}="";
 public bool Active {get;set;}=true;
 public int Uses {get;set;}
}
public sealed record InboxSkip50(string ProjectId,string Kind,string Value,string Signature);
public sealed partial class ShelfData {
 public List<Rule50> InboxRules50 {get;set;}=[];
 public List<InboxSkip50> InboxSkips50 {get;set;}=[];
 public List<MoveRecord50> Moves50 {get;set;}=[];
}
public sealed partial class TrackFile {
 // 分轨和参考独立于 Prints。不得把伴奏以外的鼓组、参考曲等提升为整曲或定稿。
 public List<string> Stems50 {get;set;}=[];
 public List<string> References50 {get;set;}=[];
 public Dictionary<string,string> ExportTypes50 {get;set;}=new(StringComparer.OrdinalIgnoreCase);
}
public partial class Study {
 static readonly string[] InboxKinds50=["全部","分组","版本树","初混","修订","母带候选","伴奏","分轨","参考","整曲候选","用途","风险","插图","文稿","乐谱","MIDI","视频"];
 static bool AudioKind50(string kind)=>Array.IndexOf(InboxKinds50,kind) is >=3 and <10;
 static void NormalizeInbox50(ShelfData book){
  NormalizeContext60(book);
  book.InboxRules50??=[];book.InboxSkips50??=[];book.Moves50??=[];
  book.InboxRules50.RemoveAll(r=>r==null||string.IsNullOrWhiteSpace(r.Group)||
   string.IsNullOrWhiteSpace(r.Folder)&&string.IsNullOrWhiteSpace(r.Keyword));
  foreach(var r in book.InboxRules50){r.Folder??="";r.Keyword??="";r.Uses=Math.Max(0,r.Uses);}
  book.InboxSkips50.RemoveAll(r=>r==null||string.IsNullOrWhiteSpace(r.ProjectId)||string.IsNullOrWhiteSpace(r.Value)||!InboxKinds50.Contains(r.Kind));
  book.Moves50.RemoveAll(r=>r==null||string.IsNullOrWhiteSpace(r.Parent)||!Guid.TryParseExact(r.Id,"N",out _)||r.Digest?.Length!=64);
  foreach(var x in book.Items){
   x.Stems50=(x.Stems50??[]).Where(p=>!string.IsNullOrWhiteSpace(p)&&IsAudio(p)).Distinct(Paths30).ToList();
   x.References50=(x.References50??[]).Where(p=>!string.IsNullOrWhiteSpace(p)&&IsAudio(p)).Distinct(Paths30).ToList();
   var tags=new Dictionary<string,string>(Paths30);
   foreach(var pair in x.ExportTypes50??[])if(AudioKind50(pair.Value)&&IsAudio(pair.Key))tags[pair.Key]=pair.Value;
   x.ExportTypes50=tags;
  }
 }
 static IEnumerable<string> InboxAssets50(ShelfData book)=>book.Items.SelectMany(x=>x.Stems50.Concat(x.References50).Concat(x.Linked60.Select(a=>a.File)));
 static void MapInbox50(ShelfData book,Func<string,string> map){
  foreach(var x in book.Items){
   x.Stems50=x.Stems50.Select(map).ToList();x.References50=x.References50.Select(map).ToList();
   var tags=new Dictionary<string,string>(Paths30);
   foreach(var pair in x.ExportTypes50)tags[map(pair.Key)]=pair.Value;
   x.ExportTypes50=tags;
  }
  MapContext60(book,map);
  foreach(var rule in book.InboxRules50)if(rule.Folder!="")rule.Folder=map(rule.Folder);
  foreach(var m in book.Moves50)m.Parent=map(m.Parent);
  // 分组标签和父版本 ID 与本地路径共用 Value 字段，只有音频建议承载路径。
  book.InboxSkips50=book.InboxSkips50.Select(r=>AudioKind50(r.Kind)||FileKinds60.Contains(r.Kind)?r with{Value=map(r.Value)}:r).ToList();
 }
 sealed record Suggestion50(TrackFile Track,string Kind,string Value,string Reason,string Signature,string Details="",TrackFile Parent=null){
  // 在界面手动调整类别后选择忽略，应记住最初扫描所得的证据，防止下次按原类别反复推荐。
  public InboxSkip50 Skip {get;}=new(Track.ProjectId,Kind,Value,Signature);
  public int Confidence{get;init;}=Kind=="版本树"?68:Kind=="分组"&&Reason.StartsWith("本地规则")?98:78;
  public string Tier=>Kind=="风险"?Tiers60[0]:Kind=="版本树"||AudioKind50(Kind)||Confidence<75?Tiers60[1]:Tiers60[2];
  public string Label=>Parent?.Title??(AudioKind50(Kind)||FileKinds60.Contains(Kind)?Path.GetFileName(Value):Value);
  public bool Marked;
 }
 sealed class Review50 {
  public List<Suggestion50> Rows=[];
  public List<string> Problems=[];
  public int Read;
 }
 // 规则不读取任意正则表达式。关键词为文件名中的普通子串，目录只匹配当前一层，最近明确确认的规则优先。
 static Rule50 RuleFor50(ShelfData book,TrackFile t)=>book.InboxRules50.FirstOrDefault(r=>
  r.Active&&(r.Folder==""||eq(r.Folder,t.Dir))&&(r.Keyword==""||t.Title.Contains(r.Keyword,StringComparison.OrdinalIgnoreCase)));
 // 从已有资料归纳可教给书房的规则。保留混合目录的差异，同一工程的多个版本不能充作多份独立证据。
 // 推断结果只显示在规则页，必须明确点击才写入。曾被停用的目录规则不重复询问。
 static IEnumerable<(string Dir,string Group,int Count)> RuleOffers50(ShelfData book){
  var known=book.InboxRules50.Where(r=>r.Folder!="").Select(r=>r.Folder).ToHashSet(Paths30);
  foreach(var folder in book.Items.Where(t=>!string.IsNullOrWhiteSpace(t.Group)).GroupBy(t=>t.Dir,Paths30)){
   if(known.Contains(folder.Key))continue;
   var names=folder.Select(t=>t.Group.Trim()).Distinct(Paths30).ToArray();if(names.Length!=1)continue;
   int count=folder.Select(FamilyKey).Distinct(Paths30).Count();
   if(count>=2)yield return (folder.Key,names[0],count);
  }
 }
 static void Learn50(ShelfData book,string folder,string word,string group){
  group=group.Trim();word=word.Trim();
  if(group==""||folder==""&&word=="")throw new InvalidDataException("请填写关键词或选择目录，并指定分组。");
  book.InboxRules50.RemoveAll(r=>eq(folder,r.Folder)&&eq(word,r.Keyword));
  book.InboxRules50.Insert(0,new(){Folder=folder,Keyword=word,Group=group});
 }
 static string ClassAudio50(string path){
  string text=Path.GetFileName(Path.GetDirectoryName(path))+" "+Path.GetFileNameWithoutExtension(path);
  // 先判断素材角色，再判断版本。参考专辑中的 master 和分轨中的 v2 不应被归作整曲。
  foreach(var (role,pattern) in new[]{
   ("参考",@"参考|对照|(?<![a-z])(ref|references?)(?![a-z])"),
   ("分轨",@"分轨|分组导出|干声|(?<![a-z])(stems?|multitracks?|isolated)(?![a-z])"),
   ("伴奏",@"伴奏|无人声|纯伴奏|(?<![a-z])(instrumental|inst|karaoke|off.?vocal|minus.?one)(?![a-z])"),
   ("母带候选",@"母带|终版|定稿|(?<![a-z])(master(ed|ing)?|final)(?![a-z])"),
   ("初混",@"初混|粗混|小样|(?<![a-z])(rough|demo|premix|mix.?0?1)(?![a-z])"),
   ("修订",@"修订|修改|改版|返修|(?<![a-z])(v(er)?|rev|mix)[ _.-]*\d+|revision")}){
   if(Regex.IsMatch(text,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))return role;
  }
  return "整曲候选";
 }
 static readonly Regex OutputFolder50=new(@"^(exports?|renders?|outputs?|mix(es)?|bounces?|stems?|masters?|refs?|references?|multitracks?|导出|输出|分轨|母带|混音|参考曲?|伴奏|成品|小样)([\s_.-]*v?\d+)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 // 只检查工程目录与两层明确命名的导出子目录，拒绝链接和隐藏项，不递归翻找其他工程或录音目录。
 static IEnumerable<string> Outputs50(string folder,CancellationToken ct){
  var opts=new EnumerationOptions{IgnoreInaccessible=true,AttributesToSkip=FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Offline};
  var queue=new Queue<(string Folder,int Level)>();queue.Enqueue((folder,0));
  while(queue.TryDequeue(out var here)){
   ct.ThrowIfCancellationRequested();
   if(here.Level<2)foreach(string sub in Directory.EnumerateDirectories(here.Folder,"*",opts)){
    ct.ThrowIfCancellationRequested();
    if(OutputFolder50.IsMatch(Path.GetFileName(sub)))queue.Enqueue((sub,here.Level+1));
   }
   foreach(string f in Directory.EnumerateFiles(here.Folder,"*",opts)){
    ct.ThrowIfCancellationRequested();if(IsAudio(f))yield return f;
   }
  }
 }
 static string AudioStamp50(string file){
  LocalOnly50(file);var f=new FileInfo(file);return $"{f.Length}|{f.LastWriteTimeUtc.Ticks}";
 }
 static int VersionNumber50(TrackFile t){
  var m=Regex.Match(t.Title,@"(?i)(?:v(?:er(?:sion)?)?\.?|rev|第|修订版?)[ _-]?(\d+)(?:版)?$");
  return int.TryParse(m.Groups[1].Value,out int n)?n:0;
 }
 // 逐项解释差异。MIDI 仅显示源摘要的变化个数，不吐出具体音符和私有事件内容。
 static string DiffDetail50(Structure45 a,Structure45 b){
  var lines=new List<string>{
   $"前版 → 当前版　轨道 {a.Tracks} → {b.Tracks}　片段 {a.Items} → {b.Items}　MIDI 事件 {a.Events} → {b.Events}",
   $"插件实例 {a.Plugins.Values.Sum()} → {b.Plugins.Values.Sum()}　区域 {a.Regions.Count} → {b.Regions.Count}"};
  for(int i=0;i<6;i++){
   if(i==2){
    var old=a.Features[i];var next=b.Features[i];
    lines.Add($"\nMIDI 源　新增 {next.Except(old,Paths30).Count()}　移除 {old.Except(next,Paths30).Count()}");
    continue;
   }
   // 计数差保留同名轨、重复片段和一轨多实例的信息，避免集合差误判为完全相同。
   var left=a.Display[i];var right=b.Display[i];
   var deltas=left.Keys.Union(right.Keys,Paths30).Select(k=>(key:k,delta:right.GetValueOrDefault(k)-left.GetValueOrDefault(k))).Where(v=>v.delta!=0).ToArray();
   var plus=deltas.Where(p=>p.delta>0).ToArray();var minus=deltas.Where(p=>p.delta<0).ToArray();
   lines.Add($"\n{(i==1?"片段":Axes45[i])}　新增 {plus.Sum(p=>p.delta)}　移除 {-minus.Sum(p=>p.delta)}");
   foreach(var v in plus.Take(40).Concat(minus.Take(40)))lines.Add((v.delta>0?"＋ ":"－ ")+v.key+(Math.Abs(v.delta)>1?" × "+Math.Abs(v.delta):""));
   if(Math.Max(plus.Length,minus.Length)>40)lines.Add("仅列出前 40 项。");
  }
  foreach(string name in a.Plugins.Keys.Intersect(b.Plugins.Keys,Paths30)){
   if(a.Plugins[name]!=b.Plugins[name])lines.Add($"实例变化　{name}　{a.Plugins[name]} → {b.Plugins[name]}");
  }
  if(a.Partial||b.Partial)lines.Add("超大工程的部分字段已取样。");
  return string.Join("\n",lines);
 }
 // 一个目录一次枚举。先收集该目录所有工程正在使用的源文件，再判断导出，避免将工程录音当成成品。
 // 版本候选限于原有版本家族。按版本序号与修改时间相邻比较，避免在大库做全排列。
 async Task<Review50> Discover50(ShelfData book,CancellationToken ct,Action<string> progress=null){
  var review=new Review50();var skipped=book.InboxSkips50.ToHashSet();
  var used70=new HashSet<string>(Paths30);
  var online=new HashSet<TrackFile>();int checkedCount=0;
  var held=book.HoldList60.ToLookup(h=>h.Project);
  void Add(Suggestion50 row){if(!skipped.Contains(row.Skip)&&!Held60(row,held[row.Track.ProjectId],DateTime.UtcNow))review.Rows.Add(row);}
  // 采用已有校验器给出的失败证据，避免打开收件箱时重新解压所有归档。
  var failures=book.SavedCopies.Where(c=>!c.Native&&!string.IsNullOrEmpty(c.Failure)).ToLookup(c=>c.Origin,Paths30);
  foreach(var folder in book.Items.GroupBy(x=>x.Dir,Paths30)){
   var sources=new HashSet<string>(Paths30);var available=new List<TrackFile>();
   foreach(var x in folder){
    ct.ThrowIfCancellationRequested();
    progress?.Invoke($"工程 {++checkedCount} / {book.Items.Count}　{x.Title}");
    try{
     LocalOnly50(x.FileName);
     var report=await Scan(x.FileName,ct).ConfigureAwait(false);ct.ThrowIfCancellationRequested();
     if(!report.Ok)throw new IOException(report.Error);
     review.Read++;available.Add(x);online.Add(x);sources.UnionWith(report.Files);used70.UnionWith(report.Files);x.Modified=report.Stamp.ToLocalTime();
     Inspect60(x,report,Add);
     var bad=failures[x.FileName].FirstOrDefault();
     if(bad!=null)Add(new(x,"风险","备份复核失败",bad.Failure,bad.PathName){Confidence=100});
     if(x.Approved!=""&&x.ApprovedStamp!=""&&Readable301(x.Approved,out _)&&FinalState45(x)=="changed")
      Add(new(x,"风险","定稿文件已变化","原有标记已失效，请到审听页复核。",x.ApprovedStamp){Confidence=100});
     if(!string.IsNullOrWhiteSpace(x.Group))continue;
     var job=new Job{Item=x,Result=report};SuggestFor(job);
     var learned=RuleFor50(book,x);
     if(learned!=null){job.Suggest=learned.Group;job.Why="本地规则 · "+(learned.Keyword!=""?"名称含「"+learned.Keyword+"」":"同目录");}
     if(job.Suggest!="")Add(new(x,"分组",job.Suggest,job.Why,$"{report.ProjectSize}|{report.Stamp.Ticks}"));
    }catch(Exception e)when(e is not OperationCanceledException){review.Problems.Add(x.FileName+"　"+e.Message);}
   }
   if(available.Count==0)continue;
   var names=available.Select(t=>(t,name:TokenName45(t.Title),baseName:TokenName45(Path.GetFileName(FamilyKey(t))))).OrderByDescending(v=>v.name.Length).ThenByDescending(v=>v.t.Modified).ToArray();
   try{
    foreach(var row in Near60(folder.Key,available,ct))Add(row);
    foreach(string path in Outputs50(folder.Key,ct)){
     progress?.Invoke("检查导出　"+Path.GetFileName(path));
     if(sources.Contains(path))continue;
     string kind=ClassAudio50(path);var stem=TokenName45(Path.GetFileNameWithoutExtension(path));
     var hit=names.FirstOrDefault(p=>p.name!=""&&stem.StartsWith(p.name,StringComparison.OrdinalIgnoreCase)).t;
     hit??=names.FirstOrDefault(p=>p.baseName.Length>=2&&stem.StartsWith(p.baseName,StringComparison.OrdinalIgnoreCase)).t;
     if(hit==null&&names.Length==1&&(kind!="整曲候选"||!eq(folder.Key,Path.GetDirectoryName(path))))hit=names[0].t;
     if(hit==null&&names.Length>1&&names.Select(p=>FamilyKey(p.t)).Distinct(Paths30).Count()==1&&!eq(folder.Key,Path.GetDirectoryName(path)))
      hit=available.MaxBy(t=>t.Modified);
     if(hit==null||Known50(hit,path))continue;
     try{Add(new(hit,kind,path,"文件名与导出目录推断，未核对声音内容",AudioStamp50(path)));}
     catch(IOException ex){review.Problems.Add(ex.Message);}
    }
   }catch(Exception e)when(e is not OperationCanceledException){review.Problems.Add(folder.Key+"　"+e.Message);}
  }
  foreach(var members in online.GroupBy(FamilyKey,Paths30).Where(g=>g.Count()>1)){
   var group=members.ToDictionary(t=>t.ProjectId);
   TrackFile prior=null;Structure45 old=null;
   foreach(var x in members.OrderBy(VersionNumber50).ThenBy(t=>t.Modified).ThenBy(t=>t.Title)){
    ct.ThrowIfCancellationRequested();
    try{
     var current=ReadStructure45(x.FileName,ct,true);
     progress?.Invoke("比较版本　"+x.Title);
     if(prior!=null&&string.IsNullOrEmpty(x.ParentVersionId)&&CanParent30(x,prior,group)){
      var match=Compare45(x,old,current);
      Add(new(x,"版本树",prior.ProjectId,$"来自《{prior.Title}》？　结构 {match.Percent}%　·　{match.Note}",
       current.Digest+"|"+old.Digest,match.Evidence+"\n"+DiffDetail50(old,current),prior));
     }
     prior=x;old=current;
    }catch(Exception ex)when(ex is not OperationCanceledException){review.Problems.Add(x.FileName+"　"+ex.Message);}
   }
  }
  // 跨目录引用也不能被误判为新导出，所有 RPP 的源路径收齐后再次筛除。
  review.Rows.RemoveAll(r=>AudioKind50(r.Kind)&&used70.Contains(r.Value));
  SuggestWatched70(book,review,ct,Add,used70);
  review.Rows=review.Rows.OrderBy(r=>Array.IndexOf(Tiers60,r.Tier)).ThenBy(r=>Array.IndexOf(InboxKinds50,r.Kind)).ThenBy(r=>r.Track.Title).ToList();
  return review;
 }
 static bool Known50(TrackFile x,string path)=>eq(x.Audio,path)||eq(x.Approved,path)||x.Prints.Contains(path,Paths30)
  ||x.Stems50.Contains(path,Paths30)||x.References50.Contains(path,Paths30);
 // 确认前再次核对扫描依据。批量采用时跳过离线、重命名、内容已更新和已被用户手动指定的条目。
 static bool StillValid50(Suggestion50 row,CancellationToken ct){
  try{
   LocalOnly50(row.Track.FileName);ct.ThrowIfCancellationRequested();
   if(row.Parent!=null){
    LocalOnly50(row.Parent.FileName);
    return row.Signature==Fingerprint30(row.Track.FileName,ct)+"|"+Fingerprint30(row.Parent.FileName,ct);
   }
   if(row.Kind=="风险")return false;
   return row.Signature==AudioStamp50(row.Kind is "分组" or "用途"?row.Track.FileName:row.Value);
  }catch(Exception ex)when(ex is not OperationCanceledException){return false;}
 }
 int Accept50(ShelfData book,IEnumerable<Suggestion50> rows){
  var live=book.Items.ToDictionary(t=>t.ProjectId);int count=0;
  foreach(var row in rows){
   if(!live.TryGetValue(row.Track.ProjectId,out var t)||!eq(t.FileName,row.Track.FileName))continue;
   if(FileKinds60.Contains(row.Kind)){
    if(t.Linked60.Any(a=>eq(a.File,row.Value)))continue;
    t.Linked60.Add(new(row.Value,row.Kind));count++;continue;
   }
   switch(row.Kind){
    case "用途":
     if(t.Purpose60!=""||!Purposes60.Contains(row.Value))continue;
     t.Purpose60=row.Value;break;
    case "分组":
     if(!string.IsNullOrWhiteSpace(t.Group))continue;
     t.Group=row.Value;
     var used=RuleFor50(book,t);if(used!=null&&used.Group==row.Value)used.Uses++;
     break;
    case "版本树":
     if(!string.IsNullOrEmpty(t.ParentVersionId)||!live.TryGetValue(row.Value,out var parent)||
        !eq(parent.FileName,row.Parent?.FileName)||!eq(FamilyKey(t),FamilyKey(parent))||!CanParent30(t,parent,live))continue;
     t.ParentVersionId=parent.ProjectId;break;
    default:
     if(!AudioKind50(row.Kind)||Known50(t,row.Value))continue;
     if(row.Kind=="分轨")t.Stems50.Add(row.Value);
     else if(row.Kind=="参考"){
      t.References50.Add(row.Value);
      // 同一参考文件可能早已由用户分组。补充工程关联时保留参考库里的人工标签。
      if(data==book&&!book.AudioShelf50.Any(s=>eq(s.PathName,row.Value)&&!string.IsNullOrWhiteSpace(s.Group)))
       RegisterReference50(row.Value,"参考曲");
     }else{t.Prints.Add(row.Value);t.ExportTypes50[row.Value]=row.Kind;}
     break;
   }
   count++;
  }
  return count;
 }
}
