#if DEBUG
// 自动化回归运行在 Book70/QA/StudyQA23-...。使用非音乐的确定性噪声和合成静音字节，
// 不打开麦克风、不访问网页、不点击创作入口。所有文件只写测试目录。
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using NAudio.Wave;
namespace Angel;
public partial class Study {
 async Task TestListen30(){
  if(!root.Contains("StudyQA23",StringComparison.OrdinalIgnoreCase))throw new IOException("留声室测试需要独立的 StudyQA23 沙盒。");
  string scratch=Path.Combine(root,"Library","qa-listen",Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(scratch);
  void Check(bool ok,string label){
   if(!ok)throw new Exception("留声室 / 灵感簿测试失败  "+label);
   File.AppendAllText(Path.Combine(root,"listen30.log"),"PASS "+label+"\n");
  }
  // 采用相反的直流偏置区分两路，以不规则噪声包络检验峰值显示，不复制或合成旋律。
  void Noise(string path,int rate,int seconds,int sign,int seed){
   using var wav=new WaveFileWriter(path,new WaveFormat(rate,16,1));
   float[] block=new float[rate/40];var rng=new Random(seed);
   for(int j=0;j<seconds*40;j++){
    double level=(.0003+Math.Pow(rng.NextDouble(),2)*.012)*(sign>0?1:.6);
    for(int i=0;i<block.Length;i++)block[i]=(float)(sign*level*(.65+.35*rng.NextDouble()));
    wav.WriteSamples(block,0,block.Length);
   }
  }
  var previousData=data;var previousItem=selected;var previousIdea=idea;
  var previousWidth=Width;var previousHeight=Height;
  try{
   data=new ShelfData{Volume=0};
   string[] labels={"旧城的雨  v3","旧城的雨  v2","海岸线","春分以北","镜头 07  ·  森林","归途","晨雾"};
   for(int i=0;i<labels.Length;i++){
    string path=Path.Combine(scratch,labels[i]+".rpp");
    File.WriteAllText(path,"<REAPER_PROJECT 0.1\n>\n");
    string audio=Path.ChangeExtension(path,".wav");
    Noise(audio,i==0?44100:48000,i==0?12:9,i==0?1:-1,46+i);
    var item=new TrackFile{FileName=path,Group=i<2?"版本对照":i<5?"影像委托":"个人作品",Status="已完成",Pinned=i is 0 or 2,Recent=DateTime.Now.AddDays(-i)};
    item.Refresh();data.Items.Add(item);
   }
   var first=data.Items[0];string a=AudioPath(first),b=AudioPath(data.Items[1]);
   File.SetLastWriteTimeUtc(b,DateTime.UtcNow.AddHours(-3));
   Check(ExportStale30(data.Items[1])&&!ExportStale30(first),"过期导出判断");
   var shape=Waveform(a,default);
   string cache=PeakFile30(a);
   Check(shape.Item2.Length==220&&File.Exists(cache),"峰值缓存落盘");
   File.WriteAllBytes(cache,[1,2,3]);
   Check(Waveform(a,default).Item2.SequenceEqual(shape.Item2)&&new FileInfo(cache).Length>3,"损坏缓存回退");
   using(var pair=new PairReader30(a,b,1.25)){
    var block=new float[4096];
    int length=pair.Read(block,0,block.Length);
    Check(length==4096&&block.Average()>0,"A 轨独立输出");
    var second=pair.Position;pair.Alternate=true;
    length=pair.Read(block,0,block.Length);
    Check(length==4096&&block.Average()<0&&Math.Abs(pair.Position-second-2048d/44100)<.00001,"44.1/48 kHz 同时钟切换");
   }
   ListenFrom(first);
   for(int i=0;i<250&&!room30.Ready;i++)await Task.Delay(20);
   var room=room30;
   Check(room.Ready&&room.A.Item==first&&room.QueueSize==labels.Length,"异步扫描与选择");
   var two=new ListenTrack30(data.Items[1],b);
   var items=new[]{room.A,two};
   Check(ListeningRoom30.Adjacent(items,two,1,0,true)==null&&ListeningRoom30.Adjacent(items,two,1,3,true)==room.A&&
       ListeningRoom30.Adjacent(items,two,1,2,true)==two&&ListeningRoom30.Adjacent(items,two,1,1,true)==room.A,"顺序、列表、单曲、随机");
   await room.Compare(two);room.SeekTo(3.45);room.SelectLane(false);
   Check(room.B==two&&!room.IsB,"B 载入与选择 A");
   await Task.Delay(300);Shot("30-留声室");
   room.SelectLane(true);Check(room.IsB,"切入 B 轨");
   await Task.Delay(260);Shot("30-导出过期");
   // 即使已接通系统输出，也只向本应用的音量提供器提交零增益；绝不改动系统音量。
   // 无音频设备的编译机可仅执行上面的内存解码测试。
   if(Environment.GetEnvironmentVariable("ANGEL_LISTEN_DEVICE_QA")=="1"){
    Check(data.Volume==0,"静音前置检查");
    room.Toggle();await Task.Delay(400);
    Check(room.DevicePlaying30&&room.Time30>3.45,"静音输出播放");
    room.SelectLane(false);await Task.Delay(200);
    Check(room.DevicePlaying30&&!room.IsB,"播放中同步切回 A");
    room.Toggle();double where=room.Time30;await Task.Delay(180);
    Check(!room.DevicePlaying30&&room.Time30==where,"暂停保持位置");
    room.SeekTo(1);room.Toggle();await Task.Delay(250);
    Check(room.DevicePlaying30&&room.Time30>1&&room.Time30<3,"双轨跳转后继续");
    room.Toggle();
   }
   if(Environment.GetEnvironmentVariable("ANGEL_LISTEN_SMALL_QA")=="1"){
    bool savedNight=night;
    try{
     Width=940;Height=640;night=false;Paint();await Task.Delay(315);Shot("30-留声室紧凑");
    }finally{Width=previousWidth;Height=previousHeight;night=savedNight;Paint();}
   }
   await room.TestFeatures40(Check);
   await room.Compare(null);Check(room.B==null&&!room.IsB,"结束对照");
   var moved=room.TestTrack30(6);
   room.TestQueueAction30(6,"下一首播放");
   Check(room.TestTrack30(1)==moved&&room.A.Item==first,"队列排序不中断当前选择");
   room.TestQueueAction30(1,"移出队列");
   Check(room.QueueSize==6&&data.Items.Contains(moved.Item)&&File.Exists(moved.Audio),"移出队列保留原始导出和档案");
   room.TestPinAndSearch30("海岸");
   Check(!first.Pinned&&room.VisibleSongs30==1,"收藏同步与搜索");
   room.TestSelectRow30(0);
   for(int i=0;i<100&&!room.Ready;i++)await Task.Delay(20);
   Check(room.A.Item==data.Items[2]&&room.Ready,"队列换曲未覆盖新选择");
   if(Environment.GetEnvironmentVariable("ANGEL_LISTEN_DEVICE_QA")=="1"&&data.Volume==0){
    ResumeListen40();
    for(int i=0;i<160&&!room30.DevicePlaying30;i++)await Task.Delay(20);
    Check(room30.A.Item==first&&room30.DevicePlaying30&&room30.Time30>=1.99,"首页恢复实际试听和时间位置");
    room30.Toggle();
   }
   Hear40(new TrackFile{FileName=Path.Combine(scratch,"没有导出.rpp")});
   for(int i=0;i<160&&!Notice.Text.Contains("没有可用的试听");i++)await Task.Delay(20);
   Check(Notice.Text.Contains("没有可用的试听")&&room30.A==null&&!room30.DevicePlaying30,"缺少导出不误播其他工程");
   IdeasPage(null,null);Check(room30==null,"离页释放留声室");
   FromSounds30([a,b,a]);
   Check(data.Ideas.Count==2&&idea.Files.Single()==b,"音频拖入生成卡片并去重");
   var card=idea;card.Title="主歌末尾的停顿";card.Text="保留呼吸声，留出半拍再接下一段。\n\n第一版和第二版的间奏都可以再听一次。";
   var peer=data.Ideas[0];peer.Title="旧城的雨    最后一个镜头";
   SetRelated30(card,peer,true);SetRelated30(card,peer,true);
   Check(card.RelatedIds.Single()==peer.Id&&peer.RelatedIds.Single()==card.Id,"灵感双向关系幂等");
   Check(TryIdeaUrl30("https://example.org/reference",out _)&&!TryIdeaUrl30("file:///C:/demo",out _)&&!TryIdeaUrl30("javascript:void(0)",out _),"参考网页协议限制");
   card.Links.Add("https://example.org/reference");
   string silence=StoreVoice30(new byte[44100]);
   Check(File.Exists(silence)&&Math.Abs(Waveform(silence,default).Item1-.5)<.005,"快录 WAV 落盘与解码，不调用麦克风");
   if(Environment.GetEnvironmentVariable("ANGEL_LISTEN_DEVICE_QA")=="1"){
    // 模态窗口就绪后立即取消，只核对窗口和默认状态，测试绝不点击开始录音。
    bool opened=false;
    int before=Directory.GetFiles(Path.GetDirectoryName(silence)).Length;
    var closeDialog=Dispatcher.InvokeAsync(()=>{
     var modal=OwnedWindows.Cast<Window>().FirstOrDefault(w=>w.Title.Contains("哼唱快录"));
     if(modal==null)return;
     opened=modal.IsVisible;modal.Close();
    },DispatcherPriority.ApplicationIdle);
    VoiceDialog30();await closeDialog;
    Check(opened&&before==Directory.GetFiles(Path.GetDirectoryName(silence)).Length,"快录窗口打开并取消，不生成新录音");
   }
   JumpIdea30(card);await Task.Delay(300);
   Check(IdeaTitle.Text==card.Title&&IdeaText.Text==card.Text&&Attachments.Children.Count==3,"灵感正文、关联和附件同步");
   Shot("30-灵感簿");
   // 正常转换禁止写入软件目录，本轮目标放入同一 QA 下的兄弟文件夹。
   string parent=Directory.GetParent(root.TrimEnd('\\')).FullName;
   if(!parent.Contains("Book70",StringComparison.OrdinalIgnoreCase))throw new IOException("意外的测试根目录");
   string projectPath=Path.Combine(parent,"idea-"+Guid.NewGuid().ToString("N")+".rpp");
   var linked=NewFromIdea(card,projectPath);
   Check(linked.SourceIdeaId==card.Id&&HasSourceIdea(linked)&&File.ReadAllText(projectPath).Contains("保留呼吸声"),"灵感转工程并保留来源");
   var reloaded=JsonSerializer.Deserialize<ShelfData>(JsonSerializer.Serialize(data));
   Check(reloaded.Ideas.Any(n=>n.Id==card.Id&&n.Project==projectPath&&n.Links.Count==1)&&reloaded.Items.Last().SourceIdeaId==card.Id,"灵感和工程关联可重载");
   RemoveIdea30(card);
   Check(peer.RelatedIds.Count==0&&linked.SourceIdeaId==""&&File.Exists(projectPath)&&File.Exists(b),"移除灵感不删除工程和附件");
   File.AppendAllText(Path.Combine(root,"listen30.log"),"LISTEN COMPLETE\n");
  }finally{
   LeaveListen30();data=previousData;selected=previousItem;idea=previousIdea;
   Width=previousWidth;Height=previousHeight;HomePage(null,null);Save();
  }
 }
}
#endif
