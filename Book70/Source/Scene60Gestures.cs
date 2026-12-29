// 角色的日常道具。仅从留声室现有的只读波形读取包络，不订阅声卡、不解码、不采集麦克风。
// 随侧栏计时器更新五个小灯。盲听时不显示任何波形线索，隐藏、失焦、休眠和省电时不继续动画。
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace Angel;
public partial class Study{
 readonly List<Border> pulses60=[];
 sealed partial class ListeningRoom30{
  // 与波形轨用同一 A/B 基准，只返回当前位置附近的几个幅值。缺少对应轨时统一熄灯。
  internal double MomentPeak60(int offset){
   if(dead||!ready||reader==null||!Playing||Masked45)return 0;
   var peaks=switchB?bPeaks:aPeaks;
   double duration=switchB?bLength:aLength;
   if(peaks==null||peaks.Length==0||!(duration>0))return 0;
   int i=(int)((start+LaneBase)*peaks.Length/duration)+offset;
   if(i<0||i>=peaks.Length||!double.IsFinite(peaks[i]))return 0;
   return Math.Clamp(peaks[i],0,1);
  }
 }
 void BeatLight60(){
  if(pulses60.Count==0||!full||away45||Curtain40.IsVisible||pose!="playing"||WindowState==WindowState.Minimized)return;
  for(int i=0;i<pulses60.Count;i++){
   var lamp=pulses60[i];double amount=room30?.MomentPeak60(i-2)??0;
   lamp.Height=2+12*Math.Sqrt(amount);lamp.Opacity=amount>0?.95:0;
  }
 }
 void RoomProps60(){
  var layer=Props50;double w=layer.ActualWidth,h=layer.ActualHeight;
  if(w<65||h<82)return;
  if(pose=="playing"){
   for(int i=0;i<5;i++){
    var lamp=new Border{Width=3,Height=2,CornerRadius=new CornerRadius(2),Background=Dye40(i%2==0?"#972041":"#CC4950"),Opacity=0};
    Canvas.SetLeft(lamp,w-32+5*i);Canvas.SetBottom(lamp,43);layer.Children.Add(lamp);pulses60.Add(lamp);
   }
   BeatLight60();return;
  }
  // 夜晚休息时在茶杯旁叠加极淡的蒸气，定位随侧栏变化。沿用动效层可见性和手选姿态规则。
  if(pose=="pause"&&activePage==SettingsRoot&&section45=="沉浸书房"){
   for(int i=0;i<2;i++){
    var puff=new System.Windows.Shapes.Path{Data=Geometry.Parse("M5,20 C-3,14 13,10 6,1"),
     Stroke=Dye40("#C0FFFBEE"),StrokeThickness=1.6,IsHitTestVisible=false};
    var drift=new TranslateTransform();puff.RenderTransform=drift;
    Canvas.SetLeft(puff,w*.6+i*6);Canvas.SetTop(puff,h*.53);layer.Children.Add(puff);
    var rise=new DoubleAnimation(1,-10,TimeSpan.FromSeconds(2+i*.5)){RepeatBehavior=RepeatBehavior.Forever};
    drift.BeginAnimation(TranslateTransform.YProperty,rise);
    puff.BeginAnimation(OpacityProperty,new DoubleAnimation(.6,0,TimeSpan.FromSeconds(2+i*.5)){RepeatBehavior=RepeatBehavior.Forever});
   }
   return;
  }
  // 归档时用两列旧藏托起刚装订的册子。仅在归档反馈有效期间触发，阅读别的作品不会重放。
  if(pose=="reading"&&manualUntil30>Environment.TickCount64&&previousMoment40?.EndsWith("已经归档。")==true){
   var shelf=new Border{Width=62,Height=5,Background=Wash40("#D19961","#723C2E")};
   Canvas.SetLeft(shelf,w-71);Canvas.SetBottom(shelf,30);layer.Children.Add(shelf);
   for(int i=0;i<4;i++){
    var decoration=new Border{Width=12,Height=28+i%2*4,Background=Wash40(i==3?"#AA2645":"#70414B","#38202E",0),
     CornerRadius=new CornerRadius(2),Padding=new Thickness(2,5,2,6),Child=new Border{BorderBrush=Dye40("#FFCC91"),BorderThickness=new Thickness(0,1,0,2)}};
    Canvas.SetLeft(decoration,w-66+i*13);Canvas.SetBottom(decoration,35);layer.Children.Add(decoration);
    if(i==3){var lower=new TranslateTransform();decoration.RenderTransform=lower;
     lower.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(-21,0,TimeSpan.FromSeconds(.7)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});}
   }
   return;
  }
  // 真实备份和阶段完结使用现有序列帧，在小道具上附加短暂的整理动作，不覆盖录音/试听姿态。
  if(manualUntil30==0&&pose!="render")return;
  if(pose is not ("render" or "writing"))return;
  bool filing=pose=="render";
  var illustration=Artwork40(dc=>{
   dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,66,51));
   if(filing){
    dc.DrawRoundedRectangle(Dye40("#7C3444"),null,new Rect(3,5,24,13),4,4);
    dc.DrawRoundedRectangle(Dye40("#853D4C"),null,new Rect(3,12,60,36),3,3);
   }
   dc.PushTransform(new RotateTransform(-8,31,23));
   dc.DrawRoundedRectangle(Dye40("#FFEAD2"),new Pen(Dye40("#B58159"),1),new Rect(7,8,51,33),3,3);
   if(filing)for(int j=0;j<3;j++)dc.DrawLine(new Pen(Dye40("#B68C70"),1),new Point(12,15+5*j),new Point(48,15+5*j));
   else Medallion40(dc,new Point(32,24),12,Dye40("#B94A5E"),8);
   dc.Pop();
   if(filing)dc.DrawGeometry(Wash40("#DA9258","#A85E3D"),new Pen(Dye40("#894542"),.85),
    Geometry.Parse("M4,46 L9,23 L63,23 L60,46Z"));
  });
  var move=new TranslateTransform();
  var card=new Image{Source=illustration,Width=50,Height=39,RenderTransform=move};
  Canvas.SetLeft(card,w-53);Canvas.SetBottom(card,39);
  layer.Children.Add(card);
  move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(19,0,TimeSpan.FromMilliseconds(620)){
   EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
 }
}
