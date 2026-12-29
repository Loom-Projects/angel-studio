// 5.0 审听指纹。PrintStamp 与 ANGEL22 的长度和 UTC 刻度保持不变，另存独立的内容校验值。
// 强校验只认文件字节 SHA-256。解码 PCM 用于识别同源音频，不能替用户重新确认定稿或批注。
using Microsoft.Win32.SafeHandles;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using NAudio.Wave;
namespace Angel;
public sealed partial class ListenNote {
 public string Fingerprint50 {get;set;}="";
}
public sealed partial class TrackFile {
 public string ApprovedFingerprint50 {get;set;}="";
 public Dictionary<string,string> OriginRevisions50 {get;set;}=new(StringComparer.OrdinalIgnoreCase);
}
public partial class Study {
 // 文件系统变更时间与用户可见的修改时间不同。即使导出后恢复修改时间也不能复用旧结果。
 // 文件系统不支持此信息时保守处理，后台完整读取后再比较。只读文件属性，不注册监视服务。
 [StructLayout(LayoutKind.Sequential)]struct Basic50 {
  public long Created,Accessed,Written,Changed;
  public uint Attributes;
 }
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool GetFileInformationByHandleEx(SafeFileHandle handle,int kind,out Basic50 data,uint size);
 static string Revision50(string path){
  string stamp=PrintStamp(path);if(stamp=="")return "";
  try{
   using var handle=File.OpenHandle(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
   if(GetFileInformationByHandleEx(handle,0,out var info,(uint)Marshal.SizeOf<Basic50>())&&info.Changed!=0)
    return stamp+"#"+info.Created+"#"+info.Changed;
  }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException){return "";}
  return stamp+"#fallback";
 }
 sealed record Digest50(string Revision,string Sha);
 static readonly ConcurrentDictionary<string,Digest50> hashes50=new(StringComparer.OrdinalIgnoreCase);
 static readonly ConcurrentDictionary<string,byte> audioPending50=new(StringComparer.OrdinalIgnoreCase);
 static readonly SemaphoreSlim reads50=new(2);
 static string CachedHash50(string path,string revision){
  if(revision==""||string.IsNullOrWhiteSpace(path)||!hashes50.TryGetValue(path,out var found))return "";
  return found.Revision==revision?found.Sha:"";
 }
 // 调用者要求核验时一律重读文件，不以缓存代替。每 128 KiB 接受取消，原文件全程只读。
 static string AudioHash50(string file,CancellationToken ct=default){
  ct.ThrowIfCancellationRequested();
  string revision=Revision50(file);
  if(revision=="")throw new IOException("音频不在线或无法读取。");
  using var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read,131072,FileOptions.SequentialScan);
  using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  byte[] buffer=new byte[131072];int n;
  while((n=input.Read(buffer))>0){ct.ThrowIfCancellationRequested();hash.AppendData(buffer,0,n);}
  if(input.Length==0||Revision50(file)!=revision)throw new IOException("读取期间音频已改变，请重新核验。");
  string digest=Convert.ToHexString(hash.GetHashAndReset());
  if(hashes50.Count>=1024)hashes50.Clear();
  hashes50[file]=new(revision,digest);
  return digest;
 }
 // 内容摘要不读标签、封面、容器时间戳。保留声道交织顺序与采样率，统一为有符号 24 位刻度。
 // 读取 FLAC 时优先请求浮点解码，避免将 24 位源先量化成 16 位。解码能力依赖本机媒体组件。
 static string PcmHash50(string file,CancellationToken ct=default){
  ct.ThrowIfCancellationRequested();var version=Revision50(file);
  if(version==""||!(eq(Path.GetExtension(file),".wav")||eq(Path.GetExtension(file),".flac")))throw new InvalidDataException("PCM 核对仅支持 WAV 与 FLAC。");
  using WaveStream reader=eq(Path.GetExtension(file),".flac")?
   new MediaFoundationReader(file,new MediaFoundationReader.MediaFoundationReaderSettings{RequestFloatOutput=true}):Decode(file);
  var source=reader.ToSampleProvider();using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  var samples=new float[8192*source.WaveFormat.Channels];var bytes=new byte[samples.Length*4];
  BinaryPrimitives.WriteInt32LittleEndian(bytes,source.WaveFormat.SampleRate);
  BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4),source.WaveFormat.Channels);
  hash.AppendData(bytes,0,8);
  int n;long count=0;
  while((n=source.Read(samples,0,samples.Length))>0){
   ct.ThrowIfCancellationRequested();
   for(int i=0;i<n;i++){
    if(!float.IsFinite(samples[i]))throw new InvalidDataException("存在非有限样本。");
    int sample=checked((int)Math.Round(samples[i]*8388608d));
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(i*4),sample);
   }
   hash.AppendData(bytes,0,n*4);count+=n;
  }
  if(count==0||Revision50(file)!=version)throw new IOException("音频为空或已变化。");
  return Convert.ToHexString(hash.GetHashAndReset());
 }
 // 绘制首页、筛选历史、发送旧协议时不得同步扫描长音频。首次查询先显示未核实，
 // 等后台完成后，下次绘制再发布。未完成期间的批注不能接受回执或发送至制作端。
 static void WarmHash50(string path){
  if(string.IsNullOrEmpty(path)||audioPending50.Count>=64||!audioPending50.TryAdd(path,1))return;
  _=Task.Run(async()=>{
   await reads50.WaitAsync();
   try{if(CachedHash50(path,Revision50(path))=="")AudioHash50(path);}
   catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException){}
   finally{reads50.Release();audioPending50.TryRemove(path,out var ignored);}
  });
 }
 static string HashState50(string path,string expected){
  if(string.IsNullOrEmpty(expected))return "legacy";
  var found=CachedHash50(path,Revision50(path));
  if(found==""){WarmHash50(path);return "unverified";}
  return found==expected?"current":"changed";
 }
 // 只有显式签署、保存时需要立刻拿到摘要。常规播放已预热缓存，大文件未完成时提示稍后重试。
 static string SigningHash50(string path){
  var found=CachedHash50(path,Revision50(path));if(found!="")return found;
  try{
   if(new FileInfo(path).Length<=4*1024*1024)return AudioHash50(path);
   WarmHash50(path);
  }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException){}
  return "";
 }
}
