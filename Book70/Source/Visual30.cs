// 彼岸书房 3.0 外观。只管理 UI 生命周期，不写入用户的工程、进度或备份状态。
// InitVisual30 在 InitStudio 之后调用。切页入口在 Studio.ShowPage，日夜切换后再调用 UpdateVisual30。
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Angel;
public partial class Study {
 // 旧面板的标题行使用固定宽控件。小屏按逻辑尺寸缩小整体，不调整系统 DPI 和实际窗口大小。
 readonly ScaleTransform frameScale30=new();
 long lastTouch30,manualUntil30;
 bool resting30;
 string beforeRest30;
 long nextCheck30;
 bool lastBusy30;
 int firstBook30;
 const int SpineStep30=40;
 TrackFile[] volumes30=[];
 HashSet<string> displayed30;
 string newlyFinished30;

 void InitVisual30(){
  Frame30.LayoutTransform=frameScale30;
  InitScene45();
  Loaded+=(_,_)=>{FitFrame30();RenderVolumes30();};
  SizeChanged+=(_,_)=>FitFrame30();
  PreviewKeyDown+=Activity30;
  PreviewMouseDown+=Activity30;
  PreviewMouseWheel+=Activity30;
  PreviewMouseMove+=Activity30;
  VolumeTrack30.SizeChanged+=(_,e)=>{if(e.WidthChanged)RenderVolumes30();};
  // 监听进度对话框，不替换其取消或确认回调。面板可能在一次渲染周期内完成，已关闭时不留忙碌动作。
  Sheet.IsVisibleChanged+=(_,_)=>CheckMood30(true);
  lastTouch30=Environment.TickCount64;
  UpdateVisual30();
 }
 void FitFrame30(){
  if(WindowState==WindowState.Minimized||ActualWidth<1||ActualHeight<1)return;
  // 右侧始终至少保留旧版内容排版所需宽度。密度只作用于本窗口，不改变系统 DPI。
  double ratio=Scale45(ActualWidth,ActualHeight,Look45);
  frameScale30.ScaleX=frameScale30.ScaleY=ratio;
  // 很宽的窗口增加场景高度保留人物头部，短屏则优先让书架处于首屏可见区。
  Scene.Height=WideHome60("resume")?Math.Clamp(ActualHeight/ratio-485,278,354):Math.Clamp(ActualHeight/ratio-554,232,286);
 }
 void UpdateVisual30(){
  PaintScene45();
  UpdateLamp30(full&&!away45&&activePage==Landing&&IsVisible&&Scene.IsVisible&&!Curtain40.IsVisible&&WindowState!=WindowState.Minimized);
  // 物件与木板是冻结画刷，切换日夜时仅重绘当前页以同步材质，不重新查询整库。
  if(immersed50)DrawGallery50();
  if(activePage==Landing)RebuildShelf30();
 }
 void UpdateLamp30(bool animate){
  Lantern30.BeginAnimation(OpacityProperty,null);
  Lantern30.Visibility=night?Visibility.Visible:Visibility.Collapsed;
  Lantern30.Opacity=.65;
  if(!night||!animate)return;
  Lantern30.BeginAnimation(OpacityProperty,new DoubleAnimation(.39,.82,TimeSpan.FromSeconds(3.4)){
   AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}
  });
 }
 void Activity30(object sender,InputEventArgs e){
  lastTouch30=Environment.TickCount64;
  if(!resting30)return;
  resting30=false;
  if(pose=="yawn")Pose(beforeRest30??restPose);
 }
 void ResetMood30(){
  lastTouch30=Environment.TickCount64;manualUntil30=0;nextCheck30=0;
  resting30=lastBusy30=false;
  restPose=PagePose45(restPose);Pose(restPose);
 }
 void BriefGesture30(string action){
  if(pose=="rec"||pose=="playing"||lastBusy30)return;
  // 轻量和静止模式也可以点按换一张静帧，但不为动作另开定时器。
  manualUntil30=Environment.TickCount64+4600;
  Pose(action);
 }
 void CheckMood30(bool immediate=false){
  long now=Environment.TickCount64;
  if(!full||!IsVisible||away45||WindowState==WindowState.Minimized||!immediate&&now<nextCheck30)return;
  nextCheck30=now+520;
  bool busy=copyJob!=null&&Sheet.IsVisible;
  if(busy){
   if(!lastBusy30){manualUntil30=0;resting30=false;Pose("render");}
   lastBusy30=true;return;
  }
  if(lastBusy30){lastBusy30=false;Pose(restPose);}
  if(manualUntil30!=0){
   if(now<manualUntil30)return;
   manualUntil30=0;
   if(pose!="playing"&&pose!="rec")Pose(restPose);
  }
  // 正在播放或录音时，保留表达当前活动的动作，不让空闲计时打断。
  if(!resting30&&now-lastTouch30>120000&&pose!="playing"&&pose!="rec"&&!Sheet.IsVisible){
   resting30=true;beforeRest30=pose;Pose("yawn");Moment40("idle");
  }
 }

 // 每类书架分别记住当前排。工程移动或改名时路径书签可能失效，按保存的序号恢复最近一排。
 // 草稿包括未分类的旧作品，收藏可与另两架重叠。所有筛选仅作用于视图，不回写工程状态。
 ShelfData homeOwner301;
 string shelf301="";
 bool explicitShelf301;
 readonly Dictionary<string,string> anchor301=new();
 static bool Finished301(TrackFile item)=>item.Status is "已完成" or "归档";
 void RebuildShelf30(){
  string previous=shelf301;
  if(volumes30.ElementAtOrDefault(firstBook30) is TrackFile first)anchor301[previous]=first.FileName;
  // 明确收藏或已标记进度的工程，即便只有母带模板，也在相应书架保留用户选择。
  bool Draft(TrackFile x)=>!Finished301(x)&&(x.Pinned||x.Status!="未分类"||!BlankHome301(x));
  var preferred=data.HomeShelf301;
  bool available=preferred switch{
   "收藏"=>data.Items.Any(x=>x.Pinned),"草稿"=>data.Items.Any(Draft),"已完成"=>data.Items.Any(Finished301),_=>false
  };
  // 用户主动点选空架时显示相应提示。重新进入首页，优先回到有作品的架子，不擅自改写偏好。
  shelf301=available||explicitShelf301?preferred:data.Items.Any(Finished301)?"已完成":"草稿";
  var chosen=shelf301 switch{
   "收藏"=>data.Items.Where(x=>x.Pinned),"已完成"=>data.Items.Where(Finished301),_=>data.Items.Where(Draft)
  };
  volumes30=chosen.OrderByDescending(x=>shelf301=="已完成"?x.Modified:x.Recent)
    .ThenByDescending(x=>x.Modified).ThenBy(x=>x.Title,StringComparer.CurrentCultureIgnoreCase).ToArray();
  var latest=displayed30==null||previous!=shelf301||shelf301!="已完成"?null:
   volumes30.FirstOrDefault(x=>!displayed30.Contains(x.FileName));
  displayed30=volumes30.Select(x=>x.FileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
  newlyFinished30=latest?.FileName;
  string anchor=latest?.FileName??anchor301.GetValueOrDefault(shelf301);
  firstBook30=anchor==null?-1:Array.FindIndex(volumes30,x=>eq(x.FileName,anchor));
  if(firstBook30<0)firstBook30=Math.Clamp(data.HomeRows301?.GetValueOrDefault(shelf301)??0,0,Math.Max(0,volumes30.Length-1));
  foreach(var b in new[]{DraftShelf301,FavoriteShelf301,DoneShelf301}){
   bool selected=(string)b.Tag==shelf301;
   if(selected)b.SetResourceReference(BackgroundProperty,"selected");else b.Background=Brushes.Transparent;
   b.SetResourceReference(ForegroundProperty,selected?"coral":"ink");
   b.FontWeight=selected?FontWeights.DemiBold:FontWeights.Normal;
   AutomationProperties.SetName(b,(string)b.Tag+(selected?"书架，已选中":"书架"));
  }
  (ShelfEmptyTitle301.Text,ShelfEmptyHint301.Text)=shelf301 switch{
   "收藏"=>("还没有收藏","去工程库收藏经常打开的作品。"),
   "已完成"=>("给第一部作品留个位置","去看板标记已完成或归档，即可上架。"),
   _ when data.Items.Count==0=>("从第一份草稿开始","添加本地工程，保留原文件和进度。"),
   _=>("这里还没有草稿","去工程库查看全部作品。")
  };
  EmptyVolumes30.ToolTip=ShelfEmptyHint301.Text;
  if(latest!=null&&full)Moment40("complete",latest.CardTitle30);
  RenderVolumes30();
 }
 void ChangeShelf301(object sender,RoutedEventArgs e){
  data.HomeShelf301=(string)((Button)sender).Tag;explicitShelf301=true;
  RebuildShelf30();RememberShelf301();
 }
 void OpenEmptyShelf301(object sender,RoutedEventArgs e){
  if(shelf301=="已完成")BoardPage(null,null);
  else if(shelf301=="草稿"&&data.Items.Count==0)Browse(null,null);
  else ResetView();
 }
 void RememberShelf301(){
  // 只在用户明确选架、翻页时保存，不让自动刷新或窗口缩放触发写盘。
  data.HomeShelf301=shelf301;
  data.HomeRows301??=new();data.HomeRows301[shelf301]=firstBook30;
  if(volumes30.ElementAtOrDefault(firstBook30) is TrackFile first)anchor301[shelf301]=first.FileName;
  Save();
 }
 // StackPanel 的 ActualWidth 在缩窗后可能仍是上一排书脊的总宽，按外层可见区域分页。
 int Capacity30=>Math.Max(1,(int)Math.Floor((VolumeTrack30.ActualWidth-12)/SpineStep30));
 void ShelfBack30(object s,RoutedEventArgs e){
  if(firstBook30==0)return;
  firstBook30=Math.Max(0,firstBook30-Capacity30);RenderVolumes30();RememberShelf301();
 }
 void ShelfNext30(object s,RoutedEventArgs e){
  if(firstBook30+Capacity30>=volumes30.Length)return;
  firstBook30+=Capacity30;RenderVolumes30();RememberShelf301();
 }
 void RenderVolumes30(){
  if(!IsInitialized||Spines30==null)return;
  int n=volumes30.Length,limit=Capacity30,pages=(n+limit-1)/limit;
  // 翻页只实例化当前排。窗体尺寸变化时将原本第一个书脊保持在可见区。
  firstBook30=Math.Clamp(firstBook30/limit,0,Math.Max(0,pages-1))*limit;
  VolumeCount30.Text=n==0?"":n+" 部";
  Volumes30.Visibility=pages>1?Visibility.Visible:Visibility.Collapsed;
  VolumePage30.Text=(1+firstBook30/limit)+" / "+pages;
  PrevVolumes30.IsEnabled=firstBook30>0;NextVolumes30.IsEnabled=firstBook30+limit<n;
  EmptyVolumes30.Visibility=n==0?Visibility.Visible:Visibility.Collapsed;
  Spines30.Children.Clear();
  if(VolumeTrack30.ActualWidth<1)return;
  foreach(var item in volumes30.Skip(firstBook30).Take(limit)){
   Spines30.Children.Add(Spine30(item,eq(newlyFinished30,item.FileName)));
  }
  newlyFinished30=null;
 }

 // 用稳定的标题散列选择装帧和高度，移动磁盘后仍能认出原书。金线、烫印与脊部高光均由 WPF 绘制。
 // 只截取完整的 Unicode 字素；省略的部分可通过悬停或读屏获得完整标题。
 Button Spine30(TrackFile item,bool opening){
  var swatches=new[]{"#99445A","#356363","#7D5266","#9E6742","#414F76","#684870","#854334","#45634F"};
  string title=string.IsNullOrWhiteSpace(item.Title)?"未命名":item.Title;
  uint seed=title.Aggregate(2166136261u,(v,c)=>unchecked((v^c)*16777619));
  int height=88+(int)((seed>>4)%19);
  var color=SpineInk45(seed,(Color)ColorConverter.ConvertFromString(swatches[seed%swatches.Length]));
  var wrap=new Grid{Width=36,Height=height};
  wrap.Children.Add(new Border{Background=new SolidColorBrush(color),CornerRadius=new CornerRadius(4,4,1,1)});
  wrap.Children.Add(new Border{
   CornerRadius=new CornerRadius(4,4,1,1),BorderThickness=new Thickness(1,1,1,0),
   BorderBrush=new SolidColorBrush(Color.FromArgb(65,255,230,196)),
   Background=new LinearGradientBrush(new GradientStopCollection{
     new(Color.FromArgb(110,0,0,0),0),new(Color.FromArgb(45,255,234,198),.18),
     new(Colors.Transparent,.42),new(Color.FromArgb(25,0,0,0),.86),new(Color.FromArgb(118,0,0,0),1)},0)
  });
  // 细纹以平铺画刷绘制，避免每本书为针脚、布纹逐条创建控件。浅色素笺使用深色印字与棕色压线。
  bool paper=Look45.Spine=="素笺";
  if(Look45.Spine=="藏青布纹"){
   var weave=new DrawingBrush(new GeometryDrawing(null,new Pen(Ink45("#254FC8DF"),.6),Geometry.Parse("M0,0L4,4M0,4L4,0"))){
    ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,4,4),TileMode=TileMode.Tile};
   weave.Freeze();
   wrap.Children.Add(new Border{Background=weave,CornerRadius=new CornerRadius(4,4,1,1)});
  }else if(Look45.Spine=="赤红皮面"){
   wrap.Children.Add(new System.Windows.Shapes.Rectangle{Stroke=Ink45("#A5F5CD89"),RadiusX=2,RadiusY=2,
    StrokeDashArray=new DoubleCollection{2.4,2.4},StrokeThickness=.9,Margin=new Thickness(3)});
  }
  var foil=Ink45(paper?"#8A493A":"#FAD195");
  foreach(int line in new[]{6,height-10,height-7}){
   wrap.Children.Add(new Border{Margin=new Thickness(3,line,3,0),Height=1,VerticalAlignment=VerticalAlignment.Top,Background=foil,Opacity=.81});
  }
  var units=StringInfo.GetTextElementEnumerator(title);
  List<string> letters=[];
  int count=(height-23)/14;
  while(letters.Count<=count&&units.MoveNext()){
   string ch=units.GetTextElement();
   if(!string.IsNullOrWhiteSpace(ch))letters.Add(ch);
  }
  if(letters.Count>count){letters.RemoveAt(count);letters[^1]="…";}
  var spineTitle=new TextBlock{FontFamily=new FontFamily("SimSun"),FontWeight=FontWeights.Bold,FontSize=12.5,LineHeight=14,
   Foreground=Ink45(paper?"#512928":"#FFEFCD"),Text=string.Join("\n",letters),LineStackingStrategy=LineStackingStrategy.BlockLineHeight,
   TextAlignment=TextAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(2,7,2,10)};
  wrap.Children.Add(spineTitle);
  var b=new Button{Style=(Style)Resources["spine30"],Content=wrap,ToolTip=title+"    "+item.Status+"\n"+item.FileName,
   Margin=new Thickness(2,0,2,0),Tag=item,Opacity=item.Modified==default?.68:1};
  AutomationProperties.SetName(b,"查看作品档案 "+title+"，"+item.Status);
  b.Click+=(_,_)=>GoTo(item);
  var move=new TranslateTransform();b.RenderTransform=move;
  void Lift(double y){
   move.BeginAnimation(TranslateTransform.YProperty,null);
   if(full)move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(y,TimeSpan.FromMilliseconds(175)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
  }
  b.MouseEnter+=(_,_)=>Lift(-4);b.MouseLeave+=(_,_)=>Lift(0);
  if(opening&&full)move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(-12,0,TimeSpan.FromMilliseconds(510)){
    EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
  return b;
 }
}
