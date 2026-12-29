// 本地参考资料标签读取。只请求 RIFF/INFO、FLAC Vorbis Comment、ID3v2.3/2.4 的少量文本字段。
// 不跟随网址或图片链接，不读取歌词和封面。跳过过大的块、扩展帧或坏标签，避免污染声学测量。
using System.IO;
using System.Buffers.Binary;
using System.Text;
namespace Angel;
public partial class Study {
 sealed class MusicTags60 {
  public string Title="",Album="",Artist="",Tempo="",Key="",Genre="";
  public string Summary=>string.Join("   ·   ",new[]{Title,Artist,Album,Genre,Tempo==""?"":Tempo+" BPM",Key}.Where(t=>t!=""));
  public void Set(string name,string value){
   // 图形界面不显示控制字符或超长二进制标签。原始元数据只在内存查看，不进入客户页面。
   string text=new string(value.Where(c=>!char.IsControl(c)).Take(160).ToArray()).Trim();
   if(text=="")return;
   switch(name.ToUpperInvariant()){
    case "TIT2":case "TITLE":case "INAM":Title=text;break;
    case "TPE1":case "ARTIST":case "IART":Artist=text;break;
    case "TALB":case "ALBUM":case "IPRD":Album=text;break;
    case "TCON":case "GENRE":case "IGNR":Genre=text;break;
    case "TBPM":case "BPM":Tempo=text;break;
    case "TKEY":case "INITIALKEY":case "KEY":Key=text;break;
   }
  }
 }
 static MusicTags60 ReadTags60(Stream source){
  var tags=new MusicTags60();
  long old=source.Position;
  using var r=new BinaryReader(source,Encoding.UTF8,true);
  string Code(int n)=>Encoding.ASCII.GetString(r.ReadBytes(n));
  bool Valid(long count,long limit)=>count>=0&&count<=limit-source.Position;
  int Synchsafe(byte[] bytes){
   if(bytes.Length!=4||bytes.Any(t=>t>127))return -1;
   return bytes.Aggregate(0,(v,next)=>(v<<7)|next);
  }
  try{
   source.Position=0;var kind=Code(4);
   if(kind=="RIFF"){
    long end=Math.Min(source.Length,(long)r.ReadUInt32()+8);
    if(Code(4)!="WAVE")return tags;
    for(int n=0;n<512&&Valid(8,end);n++){
     var key=Code(4);long size=r.ReadUInt32();if(!Valid(size,end))break;
     var next=source.Position+size;
     if(key=="LIST"&&size>=4&&Code(4)=="INFO"){
      for(int i=0;i<128&&Valid(8,next);i++){
       var name=Code(4);long bytes=r.ReadUInt32();if(!Valid(bytes,next))break;
       if(bytes<=4096)tags.Set(name,Encoding.UTF8.GetString(r.ReadBytes((int)bytes)));
       else source.Position+=bytes;
       source.Position+=bytes%2;
      }
     }
     source.Position=next+size%2;
    }
   }else if(kind=="fLaC"){
    for(int i=0;i<128&&Valid(4,source.Length);i++){
     var type=r.ReadByte();int size=(r.ReadByte()<<16)+(r.ReadByte()<<8)+r.ReadByte();
     if(!Valid(size,source.Length))break;
     long end=source.Position+size;
     if((type&127)==4&&size>=8){
      long vendor=r.ReadUInt32();if(!Valid(vendor+4,end))break;
      source.Position+=vendor;long count=Math.Min(256L,r.ReadUInt32());
      for(int j=0;j<count&&Valid(4,end);j++){
       long bytes=r.ReadUInt32();if(!Valid(bytes,end))break;
       if(bytes>4096){source.Position+=bytes;continue;}
       string tag=Encoding.UTF8.GetString(r.ReadBytes((int)bytes));int at=tag.IndexOf('=');
       if(at>0)tags.Set(tag[..at],tag[(at+1)..]);
      }
      break;
     }
     if((type&128)!=0)break;source.Position=end;
    }
   }else if(kind.StartsWith("ID3")&&kind[3] is (char)3 or (char)4){
    bool sync=kind[3]==4;r.ReadByte();
    if((r.ReadByte()&0xc0)!=0)return tags;
    int size=Synchsafe(r.ReadBytes(4));if(!Valid(size,source.Length))return tags;
    long end=source.Position+size;
    for(int i=0;i<512&&Valid(10,end);i++){
     string key=Code(4);byte[] bytes=r.ReadBytes(4);
     int len=sync?Synchsafe(bytes):BinaryPrimitives.ReadInt32BigEndian(bytes);
     r.ReadByte();int flags=r.ReadByte();if(len<=0||!Valid(len,end))break;
     if(key is not ("TIT2" or "TPE1" or "TALB" or "TCON" or "TBPM" or "TKEY")||flags!=0||len>4096){source.Position+=len;continue;}
     int enc=r.ReadByte();byte[] raw=r.ReadBytes(len-1);
     var codec=enc switch{
      0=>Encoding.Latin1,1=>raw.Length>=2&&raw[0]==254&&raw[1]==255?Encoding.BigEndianUnicode:Encoding.Unicode,
      2=>Encoding.BigEndianUnicode,_=>Encoding.UTF8
     };
     tags.Set(key,codec.GetString(raw).TrimStart('\uFEFF'));
    }
   }
  }catch(EndOfStreamException){/* 不完整的附属标签交由解码器判断音频本体是否可用。 */}
  finally{source.Position=old;}
  return tags;
 }
}
