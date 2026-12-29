// 4.5 全局命令与导航。复用设置内容容器，左侧不再增加一排常驻入口。
// 历史只在进程内保留。恢复只运行页面跳转，不回放打开宿主、删除、导出或播放指令。
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace Angel;
public partial class Study {
 const string Primary45="我的书房";
 static string roomName45=Primary45;
 static string RoomsPath45=>Path.Combine(appRoot45,"Library","Rooms");
 // 多书房使用独立根、独立互斥名及独立历史。同一程序资源共享，只在建库时复制用户选定的主题。
 static string RoomRoot45(string key){
  if(!Guid.TryParseExact(key,"N",out var id))throw new IOException("书房标识无效。");
  var homeDir=Path.Combine(RoomsPath45,id.ToString("N"));
  foreach(string path in new[]{Path.Combine(appRoot45,"Library"),RoomsPath45,homeDir,Path.Combine(homeDir,"Library")})
   if(Directory.Exists(path)&&File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))throw new IOException("分库不能指向链接目录。");
  return homeDir;
 }
 static bool ResolveRoom45(string[] args){
  int i=Array.IndexOf(args,"--room");if(i<0)return true;
  try{
   if(i+1>=args.Length)return false;
   var folder=RoomRoot45(args[i+1]);
   roomName45=File.ReadAllText(Path.Combine(folder,"room.txt")).Trim();
   if(roomName45.Length is 0 or >40)return false;
   root=folder+Path.DirectorySeparatorChar;library=Path.Combine(root,"Library","projects.json");
   return true;
  }catch(Exception e){MessageBox.Show("无法打开分库。"+e.Message,"彼岸书房");return false;}
 }
 static string NewRoom45(string name,ShelfData style){
  name=name.Trim();
  if(name.Length is 0 or >40||name.Any(char.IsControl)||name==Primary45)throw new ArgumentException("请填写 1 至 40 字的独立书房名称。");
  if(RoomList45().Any(r=>eq(r.Name,name)))throw new IOException("已有同名书房。");
  var id=Guid.NewGuid().ToString("N");var folder=RoomRoot45(id);var personal=Path.Combine(folder,"Library");
  Directory.CreateDirectory(personal);
  var empty=new ShelfData{Base30=folder+Path.DirectorySeparatorChar,Paused30=true};
  if(style!=null){empty.Theme=style.Theme;empty.Motion=style.Motion;empty.Scene45=style.Scene45;empty.CompanionMode40=style.CompanionMode40;}
  using(var f=File.Open(Path.Combine(personal,"projects.json"),FileMode.CreateNew))JsonSerializer.Serialize(f,empty,Compact30);
  // room.txt 最后创建，防止出现写到一半的分库入口。显示名不参与文件路径。
  File.WriteAllText(Path.Combine(folder,"room.txt"),name);return id;
 }
 static List<(string Id,string Name)> RoomList45(){
  var list=new List<(string,string)>{("",Primary45)};
  if(Directory.Exists(RoomsPath45))foreach(var dir in Directory.EnumerateDirectories(RoomsPath45)){
   try{
    var id=Path.GetFileName(dir);var meta=Path.Combine(RoomRoot45(id),"room.txt");
    if(File.Exists(meta)&&new FileInfo(meta).Length<200)list.Add((id,File.ReadAllText(meta)));
   }catch(Exception e)when(e is IOException or UnauthorizedAccessException){continue;}
  }
  return list;
 }
 void LaunchRoom45(string id){
  if(!Write())return;
  var command=new ProcessStartInfo(Path.Combine(appRoot45,"彼岸书房.exe")){UseShellExecute=false,WorkingDirectory=appRoot45};
  if(id!=""){RoomRoot45(id);command.ArgumentList.Add("--room");command.ArgumentList.Add(id);}
  Process.Start(command)?.Dispose();
 }
 void Rooms45(){
  Panel45("多书房","相互独立的工程、历史、备份和试听设置，可同时打开不同书房。");
  var frame=Head40(SettingsRoot,"多书房",SButton30("返回管理",Manage45));
  var view=new StackPanel();frame.Children.Add(Scroll40(view));
  var edit=SGroup30(view,"新建书房","适合将个人作品、学校作业和客户委托分开。新书房不关联外部程序，自动任务暂停。");
  var name=Input40("","书房名称",40);edit.Children.Add(name);
  var carry=new CheckBox{Content="沿用当前外观与角色偏好",IsChecked=true,Margin=new Thickness(0,5,0,12)};
  carry.SetResourceReference(StyleProperty,"pickStyle");edit.Children.Add(carry);
  edit.Children.Add(SBar30(SButton30("新建独立书房",()=>{NewRoom45(name.Text,carry.IsChecked==true?data:null);Rooms45();},true)));
  foreach(var entry in RoomList45()){
   var current=entry.Name==roomName45;
   var group=SGroup30(view,entry.Name,current?"本窗口正在使用":"索引和操作日志独立保存");
   if(!current)group.Children.Add(SBar30(SButton30("打开此书房",()=>LaunchRoom45(entry.Id))));
  }
 }
 sealed record Travel45(string Name,Action Jump,double Offset);
 readonly Stack<Travel45> back45=new(),forward45=new();
 string section45="";
 bool travelling45;
 string query45="";
 void ResetRoute45(){ClearFlow60();back45.Clear();forward45.Clear();section45="";query45="";activePage=null;mapRows45.Clear();disks50.Clear();}
 void InitShell45(){
  if(roomName45!=Primary45)Title+="  ·  "+roomName45;
  PreviewMouseDown+=(_,e)=>{
   if(Sheet.IsVisible||Curtain40.IsVisible||e.ChangedButton is not (MouseButton.XButton1 or MouseButton.XButton2))return;
   TravelTo45(e.ChangedButton==MouseButton.XButton1);e.Handled=true;
  };
  SetupInteraction50();
  InitPortability60();SetupFlow60();
  Closed+=(_,_)=>{EndSession50();db45?.Dispose();db45=null;};
#if !DEBUG
  BeginDb45();
#endif
 }
 static ScrollViewer Viewer45(DependencyObject rootElement){
  if(rootElement is ScrollViewer viewer)return viewer;
  if(rootElement!=null)for(int i=0;i<VisualTreeHelper.GetChildrenCount(rootElement);i++){
   var got=Viewer45(VisualTreeHelper.GetChild(rootElement,i));if(got!=null)return got;
  }
  return null;
 }
 Travel45 CurrentRoute45(){
  var page=activePage;var label=section45;var item=selected;int tab=section30;string words=query45;
  if(page==null)return null;
  // 返回时恢复离开的作品、页签与筛选文字，避免另一个页面修改当前选择造成串页。
  string card=currentWork70,slot=workTab70,words70=deskFilter70,q70=askText70,oldFilter=filter,oldQuery=Query.Text;
  var pick=Shelf.SelectedItems.OfType<TrackFile>().ToArray();int priorPage=cardPage30;
  Action jump=page==Landing?()=>HomePage(null,null):page==Library?()=>{
   filter=oldFilter;Query.Text=oldQuery;cardPage30=priorPage;LibraryPage(null,null);RefreshList(item);
   if(pick.Length>1)foreach(var candidate in pick)if(Shelf.Items.Contains(candidate)&&!Shelf.SelectedItems.Contains(candidate))Shelf.SelectedItems.Add(candidate);
  }:page==Ideas?()=>IdeasPage(null,null):
   page==StacksRoot40?OpenStacks40:page==Details&&item!=null?()=>GoTo(item):page==CalendarRoot40?OpenCalendar40:
   page==ClassRoot40?Classes40:page==DeliveryRoot40?()=>DeliveryPage40(item):page==Composer?()=>CreatePage(null,null):
   page==BoardRoot?ReturnWorks45()??ReturnInbox50()??(()=>BoardPage(null,null)):page==ListenRoot?()=>ListenFrom(null):page==Vault?()=>VaultPage(null,null):
   page==Organizer?()=>OrganizerPage(null,null):page!=SettingsRoot?null:label switch {
    "作品总览"=>()=>{currentWork70=card;deskFilter70=words70;workTab70=slot;Desk70();},
    "安格尔助手"=>()=>{askText70=q70;Assistant70();},"收工与回访"=>Recap70,"资料监视"=>WatchDesk70,
    "运行偏好"=>Runtime70,"常用操作"=>QuickDesk70,"多版精听"=>CompareSound70,"反馈轮次"=>FeedbackSound70,
    "交付预检"=>DeliverySound70,"离线同步"=>SyncDesk70,"备份演练"=>SafeDesk70,"便携更新"=>UpdateDesk70,
    "沉浸书房"=>Room60,"纪念册 2.0"=>Album60,"工程用途"=>Context60,"灵感墙"=>Wall60,"创作关系"=>StoryPage60,
    "灵感回访"=>RediscoverPage60,"任务与通知"=>Activity60,"审听报告"=>SoundLab60,"客户审听"=>ClientReview60,
    "迁移检查"=>Portability60,"增量与救援"=>Rescue60,
    "安格尔的日常"=>Daily50,"自定义空间"=>Customize50,"作品时间线"=>Timeline50,"灵感阁"=>Inspiration50,"批量整理"=>BatchPage50,"管理"=>Manage45,"操作历史"=>()=>HistoryPage45(false),"回收站"=>()=>HistoryPage45(true),"多书房"=>Rooms45,"全局搜索"=>()=>SearchPage45(words),
    "存储地图"=>()=>DiskPage45(),"素材依赖"=>()=>DependencyPage45(),"备份体检"=>()=>SafetyPage45(),
    _=>()=>{section30=tab;SettingsPage(null,null);}
   };
  return jump==null?null:new(label,jump,Viewer45(page)?.VerticalOffset??0);
 }
 void RememberRoute45(FrameworkElement next){
  if(!travelling45&&activePage!=null&&(activePage!=next||next==SettingsRoot)&&CurrentRoute45() is {} here){
   if(back45.Count>=60){var latest=back45.Take(40).Reverse().ToArray();back45.Clear();foreach(var v in latest)back45.Push(v);}
   back45.Push(here);forward45.Clear();
  }
  section45="";
 }
 void TravelTo45(bool previous){
  var stack=previous?back45:forward45;if(!stack.TryPop(out var dest))return;
  if(CurrentRoute45() is {} currentRoute)(previous?forward45:back45).Push(currentRoute);
  travelling45=true;
  try{
   dest.Jump();var restored=activePage;
   Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(()=>{if(restored==activePage)Viewer45(restored)?.ScrollToVerticalOffset(dest.Offset);}));
  }finally{travelling45=false;}
 }
 void Panel45(string title,string footer){
  Go30(SettingsRoot,title=="全局搜索"?SearchNav45:ManageNav45,footer);section45=title;MarkPanel50(title);
 }
 void Manage45Click(object sender,RoutedEventArgs e)=>Manage45();
 void Works45Click(object sender,RoutedEventArgs e)=>OpenWorks45(selected);
 void Search45Click(object sender,RoutedEventArgs e)=>SearchPage45("");
 void Manage45(){
  Panel45("管理","历史记录只影响书房。工程与音频原件由你保管。");
  var page=Head40(SettingsRoot,"书房管理",SButton30("‹ 返回",()=>TravelTo45(true)),SButton30("前进 ›",()=>TravelTo45(false)),SButton30("全局搜索",()=>SearchPage45(""),true));
  var content=new StackPanel();page.Children.Add(Scroll40(content));
  void Group(string title,string description,params (string caption,Action call)[] cmds){
   var group=SGroup30(content,title,description);
   group.Children.Add(SBar30(cmds.Select(p=>SButton30(p.caption,p.call)).ToArray()));
  }
  Group("日常整理","建议会先列出依据，由你决定是否采用。",("待整理",Inbox50),("批量整理",BatchPage50),("作品时间线",Timeline50),("灵感阁",Inspiration50));
  Group("创作与归集","上次骨架　"+Prefer40(data.LastSeed45,"首次使用时选择。会在指定目录创建新的 RPP。"),
   ("快速开题",QuickStart45),("更换骨架并新建",ChooseSeed45),("作品管理",()=>OpenWorks45(selected)),("重访引导",()=>{HomePage(null,null);Guide45();}));
  Group("素材与备份","查看哪些工程共用同一份媒体，识别离线卷和未收集的外部文件。",("可移植性",Portability60),("灾难恢复",Rescue60),("工程搬家",MovePage50),("存储地图",()=>DiskPage45()),("素材依赖",()=>DependencyPage45()),("备份体检",()=>SafetyPage45()));
  Group("资料与历史",databaseNote45,("操作历史",()=>HistoryPage45(false)),("回收站",()=>HistoryPage45(true)),("检查数据库",CheckDb45),("多书房",Rooms45));
  Group("外观与回忆  /  "+roomName45,"本地外观、角色和创作回忆",("自定义空间",Customize50),("场景布置",()=>{HomePage(null,null);Appearance45();}),("创作纪念册",()=>{HomePage(null,null);MemoryBook70();}),("设置",()=>SettingsPage(null,null)));
 }
 void CheckDb45(){
  try{
   if(!Write())return;
   BeginDb45();if(db45==null)throw new IOException(databaseNote45);
   string result=db45.Query("PRAGMA integrity_check")[0][0];
   Dialog("本地数据库检查",result=="ok"?"完整性检查通过，已从兼容索引重建查询表。":"检查结果　"+result,
    "查询记录　"+db45.Query("SELECT COUNT(*) FROM catalog")[0][0]+"\n操作记录　"+db45.Query("SELECT COUNT(*) FROM actions")[0][0]+"\n"+DbFile45);
  }catch(Exception e){Dialog("请检查本地索引",e.GetBaseException().Message,"原始 JSON 保留。请先关闭书房并备份 Library，再将 index45.sqlite 另存到其他目录，重新打开可建立新查询库。");}
 }
}
