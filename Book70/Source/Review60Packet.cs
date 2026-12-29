// 离线审听交付。入口 PrepareClip60 只读核对，BuildPacket60 在明确授权后才生成试听副本。
// 浏览器仅能看到随机批次、槽位、试听副本摘要、波形和净化后的音频。工程名称、路径、原标签与批注留在书房。
// 导出目录与原件始终分开。撤销批注不删除已交付的目录，登记丢失时也不按文件名猜测作品。
using NAudio.Wave;
using System.IO;
using System.Text;
using System.Text.Json;
namespace Angel;
public sealed class ReviewClip60 {
 public string PathName {get;set;}="";
 public string Slot {get;set;}="";
 public string Original {get;set;}="";
 public string Preview {get;set;}="";
 public double Seconds {get;set;}
 public double Start {get;set;}
}
public sealed class ReviewPacket60 {
 public string Id {get;set;}=Guid.NewGuid().ToString("N");
 public DateTime Created {get;set;}=DateTime.Now;
 // 只能从专门的公开说明栏录入，不自动附带工程档案、内部处理意见或客户名。
 public string PublicRevision70 {get;set;}="";
 public List<ReviewClip60> Clips {get;set;}=[];
}
public sealed partial class TrackFile {
 public List<ReviewPacket60> ReviewPacks60 {get;set;}=[];
}
public sealed partial class ListenNote {
 // 只对外部反馈使用，和内部 token 分开。重复收到同一导出文件时，不覆盖用户已改写的文字。
 public string SourceReply60 {get;set;}="";
}
public partial class Study {
 static void NormalizeFeedback60(ShelfData book){
  book.MusicLabels60=(book.MusicLabels60??[]).Where(m=>m!=null&&IsProof60(m.Sha))
   .DistinctBy(m=>m.Sha).ToList();
  foreach(var item in book.Items??[]){
   item.ReviewPacks60??=[];
   // 未知或损坏的批次不能成为文件读取入口，留给用户从备份恢复，避免静默接受错误反馈。
   foreach(var packet in item.ReviewPacks60){
    if(packet==null||!Guid.TryParseExact(packet.Id,"N",out _)||packet.Clips==null||packet.Clips.Count is <1 or >2||
       packet.Clips.Any(c=>c==null||string.IsNullOrEmpty(c.PathName)||!LocalPath(c.PathName)||!IsAudio(c.PathName)||
        !IsProof60(c.Original)||!IsProof60(c.Preview)||c.Start<0||c.Seconds<=0)||
       packet.Clips[0].Slot!="A"||packet.Clips.Count==2&&packet.Clips[1].Slot!="B")
     throw new InvalidDataException("客户审听登记不完整，请核对书房备份。");
   }
  }
 }
 static bool IsProof60(string s)=>s?.Length==64&&s.All(Uri.IsHexDigit);
 static void EnsureLocalReview60(string file){
  if(string.IsNullOrWhiteSpace(file)||!LocalPath(file)||new DriveInfo(Path.GetPathRoot(file)).DriveType==DriveType.Network)
   throw new IOException("请先选择本机文件。");
  for(var d=new FileInfo(file).Directory;d!=null;d=d.Parent)
   if((d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("审听资料所在目录包含链接，请选择原文件。");
  if(!File.Exists(file)||(File.GetAttributes(file)&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)
   throw new IOException("请检查本机音频或反馈文件是否可用。");
 }
 sealed record ClipInput60(string Slot,string File,string Sha,string Rev,double Start,double Expected,long Bytes);
 static ClipInput60 PrepareClip60(string slot,string path,double start,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  if(slot is not ("A" or "B")||!IsAudio(path)||IsOfflinePath50(path)||!(start is >=0 and <=8640000))
   throw new IOException("请核对原音频和工程起点，不能转交缓存副本。");
  EnsureLocalReview60(path);
  using var locked=File.OpenRead(path);
  string rev=Revision50(path),sha=AudioHash50(path,ct);
  using var source=Decode(path);
  var format=source.WaveFormat;
  var seconds=source.TotalTime.TotalSeconds;
  // RIFF 在 4 GiB 处受限，并且浏览器对超大 WAV 的支持不统一。保留 2 GiB 和采样率边界。
  long bytes=checked((long)Math.Ceiling(seconds*format.SampleRate)*format.Channels*2+128);
  if(format.Channels is not (1 or 2)||format.SampleRate is <8000 or >192000||seconds<=0||bytes>int.MaxValue)
   throw new IOException("离线审听支持单声道或立体声，8–192 kHz，每个试听副本须小于 2 GiB。");
  return new(slot,path,sha,rev,start,seconds,bytes);
 }
 sealed record Render60(ReviewClip60 Clip,int[] Peaks);
 static Render60 WritePreview60(ClipInput60 src,string file,CancellationToken ct){
  EnsureLocalReview60(src.File);
  using var locked=File.OpenRead(src.File);
  if(Revision50(src.File)!=src.Rev||AudioHash50(src.File,ct)!=src.Sha)throw new IOException("确认后源文件有变，请重新选择。");
  using var source=Decode(src.File);var audio=source.ToSampleProvider();
  var fmt=audio.WaveFormat;
  var block=new float[8192*fmt.Channels];
  var peaks=new List<float>();float peak=0;
  // 重新封装 PCM16，完全不复制源容器的封面或私有标签。波形分两级缩小，按实际解码总长分桶。
  long samples=0;int n;
  int bucket=Math.Max(1,(int)(src.Expected*fmt.SampleRate/2400))*fmt.Channels;
  using(var output=new WaveFileWriter(new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None),new WaveFormat(fmt.SampleRate,16,fmt.Channels))){
   while((n=audio.Read(block,0,block.Length))>0){
    ct.ThrowIfCancellationRequested();
    if(samples+n>(int.MaxValue-128)/2||n%fmt.Channels!=0)throw new IOException("试听文件过长或声道不完整。");
    for(int i=0;i<n;i++){
     if(!float.IsFinite(block[i]))throw new IOException("音频包含无效样本。");
     block[i]=Math.Clamp(block[i],-1f,1f);peak=Math.Max(peak,Math.Abs(block[i]));
     if(++samples%bucket==0){peaks.Add(peak);peak=0;}
     if(peaks.Count>500000)throw new IOException("源文件时长与解码内容不符。");
    }
    output.WriteSamples(block,0,n);
   }
  }
  if(samples==0||src.Rev!=Revision50(src.File))throw new IOException("音频为空或生成期间有变动。");
  if(samples%bucket!=0)peaks.Add(peak);
  int[] graph=new int[240];
  for(int i=0;i<graph.Length;i++){
   int lo=i*peaks.Count/graph.Length,hi=Math.Max(lo+1,(i+1)*peaks.Count/graph.Length);
   for(int j=lo;j<hi;j++)graph[i]=Math.Max(graph[i],(int)Math.Round(100*peaks[j]));
  }
  return new(new(){Slot=src.Slot,Start=src.Start,PathName=src.File,Original=src.Sha,Preview=AudioHash50(file,ct),
   Seconds=(double)samples/fmt.Channels/fmt.SampleRate},graph);
 }
 sealed record PacketResult60(ReviewPacket60 Packet,string DirectoryName);
 static PacketResult60 BuildPacket60(ClipInput60[] versions,string folder,bool confirmed,CancellationToken ct,string recap=""){
  if(!confirmed||versions.Length is <1 or >2||versions[0].Slot!="A"||
     versions.Length==2&&(versions[1].Slot!="B"||versions[0].Sha==versions[1].Sha))
   throw new IOException("请先确认授权，并选择一到两份不同的版本。");
  ct.ThrowIfCancellationRequested();SafeDestination(folder);FreeSpace(folder,versions.Sum(v=>v.Bytes));
  var packet=new ReviewPacket60{PublicRevision70=PublicRevision70(recap)};
  string pending=Path.Combine(folder,".review-"+packet.Id);
  string dest=Path.Combine(folder,"审听-"+packet.Created.ToString("yyyyMMdd")+"-"+packet.Id[..8]);
  if(Directory.Exists(pending)||Directory.Exists(dest))throw new IOException("目标目录已存在。");
  Directory.CreateDirectory(pending);
  try{
   var display=new List<object>();
   foreach(var version in versions){
    ct.ThrowIfCancellationRequested();SafeDestination(pending);
    var result=WritePreview60(version,Path.Combine(pending,version.Slot+".wav"),ct);
    packet.Clips.Add(result.Clip);
    // 生成浏览器界面时采用字段白名单，永远不要序列化整个 ReviewClip60 或 ShelfData。
    display.Add(new {slot=version.Slot,preview=result.Clip.Preview,duration=result.Clip.Seconds,peaks=result.Peaks});
   }
   // 默认 JSON 编码器会转义脚本结束符。浏览器端只通过 textContent 还原明确确认的公开文字。
   var json=JsonSerializer.Serialize(new{id=packet.Id,clips=display,recap=packet.PublicRevision70});
   SafeDestination(pending);
   using(var output=new StreamWriter(new FileStream(Path.Combine(pending,"index.html"),FileMode.CreateNew),new UTF8Encoding(false)))
    output.Write(ClientPage60.Replace("__REVIEW_DATA__",json));
   ct.ThrowIfCancellationRequested();SafeDestination(pending);
   var expected=versions.Select(t=>t.Slot+".wav").Append("index.html").ToHashSet();
   if(!expected.SetEquals(Directory.EnumerateFileSystemEntries(pending).Select(Path.GetFileName)))throw new IOException("暂存区多出其他文件，已停止交付。");
   foreach(var clip in packet.Clips)
    if(AudioHash50(Path.Combine(pending,clip.Slot+".wav"),ct)!=clip.Preview)throw new IOException("生成的试听副本已变化。");
   ct.ThrowIfCancellationRequested();Directory.Move(pending,dest);
   return new(packet,dest);
  }catch{
   // 仅清理随机暂存目录内本次生成的固定文件。没有递归删除，也不会接触原件或已发布的资料。
   try{
    SafeDestination(pending);
    foreach(string name in new[]{"A.wav","B.wav","index.html"})File.Delete(Path.Combine(pending,name));
    Directory.Delete(pending,false);
   }catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
   throw;
  }
 }
}
