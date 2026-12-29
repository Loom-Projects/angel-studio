// 4.0 首页推荐。工程的工作进度与显示偏好严格分开；收藏、主版本、交付锁和文件内容不随推荐动作改变。
// 计算只读取内存索引，空模板和文件有效性的异步核对由 Home301 统一处理。
using System.Windows;
using System.Windows.Controls;
namespace Angel;

public sealed partial class ShelfData{
 // 跟随项目的持久标识，不把工程绝对路径复制到首页设置。工程被移走后，失效 ID 自动失去作用。
 public string HomePin40 {get;set;}="";
 public List<string> HomeOrderKeys40 {get;set;}=new();
 public List<string> HomeHidden40 {get;set;}=new();
 public string CompanionMode40 {get;set;}="正常";
}
public sealed partial class TrackFile{
 public bool NeverHome40 {get;set;}
 public DateTime? SnoozeHomeUtc40 {get;set;}
}
public partial class Study{
 bool IsHomePin40(TrackFile x)=>x!=null&&!string.IsNullOrWhiteSpace(x.ProjectId)&&(x.ProjectId==data.HomePin40||data.MorePins60?.Contains(x.ProjectId)==true);
 static bool Excluded40(TrackFile x)=>x.NeverHome40||x.SnoozeHomeUtc40>DateTime.UtcNow;
 static bool OpenWork40(TrackFile x)=>x.ProjectTasks?.Any(t=>t!=null&&!t.Done)==true;

 // 同一优先级下，优先实际有未完成任务的版本，再比较最近使用时间。最近的空母带模板不会因时间获选。
 // 未分类的旧库不带任务或日期，使用稳定的 Recent / Modified 次序，不依赖特定文件名。
 static int RankHome40(TrackFile x){
  if(x.Finished30)return x.Status=="归档"?-2:-1;
  int score=x.Urgent30?100:x.DueDate.HasValue?15:0;
  score+=OpenWork40(x)?25:0;
  score+=Math.Clamp(x.Priority,0,2)*7;
  if(x.Status is "制作中" or "待修改" or "待交付")score+=3;
  return score;
 }
 TrackFile[] HomeOrder40()=>data.Items.Where(x=>(x.Modified!=default||IsHomePin40(x))&&!Excluded40(x))
  .OrderByDescending(x=>x.ProjectId==data.HomePin40).ThenByDescending(IsHomePin40).ThenByDescending(RankHome40)
  .ThenBy(x=>x.Urgent30?x.DueDate?.Date:null)
  .ThenByDescending(x=>x.Recent).ThenByDescending(x=>x.Modified).ToArray();

 string HomeReason40(TrackFile x)=>IsHomePin40(x)?"主作品":x.Urgent30?x.DueText30:
   !x.Finished30&&OpenWork40(x)?"还有任务":x.Finished30?x.Status:
   x.DueDate.HasValue?x.DueText30:x.Priority>0?"优先工程":x.Recent==default?"最近修改":"最近使用";

 // 标题、摘要、剩余任务和操作目标一次性更新。备注取用户已有输入，不向工程写入任何内容。
 void ConfigureHero40(TrackFile x){
  ConfigureHandoff45(x);
  var vis=x==null?Visibility.Collapsed:Visibility.Visible;
  HomeOptions40.Visibility=PreviewHome40.Visibility=vis;
  NoteLine40.Visibility=HomeTasks40.Visibility=Visibility.Collapsed;
  HomeOptions40.ToolTip="固定此工程、稍后再看或不再推荐";
  if(x==null){
   if(last==null&&Continue.IsEnabled&&data.Items.Any(i=>i.Modified!=default&&Excluded40(i))){
    LastLabel.Text="✦    推荐已暂停";LastTitle.Text="暂时没有可推荐的工程";
    LastInfo.Text="在自定义首页中恢复推荐，或从工程库打开作品。";
    Continue.Content="管理推荐   →";
   }
   return;
  }
  LastLabel.Text="✦    继续创作     /     "+HomeReason40(x);
  PreviewHome40.ToolTip="去留声室试听《"+x.CardTitle30+"》";
  string note=new[]{x.Note,x.RevisionNote,x.Dossier?.Note,x.LastNote}.FirstOrDefault(t=>!string.IsNullOrWhiteSpace(t))??"";
  var todo=x.ProjectTasks?.FirstOrDefault(t=>t!=null&&!t.Done);
  // 工作台回传的“下一步”与书房任务是两个来源，明确显示为“待办”，避免误解成覆盖关系。
  string detail=string.Join("\n",new[]{note,todo==null?"":"待办　"+todo.Name}.Where(t=>t.Length>0));
  if(detail.Length>0){
   NoteLine40.Text=(note.Length==0?"":"备注　")+detail.Replace("\r","").Replace("\n","　·　");
   NoteLine40.ToolTip=detail;NoteLine40.Visibility=Visibility.Visible;
  }
  if(x.ProjectTasks?.Count>0){
   TaskSummary40.Text="任务  "+x.TaskText30;TaskMeter40.Width=78*Math.Clamp(x.Progress30,0,1);
   HomeTasks40.ToolTip=todo==null?"已完成全部任务，查看档案":"下一步　"+todo.Name+"\n打开作品档案";
   HomeTasks40.Visibility=Visibility.Visible;
  }
 }

 const string PinAction40="固定为首页首选",ResetAction40="恢复自动推荐",SnoozeAction40="暂停推荐 7 天",NeverAction40="不再推荐此工程";
 // 统一供首页、工程库和作品档案调用。菜单打开后工程可能被另一项后台操作移出，提交前再核对引用。
 void Recommendation40(TrackFile x,Button anchor){
  if(x==null||anchor==null||!data.Items.Contains(x))return;
  var list=new List<string>();
  if(x.ProjectId!=data.HomePin40)list.Add(PinAction40);
  if(PinnedWorks60().Count>1)list.Add("切换主作品…");
  if(IsHomePin40(x)||Excluded40(x))list.Add(ResetAction40);
  if(!x.NeverHome40){list.Add(SnoozeAction40);list.Add(NeverAction40);}
  Menu(anchor,list,action=>{if(action=="切换主作品…")PinMenu60(anchor);else ChooseRecommendation40(x,action);});
 }
 void ChooseRecommendation40(TrackFile x,string action){
  if(x==null||!data.Items.Contains(x)||action is not(PinAction40 or ResetAction40 or SnoozeAction40 or NeverAction40))return;
  bool pin=action==PinAction40;
  SetPin60(x,pin);
  // 三种排除/固定标记互斥。恢复只影响本工程，不取消别处已经选择的首选。
  x.NeverHome40=action==NeverAction40;
  x.SnoozeHomeUtc40=action==SnoozeAction40?DateTime.UtcNow.AddDays(7):null;
  Save();
  if(activePage==Landing){
   BeginHome301();Shuffle(null,null);FillSections40();
   if(CustomHome40.IsVisible)DrawHomeSettings40();
  }
  Say("《"+x.CardTitle30+"》  ·  "+action+(pin&&x.Modified==default?"，可在首页重新定位":""));
 }
 void HeroOptions40(object s,RoutedEventArgs e)=>Recommendation40(last,HomeOptions40);
 void HeroListen40(object s,RoutedEventArgs e){if(last!=null)Hear40(last);}
 void StacksClick40(object s,RoutedEventArgs e)=>OpenStacks40();
}
