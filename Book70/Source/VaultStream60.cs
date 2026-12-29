// 彼岸书房 7.0 · 整库包与增量仓共用的流式读写层。仅在用户本地工作，密码不入配置、日志或清单。
// 每块独立使用 .NET AesGcm；先检查长度和认证标签再交给写入端。明文模式也校验块及文件摘要，
// 但无法防备持有写权限者整体伪造。导入资料只落到新目录，不直接切换当前 Library。
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace Angel;
public partial class Study {
 const int BlockSize60=524288,MaxManifest60=32*1024*1024;
 static void RequireVault60(bool valid,string message="资料库格式或完整性检查未通过。"){
  if(!valid)throw new InvalidDataException(message);
 }
 sealed class Seal60:IDisposable {
  readonly byte[] key;
  readonly AesGcm aes;
  public bool Private=>aes!=null;
  // 增量仓只派生一次密钥，凭据只在当前读取或写入事务内存活。随机盐绑定本次创建的仓或独立包。
  Seal60(string password,byte[] salt){
   if(password.Length==0)return;
   // 密文和对象名使用分开的派生密钥。口令处理及密钥扩展只调用 .NET 的标准实现。
   var basis=Rfc2898DeriveBytes.Pbkdf2(password,salt,600000,HashAlgorithmName.SHA256,32);
   try{
    key=HKDF.DeriveKey(HashAlgorithmName.SHA256,basis,32,salt,"Angel Study object names"u8.ToArray());
    aes=new AesGcm(basis,16);
   }finally{CryptographicOperations.ZeroMemory(basis);}
  }
  public void Dispose(){aes?.Dispose();if(key!=null)CryptographicOperations.ZeroMemory(key);}
  public string ObjectName(string hash)=>Private?Convert.ToHexString(HMACSHA256.HashData(key,Convert.FromHexString(hash))):hash;
  public static Seal60 Create(Stream stream,string kind,string password){
   RequireVault60(password.Length==0||password.Length>=10&&password.Trim().Length>=10,"加密时请输入至少 10 位非空口令。");
   var salt=RandomNumberGenerator.GetBytes(16);
   stream.Write(Encoding.ASCII.GetBytes(kind));
   stream.WriteByte((byte)(password.Length>0?1:0));stream.Write(salt);
   var seal=new Seal60(password,salt);
   try{seal.Put(stream,salt,kind);return seal;}catch{seal.Dispose();throw;}
  }
  public static Seal60 Open(Stream stream,string kind,string password){
   var prefix=new byte[kind.Length];stream.ReadExactly(prefix);
   RequireVault60(Encoding.ASCII.GetString(prefix)==kind,"请选择相同类型的增量仓或整库救援包。");
   int mode=stream.ReadByte();RequireVault60(mode is 0 or 1);
   RequireVault60(mode==0||password!="","请输入此备份的口令。");
   RequireVault60(mode==1||password=="","此备份未加密，请清空口令后再打开。");
   var salt=new byte[16];stream.ReadExactly(salt);
   var seal=new Seal60(password,salt);
   try{RequireVault60(seal.Get(stream,kind,16).SequenceEqual(salt));return seal;}catch{seal.Dispose();throw;}
  }
  // AAD 绑定流的身份与块序号，阻止不同代清单互换、文件内部块重排。块总数由清单中的已验证长度决定。
  void Put(Stream s,ReadOnlySpan<byte> bytes,string address){
   s.Write(BitConverter.GetBytes(bytes.Length));
   if(!Private){s.Write(SHA256.HashData(bytes));s.Write(bytes);return;}
   var nonce=RandomNumberGenerator.GetBytes(12);var output=new byte[bytes.Length];var tag=new byte[16];
   aes.Encrypt(nonce,bytes,output,tag,Encoding.UTF8.GetBytes(address));
   s.Write(nonce);s.Write(tag);s.Write(output);
  }
  byte[] Get(Stream s,string address,int cap){
   Span<byte> length=stackalloc byte[4];s.ReadExactly(length);
   int count=BitConverter.ToInt32(length);
   RequireVault60(count>0&&count<=cap,"无效数据块。");
   var bytes=new byte[count];
   if(!Private){
    var digest=new byte[32];s.ReadExactly(digest);s.ReadExactly(bytes);
    RequireVault60(SHA256.HashData(bytes).SequenceEqual(digest),"数据块已改变。");return bytes;
   }
   var nonce=new byte[12];var tag=new byte[16];var clear=new byte[count];
   s.ReadExactly(nonce);s.ReadExactly(tag);s.ReadExactly(bytes);
   try{aes.Decrypt(nonce,bytes,tag,clear,Encoding.UTF8.GetBytes(address));}
   catch(CryptographicException e){throw new InvalidDataException("口令不匹配或备份内容已改变。",e);}
   return clear;
  }
  public void WriteIndex<T>(Stream target,T obj,string id){
   var bytes=JsonSerializer.SerializeToUtf8Bytes(obj,Compact30);
   RequireVault60(bytes.Length<=MaxManifest60,"备份清单过大，请分批整理。");Put(target,bytes,id);
  }
  public T ReadIndex<T>(Stream source,string id)=>JsonSerializer.Deserialize<T>(Get(source,id,MaxManifest60))
   ??throw new InvalidDataException("备份清单不存在。");
  // 每次写入都重新计算摘要，预览后的变动会阻止提交。可取消的大文件流不占用整曲内存。
  public void WriteFile(Stream source,Stream target,long size,string hash,CancellationToken ct){
   using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
   byte[] buf=new byte[Math.Min(size,BlockSize60)];
   for(long pos=0;pos<size;){
    ct.ThrowIfCancellationRequested();int n=(int)Math.Min(BlockSize60,size-pos);source.ReadExactly(buf,0,n);
    digest.AppendData(buf,0,n);Put(target,buf.AsSpan(0,n),hash+"/"+pos);pos+=n;
   }
   RequireVault60(source.ReadByte()<0&&Convert.ToHexString(digest.GetHashAndReset())==hash,"文件在预览后发生变化，请重新检查。");
  }
  public void ReadFile(Stream source,Stream target,long size,string hash,CancellationToken ct){
   using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
   for(long pos=0;pos<size;){
    ct.ThrowIfCancellationRequested();int n=(int)Math.Min(BlockSize60,size-pos);
    var bytes=Get(source,hash+"/"+pos,n);RequireVault60(bytes.Length==n);
    digest.AppendData(bytes);target.Write(bytes);pos+=n;
   }
   RequireVault60(Convert.ToHexString(digest.GetHashAndReset())==hash,"恢复的内容摘要不符。");
  }
 }
 // 只读本地、非占位、非重解析文件，空白笔记与零字节标志文件在整库恢复中同样重要。
 static FileStream InputVault60(string path){
  RequireVault60(!string.IsNullOrEmpty(path)&&LocalPath(path)&&new DriveInfo(path[..3]).DriveType is DriveType.Fixed or DriveType.Removable,"请使用本机卷。");
  GuardTree60(Path.GetDirectoryName(path));GuardNode60(path);
  return new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan);
 }
 static void GuardNode60(string path){
  const FileAttributes cloud=(FileAttributes)0x00440000;
  RequireVault60((File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Offline|cloud))==0,"跳过链接或离线位置，请确认本机路径。");
 }
 static void GuardTree60(string folder){
  for(var d=new DirectoryInfo(folder);d!=null;d=d.Parent)GuardNode60(d.FullName);
 }
 static void NoMore60(Stream f)=>RequireVault60(f.ReadByte()<0,"文件尾存在未登记数据。");
 static bool HashOk60(string text)=>text is {Length:64}&&text.All(char.IsAsciiHexDigitUpper);
 // 同目录创建并原子改名，任何退出路径只删除本次以 CreateNew 取得的临时文件。
 static void Publish60(string path,Action<Stream> produce,Action<Stream> verify,CancellationToken ct){
  var folder=Path.GetDirectoryName(path);SafeDestination(folder);
  string temp=Path.Combine(folder,".writing-"+Guid.NewGuid().ToString("N"));
  bool owns=false;
  try{
   using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){owns=true;produce(f);f.Flush(true);}
   using(var f=InputVault60(temp)){verify(f);NoMore60(f);}
   ct.ThrowIfCancellationRequested();SafeDestination(folder);File.Move(temp,path);owns=false;
  }finally{if(owns)try{SafeDestination(folder);File.Delete(temp);}catch(IOException){}}
 }
}
