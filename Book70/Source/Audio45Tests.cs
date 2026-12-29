#if DEBUG
// 4.5 审听专项。只允许独立 QA 工作目录，自制直流零、相关/反相宽带噪声和单脉冲。
// 不调用录音设备或读取真实素材。供 Tests.cs 调用 TestListen45，日志与截图留在本轮沙盒。
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NAudio.Wave;
namespace Angel;
public partial class Study {
 async Task TestListen45(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-",StringComparison.OrdinalIgnoreCase))throw new IOException("需要 4.5 独立审听夹具。");
  string dir=Path.Combine(root,"ReviewFixtures");Directory.CreateDirectory(dir);
  string a=Path.Combine(dir,"微光  ·  初混.wav"),b=Path.Combine(dir,"微光  ·  修订.wav"),c=Path.Combine(dir,"微光  ·  交付.wav");
  string other=Path.Combine(dir,"其他工程",Path.GetFileName(a));Directory.CreateDirectory(Path.GetDirectoryName(other));
  string silence=Path.Combine(dir,"silence.wav"),song=Path.Combine(dir,"微光.rpp");
  void Noise(string path,int rate,float scale,int polarity,int seconds){
   using var writer=new WaveFileWriter(path,new WaveFormat(rate,16,2));
   var seed=new Random(4837);float[] samples=new float[rate*2];
   for(int sec=0;sec<seconds;sec++){
    for(int k=0;k<rate;k++){
     float x=sec==0||sec==seconds-1?0:(float)(seed.NextDouble()*2-1)*scale*(sec<6?.25f:1);
     if(sec==7&&k==50&&polarity==-1)x=-1;
     samples[2*k]=x;samples[2*k+1]=x*polarity;
    }
    writer.WriteSamples(samples,0,samples.Length);
   }
  }
  var old=data;var pick=selected;bool oldNight=night;double w=Width,h=Height;
  try{
   data=new ShelfData{Volume=0};night=true;Paint();
   await Task.Run(()=>{Noise(a,48000,.23f,1,18);Noise(b,44100,.14f,1,18);Noise(c,48000,.46f,-1,18);Noise(silence,48000,0,1,4);});
   File.WriteAllText(song,"<REAPER_PROJECT 0.1\n>\n");File.Copy(a,other,true);
   var item=new TrackFile{FileName=song,Group="电影短片",Prints=[a,b,c],Status="待修改"};
   item.Refresh();data.Items.Add(item);NormalizeReview45(data);
   string aa=PrintStamp(a),bb=PrintStamp(b);
   ok(AudioPath(item)==a&&HomeAudio(item)==a,"整曲优先与首页同步");
   item.Audio="!";ok(AudioPath(item)==""&&HomeAudio(item)=="","显式停用不猜测");
   item.Audio=Path.Combine(dir,"离线.wav");ok(HomeAudio(item)==item.Audio&&HomeListen45(item).Contains("离线"),"手选离线不换版");
   item.Audio=a;item.Bundle.Add(new PrintChoice(other,5,"stems",PrintStamp(other)));
   ok(!MixList45(item,true).Contains(other),"分轨不进入整曲列表");
   ok(FinalState45(item)=="none"&&Approve45(item,b,bb)&&FinalState45(item)=="current"&&AudioPath(item)==a,"定稿与首选相互独立");
   item.ApprovedStamp="";ok(FinalState45(item)=="unverified","旧定稿无戳标为未核实");
   item.Approved=Path.Combine(dir,"不存在.wav");ok(FinalState45(item)=="offline","定稿离线保留路径");
   Approve45(item,b,bb);
   Calibrate45(item,a,aa,4);Calibrate45(item,b,bb,6);Calibrate45(item,c,PrintStamp(c),2);
   ok(PrintStart45(item,a)==4&&PrintStart45(item,other)==5,"两目录同名文件独立起点");
   var measured=await Task.Run(()=>Measured45(a,aa,default));
   var clipping=await Task.Run(()=>Measured45(c,PrintStamp(c),default));
   var empty=await Task.Run(()=>Measured45(silence,PrintStamp(silence),default));
   File.WriteAllText(Path.Combine(root,"review45-levels.log"),
    $"A  I {measured.Integrated:F3} LUFS  Smax {measured.Short.Max():F3} LUFS  TP {measured.TruePeak:F3} dBTP  LRA {measured.Range:F3} LU  RMS {measured.Rms:F3} dBFS");
   ok(measured.Integrated is >-25 and <-10&&measured.Range is >10 and <14&&measured.ShortAt(2)==-200&&measured.ShortAt(10)>-25,"双门控综合响度、短时与响度范围");
   ok(measured.Spectrum.Length==48&&measured.Spectrum.Max()>-50&&measured.Correlation>.999&&clipping.Correlation<-.999,"频谱、同相及反相相关性");
   ok(clipping.TruePeak>=clipping.Peak&&clipping.Clips>=1&&Math.Abs(measured.Head-1)<.01&&Math.Abs(measured.Tail-1)<.01,"四倍插值峰值、满幅和首尾静音");
   ok(empty.Integrated==-200&&empty.Correlation==-200&&empty.Rms==-200,"静音不显示误导读数");
   // 独立 FFmpeg ebur128 使用相同的 48 kHz 宽带噪声。对照工具报到小数点后一位。
   ok(Math.Abs(measured.TruePeak+7.4)<.1&&Math.Abs(measured.Integrated+11.5)<.1&&Math.Abs(measured.Range-12)<.1,
    "参考噪声与 FFmpeg ebur128 综合响度、四倍真峰值、响度范围误差小于 0.1");
   ok(InspectMix45(measured,-11.5,.5,-2).pass&&!InspectMix45(measured,-14,.5,-2).pass&&
    !InspectMix45(measured,-11.5,.5,-10).pass&&!InspectMix45(empty,-14,1,-1).pass&&!InspectMix45(measured,double.NaN,.5,-1).pass,
    "按用户响度、容许偏差与真峰值预检，拒绝静音和无效目标");
   var cancelled=new CancellationToken(true);bool interrupted=false;
   try{Measured45(a,aa,cancelled);}catch(OperationCanceledException){interrupted=true;}
   ok(interrupted&&Measured45(a,aa,default).Rms==measured.Rms,"缓存命中与取消");
   OpenReview45(item);
   for(int i=0;i<300&&!room30.Ready;i++)await Task.Delay(20);
   ok(room30.Ready&&room30.A.Audio==a,"审听面板打开目标项目");
   await room30.CheckReview45(item,a,b,c,ok);
   string oldStamp=PrintStamp(b);File.SetLastWriteTimeUtc(b,DateTime.UtcNow.AddDays(-2));
   ok(PrintStamp(b)!=oldStamp&&FinalState45(item)=="changed"&&HasChangedOrigin45(item,b)&&PrintStart45(item,b)==0,
    "同名覆盖使定稿、手动起点失效并保留记录");
   ok(!Approve45(item,b,oldStamp)&&!Calibrate45(item,b,oldStamp,8),"旧版文件戳不能误认同名新文件");
   ok(item.AudioDrafts45.Any(d=>d.PathName==b&&d.Stamp==oldStamp)&&item.ListenNotes.Any(n=>n.PathName==b&&!CurrentNote45(n)),
    "失效版本的批注和草稿保留");
   ok(ReviewList45(item).Contains("待核对")&&!ReviewList45(item).Contains(dir),"批注导出隐藏绝对路径并标注过期资料");
   var stale=item.ListenNotes.Single(n=>n.PathName==b);
   ok(!Receipt45(item,stale.Id,stale.Token,true)&&!room30.Reconfirm45(item,stale),"旧版回执及不同路径重认均拒绝");
   VerifyMix45(item,b);
   for(int i=0;i<300&&!room30.Ready;i++)await Task.Delay(20);
   ok(room30.Ready&&room30.A.Audio==b&&room30.Waiting45,"交付预检定位到指定版本，不自动播放");
   ok(room30.Reconfirm45(item,stale)&&item.ListenNotes.Contains(stale)&&item.ListenNotes.Any(n=>n.PathName==b&&
      n.Id!=stale.Id&&n.Token!=stale.Token&&n.Time==stale.Time&&n.Start==0&&CurrentNote45(n)),
      "确认同名新版生成独立批注，保留旧记录并重算工程时间");
   var valid=item.ListenNotes.Last();
   LocateReview45(item,valid);
   for(int i=0;i<300&&!room30.Ready;i++)await Task.Delay(20);
   ok(room30.Ready&&room30.A.Audio==b&&room30.IsAt45(valid.Time),"从全局搜索跳转批注所属版本和文件时刻");
   LeaveListen30();ok(room30==null,"退出销毁审听会话与异步请求");
  }finally{
   LeaveListen30();data=old;selected=pick;Width=w;Height=h;night=oldNight;Paint();HomePage(null,null);Save();
  }
 }
 sealed partial class ListeningRoom30 {
  public bool IsAt45(double fileTime)=>Math.Abs(start+LaneBase-fileTime)<.001;
  public bool Waiting45=>!Playing&&panel==4;
  public async Task CheckReview45(TrackFile item,string a,string b,string c,Action<bool,string> ok){
   var first=A;var second=Version45(item,b);var third=Version45(item,c);
   SeekTo(10);BeginNote(start);noteText.Text="收尾的鼓点再轻一点。";
   SeekTo(15);BeginNote(start,true);MarkNow45();
   var submitted=item.ListenNotes.Single();
   ok(submitted.Time==10&&submitted.Start==4&&submitted.Text.Contains("鼓点"),"10 秒首字，15 秒热键提交仍在工程 14 秒");
   MarkNow45();var mark=item.ListenNotes.Last();
   ok(mark.Time==15&&mark.Text.Contains("复听"),"无草稿时 M 独立定位当前时刻");
   EraseNote(NotesFor45(first).Single(n=>n.NoteId45==mark.Id));
   BeginNote(7,true);SeekTo(9);noteText.Text="右键锁定";SaveNote();
   var mouse=item.ListenNotes.Last();
   ok(mouse.Time==7&&mouse.Start==4,"波形右键指定时刻，延后输入保留点击位置");
   EraseNote(NotesFor45(first).Single(n=>n.NoteId45==mouse.Id));
   string former=submitted.Token;Edit45(item,submitted,"尾声再轻一点。","已修改");
   ok(submitted.Token!=former&&!Receipt45(item,submitted.Id,former,true),"修改后拒收迟到回执");
   string active=submitted.Token;
   ok(Receipt45(item,submitted.Id,active,true)&&submitted.Done,"准确匹配 ID 和 Token 的回执");
   SetStage45(submitted,"待复核");ok(!submitted.Done&&!Receipt45(item,submitted.Id,active,true),"重开后旧回执不再生效");
   BeginNote(2);noteText.Text="清空前";noteText.Clear();SeekTo(5);noteText.Text="留给下一版的复听建议";
   ok(item.AudioDrafts45.Single().Time==5,"清空后按首字重新锁时");
   await SwitchVersion45(second);ok(Math.Abs(start-3)<.001&&ProjectClock45==9,"按工程时间切换不同起点版本");
   BeginNote(start);noteText.Text="检查低频";SaveNote();BeginNote(start);noteText.Text="这一句的尾部再听一次。";
   await SwitchVersion45(first);
   ok(item.AudioDrafts45.Count==2&&noteText.Text.Contains("下一版"),"换版恢复对应的未交草稿");
   var clone=JsonSerializer.Deserialize<ShelfData>(JsonSerializer.Serialize(owner.data));
   ok(clone.Items[0].AudioDrafts45.Count==2&&clone.Items[0].ListenNotes.Count==2,"草稿与批注跨会话序列化");
   SeekTo(10);await Compare(second);
   ok(BaseA==2&&BaseB==0&&start==8&&ProjectClock45==14&&switchB,"A/B 以工程时间同步");
   ApplyShift(-1);await Compare(null);
   Calibrate45(item,b,PrintStamp(b),7);await Compare(second);
   ok(BaseA==3&&BaseB==0&&ProjectClock45==14,"起点重校准后弃用旧坐标下的手动 A/B 偏移");
   Calibrate45(item,b,PrintStamp(b),6);
   await Compare(null);SeekTo(.5);await Compare(second);
   ok(!Playing&&msg.Text.Contains("不在版本内"),"对照无覆盖时暂停提示");
   await Compare(null);SeekTo(10);ShowPanel(3);await Task.Delay(260);owner.Shot("45-审听版本");
   State.Goals45=new(-11.5,.5,-2);ShowPanel(4);
   for(int i=0;i<200&&report45==null;i++)await Task.Delay(15);
   ok(report45?.Integrated>-100,"测量页后台数据到达");
   await Task.Delay(260);owner.Shot("45-技术审听");
   OpenMatrix45();AddMatrix45(second);AddMatrix45(third);await MeasureMatrix45();
   ok(matrix45.Count==3&&MatchMatrix45()&&matrix45.Max(v=>v.Gain)<=1&&matrix45.Min(v=>v.Gain)<.6,"三版矩阵 LUFS 只衰减匹配");
   await MatrixBlind45(true);ok(Masked45&&Vote45(matrix45[0])&&!Vote45(matrix45[1]),"随机盲听一轮只有一票");
   await MatrixBlind45(false);
   ok(item.ReviewVersions45.Sum(v=>v.Trials)==3&&item.ReviewVersions45.Sum(v=>v.Preferred)==1,"偏好统计按真实版本累积");
   owner.Width=940;owner.Height=640;owner.night=false;owner.Paint();
   await Task.Delay(320);owner.Shot("45-多版矩阵");
   ShowPanel(1);await SwitchVersion45(first);await Task.Delay(250);owner.Shot("45-批注复核");
   OpenMini45();
   for(int skin=0;skin<3;skin++){
    BuildMini45(skin);await Task.Delay(105);
    var view=(FrameworkElement)mini45.Content;view.UpdateLayout();
    var image=new RenderTargetBitmap((int)mini45.Width,(int)mini45.Height,96,96,PixelFormats.Pbgra32);image.Render(view);
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
    using var file=File.Create(Path.Combine(root,"45-迷你"+skins45[skin]+".png"));png.Save(file);
    ok(mini45.IsVisible&&miniPlay45.IsEnabled&&miniTrack45.Text.Contains("微光"),"迷你播放器 "+skins45[skin]);
   }
   CloseMini45();ok(mini45==null,"迷你窗口关闭不残留");
   var loading1=Load(second,null,false,3);var loading2=Load(first,null,false,4);
   await Task.WhenAll(loading1,loading2);ok(A==first&&ready&&start==4,"旧加载回调不可改写新版本和位置");
  }
 }
}
#endif
