// 6.5 插画前景装帧。五间房共用一份热区表、原画和数据；每组家具使用自己的材质、光向、纹理与前后遮挡。
// 本模块只绘制冻结快照，不打开文件。封面由用户从书房选择，滚动、悬停和灯光动画不重新解析整库。
using System.Globalization;
using System.Windows;
using System.Windows.Media;
namespace Angel;
public partial class Study{
 sealed class RoomArtist70(DrawingContext dc,RoomView60 v,bool dark,int style,string objectName,string shelf,Brush cover,int first){
  readonly Random rng=new(17107);
  readonly string paper=dark?"#F4DFBC":"#FFF7DF",honey=dark?"#BA7E50":"#D7AE6B",ink=dark?"#1A121D":"#473035";
  readonly string cedar=style switch{1=>"#48363B",2=>"#AE654E",3=>"#704936",4=>"#2E303E",_=>dark?"#6A3D35":"#98614C"};
  readonly string trim=style switch{1=>"#BF9375",2=>"#F4B777",3=>"#D3A374",4=>"#7B8196",_=>dark?"#AD6A4B":"#D58963"};
  readonly string deep=style switch{1=>"#151825",2=>"#4F2F33",3=>"#3D2423",4=>"#131324",_=>dark?"#301C23":"#6A3B38"};
  readonly string foil=dark?"#E7BD80":"#F6D396";
  readonly Dictionary<string,Brush> paints=new();
  Brush B(string x){
   if(x=="")return null;
   if(!paints.TryGetValue(x,out var brush)){brush=Dye40(x);brush.Freeze();paints[x]=brush;}
   return brush;
  }
  LinearGradientBrush Wash(double axis,params string[] colors){
   var g=Wash40(colors[0],colors[^1],axis);g.GradientStops.Clear();
   for(int i=0;i<colors.Length;i++)g.GradientStops.Add(new(Pigment40(colors[i]),i/(double)(colors.Length-1)));
   return g;
  }
  void Box(double x,double y,double w,double h,Brush b,double r=0,string rim="",double stroke=1)=>
   dc.DrawRoundedRectangle(b,rim==""?null:new Pen(B(rim),stroke),new Rect(x,y,w,h),r,r);
  void Line(double x,double y,double u,double t,string c,double width=1)=>dc.DrawLine(new Pen(B(c),width),new(x,y),new(u,t));
  void Oval(double x,double y,double w,double h,Brush b,string rim="",double stroke=1)=>dc.DrawEllipse(b,rim==""?null:new Pen(B(rim),stroke),new(x,y),w,h);
  void Path(string d,Brush brush,string rim="",double stroke=1)=>dc.DrawGeometry(brush,rim==""?null:new Pen(B(rim),stroke),Geometry.Parse(d));
  void Quad(Brush b,string edge,double stroke,params Point[] points){
   var g=new StreamGeometry();using(var c=g.Open()){c.BeginFigure(points[0],true,true);c.PolyLineTo(points.Skip(1).ToArray(),true,false);}
   dc.DrawGeometry(b,edge==""?null:new Pen(B(edge),stroke),g);
  }
  void Label(string text,double x,double y,double w,double font,string col,bool bold=false,bool center=true)=>Label40(dc,text,x,y,w,font,B(col),center,true,bold);
  void Aura(double x,double y,double w,double h,string c){
   var color=Pigment40(c);var fade=color;fade.A=0;
   Oval(x,y,w,h,new RadialGradientBrush(color,fade));
  }
  void Turn(double degrees,double x,double y)=>dc.PushTransform(new RotateTransform(degrees,x,y));
  void Stars(double x,double y,double w,double h,int count,string color){
   for(int i=0;i<count;i++)Oval(x+rng.NextDouble()*w,y+rng.NextDouble()*h,.5+rng.NextDouble()*.8,.8,B(color));
  }
  // 由有限的圆角实绘木条、内凹线和高光形成厚度。旋转画笔不用固定的色阶条纹。
  void Mould(double x,double y,double w,double h){
   Box(x+3,y+5,w,h,B("#6D130F1B"),3);
   Box(x,y,w,h,Wash(90,trim,cedar,deep,cedar,ink),3,deep);
   Line(x+5,y+1,x+w-5,y+1,foil,.75);Line(x+2,y+h*.65,x+w-3,y+h*.65,"#6823111C",1.4);
   for(int i=0;i<12;i++){
    var left=x+3+rng.NextDouble()*(w-40);var top=y+1+rng.NextDouble()*(h-2);
    Line(left,top,left+31,top+.46,i%2==0?"#39FFD495":"#3A210B17",.7);
   }
  }
  public void Draw(){
   dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,1200,800));
   dc.PushClip(new RectangleGeometry(new Rect(0,0,1200,800)));
   Backdrop();Bookcase();Inspiration();Lantern();Desk();Calendar();LetterBox();Collection();
   if(style==4)Monitor();else Gramophone();
   Lamp();Score();
   // 最后一次统一光照，家具从窗边到右侧自然落入阴影，灯光只照暖靠近桌面的区域。
   Aura(857,500,390,262,dark?"#4BFFB052":"#38FFCE87");
   Aura(794,629,281,74,"#39FFC478");
   var edge=new RadialGradientBrush{Center=new(.46,.43),GradientOrigin=new(.45,.44),RadiusX=.68,RadiusY=.76};
   edge.GradientStops.Add(new(Colors.Transparent,0));edge.GradientStops.Add(new(Pigment40("#02170F29"),.6));
   edge.GradientStops.Add(new(Pigment40(dark?"#87100D1B":"#404D2025"),1));Box(0,0,1200,800,edge);
   dc.Pop();
  }
  void Backdrop(){
   // 右墙只延展在原画留白区。左窗枝叶、玻璃雨痕和日落投影在暂停动画时仍可辨认房间。
   Box(542,0,658,800,Wash(0,"#001A101B",dark?"#54181021":"#329B644A",dark?"#67370C1B":"#57783922"));
   if(style==4){
    for(int i=0;i<27;i++){
     double x=563+24*i;
     Box(x,0,22,565,Wash(0,"#502A263B","#6D5F4759","#7D222330"));
     Line(x+2,0,x+2,480,"#2B9287B5");
    }
    for(int k=0;k<3;k++)Box(584+k*176,74,158,330,Wash(67,"#56455B","#24263D","#17182C"),3,"#675977");
    Aura(1020,385,352,260,"#6B4F37FE");Aura(740,365,228,196,"#7AC345BE");
    Line(550,71,1200,71,"#D6C766A3",1.5);Line(550,74,1200,74,"#ACAA67A6",2.5);
   }else{
    for(int i=0;i<4;i++){
     double x=592+i*172;
     Box(x,0,164,572,B(""),1,dark?"#38BFA37A":"#32A65D32",2.2);
     Box(x+4,0,156,566,B(""),1,dark?"#3A100B18":"#404E3341");
    }
    if(style==3){
     // 藏书阁上层只画书盒轮廓，真实可点击的书脊全部放在右侧两排。
     for(int i=0;i<24;i++){
      double x=586+i*26;
      Box(x,2,24,69,Wash(0,ink,Leathers40[i%Leathers40.Length].Cloth,deep),3);
      Line(x+4,53,x+19,53,honey);Line(x+4,57,x+19,57,foil,.6);
     }
     Mould(575,68,642,18);
    }
   }
   switch(style){
    case 1:
     Aura(153,130,290,340,"#493E7BA7");
     for(int i=0;i<156;i++){
      var x=33+rng.NextDouble()*213;var y=rng.NextDouble()*410;
      double drop=1+rng.NextDouble()*10;
      Line(x,y,x-1,y+drop,"#7598B2CF",.65);Oval(x-1,y+drop,1.3,2.1,B("#456E9CC0"));Oval(x-.5,y+drop-.6,.5,.8,B("#BBDFEBFA"));
     }
     break;
    case 2:
     Aura(80,215,524,488,"#5BFFBB52");
     for(int j=0;j<3;j++){
      double y=58+j*114;
      Quad(Wash(23,"#43FFE3A1","#01FFEECE"),"",0,new(0,y),new(0,y+62),new(936,y+439),new(916,y+332));
     }
     break;
    case 3:
     for(int i=0;i<98;i++){
      double radius=.8+rng.NextDouble()*2.8;
      Oval(30+rng.NextDouble()*206,8+rng.NextDouble()*440,radius,radius,B("#B7F4F4FF"));
     }
     Path("M-3,287 Q61,275 145,289 L164,308 180,382 -3,382Z",Wash(90,"#3BC4DFE4","#00B6BDCD"));break;
   }
   if(v.Season!="关闭"&&style!=4)WindowBough();
   Aura(960,324,376,343,dark?"#3CA66646":"#48FFA05F");
  }
  void WindowBough(){
   dc.PushTransform(new TranslateTransform(-4,21));
   Path("M0,275 Q68,228 112,231 Q164,237 207,215 M44,249 Q78,221 67,163 M118,233 Q147,254 178,245 M83,231 Q123,213 139,173",null,"#9C381D22",4);
   for(int i=0;i<31;i++){
    double x=i<20?8+i*10:72+(i-20)*9;
    double y=i<20?263-(i*2.4)-Math.Sin(i*.21)*13:202+Math.Cos(i*.7)*24;
    Turn(i*45+11,x,y);
    if(v.Season=="春"){
     for(int p=0;p<5;p++){Turn(72*p,x,y);Oval(x,y-5,3.5,6,Wash(90,"#E3FFE2D9","#D2BB4860"));dc.Pop();}
     Oval(x,y,2,2,B("#FFF5B7"));
    }else if(v.Season=="冬"||style==3){
     Oval(x,y,4,4,Wash(26,"#DAD74B4D","#C9731733"));Oval(x-1,y-1,.8,.8,B("#FFE6BA"));
     Oval(x+4,y+4,3,9,Wash(75,"#B8183A37","#B6627960"));
    }else Oval(x,y,4,11,v.Season=="夏"?Wash(47,"#91408B62","#B326483A"):Wash(55,"#CFDB8424","#D0942431"));
    dc.Pop();
   }
   if(v.Season=="冬"||style==3)Path("M3,266 Q67,224 110,227 T181,221",null,"#C1D6E7E3",3.5);
   dc.Pop();
  }
  void Bookcase(){
   // 弧顶画框与书柜使用同一光向。书名取自真实书目，金箔纹章标记收藏，书脚圆点标记完稿。
   Aura(1044,302,221,288,"#AB100B16");
   Path("M884,423 V143 Q884,95 924,91 L961,87 Q1025,24 1087,87 L1124,91 Q1164,95 1164,143 V423Z",Wash(9,trim,cedar,deep),ink,2);
   Path("M899,409 V138 Q899,104 937,103 L971,100 Q1023,47 1075,100 H1112 Q1148,104 1148,137 V409Z",Wash(16,deep,cedar,deep),honey,1.5);
   Box(909,127,229,265,Wash(100,ink,deep,ink),3,"#845332");
   Mould(878,118,292,13);Mould(877,415,296,18);
   for(int i=0;i<2;i++){
    double x=i==0?884:1140;
    Box(x,126,24,287,Wash(0,deep,trim,cedar,deep),1,deep,.8);
    for(int j=0;j<3;j++)Line(x+6+j*5,142,x+6+j*5,402,j==1?deep:honey,.7);
    foreach(double y in new[]{131,394})Box(x-4,y,32,15,Wash(90,honey,cedar,deep),1,deep,.7);
   }
   for(int i=0;i<v.Books.Length;i++){
    var book=v.Books[i];double x=920+i%9*23,y=i<9?248:372,h=80+(Seed40(book.Title)%32);
    Box(x+3,y-h+2,22,h,B("#79100D13"),2);
    Box(x,y-h,22,h,Wash(0,book.Edge,book.Cloth,book.Cloth,book.Edge),2.4,"#690B0711",.8);
    Box(x+3,y-h+1,1.8,h-3,B("#35F6D4A4"));
    foreach(int d in new[]{6,9}){Line(x+2,y-h+d,x+19,y-h+d,foil,.7);Line(x+2,y-d,x+19,y-d,foil,.7);}
    Turn(90,x+11,y-h+13);
    Label(book.Title,x+11,y-h+5,h-36,12.3,"#FFE1A6",false,false);dc.Pop();
    if(book.Star)Medallion40(dc,new Point(x+11,y-16),5.7,B("#FFEA9F"),5);
    else if(book.Completed)Oval(x+11,y-15,2.3,2.3,B("#D4FFE7CF"));
    if(book.Dust)Stars(x+1,y-h+1,19,17,10,"#70E0CDAD");
   }
   // 玻璃斜反射裁在柜门内，避免阴影压住书名。
   dc.PushClip(new RectangleGeometry(new Rect(909,132,230,242)));
   Quad(Wash(124,"#49EAD4BF","#06FFE5C4"),"",0,new(917,128),new(991,128),new(896,362),new(830,362));
   Quad(Wash(90,"#03FFCEA3","#2EFFBC7E"),"",0,new(1134,129),new(1216,129),new(1080,374),new(983,374));dc.Pop();
   foreach(var y in new[]{247,371})Mould(902,y,244,11);
   if(v.Books.Length==0){
    Label("空书架",954,184,135,16,foil,true);Label("布置中可切换书目",931,207,181,12,foil);
   }
   Box(963,87,124,25,Wash(102,foil,honey,"#7D4431"),4,foil,.85);
   Box(966,90,118,19,Wash(106,cedar,deep),3);
   Label((shelf??"书架")+"   "+(first/18+1).ToString("00"),971,91,108,13,foil,true);
   Medallion40(dc,new(1024,75),10.4,B(foil),9);
   for(int i=0;i<2;i++)Oval(921+i*207,400,4.2,4.2,Wash(45,foil,honey));
  }
  void Inspiration(){
   if(style==2){
    // 画室里的小画架，油画布下面可以挂自己的作品封面。
    foreach(int i in new[]{-1,1}){
     Turn(i*-10,698+i*61,149);Box(692+i*61,130,17,441,Wash(0,trim,cedar,deep),3,deep);dc.Pop();
    }
    Box(694,106,23,257,Wash(0,honey,cedar,deep),2);
    Mould(564,346,287,15);
   }else{
    Line(607,197,706,98,honey,1.6);Line(706,98,805,197,honey,1.6);
    Oval(706,98,6,6,Wash(37,foil,deep));
   }
   Box(590,164,250,190,B("#59170913"),5);
   Box(581,155,248,191,Wash(25,trim,cedar,deep),4,ink,1.8);
   Box(589,163,232,175,Wash(68,honey,deep,trim),2,foil,.8);
   var board=style==4?Wash(30,"#423243","#201F34"):Wash(46,"#956750","#64352E");
   Box(595,169,220,163,board,2);
   Stars(598,172,211,155,258,"#317D6D51");
   if(style==2){
    // 阳光下的群峰和湖面，不依赖额外图片。
    Box(595,169,220,163,Wash(90,"#772E4B","#E77A48","#F8D6A5","#4E4961","#3B2340"));
    Aura(755,228,60,59,"#D8FFF3BE");Oval(755,223,17,17,B("#FFEDA9"));
    Path("M595,210 L628,200 660,224 685,212 718,234 737,230 789,252 815,244 V268 H595Z",B("#995D3850"));
    Path("M595,228 L640,216 675,246 708,236 752,265 793,248 815,232 V276 H595Z",B("#784056"));
    for(int i=0;i<21;i++){double y=282+i*2;Line(738+rng.Next(16),y,767+rng.Next(10),y,"#96F8C990",.7);}
    Label(v.Idea,599,308,207,14,paper,true);
   }else{
    Turn(-9,668,251);Box(610,191,109,118,B("#60110813"),2);
    Box(605,187,109,118,Wash(20,paper,"#D5B586"),2);
    Label("I N S P I R A T I O N",610,204,99,10.2,"#87343F",true);
    Label(v.Idea,612,226,95,16,"#622430",true);
    for(int i=0;i<4;i++)Line(618,257+i*8,698-i*5,257+i*8,"#6F894637",.8);
    Oval(660,194,5,5,Wash(42,"#F28C69","#87072A"));dc.Pop();
   }
   if(cover!=null||style!=2){
    Turn(style==2?0:8,755,247);Box(713,192,91,112,B("#67150A13"),1);
    Box(708,188,91,112,Wash(122,"#FFF5DA","#EDC79A"),1);
    Box(713,193,81,86,cover??Wash(148,"#9B4348","#27192E"),1);
    if(cover==null)Medallion40(dc,new(754,235),34,B(foil),11);
    Box(737,182,36,14,B("#94E4D5B5"));Line(723,289,784,289,honey,.8);dc.Pop();
   }
   if(style==3)Path("M579,155 Q641,140 668,151 L741,146 Q795,142 829,155 Q795,162 760,156 L648,161Z",Wash(90,"#E1EDF5","#A7B3CF"));
  }
  void Lantern(){
   // 灯串的明暗与房间一致。黄昏画室保留暖玻璃的窗光，录音室改用低亮装饰线。
   double x=style==3?535:552;
   Line(x,0,x,84,honey,1.4);
   Box(x-8,78,16,12,Wash(0,deep,honey,deep),2,deep);
   Aura(x,120,62,78,style==4?"#8BC665E7":"#8BFFAF4A");
   var glass=style==4?Wash(60,"#614384","#FAB4F0","#703975"):Wash(42,"#732D29","#FFC968","#BD4A3D");
   Quad(glass,foil,1.2,new(x,88),new(x+15,116),new(x,142),new(x-15,116));
   Line(x,89,x,142,foil);Line(x-14,116,x+14,116,honey);
   Oval(x,115,5,6,B("#D4FFE4AD"));
  }
  void Desk(){
   // 透视点在原画右上。桌角、脚柜、键盘和琴键都在同一透视线内，最下层抽屉对应资料入口。
   Path("M448,706 L1220,706 V800 H421Z",Wash(18,ink,deep,ink),deep,2);
   for(int k=0;k<3;k++){
    double x=448+k*255;
    Box(x,748,243,67,Wash(96,cedar,deep),5,ink,2);Box(x+8,755,227,53,Wash(158,deep,cedar),4,honey,.65);
    Oval(x+120,780,19,10,Wash(27,honey,deep),trim);Oval(x+120,777,12,6,B("#44231D"),foil);
    Oval(x+120,782,11,9,null,honey,2);
   }
   Path("M478,552 L515,538 1209,538 1242,716 405,716Z",Wash(97,deep,cedar,trim,cedar,deep),deep,2);
   for(int j=0;j<155;j++){
    double y=545+rng.NextDouble()*170;
    double x=520-(y-545)*.59+rng.NextDouble()*550;
    Line(x,y,x+30+rng.Next(179),y+1.8,j%2==0?"#2BA76F44":"#24401E29",rng.NextDouble()*1.8+.15);
   }
   for(int i=0;i<4;i++){
    var x=550+i*197;Line(x,538,x+(x-906)*.23,716,"#5638161C",1.5);
   }
   Mould(400,715,840,26);Mould(422,740,828,9);
   Aura(825,631,361,134,"#C11D0F19");
   if(style==1){
    // 琴键随桌面构成梯形，黑键只绘制在对应白键间隙。
    Path("M452,661 L1214,661 L1214,730 407,730Z",Wash(88,"#2F2023","#100D16"),ink,2);
    for(int i=0;i<38;i++){
     double a=463+19.4*i,b=432+20.5*i;
     Quad(Wash(90,"#A78569","#FAE8BE","#C2AE94"),deep,.8,new(a,668),new(a+18.9,668),new(b+20,725),new(b,725));
    }
    for(int i=0;i<37;i++){
     if(i%7 is 2 or 6)continue;
     double a=476+19.4*i,b=457+20*i;
     Quad(Wash(90,"#3D3033","#18131B","#504246","#0D0B15"),ink,.9,new(a,667),new(a+12,667),new(b+13,705),new(b,705));
    }
   }
   if(style==4){
    // 调音台装饰使用刻度和旋钮，不伪装为实时音量或峰值。
    Path("M440,672 H1206 L1211,728 H412Z",Wash(91,"#49495D","#1C1A2A"),ink,1);
    for(int i=0;i<27;i++){
     var x=462+i*28;Line(x,681,x-3,718,ink,4);int y=685+(i*11)%28;
     Box(x-9,y,15,9,Wash(90,"#D1BDBB","#69535A"),1,ink,.8);
     Line(x-7,y+4,x+4,y+4,ink);
     for(int j=0;j<6;j++)Line(x+8,682+7*j,x+11,682+7*j,"#8C828E",.7);
     Oval(x+1,677,2.5,2.5,B(i%2==0?"#A45866":"#7F8F91"));
    }
   }
  }
  void Calendar(){
   Aura(551,585,93,16,"#A0191018");
   Turn(-5,538,546);Box(487,480,113,105,Wash(93,"#764644","#341925"),5,trim);
   Box(492,497,103,83,Wash(80,paper,"#E7C292"),2,deep);
   for(int k=0;k<6;k++)Box(501+17*k,474,5,20,Wash(0,trim,foil,honey),2,deep,.7);
   Label(v.Date.ToString("MMM",CultureInfo.InvariantCulture).ToUpperInvariant(),500,503,87,15,"#763039",true);
   Label(v.Date.Day.ToString("00"),501,516,87,43,"#682531",true);
   dc.Pop();
   if(v.Done!=""){
    Turn(6,710,508);Box(631,479,147,55,Wash(56,"#964054","#532537"),5,honey,1);
    Label("最近完成",636,486,137,12,foil);Label(v.Done,637,502,135,17,paper,true);dc.Pop();
   }
  }
  void LetterBox(){
   // 在原画窗台下接一层向前的木质格架供信封落脚。信件数量仅作插画装饰，不代指未读数。
   Path("M0,623 L190,644 220,703 0,726Z",Wash(83,trim,cedar,deep),deep,1.3);
   Path("M0,724 L220,703 220,715 0,742Z",Wash(90,cedar,deep,ink),deep);
   Box(126,722,41,84,Wash(0,deep,cedar,ink),3);Aura(88,686,120,23,"#A51C111B");
   Turn(-6,110,600);
   Box(22,571,156,109,Wash(94,cedar,deep),6,honey);
   foreach(int i in new[]{-14,12,0}){
    Turn(i,105,577);Box(49,538,113,70,Wash(53,paper,"#D9B390"),1,honey);
    Line(49,538,104,579,"#8A513A",1.4);Line(104,579,162,538,"#8A513A",1.4);
    Oval(104,576,9,9,Wash(46,"#DA755F","#8D2438"),honey);dc.Pop();
   }
   Box(24,594,154,84,Wash(91,"#A83C42","#60132D",deep),5,honey,1.5);
   Box(31,601,140,70,null,4,foil,.9);
   Medallion40(dc,new(102,635),29,B(foil),11);dc.Pop();
  }
  void Collection(){
   if(style==2){
    // 笔筒与彩色画笔只出现在画室。书桌上同样能摆放一件偏爱的纪念物。
    for(int i=0;i<6;i++){
     Turn(-17+i*7,531,421);Box(520+5*i,332,4,128,Wash(0,honey,cedar),2,deep,.6);
     Oval(522+5*i,329,3,13,Wash(90,i%2==0?"#B63240":"#34576D",honey));dc.Pop();
    }
    Box(509,414,47,67,Wash(0,deep,honey,cedar),6,deep,.9);
    Oval(532,415,23,5,B(""),foil);
   }
   if(objectName=="不陈列")return;
   const double x=607;
   Mould(565,448,90,9);Box(598,457,17,9,Wash(0,honey,deep),3);
   if(objectName=="黄铜沙漏"){
    foreach(int k in new[]{-1,1})Box(x+k*19,384,2.8,60,Wash(0,honey,foil,deep),1);
    foreach(int y in new[]{381,441})Box(x-24,y,50,7,Wash(90,foil,honey,deep),3);
    Path("M593,389 H622 Q626,399 608,415 Q623,426 622,440 H593 Q591,428 608,415 Q592,400 593,389Z",Wash(28,"#44D0EAFF","#017AACA4","#6ACEFCFF"),"#B4FDE4C1",.8);
    Path("M598,401 H617 L608,414Z M594,438 L607,430 620,438Z",B(foil));
    Line(608,413,608,435,foil,.7);
   }else if(objectName=="水晶雪景"){
    Oval(x,412,30,30,new RadialGradientBrush(Pigment40("#763F5A70"),Pigment40("#CEF2D2AF")),foil);
    Path("M583,426 L594,412 607,419 615,406 632,425 A30,22 0 0 1 583,426Z",Wash(89,paper,"#9BA7B8"));
    Stars(591,396,33,23,17,paper);Box(581,438,53,10,Wash(88,trim,deep),3,foil);
   }else{
    Aura(x,413,42,40,"#7BFA3257");Path("M608,382 L631,409 608,438 585,409Z",Wash(54,"#FBA896","#BA1339","#671529"),foil,1);
    Path("M608,382 L615,410 608,438 595,410Z",B("#91E71F5C"),"#88FFD294");
    Line(585,409,631,409,foil,.7);Oval(607,443,19,4,B(honey));
   }
  }
  void Lamp(){
   // 带有玻璃和铜杆的小台灯，灯罩下沿比顶圆更亮，阴影与暖色光晕分层绘制。
   Aura(901,576,84,19,"#B5160A0F");Aura(886,444,181,162,"#9CFFB54E");
   var brass=Wash(0,"#683A27","#DB9B56","#FFE9B3","#9A6438","#47271F");
   Oval(887,571,47,9,brass,honey);Oval(887,565,35,8,brass,foil);
   Box(881,439,12,123,brass,2);
   foreach(int y in new[]{480,537,554})Oval(887,y,12,9,brass,honey);
   Line(923,461,923,504,foil,1.6);Oval(923,506,4,5,brass,foil);
   var shadelight=style==4?Wash(90,"#BC628D","#F69C7B","#FFD8A3"):style==3?
    Wash(90,"#206157","#54A387","#FFDA8C"):Wash(90,"#BC6733","#F5AC58","#FFE3A6");
   Path("M823,466 L857,399 Q888,388 918,399 L950,466 Q895,479 823,466Z",shadelight,honey,1.5);
   for(int i=0;i<10;i++){
    double x=860+i*6;double r=831+i*12;
    Line(x,399,r,466,"#75FEE4A4",.86);Line(x+1.3,399,r+1.8,466,"#3C974C1B",1.2);
   }
   Oval(887,396,31,5,brass,honey);Oval(887,466,63,5,B("#FFE9B9"),honey);Oval(887,473,15,7,B("#FFF3C7"));
   Quad(Wash(90,"#76FFE09D","#00FFCE76"),"",0,new(825,471),new(948,471),new(1032,631),new(730,631));
   Aura(886,479,66,38,"#C7FFF4B9");
  }
  void Score(){
   // 标题只来自真实的桌面工程。空白谱线纯属纸张装饰，不推断任何旋律。
   bool low=style is 1 or 4;
   if(low)dc.PushTransform(new ScaleTransform(.94,.78,727,531));
   Turn(-3,720,621);
   Path("M604,551 Q658,545 712,553 Q787,548 838,557 L870,695 Q795,690 717,697 Q648,684 565,695Z",Wash(85,cedar,deep),ink,2);
   Path("M608,551 Q669,536 714,551 L717,685 Q635,677 571,687Z",Wash(8,"#DAB37F",paper,paper,"#C39D70"),honey);
   Path("M714,551 Q772,535 833,554 L860,684 Q780,672 717,685Z",Wash(6,"#B9885F","#F1D4A3",paper,"#E8C895"),honey);
   Path("M571,688 Q641,680 717,689 Q785,679 860,688",null,"#D4AB78",2);
   Line(714,553,717,688,"#BE8E6B",1.4);
   Label(v.Current==""?"新手稿":v.Current,613,556,94,16,"#633537",true);
   Label("M A N U S C R I P T",731,557,92,10,"#793B34",true);
   for(int j=0;j<3;j++)for(int k=0;k<5;k++){
    double y=587+j*30+k*3.6;
    Line(609-j*8,y,701,y+2,"#995D4233",.78);Line(729,y,824+j*6,y-1.5,"#995D4233",.78);
   }
   Path("M711,675 L720,675 721,704 715,696 710,702Z",B("#9E213C"));dc.Pop();
   Turn(39,850,612);Box(847,561,8,120,Wash(0,"#B56446","#4A1D32",ink),2,foil,.6);
   Box(847,578,8,7,Wash(0,honey,foil,honey));Path("M847,680 L855,680 851,695Z",B("#CC8E5B"));dc.Pop();
   if(low)dc.Pop();
   if(v.Holiday!=""){
    Box(880,679,84,31,Wash(24,"#731333","#A73C45"),3,foil);
    Label(v.Holiday,882,685,80,15,foil,true);
   }
  }
  void Gramophone(){
   Aura(1090,653,160,35,"#B71B0D15");
   Box(977,576,200,75,Wash(15,cedar,deep,cedar),6,ink,1.4);
   Box(988,586,178,55,Wash(91,deep,cedar),4,honey);
   Mould(965,646,221,12);Mould(965,568,221,14);
   Oval(1078,567,103,21,B("#1B1420"),honey);Oval(1078,561,94,18,B("#322835"),"#A47154");
   for(int i=0;i<8;i++)Oval(1078,560,91-7*i,17-i*1.3,null,"#665056",.55);
   Oval(1078,560,29,5.6,B("#993645"),honey);Oval(1078,559,3,2,B("#FDD699"));
   Path("M1066,486 Q1145,488 1156,553 L1138,557 Q1121,506 1061,505Z",Wash(23,"#4F2629","#CE8542","#FFE5A5","#793E21"),honey,1.6);
   // 金属喇叭的卷边和分瓣各有反射色，内圈向中心退暗。
   dc.PushTransform(new RotateTransform(-20,1046,489));dc.PushTransform(new ScaleTransform(1,.82,1046,489));
   // 以手工卷边形成花瓣喇叭。
   for(int i=0;i<12;i++){
    Turn(30*i,1046,489);
    Path("M1046,489 L1027,426 Q1045,397 1065,426Z",Wash(75,i%2==0?"#FFD287":"#EDB16B","#925024","#311420"),honey,.7);
    Path("M1027,426 Q1045,397 1065,426",null,foil,2);
    dc.Pop();
   }
   Oval(1046,489,41,41,new RadialGradientBrush(Pigment40("#210C18"),Pigment40("#9C522D")));
   Oval(1046,489,19,19,Wash(60,ink,"#4D251D"));dc.Pop();dc.Pop();
   Label(v.Heard==""?"A N G E L":v.Heard,994,595,163,16,foil,true);
   Medallion40(dc,new(1077,628),9,B(foil),9);
  }
  void Monitor(){
   Aura(1084,595,147,97,"#A3141022");
   Box(990,458,175,186,Wash(18,"#4B455B","#252433","#12101A"),7,"#645B6A",1.5);
   Box(994,462,166,178,Wash(105,"#292838","#10101C"),4,"#12151C");
   foreach(double y in new[]{466,635})foreach(double x in new[]{1000,1154})Oval(x,y,2,2,B("#88858E"));
   Oval(1076,500,26,26,Wash(33,"#353142","#121021"),"#A7A6B6");
   Oval(1076,500,13,13,Wash(61,"#A0A4AD","#2F3137"),ink);
   Oval(1076,575,50,50,Wash(47,"#161627","#413646"),ink);
   Oval(1076,575,42,42,Wash(21,"#EEE3C8","#BD9055","#E9C689"),"#171622",3);
   Oval(1076,575,22,22,new RadialGradientBrush(Pigment40("#755245"),Pigment40("#241A21")));
   Oval(1144,626,3,3,B("#7BEFDA"));Aura(1144,626,12,12,"#4785FFDA");
  }
 }
}
