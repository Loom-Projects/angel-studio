// 5.0.1 通知、任务与跨页拖放。所有状态只在本机窗口中存在，切库清除。
// 内部拖动仅使用本次手势持有的模型引用。外部即使提供同名格式也不反序列化或执行其内容。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
namespace Angel;
public partial class Study {
 readonly Queue<(DateTime when,string text)> activity60=new();
 Button bell60;
 string jobTitle60="";
 DateTime lastToast60;
 readonly Dictionary<string,(double x,double y)> offsets60=new();
 void Log60(string message){
  if(string.IsNullOrWhiteSpace(message)||Curtain40?.IsVisible==true)return;
  var now=DateTime.Now;
  if(activity60.Count>0&&activity60.Last().text==message&&(now-lastToast60).TotalSeconds<5)return;
  lastToast60=now;activity60.Enqueue((now,message));
  while(activity60.Count>100)activity60.Dequeue();
  RefreshBell60();
 }
 void RefreshBell60(){
  if(bell60==null)return;
  bell60.Content=copyJob!=null?"处理中…":worker30!=null?"检查中…":scanning?"收录中…":"通知  "+activity60.Count;
  bell60.ToolTip=copyJob!=null?jobTitle60:"本次打开书房期间的运行记录   ·   Ctrl+J";
 }
 void Activity60(){
  Panel45("任务与通知","仅保留本次会话中的最近 100 条消息。切换书房后清空。");
  var panel=new StackPanel();
  var layout=Head40(SettingsRoot,"任务与通知",SButton30("清空",()=>{activity60.Clear();RefreshBell60();Draw();}),SButton30("刷新",Draw,true));
  layout.Children.Add(Scroll40(panel));
  void Draw(){
   panel.Children.Clear();
   var service=SGroup30(panel,"运行中的任务",copyJob!=null?jobTitle60:worker30!=null?serviceInfo30:scanning?"正在收录工程":"当前没有运行中的整理任务");
   if(worker30!=null)service.Children.Add(SButton30("取消目录任务",()=>worker30?.Cancel()));
   if(checkJob!=null)service.Children.Add(SButton30("取消健康检查",()=>checkJob?.Cancel()));
   if(serviceLog30!=null&&serviceLog30.Count>0)SGroup30(panel,"最近一次后台检查",string.Join("\n",serviceLog30.TakeLast(10)));
   var messages=SGroup30(panel,"本次通知",activity60.Count==0?"暂时没有消息。":"");
   foreach(var entry in activity60.Reverse()){
    var row=new DockPanel{Margin=new Thickness(0,6,0,6)};
    var time=PText(entry.when.ToString("HH:mm:ss"),12,"gold");time.Width=84;row.Children.Add(time);
    var text=PText(entry.text,14);text.TextWrapping=TextWrapping.Wrap;row.Children.Add(text);messages.Children.Add(row);
   }
  }
  Draw();
  // 任务结束后重新读取状态。离开本页即停止调度，避免缓存已被替换的页面。
  async Task Follow(){
   while(panel.IsVisible&&(worker30!=null||checkJob!=null||scanning)){
    await Task.Delay(1000);if(panel.IsVisible)Draw();
   }
  }
  Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(()=>_=Follow()));
 }
 // 以当前页与子栏目分别记录滚动，显式历史回跳仍优先使用 History 的精确位置。
 string PositionKey60(FrameworkElement page)=>page==SettingsRoot?"settings/"+section45:page.Name;
 void CacheScroll60(){
  if(activePage==null||travelling45||activePage==SettingsRoot&&section45=="灵感墙")return;
  var box=Viewer45(activePage);if(box!=null)offsets60[PositionKey60(activePage)]=(box.HorizontalOffset,box.VerticalOffset);
 }
 void RestoreScroll60(FrameworkElement page){
  if(travelling45)return;
  Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(()=>{
   if(page!=activePage||!offsets60.TryGetValue(PositionKey60(page),out var offset))return;
   var scroll=Viewer45(page);if(scroll==null)return;
   scroll.ScrollToHorizontalOffset(offset.x);scroll.ScrollToVerticalOffset(offset.y);
  }));
 }
 void ClearFlow60(){
  searchDelay70.Stop();searchPending70=false;ClearDesk70();
  wallDesk60=null;purposeId60=purposeSearch60=wallKey60=storyKey60="";purposeFilter60="全部用途";
  activity60.Clear();offsets60.Clear();serviceLog30=[];RefreshBell60();
 }
 void PinWork60(TrackFile t){
  Wall60();wallDesk60.Add(new(){Type="工程",Title=t.CardTitle30,Source=t.ProjectId});
 }
 void ReferenceToWall60(string file){
  Wall60();wallDesk60.Files([file],null);
 }
 object carry60;
 const string dragKey60="Angel.Book70.Internal.Card";
 void SetupFlow60(){
  // 页脚快捷入口始终只放一个按钮，避免用户增加常用工具后挤掉状态文本。
  if(Notice.Parent is DockPanel footer){
   var quick=new Button{Content="常用",Padding=new Thickness(9,3,9,3),Margin=new Thickness(5,-7,0,-7)};
   quick.Click+=(_,_)=>{
    var actions=spaces50.SelectMany(x=>x.Tools).Where(x=>data.Quick70.Contains(x.Key)).DistinctBy(x=>x.Name).ToList();
    actions.Add(new("edit70","编辑常用操作…",QuickDesk70));
    Menu(quick,actions.Select(t=>t.Name),title=>actions.First(t=>t.Name==title).Open());
   };
   DockPanel.SetDock(quick,Dock.Right);footer.Children.Insert(0,quick);
   bell60=new Button{Padding=new Thickness(9,3,9,3),Margin=new Thickness(7,-7,0,-7)};
   bell60.Click+=(_,_)=>Activity60();DockPanel.SetDock(bell60,Dock.Right);footer.Children.Insert(0,bell60);
   Notice.TextTrimming=TextTrimming.CharacterEllipsis;RefreshBell60();
  }
  PreviewKeyDown+=(_,e)=>{
   if(!e.Handled&&!Sheet.IsVisible&&!Curtain40.IsVisible&&e.Key==Key.J&&Keyboard.Modifiers==ModifierKeys.Control){
    e.Handled=true;Activity60();
   }
  };
  // 普通单击仍归原控件，只有超出系统拖动阈值才开始内部拖动。
  Point start=default;object pending=null;
  PreviewMouseLeftButtonDown+=(_,e)=>{
   pending=null;if(Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)||e.ClickCount!=1||Sheet.IsVisible||Curtain40.IsVisible||e.OriginalSource is not DependencyObject node)return;
   start=e.GetPosition(this);var button=Ancestor50<Button>(node);
   if(button?.Tag is ListenSource50 src)pending=src;else if(activePage==BoardRoot)return;
   else if(button==null&&Ancestor50<ListBoxItem>(node) is {} cell&&cell.Content is TrackFile or Idea)pending=cell.Content;
  };
  PreviewMouseLeftButtonUp+=(_,_)=>pending=null;
  PreviewMouseMove+=(_,e)=>{
   if(pending==null||e.LeftButton!=MouseButtonState.Pressed||Sheet.IsVisible||Curtain40.IsVisible||carry60!=null)return;
   var d=e.GetPosition(this)-start;
   if(Math.Abs(d.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(d.Y)<SystemParameters.MinimumVerticalDragDistance)return;
   carry60=pending;pending=null;
   try{Say("拖到「灵感阁」上墙，拖到「作品」关联，拖到「留声室」试听。");
    DragDrop.DoDragDrop(this,new DataObject(dragKey60,"card"),DragDropEffects.Copy);
   }finally{carry60=null;}
  };
  Button Target(DragEventArgs e)=>e.OriginalSource is DependencyObject d?Ancestor50<Button>(d):null;
  PreviewDragOver+=(_,e)=>{
   if(carry60==null)return;
   var dest=Target(e);e.Handled=true;
   e.Effects=!Curtain40.IsVisible&&!Sheet.IsVisible&&(dest==Notes||dest==WorksNav45||dest==ListenNav)?DragDropEffects.Copy:DragDropEffects.None;
  };
  PreviewDrop+=(sender,e)=>{
   if(Sheet.IsVisible||Curtain40.IsVisible)return;
   var dest=Target(e);
   if(carry60!=null){
    e.Handled=true;var obj=carry60;
    // 延迟到拖动手势退出之后再替换控件树，避免监听页尚持鼠标捕获时被销毁。
    Dispatcher.BeginInvoke(new Action(()=>RouteCard60(obj,dest)));return;
   }
   if(e.Handled||e.Data.GetData(DataFormats.FileDrop) is not string[] files||files.Length==0)return;
   if(activePage==SettingsRoot&&section45=="灵感墙"&&wallDesk60!=null){e.Handled=true;wallDesk60.Receive(files,e);return;}
   if(activePage==SettingsRoot&&section45=="工程用途"&&files.All(f=>FileRole60(f)!="")){
    e.Handled=true;var t=data.Items.FirstOrDefault(t=>t.ProjectId==purposeId60);if(t==null){Say("请先选择工程。");return;}
    var allowed=files.Where(p=>Readable301(p,out _)&&!t.Linked60.Any(a=>eq(a.File,p))).Distinct(Paths30).ToArray();
    if(allowed.Length==0){Say("文件已经登记或无法读取。");return;}
    Dialog("登记资料","将附件关联到《"+t.CardTitle30+"》，保留原位置。",string.Join("\n",allowed),"确认",()=>{
     foreach(var f in allowed)if(Readable301(f,out _))t.Linked60.Add(new(f,FileRole60(f)));Save();Context60();
    });return;
   }
   if(dest==Notes){e.Handled=true;Inspiration50();_=DiscoverIdeas50(files);return;}
   if(dest==ListenNav&&files.All(IsAudio)){
    e.Handled=true;Dialog("加入参考曲库","只登记可用的本地文件。",string.Join("\n",files),"确认",()=>{
     foreach(var f in files.Where(f=>Readable301(f,out _)))if(!data.AudioShelf50.Any(r=>eq(r.PathName,f)&&r.Group!=""))RegisterReference50(f);
     ReferenceShelf50();
    });return;
   }
   if(activePage==Details||activePage==Ideas||activePage==ListenRoot||activePage==Vault)return;
   if(files.All(p=>eq(Path.GetExtension(p),".zip"))){e.Handled=true;VaultPage(null,null);AddPackages(files);return;}
   if(files.All(p=>IdeaKind50(p)!="")&&!files.All(IsAudio)){e.Handled=true;Inspiration50();_=DiscoverIdeas50(files);}
  };
 }
 void RouteCard60(object obj,Button dest){
  if(Sheet.IsVisible||Curtain40.IsVisible)return;
  if(obj is TrackFile x&&data.Items.Contains(x)){
   if(dest==Notes)PinWork60(x);else if(dest==ListenNav)ListenFrom(x);else if(dest==WorksNav45)Story60(x);
   return;
  }
  if(obj is Idea i&&data.Ideas.Contains(i)){
   if(dest==Notes)PinIdea60(i);
   else if(dest==WorksNav45)ChooseWallItem60(dest,data.Items,t=>t.CardTitle30,t=>{
    Dialog("关联灵感","确认将这张灵感指向所选工程，替换原有关联。",i.Label+"   →   "+t.CardTitle30,"关联",()=>{
     i.Project=t.FileName;i.Changed=DateTime.Now;Save();Story60(t);
    });
   });
   else if(dest==ListenNav){var f=i.Files.FirstOrDefault(p=>IsAudio(p)&&Readable301(p,out _));if(f!=null){ListenFrom(null);room30.FromAttachment(f);}else Say("这条灵感没有可用的录音。");}
   return;
  }
  if(obj is ListenSource50 src&&data.AudioShelf50.Contains(src)){
   if(dest==Notes)ReferenceToWall60(src.PathName);
   else if(dest==ListenNav)ReferenceShelf50();
   else if(dest==WorksNav45)ChooseWallItem60(dest,data.Items,t=>t.CardTitle30,t=>{
    if(!t.References50.Contains(src.PathName,Paths30)){t.References50.Add(src.PathName);Save();}
    Say("已登记为《"+t.Title+"》的参考曲。");
   });
  }
 }
}
