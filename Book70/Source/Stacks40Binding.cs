// 书脊与层板为分辨率无关的 WPF 矢量绘制。只绘制当前页，不把整库封面读进图形内存。
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Angel;
public partial class Study {
 static Color Pigment40(string hex)=>(Color)ColorConverter.ConvertFromString(hex);
 static SolidColorBrush Dye40(string hex,double opacity=1)=>new(Pigment40(hex)){Opacity=opacity};
 static LinearGradientBrush Wash40(string top,string bottom,double angle=90)=>new(Pigment40(top),Pigment40(bottom),angle);
 static FormattedText Letter40(string text,double size,Brush ink,bool print=false,bool bold=false){
  var face=new Typeface(new FontFamily(print?"Georgia, SimSun":"Microsoft YaHei UI"),FontStyles.Normal,
   bold?FontWeights.DemiBold:FontWeights.Normal,FontStretches.Normal);
  return new FormattedText((text??"").ReplaceLineEndings(" "),CultureInfo.GetCultureInfo("zh-CN"),
   FlowDirection.LeftToRight,face,size,ink,1);
 }
 // 封面和书脊使用同一套文字度量，长标题降到最小字号后才省略，绝不裁掉单个汉字。
 static void Label40(DrawingContext dc,string text,double x,double y,double width,double size,Brush ink,
   bool center=false,bool print=false,bool bold=false){
  if(string.IsNullOrWhiteSpace(text)||width<4)return;
  var t=Letter40(text,size,ink,print,bold);
  if(t.Width>width)t=Letter40(text,Math.Max(size*.70,size*width/t.Width),ink,print,bold);
  t.MaxTextWidth=width;t.MaxLineCount=1;t.Trimming=TextTrimming.CharacterEllipsis;
  if(center)t.TextAlignment=TextAlignment.Center;
  dc.DrawText(t,new Point(x,y));
 }
 static DrawingImage Artwork40(Action<DrawingContext> draw){
  var group=new DrawingGroup();
  using(var dc=group.Open())draw(dc);
  var image=new DrawingImage(group);image.Freeze();return image;
 }
 static void Medallion40(DrawingContext dc,Point center,double radius,Brush foil,int petals){
  var line=new Pen(foil,Math.Max(.55,radius*.07));
  for(int i=0;i<petals;i++){
   dc.PushTransform(new RotateTransform(i*360d/petals,center.X,center.Y));
   dc.DrawEllipse(null,line,new Point(center.X,center.Y-radius*.45),radius*.24,radius*.52);
   dc.Pop();
  }
  dc.DrawEllipse(foil,null,center,radius*.16,radius*.16);
 }
 static int BookWidth40(TrackFile item)=>33+Seed40(item.ProjectId)%9+(item.Finished30?4:0);
 static DrawingImage BookFace40(TrackFile x,int order,double w,double h)=>Artwork40(dc=>{
  var b=Leather40(x);var foil=Dye40(b.Foil);var edge=Dye40(b.Edge);
  var baseInk=new LinearGradientBrush{StartPoint=new Point(0,.5),EndPoint=new Point(1,.5)};
  foreach(var (color,at) in new[]{(b.Edge,0d),(b.Cloth,.08),(b.Shine,.17),(b.Cloth,.37),(b.Cloth,.72),(b.Edge,1d)})
   baseInk.GradientStops.Add(new GradientStop(Pigment40(color),at));
  dc.DrawRoundedRectangle(baseInk,null,new Rect(0,0,w,h),3,3);
  dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h),3,3));
  var lines=new Pen(Dye40(b.Foil,.45),.65);
  var grain=new Pen(Dye40("#160D12",.11),.38);
  for(int j=2;j<h;j+=3)dc.DrawLine(grain,new Point(0,j),new Point(w,j-1));
  dc.DrawRoundedRectangle(null,lines,new Rect(3.2,3.8,w-6.4,h-7.6),2,2);
  var top=new Rect(5,6,w-10,18);
  dc.DrawRoundedRectangle(Dye40(b.Edge,.62),null,top,1.7,1.7);
  string number=First40(VolumeLabel40(x),order.ToString("D2",CultureInfo.InvariantCulture));
  Label40(dc,number,5,8,w-10,11,foil,true,true,true);
  foreach(double y in new[]{27,29,h-36,h-33,h-8})
   dc.DrawLine(lines,new Point(3,y),new Point(w-3,y));
  // 中文竖排。拉丁字母较多时旋转整段，长文件名仍可在提示和详情栏完整查看。
  var title=x.CardTitle30.Trim();
  double available=h-76;
  if(title.Any(c=>c>='\u3400')&&title.Count(char.IsAsciiLetter)<3){
   var chars=StringInfo.GetTextElementEnumerator(title);var parts=new List<string>();
   while(chars.MoveNext())if(!string.IsNullOrWhiteSpace(chars.GetTextElement()))parts.Add(chars.GetTextElement());
   int cap=Math.Max(2,(int)(available/14));
   if(parts.Count>cap){parts=parts.Take(cap-1).ToList();parts.Add("⋮");}
   double line=Math.Min(18,available/Math.Max(parts.Count,1));
   double y=34+(available-line*parts.Count)/2;
   foreach(var letter in parts){Label40(dc,letter,1,y,w-2,line*.83,foil,true,true,true);y+=line;}
  }else{
   dc.PushTransform(new RotateTransform(-90,w*.5,h*.5));
   Label40(dc,title,w*.5-h*.5+42,h*.5-9,available,13.5,foil,true,true,true);dc.Pop();
  }
  // 系列用同色、分册号与不同花瓣数形成关联，完成章与收藏丝带可以同时出现。
  var center=new Point(w*.5,h-21);
  int motif=4+Seed40(First40(x.Series40,DomainOf40(x)))%4;
  if(x.Finished30){
   dc.DrawEllipse(foil,null,center,8.7,8.7);
   dc.DrawLine(new Pen(edge,1.7),center+new Vector(-4,0),center+new Vector(-1,3));
   dc.DrawLine(new Pen(edge,1.7),center+new Vector(-1,3),center+new Vector(4,-3));
  }else Medallion40(dc,center,7.8,foil,motif);
  if(x.Pinned){
   dc.PushTransform(new TranslateTransform(w-12,-.3));
   dc.DrawGeometry(Dye40("#E84E68"),new Pen(Dye40("#FFE0AF",.65),.55),Geometry.Parse("M0,0 L9,0 9,37 4.5,32 0,37 Z"));
   dc.DrawLine(new Pen(foil,.7),new Point(4.5,3),new Point(4.5,25));dc.Pop();
  }
  dc.Pop();
 });
 static DrawingImage Plank40(bool dark,double w,double h,int sample)=>Artwork40(dc=>{
  var gold=dark?"#DCAB88":"#AB644A";
  var walls=dark?"#261C25":"#DAB6A0";
  var middle=dark?"#53313A":"#F3DECC";
  var wood=dark?"#6C3E42":"#BF8973";
  double shelf=h-21;
  dc.DrawRectangle(Wash40(walls,middle),null,new Rect(0,0,w,h));
  // 靠近背板的暖色散射光与层板阴影，不使用每帧位图模糊。
  var warm=new RadialGradientBrush(Pigment40(middle),Pigment40(walls)){Opacity=.47,RadiusX=.74,RadiusY=.83};
  dc.DrawRectangle(warm,null,new Rect(0,0,w,shelf));
  var rnd=new Random(84+sample);
  for(int k=0;k<26;k++){
   double n=rnd.NextDouble()*w;
   dc.DrawLine(new Pen(Dye40(walls,.14),rnd.Next(1,4)),new Point(n,0),new Point(n,shelf));
  }
  dc.DrawRoundedRectangle(null,new Pen(Dye40(gold,.36),.9),new Rect(10,10,w-20,shelf-20),7,7);
  dc.DrawRectangle(Wash40(wood,walls),null,new Rect(0,shelf-6,w,9));
  dc.DrawRectangle(Wash40(wood,dark?"#352029":"#A56F61"),null,new Rect(0,shelf,w,21));
  foreach(double y in new[]{shelf+.5,shelf+3,h-4})
   dc.DrawLine(new Pen(Dye40(gold,.72),.7),new Point(0,y),new Point(w,y));
  var plate=new Rect(w*.5-23,shelf+2,46,15);
  dc.DrawRoundedRectangle(Dye40(walls,.70),new Pen(Dye40(gold,.85),.8),plate,3,3);
  foreach(double x in new[]{plate.Left+5,plate.Right-5})dc.DrawEllipse(Dye40(gold),null,new Point(x,shelf+9.5),1.2,1.2);
  Label40(dc,(sample+1).ToString("D2"),plate.Left,plate.Top+1,plate.Width,10,
    Dye40(dark?"#F2D1B2":"#70433B"),true,true,true);
 });
}
