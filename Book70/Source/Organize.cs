using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Diagnostics;
using Microsoft.Win32;
namespace Angel;
public partial class Study {
 sealed class Job {
  public TrackFile Item;
  public Report Result;
  public string Suggest="",Why="",Backup="";
  public bool Protected;
  public bool Marked {get;set;}
  public bool Offline=>Item.Modified==default;
  public bool Fault=>Offline||Result!=null&&(!Result.Ok||Result.Missing+Result.Problems.Count+Result.Remote>0||Attachments.Count>0);
  public List<string> Attachments=new();
  public string Title=>Item.Title;
  public string FileName=>Item.FileName;
  public Brush Thumb=>Item.Jacket;
  public string ClassName=>Suggest==""?"待判断":Suggest;
  public string Badge=>Offline?"工程离线":Result==null?"检查中":!Result.Ok?"格式异常":Result.Missing>0?$"缺 {Result.Missing} 项":Result.Problems.Count>0?"媒体异常":Result.Remote>0?"未核实":Attachments.Count>0?"关联失效":Result.External>0?"外部媒体":"正常";
  public bool ExternalOnly=>Result?.External>0&&!Fault;
  public string Line=>(Item.Group!=""?Item.Group:Suggest!=""?"建议 · "+Suggest:"未分组")+"    /    "+(Result?.Ok==true?Result.Tracks+" 轨   "+TimeText(Result.End):Item.DateLabel);
 }
 static readonly (string Label,string Regex)[] rules={
  ("游戏音效",@"游戏|音效|拟音|脚步|武器|爆炸|(?<![a-z])(sfx|foley|wwise|fmod|game|footsteps?)(?![a-z])"),
  ("影视配乐",@"影视|电影|对白|预告片|镜头|场次|(?<![a-z])(film|score|cue|ost|trailer)(?![a-z])"),
  ("视频配乐",@"视频|口播|短片|宣传片|广告|vlog|video|podcast"),
  ("流行／术曲",@"术曲|流行|歌声|调声|人声|主唱|和声录音|翻唱|vocal|synth.?v|utau|v家|初音|(?<![a-z])pop(?![a-z])"),
  ("管弦",@"管弦|弦乐|铜管|木管|交响|小提琴|大提琴|乐团|orchestr|violin|cello|strings|spitfire"),
  ("电子",@"电子|音色设计|合成器|速核|电音|合成音色|采样设计|synth|serum|dubstep|techno|artcore|neuro.?funk|garage|drum.?and.?bass|(?<![a-z])(dnb|edm|d&b|house|trance|breakcore)(?![a-z])"),
  ("练习与教学",@"练习|作业|教材|课程|教学|和弦|钢琴片段|扒带|lesson|practice|study piece"),
  ("合作项目",@"合作|委托|collab|commission"),
  ("混音与母带",@"混音|母带|mastering|mixdown|remix")
 };
 static IEnumerable<string> Labels(string text)=>text.Split([' ',',','，','、',';','；','#','\t','\r','\n'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase);
 void SuggestFor(Job j){
  var x=j.Item;var r=j.Result;
  j.Suggest="";j.Why="线索不足，可手动分组或添加标签。";
  foreach(var hint in new[]{(x.Space,"已指定启动配置"),(r?.ProfileId,"工程保存的工作空间"),(x.Suggested,"最近使用的工作空间")}){
   var p=profiles.FirstOrDefault(v=>v.id==hint.Item1);
   if(p!=null){j.Suggest=p.name;j.Why=hint.Item2+" · "+p.name;return;}
  }
  foreach(var (text,source) in new[]{(x.Tags,"标签"),(x.Title,"工程名"),(Path.GetFileName(x.Dir),"所在目录"),(x.Note,"备注"),(string.Join(" ",r?.TracksNamed??new()),"轨道名"),(Path.GetFileName(Path.GetDirectoryName(x.Dir))??"","上级目录")}){
   foreach(var rule in rules){
    var m=Regex.Match(text,rule.Regex,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    if(m.Success){j.Suggest=rule.Label;j.Why=source+"含「"+m.Value+"」";return;}
   }
  }
  if(r?.Files.Any(f=>Regex.IsMatch(f,@"(?i)\.(mov|mp4|mkv|avi|webm|mxf)$"))==true){j.Suggest="视频配乐";j.Why="工程引用了视频文件";return;}
  if(r?.Ok==true&&r.Items>0&&r.Midi>0&&r.Files.Count==0){j.Suggest="MIDI 草稿";j.Why="有 MIDI 源，未发现文件型媒体";}
 }
 static IEnumerable<string> Findings(Job j){
  var r=j.Result;
  if(j.Offline){yield return "原工程不在线，可在工程库重新定位。";yield break;}
  if(r==null)yield break;
  if(!r.Ok){yield return r.Error;yield break;}
  if(r.Missing>0)yield return $"{r.Missing} 项本地素材未找到";
  if(r.Problems.Count>0)yield return $"{r.Problems.Count} 项异常或需手动处理";
  if(r.Remote>0)yield return $"{r.Remote} 项网络或未解析路径未检查";
  if(j.Attachments.Count>0)yield return $"{j.Attachments.Count} 个封面或试听引用失效";
  if(r.External>0)yield return $"{r.External} 项在工程目录外，迁移时需一并收集";
  if(r.Plugins>0)yield return $"{r.Plugins} 个效果或乐器实例，需自行核对插件和音色库";
  if(!j.Fault&&r.External==0)yield return "已检查的本地引用正常";
 }
 static string PathReport(Job j){
  var r=j.Result;
  var list=new List<string>{j.FileName,"",string.Join("　",Findings(j))};
  void Section(string label,IEnumerable<string> paths){if(paths?.Any()==true){list.Add("\n"+label);list.AddRange(paths);}}
  Section("缺失媒体",r?.Lost);Section("异常项目",r?.Problems);Section("未检查",r?.Other);
  Section("失效的试听或封面",j.Attachments);Section("工程目录外的引用",r?.Outside);Section("全部本地媒体",r?.Files);
  return string.Join(Environment.NewLine,list);
 }
 List<Job> jobs=new();
 Job chosen=>Jobs.SelectedItem as Job;
 List<Job> visibleJobs=new();
 CancellationTokenSource checkJob;
 int segment;
 string smartFilter="",issueFilter="";
 bool updatingJob;
 static readonly string[] segments={"全部工程","尚未分组","需要检查","待备份"};
 static readonly string[] filters={"工程离线","格式异常","缺失媒体","异常媒体","关联失效","未核实","外部媒体","仅 MIDI","90 天未改","检查正常"};
 static Visibility Vis(bool v)=>v?Visibility.Visible:Visibility.Collapsed;
 void OrganizerPage(object s,RoutedEventArgs e)=>EnterJobs(null);
 void FocusJob(object s,RoutedEventArgs e)=>EnterJobs(selected);
 void EnterJobs(TrackFile focus){
  ShowPage(Organizer,Tidy,"reading");segment=0;smartFilter=issueFilter="";FindJobs.Clear();
  jobs=data.Items.Select(x=>new Job{Item=x}).OrderByDescending(j=>j.Item.Pinned).ThenByDescending(j=>j.Item.Modified).ToList();
  foreach(var j in jobs)SuggestFor(j);
  SetProtection();DrawJobs(focus);_=CheckJobs(jobs);
 }
 void SetProtection(){
  var dict=data.SavedCopies.Where(c=>!c.Native&&c.Failure==""&&c.Checked!=default&&File.Exists(c.PathName)).ToLookup(c=>c.Origin,StringComparer.OrdinalIgnoreCase);
  foreach(var j in jobs){
   var copies=dict[j.FileName];var last=copies.OrderByDescending(c=>c.Created).FirstOrDefault();
   j.Protected=last!=null&&(j.Offline||copies.Any(c=>c.SourceUtc==j.Item.Modified.ToUniversalTime()));
   j.Backup=last==null?"尚无书房副本":j.Protected?copies.Count()+" 份书房副本":"工程已变更，待备份";
  }
 }
 async Task CheckJobs(IEnumerable<Job> which){
  checkJob?.Cancel();checkJob=new();var ct=checkJob.Token;var batch=which.ToArray();
  Rescan.Content="停止检查";LookupAll.IsEnabled=false;CheckOne.IsEnabled=false;ReportButton.IsEnabled=false;
  Say("只读检查工程与媒体路径   ·   不加载插件，不修改 RPP");
  try{
   int done=0;
   foreach(var j in batch){
    ct.ThrowIfCancellationRequested();
    CheckStamp.Text=$"检查中   {done+1} / {batch.Length}";
    j.Item.Refresh();
    var r=j.Offline?new Report{Error="工程离线"}:await Scan(j.FileName,ct);
    ct.ThrowIfCancellationRequested();
    j.Result=r;j.Attachments.Clear();
    foreach(string path in new[]{j.Item.Audio,j.Item.Cover})if(path!=""&&path!="!"&&!File.Exists(path))j.Attachments.Add(path);
    SuggestFor(j);done++;
    if(done%10==0&&batch.Length<80||done%100==0)DrawJobs();
    if(done%20==0)await Task.Yield();
   }
   CheckStamp.Text="检查于 "+DateTime.Now.ToString("HH:mm")+"   ·   本机";
    var missing40=batch.FirstOrDefault(j=>j.Result?.Missing>0);
    if(missing40!=null)Moment40("missing",missing40.Item.Title);
  }catch(OperationCanceledException){}catch(Exception ex){Say("检查中断 · "+ex.Message);}
  finally{
   if(checkJob?.Token==ct){
    checkJob=null;Rescan.Content=jobs.Any(j=>j.Result==null)?"继续检查":"重新检查";
    if(ct.IsCancellationRequested)CheckStamp.Text="已暂停";
    LookupAll.IsEnabled=CheckOne.IsEnabled=ReportButton.IsEnabled=true;SetProtection();
    if(activePage==Organizer){DrawJobs();if(findOnLoad&&!ct.IsCancellationRequested){findOnLoad=false;OpenFinder(jobs);}}
   }
  }
 }
 void CheckAll(object s,RoutedEventArgs e){if(checkJob!=null){checkJob.Cancel();return;}_=CheckJobs(jobs);}
 void CheckCurrent(object s,RoutedEventArgs e){if(chosen!=null)_=CheckJobs([chosen]);}
 static bool Segment(Job j,int i)=>i switch{1=>j.Item.Group=="",2=>j.Fault,3=>!j.Protected,_=>true};
 static bool TestIssue(Job j,string kind)=>kind switch{
  "缺失媒体"=>j.Result?.Missing>0,"外部媒体"=>j.Result?.External>0,"异常媒体"=>j.Result?.Problems.Count>0,
  "关联失效"=>j.Attachments.Count>0,"未核实"=>j.Result?.Remote>0,
  "仅 MIDI"=>j.Result?.Midi>0&&j.Result.Files.Count==0,
  "90 天未改"=>!j.Offline&&j.Item.Modified<DateTime.Now.AddDays(-90),
  "检查正常"=>j.Badge=="正常",""=>true,_=>j.Badge==kind
 };
 void DrawJobs(TrackFile focus=null){
  if(activePage!=Organizer)return;
  var keep=focus??chosen?.Item;var q=FindJobs.Text.Trim();
  Smart.Content=smartFilter==""?"智能分类   ▾":smartFilter+"  ▾";Smart.MaxWidth=148;
  Issues.Content=issueFilter==""?"检查结果   ▾":issueFilter+"  ▾";
  JobHint.Visibility=Vis(q=="");Stats.Children.Clear();
  string[] glyphs={"\uE8F1","\uE8EC","\uE9D9","\uE896"};
  for(int i=0;i<segments.Length;i++){
   int idx=i;int total=jobs.Count(j=>Segment(j,idx));
   var b=new Button{HorizontalContentAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(5,0,5,0),Padding=new Thickness(15,12,15,11)};
   b.SetResourceReference(BackgroundProperty,segment==i?"selected":"panel");
   var panel=new StackPanel();
   var top=new DockPanel();var icon=new TextBlock{Text=glyphs[i],FontSize=16,FontFamily=new FontFamily("Segoe MDL2 Assets")};
   icon.SetResourceReference(ForegroundProperty,segment==i?"coral":"sub");DockPanel.SetDock(icon,Dock.Right);top.Children.Add(icon);
   top.Children.Add(new TextBlock{Text=segments[i],FontSize=13});panel.Children.Add(top);
   var value=new TextBlock{Text=total.ToString(),FontFamily=new FontFamily("Segoe UI"),FontWeight=FontWeights.DemiBold,FontSize=26,Margin=new Thickness(0,2,0,0)};
   if(segment==i||i==2&&total>0)value.SetResourceReference(ForegroundProperty,"coral");
   panel.Children.Add(value);b.Content=panel;b.Click+=(_,_)=>{segment=idx;smartFilter=issueFilter="";FindJobs.Clear();DrawJobs();};Stats.Children.Add(b);
  }
  visibleJobs=jobs.Where(j=>Segment(j,segment)&&TestIssue(j,issueFilter)&&(smartFilter==""||smartFilter==j.ClassName||smartFilter.StartsWith("#")&&Labels(j.Item.Tags).Contains(smartFilter[1..],StringComparer.OrdinalIgnoreCase))&&
   (q==""||string.Join(" ",j.FileName,j.Item.Tags,j.Item.Group,j.Item.Status,j.Item.Note,j.Suggest,string.Join(" ",j.Result?.TracksNamed??new())).Contains(q,StringComparison.OrdinalIgnoreCase))).ToList();
  Jobs.ItemsSource=visibleJobs;Jobs.SelectedItem=visibleJobs.FirstOrDefault(j=>j.Item==keep)??visibleJobs.FirstOrDefault();
  if(Jobs.SelectedItem!=null){JobChanged(null,null);Jobs.ScrollIntoView(Jobs.SelectedItem);}
  NoJobs.Visibility=Vis(visibleJobs.Count==0);JobPaper.Visibility=Vis(visibleJobs.Count>0);
  ShowPick();Count.Text=visibleJobs.Count+" / "+jobs.Count+" 个工程";
 }
 void JobSearch(object s,TextChangedEventArgs e)=>DrawJobs();
 void ResetJobs(object s,RoutedEventArgs e){segment=0;smartFilter=issueFilter="";FindJobs.Clear();DrawJobs();}
 void SmartMenu(object s,RoutedEventArgs e)=>Menu(Smart,new[]{"全部分类"}.Concat(jobs.Select(j=>j.ClassName).Distinct().Order()).Concat(jobs.SelectMany(j=>Labels(j.Item.Tags)).Distinct(StringComparer.OrdinalIgnoreCase).Order().Select(t=>"#"+t)),v=>{smartFilter=v=="全部分类"?"":v;DrawJobs();});
 void IssueMenu(object s,RoutedEventArgs e)=>Menu(Issues,new[]{"全部结果"}.Concat(filters),v=>{issueFilter=v=="全部结果"?"":v;DrawJobs();});
 void JobChanged(object s,SelectionChangedEventArgs e){
  if(chosen is not Job j)return;
  updatingJob=true;var r=j.Result;
  JobName.Text=j.Title;JobName.ToolTip=j.FileName;if(JobTags.Text!=j.Item.Tags)JobTags.Text=j.Item.Tags;
  Suggestion.Text="建议分组   "+j.ClassName;
  UseGroup.Visibility=Vis(j.Suggest!=""&&j.Item.Group=="");
  Reason.Text=j.Why+(j.Item.Group!=""?"　·　当前分组 "+j.Item.Group:"");
  CopyState.Text=j.Backup;
  Condition.Text=r?.Ok==true?$"{r.Tracks} 轨   ·   {r.Files.Count} 项媒体   ·   {Bytes(r.ProjectSize+r.MediaSize)}":j.Offline?"工程离线":r==null?"尚未检查":"无法解析";
  Diagnostics.Text=string.Join("\n",Findings(j));
  FindOne.Visibility=Vis(r?.Ok==true&&r.Missing>0);RepairPack.Visibility=Vis(r?.Ok==true&&r.Missing>0&&r.Remote+r.Problems.Count==0);
  FullReport.Visibility=Vis(r!=null);JobScroll.ScrollToHome();updatingJob=false;ShowPick();
 }
 void TagsChanged(object s,TextChangedEventArgs e){if(!updatingJob&&chosen is Job j){j.Item.Tags=JobTags.Text;SuggestFor(j);Suggestion.Text="建议分组   "+j.ClassName;Reason.Text=j.Why;UseGroup.Visibility=Vis(j.Suggest!=""&&j.Item.Group=="");Save();}}
 void ShowProblems(object s,RoutedEventArgs e){if(chosen is Job j)Dialog(j.Title,"仅核对工程内明确写出的本地来源。可选中以下文字复制。",PathReport(j));}
 void JobLibrary(object s,RoutedEventArgs e){if(chosen is Job j){ResetView();RefreshList(j.Item);Category.Focus();}}
 void JobDetails(object s,RoutedEventArgs e){if(chosen is Job j)GoTo(j.Item);}
 void JobBackups(object s,RoutedEventArgs e){if(chosen is Job j)EnterVault(j.FileName);}
 void Locate(string file){
  try{
   if(File.Exists(file))Process.Start(new ProcessStartInfo("explorer.exe"){Arguments="/select,\""+file+"\""});
   else if(Directory.Exists(Path.GetDirectoryName(file)))Process.Start(new ProcessStartInfo("explorer.exe"){ArgumentList={Path.GetDirectoryName(file)}});
   else Say("目录不可用，请核对磁盘连接。");
  }catch(Exception ex){Say(ex.Message);}
 }
 void ShowJobFile(object s,RoutedEventArgs e){if(chosen!=null)Locate(chosen.FileName);}
 List<Job> PickedJobs(){
  var marked=visibleJobs.Where(j=>j.Marked).ToList();
  if(marked.Count==0&&chosen!=null)marked.Add(chosen);
  return marked;
 }
 void ShowPick(){
  int n=visibleJobs.Count(j=>j.Marked);
  Picked.Text=n==0?chosen==null?"未选中工程":"当前   ·   "+chosen.Title:$"已勾选   {n} 个工程";
  PickAll.Content=n>0&&n==visibleJobs.Count?"取消全选":"全选结果";
  BatchButton.IsEnabled=PackButton.IsEnabled=SnapshotButton.IsEnabled=n>0||chosen!=null;
  PickAll.IsEnabled=visibleJobs.Count>0;
 }
 void PickJob(object s,RoutedEventArgs e){if(s is CheckBox c&&c.DataContext is Job j){j.Marked=c.IsChecked==true;Jobs.SelectedItem=j;}ShowPick();}
 void SelectJobs(object s,RoutedEventArgs e){
  bool mark=visibleJobs.Any(j=>!j.Marked);
  foreach(var j in visibleJobs)j.Marked=mark;
  Jobs.Items.Refresh();ShowPick();
 }
 record BatchChange(TrackFile Item,string Field,string Before,string After);
 List<BatchChange> rollback=new();
 static string GetField(TrackFile x,string field)=>field switch{"标签"=>x.Tags,"进度"=>x.Status,_=>x.Group};
 static void SetField(TrackFile x,string field,string val){if(field=="标签")x.Tags=val;else if(field=="进度")x.Status=val;else x.Group=val;}
 void Batch(List<Job> list,string field,string value=""){
  var changes=new List<BatchChange>();
  foreach(var j in list){
   var old=GetField(j.Item,field);
   string next=field switch{
    "采用建议"=>old!=""?old:j.Suggest,
    "标签"=>string.Join(" ",Labels(old+" "+value)),_=>value.Trim()
   };
   if(next==old||field=="标签"&&next.Length>240||field=="采用建议"&&next=="")continue;
   changes.Add(new(j.Item,field,old,next));SetField(j.Item,field,next);SuggestFor(j);
  }
  if(changes.Count==0){Say("没有可以更新的条目。");return;}
  rollback=changes;UndoGroup.Visibility=Visibility.Visible;
  foreach(var j in list)j.Marked=false;
  Save();DrawJobs();Say("已更新 "+changes.Count+" 个工程的书房记录。可撤销本次更改。");
 }
 void UndoBatch(object s,RoutedEventArgs e){
  int n=0;foreach(var c in rollback)if(GetField(c.Item,c.Field)==c.After){SetField(c.Item,c.Field,c.Before);n++;}
  rollback.Clear();foreach(var j in jobs)SuggestFor(j);
  UndoGroup.Visibility=Visibility.Collapsed;Save();DrawJobs();Say($"已撤销 {n} 项，保留之后手动修改的内容。");
 }
 void AdoptGroup(object s,RoutedEventArgs e){if(chosen!=null)Batch([chosen],"采用建议");}
 void ArrangeMenu(object s,RoutedEventArgs e){
  var list=PickedJobs();
  Menu(BatchButton,["采用建议分组","统一设置分组","追加标签","设置制作进度"],v=>{
   if(v.StartsWith("采用")){
    var eligible=list.Where(j=>j.Suggest!=""&&j.Item.Group=="").ToList();
    Dialog("采用智能分组",$"可更新 {eligible.Count} 个工程。保留已有分组，跳过线索不足的项目。",string.Join("\n",eligible.Select(j=>j.Title+"    →    "+j.Suggest)),eligible.Count>0?"采用分组":"",()=>Batch(eligible,"采用建议"));
   }else if(v.StartsWith("设置"))Menu(BatchButton,stages,val=>Batch(list,"进度",val));
   else{
    bool tag=v.StartsWith("追加");
    Dialog(v,$"应用至 {list.Count} 个工程。"+(tag?"用空格或逗号分隔，保留已有标签。":"会替换所选工程原有分组。"),string.Join("\n",list.Select(j=>j.Title)),"应用",()=>Batch(list,tag?"标签":"分组",SheetInput.Text),true);
    SheetInput.MaxLength=tag?140:42;
   }
  });
 }
 void ReportFile(object s,RoutedEventArgs e){
  var dlg=new SaveFileDialog{Filter="文本报告|*.txt",FileName="书房检查-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt",Title="导出当前筛选结果"};
  if(dlg.ShowDialog(this)!=true)return;
  try{
   using var f=new FileStream(dlg.FileName,FileMode.CreateNew,FileAccess.Write);
   using var w=new StreamWriter(f,new UTF8Encoding(true));
   w.WriteLine($"彼岸书房　工程检查　{DateTime.Now:g}　{visibleJobs.Count} 个工程");
   foreach(var j in visibleJobs)w.WriteLine($"\n\n◆ {j.Title}　{j.Badge}　{j.Backup}\n分组建议　{j.ClassName}　{j.Why}\n"+PathReport(j));
   Say("报告已保存 · "+dlg.FileName);
  }catch(Exception ex){Say(ex.Message);}
 }
}
