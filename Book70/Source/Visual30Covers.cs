// 作品封面缓存。来源是用户已选择的图片，缓存只是可再生缩略图，不能作为原图备份。
// 采用内存弱引用与磁盘 PNG 两层。写盘在后台执行，手动删除缓存不会影响工程和索引。
using System.Collections.Concurrent;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Angel;
public sealed partial class TrackFile {
 const int CoverEdge30=480;
 static readonly string CoverCache30=Path.Combine(AppContext.BaseDirectory,"Library","Cache","Jackets");
 static readonly ConcurrentDictionary<string,byte> pendingCovers30=new(StringComparer.OrdinalIgnoreCase);

 // 缓存名只用元数据摘要，不写入原始磁盘路径。封面文件被同名替换后重新打开卡片即可更新。
 internal static string CacheTarget30(FileInfo file){
  var signature=string.Join('\n',"p3-480",file.FullName.ToUpperInvariant(),file.Length.ToString(),file.LastWriteTimeUtc.Ticks.ToString());
  return Path.Combine(CoverCache30,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(signature)))+".png");
 }
 internal static bool Caching30=>!pendingCovers30.IsEmpty;

 Brush CachedJacket30(){
  string key=null;
  try{
   if(!string.IsNullOrWhiteSpace(Cover)){
    var source=new FileInfo(Cover);
    if(source.Exists)key=CacheTarget30(source);
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(NotSupportedException){}
  string id=key??("art:"+Title);
  if(imageKey30==id&&cached!=null&&cached.TryGetTarget(out var found))return found;
  Brush result=null;
  if(key!=null)try{
   var brush=new ImageBrush(ReadThumbnail30(Cover,key)){Stretch=Stretch.UniformToFill};
   brush.Freeze();result=brush;
  }catch{
   // WIC 对损坏图片的异常类型由编解码器决定，单张失败不能中断工程库的列表生成。
   // 不记录失败的文件键，这样用户替换损坏图片后可以重试。
   id=null;
  }
  result??=GeneratedCover30();
  cached=new WeakReference<Brush>(result);imageKey30=id;
  return result;
 }

 // 只解码第一帧，先看元数据再缩放较长边，防止极窄长图把固定宽度放大成巨幅图片。
 // OnLoad 后立刻释放源文件，用户可随时重命名或重新导出。
 static BitmapImage ScaledPicture30(string file,bool cache){
  using var stream=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
  if(cache&&stream.Length>2*1024*1024)throw new InvalidDataException("缩略图缓存尺寸异常");
  var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation|BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None).Frames[0];
  int width=frame.PixelWidth,height=frame.PixelHeight;
  if(width<=0||height<=0||cache&&Math.Max(width,height)>CoverEdge30)
    throw new InvalidDataException("无效的封面图像");
  stream.Position=0;
  var bitmap=new BitmapImage();
  bitmap.BeginInit();bitmap.StreamSource=stream;bitmap.CacheOption=BitmapCacheOption.OnLoad;
  if(width>=height)bitmap.DecodePixelWidth=Math.Min(width,CoverEdge30);
  else bitmap.DecodePixelHeight=Math.Min(height,CoverEdge30);
  bitmap.EndInit();bitmap.Freeze();return bitmap;
 }
 static BitmapSource ReadThumbnail30(string source,string key){
  if(File.Exists(key))try{return ScaledPicture30(key,true);}catch{/* 缓存损坏时读原图，后台覆盖坏副本。 */}
  var image=ScaledPicture30(source,false);
  if(pendingCovers30.TryAdd(key,0))_ = Task.Run(()=>SaveThumbnail30(key,image));
  return image;
 }
 static void SaveThumbnail30(string key,BitmapSource image){
  string temp=null;
  try{
   // 缓存路径在应用数据目录下。遇到指向外部的目录联接时放弃缓存，仍可正常显示图片。
   var folder=AppContext.BaseDirectory;
   foreach(var part in new[]{"Library","Cache","Jackets"}){
    folder=Path.Combine(folder,part);
    if(Directory.CreateDirectory(folder).Attributes.HasFlag(FileAttributes.ReparsePoint))return;
   }
   temp=Path.Combine(CoverCache30,Guid.NewGuid().ToString("N")+".tmp");
   using(var file=File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    var png=new PngBitmapEncoder();
    // 新建帧，只保留像素，不把原文件的路径或拍摄元数据带入可分享的缓存。
    png.Frames.Add(BitmapFrame.Create(image,null,null,null));png.Save(file);
   }
   File.Move(temp,key,true);temp=null;
  }catch{/* 只读便携盘、磁盘空间不足或编码器不可用均只影响下一次加载速度。 */}
  finally{
   if(temp!=null)try{File.Delete(temp);}catch{}
   pendingCovers30.TryRemove(key,out _);
  }
 }
}
