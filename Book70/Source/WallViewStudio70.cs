// 灵感墙视口。保存世界坐标，用户往左与往上拖时只改变内存里的画布原点，不反复重写所有卡片。
// 简图和分区只取几何轮廓，不创建影子卡片或额外解码；笔迹的单笔和总笔数与反序列化上限一致。
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
namespace Angel;
public partial class Study{
 sealed partial class WallDesk60{
  Point World70(Point pos)=>new(pos.X-originX70,pos.Y-originY70);
  static Rect CardBounds70(Token60 n)=>new(n.X,n.Y,214,142);
  Rect preview70;
  Rect Bounds70(){
   Rect extent=Rect.Empty;
   foreach(var c in board.Cards)extent.Union(CardBounds70(c));
   foreach(var stroke in board.Ink70)foreach(var p in stroke.Dots)extent.Union(new Point(p.X,p.Y));
   if(extent.IsEmpty)extent=new Rect(0,0,680,410);
   extent.Inflate(24,24);return extent;
  }
  // 鼠标捕获期间暂缓扩边。拖动过程中改变原点会让同一次手势的起点和终点落入不同坐标系。
  void Size70(){
   range70=Bounds70();
   if(paper.IsMouseCaptureWithin)return;
   Expand70(Math.Min(range70.X,-originX70),Math.Min(range70.Y,-originY70),range70.Right,range70.Bottom);
  }
  void Expand70(double x,double y,double right,double bottom){
   // 可见区靠近边界时增加空白，并将刚增加的左上偏移量补回 ScrollViewer。
   double shiftX=x< -originX70&&originX70<WallLimit70?Math.Min(WallLimit70+300-originX70,-x-originX70+480):0;
   double shiftY=y< -originY70&&originY70<WallLimit70?Math.Min(WallLimit70+300-originY70,-y-originY70+480):0;
   originX70+=shiftX;originY70+=shiftY;
   paper.Width=Math.Max(paper.Width+shiftX,originX70+Math.Min(right+260,WallLimit70+540));
   paper.Height=Math.Max(paper.Height+shiftY,originY70+Math.Min(bottom+260,WallLimit70+540));
   if(shiftX!=0||shiftY!=0){
    foreach(var (n,t) in tiles){Canvas.SetLeft(t,n.X+originX70);Canvas.SetTop(t,n.Y+originY70);}
    foreach(var layer in new[]{threads,paint70}){Canvas.SetLeft(layer,originX70);Canvas.SetTop(layer,originY70);}
    view.ScrollToHorizontalOffset(view.HorizontalOffset+shiftX*zoom.ScaleX);
    view.ScrollToVerticalOffset(view.VerticalOffset+shiftY*zoom.ScaleX);
   }
  }
  void Go70(Point focus){
   view.ScrollToHorizontalOffset(Math.Max(0,(focus.X+originX70)*zoom.ScaleX-view.ViewportWidth/2));
   view.ScrollToVerticalOffset(Math.Max(0,(focus.Y+originY70)*zoom.ScaleX-view.ViewportHeight/2));
  }
  // place 是视口内的屏幕位置。先反算它对应的画布点，再更新滚动量，使滚轮缩放围绕鼠标。
  void Zoom(double change,Point? place=null){
   var c=place??new Point(view.ViewportWidth*.5,view.ViewportHeight*.5);
   double old=zoom.ScaleX,v=Math.Clamp(old+change,.001,2.5);
   double left=(view.HorizontalOffset+c.X)/old,top=(view.VerticalOffset+c.Y)/old;
   zoom.ScaleX=zoom.ScaleY=v;size.Content=v<.01?v.ToString("P1"):v.ToString("P0");
   view.ScrollToHorizontalOffset(Math.Max(0,left*v-c.X));view.ScrollToVerticalOffset(Math.Max(0,top*v-c.Y));
  }
  public void Fit(){
   var ext=Bounds70();
   var factor=Math.Min(view.ViewportWidth/ext.Width,view.ViewportHeight/ext.Height);
   if(factor<=0)return;
   Zoom(Math.Min(factor,1)-zoom.ScaleX);
   Go70(new(ext.Left+ext.Width*.5,ext.Top+ext.Height*.5));
  }
  void AttachBoard70(Border back){
   var layers=new Grid();back.Child=layers;layers.Children.Add(view);
   mapBox70=new Border{CornerRadius=new CornerRadius(7),Padding=new Thickness(6),HorizontalAlignment=HorizontalAlignment.Right,
    VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(10),Opacity=.96,Child=map70,BorderThickness=new Thickness(1)};
   mapBox70.SetResourceReference(Border.BackgroundProperty,"bg");mapBox70.SetResourceReference(Border.BorderBrushProperty,"border2");layers.Children.Add(mapBox70);
   map70.Background=Brushes.Transparent;
   map70.MouseLeftButtonDown+=(_,e)=>{
    if(e.ClickCount==2){Fit();return;}
    var p=e.GetPosition(map70);Go70(new Point(preview70.Left+p.X/136*preview70.Width,preview70.Top+p.Y/82*preview70.Height));
   };
   view.ScrollChanged+=(_,_)=>DrawMap70();
   view.PreviewMouseWheel+=(_,e)=>{
    if(!Keyboard.Modifiers.HasFlag(ModifierKeys.Control))return;
    e.Handled=true;Zoom(zoom.ScaleX*(e.Delta>0?.15:-.13),e.GetPosition(view));
   };
   view.IsVisibleChanged+=(_,_)=>{if(!view.IsVisible)ReleasePreview70();};
   view.Unloaded+=(_,_)=>ReleasePreview70();
   Point anchor=default;Point scroll=default;Point source=default;
   Rectangle box=null;Polyline pen=null;List<DotStudio70> points=null;
   void Trace(Point p){
    if(points==null||points.Count>=4096)return;
    if(pen.Points.Count>0&&(pen.Points[^1]-p).Length<1.5/zoom.ScaleX)return;
    if(Math.Abs(p.X)>WallLimit70||Math.Abs(p.Y)>WallLimit70)return;
    points.Add(new(p.X,p.Y));pen.Points.Add(p);
   }
   paper.PreviewMouseLeftButtonDown+=(_,e)=>{
    if(penTone70>=0&&e.ClickCount==1){
     e.Handled=true;
     if(board.Ink70.Count>=4096){host.Say("本墙已有 4096 笔，请分墙保存。");return;}
     pen=Line70(penTone70);points=[];paint70.Children.Add(pen);paper.CaptureMouse();
     Trace(World70(e.GetPosition(paper)));
    }
   };
   paper.PreviewMouseRightButtonDown+=(_,e)=>{
    if(penTone70<0)return;
    if(paper.IsMouseCaptured)paper.ReleaseMouseCapture();
    e.Handled=true;paper.Cursor=Cursors.Arrow;penTone70=-1;pen70.Content="画笔  ▾";
   };
   paper.MouseLeftButtonDown+=(_,e)=>{
    if(e.OriginalSource!=paper||penTone70>=0)return;
    var pt=e.GetPosition(paper);
    if(e.ClickCount==2){var place=World70(pt);Edit(new(){X=place.X,Y=place.Y},true);return;}
    inspector.Visibility=Visibility.Collapsed;origin=null;Select(null);
    source=pt;anchor=e.GetPosition(view);scroll=new(view.HorizontalOffset,view.VerticalOffset);paper.CaptureMouse();
    if(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)){
     box=new Rectangle{IsHitTestVisible=false,Stroke=Ink("#CF7B8D"),Fill=Ink("#33CF7B8D"),StrokeThickness=1.5/zoom.ScaleX};
     Panel.SetZIndex(box,5);paper.Children.Add(box);
    }
   };
   paper.MouseMove+=(_,e)=>{
    if(!paper.IsMouseCaptured)return;
    var pos=e.GetPosition(paper);
    if(pen!=null){Trace(World70(pos));return;}
    if(box!=null){
     var region=new Rect(source,pos);Canvas.SetLeft(box,region.Left);Canvas.SetTop(box,region.Top);
     box.Width=region.Width;box.Height=region.Height;region.Offset(-originX70,-originY70);
     chosen70.Clear();chosen70.UnionWith(board.Cards.Where(c=>CardBounds70(c).IntersectsWith(region)));active=chosen70.LastOrDefault();Selection70();return;
    }
    var delta=e.GetPosition(view)-anchor;
    double z=zoom.ScaleX,dx=scroll.X-delta.X,dy=scroll.Y-delta.Y;
    var old=new Vector(originX70,originY70);
    Expand70(dx/z-originX70,dy/z-originY70,(dx+view.ViewportWidth)/z-originX70,(dy+view.ViewportHeight)/z-originY70);
    var shift=(new Vector(originX70,originY70)-old)*z;scroll+=shift;
    view.ScrollToHorizontalOffset(Math.Max(0,dx+shift.X));view.ScrollToVerticalOffset(Math.Max(0,dy+shift.Y));
   };
   paper.MouseLeftButtonUp+=(_,_)=>{if(paper.IsMouseCaptured)paper.ReleaseMouseCapture();};
   paper.LostMouseCapture+=(_,e)=>{
    if(e.OriginalSource!=paper)return;
    if(box!=null){paper.Children.Remove(box);box=null;}
    if(pen!=null){
     if(points.Count==1){var p=points[0];points.Add(new(p.X>0?p.X-.4:p.X+.4,p.Y));}
     if(points.Count>=2&&penTone70>=0){board.Ink70.Add(new(penTone70,points));Commit();}
     pen=null;points=null;Draw();
    }
   };
  }
  static Polyline Line70(int shade)=>new(){Stroke=Ink(tones[shade]),StrokeThickness=3,StrokeLineJoin=PenLineJoin.Round,
    StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,IsHitTestVisible=false};
  void DrawPen70(){
   if(paint70.Children.Count==board.Ink70.Count&&paint70.Tag==board.Ink70)return;
   paint70.Tag=board.Ink70;paint70.Children.Clear();
   foreach(var stroke in board.Ink70){
    var line=Line70(stroke.Tint);line.Points=new PointCollection(stroke.Dots.Select(c=>new Point(c.X,c.Y)));paint70.Children.Add(line);
   }
  }
  void DrawAreas70(){
   foreach(var area in board.Cards.Where(n=>n.Band!="").GroupBy(n=>n.Band)){
    Rect r=Rect.Empty;foreach(var item in area)r.Union(CardBounds70(item));
    var col=tones[area.First().Tint][1..];var room=new Border{CornerRadius=new CornerRadius(13),
     Width=r.Width+24,Height=r.Height+41,Background=Ink("#13"+col),BorderBrush=Ink("#59"+col),BorderThickness=new Thickness(1)};
    Canvas.SetLeft(room,r.X-12);Canvas.SetTop(room,r.Y-30);threads.Children.Add(room);
    var text=PText(area.Key+"    ·    "+area.Count(),12,"sub");text.MaxWidth=r.Width;text.TextTrimming=TextTrimming.CharacterEllipsis;
    Canvas.SetLeft(text,r.X+3);Canvas.SetTop(text,r.Y-24);threads.Children.Add(text);
   }
  }
  // 缩略图只表示画布范围与选择位置，不解码文件。平移或缩放时不得在此重启媒体预览。
  void DrawMap70(){
   if(!mapOn70||view.ViewportWidth<1||mapBox70==null||range70.Width<=0)return;
   map70.Children.Clear();double z=zoom.ScaleX;
   var screen=new Rect(view.HorizontalOffset/z-originX70,view.VerticalOffset/z-originY70,view.ViewportWidth/z,view.ViewportHeight/z);
   var map=Rect.Union(range70,screen);double unit=Math.Max(map.Width/136,map.Height/82);
   preview70=new Rect(map.X+map.Width/2-68*unit,map.Y+map.Height/2-41*unit,136*unit,82*unit);
   void Mini(Rect r,string ink,bool cursor=false){
    var item=new Rectangle{Width=Math.Max(2,r.Width/unit),Height=Math.Max(2,r.Height/unit),
     RadiusX=2,RadiusY=2,Fill=Ink(ink),Stroke=cursor?Ink("#EEB475"):null,StrokeThickness=1};
    Canvas.SetLeft(item,(r.Left-preview70.Left)/unit);Canvas.SetTop(item,(r.Top-preview70.Top)/unit);
    map70.Children.Add(item);
   }
   foreach(var c in board.Cards.Take(640))Mini(CardBounds70(c),chosen70.Contains(c)?tones[c.Tint]:"#88"+tones[c.Tint][1..]);
   Mini(screen,"#17ECA876",true);
  }
 }
}
