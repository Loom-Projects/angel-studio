// 7.0 多版精听分析内核。只处理显式选择的本地音频，绝不改写源文件、导出起点或批注。
// 同一基准 A 可与 B/C/D 各自配对。只保留低采样率的峰值及能量包络，不在内存中留整份 PCM。
using System.IO;
using NAudio.Wave;
namespace Angel;
public partial class Study {
 const int SpectralHz70=50; // 20 ms 一窗。界面所有锚点和批注时刻均为原文件内秒数。
 sealed record SoundLane70(LabReport60 Report,float[] Peak,float[] Energy){
  public string File=>Report.File;
  public Meter45 Level=>Report.Meter;
  public double Seconds=>Level.Duration;
  public bool Fresh=>Report.IsFresh&&HashState50(File,Report.Digest)=="current";
 }
 static SoundLane70 ReadLane70(string file,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  EnsureLocalReview60(file);
  if(IsOfflinePath50(file))throw new IOException("请使用原版音频，离线试听副本不能作为换版依据。");
  using var guard=File.OpenRead(file);
  using var src=Decode(file);
  if(src.TotalTime.TotalHours>3)throw new IOException("单版最多分析三小时，请先选择短一些的音频。");
  var report=MeasureAudio60(file,ct);
  var input=src.ToSampleProvider();int channels=input.WaveFormat.Channels,rate=input.WaveFormat.SampleRate;
  var peaks=new List<float>();var levels=new List<float>();
  float peak=0;double sum=0;int used=0;long frames=0;
  var block=new float[4096*channels];
  void Finish(){
   // 用对数压缩后的能量变化寻找相似段，静音区不再放大底噪。
   peaks.Add(peak);levels.Add((float)Math.Max(-78,PowerDb45(sum/used)));peak=0;sum=0;used=0;
  }
  for(;;){
   ct.ThrowIfCancellationRequested();
   int n=input.Read(block,0,block.Length);if(n==0)break;
   if(n%channels!=0)throw new IOException("音频未提供完整的声道帧。");
   for(int i=0;i<n;i+=channels){
    for(int j=0;j<channels;j++){
     var sample=block[i+j];peak=Math.Max(peak,Math.Abs(sample));sum+=sample*(double)sample;used++;
    }
    if(++frames*SpectralHz70>=(long)(levels.Count+1)*rate)Finish();
    if(levels.Count>10800*SpectralHz70)throw new IOException("解码内容超过三小时。");
   }
  }
  if(used!=0)Finish();
  if(!report.IsFresh||levels.Count==0)throw new IOException("读取期间文件发生变化，请重新选择。");
  return new(report,peaks.ToArray(),levels.ToArray());
 }
 sealed record Cue70(double A,double B,double Score=1);
 sealed class Timeline70(SoundLane70 a,SoundLane70 b){
  public readonly SoundLane70 A=a,B=b;
  public readonly List<Cue70> Fixed=[];
  public List<Cue70> Proposed=[];
  public bool Align=true;
  public bool Silent=>A.Level.Peak<=-199||B.Level.Peak<=-199;
  public double Lead=>Silent?0:B.Level.Head-A.Level.Head;
  // 只采用用户确认的锚点。区间内线性插值；首尾之外沿用最近的局部偏移，
  // 不能把整曲按时长比强行拉伸。越界不截到首尾，交由界面明确标出未覆盖区。
  public double Map(double time){
   if(Fixed.Count==0)return time+(Align?Lead:0);
   var previous=Fixed[0];
   if(time<=previous.A)return previous.B+(time-previous.A);
   // 媒体最长三小时，四版重绘会多次计算映射。固定锚点已按 A 排序，
   // 二分定位区间避免为每个 20 ms 时间片建立 LINQ 迭代器并遍历整条曲线。
   int lo=1,hi=Fixed.Count;
   while(lo<hi){
    int mid=(lo+hi)/2;
    if(time>Fixed[mid].A)lo=mid+1;else hi=mid;
   }
   previous=Fixed[lo-1];
   if(lo==Fixed.Count)return previous.B+(time-previous.A);
   var next=Fixed[lo];
   return previous.B+(next.B-previous.B)*(time-previous.A)/(next.A-previous.A);
  }
  public bool Covered(double time)=>time>=0&&time<A.Seconds&&Map(time)>=0&&Map(time)<B.Seconds;
  public bool Accept(Cue70 cue){
   if(Fixed.Count>=512||!double.IsFinite(cue.A+cue.B)||cue.A<0||cue.B<0||cue.A>=A.Seconds||cue.B>=B.Seconds)return false;
   // 防止同一时刻多义映射和逆向跨段。被重排的段落须分次复核，不能整批套给新版。
   if(Fixed.Any(c=>(cue.A-c.A)*(cue.B-c.B)<=0||Math.Abs(cue.A-c.A)<.001||Math.Abs(cue.B-c.B)<.001))return false;
   Fixed.Add(cue);Fixed.Sort((x,y)=>x.A.CompareTo(y.A));Proposed.Remove(cue);return true;
  }
  // 复听只在点击点附近采用固定偏移，保持原始速度和音高。播放器不模拟变速或重排音频。
  public (double from,double to,double shift) Window(double at,double radius){
   if(!Covered(at)||!double.IsFinite(radius)||radius<=0)throw new IOException("请选择两版都有内容的位置。");
   var shift=Map(at)-at;
   var left=Math.Max(Math.Max(0,-shift),at-radius);
   var right=Math.Min(Math.Min(A.Seconds,B.Seconds-shift),at+radius);
   if(right-left<.1)throw new IOException("两版可复听的交集不足 0.1 秒。");
   return (left,right,shift);
  }
 }
 // 利用局部动态而非音量绝对值匹配结构。用第二高的远端峰排除重复鼓点和副歌；
 // 低方差、静音、重复形状只给手动校对入口。得分不是声音内容相同的概率。
 static List<Cue70> Suggest70(Timeline70 pair,CancellationToken ct){
  var a=pair.A.Energy;var b=pair.B.Energy;
  const int hz=SpectralHz70,half=hz,window=2*half,reach=60*hz;
  List<Cue70> picks=[];
  int step=Math.Max(2*hz,a.Length/24);
  for(int m=half;m+half<=a.Length;m+=step){
   ct.ThrowIfCancellationRequested();
   double sx=0,ssx=0;
   for(int k=-half;k<half;k++){double x=a[m+k];sx+=x;ssx+=x*x;}
   var vx=ssx-sx*sx/window;
   if(vx<window*.75)continue;
   int center=m+(int)Math.Round(pair.Lead*hz);
   int lo=Math.Max(half,center-reach),hi=Math.Min(b.Length-half,center+reach);
   var scores=new List<(double score,int index)>();
   for(int j=lo;j<=hi;j++){
    double sy=0,ssy=0,cross=0;
    for(int k=-half;k<half;k++){
     double y=b[j+k];sy+=y;ssy+=y*y;cross+=y*a[m+k];
    }
    double vy=ssy-sy*sy/window;if(vy<window*.75)continue;
    scores.Add(((cross-sx*sy/window)/Math.Sqrt(vx*vy),j));
   }
   if(scores.Count==0)continue;
   var hit=scores.MaxBy(t=>t.score);
   if(hit.score<.78||scores.Any(t=>Math.Abs(t.index-hit.index)>hz/3&&t.score>hit.score-.055))continue;
   picks.Add(new(m/(double)hz,hit.index/(double)hz,Math.Min(1,hit.score)));
  }
  return picks;
 }
 // 每 200 ms 比较映射前后的能量差，忽略整体母带响度差异。它提示该复听哪里，
 // 不推断修改了哪件乐器。更细的样本残差仍可在原留声室的「定位变化」复核。
 static List<(double From,double To,double Contrast)> Regions70(Timeline70 pair){
  var a=pair.A.Energy;var b=pair.B.Energy;
  double gain=pair.A.Level.Rms<-199||pair.B.Level.Rms<-199?0:Math.Clamp(pair.B.Level.Rms-pair.A.Level.Rms,-12,12);
  List<(double From,double To,double Contrast)> spans=[];
  for(int n=0;n<a.Length;n+=10){
   double t=n/(double)SpectralHz70,sum=0;int count=0;
   for(int i=n;i<Math.Min(n+10,a.Length);i++){
    int j=(int)Math.Round(pair.Map(i/(double)SpectralHz70)*SpectralHz70);
    if(j<0||j>=b.Length||Math.Max(a[i],b[j])<-58)continue;
    sum+=Math.Abs(a[i]+gain-b[j]);count++;
   }
   if(count<3||sum/count<4)continue;
   double end=Math.Min(t+.2,pair.A.Seconds),peak=sum/count;
   if(spans.Count!=0&&spans[^1].To+.21>=t){
    var last=spans[^1];spans[^1]=(last.From,end,Math.Max(last.Contrast,peak));
   }else spans.Add((t,end,peak));
  }
  return spans;
 }
}
