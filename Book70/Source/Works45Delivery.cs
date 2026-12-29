// 交付留痕和公开作品集。交付历史独立于可编辑的文件规格，公开页仅使用明确授权的手填字段。
// 导出为本地静态 HTML，无 JavaScript、外部字体、联网资源、原始文件链接或音频。
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;

namespace Angel;
public partial class Study {
 static Shipment45 ShipmentTicket45(TrackFile x){
  int index=(x.Production?.Deliveries.Count??0)+1;
  string version=First40(x.Production?.Branch,x.RevisionNote,x.Title);
  return new Shipment45{Version=$"第 {index} 次交付 · "+version};
 }
 static string ShipmentReport45(Shipment45 record)=>string.Join("\n\n",record.Files.Select(f=>
  $"{f.Label}    {f.File}\n{f.Specification}    ·    {f.Bytes} 字节\nSHA-256   {f.Sha256}"));
 static string VerifyShipment45(Shipment45 record,CancellationToken ct){
  var lines=new List<string>();
  foreach(var entry in record.Files){
   ct.ThrowIfCancellationRequested();
   try{
    // 只允许同一交付目录下的普通文件名。历史可能来自别的书房，不能信任其中的路径片段。
    if(string.IsNullOrEmpty(record.Folder)||!LocalPath(record.Folder)||string.IsNullOrWhiteSpace(entry.File)||
      entry.File!=Path.GetFileName(entry.File)||entry.File.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
     throw new IOException("目录或文件名无效");
    string file=Path.Combine(record.Folder,entry.File);
    if(!Readable301(file,out var why))throw new IOException(why);
    bool same=new FileInfo(file).Length==entry.Bytes&&eq(Fingerprint30(file,ct),entry.Sha256);
    lines.Add((same?"一致　":"已变化　")+entry.File);
   }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){
    lines.Add("未核对　"+entry.File+" · "+ex.GetBaseException().Message);
   }
  }
  return string.Join("\n",lines);
 }
 sealed record Page45(string Title,string Credit,string Text,string Image);
 static string PublicText45(string text){
  text=(text??"").Trim();
  // 没有从工程标题、封面元数据或客户字段自动补全的后备逻辑。导出前拦截明显的路径和网址。
  if(Regex.IsMatch(text,@"(?i)(?:\\|[a-z]:/|(?:^|\s)/\S|(?:https?|file):|\.rpp\b|[\w.-]+@[\w.-]+\.\w+)"))
   throw new InvalidDataException("公开文字含路径、网址、邮箱或工程文件名，请改为公开说明。");
  return text;
 }
 static Page45[] PublicPages45(ShelfData book){
  var entries=new List<Page45>();
  foreach(var x in book.Items){
   if(x.Production?.Public is not {Include:true} selected)continue;
   string title=PublicText45(selected.Title);
   if(title=="")throw new InvalidDataException("已选作品需要单独填写公开标题。");
   if(selected.Cover&&string.IsNullOrWhiteSpace(x.Cover))throw new InvalidDataException("有已选作品没有封面，请先取消公开封面或设置图片。");
   entries.Add(new(title,PublicText45(selected.Credit),PublicText45(selected.Description),selected.Cover?x.Cover:""));
  }
  if(entries.Count==0)throw new InvalidDataException("请先勾选至少一部公开作品。");
  return entries.ToArray();
 }
 static string PublicPicture45(string path){
  if(path=="")return "";
  var source=ReadPhoto40(path);
  // 只拿像素重新编码。再造一张无 EXIF、无色彩配置附件、无本地 URI 的图，不嵌入原图字节。
  var converted=new FormatConvertedBitmap(source,System.Windows.Media.PixelFormats.Bgra32,null,0);
  double scale=Math.Min(1d,640d/Math.Max(source.PixelWidth,source.PixelHeight));
  var thumb=new TransformedBitmap(converted,new System.Windows.Media.ScaleTransform(scale,scale));
  int stride=thumb.PixelWidth*4;
  var pixels=new byte[checked(stride*thumb.PixelHeight)];
  thumb.CopyPixels(pixels,stride,0);
  var fresh=BitmapSource.Create(thumb.PixelWidth,thumb.PixelHeight,96,96,System.Windows.Media.PixelFormats.Bgra32,null,pixels,stride);
  var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(fresh));
  using var ms=new MemoryStream();encoder.Save(ms);
  return Convert.ToBase64String(ms.ToArray());
 }
 // 生成时逐条写入同卷临时文件。任一张图失败、取消、或目标重名均保留当前成品。
 static void BuildPortfolio45(Page45[] entries,string destination,CancellationToken ct){
  if(entries.Length==0||!eq(Path.GetExtension(destination),".html")||File.Exists(destination))throw new IOException("请为作品集另取一个 HTML 文件名。");
  string folder=Path.GetDirectoryName(destination);SafeDestination(folder);
  string temp=Path.Combine(folder,".folio-"+Guid.NewGuid().ToString("N")+".partial");
  try{
   using(var fs=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
   using(var writer=new StreamWriter(fs,new UTF8Encoding(false))){
    writer.WriteLine("""
<!doctype html><html lang="zh-CN"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src data:; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'">
<title>作品选集</title>
<style>
body{margin:0;background:#fbf5ef;color:#38212b;font:16px/1.7 system-ui,sans-serif}
main{max-width:1100px;margin:auto;padding:5vw}
header{padding:2em 0;border-block:1px solid #c79687;display:flex;align-items:center;justify-content:space-between}
h1,h2{font-family:Georgia,"Songti SC",serif;line-height:1.2;font-weight:550}
h1{font-size:clamp(2em,5vw,4em);letter-spacing:.15em;margin:0}
h2{font-size:1.5em}small,b{color:#982c46;letter-spacing:.1em}
section{display:grid;grid-template-columns:repeat(auto-fill,minmax(min(280px,100%),1fr));gap:3em 2em;padding:3em 0}
article{border-bottom:1px solid #d8bdae;overflow-wrap:anywhere;padding-bottom:1em}
img,.art{display:grid;place-items:center;width:100%;aspect-ratio:1;object-fit:cover;border-radius:6px;margin-bottom:1.3em}
.art{font:italic 5em Georgia;color:#ffe2c4;background:radial-gradient(circle,#9e4359 20%,#d49c85 20.3%,#65253e 21%,#2f1d2c 65%,#7f2848 65.5%)}
p{white-space:pre-wrap}
@media(prefers-color-scheme:dark){body{background:#271e27;color:#f6e7de}small,b{color:#efab9b}}
</style></head><body><main><header><h1>作品选集</h1><small>SELECTED WORKS</small></header><section>
""");
    int seq=0;
    foreach(var entry in entries){
     ct.ThrowIfCancellationRequested();
     var image=PublicPicture45(entry.Image);var index=(++seq).ToString("D2");
     writer.WriteLine("<article>");
     writer.WriteLine(image==""?$"<div class=\"art\">{index}</div>":$"<img alt=\"作品封面\" src=\"data:image/png;base64,{image}\">");
     writer.WriteLine($"<small>NO. {index}</small><h2>{WebUtility.HtmlEncode(entry.Title)}</h2>");
     writer.WriteLine($"<b>{WebUtility.HtmlEncode(entry.Credit)}</b><p>{WebUtility.HtmlEncode(entry.Text)}</p></article>");
    }
    writer.WriteLine("</section></main></body></html>");
   }
   ct.ThrowIfCancellationRequested();File.Move(temp,destination);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 // 本地表单和插件依赖导出均为纯文本；不把可由表格软件求值的输入作为公式写到工作簿中。
 static void ExportText45(string text,string path){
  if(!eq(Path.GetExtension(path),".txt")||File.Exists(path))throw new IOException("请为清单另取一个文件名。");
  SafeDestination(Path.GetDirectoryName(path));
  using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
  using var output=new StreamWriter(file,new UTF8Encoding(true));output.Write(text);
 }
 void OpenHistory45(TrackFile x)=>StartWorks45(x,6);
}
