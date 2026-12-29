// 共同时间轴上的循环与批注标记。波形本身不截获输入，所有坐标都由同一块容器进行比例换算。
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
namespace Angel;
public partial class Study {
 sealed partial class ListeningRoom30 {
  double AtX(MouseEventArgs e)=>Math.Clamp(e.GetPosition(envelope).X/Math.Max(envelope.ActualWidth,1),0,1)*span;
  void BindWave40(){
   envelope.Children.Add(marks);
   envelope.SizeChanged+=(_,_)=>{Clock();RenderMarks();};
   envelope.ToolTip="单击定位   ·   右键批注   ·   Shift 拖出循环";
   envelope.MouseLeftButtonDown+=(_,e)=>{
    if(!ready)return;
    e.Handled=true;
    if(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)){
     dragAnchor=AtX(e);envelope.CaptureMouse();
    }else SeekTo(AtX(e));
   };
   envelope.MouseMove+=(_,e)=>{if(dragAnchor>=0&&envelope.IsMouseCaptured)RenderMarks(true,AtX(e));};
   envelope.MouseLeftButtonUp+=(_,e)=>{
    if(dragAnchor<0)return;
    double left=dragAnchor;dragAnchor=-1;envelope.ReleaseMouseCapture();
    SetLoop40(left,AtX(e));RenderMarks();e.Handled=true;
   };
   envelope.LostMouseCapture+=(_,_)=>{dragAnchor=-1;RenderMarks();};
   envelope.MouseRightButtonDown+=(_,e)=>{
    if(!ready)return;
    e.Handled=true;double at=AtX(e);
    if(!Masked45)BeginNote(at,true);else SeekTo(at);
   };
  }
  double loopAnchor=-1;
  void LoopMenu(){
   var items=new List<string>{"用当前位置作起点"};
   if(loopAnchor>=0)items.Add("在此结束    从 "+Precise(loopAnchor));
   items.Add("循环当前 5 秒");
   if(Looping||loopAnchor>=0)items.Add("取消区间");
   owner.Menu(loopButton,items,label=>{
    if(label.StartsWith("用")){
     loopAnchor=start;owner.Say("起点    "+Precise(start)+"    ·    定位到终点后再点区间循环。");RenderMarks();
    }else if(label.StartsWith("在"))SetLoop40(loopAnchor,start);
    else if(label.StartsWith("循环"))SetLoop40(Math.Min(start,Math.Max(0,span-5)),Math.Min(span,start+5));
    else StopLoop40();
   });
  }
  void RenderMarks(bool display=true,double hovering=-1){
   marks.Children.Clear();
   double width=envelope.ActualWidth,height=envelope.ActualHeight;
   if(!display||!ready||width<=0||height<=0||span<=0)return;
   void Strip(double left,double right,string color,double opacity,bool shortMark=false){
    var box=new Rectangle{Width=Math.Max(2,(right-left)*width/span),Height=shortMark?height*.52:height,Opacity=opacity};
    box.SetResourceReference(Shape.FillProperty,color);
    Canvas.SetLeft(box,Math.Clamp(width*left/span,0,Math.Max(0,width-2)));marks.Children.Add(box);
   }
   if(Looping||hovering>=0){
    double left=hovering<0?loopFrom:Math.Min(dragAnchor,hovering);
    double right=hovering<0?loopTo:Math.Max(dragAnchor,hovering);
    Strip(left,right,"coral",.14);Strip(left,left,"coral",.95);Strip(right,right,"coral",.95);
   }
   if(loopAnchor>=0)Strip(loopAnchor,loopAnchor,"gold",1);
   if(Masked45||Audible==null)return;
   // 只在变化页绘制残差区间。以当前共同区间为坐标，切偏移或重载文件后即刻失效。
   if(panel==8&&changes50!=null&&changesKey50==ChangeId50){
    foreach(var change in changes50.Take(100)){
     Strip(change.From,change.To,"gold",.28);
     Strip(change.From,change.From,"gold",.95);Strip(change.To,change.To,"gold",.95);
    }
   }
   foreach(var n in NotesFor45(Audible)){
    double relative=n.At-LaneBase;
    if(relative>=0&&relative<span)Strip(relative,relative,"gold",1,true);
   }
  }
 }
}
