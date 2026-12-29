// 6.0.1 / 7.0 运行体验。入口为构造函数、运行偏好页和维护时钟。
// 只持久化本书房的选择；测时不包含用户路径，自动清理永远沿用手动预览的双重白名单。
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Angel;

public sealed partial class ShelfData {
 public int CacheLimit70 {get;set;}=2048;
 public string Cleanup70 {get;set;}="手动";
 public int Density70 {get;set;}=1;
 public List<string> Quick70 {get;set;}=["work70","ask70","daily70"];
}
public partial class Study {
 readonly Stopwatch boot70=Stopwatch.StartNew();
 readonly List<string> phases70=[];
 void Phase70(string stage){
  if(boot70.IsRunning)phases70.Add($"{stage}    {boot70.ElapsedMilliseconds:N0} ms");
 }
 // 只复用随程序提供且不会在运行中改变的昼夜背景，绝不按路径缓存用户图片。
 static readonly Dictionary<string,Task<BitmapImage>> covers70=new();
 static Task<BitmapImage> SceneCover70(bool dark){
  var path=Path.Combine(art,"card_home_"+(dark?"night":"day")+"_1200x800.png");
  if(!covers70.TryGetValue(path,out var result)||result.IsFaulted){
   result=Task.Run(()=>TrackFile.LoadArt(path,1200));covers70[path]=result;
  }
  return result;
 }
 // 只合并键盘输入。程序化定位、清空、换库仍是同步操作，以免 Enter 打开上一个结果。
 readonly DispatcherTimer searchDelay70=new(){Interval=TimeSpan.FromMilliseconds(85)};
 bool searchPending70;
 void FlushSearch70(){
  searchDelay70.Stop();
  if(!searchPending70)return;
  searchPending70=false;RefreshList();
 }
 static bool ExtraMatch70(TrackFile x,string q){
  // 单词匹配按字段短路，避免每次击键都为每个项目拼装长路径。
  bool Hit(string v)=>v?.Contains(q,StringComparison.OrdinalIgnoreCase)==true;
  return q.Contains(' ')?Hit(string.Join(" ",x.Bookmark,x.LastNote,x.Suggested,x.Family,x.Audio,x.Purpose60)):
   Hit(x.Bookmark)||Hit(x.LastNote)||Hit(x.Suggested)||Hit(x.Family)||Hit(x.Audio)||Hit(x.Purpose60);
 }
 void OnQuery70(){
  if(Shelf==null||Hint==null)return;
  searchDelay70.Stop();cardPage30=0;searchPending70=true;
  if(Query.IsKeyboardFocused&&Query.Text.Length>0&&data.Items.Count>=300)searchDelay70.Start();
  else FlushSearch70();
 }
 void SetupRuntime70(){
  Phase70("导航与交互");
  searchDelay70.Tick+=(_,_)=>FlushSearch70();
  Query.LostKeyboardFocus+=(_,_)=>FlushSearch70();
  ContentRendered+=(_,_)=>{Phase70("首帧已显示");boot70.Stop();};
  Closed+=(_,_)=>searchDelay70.Stop();
  Shelf.PreviewMouseLeftButtonDown+=BeginMarquee70;
  ApplyDensity70();
 }
 void ApplyDensity70(){
  if(data==null)return;
  int d=Math.Clamp(data.Density70,0,2);
  Resources["padding70"]=new Thickness(10+4*d,6+3*d,10+4*d,6+3*d);
  Resources["rowHeight70"]=(double)(51+10*d);
 }
 // 框选仅从列表空处或按住 Alt 后开始；普通拖动继续交给卡片跨页操作。
 // 在虚拟化列表中只枚举已实例化的容器，不强制为数万条记录生成 UI。
 void BeginMarquee70(object sender,MouseButtonEventArgs args){
  if(Sheet.IsVisible||Curtain40.IsVisible||args.ClickCount!=1||args.OriginalSource is not DependencyObject node||
   Ancestor50<System.Windows.Controls.Primitives.ScrollBar>(node)!=null||
   (Ancestor50<ListBoxItem>(node)!=null&&!Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)))return;
  var layer=System.Windows.Documents.AdornerLayer.GetAdornerLayer(Shelf);if(layer==null||!Shelf.CaptureMouse())return;
  args.Handled=true;var from=args.GetPosition(Shelf);var adorn=new Band70(Shelf);layer.Add(adorn);
  var prior=Keyboard.Modifiers.HasFlag(ModifierKeys.Control)?Shelf.SelectedItems.OfType<TrackFile>().ToHashSet():[];
  var cells=new List<ListBoxItem>();
  void Collect(DependencyObject d){
   if(d is ListBoxItem cell){cells.Add(cell);return;}
   for(int i=0;i<VisualTreeHelper.GetChildrenCount(d);i++)Collect(VisualTreeHelper.GetChild(d,i));
  }
  Collect(Shelf);
  void Move(object _,MouseEventArgs e){
   if(e.LeftButton!=MouseButtonState.Pressed){End();return;}
   var rect=new Rect(from,e.GetPosition(Shelf));adorn.Box=rect;adorn.InvalidateVisual();
   if(rect.Height+rect.Width<4)return;
   foreach(var c in cells.Where(c=>c.IsVisible&&c.DataContext is TrackFile)){
    var t=(TrackFile)c.DataContext;
    c.IsSelected=prior.Contains(t)||rect.IntersectsWith(new Rect(c.TranslatePoint(new(),Shelf),c.RenderSize));
   }
   e.Handled=true;
  }
  void End(){
   Shelf.PreviewMouseMove-=Move;Shelf.PreviewMouseLeftButtonUp-=Up;Shelf.LostMouseCapture-=Lost;
   layer.Remove(adorn);if(Shelf.IsMouseCaptured)Shelf.ReleaseMouseCapture();
  }
  void Up(object _,MouseButtonEventArgs e){End();e.Handled=true;}
  void Lost(object _,MouseEventArgs e)=>End();
  Shelf.PreviewMouseMove+=Move;Shelf.PreviewMouseLeftButtonUp+=Up;Shelf.LostMouseCapture+=Lost;
 }
 sealed class Band70:System.Windows.Documents.Adorner {
  public Rect Box;
  public Band70(UIElement child):base(child){IsHitTestVisible=false;}
  protected override void OnRender(DrawingContext dc){
   dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(40,230,105,125)),new Pen(Brushes.IndianRed,1),Box);
  }
 }

 // 以系统已有的最后读取时间与写入时间中较新者估算热度。系统禁用访问时间时回落到写入日期。
 // 先产生不可变计划，执行时 Purge40 重新核对同一路径、大小和时间，拒绝重解析点。
 static List<Cache40> PlanCache70(List<Cache40> all,string rule,long budget,DateTime utc){
  DateTime Hot(Cache40 file){
   try{var seen=File.GetLastAccessTimeUtc(file.PathName);return seen>file.Date?seen:file.Date;}catch{return file.Date;}
  }
  if(rule=="闲置 30 天")return all.Where(x=>Hot(x)<utc.AddDays(-30)).ToList();
  if(rule!="容量上限"||budget<0)return [];
  var total=all.Sum(x=>x.Length);var result=new List<Cache40>();
  if(total<=budget)return result;
  // 一次清到上限的九成，避免每生成一幅缩略图就重复回收。
  foreach(var file in all.OrderBy(Hot).ThenBy(x=>x.PathName)){
   if(total<=budget*9/10)break;result.Add(file);total-=file.Length;
  }
  return result;
 }
 bool pruning70;
 async Task MaintainCache70(){
  if(data==null||pruning70||data.CleanOnExit60||data.Cleanup70 is not ("容量上限" or "闲置 30 天"))return;
  var owner=data;var folder=LibraryDir30;var policy=data.Cleanup70;var limit=data.CacheLimit70;
  pruning70=true;
  try{
   var take=await Task.Run(()=>PlanCache70(CacheEntries40(folder),policy,Math.Clamp(limit,64,65536)*1048576L,DateTime.UtcNow));
   if(owner!=data||folder!=LibraryDir30||policy!=data.Cleanup70||limit!=data.CacheLimit70||take.Count==0||closeAfter30)return;
   var n=await Task.Run(()=>Purge40(folder,take));
   if(owner==data&&n>0)Log60("自动清理了 "+n+" 项可再生缓存");
  }catch(Exception ex){Error40("自动清理缓存",ex);}finally{pruning70=false;}
 }
 void SetCache70(string policy){
  data.CleanOnExit60=policy=="退出时";
  data.Cleanup70=data.CleanOnExit60?"手动":policy;Save();
 }
 // 统计文件清单可能触发移动盘 I/O，离开页面或切库后不再向新库展示旧结果。
 void Runtime70(){
  Panel45("运行偏好","缓存只清理本库内可重新生成的波形与缩略图。");
  var grid=Head40(SettingsRoot,"运行偏好",SButton30("常用操作",QuickDesk70),SButton30("查看占用与清理",()=>_=SpacePreview40(),true));
  var panels=Split40(1.07,1);grid.Children.Add(panels);
  var left=new StackPanel();var right=new StackPanel();Side40(panels,Scroll40(left),0);Side40(panels,Scroll40(right),1);
  var c=SGroup30(left,"存储与缓存","离线试听、封面原件、已导入的素材、备份与历史记录始终保留。");
  var used=SText30("正在统计…");c.Children.Add(used);var owner=data;var folder=LibraryDir30;
  var rule=data.CleanOnExit60?"退出时":data.Cleanup70;
  Button choice=null,size=null;
  choice=SButton30(rule+"  ▾",()=>Menu(choice,["手动","退出时","容量上限","闲置 30 天"],x=>{SetCache70(x);Runtime70();}));
  size=SButton30(data.CacheLimit70+" MB  ▾",()=>Menu(size,["64","128","256","512","1024","2048","4096","8192"],v=>{data.CacheLimit70=int.Parse(v);SetCache70("容量上限");Runtime70();}));
  c.Children.Add(SBar30(choice,size));c.Children.Add(SText30("更改容量会启用容量上限。维护每半小时检查一次，优先释放较早访问的文件。"));
  async Task Stats(){
   try{
    var rows=await Task.Run(()=>CacheEntries40(folder));
    if(data!=owner)return;
    var sum=rows.Sum(x=>x.Length);var pic=rows.Where(x=>x.PathName.EndsWith(".png",StringComparison.OrdinalIgnoreCase)).Sum(x=>x.Length);
    used.Text="封面缩略图     "+Bytes(pic)+"\n波形与读数     "+Bytes(sum-pic)+"\n共 "+rows.Count+" 项     "+Bytes(sum);
   }catch{used.Text="暂时无法读取缓存目录。";}
  }
  _=Stats();
  var display=SGroup30(left,"界面密度","调整通用按钮和工程列表的留白。按住 Alt 在列表拖动可以框选可见行。");
  display.Children.Add(SBar30(new[]{"紧凑","标准","宽松"}.Select((s,i)=>SButton30(s,()=>{data.Density70=i;ApplyDensity70();Save();Runtime70();},data.Density70==i)).ToArray()));
  var bench=SGroup30(right,"启动诊断","本次主窗口从构造开始的累计耗时，不含系统载入运行时的时间。");
  bench.Children.Add(SText30(string.Join("\n\n",phases70)));
  var safety=SGroup30(right,"设备与数据","自动清理策略不传入新设备。监视的导出目录也需要在新设备上重新选择。");
  safety.Children.Add(SBar30(SButton30("资料监视",WatchDesk70),SButton30("备份演练",SafeDesk70)));
 }
}
