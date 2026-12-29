// 4.4 场景绘制。仅使用随书房提供的角色帧和 WPF 矢量绘制，不需要网络、独显或外部播放器。
// 时段只改变环境染色和灯光，不会擅自切换用户选择的明暗主题。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Shape=System.Windows.Shapes.Path;
namespace Angel;

public partial class Study{
 string lastPeriod45;
 byte[] rememberedPaper45,rejectedPaper45;
 BitmapSource cachedPaper45;
 static Color Pigment45(string hex)=>(Color)ColorConverter.ConvertFromString(hex);
 static SolidColorBrush Ink45(string hex)=>new(Pigment45(hex));
 static string Phase45(int hour)=>hour switch{>=5 and <11=>"清晨",>=11 and <16=>"午后",>=16 and <19=>"黄昏",>=19 and <23=>"夜晚",_=>"深夜"};
 string Period45(DateTime time)=>Look45.Period=="跟随时间"?Phase45(time.Hour):Look45.Period;
 string PagePose45(string normal){
  // 场景仅定义休息姿态，真实录音、播放、备份动作由各自业务驱动。
  return ActivityName50() switch{
   "静立"=>"ready","读谱"=>"reading","写作"=>"writing","发簪"=>"hairpin",
   "整理书架"=>"loop","戴耳机"=>"listening","喝茶"=>"pause","打盹"=>"yawn","望向窗外"=>"petal","翻书"=>"reading",
   _ when activePage==ListenRoot=>"loop",
   _ when activePage==Ideas=>"writing",
   _ when activePage==CalendarRoot40=>"hairpin",
   _ when activePage==StacksRoot40=>"reading",
   _ when activePage==DeliveryRoot40||activePage==Vault=>"render",
   _ when activePage==ClassRoot40=>"surprise",
   _ when activePage==BoardRoot=>"writing",
   _ when activePage==Organizer=>"loop",
   _ when activePage==Library||activePage==Details=>"reading",
   _ when activePage==SettingsRoot=>"pause",
   _ when activePage==Landing=>"ready",
   _=>normal
  };
 }
 Color SpineInk45(uint seed,Color original){
  string[] variants=Look45.Spine switch{
   "藏青布纹"=>["#22364D","#344E67","#2A4254","#354057"],
   "赤红皮面"=>["#843241","#983F4B","#77303D","#994144"],
   "素笺"=>["#F4DBB9","#EFDAC3","#F1DFCC","#F7E8CA"],_=>[]
  };
  return variants.Length==0?original:Pigment45(variants[seed%variants.Length]);
 }
 void PaintScene45(){
  if(!initialized45||Backdrop==null)return;
  var p=Look45;
  // 主题色同时提供主按钮深色和可读的明暗文字色，避免把一份暗红同时应用在日夜文字上。
  if(p.Palette!="彼岸红"){
   var palette=p.Palette switch{
    "松石绿"=>("#087063","#95D9CA","#095B51"),
    "靛蓝"=>("#445B9D","#A5BEFE","#284C95"),
    "紫藤"=>("#79498E","#D8AFE7","#6D3288"),
    _=>("#946126","#F4C68E","#784715")
   };
   Resources["accent"]=Resources["accent_d"]=Ink45(palette.Item1);
   Resources["accent_l"]=Ink45(palette.Item2);
   Resources["coral"]=Ink45(night?palette.Item2:palette.Item3);
  }
  var timber=p.Wood switch{
   "樱桃木"=>("#AC6453","#754536"),"白橡木"=>("#DDC1A0","#AA8C65"),
   "乌木"=>("#62555B","#382F39"),_=>("#916550","#5E4135")
  };
  Timber45.Background=new LinearGradientBrush(Pigment45(timber.Item1),Pigment45(timber.Item2),90);
  lastPeriod45=Period45(DateTime.Now);
  var tint=lastPeriod45 switch{
   "清晨"=>"#4975BCD7","午后"=>"#24FFC575","黄昏"=>"#5CDC7039","夜晚"=>"#35262E62",_=>"#791E193D"
  };
  var air=new LinearGradientBrush(Colors.Transparent,Pigment45(tint),12);
  // 壁纸无论本机自选或来自主题包，都从有限尺寸、已验证的内嵌 JPEG 读取。缺损时沿用原插画。
  if(p.Wallpaper!=null&&!ReferenceEquals(p.Wallpaper,rejectedPaper45)){
   try{
    if(!ReferenceEquals(p.Wallpaper,rememberedPaper45)){
     cachedPaper45=DecodePaper45(p.Wallpaper);rememberedPaper45=p.Wallpaper;
    }
    Backdrop.Background=new ImageBrush(cachedPaper45){Stretch=Stretch.UniformToFill};
   }catch(Exception e)when(e is IOException or InvalidDataException or NotSupportedException or ArgumentException or FormatException or InvalidOperationException or System.Runtime.InteropServices.COMException){
    // 异常图像只降级本次运行，原索引由既有恢复机制管理，场景绘制阶段不写磁盘。
    cachedPaper45=null;rememberedPaper45=null;rejectedPaper45=p.Wallpaper;BackgroundArt();
   }
  }else{cachedPaper45=null;rememberedPaper45=null;if(p.Wallpaper==null)rejectedPaper45=null;}
  Environment45.Background=air;Environment45.Opacity=p.Light/100d;
  DrawDesk45();SeasonLayer50();
 }
 // 粒子对象数固定。失焦、隐藏或离开首页由 Animate 清空，不留永久 CompositionTarget.Rendering 订阅。
 // 返回 false 表示沿用原有十片落花，晴空则刻意不创建任何节点。
 bool Atmosphere45(){
  var weather=Weather50();
  if(weather=="花瓣")return false;
  if(weather=="晴空")return true;
  if(weather is "落叶" or "初雪"){Drifting50(weather=="初雪");return true;}
  double width=Math.Max(680,Scene.ActualWidth),height=Math.Max(200,Scene.Height);
  var random=new Random(4512);
  bool rain=weather=="细雨";
  for(int i=0;i<(rain?31:16);i++){
   double x=width*(.54+.47*random.NextDouble());
   double y=height*(.1+.79*random.NextDouble());
   double scale=.5+random.NextDouble();
   UIElement particle;
   if(rain)particle=new Line{X1=5*scale,X2=0,Y2=20*scale,Stroke=Ink45(night?"#8AB6D7E8":"#92587790"),StrokeThickness=.9};
   else{
    var glow=new RadialGradientBrush(Pigment45("#FFF7DA96"),Pigment45("#00F9BE69"));
    particle=new Ellipse{Width=11*scale,Height=11*scale,Fill=glow};
   }
   var move=new TranslateTransform();
   particle.RenderTransform=move;Canvas.SetLeft(particle,x);Canvas.SetTop(particle,rain?0:y);
   var duration=TimeSpan.FromSeconds((rain?.87:3.7)*scale);
   var start=TimeSpan.FromSeconds(-duration.TotalSeconds*random.NextDouble());
   DoubleAnimation Cycle(double a,double b)=>new(a,b,duration){BeginTime=start,RepeatBehavior=RepeatBehavior.Forever,AutoReverse=!rain};
   move.BeginAnimation(TranslateTransform.XProperty,Cycle(0,rain?-66:12));
   move.BeginAnimation(TranslateTransform.YProperty,Cycle(rain?-33:3,rain?height+10:-21));
   if(!rain)particle.BeginAnimation(OpacityProperty,Cycle(.12,.87));
   Petals.Children.Add(particle);
  }
  return true;
 }
 void DrawDesk45(){
  if(!initialized45||DecorLayer45==null)return;
  var layer=DecorLayer45;layer.Children.Clear();
  if(Scene.ActualWidth<300||activePage!=Landing)return;
  var p=Look45;double w=Scene.ActualWidth,h=Scene.ActualHeight;
  // 画面下沿保留桌面。蜡灯、杯子、黑胶均为本地矢量图，缩放后边线仍清晰；不会遮住主卡控件。
  double shelf=w*.60;
  void Place(FrameworkElement part,double left,double top){
   Canvas.SetLeft(part,left);Canvas.SetTop(part,top);layer.Children.Add(part);
  }
  var favorites=data.Items.Where(i=>i.Pinned).OrderByDescending(i=>i.Recent).ThenByDescending(i=>i.Modified).Take(3).ToArray();
  bool objects=p.Desk!="留白",books=p.Collect!="隐藏"&&favorites.Length!=0;
  if(!objects&&!books)return;
  var wood=Timber45.Background;
  var tabletop=new Border{Width=w-shelf,Height=9,CornerRadius=new CornerRadius(5,0,10,0),Opacity=.86,Background=wood};
  Place(tabletop,shelf,h-9);
  if(objects){
   double x=w-65;
   var group=new Canvas{Width=52,Height=65,IsHitTestVisible=false};
   void Item(FrameworkElement element,double a,double b){
    Canvas.SetLeft(element,a);Canvas.SetTop(element,b);group.Children.Add(element);
   }
   Shape Draw(string d,string color)=>new(){Data=Geometry.Parse(d),Fill=Ink45(color)};
   if(p.Desk=="阅读灯"){
    Item(new Ellipse{Width=110,Height=98,Fill=new RadialGradientBrush(Pigment45("#EBFCCD7F"),Pigment45("#00FBB542")),Opacity=p.Light/100d},-29,-19);
    Item(Draw("M22,17H28V59H22Z M10,59Q25,53 40,59L43,65H7Z","#724340"),0,0);
    Item(Draw("M14,7L37,7L48,33H2Z","#C38E53"),0,0);
    Item(Draw("M18,7H31L37,32H12Z","#FFE1A5"),0,0);
    Item(new Ellipse{Width=46,Height=6,Fill=Ink45("#FFECC7")},2,30);
   }else if(p.Desk=="黑胶"){
    Item(new Ellipse{Width=48,Height=48,Fill=Ink45("#292533"),Stroke=Ink45("#C39664"),StrokeThickness=1},2,17);
    foreach(int size in new[]{19,24,32,39})Item(new Ellipse{Width=size,Height=size,Stroke=Ink45("#705361"),StrokeThickness=.7},26-size/2d,41-size/2d);
    Item(new Ellipse{Width=15,Height=15,Fill=Ink45("#E95566")},18.5,33.5);
    Item(new Ellipse{Width=3,Height=3,Fill=Ink45("#FFEACF")},24.5,39.5);
   }else{
    Item(Draw("M6,36H38Q39,63 29,63H16Q6,62 6,36 M0,62H46L42,65H6Z","#F3D6CC"),0,0);
    Item(new Ellipse{Width=13,Height=15,Stroke=Ink45("#F3D6CC"),StrokeThickness=4},35,41);
    Item(new Ellipse{Width=31,Height=7,Fill=Ink45("#654334"),Stroke=Ink45("#F3D6CC"),StrokeThickness=2},6,33);
    Item(new Shape{Data=Geometry.Parse("M18,29Q24,22 20,16Q15,10 21,4 M26,28Q31,22 28,15"),Stroke=Ink45("#D1FFEDDA"),StrokeThickness=1.5},0,0);
   }
   Place(group,x,h-73);
  }
  if(books){
   double x=p.Collect=="居中"?shelf+12:w-30-(objects?52:0)-favorites.Length*19;
   foreach(var book in favorites){
    // 桌面只取实际已收藏的前三份，调用现有档案入口，文件离线时仍保留书脊。
    int height=36+(int)((uint)book.Title.Length%4)*4;
    uint seed=book.Title.Aggregate(11u,(v,c)=>unchecked(v*31+c));
    var button=HomeButton40("◆",()=>GoTo(book));
    button.Width=17;button.Height=height;button.Padding=default;button.FontSize=9;
    button.Background=new SolidColorBrush(SpineInk45(seed,Pigment45(seed%2==0?"#6D3443":"#3E525E")));
    button.Foreground=Ink45(p.Spine=="素笺"?"#633826":"#FFD5A0");
    button.ToolTip="收藏　"+book.CardTitle30;button.Tag=book;
    Place(button,x,h-8-height);x+=19;
   }
  }
 }
}
