// 读取客户优先级与毫秒批注。严格限制导入形状，绝不从外部 JSON 获取磁盘路径、工程编号或工作台令牌。
// 以本机登记和原音频校验为准。反馈文件不能证明反馈者身份，必须经用户预览、选择和确认。
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
namespace Angel;
public partial class Study {
 sealed record ReplyFile60(int Version,string Packet,List<ReplyRow60> Comments);
 sealed record ReplyRow60(string Slot,string Preview,long At,string Priority,string Text);
 sealed record ReplyCandidate60(ReplyRow60 Row,string Key,ReviewClip60 Clip);
 sealed record ReplyCheck60(ReviewPacket60 Packet,List<ReplyCandidate60> Candidates,int Duplicate,string Hash);
 sealed record ReplyApproval60(ReplyCheck60 Check,string File,Dictionary<string,string> Revisions);
 static readonly JsonSerializerOptions replyFormat60=new(){
  MaxDepth=8,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
  AllowDuplicateProperties=false,RespectRequiredConstructorParameters=true
 };
 static string FeedbackKey60(string packet,ReplyRow60 note){
  // 长度与边界交给 JSON 转义，避免分隔符恰好出现在正文。跨批次和不同毫秒的重复措辞各自保留。
  var raw=JsonSerializer.SerializeToUtf8Bytes(new{packet,note});
  return Convert.ToHexString(SHA256.HashData(raw));
 }
 static ReplyCheck60 ParseReply60(TrackFile owner,byte[] content){
  if(content.Length==0||content.Length>2*1024*1024)throw new IOException("反馈文件大小超出范围。");
  var file=JsonSerializer.Deserialize<ReplyFile60>(content,replyFormat60);
  if(file==null||file.Version!=1||!Guid.TryParseExact(file.Packet,"N",out _)||file.Comments==null||file.Comments.Count is <1 or >200)
   throw new InvalidDataException("反馈版本不支持，或条数不在 1 至 200 之间。");
  var packet=owner.ReviewPacks60.SingleOrDefault(p=>p.Id==file.Packet)??throw new IOException("所选工程里找不到这次审听。请检查批次和原书房。");
  var known=owner.ListenNotes.Select(n=>n.SourceReply60).ToHashSet();
  var rows=new List<ReplyCandidate60>();
  foreach(var comment in file.Comments){
   if(comment==null||comment.Slot is not ("A" or "B")||comment.Priority is not ("建议" or "一般" or "优先")||
      string.IsNullOrWhiteSpace(comment.Text)||comment.Text.Length>800||
      comment.Text.Any(c=>char.IsControl(c)&&c is not ('\n' or '\r' or '\t')))
    throw new InvalidDataException("反馈含无效槽位、优先级或正文。");
   var clip=packet.Clips.FirstOrDefault(c=>c.Slot==comment.Slot&&c.Preview==comment.Preview);
   if(clip==null||comment.At<0||comment.At>(long)Math.Ceiling(clip.Seconds*1000))
    throw new InvalidDataException("试听版本或反馈时间与本机登记不符。");
   var safe=comment with{Text=comment.Text.ReplaceLineEndings("\n").Trim()};
   var key=FeedbackKey60(packet.Id,safe);
   if(known.Add(key))rows.Add(new(safe,key,clip));
  }
  return new(packet,rows,file.Comments.Count-rows.Count,Convert.ToHexString(SHA256.HashData(content)));
 }
 static byte[] ReadReply60(string file){
  EnsureLocalReview60(file);
  if(!eq(Path.GetExtension(file),".json"))throw new IOException("请选择客户页面下载的 JSON 反馈。");
  using var stream=File.OpenRead(file);
  if(stream.Length<=0||stream.Length>2*1024*1024)throw new IOException("反馈上限为 2 MiB。");
  var bytes=new byte[(int)stream.Length];stream.ReadExactly(bytes);return bytes;
 }
 static ReplyApproval60 VerifyReply60(TrackFile source,string file,CancellationToken ct){
  // 调用者传入本地登记的只读快照。反馈正文无权要求访问任何额外路径。
  ct.ThrowIfCancellationRequested();
  var check=ParseReply60(source,ReadReply60(file));
  var revisions=new Dictionary<string,string>();
  foreach(var clip in check.Candidates.Select(c=>c.Clip).Distinct()){
   EnsureLocalReview60(clip.PathName);
   string rev=Revision50(clip.PathName);
   if(rev==""||AudioHash50(clip.PathName,ct)!=clip.Original||rev!=Revision50(clip.PathName))
    throw new IOException("版本 "+clip.Slot+" 的原始音频已变化。请恢复该版后重新核对。");
   revisions.Add(clip.Slot,rev);
  }
  ct.ThrowIfCancellationRequested();return new(check,file,revisions);
 }
 // 后台线程只需要身份、已收回的反馈键及批次。复制这些值，避免同时枚举正在编辑的真实批注集合。
 static TrackFile SnapshotReplies60(TrackFile item)=>new(){
  ReviewPacks60=JsonSerializer.Deserialize<List<ReviewPacket60>>(JsonSerializer.SerializeToUtf8Bytes(item.ReviewPacks60)),
  ListenNotes=item.ListenNotes.Where(n=>!string.IsNullOrEmpty(n.SourceReply60)).Select(n=>new ListenNote{SourceReply60=n.SourceReply60}).ToList()
 };
 static int ApplyReplies60(TrackFile item,ReplyApproval60 approved,HashSet<string> chosen,string seenHash){
  if(approved.Check.Hash!=seenHash)throw new IOException("确认期间反馈文件已改变，请重新预览。");
  var packet=item.ReviewPacks60.SingleOrDefault(p=>p.Id==approved.Check.Packet.Id);
  if(packet==null)throw new IOException("审听登记已变化，请重新预览。");
  var known=item.ListenNotes.Select(n=>n.SourceReply60).ToHashSet();
  var added=new List<ListenNote>();
  foreach(var entry in approved.Check.Candidates.Where(c=>chosen.Contains(c.Key))){
   var row=entry.Row;
   var clip=packet.Clips.FirstOrDefault(c=>c.Slot==row.Slot&&c.Preview==row.Preview);
   if(clip==null||clip.Original!=entry.Clip.Original||clip.Start!=entry.Clip.Start||!eq(clip.PathName,entry.Clip.PathName)||
      Revision50(clip.PathName)!=approved.Revisions[clip.Slot]||HashState50(clip.PathName,clip.Original)!="current")
    throw new IOException("原音频或登记已变化，请重新核对。");
   if(!known.Add(entry.Key))continue;
   // 时间保留寄出时版本的工程起点，不自动套用后来重设的当前版本或起点。
   added.Add(new ListenNote{PathName=clip.PathName,Stamp=PrintStamp(clip.PathName),Fingerprint50=clip.Original,
    Text="【反馈 · "+row.Priority+"】"+row.Text,Time=Math.Min(clip.Seconds,row.At/1000d),Start=clip.Start,SourceReply60=entry.Key,ReplyPacket70=packet.Id,ReplySlot70=row.Slot,Received70=DateTime.Now});
  }
  // 整批先核验再落库，任何一条失效时，前面的记录也不会提前写入。
  item.ListenNotes.AddRange(added);
  return added.Count;
 }
}
