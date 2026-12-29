#if DEBUG
// 视觉回归只运行在独立的 QA 发布目录；不操作原有工程，不启动外部编辑器。
// 检查窗口适配、翻页和焦点入口，截图使用现有 Shot 方法，便于人工复查文字与裁切。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Angel;
public partial class Study {
 async Task TestVisual30(){
  if(!root.Contains("QA",StringComparison.OrdinalIgnoreCase))throw new IOException("请在独立书房 QA 目录测试视觉组件。");
  var previous=data;
  bool dark=night,pendingWrite=delay.IsEnabled,dirty=modified;
  double priorWidth=Width,priorHeight=Height;
  string work=Path.Combine(root,"VisualFixtures",Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(work);
  var log=new List<string>();
  void Check(bool ok,string note){
   if(!ok)throw new InvalidOperationException("视觉测试未通过："+note);
   log.Add("PASS "+note);
  }
  async Task Capture(string name){await Task.Delay(310);UpdateLayout();Shot("30-"+name);}
  void Theme30(bool darkMode){night=darkMode;Paint();UpdateVisual30();}
  void Click301(Button b){
   b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));delay.Stop();
   // 架子只在用户明确选择时请求保存。本轮将状态序列化到内存验证，不能污染后面的 QA 夹具。
  }
  try{
   delay.Stop();
   data=new ShelfData{Motion="静止",ReaperTarget="workspace"};
   Width=1240;Height=803;Theme30(true);UpdateMotion();
   HomePage(null,null);UpdateLayout();
   Check(Spines30.Children.Count==0&&EmptyVolumes30.IsVisible,"空书架显示收录入口");
   // 旧库场景只在沙盒中重建。保存过的默认母带含插件和空 NOTES，名字相同的真实曲子应继续出现。
   const string empty="<REAPER_PROJECT 0.1\n TEMPO 120 4 4\n <NOTES\n  |\n >\n <MASTERFXLIST\n  <VST \"Limiter\"\n  >\n >\n <REATICULATE\n >\n <TEMPOENVEX\n PT 0 120 1\n >\n>\n";
   const string song="<REAPER_PROJECT 0.1\n TEMPO 108 4 4\n <TRACK\n  NAME \"Piano\"\n  <ITEM\n   POSITION 0\n   LENGTH 147\n  >\n >\n>\n";
   TrackFile Legacy301(string name,string body,int order){
    string dir=Path.Combine(work,"旧库"+order);Directory.CreateDirectory(dir);
    var row=new TrackFile{FileName=Path.Combine(dir,name+".rpp"),Recent=DateTime.Today.AddDays(-order)};
    File.WriteAllText(row.FileName,body);row.Refresh();data.Items.Add(row);return row;
   }
   var template=Legacy301("Default",empty,0);
   var firstSong=Legacy301("昼",song,1);
   var namedSong=Legacy301("Default",song,2);
   var blank=Legacy301("未命名","<REAPER_PROJECT 0.1\n>\n",3);
   var marker=Legacy301("分镜","<REAPER_PROJECT 0.1\n MARKER 1 2 \"A\"\n>\n",4);
   var note=Legacy301("旁白","<REAPER_PROJECT 0.1\n <NOTES\n |慢板\n >\n>\n",5);
   var truncated=Legacy301("待检查","<REAPER_PROJECT 0.1\n",6);
   foreach(var title in new[]{"夜色","朝露","初雪","夏末","月下","海风","来信","野花","微光","清晨","山雨","薄雾","远方"})
    Legacy301(title,song,data.Items.Count);
   HomePage(null,null);await homeWork301;UpdateLayout();
   Check(last==firstSong&&LastTitle.Text=="昼"&&Continue.IsEnabled,"最近默认空模板让位给下一份有内容的工程");
   Check(BlankHome301(template)&&BlankHome301(blank)&&!BlankHome301(namedSong)&&!BlankHome301(marker)&&!BlankHome301(note)&&!BlankHome301(truncated),
     "保留同名有轨作品、纯标记、纯笔记及无法确认为空的工程");
   Check(RecentCards.Children.OfType<Button>().Any(x=>x.Content==namedSong)&&!RecentCards.Children.OfType<Button>().Any(x=>x.Content==blank),
     "最近作品保留真实 Default，排除其他空白文件");
   Check(shelf301=="草稿"&&volumes30.Length==18&&volumes30[0]==firstSong&&data.Items.Count==20&&data.Items.All(x=>x.Status=="未分类"),
     "旧库 20 项不改分类，默认选中有实质作品的草稿架");
   Check(File.ReadAllText(template.FileName)==empty&&File.ReadAllText(firstSong.FileName)==song,"首页只读核对文件");
   await Capture("草稿书架");
   Click301(FavoriteShelf301);Check(shelf301=="收藏"&&EmptyVolumes30.IsVisible,"未收藏时可主动查看空架");
   HomePage(null,null);await homeWork301;Check(shelf301=="草稿","再次进入自动优先非空书架");
   firstSong.Pinned=namedSong.Pinned=true;HomePage(null,null);await homeWork301;UpdateLayout();
   Check(shelf301=="收藏"&&volumes30.SequenceEqual(new[]{firstSong,namedSong}),"收藏书架恢复用户偏好");
   Click301(DraftShelf301);Click301(NextVolumes30);
   var offset=firstBook30;Check(offset>0,"草稿书架独立翻页");
   Click301(FavoriteShelf301);Click301(DraftShelf301);
   Check(firstBook30==offset&&data.Items.All(x=>x.Status=="未分类"),"跨书架切换保留页首和未分类状态");
   var restored=System.Text.Json.JsonSerializer.Deserialize<ShelfData>(System.Text.Json.JsonSerializer.Serialize(data));
   Check(restored.HomeShelf301=="草稿"&&restored.HomeRows301["草稿"]==offset,"书架选项与分页可持久化");
   // 两次连续进入时强制让上一轮异步结果过期。旧标题、收藏和选中页均不能串到新书房。
   HomePage(null,null);var obsolete=homeWork301;
   data=new ShelfData{Motion="静止",ReaperTarget="workspace"};
   HomePage(null,null);await obsolete;
   Check(last==null&&volumes30.Length==0,"旧推荐完成时不覆盖已更换的书房");
   string[] titles={"海边手记","长夜微光","风从城南来","拾光","冬日来信","候鸟","落日余温","花间序","浮岛","渡口","风铃","空山雨","黎明之前","琥珀","剪影","弦上的月","夜色","小满","回声","银河来信","星野","余白","灯火","无尽夏","玻璃树","霓虹","听见群山","静水流深","未寄出的信","远行","归途","世间微尘"};
   int j=0;
   foreach(var title in titles){
    var file=Path.Combine(work,title+".rpp");
    File.WriteAllText(file,song);
    var dt=DateTime.Today.AddDays(-j-1);
    File.SetLastWriteTime(file,dt);
    var row=new TrackFile{FileName=file,Group="个人作品",Recent=dt,Status=j switch{0=>"制作中",1=>"草稿",2=>"待交付",3=>"待修改",_=>j%3==0?"归档":"已完成"}};
    row.Refresh();data.Items.Add(row);j++;
   }
   HomePage(null,null);await homeWork301;UpdateLayout();
   await Capture("首页");
   Check(volumes30.Length==titles.Length-4&&Spines30.Children.Count==Capacity30,"只绘制本排已完成及归档作品");
   Check(NextVolumes30.IsVisible&&NextVolumes30.IsEnabled&&!PrevVolumes30.IsEnabled,"首排翻页方向");
   var head=(TrackFile)((Button)Spines30.Children[0]).Tag;
   Click301(NextVolumes30);
   Check(!ReferenceEquals(((Button)Spines30.Children[0]).Tag,head)&&PrevVolumes30.IsEnabled,"书架翻到下一排");
   Click301(PrevVolumes30);
   Check(ReferenceEquals(((Button)Spines30.Children[0]).Tag,head),"书架返回保留顺序");
   Theme30(false);await Capture("首页-日间");
   Check(!Lantern30.IsVisible,"日间关闭夜灯");
   Width=940;Height=640;await Capture("首页-紧凑");
   Check(Frame30.ActualWidth>=1098&&Frame30.ActualHeight>=708&&SettingsNav.IsVisible&&NextVolumes30.IsVisible,"紧凑窗口保持导航和书架可用");
   Check(DoneShelf301.TranslatePoint(new Point(DoneShelf301.ActualWidth,0),Volumes30).X<=0&&VolumeCount30.ActualWidth>32,
     "紧凑窗口的三个书架标签、计数及翻页互不遮挡");
   Click301(DraftShelf301);Check(volumes30.Length==4,"草稿架包含已有进度的未完成作品");
   Click301(DoneShelf301);UpdateLayout();Check(volumes30.Length==28,"手动切换回已完成书架");
   double bottom=SettingsNav.TranslatePoint(new Point(0,SettingsNav.ActualHeight),Frame30).Y;
   Check(bottom<Frame30.ActualHeight-42&&Spines30.Children.OfType<Button>().All(b=>b.ActualWidth>0),"设置入口及书脊不被裁掉");
   var edge=(Button)Spines30.Children[Spines30.Children.Count-1];
   Check(edge.TranslatePoint(new Point(edge.ActualWidth,0),VolumeTrack30).X<=VolumeTrack30.ActualWidth-2,"缩窗后最右书脊保持完整");
   Theme30(true);Width=1240;Height=803;
   // 支持隐藏窗口 QA。只向场景控制器送入“前台”状态，不夺取用户窗口焦点；失焦分支另行验证。
   data.Motion="完整";UpdateMotion();FocusScene45(true);
   // 发布、宿主回归并行时 Dispatcher 可能错过固定的 330ms 采样点，且循环可能恰好回到第一帧。
   // 等待真实帧号发生变化，保留超时上限；停止的计时器或缺少的视觉层仍然会报错。
   int initialFrame=frame;
   for(int wait=0;wait<48&&frame==initialFrame;wait++)await Task.Delay(50);
   Check(frame!=initialFrame&&Petals.Children.Count==10&&Lantern30.IsVisible,"完整动效有连续角色帧、花瓣和夜灯");
   lastTouch30=Environment.TickCount64-125000;CheckMood30(true);
   Check(resting30&&pose=="yawn","闲置时角色休息");
   Activity30(this,null);Check(!resting30&&pose==restPose,"交互时唤醒角色");
   // 仅替换可见角色状态，不调用麦克风或音频驱动。真实录制与试听由各自页面测试。
   Pose("rec");TouchAngel(null,null);
   Check(pose=="rec","点按角色不会打断录音状态");
   Pose("playing");TouchAngel(null,null);
   Check(pose=="playing","点按角色不会打断播放状态");Pose(restPose);
   data.Motion="轻量";UpdateMotion();Check(!animator.IsEnabled&&Petals.Children.Count==0&&!Lantern30.HasAnimatedProperties,"轻量模式停用循环动效");
   data.Motion="静止";UpdateMotion();
   var active=(Button)Spines30.Children[0];var target=(TrackFile)active.Tag;
   active.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(120);
   Check(Details.IsVisible&&ReferenceEquals(selected,target),"点击书脊进入对应工程档案");
   HomePage(null,null);

   // 故意损坏本次新建样本的缩略图；源文件和其他测试的缓存不受影响。
   var image=Path.Combine(work,"封面.png");
   File.Copy(Path.Combine(art,"anim","writing","frame_0001.png"),image);
   var sample=new TrackFile{Cover=image,FileName=Path.Combine(work,"封面验证.rpp")};
   string key=TrackFile.CacheTarget30(new FileInfo(image));
   async Task AwaitThumbnail(){
    for(int attempt=0;attempt<100&&TrackFile.Caching30;attempt++)await Task.Delay(40);
    Check(File.Exists(key)&&new FileInfo(key).Length>100,"缩略图缓存写入成功");
   }
   Check(sample.Jacket is ImageBrush,"加载自定义图片");await AwaitThumbnail();
   sample.ClearCover();
   Check(sample.Jacket is ImageBrush&&!TrackFile.Caching30,"重新加载时命中磁盘缓存");
   File.WriteAllText(key,"invalid png");sample.ClearCover();
   Check(sample.Jacket is ImageBrush,"缓存损坏时回退原图");await AwaitThumbnail();
   File.SetLastWriteTimeUtc(image,DateTime.UtcNow.AddHours(-12));
   Check(TrackFile.CacheTarget30(new FileInfo(image))!=key,"修改时间变化令旧缓存失效");
   await TestHome40(Check);
   File.WriteAllLines(Path.Combine(root,"visual30.log"),log);
  }finally{
   RetireMoment40();CloseHomeSettings40();
   delay.Stop();data=previous;modified=dirty;
   Width=priorWidth;Height=priorHeight;Theme30(dark);UpdateMotion();
   RefreshList();HomePage(null,null);
   if(pendingWrite)delay.Start();
  }
 }
}
#endif
