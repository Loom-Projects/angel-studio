// 作品结构比较和插件清单。仅按用户指令读取已收录的本地 RPP，跳过插件状态正文，
// 不加载音源、执行脚本、解码音频或检索整盘。临时特征只存在本轮检查的内存中。
using System.IO;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
namespace Angel;
public partial class Study {
 static readonly string[] Axes45=["轨道","时间","MIDI","素材","插件","标记","命名"];
 static readonly int[] Weights45=[15,18,19,21,9,10,8];
 sealed class Structure45 {
  public string FileName="",Digest="";
  public int Tracks,Items,Events,Starts;
  // 仅有初始化控制器的管弦模板也可能有大量 MIDI 事件。必须有实际起音或外部媒体才解除分数上限。
  public bool HasContent=>Starts>0||Features[3].Count!=0;
  public HashSet<string>[] Features=Enumerable.Range(0,7).Select(_=>new HashSet<string>(Paths30)).ToArray();
  public Dictionary<string,int> Plugins=new(Paths30);
  public List<Cue45> Regions=[];
  public bool Partial;
  // 只有收件箱版本差异需要原始可读名称及重复次数。普通相似度扫描继续使用紧凑的归一化集合。
  public Dictionary<string,int>[] Display;
  public void Describe(int axis,string title){
   if(Display==null)return;
   var counts=Display[axis];
   if(counts.Count>=8192){Partial=true;return;}
   counts[title]=counts.GetValueOrDefault(title)+1;
  }
  public void Token(int axis,string value){
   if(string.IsNullOrWhiteSpace(value))return;
   // 超长工程以同一上限取样并公开提示。不保留整首 MIDI 或可还原音频的媒体数据。
   if(Features[axis].Count>=8192){Partial=true;return;}
   Features[axis].Add(value.Trim());
  }
 }
 sealed record Match45(TrackFile Item,string File,string Digest,int Percent,string Evidence,string Note);

 static string[] Fields45(string line)=>Regex.Matches(line,"\"([^\"]*)\"|'([^']*)'|\\x60([^\\x60]*)\\x60|\\S+")
  .Select(m=>m.Value.Trim('"','\'','\u0060')).ToArray();
 static string TokenName45(string s)=>Regex.Replace(s.Normalize(NormalizationForm.FormKC).ToLowerInvariant(),@"[\s_.·\-]+","").Trim();
 static double Seconds45(string part)=>double.TryParse(part,NumberStyles.Float,CultureInfo.InvariantCulture,out double v)&&double.IsFinite(v)?v:0;
 static Structure45 ReadStructure45(string file,CancellationToken ct,bool detail=false){
  ct.ThrowIfCancellationRequested();
  if(!Allowed(file)||!Readable301(file,out _))throw new IOException("文件离线或路径不可用。");
  var result=new Structure45{FileName=file};
  if(detail)result.Display=Enumerable.Range(0,6).Select(_=>new Dictionary<string,int>(Paths30)).ToArray();
  string trackName="",clipName="";
  var stem=Regex.Replace(Path.GetFileNameWithoutExtension(file),@"(?i)[ ._-]*(?:(?:v(?:er)?|版本|修订|final|mix|demo)[ ._-]*\d*(?:\.\d+)*)+$","");
  stem=TokenName45(stem);if(stem.Length<2)result.Token(6,stem);
  for(int j=1;j<stem.Length;j++)result.Token(6,stem.Substring(j-1,2));
  // 从生成内容摘要至结构读取结束共用同一只读句柄，拒绝并行写入导致的混合版本。
  using var fs=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan);
  result.Digest=FileDigest(fs,ct);fs.Position=0;
  using var sr=new StreamReader(fs);
  if(sr.ReadLine()?.TrimStart().StartsWith("<REAPER_PROJECT ")!=true)throw new InvalidDataException("文件缺少工程头。");
  using var midi=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  var regions=new Dictionary<string,(double Start,string Label)>();
  var tree=new Stack<string>();tree.Push("PROJECT");
  int events=0;double start=0,length=0;bool inMidi=false;int midiDepth=-1;
  while(sr.ReadLine() is string raw){
   ct.ThrowIfCancellationRequested();string l=raw.Trim();
   if(l=="")continue;
   string parent=tree.Peek();
   if(l==">"){
    if(parent=="SOURCE"&&inMidi&&tree.Count==midiDepth){
     if(events!=0)result.Token(2,Convert.ToHexString(midi.GetHashAndReset()));
     events=0;inMidi=false;
    }
    if(parent=="ITEM"&&length>0){
     result.Token(1,Math.Round(start*10)+"/"+Math.Round(length*10));
     if(detail)result.Describe(1,$"{trackName}　{clipName}　起点 {start:0.###} s　长度 {length:0.###} s");
    }
    tree.Pop();if(tree.Count==0)return result;
    continue;
   }
   if(l[0]=='<'){
    int index=l.IndexOfAny([' ','\t']);
    var kind=index<0?l[1..]:l[1..index];tree.Push(kind);
    if(tree.Count>1024)throw new InvalidDataException("工程嵌套过深。");
    if(kind=="TRACK"&&parent=="PROJECT"){result.Tracks++;trackName="未命名轨道";}
    if(kind=="ITEM"&&parent=="TRACK"){result.Items++;start=length=0;clipName="";}
    if(kind=="SOURCE"&&l.StartsWith("<SOURCE MIDI",StringComparison.Ordinal)){
     inMidi=true;midiDepth=tree.Count;events=0;
    }
    if(kind is "VST" or "CLAP" or "AU" or "JS" or "DX" or "VIDEO_EFFECT"){
     var args=Fields45(l);
     string name=First40(args.ElementAtOrDefault(1),kind);
     string module=kind is "VST" or "CLAP"?Path.GetFileName(args.ElementAtOrDefault(2)??""):"";
     // 记录宿主写出的显示名和模块名。不会把“被引用”误作“本机已安装”。
     string dependency=kind+"   ·   "+name+(module!=""?"   ·   "+module:"");
     result.Plugins[dependency]=result.Plugins.GetValueOrDefault(dependency)+1;
     if(detail)result.Describe(4,(tree.Contains("TRACK")?trackName:"主控")+"　"+dependency);
     result.Token(4,kind+" "+name);
    }
    continue;
   }
   if(parent=="TRACK"&&l.StartsWith("NAME ")){
    trackName=l[5..].Trim('"');result.Token(0,TokenName45(trackName));
    if(detail)result.Describe(0,string.IsNullOrWhiteSpace(trackName)?"未命名轨道":trackName);
   }
   else if(detail&&parent=="ITEM"&&l.StartsWith("NAME "))clipName=l[5..].Trim('"');
   else if(parent=="ITEM"&&l.StartsWith("POSITION "))start=Seconds45(l[9..].Split(' ')[0]);
   else if(parent=="ITEM"&&l.StartsWith("LENGTH "))length=Seconds45(l[7..].Split(' ')[0]);
   else if(parent=="SOURCE"&&(l.StartsWith("FILE ")||l.StartsWith("FILE\t"))){
    string path=Fields45(l).ElementAtOrDefault(1);
    if(path!=null){
     result.Token(3,Path.GetFileName(path));
     if(detail)result.Describe(3,trackName+"　"+path);
    }
   }else if(inMidi&&tree.Count==midiDepth&&parent=="SOURCE"&&(l.StartsWith("E ")||l.StartsWith("e "))){
    // 只取 MIDI 通道事件的摘要。纯占位 All Notes Off 尾事件不能成为管弦模板的匹配证据。
    var parts=l.Split([' ','\t'],StringSplitOptions.RemoveEmptyEntries);
    if(parts.Length<4||!byte.TryParse(parts[2],NumberStyles.HexNumber,CultureInfo.InvariantCulture,out var status))continue;
    int command=status&0xf0;
    if(command==0xb0&&byte.TryParse(parts[3],NumberStyles.HexNumber,CultureInfo.InvariantCulture,out var cc)&&cc is 120 or 123)continue;
    if(command==0x90&&parts.Length>=5&&byte.TryParse(parts[4],NumberStyles.HexNumber,CultureInfo.InvariantCulture,out var velocity)&&velocity is >0 and <128)result.Starts++;
    midi.AppendData(Encoding.UTF8.GetBytes(l.ToLowerInvariant()+"\n"));events++;result.Events++;
   }else if(parent=="PROJECT"&&l.StartsWith("MARKER ")){
    var f=Fields45(l);
    if(f.Length<4)continue;
    double pos=Seconds45(f[2]);
    result.Token(5,Math.Round(pos*10)+" "+TokenName45(f[3]));
    if(detail)result.Describe(5,$"{pos:0.###} s　{f[3]}");
    if(f.Length<5||!int.TryParse(f[4],out int flags)||(flags&1)==0)continue;
    if(regions.Remove(f[1],out var saved)){
     double span=pos-saved.Start;
     if(span>0&&double.IsFinite(span))result.Regions.Add(new Cue45{Code=f[1],Scene=saved.Label,Seconds=Math.Round(span,3)});
    }else regions[f[1]]=(pos,f[3]);
   }
  }
  throw new InvalidDataException("工程结构不完整。");
 }

 static Match45 Compare45(TrackFile candidate,Structure45 a,Structure45 b){
  double total=0,weights=0;var reasons=new List<string>();
  bool bare=!a.HasContent||!b.HasContent;
  for(int i=0;i<Axes45.Length;i++){
   var x=a.Features[i];var y=b.Features[i];
   if(x.Count==0&&y.Count==0)continue;
   int shared=x.Count<y.Count?x.Count(y.Contains):y.Count(x.Contains);
   double score=shared/(double)(x.Count+y.Count-shared);
   double weight=Weights45[i];
   // 管弦模板通常带整套轨名、音源和控制器。存在实质片段时依旧降低这些公共设计的贡献。
   if(i is 0 or 4&&(Math.Max(a.Tracks,b.Tracks)>=12||bare))weight*=.20;
   weights+=weight;total+=score*weight;
   reasons.Add(Axes45[i]+" "+score.ToString("P0",CultureInfo.CurrentCulture));
  }
  double estimate=weights==0?0:total/weights;
  string note="按可比项目加权";
  if(bare){estimate=Math.Min(.25,estimate*.35);note="未发现起音或媒体引用，限制模板相似度";}
  else if(a.Digest==b.Digest){estimate=1;note="工程字节相同，仍需核对相对素材路径";}
  else if(Math.Max(a.Tracks,b.Tracks)>=12)note="大型模板，轨道与插件已降权";
  if(a.Partial||b.Partial)note+=" · 部分维度已取样";
  return new(candidate,b.FileName,b.Digest,(int)Math.Round(estimate*100),string.Join("    ",reasons),note);
 }
 // 每次选定一个参照：线性遍历其余工程，避免大库做 N² 次组合，也不长期缓存个人结构信息。
 static (Structure45 source,List<Match45> matches,int failures) Similar45(TrackFile anchor,TrackFile[] peers,CancellationToken ct){
  var source=ReadStructure45(anchor.FileName,ct);var result=new List<Match45>();int failures=0;
  foreach(var peer in peers){
   ct.ThrowIfCancellationRequested();
   try{result.Add(Compare45(peer,source,ReadStructure45(peer.FileName,ct)));}
   catch(Exception e)when(e is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException or NotSupportedException){failures++;}
  }
  return (source,result.OrderByDescending(m=>m.Percent).ThenBy(m=>m.Item.CardTitle30).ToList(),failures);
 }
 static void CheckPair45(Structure45 source,TrackFile item,Match45 other,CancellationToken ct){
  if(!eq(source.FileName,item.FileName)||!eq(other.File,other.Item.FileName)||
    Fingerprint30(item.FileName,ct)!=source.Digest||Fingerprint30(other.Item.FileName,ct)!=other.Digest)
   throw new IOException("比较后工程已变更，请重新分析再归集。");
 }
 static string PluginReport45(TrackFile item,Structure45 scan){
  var lines=new List<string>{item.CardTitle30,$"共 {scan.Plugins.Count} 种插件，{scan.Plugins.Values.Sum()} 个实例。",
   "仅读取工程所列依赖。无法据此确认插件安装、授权状态、版本兼容性或采样库完整性。",""};
  lines.AddRange(scan.Plugins.OrderBy(v=>v.Key).Select(v=>v.Value+" ×   "+v.Key));
  return string.Join(Environment.NewLine,lines);
 }
}
