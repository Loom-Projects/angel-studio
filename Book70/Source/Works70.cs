// 6.1 作品总览 / 6.2 收工与回访。页面只读版本、导出、灵感、交付已有记录。
// 当前首选是书房内的稳定编号，不按名字猜测版本关系，不请求启动宿主。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Angel;
public sealed record DayNote70(string Id,DateTime Day,string Project,string Text,string Next);
public sealed partial class ShelfData {
 public List<DayNote70> DayNotes70 {get;set;}=[];
 public int RecallDays70 {get;set;}=7;
}
public partial class Study {
 string currentWork70="",workTab70="概览",deskFilter70="",askText70="";
 // 切库时同时忘记查询词、活动作品和目录基线。它们属于当前窗口，不能把上一库的搜索词带到新库。
 void ClearDesk70(){
  watched70=null;currentWork70=deskFilter70=askText70="";workTab70="概览";ApplyDensity70();
 }
 TrackFile Active70()=>data.Items.FirstOrDefault(t=>t.ProjectId==currentWork70)??Current50()??data.Items.FirstOrDefault();
 void QuickDesk70(){
  Panel45("常用操作","点击星标固定常用操作。按 Ctrl+J 可查看最新通知。");
  var root70=Head40(SettingsRoot,"常用操作",SButton30("运行偏好",Runtime70),SButton30("自定义空间",Customize50));
  var group=new StackPanel();root70.Children.Add(Scroll40(group));
  var actions=spaces50.SelectMany(x=>x.Tools).Where(x=>x.Key!="quick70").DistinctBy(x=>x.Key).ToDictionary(x=>x.Key);
  var pinned=SGroup30(group,"我的快捷入口","最多 8 项，可在左侧的常用操作打开。");
  var bar=SBar30();pinned.Children.Add(bar);
  foreach(var id in data.Quick70)if(actions.TryGetValue(id,out var task))bar.Children.Add(SButton30(task.Name,task.Open,true));
  foreach(var space in Ordered50(data.SpaceOrder50)){
   var row=SGroup30(group,space.Name);var picks=SBar30();row.Children.Add(picks);
   foreach(var t in space.Tools.Where(t=>t.Key!="quick70")){
    bool active=data.Quick70.Contains(t.Key);
    picks.Children.Add(SButton30((active?"★   ":"☆   ")+t.Name,()=>{
     if(active)data.Quick70.Remove(t.Key);else if(data.Quick70.Count<8)data.Quick70.Add(t.Key);else{Say("请先取消一个星标。");return;}
     Save();QuickDesk70();
    },active));
   }
  }
 }
 void Desk70()=>Overview70(Active70(),workTab70);
 // 入口可由历史导航调用，目标可能已经从当前库移除。先确认引用仍有效，再按已确认的主分支关系展开。
 // 从老模板迁入的作品允许没有制作档案，展示空状态时不补写档案。
 void Overview70(TrackFile x,string tab="概览"){
  if(x==null||!data.Items.Contains(x)){LibraryPage(null,null);Say("收录一份工程后即可查看总览。");return;}
  Panel45("作品总览","仅按已经建立的主工程关系归集。工程同名、模板相似都不会自动合并。");
  currentWork70=x.ProjectId;workTab70=tab;
  here50="works";HighlightSpaces50();
  var members=Members45(data,x);var head=Head45(members);var keys=members.Select(p=>p.ProjectId).ToHashSet();
  var audio=members.SelectMany(t=>t.Prints.Append(t.Audio).Append(t.Approved).Concat(t.Stems50)).Where(v=>!string.IsNullOrWhiteSpace(v)).Distinct(Paths30).ToArray();
  var ideas=data.Ideas.Where(i=>members.Any(t=>eq(i.Project,t.FileName)||i.Project==t.ProjectId)).ToArray();
  var sessions=data.Sessions50.Where(s=>keys.Contains(s.Project)).OrderByDescending(s=>s.Began).ToArray();
  var delivered=members.SelectMany(t=>t.Production?.Deliveries??[]).OrderByDescending(t=>t.Created).ToArray();
  var page=Head40(SettingsRoot,"作品总览",SButton30("归集与档案",()=>OpenWorks45(x)),SButton30("创作关系",()=>Story60(x)),SButton30("收工",Recap70,true));
  var tabs=SBar30();DockPanel.SetDock(tabs,Dock.Top);page.Children.Add(tabs);
  foreach(var text in new[]{"概览","工程","音频","资料与灵感","交付","历史"})tabs.Children.Add(SButton30(text,()=>Overview70(x,text),text==tab));
  var grid=Split40(.75,1.65);page.Children.Add(grid);
  var left=new DockPanel();Side40(grid,left,0);var list=new StackPanel();var main=new StackPanel();
  var search=Input40(deskFilter70,"搜索作品或分支");search.Margin=new Thickness(0,4,6,10);var queryGrid=new Grid();DockPanel.SetDock(queryGrid,Dock.Top);left.Children.Add(queryGrid);queryGrid.Children.Add(search);
  var placeholder=SText30("搜索作品或分支");placeholder.IsHitTestVisible=false;placeholder.Margin=new Thickness(11,10,6,10);queryGrid.Children.Add(placeholder);
  left.Children.Add(Scroll40(list));Side40(grid,Scroll40(main),1);
  void Filter(){
   list.Children.Clear();var q=search.Text.Trim();placeholder.Visibility=Vis(search.Text=="");
   var choices=data.Items.GroupBy(WorkKey45).Where(g=>q==""||g.Any(t=>t.MatchesText30(q))).OrderByDescending(g=>g.Key==WorkKey45(x)).ThenByDescending(g=>g.Max(t=>t.Recent>t.Modified?t.Recent:t.Modified)).ToArray();
   int ix=0;
   void More(){
    foreach(var g in choices.Skip(ix).Take(40)){
     var lead=Head45(g);var b=SButton30("",()=>Overview70(lead,tab),g.Key==WorkKey45(x));b.ToolTip=lead.FileName;
     var words=new StackPanel();words.Children.Add(PText(lead.CardTitle30,15,"ink",true));
     words.Children.Add(PText(lead.Status+"    /    "+g.Count()+" 份工程",12,"sub"));b.Content=words;b.HorizontalContentAlignment=HorizontalAlignment.Left;list.Children.Add(b);
    }
    ix+=40;if(ix<choices.Length){var more=SButton30("更多作品",null);more.Click+=(_,_)=>{list.Children.Remove(more);More();};list.Children.Add(more);}
   }
   More();
  }
  search.TextChanged+=(_,_)=>{deskFilter70=search.Text;Filter();};Filter();
  var identity=SGroup30(main,head.CardTitle30,head.Status+"    /    "+Prefer40(head.Domain40,head.Group,"领域待确认")+"    /    "+members.Length+" 份工程    ·    "+audio.Length+" 份音频    ·    "+delivered.Length+" 次交付");
  identity.Children.Add(SText30(x.FileName));
  void Project(TrackFile v){
   var panel=SGroup30(main,(v==head?"主工程   ":"分支   ")+v.Title,v.FileName);
   panel.Children.Add(SBar30(SButton30("进入档案",()=>GoTo(v)),SButton30("时间线",()=>ShowTimeline50(v)),SButton30("审听",()=>OpenReview45(v))));
  }
  switch(tab){
   case "概览":{
    var upcoming=members.SelectMany(t=>t.ProjectTasks).Where(t=>!t.Done).Select(t=>t.Name).ToArray();
    var next=Prefer40(x.Production?.Next,sessions.FirstOrDefault()?.Next,upcoming.FirstOrDefault(),"尚未记录下一步");
    var focus=SGroup30(main,"下一步",next);
    focus.Children.Add(SBar30(SButton30("写下进展",Recap70),SButton30("查看 "+upcoming.Length+" 项待办",()=>GoTo(x))));
    if(audio.Length>0)focus.Children.Add(SButton30("试听  ·  "+Path.GetFileName(audio[0]),()=>Hear70(audio[0]),true));
    Project(head);
    if(x.Note!="")SGroup30(main,"制作备注",x.Note);
    break;
   }
   case "工程":
    foreach(var t in members)Project(t);
    // 版本树与作品归集各自独立。只展示父子关系，合并仍由原来的归集模块确认。
    var versions=data.Items.Where(t=>!keys.Contains(t.ProjectId)&&(keys.Contains(t.ParentVersionId)||members.Any(m=>m.ParentVersionId==t.ProjectId)));
    foreach(var t in versions)main.Children.Add(SButton30("树中另有关联   ·   "+t.Title,()=>Overview70(t,"工程")));
    break;
   case "音频":
    if(audio.Length==0)SGroup30(main,"暂未登记音频","从收件箱确认候选导出，或在留声室添加试听版本。");
    foreach(var path in audio){
     string kind=members.Any(t=>eq(t.Approved,path))?"有定稿记录，请核验":members.Any(t=>t.Stems50.Contains(path,Paths30))?"分轨":"试听版本";
     var item=SGroup30(main,Path.GetFileName(path),kind+"\n"+path);
     item.Children.Add(SBar30(SButton30("试听",()=>Hear70(path)),SButton30("定位",()=>Locate(path))));
    }
    break;
   case "资料与灵感":
    foreach(var asset in members.SelectMany(t=>t.Linked60).DistinctBy(a=>a.File,Paths30))main.Children.Add(SButton30(asset.Role+"   ·   "+Path.GetFileName(asset.File),()=>Locate(asset.File)));
    foreach(var i in ideas)main.Children.Add(SButton30("灵感   ·   "+i.Label,()=>JumpIdea30(i)));
    main.Children.Add(SBar30(SButton30("登记资料",()=>{purposeId60=x.ProjectId;Context60();}),SButton30("灵感墙",Wall60)));break;
   case "交付":
    var note=SGroup30(main,"客户与交付",Prefer40(head.Dossier.Client,head.Client40,"未登记委托方")+"    ·    "+members.Sum(t=>t.ListenNotes.Count(n=>!n.Done&&n.SourceReply60!=""))+" 条未结反馈");
    note.Children.Add(SBar30(SButton30("交付管理",()=>DeliveryPage40(x)),SButton30("反馈批注",ReviewDesk50)));
    foreach(var item in delivered)SGroup30(main,item.Created.ToString("yyyy.MM.dd")+"   "+item.Version,item.Files.Count+" 份文件\n"+item.Folder);
    break;
   default:
    main.Children.Add(SButton30("作品时间线",()=>ShowTimeline50(x)));
    foreach(var n in data.DayNotes70.Where(n=>keys.Contains(n.Project)).OrderByDescending(n=>n.Day).Take(50))SGroup30(main,n.Day.ToString("g"),n.Text+"\n下一步    "+n.Next);
    foreach(var s in sessions.Take(40))SGroup30(main,s.Began.ToString("g")+"    ·    "+(int)(s.Seconds/60)+" 分钟",s.Memo+"\n"+s.Next);
    break;
  }
 }
 static TrackFile[] Recall70(ShelfData book,DateTime day)=>book.Items.Where(t=>Dormant45(t,book.SleepDays45,day)&&
  (!book.ReturnAfter70.TryGetValue(t.ProjectId,out var when)||when<=day)).OrderBy(LastWork45).ToArray();
 // 作者笔记与会话采样分开。没有会话时允许留下一句话，但绝不把打开窗口的时间换算成工时。
 void Finish70(TrackFile track,string text,string next,DateTime now){
  if(!data.Items.Contains(track)||string.IsNullOrWhiteSpace(text)&&string.IsNullOrWhiteSpace(next))return;
  data.DayNotes70.Add(new(Guid.NewGuid().ToString("N"),now,track.ProjectId,text.Trim(),next.Trim()));
  // 仅明确填写下一步时才创建或更新制作档案。只保存进度不会清掉原计划。
  if(next.Trim()!="")(track.Production??=new()).Next=next.Trim();
  if(live50?.Item==track)EndSession50();Save();
 }
 // 按会话开始的本地日期归集，跨午夜不拆分。存在活动会话时固定到其工程，避免记到刚切换的轨道。
 void Recap70(){
  Panel45("收工与回访","只按实际记录汇总。没有会话时长的日子不计算工时。");
  var grid=Head40(SettingsRoot,"收工与回访",SButton30("作品总览",Desk70),SButton30("作品时间线",Timeline50));
  var split=Split40(1.1,1);grid.Children.Add(split);
  var a=new StackPanel();var b=new StackPanel();Side40(split,Scroll40(a),0);Side40(split,Scroll40(b),1);
  var track=live50?.Item??Active70();var today=DateTime.Today;
  if(track!=null){
   var list=data.Sessions50.Where(s=>s.Project==track.ProjectId&&s.Began.Date==today).ToArray();
   var c=SGroup30(a,track.CardTitle30,list.Length==0?"今天没有记录会话，可以直接记下进度。":
    $"今天开始的 {list.Length} 次会话    ·    活跃 {(int)(list.Sum(s=>s.Seconds)/60)} 分钟\n记录到 {list.Sum(s=>s.Saves)} 次保存，{list.Sum(s=>s.Exports)} 次导出变化。");
   var pick=SButton30("切换作品  ▾",null);pick.IsEnabled=live50==null;
   pick.Click+=(_,_)=>{
    var choices=data.Items.Select((t,i)=>(t,k:(i+1)+"   "+t.CardTitle30)).ToDictionary(z=>z.k,z=>z.t);
    Menu(pick,choices.Keys,k=>{currentWork70=choices[k].ProjectId;Recap70();});
   };
   c.Children.Add(pick);var text=Input40("","今天的创作");text.Height=94;text.AcceptsReturn=true;text.TextWrapping=TextWrapping.Wrap;
   var next=Input40(track.Production?.Next??"","下一次从哪里开始");c.Children.Add(SText30("今天写到了哪里？"));c.Children.Add(text);c.Children.Add(SText30("下一步"));c.Children.Add(next);
   c.Children.Add(SButton30("保存手记并结束本次记录",()=>{
    if(string.IsNullOrWhiteSpace(text.Text+next.Text)){Say("请先写下进展或下一步。");return;}
    Finish70(track,text.Text,next.Text,DateTime.Now);if(Write()){currentWork70=track.ProjectId;Overview70(track,"历史");Say("手记已保存。");}
   },true));
  }
  var recall=SGroup30(b,"重新遇见旧作","按最近活动日期筛选尚未完成的作品。选择回访间隔后，本次略过的作品将在相应日期重现。");
  var days=SButton30("回访间隔   "+data.RecallDays70+" 天  ▾",null);days.Click+=(_,_)=>Menu(days,["1","7","14","30","90"],v=>{data.RecallDays70=int.Parse(v);Save();Recap70();});recall.Children.Add(days);
  var dormant=Recall70(data,today);
  if(dormant.Length==0)recall.Children.Add(SText30("没有达到沉睡天数的作品。"));
  foreach(var t in dormant.Take(24)){
   var box=SGroup30(b,t.CardTitle30,(today-LastWork45(t).Date).Days+" 天前    /    "+Prefer40(t.Production?.Next,t.Note,"未写下次计划"));
   var audio=t.Prints.Prepend(t.Audio).FirstOrDefault(v=>!string.IsNullOrWhiteSpace(v));
   var bar=SBar30(SButton30("查看",()=>Overview70(t)),SButton30("稍后再看",()=>{data.ReturnAfter70[t.ProjectId]=today.AddDays(data.RecallDays70);Save();Recap70();}),
    SButton30("重新加入计划",()=>{t.Status="制作中";(t.Production??=new()).Touched=DateTime.Now;data.ReturnAfter70.Remove(t.ProjectId);Save();Overview70(t);}));
   if(audio!=null)bar.Children.Add(SButton30("试听",()=>Hear70(audio)));
   box.Children.Add(bar);
  }
 }
}
