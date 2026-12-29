// 5.0 空间导航。只在 InitScene45 时装配一次，老版页面、自动化控件和命令仍负责真正的业务。
// 使用独立字符串键持久化排序和隐藏偏好。译名变化、插入新入口、迁移旧书房都不会把旧位置套到别的功能上。
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace Angel;
public sealed partial class ShelfData{
 public List<string> SpaceOrder50 {get;set;}=[];
 public List<string> HideSpaces50 {get;set;}=[];
 public List<string> HideTools50 {get;set;}=[];
}

public partial class Study{
 sealed record Destination50(string Key,string Name,Action Open);
 sealed record Space50(string Key,string Name,Button Main,Button Toggle,Grid Row,Destination50[] Tools);
 readonly List<Space50> spaces50=[];
 string here50="home";
 bool listenFocus50;
 // 无干扰试听只临时改动窗口占位。不把隐藏侧栏误写成用户的折叠偏好，也不改变盲听或播放状态。
 public void ListenFocus50(bool active){
  if(active&&activePage!=ListenRoot)return;
  if(listenFocus50==active)return;
  listenFocus50=active;
  if(active){
   NavWidth45.Width=new GridLength(0);
   LeftNav.Visibility=FoldNav45.Visibility=Visibility.Collapsed;
   RetireMoment40();
  }else{
   LeftNav.Visibility=FoldNav45.Visibility=Visibility.Visible;
   NavLayout45();
  }
  Animate();
 }
 void OpenIdeas50(object sender,RoutedEventArgs e)=>Inspiration50();
 void OpenInbox50(object sender,RoutedEventArgs e)=>Inbox50();
 void OpenCustomize50(object sender,RoutedEventArgs e)=>Customize50();
 void BackClick50(object sender,RoutedEventArgs e)=>TravelTo45(true);
 void NextClick50(object sender,RoutedEventArgs e)=>TravelTo45(false);

 // 仅控制入口显示。隐藏游戏音效等功能不会删除既有项目、收回资料或禁用导入。
 public bool Shows50(string key)=>data?.HideTools50?.Contains(key)!=true;
 IEnumerable<Space50> Ordered50(IEnumerable<string> keys){
  var found=new HashSet<string>();
  foreach(var key in (keys??[]).Concat(spaces50.Select(x=>x.Key))){
   if(found.Add(key)&&spaces50.FirstOrDefault(x=>x.Key==key) is {} valid)yield return valid;
  }
 }
 Space50[] VisibleRooms50()=>Ordered50(data.SpaceOrder50)
  .Where(s=>s.Key=="home"||data.HideSpaces50?.Contains(s.Key)!=true).ToArray();
 TrackFile Current50()=>selected!=null&&data.Items.Contains(selected)?selected:
  last!=null&&data.Items.Contains(last)?last:data.Items.OrderByDescending(x=>x.Recent).FirstOrDefault();
 void Dossier50(){
  if(Current50() is {} item)OpenDossier(item);
  else{LibraryPage(null,null);Say("收录工程后，可以在作品档案查看版本关系。");}
 }
 void JumpHome50(string key){
  HomePage(null,null);
  if(!ShownHome40().Contains(key)){
   HomeSettings40();Say("这项栏目已隐藏，可以在自定义首页里恢复。");return;
  }
  Dispatcher.InvokeAsync(()=>{if(activePage==Landing)Block40(key).BringIntoView();},DispatcherPriority.Loaded);
 }
 void InitSpaces50(){
  NavSpaces50.Children.Clear();
  void Set(Button button,string glyph,string title){
   AddNav45(button,glyph,title);
   var stack=(StackPanel)button.Content;
   ((TextBlock)stack.Children[1]).Text=title;
  }
  void Space(string key,string title,string icon,Button button,params Destination50[] tools){
   Set(button,icon,title);
   var row=new Grid();
   var arrow=new Button{Style=(Style)Resources["link"],FontFamily=new FontFamily("Segoe MDL2 Assets"),Content="\uE70D",
    HorizontalAlignment=HorizontalAlignment.Right,FontSize=11,Padding=new Thickness(9,6,9,6),Margin=new Thickness(0,2,4,2),
    MinWidth=30,ToolTip=title+"里的功能"};
   AutomationProperties.SetName(arrow,"展开"+title+"功能");
   row.Children.Add(button);row.Children.Add(arrow);
   var space=new Space50(key,title,button,arrow,row,tools);spaces50.Add(space);
   arrow.Click+=(_,_)=>SpaceMenu50(space);
   button.PreviewMouseRightButtonDown+=(_,e)=>{e.Handled=true;SpaceMenu50(space);};
   button.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Down){e.Handled=true;SpaceMenu50(space);}};
  }
  Space("home","书房","\uE80F",Desk,
   new("world","沉浸书房",Room60),new("ask70","安格尔助手",Assistant70),new("quick70","常用操作",QuickDesk70),
   new("daily70","收工与回访",Recap70),new("edition","首页布局",Layout60),
   new("resume","继续创作",()=>JumpHome50("resume")),new("recent","最近的作品",()=>JumpHome50("recent")),
   new("reminder","书房提醒",()=>JumpHome50("reminder")),new("today","收件箱",Inbox50),
   new("routine","安格尔的日常",Daily50),new("layout","自定义首页",()=>{HomePage(null,null);HomeSettings40();}),
   new("decor","场景与外观",Appearance45));
  Space("works","作品","\uE838",WorksNav45,
   new("work70","作品总览",Desk70),new("watch70","资料监视",WatchDesk70),
   new("purpose","工程用途",Context60),new("story","创作关系",StoryPage60),
   new("library","工程库",()=>LibraryPage(null,null)),new("version","档案与版本树",Dossier50),
   new("board","工程看板",()=>BoardPage(null,null)),new("client","委托与人员",()=>StartWorks45(Current50(),2)),
   new("album","专辑",()=>StartWorks45(Current50(),5)),new("cue","影视 Cue",()=>StartWorks45(Current50(),3)),
   new("game","游戏音效",()=>StartWorks45(Current50(),4)),new("timeline","作品时间线",Timeline50));
  Space("listen","留声室","\uE8D6",ListenNav,
   new("play","试听队列",()=>ListenFrom(null)),new("review","审听",()=>OpenReview45(Current50())),
   new("fine70","多版精听",CompareSound70),new("replies70","反馈轮次",FeedbackSound70),new("deliver70","交付预检",DeliverySound70),
   new("lab","审听报告",SoundLab60),new("clientreview","客户审听",ClientReview60),
   new("reference","参考曲库",ReferenceShelf50),new("comments","批注",ReviewDesk50));
  Space("ideas","灵感阁","\uE82F",Notes,
   new("wall","灵感墙",Wall60),new("recall","灵感回访",RediscoverPage60),
   new("ideas","灵感簿",()=>IdeasPage(null,null)),new("scraps","零散素材与参考资料",Inspiration50),
   new("voice","哼唱快录",VoiceDialog30));
  Space("stacks","藏书室","\uE8F1",StacksNav40,
   new("shelves","实体书架",OpenStacks40),new("immersive","沉浸书架",Immersive50),
   new("portfolio","作品集",()=>StartWorks45(Current50(),8)),new("calendar","创作日历",OpenCalendar40),
   new("album60","纪念册 2.0",Album60),new("memory","创作纪念册",MemoryBook70));
  Space("manage","管理","\uE713",ManageNav45,
   new("manage","书房管理",Manage45),new("class","智能分类",Classes40),new("health","工程整理与健康检查",()=>OrganizerPage(null,null)),
   new("prefs70","运行偏好",Runtime70),new("drill70","备份演练",SafeDesk70),new("sync70","离线同步",SyncDesk70),new("patch70","便携更新",UpdateDesk70),
   new("port","可移植性",Portability60),new("rescue","灾难恢复",Rescue60),new("activity","任务与通知",Activity60),
   new("backup","归档与备份",()=>VaultPage(null,null)),new("move","迁移",MovePage50),
   new("delivery","交付管理",()=>DeliveryPage40(Current50())),new("history","操作历史",()=>HistoryPage45(false)),
   new("trash","回收站",()=>HistoryPage45(true)),new("settings","设置",()=>SettingsPage(null,null)));
  Set(InboxNav50,"\uE715","收件箱");Set(CustomizeNav50,"\uE71D","自定义空间");
  Set(SettingsNav,"\uE8D4","设置");
  PreviewKeyDown+=SpaceKeys50;
 }
 void SpaceMenu50(Space50 space){
  var tools=space.Tools.Where(t=>Shows50(t.Key)).ToList();
  // 收起侧栏仍可通过右键或键盘向下方向键展开二级菜单。
  tools.Add(new("configure","自定义空间…",Customize50));
  var anchor=space.Toggle.IsVisible?space.Toggle:space.Main;
  Menu(anchor,tools.Select(t=>t.Name),name=>tools.First(t=>t.Name==name).Open());
 }
 void SpaceKeys50(object sender,KeyEventArgs e){
  if(Curtain40.IsVisible||Sheet.IsVisible||openMenu!=null||e.Handled)return;
  Key k=e.Key==Key.System?e.SystemKey:e.Key;
  if(k==Key.Escape&&immersed50){e.Handled=true;ExitImmersive50();return;}
  if(immersed50&&Keyboard.Modifiers==ModifierKeys.None&&k is Key.PageUp or Key.PageDown or Key.Left or Key.Right){
   e.Handled=true;BrowseBooks50(k==Key.PageUp?-2:k==Key.PageDown?2:k==Key.Left?-1:1);return;
  }
  if(Keyboard.Modifiers!=ModifierKeys.Alt||e.IsRepeat||Keyboard.FocusedElement is TextBox)return;
  if(k is Key.Left or Key.Right){e.Handled=true;TravelTo45(k==Key.Left);return;}
  int at=(int)k-(int)Key.D1;
  if(at<0||at>=6||VisibleRooms50().ElementAtOrDefault(at) is not {} space)return;
  space.Main.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;
 }
 void DrawSpaces50(){
  var visible=VisibleRooms50();NavSpaces50.Children.Clear();
  int pos=0;bool folded=Look45.Folded;
  foreach(var space in visible){
   NavSpaces50.Children.Add(space.Row);
   space.Row.Margin=new Thickness(0,0,0,3);
   space.Toggle.Visibility=folded?Visibility.Collapsed:Visibility.Visible;
   space.Main.Height=Look45.Density switch{"紧凑"=>32,"宽松"=>38,_=>35};
   space.Main.ToolTip=space.Name+"　Alt + "+(++pos)+"\n右键或按 ↓ 展开功能";
  }
  InboxNav50.Visibility=Shows50("today")?Visibility.Visible:Visibility.Collapsed;
  HighlightSpaces50();
 }
 void RouteSpace50(FrameworkElement page,Button nav){
  here50=page==Landing?"home":page==Ideas?"ideas":page==ListenRoot?"listen":
    page==StacksRoot40||page==CalendarRoot40?"stacks":
    page==BoardRoot||page==Library||page==Details||page==Composer?"works":
    nav==SearchNav45?"search":nav==SettingsNav?"settings":"manage";
  HighlightSpaces50();
 }
 void MarkPanel50(string title){
  here50=title switch{
   "沉浸书房" or "安格尔助手" or "收工与回访" or "常用操作"=>"home","工程用途" or "创作关系" or "作品总览" or "资料监视"=>"works","纪念册 2.0"=>"stacks",
   "全局搜索"=>"search","收件箱"=>"inbox","作品时间线"=>"works","自定义空间"=>"custom","安格尔的日常"=>"home",
   _ when title.Contains("灵感")||title.Contains("零散")=>"ideas",
   "多版精听" or "反馈轮次"=>"listen",
   _ when title.Contains("参考曲")||title.Contains("批注")||title.Contains("审听")=>"listen",_=>"manage"};
  HighlightSpaces50();
 }
 void HighlightSpaces50(){
  if(spaces50.Count==0)return;
  void Mark(Button b,bool on){
   if(on)b.SetResourceReference(BackgroundProperty,"selected");else b.Background=Brushes.Transparent;
   b.SetResourceReference(ForegroundProperty,on?"coral":"ink");
  }
  foreach(var s in spaces50){
   Mark(s.Main,here50==s.Key);s.Toggle.SetResourceReference(ForegroundProperty,here50==s.Key?"coral":"sub");
  }
  Mark(SettingsNav,here50=="settings");Mark(CustomizeNav50,here50=="custom");Mark(InboxNav50,here50=="inbox");
  SpaceLabel50.Text=spaces50.FirstOrDefault(s=>s.Key==here50)?.Name??(here50 switch{
   "search"=>"搜索","inbox"=>"收件箱","settings"=>"设置","custom"=>"自定义空间",_=>"书房"});
  BackNav50.IsEnabled=back45.Count>0;NextNav50.IsEnabled=forward45.Count>0;
 }
}
