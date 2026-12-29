using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Angel;
public sealed class BookCopy {
 public string PathName {get;set;}="";
 public string Origin {get;set;}="";
 public string Title {get;set;}="";
 public string Kind {get;set;}="";
 public string Digest {get;set;}="";
 public DateTime Created {get;set;}
 public DateTime SourceUtc {get;set;}
 public string SourceHash50 {get;set;}="";
 public string MediaStamp50 {get;set;}="";
 public long Size {get;set;}
 public int Media {get;set;}
 public DateTime Checked {get;set;}
 public DateTime ArchiveUtc50 {get;set;}
 public string Failure {get;set;}="";
 [JsonIgnore] public bool Native=>Kind=="REAPER";
 [JsonIgnore] public bool Online {get;set;}
 [JsonIgnore] public string Stamp=>Created.ToLocalTime().ToString("yyyy.MM.dd  HH:mm");
 [JsonIgnore] public string Status=>!Online?"离线":Failure!=""?"异常":Checked==default?"待校验":Native?"可读取":"已校验";
 [JsonIgnore] public string Volume=>Study.Bytes(Size);
 [JsonIgnore] public string Subtitle=>Kind+"    ·    "+Stamp+"    ·    "+Volume;
}
public partial class Study {
 const string Full="媒体归档",Snapshot="工程备份";
 static readonly JsonSerializerOptions jsonOptions=new(){WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
 static string BytesFormat(long n,double div,string label)=>(n/div).ToString("0.##")+" "+label;
 public static string Bytes(long n)=>n>=1073741824?BytesFormat(n,1073741824,"GB"):n>=1048576?BytesFormat(n,1048576,"MB"):n>=1024?BytesFormat(n,1024,"KB"):n+" B";
 sealed record Piece(string Name,long Length,string Hash);
 sealed class Inventory {
  public string Format {get;set;}="AngelStudy/1";
  public string Kind {get;set;}
  public string Origin {get;set;}
  public DateTime Created {get;set;}
  public DateTime SourceUtc {get;set;}
 public string SourceHash50 {get;set;}="";
 public string MediaStamp50 {get;set;}="";
  public string Project {get;set;}
  public string Cover {get;set;}="";
  public string Preview {get;set;}="";
  public string Group {get;set;}="";
  public string Tags {get;set;}="";
  public string Space {get;set;}="";
  public string Note {get;set;}="";
  public List<Piece> Files {get;set;}=new();
 }
 sealed record Plan(TrackFile Item,Report Report,string Kind,Dictionary<string,string> Media,Dictionary<string,string> Paths,string Preview,string Cover,long Size);
 sealed record Restored(string PathName,Inventory Details);
 static string Clean(string name){
  var s=string.Concat(name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c)).Trim().TrimEnd('.');
  if(s.Length>72)s=s[..72].TrimEnd();
  return s.Length>0?s:"工程";
 }
 static void SafeDestination(string folder){
  var path=Path.GetFullPath(folder);
  if(!LocalPath(path)||!Directory.Exists(path)||new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network)throw new IOException("请选择可用的本地文件夹。");
  foreach(var blocked in new[]{stage,home,Path.Combine(root,"Host"),Path.Combine(root,"Library")}){
   if(eq(Norm(blocked),Norm(path))||Within(blocked,path))throw new IOException("请选择配置与书房索引目录以外的位置。");
  }
  for(var info=new DirectoryInfo(path);info!=null;info=info.Parent)
   if(info.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException("目标目录含链接，请选择真实文件夹。");
 }
 static void FreeSpace(string folder,long bytes){
  if(new DriveInfo(Path.GetPathRoot(folder)).AvailableFreeSpace<bytes+1048576)throw new IOException("可用空间不足，预计需要 "+Bytes(bytes)+"。");
 }
 static async Task<Plan> PlanCopy(TrackFile item,string kind,CancellationToken ct,IReadOnlyDictionary<string,string> substitutes=null){
  string path=item.FileName;
  if(!Allowed(path)||!File.Exists(path))throw new IOException("工程已离线。");
  var report=await Scan(path,ct);ct.ThrowIfCancellationRequested();
  if(!report.Ok)throw new IOException(report.Error);
  long bytes=report.ProjectSize;
  var files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  var routes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  var preview="";var cover="";
  if(kind==Full){
   if(report.Remote+report.Problems.Count>0||report.Lost.Any(f=>substitutes?.ContainsKey(f)!=true))throw new IOException("存在缺失、异常或无法收集的媒体，请先检查。仍可单独备份工程。");
   var lost=report.Lost.ToHashSet(StringComparer.OrdinalIgnoreCase);
   foreach(string source in report.Files.Order(StringComparer.OrdinalIgnoreCase)){
    var f=lost.Contains(source)?substitutes[source]:source;
    if(!LocalPath(f)||!MediaExtension(f)||Within(stage,f)||Within(home,f)||!eq(Path.GetExtension(f),Path.GetExtension(source))||new DriveInfo(Path.GetPathRoot(f)).DriveType==DriveType.Network)throw new IOException("需手动确认媒体类型或位置 · "+f);
    if(!files.ContainsKey(f)){
     var media=new FileInfo(f);
     if(!media.Exists||media.Length==0||(media.Attributes&(FileAttributes.Offline|FileAttributes.ReparsePoint))!=0)throw new IOException("媒体不可用 · "+f);
     bytes+=media.Length;
     files[f]=$"Media/{files.Count+1:D4}_"+Clean(Path.GetFileNameWithoutExtension(f))+Path.GetExtension(f);
    }
    routes[source]=files[f];
   }
   string Include(string f,string role){
    if(string.IsNullOrEmpty(f)||f=="!")return "";
    if(!LocalPath(f)||!File.Exists(f)||Within(stage,f)||Within(home,f))throw new IOException("关联文件不可用 · "+f);
    if(files.TryGetValue(f,out var included))return included;
    bytes+=new FileInfo(f).Length;
    return files[f]="Extras/"+role+Path.GetExtension(f);
   }
   var audio=AudioPath(item);
   if(audio!=""&&!IsAudio(audio)||item.Cover!=""&&!IsArt(item.Cover))throw new IOException("请重新选择封面或试听文件。");
   preview=Include(audio,"Preview");cover=Include(item.Cover,"Cover");
  }
  return new(item,report,kind,files,routes,preview,cover,bytes);
 }
 static bool MediaExtension(string path)=>Path.GetExtension(path).ToLowerInvariant() is
  ".wav" or ".wav64" or ".flac" or ".mp3" or ".mp2" or ".aac" or ".m4a" or ".aif" or ".aiff" or ".aifc" or ".ogg" or ".opus" or ".wv" or ".w64" or ".mid" or ".midi" or ".rex" or ".rx2" or ".mp4" or ".mov" or ".mkv" or ".wmv" or ".avi" or ".webm" or ".m4v" or ".mpg" or ".mpeg" or ".mxf" or ".png" or ".bmp" or ".jpg" or ".jpeg" or ".gif" or ".webp" or ".wma" or ".caf" or ".ape" or ".ac3" or ".bwf";
 static Piece Pump(Stream input,Stream output,string name,CancellationToken ct,Action<long> step=null){
  using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  byte[] buffer=new byte[131072];long length=0;int got;
  while((got=input.Read(buffer))>0){
   ct.ThrowIfCancellationRequested();
   hash.AppendData(buffer,0,got);output?.Write(buffer,0,got);length+=got;step?.Invoke(got);
  }
  return new(name,length,Convert.ToHexString(hash.GetHashAndReset()));
 }
 static string FileDigest(Stream file,CancellationToken ct){
  file.Position=0;var h=Pump(file,null,"",ct).Hash;file.Position=0;return h;
 }
 // Only the path token on a parsed SOURCE/FILE line changes. Keep offsets, suffixes, and notes intact.
 static void Rewrite(Stream source,Stream dest,Report r,Func<MediaRef,string> map,CancellationToken ct){
  using var read=new StreamReader(source,new UTF8Encoding(false,true),true,65536,true);
  using var write=new StreamWriter(dest,new UTF8Encoding(false),65536,true);
  int line=0,i=0;
  while(read.ReadLine() is string raw){
   line++;ct.ThrowIfCancellationRequested();
   if(i<r.References.Count&&r.References[i].Line==line){
    var a=r.References[i++];
    var token=raw.Substring(a.Offset,a.Width);
    if(token!=a.Source&&token[1..^1]!=a.Source)throw new IOException("媒体引用已变化，请重新检查。");
    raw=raw[..a.Offset]+"\""+map(a)+"\""+raw[(a.Offset+a.Width)..];
   }
   write.WriteLine(raw);
  }
  if(i!=r.References.Count)throw new IOException("工程发生变化，请重新检查。");
 }
 static BookCopy Build(Plan plan,string folder,CancellationToken ct,Action<long> step=null){
  ct.ThrowIfCancellationRequested();SafeDestination(folder);FreeSpace(folder,plan.Size);
  var x=plan.Item;var r=plan.Report;var now=DateTime.UtcNow;string token=Guid.NewGuid().ToString("N");
  string partial=Path.Combine(folder,".angel-"+token+".partial");
  string final=Path.Combine(folder,$"{Clean(x.Title)} - {plan.Kind} {now.ToLocalTime():yyyyMMdd-HHmmss}-{token[..6]}.angel.zip");
  string staged=partial+".rpp";
  var m=new Inventory{Kind=plan.Kind,Created=now,SourceUtc=r.Stamp,Project=Clean(x.Title)+".rpp",Origin=x.FileName,Cover=plan.Cover,Preview=plan.Preview,Group=x.Group,Tags=x.Tags,Note=x.Note,Space=x.Space};
  bool temp=false;
  try{
   using var original=new FileStream(x.FileName,FileMode.Open,FileAccess.Read,FileShare.Read);
   if(original.Length!=r.ProjectSize||File.GetLastWriteTimeUtc(x.FileName)!=r.Stamp)throw new IOException("工程已改变，请重新检查。");
   // 归档时 RPP 中的相对路径可能被重写。单存重写前的源摘要，才能准确判断恢复演练的适用版本。
   m.SourceHash50=FileDigest(original,ct);original.Position=0;
   if(plan.Kind==Full)m.MediaStamp50=MediaMark50(x.FileName,r.Files);
   using(var sink=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    temp=true;
    using var zip=new ZipArchive(sink,ZipArchiveMode.Create);
    void Store(Stream input,string name){
     var entry=zip.CreateEntry(name,name==m.Project?CompressionLevel.Fastest:CompressionLevel.NoCompression);
     using var output=entry.Open();m.Files.Add(Pump(input,output,name,ct,step));
    }
    if(plan.Kind==Full&&r.References.Count>0){
     using var working=new FileStream(staged,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,65536,FileOptions.DeleteOnClose);
     Rewrite(original,working,r,a=>plan.Paths[a.Actual],ct);working.Position=0;Store(working,m.Project);
    }else Store(original,m.Project);
    foreach(var (file,name) in plan.Media){
     ct.ThrowIfCancellationRequested();
     using var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
     if(input.Length==0)throw new IOException("文件为空 · "+file);
     Store(input,name);
    }
    if(plan.Kind==Full&&m.MediaStamp50!=MediaMark50(x.FileName,r.Files))throw new IOException("媒体在归档期间发生变化，请重试。");
    using var metadata=zip.CreateEntry("Angel.json").Open();
    JsonSerializer.Serialize(metadata,m,jsonOptions);
   }
   var copy=Validate(partial,null,ct);
   ct.ThrowIfCancellationRequested();File.Move(partial,final);temp=false;
   copy.PathName=final;return copy;
  }finally{if(temp)try{File.Delete(partial);}catch(IOException){}}
 }
 static Inventory ReadManifest(ZipArchive zip){
  var entry=zip.GetEntry("Angel.json")??throw new IOException("找不到书房清单。");
  if(entry.Length>16*1024*1024)throw new IOException("清单过大。");
  using var src=entry.Open();var m=JsonSerializer.Deserialize<Inventory>(src);
  if(m==null||m.Format!="AngelStudy/1"||m.Kind is not (Full or Snapshot)||m.Files==null||m.Files.Count==0||zip.Entries.Count!=m.Files.Count+1||!Allowed(m.Origin))throw new IOException("不支持的归档格式。");
  var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var p in m.Files){
   var parts=p.Name.Split('/');
   if(parts.Length>2||parts.Any(k=>string.IsNullOrWhiteSpace(k)||k.Contains('\\')||k.EndsWith('.')||k.EndsWith(' ')||k.IndexOfAny(Path.GetInvalidFileNameChars())>=0||k is "." or "..")||!names.Add(p.Name))throw new IOException("清单含异常文件名。");
   if(parts.Length==1? p.Name!=m.Project||!eq(Path.GetExtension(p.Name),".rpp") : m.Kind!=Full||parts[0] is not ("Media" or "Extras")||!MediaExtension(p.Name))throw new IOException("清单中的文件类型无效。");
   var z=zip.GetEntry(p.Name);
   if(z==null||z.Length!=p.Length||p.Length<=0)throw new IOException("文件长度不符 · "+p.Name);
  }
  if(m.Project==null||!names.Contains(m.Project)||m.Cover!=""&&(!names.Contains(m.Cover)||!IsArt(m.Cover))||m.Preview!=""&&(!names.Contains(m.Preview)||!IsAudio(m.Preview)))throw new IOException("清单引用不完整。");
  return m;
 }
 static BookCopy Validate(string path,string expected,CancellationToken ct,string outputFolder=null,Action<long> step=null){
  using var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
  var hash=FileDigest(stream,ct);
  if(!string.IsNullOrEmpty(expected)&&hash!=expected)throw new IOException("文件哈希与原记录不符，已停止。");
  using var zip=new ZipArchive(stream,ZipArchiveMode.Read);var m=ReadManifest(zip);
  if(outputFolder!=null)FreeSpace(outputFolder,m.Files.Sum(p=>p.Length));
  foreach(var p in m.Files){
   ct.ThrowIfCancellationRequested();
   using var input=zip.GetEntry(p.Name).Open();
   string dest=outputFolder==null?null:Path.GetFullPath(p.Name,outputFolder);
   if(dest!=null){
    if(!Within(outputFolder,dest))throw new IOException("清单中的输出位置无效。");
    Directory.CreateDirectory(Path.GetDirectoryName(dest));
   }
   using var output=dest==null?null:new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None);
   var result=Pump(input,output,p.Name,ct,step);
   if(result!=p)throw new IOException("内容校验失败 · "+p.Name);
  }
  return new BookCopy{Origin=m.Origin,Title=Path.GetFileNameWithoutExtension(m.Origin),Kind=m.Kind,PathName=path,Created=m.Created,SourceUtc=m.SourceUtc,SourceHash50=m.SourceHash50??"",MediaStamp50=m.MediaStamp50??"",ArchiveUtc50=File.GetLastWriteTimeUtc(path),Digest=hash,Size=stream.Length,Media=m.Files.Count(f=>f.Name.StartsWith("Media/")),Online=true,Checked=DateTime.Now};
 }
 static async Task<Restored> Recover(BookCopy copy,string folder,CancellationToken ct){
  SafeDestination(folder);
  string id=Guid.NewGuid().ToString("N");
  string dest=Path.Combine(folder,Clean(copy.Title)+" - 恢复 "+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+id[..6]);
  string work=Path.Combine(folder,".angel-restore-"+id);
  if(Directory.Exists(work)||File.Exists(work))throw new IOException("临时目录已占用。");
  Directory.CreateDirectory(work);
  try{
   Inventory m;
   if(copy.Native){
    m=new Inventory{Origin=copy.Origin,Project=Clean(copy.Title)+".rpp",Kind="REAPER"};
    using var file=File.OpenRead(copy.PathName);
    if(copy.Digest!=""&&FileDigest(file,ct)!=copy.Digest)throw new IOException("备份有变化，请重新检查。");
    using var outFile=new FileStream(Path.Combine(work,m.Project),FileMode.CreateNew,FileAccess.Write,FileShare.None);
    Pump(file,outFile,m.Project,ct);
   }else{
    using var stream=File.OpenRead(copy.PathName);
    using var zip=new ZipArchive(stream,ZipArchiveMode.Read);m=ReadManifest(zip);
    Validate(copy.PathName,copy.Digest,ct,work);
   }
   string project=Path.Combine(work,m.Project);
   var report=await Scan(project,ct,m.Kind==Full?null:Path.GetDirectoryName(m.Origin)).ConfigureAwait(false);
   ct.ThrowIfCancellationRequested();
   if(!report.Ok)throw new IOException(report.Error);
   if(m.Kind==Full&&(report.Missing+report.Remote+report.External+report.Problems.Count>0))throw new IOException("解包后仍有未解析的媒体路径。");
   if(m.Kind!=Full&&report.References.Any(a=>!Path.IsPathFullyQualified(a.Source))){
    string original=Path.Combine(work,"Original.rpp-bak");
    File.Move(project,original);
    using var input=File.OpenRead(original);
    using var output=new FileStream(project,FileMode.CreateNew,FileAccess.Write,FileShare.None);
    Rewrite(input,output,report,a=>a.Actual,ct);
   }
   ct.ThrowIfCancellationRequested();
   Directory.Move(work,dest);
   return new(Path.Combine(dest,m.Project),m);
  }catch{
   if(Within(folder,work)&&Path.GetFileName(work)==".angel-restore-"+id&&Directory.Exists(work))
    try{Directory.Delete(work,true);}catch(IOException){}
   throw;
  }
 }
}
