// 封面文件生命周期。用户选择的图片始终只读，库内保留去元数据的底图和叠字成品，均使用全新文件名。
// 老版本索引与历史快照可能仍引用上次的 PNG，因此换封面、换模板和清除时都不删除旧文件。
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Angel;
public partial class Study {
 const int PrintSize40=1600;
 static BitmapSource ReadPhoto40(string path){
  if(string.IsNullOrEmpty(path)||!LocalPath(path)||new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network)
   throw new IOException("请选择已下载的本地图片。");
  if((File.GetAttributes(path)&(FileAttributes.Offline|FileAttributes.ReparsePoint))!=0)throw new IOException("图片是链接或尚未下载。");
  using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
  if(stream.Length>96L*1024*1024)throw new IOException("图片超过 96 MiB，请使用缩小后的副本。");
  var head=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation|BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None).Frames[0];
  int w=head.PixelWidth,h=head.PixelHeight;
  if(w<=0||h<=0||w>32768||h>32768||(long)w*h>80_000_000L)throw new IOException("图片尺寸超出支持范围。");
  // 限制长边，避免极窄长图按短边解码耗尽内存。缓存完成后立即释放用户的文件句柄。
  stream.Position=0;
  var pic=new BitmapImage();pic.BeginInit();pic.CacheOption=BitmapCacheOption.OnLoad;
  pic.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;pic.StreamSource=stream;
  if(w>=h)pic.DecodePixelWidth=Math.Min(w,2400);else pic.DecodePixelHeight=Math.Min(h,2400);
  pic.EndInit();pic.Freeze();return pic;
 }
 static RenderTargetBitmap Plate40(JacketDraft40 draft,BitmapSource picture){
  if(draft.Template==7&&picture==null)throw new IOException("请先选一张图片，或切换到内置模板。");
  var visual=new DrawingVisual();
  using(var paint=visual.RenderOpen()){
   paint.DrawImage(Design40(draft,picture),new Rect(0,0,PrintSize40,PrintSize40));
  }
  var final=new RenderTargetBitmap(PrintSize40,PrintSize40,96,96,PixelFormats.Pbgra32);
  final.Render(visual);final.Freeze();return final;
 }
 static void EncodeJacket40(BitmapSource source,string file,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  if(!eq(Path.GetExtension(file),".png")||File.Exists(file)||Directory.Exists(file))
   throw new IOException("为保留现有文件，请为 PNG 选择一个未使用的新名称。");
  string working=Path.Combine(Path.GetDirectoryName(file),".book-"+Guid.NewGuid().ToString("N")+".partial");
  try{
   var encoder=new PngBitmapEncoder();
   // 只写像素，不复制 EXIF、原图位置或其他私有文本。
   encoder.Frames.Add(BitmapFrame.Create(source,null,null,null));
   using(var output=new FileStream(working,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    encoder.Save(output);output.Flush(true);
   }
   ct.ThrowIfCancellationRequested();
   // 不允许覆盖。即使用户选择后目标名称恰好被占用，也只移除本次临时文件。
   File.Move(working,file);
  }finally{if(File.Exists(working))File.Delete(working);}
 }
 static string CoverFolder40(){
  GuardDir301(LibraryDir30);
  var folder=Path.Combine(LibraryDir30,"Covers");
  GuardDir301(folder);return folder;
 }
 static string StoreCover40(JacketDraft40 draft,BitmapSource source,BitmapSource final,bool newPicture,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  var dir=CoverFolder40();string id=Guid.NewGuid().ToString("N");
  var output=Path.Combine(dir,id+".png");
  // 未采用自选图片时不把旧图带入新的封面草稿，防止迁移包携带已不使用的附件。
  bool wroteArt=false;
  if(draft.Template!=7)draft.Picture="";
  else if(newPicture||string.IsNullOrEmpty(draft.Picture)){
   draft.Picture=Path.Combine(dir,id+"-art.png");
   EncodeJacket40(source,draft.Picture,ct);wroteArt=true;
  }
  try{EncodeJacket40(final,output,ct);}
  catch{
   // 只回收刚刚由当前事务生成的底图。已有草稿、自选原图和以往成品均不在此分支删除。
   if(wroteArt)File.Delete(Path.Combine(dir,id+"-art.png"));
   throw;
  }
  return output;
 }
 bool CommitCover40(TrackFile item,JacketDraft40 draft,string file){
  if(!data.Items.Contains(item)){Say("作品已移出工程库，保留已生成的 PNG。");return false;}
  var oldPicture=item.Cover;var oldDraft=item.Jacket40;
  item.Cover=file;item.Jacket40=draft;item.ClearCover();Save();
  if(Write())return true;
  // 例如目录只读或另一份索引已替换当前文件。恢复原关联，保持其他未保存字段的脏状态。
  item.Cover=oldPicture;item.Jacket40=oldDraft;item.ClearCover();Save();
  return false;
 }
}
