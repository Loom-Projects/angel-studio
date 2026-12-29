// 留声室 5.0 的持久化模型和入口。仅写入书房索引；离线副本通过单独的显式确认流程生成。
// 所有路径迁移都在映射阶段做，不以迁移后的同名文件替换原指纹。移动识别也不能自动签署新版。
using System.IO;
namespace Angel;
public sealed class ListenSource50 {
 public string PathName {get;set;}="";
 public string Group {get;set;}="";
 public string Sha {get;set;}="";
 public string Pcm {get;set;}="";
 public double Gain {get;set;}
 public bool Cached {get;set;}
 public List<ListenPart50> Parts {get;set;}=[];
}
public sealed record ListenPart50(string Label,double From,double To);
public sealed partial class ShelfData {
 public List<ListenSource50> AudioShelf50 {get;set;}=[];
 public string LastVersion50 {get;set;}="";
 public string LastFocus50 {get;set;}="";
}
public partial class Study {
 static void NormalizeListen50(ShelfData book){
  NormalizeFeedback60(book);
  book.AudioShelf50=(book.AudioShelf50??[]).Where(x=>x!=null&&!string.IsNullOrWhiteSpace(x.PathName))
   .DistinctBy(x=>x.PathName,StringComparer.OrdinalIgnoreCase).ToList();
  foreach(var source in book.AudioShelf50){
   source.Parts=(source.Parts??[]).Where(r=>r!=null&&r.From>=0&&r.To>r.From&&double.IsFinite(r.To)&&!string.IsNullOrWhiteSpace(r.Label)).ToList();
   source.Sha??="";source.Pcm??="";source.Group??="";
   source.Gain=double.IsFinite(source.Gain)?Math.Clamp(source.Gain,-30,0):0;
  }
  book.LastFocus50??="";book.LastVersion50??="";
  foreach(var x in book.Items??[]){
   x.ApprovedFingerprint50??="";
   x.OriginRevisions50??=new();
   foreach(var n in x.ListenNotes??[])n.Fingerprint50??="";
  }
 }
 static void MapListen50(ShelfData book,Func<string,string> map){
  // 只重定位当初主动授权过的本机音源。客户页面、合作方反馈和导出目录不随资料包复制。
  foreach(var item in book.Items??[])foreach(var packet in item.ReviewPacks60??[])
   foreach(var clip in packet.Clips??[])clip.PathName=map(clip.PathName);
  foreach(var x in book.Items??[]){
   var mapped=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   foreach(var p in x.OriginRevisions50??new()){
    string newPath=map(p.Key);if(!string.IsNullOrWhiteSpace(newPath))mapped[newPath]=p.Value;
   }
   x.OriginRevisions50=mapped;
  }
  foreach(var source in book.AudioShelf50??[])source.PathName=map(source.PathName);
  if(!string.IsNullOrEmpty(book.LastFocus50))book.LastFocus50=map(book.LastFocus50);
  if(!string.IsNullOrEmpty(book.LastVersion50))book.LastVersion50=map(book.LastVersion50);
 }
 static IEnumerable<string> ListenAssets50(ShelfData book)=>
  (book.AudioShelf50??[]).Select(x=>x.PathName).Append(book.LastFocus50).Append(book.LastVersion50)
   .Where(path=>!string.IsNullOrWhiteSpace(path)&&!IsOfflinePath50(path)).Distinct(StringComparer.OrdinalIgnoreCase);
 static ListenSource50 Source50(ShelfData book,string path,bool create=false){
  var src=book.AudioShelf50.FirstOrDefault(v=>eq(v.PathName,path));
  if(src==null&&create&&!string.IsNullOrWhiteSpace(path)){
   src=new(){PathName=path};book.AudioShelf50.Add(src);
  }
  return src;
 }
 void RegisterReference50(string path,string group="参考曲"){
  if(!Online45(path)||!IsAudio(path)||IsOfflinePath50(path))return;
  var src=Source50(data,path,true);
  src.Group=string.IsNullOrWhiteSpace(group)?"参考曲":group.Trim();Save();
 }
 void ReferenceShelf50(){OpenListen40(null,false);room30.ShowTools50(6);}
 void ReviewDesk50(){OpenListen40(null,false);room30.ShowTools50(7);}
 void PlayAlbum50(string name){
  if(string.IsNullOrWhiteSpace(name)){Say("请先选一张专辑。");return;}
  OpenListen40(null,false,album:name);
 }
 // 仅支持用户明确同意的单文件离线副本。文件名从摘要重建，索引永不提供可任意删除的缓存路径。
 static string OfflineRoot50=>Path.Combine(root,"Library","Offline50");
 static bool IsOfflinePath50(string path)=>path?.StartsWith(OfflineRoot50+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)==true;
 static string OfflineName50(string path,string hash){
  if(hash?.Length!=64||!hash.All(Uri.IsHexDigit)||!IsAudio(path))return "";
  return Path.Combine(OfflineRoot50,hash+Path.GetExtension(path).ToLowerInvariant());
 }
 static string OfflineCopy50(ListenSource50 src)=>src?.Cached==true?OfflineName50(src.PathName,src.Sha):"";
 static void CheckOfflineRoot50(){
  for(var folder=new DirectoryInfo(OfflineRoot50);folder!=null&&folder.FullName.TrimEnd('\\')!=root.TrimEnd('\\');folder=folder.Parent)
   if(folder.Exists&&(folder.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("离线目录包含重定向，未写入。");
 }
 static (string File,string Sha) CacheCopy50(string path,bool agreed,CancellationToken ct){
  if(!agreed||!Online45(path)||!IsAudio(path)||IsOfflinePath50(path))throw new IOException("未确认保存或音频不可用。");
  CheckOfflineRoot50();ct.ThrowIfCancellationRequested();
  var sha=AudioHash50(path,ct);var file=OfflineName50(path,sha);
  Directory.CreateDirectory(OfflineRoot50);CheckOfflineRoot50();
  if(File.Exists(file)){
   if(AudioHash50(file,ct)!=sha)throw new IOException("现有缓存内容变化，未覆盖。");
   return(file,sha);
  }
  string temp=Path.Combine(OfflineRoot50,Guid.NewGuid().ToString("N")+".part");
  try{
   using(var input=File.OpenRead(path))
   using(var output=File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    var buffer=new byte[131072];int n;
    while((n=input.Read(buffer))>0){ct.ThrowIfCancellationRequested();output.Write(buffer,0,n);}
   }
   if(AudioHash50(temp,ct)!=sha)throw new IOException("离线副本校验失败。");
   CheckOfflineRoot50();ct.ThrowIfCancellationRequested();File.Move(temp,file,false);
   return(file,sha);
  }finally{try{File.Delete(temp);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){}}
 }
 static bool RemoveOffline50(string path,string sha,CancellationToken token){
  string file=OfflineName50(path,sha);
  CheckOfflineRoot50();
  if(!File.Exists(file))return true;
  if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0||AudioHash50(file,token)!=sha)return false;
  token.ThrowIfCancellationRequested();File.Delete(file);return true;
 }
}
