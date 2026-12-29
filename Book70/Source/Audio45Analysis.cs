// 4.2 审听算法。入口 Analyse45 在工作线程顺序解码本地文件，不打开输出设备。
// 立体声或单声道的 BS.1770 K 加权、EBU Tech 3342 的 LRA 与 4 倍插值峰值均使用真实样本。
// 所有电平以解码后 1.0 为满幅；内部 -200 作为无有效量测的哨兵，不向用户显示虚假静音 LUFS。
using System.IO;
using System.Numerics;
using NAudio.Dsp;
using NAudio.Wave;
using Bin=NAudio.Dsp.Complex;
namespace Angel;
public partial class Study {
 sealed class Meter45 {
  public int Revision {get;set;}=3;
  public string Stamp {get;set;}
  public int Rate {get;set;}
  public int Channels {get;set;}
  public double Duration {get;set;}
  public double Integrated {get;set;}=-200;
  public double Range {get;set;}=-200;
  public double Rms {get;set;}=-200;
  public double Peak {get;set;}=-200;
  public double TruePeak {get;set;}=-200;
  public double Correlation {get;set;}=-200;
  public double Head {get;set;}
  public double Tail {get;set;}
  public long Clips {get;set;}
  public double[] Short {get;set;}=[];
  public double[] Spectrum {get;set;}=[];
  public double ShortAt(double time)=>time<3||Short.Length==0?-200:Short[Math.Clamp((int)Math.Floor((time-3)*10),0,Short.Length-1)];
 }
 // 系数按实际采样率换算。高通保留 BS.1770 的固定分子，不能像普通二阶高通一样对它二次归一化。
 sealed class Weight45 {
  double x1,x2;
  readonly double b0,b1,b2,a1,a2;
  public Weight45(int rate,bool shelf){
   double f=shelf?1681.974450955533:38.13547087602444;
   double q=shelf?.7071752369554196:.5003270373238773;
   double k=Math.Tan(Math.PI*f/rate);
   double den=1+k/q+k*k;
   double high=Math.Pow(10,3.999843853973347/20);
   double mid=Math.Pow(high,.4996667741545416);
   a1=2*(k*k-1)/den;a2=(1-k/q+k*k)/den;
   b0=shelf?(high+mid*k/q+k*k)/den:1;
   b1=shelf?2*(k*k-high)/den:-2;
   b2=shelf?(high-mid*k/q+k*k)/den:1;
  }
  public double Next(double x){
   double y=b0*x+x1;
   x1=b1*x-a1*y+x2;x2=b2*x-a2*y;return y;
  }
 }
 // BS.1770 附录 2 的四倍过采样原则。全带宽噪声对短 FIR 很敏感，12 抽头/相的示例与
 // 对照工具约差 0.7 dB，改用 32 抽头/相、β=9 的 Kaiser 窗 sinc，在独立夹具上交叉核对。
 // Vector4 每次算四相。延迟线双写避免反复取模，每声道最后补零排空滤波尾巴。
 sealed class Channel45(int rate){
  const int Taps=32;
  static readonly Vector4[] fir=BuildFir();
  static double I0(double x){
   // 修正贝塞尔函数的幂级数。只在生成一次滤波系数时调用，输入范围 0..9。
   double term=1,sum=1;
   for(int k=1;k<40;k++){
    term*=x*x/(4*k*k);sum+=term;
    if(term<sum*1e-16)break;
   }
   return sum;
  }
  static Vector4[] BuildFir(){
   var taps=new Vector4[Taps];
   for(int phase=0;phase<4;phase++){
    var coefficients=new double[Taps];
    for(int i=0;i<Taps;i++){
     double x=i+1-Taps*.5-phase*.25;
     double u=x/(Taps*.5);
     double sinc=x==0?1:Math.Sin(Math.PI*x)/(Math.PI*x);
     coefficients[i]=sinc*I0(9*Math.Sqrt(Math.Max(0,1-u*u)))/I0(9);
    }
    // 每相单独归一化直流增益，避免常量信号在不同相位产生虚假峰值。
    double sum=coefficients.Sum();
    for(int i=0;i<Taps;i++)taps[i][phase]=(float)(coefficients[i]/sum);
   }
   return taps;
  }
  readonly Weight45 shelf=new(rate,true),rlb=new(rate,false);
  readonly float[] line=new float[Taps*2];
  int head;
  Vector4 maxima;
  public double Sum,SamplePeak;
  public double Add(float x){
   Sum+=(double)x*x;SamplePeak=Math.Max(SamplePeak,Math.Abs(x));
   Interpolate(x);
   double weighted=rlb.Next(shelf.Next(x));return weighted*weighted;
  }
  void Interpolate(float x){
   if(--head<0)head=Taps-1;
   line[head]=line[head+Taps]=x;
   Vector4 v=default;
   for(int i=0;i<Taps;i++)v+=fir[i]*line[head+i];
   maxima=Vector4.Max(maxima,Vector4.Abs(v));
  }
  public double End(){
   for(int i=0;i<Taps-1;i++)Interpolate(0);
   return Math.Max(SamplePeak,Math.Max(Math.Max(maxima.X,maxima.Y),Math.Max(maxima.Z,maxima.W)));
  }
 }
 // Hann 窗 FFT 累加能量后再换算 dB。左右声道分别分析，反相素材也不会在频谱里消失。
 // 完整审听报告可复用已有 FFT 的频带能量和音高分布。普通试听缓存不做速度、调性分析。
 sealed class Spectrum45(int rate,int channels,Probe60 probe){
  const int N=16384,Bands=48;
  readonly Bin[][] frames=[new Bin[N],new Bin[N]];
  readonly double[] bins=new double[Bands];
  static readonly float[] window=Enumerable.Range(0,N).Select(i=>(float)(.5-.5*Math.Cos(2*Math.PI*i/N))).ToArray();
  int cursor,windows;
  public void Push(float left,float right){
   frames[0][cursor]=new Bin{X=left*window[cursor]};
   if(channels==2)frames[1][cursor]=new Bin{X=right*window[cursor]};
   if(++cursor==N)Commit();
  }
  void Commit(){
   for(int c=0;c<channels;c++){
    var fft=frames[c];Array.Clear(fft,cursor,N-cursor);
    FastFourierTransform.FFT(true,14,fft);
    for(int i=1;i<N/2;i++){
     double hz=(double)i*rate/N;
     if(hz<20||hz>20000)continue;
     int index=Math.Clamp((int)(Math.Log10(hz/20)*Bands/3),0,Bands-1);
     double power=fft[i].X*fft[i].X+fft[i].Y*fft[i].Y;
     bins[index]+=power;
     if(probe!=null&&hz is >=80 and <=3500)probe.Pitch(hz,power);
    }
    windows++;
   }
   cursor=0;
  }
  public double[] End(){
   if(cursor>0)Commit();
   return bins.Select(e=>PowerDb45(e*2/.375/Math.Max(1,windows))).ToArray();
  }
 }
 static double PowerDb45(double energy)=>energy>1e-20?10*Math.Log10(energy):-200;
 static double Lufs45(double e)=>e<=1e-20?-200:-.691+PowerDb45(e);
 static double[] Gate45(List<double> energies,int relative){
  // 两次门限都在能量域计算。先去掉 -70 LUFS 以下的长静音，再根据剩余块的平均能量做相对门控。
  var valid=energies.Where(e=>Lufs45(e)>-70).ToArray();
  if(valid.Length==0)return [];
  double floor=valid.Average()*Math.Pow(10,relative/10d);
  return valid.Where(e=>e>floor).ToArray();
 }
 static Meter45 Analyse45(string path,string stamp,CancellationToken ct,Probe60 probe=null){
  ct.ThrowIfCancellationRequested();
  if(string.IsNullOrEmpty(stamp)||PrintStamp(path)!=stamp)throw new IOException("版本已变化，请重新加载。");
  using var source=Decode(path);
  var samples=source.ToSampleProvider();
  int rate=samples.WaveFormat.SampleRate,channels=samples.WaveFormat.Channels;
  if(channels is not (1 or 2)||rate is <8000 or >384000)throw new InvalidDataException("支持 8 至 384 kHz 的单声道或立体声文件。");
  var report=new Meter45{Stamp=stamp,Rate=rate,Channels=channels};
  // 有符号 PCM 的最大正码少一位最低有效位。例如 16 bit 的 +32767 解码后小于 1.0。
  // 浮点文件则以实际 ±1.0 为满幅。这里统计风险帧，不能由单个满幅样本断言信号已被削波。
  double ceiling=source.WaveFormat.Encoding==WaveFormatEncoding.Pcm?1-Math.Pow(2,1-source.WaveFormat.BitsPerSample):1;
  var left=new Channel45(rate);var right=new Channel45(rate);var fft=new Spectrum45(rate,channels,probe);
  probe?.Prepare(rate);
  var blocks=new Queue<(double power,int frames)>();
  var integrated=new List<double>();var shorts=new List<double>();
  double cross=0,slicePower=0;long first=-1,last=-1,count=0;int slice=1,used=0;
  var buffer=new float[4096*channels];int n;
  while((n=samples.Read(buffer,0,buffer.Length))>0){
   ct.ThrowIfCancellationRequested();
   for(int i=0;i+channels<=n;i+=channels){
    float l=buffer[i],r=channels==2?buffer[i+1]:0;
    if(!float.IsFinite(l)||!float.IsFinite(r))throw new InvalidDataException("文件含无效样本。");
    double magnitude=Math.Max(Math.Abs(l),Math.Abs(r));
    if(magnitude>=.001){if(first<0)first=count;last=count;}
    if(magnitude>=ceiling)report.Clips++;
    probe?.Push(l,r,count);
    slicePower+=left.Add(l);if(channels==2)slicePower+=right.Add(r);
    cross+=(double)l*r;fft.Push(l,r);count++;used++;
    // 用整数比较绝对帧位置，11025 Hz 等采样率每块不恰好是整数帧时也不会逐块漂移。
    if(count*10<(long)slice*rate)continue;
    blocks.Enqueue((slicePower,used));slicePower=0;used=0;slice++;
    if(blocks.Count>30)blocks.Dequeue();
    if(blocks.Count>=4){
     var tail=blocks.TakeLast(4).ToArray();
     integrated.Add(tail.Sum(v=>v.power)/tail.Sum(v=>v.frames));
    }
    if(blocks.Count==30)shorts.Add(blocks.Sum(v=>v.power)/blocks.Sum(v=>v.frames));
   }
  }
  if(count==0||PrintStamp(path)!=stamp)throw new IOException("文件为空或测量期间被替换，请重新加载。");
  report.Duration=count/(double)rate;report.Head=(first<0?count:first)/(double)rate;
  report.Tail=(count-last-1)/(double)rate;
  report.Rms=PowerDb45((left.Sum+right.Sum)/(count*channels));
  probe?.Finish(left.Sum,right.Sum,count);
  report.Peak=PowerDb45(Math.Pow(Math.Max(left.SamplePeak,right.SamplePeak),2));
  report.TruePeak=PowerDb45(Math.Pow(Math.Max(left.End(),right.End()),2));
  if(channels==2&&left.Sum>1e-18&&right.Sum>1e-18)
   report.Correlation=Math.Clamp(cross/Math.Sqrt(left.Sum*right.Sum),-1,1);
  var gate=Gate45(integrated,-10);if(gate.Length>0)report.Integrated=Lufs45(gate.Average());
  report.Short=shorts.Select(Lufs45).ToArray();
  var range=Gate45(shorts,-20);Array.Sort(range);
  if(range.Length>=2)report.Range=Lufs45(range[(int)Math.Round((range.Length-1)*.95)])-Lufs45(range[(int)Math.Round((range.Length-1)*.10)]);
  report.Spectrum=fft.End();
  return report;
 }
}
