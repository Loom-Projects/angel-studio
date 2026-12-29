// 专业审听入口 MeasureAudio60。共享已有 LUFS、4 倍真峰、首尾静音、满幅帧和 48 段 FFT；
// 额外分析仅随显式报告执行。文件保持只读，不播放、不保存解码数据或重新签署定稿。
using System.IO;
namespace Angel;
public partial class Study {
 sealed class Probe60 {
  const int Hz=200,MaxTicks=Hz*180;
  // 分析前 180 秒的振幅起音，以免长节目保存整份包络。整曲电平、声道及频谱不受此限制。
  readonly List<double> envelope=[];
  readonly double[] chroma=new double[12];
  double[] tail;
  double power;
  int rate,used,tailIndex;
  long frames;
  public double L,R,LastRms;
  public void Prepare(int sampleRate){rate=sampleRate;tail=new double[Math.Max(1,rate/100)];}
  public void Push(float l,float r,long at){
   double e=(double)l*l+(double)r*r;
   tail[tailIndex]=e;tailIndex=(tailIndex+1)%tail.Length;frames=at+1;
   if(envelope.Count>=MaxTicks)return;
   power+=e;used++;
   if(frames*Hz<(long)(envelope.Count+1)*rate)return;
   envelope.Add(Math.Sqrt(power/used));used=0;power=0;
  }
  public void Finish(double l,double r,long count){
   L=PowerDb45(l/count);R=PowerDb45(r/count);
   LastRms=PowerDb45(tail.Sum()/Math.Min(tail.Length,count));
  }
  // 用最接近的十二平均律音级累积能量，弱化离音级中心较远的频点。左右声道独立汇总以保留反相内容。
  public void Pitch(double hz,double energy){
   if(frames>180L*rate||energy<1e-12)return;
   double midi=69+12*Math.Log2(hz/440);
   int nearest=(int)Math.Round(midi);
   chroma[nearest%12]+=energy*(1-Math.Abs(midi-nearest));
  }
  public (string Name,double Match) Tonality(){
   // 以大小调音级模板做归一化相关。单音、打击噪声或关系大小调得分几乎重合时保留空值。
   double[] major=[6.35,2.23,3.48,2.33,4.38,4.09,2.52,5.19,2.39,3.66,2.29,2.88];
   double[] minor=[6.33,2.68,3.52,5.38,2.60,3.53,2.54,4.75,3.98,2.69,3.34,3.17];
   string[] labels=["C","C♯","D","E♭","E","F","F♯","G","A♭","A","B♭","B"];
   if(chroma.Max()<1e-6||chroma.Count(e=>e>chroma.Max()*.035)<3)return ("",0);
   double[] signal=chroma.Select(Math.Sqrt).ToArray();
   double mean=signal.Average();double sd=Math.Sqrt(signal.Sum(x=>(x-mean)*(x-mean)));
   if(sd<mean*.65)return ("",0);
   var ranked=new List<(string Name,double Score)>();
   foreach(var mode in new[]{major,minor}){
    double avg=mode.Average(),norm=Math.Sqrt(mode.Sum(x=>(x-avg)*(x-avg)));
    for(int root=0;root<12;root++){
     double sum=0;
     for(int i=0;i<12;i++)sum+=(signal[(root+i)%12]-mean)*(mode[i]-avg);
     ranked.Add((labels[root]+(mode==minor?" 小调":" 大调"),sum/sd/norm));
    }
   }
   var top=ranked.OrderByDescending(t=>t.Score).Take(2).ToArray();
   return top[0].Score>=.58&&top[0].Score-top[1].Score>=.04?top[0]:("",0);
  }
  public (double Bpm,double Match) Tempo(){
   if(envelope.Count<Hz*4||envelope.Max()<.001)return (0,0);
   var onset=new double[envelope.Count];
   double threshold=envelope.Average()*.07;
   // 两个 5ms 时间片的正向差分抑制缓慢的电平爬升。只报告起音重复的速度候选。
   for(int i=2;i<onset.Length;i++)onset[i]=Math.Max(0,envelope[i]-envelope[i-2]-threshold);
   if(onset.Count(x=>x>0)<6)return (0,0);
   double Score(int lag){
    if(lag*2>=onset.Length)return 0;
    double sum=0,x2=0,y2=0;
    for(int i=lag;i<onset.Length;i++){
     double x=onset[i],y=onset[i-lag];
     sum+=x*y;x2+=x*x;y2+=y*y;
    }
    return sum/Math.Sqrt(Math.Max(1e-24,x2*y2));
   }
   // 自相关峰常含倍频和半频，给予 120 附近小幅偏好。界面始终允许手工修正。
   double best=0,result=0,score=0;
   for(int lag=60;lag<=200;lag++){
    double bpm=60d*Hz/lag;
    double raw=Score(lag),weighted=raw*(1-.11*Math.Abs(Math.Log2(bpm/120)));
    if(weighted<=best)continue;
    best=weighted;result=bpm;score=raw;
   }
   return score<.34?(0,0):(Math.Round(result,1),score);
  }
 }
 sealed record LabReport60(string File,string Rev,string Digest,Meter45 Meter,Probe60 Probe,MusicTags60 Tags,
                           double Bpm,double RhythmFit,string Key,double KeyFit){
  public bool IsFresh=>Rev!=""&&Revision50(File)==Rev;
  public string TempoText=>Bpm>0?$"{Bpm:0.#} BPM":"速度待定";
  public string KeyText=>Key!=""?Key:"调性待定";
 }
 static LabReport60 MeasureAudio60(string file,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  if(!Online45(file)||!IsAudio(file))throw new IOException("请选择可用的本地音频。");
  using var locked=File.OpenRead(file);
  string rev=Revision50(file),digest=AudioHash50(file,ct);
  var tags=ReadTags60(locked);
  var probe=new Probe60();var meter=Analyse45(file,PrintStamp(file),ct,probe);
  ct.ThrowIfCancellationRequested();
  var beat=probe.Tempo();var key=probe.Tonality();
  if(rev==""||Revision50(file)!=rev)throw new IOException("测量期间文件发生变化，请重新分析。");
  return new(file,rev,digest,meter,probe,tags,beat.Bpm,beat.Match,key.Name,key.Match);
 }
 static string MeterValue60(double value,string unit="",string mask="0.0")=>value<=-199?"—":value.ToString(mask)+unit;
 static IEnumerable<string> Risks60(LabReport60 source){
  var m=source.Meter;var p=source.Probe;
  if(m.Peak<=-199){yield return "全曲静音，请确认是否导出正确版本。";yield break;}
  if(m.Channels==2){
   if(p.L<=-100||p.R<=-100)yield return (p.L<=-100?"左":"右")+"声道近乎无信号。";
   else if(Math.Abs(p.L-p.R)>=12)yield return "左右电平相差至少 12 dB，请核对声像。";
   if(m.Correlation is >=-1 and <-.1)yield return "立体声相关性为负，请折叠为单声道复听。";
  }
  if(m.Clips>0||m.TruePeak>0)yield return "存在满幅帧或采样间峰值超出 0 dBTP，请留意削波。";
  if(m.Head>=1||m.Tail>=2)yield return "开头静音 ≥ 1 秒或结尾静音 ≥ 2 秒，请检查导出范围。";
  if(m.Tail<.005&&p.LastRms>-48&&m.Duration>.05)yield return "文件结束前 10 ms 仍有明显能量，请复听尾音。";
 }
 static string Changes60(LabReport60 a,LabReport60 b){
  string Delta(double x,double y,string unit)=>Math.Min(x,y)<=-199?"—":(y-x).ToString("+0.00;-0.00;0.00")+unit;
  var x=a.Meter;var y=b.Meter;
  return "B 相对 A     "+Delta(x.Integrated,y.Integrated," LU")+"     "+Delta(x.Duration,y.Duration," s")+"     真峰 "+Delta(x.TruePeak,y.TruePeak," dB");
 }
}
