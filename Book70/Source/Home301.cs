// 3.0.1 首页候选与书架。所有决定只影响显示顺序，禁止改写工程、分类、最近打开时间和用户收藏。
// 与主索引分离，返回首页时不做全盘健康检查，也不为每个工程访问一次音频附件。
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Angel;
public sealed partial class ShelfData {
 // 空字符串表示自动选择，沿用 3.0 的已完成书架。没有成品的老库自动打开草稿。
 // 每个书架只保存第一页首本序号，不复制磁盘绝对路径，迁移后仍能恢复接近的阅读位置。
 public string HomeShelf301 {get;set;}="";
 public Dictionary<string,int> HomeRows301 {get;set;}=new();
}

public partial class Study {
 Task homeWork301=Task.CompletedTask;
 readonly HashSet<TrackFile> blank301=new();
 bool BlankHome301(TrackFile item)=>blank301.Contains(item);

 // 确认无编曲内容才跳过。文件名 Default 本身不能当证据，尤其有人会在默认工程中直接写作。
 // 公用模板里常有母带插件、空 NOTES、REATICULATE 和缺省包络，单靠插件数量会错误地推荐它。
 // 对未知格式、正在写入、断线和不完整工程宁可保留。较大工程无需为首页再次解析。
 static bool EmptyRpp301(string path,CancellationToken ct){
  if(!LocalPath(path)||!path.EndsWith(".rpp",StringComparison.OrdinalIgnoreCase))return false;
  try{
   var info=new FileInfo(path);
   if(!info.Exists||info.Length>512*1024||(info.Attributes&(FileAttributes.Offline|FileAttributes.ReparsePoint))!=0)return false;
   long size=info.Length;var stamp=info.LastWriteTimeUtc;
   using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,8192,FileOptions.SequentialScan);
   using var text=new StreamReader(stream);
   var head=text.ReadLine()?.TrimStart();
   if(head==null)return size==0;
   if(!head.StartsWith("<REAPER_PROJECT ",StringComparison.OrdinalIgnoreCase))return false;
   var blocks=new Stack<string>();blocks.Push("REAPER_PROJECT");
   bool defaultName=string.Equals(Path.GetFileNameWithoutExtension(path),"Default",StringComparison.OrdinalIgnoreCase);
   var points=new HashSet<string>();
   while(text.ReadLine() is string raw){
    ct.ThrowIfCancellationRequested();
    var line=raw.Trim();
    if(line.Length==0)continue;
    if(blocks.Count==0)return false; // 根节点关闭后仍有非空文本，可能是其他工具写入的附加内容。
    if(line==">"){blocks.Pop();continue;}
    var key=line.Split([' ','\t'],2)[0];
    if(key is "<TRACK" or "<ITEM" or "<SOURCE" or "MARKER" or "REGION" or "PROJNOTES" or "PROJMARKER")return false;
    if(key is "<VST" or "<JS" or "<CLAP" or "<AU" or "<DX" or "<VIDEO_EFFECT"){
     if(!defaultName||!blocks.Contains("MASTERFXLIST"))return false;
    }
    if(blocks.Peek()=="NOTES"&&line.TrimStart('|').Trim().Length>0)return false;
    if(key=="PT"){
     // 仅零时刻单个缺省包络点可视为初始值。后续点或非零时间意味着已有自动化写作。
     var parts=line.Split([' ','\t'],StringSplitOptions.RemoveEmptyEntries);
     if(parts.Length<2||!double.TryParse(parts[1],NumberStyles.Float,CultureInfo.InvariantCulture,out var at)||
        at!=0||!points.Add(blocks.Peek()))return false;
    }
    if(key.StartsWith('<'))blocks.Push(key[1..]);
   }
   info.Refresh();
   return blocks.Count==0&&info.Exists&&info.Length==size&&info.LastWriteTimeUtc==stamp;
  }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){
   return false;
  }
 }

 // 只在 UI 线程取索引快照。先显示可点击的书架，等后台确认后再开放“继续创作”，避免打开上一部作品。
 // 页面销毁、反复切到首页或索引替换都会取消旧任务；迟到的结果不能覆盖当前页面。
 void BeginHome301(){
  heroRead?.Cancel();
  int serial=++homeSerial;
  if(!ReferenceEquals(homeOwner301,data)){
   homeOwner301=data;anchor301.Clear();displayed30=null;volumes30=[];firstBook30=0;blank301.Clear();
  }
  explicitShelf301=false;
  HomeScene45();
  // 先过滤用户明确跳过的项目，再按工作紧迫性排序；所有旧版项目得分相同时，沿用原来的最近顺序。
  var online=HomeOrder40();
  RebuildShelf30();
  if(online.Length==0){
   blank301.Clear();RenderHome301([],serial);homeWork301=Task.CompletedTask;return;
  }
  last=null;LastTitle.ToolTip=null;LastLabel.Text="✦    继续创作";LastTitle.Text="正在整理最近的作品";
  LastInfo.Text="正在核对工程内容…";Continue.IsEnabled=false;Continue.Content="打开工程   →";
  LatestFile.Visibility=Visibility.Collapsed;
  ConfigureHero40(null);
  RecentCards.Children.Clear();RecentHeading.Text="最近的作品";
  // 固定占位尺寸，防止后台读取时书架先向上跳，再向下移动到鼠标之外。
  recentOverlay60?.Children.Clear();
  RecentCards.Children.Add(new Border{Height=172});
  heroRead=new();
  homeWork301=SelectHome301(online,serial,heroRead.Token);
 }
 async Task SelectHome301(TrackFile[] online,int serial,CancellationToken ct){
  var snapshot=online.Select(x=>(Item:x,Path:x.FileName,Modified:x.Modified)).ToArray();
  try{
   // 小型旧库一次覆盖。大型库优先看最近一屏和最早几首；若全部是空模板，继续找下一份有内容的工程。
   // 工作线程仅读取字符串，避免在后台访问可变的 WPF 绑定对象。
   var empty=await Task.Run(()=>{
    var result=new List<int>();
    int retained=0;
    for(int i=0;i<snapshot.Length;i++){
     ct.ThrowIfCancellationRequested();
     if(i>=24&&retained>=5&&i<snapshot.Length-6)i=snapshot.Length-6;
     if(snapshot[i].Modified!=default&&EmptyRpp301(snapshot[i].Path,ct))result.Add(i);else retained++;
    }
    return result;
   },ct);
   if(ct.IsCancellationRequested||serial!=homeSerial||activePage!=Landing)return;
   blank301.Clear();
   foreach(int i in empty){
    var x=snapshot[i];
    if(x.Item.FileName==x.Path&&x.Item.Modified==x.Modified)blank301.Add(x.Item);
   }
   var keep=online.Where(x=>!BlankHome301(x)||IsHomePin40(x)).ToArray();
   // 全是模板时仍保留一个明确标注的入口，用户始终可以从“全部工程”访问其余项目。
   RenderHome301(keep.Length==0?[online[0]]:keep,serial);
   if(keep.Length==0)LastLabel.Text="✦    空白工程";
   RebuildShelf30();
   if(old==null||old==last||BlankHome301(old))Shuffle(null,null);
  }catch(OperationCanceledException) when(ct.IsCancellationRequested){/* 切页取消是正常路径。 */}
 }

 // 仅在此处同时提交标题、按钮目标和最近作品首行。技术摘要仍由 3.0 的只读扫描器提取。
 void RenderHome301(TrackFile[] online,int serial){
  Continue.IsEnabled=true;
  last=online.FirstOrDefault();
  LastLabel.Text=last==null?"✦    从这里开始":"✦    继续创作     /     "+(last.Recent==default?"最近修改":"最近使用");
  LastTitle.Text=last?.CardTitle30??"让作品住进书房";LastTitle.ToolTip=last?.FileName;
  LastInfo.Text=last==null?"拖入 RPP 或文件夹，整理你的创作。":last.Caption;
  Continue.Content=last==null?"添加文件夹   →":last.Bookmark!=""?"回到书签   →":"打开工程   →";
  LatestFile.Visibility=last==null?Visibility.Collapsed:Visibility.Visible;
  ConfigureHero40(last);
  if(last!=null&&last.Modified!=default)HeroInfo(last,serial);
  RecentCards.Children.Clear();
  BeginRecent60(online);
  EnterOnStartup60();
  if(RecentCards.Children.Count==0){
   foreach(var p in profiles.Take(3)){
    var b=new Button{Content=p.name+"   →",Height=68,Margin=new Thickness(5,0,5,0)};
    b.Click+=(_,_)=>{current=p;CreatePage(null,null);};RecentCards.Children.Add(b);
   }
  }
  RecentHeading.Text=online.Length<=1?"从工作空间开始":"最近的作品";
 }
}
