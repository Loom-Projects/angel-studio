// 4.9 安格尔的日常。复用随安装包提供的连续原画帧，书架、耳机和书页为本地绘制的独立道具。
// 只在用户选择时保存外观；观察记录来自本书房的事件类别和时间，不把工程名、音频路径或备注放进自动问候。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Shape=System.Windows.Shapes.Path;

namespace Angel;
public partial class Study {
 static readonly (string Activity,string Pose,string Caption)[] scenes50=[
  ("写作","writing","写谱"),("整理书架","loop","整理书架"),("读谱","reading","阅读"),
  ("戴耳机","playing","耳机听歌"),("喝茶","pause","喝茶"),("打盹","yawn","打盹"),
  ("望向窗外","petal","望向窗外"),("翻书","reading","翻书")
 ];
 string ActivityName50(){
  if(Look45.Actor!="日常轮换")return Look45.Actor;
  var local=DateTime.Now;
  // 由时段与本地日期决定，每十分钟换一次，不写活动轨迹或空闲时长。
  int offset=Period45(local) switch{"清晨"=>4,"午后"=>0,"黄昏"=>6,"夜晚"=>2,_=>5};
  int k=(offset+local.Minute/10+local.DayOfYear)%scenes50.Length;
  return scenes50[k].Activity;
 }
 string MemoryLine50(DateTime now){
  if(data==null||!CanSpeak40||data.Journal40==null||Curtain40.IsVisible)return "";
  // 只对仍属于当前书房的作品计数。未来记录、重复事件、外部标题和任意备注均不能触发错误提醒。
  var ids=data.Items.Select(x=>x.ProjectId).Where(id=>!string.IsNullOrEmpty(id)).ToHashSet();
  var week=data.Journal40.Where(x=>x!=null&&x.When>=now.Date.AddDays(-6)&&x.When<=now&&ids.Contains(x.Id)).ToArray();
  int n=week.Where(x=>x.Kind=="完成").Select(x=>x.Id).Distinct().Count();
  if(n>0)return $"近七天有 {n} 部作品完成。";
  int heard=week.Where(x=>x.Kind=="试听"&&x.When.Date==now.Date).Select(x=>x.Id).Distinct().Count();
  if(heard>0)return $"今天试听了 {heard} 部作品。";
  int yesterday=week.Where(x=>x.When.Date==now.Date.AddDays(-1)&&x.Kind=="修改").Select(x=>x.Id).Distinct().Count();
  return yesterday>0?$"昨天修改过 {yesterday} 部作品。":"";
 }
 void ChooseDaily50(string value){
  if(!actors45.Contains(value))return;
  data.Scene45.Actor=value;ApplyLook45();Save();
 }
 public void Daily50(){
  Panel45("安格尔的日常","日常形象不启动播放器或录音。实际试听时会切换成听歌姿态。");
  MarkPanel50("安格尔的日常");
  void Mode(string mode){ChooseDaily50(mode);Render();}
  void Render(){
   var page=Head40(SettingsRoot,"安格尔的日常",SButton30("跟随工作",()=>Mode("跟随工作"),Look45.Actor=="跟随工作"),
    SButton30("日常轮换",()=>Mode("日常轮换"),Look45.Actor=="日常轮换"),
    SButton30("隐藏角色",()=>Mode("隐藏"),Look45.Actor=="隐藏"),
    SButton30("布置场景",Appearance45));
   var content=new StackPanel();page.Children.Add(Scroll40(content));
   string time=Season50(DateTime.Now);if(time=="关闭")time="";else time+="    /    ";
   var header=new DockPanel{Margin=new Thickness(0,0,0,13)};
   var function=PText("当前   "+Look45.Actor+"    ·    "+data.CompanionMode40,13,"sub");PRight(header,function);
   var clock=PText(time+Period45(DateTime.Now),16,"coral",true);clock.Margin=new Thickness(0,0,24,0);header.Children.Add(clock);
   header.Children.Add(PText(MemoryLine50(DateTime.Now),14,"ink"));content.Children.Add(header);
   var grid=new UniformGrid{Columns=4,Margin=new Thickness(-6,0,-6,5)};content.Children.Add(grid);
   foreach(var entry in scenes50){
    bool on=Look45.Actor==entry.Activity;
    var card=new DockPanel();var label=PText((on?"✓    ":"")+entry.Caption,14,on?"coral":"ink",true);
    label.HorizontalAlignment=HorizontalAlignment.Center;label.Margin=new Thickness(0,8,0,4);
    DockPanel.SetDock(label,Dock.Bottom);card.Children.Add(label);
    var picture=new Border{ClipToBounds=true,Height=196,MaxWidth=170,CornerRadius=new CornerRadius(7),
     Background=new ImageBrush(TrackFile.LoadArt(Path.Combine(art,"anim",entry.Pose,"frame_0012.png"),300)){
       Stretch=Stretch.UniformToFill,AlignmentY=entry.Activity=="戴耳机"?AlignmentY.Top:AlignmentY.Center}};
    var layer=new Canvas{ClipToBounds=true};picture.Child=layer;
    layer.SizeChanged+=(_,_)=>PropsFor50(layer,entry.Activity,false);card.Children.Add(picture);
    var b=PButton(entry.Caption,()=>Mode(entry.Activity));b.Content=card;b.ToolTip="设为当前日常形象";
    b.Margin=new Thickness(6,0,6,12);b.Padding=new Thickness(6);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    b.SetResourceReference(BackgroundProperty,on?"selected":"panel");
    System.Windows.Automation.AutomationProperties.SetName(b,entry.Caption);grid.Children.Add(b);
   }
   var bottom=new WrapPanel();content.Children.Add(bottom);
   foreach(var item in new[]{"正常","安静","无对话"}){
    var btn=SButton30(item,()=>{SetCompanion40(item);Render();},data.CompanionMode40==item);
    bottom.Children.Add(btn);
   }
   var hint=PText("安静时只在点按时回应。自动问候只统计这间书房的本地记录。",12,"sub");
   hint.Margin=new Thickness(12,0,0,6);bottom.Children.Add(hint);
  }
  Render();
 }
 void DrawProps50(){
  if(Props50==null||!initialized45)return;
  Props50.Children.Clear();pulses60.Clear();
  if(immersed50||listenFocus50||Look45.Folded||Look45.Actor=="隐藏")return;
  string action=pose is "playing" or "listening"?"戴耳机":pose=="yawn"?"打盹":
   pose=="reading"&&(ActivityName50()=="翻书"||ActivityName50()=="跟随工作"&&(activePage==Library||activePage==Details))?"翻书":
   pose=="loop"&&(ActivityName50()=="整理书架"||ActivityName50()=="跟随工作"&&activePage==Organizer)?"整理书架":"";
  bool canMove=full&&!away45&&IsVisible&&WindowState!=WindowState.Minimized&&!Curtain40.IsVisible;
  PropsFor50(Props50,action,canMove);
  if(canMove)RoomProps60();
 }
 static void PropsFor50(Canvas layer,string mode,bool animate){
  layer.Children.Clear();double w=layer.ActualWidth,h=layer.ActualHeight;
  if(w<45||h<45)return;
  void Place(FrameworkElement e,double x,double y){
   Canvas.SetLeft(e,x);Canvas.SetTop(e,y);layer.Children.Add(e);
  }
  DoubleAnimation Loop(double a,double b,double seconds)=>new(a,b,TimeSpan.FromSeconds(seconds)){
   AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
  if(mode=="戴耳机"){
   // 耳罩跟随原画等比缩放，避免在窄侧栏中遮住眼睛。头梁在发际上缘，点缀两条低亮度音波。
   double size=Math.Max(w,h*1.06),left=(w-size)*.5,top=h<150?-size*.046:0;
   var headset=Artwork40(dc=>{
    dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,180,182));
    var arch=Geometry.Parse("M34,75 C11,-25 163,-27 147,73");
    dc.DrawGeometry(null,new Pen(Dye40("#412739"),7.5),arch);
    dc.DrawGeometry(null,new Pen(Dye40("#E1A775"),1.7),arch);
    foreach(int x in new[]{31,147}){
     dc.DrawRoundedRectangle(Wash40("#692941","#301E34"),new Pen(Dye40("#F4CB91"),1.7),new Rect(x-7,58,15,36),7,7);
     dc.DrawEllipse(Dye40("#C8525F"),new Pen(Dye40("#FFDEAD"),1),new Point(x,75),4,7);
    }
   });
   Place(new Image{Source=headset,Width=size,Height=size*182/180},left,top);
   if(animate)foreach(int sign in new[]{-1,1}){
    var wave=new Shape{Stroke=Dye40("#913341"),StrokeThickness=1.5,Data=Geometry.Parse("M0,0 Q7,10 0,20 M5,-3 Q14,10 5,23"),
     RenderTransform=new ScaleTransform(sign,1)};
    Place(wave,w*.5+sign*size*.38,top+size*.36);wave.BeginAnimation(OpacityProperty,Loop(.2,.9,.9));
   }
  }else if(mode=="整理书架"){
   Place(new Border{Width=w,Height=12,Background=Wash40("#B57C52","#512E28")},0,h-12);
   for(int n=0;n<6;n++){
    double wide=Math.Max(10,w*.072),tall=Math.Min(h*.31,32+7*(n%3));
    var vol=new Border{Width=wide,Height=tall,CornerRadius=new CornerRadius(2,2,0,0),
     Background=Wash40(Leathers40[n].Cloth,Leathers40[n].Edge,0),Padding=new Thickness(2,4,2,6),
     Child=new Border{BorderBrush=Dye40("#FFD99F"),BorderThickness=new Thickness(0,1,0,2)}};
    Place(vol,w*.15+n*(wide+1),h-12-tall);
    if(animate&&n==5){
     var movement=new TranslateTransform();vol.RenderTransform=movement;
     movement.BeginAnimation(TranslateTransform.YProperty,Loop(0,-12,2.5));
     movement.BeginAnimation(TranslateTransform.XProperty,Loop(0,7,2.5));
    }
   }
  }else if(mode=="翻书"){
   var leaf=new Shape{Data=Geometry.Parse("M0,6Q20,-5 38,4L37,28Q17,20 0,27Z"),
     Fill=Wash40("#FFF5DF","#E7D3C8"),Stroke=Dye40("#9A7671",.8),StrokeThickness=.9};
   var transform=new ScaleTransform(1,1);leaf.RenderTransform=transform;
   Place(leaf,w*.7,Math.Min(h-32,w*.79));
   if(animate)transform.BeginAnimation(ScaleTransform.ScaleXProperty,Loop(1,-.95,2.3));
  }else if(mode=="打盹"){
   var z=new TextBlock{Text="z  Z",FontFamily=new FontFamily("Georgia"),FontSize=16,FontWeight=FontWeights.Bold,
    Foreground=Dye40("#7A4156"),RenderTransform=new RotateTransform(-17)};
   Place(z,w*.71,28);if(animate)z.BeginAnimation(OpacityProperty,Loop(.28,.92,2.1));
  }
 }
}
