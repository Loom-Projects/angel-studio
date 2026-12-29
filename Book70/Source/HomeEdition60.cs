// 5.0.1 首页布局。持久化只保存栏目键、布局草稿的已确认副本和主作品 ID，不包含工程路径。
// InitHome60 仅替换现有首页同一位置的容器；旧自动化与键盘导航仍直接使用原 Button 集合。
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
namespace Angel;
public sealed class LayoutSlot60{
 public string Name {get;set;}="";
 public List<string> Order {get;set;}=[];
 public List<string> Hidden {get;set;}=[];
 public List<string> Wide {get;set;}=[];
}
public sealed partial class ShelfData{
 public List<string> MorePins60 {get;set;}=[];
 public List<string> WideKeys60 {get;set;}=[];
 public List<LayoutSlot60> Layouts60 {get;set;}=[];
 public string CurrentLayout60 {get;set;}="";
}
public partial class Study{
 HashSet<string> editWide60=[];
 List<LayoutSlot60> slots60=[];
 string editName60="";
 UniformGrid recentOverlay60;
 Button recentLeft60,recentRight60;
 TextBlock recentPage60;
 TrackFile[] recentItems60=[];
 int recentOffset60;
 string retained60="";
 bool WideHome60(string key)=>data.WideKeys60?.Contains(key)==true;
 string HomeDimensions60()=>"|"+string.Join(",",order40.Where(WideHome60));
 void ApplyDimensions60(){
  FitFrame30();
  // 插画和书架的原节点不能套入缩放器。小卡放宽后让行高也跟着增加，仍支持可访问键盘焦点。
  foreach(var key in order40.Skip(3))Block40(key).MinHeight=WideHome60(key)?118:0;
  if(recentOverlay60!=null&&homeOwner301==data&&last!=null&&recentItems60.Length>0)DrawRecent60();
 }
 public void Layout60(){
  if(activePage!=Landing)HomePage(null,null);
  ClosePanels45();HomeSettings40();
 }
 static LayoutSlot60 CleanSlot60(LayoutSlot60 slot){
  var order=NormalizeHomeOrder40(slot.Order);
  var hidden=order.Where(k=>slot.Hidden?.Contains(k)==true).ToList();
  if(hidden.Count==order.Count)hidden.Remove("resume");
  return new(){Name=(slot.Name??"").Trim(),Order=order,Hidden=hidden,Wide=order.Where(k=>slot.Wide?.Contains(k)==true).ToList()};
 }
 void BeginLayout60(){
  slots60=(data.Layouts60??[]).Where(s=>s!=null&&!string.IsNullOrWhiteSpace(s.Name)).Select(CleanSlot60)
   .DistinctBy(s=>s.Name).ToList();editName60=data.CurrentLayout60??"";
  editWide60=order40.Where(WideHome60).ToHashSet();
 }
 void SaveLayout60(){
  data.WideKeys60=order40.Where(editWide60.Contains).ToList();
  data.Layouts60=slots60.Select(CleanSlot60).ToList();data.CurrentLayout60=editName60;
 }
 bool DraftSlot60(string raw){
  string label=(raw??"").Trim();
  if(label.Length==0||label.Length>22||label.Contains('\n')||label.Contains('\r'))return false;
  var snap=CleanSlot60(new(){Name=label,Order=editOrder40,Hidden=editHidden40.ToList(),Wide=editWide60.ToList()});
  slots60.RemoveAll(s=>s.Name==label);slots60.Insert(0,snap);editName60=label;return true;
 }
 void LoadSlot60(LayoutSlot60 slot){
  var snap=CleanSlot60(slot);editName60=snap.Name;editOrder40=snap.Order;
  editHidden40=snap.Hidden.ToHashSet();editWide60=snap.Wide.ToHashSet();DrawHomeSettings40();
 }
 void LayoutTools60(Panel panel){
  var line=new WrapPanel{Margin=new Thickness(0,0,0,7)};
  var title=PText("布局名",13,"sub");title.Margin=new Thickness(0,0,8,8);line.Children.Add(title);
  var name=Input40(editName60,"输入布局名称",22);name.Width=146;
  line.Children.Add(name);line.Children.Add(HomeButton40("存入草稿",()=>{
   if(!DraftSlot60(name.Text)){Say("请输入有效的布局名称。");return;}
   DrawHomeSettings40();Say("已收录布局草稿。点应用后同名布局将更新。");
  }));
  Button load=null;
  load=HomeButton40("我的布局  "+slots60.Count+"  ▾",()=>Menu(load,slots60.Select(s=>s.Name),k=>LoadSlot60(slots60.First(s=>s.Name==k))));
  load.IsEnabled=slots60.Count!=0;line.Children.Add(load);
  line.Children.Add(HomeButton40("移除",()=>{
   if(slots60.RemoveAll(s=>s.Name==name.Text.Trim())==0){Say("先选择要移除的布局。");return;}
   editName60="";DrawHomeSettings40();
  }));
  line.Children.Add(HomeButton40("极简首页",()=>LoadSlot60(new(){Order=["resume","recent"],Hidden=order40.Skip(2).ToList(),Wide=["resume","recent"]})));
  line.Children.Add(HomeButton40("创作优先",()=>LoadSlot60(new(){Order=["resume","reminder","ideas","listen","recent","shelf","old","stats"],Hidden=["old"]})));
  panel.Children.Add(line);
 }
 // 使用专有拖放格式，拒绝从外部传入路径或任意数据。窗口级文件拖放器不会误收布局键。
 const string TileKind60="Angel.Book.HomeTile.6";
 bool ShiftTile60(string source,string target){
  int a=editOrder40.IndexOf(source),b=editOrder40.IndexOf(target);
  if(a<0||b<0||a==b)return false;
  editOrder40.RemoveAt(a);editOrder40.Insert(b,source);return true;
 }
 void DragTile60(Border tile,string key){
  Point? down=null;tile.AllowDrop=true;
  tile.MouseLeftButtonDown+=(_,e)=>down=e.GetPosition(tile);
  tile.MouseMove+=(_,e)=>{
   if(e.LeftButton!=MouseButtonState.Pressed){down=null;return;}
   if(down==null||(e.GetPosition(tile)-down.Value).Length<6)return;
   down=null;DragDrop.DoDragDrop(tile,new DataObject(TileKind60,key),DragDropEffects.Move);
  };
  tile.DragOver+=(_,e)=>{if(e.Data.GetDataPresent(TileKind60)){tile.Opacity=.6;e.Effects=DragDropEffects.Move;e.Handled=true;}};
  tile.DragLeave+=(_,_)=>tile.Opacity=1;
  tile.Drop+=(_,e)=>{
   tile.Opacity=1;
   if(!e.Data.GetDataPresent(TileKind60)||e.Data.GetData(TileKind60) is not string other)return;
   e.Handled=true;if(ShiftTile60(other,key))DrawHomeSettings40();
  };
 }
 void InitHome60(){
  animator.Tick+=(_,_)=>BeatLight60();
  var top=(DockPanel)AngelButton40.Parent;
  var room=HomeButton40("沉浸书房",Room60);
  room.SetResourceReference(ForegroundProperty,"coral");room.ToolTip="进入可交互的插画书房";
  DockPanel.SetDock(room,Dock.Right);top.Children.Insert(1,room);
  var search=HomeButton40("\uE721",()=>SearchPage45(""));
  search.FontFamily=new FontFamily("Segoe MDL2 Assets");search.ToolTip="全局搜索　Ctrl+K";
  DockPanel.SetDock(search,Dock.Right);top.Children.Insert(2,search);
  // 显式留出日期与问候的位置。紧凑窗口只隐藏冗余说明，不取消操作入口。
  void Fit(){
   Today.Visibility=top.ActualWidth<835?Visibility.Collapsed:Visibility.Visible;
   Greeting40.Visibility=top.ActualWidth<947?Visibility.Collapsed:Visibility.Visible;
  }
  top.SizeChanged+=(_,_)=>Fit();
  var head=(DockPanel)RecentHeading.Parent;
  void Put(FrameworkElement v){DockPanel.SetDock(v,Dock.Right);head.Children.Insert(1,v);}
  // Dock.Right 依子节点顺序从右向左排，插入位置固定时先放左箭头。
  Put(recentLeft60=HomeButton40("‹",()=>ShiftRecent60(-1)));
  Put(recentPage60=PText("",12,"sub"));
  Put(recentRight60=HomeButton40("›",()=>ShiftRecent60(1)));
  foreach(var b in new[]{recentLeft60,recentRight60}){b.FontSize=19;b.Padding=new Thickness(11,1,11,1);b.ToolTip=b==recentLeft60?"向前翻":"向后翻";}
  var box=new Grid{Margin=new Thickness(-5,0,-5,0)};
  RecentBlock40.Children.Remove(RecentCards);RecentCards.Margin=default;box.Children.Add(RecentCards);
  box.Children.Add(recentOverlay60=new UniformGrid{Rows=1});
  RecentBlock40.Children.Add(box);
  box.PreviewMouseWheel+=(_,e)=>{
   // 正常滚轮继续滚动整页，Shift+滚轮只翻近期作品，避免截断页面的纵向导航。
   if(!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))return;
   e.Handled=true;ShiftRecent60(e.Delta<0?1:-1);
  };
  box.IsManipulationEnabled=true;
  box.ManipulationStarting+=(_,e)=>{e.Mode=ManipulationModes.TranslateX;e.ManipulationContainer=box;e.Handled=true;};
  box.ManipulationCompleted+=(_,e)=>{double dx=e.TotalManipulation.Translation.X;if(Math.Abs(dx)>55)ShiftRecent60(dx<0?1:-1);};
 }
 List<TrackFile> PinnedWorks60()=>data.Items.Where(x=>IsHomePin40(x)&&!Excluded40(x)).OrderByDescending(x=>x.ProjectId==data.HomePin40).ToList();
 void SetPin60(TrackFile x,bool on){
  // 保留旧版首选 ID。主作品退出固定列表后，下一份作品自动补位，收藏星标始终独立。
  var ids=new[]{data.HomePin40}.Concat(data.MorePins60??[]).Where(id=>!string.IsNullOrWhiteSpace(id)&&id!=x.ProjectId).Distinct().ToList();
  var visible=data.Items.Where(t=>!Excluded40(t)).Select(t=>t.ProjectId).ToHashSet();
  ids.RemoveAll(id=>!visible.Contains(id));
  if(on)ids.Insert(0,x.ProjectId);
  data.HomePin40=ids.FirstOrDefault()??"";data.MorePins60=ids.Skip(1).ToList();
 }
 void PinMenu60(Button anchor){
  var items=PinnedWorks60().Select((t,i)=>(t,title:$"{i+1:00}   {t.CardTitle30}")).ToDictionary(v=>v.title,v=>v.t);
  Menu(anchor,items.Keys,key=>ChooseRecommendation40(items[key],PinAction40));
 }
 int RecentSize60=>WideHome60("recent")?3:4;
 void BeginRecent60(TrackFile[] online){
  // 日常书房有上万份工程时，只呈现一行按钮；翻页复用当前排序结果。切库不继承位置。
  recentItems60=online.Skip(1).OrderByDescending(IsHomePin40).ThenByDescending(x=>x.Recent).ThenByDescending(x=>x.Modified).ToArray();
  int offset=Array.FindIndex(recentItems60,x=>x.ProjectId==retained60);
  recentOffset60=offset<0?0:offset/RecentSize60*RecentSize60;
  DrawRecent60();
 }
 void ShiftRecent60(int delta){
  int next=recentOffset60+delta*RecentSize60;
  if(next<0||next>=recentItems60.Length||last==null||activePage!=Landing)return;
  recentOffset60=next;DrawRecent60();
  if(full)Transition(RecentCards);
 }
 void DrawRecent60(){
  if(recentOverlay60==null)return;
  RecentCards.Children.Clear();recentOverlay60.Children.Clear();
  int size=RecentSize60,n=recentItems60.Length;
  recentOffset60=Math.Max(0,Math.Min(n-1,recentOffset60))/size*size;
  retained60=n>0?recentItems60[recentOffset60].ProjectId:"";
  recentPage60.Text=$"{1+recentOffset60/size}  /  {Math.Max(1,(n+size-1)/size)}";
  recentPage60.ToolTip="Shift + 滚轮或水平轻扫切换";
  recentLeft60.IsEnabled=recentOffset60>0;recentRight60.IsEnabled=recentOffset60+size<n;
  foreach(var v in new FrameworkElement[]{recentLeft60,recentRight60,recentPage60})v.Visibility=n>size?Visibility.Visible:Visibility.Collapsed;
  RecentCards.Columns=recentOverlay60.Columns=n==0?0:Math.Min(size,n);
  foreach(var item in recentItems60.Skip(recentOffset60).Take(size)){
   bool Live()=>homeOwner301==data&&data.Items.Contains(item);
   var b=new Button{Content=item,ContentTemplate=(DataTemplate)Resources["jacket"],Padding=new Thickness(1),Margin=new Thickness(5,0,5,0),HorizontalContentAlignment=HorizontalAlignment.Stretch};
   b.SetResourceReference(BackgroundProperty,"panel");
   b.Click+=(_,_)=>{if(Live())GoTo(item);};
   var tools=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,Orientation=Orientation.Horizontal,
    Visibility=Visibility.Hidden,Margin=new Thickness(0,78,0,0),Background=Brushes.Transparent};
   Button Tool(string title,Action act){
    var v=HomeButton40(title,()=>{if(Live())act();});v.SetResourceReference(BackgroundProperty,"panel");
    v.Padding=new Thickness(8,4,8,4);v.FontSize=12;v.Margin=new Thickness(2,0,2,0);tools.Children.Add(v);return v;
   }
   void Star(){
    item.Pinned=!item.Pinned;Save();RebuildShelf30();DrawRecent60();Say(item.Pinned?"已收藏":"取消收藏");
   }
   Tool("试听",()=>Hear40(item));Tool("打开",()=>OpenPlainFromCard60(item));Tool(item.Pinned?"★":"☆",Star).ToolTip=item.Pinned?"取消收藏":"加入收藏";
   b.MouseRightButtonUp+=(_,e)=>{
    e.Handled=true;
    if(!Live())return;
    Menu(b,["作品档案","试听","普通打开",item.Pinned?"取消收藏":"加入收藏","推荐设置…"],action=>{
     if(!Live())return;
     switch(action){
      case "作品档案":OpenDossier(item);break;
      case "试听":Hear40(item);break;
      case "普通打开":OpenPlainFromCard60(item);break;
      case "推荐设置…":Recommendation40(item,b);break;
      default:Star();break;
     }
    });
   };
   // 两个同宽图层共享悬停判定，避免从封面移到操作区的一瞬间把操作区收起。
   void Sync(){
    bool show=b.IsMouseOver||tools.IsMouseOver||b.IsKeyboardFocusWithin||tools.IsKeyboardFocusWithin;
    tools.Visibility=show?Visibility.Visible:Visibility.Hidden;
    b.RenderTransform=full&&show?new TranslateTransform(0,-2):Transform.Identity;
   }
   void Later()=>Dispatcher.InvokeAsync(Sync,System.Windows.Threading.DispatcherPriority.Input);
   b.MouseEnter+=(_,_)=>Sync();b.MouseLeave+=(_,_)=>Later();tools.MouseLeave+=(_,_)=>Later();
   b.IsKeyboardFocusWithinChanged+=(_,_)=>Later();tools.IsKeyboardFocusWithinChanged+=(_,_)=>Later();
   b.ToolTip="查看作品 · 右键管理\n"+item.FileName;
   RecentCards.Children.Add(b);recentOverlay60.Children.Add(tools);
  }
 }
 void OpenPlainFromCard60(TrackFile x){
  if(x.Modified==default)GoTo(x);else Start(x,null,false);
 }
}
