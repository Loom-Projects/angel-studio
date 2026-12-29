#if DEBUG
// 只使用 Visual30Tests 在 QA 下建立的 RPP 夹具。操作后立即暂停持久化计时器，不触发音频、工作台或真实备份。
using System.Windows;
using System.Windows.Controls;
using System.Text.Json;

namespace Angel;
public partial class Study{
 async Task TestHome40(Action<bool,string> check){
  if(!root.Contains("StudyQA23",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("请在 QA 目录中测试。");
  async Task Capture(string name){await Task.Delay(315);UpdateLayout();Shot("40-"+name);}
  async Task Refresh(){
   delay.Stop();HomePage(null,null);await homeWork301;UpdateLayout();
  }
  async Task Choose(TrackFile x,string action){
   ChooseRecommendation40(x,action);delay.Stop();await homeWork301;UpdateLayout();
  }
  void Mode(string value){SetCompanion40(value);delay.Stop();}
  void Apply(){ApplySections40();delay.Stop();UpdateLayout();}
  var first=data.Items[0];var pinned=data.Items[1];var urgent=data.Items[2];var complete=data.Items[4];
  var status=data.Items.Select(x=>x.Status).ToArray();
  var stars=data.Items.Select(x=>x.Pinned).ToArray();
  first.Note="副歌保留一小节呼吸，钢琴尾奏渐慢。";
  first.ProjectTasks=[new(){Name="确认曲式",Done=true},new(){Name="导出弦乐分轨",Done=true},new(){Name="复听尾奏"}];
  data.Ideas.Add(new Idea{Title="海风与木管的动机",Text="留出两拍，再让长笛进入。"});
  complete.DueDate=DateTime.Today.AddDays(-9);
  await Refresh();
  check(last==first&&NoteLine40.Text.Contains("副歌")&&TaskSummary40.Text.Contains("2/3")&&Math.Abs(TaskMeter40.Width-52)<.1,
   "续写卡显示备注和真实任务进度，成品不会因交付期过往被误推");
  check(HomeTasks40.IsVisible&&PreviewHome40.IsVisible&&LatestFile.IsVisible&&Continue.IsEnabled,
   "续写卡同时提供任务、试听、档案和继续入口");
  urgent.DueDate=DateTime.Today.AddDays(1);await Refresh();
  check(last==urgent&&Reminder.Text.Contains("1 个工程"),"即将到期的未完成工程优先于普通待办");
  await Choose(pinned,PinAction40);check(last==pinned&&IsHomePin40(pinned),"首页手动固定优先于到期推荐");
  await Choose(pinned,SnoozeAction40);
  check(last==urgent&&!IsHomePin40(pinned)&&pinned.SnoozeHomeUtc40>DateTime.UtcNow.AddDays(6)&&Excluded40(pinned),
   "暂不推荐七天并取消固定");
  await Choose(urgent,NeverAction40);
  check(last==first&&urgent.NeverHome40&&Excluded40(urgent),"永久不推荐并回落到下一项");
  pinned.SnoozeHomeUtc40=DateTime.UtcNow.AddSeconds(-5);
  check(!Excluded40(pinned),"暂停期满自动恢复资格");
  var saved=JsonSerializer.Deserialize<ShelfData>(JsonSerializer.Serialize(data));
  check(saved.Items[2].NeverHome40&&saved.Items.Count==data.Items.Count,"排除偏好序列化后保留原工程");
  check(status.SequenceEqual(data.Items.Select(x=>x.Status))&&stars.SequenceEqual(data.Items.Select(x=>x.Pinned)),
   "首页偏好不改进度与收藏");

  // 以实际 WPF 布局验证按钮、窄窗和各栏目次序；用户取消编辑时不得写入排序。
  HomeSettings40();ChangeHomeOrder40(1,-1);editHidden40.Add("old");
  await Capture("栏目设置");
  check(CustomHome40.IsVisible&&editOrder40[0]=="recent"&&ShownHome40()[0]=="resume","编辑期间原布局保持不变");
  var settings=(StackPanel)CustomHome40.Child;
  var options=(StackPanel)settings.Children[settings.Children.Count-1];
  ((Button)options.Children[options.Children.Count-1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  check(openMenu?.IsOpen==true,"自定义首页的推荐偏好菜单可单击打开");DismissMenu();
  Apply();
  check(ShownHome40()[0]=="recent"&&!OldBlock40.IsVisible&&Sections40.Children[0]==RecentBlock40,"应用排序并隐藏旧作栏目");
  HomeSettings40();editOrder40=["shelf","ideas","stats","resume","listen","old","recent","reminder"];
  editHidden40=["recent","old"];Apply();
  await Capture("书架与统计");
  check(BooksBlock40.IsVisible&&StatsBlock40.IsVisible&&ListenBlock40.IsVisible&&!RecentBlock40.IsVisible,
   "隐藏最近作品后，书架、统计和试听独立可用");
  check(NormalizeHomeOrder40(["ideas","ideas","unknown"]).Count==order40.Length,
   "未知与重复栏目键不影响布局恢复");
  HomeSettings40();editOrder40=order40.ToList();editHidden40.Clear();Apply();
  await Choose(urgent,ResetAction40);check(last==urgent&&!Excluded40(urgent),"恢复已排除推荐");
  await Choose(first,PinAction40);
  data.Motion="完整";UpdateMotion();FocusScene45(true);await Refresh();nextMoment40=0;previousMoment40="";
  Moment40("backup",first.CardTitle30);
  string feedback=SpeechLine40.Text;
  check(momentTimer40.IsEnabled&&feedback.Contains("备份")&&PetalBurst40.Children.Count==6,
   "完整动效对备份事件给出限时台词和程序化花瓣");
  Moment40("missing","不应抢占");
  check(SpeechLine40.Text==feedback,"自动反馈限频，密集事件不挤占先前提示");
  Width=1240;Height=803;night=true;Paint();UpdateVisual30();await Capture("首页续写");
  check(Companion40.ActualHeight>=110&&Speech40.IsVisible,"常规尺寸下安格尔回应在角色区域可见");
  Mode("安静");nextMoment40=0;Moment40("archive","静默");
  check(!momentTimer40.IsEnabled&&Greeting40.Text=="","安静模式不主动提示");
  Moment40("touch");check(momentTimer40.IsEnabled&&SpeechLine40.Text!="","安静模式仍回应主动点按");
  Mode("无对话");Moment40("touch");
  check(!momentTimer40.IsEnabled&&SpeechLine40.Text==""&&Welcome.Text=="首页","无对话模式隐藏角色台词与问候");
  Mode("正常");data.Motion="静止";UpdateMotion();Moment40("touch");
  check(PetalBurst40.Children.Count==0&&!animator.IsEnabled,"静止模式无循环帧或粒子");
  Width=940;Height=640;night=false;Paint();UpdateVisual30();await Capture("首页续写-紧凑");
  check(Companion40.ActualHeight>=60&&Continue.IsVisible&&LatestFile.IsVisible&&PreviewHome40.IsVisible&&
     LatestFile.TranslatePoint(new Point(LatestFile.ActualWidth,0),Scene).X<Scene.ActualWidth*.60,
   "窄窗角色、试听、档案和续写操作不裁切");
  await Choose(first,ResetAction40);
  check(data.HomePin40==""&&last==urgent,"取消固定后重新按到期与任务排序");
  Mode("正常");RetireMoment40();
 }
}
#endif
