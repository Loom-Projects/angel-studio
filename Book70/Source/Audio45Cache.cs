// 波形、整曲 RMS 及技术分析共用最多 512 项、96 MiB 的可再生缓存。与空间管理共用清理规则。
// 页面的请求序号解决乱序完成，文件大小与 UTC 时间解决同名覆盖，两者都不能省去。
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Angel;
public partial class Study {
 static readonly object trim45=new();
 static (double seconds,string stamp,string revision) ReadHead45(string file,CancellationToken ct){
  ct.ThrowIfCancellationRequested();string stamp=PrintStamp(file);
  if(stamp=="")throw new IOException("试听版本已离线。");
  string revision=Revision50(file);
  using var audio=Decode(file);
  double seconds=audio.TotalTime.TotalSeconds;
  if(!double.IsFinite(seconds)||seconds<=0||audio.WaveFormat.Channels is not (1 or 2))
   throw new IOException("此版本没有可播放的单声道或立体声音频。");
  ct.ThrowIfCancellationRequested();
  if(PrintStamp(file)!=stamp||revision==""||Revision50(file)!=revision)throw new IOException("音频刚被替换，请重新载入。");
  return (seconds,stamp,revision);
 }
 static void LimitAudioCache45(string current){
  lock(trim45){
   try{
    var dir=new DirectoryInfo(Path.GetDirectoryName(current));
    if((dir.Attributes&FileAttributes.ReparsePoint)!=0||(dir.Parent.Attributes&FileAttributes.ReparsePoint)!=0)return;
    var items=dir.EnumerateFiles("*.bin").Where(f=>Regex.IsMatch(f.Name,"^[A-Fa-f0-9]{64}[.]bin$")&&
      (f.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))==0).OrderByDescending(f=>f.LastWriteTimeUtc).ToList();
    long bytes=0;int i=0;
    foreach(var f in items){
     bytes+=f.Length;
     if((++i>512||bytes>96L*1024*1024)&&!eq(f.FullName,current)){
      var now=new FileInfo(f.FullName);
      if(now.Exists&&now.Length==f.Length&&now.LastWriteTimeUtc==f.LastWriteTimeUtc&&(now.Attributes&FileAttributes.ReparsePoint)==0)now.Delete();
     }
    }
   }catch(Exception e)when(e is UnauthorizedAccessException or IOException){}
  }
 }
 static Meter45 Measured45(string file,string stamp,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  if(string.IsNullOrEmpty(stamp)||PrintStamp(file)!=stamp)throw new IOException("版本已改变，请重新选择。");
  string revision=Revision50(file),path=PeakFile30(file+".meter50."+revision.Replace('#','_'));
  try{
   if(File.Exists(path)&&new FileInfo(path).Length<8*1024*1024){
    using var stream=File.OpenRead(path);
    var found=JsonSerializer.Deserialize<Meter45>(stream);
    ct.ThrowIfCancellationRequested();
    if(found is {Revision:3,Rate:>=8000,Channels:1 or 2,Duration:>0,Spectrum.Length:48,Short:not null}&&found.Stamp==stamp)return found;
   }
  }catch(Exception e)when(e is UnauthorizedAccessException or IOException or JsonException){}
  var report=Analyse45(file,stamp,ct);ct.ThrowIfCancellationRequested();
  string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(path));
   using(var output=File.Open(temp,FileMode.CreateNew,FileAccess.Write))JsonSerializer.Serialize(output,report);
   ct.ThrowIfCancellationRequested();
   if(new FileInfo(temp).Length<8*1024*1024&&PrintStamp(file)==stamp&&Revision50(file)==revision){
    File.Move(temp,path,true);LimitAudioCache45(path);
   }
  }catch(Exception e)when(e is UnauthorizedAccessException or IOException){}
  finally{try{if(File.Exists(temp))File.Delete(temp);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){}}
  return report;
 }
}
