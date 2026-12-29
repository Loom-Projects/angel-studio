using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Angel;
public partial class Study {
 const int Hz=44100;
 sealed record SpanInfo(int Index,string Name,double Start,double End);
 sealed class ClipInfo {
  public MediaRef Ref;
  public int Begin,End;
  public double Position,Length,Offset,Rate;
  public SpanInfo Region;
  public bool Replace;
  public string Unsafe="";
 }
 sealed record ReferenceSound(string Label,string File,string Member,long Size,DateTime Stamp,byte[] Content);
 sealed class Timing {
  public ClipInfo Clip;
  public ReferenceSound Source;
  public double First,Next,Cut,Before,After;
  public bool Valid,Changed;
  public string Reason="";
  public double[][] Peaks;
  public bool Split=>Cut>0;
  public string Label=>Clip.Region.Name;
  public string Project {get;set;}
  public string Tooltip=>Label+"\n"+Info;
  public string Badge=>!Valid?"待核对":!Changed?"已对齐":Split?"分段错位":"整体错位";
  public string Info=>!Valid?Reason:!Changed?"沿用原时间":Shift(First)+(Split?"  /  "+Shift(Next):"");
  public string Shift(double start){
   double shift=(start-Clip.Offset)/Clip.Rate;
   return Math.Abs(shift)<.0001?"保持原位":(shift>0?"提前 ":"延后 ")+Math.Abs(shift).ToString("0.###")+" s";
  }
 }
 sealed class Alignment {
  public LinkChoice Choice;
  public string ProjectHash,ReferencePath;
  public Dictionary<string,string> Digests=new(StringComparer.OrdinalIgnoreCase);
  public List<Timing> Rows=new();
  public int Changes=>Rows.Count(t=>t.Changed&&t.Valid&&t.Clip.Replace);
  public int Uncertain=>Rows.Count(t=>!t.Valid&&t.Clip.Replace);
  public bool Ready=>Uncertain==0&&Changes>0&&Rows.Count(t=>t.Clip.Replace)==Choice.Loss.Clips.Length;
  public string Title=>Choice.Loss.Title;
  public string Summary=>$"{Rows.Count} 段   ·   {Changes} 处错位"+(Rows.Any(t=>!t.Valid)?$"   ·   {Rows.Count(t=>!t.Valid)} 待核对":"");
 }
 static double NumAt(string raw,int ix=1){
  var words=raw.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
  if(ix>=words.Length||!double.TryParse(words[ix],NumberStyles.Float,CultureInfo.InvariantCulture,out var x)||!double.IsFinite(x))throw new InvalidDataException("片段时间参数无法识别。");
  return x;
 }
 static List<ClipInfo> ReadClips(string[] rows,LinkChoice choice){
  var report=choice.Loss.Scan;
  var used=report.References.Where(m=>eq(m.Actual,choice.Loss.Old)||eq(m.Actual,choice.Pick.FileName)).ToDictionary(m=>m.Line);
  var clips=new List<ClipInfo>();
  var bounds=new List<SpanInfo>();
  var open=new Dictionary<int,(string name,double start)>();
  int level=0,begin=-1,depth=-1;
  for(int i=0;i<rows.Length;i++){
   string line=rows[i].Trim();
   if(line.StartsWith('<')){
    if(line=="<ITEM"&&level==2){begin=i;depth=level;}
    level++;
   }else if(line==">"){
    if(--level!=depth||begin<0)continue;
    var part=rows[begin..(i+1)].Select(v=>v.Trim()).ToArray();
    foreach(var ix in Enumerable.Range(begin+1,i-begin)){
     if(!used.TryGetValue(ix,out var m))continue;
     string Get(string k,string def="")=>part.FirstOrDefault(v=>v.StartsWith(k+" "))??def;
     var clip=new ClipInfo{Ref=m,Begin=begin,End=i,Replace=eq(m.Actual,choice.Loss.Old),Position=NumAt(Get("POSITION")),Length=NumAt(Get("LENGTH")),Rate=NumAt(Get("PLAYRATE","PLAYRATE 1 1 0")),Offset=NumAt(Get("SOFFS","SOFFS 0"))};
     if(clip.Length<1.5||clip.Length>300||clip.Offset<0||clip.Offset>1800||clip.Rate<.4||clip.Rate>2.5)clip.Unsafe="时长或速率超出检测范围";
     if(part.Count(v=>v.StartsWith("<SOURCE "))!=1||part.Any(v=>v.StartsWith("TAKE")||v.StartsWith("SM ")||v.StartsWith("LOCK ")||v.StartsWith("<")&&v!="<ITEM"&&!v.StartsWith("<SOURCE "))||
        m.Format is not ("WAVE" or "MP3" or "FLAC")||Get("SOFFS")==""||NumAt(Get("PLAYRATE","PLAYRATE 1 1 0"),3)!=0||
        NumAt(Get("MUTE","MUTE 0"))!=0||NumAt(Get("LOOP","LOOP 0"))!=0)
       clip.Unsafe="多 Take、循环、锁定或特殊片段需手动检查";
     if(part.Any(v=>Regex.IsMatch(v,@"^(?:GROUP|FIXEDLANE|FREEMODE|STRETCHMARKER|RECPASS|TAKEMARKER|P_EXT:|VOLENV)\b")))clip.Unsafe="含特殊标记或编组，需手动检查";
     clips.Add(clip);
    }
    begin=depth=-1;
   }else if(level==1&&line.StartsWith("MARKER ")){
    var match=Regex.Match(line,"^MARKER\\s+(\\d+)\\s+([0-9.eE+-]+)\\s+(\"[^\"]*\"|'[^']*'|\\S+)\\s+(\\d+)");
    if(!match.Success||!int.TryParse(match.Groups[1].Value,out var id)||!int.TryParse(match.Groups[4].Value,out var flags)||(flags&1)==0)continue;
    double time=NumAt(line,2);
    if(open.Remove(id,out var s)&&time>s.start)bounds.Add(new(id,s.name,s.start,time));
    else open[id]=(match.Groups[3].Value.Trim('"','\'','\u0060'),time);
   }
  }
  if(clips.Count==0||clips.Count(c=>c.Replace)!=choice.Loss.Clips.Length||clips.Count>128)throw new IOException("未能定位全部片段，或片段超过 128 处。");
  int j=0;
  foreach(var c in clips){
   j++;
   var group=bounds.Where(b=>Math.Abs(b.Start-c.Position)<.85&&Math.Abs(b.End-c.Position-c.Length)<1.1).OrderBy(b=>Math.Abs(b.Start-c.Position)+Math.Abs(b.End-c.Position-c.Length)).ToArray();
   c.Region=group.FirstOrDefault()??new(j,"片段 "+j,c.Position,c.Position+c.Length);
   if(group.Length>1)c.Unsafe="多个区域重叠，无法确定参照";
  }
  return clips;
 }
 static string SuggestReference(Loss l){
  string dir=l.Item.Dir,label=Path.GetFileName(dir);
  var candidates=new[]{dir,Path.Combine(Path.GetDirectoryName(l.Old)!,label),Path.Combine(dir,"Renders"),Path.Combine(dir,"Render"),Path.GetDirectoryName(l.Old)};
  foreach(string sub in candidates.Where(s=>s!=null&&LocalPath(s)&&Directory.Exists(s)).Distinct(StringComparer.OrdinalIgnoreCase)){
   foreach(var key in new[]{label,l.Title}){
    string f=Path.Combine(sub,key+".zip");
    if(File.Exists(f))return f;
   }
  }
  foreach(var sub in candidates.Take(4))
   if(Directory.Exists(sub)&&Directory.EnumerateFiles(sub).Take(400).Any(p=>IsAudio(p)&&!eq(Stem(p),Stem(l.Name))))return sub;
  return "";
 }
 static void CheckLocal(string path){
  if(!LocalPath(path)||new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network||
    (File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)throw new IOException("请使用本地已下载的文件。");
 }
 static string Fingerprint(string path,CancellationToken ct){
  CheckLocal(path);
  using var f=File.OpenRead(path);return FileDigest(f,ct);
 }
 static List<ReferenceSound> ListReferences(string path,string picked,CancellationToken ct){
  CheckLocal(path);
  var files=new List<ReferenceSound>();
  if(Directory.Exists(path)){
   foreach(var file in Directory.EnumerateFiles(path).Where(IsAudio).Take(501)){
    ct.ThrowIfCancellationRequested();if(eq(file,picked))continue;
    var inf=new FileInfo(file);files.Add(new(inf.Name,file,null,inf.Length,inf.LastWriteTimeUtc,null));
   }
  }else if(IsAudio(path)){
   if(eq(path,picked))throw new IOException("候选素材本身不能作为历史参照。");
   var inf=new FileInfo(path);files.Add(new(inf.Name,path,null,inf.Length,inf.LastWriteTimeUtc,null));
  }else if(eq(Path.GetExtension(path),".zip")){
   Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
   using var archive=ZipFile.Open(path,ZipArchiveMode.Read,Encoding.GetEncoding(936));
   long total=0;
   foreach(var member in archive.Entries.Where(a=>IsAudio(a.Name))){
    ct.ThrowIfCancellationRequested();
    if(member.Length<=0||member.Length>96L<<20||files.Count>=500||(total+=member.Length)>256L<<20)throw new IOException("压缩包过大，请改选历史导出目录。");
    var bytes=new byte[member.Length];
    using var stream=member.Open();stream.ReadExactly(bytes);
    files.Add(new(member.Name,path,member.FullName,bytes.Length,File.GetLastWriteTimeUtc(path),bytes));
   }
  }
  if(files.Count==0||files.Count>500)throw new IOException("请选择含 1 至 500 份本地音频的参照文件或文件夹。");
  return files;
 }
 static string FFmpeg(){
  foreach(var dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(';').Prepend(Path.Combine(root,"Tools"))){
   if(!LocalPath(dir))continue;
   var path=Path.Combine(dir,"ffmpeg.exe");if(File.Exists(path))return path;
  }
  throw new IOException("对齐检测需要本机 FFmpeg。请将 ffmpeg.exe 放入书房的 Tools 文件夹或加入 PATH。");
 }
 // Decode only a whitelisted audio format from stdin. Neither a ZIP path nor a project string becomes a command line.
 static async Task<float[]> ReadPcm(ReferenceSound sound,int limit,CancellationToken ct){
  using var input=sound.Content==null?(Stream)File.OpenRead(sound.File):new MemoryStream(sound.Content,false);
  string fmt=Path.GetExtension(sound.Label).TrimStart('.').ToLowerInvariant();
  if(fmt is not ("wav" or "mp3" or "flac"))throw new IOException("只支持 WAV、MP3、FLAC。");
  int skip=0;
  if(fmt=="mp3"){
   byte[] tag=new byte[Math.Min(input.Length,10)];input.ReadExactly(tag);
   int offset=tag.Length==10&&tag.AsSpan(0,3).SequenceEqual("ID3"u8)?10+((tag[6]&127)<<21)+((tag[7]&127)<<14)+((tag[8]&127)<<7)+(tag[9]&127):0;
   if(offset>=input.Length)throw new InvalidDataException("MP3 标签无效。");
   input.Position=offset;byte[] header=new byte[Math.Min(160,input.Length-offset)];input.ReadExactly(header);
   // Untagged layer III streams retain encoder + decoder priming in FFmpeg. REAPER trims this at import.
   if(header.Length>4&&header.AsSpan().IndexOf("Xing"u8)<0&&header.AsSpan().IndexOf("Info"u8)<0){
    int sr=new[]{44100,48000,32000,44100}[(header[2]>>2)&3];
    skip=(int)Math.Round(1105d*Hz/sr);
   }
   input.Position=0;
  }
  using var process=new Process{StartInfo=new(FFmpeg(),$"-nostdin -v error -protocol_whitelist pipe -f {fmt} -i pipe:0 -map 0:a:0 -vn -ac 1 -ar {Hz} -t {limit+1} -f f32le pipe:1"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true}};
  process.Start();
  using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
  timeout.CancelAfter(TimeSpan.FromSeconds(60));
  using var stop=timeout.Token.Register(()=>{try{if(!process.HasExited)process.Kill();}catch{}});
  var err=process.StandardError.ReadToEndAsync();
  async Task PumpInput(){
   try{await input.CopyToAsync(process.StandardInput.BaseStream,timeout.Token);}
   catch(IOException){}finally{process.StandardInput.Close();}
  }
  using var buffer=new MemoryStream();
  await Task.WhenAll(PumpInput(),process.StandardOutput.BaseStream.CopyToAsync(buffer,timeout.Token),process.WaitForExitAsync(timeout.Token)).ConfigureAwait(false);
  ct.ThrowIfCancellationRequested();
  var error=(await err).Trim();
  if(process.ExitCode!=0||buffer.Length<=(skip+50)*4||buffer.Length/4>limit*Hz)
   throw new IOException("无法解码或超过时长上限 · "+sound.Label+" "+error[..Math.Min(error.Length,90)]);
  var audio=new float[buffer.Length/4-skip];Buffer.BlockCopy(buffer.GetBuffer(),skip*4,audio,0,audio.Length*4);
  return audio;
 }
}
