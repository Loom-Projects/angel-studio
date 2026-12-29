// 书房主界面的公共入口，负责导航、首页与角色帧。书架和窗口适配在 Visual30 中，
// 缩略图缓存由 Visual30Covers 管理。这里只读取工程摘要，所有创作文件都保留在原位置。
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Threading;
using System.Text.Json.Serialization;
using Shape=System.Windows.Shapes.Path;
namespace Angel;

public sealed partial class TrackFile {
 public string Cover {get;set;}="";
 public string Audio {get;set;}="";
 public string Family {get;set;}="";
 [JsonIgnore] public string Caption=>(Status=="未分类"?Group==""?"工程":Group:Status)+"   ·   "+DateLabel;
 // 大工程库避免让每项永久持有封面位图。屏幕上的控件持有强引用，不可见时交给 GC 回收。
 [JsonIgnore] public Brush Jacket=>CachedJacket30();
 WeakReference<Brush> cached;
 string imageKey30;
 public void ClearCover(){cached=null;imageKey30=null;}
 public static BitmapImage LoadArt(string path,int size){
  var pic=new BitmapImage();pic.BeginInit();pic.CacheOption=BitmapCacheOption.OnLoad;
  using var fs=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
  pic.StreamSource=fs;pic.DecodePixelWidth=size;pic.EndInit();pic.Freeze();return pic;
 }
 Brush GeneratedCover30(){
  // 工程名相同就保留原先的封面纹样。由向量绘制的默认封面无需落盘。
  int seed=(int)(Title.Aggregate(2166136261u,(v,c)=>unchecked((v^c)*16777619))&0x7fffffff);
  var r=new Random(seed);
  string[] colors={"582337 ED7A65 FFE7AA","1C4145 65ABA2 FFF0BD","442645 AA6988 FDD7C1","732036 D94652 FFDEA4","35304B 8A8EB7 F7DDC5","593F38 BF8658 FFE5AD","233047 49849F E9D2CA","503448 DD8B8B FFE9D6"};
  var palette=colors[r.Next(colors.Length)].Split().Select(x=>(Color)ColorConverter.ConvertFromString("#"+x)).ToArray();
  var g=new DrawingGroup();
  using(var dc=g.Open()){
   dc.DrawRectangle(new LinearGradientBrush(palette[0],palette[1],r.Next(150)),null,new Rect(0,0,400,240));
   var pale=new SolidColorBrush(palette[2]);
   int x=r.Next(85,322),y=r.Next(64,138);
   int motif=r.Next(4);
   if(motif==1){
    var center=new Point(x,123);
    dc.DrawEllipse(new SolidColorBrush(palette[0]),null,center,105,105);
    dc.PushOpacity(.42);
    for(int i=0;i<17;i++)dc.DrawEllipse(null,new Pen(pale,i%4==0?1.3:.45),center,36+i*4,36+i*4);
    dc.Pop();
    dc.DrawEllipse(new SolidColorBrush(palette[1]),new Pen(pale,1.3),center,33,33);
    dc.DrawEllipse(pale,null,center,5,5);
   }else if(motif==2){
    for(int i=0;i<15;i++){
     dc.PushOpacity(.22+i*.042);
     var wave=new StreamGeometry();
     using(var ctx=wave.Open()){
      ctx.BeginFigure(new Point(0,125),false,false);
      for(int j=0;j<=400;j+=2){
       double z=(j-x)*.019+i*.145;
       double height=(Math.Cos(z)*66+Math.Sin(z*2.4)*20)*Math.Sin(j*Math.PI/400);
       ctx.LineTo(new Point(j,130+height+i*2.5-18),true,false);
      }
     }
     dc.DrawGeometry(null,new Pen(pale,1.6),wave);dc.Pop();
    }
   }else if(motif==3){
    for(int i=0;i<17;i++){
     dc.PushTransform(new RotateTransform(i*360d/17,x,116));
     dc.PushOpacity(.61);
     dc.DrawEllipse(null,new Pen(pale,1.3),new Point(x+16,68),19,56);
     dc.DrawEllipse(null,new Pen(pale,.8),new Point(x,82),12,38);
     dc.DrawEllipse(pale,null,new Point(x+8,15),2.6,2.6);
     dc.Pop();dc.Pop();
    }
    dc.DrawEllipse(pale,null,new Point(x,116),8,8);
   }else{
   dc.DrawEllipse(pale,null,new Point(x,y),26,26);
   dc.PushOpacity(.44);
   for(int i=0;i<6;i++)dc.DrawEllipse(null,new Pen(pale,i==0?1.8:.75),new Point(x,y),34+i*10,34+i*10);
   dc.Pop();
   }
   dc.PushOpacity(.68);
   for(int i=0;i<62;i++)dc.DrawEllipse(pale,null,new Point(r.Next(400),r.Next(240)),.9,.9);
   dc.Pop();
   if(motif==0)for(int i=0;i<3;i++){
    double a=r.NextDouble()*4,b=r.NextDouble()*3;
    var line=new StreamGeometry();using(var ctx=line.Open()){
     ctx.BeginFigure(new Point(0,240),true,true);
     for(int j=0;j<=400;j+=4)ctx.LineTo(new Point(j,142+32*i+Math.Sin(j*.014+a)*25+Math.Sin(j*.032+b)*9),true,false);
     ctx.LineTo(new Point(400,240),false,false);
    }
    dc.PushOpacity(.52+i*.18);dc.DrawGeometry(new SolidColorBrush(palette[0]),new Pen(pale,1.2),line);dc.Pop();
   }
  }
  g.ClipGeometry=new RectangleGeometry(new Rect(0,0,400,240));
  var brush=new DrawingBrush(g){Stretch=Stretch.UniformToFill};brush.Freeze();return brush;
 }
}

public partial class Study {
 FrameworkElement activePage;
 TrackFile last,old;
 string pending,restPose="ready",pose="";
 int frame,gesture,homeSerial;
 bool full=>data.Motion=="完整";
 readonly DispatcherTimer animator=new(){Interval=TimeSpan.FromMilliseconds(67)};
 readonly Dictionary<string,BitmapSource> frames=new();
 // Dictionary 可复用空槽，枚举时的第一项并不代表最早读入的帧。
 // 额外保留一条 FIFO，最近三个 30 帧动作可循环复用，不随切换页数增加内存。
 readonly Queue<string> frameOrder30=new();
 DataTemplate rowTemplate;
 ItemsPanelTemplate rowPanel;
 void InitStudio(){
  void Nav(Button b,string glyph,string title){
   var stack=new StackPanel{Orientation=Orientation.Horizontal};
   stack.Children.Add(new TextBlock{FontFamily=new FontFamily("Segoe MDL2 Assets"),Text=glyph,FontSize=16,Width=34});
   stack.Children.Add(new TextBlock{Text=title,FontSize=15});b.Content=stack;
   System.Windows.Automation.AutomationProperties.SetName(b,title);
  }
  Nav(Desk,"\uE80F","首页");Nav(Projects,"\uE8F1","工程库");Nav(BoardNav,"\uE8FD","工程看板");
  Nav(Tidy,"\uE9D9","工程整理");Nav(ListenNav,"\uE8D6","留声室");Nav(Notes,"\uE70B","灵感簿");
  Nav(Storage,"\uE8B7","归档与备份");Nav(New,"\uE710","新建工程");Nav(AddLocal,"\uE8E5","添加本地工程");
  Nav(StacksNav40,"\uE8F1","藏书室");Nav(CalendarNav40,"\uE787","创作日历");
  Nav(DeliveryNav40,"\uE898","交付管理");Nav(ClassNav40,"\uE8B7","智能分类");
  Nav(SettingsNav,"\uE713","设置");
  for(int i=0;i<7;i++){
   var leaf=new Shape{Data=Geometry.Parse("M 18,22 Q -2,8 18,2 Q 29,11 18,22 M 18,22 Q 12,12 18,2"),StrokeThickness=1.2,RenderTransform=new RotateTransform(i*360d/7,18,22)};
   leaf.SetResourceReference(Shape.StrokeProperty,"accent");Emblem.Children.Add(leaf);
  }
  rowTemplate=Shelf.ItemTemplate;rowPanel=Shelf.ItemsPanel;ViewMode();
  animator.Tick+=(_,_)=>{CheckMood30();frame=frame%30+1;DrawFrame();};
  IsVisibleChanged+=(_,_)=>Animate();StateChanged+=(_,_)=>Animate();
  Closed+=(_,_)=>{animator.Stop();RetireMoment40();StopAudio();analysis?.Cancel();heroRead?.Cancel();};
  Volume.Value=data.Volume;
  UpdateMotion();InitPlayer();
 }
 void ViewMode(){
  Shelf.ItemTemplate=data.Cards?(DataTemplate)Resources["jacket"]:rowTemplate;
  Shelf.ItemsPanel=data.Cards?(ItemsPanelTemplate)Resources["wrap"]:rowPanel;
  Columns.Visibility=data.Cards?Visibility.Collapsed:Visibility.Visible;
  Cards.Content=data.Cards?"列表视图":"封面视图";
 }
 void SwitchView(object s,RoutedEventArgs e){
  var keep=selected;data.Cards=!data.Cards;ViewMode();RefreshList(keep);Save();Transition(Shelf);
 }
 void MotionMenu(object s,RoutedEventArgs e)=>Menu(Motion,["完整","省电","轻量","静止"],v=>{data.Motion=v;UpdateMotion();Save();});
 void UpdateMotion(){
  Motion.Content="动效 · "+data.Motion+"  ▾";
  Animate();RefreshCompanion40();
  if(!full&&pose!="rec"&&pose!="playing")Pose(restPose);
  if(!full){frame=1;DrawFrame();}
 }
 void Animate(){
  // 模态操作、最小化、失焦时暂停场景。角色隐藏后仍允许首页的独立环境动效运行。
  bool active=IsVisible&&!away45&&!immersed50&&!listenFocus50&&WindowState!=WindowState.Minimized&&Curtain40.Visibility!=Visibility.Visible;
  bool run=full&&active;
  // 省电只以约 2 fps 更新当前角色，环境层和循环呼吸保持静止。轻量与静止都没有循环计时器。
  bool low=data.Motion=="省电";
  animator.Interval=TimeSpan.FromMilliseconds(low?500:67);
  animator.IsEnabled=active&&(full||low)&&Look45.Actor!="隐藏"&&!Look45.Folded;
  if(initialized45){dayPart45.IsEnabled=active;DrawProps50();}
  if(!IsVisible||WindowState==WindowState.Minimized)RetireMoment40();
  if(run&&activePage==Landing&&Scene.IsVisible){if(Petals.Children.Count==0)Drift();}else Petals.Children.Clear();
  UpdateLamp30(run&&activePage==Landing&&Scene.IsVisible);
  RefreshRoomMotion60();
 }
 void Pose(string name){
  if(pose==name)return;
  pose=name;frame=1;DrawFrame();DrawProps50();
 }
 void DrawFrame(){
  if(pose=="")return;
  // listening 是手选的日常形象，playing 才表示真实设备正在播放。二者共用同一套原画。
  var key=Path.Combine(art,"anim",pose=="listening"?"playing":pose,$"frame_{frame:D4}.png");
  try{
   if(!frames.TryGetValue(key,out var picture)){
    // 连续切换页面时按插入顺序逐个淘汰，避免清空整个当前动作造成卡顿。
    picture=TrackFile.LoadArt(key,220);
    if(frameOrder30.Count>=90)frames.Remove(frameOrder30.Dequeue());
    frames[key]=picture;
    frameOrder30.Enqueue(key);
   }
   Angel.ImageSource=picture;
  }catch{animator.Stop();}
 }
 void TouchAngel(object s,MouseButtonEventArgs e){
  // 录音和播放动作由实际音频设备驱动，不让普通点按错误地提示正在录音。
  string[] gestures={"petal","hairpin","surprise","yawn","loop","pause",restPose};
  BriefGesture30(gestures[gesture++%gestures.Length]);
  Moment40("touch");
 }
 void Transition(FrameworkElement page){
  if(page==null||data.Motion=="静止")return;
  page.BeginAnimation(OpacityProperty,new DoubleAnimation(.48,1,TimeSpan.FromMilliseconds(210)){FillBehavior=FillBehavior.Stop});
  if(!full)return;
  var move=new TranslateTransform();page.RenderTransform=move;
  move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(8,0,TimeSpan.FromMilliseconds(260)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
 }
 void BackgroundArt(){
  var bg=((SolidColorBrush)Resources["panel"]).Color;
  Backdrop.Background=new ImageBrush(SceneCover70(night).GetAwaiter().GetResult()){
   Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Top,Viewbox=new Rect(0,.108,1,.68),ViewboxUnits=BrushMappingMode.RelativeToBoundingBox,
   RelativeTransform=new ScaleTransform(night?-1:1,1,.5,.5)};
  Color alpha(byte n)=>Color.FromArgb(n,bg.R,bg.G,bg.B);
  Tint.Background=new LinearGradientBrush(new GradientStopCollection{new(bg,0),new(alpha(241),.34),new(alpha(181),.5),new(alpha(12),.68),new(alpha(16),1)},0);
 }
 void Drift(){
  Petals.Children.Clear();
  if(!full||!IsVisible||away45||Curtain40.IsVisible||activePage!=Landing||!Scene.IsVisible||WindowState==WindowState.Minimized)return;
  if(Atmosphere45())return;
  var random=new Random(27);
  for(int i=0;i<10;i++){
   double h=random.Next(5,12);
   var leaf=new Shape{Data=Geometry.Parse("M0,1 Q11,0 8,6 Q6,10 0,1"),Width=h,Height=h*.7,Stretch=Stretch.Fill,Opacity=.22+random.NextDouble()*.38};
   leaf.SetResourceReference(Shape.FillProperty,i%3==0?"gold":"accent_l");
   var rot=new RotateTransform(0,h/2,h/2);var move=new TranslateTransform();
   leaf.RenderTransform=new TransformGroup{Children={rot,move}};
   Canvas.SetLeft(leaf,Math.Max(630,Scene.ActualWidth)*(.41+random.NextDouble()*.61));Petals.Children.Add(leaf);
   var duration=TimeSpan.FromSeconds(8+random.NextDouble()*9);
   var offset=TimeSpan.FromSeconds(-random.NextDouble()*duration.TotalSeconds);
   DoubleAnimation drift(double from,double to)=>new(from,to,duration){RepeatBehavior=RepeatBehavior.Forever,BeginTime=offset};
   move.BeginAnimation(TranslateTransform.YProperty,drift(-24,Scene.Height+18));
   move.BeginAnimation(TranslateTransform.XProperty,drift(0,-random.Next(42,110)));
   rot.BeginAnimation(RotateTransform.AngleProperty,drift(i*47,i*47+355));
  }
 }
 void ShowPage(FrameworkElement page,Button nav,string mood){
  if(immersed50)ExitImmersive50(false);
  if(listenFocus50&&page!=ListenRoot)ListenFocus50(false);
  CacheScroll60();RememberRoute45(page);
  // 各页共享底部状态行和物理输出设备。先释放旧页，再允许下个页面创建播放器。
  if(activePage==ListenRoot&&page!=ListenRoot)LeaveListen30();
  if(page!=Landing&&CustomHome40.IsVisible)CloseHomeSettings40();
  if(page!=Finder)LeaveFinder();
  if(page!=Organizer)checkJob?.Cancel();
  if(page!=Details){StopAudio();analysis?.Cancel();}
  if(page!=Landing){homeSerial++;heroRead?.Cancel();}
  foreach(var v in new FrameworkElement[]{Library,Composer,Landing,Details,Ideas,Organizer,Vault,Finder,AlignmentPage,BoardRoot,ListenRoot,SettingsRoot,StacksRoot40,CalendarRoot40,DeliveryRoot40,ClassRoot40})v.Visibility=v==page?Visibility.Visible:Visibility.Collapsed;
  foreach(var b in new[]{SearchNav45,WorksNav45,ManageNav45,Desk,Projects,New,Notes,Tidy,Storage,BoardNav,ListenNav,SettingsNav,StacksNav40,CalendarNav40,DeliveryNav40,ClassNav40}){
   if(b==nav){b.SetResourceReference(BackgroundProperty,"selected");b.SetResourceReference(ForegroundProperty,"coral");}
   else{b.Background=Brushes.Transparent;b.SetResourceReference(ForegroundProperty,"ink");}
  }
  activePage=page;RestoreScroll60(page);restPose=mood;RouteSpace50(page,nav);ResetMood30();Transition(page);Animate();Count.Text="";
  if(page==Library)Count.Text=Shelf.Items.Count+" / "+data.Items.Count+" 个工程";
 }
 void HomePage(object s,RoutedEventArgs e){
  ShowPage(Landing,Desk,"ready");Landing.ScrollToHome();
  Scene.SizeChanged-=SceneResized;Scene.SizeChanged+=SceneResized;
  var now=DateTime.Now;
  Welcome.Text=(now.Hour switch{<5=>"夜深了",<11=>"早上好",<14=>"中午好",<18=>"下午好",_=>"晚上好"})+"，欢迎回来";
  Today.Text=now.ToString("yyyy 年 M 月 d 日     dddd",CultureInfo.GetCultureInfo("zh-CN"));
  LayoutHome40();RefreshCompanion40();
  // 首页候选保留原索引顺序，由后台检查空白母带模板。所有回填都受当前页面序号保护。
  BeginHome301();
  pending=new[]{"待交付","待修改","制作中","草稿","离线","未分组"}.FirstOrDefault(v=>data.Items.Any(x=>Matches(v,x)))??"全部工程";
  Reminder.Text=data.Items.Count==0?"从新建工程开始，或添加本机工程。":data.Items.Count(x=>Matches(pending,x))+" 个工程"+(pending=="全部工程"?"已收录":pending)+"    ·    "+data.Ideas.Count+" 条灵感";
  Shuffle(null,null);Count.Text=data.Items.Count+" 个工程";
  FillSections40();Moment40("welcome");
  Say("Ctrl + F   搜索工程     ·     拖入 RPP 或文件夹即可收录");
 }
 bool Matches(string v,TrackFile x)=>v switch{"全部工程"=>true,"离线"=>x.Modified==default,"未分组"=>x.Group=="",_=>x.Status==v};
 void SceneResized(object s,SizeChangedEventArgs e){Drift();RenderVolumes30();}
 CancellationTokenSource heroRead;
 async void HeroInfo(TrackFile x,int serial){
  if(x==null)return;
  heroRead?.Cancel();heroRead=new();
  var info=await Scan(x.FileName,heroRead.Token);
  if(serial==homeSerial&&info.Ok)LastInfo.Text=info.Short;
 }
 void LastArchive(object s,RoutedEventArgs e){if(last!=null)OpenDossier(last);}
 void ContinueClick(object s,RoutedEventArgs e){
  // 继续创作只调用经核实的工作台交接入口；“普通打开”在首页另有独立按钮。
  if(last!=null&&last.Modified==default)GoTo(last);
  else if(last!=null)Continue45(last);
  else if(data.Items.Any(i=>i.Modified!=default&&Excluded40(i)))HomeSettings40();
  else Folder(null,null);
 }
 void Review(object s,RoutedEventArgs e){
  if(data.Items.Count==0){Folder(null,null);return;}
  if(data.Items.Any(x=>x.Urgent30)){OpenCalendar40();return;}
  ResetView();filter=pending;Filter.Content=pending+" ▾";RefreshList();
 }
 void AllProjects(object s,RoutedEventArgs e)=>ResetView();
 void Shuffle(object s,RoutedEventArgs e){
  var pool=data.Items.Where(x=>x.Modified!=default&&x!=last&&!BlankHome301(x)&&!Excluded40(x)).OrderBy(x=>x.Modified).Take(Math.Max(2,data.Items.Count/2)).ToList();
  if(pool.Count>1)pool.Remove(old);
  old=pool.Count==0?null:pool[Random.Shared.Next(pool.Count)];
  Rediscover.Content=old==null?"添加一份旧工程   →":old.Title+"   ·   "+old.DateLabel+"   →";
  Rediscover.ToolTip=old?.FileName;
 }
 void RediscoverClick(object s,RoutedEventArgs e){if(old==null)Browse(null,null);else GoTo(old);}
 void GoTo(TrackFile item){
  // 断开的外置盘仍保留书脊。离线项交给工程库重新定位，避免误以为正在加载空工程。
  if(item.Modified==default){
   LibraryPage(null,null);filter="全部工程";Filter.Content=filter+" ▾";Query.Clear();RefreshList(item);
   Say("这部作品目前离线，可用「重新定位」更新工程路径。");return;
  }
  filter="全部工程";Filter.Content=filter+" ▾";Query.Clear();RefreshList(item);
  InspectClick(null,null);
 }
}
