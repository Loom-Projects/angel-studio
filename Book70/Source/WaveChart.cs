using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Globalization;
namespace Angel;
public partial class Study {
 sealed class WaveChart:FrameworkElement {
  readonly Study app;
  Timing row;
  double from,portion=1,cursor=-1;
  const double left=82;
  double WidthOfChart=>Math.Max(1,ActualWidth-left-9);
  public WaveChart(Study app){this.app=app;Cursor=Cursors.Cross;Focusable=true;SnapsToDevicePixels=true;}
  public void Bind(Timing selected){
   row=selected;from=0;portion=1;cursor=-1;Update();
  }
  void Update(){
   app.ZoomTiming.Content=portion<1?"恢复全段":"局部放大";
   if(row!=null){
    var reg=row.Clip.Region;
    double Sec(double x)=>reg.Start+x*(reg.End-reg.Start);
    app.CursorTime.Text=cursor<0?$"{Sec(from):0.###} – {Sec(from+portion):0.###} s":$"{Sec(from+cursor*portion):0.000} s";
   }
   InvalidateVisual();
  }
  public void Switch(double x=-1){
   if(row?.Peaks==null)return;
   var reg=row.Clip.Region;
   if(x<0)x=row.Split?(row.Clip.Position+row.Cut-reg.Start)/(reg.End-reg.Start):.25;
   Zoom(portion<1?1:.25,x);
  }
  void Zoom(double size,double x){
   double center=from+portion*x;
   portion=Math.Clamp(size,.0625,1);
   from=Math.Clamp(center-portion*.5,0,1-portion);
   cursor=-1;Update();
  }
  double Ratio(MouseEventArgs e)=>Math.Clamp((e.GetPosition(this).X-left)/WidthOfChart,0,1);
  protected override void OnMouseMove(MouseEventArgs e){cursor=Ratio(e);Update();}
  protected override void OnMouseLeave(MouseEventArgs e){cursor=-1;Update();}
  protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){Focus();Switch(Ratio(e));e.Handled=true;}
  protected override void OnMouseWheel(MouseWheelEventArgs e){
   if(row?.Peaks!=null)Zoom(portion*(e.Delta>0?.5:2),Ratio(e));
   e.Handled=true;
  }
  protected override void OnRender(DrawingContext g){
   double w=ActualWidth,h=ActualHeight,xw=WidthOfChart;
   if(w<115||h<48||row==null)return;
   g.DrawRectangle(Brushes.Transparent,null,new(0,0,w,h));
   Brush B(string key)=>(Brush)app.Resources[key];
   void Text(string s,Brush color,double x,double y,double size=12,bool center=false){
    var t=new FormattedText(s,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Microsoft YaHei UI"),size,color,VisualTreeHelper.GetDpi(this).PixelsPerDip);
    g.DrawText(t,new Point(Math.Min(w-t.Width-1,x-(center?t.Width*.5:0)),y-t.Height*.5));
   }
   if(row.Peaks==null){Text("暂无可比对的波形",B("sub"),w/2,h/2,14,true);return;}
   var reg=row.Clip.Region;double length=reg.End-reg.Start;
   double dy=(h-27)/3,top=23;
   var grid=new Pen(B("border"),.85);
   int ticks=Math.Clamp((int)(xw/75),2,8);
   for(int i=0;i<=ticks;i++){
    double x=left+xw*i/ticks;
    g.DrawLine(grid,new(x,top),new(x,h-4));
    Text((reg.Start+length*(from+portion*i/ticks)).ToString("0.##")+"s",B("sub"),x,11,11,true);
   }
   var mint=new SolidColorBrush(app.night?Color.FromRgb(129,209,187):Color.FromRgb(31,123,110));
   for(int k=0;k<3;k++){
    Brush color=k==0?B("coral"):k==1?B("ink"):mint;
    double mid=top+(k+.5)*dy;
    g.DrawLine(grid,new(left,mid),new(left+xw,mid));
    Text(k==0?"直接关联":k==1?"历史导出":"校准预览",color,7,mid,12);
    if(k==2&&!row.Valid){Text("暂无可靠建议",B("sub"),left+12,mid);continue;}
    double[] values=row.Peaks[k];double max=Math.Max(1e-8,values.Max());
    var visual=new StreamGeometry();
    using(var path=visual.Open()){
     int n=Math.Max(1,(int)xw);
     for(int i=0;i<n;i++){
      int a=(int)((from+portion*i/n)*values.Length),b=(int)((from+portion*(i+1)/n)*values.Length);
      double power=0;
      for(int j=a;j<Math.Min(values.Length,Math.Max(a+1,b));j++)power=Math.Max(power,values[j]);
      double scale=Math.Sqrt(power/max)*dy*.415;
      if(scale<.5)continue;
      double x=left+i*xw/n;
      path.BeginFigure(new(x,mid-scale),false,false);path.LineTo(new(x,mid+scale),true,false);
     }
    }
    visual.Freeze();g.DrawGeometry(null,new Pen(color,1.1),visual);
   }
   if(row.Valid&&row.Split){
    double cut=left+xw*((row.Clip.Position+row.Cut-reg.Start)/length-from)/portion;
    if(cut>=left&&cut<=left+xw){
     var mark=new Pen(B("gold"),1.5){DashStyle=DashStyles.Dash};
     g.DrawLine(mark,new(cut,top),new(cut,h-2));
     g.DrawEllipse(B("gold"),null,new(cut,top),3,3);
    }
   }
   if(cursor>=0){
    double x=left+xw*cursor;g.DrawLine(new Pen(B("ink"),1),new(x,top),new(x,h-2));
   }
  }
 }
}
