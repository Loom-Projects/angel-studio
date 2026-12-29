// 安格尔只消费已完成的操作事件，不监听音频、不启动外部程序、不向系统发送通知。
// 循环角色帧由 Studio 的唯一计时器驱动；本文件只为实际出现的一条短消息安排一次收尾。
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Shape=System.Windows.Shapes.Path;
namespace Angel;
public partial class Study{
 readonly DispatcherTimer momentTimer40=new(){Interval=TimeSpan.FromSeconds(9)};
 long nextMoment40;
 int greetingIndex40;
 string previousMoment40="";
 bool entryHint40;
 ShelfData companionOwner40;
 bool NoWords40=>data.CompanionMode40=="无对话";
 bool CanSpeak40=>!NoWords40&&data.CompanionMode40!="安静";

 void PortraitResized40(object sender,SizeChangedEventArgs e){
  // 在小窗和较长的导航栏下将取景框移向眼睛位置，文字切到悬停说明，不在头像上挤出半行字。
  if(Angel==null||Fade==null)return;
  Angel.AlignmentY=AlignmentY.Top;
  // 小窗缩掉画面底部的衣饰区域，保留眼睛上方的发饰。大窗继续展示整幅角色原画。
  Angel.Viewbox=e.NewSize.Height<150?new Rect(0,.08,1,.92):new Rect(0,0,1,1);
  Fade.Height=Math.Min(38,e.NewSize.Height*.22);
  if(Speech40!=null)Speech40.Visibility=e.NewSize.Height>=122&&momentTimer40.IsEnabled?Visibility.Visible:Visibility.Collapsed;
 }
 void AngelMenu40(object s,RoutedEventArgs e)=>AngelMode40((Button)s);
 void CompanionOptions40(object sender,MouseButtonEventArgs e){
  e.Handled=true;
  // 右键在任何工作页都可用，菜单锚定一个实际可见的入口，不靠屏外的首页按钮定位。
  AngelMode40(activePage==Landing?AngelButton40:SettingsNav);
 }
 void AngelMode40(Button anchor){
  string[] modes=["正常","安静","无对话"];
  string[] desc=["低频问候与操作反馈","仅在点按角色时回应","隐藏所有角色台词"];
  var choices=modes.Select((mode,i)=>((mode==data.CompanionMode40?"✓  ":"")+mode+"  ·  "+desc[i],mode)).ToDictionary(x=>x.Item1,x=>x.mode);
  Menu(anchor,choices.Keys.Concat(["安格尔的日常…","布置场景与外观…","翻阅创作纪念册…","首次使用引导…"]),key=>{
   if(key=="安格尔的日常…")Daily50();
   else if(key=="布置场景与外观…")Appearance45();
   else if(key=="翻阅创作纪念册…")MemoryBook70();
   else if(key=="首次使用引导…")Guide45();
   else SetCompanion40(choices[key]);
  });
 }
 void SetCompanion40(string mode){
  data.CompanionMode40=mode;RetireMoment40();RefreshCompanion40();Save();
 }
 void RefreshCompanion40(){
  if(data==null||Companion40==null)return;
  if(!ReferenceEquals(companionOwner40,data)){
   companionOwner40=data;greeted40=false;nextMoment40=0;previousMoment40="";greetingIndex40=0;RetireMoment40();
  }
  if(!full)ClearBurst40();
  if(!CanSpeak40||entryHint40&&data.Items.Count>0)RetireMoment40();
  AngelButton40.Content="安格尔  ▾";
  AngelButton40.ToolTip="互动 · "+data.CompanionMode40+"，动效 · "+data.Motion;
  var h=DateTime.Now.Hour;
  Welcome.Text=CanSpeak40?(h switch{<5=>"夜深了",<11=>"早上好",<14=>"中午好",<18=>"下午好",_=>"晚上好"})+"，欢迎回来":"首页";
  Greeting40.Text=CanSpeak40?GreetingText40():"";
  Greeting40.ToolTip=Greeting40.Text;
 }
 string GreetingText40(){
  int due=data.Items.Count(x=>x.Urgent30);
  if(due>0)return $"{due} 个工程临近交付";
  int work=data.Items.Count(x=>!x.Finished30&&OpenWork40(x));
  if(work>0)return $"{work} 部作品还有待办";
  if(data.Ideas.Count>0)return $"灵感簿里有 {data.Ideas.Count} 条记录";
  return data.Items.Count==0?"从第一份工程开始。":$"书架已收录 {data.Items.Count} 个工程";
 }
 string TouchLine40(){
  var options=new List<string>{GreetingText40()};
  var real=MemoryLine50(DateTime.Now);
  if(real!="")options.Insert(0,real);
  if(last!=null&&activePage==Landing)options.Add("接着写《"+last.CardTitle30+"》？");
  int finished=data.Items.Count(x=>x.Finished30);
  if(finished>0)options.Add("有 "+finished+" 部作品已完成，翻翻藏书室？");
  if(data.Ideas.Count>0)options.Add("灵感簿里有 "+data.Ideas.Count+" 条记录。");
  if(options.Count==1)options.Add("慢慢写，我在这里。");
  return options[greetingIndex40++%options.Count];
 }
 // 自动回应至少间隔 45 秒，首页问候在同一书房只触发一次。手动点按始终优先。
 // 外层操作可能来自后台线程，先调回 UI；窗口最小化时直接舍弃过期信息。
 bool greeted40;
 void Moment40(string kind,string title=""){
  if(!Dispatcher.CheckAccess()){
   if(!Dispatcher.HasShutdownStarted)Dispatcher.InvokeAsync(()=>Moment40(kind,title));
   return;
  }
  if(data==null||!IsLoaded||!IsVisible||away45||immersed50||listenFocus50||Curtain40.IsVisible||Look45.Actor=="隐藏"||Look45.Folded||WindowState==WindowState.Minimized||NoWords40||kind==null)return;
  bool user=kind=="touch";
  long now=Environment.TickCount64;
  if(!user&&(!CanSpeak40||now<nextMoment40||kind=="welcome"&&greeted40))return;
  string name=string.IsNullOrWhiteSpace(title)?"":"《"+title.Trim()+"》";
  (string line,string action)=kind switch{
   "touch"=>(TouchLine40(),""),
   "backup"=>(name+"备份好了。","render"),
   "complete"=>(name+"完成了，收进书架吧。","writing"),
   "missing"=>(name+"有缺失素材，去工程整理看看。","surprise"),
   "archive"=>(name+"已经归档。","reading"),
   "play"=>(name==""?"听听这一版。":"在听"+name+"。","loop"),
   "idle"=>("歇一会儿也好。",""),
   "welcome"=>(First40(MemoryLine50(DateTime.Now),data.Items.Count>0?"今天想从哪一首开始？":"把工程拖进来就好。"),Look45.Actor=="跟随工作"?"hairpin":""),
   _=>("","")
  };
  if(line==""||!user&&previousMoment40==line&&now<nextMoment40+135000)return;
  if(kind=="welcome")greeted40=true;
  previousMoment40=line;nextMoment40=now+45000;
  RetireMoment40();
  entryHint40=kind=="welcome"&&data.Items.Count==0;
  SpeechLine40.Text=TrimSpeech40(line);
  Companion40.ToolTip=line+"\n右键设置互动";
  Speech40.Visibility=Companion40.ActualHeight>=122?Visibility.Visible:Visibility.Collapsed;
  if(full){
   if(action.Length>0)BriefGesture30(action);
   // 忙碌、录音和真实播放动作属于业务状态；互动时只点亮周围花瓣，不能替换它们。
   if(kind!="idle")Burst40(kind);
  }
  momentTimer40.Tick-=EndMoment40;momentTimer40.Tick+=EndMoment40;momentTimer40.Start();
 }
 static string TrimSpeech40(string line){
  var starts=System.Globalization.StringInfo.ParseCombiningCharacters(line);
  return starts.Length>22?line[..starts[21]]+"…":line;
 }
 void EndMoment40(object s,EventArgs e)=>RetireMoment40();
 void RetireMoment40(){
  momentTimer40.Stop();momentTimer40.Tick-=EndMoment40;entryHint40=false;
  if(Speech40==null)return;
  Speech40.Visibility=Visibility.Collapsed;SpeechLine40.Text="";
  Companion40.ToolTip="轻触安格尔，右键设置互动";
  ClearBurst40();
 }
 void ClearBurst40(){
  if(PetalBurst40==null)return;
  PetalBurst40.Children.Clear();Portrait.RenderTransform=Transform.Identity;
 }
 // 每次响应临时绘制六枚金色星芒或红色花瓣。初速度、重力和旋转由关键帧生成，
 // 不修改原序列帧，也不让隐藏的页面持有永久动画。轻量与静止模式不创建这些对象。
 void Burst40(string kind){
  if(Companion40.ActualHeight<32||!full)return;
  ClearBurst40();
  var motion=new TranslateTransform();Portrait.RenderTransform=motion;
  var rise=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
  rise.KeyFrames.Add(new EasingDoubleKeyFrame(-3,TimeSpan.FromMilliseconds(140),new SineEase{EasingMode=EasingMode.EaseOut}));
  rise.KeyFrames.Add(new EasingDoubleKeyFrame(0,TimeSpan.FromMilliseconds(420),new SineEase{EasingMode=EasingMode.EaseInOut}));
  motion.BeginAnimation(TranslateTransform.YProperty,rise);
  for(int i=0;i<6;i++){
   bool star=(i%2==0)^(kind=="complete");
   var glyph=new Shape{Width=star?9:7,Height=star?10:12,Stretch=Stretch.Fill,Opacity=0,
    Data=Geometry.Parse(star?"M5,0 Q6,4 10,5 Q6,6 5,10 Q4,6 0,5 Q4,4 5,0 Z":"M0,9 Q0,1 7,0 Q9,8 0,9 Z")};
   glyph.SetResourceReference(Shape.FillProperty,star?"gold":"accent");
   double width=Companion40.ActualWidth;
   Canvas.SetLeft(glyph,i%2==0?12:width-23);Canvas.SetTop(glyph,Companion40.ActualHeight*.7);
   var travel=new TranslateTransform();var turn=new RotateTransform(0,4,5);
   glyph.RenderTransform=new TransformGroup{Children={turn,travel}};
   var t=TimeSpan.FromMilliseconds(950+i*75);var start=TimeSpan.FromMilliseconds(i*64);
   var flight=new DoubleAnimationUsingKeyFrames{BeginTime=start,FillBehavior=FillBehavior.Stop};
   for(int f=0;f<=10;f++){
    double u=f/10d;
    flight.KeyFrames.Add(new LinearDoubleKeyFrame((-125-5*i)*u+97*u*u,TimeSpan.FromTicks(t.Ticks*f/10)));
   }
   travel.BeginAnimation(TranslateTransform.YProperty,flight);
   travel.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(0,(i%2==0?1:-1)*(12+4*i),t){BeginTime=start,FillBehavior=FillBehavior.Stop});
   turn.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(i*12,260+i*16,t){BeginTime=start,FillBehavior=FillBehavior.Stop});
   glyph.BeginAnimation(OpacityProperty,new DoubleAnimation(.92,0,t){BeginTime=start,FillBehavior=FillBehavior.Stop});
   PetalBurst40.Children.Add(glyph);
  }
 }
}
