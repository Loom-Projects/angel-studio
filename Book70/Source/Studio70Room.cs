// 6.5 房间控制器。所有场景与角色都是同一份书房数据的视图。保存外观只记录架别、封面工程 ID 和收藏名。
// 不联网读取天气、不读取原工程、不模拟音频电平；离开场景、失焦或省电后不保留活动动画。
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Shape=System.Windows.Shapes.Path;
namespace Angel;
public partial class Study{
 Canvas frontStudio70;
 long responseAfter70;
 void SetRoom70(string name){
  if(!Studios70.Contains(name))return;
  data.RoomName70=name;offsetRoom70=0;Save();DrawRoom60();
 }
 void ApplyDisplay70(DisplayStudio70 item){
  if(item.Room!=SceneName70)return;
  data.Galleries70??=[];
  data.Galleries70.RemoveAll(g=>g!=null&&g.Room==item.Room);data.Galleries70.Add(item);
  offsetRoom70=0;Save();DrawRoom60();
 }
 Button GalleryButton70(){
  Button gallery=null;
  gallery=HomeButton40(SceneName70+"  ▾",()=>{
   Menu(gallery,Studios70,name=>SetRoom70(name));
  });
  gallery.ToolTip="切换场景。不同房间共用工程、灵感和听音记录。";return gallery;
 }
 Button RoomOptions70(){
  Button options=null;
  void ShowBooks(){
   var albums=data.Items.Select(t=>t.Album40).Where(s=>!string.IsNullOrWhiteSpace(s)).Distinct().Order().ToList();
   Menu(options,ShelfModes70.Concat(albums.Select(s=>"专辑 · "+s)),key=>{
    bool album=key.StartsWith("专辑 · ");
    ApplyDisplay70(Display70 with{Shelf=album?"专辑":key,Album=album?key[5..]:""});
   });
  }
  options=HomeButton40("布置  ▾",()=>{
   string Mark(string name,bool on)=>(on?"✓  ":"")+name;
   var festival=Mark("节日装饰",data.Festive60);
   var first=Mark("下次启动进入沉浸书房",data.EnterRoom60);
   var air=Mark("室内微光与窗外动效",data.RoomWeather70);
   var hints=Mark("隐藏文字时保留定位针",data.RoomHints70);
   Menu(options,["陈列书架…","摆放纪念物…","挂上作品封面…","取下封面",air,hints,festival,first,"时段与环境…","首页布局…"],chosen=>{
    if(chosen=="陈列书架…"){ShowBooks();return;}
    if(chosen=="挂上作品封面…"){
     ChooseWallItem60(options,data.Items.OrderByDescending(LastTouched50),t=>t.CardTitle30,track=>{
      if(data.Items.Contains(track))ApplyDisplay70(Display70 with{CoverId=track.ProjectId});
     });return;
    }
    if(chosen=="取下封面"){ApplyDisplay70(Display70 with{CoverId=""});return;}
    if(chosen=="摆放纪念物…"){Menu(options,Keepsakes70,name=>ApplyDisplay70(Display70 with{Object=name}));return;}
    if(chosen=="时段与环境…"){Appearance45();return;}
    if(chosen=="首页布局…"){Layout60();return;}
    if(chosen==first)data.EnterRoom60=!data.EnterRoom60;
    if(chosen==festival)data.Festive60=!data.Festive60;
    if(chosen==air)data.RoomWeather70=!data.RoomWeather70;
    if(chosen==hints)data.RoomHints70=!data.RoomHints70;
    Save();DrawRoom60();
   });
  });
  return options;
 }
 // 书脊可直接进入书房档案，不会在点击小区域时意外启动外部制作程序。主入口仍可键盘聚焦。
 void RoomLinks70(RoomView60 card,Canvas canvas){
  int count=FilterBooks70(data,Display70).Count();
  for(int i=0;i<card.Books.Length;i++){
   var book=card.Books[i];
   var hit=new Border{Width=22,Height=100,Background=Brushes.Transparent,ToolTip="翻开作品档案  ·  "+book.Title,Cursor=Cursors.Hand};
   Canvas.SetLeft(hit,920+i%9*23);Canvas.SetTop(hit,i<9?145:269);
   hit.MouseEnter+=(_,_)=>hit.Background=Wash40("#7BFFE7B4","#12FFE4AA");
   hit.MouseLeave+=(_,_)=>hit.Background=Brushes.Transparent;
   hit.MouseLeftButtonUp+=(_,e)=>{
    e.Handled=true;
    if(IsRoom60&&boardRoom60==canvas&&data.Items.FirstOrDefault(t=>t.ProjectId==book.Id) is {} item)GoTo(item);
   };
   canvas.Children.Add(hit);
  }
  if(count>18)foreach(int direction in new[]{-1,1}){
   var pager=HomeButton40(direction<0?"‹":"›",()=>{
    int total=(count+17)/18;
    offsetRoom70=(offsetRoom70/18+total+direction)%total*18;DrawRoom60();
   });
   pager.FontSize=23;pager.Padding=new Thickness(5,0,5,0);pager.Width=32;pager.Height=34;
   pager.ToolTip=direction<0?"上一架":"下一架";pager.Background=Dye40("#92211320");pager.Foreground=Dye40("#FFF1D1");
   AutomationProperties.SetName(pager,pager.ToolTip.ToString());
   Canvas.SetLeft(pager,direction<0?913:1105);Canvas.SetTop(pager,383);canvas.Children.Add(pager);
   if(!data.Labels60){
    pager.Opacity=0;
    pager.MouseEnter+=(_,_)=>pager.Opacity=1;pager.MouseLeave+=(_,_)=>pager.Opacity=0;
    pager.IsKeyboardFocusWithinChanged+=(_,_)=>pager.Opacity=pager.IsKeyboardFocusWithin?1:0;
   }
  }
  var lamp=new Border{Width=106,Height=97,Background=Brushes.Transparent,ToolTip="切换书房日夜配色",Cursor=Cursors.Hand};
  lamp.MouseEnter+=(_,_)=>lamp.Background=new RadialGradientBrush(Pigment40("#ABFFE4A1"),Colors.Transparent);
  lamp.MouseLeave+=(_,_)=>lamp.Background=Brushes.Transparent;
  lamp.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;if(IsRoom60&&boardRoom60==canvas)ChangeTheme(null,null);};
  Canvas.SetLeft(lamp,828);Canvas.SetTop(lamp,399);canvas.Children.Add(lamp);
 }
 // 只触发侧栏原画序列。持续播放与录音姿势具有更高优先级，静止和手动指定日常姿态时不覆盖选择。
 void ReactStudio70(string hot){
  if(!full||away45||Look45.Folded||ActivityName50()!="跟随工作"||Environment.TickCount64<responseAfter70||
    data.CompanionMode40!="正常"||WindowState==WindowState.Minimized||Curtain40.IsVisible)return;
  responseAfter70=Environment.TickCount64+1500;
  BriefGesture30(hot switch{
   "窗外"=>"petal","收件箱" or "档案柜"=>"loop","灵感墙" or "继续创作"=>"writing","藏书室" or "日历"=>"reading",
   "留声室"=>"listening","纪念卡"=>"surprise",_=>"pause"
  });
 }
 void WeatherStudio70(){
  if(!data.RoomWeather70||air60==null||frontStudio70==null)return;
  int studio=StudioIndex70;var rng=new Random(700+studio);
  // 使用合成层的独立平移、亮度和几何关键帧。人物及家具不做图像变形，也不在时钟中重绘静态书脊。
  DoubleAnimation Cycle(double a,double b,double seconds,double offset=0,bool ping=false)=>new(a,b,TimeSpan.FromSeconds(seconds)){
   BeginTime=TimeSpan.FromSeconds(-offset),RepeatBehavior=RepeatBehavior.Forever,AutoReverse=ping};
  void Place(Canvas layer,FrameworkElement e,double x,double y){
   Canvas.SetLeft(e,x);Canvas.SetTop(e,y);layer.Children.Add(e);
  }
  var weather=studio switch{1=>"雨",3=>"初雪",4=>"灯火",2=>"落叶",_=>Weather50()};
  if(pictureKey60.Season=="关闭"&&studio==0)weather="晴空";
  int particles=weather switch{"雨"=>33,"晴空"=>0,_=>16};
  for(int i=0;i<particles;i++){
   bool dot=weather is "灯火" or "初雪",rain=weather=="雨";
   string ink=weather switch{"雨"=>"#96AECFEC","花瓣"=>"#FCC6CC","灯火"=>"#FEC581","落叶"=>"#D88434",_=>"#FFF8E4"};
   double n=dot?rng.Next(2,7):rain?2:rng.Next(6,13);
   var particle=new Shape{Data=dot?new EllipseGeometry(new Point(5,5),5,5):rain?
     Geometry.Parse("M3,0 L0,32 1,35Z"):Geometry.Parse("M0,1 Q7,-1 12,7 Q3,10 0,1Z"),Stretch=Stretch.Fill,
     Width=n,Height=rain?rng.Next(24,59):n*.85,Opacity=rng.Next(34,83)/100d,Fill=Dye40(ink)};
   var drift=new TranslateTransform();particle.RenderTransform=drift;Place(air60,particle,23+rng.Next(204),0);
   drift.BeginAnimation(TranslateTransform.YProperty,Cycle(weather=="灯火"?380:-55,weather=="灯火"?60:468,
    rain?1+rng.NextDouble():rng.Next(8,18),rng.NextDouble()*19));
   drift.BeginAnimation(TranslateTransform.XProperty,Cycle(-12,15,4,rng.NextDouble()*8,true));
  }
  var glow=new Ellipse{Width=287,Height=300,Fill=new RadialGradientBrush(Pigment40("#88FFAD54"),Colors.Transparent)};
  Place(frontStudio70,glow,743,318);
  glow.BeginAnimation(OpacityProperty,Cycle(night?.20:.05,night?.48:.15,3.4,0,true));
  // 每一道窗帘褶皱作为实际帘边绘制。仅局部细带轻摆，远离角色面部，避免视差影响阅读。
  for(int k=0;k<3;k++){
   var draw=new Shape{Data=Geometry.Parse("M0,0 C2,72 -12,172 8,212 C-7,196 -16,160 -14,114 L-6,0Z"),
    Fill=Wash40(night?"#283C4761":"#40FBF7F2","#03FFECE6",84)};
   Place(air60,draw,247+8*k,0);var sway=new RotateTransform(0,0,0);draw.RenderTransform=sway;
   sway.BeginAnimation(RotateTransform.AngleProperty,Cycle(-1.2,1.8,5,k*.37,true));
  }
  // 斜光中的细小尘粒只在装饰层浮动，不覆盖真实文本或角色。
  for(int i=0;i<9;i++){
   var dust=new Ellipse{Fill=Dye40("#FFD9A8"),Height=2.8,Width=2.8};Place(frontStudio70,dust,613+rng.Next(290),417+rng.Next(120));
   var tween=new TranslateTransform();dust.RenderTransform=tween;
   tween.BeginAnimation(TranslateTransform.YProperty,Cycle(0,-40,8,rng.NextDouble()*13,true));
   dust.BeginAnimation(OpacityProperty,Cycle(.09,.65,4,i*.37,true));
  }
 }
}
