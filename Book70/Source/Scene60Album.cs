// 纪念册 2.0。读取 Calendar 已有事实和已核对时间戳的插件索引，按作品 ID 汇总。
// 内页只在本机展示标题，既有匿名 HTML 导出仍与本页分离。未采集的历史不从最近修改日期倒推。
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
namespace Angel;
public partial class Study{
 sealed record SeasonLog60(DateTime From,DateTime StartOfNext,TrackFile[] Works,Event40[] Events,
   TrackFile First,TrackFile Heard,int Times,TrackFile Longest,int Days,(string Name,int Count)[] Genres,
   (string Name,int Count)[] Effects,int Indexed,int SessionCount,double Minutes);
 SeasonLog60 SeasonLogFor60(int year,int month,DateTime now){
  var begin=new DateTime(year,Math.Clamp(month,1,12),1);
  var next=month==0?begin.AddYears(1):begin.AddMonths(1);
  bool Inside(DateTime date)=>date>=begin&&date<next&&date<=now;
  var index=data.Items.ToDictionary(t=>t.ProjectId);
  // 最近打开、修改由 Events40 补充，首次完成和试听次数只取明确事件。重复导入不重复计数。
  var e=Events40().Where(v=>v!=null&&Inside(v.When)&&v.Id!=null&&index.ContainsKey(v.Id))
   .DistinctBy(v=>(v.Id,v.When,v.Kind)).ToArray();
  var sessions=data.Sessions50.Where(s=>s.Memo==""&&Inside(s.Began)&&index.ContainsKey(s.Project)).ToArray();
  var works=e.Select(t=>t.Id).Concat(sessions.Select(s=>s.Project)).Distinct().Select(id=>index[id]).ToArray();
  var first=e.Where(v=>v.Kind=="完成").MinBy(v=>v.When);
  var heard=e.Where(v=>v.Kind=="试听").GroupBy(v=>v.Id).OrderByDescending(g=>g.Count()).ThenByDescending(g=>g.Max(v=>v.When)).FirstOrDefault();
  // 修改跨度只表示最早至最晚两个保存日之间的日历差，不能解释为实际工作时长。
  var longest=e.Where(v=>v.Kind=="修改").GroupBy(v=>v.Id)
   .Select(g=>(id:g.Key,days:(g.Max(v=>v.When).Date-g.Min(v=>v.When).Date).Days)).MaxBy(g=>g.days);
  (string,int)[] Count(IEnumerable<string> source)=>source.Where(s=>!string.IsNullOrWhiteSpace(s)).GroupBy(s=>s.Trim(),StringComparer.OrdinalIgnoreCase)
   .Select(g=>(g.Key,g.Count())).OrderByDescending(g=>g.Item2).ThenBy(g=>g.Key).Take(5).ToArray();
  var cached=works.Where(t=>t.Modified!=default&&Latest45(t)).Select(Cached45).Where(t=>t?.Plugins!=null).ToArray();
  return new(begin,next,works,e,first==null?null:index[first.Id],heard==null?null:index[heard.Key],heard?.Count()??0,
   longest.days==0?null:index[longest.id],longest.days,Count(works.Select(t=>First40(t.Style40,t.Kind40,t.Domain40))),
   Count(cached.SelectMany(c=>c.Plugins.Distinct(StringComparer.OrdinalIgnoreCase))),cached.Length,sessions.Length,sessions.Sum(s=>s.Seconds)/60);
 }
 public void Album60(){
  var now=DateTime.Now;int year=now.Year,month=0;
  Panel45("纪念册 2.0","只统计当前书房中可追溯的记录。选择作品可翻看它的时间线。");
  here50="stacks";HighlightSpaces50();
  var years=Events40().Select(e=>e.When.Year).Concat(data.Sessions50.Select(s=>s.Began.Year)).Append(year).Distinct().Where(y=>y>1&&y<=now.Year).OrderDescending().ToList();
  void Draw(){
   var a=SeasonLogFor60(year,month,now);
   Button y=null,m=null;
   y=SButton30(year+" 年  ▾",()=>Menu(y,years.Select(n=>n.ToString()),s=>{year=int.Parse(s);month=0;Draw();}));
   m=SButton30(month==0?"全年  ▾":month+" 月  ▾",()=>Menu(m,Enumerable.Range(0,year==now.Year?now.Month+1:13).Select(n=>n==0?"全年":n+" 月"),s=>{month=s=="全年"?0:int.Parse(s.Split(' ')[0]);Draw();}));
   var outer=Head40(SettingsRoot,"创作纪念册",y,m,SButton30("翻阅与导出",MemoryBook70),SButton30("回到房间",Room60));
   var panel=new StackPanel();outer.Children.Add(Scroll40(panel));
   var spread=Split40(1,1.7);var cloth=new Grid{Height=236,ClipToBounds=true};
   var frame=new Border{Background=Wash40("#5C263C","#9E3F4C",58),Child=cloth,CornerRadius=new CornerRadius(12,0,0,12)};
   Side40(spread,frame,0);
   var gilt=new Border{BorderBrush=Dye40("#BAEAC88A"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),Margin=new Thickness(13)};
   var foil=Dye40("#FFD89A");
   var front=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   front.Children.Add(new TextBlock{Text="A N G E L    /    M E M O I R S",FontSize=12,FontFamily=new FontFamily("Georgia"),TextAlignment=TextAlignment.Center,Foreground=foil});
   var emblem=Artwork40(dc=>Medallion40(dc,new Point(46,46),45,foil,12));
   front.Children.Add(new Image{Source=emblem,Width=87,Height=87,Margin=new Thickness(0,13,0,12)});
   front.Children.Add(new TextBlock{Text=month==0?year+" 年度拾遗":year+" 年 "+month+" 月",FontFamily=new FontFamily("SimSun"),FontSize=24,FontWeight=FontWeights.DemiBold,Foreground=Dye40("#FFEDCD"),TextAlignment=TextAlignment.Center});
   gilt.Child=front;cloth.Children.Add(gilt);
   var paper=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(23,10,20,10)};
   var right=new Border{Background=Wash40("#FAE8C9","#FFF8ED",34),CornerRadius=new CornerRadius(0,12,12,0),Child=paper};
   Side40(spread,right,1);panel.Children.Add(spread);
   paper.Children.Add(new TextBlock{Text=$"{a.Works.Length} 部作品    /    {a.Events.Length} 条记录",FontSize=24,Foreground=Dye40("#582537"),FontWeight=FontWeights.DemiBold});
   paper.Children.Add(new TextBlock{Text=$"已记录的会话 {a.SessionCount} 次    ·    观察活跃 {a.Minutes:0.#} 分钟",Margin=new Thickness(0,7,0,10),FontSize=13,Foreground=Dye40("#8B694E")});
   void Entry(string heading,TrackFile work,string value,string empty){
    var row=new DockPanel{Margin=new Thickness(0,3,0,3)};
    row.Children.Add(new TextBlock{Text=heading,FontSize=13,Width=105,Foreground=Dye40("#855042")});
    if(work==null)row.Children.Add(new TextBlock{Text=empty,FontSize=13,Foreground=Dye40("#97785F")});
    else{
     string title=SafeTitle45(work.CardTitle30);
     var link=HomeButton40(title+"   "+value+"  ›",()=>ShowTimeline50(work));
     link.Foreground=Dye40("#802342");link.FontSize=15;link.ToolTip=title+"   "+value;link.HorizontalContentAlignment=HorizontalAlignment.Left;
     row.Children.Add(link);
    }
    paper.Children.Add(row);
   }
   Entry("期内首个完成",a.First,"","尚无完成日记录");
   Entry("回听次数最多",a.Heard,a.Times+" 次","尚无试听事件");
   Entry("最长修改跨度",a.Longest,a.Days+" 天","至少需要两个修改日");
   var stats=Split40(1,1);panel.Children.Add(stats);
   void Column(int i,string title,string detail,(string Name,int Count)[] rows){
    var box=new StackPanel{Margin=new Thickness(i==0?0:6,15,i==0?6:0,0)};
    Side40(stats,box,i);var group=SGroup30(box,title,detail);
    foreach(var row in rows){
     var titleBar=new DockPanel{Margin=new Thickness(0,0,0,3)};
     PRight(titleBar,PText(row.Count+" 部",13,"gold"));
     var item=PText(row.Name,14,"ink");item.ToolTip=row.Name;titleBar.Children.Add(item);group.Children.Add(titleBar);
     group.Children.Add(new ProgressBar{Maximum=Math.Max(1,a.Works.Length),Value=row.Count,Height=3,Margin=new Thickness(0,0,0,11),Foreground=Dye40("#BD405A"),Background=Dye40("#44976991")});
    }
    if(rows.Length==0)group.Children.Add(SText30("这段时间没有可用记录。"));
   }
   Column(0,"作品风格","按当前编目，优先显示风格，其次为类型和领域。",a.Genres);
   Column(1,"常见插件",$"已核对 {a.Indexed} / {a.Works.Length} 部工程。同一工程内同名插件只计一次。",a.Effects);
   var book=SGroup30(panel,"回到那时的作品","打开时间线查看版本、编辑事件、交付和手记。修改跨度不等于创作工时。");
   var list=new WrapPanel();book.Children.Add(list);
   int take=0;Button more=null;
   void Append(){
    foreach(var work in a.Works.Skip(take).Take(24)){
     var button=SButton30(work.CardTitle30,()=>ShowTimeline50(work));button.MaxWidth=240;button.ToolTip=work.CardTitle30;list.Children.Add(button);
    }
    take+=24;more.Visibility=take<a.Works.Length?Visibility.Visible:Visibility.Collapsed;
   }
   more=SButton30("更多作品",Append);book.Children.Add(more);Append();
  }
  Draw();
 }
}
