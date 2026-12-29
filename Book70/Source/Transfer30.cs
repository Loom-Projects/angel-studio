// 书房换机与路径搬迁。只在预览确认后替换内存数据，不改 RPP 中的 SOURCE、素材或压缩包。
// 硬盘迁移与备份恢复共用路径遍历，避免遗漏灵感回链、历史备份来源和封面等弱关联。
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using System.Windows;
namespace Angel;

public partial class Study {
 static void MapLocations30(ShelfData book,Func<string,string> map){
  MapFlow45(book,map);MapReview45(book,map);MapWorks45(book,map);MapInbox50(book,map);
  foreach(var card in book.Walls60.SelectMany(w=>w.Cards).Where(c=>c.File!=""))card.File=map(card.File);
  MapListen50(book,map);
  foreach(var item in book.Items){
   item.FileName=map(item.FileName);item.Audio=map(item.Audio);item.Cover=map(item.Cover);item.ClearCover();
   item.MapJacket40(map);
   foreach(var file in item.Outputs40)if(!string.IsNullOrWhiteSpace(file.Source))file.Source=map(file.Source);
  }
  foreach(var file in book.Listening40.Files)if(!string.IsNullOrWhiteSpace(file.Path))file.Path=map(file.Path);
  foreach(var rule in book.Rules40)rule.Folder=map(rule.Folder);
  foreach(var n in book.Ideas){n.Project=map(n.Project);n.Files=n.Files.Select(map).ToList();}
  foreach(var b in book.SavedCopies){b.PathName=map(b.PathName);b.Origin=map(b.Origin);}
  book.Watch30=book.Watch30.Select(map).Distinct(Paths30).ToList();
  book.Hidden=book.Hidden.Select(map).Distinct(Paths30).ToList();
  book.Mirror30=map(book.Mirror30);book.BackupFolder=map(book.BackupFolder);
 }
 static void RedirectProject30(ShelfData book,string before,string after){
  if(!Allowed(after)||book.Items.Any(x=>eq(x.FileName,after)))throw new IOException("目标已收录或无效。");
  var entry=book.Items.First(x=>eq(x.FileName,before));
  foreach(var n in book.Ideas.Where(n=>eq(n.Project,before)))n.Project=after;
  foreach(var b in book.SavedCopies.Where(b=>eq(b.Origin,before)))b.Origin=after;
  book.Hidden.RemoveAll(p=>eq(p,after));book.Hidden.Add(before);
  // 调用者已复核改名文件的指纹；人工重新选择时由 Relink 单独清空。
  string sameHash=entry.Identity30;
  entry.FileName=after;entry.Refresh();entry.Identity30=sameHash;entry.CachedModified30=entry.Modified;
 }
 static bool Under30(string dir,string path){
  if(string.IsNullOrEmpty(dir)||string.IsNullOrEmpty(path)||!LocalPath(path))return false;
  string prefix=Path.GetFullPath(dir).TrimEnd('\\')+"\\";
  return Path.GetFullPath(path).StartsWith(prefix,StringComparison.OrdinalIgnoreCase);
 }
 static bool Exists30(string file)=>File.Exists(file)||Directory.Exists(file);
 sealed record Migration30(ShelfData Book,int Projects,int Links,List<string> Lines);
 // 只对离线条目提出建议。重复目的、仍在线的原件、文件大小变化等情况都留给人工复查。
 static Migration30 PlanMove30(ShelfData copy,string from,string to,CancellationToken ct){
  if(!LocalPath(from)||!LocalPath(to)||!Directory.Exists(to)||eq(Norm(from),Norm(to)))throw new IOException("需要两个不同的本地位置，目标目录应在线。");
  string Map(string f)=>Path.GetFullPath(Path.Combine(to,Path.GetRelativePath(from,f)));
  var lines=new List<string>();var moves=new Dictionary<string,string>(Paths30);
  var reserved=copy.Items.Select(i=>i.FileName).ToHashSet(Paths30);
  var rejected=new HashSet<string>(Paths30);
  foreach(var x in copy.Items){
   ct.ThrowIfCancellationRequested();
   if(!Under30(from,x.FileName)||File.Exists(x.FileName))continue;
   var next=Map(x.FileName);var fi=new FileInfo(next);
   string why=!fi.Exists?"未找到":!Allowed(next)||!reserved.Add(next)?"已收录或受保护":
              x.CachedSize30>0&&x.CachedSize30!=fi.Length?"大小改变":x.Identity30!=""&&Fingerprint30(next,ct)!=x.Identity30?"内容改变":"";
   if(why!=""){rejected.Add(x.FileName);lines.Add("跳过（"+why+"）  "+x.FileName);continue;}
   moves[x.FileName]=next;lines.Add(x.FileName+"\n   →  "+next);
  }
  int files=moves.Count;
  string Redirect(string f){
   ct.ThrowIfCancellationRequested();
   if(string.IsNullOrEmpty(f)||rejected.Contains(f))return f;
   if(moves.TryGetValue(f,out var v))return v;
   if(!(Under30(from,f)||LocalPath(f)&&eq(Norm(from),Norm(f)))||Exists30(f))return f;
   var dest=Map(f);if(!Exists30(dest))return f;
   moves[f]=dest;lines.Add(f+"\n   →  "+dest);return dest;
  }
  MapLocations30(copy,Redirect);
  foreach(var x in copy.Items)x.Refresh();
  return new(copy,files,moves.Count-files,lines);
 }
 // 导出不会夹带外部启动配置或让另一台机器自动执行备份。路径相同的附件只收录一次。
 // 4.5 起可选 UTC 文件时间。旧清单反序列化为 0，仍需人工核实，禁止拿批注里的旧戳推测文件时间。
 sealed record Asset30(string Origin,string Member,long Length,string Digest,long UtcTicks=0);
 sealed record Bundle30(string Format,string IndexDigest,List<Asset30> Assets);
 static IEnumerable<string> Extras30(ShelfData d)=>d.Items.SelectMany(x=>new[]{x.Cover,x.Audio,x.Jacket40?.Picture})
  .Concat(WorkAssets45(d)).Concat(InboxAssets50(d)).Concat(d.Walls60.SelectMany(w=>w.Cards.Select(c=>c.File))).Concat(ListenAssets50(d))
  .Concat(d.Items.SelectMany(x=>x.AudioDrafts45.Select(a=>a.PathName)))
  .Concat(d.Items.SelectMany(x=>x.ReviewVersions45.Select(a=>a.PathName)))
  .Concat(d.Listening40.LocalDrafts45.Select(a=>a.PathName))
  .Concat(d.Listening40.LocalVotes45.Select(a=>a.PathName))
  .Concat(d.Listening40.Files.Select(x=>x.Path))
  .Concat(d.Ideas.SelectMany(i=>i.Files)).Where(p=>!string.IsNullOrWhiteSpace(p)&&p!="!").Distinct(Paths30);
 static bool TransferKind30(string f)=>Regex.IsMatch(Path.GetExtension(f),@"^\.(wav|mp3|flac|ogg|opus|m4a|aiff?|aac|mid|midi|mp4|mov|mkv|avi|wmv|webm|png|bmp|webp|gif|jpe?g|txt|md|pdf|docx|rtf|odt|mscz|srt|lrc|musicxml|mxl)$",RegexOptions.IgnoreCase);
 static string Digest30(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
 static void Unbind30(ShelfData d){
  d.DraftFolder45="";d.CleanOnExit60=false;d.Cleanup70="手动";d.WatchFolders70=[];d.Aliases70??=[];d.AutoSample70=false;d.LastSample70=default;d.VerifyVault60=false;d.VaultAlert60="";d.CheckedVault60=default;d.LastDrillKey60="";d.LastVersionDrill60=default;d.VaultPath60="";d.Volumes60=[];d.SessionAfterOpen50=false;d.IdeaRoots50=[];
  foreach(var x in d.Items)x.ShareReview=false;
  d.Program30=d.Workspace30="";d.ImportRecent30=false;d.Paused30=true;
  d.UpdateDir40="";d.AutoCheck40=false;
  d.Daily30=d.Verify30=d.Milestone30=false;d.Verified30=default;
 }
 static (int copied,int skipped) BundleWrite30(ShelfData d,string target,CancellationToken ct){
  Unbind30(d);
  var entries=new List<Asset30>();var bytes=JsonSerializer.SerializeToUtf8Bytes(d,Compact30);
  var temp=target+"."+Guid.NewGuid().ToString("N")+".partial";int skipped=0;
  try{
   using(var z=ZipFile.Open(temp,ZipArchiveMode.Create)){
    using(var main=z.CreateEntry("index.json").Open())main.Write(bytes);
    foreach(var p in Extras30(d)){
     ct.ThrowIfCancellationRequested();
     if(!LocalPath(p)||!TransferKind30(p)||!File.Exists(p)||(File.GetAttributes(p)&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0){skipped++;continue;}
     string name="assets/"+entries.Count.ToString("D6")+Path.GetExtension(p).ToLowerInvariant();
     using var source=File.OpenRead(p);
     if(source.Length>4L*1024*1024*1024){skipped++;continue;}
     using var output=z.CreateEntry(name,CompressionLevel.NoCompression).Open();
     var meta=Pump(source,output,name,ct,null);
     entries.Add(new(p,name,meta.Length,meta.Hash,File.GetLastWriteTimeUtc(p).Ticks));
    }
    using var manifest=z.CreateEntry("library.json").Open();
    JsonSerializer.Serialize(manifest,new Bundle30("Study3/1",Digest30(bytes),entries));
   }
   ct.ThrowIfCancellationRequested();File.Move(temp,target);return (entries.Count,skipped);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static byte[] Slice30(ZipArchive z,string n,int limit){
  var entry=z.GetEntry(n)??throw new IOException("缺少 "+n);
  if(entry.Length>limit)throw new IOException("清单或索引体积异常。");
  using var s=entry.Open();var bytes=new byte[(int)entry.Length];s.ReadExactly(bytes);if(s.ReadByte()!=-1)throw new IOException("索引长度不符。");
  return bytes;
 }
 // 预览只读取清单和索引。确认后才提取到全新目录，忽略包中原始目录结构。
 static (ShelfData book,int count,string digest) ReadBundle30(string source,bool extract,CancellationToken ct,string expected=null){
  if(!source.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)){
   var plain=ReadData30(source);Unbind30(plain);return (plain,0,"");
  }
  using var zip=ZipFile.OpenRead(source);
  var bytes=Slice30(zip,"index.json",128*1024*1024);
  var head=Slice30(zip,"library.json",16*1024*1024);var token=Digest30(head);
  var m=JsonSerializer.Deserialize<Bundle30>(head);
  if(m?.Format!="Study3/1"||m.Assets==null||m.IndexDigest!=Digest30(bytes)||expected!=null&&expected!=token||
     m.Assets.Count>999999||zip.Entries.Count!=m.Assets.Count+2)throw new IOException("迁移包内容有变或格式不受支持。");
  var d=Parse30(bytes);Unbind30(d);
  var extra=Extras30(d).ToHashSet(Paths30);
  long total=0;
  for(int k=0;k<m.Assets.Count;k++){
   var a=m.Assets[k];
   if(a==null||!extra.Remove(a.Origin)||a.Member!="assets/"+k.ToString("D6")+Path.GetExtension(a.Origin).ToLowerInvariant()||
      !TransferKind30(a.Member)||a.Length<0||a.Length>4294967296L||zip.GetEntry(a.Member)?.Length!=a.Length)
    throw new IOException("附件清单无效。");
   total=checked(total+a.Length);
  }
  if(!extract||m.Assets.Count==0)return (d,m.Assets.Count,token);
  FreeSpace(LibraryDir30,total);
  var dir=Path.Combine(LibraryDir30,"Imported",Guid.NewGuid().ToString("N"));
  var made=new List<string>();
  try{
   Directory.CreateDirectory(dir);
   for(var p=new DirectoryInfo(dir);p!=null;p=p.Parent)if(p.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException("附件位置包含目录链接。");
   var dest=new Dictionary<string,string>(Paths30);
   foreach(var a in m.Assets){
    ct.ThrowIfCancellationRequested();
    string name=Path.Combine(dir,Path.GetFileName(a.Member));
    using var input=zip.GetEntry(a.Member).Open();
    using var output=new FileStream(name,FileMode.CreateNew,FileAccess.Write,FileShare.None);
    made.Add(name);
    var result=Pump(input,output,a.Member,ct,null);
    if(result.Hash!=a.Digest||result.Length!=a.Length)throw new IOException("附件校验未通过，保留当前书房。");
    // 只给刚刚按完整哈希验证的新附件恢复时间，不改导出源，也不重签历史定稿。
    // 文件系统精度不足时读回的戳会不同，留声室沿用「文件已变化」的保守判定。
    output.Dispose();
    if(a.UtcTicks>=DateTime.UnixEpoch.Ticks&&a.UtcTicks<=DateTime.MaxValue.Ticks)
     File.SetLastWriteTimeUtc(name,new DateTime(a.UtcTicks,DateTimeKind.Utc));
    dest.Add(a.Origin,name);
   }
   MapLocations30(d,p=>p!=null&&dest.TryGetValue(p,out var local)?local:p);
   return (d,m.Assets.Count,token);
  }catch{
   foreach(var path in made)if(Under30(dir,path))File.Delete(path);
   throw;
  }
 }
}
