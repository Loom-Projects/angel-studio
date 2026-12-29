using System.IO;
using System.IO.Enumeration;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Angel;
public partial class Study {
 sealed class Loss:System.ComponentModel.INotifyPropertyChanged {
  public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
  public void Notify()=>PropertyChanged?.Invoke(this,new(nameof(Summary)));
  public TrackFile Item;
  public Report Scan;
  public string Old;
  public MediaRef[] Clips;
  public string Title=>Item.Title;
  public string Name=>Path.GetFileName(Old);
  public double Until=>Clips.Max(a=>a.Until);
  public string Info=>Clips.Length+" 处引用"+(Until>0?$"   ·   用至约 {Until:F2} 秒":"");
  public List<MatchFile> Options=new();
  public MatchFile Pending;
  public string Summary=>Pending!=null?"已选候选   ·   待确认":Options.Count==0?"暂无候选":Options.Count+" 个候选   ·   "+Clips.Length+" 处引用";
 }
 sealed class MatchFile {
  public string FileName {get;init;}
  public string Reason {get;init;}
  public string Title=>Path.GetFileName(FileName);
  public string Kind=>Path.GetExtension(FileName).ToLowerInvariant();
  public long Size;
  public DateTime Stamp;
  public double Seconds;
  public string AudioInfo="",Problem="";
  public int Score;
  public bool Alternative;
  public bool Allow=>Problem=="";
  public string Caption=>Problem!=""?Problem:(Seconds>0?$"{Seconds:0.000} 秒   ·   {AudioInfo}   ·   ":"")+Bytes(Size)+"   ·   "+Stamp.ToLocalTime().ToString("yyyy.MM.dd HH:mm");
 }
 static string[] LocalRoots()=>DriveInfo.GetDrives().Where(d=>{
  try{return (d.DriveType is DriveType.Fixed or DriveType.Removable)&&d.IsReady;}catch{return false;}
 }).Select(d=>d.RootDirectory.FullName).ToArray();
 static string Stem(string name){
  var baseName=Path.GetFileNameWithoutExtension(name).Normalize(NormalizationForm.FormKC);
  baseName=Regex.Replace(baseName,@"(?i)^(?:\d{4}[_-])(?=.+)",""); // archived media prefix
  var clean=Regex.Replace(baseName,@"(?i)(?:[-_ .]+(?:粘合|胶合|glued?|合并)(?:[-_ .]*\d+)?|[ _-]*(?:副本|copy|\(\d+\)))+$","").Trim();
  return clean.Length>=2?clean:Path.GetFileNameWithoutExtension(name);
 }
 static string NewType(string ext)=>ext.ToLowerInvariant() switch{".mp3"=>"MP3",".wav"=>"WAVE",".flac"=>"FLAC",_=>""};
 static MatchFile InspectMatch(Loss lost,string f,bool manual=false){
  bool exact=eq(lost.Name,Path.GetFileName(f));
  bool alt=!eq(Path.GetExtension(lost.Name),Path.GetExtension(f));
  string target=NewType(Path.GetExtension(f));
  var c=new MatchFile{FileName=f,Alternative=alt,Reason=manual?"手动指定":exact?"同名同格式":alt?"替代候选 · 跨格式":"名称相近",Score=manual?120:exact?100:alt?36:64};
  if(eq(Path.GetFileName(lost.Item.Dir),Path.GetFileName(Path.GetDirectoryName(f))))c.Score+=10;
  if(lost.Scan.Files.Contains(f))c.Score+=5;
  try{
   if(!LocalPath(f)||new DriveInfo(Path.GetPathRoot(f)).DriveType==DriveType.Network||!File.Exists(f))throw new IOException("文件已离线");
   var info=new FileInfo(f);c.Size=info.Length;c.Stamp=info.LastWriteTimeUtc;
   if(c.Size==0||(info.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)throw new IOException("空文件或未下载的链接");
   if(alt&&(target==""||lost.Clips.Any(a=>a.Format is not ("WAVE" or "MP3" or "FLAC"))))
    throw new IOException("此来源不支持跨格式关联");
   if(!MediaExtension(f))throw new IOException("不支持此文件类型");
   if(IsAudio(f)){
    using var stream=Decode(f);
    c.Seconds=stream.TotalTime.TotalSeconds;
    c.AudioInfo=$"{stream.WaveFormat.SampleRate/1000d:0.###} kHz   ·   {stream.WaveFormat.Channels} ch";
    if(!double.IsFinite(c.Seconds)||c.Seconds<=0)throw new IOException("音频时长无效");
    if(c.Seconds+.075<lost.Until)c.Problem=$"长度不足   ·   {c.Seconds:F2} 秒，工程用至约 {lost.Until:F2} 秒";
   }
  }catch(Exception ex){c.Problem="无法使用   ·   "+ex.Message;}
  return c;
 }
 sealed record SearchUpdate(string Disk,long Files,long Folders,long Skipped,bool Done);
 sealed record FoundMedia(Loss Loss,MatchFile Match);
 sealed class MediaLookup {
  readonly Dictionary<string,List<Loss>> stem=new(StringComparer.OrdinalIgnoreCase);
  readonly HashSet<string> extensions=new(StringComparer.OrdinalIgnoreCase);
  readonly ConcurrentDictionary<string,int> counts=new(StringComparer.OrdinalIgnoreCase);
  public MediaLookup(IEnumerable<Loss> missing){
   static void Bucket(Dictionary<string,List<Loss>> dict,string k,Loss l){
    if(!dict.TryGetValue(k,out var list))dict[k]=list=new();list.Add(l);
   }
   foreach(var l in missing){
    Bucket(stem,Stem(l.Name),l);
    extensions.Add(Path.GetExtension(l.Name));
    if(IsAudio(l.Old))extensions.UnionWith(audioTypes);
   }
  }
  public async Task<bool> Indexed(string[] roots,Action<FoundMedia> add,CancellationToken ct){
   var names=await LocalIndex.Find(stem.Keys.ToArray(),ct);
   if(names==null)return false;
   await Task.Run(()=>{
    foreach(var path in names.Distinct(StringComparer.OrdinalIgnoreCase)){
     ct.ThrowIfCancellationRequested();
     if(!roots.Contains(Path.GetPathRoot(path),StringComparer.OrdinalIgnoreCase)||path.Contains(@"\$Recycle.Bin\",StringComparison.OrdinalIgnoreCase)||!extensions.Contains(Path.GetExtension(path)))continue;
     if(!stem.TryGetValue(Stem(Path.GetFileName(path)),out var group))continue;
     if(!File.Exists(path))continue;
     foreach(var l in group){
      if(!eq(Path.GetExtension(path),Path.GetExtension(l.Old))&&!(IsAudio(l.Old)&&IsAudio(path)))continue;
      add(new(l,InspectMatch(l,path)));
     }
    }
   },ct);
   return true;
  }
  public async Task Walk(string[] roots,Action<FoundMedia> add,Action<SearchUpdate> progress,CancellationToken ct){
   await Parallel.ForEachAsync(roots.Distinct(StringComparer.OrdinalIgnoreCase),new ParallelOptions{MaxDegreeOfParallelism=3,CancellationToken=ct},(d,token)=>{
    ScanDisk(d,add,progress,token);return ValueTask.CompletedTask;
   });
  }
  void ScanDisk(string disk,Action<FoundMedia> add,Action<SearchUpdate> progress,CancellationToken ct){
   var dirs=new Stack<string>();dirs.Push(disk);
   var opts=new EnumerationOptions{IgnoreInaccessible=false,AttributesToSkip=0,BufferSize=32768};
   long files=0,folders=0,skip=0;
   var clock=Stopwatch.StartNew();
   while(dirs.TryPop(out var dir)){
    ct.ThrowIfCancellationRequested();
    try{
     if(!LocalPath(dir)||File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint)){skip++;continue;}
     var query=new FileSystemEnumerable<string>(dir,(ref FileSystemEntry f)=>f.ToFullPath(),opts);
     query.ShouldIncludePredicate=(ref FileSystemEntry f)=>{
      ct.ThrowIfCancellationRequested();
      if(clock.ElapsedMilliseconds>450){progress(new(disk,files,folders,skip,false));clock.Restart();}
      if((f.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0){if(f.IsDirectory)skip++;return false;}
      if(f.IsDirectory){
       if(f.FileName.Equals("$RECYCLE.BIN",StringComparison.OrdinalIgnoreCase)||f.FileName.Equals("System Volume Information",StringComparison.OrdinalIgnoreCase)||f.FileName.StartsWith(".angel-restore-",StringComparison.OrdinalIgnoreCase)){skip++;return false;}
       dirs.Push(f.ToFullPath());return false;
      }
      files++;
      var ext=Path.GetExtension(f.FileName);if(ext.Length<2)return false;
      return extensions.GetAlternateLookup<ReadOnlySpan<char>>().Contains(ext);
     };
     foreach(var f in query){
      var name=Path.GetFileName(f);
      if(!stem.TryGetValue(Stem(name),out var matches))continue;
      foreach(var lost in matches){
       if(!eq(Path.GetExtension(f),Path.GetExtension(lost.Name))&&!(IsAudio(f)&&IsAudio(lost.Name)))continue;
       if(!eq(lost.Name,name)&&counts.AddOrUpdate(lost.Old,1,(_,n)=>n+1)>80)continue;
       ct.ThrowIfCancellationRequested();var info=InspectMatch(lost,f);
       add(new(lost,info));
      }
     }
     folders++;
    }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException){skip++;}
   }
   progress(new(disk,files,folders,skip,true));
  }
 }
 static List<Loss> MissingFor(TrackFile item,Report report)=>report.Ok?
  report.Lost.Select(path=>new Loss{Item=item,Scan=report,Old=path,Clips=report.References.Where(a=>eq(a.Actual,path)).ToArray()}).ToList():new();
 sealed record LinkChoice(Loss Loss,MatchFile Pick,string Digest);
 static LinkChoice CheckChoice(Loss loss,MatchFile candidate,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  var current=InspectMatch(loss,candidate.FileName,true);
  if(!current.Allow||current.Stamp!=candidate.Stamp||current.Size!=candidate.Size)throw new IOException("候选已变化或不可用，请重新选择。");
  using var media=File.OpenRead(candidate.FileName);
  return new(loss,candidate,FileDigest(media,ct));
 }
 static async Task<string> LinkCopy(LinkChoice[] choices,string output,CancellationToken ct){
  if(choices.Length==0)throw new IOException("还没有选择素材。");
  var first=choices[0].Loss;string original=first.Item.FileName;
  var folder=Path.GetDirectoryName(output);SafeDestination(folder);
  if(!Allowed(output)||File.Exists(output)||eq(output,original)||first.Scan.Files.Contains(output))throw new IOException("请选择新的 RPP 文件名，不可覆盖已有工程。");
  if(choices.Any(c=>!eq(c.Loss.Item.FileName,original)||!c.Pick.Allow))throw new IOException("请逐个工程核对重关联信息。");
  using var input=File.OpenRead(original);
  if(File.GetLastWriteTimeUtc(original)!=first.Scan.Stamp||input.Length!=first.Scan.ProjectSize)throw new IOException("工程在搜索后发生变化，请重新检查。");
  var fresh=await Scan(original,ct).ConfigureAwait(false);
  ct.ThrowIfCancellationRequested();
  if(!fresh.Ok||!fresh.References.SequenceEqual(first.Scan.References))throw new IOException("工程引用发生变化，请重新检查。");
  var replace=choices.ToDictionary(c=>c.Loss.Old,c=>c.Pick,StringComparer.OrdinalIgnoreCase);
  foreach(var c in choices){
   if(!fresh.Lost.Contains(c.Loss.Old,StringComparer.OrdinalIgnoreCase))throw new IOException("原路径已经恢复，请重新检查工程。");
   if(CheckChoice(c.Loss,c.Pick,ct).Digest!=c.Digest)throw new IOException("候选在确认后发生变化，请重新检查。");
  }
  var refs=fresh.References.ToDictionary(a=>a.Line);
  var headers=new Dictionary<int,(string Before,string After)>();
  foreach(var a in fresh.References){
   if(!replace.TryGetValue(a.Actual,out var candidate)||!candidate.Alternative)continue;
   if(a.Header==0||a.Format is not ("WAVE" or "FLAC" or "MP3")||fresh.References.Count(b=>b.Header==a.Header)>1)throw new IOException("此来源无法安全切换格式。");
   headers[a.Header]=(a.Format,NewType(candidate.Kind));
  }
  var tmp=Path.Combine(folder,".angel-link-"+Guid.NewGuid().ToString("N")+".partial");
  bool created=false;
  try{
   using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    created=true;
    using var read=new StreamReader(input,new UTF8Encoding(false,true),true,65536,true);
    using var write=new StreamWriter(file,new UTF8Encoding(false),65536,true);
    int n=0;
    while(read.ReadLine() is string raw){
     n++;ct.ThrowIfCancellationRequested();
     if(headers.TryGetValue(n,out var types)){
      int index=raw.IndexOf(types.Before,StringComparison.Ordinal);
      if(index<0||types.After=="")throw new IOException("音频来源格式不一致。");
      raw=raw[..index]+types.After+raw[(index+types.Before.Length)..];
     }
     if(refs.TryGetValue(n,out var a)){
      string newPath=null;
      if(replace.TryGetValue(a.Actual,out var pick))newPath=pick.FileName;
      else if(!eq(folder,first.Item.Dir)&&!Path.IsPathFullyQualified(a.Source))newPath=a.Actual;
      if(newPath!=null){
       string tail=raw[(a.Offset+a.Width)..];
       if(pick?.Alternative==true){
        if(tail.Trim() is not ("" or "1"))throw new IOException("保留了特殊来源参数，请使用同格式素材。");
        tail=pick.Kind==".mp3"?" 1":"";
       }
       raw=raw[..a.Offset]+"\""+newPath+"\""+tail;
      }
     }
     write.WriteLine(raw);
    }
   }
   var verify=await Scan(tmp,ct).ConfigureAwait(false);ct.ThrowIfCancellationRequested();
   if(!verify.Ok||verify.References.Count!=fresh.References.Count||verify.Tracks!=fresh.Tracks||verify.Items!=fresh.Items||verify.Remote!=fresh.Remote)throw new IOException("副本结构未通过复查。");
   foreach(var a in verify.References){
    if(!refs.TryGetValue(a.Line,out var prev))throw new IOException("引用行不匹配。");
    bool isNew=replace.TryGetValue(prev.Actual,out var pick);
    if(!eq(a.Actual,isNew?pick.FileName:prev.Actual)||isNew&&(!File.Exists(a.Actual)||pick.Alternative&&a.Format!=NewType(pick.Kind)))throw new IOException("副本引用未通过复查。");
   }
   ct.ThrowIfCancellationRequested();File.Move(tmp,output);created=false;return output;
  }finally{if(created)try{File.Delete(tmp);}catch(IOException){}}
 }
}
