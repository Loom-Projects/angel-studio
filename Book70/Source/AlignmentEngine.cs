using System.IO;
using System.Globalization;
using System.Text;
using System.Diagnostics;

namespace Angel;
public partial class Study {
 static int At(double seconds)=>(int)Math.Round(seconds*Hz);
 static double Energy(float[] pcm,int begin,int end){
  double sum=0;int n=Math.Max(1,end-begin);
  for(int i=Math.Max(0,begin);i<Math.Min(end,pcm.Length);i++)sum+=(double)pcm[i]*pcm[i];
  return Math.Sqrt(sum/n);
 }
 static double[] Envelope(float[] samples,double origin,double rate,int count,int step=441){
  var result=new double[count];
  for(int j=0;j<count;j++)result[j]=Energy(samples,(int)Math.Round(origin*Hz+j*step*rate),(int)Math.Round(origin*Hz+(j+1)*step*rate));
  return result;
 }
 static double Correlation(double[] r,double[] s,int a,int b,int offset){
  double x=0,y=0,xx=0,yy=0,xy=0;int n=b-a;
  for(int i=a;i<b;i++){
   double v=r[i],w=i+offset<0||i+offset>=s.Length?0:s[i+offset];
   x+=v;y+=w;xx+=v*v;yy+=w*w;xy+=v*w;
  }
  return (n*xy-x*y)/Math.Sqrt(Math.Max(1e-25,(n*xx-x*x)*(n*yy-y*y)));
 }
 // Match independent start/end anchors. Never extrapolate a shift from silence or a repeated equal-strength passage.
 static (int Index,double Score,double Margin) FindLag(double[] reference,double[] search,int a,int b,int zero,CancellationToken ct){
  int low=Math.Max(-a,zero-3000),high=Math.Min(search.Length-b,zero+3000);
  int best=zero;double top=-2,next=-2;
  var scores=new List<(int,double)>();
  for(int k=low;k<=high;k++){
   if((k&127)==0)ct.ThrowIfCancellationRequested();
   double score=Correlation(reference,search,a,b,k);
   if(score>top){best=k;top=score;}
   scores.Add((k,score));
  }
  foreach(var (k,score) in scores)if(Math.Abs(k-best)>9)next=Math.Max(next,score);
  return(best,top,top-next);
 }
 static (double Shift,double Score) Refine(float[] source,float[] reference,ClipInfo clip,int start,int stop,double estimate,CancellationToken ct){
  int a=start*441,b=Math.Min(stop*441,reference.Length);
  int origin=At(clip.Offset+(clip.Region.Start-clip.Position)*clip.Rate);
  // At native speed, the phase correlation locates the exact source sample.
  if(Math.Abs(clip.Rate-1)<1e-9){
   int block=Math.Min(b-a,Hz);int pos=a;double strength=-1;
   for(int j=a;j+block<=b;j+=Hz/4){double p=Energy(reference,j,j+block);if(p>strength){strength=p;pos=j;}}
   int sample=At(estimate);double best=-1;
   for(int lag=At(estimate)-420;lag<=At(estimate)+420;lag++){
    if((lag&63)==0)ct.ThrowIfCancellationRequested();
    if(pos+origin+lag<0||pos+origin+lag+block>source.Length)continue;
    double sx=0,sy=0,sxy=0;
    for(int i=pos;i<pos+block;i+=19){double x=source[i+origin+lag],y=reference[i];sx+=x*x;sy+=y*y;sxy+=x*y;}
    double q=sxy/Math.Sqrt(sx*sy+1e-28);
    if(q>best){best=q;sample=lag;}
   }
   return ((double)sample/Hz,best);
  }
  // Phase changes under pitch-preserving stretch. Refine with 5 ms energy windows, retaining the project's rate.
  double highest=-1;double shift=estimate;
  int n=(b-a)/221;
  var basis=Envelope(reference,a/(double)Hz,1,n,221);
  for(int j=-20;j<=20;j++){
   ct.ThrowIfCancellationRequested();
   double delta=estimate+j*.0005;
   var test=Envelope(source,origin/(double)Hz+(a/(double)Hz+delta)*clip.Rate,clip.Rate,n,221);
   double value=Correlation(basis,test,0,n,0);
   if(value>highest){highest=value;shift=delta;}
  }
  if(a==0&&Math.Abs(clip.Position-clip.Region.Start)<1d/Hz&&Math.Abs(shift)>.02&&Energy(reference,0,441)>.0001){
   // Anchor a non-silent attack against its first 10 ms, before the stretch has materially changed the phase.
   int center=origin+At(shift*clip.Rate);
   double top=.975;
   for(int j=Math.Max(0,center-400);j<=Math.Min(source.Length-441,center+400);j++){
    double x=0,y=0,xy=0;
    for(int i=0;i<441;i++){
     double u=source[j+i],v=reference[i];x+=u*u;y+=v*v;xy+=u*v;
    }
    double q=xy/Math.Sqrt(x*y+1e-25);
    if(q>top){top=q;shift=(j-origin)/(Hz*clip.Rate);}
   }
  }
  return(shift,highest);
 }
 static double[] PreviewEnergy(float[] source,ClipInfo clip,double off,double cut,double second,int n){
  var data=new double[n];double dt=(clip.Region.End-clip.Region.Start)/n;
  for(int i=0;i<n;i++){
   double t=clip.Region.Start+i*dt-clip.Position;
   if(t<0||t>=clip.Length)continue;
   var x=At((cut>0&&t>=cut?second:off)+t*clip.Rate);
   data[i]=Energy(source,x,x+Math.Max(1,At(dt*clip.Rate)));
  }
  return data;
 }
 static Timing CompareClip(ClipInfo c,float[] src,ReferenceSound file,float[] reference,CancellationToken ct){
  var t=new Timing{Clip=c,Source=file with{Content=null},First=c.Offset,Next=c.Offset};
  double duration=c.Region.End-c.Region.Start;
  int n=(int)Math.Floor(duration*100);
  if(n<130||Math.Abs(reference.Length/(double)Hz-duration)>.16){t.Reason="导出时长与区域不一致";return t;}
  var r=Envelope(reference,0,1,n);
  var original=PreviewEnergy(src,c,c.Offset,0,0,n);
  t.Peaks=[original,r,original];
  t.Before=Correlation(r,original,0,n,0);
  Timing Fail(string why){t.Reason=why;return t;}
  if(!double.IsFinite(t.Before)||r.Max()<.00001||r.Count(v=>v>r.Max()*.06)<45)return Fail("有效声音太少");
  int zero=3000;
  double start=c.Offset+(c.Region.Start-c.Position-zero*.01)*c.Rate;
  var search=Envelope(src,start,c.Rate,2*zero+n);
  int edge=Math.Clamp(n/4,60,450);
  int a=Math.Clamp((int)Math.Ceiling((c.Position-c.Region.Start)*100),0,80);
  int b=Math.Min(n,(int)Math.Floor((c.Position+c.Length-c.Region.Start)*100));
  if(b-a<120)return Fail("可用时长不足");
  edge=Math.Min(edge,(b-a)/2);
  var left=FindLag(r,search,a,a+edge,zero,ct);
  var right=FindLag(r,search,b-edge,b,zero,ct);
  if(left.Score<.66||right.Score<.66||left.Margin<.035||right.Margin<.035)return Fail("声音不一致或有多个相似位置");
  bool split=Math.Abs(left.Index-right.Index)>4;
  var first=Refine(src,reference,c,a,a+edge,(left.Index-zero)*.01,ct);
  var last=split?Refine(src,reference,c,b-edge,b,(right.Index-zero)*.01,ct):first;
  if(first.Score<.64||last.Score<.64)return Fail("波形匹配度不足");
  double delta=first.Shift,other=last.Shift;
  if(!split&&t.Before>.93&&Math.Abs(delta)<.009)delta=other=0;
  if(Math.Abs(delta)<.0001)delta=0;
  if(Math.Abs(other)<.0001)other=0;
  double adjust(double d)=>At(c.Offset+d*c.Rate)/(double)Hz;
  t.First=delta==0?c.Offset:adjust(delta);
  t.Next=other==0?c.Offset:adjust(other);
  if(split){
   var one=PreviewEnergy(src,c,t.First,0,0,n);var two=PreviewEnergy(src,c,t.Next,0,0,n);
   double norm=Math.Sqrt(r.Sum(v=>v*v)/(one.Take(a+edge).Sum(v=>v*v)+two.Skip(b-edge).Sum(v=>v*v)+1e-16)*
       ((double)(2*edge)/n));
   double error=0;double low=double.MaxValue;int best=0;double level=r.Max();
   double Sq(double x)=>x*x;
   for(int i=a;i<b;i++){
    if(i>a+edge/2&&i<b-edge/2){
     double quiet=(one[i-1]+one[i]+two[i]+two[i-1])*norm/4;
     double cost=error+Sq(quiet)*1.8;
     if(cost<low){low=cost;best=i;}
    }
    error+=Sq(r[i]-norm*one[i])-Sq(r[i]-norm*two[i]);
   }
   if(best==0||one[best-1]*norm>level*.24||two[best]*norm>level*.24)return Fail("未找到安全的低音量衔接点");
   t.Cut=At(c.Region.Start-c.Position+best*.01)/(double)Hz;
   if(t.Cut<.15||t.Cut>c.Length-.15)return Fail("剪辑点太接近边缘");
  }
  if(t.First<0||t.First+(split?t.Cut:c.Length)*c.Rate>src.Length/(double)Hz+.0001||
      split&&(t.Next+t.Cut*c.Rate<0||t.Next+c.Length*c.Rate>src.Length/(double)Hz+.0001))return Fail("校准后会超出素材长度");
  var corrected=PreviewEnergy(src,c,t.First,t.Cut,t.Next,n);
  t.Peaks[2]=corrected;t.After=Correlation(r,corrected,0,n,0);
  t.Changed=split||delta!=0;
  if(!double.IsFinite(t.After)||t.After<.87||t.Changed&&t.After<t.Before+.018)return Fail("提升不足或含更多剪辑点");
  for(int j=a;j+100<=b;j+=75){
   double ratio=Correlation(r,corrected,j,j+100,0);
   if(ratio<.50&&r.Skip(j).Take(100).Max()>r.Max()*.22)return Fail("局部仍然不吻合，需手动检查");
  }
  if(!c.Replace&&t.Changed)return Fail("已在线片段有差异，仅作提示");
  t.Valid=true;return t;
 }
 static async Task<Alignment> DetectAsync(Loss loss,MatchFile candidate,string path,CancellationToken ct,Action<string> progress){
  var choice=CheckChoice(loss,candidate,ct);
  var model=new Alignment{Choice=choice,ProjectHash=Fingerprint(loss.Item.FileName,ct),ReferencePath=path};
  if(new FileInfo(loss.Item.FileName).Length>64L<<20)throw new IOException("本次校准仅处理 64 MB 内的工程。");
  var scan=await Scan(loss.Item.FileName,ct);
  if(!scan.Ok||scan.Stamp!=loss.Scan.Stamp||!scan.References.SequenceEqual(loss.Scan.References))throw new IOException("工程已变化，请重新检查。");
  var clips=ReadClips(File.ReadAllLines(loss.Item.FileName,new UTF8Encoding(false,true)),choice);
  if(path==""||!File.Exists(path)&&!Directory.Exists(path))throw new IOException("未找到历史导出。请选择参照文件夹、ZIP 或音频。");
  if(File.Exists(path))model.Digests[path]=Fingerprint(path,ct);
  var files=ListReferences(path,candidate.FileName,ct);
  var audio=await ReadPcm(new(candidate.Title,candidate.FileName,null,candidate.Size,candidate.Stamp,null),1800,ct);
  var lengths=new Dictionary<ReferenceSound,double>();var taken=new HashSet<ReferenceSound>();
  int index=0;
  foreach(var clip in clips.OrderByDescending(c=>c.Replace)){
   ct.ThrowIfCancellationRequested();
   progress($"{loss.Title}    ·    {++index} / {clips.Count}    {clip.Region.Name}");
   var timing=new Timing{Clip=clip,Reason=clip.Unsafe!=""?clip.Unsafe:"没有匹配的历史导出"};
   if(clip.Unsafe==""){
    double span=clip.Region.End-clip.Region.Start;
    int Score(ReferenceSound f){
     string label=Path.GetFileNameWithoutExtension(f.Label);
     if(eq(label,clip.Region.Name))return 100;
     string num=System.Text.RegularExpressions.Regex.Match(clip.Region.Name,@"\d+$").Value;
     return num.Length>=2&&label.Contains(num)?40:label.StartsWith(clip.Region.Index.ToString("00"))?20:0;
    }
    var options=files.Where(f=>!taken.Contains(f)&&(!lengths.TryGetValue(f,out var d)||Math.Abs(d-span)<.16)).OrderByDescending(Score).ThenBy(f=>Math.Abs(f.Size/16000d-span)).Take(32);
    foreach(var f in options.ToArray()){
     ct.ThrowIfCancellationRequested();
     if(f.Member==null)CheckLocal(f.File);
     float[] data;
     try{data=await ReadPcm(f,302,ct);}catch(IOException){lengths[f]=-1;continue;}
     lengths[f]=data.Length/(double)Hz;
     if(Math.Abs(lengths[f]-span)>.16)continue;
     var trial=CompareClip(clip,audio,f,data,ct);
     if(timing.Source==null||trial.Valid||trial.After>timing.After)timing=trial;
     if(trial.Valid){
      taken.Add(f);
      if(f.Member==null)model.Digests[f.File]=Fingerprint(f.File,ct);
      break;
     }
    }
   }
   timing.Project=loss.Title;
   model.Rows.Add(timing);
  }
  model.Rows=model.Rows.OrderBy(t=>t.Clip.Position).ToList();
  return model;
 }
}
