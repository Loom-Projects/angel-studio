// 5.2 灵感墙的本地模型、导入与创作溯源。只写 Library。画布存放 ID 或附件路径，
// 关联原工程与灵感簿时不复制私密内容，移除墙上卡片也不会删除源资料。
using System.IO;
using System.Windows;
using System.Windows.Controls;
namespace Angel;
public sealed class Token60{
 public string Id{get;set;}=Guid.NewGuid().ToString("N");
 public string Type{get;set;}="便签";
 public string Title{get;set;}="";
 public string Body{get;set;}="";
 public string Source{get;set;}="";
 public string File{get;set;}="";
 public string Band{get;set;}="";
 public double X{get;set;}
 public double Y{get;set;}
 public int Tint{get;set;}
 // 锁止几何位置和对齐。视频时间按秒持久化，无附件时忽略。
 public bool Locked70{get;set;}
 public double Moment70{get;set;}
}
public sealed record Edge60(string A,string B);
// 画笔使用墙面逻辑坐标，独立于视口和显示器 DPI。快照、迁移和撤销仅携带点集，绝不附带图片缓存。
public readonly record struct DotStudio70(double X,double Y);
public sealed record StrokeStudio70(int Tint,List<DotStudio70> Dots);
public sealed class Board60{
 public List<StrokeStudio70> Ink70{get;set;}=[];
 public string Id{get;set;}=Guid.NewGuid().ToString("N");
 public string Name{get;set;}="我的灵感墙";
 public List<Token60> Cards{get;set;}=[];
 public List<Edge60> Lines{get;set;}=[];
}
public sealed partial class ShelfData{
 public List<Board60> Walls60{get;set;}=[];
}
public partial class Study{
 string wallKey60="",storyKey60="";
 WallDesk60 wallDesk60;
 const double WallLimit70=200000;
 static void ClampCard60(Token60 n){
  n.X=Math.Clamp(n.X,-WallLimit70,WallLimit70);n.Y=Math.Clamp(n.Y,-WallLimit70,WallLimit70);
  n.Moment70=Math.Clamp(n.Moment70,0,86400);n.Tint=Math.Clamp(n.Tint,0,5);
 }
 static void NormalizeWalls60(ShelfData d){
  d.Walls60??=[];var all=new HashSet<string>();
  foreach(var b in d.Walls60){
   if(b==null||string.IsNullOrEmpty(b.Id)||!all.Add(b.Id))throw new InvalidDataException("灵感墙编号重复或无效。");
   b.Name??="未命名";b.Cards??=[];b.Lines??=[];var ids=new HashSet<string>();
   b.Ink70??=[];
   // 对损坏的点集给出可诊断失败，不把画笔越界值送入 WPF，也不静默截断用户手稿。
   if(b.Ink70.Count>4096||b.Ink70.Any(s=>s?.Dots==null||s.Dots.Count>4096||s.Tint is <0 or >=6||
     s.Dots.Any(p=>Math.Abs(p.X)>WallLimit70||Math.Abs(p.Y)>WallLimit70)))throw new InvalidDataException("手写笔迹超出画布范围。");
   foreach(var c in b.Cards){
    if(c==null||string.IsNullOrEmpty(c.Id)||!ids.Add(c.Id))throw new InvalidDataException("卡片编号重复或无效。");
    c.Body??="";c.Title??="";c.Source??="";c.Band??="";c.Type??="便签";c.File??="";
    if(c.File!=""&&!LocalPath(c.File))throw new InvalidDataException("灵感墙只支持本地附件。");
    ClampCard60(c);
   }
   b.Lines=b.Lines.Where(l=>l!=null&&ids.Contains(l.A)&&ids.Contains(l.B)&&l.A!=l.B).Distinct().ToList();
  }
 }
 static bool Wire60(Board60 b,Token60 from,Token60 to){
  if(from==to||!b.Cards.Contains(from)||!b.Cards.Contains(to))return false;
  var edge=new Edge60(from.Id,to.Id);
  if(!b.Lines.Remove(edge))b.Lines.Add(edge);
  return true;
 }
 static void RemoveCard60(Board60 b,Token60 n){
  b.Cards.Remove(n);b.Lines.RemoveAll(l=>l.A==n.Id||l.B==n.Id);
 }
 static void Nudge60(Board60 b,Token60 n,double dx,double dy,bool group){
  // 兼容 6.0 固定画板。可延展画布使用 MoveSelection70，保留旧版定位的边界语义。
  var cards=group&&n.Band!=""?b.Cards.Where(c=>c.Band==n.Band).ToArray():[n];
  if(cards.Any(c=>c.Locked70||c.X<6||c.Y<6||c.X>3600||c.Y>2200))return;
  // 一次性限制整组可平移的距离，接触画布边缘时不会挤乱组内布局。
  dx=Math.Clamp(dx,6-cards.Min(c=>c.X),3600-cards.Max(c=>c.X));
  dy=Math.Clamp(dy,6-cards.Min(c=>c.Y),2200-cards.Max(c=>c.Y));
  foreach(var c in cards){c.X+=dx;c.Y+=dy;ClampCard60(c);}
 }
 static IEnumerable<Idea> Rediscover60(ShelfData d,DateTime now){
  var linked=d.Items.Select(t=>t.SourceIdeaId).ToHashSet();
  // 有内容且至少沉淀两周。已经转成工程的灵感靠后，优先未开发且添过标签的记录。
  return d.Ideas.Where(i=>i.Changed!=default&&i.Changed<=now.AddDays(-14)&&(i.Text!=""||i.Files.Count+i.Links.Count>0))
   .OrderBy(i=>linked.Contains(i.Id)||i.Project!="").ThenByDescending(i=>i.Mood50!=""||i.Instrument50!="")
   .ThenBy(i=>i.Changed);
 }
 void RediscoverPage60(){
  Panel45("灵感回访","只回顾至少两周前的内容。未关联工程和有标签的灵感优先。");
  var top=Head40(SettingsRoot,"灵感回访",SButton30("灵感墙",Wall60),SButton30("灵感簿",()=>IdeasPage(null,null)));
  var list=new StackPanel();top.Children.Add(Scroll40(list));
  foreach(var n in Rediscover60(data,DateTime.Now).Take(32)){
   var card=SGroup30(list,n.Label,n.Date+"   "+n.Terms50+"\n"+n.Text[..Math.Min(n.Text.Length,170)]);
   card.Children.Add(SBar30(SButton30("翻开灵感",()=>JumpIdea30(n)),SButton30("放到墙上",()=>PinIdea60(n))));
  }
  if(list.Children.Count==0)SGroup30(list,"还没有沉淀两周的灵感","可以先把录音、图片或一条构思放进灵感阁。");
 }
 void Wall60(){
  var board=data.Walls60.FirstOrDefault(w=>w.Id==wallKey60)??data.Walls60.FirstOrDefault()??new Board60();
  Panel45("灵感墙","双击添加 · Shift 框选或移动整组 · Ctrl 多选 / 滚轮缩放 · 拖空白平移");
  if(ActivityName50()=="跟随工作"&&pose is not ("playing" or "rec")&&!lastBusy30){restPose="writing";Pose(restPose);}
  wallKey60=board.Id;wallDesk60=new(this,board);wallDesk60.Mount();
 }
 void PinIdea60(Idea i){Wall60();wallDesk60.Add(new(){Title=i.Label,Source=i.Id,Type="灵感"});}
 void StoryPage60()=>Story60(data.Items.FirstOrDefault(t=>t.ProjectId==storyKey60)??Current50());
 void Story60(TrackFile t){
  if(t==null){Say("请先选择一个工程。");return;}
  storyKey60=t.ProjectId;
  Panel45("创作关系","展示登记过的关联。仅记录来源，未指定的环节留空。");
  var change=SButton30("切换作品  ▾",null);
  change.Click+=(_,_)=>ChooseWallItem60(change,data.Items,t=>t.CardTitle30,Story60);
  var top=Head40(SettingsRoot,"创作关系",change,SButton30("时间线",()=>ShowTimeline50(t)),SButton30("灵感墙",Wall60));
  var panel=new StackPanel();top.Children.Add(Scroll40(panel));var family=Members45(data,t);
  var seed=SGroup30(panel,"01　最初的灵感","灵感簿和手动连接的卡片");
  foreach(var i in data.Ideas.Where(i=>family.Any(x=>x.SourceIdeaId==i.Id||eq(x.FileName,i.Project))))
   seed.Children.Add(SButton30(i.Label+"    /    "+i.Date,()=>JumpIdea30(i)));
  foreach(var b in data.Walls60.Where(b=>b.Cards.Any(n=>n.Type=="工程"&&family.Any(x=>x.ProjectId==n.Source)))){
   // 只展示实际连到目标工程的卡片。访问集合防止双向连线形成无限递归。
   var ids=b.Cards.Where(n=>n.Type=="工程"&&family.Any(x=>x.ProjectId==n.Source)).Select(n=>n.Id).ToHashSet();
   var q=new Queue<string>(ids);var pred=b.Lines.ToLookup(l=>l.B);
   while(q.TryDequeue(out var key))foreach(var line in pred[key])if(ids.Add(line.A))q.Enqueue(line.A);
   seed.Children.Add(SButton30(b.Name+"   /   "+string.Join(" · ",b.Cards.Where(c=>ids.Contains(c.Id)).Select(c=>c.Title).Take(7)),()=>{wallKey60=b.Id;Wall60();}));
  }
  if(seed.Children.Count==2)seed.Children.Add(SText30("还没有关联的灵感。可将工程与构思放上墙并按来源方向连线。"));
  var versions=SGroup30(panel,"02　"+t.CardTitle30,"已归集工程与版本上游");
  foreach(var x in family){
   var parent=data.Items.FirstOrDefault(i=>i.ProjectId==x.ParentVersionId);
   versions.Children.Add(SButton30((parent==null?"":parent.Title+"   →   ")+x.Title+"    "+x.RevisionNote,()=>GoTo(x)));
  }
  var result=SGroup30(panel,"03　导出与交付","以下来自登记记录，定稿是否仍有效请在审听页复核。");
  foreach(var x in family){
   result.Children.Add(SText30($"{x.Title}   ·   {x.Prints.Count} 份试听    /    {x.Production?.Deliveries.Count??0} 次交付"));
   foreach(var a in x.Prints.Take(20))result.Children.Add(SText30(Path.GetFileName(a)));
  }
  result.Children.Add(SBar30(SButton30("审听版本",()=>OpenReview45(t)),SButton30("交付管理",()=>DeliveryPage40(t))));
 }
 // 原资料可能有相同标题。用序号区分选项，按对象而不是显示名回链。
 void ChooseWallItem60<T>(Button button,IEnumerable<T> rows,Func<T,string> name,Action<T> choose){
  var map=rows.Select((item,i)=>(item,key:$"{i+1}    {name(item)}")).ToDictionary(p=>p.key,p=>p.item);
  if(map.Count==0){Say("可选内容为空。");return;}
  Menu(button,map.Keys,k=>choose(map[k]));
 }
}
