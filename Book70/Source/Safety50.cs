// 备份体检的证据层。用户刷新素材地图时按卷只读查询 Windows 返回的磁盘区段。
// 不打开物理盘、不读取扇区；多盘卷必须完全不相交。权限不足、网络盘及未知设备保守标为未核实。
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32.SafeHandles;
namespace Angel;
public partial class Study {
 [DllImport("kernel32.dll",EntryPoint="CreateFileW",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern SafeFileHandle VolumeInfo50(string name,uint access,uint share,IntPtr attributes,uint mode,uint flags,IntPtr template);
 [DllImport("kernel32.dll",EntryPoint="DeviceIoControl",SetLastError=true)]
 static extern bool ReadExtents50(SafeFileHandle handle,uint code,IntPtr input,int inputSize,[Out] byte[] result,int capacity,out int used,IntPtr overlapped);
 Dictionary<string,int[]> disks50=new(Paths30);
 static int[] DiskNumbers50(string rootName){
  if(rootName.Length!=3||!char.IsAsciiLetter(rootName[0])||rootName[1]!=':'||rootName[2]!='\\')return [];
  try{
   if(new DriveInfo(rootName).DriveType is not (DriveType.Fixed or DriveType.Removable))return [];
   using var volume=VolumeInfo50(@"\\.\"+rootName[..2],0,7,IntPtr.Zero,3,0,IntPtr.Zero);
   // Windows x64 VOLUME_DISK_EXTENTS 有 8 字节头，随后每个 DISK_EXTENT 占 24 字节。
   var bytes=new byte[8192];
   if(volume.IsInvalid||!ReadExtents50(volume,0x560000,IntPtr.Zero,0,bytes,bytes.Length,out var length,IntPtr.Zero)||length<32)return [];
   int count=BitConverter.ToInt32(bytes,0);if(count<=0||count>(length-8)/24)return [];
   return Enumerable.Range(0,count).Select(i=>BitConverter.ToInt32(bytes,8+i*24)).Distinct().ToArray();
  }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException){return [];}
 }
 static bool Separate50(int[] a,int[] b)=>a is {Length:>0}&&b is {Length:>0}&&!a.Intersect(b).Any();
 // 这个签名用于判断媒体列表和磁盘元数据的新鲜度。内容完整性另由归档内逐文件 SHA-256 校验。
 static string MediaMark50(string project,IEnumerable<string> files){
  using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  foreach(var p in files.Distinct(Paths30).OrderBy(p=>p,Paths30)){
   try{
    var stamp=Stamp30(p);if(stamp==default)return "";
    var name=Path.GetRelativePath(Path.GetDirectoryName(project),p);
    hash.AppendData(Encoding.UTF8.GetBytes(name.ToUpperInvariant()+"\0"+stamp.Item1+"\0"+stamp.Item2+"\n"));
   }catch(Exception e)when(e is IOException or ArgumentException or UnauthorizedAccessException){return "";}
  }
  return Convert.ToHexString(hash.GetHashAndReset());
 }
 static bool Intact50(BookCopy copy){
  try{return copy.ArchiveUtc50!=default&&copy.Digest?.Length==64&&Stamp30(copy.PathName)==(copy.Size,copy.ArchiveUtc50.Ticks);}
  catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException){return false;}
 }
 static bool CurrentDrill50(TrackFile t,IEnumerable<BookCopy> same,DateTime now)=>
  !string.IsNullOrEmpty(t.PracticeDigest50)&&t.LastPractice45<=now&&t.LastPractice45>=now.AddDays(-90)&&
  same.Any(b=>b.Digest==t.PracticeDigest50&&b.SourceUtc==t.Modified.ToUniversalTime());
 (int Score,string Text) ScoreBackup50(TrackFile x){
  var row=Cached45(x);var now=DateTime.Now;
  var all=data.SavedCopies.Where(c=>eq(c.Origin,x.FileName)&&!c.Native).ToArray();
  var checkedCopies=all.Where(c=>c.Checked!=default&&c.Failure==""&&Intact50(c)).ToArray();
  var newest=checkedCopies.OrderByDescending(c=>c.SourceUtc).FirstOrDefault();
  var online=x.Modified!=default&&File.Exists(x.FileName);
  bool scanned=online&&Latest45(x)&&row?.SourceHash50?.Length==64&&File.GetLastWriteTimeUtc(x.FileName)==row.Stamp;
  // 旧包缺少源 RPP 校验值时不凭同名或时间直接宣告同步，仍可手动恢复。
  var same=checkedCopies.Where(c=>scanned&&c.SourceHash50==row.SourceHash50&&c.SourceUtc==row.Stamp).ToArray();
  bool fresh=same.Length>0;
  bool other=same.Any(c=>Separate50(disks50.GetValueOrDefault(Volume45(x.FileName)),disks50.GetValueOrDefault(Volume45(c.PathName))));
  bool media=scanned&&row.Remote==0&&!row.Files.Any(f=>f.Missing)&&(row.Files.Count==0||
   row.MediaStamp50?.Length==64&&same.Any(c=>c.Kind==Full&&c.Media>=row.Files.Count&&c.MediaStamp50==row.MediaStamp50));
  bool drill=CurrentDrill50(x,same,now);
  int days=newest==null?0:Math.Max(0,(int)(DateTime.UtcNow-newest.Created.ToUniversalTime()).TotalDays);
  int recent=newest==null?0:days<=7?10:days<=30?7:days<=90?3:0;
  int score=(online?15:0)+(newest==null?0:15)+recent+(fresh?15:0)+(other?15:0)+(media?20:0)+(drill?10:0);
  int saves=newest==null?0:data.Journal40.Count(e=>e.Id==x.ProjectId&&e.Kind=="修改"&&e.When.ToUniversalTime()>newest.SourceUtc);
  string age=newest==null?(all.Length>0?"副本待复核":"尚无备份"):$"{days} 天前备份 · 此后观察到 {saves} 次修改";
  string gap=other?"已核实不同磁盘":same.Any(c=>!eq(Volume45(x.FileName),Volume45(c.PathName)))?"不同卷，未证实磁盘独立":"缺少异盘同步副本";
  return(score,(online?"工程在线":"工程离线")+"    "+age+"    "+(fresh?"源摘要一致":scanned?"备份落后或缺少源摘要":"请重新扫描")+
   "\n"+gap+"    "+(media?"媒体已覆盖":"媒体归档待核对")+"    "+(drill?"当前版演练有效":x.LastPractice45==default?"尚无演练":"演练已过期或版本不符"));
 }
}
