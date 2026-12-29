using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using File=System.IO.File;
using Path=System.IO.Path;
namespace Angel;

public sealed partial class TrackFile {
 public string FileName {get;set;}="";
 public string Group {get;set;}="";
 public string Tags {get;set;}="";
 public string Status {get;set;}="未分类";
 public string Note {get;set;}="";
 public string Space {get;set;}="";
 public bool Pinned {get;set;}
 public DateTime Recent {get;set;}
 [JsonIgnore] public string Bookmark="", LastNote="", Suggested="";
 [JsonIgnore] public DateTime Modified;
 [JsonIgnore] public string Title=>Path.GetFileNameWithoutExtension(FileName);
 [JsonIgnore] public string Dir=>Path.GetDirectoryName(FileName);
 [JsonIgnore] public string Star=>Pinned?"◆":"";
 [JsonIgnore] public string GroupLabel=>Group.Length==0?"未分组":Group;
 [JsonIgnore] public string DateLabel=>Modified==default?"离线":Modified.ToString("yyyy.MM.dd");
 public void Refresh(){
  // 档案页可能先于索引器读到新时间。内容等长时也须使旧指纹失效，离线时则保留以便改名核对。
  try{
   var next=File.Exists(FileName)?File.GetLastWriteTime(FileName):default;
   if(next!=default&&next!=Modified)Identity30="";
   Modified=next;
  }catch{Modified=default;}
 }
}
public sealed partial class ShelfData {
 public List<BookCopy> SavedCopies {get;set;}=new();
 public string BackupFolder {get;set;}="";
 public List<Idea> Ideas {get;set;}=new();
 public string Motion {get;set;}="完整";
 public bool Cards {get;set;}
 public double Volume {get;set;}=.5;
 public List<TrackFile> Items {get;set;}=new();
 public List<string> Hidden {get;set;}=new();
 public string Theme {get;set;}="";
 public string ReaperTarget {get;set;}="";
 public string DefaultSpace {get;set;}="electronic";
}
public sealed class Profile {
 public string id {get;set;}
 public string name {get;set;}
 public bool listed {get;set;}
 public string[] templates {get;set;}
}
public partial class Study:Window {
 static string root=AppContext.BaseDirectory;
 static readonly string appRoot45=AppContext.BaseDirectory;
 static string home=Path.Combine(root,"Profile");
 static string art=Path.Combine(home,"Scripts","AngelStage","assets");
 static string library=Path.Combine(root,"Library","projects.json");
 // 书房独立运行。仅按用户选择关联已存在的启动目标，不复制或改写目标的配置。
 static string stage=Path.Combine(root,"Protected");
 string launchRoot=>data.Workspace30;
 string launchIni=>launchRoot==""?"":Path.Combine(launchRoot,"Profile","reaper.ini");
 string host=>launchRoot==""?data.Program30:ReaperLocation.Resolve(launchRoot);
 string targetLabel=>launchRoot!=""?"已关联工作台":data.Program30!=""?"REAPER":"设置启动目标";
 static string[] stages={"未分类","草稿","制作中","待修改","待交付","已完成","归档"};
 static string[] order={"electronic","pop","orchestra","film","video","game"};
 static string[] details={"编曲、合成与音色设计 · 监听回采、媒体浏览器、效果链","人声与歌声合成 · 歌词、段落、读音与调声版本","管弦配器 · Reaticulate 技法表、乐器轨与表情编辑","画面写作 · 时间位置、视频预览和管弦技法","短片与口播 · 视频预览、媒体浏览器与区域输出","音效制作 · 分层采样、变体命名与区域交付"};
 ShelfData data=new();
 List<Profile> profiles=new();
 TrackFile selected;
 Profile current;
 string template="",filter="全部工程";
 bool showing,night,byTime,modified,scanning;
 DispatcherTimer delay=new(){Interval=TimeSpan.FromMilliseconds(450)};
 static bool eq(string a,string b)=>StringComparer.OrdinalIgnoreCase.Equals(a,b);
 static string Norm(string path)=>Path.GetFullPath(path).TrimEnd('\\');
 static string SpaceName(Profile p)=>p?.name??"跟随工程";
 [STAThread] public static void Main(){
  AppContext.SetSwitch("Switch.System.Windows.Input.Stylus.EnablePointerSupport",true);
  // 分类书房只接受由本机创建的 GUID，不能从命令行把写入根指向任意外部工程。
  if(!ResolveRoom45(Environment.GetCommandLineArgs()))return;
  using var single=new Mutex(true,@"Local\AngelStudy"+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(root.ToLowerInvariant())))[..16],out bool first);
  if(!first){MessageBox.Show("此目录的书房已经打开。","彼岸书房");return;}
  try{
   var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
   var window=new Study();
   app.Run(window);
#if DEBUG
   File.AppendAllText(Path.Combine(root,"exit.log"),"App.Run returned\n");
#endif
  }catch(OperationCanceledException){return;}
  catch(Exception e){
#if DEBUG
   File.WriteAllText(Path.Combine(root,"error.log"),e.ToString());
#else
   Error40("运行",e);MessageBox.Show(e.GetBaseException().Message,"彼岸书房 · 运行失败");
#endif
  }
 }
 public Study(){
  _=SceneCover70(true);
  InitializeComponent();Phase70("窗口与控件");
  var area=SystemParameters.WorkArea;
  Width=Math.Min(Width,area.Width-24);Height=Math.Min(Height,area.Height-24);
  MinWidth=Math.Min(MinWidth,area.Width-24);MinHeight=Math.Min(MinHeight,area.Height-24);
  if(!Directory.Exists(art))throw new IOException("找不到彼岸书房的美术资源，请修复安装或完整解压。");
  data=LoadLibrary30();
  NormalizeVersions30();Phase70("校验索引与版本");
#if DEBUG
  if(!root.Contains("StudyQA23"))throw new IOException("请在 StudyQA23 中进行测试。");
  data.ReaperTarget="workspace";
#endif
  ShowTarget();
  foreach(var file in Directory.GetFiles(Path.Combine(home,"AngelData","Workspaces"),"*.json")){
   var p=JsonSerializer.Deserialize<Profile>(File.ReadAllText(file));
   if(p.listed && Regex.IsMatch(p.id,@"^[a-zA-Z0-9_-]+$") && p.templates!=null)profiles.Add(p);
  }
  profiles=profiles.OrderBy(p=>Array.IndexOf(order,p.id) is int n && n>=0?n:99).ToList();
  current=profiles.FirstOrDefault(p=>p.id==data.DefaultSpace)??profiles.First();
  night=data.Theme!="day";
  Paint();
  InitStudio();
  Init40();
  InitVisual30();
  Phase70("美术与导航");InitShell45();SetupRuntime70();
  delay.Tick+=(_,_)=>Write();
  Closing+=Closing30;
  LoadHistory();
  // 大库从上次的时间戳立即呈现，磁盘检测在首帧之后异步执行。
  foreach(var item in data.Items)item.Modified=item.CachedModified30;
  // 进入工程库时由 LibraryPage 按需初始化。
  // 未进入工程库时不为隐藏 ListBox 排序并分配选中容器。
  Loaded+=(_,_)=>{reviewOnLoad=Environment.GetCommandLineArgs().Contains("--align-review");findOnLoad=reviewOnLoad||Environment.GetCommandLineArgs().Contains("--find-missing");if(findOnLoad||Environment.GetCommandLineArgs().Contains("--organize"))OrganizerPage(null,null);else HomePage(null,null);};
  Loaded+=(_,_)=>StartServices30();
  PreviewKeyDown+=(_,e)=>{
   if(e.Key==Key.H&&Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)){TogglePrivacy40();e.Handled=true;return;}
   if(Curtain40.IsVisible){if(e.Key==Key.Escape)TogglePrivacy40();e.Handled=true;return;}
   if(Sheet.IsVisible){if(e.Key==Key.Escape){DismissSheet(null,null);e.Handled=true;}return;}
   if(e.Key==Key.K&&Keyboard.Modifiers==ModifierKeys.Control){Search45Click(null,null);e.Handled=true;return;}
   if(e.Key==Key.Space&&activePage==Details&&Player.IsVisible&&Keyboard.FocusedElement is not Button){
    PlayPause(null,null);e.Handled=true;return;
   }
   if(e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control){LibraryPage(null,null);Query.Focus();Query.SelectAll();e.Handled=true;}
   if(e.Key==Key.Escape){if(AlignmentPage.IsVisible)BackToMatches(null,null);else if(Finder.IsVisible)BackJobs(null,null);else if(Details.IsVisible)LibraryPage(null,null);else if(Library.IsVisible && Query.Text.Length>0)Query.Clear();else HomePage(null,null);}
   if(e.Key==Key.Enter&&Query.IsKeyboardFocused)FlushSearch70();
   if(e.Key==Key.Enter && (Query.IsKeyboardFocused||Shelf.IsKeyboardFocusWithin) && selected!=null){OpenSelected(null,null);e.Handled=true;}
  };
#if DEBUG
  Loaded+=(_,_)=>Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(Tests));
#endif
 }
 void Paint(){
  var name=night?"night":"day";
  var lua=File.ReadAllText(Path.Combine(art,"theme_tokens.lua"));
  var block=Regex.Match(lua,name+@"\s*=\s*\{([^}]+)").Groups[1].Value;
  foreach(Match m in Regex.Matches(block,@"(\w+)\s*=\s*'(#\w{6})'"))
    Resources[m.Groups[1].Value]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(m.Groups[2].Value));
  var bottom=((SolidColorBrush)Resources["panel"]).Color;
  Fade.Background=new LinearGradientBrush(Color.FromArgb(0,bottom.R,bottom.G,bottom.B),bottom,90);
  BackgroundArt();
  Theme.Content=night?"☼   日间":"☾   夜间";
  Resources["coral"]=Resources[night?"accent_l":"accent_d"];
  RefreshRoomTheme60();
 }
 void ChangeTheme(object s,RoutedEventArgs e){night=!night;data.Theme=night?"night":"day";Paint();UpdateVisual30();graph?.InvalidateVisual();Transition(activePage);Save();}
 void ShowTarget(){
  linked45=data.Workspace30??"";
  TargetButton.Content=targetLabel+"  ▾";
  // 外接盘离线或配置意外损坏时，书房本身仍可用于整理与恢复工程。
  try{TargetButton.ToolTip=host+Environment.NewLine+launchIni;}
  catch(Exception e){TargetButton.ToolTip=e.Message;}
 }
 void ChooseTarget(object s,RoutedEventArgs e){
  Menu(TargetButton,["选择 REAPER 程序…","连接已有工作台…","断开关联"],PickTarget30);
 }
 void Minimize(object s,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
 void Maximize(object s,RoutedEventArgs e)=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
 void Exit(object s,RoutedEventArgs e)=>Close();
 void Say(string text){Log60(text);Notice.Text=text;Notice.ToolTip=text;}
 void Save(){modified=true;delay.Stop();delay.Start();}
 bool Write(){
  delay.Stop();if(!modified)return true;
  try{
   Persist30(data);
   modified=false;return true;
  }catch(Exception e){Error40("索引保存",e);Say("无法保存工程库 · "+e.Message);return false;}
 }
 static bool Allowed(string file){
  if(string.IsNullOrWhiteSpace(file)||!Path.IsPathFullyQualified(file)||!eq(Path.GetExtension(file),".rpp"))return false;
  var path=Norm(file);
  return !path.Contains(@"\AngelSpiderLilyStage_1.0_Win64\",StringComparison.OrdinalIgnoreCase)&&!path.StartsWith(home+@"\",StringComparison.OrdinalIgnoreCase)&&!path.StartsWith(@"\\");
 }
 TrackFile AddFile(string path,bool explicitAdd){
  if(!Allowed(path))return null;
  path=Norm(path);
  var found=data.Items.FirstOrDefault(x=>eq(x.FileName,path));if(found!=null)return found;
  if(explicitAdd)data.Hidden.RemoveAll(x=>eq(x,path));
  else if(data.Hidden.Any(x=>eq(x,path)))return null;
  var item=new TrackFile{FileName=path};item.Refresh();data.Items.Add(item);Save();return item;
 }
 int ImportIni(string path,bool manual){
  if(!File.Exists(path))return 0;
  int before=data.Items.Count;bool recent=false;
  foreach(var l in File.ReadLines(path)){
   if(l.StartsWith('['))recent=eq(l.Trim(),"[Recent]");
   if(!recent||!Regex.IsMatch(l,@"^recent\d+=",RegexOptions.IgnoreCase))continue;
   var file=l[(l.IndexOf('=')+1)..].Trim();
   if(Allowed(file)&&File.Exists(file))AddFile(file,manual);
  }
  return data.Items.Count-before;
 }
 void LoadHistory(){
  if(launchRoot==""||!data.ImportRecent30)return;
  var file=Path.Combine(launchRoot,"Profile","AngelData","recent.tsv");
  try{
   ImportIni(launchIni,false);
   if(!File.Exists(file))return;
   foreach(var row in File.ReadAllLines(file)){
    var v=row.Split('|').Select(Uri.UnescapeDataString).ToArray();
    if(v.Length!=6)continue;
    var entry=AddFile(v[0],false);if(entry==null)continue;
    entry.Suggested=v[1];entry.Bookmark=v[3];entry.LastNote=v[4];
    if(DateTime.TryParse(v[5],out var opened)&&opened>entry.Recent){entry.Recent=opened;Save();}
   }
  }catch(Exception e){Say("部分近期记录不可读 · "+e.Message);}
 }
 void LibraryPage(object s,RoutedEventArgs e){
  ShowPage(Library,Projects,"reading");
  if(s!=null||selected!=null||Shelf.ItemsSource==null){RefreshList(selected);Say("选中工程后，可点「档案与试听」查看版本和音频。");}
 }
 void CreatePage(object s,RoutedEventArgs e){
  ShowPage(Composer,New,"render");
  DrawProfiles(true);Say("选择模板后启动"+targetLabel+"。");Count.Text="";
 }
 void DrawProfiles(bool reset){
  Workspaces.Children.Clear();Templates.Children.Clear();
  foreach(var p in profiles){
   var b=new Button{Content=p.name,Margin=new Thickness(0,0,8,8),Height=53,FontSize=16};
   if(p==current){b.SetResourceReference(BackgroundProperty,"selected");b.SetResourceReference(ForegroundProperty,"coral");b.FontWeight=FontWeights.Bold;}
   b.Click+=(_,_)=>{current=p;data.DefaultSpace=p.id;Save();DrawProfiles(true);};Workspaces.Children.Add(b);
  }
  var ix=Array.IndexOf(order,current.id);
  HintProfile.Text=ix>=0?details[ix]:"自定义工作空间";
  var choices=current.templates.Append("空工程").Distinct().ToArray();
  if(reset)template=choices[0];
  foreach(var t in choices){
   var b=new Button{Content=(t==template?"  ◆    ":"  ◇    ")+t,HorizontalContentAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,8,6),Height=44};
   if(t==template){b.SetResourceReference(BackgroundProperty,"selected");b.SetResourceReference(ForegroundProperty,"coral");}
   b.Click+=(_,_)=>{template=t;DrawProfiles(false);};Templates.Children.Add(b);
  }
 }
 // 封面面板不是虚拟列表。分批实例化，避免数千张画刷同时留在视觉树。
 const int Batch30=48;
 int cardPage30,cardPages30;
 void PrevCards30(object s,RoutedEventArgs e){if(cardPage30>0){cardPage30--;RefreshList();Shelf.ScrollIntoView(Shelf.SelectedItem);}}
 void NextCards30(object s,RoutedEventArgs e){if(cardPage30+1<cardPages30){cardPage30++;RefreshList();Shelf.ScrollIntoView(Shelf.SelectedItem);}}
 void Search(object s,TextChangedEventArgs e)=>OnQuery70();
 void RefreshList(TrackFile wanted=null){
  searchDelay70.Stop();searchPending70=false;
  var previous=wanted??selected;var q=Query.Text.Trim();
  Hint.Visibility=q.Length==0?Visibility.Visible:Visibility.Collapsed;
  var rows=data.Items.Where(x=>filter switch{
   "全部工程"=>true,"已收藏"=>x.Pinned,"离线"=>x.Modified==default,"未分组"=>x.Group.Length==0,
   _ when filter.StartsWith("分组 · ")=>x.Group==filter[5..],_=>x.Status==filter
  }).Where(x=>q.Length==0||x.MatchesText30(q)||ExtraMatch70(x,q))
    .OrderByDescending(x=>x.Pinned).ThenByDescending(x=>byTime?x.Modified:x.Recent).ThenByDescending(x=>x.Modified).ThenBy(x=>x.Title,StringComparer.OrdinalIgnoreCase).ToList();
  int matches=rows.Count;
  cardPages30=(matches+Batch30-1)/Batch30;
  if(wanted!=null&&data.Cards&&rows.IndexOf(wanted) is int pos&&pos>=0)cardPage30=pos/Batch30;
  cardPage30=Math.Clamp(cardPage30,0,Math.Max(0,cardPages30-1));
  CardPages30.Visibility=Vis(data.Cards&&cardPages30>1);
  if(data.Cards&&cardPages30>1){
   PageNumber30.Text=$"{cardPage30+1} / {cardPages30}";
   rows=rows.Skip(cardPage30*Batch30).Take(Batch30).ToList();
  }
  Shelf.ItemsSource=rows;
  Shelf.SelectedItem=rows.Contains(previous)?previous:rows.FirstOrDefault();
  if(Shelf.SelectedItem!=null && selected!=Shelf.SelectedItem) SelectEntry(Shelf,null);
  if(wanted!=null&&rows.Contains(wanted))Shelf.ScrollIntoView(wanted);
  Empty.Visibility=rows.Count==0?Visibility.Visible:Visibility.Collapsed;
  Editor.Visibility=rows.Count>0?Visibility.Visible:Visibility.Collapsed;
  Prompt.Text=data.Items.Count==0?"把作品收进书房":"当前条件下没有工程";
  Count.Text=matches+" / "+data.Items.Count+" 个工程";
 }
 void SelectEntry(object s,SelectionChangedEventArgs e){
  selected=Shelf.SelectedItem as TrackFile;if(selected==null)return;
  showing=true;var x=selected;
  Pin.Content=x.Pinned?"◆ 已收藏":"◇ 收藏";
  SelectedName.Text=x.Title;SelectedName.ToolTip=x.FileName;
  Category.Text=x.Group;Memo.Text=x.Note;
  Stage.Content=x.Status+" ▾";
  var p=profiles.FirstOrDefault(p=>p.id==x.Space);
  Choice.Content=SpaceName(p)+" ▾";
  RefreshAvailability30(x);
  showing=false;
 }
 // 初次导入先呈现条目，异步检查完成时即使选择没有变化，也要更新离线提示和按钮。
 // 只刷新与磁盘状态有关的控件，避免打断当前用户正在输入的备注与分组。
 void RefreshAvailability30(TrackFile x){
  Jump.Visibility=string.IsNullOrEmpty(x.Bookmark)?Visibility.Collapsed:Visibility.Visible;
  Marker.Text=x.Modified==default?"文件离线，请重新定位工程。":x.Bookmark==""?"":("◆ "+x.Bookmark+"    "+x.LastNote);
  Marker.ToolTip=Marker.Text;Marker.Visibility=Marker.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
  Launch.IsEnabled=Jump.IsEnabled=x.Modified!=default;
 }
 void Edit(object s,TextChangedEventArgs e){
  if(showing||selected==null)return;
  selected.Group=Category.Text.Trim();selected.Note=Memo.Text;
  Shelf.Items.Refresh();Save();Say("分组和备注自动保存在书房，原文件不变。");
 }
 void Sort(object s,RoutedEventArgs e){byTime=!byTime;Order.Content=byTime?"修改时间 ↓":"最近使用 ↓";RefreshList();}
 Popup openMenu;
 void DismissMenu(){
  if(openMenu==null)return;
  var popup=openMenu;openMenu=null;
  popup.IsOpen=false;
 }
 void Menu(Button anchor,IEnumerable<string> labels,Action<string> pick){
  DismissMenu();var pop=openMenu=new Popup{PlacementTarget=anchor,Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true,VerticalOffset=3};
  var stack=new StackPanel{MinWidth=154,MaxWidth=360};
  pop.Child=new Border{Background=(Brush)Resources["panel"],BorderBrush=(Brush)Resources["border2"],BorderThickness=new Thickness(1),Padding=new Thickness(4),CornerRadius=new CornerRadius(5),Child=new ScrollViewer{MaxHeight=345,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=stack}};
  foreach(var label in labels){
   var entry=new Button{Style=(Style)Resources["link"],Foreground=(Brush)Resources["ink"],Content=label,HorizontalContentAlignment=HorizontalAlignment.Left,Padding=new Thickness(11,7,11,7)};
   entry.Click+=(_,_)=>{pop.IsOpen=false;pick(label);};stack.Children.Add(entry);
  }
  pop.PreviewKeyDown+=(_,key)=>{if(key.Key==Key.Escape)pop.IsOpen=false;};
  pop.Closed+=(_,_)=>{if(openMenu==pop)openMenu=null;pop.Child=null;};
  pop.IsOpen=true;
  if(stack.Children.Count>0)stack.Children[0].Focus();
 }
 void CycleFilter(object s,RoutedEventArgs e)=>Menu(Filter,new[]{"全部工程","已收藏","离线","未分组"}.Concat(stages).Concat(data.Items.Where(x=>x.Group!="").Select(x=>"分组 · "+x.Group).Distinct().Order()),val=>{
  filter=val;cardPage30=0;Filter.Content=val+" ▾";Filter.MaxWidth=182;Filter.ToolTip=val;RefreshList();
 });
 void Choose(object s,RoutedEventArgs e)=>Menu(Choice,new[]{"跟随工程"}.Concat(profiles.Select(p=>p.name)),val=>{
  if(selected==null)return;selected.Space=profiles.FirstOrDefault(p=>p.name==val)?.id??"";Choice.Content=val+" ▾";Save();
 });
 void StageClick(object s,RoutedEventArgs e)=>Menu(Stage,stages,val=>{if(selected!=null){selected.Status=val;Stage.Content=val+" ▾";Save();RefreshList();}});
 void TogglePin(object s,RoutedEventArgs e){if(selected!=null){selected.Pinned=!selected.Pinned;Save();RefreshList(selected);}}
 void Remove(object s,RoutedEventArgs e){
  if(selected==null)return;
  if(MessageBox.Show(this,"移出《"+selected.Title+"》及其书房备注？磁盘上的工程和素材将保留。","移出工程库",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  data.Hidden.Add(selected.FileName);data.Items.Remove(selected);NormalizeVersions30();Save();RefreshList();
 }
 void Reveal(object s,RoutedEventArgs e){
  if(selected==null)return;
  try{if(Directory.Exists(selected.Dir))Process.Start(new ProcessStartInfo("explorer.exe"){ArgumentList={selected.Dir}});else Say("目录不可用，请检查磁盘。");}
  catch(Exception ex){Say(ex.Message);}
 }
 void Relink(object s,RoutedEventArgs e){
  if(selected==null)return;
  var dlg=new OpenFileDialog{Title="重新定位工程",Filter="REAPER 工程|*.rpp"};
  if(dlg.ShowDialog(this)!=true)return;
  if(!Allowed(dlg.FileName)||data.Items.Any(x=>eq(x.FileName,dlg.FileName))){Say("已收录，或该路径属于受保护的配置目录。");return;}
  RedirectProject30(data,selected.FileName,dlg.FileName);
  // 人工重新定位允许选择不同版本，不能继续把老文件的内容特征套在新文件上。
  selected.Identity30="";selected.CachedSize30=0;
  selected.ClearCover();selected.Bookmark=selected.LastNote="";selected.Refresh();Save();RefreshList(selected);
 }
 void Import(object s,RoutedEventArgs e){
  var dlg=new OpenFileDialog{Title="选择要读取的旧版 reaper.ini",Filter="REAPER 配置|reaper.ini"};
  if(dlg.ShowDialog(this)!=true)return;
  try{int n=ImportIni(dlg.FileName,true);ResetView();Say("新收录 "+n+" 个本机工程。旧配置未修改。");}catch(Exception ex){Say(ex.Message);}
 }
 void ResetView(){filter="全部工程";Filter.Content=filter+" ▾";Query.Clear();LibraryPage(null,null);RefreshList();}
 async void Browse(object s,RoutedEventArgs e){
  var dlg=new OpenFileDialog{Title="加入工程库并选择启动配置",Filter="REAPER 工程|*.rpp",Multiselect=true};
  if(dlg.ShowDialog(this)==true)await Collect(dlg.FileNames);
 }
 async void Folder(object s,RoutedEventArgs e){
  var dlg=new OpenFolderDialog{Title="添加工程文件夹（含子目录）"};
  if(dlg.ShowDialog(this)==true)await Collect([dlg.FolderName]);
 }
 async void DropFiles(object s,DragEventArgs e){
  if(Curtain40.IsVisible)return;
  if(Sheet.IsVisible||e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length==0)return;
  if(activePage==Ideas){DropIdea30(paths);return;}
  if(activePage==Vault&&paths.All(p=>eq(Path.GetExtension(p),".zip"))){AddPackages(paths);return;}
  if(activePage==Details&&selected!=null){
   if(IsAudio(paths[0])){SetAudio(paths[0]);return;}
   if(IsArt(paths[0])){ApplyCover(paths[0]);return;}
  }
  await Collect(paths);
 }
 static List<string> Discover(string[] roots){
  HashSet<string> result=new(StringComparer.OrdinalIgnoreCase);
  var stack=new Stack<string>(roots);
  var options=new EnumerationOptions{IgnoreInaccessible=true,AttributesToSkip=FileAttributes.Hidden|FileAttributes.ReparsePoint|FileAttributes.System};
  while(stack.TryPop(out var path)&&result.Count<5000){
   if(Path.GetFileName(path).StartsWith(".angel-restore-")||path.StartsWith(@"\\")||path.StartsWith(home+@"\",StringComparison.OrdinalIgnoreCase))continue;
   if(!Directory.Exists(path)){if(Allowed(path)&&File.Exists(path))result.Add(Norm(path));continue;}
   try{
    foreach(string sub in Directory.EnumerateDirectories(path,"*",options))
     if(!Regex.IsMatch(Path.GetFileName(sub),@"^(Backups?|ReaPeaks|PeakCache|AngelSpiderLilyStage_1\.0_Win64|ProjectTemplates)$",RegexOptions.IgnoreCase))stack.Push(sub);
    foreach(string f in Directory.EnumerateFiles(path,"*.rpp",options))
     if(Allowed(f)&&result.Count<5000)result.Add(Norm(f));
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  return result.ToList();
 }
 async Task Collect(string[] paths){
  if(scanning)return;scanning=true;Pose("loop");Say("正在读取工程文件名…");
  try{
   var files=await Task.Run(()=>Discover(paths));int n=data.Items.Count;
   var fresh=await Task.Run(()=>files.Select(f=>{var x=new TrackFile{FileName=f};x.Refresh();return x;}).ToArray());
   var first=MergeNew30(fresh,true);
   ResetView();RefreshList(first);
   Say("找到 "+files.Count+" 个工程，新增 "+(data.Items.Count-n)+" 个。"+(files.Count==5000?"达到单次扫描上限。":""));
  }catch(Exception e){Say(e.Message);}finally{scanning=false;RefreshBell60();Pose(restPose);}
 }
 void DoubleClickEntry(object s,MouseButtonEventArgs e){if(ItemsControl.ContainerFromElement(Shelf,e.OriginalSource as DependencyObject) is ListBoxItem)OpenSelected(null,null);}
 void OpenSelected(object s,RoutedEventArgs e){if(selected!=null)Start(selected,null,false);}
 void Resume(object s,RoutedEventArgs e){if(selected!=null)Start(selected,null,true);}
 void Direct(object s,RoutedEventArgs e)=>Start(null,null,false);
 void StartNew(object s,RoutedEventArgs e)=>Start(null,current,false);
 // 两个 2.0 入口共用命令，避免在命令解释器中拼接中文、& 或带空格的路径。
 ProcessStartInfo WorkspaceCommand(string project){
  var file=host;
  ReaperLocation.Validate(file);
  var ini=launchIni;
  var script=Path.Combine(launchRoot,"Open.lua");
  foreach(var path in new[]{ini,script,Path.Combine(launchRoot,"Profile","Scripts","AngelWorkspace","main.lua")})
   if(!File.Exists(path))throw new IOException("工作台缺少文件，请运行修复。\n"+path);
  var psi=new ProcessStartInfo(file){WorkingDirectory=Path.GetDirectoryName(file),UseShellExecute=false};
  foreach(var arg in new[]{"-newinst","-cfgfile",ini,"-nosplash",project??"-new",script})psi.ArgumentList.Add(arg);
  return psi;
 }
 ProcessStartInfo Command(TrackFile item,Profile p,bool jump){
  if(launchRoot==""){
   ReaperLocation.Validate(host);
   var direct=new ProcessStartInfo(host){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(host)};
   direct.Environment.Remove("ANGEL2_CONTINUE");direct.Environment.Remove("ANGEL2_JUMP");
   direct.ArgumentList.Add("-newinst");direct.ArgumentList.Add(item?.FileName??"-new");
   return direct;
  }
  var psi=WorkspaceCommand(item?.FileName);
  psi.Environment["ANGEL2_SPACE"]=p?.id??item?.Space??"";
  psi.Environment["ANGEL2_TEMPLATE"]=p==null?"":(Array.IndexOf(p.templates,template)+1).ToString(CultureInfo.InvariantCulture);
  psi.Environment["ANGEL2_JUMP"]=jump?"1":"0";
  psi.Environment.Remove("ANGEL2_CONTINUE");
  return psi;
 }
 // 同一路径已有窗口时不再开启第二个实例。不能仅按进程名拦截独立的其他安装。
 static void GuardHost(string file){
   foreach(var proc in Process.GetProcessesByName("reaper")){
    using(proc){try{
     // REAPER starts VST scanner child processes with the same image as the DAW.
     if(eq(proc.MainModule?.FileName,file)&&(proc.MainWindowHandle!=IntPtr.Zero||DateTime.Now-proc.StartTime<TimeSpan.FromSeconds(20))){
      throw new IOException("选中的 REAPER 正在运行。请先关闭该实例，或在当前 REAPER 使用 Ctrl+O。");
     }
    }catch(Win32Exception){}catch(InvalidOperationException){}}
   }
 }
 void Start(TrackFile item,Profile p,bool jump,bool resume45=false){
  try{
   if(item!=null&&(!Allowed(item.FileName)||!File.Exists(item.FileName))){item.Refresh();RefreshList();Say("工程已离线，请重新定位。");return;}
   if(launchRoot==""&&data.Program30==""){ChooseTarget(null,null);Say("选择已安装的程序或已有工作台。也可以继续在书房整理和试听。");return;}
   if(launchRoot==""&&p!=null&&template!="空工程"){
    if(MessageBox.Show(this,"当前连接的是普通 REAPER，只能新建空工程。要继续吗？","新建工程",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   }
   var command=Command(item,p,jump);
   GuardHost(command.FileName);
   ContinueEnv45(command,resume45&&launchRoot!="",item);
   if(item!=null){item.Recent=DateTime.Now;Save();}
   if(!Write())return;
   StopAudio();using var running=Process.Start(command);
   // 只在作者主动开启会话记录时保留最小化书房。普通启动仍按旧习惯交接后关闭窗口。
   if(item!=null&&data.SessionAfterOpen50&&running!=null){BeginSession50(item);WindowState=WindowState.Minimized;}
   else if(running!=null)Close();
  }catch(Exception ex){Say(ex.Message);}
 }
}
