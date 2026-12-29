// 彼岸书房与工作台的本机交接协议。入口 FlowFor、SyncStudy 和 OfferSample。
// 各自只写自己的文件，不从另一个进程改写 projects.json 或 RPP。格式与 BookLink.lua 同步。
using System.Globalization;
using System.IO;
using System.Text;
namespace Angel;

// 版本指纹记录实际试听的文件，防止同名覆盖后把旧批注无声套到新版。
public sealed partial class ListenNote {
 public string Id {get;set;}=Guid.NewGuid().ToString("N");
 public string Token {get;set;}=Guid.NewGuid().ToString("N");
 public string PathName {get;set;}="";
 public string Stamp {get;set;}="";
 public string Text {get;set;}="";
 public double Time {get;set;}
 public double Start {get;set;}
 public bool Done {get;set;}
 public string Stage45 {get;set;}="待处理";
}
public sealed record PrintChoice(string File,double Start,string Kind,string Stamp);
public sealed partial class TrackFile {
 public List<ListenNote> ListenNotes {get;set;}=new();
 public List<string> References {get;set;}=new();
 public List<string> Prints {get;set;}=new();
 public string Approved {get;set;}="";
 public string ApprovedStamp {get;set;}="";
 // 仅保存用户手动圈定的归档集合，后续新导出不会自动扩大转交范围。
 public List<PrintChoice> Bundle {get;set;}=new();
 public Dictionary<string,double> Origins {get;set;}=new();
 public bool ShareReview {get;set;}
}
public partial class Study {
 // 独立书房默认没有工作台。只将用户明确连接的根目录提供给后台只读解析器。
 // 一次解析捕获同一个目录，不让切换书房或断开关联时把两个设备的槽号混合。
 static volatile string linked45="";
 static string ActiveProfile45()=>linked45==""?home:Path.Combine(linked45,"Profile");
 // 哈希仅用于找到候选文件。实际身份必须再比对完整路径，不能用同名曲目猜测。
 static string Identity(string file)=>string.Concat(Norm(file).Replace('\\','/').Select(c=>c is >= 'A' and <= 'Z'?(char)(c+32):c));
 static string FlowPath(string key){
  uint n=5381;
  foreach(byte b in Encoding.UTF8.GetBytes(key))n=unchecked(n*33+b);
  return Path.Combine(ActiveProfile45(),"AngelData","Handoff",n.ToString("x8"));
 }
 static string Esc(string s)=>(s??"").Replace("%","%25").Replace("|","%7C").Replace("\r","%0D").Replace("\n","%0A").Replace("\t","%09");
 static string Unesc(string s)=>s.Replace("%7C","|").Replace("%0D","\r").Replace("%0A","\n").Replace("%09","\t").Replace("%25","%");
 static double Seconds(string s)=>double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out var d)&&d is >=0 and <=8640000?d:0;
 sealed class Handoff {
  public string Page="",Next="";
  public double Position;
  public int OpenCount;
  public List<(string File,double Start,string Kind)> Exports=new();
  public List<(double Time,string Text,bool Done)> Engineer=new();
 }
 // 工作台轮换两个槽。只消费完整快照，避免在另一个进程尚未写完时误判“已清空”。
 static (long Serial,string[][] Rows) ReadFlow(string file,string key){
  if(!File.Exists(file)||new FileInfo(file).Length>524288)return default;
  using var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
  using var reader=new StreamReader(input,new UTF8Encoding(false,true));
  var rows=reader.ReadToEnd().Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(s=>s.TrimEnd('\r').Split('|').Select(Unesc).ToArray()).ToArray();
  if(rows.Length<2||rows[0].Length!=3||rows[0][0]!="ANGEL22"||rows[0][1]!=key||!long.TryParse(rows[0][2],out long n)||n<=0||
    rows[^1].Length!=2||rows[^1][0]!="end"||rows[^1][1]!=rows[0][2])return default;
  return(n,rows);
 }
 static string[][] Snapshot45(TrackFile x){
  if(x==null||linked45==""||!Allowed(x.FileName))return [];
  string key=Identity(x.FileName),prefix=FlowPath(key);
  var best=new[]{".a",".b"}.Select(ext=>{try{return ReadFlow(prefix+ext,key);}
   catch(Exception e)when(e is IOException or UnauthorizedAccessException or DecoderFallbackException){return default;}})
   .OrderByDescending(v=>v.Serial).First();
  return best.Rows??[];
 }
 // BookLink 的第一条 print 是最新登记。保留原顺序和类型，由试听服务统一判定整曲与有效起点。
 static List<(string File,double Start,string Kind)> Exports45(TrackFile x)=>Snapshot45(x)
  .Where(r=>r.Length==4&&r[0]=="print"&&LocalPath(r[1])&&IsAudio(r[1]))
  .Select(r=>(r[1],Seconds(r[2]),r[3])).ToList();
 Handoff FlowFor(TrackFile x){
  var f=new Handoff();
  if(x==null||!Allowed(x.FileName))return f;
  x.Bundle??=new();x.ListenNotes??=new();x.References??=new();x.Prints??=new();
  try{
   foreach(var row in Snapshot45(x)){
    switch(row[0]){
     case "state" when row.Length==4:
      f.Page=row[1] switch{"idea"=>"创作 · 灵感","write"=>"创作 · 构思","sound"=>"创作 · 音色","patterns"=>"乐段","arrange"=>"编曲","detail"=>"编曲 · 细化","mix"=>"混音","finish"=>"成品",_=>""};
      f.Position=Seconds(row[2]);f.Next=row[3];break;
     case "done" when row.Length==4:
      // 每次书房人工重开/完成都会换 token，旧回执不能推翻更新的操作。
      if(row[3] is "1" or "0"&&Receipt45(x,row[1],row[2],row[3]=="1"))Save();
      break;
     case "print" when row.Length==4 && LocalPath(row[1]) && IsAudio(row[1]):
      f.Exports.Add((row[1],Seconds(row[2]),row[3]));break;
     case "review" when row.Length==4:
      f.Engineer.Add((Seconds(row[1]),row[2],row[3]=="1"));break;
    }
   }
  }catch(Exception e){Say("无法读取上次进度 · "+e.Message);}
  f.OpenCount=x.ListenNotes.Count(a=>!a.Done&&CurrentNote45(a))+f.Engineer.Count(a=>!a.Done);
  return f;
 }
 // 交接清单仅含本人显式提交的批注和选中附件。MCP 共享按作品单独开启，默认关闭。
 bool PublishStudy(TrackFile x){
  if(x==null||linked45==""||linked45!=launchRoot||!Allowed(x.FileName))return false;
  try{
   FlowFor(x);
   string key=Identity(x.FileName),file=FlowPath(key)+".study";
   if(File.Exists(file)&&ReadFlow(file,key).Serial==0)throw new IOException("记录损坏或路径冲突，已保留原记录");
   string serial=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
   var text=new StringBuilder();
   void Line(params string[] fields)=>text.Append(string.Join("|",fields.Select(Esc))).Append('\n');
   Line("ANGEL22",key,serial);
   Line("share",x.ShareReview?"1":"0");
   // 仅向已连接的本机工作台同步有效版本。正文访问仍由独立的 share 授权决定。
   // 旧读端固定消费七列；过期批注留在索引内，不给未核对的新文件附上旧版本的建议。
   foreach(var a in x.ListenNotes.Where(CurrentNote45))Line("note",a.Id,a.Token,(a.Time+a.Start).ToString("F4",CultureInfo.InvariantCulture),a.Text,a.Done?"1":"0",Path.GetFileName(a.PathName));
   foreach(string path in x.References.Where(s=>!string.IsNullOrEmpty(s)&&LocalPath(s)&&IsAudio(s)))Line("sample",path);
   Line("end",serial);
   if(Encoding.UTF8.GetByteCount(text.ToString())>524288)throw new IOException("交接清单过长，请整理旧批注");
   Directory.CreateDirectory(Path.GetDirectoryName(file));
   var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{File.WriteAllText(temp,text.ToString(),new UTF8Encoding(false));File.Move(temp,file,true);}
   finally{if(File.Exists(temp))File.Delete(temp);}
   return true;
  }catch(Exception e){Say("书房交接未更新 · "+e.Message);return false;}
 }
 void SyncStudy(TrackFile x){if(x!=null)PublishStudy(x);}
 bool OfferSample(TrackFile x,string path){
  if(x==null||string.IsNullOrEmpty(path)||!LocalPath(path)||!IsAudio(path)||!File.Exists(path))return false;
  x.References??=new();
  if(!x.References.Contains(path,StringComparer.OrdinalIgnoreCase)){
   if(x.References.Count>=18){Say("待选附件已满，请先在作品详情中移除旧附件");return false;}
   x.References.Add(path);Save();
  }
  return PublishStudy(x);
 }
}
