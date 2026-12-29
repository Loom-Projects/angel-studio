// 7.0 便携更新的共享引擎，由书房的「便携更新」和独立 Patch70 调用。只读本地差量包与摘要回执。
// 同名回执只能检测传输错误，不能证明发布者身份。用户必须在独立渠道确认来源、检查摘要后明确许可。
// 发布前完整重建同一卷上的新目录；保留未知文件的旧目录不会被清空，安装版始终拒绝交给便携更新器。
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
namespace Angel;
internal static class PortableSafe70 {
 internal sealed record Entry(string Name,string Old,string New,long Size);
 internal sealed record Extra(string Name,string Hash,long Size,long Ticks);
 internal sealed record Review(string Root,string Package,string Hash,string Before,string After,
  List<Entry> Files,List<Extra> Personal,bool InPlace,List<string> EmptyFolders){
  public int Changed=>Files.Count(e=>e.Old!=e.New);
  public long Required=>Files.Sum(e=>e.Size)+Personal.Sum(e=>e.Size);
 }
 internal sealed record Receipt(string Current,string Previous,int Count,int Personal);
 static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
 static void Need(bool predicate,string message="差量清单或本地文件不符合要求。"){
  if(!predicate)throw new InvalidDataException(message);
 }
 // Windows 的设备别名、尾部点、ADS 及重新解析项不能进入清单，也不能进入目标路径。
 static void Local(string path){
  Need(Path.IsPathFullyQualified(path)&&path.Length>3&&char.IsAsciiLetter(path[0])&&path[1]==':'&&path[2]=='\\'&&
   path.IndexOf(':',2)<0&&new DriveInfo(path[..3]).DriveType is DriveType.Fixed or DriveType.Removable,"仅支持本地磁盘的独立文件夹。");
  for(string p=path;p!=null;p=Path.GetDirectoryName(p))
   Need((File.GetAttributes(p)&(FileAttributes.Offline|FileAttributes.ReparsePoint|(FileAttributes)0x00440000))==0,"请使用已下载的文件，不可包含链接目录。");
 }
 static bool Below(string folder,string item)=>item.StartsWith(folder+"\\",StringComparison.OrdinalIgnoreCase);
 static string Child(string folder,string relative){
  var path=Path.GetFullPath(relative,folder);
  Need(Below(folder,path)&&path.Length<250,"路径过长或越界。请缩短更新目录名。");return path;
 }
 static void Valid(string path){
  Need(!string.IsNullOrWhiteSpace(path)&&path.Length<210&&!path.Contains('\\'));
  foreach(string part in path.Split('/')){
   Need(part.Length>0&&!part.EndsWith(' ')&&!part.EndsWith('.')&&!part.StartsWith('.')&&part.IndexOfAny(Path.GetInvalidFileNameChars())<0
    &&!CI.Equals(part,"Library")&&!Regex.IsMatch(part,@"^(?:CON|AUX|NUL|PRN|COM[1-9¹²³]|LPT[1-9¹²³])(?:\.|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant));
  }
  // 扩展名范围与 Portable.py 对称。公开包不可替换个人 JSON、任意可执行文件或外部资料。
  var ext=Path.GetExtension(path).ToLowerInvariant();
  Need(ext switch{
   ".exe"=>path is "彼岸书房.exe" or "createdump.exe",
   ".json"=>path is "彼岸书房.deps.json" or "彼岸书房.runtimeconfig.json"||path.StartsWith("Profile/AngelData/Workspaces/",StringComparison.Ordinal),
   ".dll" or ".png" or ".md" or ".txt" or ".lua"=>true,
   _=>Path.GetFileName(path)=="LICENSE"
  });
 }
 static string Read(Stream source,Stream destination,CancellationToken ct,long maxSize=long.MaxValue){
  using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  byte[] bytes=System.Buffers.ArrayPool<byte>.Shared.Rent(131072);
  try{
   int read;long count=0;
   while((read=source.Read(bytes))>0){
    ct.ThrowIfCancellationRequested();count=checked(count+read);Need(count<=maxSize,"条目超出声明范围。");
    digest.AppendData(bytes,0,read);destination?.Write(bytes,0,read);
   }
   if(maxSize!=long.MaxValue)Need(count==maxSize,"条目大小发生变化。");
   return Convert.ToHexString(digest.GetHashAndReset());
  }finally{System.Buffers.ArrayPool<byte>.Shared.Return(bytes);}
 }
 static string Digest(string file,CancellationToken ct){
  Local(file);using var stream=File.OpenRead(file);return Read(stream,null,ct);
 }
 static bool IsHash(string hash)=>hash?.Length==64&&hash.All(char.IsAsciiHexDigitUpper);
 static void Closed(string folder){
  Need(!CI.Equals(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),folder),"请使用独立便携更新器，先关闭目标书房。");
  foreach(var p in Process.GetProcessesByName("彼岸书房")){
   using(p){
    string path;
    try{path=p.MainModule?.FileName;}catch(InvalidOperationException){continue;}
    Need(!CI.Equals(path,Path.Combine(folder,"彼岸书房.exe")),"此副本正在运行，请关闭它再开始。");
   }
  }
  // 启动中的程序可能尚未出现在进程枚举里，写锁冲突时同样在提交前停止。
  using var check=File.Open(Path.Combine(folder,"彼岸书房.exe"),FileMode.Open,FileAccess.ReadWrite,FileShare.None);
 }
 static (List<Entry> files,string before,string after) Manifest(ZipArchive patch){
  Need(patch.Entries.Count is >0 and <15000&&patch.Entries.Select(p=>p.FullName).Distinct(CI).Count()==patch.Entries.Count);
  var table=patch.GetEntry("patch.tsv");Need(table!=null&&table.Length is >0 and <8388608);
  using var buffer=new MemoryStream();using(var stream=table.Open())Read(stream,buffer,default,table.Length);
  using var reader=new StringReader(new UTF8Encoding(false,true).GetString(buffer.ToArray()));
  var top=reader.ReadLine()?.Split('\t');Need(top?.Length==3&&top[0]=="ANGEL-STUDY-PATCH-1"&&
   Version.TryParse(top[1],out var old)&&Version.TryParse(top[2],out var next)&&next>old&&old.Major>=6,"版本必须从 6.0 或更高版本向前更新。");
  var list=new List<Entry>();var seen=new HashSet<string>(CI);var payloads=new HashSet<string>();
  while(reader.ReadLine() is string line){
   var fields=line.Split('\t');Need(fields.Length==4);
   var (name,a,b)=(fields[0],fields[1],fields[2]);Valid(name);
   Need(long.TryParse(fields[3],out var size)&&size is >=0 and <=1073741824);
   Need(list.Count<15000&&seen.Add(name)&&(a=="-"||IsHash(a))&&(b=="-"||IsHash(b))&&!(a=="-"&&b=="-"));
   if(b=="-")Need(size==0);
   else if(a!=b){Need(patch.GetEntry(b)?.Length==size,"数据包缺少变更内容。");payloads.Add(b);}
   list.Add(new(name,a,b,size));
  }
  Need(patch.Entries.Count==payloads.Count+1&&list.Sum(p=>p.Size)<=4L*1024*1024*1024);
  foreach(string name in new[]{"彼岸书房.exe","彼岸书房.dll","书房使用说明.md","coreclr.dll"})
   Need(list.Any(r=>r.Name==name&&r.Old!="-"&&r.New!="-"),"差量包缺少必要的程序文件。");
  return (list,top[1],top[2]);
 }
 // 仅在原地模式枚举个人资料，新版本并存时不会打开旧索引。原地模式遇到未登记的程序外文件保守拒绝。
 static (List<Extra> files,List<string> folders) Collect(string folder,List<Entry> index,CancellationToken ct){
  var expected=index.Where(e=>e.Old!="-").Select(e=>e.Name).ToHashSet(CI);
  var result=new List<Extra>();var folders=new List<string>();var stack=new Stack<string>();stack.Push(folder);
  while(stack.TryPop(out var dir)){
   ct.ThrowIfCancellationRequested();Local(dir);
   foreach(var file in new DirectoryInfo(dir).EnumerateFileSystemInfos()){
    Local(file.FullName);
    var name=Path.GetRelativePath(folder,file.FullName).Replace('\\','/');
    if(file is DirectoryInfo){
     if(CI.Equals(name,"Library")||name.StartsWith("Library/",StringComparison.OrdinalIgnoreCase))folders.Add(name);
     else Need(expected.Any(f=>f.StartsWith(name+"/",StringComparison.OrdinalIgnoreCase)),"目录内有其它资料，请选择双版并存。");
     stack.Push(file.FullName);continue;
    }
    if(expected.Contains(name))continue;
    Need(name.StartsWith("Library/",StringComparison.OrdinalIgnoreCase),"发现未登记的个人文件，请使用双版并存模式。");
    using var input=File.OpenRead(file.FullName);
    result.Add(new(name,Read(input,null,ct),input.Length,file.LastWriteTimeUtc.Ticks));
   }
  }
  return (result.OrderBy(f=>f.Name,CI).ToList(),folders.Order(CI).ToList());
 }
 internal static Review Inspect(string path,string file,bool inPlace,CancellationToken ct=default,Action<string> progress=null){
  path=Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));file=Path.GetFullPath(file);
  Local(path);Local(file);Local(file+".sha256");
  Need(Directory.Exists(path)&&!Below(path,file)&&CI.Equals(Path.GetExtension(file),".angelpatch"),"请将差量包放在待更新目录以外。");
  foreach(string marker in new[]{"卸载彼岸书房.exe",".book3-owned.tsv",".book3-retained"})
   Need(!File.Exists(Path.Combine(path,marker)),"安装版请使用正式安装器维护。");
  Need(new FileInfo(file+".sha256").Length is >0 and <=2048);
  string hash=File.ReadAllText(file+".sha256").Trim().Split(' ')[0].ToUpperInvariant();
  Need(IsHash(hash)&&Digest(file,ct)==hash,"差量包与 SHA-256 回执不一致。");
  using var patch=ZipFile.OpenRead(file);var (list,previous,next)=Manifest(patch);
  foreach(var entry in list){
   ct.ThrowIfCancellationRequested();var local=Child(path,entry.Name);
   if(entry.Old!="-"){
    progress?.Invoke("核对基线    "+entry.Name);
    Need(Digest(local,ct)==entry.Old,"基线已变化，请使用对应的原始版本。    "+entry.Name);
   }else if(inPlace)Need(!Path.Exists(local),"目标已有同名文件。");
  }
  if(inPlace)Closed(path);
  var (extras,dirs)=inPlace?Collect(path,list,ct):(new List<Extra>(),new List<string>());
  return new(path,file,hash,previous,next,list,extras,inPlace,dirs);
 }
 static void VerifyOriginal(Review plan,CancellationToken ct){
  foreach(var f in plan.Files.Where(r=>r.Old!="-"))Need(Digest(Child(plan.Root,f.Name),ct)==f.Old,"程序在预览后发生变化。");
  if(plan.InPlace){
   var (files,dirs)=Collect(plan.Root,plan.Files,ct);
   Need(files.SequenceEqual(plan.Personal)&&dirs.SequenceEqual(plan.EmptyFolders),"个人资料在预览后发生变化，请重新检查。");
   Closed(plan.Root);
  }
 }
 internal static Receipt Publish(Review plan,CancellationToken ct=default,Action<string> progress=null
#if DEBUG
 ,bool simulateFault=false
#endif
 ){
  // 差量源及所有旧文件均由预览绑定，确认后先复核。包路径与内容不允许在任务中途切换。
  ct.ThrowIfCancellationRequested();VerifyOriginal(plan,ct);
  using var input=File.OpenRead(plan.Package);Need(Read(input,null,ct)==plan.Hash,"包在预览后发生变化。");input.Position=0;
  using var patch=new ZipArchive(input,ZipArchiveMode.Read);var (files,old,next)=Manifest(patch);
  Need(old==plan.Before&&next==plan.After&&files.SequenceEqual(plan.Files));
  var parent=Path.GetDirectoryName(plan.Root);var tag=Guid.NewGuid().ToString("N")[..12];
  var staging=Path.Combine(parent,".angel-new-"+tag);
  var backup=Path.Combine(parent,"彼岸书房"+plan.Before+"-更新前保留-"+tag);
  var target=plan.InPlace?plan.Root:Path.Combine(parent,"彼岸书房"+plan.After+"-并存版-"+tag);
  Need(!Path.Exists(staging)&&!Path.Exists(backup)&&(plan.InPlace||!Path.Exists(target)));
  Need(new DriveInfo(Path.GetPathRoot(parent)).AvailableFreeSpace>=plan.Required+4L*1024*1024+4096L*(files.Count+plan.Personal.Count),"磁盘空间不足以完整重建新版本。");
  var written=new List<string>();var made=new List<string>();
  Directory.CreateDirectory(staging);made.Add(staging);
  try{
   void Folder(string dir){
    if(!Directory.Exists(dir)){
     var parent=Path.GetDirectoryName(dir);if(!CI.Equals(parent,staging))Folder(parent);
     Local(parent);Directory.CreateDirectory(dir);made.Add(dir);
    }
    Local(dir);
   }
   void Generate(string name,Stream source,string hash,long length){
    string file=Child(staging,name);Folder(Path.GetDirectoryName(file));
    using(var dst=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     written.Add(file);
     Need(Read(source,dst,ct,length)==hash,"写入时内容不一致。");dst.Flush(true);
    }
    Need(Digest(file,ct)==hash,"独立读回失败。");
   }
   foreach(var entry in files.Where(e=>e.New!="-")){
    ct.ThrowIfCancellationRequested();progress?.Invoke("重建并回读    "+entry.Name);
    using Stream source=entry.Old==entry.New?File.OpenRead(Child(plan.Root,entry.Name)):patch.GetEntry(entry.New).Open();
    Generate(entry.Name,source,entry.New,entry.Size);
   }
   foreach(var name in plan.EmptyFolders)Folder(Child(staging,name));
   foreach(var item in plan.Personal){
    ct.ThrowIfCancellationRequested();using var src=File.OpenRead(Child(plan.Root,item.Name));
    Generate(item.Name,src,item.Hash,item.Size);
    File.SetLastWriteTimeUtc(Child(staging,item.Name),new DateTime(item.Ticks,DateTimeKind.Utc));
   }
   VerifyOriginal(plan,ct);ct.ThrowIfCancellationRequested();Local(plan.Root);Local(staging);
   // 唯一提交点。目录交换时停止响应取消，第二次改名失败立即恢复原位置。旧版本及原始 Library 完整保留。
   if(plan.InPlace)Directory.Move(plan.Root,backup);
   try{
#if DEBUG
    if(simulateFault)throw new IOException("模拟第二次改名失败");
#endif
    Directory.Move(staging,target);
   }catch{
    if(plan.InPlace){
     try{Directory.Move(backup,plan.Root);}
     catch(Exception rollback){throw new IOException("未能复原目录名，完整原件位于 "+backup+" 。请先排除目录占用。"+rollback.Message);}
    }
    throw;
   }
   return new(target,plan.InPlace?backup:plan.Root,files.Count(p=>p.New!="-"),plan.Personal.Count);
  }finally{
   // 仅回收本次创建且仍在暂存根下的文件。旧版、非空目录及任何链接保持不动。
   if(Directory.Exists(staging)){
    foreach(var file in written)try{if(Below(staging,file)){Local(file);File.Delete(file);}}catch{ }
    foreach(var dir in made.AsEnumerable().Reverse())try{Local(dir);Directory.Delete(dir,false);}catch{ }
   }
  }
 }
}
