// 4.5 窗口与首页外壳。InitVisual30 在索引读取后调用 InitScene45。
// 栏宽和主题跟随书房索引，位置仅记在本机 Library/Local。所有长度为 DIP，窗口边界另在 Win32 层核对设备像素。
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace Angel;

public sealed partial class ShelfData {
 public SceneStyle45 Scene45 {get;set;}=new();
 public bool Guided45 {get;set;}
}
// 仅包含可携带外观数据。壁纸是主动选择并缩放后的 JPEG，绝不存源路径。窗口坐标不随外观分享。
public sealed class SceneStyle45 {
 public string Period {get;set;}="跟随时间";
 public string Season {get;set;}="跟随日期";
 public string Weather {get;set;}="花瓣";
 public string Actor {get;set;}="跟随工作";
 public string Desk {get;set;}="阅读灯";
 public string Collect {get;set;}="靠右";
 public string Wood {get;set;}="胡桃木";
 public string Spine {get;set;}="彩色烫金";
 public string Palette {get;set;}="彼岸红";
 public string Face {get;set;}="微软雅黑";
 public string Density {get;set;}="标准";
 public int TypeSize {get;set;}=14;
 public int Navigation {get;set;}=210;
 public int Inspector {get;set;}=41;
 public int Light {get;set;}=65;
 public bool Folded {get;set;}
 public bool Remember {get;set;}=true;
 public byte[] Wallpaper {get;set;}
 // 草稿只替换图片引用；程序从不就地改动已完成的图像字节。
 public SceneStyle45 Copy()=>(SceneStyle45)MemberwiseClone();
}

public partial class Study {
 SceneStyle45 editing45;
 SceneStyle45 Look45=>editing45??(data.Scene45??=new());
 bool away45,initialized45;
 ShelfData sceneOwner45;
 ColumnDefinition[] rightRail45;
 readonly DispatcherTimer dayPart45=new(){Interval=TimeSpan.FromMinutes(1)};
 static readonly string[] phases45=["跟随时间","清晨","午后","黄昏","夜晚","深夜"];
 static readonly string[] weather45=["花瓣","细雨","灯火","晴空","应季","落叶","初雪"];
 static readonly string[] actors45=["跟随工作","日常轮换","静立","读谱","写作","发簪","整理书架","戴耳机","喝茶","打盹","望向窗外","翻书","隐藏"];
 static readonly string[] seasons50=["跟随日期","春","夏","秋","冬","关闭"];
 static readonly string[] desks45=["阅读灯","咖啡杯","黑胶","留白"];
 static readonly string[] placement45=["靠右","居中","隐藏"];
 static readonly string[] woods45=["胡桃木","樱桃木","白橡木","乌木"];
 static readonly string[] spines45=["彩色烫金","藏青布纹","赤红皮面","素笺"];
 static readonly string[] palettes45=["彼岸红","松石绿","靛蓝","紫藤","琥珀"];
 static readonly string[] faces45=["微软雅黑","等线","宋体","楷体"];
 static readonly string[] densities45=["紧凑","标准","宽松"];

 // 相同约束同时用于旧索引的容错加载和手工导入。数值不得导致内容区小于排版基线。
 static SceneStyle45 Clean45(SceneStyle45 value){
  var p=value?.Copy()??new();
  static string Valid(string key,string[] allowed)=>allowed.Contains(key)?key:allowed[0];
  p.Period=Valid(p.Period,phases45);p.Weather=Valid(p.Weather,weather45);
  p.Season=Valid(p.Season,seasons50);
  p.Actor=Valid(p.Actor,actors45);p.Desk=Valid(p.Desk,desks45);p.Collect=Valid(p.Collect,placement45);
  p.Wood=Valid(p.Wood,woods45);p.Spine=Valid(p.Spine,spines45);
  p.Palette=Valid(p.Palette,palettes45);p.Face=Valid(p.Face,faces45);
  if(!densities45.Contains(p.Density))p.Density="标准";
  p.Navigation=Math.Clamp(p.Navigation,194,266);p.Inspector=Math.Clamp(p.Inspector,34,48);
  p.TypeSize=Math.Clamp(p.TypeSize,13,16);p.Light=Math.Clamp(p.Light,25,90);
  if(p.Wallpaper is {Length:0 or >1048576})p.Wallpaper=null;
  return p;
 }
 void InitScene45(){
  initialized45=true;
  InitSpaces50();InitHome60();
  SetOwner45();InitWindow45();
  Loaded+=(_,_)=>{PaintScene45();Animate();};
  Activated+=(_,_)=>FocusScene45(true);
  Deactivated+=(_,_)=>FocusScene45(false);
  DpiChanged+=(_,_)=>Dispatcher.InvokeAsync(()=>{
   FitToScreen45();FitFrame30();RefreshRails45();RenderVolumes30();
  },DispatcherPriority.Loaded);
  dayPart45.Tick+=(_,_)=>UpdateClock50();
  Closed+=(_,_)=>{dayPart45.Stop();Petals.Children.Clear();};
  Scene.SizeChanged+=(_,_)=>{DrawDesk45();SeasonLayer50();};
  Companion40.SizeChanged+=(_,_)=>DrawProps50();
  Curtain40.IsVisibleChanged+=(_,_)=>{if(Curtain40.IsVisible)RetireMoment40();Animate();};
  Landing.IsVisibleChanged+=(_,_)=>{
   if(!Landing.IsVisible){ClosePanels45();CloseHomeSettings40();}
  };
  // 只截获当前展开面板的退出操作。全局命令搜索、返回和隐私遮罩的快捷键由外壳处理。
  PreviewKeyDown+=(_,e)=>{
   if(IsRoom60&&e.Key==Key.Escape&&!Sheet.IsVisible&&!Curtain40.IsVisible&&openMenu==null){
    HomePage(null,null);e.Handled=true;return;
   }
   if(activePage!=Landing||e.Key!=Key.Escape||Sheet.IsVisible||Curtain40.IsVisible||openMenu!=null)return;
   if(AppearancePanel45.IsVisible||AlbumPanel45.IsVisible||Intro45.IsVisible){
    if(Intro45.IsVisible)DismissGuide45();
    ClosePanels45();e.Handled=true;
   }
  };
 }
 void FocusScene45(bool active){
  away45=!active;
  if(away45){RetireMoment40();dayPart45.Stop();}
  else{dayPart45.Start();UpdateClock50();}
  Animate();
 }
 void SetOwner45(){
  if(ReferenceEquals(sceneOwner45,data))return;
  sceneOwner45=data;editing45=null;data.Scene45=Clean45(data.Scene45);
  ClosePanels45();ApplyLook45();
 }
 void HomeScene45(){
  SetOwner45();PaintScene45();
  if(data.Items.Count==0&&data.Ideas.Count==0&&!data.Guided45&&!AppearancePanel45.IsVisible&&!AlbumPanel45.IsVisible)
   DrawGuide45();
  else if(data.Items.Count!=0)HideGuide45();
 }
 static void AddNav45(Button b,string icon,string title){
  var stack=new StackPanel{Orientation=Orientation.Horizontal};
  stack.Children.Add(new TextBlock{FontFamily=new FontFamily("Segoe MDL2 Assets"),Text=icon,Width=34,FontSize=16});
  stack.Children.Add(new TextBlock{Text=title+"   ▾",FontSize=15,FontWeight=FontWeights.DemiBold});
  b.Content=stack;AutomationProperties.SetName(b,title);
 }
 static double Scale45(double width,double height,SceneStyle45 p){
  double tone=p.Density switch{"紧凑"=>.94,"宽松"=>1.08,_=>1};
  double required=p.Folded?964:890+p.Navigation;
  return Math.Min(tone,Math.Min(width/required,height/710));
 }
 void ApplyLook45(){
  if(!initialized45)return;
  FontFamily=new FontFamily(Look45.Face switch{
   "宋体"=>"SimSun, Microsoft YaHei UI","楷体"=>"KaiTi, Microsoft YaHei UI",
   "等线"=>"DengXian, Microsoft YaHei UI",_=>"Microsoft YaHei UI"});
  FontSize=Look45.TypeSize;
  LastTitle.FontFamily=FontFamily;
  Paint();FitFrame30();NavLayout45();RefreshRails45();
  // 选择外观时页面不一定重建。主动替换休息姿态与粒子，避免“预览细雨”仍在播放上一组落花。
  // 当前试听和录音保留其动作，结束后由播放入口恢复这里设置的 restPose。
  if(activePage!=null){
   restPose=PagePose45(activePage==Composer?"render":"reading");
   if(pose!="playing"&&pose!="rec"&&!lastBusy30)Pose(restPose);
  }
  PaintScene45();RenderVolumes30();Petals.Children.Clear();Animate();
 }
 void NavLayout45(){
  bool fold=Look45.Folded;
  NavWidth45.Width=new GridLength(immersed50||listenFocus50?0:fold?64:Look45.Navigation);
  FoldNav45.ToolTip=fold?"展开侧栏":"收起侧栏";
  BrandText45.Visibility=SearchText45.Visibility=NewBar45.Visibility=ResizeNav45.Visibility=fold?Visibility.Collapsed:Visibility.Visible;
  Brand45.Margin=new Thickness(fold?6:5,0,0,10);
  NavItems45.Margin=new Thickness(fold?8:12,14,fold?8:12,0);
  NavTail45.Margin=new Thickness(fold?8:12,2,fold?8:12,10);
  DirectNav45.Content=fold?"↗":"直接进入 REAPER   →";
  Companion40.Visibility=fold||Look45.Actor=="隐藏"?Visibility.Collapsed:Visibility.Visible;
  foreach(var b in NavItems45.Children.OfType<Button>().Append(SettingsNav).Concat(spaces50.Select(s=>s.Main))){
   if(b==SearchNav45||b.Content is not StackPanel content||content.Children.Count<2)continue;
   var icon=(TextBlock)content.Children[0];var caption=(TextBlock)content.Children[1];
   caption.Visibility=fold?Visibility.Collapsed:Visibility.Visible;
   caption.FontSize=Math.Clamp(Look45.TypeSize,13,15);
   icon.Width=fold?19:30;icon.TextAlignment=fold?TextAlignment.Center:TextAlignment.Left;
   b.Height=Look45.Density switch{"紧凑"=>27,"宽松"=>32,_=>30};
   b.Margin=new Thickness(0,0,0,1);
   b.HorizontalContentAlignment=fold?HorizontalAlignment.Center:HorizontalAlignment.Left;
   b.Padding=new Thickness(fold?4:13,1,4,1);
   b.ToolTip=AutomationProperties.GetName(b);
  }
  DrawSpaces50();
  if(fold||Look45.Actor=="隐藏")RetireMoment40();
 }
 void FoldNavClick45(object sender,RoutedEventArgs e){
  Look45.Folded=!Look45.Folded;
  NavLayout45();FitFrame30();Animate();
  if(editing45==null)Save();
 }
 void ResizeNavDelta45(object sender,DragDeltaEventArgs e){
  Look45.Navigation=Math.Clamp(Look45.Navigation+(int)Math.Round(e.HorizontalChange),194,266);
  NavWidth45.Width=new GridLength(Look45.Navigation);FitFrame30();
 }
 void ResizeNavDone45(object sender,DragCompletedEventArgs e){if(editing45==null)Save();}
 // 左侧导航为绝对 DIP，右侧信息栏按内容区域百分比保存。GridSplitter 的星号宽度在拖动后重新归一化。
 void RegisterHomeRail45(Grid pair){
  var left=pair.ColumnDefinitions[0];var right=pair.ColumnDefinitions[2];
  left.MinWidth=430;right.MinWidth=248;rightRail45=[left,right];
  var grip=new GridSplitter{Width=10,Background=Brushes.Transparent,HorizontalAlignment=HorizontalAlignment.Center,
   ResizeDirection=GridResizeDirection.Columns,ResizeBehavior=GridResizeBehavior.PreviousAndNext,ToolTip="拖动调整右侧信息栏"};
  Grid.SetColumn(grip,1);pair.Children.Add(grip);grip.DragCompleted+=ResizeRailDone45;RefreshRails45();
 }
 void ResizeRailDone45(object sender,DragCompletedEventArgs e){
  if(sender is not GridSplitter{Parent:Grid parent})return;
  var a=parent.ColumnDefinitions[0].ActualWidth;var b=parent.ColumnDefinitions[2].ActualWidth;
  if(a+b<=0)return;
  Look45.Inspector=Math.Clamp((int)Math.Round(100*b/(a+b)),34,48);
  RefreshRails45();if(editing45==null)Save();
 }
 void RefreshRails45(){
  void Assign(ColumnDefinition a,ColumnDefinition b){
   a.Width=new GridLength(100-Look45.Inspector,GridUnitType.Star);
   b.Width=new GridLength(Look45.Inspector,GridUnitType.Star);
  }
  if(rightRail45!=null)Assign(rightRail45[0],rightRail45[1]);
  Assign(TidyLeft45,TidyRight45);Assign(ArchiveLeft45,ArchiveRight45);
 }
}
