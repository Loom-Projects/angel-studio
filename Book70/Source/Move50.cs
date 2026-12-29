// 工程搬家只创建隔离的新目录。预检、提交、复核、撤回共用清单格式。绝不替换源文件或把旧索引重定向到副本。
// 入口 MovePage50 启动后台任务；测试只在 QA 中使用模拟工程。所有目录核验均拒绝网络位置和重解析点。
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Angel;

public sealed class MoveRecord50 {
 public string Parent {get;set;}="";
 public string Id {get;set;}="";
 public string Digest {get;set;}="";
 public DateTime Created {get;set;}
 public bool Parked {get;set;}
 public int Projects {get;set;}
 public int Files {get;set;}
}
public partial class Study {
 const string Manifest50="搬家清单.json";
 sealed record MoveSource50(string Path,string Target,string Digest,long Length);
 sealed record MovingProject50(MoveSource50 File,Report Scan);
 sealed class Route50 {
  public string Parent="",Id=Guid.NewGuid().ToString("N");
  public List<MovingProject50> Projects=[];
  public Dictionary<string,MoveSource50> Assets=new(Paths30);
  public Dictionary<string,MoveSource50> Unique=new(Paths30);
  public long Raw,Bytes,Free;
  public int Refs;
  // 为引号、增长的相对路径、目录元数据和清单留余量。实际写入失败时不提交暂存区。
  public long Required=>checked(Bytes+1048576L+4096L*(Projects.Count+Assets.Count+Refs));
 }
 sealed record Member50(string File,string Hash,long Length,string SourceHash,string[] Links);
 sealed record Ledger50(string Format,string Id,List<Member50> Entries);
 static void LocalOnly50(string file){
  if(string.IsNullOrEmpty(file)||!Readable301(file,out _)||new FileInfo(file).Length==0)
   throw new IOException("离线、空文件或位置不可用　"+file);
  for(var d=Directory.GetParent(file);d!=null;d=d.Parent)
   if((d.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)throw new IOException("路径经过链接或离线目录　"+file);
 }
 static string MoveFolder50(string parent,string id,bool parked=false){
  if(!Guid.TryParseExact(id,"N",out _))throw new IOException("无效搬家记录。");
  // 回退不删除任何数据，改为明确命名、索引器会跳过的同级保留目录。可再次验证并恢复。
  return Path.Combine(parent,(parked?".angel-restore-已撤回-":"书房搬家-")+id);
 }
 static IEnumerable<string> Extras50(TrackFile x)=>x.Prints.Concat(x.Stems50).Concat(x.References50)
  .Concat(x.Production?.Files.Select(f=>f.Path)??[]).Concat([x.Audio,x.Approved,x.Cover])
  .Where(f=>!string.IsNullOrWhiteSpace(f)&&f!="!").Distinct(Paths30);

 // 先只读收集。相同路径只算一份，不同路径的同内容、同后缀媒体也可复用。异后缀文件保留独立解码语义。
 static async Task<Route50> PlanMove50(TrackFile[] items,string parent,bool extras,CancellationToken ct,Action<string> progress=null){
  ct.ThrowIfCancellationRequested();SafeDestination(parent);
  if(items.Length==0)throw new IOException("请至少选择一个工程。");
  var plan=new Route50{Parent=Path.GetFullPath(parent)};
  foreach(var x in items.DistinctBy(t=>t.FileName,Paths30)){
   ct.ThrowIfCancellationRequested();
   progress?.Invoke($"预检 {plan.Projects.Count+1} / {items.Length}　{x.Title}");
   if(!Allowed(x.FileName))throw new IOException("只可搬运普通 RPP。");
   LocalOnly50(x.FileName);
   if(eq(Norm(x.Dir),Norm(parent))||Under30(x.Dir,parent))throw new IOException("请选择源工程目录外的目标位置。");
   // 保持同一只读句柄，避免结构扫描和源摘要来自两个保存版本。
   using var src=File.Open(x.FileName,FileMode.Open,FileAccess.Read,FileShare.Read);
   var hash=FileDigest(src,ct);var r=await Scan(x.FileName,ct).ConfigureAwait(false);ct.ThrowIfCancellationRequested();
   if(!r.Ok||r.Missing+r.Remote+r.Problems.Count>0)
    throw new IOException(x.Title+" 无法完整搬运。请先处理缺失素材、未知位置和子工程。\n"+string.Join("\n",r.Lost.Concat(r.Problems).Concat(r.Other).Append(r.Error).Take(12)));
   string label=Path.Combine("Projects",$"{plan.Projects.Count+1:D4}-{Clean(x.Title)}.rpp");
   plan.Projects.Add(new(new(x.FileName,label,hash,src.Length),r));
   plan.Raw+=src.Length;plan.Bytes+=src.Length;plan.Refs+=r.References.Count;
   foreach(string file in r.Files.Concat(extras?Extras50(x):[]).Distinct(Paths30)){
    ct.ThrowIfCancellationRequested();
    bool media=r.Files.Contains(file);
    if(media?!MediaExtension(file):!TransferKind30(file))throw new IOException("不支持的文件类型　"+file);
    if(plan.Assets.TryGetValue(file,out var seen)){plan.Raw+=seen.Length;continue;}
    LocalOnly50(file);
    progress?.Invoke($"估算容量　已核对 {Bytes(plan.Bytes)}　{Path.GetFileName(file)}");
    using var input=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read);
    string digest=FileDigest(input,ct);string key=digest+Path.GetExtension(file);
    plan.Raw+=input.Length;
    if(!plan.Unique.TryGetValue(key,out var asset)){
     string rel=Path.Combine(media?"Media":"Extras",$"{plan.Unique.Count+1:D5}-{Clean(Path.GetFileNameWithoutExtension(file))}{Path.GetExtension(file)}");
     asset=new(file,rel,digest,input.Length);
     plan.Unique[key]=asset;plan.Bytes+=asset.Length;
    }
    plan.Assets[file]=asset with{Path=file};
   }
  }
  plan.Free=new DriveInfo(Path.GetPathRoot(parent)).AvailableFreeSpace;
  return plan;
 }
 // 逐行保留原始换行符、UTF-8 BOM 和所有非路径文本。避免通用换行重写影响备注、MIDI 和插件状态。
 // 以 Archive.Scan 返回的行号、字符偏移和旧 token 三重匹配，绝不全局替换同名的轨道或笔记内容。
 static void RewriteMove50(Stream source,Stream target,Report report,string[] relative,CancellationToken ct){
  var encoding=new UTF8Encoding(false,true);
  Span<byte> head=stackalloc byte[3];
  if(source.Read(head)==3&&head.SequenceEqual(Encoding.UTF8.Preamble))target.Write(head);
  else source.Position=0;
  using var input=new StreamReader(source,encoding,false,65536,true);
  using var output=new StreamWriter(target,encoding,65536,true);
  var buf=new StringBuilder();int n=1,pos=0;
  void Line(){
   ct.ThrowIfCancellationRequested();
   if(pos<report.References.Count&&report.References[pos].Line==n){
    var r=report.References[pos];
    string old=buf.ToString(r.Offset,r.Width);
    if(old!=r.Source&&(old.Length<2||old[1..^1]!=r.Source))throw new IOException("媒体引用已变化。");
    buf.Remove(r.Offset,r.Width).Insert(r.Offset,"\""+relative[pos++]+"\"");
   }
   output.Write(buf);buf.Clear();n++;
  }
  int i;
  while((i=input.Read())>=0){
   if(i is 10 or 13){
    Line();output.Write((char)i);
    if(i==13&&input.Peek()==10)output.Write((char)input.Read());
   }else buf.Append((char)i);
  }
  if(buf.Length>0)Line();
  if(pos!=relative.Length)throw new IOException("媒体引用数量不符。");
 }
 static string MoveDetails50(Route50 p)=>string.Join("\n",p.Projects.Select(q=>q.File.Path+"  →  "+q.File.Target+
  $"　{q.Scan.References.Count} 个引用 · {q.Scan.Plugins} 个插件实例").Concat(p.Assets.Values.Select(f=>f.Path+"  →  "+f.Target+"　"+Bytes(f.Length))));
 static string MoveSummary50(Route50 p)=>$"{p.Projects.Count} 份工程　{p.Refs} 个引用　{p.Unique.Count} 份唯一文件\n"+
  $"去重前 {Bytes(p.Raw)}　节省 {Bytes(p.Raw-p.Bytes)}　含余量预计 {Bytes(p.Required)}　可用 {Bytes(p.Free)}";

 // 只在本轮唯一临时区以 CreateNew 写入，并在发布前逐项重新读盘。清理时只操作本次成功创建的文件；
 // 任何异常都保留原工程，若有额外未知内容则宁可留下临时目录也不递归删除。
 static async Task<MoveRecord50> CopyMove50(Route50 plan,CancellationToken ct,Action<string> progress=null){
  ct.ThrowIfCancellationRequested();SafeDestination(plan.Parent);FreeSpace(plan.Parent,plan.Required);
  var rec=new MoveRecord50{Id=plan.Id,Parent=plan.Parent,Projects=plan.Projects.Count,Files=plan.Unique.Count,Created=DateTime.Now};
  string final=MoveFolder50(rec.Parent,rec.Id);
  string temp=Path.Combine(rec.Parent,".angel-restore-搬家-"+Guid.NewGuid().ToString("N"));
  if(Directory.Exists(final)||Directory.Exists(temp))throw new IOException("目标已存在，请重新预览。");
  var made=new List<string>();var created=new HashSet<string>(Paths30);var ledger=new Ledger50("StudyMove/1",rec.Id,[]);
  FileStream New(string relative){
   string dest=Path.Combine(temp,relative),dir=Path.GetDirectoryName(dest);
   if(!eq(dir,temp)&&created.Add(dir))Directory.CreateDirectory(dir);
   SafeDestination(dir);
   var file=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None);
   made.Add(dest);return file;
  }
  try{
   Directory.CreateDirectory(temp);
   var copied=new HashSet<string>(Paths30);
   foreach(var f in plan.Assets.Values){
    ct.ThrowIfCancellationRequested();LocalOnly50(f.Path);
    progress?.Invoke($"已复制 {copied.Count} / {plan.Unique.Count}　{Path.GetFileName(f.Path)}");
    using var source=File.Open(f.Path,FileMode.Open,FileAccess.Read,FileShare.Read);
    if(!copied.Add(f.Target)){
     if(FileDigest(source,ct)!=f.Digest)throw new IOException("重复素材在预览后变化　"+f.Path);
     continue;
    }
    using var dst=New(f.Target);var piece=Pump(source,dst,f.Target,ct);
    if(piece.Hash!=f.Digest||piece.Length!=f.Length)throw new IOException("素材在预览后变化　"+f.Path);
    ledger.Entries.Add(new(f.Target,piece.Hash,piece.Length,f.Digest,null));
   }
   foreach(var project in plan.Projects){
    var f=project.File;LocalOnly50(f.Path);
    progress?.Invoke("更新副本媒体引用　"+Path.GetFileName(f.Path));
    using var src=File.Open(f.Path,FileMode.Open,FileAccess.Read,FileShare.Read);
    if(FileDigest(src,ct)!=f.Digest)throw new IOException("工程在预览后变化　"+f.Path);
    var links=project.Scan.References.Select(r=>plan.Assets[r.Actual].Target).ToArray();
    using(var dst=New(f.Target))RewriteMove50(src,dst,project.Scan,links.Select(s=>Path.Combine("..",s)).ToArray(),ct);
    var value=Path.Combine(temp,f.Target);
    ledger.Entries.Add(new(f.Target,Fingerprint30(value,ct),new FileInfo(value).Length,f.Digest,links));
   }
   using(var dst=New(Manifest50))JsonSerializer.Serialize(dst,ledger,jsonOptions);
   rec.Digest=Fingerprint30(Path.Combine(temp,Manifest50),ct);
   await VerifyFolder50(rec,temp,ct,progress).ConfigureAwait(false);
   ct.ThrowIfCancellationRequested();Directory.Move(temp,final);
   return rec;
  }catch{
   foreach(var file in made)try{SafeDestination(Path.GetDirectoryName(file));File.Delete(file);}catch{}
   foreach(var dir in created.Append(temp))try{SafeDestination(dir);Directory.Delete(dir,false);}catch{}
   throw;
  }
 }
 // 每次复核均从书房保存的清单摘要开始，拒绝路径越界、附加/缺少文件、链接和媒体顺序改变。
 // 不信任导入的 JSON。撤回仅允许整批无变动的本程序副本，绝不会根据清单逐条删除文件。
 static async Task VerifyFolder50(MoveRecord50 rec,string dir,CancellationToken ct,Action<string> progress=null){
  SafeDestination(dir);ct.ThrowIfCancellationRequested();
  string manifest=Path.Combine(dir,Manifest50);LocalOnly50(manifest);
  using var file=File.Open(manifest,FileMode.Open,FileAccess.Read,FileShare.Read);
  if(FileDigest(file,ct)!=rec.Digest)throw new IOException("搬家清单已改变。");
  var m=JsonSerializer.Deserialize<Ledger50>(file);
  if(m?.Format!="StudyMove/1"||m.Id!=rec.Id||m.Entries==null||m.Entries.Count==0)throw new IOException("清单格式或批次不匹配。");
  var paths=new HashSet<string>(Paths30){Manifest50};var folders=new HashSet<string>(Paths30);
  foreach(var e in m.Entries){
   ct.ThrowIfCancellationRequested();
   progress?.Invoke($"重读校验 {paths.Count} / {m.Entries.Count}　{e.File}");
   if(!Regex.IsMatch(e.File,@"^(Projects|Media|Extras)\\[^\\/:]+$")||!paths.Add(e.File))throw new IOException("清单路径无效。");
   string full=Path.GetFullPath(e.File,dir);
   if(!Within(dir,full))throw new IOException("清单越界。");
   folders.Add(Path.GetDirectoryName(e.File));LocalOnly50(full);
   using var input=File.Open(full,FileMode.Open,FileAccess.Read,FileShare.Read);
   if(input.Length!=e.Length||FileDigest(input,ct)!=e.Hash)throw new IOException("副本已改变，拒绝自动回退　"+e.File);
   if(e.Links==null)continue;
   var r=await Scan(full,ct).ConfigureAwait(false);ct.ThrowIfCancellationRequested();
   if(!r.Ok||r.Missing+r.Remote+r.Problems.Count!=0||!r.References.Select(v=>v.Actual)
       .SequenceEqual(e.Links.Select(v=>Path.GetFullPath(v,dir)),Paths30)||r.Files.Any(f=>!Within(dir,f)))
    throw new IOException("副本媒体引用未闭合　"+e.File);
  }
  if(!folders.SetEquals(Directory.EnumerateDirectories(dir).Select(Path.GetFileName)))throw new IOException("副本目录列表有变化。");
  var files=folders.Append("").SelectMany(f=>Directory.EnumerateFiles(Path.Combine(dir,f))).Select(f=>Path.GetRelativePath(dir,f));
  if(!paths.SetEquals(files)||folders.Any(f=>Directory.EnumerateDirectories(Path.Combine(dir,f)).Any()))throw new IOException("副本中有新增或缺少的文件。");
 }
 static async Task CheckMove50(MoveRecord50 rec,bool toggle,CancellationToken ct,Action<string> progress=null){
  SafeDestination(rec.Parent);
  var source=MoveFolder50(rec.Parent,rec.Id,rec.Parked);
  await VerifyFolder50(rec,source,ct,progress).ConfigureAwait(false);
  if(!toggle)return;
  ct.ThrowIfCancellationRequested();Directory.Move(source,MoveFolder50(rec.Parent,rec.Id,!rec.Parked));
  // 记录更新由界面线程完成，避免索引写入在目录改名之前先行落盘。
 }
}
