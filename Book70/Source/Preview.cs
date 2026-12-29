// 档案试听和留声室共用的本地音频解析、峰值缓存及过期检测。
// 缓存只保存缩略波形，没有可播放的录音，损坏或没有写权限时按需重新读取。
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
namespace Angel;
public partial class Study {
 static readonly string[] audioTypes={".wav",".flac",".mp3"};
 static bool IsAudio(string file)=>audioTypes.Any(x=>eq(Path.GetExtension(file),x));
 static string AudioPath(TrackFile x){
  if(x==null)return "";
  if(!string.IsNullOrEmpty(x.Audio))return x.Audio=="!"?"":x.Audio;
  return MixList45(x,false).FirstOrDefault(Online45)??"";
 }
 // 时间戳只能提示“可能过期”。另存版本、还原旧工程均可能改变时间，不能自动解绑。
 static bool ExportStale30(TrackFile item,string audio=null){
  if(item==null)return false;
  try{
   audio??=AudioPath(item);
   return File.Exists(audio)&&File.Exists(item.FileName)&&File.GetLastWriteTimeUtc(item.FileName)>File.GetLastWriteTimeUtc(audio);
  }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
 }
 DispatcherTimer ticker=new(){Interval=TimeSpan.FromMilliseconds(80)};
 WaveStream source;
 WaveOutEvent device;
 VolumeSampleProvider gain;
 CancellationTokenSource waveJob;
 string sound="";
 double duration,position;
 void InitPlayer(){
  ticker.Tick+=(_,_)=>{
   if(source==null||device?.PlaybackState!=PlaybackState.Playing)return;
   position=source.CurrentTime.TotalSeconds;UpdateClock();
  };
 }
 void AudioMenu(object s,RoutedEventArgs e){
  Menu(AudioButton,["审听与版本…","选择音频…","自动选择导出","取消关联"],v=>{
   if(v.StartsWith("审听")){OpenReview45(selected);return;}
   if(v.StartsWith("选择")){
    var dlg=new OpenFileDialog{Title="关联本机试听文件",Filter="音频|*.wav;*.mp3;*.flac",InitialDirectory=selected.Dir};
    if(dlg.ShowDialog(this)==true)SetAudio(dlg.FileName);
   }else SetAudio(v.StartsWith("自动")?"":"!");
  });
 }
 void SetAudio(string file){
  if(selected==null)return;
  if(file!=""&&file!="!"&&!selected.Prints.Any(p=>eq(p,file)))selected.Prints.Insert(0,file);
  selected.Audio=file;Save();LoadAudio(selected);
 }
 static WaveStream Decode(string path){
  if(eq(Path.GetExtension(path),".wav")){
   var wav=new WaveFileReader(path);
   if(wav.WaveFormat.Encoding==WaveFormatEncoding.Pcm||wav.WaveFormat.Encoding==WaveFormatEncoding.IeeeFloat)return wav;
   wav.Dispose();
  }
  return new MediaFoundationReader(path);
 }
 // 每份文件只占 1 个 1.8 KiB 的条目。路径作为文件名摘要，原文不泄露到缓存目录。
 // 数据头含长度、UTC 修改时间、文件系统变更标识和线性 RMS。同尺寸覆盖亦不能复用旧波形。
 const int PeakMagic30=0x41575033,PeakCount30=220;
 static string PeakFile30(string path){
  var key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToUpperInvariant())));
  return Path.Combine(root,"Library","Cache","Peaks",key+".bin");
 }
 static (double,double[]) Waveform(string file,CancellationToken ct){
  var r=PeakData45(file,ct);return(r.duration,r.peaks);
 }
 static (double duration,double[] peaks,double rms) PeakData45(string file,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  var info=new FileInfo(file);
  var size=info.Length;var stamp=info.LastWriteTimeUtc.Ticks;
  string cache=PeakFile30(file),revision=Revision50(file);
  byte[] version=SHA256.HashData(Encoding.UTF8.GetBytes(revision));
  // 峰值数组只读复用，绘制方不得更改。上限和浮点检查避免坏缓存产生非法几何。
  try{
   if(File.Exists(cache)){
    using var input=new BinaryReader(File.Open(cache,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete));
    if(input.BaseStream.Length==68+PeakCount30*8&&input.ReadInt32()==PeakMagic30&&input.ReadInt64()==size&&input.ReadInt64()==stamp&&input.ReadBytes(32).SequenceEqual(version)){
     double seconds=input.ReadDouble(),rms=input.ReadDouble();var peaks=new double[PeakCount30];
     for(int i=0;i<peaks.Length;i++)peaks[i]=input.ReadDouble();
     if(double.IsFinite(rms)&&rms>=0&&double.IsFinite(seconds)&&seconds>0&&peaks.All(p=>double.IsFinite(p)&&p>=0))return(seconds,peaks,rms);
    }
   }
  }catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
  var wave=ReadWave30(file,ct);
  ct.ThrowIfCancellationRequested();info.Refresh();
  // 不能把导出过程中的半截波形写回缓存。只有发布阶段替换，多个窗口同时试听互不干扰。
  if(!info.Exists||size!=info.Length||stamp!=info.LastWriteTimeUtc.Ticks||revision!=Revision50(file))throw new IOException("音频已改变，请重新读取。");
  string temp=cache+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(cache));
   using(var output=new BinaryWriter(File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))){
    output.Write(PeakMagic30);output.Write(size);output.Write(stamp);output.Write(version);output.Write(wave.Item1);output.Write(wave.Item3);
    foreach(double p in wave.Item2)output.Write(p);
   }
   File.Move(temp,cache,true);LimitAudioCache45(cache);
  }catch(Exception e)when(e is IOException or UnauthorizedAccessException){
   try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
  return wave;
 }
 static (double,double[],double) ReadWave30(string file,CancellationToken ct){
  using var reader=Decode(file);var samples=reader.ToSampleProvider();
  double seconds=reader.TotalTime.TotalSeconds;
  if(seconds<=0||!double.IsFinite(seconds))throw new InvalidDataException("音频时长无效。");
  double count=seconds*samples.WaveFormat.SampleRate*samples.WaveFormat.Channels;
  var peaks=new double[PeakCount30];long cursor=0;int n;double energy=0;
  var buf=new float[4096*samples.WaveFormat.Channels];
  while((n=samples.Read(buf,0,buf.Length))>0){
   ct.ThrowIfCancellationRequested();
   for(int i=0;i<n;i++,cursor++){
    int index=Math.Min(peaks.Length-1,(int)(cursor*peaks.Length/count));
    if(float.IsFinite(buf[i])){peaks[index]=Math.Max(peaks[index],Math.Abs(buf[i]));energy+=(double)buf[i]*buf[i];}
   }
  }
  if(cursor==0)throw new InvalidDataException("无可用音频帧。");
  return (seconds,peaks,Math.Sqrt(energy/cursor));
 }
 long request45;
 string loadedStamp45="";
 async void LoadAudio(TrackFile x){
  StopAudio();sound=AudioPath(x);Player.Visibility=Visibility.Collapsed;
  AudioTitle.ToolTip=sound;
  if(!Online45(sound)){AudioTitle.Text=x.Audio=="!"?"试听已停用，可在关联菜单恢复":sound==""?"拖入 WAV、FLAC 或 MP3，也可选择导出文件":"音频离线，请重新关联";return;}
  AudioTitle.Text="正在打开试听…";waveJob=new();var ct=waveJob.Token;
  string file=sound;long request=request45;
  Peaks.Data=Played.Data=null;
  try{
   // 先读头部放开播放按钮，再分析整首。期间用户已经定位时不能被后台结果拉回开头。
   var head=await Task.Run(()=>ReadHead45(file,ct),ct);
   if(ct.IsCancellationRequested||request!=request45)return;
   loadedStamp45=head.revision;duration=head.seconds;position=0;
   Player.Visibility=Visibility.Visible;AudioTitle.Text=Path.GetFileName(file)+"    ·    正在绘制波形";UpdateClock();
   var result=await Task.Run(()=>Waveform(file,ct),ct);
   if(ct.IsCancellationRequested||request!=request45)return;
   if(Revision50(file)!=head.revision)throw new IOException("文件已变化，请重新载入。");
   var bars=result.Item2;double max=Math.Max(.001,bars.Max());
   var drawing=new StreamGeometry();
   using(var c=drawing.Open()){
    for(int i=0;i<bars.Length;i++){
     double h=Math.Max(1,27*Math.Sqrt(bars[i]/max));
     c.BeginFigure(new Point(4*i,28-h),true,true);
     c.LineTo(new Point(4*i+2.6,28-h),false,false);c.LineTo(new Point(4*i+2.6,28+h),false,false);c.LineTo(new Point(4*i,28+h),false,false);
    }
   }
   drawing.Freeze();Peaks.Data=Played.Data=drawing;
   bool stale=ExportStale30(x,file);
   AudioTitle.Text=(stale?"导出可能过期  ·  ":"")+Path.GetFileName(file)+(x.Audio==""?"    ·    自动匹配":"");
   AudioTitle.ToolTip=(stale?"此文件早于工程最近一次修改，请核对导出版本。\n":"")+file;
   Player.Visibility=Visibility.Visible;UpdateClock();
  }catch(Exception ex){if(!ct.IsCancellationRequested&&request==request45){ReleaseDevice();Player.Visibility=Visibility.Collapsed;AudioTitle.Text="无法解码 · "+ex.Message;AudioTitle.ToolTip=ex.Message;}}
 }
 void Loudness(object s,RoutedPropertyChangedEventArgs<double> e){
  if(Volume==null||data.Volume==Volume.Value)return;
  data.Volume=Volume.Value;if(gain!=null)gain.Volume=(float)data.Volume;Save();
 }
 void UpdateClock(){
  Clock.Text=TimeText(position)+" / "+TimeText(duration);
  Played.Clip=new RectangleGeometry(new Rect(0,0,Played.ActualWidth*Math.Clamp(position/Math.Max(.001,duration),0,1),60));
 }
 void Seek(object s,MouseButtonEventArgs e){
  var box=(FrameworkElement)s;
  JumpAudio(Math.Clamp(e.GetPosition(box).X/box.ActualWidth,0,.9999)*duration);
 }
 void JumpAudio(double seconds){
  try{
   position=seconds;
   if(source!=null)source.CurrentTime=TimeSpan.FromSeconds(position);
   UpdateClock();
  }catch(Exception ex){Say("定位失败 · "+ex.Message);}
 }
 void PlayPause(object s,RoutedEventArgs e){
  try{
   if(string.IsNullOrEmpty(loadedStamp45)||loadedStamp45!=Revision50(sound)){ReleaseDevice();Say("音频已变化，请重新载入。");return;}
   if(device==null){
    source=Decode(sound);gain=new VolumeSampleProvider(source.ToSampleProvider()){Volume=(float)data.Volume};
    var output=device=new WaveOutEvent{DesiredLatency=110};
    output.Init(new SampleToWaveProvider16(gain));
    output.PlaybackStopped+=(_,args)=>Dispatcher.BeginInvoke(new Action(()=>{
     if(output!=device)return;
     if(args.Exception!=null)Say("试听中断 · "+args.Exception.Message);
     ReleaseDevice();position=0;UpdateClock();Pose(restPose);
    }));
    if(position>0)source.CurrentTime=TimeSpan.FromSeconds(position);
   }
   if(device.PlaybackState==PlaybackState.Playing){
    device.Pause();ticker.Stop();PlayButton.Content="\uE768";Pose("pause");
   }else{
    if(selected!=null)Log40("试听",selected);
    device.Play();ticker.Start();PlayButton.Content="\uE769";Pose("playing");
   }
  }catch(Exception ex){ReleaseDevice();Say("无法试听 · "+ex.Message);}
 }
 void ReleaseDevice(){
  ticker.Stop();PlayButton.Content="\uE768";var d=device;device=null;
  try{d?.Dispose();}catch{}
  source?.Dispose();source=null;gain=null;
 }
 void StopAudio(){
  request45++;loadedStamp45="";waveJob?.Cancel();waveJob?.Dispose();waveJob=null;ReleaseDevice();sound="";position=duration=0;
 }
}
