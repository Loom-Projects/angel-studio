#if DEBUG
// 书房 5.0 视觉回归。所有工程、试听标记和事件只在当前独立 QA 目录构造。
// 不启动外部工作台或录音设备；播放状态用与真实播放器相同的 Pose 入口验证，盲听和设备由留声室套件测试。
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace Angel;
public partial class Study{
 async Task TestSpaces50(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-",StringComparison.OrdinalIgnoreCase))
   throw new IOException("空间与日常检查必须在 Book70 的独立 QA 沙盒运行。");
  var original=data;var prior=selected;bool before=night,dirty=modified,pending=delay.IsEnabled;
  double width=Width,height=Height;
  var oldPlace=place40;var oldStack=stackOwner40;
  var dir=Directory.CreateDirectory(Path.Combine(root,"空间-"+Guid.NewGuid().ToString("N"))).FullName;
  async Task Image(string name){
   delay.Stop();await Task.Delay(285);UpdateLayout();Shot("50-"+name);
  }
  async Task Home(){
   HomePage(null,null);await homeWork301;await Task.Delay(115);UpdateLayout();
  }
  void Theme(bool dark){night=dark;Paint();UpdateVisual30();UpdateLayout();}
  try{
   delay.Stop();selected=null;data=new ShelfData{Guided45=true,Motion="静止"};
   Width=1240;Height=803;night=true;modified=false;UpdateMotion();
   const string fixture="<REAPER_PROJECT 0.1\n TEMPO 112 4 4\n <TRACK\n NAME \"Strings\"\n <ITEM\n POSITION 0\n LENGTH 183\n >\n >\n>\n";
   var names=new[]{"晚风来信","琥珀","岛上的夏天","海岸手记","星夜","归帆","给春天的诗","梦中庭院","山海","夜灯","候鸟","长空","云下的琴房","归途"};
   DateTime today=DateTime.Today;
   for(int i=0;i<names.Length;i++){
    var path=Path.Combine(dir,names[i]+".rpp");File.WriteAllText(path,fixture);
    DateTime stamp=today.AddDays(i==5?-205:-i);File.SetLastWriteTime(path,stamp);
    var entry=new TrackFile{FileName=path,Recent=stamp,Pinned=i is 2 or 7 or 8,Series40="四季书简",SeriesNo40=i+1,Spine40=Leathers40[i%Leathers40.Length].Name,
     Status=i switch{0 or 7=>"草稿",1 or 6 or 9=>"制作中",2 or 8=>"待修改",_=>"已完成"}};
    entry.Refresh();
    if(i is 2 or 4 or 8)entry.Audio=Path.Combine(dir,names[i]+".wav");
    if(i==4)entry.Album40="灯下";
    data.Items.Add(entry);
   }
   var first=data.Items[1];first.Note="尾奏弱起两拍，木管保持气声。";
   first.ProjectTasks=[new(){Name="补齐前奏",Done=true},new(){Name="复听混响"}];data.HomePin40=first.ProjectId;
   DateTime sample=today.AddHours(15);
   data.Journal40.Add(new(sample.AddMinutes(-15),"试听",first.ProjectId,first.Title));
   data.Journal40.Add(new(sample.AddMinutes(-10),"试听",first.ProjectId,first.Title));
   data.Journal40.Add(new(sample.AddHours(1),"完成",first.ProjectId,"未来记录"));
   data.Journal40.Add(new(sample.AddDays(-1),"完成","失效","过去的书房"));
   await Home();
   ok(MemoryLine50(sample)=="今天试听了 1 部作品。","真实记录按作品去重，排除已移出和未来记录");
   data.CompanionMode40="无对话";ok(MemoryLine50(sample)=="","无对话模式不生成记录提示");data.CompanionMode40="正常";
   ok(VisibleRooms50().Select(r=>r.Name).SequenceEqual(new[]{"书房","作品","留声室","灵感阁","藏书室","管理"})&&
    NavSpaces50.Children.Count==6&&here50=="home","六个一级空间按约定排列");
   ok(Ordered50(["ideas","ideas","废弃"]).Count()==6&&Ordered50(["ideas","ideas","废弃"]).First().Key=="ideas","旧导航配置忽略重复及未知键并补齐新项");
   ok(VisibleRooms50().All(s=>s.Main.IsVisible&&s.Toggle.IsVisible)&&InboxNav50.IsVisible&&CustomizeNav50.IsVisible,"空间菜单和收件箱可见");
   await Image("书房首页");
   var draft=DraftSpaces50();draft.Shift(4,-1);draft.Hidden.Add("ideas");draft.Hidden.Add("home");draft.Off.Add("game");
   ok(Shows50("game")&&VisibleRooms50().Length==6,"编辑空间草稿未提前写入书房");
   ApplySpaces50(draft);delay.Stop();UpdateLayout();
   var stored=JsonSerializer.Deserialize<ShelfData>(JsonSerializer.Serialize(data));
   ok(!Shows50("game")&&stored.HideTools50.Contains("game")&&stored.SpaceOrder50[3]=="stacks"&&!stored.HideSpaces50.Contains("home")
    &&VisibleRooms50().Length==5&&!Notes.IsVisible,"隐藏游戏音效、空间排序及主页常驻可持久化");
   Customize50();await Image("自定义空间");
   ok(SettingsRoot.IsVisible&&here50=="custom","空间编辑器复用设置页且高亮正确");
   ApplySpaces50(new SpaceDraft50());delay.Stop();await Home();
   foreach(var s in spaces50){
    SpaceMenu50(s);ok(openMenu?.IsOpen==true,s.Name+"快捷菜单可打开");DismissMenu();
   }
   FocusScene45(true);data.Motion="完整";UpdateMotion();RetireMoment40();
   ok(new[]{3,6,9,12}.Select(Quarter50).SequenceEqual(new[]{"春","夏","秋","冬"}),"跟随日期正确判定四季");
   foreach(var (season,phase,num) in new[]{("春","清晨",10),("夏","午后",16),("秋","黄昏",12),("冬","深夜",25)}){
    Theme(season is "秋" or "冬");Look45.Season=season;Look45.Period=phase;Look45.Weather="应季";
    ApplyLook45();await Image("书房-"+season);
    ok(seasonRendered50==season&&lastPeriod45==phase&&Petals.Children.Count==num&&SeasonArt50.Children.Count==1,season+"季装饰、分时照明与应季动态");
   }
   data.Motion="省电";UpdateMotion();
   ok(animator.IsEnabled&&animator.Interval.TotalMilliseconds>=500&&Petals.Children.Count==0&&!Lantern30.HasAnimatedProperties,"省电模式降帧并关闭环境循环动画");
   FocusScene45(false);ok(!animator.IsEnabled&&!dayPart45.IsEnabled,"省电模式失焦仍停止更新");
   FocusScene45(true);data.Motion="静止";UpdateMotion();
   foreach(var activity in scenes50){
    ChooseDaily50(activity.Activity);delay.Stop();
    ok((pose=="listening"?"playing":pose)==activity.Pose&&Angel.ImageSource!=null,activity.Caption+"使用已安装的原画帧");
   }
   Pose("playing");ok(Props50.Children.Count>0&&pose=="playing","真实试听使用耳机形象");Pose(restPose);
   ChooseDaily50("整理书架");delay.Stop();Daily50();await Image("安格尔的日常");
   ok(Props50.Children.Count>=7&&here50=="home","角色整理书架时绘制独立道具");
   Look45.Season="关闭";Look45.Weather="晴空";ChooseDaily50("跟随工作");delay.Stop();await Home();
   ok(SeasonArt50.Children.Count==0&&Petals.Children.Count==0&&!animator.IsEnabled,"关闭季节、环境和角色循环");
   ok(data.Items.Take(6).Select(x=>Form50(x,today)).SequenceEqual(new[]{1,2,3,4,5,6}),"按工程状态、试听关联和最近日期区分六种书架物件");
   OpenStacks40();UpdateLayout();Immersive50();await Image("沉浸书架");
   ok(immersed50&&!LeftNav.IsVisible&&NavWidth45.ActualWidth==0&&galleryItems50.Length==names.Length,"藏书室进入沉浸模式并释放侧栏空间");
   BrowseBooks50(2);ok(cursorBooks50==PageBooks50,"沉浸书架进入末页");
   BrowseBooks50(2);BrowseBooks50(-2);BrowseBooks50(-1);ok(cursorBooks50==0,"沉浸书架两端不越界");
   formFilter50="唱片盒";RefreshGallery50("");ok(galleryItems50.Length==1&&galleryItems50[0].Title==names[4],"唱片盒筛选关联实际作品");
   Width=940;Height=640;Theme(false);formFilter50="全部藏品";RefreshGallery50("");await Image("沉浸书架-日间小窗");
   ExitImmersive50();UpdateLayout();ok(!immersed50&&LeftNav.IsVisible&&NavWidth45.ActualWidth>=194&&stacks40!=null,"退出后复原左栏与普通藏书室");
   // 只检查页面占位，不启动声卡或触发导入。离开留声室时必须自动恢复原有侧栏偏好。
   ShowPage(ListenRoot,ListenNav,"loop");ListenFocus50(true);UpdateLayout();
   ok(!LeftNav.IsVisible&&!animator.IsEnabled&&NavWidth45.ActualWidth==0&&!Look45.Folded,"无干扰试听隐藏侧栏且不写入折叠偏好");
   await Home();ok(!listenFocus50&&LeftNav.IsVisible&&NavWidth45.ActualWidth>=194,"离开无干扰试听恢复原布局");
   FoldNavClick45(null,null);delay.Stop();Immersive50();await Home();await Image("书房-折叠小窗");
   ok(!immersed50&&LeftNav.IsVisible&&NavWidth45.ActualWidth<=65&&here50=="home"&&VisibleRooms50().All(s=>s.Main.IsVisible),"跳转到书房后保留用户原来的折叠偏好");
   ok(data.Items.All(x=>File.ReadAllText(x.FileName)==fixture)&&data.Items[5].Status=="已完成","沉浸外观不改变工程或积灰作品的状态");
  }finally{
   delay.Stop();if(immersed50)ExitImmersive50(false);DismissMenu();
   stacks40?.StopPreview();stacks40=null;StacksRoot40.Children.Clear();place40=oldPlace;stackOwner40=oldStack;
   data=original;selected=prior;Width=width;Height=height;night=before;modified=dirty;
   SetOwner45();Paint();UpdateMotion();HomePage(null,null);FocusScene45(IsActive);if(pending)delay.Start();
  }
 }
}
#endif
