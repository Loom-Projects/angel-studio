// 沉浸书房是插画式导航。Room60 装载现有美术，热区只调用既有页面入口。除了用户主动切换的显示偏好，
// 进入、退出和动效均不修改索引；不自动试听、打开宿主、归类、写工程或收集任何新资料。
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Shape=System.Windows.Shapes.Path;
namespace Angel;
public sealed partial class ShelfData{
 public bool Festive60 {get;set;}=true;
 public bool Labels60 {get;set;}=true;
 public bool EnterRoom60 {get;set;}
}
public partial class Study{
 Canvas boardRoom60,air60;
 (bool Night,string Season,DateTime Day,bool Labels,bool Holiday,string Mood) pictureKey60;
 bool MovingRoom60;
 readonly List<Button> roomTargets60=[];
 ShelfData inRoom60;
 bool IsRoom60=>activePage==SettingsRoot&&section45=="沉浸书房"&&data==inRoom60&&boardRoom60!=null;
 // 书桌指向明确固定的主作品，其次是首页已核实的对象。初次切换太快时，宁可先回首页核实。
 TrackFile DeskWork60()=>PinnedWorks60().FirstOrDefault()??(last!=null&&data.Items.Contains(last)&&!Excluded40(last)?last:null);
 bool firstVisit60=true;
 // --room <GUID> 已用于选择分库，不能借它判断是否进入沉浸页。
 // 单次预览采用独立开关。允许与分库同时使用，首次空库仍先显示引导，且不写入偏好。
 static bool OpenImmersive70(int count,bool preferred,string[] args)
  =>count>0&&(preferred||Array.IndexOf(args,"--immersive")>=0);
 // 只消费本进程第一次成功进入首页的选择。等待推荐解析完成，不在迁入空库向导中抢焦点。
 void EnterOnStartup60(){
  if(!firstVisit60)return;
  firstVisit60=false;
  if(!OpenImmersive70(data.Items.Count,data.EnterRoom60,Environment.GetCommandLineArgs()))return;
  var book=data;
  Dispatcher.InvokeAsync(()=>{
   if(data==book&&activePage==Landing&&!Sheet.IsVisible&&!Curtain40.IsVisible&&!CustomHome40.IsVisible)Room60();
  },System.Windows.Threading.DispatcherPriority.ContextIdle);
 }
 public void Room60(){
  Panel45("沉浸书房","点按物件进入对应功能　·　Tab 移动焦点，Enter 进入，Esc 返回首页");
  here50="home";HighlightSpaces50();inRoom60=data;offsetRoom70=0;
  DrawRoom60();
 }
 void RoomDesk60(TrackFile current){
  if(current!=null&&data.Items.Contains(current)){
   if(current.Modified==default)GoTo(current);else Continue45(current);return;
  }
  HomePage(null,null);
 }
 public void RefreshRoomTheme60(){
  if(!IsRoom60)return;
  var time=DateTime.Now;
  if(pictureKey60!=(night,Season50(time),time.Date,data.Labels60,data.Festive60,Period45(time)))DrawRoom60();
 }
 void DrawRoom60(){
  var time=DateTime.Now;
  var current=DeskWork60();var card=GatherRoom60(current,time);
  int studio=StudioIndex70;bool dark=studio switch{1 or 4=>true,2=>false,_=>night};
  // 侧栏用现有原画帧响应场景，室内原画本身不做变形。手动指定的日常动作与真实音频、备份优先。
  if(ActivityName50()=="跟随工作"&&pose is not ("playing" or "rec")&&!lastBusy30){
   restPose=studio switch{2=>"writing",3=>"reading",4=>"listening",_=>dark?"pause":"reading"};
   Pose(restPose);DrawProps50();
  }
  pictureKey60=(night,card.Season,time.Date,data.Labels60,data.Festive60,Period45(time));
  roomTargets60.Clear();
  var home=HomeButton40("‹ 首页",()=>HomePage(null,null));
  var daily=HomeButton40("日常",Daily50);
  var labels=HomeButton40(data.Labels60?"隐藏提示":"显示提示",()=>{data.Labels60=!data.Labels60;Save();DrawRoom60();});
  var gallery=GalleryButton70();
  var options=RoomOptions70();
  var page=Head40(SettingsRoot,"沉浸书房",home,gallery,daily,labels,options);
  var frame=new Grid{ClipToBounds=true};
  var background=new ImageBrush(TrackFile.LoadArt(System.IO.Path.Combine(art,"card_home_"+(dark?"night":"day")+"_1200x800.png"),1200)){
   Stretch=Stretch.Fill,RelativeTransform=new ScaleTransform(dark?1:-1,1,.5,.5)};
  // 在大宽屏留边时延伸阴影，保证原画不被拉伸。按钮与前景都在同一 Viewbox 坐标系下。
  frame.Background=Wash40(dark?"#15131D":"#E8DAD1",dark?"#2E1C24":"#F5EDE8",18);
  var scene=boardRoom60=new Canvas{Width=1200,Height=800,ClipToBounds=true,Background=background};
  page.Children.Add(frame);
  frame.Children.Add(new Viewbox{Child=scene,Stretch=Stretch.Uniform});
  void Put(FrameworkElement e,double x,double y){
   Canvas.SetLeft(e,x);Canvas.SetTop(e,y);scene.Children.Add(e);
  }
  var view=Display70;
  string veil=studio switch{1=>"#31365674",2=>"#45DF6724",3=>"#2B739CCC",4=>"#51271848",_=>card.Season switch{"春"=>"#0FED608A","夏"=>"#0FC79E44","秋"=>"#24C76722","冬"=>"#165791DB",_=>"#00000000"}};
  Put(new Border{Width=1200,Height=800,Background=Dye40(veil)},0,0);
  air60=new Canvas{Width=1200,Height=800,IsHitTestVisible=false};Put(air60,0,0);
  var work=data.Items.FirstOrDefault(x=>x.ProjectId==view.CoverId);
  Brush cover=work==null?null:work.Jacket;
  string shelf=view.Shelf=="专辑"?view.Album:view.Shelf;
  var plate=Furnish60(card,dark,studio,view.Object,shelf,cover,offsetRoom70);
  Put(new Image{Width=1200,Height=800,Source=plate,IsHitTestVisible=false},0,0);
  frontStudio70=new Canvas{Width=1200,Height=800,IsHitTestVisible=false};Put(frontStudio70,0,0);
  var title=new TextBlock{Text=SceneName70+"    ·    "+(card.Season=="关闭"?"":card.Season+"   /   ")+time.ToString("MM.dd"),
   FontSize=17,FontFamily=new FontFamily("Georgia, Microsoft YaHei UI"),Foreground=Dye40("#FFE2AE"),FontWeight=FontWeights.DemiBold};
  if(data.Labels60)Put(new Border{Padding=new Thickness(16,7,16,7),Background=Dye40("#B8201721"),CornerRadius=new CornerRadius(17),Child=title},30,27);
  // 使用可访问的真实按钮。隐藏提示时可按设置保留小钉，悬停或键盘聚焦时仍可看清文字。
  void Target(string label,string tip,Action activate,double x,double y,double w,double h,double px,double py){
   var host=new Grid{Width=w,Height=h,Background=Brushes.Transparent,ToolTip=tip,Cursor=Cursors.Hand};
   void ClickRoom(){if(!IsRoom60||scene!=boardRoom60)return;ReactStudio70(label);activate();}
   var button=HomeButton40(label,ClickRoom);
   // 悬停高光跟随热区，键盘聚焦共用此反馈。可在布置菜单单独关闭定位针。
   var glow=new Ellipse{Fill=new RadialGradientBrush(Pigment40("#55FFD089"),Colors.Transparent),IsHitTestVisible=false};
   host.Children.Add(glow);
   button.FontSize=17;button.FontWeight=FontWeights.DemiBold;
   button.Padding=new Thickness(14,7,14,7);button.Foreground=Dye40("#FFEFCC");button.Background=Dye40("#EB2E1E28");
   button.ToolTip=tip;button.HorizontalAlignment=HorizontalAlignment.Left;button.VerticalAlignment=VerticalAlignment.Top;
   button.Margin=new Thickness(px,py,0,0);
   var pin=new Ellipse{Width=13,Height=13,Fill=Dye40("#F3C782"),Stroke=Dye40("#FFEDD6"),StrokeThickness=2,
    Margin=new Thickness(px+24,py+10,0,0),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
   AutomationProperties.SetName(button,label+" · "+tip);
   void Active(){
    bool hot=host.IsMouseOver||button.IsKeyboardFocusWithin;
    glow.Opacity=hot?1:0;
    pin.Opacity=hot||data.Labels60||!data.RoomHints70?0:1;
    button.Opacity=hot?1:data.Labels60?.93:0;
    button.Foreground=Dye40(hot?"#FFFFFF":"#FFEDCF");
    button.Background=Dye40(hot?"#A91D3B":"#E6291B26");
   }
   host.MouseEnter+=(_,_)=>{Active();ReactStudio70(label);};host.MouseLeave+=(_,_)=>Active();button.IsKeyboardFocusWithinChanged+=(_,_)=>Active();
   host.MouseLeftButtonUp+=(_,e)=>{
    if(!button.IsMouseOver&&IsRoom60&&boardRoom60==scene){e.Handled=true;ClickRoom();}
   };
   host.Children.Add(pin);host.Children.Add(button);Active();Put(host,x,y);roomTargets60.Add(button);
  }
  void Season(){
   int i=Array.IndexOf(seasons50,Look45.Season);
   data.Scene45.Season=seasons50[(i+1)%seasons50.Length];Save();DrawRoom60();Say("窗外季节　"+data.Scene45.Season);
  }
  Target("窗外","切换季节 · 当前"+Look45.Season,Season,54,95,181,264,61,83);
  Target("安格尔","翻阅创作纪念册",Album60,259,165,235,389,45,309);
  Target("收件箱","查看待整理建议",Inbox50,13,511,191,236,42,180);
  Target("灵感墙","查看灵感、附件与关联",Wall60,584,127,255,255,90,194);
  Target("藏书室","点按书脊进入作品，点柜门浏览全部藏书",Immersive50,880,78,290,356,99,306);
  Target("日历","查看创作与交付日历",OpenCalendar40,460,456,148,200,43,141);
  Target(current==null?"回到书桌":current.Modified==default?"重新定位":"继续创作",current==null?"在首页选择要续写的作品":card.Current,()=>RoomDesk60(current),616,548,265,170,53,87);
  if(card.Done!="")Target("纪念卡","最近完成 · "+card.Done,Album60,622,421,166,126,37,5);
  Target("留声室",card.Heard==""?"选择试听作品":"上次试听 · "+card.Heard,()=>ListenFrom(null),961,436,224,272,75,220);
  Target("档案柜","打开工程库",()=>LibraryPage(null,null),455,744,699,54,285,10);
  RoomLinks70(card,scene);
  MovingRoom60=false;RefreshRoomMotion60();
  scene.IsVisibleChanged+=(_,_)=>{if(boardRoom60==scene)RefreshRoomMotion60();};
  // SettingsRoot 会在打开其他设置子页时卸载旧场景，避免旧书房的图像和项目对象被字段长期持有。
  scene.Unloaded+=(_,_)=>{
   if(boardRoom60!=scene)return;
   MovingRoom60=false;air60?.Children.Clear();frontStudio70?.Children.Clear();frontStudio70=null;inRoom60=null;roomTargets60.Clear();boardRoom60=air60=null;
  };
 }
 // 使用现有 Animate 中的前后台信号。取消时移除动画元素，不仅设置透明度，避免最小化后占用资源。
 public void RefreshRoomMotion60(){
  if(air60==null)return;
  bool run=IsRoom60&&boardRoom60.IsVisible&&full&&!away45&&!Curtain40.IsVisible&&WindowState!=WindowState.Minimized;
  if(MovingRoom60==run)return;
  MovingRoom60=run;air60.Children.Clear();frontStudio70?.Children.Clear();if(!run)return;
  WeatherStudio70();
 }
}
