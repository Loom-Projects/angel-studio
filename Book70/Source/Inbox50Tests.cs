#if DEBUG
// 4.6 隔离回归。只在 QA 下新建带随机标识的小型模拟库；全程不枚举其他位置、不调用播放器和 REAPER。
// 回退测试只操作本轮合成、无音乐的 WAV/RPP。调试版截图及测试结果由统一入口收集。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Text;
using NAudio.Wave;
namespace Angel;
public partial class Study {
 async Task TestInbox50(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-",StringComparison.OrdinalIgnoreCase))throw new IOException("搬家回归只能在隔离测试目录运行。");
  var before=data;var file=library;var stamp=lastIndex30;bool dirty=modified,pending=delay.IsEnabled,dark=night;double width=Width,height=Height;
  var selectedBefore=selected;
  var area=Directory.CreateDirectory(Path.Combine(root,"InboxTests",Guid.NewGuid().ToString("N"))).FullName;
  string dir=Directory.CreateDirectory(Path.Combine(area,"纸灯与风")).FullName;
  string target=Directory.CreateDirectory(Path.Combine(area,"目标盘")).FullName;
  string Media(string name){
   var path=Path.Combine(dir,name);Directory.CreateDirectory(Path.GetDirectoryName(path));
   using var wav=new WaveFileWriter(path,new WaveFormat(48000,16,2));wav.Write(new byte[192000],0,192000);return path;
  }
  TrackFile Project(int version,string wave){
   var path=Path.Combine(dir,$"纸灯弦乐 v{version}.rpp");
   // 故意使用 LF、BOM、重复引用和包含相同文件名的备注，防止隐性重排或全局字符串替换。
   string item="  <ITEM\n   POSITION 0\n   LENGTH 1\n   <SOURCE WAVE\n    FILE \""+wave+"\" 0 0\n   >\n  >\n";
   string extra=version==1?"":" <TRACK\n  NAME \"木管\"\n  <FXCHAIN\n   <VST \"VST: Mock Reverb\" mock.dll 0\n   >\n  >\n"+
    "  <ITEM\n   POSITION 2\n   LENGTH 1\n   <SOURCE MIDI\n    E 0 b0 01 30\n   >\n  >\n >\n";
   File.WriteAllText(path,"<REAPER_PROJECT 0.1\n <TRACK\n  NAME \"保留 "+wave+"\"\n"+item+item+" >\n"+extra+">",new UTF8Encoding(true));
   var x=new TrackFile{FileName=path,ProjectId=Guid.NewGuid().ToString("N")};x.Refresh();data.Items.Add(x);return x;
  }
  async Task Finish(){
   for(int n=0;n<350&&copyJob!=null;n++)await Task.Delay(30);
   if(copyJob!=null||Sheet.IsVisible)throw new Exception("收件箱回归任务未完成　"+SheetTitle.Text+" "+SheetSummary.Text);
  }
  static IEnumerable<Button> Buttons(DependencyObject at){
   for(int n=0;n<VisualTreeHelper.GetChildrenCount(at);n++){
    var child=VisualTreeHelper.GetChild(at,n);if(child is Button b)yield return b;
    foreach(var item in Buttons(child))yield return item;
   }
  }
  void Click(string key){
   UpdateLayout();var b=Buttons(BoardRoot).First(x=>x.IsVisible&&(x.Content as string==key||
    x.Content is StackPanel panel&&panel.Children.OfType<TextBlock>().Any(t=>t.Text.StartsWith(key))));
   b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  }
  async Task Capture(string name){await Task.Delay(285);UpdateLayout();Shot("50-"+name);}
  async Task<bool> Refused(Func<Task> call){
   try{await call();return false;}catch(Exception e)when(e is IOException or OperationCanceledException or InvalidDataException){return true;}
  }
  try{
   delay.Stop();modified=false;selected=null;library=Path.Combine(area,"Library","projects.json");lastIndex30=default;
   data=new ShelfData{Motion="静止",Theme="night"};Width=1220;Height=810;night=true;Paint();UpdateMotion();
   string a=Media("室内底噪.wav"),b=Media("共享素材.wav");
   var first=Project(1,Path.GetFileName(a));var second=Project(2,Path.GetFileName(b));first.Group="已有分类";
   string[] files=[Media(@"Exports\纸灯弦乐 v2 初混.wav"),Media(@"Exports\纸灯弦乐 v2 修订.wav"),
    Media(@"Exports\纸灯弦乐 v2 master.wav"),Media(@"Exports\纸灯弦乐 v2 伴奏.wav"),
    Media(@"Stems\鼓组.wav"),Media(@"参考\节奏.wav")];
   Media(@"录音池\未引用现场.wav");
   var original=new[]{a,b,first.FileName,second.FileName}.Concat(files).ToDictionary(p=>p,p=>Fingerprint30(p,default));
   NormalizeVersions30();NormalizeInbox50(data);var initial=await Task.Run(()=>Discover50(CopyData30(data),default));
   var rows=initial.Rows;
   ok(initial.Read==2&&initial.Problems.Count==0&&rows.Count==8,"收件箱只扫描工程与约定导出目录，跳过已有素材");
   var school=CopyData30(data);school.Items[1].Group=first.Group;
   ok(!RuleOffers50(school).Any(),"同一作品多版本不重复计入规则样本");
   school.Items.Add(new TrackFile{FileName=Path.Combine(dir,"另一部作品.rpp"),Group=first.Group});
   ok(RuleOffers50(school).Single().Count==2&&school.InboxRules50.Count==0,"从同目录作品归纳新规则并等待确认");
   school.Items[2].Group="不同分类";ok(!RuleOffers50(school).Any(),"混合目录不推荐统一分类");
   ok(rows.Single(r=>r.Kind=="分组").Track.ProjectId==second.ProjectId,"保留既有分组");
   ok(InboxKinds50.Skip(3).Take(6).All(k=>rows.Count(r=>r.Kind==k)==1),"识别初混、修订、母带候选、伴奏、分轨和参考");
   var version=rows.Single(r=>r.Parent!=null);
   ok(version.Parent.ProjectId==first.ProjectId&&version.Details.Contains("木管")&&version.Details.Contains("MIDI 事件 0 → 1")&&
    version.Details.Contains("片段 2 → 3")&&version.Details.Contains("Mock Reverb"),"按版本号推断上游并展示轨道、片段、插件和 MIDI 差异");
   data.InboxSkips50.Add(version.Skip);
   var skipped=await Task.Run(()=>Discover50(CopyData30(data),default));
   ok(skipped.Rows.Count==7&&skipped.Rows.All(r=>r.Parent==null),"忽略特定证据后不重复推荐");
   data.InboxSkips50.Clear();
   Learn50(data,dir,"","影视配乐");Learn50(data,"","纸灯","动画短片");
   ok(RuleFor50(data,second).Group=="动画短片","本地规则按明确学习顺序优先");
   data.InboxRules50[0].Active=false;ok(RuleFor50(data,second).Group=="影视配乐","可停用学习规则");
   Inbox50();await Finish();await Capture("待整理收件箱");
   // 7.0 默认收起含多个导出的作品组。先通过实际按钮展开，再沿用原来的逐条确认与回退断言。
   var closed=Buttons(BoardRoot).Single(b=>b.Content is string s&&s.StartsWith("▸   ")&&s.Contains(second.Title));
   closed.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));UpdateLayout();
   ok(Buttons(BoardRoot).Any(b=>b.Content is string s&&s.StartsWith("▾   ")&&s.Contains(second.Title)),"展开作品组后可阅读版本与音频候选");
   Click("版本树");await Capture("版本结构差异");
   Click("忽略");ok(Sheet.IsVisible&&data.InboxSkips50.Count==0,"逐条忽略等待显式确认");
   ConfirmSheet(null,null);ok(data.InboxSkips50.Count==1,"单条忽略写入书房");
   Click("规则与忽略");await Capture("本地整理规则");
   Click("全部恢复");Click("重新扫描");await Finish();
   ok(data.InboxSkips50.Count==0,"恢复后重扫建议");
   var back=ReturnInbox50();BoardPage(null,null);back();await Task.Delay(100);UpdateLayout();
   ok(Buttons(BoardRoot).Any(t=>t.Content as string=="规则与忽略"),"返回收件箱恢复当前候选");
   var learned=await Task.Run(()=>Discover50(CopyData30(data),default));
   Click("全选筛选结果");Click("采用选中 8");await Capture("批量采用确认");
   DismissSheet(null,null);
   ok(second.Group==""&&string.IsNullOrEmpty(second.ParentVersionId)&&data.Items.All(i=>i.Prints.Count==0),"取消批量采用保持索引");
   Click("采用选中 8");ConfirmSheet(null,null);await Finish();
   ok(learned.Rows.All(r=>StillValid50(r,default))&&data.Items.Sum(t=>t.ExportTypes50.Count)==4,"逐项复核并批量采用建议");
   ok(second.Group=="影视配乐"&&first.Group=="已有分类"&&second.ParentVersionId==first.ProjectId,"规则与版本只写空字段");
   ok(data.Items.Sum(x=>x.Prints.Count)==4&&data.Items.Sum(x=>x.Stems50.Count)==1&&data.Items.Sum(x=>x.References50.Count)==1&&
    data.AudioShelf50.Any(r=>r.Group=="参考曲")&&data.Items.All(x=>string.IsNullOrEmpty(x.Approved)),"音频角色分离且不擅自定稿");
   ok(Accept50(data,learned.Rows)==0,"重复采用不新增重复关联");
   var after=await Task.Run(()=>Discover50(CopyData30(data),default));ok(after.Rows.Count==0,"再次扫描已采用条目清空");
   var clone=CopyData30(data);MapInbox50(clone,path=>Path.Combine(area,"定位",Path.GetFileName(path)));
   ok(InboxAssets50(clone).All(p=>p.Contains("定位"))&&clone.Items.SelectMany(t=>t.ExportTypes50.Keys).All(p=>p.Contains("定位")),"迁移重映射分轨、参考和类别");
   TrackFile[] projects=[first,second];
   MovePage50();var desk=(MoveDesk50)BoardRoot.Children.OfType<DockPanel>().Single().Tag;
   desk.SelectFixture(projects,target);await desk.Preview();await Finish();await Capture("工程搬家预览");
   Click("核对并创建副本");DismissSheet(null,null);
   ok(!Directory.EnumerateFileSystemEntries(target).Any()&&data.Moves50.Count==0,"预览及取消确认不创建目录或搬家记录");
   var plan=await Task.Run(()=>PlanMove50(projects,target,false,default));
   ok(plan.Assets.Count==2&&plan.Unique.Count==1&&plan.Raw-plan.Bytes==new FileInfo(a).Length&&plan.Refs==4,"共用媒体内容去重与空间估算");
   var extras=await Task.Run(()=>PlanMove50(projects,target,true,default));
   ok(extras.Assets.Count==8&&extras.Unique.Count==1,"可选收集导出、分轨与参考文件");
   ok(await Refused(()=>PlanMove50(projects,dir,false,default)),"拒绝在工程目录内部生成副本");
   ok(await Refused(()=>CopyMove50(plan,new CancellationToken(true)))&&!Directory.EnumerateFileSystemEntries(target).Any(),"用户取消后不发布成品");
   // 在隔离目标上经正式按钮提交，覆盖从确认、后台复制、完整复核到登记索引的整条路径。
   Click("核对并创建副本");ConfirmSheet(null,null);
   for(int n=0;n<350&&copyJob!=null;n++)await Task.Delay(30);
   ok(copyJob==null&&SheetTitle.Text=="副本与媒体引用已核对"&&data.Moves50.Count==1,"手动确认后经实际按钮新建副本并保存记录");
   DismissSheet(null,null);
   var rec=data.Moves50.Single();
   string copy=MoveFolder50(target,rec.Id);var file1=Path.Combine(copy,plan.Projects[0].File.Target);
   var result=await Scan(file1,default);string text=File.ReadAllText(file1);
   ok(result.Ok&&result.References.Count==2&&result.Files.All(p=>Within(copy,p))&&text.Contains("保留 室内底噪.wav")&&
    text.Contains("\" 0 0")&&!text.Contains('\r')&&File.ReadAllBytes(file1).Take(3).SequenceEqual(Encoding.UTF8.GetPreamble()),"只修正副本路径，保留备注、后缀、BOM 与换行");
   await CheckMove50(rec,false,default);ok(File.Exists(Path.Combine(copy,Manifest50)),"完整清单与引用复核");
   night=false;Paint();Width=960;Height=660;desk.History();await Capture("搬家复核与回退");
   await CheckMove50(rec,true,default);rec.Parked=true;
   ok(!Directory.Exists(copy)&&Directory.Exists(MoveFolder50(target,rec.Id,true)),"撤回只改隔离副本目录名");
   await CheckMove50(rec,true,default);rec.Parked=false;ok(File.Exists(file1),"撤回后可完整恢复");
   var foreign=Path.Combine(copy,"额外说明.txt");File.WriteAllText(foreign,"测试保留内容");
   ok(await Refused(()=>CheckMove50(rec,true,default))&&File.Exists(foreign),"新增未登记文件阻止整批改名");
   File.Move(foreign,Path.Combine(area,"额外说明.txt"));
   var manifest=Path.Combine(copy,Manifest50);var pristine=File.ReadAllBytes(manifest);
   File.AppendAllText(manifest," ");
   ok(await Refused(()=>CheckMove50(rec,true,default))&&File.Exists(manifest),"清单变更拒绝自动回退");
   File.WriteAllBytes(manifest,pristine);
   File.AppendAllText(file1,"changed");
   ok(await Refused(()=>CheckMove50(rec,true,default))&&File.Exists(file1),"副本被修改后拒绝自动撤回");
   // 系统只在另建的测试文件上模拟变动，原始两份工程仍用于最后的摘要断言。
   var changed=Project(3,Path.GetFileName(a));var stale=await PlanMove50([changed],target,false,default);
   File.AppendAllText(changed.FileName,"\n");
   ok(await Refused(()=>CopyMove50(stale,default))&&!Directory.Exists(MoveFolder50(target,stale.Id))&&
    !Directory.EnumerateDirectories(target,".angel-restore-*").Any(),"预览后源版本变化终止并清理本轮暂存");
   var missing=Project(4,"离线.wav");ok(await Refused(()=>PlanMove50([missing],target,false,default)),"缺失媒体阻止不完整搬家");
   var tempAudio=Media("预览后修改.wav");var fourth=Project(5,Path.GetFileName(tempAudio));
   var changedMedia=await PlanMove50([fourth],target,false,default);
   File.AppendAllText(tempAudio,"变化");
   ok(await Refused(()=>CopyMove50(changedMedia,default))&&!Directory.Exists(MoveFolder50(target,changedMedia.Id)),"素材预览后变化阻止提交");
   Save();ok(Write()&&ReadData30(library).Moves50.Single().Digest==rec.Digest,"搬家历史随索引保存与读取");
   ok(original.All(pair=>Fingerprint30(pair.Key,default)==pair.Value),"原工程、媒体及导出文件散列全部不变");
  }finally{
   delay.Stop();data=before;selected=selectedBefore;library=file;lastIndex30=stamp;modified=dirty;
   Width=width;Height=height;night=dark;Paint();UpdateMotion();HomePage(null,null);if(pending)delay.Start();
  }
 }
}
#endif
