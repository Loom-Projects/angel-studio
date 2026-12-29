using System.IO;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Angel;
public partial class Study {
 CancellationTokenSource analysis;
 sealed class Report {
  public bool Ok;
  public string Error="",Tempo="—",Meter="—";
  public int Tracks,Items,Midi,Markers,Missing,Remote,External,Plugins;
  public long MediaSize,ProjectSize;
  public DateTime Stamp;
  public string ProfileId="";
  public List<string> TracksNamed=new(),Problems=new(),Outside=new(),Other=new();
  // 仅保留用于分类的插件头部显示名。插件状态块和二进制参数不参与推断。
  public HashSet<string> Instruments40=new(StringComparer.OrdinalIgnoreCase);
  public List<MediaRef> References=new();
  public List<string> Lost=new();
  public HashSet<string> Files=new(StringComparer.OrdinalIgnoreCase);
  public double End;
  public string Short=>$"{Tempo} BPM     ·     {Meter}     ·     {Tracks} 轨     ·     {TimeText(End)}";
 }
 static string TimeText(double sec)=>!double.IsFinite(sec)||sec<=0?"0:00":$"{(long)(sec/60)}:{(long)sec%60:00}";
 sealed record MediaRef(int Line,int Offset,int Width,string Source,string Actual,int Header,string Format,double Start,double Until);
 static bool Within(string folder,string path)=>Path.GetFullPath(path).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
 static bool LocalPath(string path)=>path.Length>=3&&char.IsAsciiLetter(path[0])&&path[1]==':'&&path[2] is '\\' or '/'&&path.IndexOf(':',2)<0;
 static bool RemotePath(string path)=>path.StartsWith(@"\\")||path.StartsWith("//")||path.Contains("://")||path.StartsWith(@"\\?");
 static void ReadRef(Report r,int line,string raw,string folder,int header,string format,double start,double until){
  var l=raw.TrimStart()[4..].TrimStart();
  string f="";int w=0;
  if(l.Length>0){
   if(l[0] is '"' or '\'' or '\u0060'){
    int end=l.IndexOf(l[0],1);
    if(end>=1){f=l[1..end];w=end+1;}
   }else{f=l.Split([' ','\t'],2)[0];w=f.Length;}
  }
  if(f.Length==0||RemotePath(f)){r.Remote++;r.Other.Add(f.Length>0?f:"第 "+line+" 行的路径为空或格式异常");return;}
  string actual;
  try{
   actual=Path.GetFullPath(f,folder);
   if(!LocalPath(actual)||new DriveInfo(Path.GetPathRoot(actual)).DriveType==DriveType.Network)throw new IOException();
  }catch{r.Remote++;r.Other.Add(f);return;}
  r.References.Add(new(line,raw.Length-l.Length,w,f,actual,header,format,start,until));
  if(!r.Files.Add(actual))return;
  if(!Within(folder,actual)){r.External++;r.Outside.Add(actual);}
  var info=new FileInfo(actual);
  try{
   if(!info.Exists){r.Missing++;r.Lost.Add(actual);return;}
   r.MediaSize+=info.Length;
   if(info.Length==0)r.Problems.Add("空文件 · "+actual);
   if((info.Attributes&(FileAttributes.Offline|FileAttributes.ReparsePoint))!=0)r.Problems.Add("链接或未下载 · "+actual);
   if(info.Extension.Equals(".rpp",StringComparison.OrdinalIgnoreCase))r.Problems.Add("需单独收集子工程 · "+actual);
  }catch(IOException){r.Problems.Add("无法读取 · "+actual);}
 }
 static Task<Report> Scan(string path,CancellationToken ct,string relativeTo=null)=>Task.Run(()=>{
  var r=new Report();
  try{
   var info=new FileInfo(path);r.Stamp=info.LastWriteTimeUtc;r.ProjectSize=info.Length;
   string folder=relativeTo??Path.GetDirectoryName(path);
   using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536,FileOptions.SequentialScan);
   using var reader=new StreamReader(stream);
   if(reader.ReadLine()?.TrimStart().StartsWith("<REAPER_PROJECT ")!=true)throw new IOException("无法识别工程头");
   var stack=new Stack<string>();stack.Push("PROJECT");
   double start=0,length=0,offset=0,rate=1;bool loop=false;int header=0;string format="";
   static double Num(string s)=>double.TryParse(s.Split(' ')[0],NumberStyles.Float,CultureInfo.InvariantCulture,out var d)&&double.IsFinite(d)?d:0;
   int line=1;
   while(reader.ReadLine() is string raw){
    line++;
    if(ct.IsCancellationRequested)return r;
    var l=raw.TrimStart();var parent=stack.Peek();
    if(l.Length==0)continue;
    if(l[0]=='>'&&l.TrimEnd()==">"){
     if(stack.Pop()=="ITEM")r.End=Math.Max(r.End,start+length);
     if(stack.Count==0){r.Ok=true;break;}
    }else if(l.StartsWith('<')){
     var key=l[1..].Split(' ',2)[0];stack.Push(key);
     if(key=="TRACK"&&parent=="PROJECT")r.Tracks++;
     if(key=="ITEM"&&parent=="TRACK"){r.Items++;start=length=offset=0;rate=1;loop=false;}
     if(key=="SOURCE"){header=line;format=l.Split([' ','\t'],StringSplitOptions.RemoveEmptyEntries).ElementAtOrDefault(1)??"";}
     if(l.StartsWith("<SOURCE MIDI"))r.Midi++;
     if(key is "VST" or "CLAP" or "AU" or "JS" or "DX"){
      r.Plugins++;
      if(r.Instruments40.Count<128&&stack.Contains("TRACK")){
       var label=l[(key.Length+1)..].TrimStart().TrimStart('"').Split('"')[0];
       if(label.Length>0)r.Instruments40.Add(label[..Math.Min(120,label.Length)]);
      }
     }
    }else if(parent=="ANGELWORKSPACE2"&&l.StartsWith("PROFILE "))r.ProfileId=l[8..].Trim();
    else if(parent=="TRACK"&&l.StartsWith("NAME ")&&r.TracksNamed.Count<256)r.TracksNamed.Add(l[5..].Trim('"'));
    else if(parent=="PROJECT"){
     if(l.StartsWith("TEMPO ")){
      var t=l.Split(' ',StringSplitOptions.RemoveEmptyEntries);
      if(t.Length>=4){r.Tempo=t[1];r.Meter=t[2]+"/"+t[3];}
     }else if(l.StartsWith("MARKER "))r.Markers++;
    }else if(parent=="ITEM"){
     if(l.StartsWith("POSITION "))start=Num(l[9..]);
     else if(l.StartsWith("LENGTH "))length=Num(l[7..]);
     else if(l.StartsWith("SOFFS "))offset=Num(l[6..]);
     else if(l.StartsWith("PLAYRATE "))rate=Num(l[9..]);
     else if(l.StartsWith("LOOP "))loop=Num(l[5..])!=0;
    }else if(parent=="SOURCE"&&(l.StartsWith("FILE ")||l.StartsWith("FILE\t")))
      ReadRef(r,line,raw,folder,header,format,Math.Max(0,offset),loop?0:Math.Max(0,offset+Math.Max(0,rate)*length));
   }
   info.Refresh();
   if(!info.Exists||info.LastWriteTimeUtc!=r.Stamp||info.Length!=r.ProjectSize){r.Ok=false;r.Error="读取时工程发生改变，请重新检查。";return r;}
   if(!r.Ok)r.Error="工程结构不完整";
  }catch(Exception ex){r.Ok=false;r.Error=ex.Message;}
  return r;
 });
 static string FamilyKey(TrackFile x){
  if(x.Family=="!")return "file:"+x.FileName;
  if(x.Family!="")return "set:"+x.Family;
  var stem=Regex.Replace(x.Title,@"(?i)(?:[ ._-]*(?:v(?:er(?:sion)?)?\.?[ _-]?\d+(?:\.\d+)*|修订版?\d+|第\d+版|[ _-]+(?:mix|final|demo|master|rev)[ _-]*\d*|[ _-]+\d{8}(?:[-_]\d{4})?))+$","").TrimEnd(' ','_','-','.');
  return Path.Combine(x.Dir,stem.Length>0?stem:x.Title);
 }
 List<TrackFile> Versions(TrackFile x)=>data.Items.Where(i=>eq(FamilyKey(x),FamilyKey(i))).OrderByDescending(i=>i.Modified).ThenBy(i=>i.Title).ToList();
 void ManageFamily(object sender,RoutedEventArgs e){
  if(selected==null)return;
  Menu(FamilyButton,["关联另一份工程…","独立显示","按文件名自动识别"],v=>{
   var x=selected;
   if(v.StartsWith("关联")){
    var dlg=new OpenFileDialog{Title="选择要与当前工程归为同一作品的版本",Filter="REAPER 工程|*.rpp",InitialDirectory=x.Dir};
    if(dlg.ShowDialog(this)!=true)return;
    var y=AddFile(dlg.FileName,true);
    if(y==null||x==y){Say("请选择另一份可收录的工程。");return;}
    var peers=Versions(x).Concat(Versions(y)).ToList();
    string id=Guid.NewGuid().ToString("N");
    foreach(var p in peers)p.Family=id;
   }else x.Family=v.StartsWith("独立")?"!":"";
   NormalizeVersions30();Save();InspectClick(null,null);
  });
 }
 static bool IsArt(string file)=>Regex.IsMatch(file,@"(?i)\.(jpe?g|png|bmp)$");
 void SetCover(object s,RoutedEventArgs e){
  Menu(ArtButton,["选择图片…","恢复自动封面"],v=>{
   if(v.StartsWith("恢复")){ApplyCover("");return;}
   var dlg=new OpenFileDialog{Title="选择封面图片",Filter="图片|*.png;*.jpg;*.jpeg;*.bmp"};
   if(dlg.ShowDialog(this)==true)ApplyCover(dlg.FileName);
  });
 }
 void ApplyCover(string path){
  try{
   if(path!="")TrackFile.LoadArt(path,480);
   selected.Cover=path;selected.ClearCover();Save();JacketView.Background=selected.Jacket;
   Say(path==""?"已恢复书房自动封面。":"已关联图片，原图保留在原处。");
  }catch(Exception ex){Say("无法读取图片 · "+ex.Message);}
 }
 void InspectClick(object sender,RoutedEventArgs e){
  if(selected==null)return;
  StopAudio();ShowPage(Details,Projects,"reading");DetailScroll.ScrollToHome();
  var x=selected;x.Refresh();ArchiveTitle.Text=x.Title;ArchiveTitle.ToolTip=x.FileName;
  JacketView.Background=x.Jacket;DetailOpen.IsEnabled=x.Modified!=default;
  DetailNote.Text=string.IsNullOrWhiteSpace(x.Note)?x.Caption:x.Note;DetailNote.ToolTip=DetailNote.Text;
  Summary.Text="正在读取工程…";MediaInfo.Text="";FileInfo.Text=x.FileName;MediaInfo.ToolTip=null;
  Say("时长按最末媒体片段估算   ·   可拖入图片或试听音频");
  analysis?.Cancel();analysis=new();
  _=InspectAsync(x,analysis.Token);
  LoadAudio(x);
 }
 async Task InspectAsync(TrackFile x,CancellationToken ct){
  var versions=Versions(x);
  FamilyTitle.Text=versions.Count+" 份   ·   "+(x.Family==""?"同目录自动识别":x.Family=="!"?"单独显示":"手动关联");
  Branches.Children.Clear();Diff.Text=versions.Count<2?"可手动关联其他工程版本，或使用「曲名 v1」「曲名 v2」命名。":"";
  var r=await Scan(x.FileName,ct);if(ct.IsCancellationRequested)return;
  Summary.Text=r.Ok?r.Short:"无法读取工程";
  MediaInfo.Text=r.Ok?$"{r.Items} 个片段   ·   {r.Midi} 个 MIDI 源   ·   {r.Markers} 条标记记录   ·   {r.Files.Count} 个媒体文件":r.Error;
  MediaInfo.ToolTip=MediaInfo.Text;
  FileInfo.Text=r.Ok?x.DateLabel+" 修改    ·    "+(r.Missing>0?$"{r.Missing} 个素材路径失效":"未发现失效的本地素材路径")+(r.Remote>0?$"    ·    {r.Remote} 项未检查":""):x.FileName;
  FileInfo.ToolTip=r.Missing==0?x.FileName:string.Join("\n",r.Lost.Take(24));
  foreach(var v in versions){
   if(ct.IsCancellationRequested)return;
   var line=new DockPanel{Margin=new Thickness(0,2,0,2)};
   var stamp=new TextBlock{Width=144,Text=v.Modified==default?"离线":v.Modified.ToString("yyyy.MM.dd  HH:mm"),Style=(Style)Resources["hint"]};
   DockPanel.SetDock(stamp,Dock.Right);line.Children.Add(stamp);
   if(v!=x){
    var see=new Button{Content="查看",Style=(Style)Resources["link"]};
    see.Click+=(_,_)=>GoTo(v);DockPanel.SetDock(see,Dock.Right);line.Children.Add(see);
    var cmp=new Button{Content="对比",Style=(Style)Resources["link"],IsEnabled=v.Modified!=default&&r.Ok};
    cmp.Click+=async(_,_)=>{
     int serial=++compareSerial;
     Diff.Text="正在比较…";
     var q=await Scan(v.FileName,ct);if(ct.IsCancellationRequested||serial!=compareSerial)return;
     Diff.Text=q.Ok?$"当前版本相对《{v.Title}》    轨道 {r.Tracks-q.Tracks:+0;-0;0}    片段 {r.Items-q.Items:+0;-0;0}    时长 {r.End-q.End:+0.0;-0.0;0} 秒    BPM {q.Tempo} → {r.Tempo}    拍号 {q.Meter} → {r.Meter}":q.Error;
    };
    DockPanel.SetDock(cmp,Dock.Right);line.Children.Add(cmp);
   }
   var title=new TextBlock{Text=(v==x?"◆   ":"└   ")+v.Title+(v==x?"  ·  当前":""),Margin=new Thickness(2,6,9,6),ToolTip=v.FileName};
   title.SetResourceReference(ForegroundProperty,v==x?"coral":"ink");line.Children.Add(title);
   Branches.Children.Add(line);
  }
 }
 int compareSerial;
}
