// 创作纪念册。只读创作日历已确认的事件，按月展开；不把最近修改时间伪装为完成日期。
// 展示和导出共用同一份快照，翻页时不会触发音频、工作台或工程扫描。HTML 是单文件，无脚本和外链。
using System.Globalization;
using System.Net;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;
namespace Angel;

public partial class Study {
 sealed record Entry45(DateTime When,string Kind,string Title,string Token);
 sealed record Leaf45(DateTime Month,Entry45[] Rows);
 List<Leaf45> album45=[];
 int openLeaf45;
 bool hideTitles45=true;
 static string SafeTitle45(string raw){
  if(string.IsNullOrWhiteSpace(raw))return "未命名作品";
  // 标题通常不含路径。对于来自旧索引或用户自填的完整路径，仅保留末段；外链和控制字不导出。
  var text=raw.Trim().Replace('\n',' ').Replace('\r',' ').Replace('\t',' ');
  if(text.Contains("://")||text.Contains("file:",StringComparison.OrdinalIgnoreCase))return "未命名作品";
  int slash=Math.Max(text.LastIndexOf('\\'),text.LastIndexOf('/'));
  if(slash>=0)text=text[(slash+1)..];
  if(text.Length==0)return "未命名作品";
  var cuts=StringInfo.ParseCombiningCharacters(text);
  return cuts.Length<=64?text:text[..cuts[63]]+"…";
 }
 static List<Leaf45> Leaves45(ShelfData source){
  var tokens=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  string Alias(string id){
   if(!tokens.TryGetValue(id,out var value))tokens[id]=value="作品 "+(tokens.Count+1).ToString("D2");
   return value;
  }
  // 事件正文和批注属于私人内容。只展示固定类型的动作，未知类型统一作记录，避免将任意日志字符串公开。
  var types=new HashSet<string>{"收录","试听","进度","完成","修改","试听关联","最近使用","导出","归档","备份","灵感","打开","最近修改","交付"};
  var entries=new List<Entry45>();
  var linked=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var item in source.Journal40.Where(v=>v!=null&&v.When!=default).OrderByDescending(x=>x.When)){
   string key=string.IsNullOrWhiteSpace(item.Id)?item.Title??"":item.Id;
   linked.Add(key);
   entries.Add(new(item.When,types.Contains(item.Kind)?item.Kind:"记录",SafeTitle45(item.Title),Alias(key)));
  }
  // 刚迁来的工程可能只有时间戳，缺少过程历史。明确标注“最近修改”，不推测写作时长和创作过程。
  foreach(var x in source.Items.Where(x=>x.Modified!=default&&!linked.Contains(x.ProjectId)))
   entries.Add(new(x.Modified,"最近修改",SafeTitle45(x.CardTitle30),Alias(x.ProjectId??"")));
  return entries.OrderByDescending(e=>e.When).GroupBy(e=>new DateTime(e.When.Year,e.When.Month,1))
    .SelectMany(group=>group.Chunk(5).Select(rows=>new Leaf45(group.Key,rows))).ToList();
 }
 void MemoryBook70(){
  if(activePage!=Landing)HomePage(null,null);
  ClosePanels45();CloseHomeSettings40();
  album45=Leaves45(data);openLeaf45=0;hideTitles45=true;
  AlbumPanel45.Visibility=Visibility.Visible;
  DrawAlbum45(0);Landing.ScrollToHome();
 }
 void Flip45(int direction){
  if(album45.Count==0)return;
  int next=Math.Clamp(openLeaf45+direction,0,album45.Count-1);
  if(next==openLeaf45)return;
  openLeaf45=next;DrawAlbum45(direction);
 }
 void DrawAlbum45(int direction){
  var page=new StackPanel();
  var head=new DockPanel{Margin=new Thickness(0,0,0,12)};
  void Right(Button b){DockPanel.SetDock(b,Dock.Right);b.Margin=new Thickness(7,0,0,0);head.Children.Add(b);}
  Right(HomeButton40("收起  ×",ClosePanels45));
  Right(HomeButton40("纪念册 2.0",Album60));
  if(album45.Count!=0){
   Right(HomeButton40("导出 HTML",ExportAlbum45,"primary"));
   Right(HomeButton40(hideTitles45?"匿名标题  ✓":"显示标题",()=>{hideTitles45=!hideTitles45;DrawAlbum45(0);}));
  }
  head.Children.Add(new TextBlock{Text="创作纪念册",FontSize=21,FontWeight=FontWeights.DemiBold});
  page.Children.Add(head);
  if(album45.Count==0){
   page.Children.Add(new TextBlock{Text="还没有创作记录。收录作品后，可以在这里翻阅每个月的足迹。",Margin=new Thickness(0,12,0,16)});
   AlbumPanel45.Child=page;return;
  }
  var current=album45[openLeaf45];
  var book=new Grid{MinHeight=235,ClipToBounds=true};
  book.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(34,GridUnitType.Star)});
  book.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(66,GridUnitType.Star)});
  var front=new Grid();
  var frontCover=new Border{CornerRadius=new CornerRadius(10,0,0,10),Background=new LinearGradientBrush(Ink45("#5B283E").Color,Ink45("#933B4D").Color,37),Child=front};
  book.Children.Add(frontCover);
  // 编号、统计、月份均来自快照，只在版面里绘制装帧，没有模拟评分或虚构使用时长。
  var rows=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
  void Caption(string text,double size,string color){
   rows.Children.Add(new TextBlock{Text=text,FontSize=size,TextAlignment=TextAlignment.Center,Foreground=Ink45(color),Margin=new Thickness(0,5,0,5)});
  }
  Caption("A N G E L   /   旅 程",12,"#F2CA9D");
  Caption(current.Month.ToString("yyyy 年 MM 月"),26,"#FFF4D7");
  Caption((openLeaf45+1).ToString("00")+"    /    "+album45.Count.ToString("00"),15,"#F7DEC3");
  front.Children.Add(new Border{BorderBrush=Ink45("#B1ECC188"),BorderThickness=new Thickness(1),Margin=new Thickness(12),CornerRadius=new CornerRadius(6),Child=rows});
  var list=new UniformGrid{Rows=5,Columns=1,Margin=new Thickness(19,8,16,8)};
  foreach(var entry in current.Rows){
   var line=new DockPanel{Margin=new Thickness(0,4,0,4)};
   line.Children.Add(new TextBlock{Text=entry.When.ToString("dd 日 HH:mm"),Foreground=Ink45("#7F5F54"),FontSize=12,Width=94});
   line.Children.Add(new TextBlock{Text=entry.Kind,Foreground=Ink45("#923D54"),FontWeight=FontWeights.DemiBold,Width=81});
   string label=hideTitles45?entry.Token:entry.Title;
   line.Children.Add(new TextBlock{Text=label,ToolTip=label,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=Ink45("#362731")});
   list.Children.Add(new Border{BorderThickness=new Thickness(0,0,0,1),BorderBrush=Ink45("#DFCCC1"),Child=line});
  }
  var paper=new Border{CornerRadius=new CornerRadius(0,10,10,0),Child=list,
    Background=new LinearGradientBrush(new GradientStopCollection{new(Pigment45("#D9BD9D"),0),new(Pigment45("#FFF5DF"),.035),new(Pigment45("#FBEBDE"),1)},0)};
  Grid.SetColumn(paper,1);book.Children.Add(paper);page.Children.Add(book);
  if(direction!=0&&data.Motion=="完整"&&!away45){
   // 右页沿装订线展开，动画结束后所有值回到静态布局，不依赖逐帧计时器。
   var scale=new ScaleTransform(1,1);paper.RenderTransformOrigin=new Point(direction>0?0:1,.5);
   paper.RenderTransform=scale;
   scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(.10,1,TimeSpan.FromMilliseconds(270)){
    EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
  }
  var actions=new DockPanel{Margin=new Thickness(0,11,0,0)};
  var next=HomeButton40("下一页  ›",()=>Flip45(1));next.IsEnabled=openLeaf45+1<album45.Count;
  var prev=HomeButton40("‹  上一页",()=>Flip45(-1));prev.IsEnabled=openLeaf45>0;
  foreach(var b in new[]{next,prev}){DockPanel.SetDock(b,Dock.Right);actions.Children.Add(b);}
  var caption=new TextBlock{Text=hideTitles45?"导出全部页面，隐藏作品名，不包含备注与文件路径。":"导出全部页面并显示标题，不包含备注与文件路径。",FontSize=12,TextWrapping=TextWrapping.Wrap};
  caption.SetResourceReference(TextBlock.ForegroundProperty,"sub");actions.Children.Add(caption);
  page.Children.Add(actions);AlbumPanel45.Child=page;
 }
 static string MemoryHtml45(List<Leaf45> pages,bool anonymous){
  var html=new StringBuilder("""
<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'">
<title>安格尔 · 创作纪念册</title><style>
body{font:16px/1.7 "Microsoft YaHei UI",sans-serif;padding:4vw;margin:auto;max-width:980px;color:#412633;background:#f3ebe1}
article{display:grid;grid-template-columns:1fr 2fr;margin:35px 0;background:#fff6ea;border-radius:12px;overflow:hidden;box-shadow:0 7px 28px #4a232219}
header{background:linear-gradient(135deg,#5b283e,#983c4f);color:#fff4d7;text-align:center;padding:46px 10px}
small{color:#edc394;letter-spacing:.15em}ul{list-style:none;padding:8px 24px;margin:0}
li{display:flex;gap:14px;align-items:center;border-bottom:1px solid #e3cbbe;padding:15px 0;overflow-wrap:anywhere}
time{font-size:13px;color:#79564b;min-width:88px}b{color:#923d54;min-width:68px}
@media(max-width:680px){article{display:block}header{padding:12px}li{gap:8px}ul{padding:1px 12px}}
@media print{article{break-inside:avoid;box-shadow:none}header{background:white;color:#71233c}}
</style><h1>创作纪念册</h1>
""");
  for(int i=0;i<pages.Count;i++){
   var leaf=pages[i];
   html.Append($"<article><header><small>ANGEL　/　旅程</small><h2>{leaf.Month:yyyy 年 MM 月}</h2>{i+1:00}　/　{pages.Count:00}</header><ul>");
   foreach(var row in leaf.Rows)html.Append($"<li><time>{row.When:dd 日 HH:mm}</time><b>{WebUtility.HtmlEncode(row.Kind)}</b><span>{WebUtility.HtmlEncode(anonymous?row.Token:row.Title)}</span></li>");
   html.Append("</ul></article>");
  }
  return html.Append("</html>").ToString();
 }
 void ExportAlbum45(){
  var dialog=new SaveFileDialog{Title="导出创作纪念册",Filter="离线网页|*.html",DefaultExt=".html",FileName="创作纪念册-"+DateTime.Today.ToString("yyyyMMdd"),OverwritePrompt=false};
  if(dialog.ShowDialog(this)!=true)return;
  try{
   WriteFresh45(dialog.FileName,Encoding.UTF8.GetBytes(MemoryHtml45(album45,hideTitles45)));
   Say("已导出 "+album45.Count+" 页，可用浏览器离线查看或打印。");
  }catch(Exception e){Say("未能导出纪念册，请选用新文件名 · "+e.GetBaseException().Message);}
 }
}
