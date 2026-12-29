// 封面排印使用 1000×1000 的逻辑画布。预览、模板卡片与 PNG 共享同一幅矢量图，避免保存时文字换行。
// 五线谱、抽象波形均为程序绘制的装饰纹样，不读取乐曲内容，也不把随机纹样当作真实波形分析。
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Angel;
public partial class Study {
 static readonly string[] Prints40=["黑胶","乐谱","胶片","抽象波形","彼岸花","夜间","极简","自选图片"];
 static DrawingImage Design40(JacketDraft40 draft,BitmapSource picture=null,bool miniature=false)=>Artwork40(dc=>{
  var p=Leathers40.FirstOrDefault(b=>b.Name==draft.Palette)??Leathers40[0];
  int design=Math.Clamp(draft.Template,0,Prints40.Length-1);
  var light=design is 1 or 4 or 6;
  var paper=Dye40("#FFF4D9");var ink=Dye40(light?p.Edge:"#FFF7E8");var muted=Dye40(light?p.Cloth:p.Foil);
  var pale=Dye40(p.Foil);var spot=Dye40(p.Shine);var cloth=Dye40(p.Cloth);var edge=Dye40(p.Edge);
  var area=new Rect(0,0,1000,1000);
  var random=new Random(405+design);
  dc.PushClip(new RectangleGeometry(area));
  dc.DrawRectangle(light?Wash40("#FFF7E8","#EFE0CC",51):Wash40(p.Cloth,p.Edge,60),null,area);
  void Line(Brush color,double width,double x,double y,double u,double v)=>dc.DrawLine(new Pen(color,width),new Point(x,y),new Point(u,v));
  void Circle(Brush fill,Brush rim,double weight,double x,double y,double r)=>dc.DrawEllipse(fill,rim==null?null:new Pen(rim,weight),new Point(x,y),r,r);
  void Outline(Brush color,double width,double x,double y,double w,double h)=>dc.DrawRectangle(null,new Pen(color,width),new Rect(x,y,w,h));
  void Glyph(string path,Brush fill,Brush outline=null,double weight=1)=>dc.DrawGeometry(fill,outline==null?null:new Pen(outline,weight),Geometry.Parse(path));
  void Fade(double opacity,Action draw){dc.PushOpacity(opacity);draw();dc.Pop();}
  void Ridge(double baseline,double scale,double phase,Brush fill){
   var hill=new StreamGeometry();
   using(var ctx=hill.Open()){
    ctx.BeginFigure(new Point(-45,1050),true,true);
    for(int i=-45;i<=1050;i+=8){
     double a=i*.009+phase;
     double height=Math.Sin(a)*.66+Math.Cos(2.4*a)*.27+Math.Cos(5.3*a)*.06+random.NextDouble()*.05;
     ctx.LineTo(new Point(i,baseline+scale*height),true,false);
    }
    ctx.LineTo(new Point(1050,1050),true,false);
   }
   dc.DrawGeometry(fill,null,hill);
  }
  void Star(double x,double y,double radius,Brush color){
   dc.PushTransform(new TranslateTransform(x,y));dc.PushTransform(new ScaleTransform(radius/10,radius/10));
   Glyph("M 0,-12 Q 1,-1 9,0 Q 1,1 0,12 Q -1,1 -9,0 Q -1,-1 0,-12 Z",color);
   dc.Pop();dc.Pop();
  }
  switch(design){
   case 0:{
    // 遮光与唱片沟槽分层。轻微偏心的内标让纯色小图也保留辨识度。
    var disc=Dye40("#161520");
    Circle(null,pale,1.7,500,382,308);
    Circle(Dye40("#0E0C15",.30),null,0,513,395,286);
    Circle(disc,Dye40("#080711"),4,500,382,283);
    for(int i=0;i<65;i++){
     var groove=Dye40("#FFE4CF",i%7==0?.28:.09);
     Circle(null,groove,i%7==0?2:1.15,500,382,108+i*2.61);
    }
    dc.PushClip(new EllipseGeometry(new Point(500,382),280,280));
    var shine=Wash40("#00FFFFFF","#45FFFDDB",74);
    Glyph("M500,382 L36,30 375,-23 Z M500,382 L968,734 625,787 Z",shine);
    Glyph("M500,382 L71,140 98,90 Z M500,382 L929,624 902,674 Z",Dye40("#FFE5BC",.08));dc.Pop();
    Circle(spot,pale,3,500,382,96);Circle(cloth,pale,1.4,500,382,83);
    Medallion40(dc,new Point(500,382),65,pale,9);
    Circle(disc,pale,2,500,382,9);
    foreach(double x in new[]{125d,875d})Star(x,382,18,pale);
    break;
   }
   case 1:{
    // 五线流向与抽象谱号构成图案，不编码旋律、时值或可播放乐段。
    Circle(Dye40(p.Shine,.14),null,0,500,363,266);
    Circle(null,muted,1.6,500,363,280);
    for(int i=-2;i<=2;i++){
     dc.PushTransform(new TranslateTransform(0,i*23));
     Glyph("M 43,435 C 358,168 614,590 957,279",null,Dye40(p.Cloth,.64),2.7);
     dc.Pop();
    }
    dc.PushTransform(new RotateTransform(-12,500,380));
    Glyph("M476,620 C654,660 651,348 489,335 C382,325 360,474 447,489 C332,415 527,292 529,454 C528,578 354,538 341,417 C317,271 620,248 575,121 C498,23 423,202 466,282 L544,551 C576,660 433,698 418,615 C402,553 492,553 484,606 C479,629 451,626 440,617 C447,645 491,651 510,620 C530,601 509,559 502,523 L425,222 C407,107 560,33 599,155 C626,296 355,340 385,430 C417,506 507,479 486,426 C472,388 422,407 447,454 C397,405 478,355 528,405 C573,461 477,553 437,523 C594,594 715,379 588,313 C699,340 702,632 476,620 Z",edge);
    dc.Pop();
    foreach(var point in new[]{new Point(254,182),new Point(739,544),new Point(696,153),new Point(190,489)})Star(point.X,point.Y,17,cloth);
    break;
   }
   case 2:{
    // 三个独立画格共用景深；栈内推入局部裁剪，避免画面覆盖片孔和下方文字。
    dc.PushTransform(new RotateTransform(-8,500,386));
    dc.DrawRectangle(Dye40("#16151A"),null,new Rect(-60,172,1120,430));
    for(int i=-1;i<25;i++)foreach(var y in new[]{188,559})
     dc.DrawRoundedRectangle(pale,null,new Rect(i*46,y,26,23),4,4);
    for(int i=-1;i<=1;i++){
     double origin=302+i*411;
     dc.PushClip(new RectangleGeometry(new Rect(origin,225,396,319),7,7));
     dc.DrawRectangle(Wash40(i==0?p.Shine:p.Cloth,p.Foil),null,new Rect(origin,225,396,319));
     Circle(paper,null,0,origin+204+i*65,337-i*30,i==0?69:40);
     Ridge(414,44,2+i,spot);Ridge(466,51,5-i,cloth);Ridge(520,32,i,edge);
     dc.Pop();
    }
    dc.Pop();break;
   }
   case 3:{
    for(int k=1;k<=13;k++)Line(Dye40(p.Foil,.10),1,k*70,121,k*70,649);
    Line(Dye40(p.Foil,.49),1.5,58,388,942,388);
    for(int i=0;i<51;i++){
     var mesh=new StreamGeometry();
     using(var c=mesh.Open()){
      c.BeginFigure(new Point(50,388),false,false);
      for(int j=0;j<=180;j++){
       double v=j/180d,offset=(i-25)*.057,amp=Math.Pow(Math.Sin(Math.PI*v),1.55);
       double y=388+amp*(Math.Sin(v*15+offset)*155+Math.Cos(v*35-offset)*63+offset*57);
       c.LineTo(new Point(50+v*900,y),true,false);
      }
     }
     dc.DrawGeometry(null,new Pen(Dye40(i%7==0?"#FFF7CE":p.Foil,i%7==0?.85:.46),i%7==0?2.5:1.2),mesh);
    }
    break;
   }
   case 4:{
    // 彼岸花由反卷花瓣、长花丝与花药分层构成。各花冠方向和尺度不同，颜色随选中纸墨改变。
    Circle(Dye40(p.Shine,.11),null,0,524,370,267);
    Circle(null,Dye40(p.Cloth,.32),1.4,524,370,277);
    Glyph("M 556,681 Q 559,513 515,314 M 558,681 Q 470,451 291,462 M 575,681 Q 697,494 752,457",null,Dye40("#566044"),5);
    void Lily(double x,double y,double scale,double angle){
     dc.PushTransform(new TranslateTransform(x,y));dc.PushTransform(new ScaleTransform(scale,scale));
     dc.PushTransform(new RotateTransform(angle));
     for(int i=0;i<8;i++){
      dc.PushTransform(new RotateTransform(45*i));
      Fade(.87,()=>{
       Glyph("M0,0 C-8,-90 30,-204 -87,-160 C3,-176 -36,-104 -34,-65 C-36,-12 -10,-19 0,0 Z",i%2==0?cloth:spot);
       Glyph("M0,0 C-17,-64 109,-143 73,-186 C155,-140 3,-75 0,0 Z",i%3==0?edge:cloth);
       Glyph("M-2,-12 C-20,-71 62,-93 8,-130",null,spot,4);
      });
      dc.Pop();
     }
     for(int i=0;i<18;i++){
      dc.PushTransform(new RotateTransform(i*20));
      dc.PushTransform(new ScaleTransform(1,.80+random.NextDouble()*.25));
      Glyph("M0,0 C16,-94 -14,-196 66,-227",null,Dye40(p.Edge,.83),2.1);
      dc.DrawEllipse(Dye40("#B57520"),null,new Point(66,-227),9,3.5);dc.Pop();dc.Pop();
     }
     Circle(edge,pale,2,0,0,13);dc.Pop();dc.Pop();dc.Pop();
    }
    Lily(272,471,.68,39);Lily(747,444,.58,10);Lily(507,314,1.03,17);
    break;
   }
   case 5:{
    dc.DrawRectangle(Wash40("#131C34",p.Cloth),null,area);
    for(int i=0;i<100;i++)Circle(Dye40(p.Foil,.5+random.NextDouble()*.45),null,0,random.Next(60,940),random.Next(90,520),random.NextDouble()*2+1);
    for(int i=0;i<7;i++)Star(random.Next(85,915),random.Next(110,450),random.Next(7,16),pale);
    for(int i=0;i<6;i++)Circle(null,Dye40(p.Foil,.34-i*.045),1.5,604,298,112+i*15);
    Circle(pale,null,0,604,298,100);
    Circle(Dye40("#FFFDF2",.78),null,0,604,298,90);
    Ridge(478,83,2,Dye40(p.Shine,.58));Ridge(541,58,5,cloth);
    Ridge(580,49,2,edge);Ridge(658,36,1,Dye40("#171626"));
    break;
   }
   case 6:{
    // 极简留出大面积纸白，以错位几何印刷替代照片。
    Circle(spot,null,0,538,358,215);
    Fade(.86,()=>Circle(cloth,null,0,440,421,194));
    Circle(null,edge,3,466,348,243);
    Line(edge,2.3,193,631,812,106);
    Circle(edge,null,0,209,617,9);Star(720,545,29,cloth);
    break;
   }
   case 7:{
    if(picture!=null){
     double scale=Math.Max(1000d/picture.PixelWidth,1000d/picture.PixelHeight)*Math.Clamp(draft.Zoom,1,3);
     double w=picture.PixelWidth*scale,h=picture.PixelHeight*scale;
     dc.DrawImage(picture,new Rect((1000-w)*Math.Clamp(draft.X,0,1),(1000-h)*Math.Clamp(draft.Y,0,1),w,h));
    }else{
     Outline(pale,3,241,187,518,346);
     Circle(pale,null,0,608,269,47);
     Glyph("M261,502 L396,325 475,427 563,365 739,502 Z",pale);
     if(!miniature)Label40(dc,"选择本地图片",201,568,598,32,pale,true);
    }
    dc.DrawRectangle(Wash40("#8810081C","#0010081C"),null,new Rect(0,0,1000,160));
    dc.DrawRectangle(Wash40("#0010081C","#EE10081C"),null,new Rect(0,523,1000,477));
    break;
   }
  }
  if(!miniature){
   // 使用边框与细线约束信息区，副题、作者留空时不自动添加样本文字。
   Fade(.48,()=>{Outline(muted,1.45,29,29,942,942);Line(muted,1.6,70,705,930,705);});
   if(draft.Imprint)Label40(dc,"彼 岸 书 房",72,58,285,22,muted,false,true,true);
   Label40(dc,draft.Date,654,58,274,22,ink,true,true);
   Label40(dc,draft.Title,68,724,864,Math.Clamp(draft.TypeScale,.7,1.15)*74,ink,false,true,true);
   Label40(dc,draft.Subtitle,73,831,854,29,muted);
   Label40(dc,draft.Artist,73,900,790,25,ink,false,true);
   if(draft.Imprint)Medallion40(dc,new Point(906,912),21,muted,8);
  }
  dc.Pop();
 });
}
