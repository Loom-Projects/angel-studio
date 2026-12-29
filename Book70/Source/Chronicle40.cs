// 创作日历、时间线与年度回顾。只记录书房亲眼见到的变化，不用两次保存的间隔推算创作时长。
// 事件以作品 ID 回链；旧索引只提供最后修改时间与最近打开时间，未观察到的历史不会被补造。
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Controls.Primitives;
using System.IO;
namespace Angel;
public sealed record Event40(DateTime When,string Kind,string Id,string Title,string Note="");
public sealed partial class ShelfData {
 public List<Event40> Journal40 {get;set;}=[];
}
public partial class Study {
 sealed record Observed40(string Status,DateTime Modified,string Export,DateTime Stamp);
 ShelfData owner40;
 Dictionary<string,Observed40> history40=new();
 HashSet<string> ideasSeen40=new();
 DateTime focusDate40=DateTime.Today;
 int calendarMode40;
 static DateTime[] ExportDates40(IEnumerable<(string path,string audio)> items,CancellationToken ct){
  return items.Select(v=>{
   ct.ThrowIfCancellationRequested();
   try{
    var path=AudioPath(new TrackFile{FileName=v.path,Audio=v.audio});
    return LocalPath(path)&&File.Exists(path)?File.GetLastWriteTime(path):default;
   }catch(Exception e)when(e is IOException or ArgumentException or UnauthorizedAccessException){return default(DateTime);}
  }).ToArray();
 }
 static Observed40 State40(TrackFile x)=>new(x.Status,x.Modified,x.Audio,x.ExportStamp40);
 void SeedJournal40(){
  noteSet50=NoteSet50(data);owner40=data;history40=data.Items.DistinctBy(x=>x.ProjectId).ToDictionary(x=>x.ProjectId,State40);
  ideasSeen40=data.Ideas.Select(i=>i.Id).ToHashSet();
 }
 // 试听与交付会在同一分钟内重复触发，合并同一作品连续同类事件，防止时间线被来回切换淹没。
 void Log40(string kind,TrackFile x,string note=""){
  if(x==null||!data.Items.Contains(x))return;
  var now=DateTime.Now;
  if(data.Journal40.LastOrDefault() is {} last&&last.Id==x.ProjectId&&kind==last.Kind&&last.Note==note&&Math.Abs((now-last.When).TotalSeconds)<30)return;
  data.Journal40.Add(new(now,kind,x.ProjectId,x.CardTitle30,note));Save();
  if(kind=="试听")Moment40("play",x.CardTitle30);
 }
 void Observe40(ShelfData book){
  if(!ReferenceEquals(owner40,book)){SeedJournal40();return;}
  ObserveNotes50(book);
  foreach(var x in book.Items){
   void Add(string kind,string note="")=>book.Journal40.Add(new(DateTime.Now,kind,x.ProjectId,x.CardTitle30,note));
   if(!history40.TryGetValue(x.ProjectId,out var old))Add("收录");
   else{
    if(x.Status!=old.Status){
     Add(x.Finished30?"完成":"进度",x.Status);
     if(x.Finished30)Moment40("complete",x.CardTitle30);
    }
    if(x.Modified!=default&&old.Modified!=default&&x.Modified!=old.Modified)
     book.Journal40.Add(new(x.Modified,"修改",x.ProjectId,x.CardTitle30,"文件修改时间"));
    if(x.Audio!=old.Export&&x.Audio!=""&&x.Audio!="!")Add("试听关联");
    if(x.ExportStamp40!=default&&old.Stamp!=default&&x.ExportStamp40!=old.Stamp)
     book.Journal40.Add(new(x.ExportStamp40,"导出",x.ProjectId,x.CardTitle30,"试听文件更新时间"));
   }
   history40[x.ProjectId]=State40(x);
  }
  foreach(var idea40 in book.Ideas)
   if(ideasSeen40.Add(idea40.Id))book.Journal40.Add(new(DateTime.Now,"灵感",idea40.Id,idea40.Label));
  // 不合并不同年份、不同项目或不同发生时间的事件。按数量限额防止老库无限增长。
  if(book.Journal40.Count>50000)book.Journal40.RemoveRange(0,book.Journal40.Count-50000);
 }
 List<Event40> Events40(){
  var all=new List<Event40>(data.Journal40);
  var existing=all.Select(r=>(r.Id,r.When,r.Kind)).ToHashSet();
  var ideaIds=all.Where(x=>x.Kind=="灵感").Select(x=>x.Id).ToHashSet();
  var byPath=data.Items.ToDictionary(x=>x.FileName,Paths30);
  foreach(var x in data.Items){
   if(x.Modified!=default&&!existing.Contains((x.ProjectId,x.Modified,"修改")))all.Add(new(x.Modified,"修改",x.ProjectId,x.CardTitle30,"文件修改时间"));
   if(x.Recent!=default)all.Add(new(x.Recent,"打开",x.ProjectId,x.CardTitle30,"最近打开记录"));
   if(x.ExportStamp40!=default&&!existing.Contains((x.ProjectId,x.ExportStamp40,"导出")))all.Add(new(x.ExportStamp40,"导出",x.ProjectId,x.CardTitle30,"试听文件更新时间"));
  }
  foreach(var idea40 in data.Ideas.Where(i=>!ideaIds.Contains(i.Id)))all.Add(new(idea40.Changed,"灵感",idea40.Id,idea40.Label,"最后修改时间"));
  foreach(var c in data.SavedCopies.Where(b=>b.Created!=default&&!b.Native)){
   byPath.TryGetValue(c.Origin??"",out var t);all.Add(new(c.Created.ToLocalTime(),"备份",t?.ProjectId??"",c.Title,c.Kind));
  }
  return all.OrderByDescending(e=>e.When).ToList();
 }
 void OpenCalendar40(){
  if(modified)Write();
  Go30(CalendarRoot40,CalendarNav40,"文件日期和书房事件分别显示。不会推算创作工时。");
  void Switch(int tab){calendarMode40=tab;OpenCalendar40();}
  var layout=Head40(CalendarRoot40,"创作日历",SButton30("月历",()=>Switch(0),calendarMode40==0),
   SButton30("时间线",()=>Switch(1),calendarMode40==1),SButton30("年度回顾",()=>Switch(2),calendarMode40==2));
  var events=Events40();var date=focusDate40;
  var period=new DockPanel{Margin=new Thickness(0,0,0,10)};
  void Move(int amount){
   try{focusDate40=calendarMode40==0?date.AddMonths(amount):date.AddYears(amount);OpenCalendar40();}
   catch(ArgumentOutOfRangeException){Say("已到日历边界。");}
  }
  var periodTools=SBar30(SButton30("‹",()=>Move(-1)),SButton30("›",()=>Move(1)),
   SButton30("今天",()=>{focusDate40=DateTime.Today;Switch(0);}));
  DockPanel.SetDock(periodTools,Dock.Right);period.Children.Add(periodTools);
  var caption=PText(date.ToString(calendarMode40==0?"yyyy 年  M 月":"yyyy 年"),21,"gold",true);
  caption.VerticalAlignment=VerticalAlignment.Center;period.Children.Add(caption);
  DockPanel.SetDock(period,Dock.Top);layout.Children.Add(period);
  var year=events.Where(e=>e.When.Year==date.Year).ToList();
  if(calendarMode40==1){layout.Children.Add(EventList40(year,true));return;}
  if(calendarMode40==2){layout.Children.Add(Year40Panel(year));return;}
  var grid=Split40(1.65,1);layout.Children.Add(grid);
  var cal=new DockPanel();Side40(grid,PCard(cal),0);
  var days=new UniformGrid{Columns=7,Rows=1,Height=36};
  foreach(var day in "一二三四五六日")days.Children.Add(new TextBlock{Text="周"+day,HorizontalAlignment=HorizontalAlignment.Center,Opacity=.72});
  DockPanel.SetDock(days,Dock.Top);cal.Children.Add(days);
  var dates=new UniformGrid{Columns=7,Rows=6};cal.Children.Add(dates);
  var start=new DateTime(date.Year,date.Month,1);var skip=((int)start.DayOfWeek+6)%7;
  for(int i=0;i<skip;i++)dates.Children.Add(new Border());
  var daily=year.ToLookup(e=>e.When.Date);
  for(int day=1;day<=DateTime.DaysInMonth(date.Year,date.Month);day++){
   var picked=start.AddDays(day-1);var count=daily[picked].Count();
   var cell=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
   cell.Children.Add(PText(day.ToString("00"),16,picked==DateTime.Today?"gold":"ink",picked==date));
   cell.Children.Add(PText(count==0?" ":count+" 项",11,"coral"));
   var b=new Button{Content=cell,Padding=new Thickness(1),Margin=new Thickness(2),ToolTip=count>0?string.Join("\n",daily[picked].Take(6).Select(e=>e.Kind+" · "+e.Title)):"暂无记录"};
   b.SetResourceReference(BackgroundProperty,picked==date?"selected":count>0?"lcd":"panel");
   b.Click+=(_,_)=>{focusDate40=picked;OpenCalendar40();};dates.Children.Add(b);
  }
  var pane=new DockPanel();
  var label=SText30(date.ToString("M 月 d 日  ·  dddd"),"section");DockPanel.SetDock(label,Dock.Top);pane.Children.Add(label);
  pane.Children.Add(EventList40(daily[date].ToList(),false));Side40(grid,PCard(pane),1);
 }
 FrameworkElement EventList40(List<Event40> rows,bool dated){
  if(rows.Count==0)return SText30("这段时间没有记录。可翻阅其他日期或查看年度回顾。");
  // 按批次展开完整年份。减小大库切换月份或年度时的首帧开销。
  var list=new StackPanel();int offset=0;
  var more=SButton30("显示更多",()=>{});
  void Append(){
   list.Children.Remove(more);
   foreach(var e in rows.Skip(offset).Take(80)){
    var body=new StackPanel();
    body.Children.Add(PText(e.When.ToString(dated?"MM.dd   HH:mm":"HH:mm")+"    /    "+e.Kind,12,"coral"));
    var title=PText(e.Title,15,"ink",true);title.Margin=new Thickness(0,5,0,2);title.TextTrimming=TextTrimming.CharacterEllipsis;body.Children.Add(title);
    if(e.Note!="")body.Children.Add(SText30(e.Note));
    var b=new Button{Content=body,ToolTip=e.Title,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(12,9,12,9),Margin=new Thickness(0,0,0,6)};
    b.SetResourceReference(BackgroundProperty,dated?"panel":"lcd");b.Click+=(_,_)=>{
     var x=data.Items.FirstOrDefault(x=>x.ProjectId==e.Id);
     if(x!=null)OpenDossier(x);
     else if(data.Ideas.FirstOrDefault(i=>i.Id==e.Id) is Idea n){IdeasPage(null,null);ListIdeas(n);}
     else Say("对应记录已移出书房。");
    };list.Children.Add(b);
   }
   offset+=80;if(offset<rows.Count)list.Children.Add(more);
  }
  more.Click+=(_,_)=>Append();Append();return Scroll40(list);
 }
 FrameworkElement Year40Panel(List<Event40> rows){
  var panel=new StackPanel();
  var ids=rows.Select(e=>e.Id).ToHashSet();
  var works=data.Items.Where(t=>ids.Contains(t.ProjectId)).ToList();
  var domain=works.Select(x=>x.Domain40!=""?x.Domain40:x.Group).Where(v=>!string.IsNullOrWhiteSpace(v))
   .GroupBy(x=>x).OrderByDescending(g=>g.Count()).FirstOrDefault()?.Key;
  var intro=SGroup30(panel,"安格尔的年度手记",domain==null?"收录和修改日期来自当前索引，越早的记录越可能不完整。":"这一年，留下记录最多的领域或分组是「"+domain+"」。");
  var metrics=new UniformGrid{Columns=4};
  foreach(var (title,count) in new[]{("留下记录的作品",works.Count),("记录完成",rows.Where(x=>x.Kind=="完成").DistinctBy(e=>e.Id).Count()),("灵感",rows.Count(x=>x.Kind=="灵感")),("有记录的日子",rows.DistinctBy(x=>x.When.Date).Count())}){
   var column=new StackPanel();column.Children.Add(PText(count.ToString(),27,"coral",true));column.Children.Add(SText30(title));metrics.Children.Add(column);
  }
  intro.Children.Add(metrics);
  var chart=SGroup30(panel,"每月记录","点击柱形查看当月日历。统计的是书房事件及已知的文件日期。");
  var bars=new UniformGrid{Columns=12,Height=192};var bins=rows.ToLookup(e=>e.When.Month);
  int peak=Math.Max(1,bins.Select(b=>b.Count()).DefaultIfEmpty().Max());
  for(int i=1;i<=12;i++){
   int month=i,n=bins[i].Count();
   var col=new StackPanel{VerticalAlignment=VerticalAlignment.Bottom};
   col.Children.Add(new TextBlock{Text=n.ToString(),HorizontalAlignment=HorizontalAlignment.Center,FontSize=12});
   var bar=new Border{Height=3+125.0*n/peak,CornerRadius=new CornerRadius(4),Margin=new Thickness(3,5,3,5)};
   bar.SetResourceReference(BackgroundProperty,n==0?"border":"accent");col.Children.Add(bar);
   col.Children.Add(new TextBlock{Text=i+"月",HorizontalAlignment=HorizontalAlignment.Center,FontSize=12});
   var b=new Button{Content=col,Margin=new Thickness(2),Padding=new Thickness(4),VerticalContentAlignment=VerticalAlignment.Bottom,HorizontalContentAlignment=HorizontalAlignment.Stretch};
   b.Click+=(_,_)=>{calendarMode40=0;focusDate40=new DateTime(focusDate40.Year,month,1);OpenCalendar40();};bars.Children.Add(b);
  }
  chart.Children.Add(bars);
  var status=SGroup30(panel,"继续写下去",$"这些作品里有 {works.Count(x=>!x.Finished30)} 份尚未完成。作品进度以当前状态为准。");
  status.Children.Add(SBar30(SButton30("翻阅藏书室",OpenStacks40,true),SButton30("查看工程看板",()=>BoardPage(null,null))));
  return Scroll40(panel);
 }
}
public sealed partial class TrackFile {
 // 在索引后台观察已关联的试听文件，时间来自文件元数据，不读取音频正文。
 public DateTime ExportStamp40 {get;set;}
}
