// 从书房日历、版本、批注、交付与会话拼出单作品的时间线。只展示可追溯日期，
// 旧批注没有日期时放在右侧待复听列表。时间轴点击只导航，不执行恢复、打开宿主或后台播放。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Angel;
public partial class Study {
 TextBlock sessionText50;
 string timelineId50="";
 bool familyLine50=true;
 // 只有已连接工作台才读取已有交接。优先保留精确停点及固定的下一步，离线回落到书房手记。
 string ResumeText50(TrackFile x){
  if(x==null)return "";
  var memo=data.Sessions50.LastOrDefault(s=>s.Project==x.ProjectId);
  string plan=Prefer40(x.Production?.Next,memo?.Next,x.ProjectTasks.FirstOrDefault(t=>!t.Done)?.Name,memo?.Memo,x.Note);
  var bits=new List<string>();
  var detail=linked45==""?"":Continuity45(x);
  if(detail!="")bits.Add(detail);
  if(!detail.Contains("下一步 ")&&!string.IsNullOrWhiteSpace(plan))bits.Add("下一步  "+plan.Trim().ReplaceLineEndings(" "));
  else if(detail==""&&!string.IsNullOrEmpty(memo?.Page))bits.Add("上次停在 "+memo.Page);
  if(x.ExportStamp40!=default&&x.Modified>x.ExportStamp40)bits.Add("工程晚于试听版");
  int left=x.ListenNotes.Count(a=>!a.Done);
  if(left>0&&!detail.Contains("待听 "))bits.Add(left+" 条批注待核对");
  return string.Join("   ·   ",bits);
 }
 // 用批注 Id 关联历史事件，不把可被删除或撤回的私人正文复制到日历或纪念册。
 Dictionary<string,string> noteSet50=new();
 static Dictionary<string,string> NoteSet50(ShelfData d)=>d.Items.SelectMany(t=>t.ListenNotes.Select(n=>(id:t.ProjectId+"/"+n.Id,n.Token)))
  .GroupBy(x=>x.id).ToDictionary(g=>g.Key,g=>g.First().Token);
 void ObserveNotes50(ShelfData d){
  var now=NoteSet50(d);
  foreach(var t in d.Items)foreach(var n in t.ListenNotes){
   string key=t.ProjectId+"/"+n.Id;
   var existed=noteSet50.TryGetValue(key,out var token);
   if(!existed||token!=n.Token)d.Journal40.Add(new(DateTime.Now,existed?"复核批注":"回听批注",t.ProjectId,t.CardTitle30,TimeText(n.Time+n.Start)+" · "+n.Stage45));
  }
  noteSet50=now;
 }
 sealed record Moment50(DateTime Date,string Kind,string Work,string Detail,string ActionText,Action Jump);
 List<Moment50> Moments50(TrackFile[] members){
  var all=new List<Moment50>();var ids=members.ToDictionary(t=>t.ProjectId);
  foreach(var e in Events40()){
   if(!ids.TryGetValue(e.Id,out var t)||e.When==default)continue;
   var entry=e.Kind switch{
    "备份"=>("核对副本",(Action)(()=>EnterVault(t.FileName))),
    "导出" or "试听" or "试听关联" or "复核批注" or "回听批注"=>("审听版本",(Action)(()=>OpenReview45(t))),
    "交付"=>("交付记录",(Action)(()=>DeliveryPage40(t))),
    _=>("查看档案",(Action)(()=>GoTo(t)))
   };
   all.Add(new(e.When,e.Kind,t.CardTitle30,e.Note,entry.Item1,entry.Item2));
  }
  foreach(var x in members){
   if(x.Dossier.Created is {} created&&created!=default)all.Add(new(created,"开始创作",x.CardTitle30,"作品档案日期","档案",()=>OpenDossier(x)));
   foreach(var shipment in x.Production?.Deliveries??[])all.Add(new(shipment.Created.ToLocalTime(),"交付包",x.CardTitle30,shipment.Version+"    ·    "+shipment.Files.Count+" 份文件","交付记录",()=>DeliveryPage40(x)));
   foreach(var n in data.Ideas.Where(n=>eq(n.Project,x.FileName)||n.Id==x.SourceIdeaId))
    all.Add(new(n.Changed,"灵感",x.CardTitle30,n.Label,"翻阅",()=>JumpIdea30(n)));
  }
  foreach(var s in data.Sessions50.Where(s=>ids.ContainsKey(s.Project))){
   var t=ids[s.Project];var detail=s.Memo!=""?s.Memo:SessionLabel50(s)+(s.Page!=""?"   ·   "+s.Page:"")+(s.Next!=""?"\n下一步　"+s.Next:"");
   all.Add(new(s.Began.ToLocalTime(),s.Memo!=""?"手记":"创作会话",t.CardTitle30,detail,"版本",()=>OpenWorks45(t)));
  }
  return all.DistinctBy(r=>(r.Date,r.Kind,r.Work,r.Detail)).OrderByDescending(m=>m.Date).ToList();
 }
 void Timeline50(){
  var x=data.Items.FirstOrDefault(x=>x.ProjectId==timelineId50)??live50?.Item??
    (data.Items.Contains(selected)?selected:null)??(data.Items.Contains(last)?last:null)??data.Items.FirstOrDefault();
  if(x==null){Dialog("作品时间线","请先从工程库收录作品，或打开灵感阁写下构思。","","前往工程库",()=>LibraryPage(null,null));return;}
  ShowTimeline50(x);
 }
 void ShowTimeline50(TrackFile x){
  if(x==null||!data.Items.Contains(x)||!Write())return;
  timelineId50=x.ProjectId;
  Panel45("作品时间线","时间线只展示有记录的日期。会话每 8 秒检查已保存的变化，不记录键盘、鼠标或其他应用。");
  var choose=SButton30("切换作品  ▾",null);choose.Click+=(_,_)=>PickTimeline50(choose);
  var layout=Head40(SettingsRoot,"作品时间线",choose,SButton30(familyLine50?"全部分支":"当前工程",()=>{familyLine50=!familyLine50;ShowTimeline50(x);}),SButton30("作品管理",()=>OpenWorks45(x)));
  var left=new StackPanel();var right=new StackPanel{Margin=new Thickness(14,0,0,0)};
  var grid=Split40(1.45,1);Side40(grid,Scroll40(left),0);Side40(grid,Scroll40(right),1);layout.Children.Add(grid);
  var family=familyLine50?Members45(data,x):[x];
  var entries=Moments50(family);
  var head=SGroup30(left,x.CardTitle30,$"{family.Length} 份工程   ·   {entries.Count} 条记录   ·   {x.Status}");
  var resume=ResumeText50(x);
  head.Children.Add(PText(resume==""?"可在右侧留下一句手记，提醒下次从哪里开始。":resume,14,"coral"));
  var words=Input40("","筛选日期、事件或内容");left.Children.Add(words);
  var line=new StackPanel();left.Children.Add(line);
  void Filter(){
   line.Children.Clear();int offset=0;DateTime day=default;
   var subset=entries.Where(m=>($"{m.Date:yyyy.MM.dd} "+m.Kind+" "+m.Work+" "+m.Detail).Contains(words.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToList();
   void Add(){
    foreach(var m in subset.Skip(offset).Take(32)){
     if(day!=m.Date.Date){
      day=m.Date.Date;var date=PText(day.ToString("yyyy.MM.dd   ddd"),13,"gold",true);date.Margin=new Thickness(0,9,0,7);line.Children.Add(date);
     }
     var row=new DockPanel{Margin=new Thickness(0,0,0,1)};
     var link=SButton30(m.ActionText,m.Jump);DockPanel.SetDock(link,Dock.Right);link.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(link);
     var box=new StackPanel();row.Children.Add(box);box.Children.Add(PText("◆   "+m.Date.ToString("HH:mm")+"     "+m.Kind,14,"coral",true));
     var body=family.Length>1?m.Work+"   "+m.Detail:m.Detail;
     if(!string.IsNullOrWhiteSpace(body))box.Children.Add(PText(body,13,"sub"));
     line.Children.Add(PCard(row,11));
    }
    offset+=32;if(offset<subset.Count){Button more=null;more=SButton30("更早记录",()=>{line.Children.Remove(more);Add();});line.Children.Add(more);}
   }
   Add();if(subset.Count==0)line.Children.Add(SText30("没有匹配记录。"));
  }
  words.TextChanged+=(_,_)=>Filter();Filter();
  var owner=data;var card=SGroup30(right,"创作会话","只计相邻信号不超过 75 秒的间隔。估计值不能用作考勤或结算。");
  bool here=live50?.Item==x;
  sessionText50=SText30(live50==null?"当前没有记录会话":live50.Item.CardTitle30+"　"+live50.Message);
  card.Children.Add(sessionText50);
  card.Children.Add(SBar30(SButton30(here?"结束记录":"开始记录",()=>{
   if(here){EndSession50();ShowTimeline50(x);return;}
   Dialog("记录这次创作","只读观察该 RPP 的轨道、保存及已有工作台交接变化。开始将结束其他会话。",x.FileName,"开始记录",()=>{BeginSession50(x);ShowTimeline50(x);});
  },true),SButton30("刷新",()=>ShowTimeline50(x))));
  var daily=data.Sessions50.Where(r=>r.Project==x.ProjectId&&r.Began.Date==DateTime.Today&&r.Memo=="").ToList();
  if(daily.Count>0)card.Children.Add(PText($"今日 {daily.Count} 次会话   ·   观察活跃 {daily.Sum(r=>r.Seconds)/60:0.#} 分钟",13,"gold"));
  var memo=SGroup30(right,"留给下次的手记");
  var note=Input40("","写下构思或想修的段落",800);note.TextWrapping=TextWrapping.Wrap;note.AcceptsReturn=true;note.MinHeight=64;
  memo.Children.Add(note);
  memo.Children.Add(SButton30("记入时间线",()=>{
   if(note.Text.Trim()==""||data!=owner)return;
   data.Sessions50.Add(new(){Project=x.ProjectId,Began=DateTime.Now,Memo=note.Text.Trim()});Save();ShowTimeline50(x);
  }));
  var review=SGroup30(right,"回听与版本",x.ListenNotes.Count(a=>!a.Done)+" 条批注待核对");
  foreach(var n in x.ListenNotes.Where(a=>!a.Done).Take(6)){
   var jump=SButton30(TimeText(n.Time+n.Start)+"   "+(n.Text.Length>12?n.Text[..12]+"…":n.Text),()=>LocateReview45(x,n));jump.ToolTip=n.Text;review.Children.Add(jump);
  }
  review.Children.Add(SBar30(SButton30("审听与版本",()=>OpenReview45(x)),SButton30("查看备份",()=>EnterVault(x.FileName))));
 }
 void PickTimeline50(Button anchor){
  // 大库过滤不受候选菜单条数限制。使用工程 ID 区分同名文件。
  var search=Input40("","按工程名或路径搜索",140);search.Width=280;
  var list=new StackPanel();var box=new StackPanel();box.Children.Add(search);
  var scroll=Scroll40(list);scroll.MaxHeight=330;box.Children.Add(scroll);
  var popup=new System.Windows.Controls.Primitives.Popup{PlacementTarget=anchor,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,StaysOpen=false,Child=PCard(box)};
  void Fill(){
   list.Children.Clear();
   foreach(var t in data.Items.Where(t=>t.FileName.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)||t.CardTitle30.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).Take(50)){
    var b=SButton30(t.CardTitle30+"   /   "+Path.GetFileName(t.Dir),()=>{popup.IsOpen=false;ShowTimeline50(t);});b.ToolTip=t.FileName;b.MaxWidth=310;list.Children.Add(b);
   }
  }
  search.TextChanged+=(_,_)=>Fill();Fill();popup.IsOpen=true;search.Focus();
 }
}
