// 5.1 文件归属与分级。仅扫描用户库中已有工程的邻近文件，不遍历整盘。
// 用途与音乐风格分开保存。建议不指定定稿、播放文件或模板，本模块从不写入 RPP。
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
namespace Angel;
public sealed partial class TrackFile{
 public string Purpose60{get;set;}="";
 public List<Asset60> Linked60{get;set;}=[];
}
public sealed record Asset60(string File,string Role);
public sealed record Hold60(string Project,string Kind,string Value,DateTime Until);
public sealed partial class ShelfData{
 // 只忽略一次的建议随当前预览消失。跨启动的稍后处理和永久忽略在此登记，均可单独恢复。
 public List<Hold60> HoldList60{get;set;}=[];
}
public partial class Study{
 static readonly string[] Purposes60=["音乐作品","配乐与声音","制作模板","开发与测试","音色实验","教学资料","作业与练习","空白工程","未定用途"];
 static readonly string[] FileKinds60=["插图","文稿","乐谱","MIDI","视频"];
 static readonly string[] Tiers60=["需要注意","建议确认","可以整理"];
 static void NormalizeContext60(ShelfData d){
  d.HoldList60??=[];d.HoldList60.RemoveAll(h=>h==null||string.IsNullOrEmpty(h.Project)||string.IsNullOrEmpty(h.Value)||h.Kind==null);
  foreach(var x in d.Items){
   x.Purpose60??="";
   x.Linked60=(x.Linked60??[]).Where(a=>a!=null&&!string.IsNullOrEmpty(a.File)&&LocalPath(a.File)&&FileKinds60.Contains(a.Role))
    .DistinctBy(a=>a.File,Paths30).ToList();
  }
 }
 static void MapContext60(ShelfData d,Func<string,string> map){
  foreach(var x in d.Items)x.Linked60=x.Linked60.Select(a=>a with{File=map(a.File)}).ToList();
  d.HoldList60=d.HoldList60.Select(h=>FileKinds60.Contains(h.Kind)||AudioKind50(h.Kind)?h with{Value=map(h.Value)}:h).ToList();
 }
 // 同一名称中的显式用途优先于轨道统计。有轨无片段时绝不判空、绝不自动清理。
 static (string purpose,string why,int score) Infer60(TrackFile t,Report r){
  foreach(var pair in new[]{
   ("制作模板","模板|模版|骨架|template"),("开发与测试","JSFX|插件测试|调试|plugin test"),
   ("教学资料","教材|教学|教案|课堂|示范"),("作业与练习","作业|练习|习作|exercise|homework"),
   ("音色实验","音色设计|声音实验|音效实验|sound design|synthesis"),("配乐与声音","影视|游戏|配乐|音效|soundtrack|sfx|cue[ _.-]*[0-9]")}){
   var hit=Regex.Match(t.Title,pair.Item2,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
   if(hit.Success)return(pair.Item1,"标题包含「"+hit.Value+"」",94);
  }
  if(r.Tracks==0&&r.Items==0&&r.Markers==0&&r.Plugins==0&&r.Files.Count==0&&
    Regex.IsMatch(t.Title,@"(?i)^(default|空工程|空白工程|untitled)$"))return("空白工程","默认名称，未见轨道、片段、标记或插件",90);
  if(r.Items==0&&r.Tracks>=8)return("制作模板","存在较多空轨道，也可能是路由或测试工程",61);
  if(r.Items>=5&&r.End>0)return("音乐作品","已有连续编排的线索，需核实用途",72);
  return("","",0);
 }
 static string FileRole60(string name)=>Path.GetExtension(name).ToLowerInvariant() switch{
  ".png" or ".jpg" or ".jpeg" or ".bmp" or ".webp"=>"插图",
  ".pdf" or ".musicxml" or ".mxl" or ".mscz"=>"乐谱",
  ".lrc" or ".txt" or ".md" or ".rtf" or ".docx" or ".odt" or ".srt"=>"文稿",
  ".mid" or ".midi"=>"MIDI",".mp4" or ".mkv" or ".mov" or ".avi" or ".webm"=>"视频",_=>""
 };
 static readonly Regex AssetFolder60=new(@"^(art(work)?|covers?|pictures?|images?|video(s)?|movies?|midi|docs?|documents?|scores?|lyrics?|pdf|参考|封面|美术|配图|文稿|文档|歌词|乐谱|谱子|视频|资料|参考视频)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 // 与音频导出分开。共用文件夹没有足够强的文件名前缀时不指定归属。只枚举两层显式资料目录。
 static IEnumerable<Suggestion50> Near60(string dir,List<TrackFile> local,CancellationToken token){
  var opts=new EnumerationOptions{IgnoreInaccessible=true,AttributesToSkip=FileAttributes.Hidden|FileAttributes.Offline|FileAttributes.System|FileAttributes.ReparsePoint};
  var queue=new Queue<(string folder,int depth)>();queue.Enqueue((dir,0));
  var names=local.Select(t=>(t,name:TokenName45(t.Title))).Where(p=>p.name.Length>0).OrderByDescending(p=>p.name.Length).ToArray();
  while(queue.TryDequeue(out var node)){
   token.ThrowIfCancellationRequested();
   if(node.depth<2)foreach(var d in Directory.EnumerateDirectories(node.folder,"*",opts)){
    token.ThrowIfCancellationRequested();if(AssetFolder60.IsMatch(Path.GetFileName(d)))queue.Enqueue((d,node.depth+1));
   }
   foreach(var f in Directory.EnumerateFiles(node.folder,"*",opts)){
    token.ThrowIfCancellationRequested();var role=FileRole60(f);if(role=="")continue;
    var stem=TokenName45(Path.GetFileNameWithoutExtension(f));
    var hits=names.Where(n=>stem.StartsWith(n.name,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
    if(hits.Length==2&&hits[0].name.Length==hits[1].name.Length)continue;
    var item=hits.Length==0?null:hits[0].t;
    var strong=item!=null&&stem.Length>0&&hits[0].name.Length>=2;
    if(item==null&&local.Count==1&&(node.depth>0||Regex.IsMatch(stem,@"^(封面|歌词|cover|artwork|lyrics|score)$",RegexOptions.IgnoreCase)))item=local[0];
    if(item==null||item.Linked60.Any(a=>eq(a.File,f))||eq(item.Cover,f))continue;
    string proof;try{proof=AudioStamp50(f);}catch(IOException){continue;}
    yield return new(item,role,f,strong?"工程名前缀匹配 · 请核对文件内容":"资料目录与单一工程相邻，归属待核实",proof){Confidence=strong?91:66};
   }
  }
 }
 static void Inspect60(TrackFile x,Report r,Action<Suggestion50> add){
  string stamp=$"{r.ProjectSize}|{r.Stamp.Ticks}";
  if(r.Missing>0)add(new(x,"风险",$"缺失 {r.Missing} 项素材","请在工程整理中复核引用。不会在收件箱中修复。",stamp,string.Join("\n",r.Lost.Take(10))){Confidence=100});
  if(x.Purpose60!="")return;
  var (hint,why,score)=Infer60(x,r);
  if(hint!="")add(new(x,"用途",hint,$"{why}　·　{r.Tracks} 轨 / {r.Items} 片段",stamp){Confidence=score});
 }
 static bool Held60(Suggestion50 row,IEnumerable<Hold60> list,DateTime now)=>list.Any(h=>h.Project==row.Track.ProjectId&&h.Kind==row.Kind&&eq(h.Value,row.Value)&&h.Until>now);
 // 按用途浏览，保留普通工程列表的快捷操作。仅用户选中的具体资料可登记为封面。
 string purposeFilter60="全部用途",purposeId60="",purposeSearch60="";
 void Context60(){
  Panel45("工程用途","按工程的用途整理。同一作品的不同版本可以有不同用途。点击资料仅定位，不运行文件。");
  var pick=SButton30(purposeFilter60+"  ▾",null);
  pick.Click+=(_,_)=>Menu(pick, new[]{"全部用途","未指定"}.Concat(Purposes60),v=>{purposeFilter60=v;purposeId60="";Context60();});
  var layout=Head40(SettingsRoot,"工程用途",pick,SButton30("扫描建议",Inbox50,true));
  var split=Split40(1,1.15);layout.Children.Add(split);
  var left=new StackPanel();var right=new StackPanel();
  Side40(split,Scroll40(left),0);Side40(split,Scroll40(right),1);
  var query=Input40(purposeSearch60,"查找工程或附件");left.Children.Add(Labeled40("工程名或附件",query));
  var menu=new StackPanel();left.Children.Add(menu);
  void View(TrackFile x){
   right.Children.Clear();if(x==null)return;
   purposeId60=x.ProjectId;
   var box=SGroup30(right,x.CardTitle30,x.FileName);
   var role=SButton30("用途 · "+(x.Purpose60==""?"未指定":x.Purpose60)+"  ▾",null,true);
   role.Click+=(_,_)=>Menu(role,Purposes60.Append("清除用途"),s=>{x.Purpose60=s=="清除用途"?"":s;Save();Filter();});
   box.Children.Add(SBar30(role,SButton30("作品档案",()=>GoTo(x)),SButton30("创作关系",()=>Story60(x))));
   foreach(var a in x.Linked60){
    var card=SGroup30(right,a.Role+"　"+Path.GetFileName(a.File),a.File);
    var actions=SBar30(SButton30("定位",()=>Locate(a.File)),SButton30("解除关联",()=>{x.Linked60.Remove(a);Save();View(x);}));
    if(a.Role=="插图")actions.Children.Add(SButton30("设为封面",()=>{
     if(!Readable301(a.File,out _)){Say("插图暂时不可用。");return;}
     x.Cover=a.File;Save();Say("已更新封面来源。");
    }));
    card.Children.Add(actions);
   }
   if(x.Linked60.Count==0)SGroup30(right,"工程附件","在收件箱确认插图、文稿、MIDI、乐谱和视频。还可将资料直接放到本页。");
  }
  void Filter(){
   purposeSearch60=query.Text;menu.Children.Clear();int offset=0;
   var rows=data.Items.Where(x=>(purposeFilter60=="全部用途"||(x.Purpose60==""?"未指定":x.Purpose60)==purposeFilter60)&&
    (x.Title+" "+x.CardTitle30+" "+string.Join(" ",x.Linked60.Select(a=>Path.GetFileName(a.File)))).Contains(query.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();
   menu.Children.Add(SText30($"{rows.Length} 份记录"));
   View(rows.FirstOrDefault(r=>r.ProjectId==purposeId60)??rows.FirstOrDefault());
   void More(){
    foreach(var t in rows.Skip(offset).Take(40)){
     var b=SButton30(t.CardTitle30+"    /    "+(t.Purpose60==""?"未指定":t.Purpose60)+"   ·   "+t.Linked60.Count+" 件",()=>View(t));
     b.ToolTip=t.FileName;menu.Children.Add(b);
    }
    offset+=40;
    if(offset<rows.Length){var next=SButton30("更多",null);next.Click+=(_,_)=>{menu.Children.Remove(next);More();};menu.Children.Add(next);}
   }
   More();
  }
  query.TextChanged+=(_,_)=>Filter();Filter();
 }
}
