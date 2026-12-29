#if DEBUG
// 6.0 首页与房间实机回归。只能从独立 Book70/QA/StudyQA23-* 运行，所有虚构标题均使用自己生成的空轨。
// 不启动制作程序、不触发真实试听、不向用户书房写设置。复用 UI 调度器以验证布局与取消回填。
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
namespace Angel;
public partial class Study{
 async Task TestWorld60(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-",StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("请在独立的 Book70 调试测试目录中运行。");
  var original=data;var old=selected;bool oldNight=night,dirty=modified,pending=delay.IsEnabled;
  double w=Width,h=Height;var here=Directory.CreateDirectory(Path.Combine(root,"房间-"+Guid.NewGuid().ToString("N"))).FullName;
  async Task Capture(string name){
   delay.Stop();await Task.Delay(310);UpdateLayout();Shot("60-"+name);
  }
  async Task StartHome(){
   HomePage(null,null);await homeWork301;delay.Stop();UpdateLayout();
  }
  const string fixture="<REAPER_PROJECT 0.1\n TEMPO 112 4 4\n <TRACK\n NAME \"pad\"\n >\n>\n";
  try{
   delay.Stop();selected=null;data=new(){Motion="静止",Guided45=true,Paused30=true};
   night=true;Width=1280;Height=825;modified=false;UpdateMotion();SetOwner45();Paint();
   var now=DateTime.Now;
   var names=new[]{"云间手札","黄昏的灯塔","远海","雪落之前","琥珀","森林来信","未完成的画","风筝","黑曜石","星夜","风过山林","候鸟","远方的你","空中花园","海风","灯火","暮光","拥抱明天","时光"};
   for(int i=0;i<names.Length;i++){
    var file=Path.Join(here,names[i]+".rpp");File.WriteAllText(file,fixture);
    File.SetLastWriteTime(file,now.AddDays(i==12?-221:-i).AddMinutes(-5));
    var x=new TrackFile{FileName=file,Style40=new[]{"印象派","电子","流行","室内乐","游戏"}[i%5],Spine40=Leathers40[i%Leathers40.Length].Name,
     Purpose60=i%3==0?"正式作品":"练习",Pinned=i%5==0,Status=i==1?"已完成":i<3?"制作中":"草稿"};
    x.Refresh();data.Items.Add(x);
   }
   var a=data.Items[0];var b=data.Items[1];
   data.Ideas.Add(new(){Title="凌晨的海风",Text="隐私正文"});
   data.Listening40.Recent.Add("p:"+b.ProjectId);
   data.Journal40.Add(new(now.AddSeconds(-7),"完成",b.ProjectId,b.Title));
   data.Journal40.Add(new(now.AddSeconds(-8),"试听",b.ProjectId,b.Title));
   data.Journal40.Add(new(now.AddSeconds(-8),"试听",b.ProjectId,b.Title));
   data.Journal40.Add(new(now.AddHours(1),"完成",a.ProjectId,a.Title));
   data.Journal40.Add(new(now.AddSeconds(-9),"完成","其他书房","旧记录"));
   data.Journal40.Add(new(now.AddDays(-16),"修改",a.ProjectId,a.Title));
   await StartHome();
   ok(last==a&&RecentCards.Children.Count==4&&recentOverlay60.Children.Count==4,"近期只生成一行封面与悬停动作");
   ShiftRecent60(1);ok(recentOffset60==4&&recentPage60.Text.StartsWith("2"),"横向翻页与页码");
   ShiftRecent60(-1);ShiftRecent60(-1);ok(recentOffset60==0,"第一页停止向前翻");
   ChooseRecommendation40(b,PinAction40);delay.Stop();await homeWork301;
   ChooseRecommendation40(a,PinAction40);delay.Stop();await homeWork301;
   ok(last==a&&IsHomePin40(b)&&PinnedWorks60().Count==2,"多个主作品保持并可切换");
   ok(ShelfQuery40(data,"用途","正式作品","").Count()==7,"书架按确认用途筛选");
   Layout60();var prior=editOrder40.ToArray();
   ok(ShiftTile60("recent","resume")&&editOrder40[0]=="recent"&&!ShiftTile60("错误","recent"),"拖动按键值调整首页顺序并拒绝无效键");
   editWide60.Add("recent");DraftSlot60("整理资料");editWide60.Clear();editHidden40.Add("shelf");
   ok(DraftSlot60("音乐创作")&&slots60.Count==2&&data.Layouts60.Count==0,"布局在应用之前隔离");
   await Capture("首页布局");
   CloseHomeSettings40();ok(data.Layouts60.Count==0&&ShownHome40()[0]==prior[0],"取消布局不持久化");
   Layout60();DraftSlot60("日常");
   LoadSlot60(new(){Name="极简",Order=["resume","recent"],Hidden=order40.Skip(2).ToList(),Wide=["resume","recent"]});
   DraftSlot60("极简");ApplySections40();delay.Stop();await StartHome();
   ok(Scene.Height>260&&ShownHome40().Count==2&&RecentCards.Children.Count==3&&data.Layouts60.Count==2,"极简首页放大两栏并保留切换槽");
   await Capture("极简首页");
   var snap=JsonSerializer.Deserialize<ShelfData>(JsonSerializer.Serialize(data));
   ok(snap.MorePins60.Count==1&&snap.Layouts60.Count==2&&snap.WideKeys60.Count==2,"布局和固定列表可持久化");
   Layout60();LoadSlot60(slots60.Last());ApplySections40();delay.Stop();await StartHome();
   var card=GatherRoom60(a,now);
   ok(card.Current==a.Title&&card.Done==b.Title&&card.Heard==b.Title&&card.Idea=="凌晨的海风","书桌、完稿纪念卡、唱机和灵感墙使用本库有效记录");
   ok(card.Books.Length==18&&card.Books[0].Star,"壁柜显示真实收藏并限制可见书脊数量");
   ok(Festival60(new(2026,12,25),true)=="圣诞"&&Festival60(new(2026,12,25),false)=="","节日装饰可彻底关闭");
   data.Scene45.Season="冬";data.Scene45.Period="夜晚";
   Room60();await Capture("沉浸书房-夜");
   ok(IsRoom60&&roomTargets60.Count==10&&roomTargets60.All(t=>t.IsVisible&&t.ActualHeight>0),"插画房间十个真实可见入口");
   ok(air60.Children.Count==0&&!MovingRoom60,"静止档房间无循环动画");
   FocusScene45(true);data.Motion="完整";UpdateMotion();RefreshRoomMotion60();
   ok(MovingRoom60&&air60.Children.Count>1,"完整动效冬季粒子与灯晕");
   FocusScene45(false);ok(!MovingRoom60&&air60.Children.Count==0,"失焦后停止房间动效");
   FocusScene45(true);data.Motion="省电";UpdateMotion();
   ok(!MovingRoom60&&air60.Children.Count==0,"省电档关闭房间循环");
   data.Motion="静止";UpdateMotion();night=false;data.Scene45.Period="清晨";data.Scene45.Season="春";Width=940;Height=640;
   Paint();RefreshRoomTheme60();await Capture("沉浸书房-日");
   var window=roomTargets60[0];window.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   ok(Season50(now)=="夏"&&window!=roomTargets60[0],"窗户真实操作切换季节并重绘");
   delay.Stop();
   var album=SeasonLogFor60(now.Year,0,now);
   if(now.DayOfYear>1)ok(album.Heard==b&&album.Times==1&&album.First==b,"纪念册滤除重复、越界和未收录事件");
   if(now.DayOfYear>18)ok(album.Longest==a&&album.Days>=15,"修改跨度按真实记录日期计算");
   roomTargets60[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   ok(!IsRoom60&&section45=="纪念册 2.0","点按安格尔打开纪念册");
   Width=1280;Height=825;night=true;Paint();await Capture("纪念册");
   ok(data.Items.All(t=>File.ReadAllText(t.FileName)==fixture),"场景操作没有修改任何工程字节");
  }finally{
   delay.Stop();DismissMenu();data=original;selected=old;Width=w;Height=h;night=oldNight;modified=dirty;
   SetOwner45();Paint();UpdateMotion();HomePage(null,null);FocusScene45(IsActive);if(pending)delay.Start();
  }
 }
}
#endif
