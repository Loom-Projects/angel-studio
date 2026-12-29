// 四季只使用本地时间。静态枝叶在尺寸、外观或日期变化时重绘，动态粒子沿用既有 Petals 的生命周期。
// 天气可以独立指定；“应季”才由月份或用户指定的季节决定。不会访问天气服务或获取定位。
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Shape=System.Windows.Shapes.Path;

namespace Angel;
public partial class Study{
 string seasonRendered50="";
 DateTime dateRendered50;
 static string Quarter50(int month)=>month switch{>=3 and <6=>"春",>=6 and <9=>"夏",>=9 and <12=>"秋",_=>"冬"};
 string Season50(DateTime local)=>Look45.Season=="跟随日期"?Quarter50(local.Month):Look45.Season;
 string Weather50()=>Look45.Weather=="应季"?Season50(DateTime.Now) switch{
  "春"=>"花瓣","夏"=>"灯火","秋"=>"落叶","冬"=>"初雪",_=>"晴空"}:Look45.Weather;

 // 复用分时计时器，避免为季节、问候和日常形象各启动一个后台时钟。
 void UpdateClock50(){
  if(!initialized45||away45||WindowState==WindowState.Minimized||Curtain40.IsVisible)return;
  var now=DateTime.Now;RefreshRoomTheme60();
  bool redraw=lastPeriod45!=Period45(now)||seasonRendered50!=Season50(now)||dateRendered50!=now.Date;
  if(redraw&&activePage==Landing){
   PaintScene45();Drift();RefreshCompanion40();
   Today.Text=now.ToString("yyyy 年 M 月 d 日     dddd",System.Globalization.CultureInfo.GetCultureInfo("zh-CN"));
  }
  if(Look45.Actor=="日常轮换"&&pose!="rec"&&pose!="playing"&&!lastBusy30&&manualUntil30==0&&!resting30){
   string next=PagePose45("ready");
   if(restPose!=next){restPose=next;Pose(next);DrawProps50();}
  }
 }
 void SeasonLayer50(){
  if(!initialized45||SeasonArt50==null)return;
  var layer=SeasonArt50;layer.Children.Clear();
  var now=DateTime.Now;dateRendered50=now.Date;var season=seasonRendered50=Season50(now);
  if(season=="关闭"||activePage!=Landing||Scene.ActualWidth<300)return;
  // 装饰收在右上角，中心插画和左侧工程文字留白。通过路径与花枝而非铺满全屏色块表现季节。
  var art=Artwork40(dc=>{
   dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,230,96));
   var branch=new Pen(Dye40(night?"#D4A376":"#7D4838",.77),2.3);
   dc.DrawGeometry(null,branch,Geometry.Parse("M232,1 Q177,9 147,22 T38,31 M201,8 Q187,27 174,53 M142,23 Q124,32 100,52 M82,31 Q68,38 61,48"));
   int num=season=="冬"?9:16;
   var rng=new Random(5502);
   for(int i=0;i<num;i++){
    double x=44+i*155d/num,y=35-(x-44)*.153+rng.Next(-4,7);
    if(i==num-1){x=173;y=51;}
    if(i==num-2){x=105;y=48;}
    if(season=="春"){
     var flower=Dye40(i%2==0?"#FCA3AE":"#FBE2D9",.94);
     for(int n=0;n<5;n++){
      dc.PushTransform(new RotateTransform(n*72+i*26,x,y));
      dc.DrawEllipse(flower,null,new Point(x,y-4.1),3.1,4.5);dc.Pop();
     }
     dc.DrawEllipse(Dye40("#C66E46"),null,new Point(x,y),1.9,1.9);
    }else if(season=="冬"){
     dc.DrawEllipse(Dye40("#E4F1FD",.94),null,new Point(x,y-2),9.5,2.8);
     dc.DrawEllipse(Dye40("#BC303F"),new Pen(Dye40("#FB8D83"),.8),new Point(x+3,y+4),3.3,3.3);
    }else{
     var paint=season=="夏"?(i%2==0?"#7BA785":"#8DCA97"):(i%2==0?"#E39249":"#C8513D");
     dc.PushTransform(new TranslateTransform(x,y));dc.PushTransform(new RotateTransform(rng.Next(-65,65)));
     dc.DrawGeometry(Dye40(paint,.92),null,Geometry.Parse("M0,0 Q10,7 2,19 Q-8,10 0,0Z"));
     dc.DrawLine(new Pen(Dye40("#FFE1AF",.75),.7),new Point(0,0),new Point(1,13));dc.Pop();dc.Pop();
    }
   }
  });
  double width=Math.Clamp(Scene.ActualWidth*.202,146,233);
  var ornament=new Image{Source=art,Width=width,Height=width*96/230,Opacity=Math.Clamp(.22+Look45.Light/115d,.3,.93)};
  Canvas.SetLeft(ornament,Scene.ActualWidth-width-5);Canvas.SetTop(ornament,0);layer.Children.Add(ornament);
 }
 void Drifting50(bool winter){
  var random=new Random(4917);double width=Math.Max(650,Scene.ActualWidth),height=Scene.Height;
  for(int i=0;i<(winter?25:12);i++){
   double r=winter?1.5+random.NextDouble()*3:6+random.NextDouble()*7;
   FrameworkElement piece=winter?new Ellipse{Width=r,Height=r,Fill=Dye40(night?"#FAFDFF":"#F9FCFD"),
    Stroke=Dye40("#82A9C5",night?.22:.61),StrokeThickness=.65}:
    new Shape{Data=Geometry.Parse("M0,0Q13,3 8,17Q-3,13 0,0"),Width=r,Height=r*1.4,Stretch=Stretch.Fill,Fill=Dye40(i%2==0?"#CC6046":"#F1A64F")};
   var wind=new TranslateTransform();var turn=new RotateTransform(0,r/2,r/2);
   piece.Opacity=.42+.54*random.NextDouble();piece.RenderTransform=new TransformGroup{Children={turn,wind}};
   Canvas.SetLeft(piece,width*(.59+.43*random.NextDouble()));
   double total=7+random.NextDouble()*8;
   DoubleAnimation Loop(double a,double b)=>new(a,b,TimeSpan.FromSeconds(total)){
    RepeatBehavior=RepeatBehavior.Forever,BeginTime=TimeSpan.FromSeconds(-i*total/19d)};
   wind.BeginAnimation(TranslateTransform.YProperty,Loop(-25,height+22));
   wind.BeginAnimation(TranslateTransform.XProperty,Loop(0,-30-random.NextDouble()*88));
   if(!winter)turn.BeginAnimation(RotateTransform.AngleProperty,Loop(-25,360));
   Petals.Children.Add(piece);
  }
 }
}
