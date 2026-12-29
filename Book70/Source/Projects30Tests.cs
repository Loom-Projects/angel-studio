#if DEBUG
// 工程管理回归使用独立目录、合成的小型 RPP 和静音 WAV。
// 不加载实际的宿主或插件，测试完成后恢复运行中书房的原内存数据与外观。
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NAudio.Wave;
namespace Angel;

public partial class Study {
 async Task TestProjects30(){
  if(!root.Contains("QA",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("需要独立的书房 QA 目录。");
  string area=Path.Combine(root,"BoardFixtures",Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(area);
  var prior=data;var priorItem=selected;var previousRule=boardRule30;string previousTerm=boardSearch30;
  bool dark=night,dirty=modified,pending=delay.IsEnabled;double width=Width,height=Height;
  var passed=new List<string>();
  void Check(bool ok,string message){
   if(!ok)throw new InvalidOperationException("工程管理回归失败　"+message);
   passed.Add("PASS "+message);
  }
  async Task Capture(string file){await Task.Delay(300);UpdateLayout();Shot("30-"+file);}
  // 直接触发界面按钮，验证业务路径，而非只用字段赋值模拟结果。
  static IEnumerable<T> Controls<T>(DependencyObject parent) where T:DependencyObject{
   for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
    var child=VisualTreeHelper.GetChild(parent,i);
    if(child is T control)yield return control;
    foreach(var next in Controls<T>(child))yield return next;
   }
  }
  void Click(string text){
   var b=Controls<Button>(BoardRoot).First(x=>x.Content as string==text);
   b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  }
  try{
   delay.Stop();data=new ShelfData{Motion="静止",ReaperTarget="workspace"};selected=null;
   Width=1240;Height=803;night=true;Paint();UpdateMotion();
   var now=DateTime.Now;
   string[] names={"月光邮局","白露","晚风的速写","萤火列车 v1","萤火列车 v2","萤火列车 v3","小城漫游","门外的夏天","深海片段","潮汐花园","二号预告片","在云端","晚钟","河岸","南方的岛屿"};
   string[] owners={"原创专辑","轻音乐","游戏原声","剧场配乐","剧场配乐","剧场配乐","影像委托","动画短片","游戏音效","委托作品","品牌短片","纪录片","个人作品","原创专辑","影像委托"};
   string[] tasks={"试写第二主题","整理配器手稿","试听合成器层次","起草主旋律","确认转场节奏","导出分轨文件","调整弦乐音量","修改尾声长度","补一组气泡音","复核母带","输出无旁白版","整理交接文档"};
   for(int i=0;i<names.Length;i++){
    string path=Path.Combine(area,names[i]+".rpp");
    File.WriteAllText(path,"<REAPER_PROJECT 0.1\n TEMPO 108 4 4\n <TRACK\n  NAME \"Piano\"\n >\n>\n");
    File.SetLastWriteTime(path,now.AddDays(i==2?-96:-i*.45));
    var item=new TrackFile{FileName=path,Group=owners[i],Status=stages[1+i/3],Pinned=i is 0 or 8 or 13,Priority=i is 4 or 9?2:i==6?1:0,
     DueDate=i is 3 or 4 or 5 or 6 or 7 or 9 or 10 or 11?now.Date.AddDays(i==9?-1:i%6):null};
    if(i<12)item.ProjectTasks=[new(){Name="作品初稿",Done=i>2},new(){Name=tasks[i]}];
    item.Refresh();data.Items.Add(item);
   }
   var a=data.Items[3];var b=data.Items[4];var c=data.Items[5];var primary=c;
   byte[] original=File.ReadAllBytes(c.FileName);
   c.Tags="动画 #短片";c.Priority=1;c.DueDate=now.Date.AddDays(2);
   c.Dossier=new WorkInfo30{Title="萤火列车",Alias="最后一班车",Key="D 大调",Tempo="108",Meter="4/4",Genre="室内乐",Use="动画短片片尾",Mood="温暖",Music="林音",Arrangement="林音",Mix="阿岚",Created=now.AddDays(-12),Client="剧场配乐"};
   c.RevisionNote="延长最后一组弦乐，给片尾字幕留出 4 小节。";
   c.ProjectTasks.Add(new(){Name="跟导演确认最终时长",Done=true});
   Check(Versions(c).Count==3&&SetParent30(c,b)&&SetParent30(b,a),"识别三个版本并记录父子关系");
   Check(!SetParent30(a,c)&&!SetParent30(a,a)&&!SetParent30(a,data.Items[0]),"拒绝环、自指与跨组关联");
   a.ParentVersionId=c.ProjectId;NormalizeVersions30();
   Check(Branches30(Versions(c)).Count()==3&&new[]{a,b,c}.Count(x=>x.ParentVersionId=="")==1,"导入异常循环可恢复");
   SetParent30(a,null);SetParent30(b,a);SetParent30(c,b);
   MainVersion30(a);MainVersion30(primary);
   Check(!a.IsMainVersion&&c.IsMainVersion&&Branches30(Versions(c)).Last()==(c,2),"主版本互斥与分支顺序");
   Check(Meets30(c,new(){Preset="soon",Group="剧场配乐",Tag="短片",Priority=1,Keyword="片尾"},now)&&
    Meets30(c,new(){Preset="tasks",Keyword="最终时长"},now),"多条件查询和任务搜索");
   Check(!Meets30(a,new(){Preset="soon",OnlyPinned=true},now)&&Meets30(data.Items[9],new(){Preset="late"},now)&&
    Meets30(data.Items[2],new(){Preset="quiet"},now),"收藏、逾期和沉睡草稿筛选");
   string backup=Path.Combine(area,"fixture.zip");File.WriteAllText(backup,"qa");
   var copy=new BookCopy{PathName=backup,Origin=a.FileName,SourceUtc=a.Modified.ToUniversalTime(),Checked=now,Failure=""};
   var matches=await BoardDiskMatches30("backup",[a,b],[copy],default);
   Check(matches.SetEquals([b.FileName]),"当前修改时间与备份验证状态匹配");
   copy.SourceUtc=copy.SourceUtc.AddSeconds(-1);
   Check((await BoardDiskMatches30("backup",[a],[copy],default)).Count==1,"历史副本不能覆盖未备份改动");
   var invalid=new TrackFile{FileName=Path.Combine(area,"不存在.rpp")};
   Check((await BoardDiskMatches30("fault",[a,invalid],[],default)).SetEquals([invalid.FileName]),"找出离线工程");
   using(var wav=new WaveFileWriter(Path.ChangeExtension(c.FileName,".wav"),new WaveFormat(22050,16,1)))wav.Write(new byte[44100],0,44100);
   File.SetLastWriteTime(Path.ChangeExtension(c.FileName,".wav"),c.Modified.AddHours(-1));
   Check((await BoardDiskMatches30("oldmix",[c],[],default)).Contains(c.FileName),"提示试听文件过期");
   var cancelled=new CancellationToken(true);bool stopped=false;
   try{await BoardDiskMatches30("fault",data.Items,[],cancelled);}catch(OperationCanceledException){stopped=true;}
   Check(stopped,"取消磁盘筛选");
   delay.Stop();boardRule30=new(){Name="全部工程"};boardSearch30="";
   BoardPage(null,null);await Capture("看板");
   Check(boardLists30.All(x=>x.Items.Count==3)&&boardLists30.All(x=>x.ActualWidth>100),"五列卡片与计数");
   // 将实际拖放格式传给 Drop 共用的处理逻辑。测试不发送系统鼠标事件，避免干扰用户窗口。
   moving30=c;
   Check(!AcceptProject30(new DataObject(DragProject30,b.ProjectId),3)&&!AcceptProject30(new DataObject("text","foo"),3)&&Lane30(c)==1,"忽略外部文本与不对应的项目 ID");
   Check(AcceptProject30(new DataObject(DragProject30,c.ProjectId),3)&&Lane30(c)==3&&boardLists30[3].Items.Contains(c)&&
    !ChangeStage30(c,"错误进度"),"跨列阶段移动，拒绝未知进度");
   moving30=null;
   ChangeStage30(c,"制作中");delay.Stop();
   boardQuery30.Text="导演";Check(boardLists30.Sum(x=>x.Items.Count)==1,"搜索显示唯一结果");boardQuery30.Clear();
   Click("＋ 智能收藏夹");UpdateLayout();
   var inputs=Controls<TextBox>(BoardRoot).ToList();
   inputs[0].Text="有待导演确认";inputs[1].Text="导演";
   await Capture("智能收藏夹");
   Click("保存并查看");delay.Stop();await Task.Delay(100);
   Check(data.SmartFolders.Count==1&&boardLists30.Sum(x=>x.Items.Count)==1,"通过界面保存自定义智能收藏夹");
   FolderEditor30(data.SmartFolders[0]);UpdateLayout();Click("取消");
   Check(data.SmartFolders[0].Name=="有待导演确认","取消编辑不覆盖原收藏夹");
   boardRule30=new(){Name="试听待更新",Preset="oldmix"};BoardPage(null,null);
   for(int count=0;count<150&&boardCts30!=null;count++)await Task.Delay(20);
   Check(boardLists30.Sum(x=>x.Items.Count)==1&&boardLists30[1].Items.Contains(c),"异步筛选仅列出过期试听");
   boardRule30=new(){Name="需要整理",Preset="fault"};BoardPage(null,null);
   night=false;Paint();OpenDossier(c);UpdateLayout();
   Check(boardCts30==null,"进入档案后不会显示上次磁盘检查结果");
   Click("标记交付锁");delay.Stop();Check(c.DeliveryLocked,"交付标记");
   Click("已锁定交付");delay.Stop();
   await Capture("作品档案");
   var taskInput=Controls<TextBox>(BoardRoot).First(x=>x.ToolTip as string=="输入任务，回车添加");
   taskInput.Text="发给导演复核";Click("＋ 添加任务");delay.Stop();
   Check(c.ProjectTasks.Last().Name=="发给导演复核","由档案添加任务");
   UpdateLayout();
   var check=Controls<CheckBox>(BoardRoot).Last();
   check.IsChecked=true;check.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));delay.Stop();
   Check(c.ProjectTasks.Last().Done&&c.Progress30==.75,"勾选任务会更新卡片进度");
   var saved=JsonSerializer.Deserialize<ShelfData>(JsonSerializer.Serialize(data));
   Check(saved.Items[5].ParentVersionId==b.ProjectId&&saved.Items[5].Dossier.Key=="D 大调"&&saved.Items[5].ProjectTasks.Count==4&&
     saved.SmartFolders[0].Keyword=="导演","索引重读保留任务、档案、规则与版本 ID");
   Check(File.ReadAllBytes(c.FileName).SequenceEqual(original),"原始工程字节保持不变");
   Width=940;Height=640;boardRule30=new(){Name="全部工程"};BoardPage(null,null);await Capture("看板小窗");
   Check(boardLists30.All(v=>v.ActualWidth>100&&v.ActualHeight>180)&&lanes30.ActualWidth<=BoardRoot.ActualWidth+1,"最小窗口完整显示五列并独立滚动");
   File.WriteAllLines(Path.Combine(root,"projects30.log"),passed.Append("SUITE COMPLETE"));
  }finally{
   EndBoardWork30();delay.Stop();data=prior;selected=priorItem;boardRule30=previousRule;boardSearch30=previousTerm;
   Width=width;Height=height;night=dark;Paint();UpdateMotion();modified=dirty;if(pending)delay.Start();
   HomePage(null,null);
  }
 }
}
#endif
