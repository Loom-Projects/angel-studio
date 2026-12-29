// 6.2 本地素材预览。所有耗时解析在受限队列执行，视频播放器只能在 UI 线程短暂打开并静音取帧。
// 播放仅由卡片按钮显式请求。切页、切库、重画和退出都取消挂起预览并释放独占设备。
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Angel;
public partial class Study{
 sealed partial class WallDesk60{
  CancellationTokenSource previews70;
  WaveOutEvent player70;
  WaveStream stream70;
  Button playing70;
  static readonly SemaphoreSlim filmGate70=new(1);
  public int PreviewCount70{get;private set;}
  public int VideoCount70{get;private set;}
  // 一轮绘制共用一个取消源。重画前释放上一轮资源，切库、删除卡片时避免继续持有音频文件。
  void RefreshPreviews70(){
   ReleasePreview70();previews70=new();PreviewCount70=VideoCount70=0;
  }
  void ReleasePreview70(){
   Stop70();var old=previews70;previews70=null;
   if(old!=null){old.Cancel();old.Dispose();}
  }
  void Stop70(){
   var old=player70;player70=null;
   if(playing70!=null){playing70.Content="▶";playing70=null;}
   if(old!=null&&host.pose=="playing"&&host.room30==null)host.Pose(host.restPose);
   try{old?.Dispose();}catch{/* 被系统收回的音频设备仍应放开文件流。 */}
   try{stream70?.Dispose();}catch(IOException){/* 介质已移除。 */}stream70=null;
  }
#if DEBUG
  // 测试只在音量为零时借用输出设备，释放后立即检查设备和流双方。
  public bool ExercisePlayer70(string clip){
   if(owner.Volume!=0)return false;
   Play70(clip,new Button());bool playing=player70?.PlaybackState==PlaybackState.Playing;
   Stop70();return playing&&player70==null&&stream70==null;
  }
#endif
  void Play70(string name,Button button){
   if(playing70==button){Stop70();return;}
   Stop70();
   try{
    LocalOnly50(name);
    stream70=Decode(name);var source=new VolumeSampleProvider(stream70.ToSampleProvider()){Volume=(float)Math.Clamp(owner.Volume,0,1)};
    var output=player70=new WaveOutEvent{DesiredLatency=120};
    output.Init(new SampleToWaveProvider16(source));
    output.PlaybackStopped+=(_,e)=>host.Dispatcher.BeginInvoke(new Action(()=>{
     // 旧播放设备的停止事件经 Dispatcher 迟到时，新卡片可能已经开始播放，不能停掉下一条。
     if(output!=player70)return;
     Stop70();if(e.Exception!=null&&Alive)host.Say("试听中断 · "+e.Exception.Message);
    }));
    output.Play();playing70=button;button.Content="■";host.Pose("playing");
   }catch(Exception e){Stop70();host.Say("无法试听 · "+e.GetBaseException().Message);}
  }
  static bool Movie70(Token60 n)=>n.File!=""&&IdeaKind50(n.File)=="视频";
  static TextBox VideoField70(Token60 n,StackPanel group){
   if(!Movie70(n))return null;
   var value=Input40(n.Moment70.ToString("0.###",CultureInfo.InvariantCulture),"秒或 分:秒",18);
   group.Children.Add(PText("预览时间点 · 秒 / 分:秒",13,"sub"));group.Children.Add(value);return value;
  }
  public static bool ApplyMoment70(Token60 n,string input){
   var parts=input.Trim().Replace('：',':').Replace(',','.').Split(':');var culture=CultureInfo.InvariantCulture;
   if(parts.Length is not (1 or 2)||!double.TryParse(parts[^1],NumberStyles.AllowDecimalPoint,culture,out var t))return false;
   if(parts.Length==2){
    if(!int.TryParse(parts[0],NumberStyles.None,culture,out int m)||m>1440||t>=60)return false;
    t+=m*60;
   }
   if(!double.IsFinite(t)||t<0||t>86400)return false;
   n.Moment70=t;return true;
  }
  // 取帧后立即关闭 MediaPlayer，绝不将私密视频缩略图写入磁盘。失败时保留路径和用户选择的秒数。
  static async Task<BitmapSource> Frame70(string file,double at,CancellationToken ct){
   await filmGate70.WaitAsync(ct);
   var player=new MediaPlayer{Volume=0,IsMuted=true,ScrubbingEnabled=true};
   try{
    ct.ThrowIfCancellationRequested();
    var ready=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    player.MediaOpened+=(_,_)=>ready.TrySetResult(true);
    player.MediaFailed+=(_,_)=>ready.TrySetResult(false);
    player.Open(new Uri(file,UriKind.Absolute));
    if(!await ready.Task.WaitAsync(TimeSpan.FromSeconds(4),ct)||player.NaturalVideoWidth<1||player.NaturalVideoHeight<1)
      throw new IOException("系统解码器无法读取视频画面。");
    if(player.NaturalDuration.HasTimeSpan&&at>=player.NaturalDuration.TimeSpan.TotalSeconds)
      throw new IOException("时间点超出当前视频时长。");
    player.Pause();player.Position=TimeSpan.FromSeconds(at);
    await Task.Delay(270,ct);
    var visual=new DrawingVisual();int width=312,height=Math.Clamp((int)Math.Round(312d*player.NaturalVideoHeight/player.NaturalVideoWidth),1,512);
    using(var dc=visual.RenderOpen())dc.DrawVideo(player,new Rect(0,0,width,height));
    var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bmp.Render(visual);bmp.Freeze();return bmp;
   }finally{player.Close();filmGate70.Release();}
  }
  // 只读局部预览，不调用系统关联、网页或脚本。界面线程只负责把冻结的 DrawingImage 放进卡片。
  bool Media70(StackPanel body,Token60 n){
   if(n.File=="")return false;
   string ext=Path.GetExtension(n.File).ToLowerInvariant();
   bool movie=Movie70(n),audio=IdeaKind50(n.File)=="录音与参考",midi=ext is ".mid" or ".midi";
   if(!audio&&!movie&&!midi)return false;
   var row=new DockPanel{Height=58};body.Children.Add(row);
   if(audio){
    var play=Btn("▶",null);play.Height=32;play.MinHeight=30;play.MinWidth=30;play.Padding=new Thickness(4);
    play.ToolTip="直接试听，点击停止";play.Click+=(_,_)=>Play70(n.File,play);row.Children.Add(play);
   }
   var holder=new Grid();row.Children.Add(holder);
   var pic=new Image{Stretch=movie?Stretch.Uniform:Stretch.Fill,IsHitTestVisible=false};holder.Children.Add(pic);
   var info=PText("正在读取…",11,"sub");info.VerticalAlignment=VerticalAlignment.Center;info.TextAlignment=TextAlignment.Center;holder.Children.Add(info);
   _=Fetch();return true;
   async Task Fetch(){
    var ct=previews70.Token;
    try{
     await thumbs.WaitAsync(ct);
     try{
      var checkedMedia=await Task.Run(()=>{
       LocalOnly50(n.File);
       if(movie)return(null,"");
       if(midi)return MidiPreview70(n.File,ct);
       using(var head=Decode(n.File)){
        if(head.TotalTime.TotalHours>2)throw new IOException("请在留声室查看长音频。");
       }
       var (t,peaks,_)=PeakData45(n.File,ct);
       return (WaveArt70(peaks,n.Tint),TimeSpan.FromSeconds(t).ToString(@"hh\:mm\:ss"));
      },ct);
      if(!Alive||ct.IsCancellationRequested)return;
      if(movie){
       pic.Source=await Frame70(n.File,n.Moment70,ct);if(!Alive||ct.IsCancellationRequested)return;
       info.Text=TimeSpan.FromSeconds(n.Moment70).ToString(@"hh\:mm\:ss\.ff");VideoCount70++;
      }else{pic.Source=checkedMedia.Item1;info.Text=checkedMedia.Item2;}
      info.Background=Ink("#BE281F2B");info.Foreground=Ink("#FFE4BE");info.Padding=new Thickness(4,1,4,1);
      info.HorizontalAlignment=HorizontalAlignment.Right;info.VerticalAlignment=VerticalAlignment.Bottom;PreviewCount70++;
     }finally{thumbs.Release();}
    }catch(OperationCanceledException){/* 已离开该墙或已由新一轮重绘接管。 */}
     catch(Exception ex){if(Alive&&!ct.IsCancellationRequested){info.Text="暂无预览 · 双击定位";info.ToolTip=ex.GetBaseException().Message;}}
   }
  }
  static DrawingImage WaveArt70(double[] peaks,int tint)=>Artwork40(dc=>{
   dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,150,54));
   double scale=24/Math.Max(.003,peaks.Max());
   var ink=Ink(tones[tint]);
   for(int i=0;i<50;i++){
    double value=0;
    for(int k=peaks.Length*i/50;k<peaks.Length*(i+1)/50;k++)value=Math.Max(value,peaks[k]);
    double amp=Math.Max(.55,value*scale);
    dc.DrawRoundedRectangle(ink,null,new Rect(i*3,27-amp,2,amp*2),.9,.9);
   }
  });
  // 预览保留用户文件原始 tick 坐标，不猜测 BPM、和弦或缺失内容。大文件不分配无限事件数组。
  public static (DrawingImage,string) MidiPreview70(string file,CancellationToken ct){
   using var input=File.OpenRead(file);
   if(input.Length>8*1024*1024)throw new IOException("仅预览不超过 8 MiB 的 MIDI。");
   var data=new byte[checked((int)input.Length)];input.ReadExactly(data);
   int pos=0,end=data.Length;
   int Read(){if(pos>=end)throw new IOException("MIDI 数据不完整。");return data[pos++];}
   int Short()=>Read()*256+Read();
   int Long()=>checked(Short()*65536+Short());
   int Var(){
    int n=0;for(int j=0;j<4;j++){int x=Read();n=n*128+(x&127);if(x<128)return n;}
    throw new IOException("无效的变长事件。");
   }
   int Seven(){int x=Read();return x<128?x:throw new IOException("无效的事件数据。");}
   if(Long()!=0x4d546864||Long()!=6||Short()>1)throw new IOException("请选择标准 MIDI 0 或 1 格式。");
   int count=Short(),division=Short();
   if(count is <1 or >256||division==0)throw new IOException("无法读取 MIDI 轨道。");
   List<(int note,long start,long stop)> events=[];
   for(int i=0;i<count;i++){
    ct.ThrowIfCancellationRequested();end=data.Length;
    if(Long()!=0x4d54726b)throw new IOException("缺少轨道。");
    int len=Long();end=checked(pos+len);if(end>data.Length)throw new IOException("轨道长度无效。");
    long tick=0;int status=0;
    var hold=new Dictionary<int,Queue<long>>();
    while(pos<end){
     tick+=Var();if(pos>=end)throw new IOException("缺少消息。");
     if(data[pos]>=128)status=Read();
     if(status is 0xff or 0xf0 or 0xf7){
      if(status==255)Read();int skip=Var();pos=checked(pos+skip);if(pos>end)throw new IOException("MIDI 长度异常。");
      status=0;continue;
     }
     if(status is <128 or >=240)throw new IOException("不支持的状态。");
     int cmd=status>>4,p=Seven(),v=cmd is 12 or 13?0:Seven(),key=(status&15)*128+p;
     if(cmd==9&&v>0){
      if(!hold.TryGetValue(key,out var q))hold[key]=q=new();
      if(q.Count<64)q.Enqueue(tick);
     }else if((cmd==8||cmd==9)&&hold.TryGetValue(key,out var active)&&active.TryDequeue(out var a)){
      events.Add((p,a,tick));if(events.Count>100000)throw new IOException("MIDI 事件过多。");
     }
    }
   }
   if(events.Count==0)throw new IOException("没有完整的音符事件。");
   int low=events.Min(n=>n.note),high=events.Max(n=>n.note);double span=Math.Max(1,events.Max(n=>n.stop));
   var art=Artwork40(dc=>{
    dc.DrawRoundedRectangle(Ink("#6621192A"),null,new Rect(0,0,184,60),4,4);
    var grid=new Pen(Ink("#36D7C5BE"),.5);for(int k=1;k<8;k++)dc.DrawLine(grid,new(k*23,0),new(k*23,60));
    var ink=Ink("#EDBC80");var light=Ink("#A9D6D0");
    for(int k=0;k<events.Count;k+=Math.Max(1,events.Count/900)){
     var e=events[k];double y=high==low?24:5+42d*(high-e.note)/(high-low);
     dc.DrawRoundedRectangle(e.note%2==0?ink:light,null,new Rect(2+178*e.start/span,y,Math.Max(2,178*(e.stop-e.start)/span),3),.8,.8);
    }
   });
   return(art,count+" 轨  ·  "+events.Count+" 事件");
  }
  public static string[] Palette70(BitmapSource image){
   // 使用 4 位通道做颜色分箱，按有效像素数排序，排除全透明边缘与近似重复颜色。
   var s=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
   if((long)s.PixelWidth*s.PixelHeight>2_000_000)throw new IOException("请先降低图像高度。");
   byte[] b=new byte[s.PixelWidth*s.PixelHeight*4];s.CopyPixels(b,s.PixelWidth*4,0);
   var bins=new Dictionary<int,(int n,int r,int g,int b)>();
   for(int i=0;i<b.Length;i+=4){
    if(b[i+3]<160)continue;
    int key=(b[i+2]>>4)*256+(b[i+1]>>4)*16+(b[i]>>4);
    var h=bins.GetValueOrDefault(key);bins[key]=(h.n+1,h.r+b[i+2],h.g+b[i+1],h.b+b[i]);
   }
   List<Color> palette=[];
   foreach(var h in bins.Values.OrderByDescending(x=>x.n)){
    var c=Color.FromRgb((byte)(h.r/h.n),(byte)(h.g/h.n),(byte)(h.b/h.n));
    if(palette.All(o=>Math.Abs(o.R-c.R)+Math.Abs(o.G-c.G)+Math.Abs(o.B-c.B)>76))palette.Add(c);
    if(palette.Count==6)break;
   }
   return palette.Select(c=>c.ToString()[3..].Insert(0,"#")).ToArray();
  }
  void PickColor70(Token60 n,StackPanel group){
   var sample=Btn("从图片提取配色",null);group.Children.Add(sample);
   sample.Click+=async(_,_)=>{
    sample.IsEnabled=false;
    try{
     var colors=await Task.Run(()=>{LocalOnly50(n.File);return Palette70(TrackFile.LoadArt(n.File,240));});
     if(!Alive||!board.Cards.Contains(n))return;
     if(colors.Length==0){host.Say("图片没有可取的实色。");return;}
     Edit(new(){Type="配色",Title=n.Title+" · 配色",Body=string.Join(" ",colors),Band=n.Band},true);
    }catch(Exception e){host.Say("取色未完成 · "+e.GetBaseException().Message);}
    finally{sample.IsEnabled=true;}
   };
  }
 }
}
