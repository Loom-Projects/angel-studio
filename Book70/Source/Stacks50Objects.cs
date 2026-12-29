// 沉浸书架的六种物件全部由 WPF DrawingGroup 绘制，无磁盘写入、播放器依赖或永久帧订阅。
// 统一 186 × 176 的透明画布，便于以同一只盒子或同一本册子为命中目标。谱表上的笔触为装帧图案。
using System.Windows;
using System.Windows.Media;
namespace Angel;
public partial class Study{
 static DrawingImage Exhibit50(TrackFile item,int kind)=>Artwork40(dc=>{
  const double w=186,h=176;
  var binding=Leather40(item);var foil=Dye40(binding.Foil);
  var shadow=Dye40("#270E15",.48);var ink=Dye40("#50343B");
  var paper=Wash40("#FFF6D8","#ECD4AF",72);var seam=new Pen(Dye40("#83523C",.55),.9);
  var color=Wash40(binding.Shine,binding.Edge,58);
  var rnd=new Random(Seed40(item.ProjectId));
  void Line(string shade,double thickness,double x,double y,double u,double v,double opacity=1)=>
    dc.DrawLine(new Pen(Dye40(shade,opacity),thickness),new Point(x,y),new Point(u,v));
  void Box(Brush brush,Pen pen,double x,double y,double width,double height,double r=1.5)=>
    dc.DrawRoundedRectangle(brush,pen,new Rect(x,y,width,height),r,r);
  void Staff(double x,double y,double width,int rows){
   for(int row=0;row<rows;row++){
    double sy=y+row*18;
    for(int line=0;line<5;line++)Line("#84564C",.45,x,sy+line*2.2,x+width,sy+line*2.2,.64);
    // 印版纹理用短墨迹表达，避免随意虚构音符与曲谱。
    for(int i=0;i<5;i++){
     double edge=x+3+width*rnd.NextDouble()*.86;
     Line("#4E2932",.9,edge,sy+2,edge+.8,sy+7,.71);
    }
   }
  }
  void Record(double x,double y,double r){
   dc.DrawEllipse(Wash40("#504048","#14151D",16),new Pen(Dye40("#0D111A"),1),new Point(x,y),r,r);
   for(double z=r-3;z>r*.34;z-=2.6)
    dc.DrawEllipse(null,new Pen(Dye40("#CAB8B4",.21),.7),new Point(x,y),z,z);
   dc.DrawEllipse(color,new Pen(foil,.7),new Point(x,y),r*.32,r*.32);
   Medallion40(dc,new Point(x,y),r*.18,foil,7);
   dc.DrawEllipse(Dye40("#110D18"),new Pen(foil,1),new Point(x,y),2.3,2.3);
  }
  void PrintJacket(double x,double y,double size){
   Box(shadow,null,x-4,y+3,size+7,size+3);
   Box(color,new Pen(foil,.75),x,y,size,size,2);
   // 采用作品已有的封面画刷，沿用书房缩略图缓存。没有自选封面时沿用书房生成图案。
   var area=new Rect(x+3,y+3,size-6,size-6);
   var art=item.Jacket?.CloneCurrentValue();
   if(art!=null)dc.DrawRectangle(art,null,area);
   Box(null,new Pen(Dye40(binding.Foil,.78),.8),x+8,y+8,size-16,size-16,2);
   if(string.IsNullOrEmpty(item.Cover))Medallion40(dc,new Point(x+size*.5,y+size*.47),size*.19,foil,7);
   if(kind==5){
    Box(Dye40(binding.Edge,.91),null,x+2,y+size-29,size-4,24);
    Label40(dc,First40(item.Album40,item.CardTitle30),x+6,y+size-25,size-12,11,foil,true,true,true);
   }
  }
  dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,w,h));
  dc.DrawEllipse(shadow,null,new Point(91,h-7),72,6);
  switch(kind){
   case 1:
    for(int page=3;page>=0;page--){
     dc.PushTransform(new RotateTransform(page==0?-2:page*2,91,162));
     Box(paper,seam,37,18+page,111,147);
     for(int line=0;line<5;line++)Line("#B06B5E",.48,48,76+line*13,134,76+line*13,.5);
     dc.Pop();
    }
    Box(color,null,33,75,117,27,0);
    Label40(dc,"手 稿",37,80,109,14,foil,true,true,true);
    Label40(dc,item.CardTitle30,44,39,93,14,ink,true,true,true);
    dc.PushTransform(new RotateTransform(-7,125,12));
    Box(null,new Pen(Dye40("#97653B"),2.5),122,10,9,28,5);Line("#9D6939",1.6,126,15,126,34);
    dc.Pop();
    break;
   case 2:
    dc.DrawGeometry(color,new Pen(ink,.6),Geometry.Parse("M7,43 Q50,31 92,49 Q137,31 179,43 L184,161 Q149,151 92,166 Q47,152 2,161 Z"));
    dc.DrawGeometry(paper,seam,Geometry.Parse("M10,37 Q54,26 92,44 Q132,26 176,37 L180,151 Q139,142 92,160 Q49,142 5,151 Z"));
    Line("#9A6D5B",1.7,92,44,92,159,.75);
    Staff(17,52,65,5);Staff(102,52,65,5);
    dc.DrawGeometry(Dye40("#953245"),null,Geometry.Parse("M146,33 H153 V69 L149,64 L146,69 Z"));
    break;
   case 3:
    PrintJacket(9,48,115);
    Record(111,91,68);
    break;
   case 5:
    Record(119,84,62);
    PrintJacket(17,31,132);
    Box(Dye40("#FFF5E6",.2),new Pen(Dye40("#FFF6CA",.58),.8),17,32,13,129,1);
    for(int row=0;row<30;row++)Line("#381E25",.72,19,35+row*4,28,35+row*4,.43);
    break;
   default:
    var leather=kind==6?Wash40("#AE7958","#4B3230",42):color;
    Box(shadow,null,34,14,123,151,4);Box(leather,seam,30,12,121,150,4);
    Box(Wash40(binding.Edge,binding.Cloth,0),null,30,13,16,148,3);
    Box(paper,seam,37,157,112,6);Box(Dye40(binding.Edge),null,33,163,119,3);
    Box(null,new Pen(foil,.8),50,21,94,128,4);
    Box(null,new Pen(Dye40(binding.Foil,.66),.6),53,24,88,122,2);
    for(int n=0;n<3;n++){Line(binding.Foil,.9,31,28+n*3,45,28+n*3);Line(binding.Foil,.9,31,138+n*3,45,138+n*3);}
    Medallion40(dc,new Point(97,59),20,foil,7);
    Label40(dc,item.CardTitle30,58,90,78,14,foil,true,true,true);
    Label40(dc,kind==6?"旧   藏":"作   品",60,124,75,10,foil,true,true);
    if(kind==6){
     for(int j=0;j<128;j++){
      double x=31+rnd.NextDouble()*118,y=12+Math.Pow(rnd.NextDouble(),3)*32;
      dc.DrawEllipse(Dye40("#F8E6CA",.29+rnd.NextDouble()*.4),null,new Point(x,y),.7+rnd.NextDouble(),.72);
     }
    }
    break;
  }
  if(item.Pinned){
   // 丝带扣在真实物件的上沿，唱片放在露出的左侧封套，避免飘在半空。
   dc.PushTransform(new TranslateTransform(kind==3?-30:0,kind switch{2=>22,3=>35,5=>19,_=>0}));
   dc.DrawGeometry(Dye40("#D92D51"),new Pen(foil,.7),Geometry.Parse("M47,12 H58 V45 L52,40 L47,45 Z"));dc.Pop();
  }
 });
}
