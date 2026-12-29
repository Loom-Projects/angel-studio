using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Diagnostics;
using Microsoft.Win32;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Angel;
public partial class Study {
 bool findOnLoad;
 CancellationTokenSource discovery;
 List<Loss> losses=new();
 Loss targetLoss=>LossList.SelectedItem as Loss;
 MatchFile highlight=>MatchesList.SelectedItem as MatchFile;
 bool savedScope;
 void SearchMissing(object s,RoutedEventArgs e)=>OpenFinder(jobs);
 void SearchOne(object s,RoutedEventArgs e){if(chosen!=null)OpenFinder([chosen]);}
 void OpenFinder(IEnumerable<Job> list){
  var missing=list.Where(j=>j.Result?.Ok==true&&j.Result.Missing>0&&!j.Offline).SelectMany(j=>MissingFor(j.Item,j.Result)).ToList();
  if(missing.Count==0){Dialog("查找缺失素材",checkJob!=null?"请等检查结束后再搜索。":"当前检查结果没有缺失的本地媒体。可重新检查或定位离线工程。");return;}
  bool reuse=savedScope&&missing.Count==losses.Count&&missing.All(m=>losses.Any(l=>l.Item==m.Item&&l.Old==m.Old&&m.Scan.Stamp==l.Scan.Stamp&&m.Scan.ProjectSize==l.Scan.ProjectSize));
  if(!reuse)losses=missing;
  ShowPage(Finder,Tidy,"reading");
  LossList.ItemsSource=losses;
  LossList.SelectedIndex=0;LossSelected(null,null);
  Say("候选需要逐项确认。点击试听只播放所选文件，不启动 REAPER。");
  if(!reuse)_=LocateMissing(LocalRoots(),true,false,true);
  else{SearchState.Text="沿用本次查找结果";SearchStatus.Text="再次搜索可更新候选。";Totals();}
 }
 void BackJobs(object s,RoutedEventArgs e)=>EnterJobs(targetLoss?.Item);
 void LeaveFinder(){
  if(discovery!=null){discovery.Cancel();savedScope=false;}
  StopListen();
 }
 void FindMode(object s,RoutedEventArgs e){
  if(discovery!=null){discovery.Cancel();FindAgain.Content="正在停止";return;}
  var roots=LocalRoots();
  Menu(FindAgain,new[]{"快速搜索全部盘","逐盘扫描全部盘"}.Concat(roots.Select(x=>"扫描 "+x)),choice=>{
   if(choice.StartsWith("扫描 "))_=LocateMissing([choice[3..]],false,true);
   else _=LocateMissing(roots,choice.StartsWith("快速"),false);
  });
 }
 void SearchFolder(object s,RoutedEventArgs e){
  var dlg=new OpenFolderDialog{Title="扫描本地文件夹，追加候选"};
  if(dlg.ShowDialog(this)!=true)return;
  try{
   if(!LocalPath(dlg.FolderName)||new DriveInfo(Path.GetPathRoot(dlg.FolderName)).DriveType==DriveType.Network)throw new IOException("请选择本地文件夹。");
   _=LocateMissing([dlg.FolderName],false,true);
  }catch(Exception ex){Say(ex.Message);}
 }
 void Totals(){
  ScanTally.Text=losses.Count+" 项缺失   ·   "+losses.Sum(l=>l.Options.Count)+" 个候选";
  Count.Text=losses.Select(l=>l.Item).Distinct().Count()+" 个工程";
 }
 void InsertCandidate(FoundMedia found){
  var l=found.Loss;var m=found.Match;
  if(!losses.Contains(l))return;
  int i=l.Options.FindIndex(c=>eq(c.FileName,m.FileName));
  if(i>=0){
   var old=l.Options[i];
   if(old.Stamp==m.Stamp&&old.Size==m.Size&&old.Problem==m.Problem)return;
   if(l.Pending==old)l.Pending=null;l.Options.RemoveAt(i);
  }
  l.Options.Add(m);l.Options=l.Options.OrderByDescending(x=>x.Allow).ThenByDescending(x=>x.Score).ThenBy(x=>x.FileName).ToList();
  l.Notify();
  if(l==targetLoss)RenderCandidates(highlight);
  Totals();
 }
 async Task LocateMissing(string[] roots,bool quick,bool append,bool recall=false){
  discovery?.Cancel();var current=new CancellationTokenSource();discovery=current;
  var ct=current.Token;
  StopListen();savedScope=false;FindAgain.Content="停止搜索";ChooseSearchDir.IsEnabled=false;
  if(!append)foreach(var l in losses){l.Options.Clear();l.Pending=null;l.Notify();}
  RenderCandidates(null);Totals();Pose("loop");
  var lookup=new MediaLookup(losses);
  var status=new Dictionary<string,SearchUpdate>();
  var locations=string.Join("   ",roots);
  SearchState.Text=quick?"正在查询本机索引…":"正在逐目录查找…";
  SearchStatus.Text=locations;SearchStatus.ToolTip=locations;
  void ReportProgress(SearchUpdate p){
   Dispatcher.BeginInvoke(new Action(()=>{
    if(discovery!=current||ct.IsCancellationRequested)return;
    status[p.Disk]=p;
    SearchStatus.Text=locations+$"   ·   {status.Values.Sum(v=>v.Files):N0} 个文件   ·   {status.Values.Count(v=>v.Done)} / {roots.Length} 个位置完成";
   }));
  }
  var results=new System.Collections.Concurrent.ConcurrentQueue<FoundMedia>();
  var refresh=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(220)};
  void Flush(){if(discovery==current&&activePage==Finder)while(results.TryDequeue(out var item))InsertCandidate(item);}
  refresh.Tick+=(_,_)=>Flush();refresh.Start();
  try{
   if(recall){
    var pending=losses.ToArray();
    var prior=await Task.Run(()=>RecallSearch(pending,ct));
    if(ct.IsCancellationRequested||discovery!=current)return;
    if(prior.Record!=null){
     foreach(var found in prior.Hits)InsertCandidate(found);
     SearchState.Text="上次搜索   ·   已复核候选文件";
     SearchStatus.Text=$"{prior.Record.When:MM.dd HH:mm}    {prior.Record.Scope}    ·    重新搜索可查找新文件";
     SearchStatus.ToolTip=SearchStatus.Text;
     savedScope=true;return;
    }
   }
   bool used=quick&&await lookup.Indexed(roots,results.Enqueue,ct);
   ct.ThrowIfCancellationRequested();
   if(!used){
    SearchState.Text=quick?"未获得完整索引，正在逐盘查找…":"正在逐目录查找…";
    await lookup.Walk(roots,results.Enqueue,ReportProgress,ct);
   }
   ct.ThrowIfCancellationRequested();
   if(discovery!=current||activePage!=Finder)return;
   Flush();savedScope=true;
   int exact=losses.Count(l=>l.Options.Any(c=>eq(c.Title,l.Name)&&c.Allow));
   SearchState.Text=used?"本机索引搜索完成":"目录扫描完成";
   SearchStatus.Text=locations+"    ·    "+exact+" 项有同名同格式候选"+(used?"    ·    可追加文件夹或逐盘扫描":$"    ·    跳过 {status.Values.Sum(v=>v.Skipped)} 个目录");
   SearchStatus.ToolTip=SearchStatus.Text;
   if(!append)RememberSearch(losses,locations);
  }catch(OperationCanceledException){
   if(discovery==current&&activePage==Finder){Flush();SearchState.Text="搜索已停止，结果可能不完整";savedScope=losses.Any(l=>l.Options.Count>0);}
  }catch(Exception ex){
   if(discovery==current&&activePage==Finder){SearchState.Text="查找中断";SearchStatus.Text=ex.Message;SearchStatus.ToolTip=ex.Message;}
  }finally{
   refresh.Stop();
   if(discovery==current){discovery=null;FindAgain.Content="重新搜索   ▾";ChooseSearchDir.IsEnabled=true;
    if(activePage==Finder){Pose(restPose);RenderCandidates(highlight);Totals();
     if(reviewOnLoad&&savedScope){reviewOnLoad=false;_=Dispatcher.BeginInvoke(new Action(DetectTopCandidates));}
    }
   }
   current.Dispose();
  }
 }
 void LossSelected(object s,SelectionChangedEventArgs e){
  StopListen();
  var l=targetLoss;if(l==null)return;
  TargetMedia.Text=l.Name;TargetMedia.ToolTip=l.Name;
  OldMedia.Text=l.Old;OldMedia.ToolTip=l.Old;
  Usage.Text=l.Info+"   ·   "+Path.GetExtension(l.Old).TrimStart('.').ToUpperInvariant();
  RenderCandidates(l.Pending);
 }
 void RenderCandidates(MatchFile previous){
  var l=targetLoss;if(l==null)return;
  MatchesList.ItemsSource=l.Options.ToArray();
  MatchesList.SelectedItem=l.Options.Contains(previous)?previous:l.Pending??l.Options.FirstOrDefault();
  NoMatches.Visibility=Vis(l.Options.Count==0);
  NoMatches.Text=discovery!=null?"正在查找候选…":"暂未找到。可扫描指定目录或手动选择。";
  CandidateSelected(null,null);
 }
 void CandidateSelected(object s,SelectionChangedEventArgs e){
  StopListen();
  var l=targetLoss;var c=highlight;if(l==null)return;
  LocateCandidate.IsEnabled=c!=null;PickCandidate.IsEnabled=discovery==null&&c?.Allow==true;
  DetectButton.IsEnabled=discovery==null&&c?.Allow==true&&IsAudio(c.FileName);
  PickCandidate.Content=c!=null&&l.Pending==c?"取消选用":"选用此文件";
  PendingMatch.Text=l.Pending==null?"未选用":"待确认   ·   "+l.Pending.Title;
  PendingMatch.ToolTip=l.Pending?.FileName;
  SamplePlayer.Visibility=Vis(c?.Allow==true&&IsAudio(c.FileName));
  CompareWarning.Text=c==null?"":c.Problem!=""?c.Problem:c.Alternative?
   (l.Scan.Files.Contains(c.FileName)?"此文件已用于工程其他片段。":"格式不同。")+"粘合前的音频可能有剪辑或时间差，请试听核对。":
   "文件名和时长只作参考，请确认版本与剪辑位置相符。";
  if(c!=null&&c.Allow&&!l.Scan.Files.Contains(c.FileName)&&eq(Path.GetFileName(l.Item.Dir),Path.GetFileName(Path.GetDirectoryName(c.FileName))))
   CompareWarning.Text="与工程目录同名。"+CompareWarning.Text;
  ClipIndex.IsEnabled=l.Clips.Length>1;
  ClipIndex.Content="第 1 处   ▾";
  if(c?.Allow==true&&IsAudio(c.FileName)){
   SampleSeek.Maximum=c.Seconds;SampleSeek.Value=Math.Min(c.Seconds,l.Clips[0].Start);SampleLabel();
  }
  int n=losses.Count(t=>t.Item==l.Item&&t.Pending!=null);
  ReviewLinks.IsEnabled=discovery==null&&n>0;
  LinkHint.Text="《"+l.Title+"》   已选 "+n+" / "+losses.Count(t=>t.Item==l.Item)+" 项    ·    只生成新副本";
  LinkHint.ToolTip=LinkHint.Text;
 }
 void PickMatch(object s,RoutedEventArgs e){
  var l=targetLoss;var c=highlight;if(l==null||c?.Allow!=true||discovery!=null)return;
  l.Pending=l.Pending==c?null:c;l.Notify();CandidateSelected(null,null);
 }
 void RevealMatch(object s,RoutedEventArgs e){if(highlight!=null)Locate(highlight.FileName);}
 void BrowseMissing(object s,RoutedEventArgs e){
  var l=targetLoss;if(l==null)return;
  var dlg=new OpenFileDialog{Title="选择候选素材，下一步再确认",Filter=IsAudio(l.Old)?"音频|*.wav;*.mp3;*.flac":"媒体文件|*.*"};
  if(dlg.ShowDialog(this)!=true)return;
  var m=InspectMatch(l,dlg.FileName,true);InsertCandidate(new(l,m));
  MatchesList.SelectedItem=l.Options.FirstOrDefault(v=>eq(v.FileName,m.FileName));
 }
 WaveOutEvent audition;
 WaveStream listening;
 readonly DispatcherTimer sampleTimer=new(){Interval=TimeSpan.FromMilliseconds(110)};
 bool tracking;
 void StopListen(){
  sampleTimer.Stop();Listen.Content="试听";
  var d=audition;audition=null;
  try{d?.Dispose();}catch{}
  listening?.Dispose();listening=null;
  if(activePage==Finder&&pose=="playing")Pose(restPose);
 }
 void SampleLabel()=>SampleTime.Text=TimeText(SampleSeek.Value)+" / "+TimeText(SampleSeek.Maximum);
 void ScrubMatch(object s,RoutedPropertyChangedEventArgs<double> e){
  if(SampleTime==null||SampleSeek==null)return;
  SampleLabel();
  if(tracking||listening==null)return;
  try{listening.CurrentTime=TimeSpan.FromSeconds(SampleSeek.Value);}catch(Exception ex){StopListen();Say(ex.Message);}
 }
 void ListenOffset(object s,RoutedEventArgs e){
  if(targetLoss is not Loss l)return;
  var choices=l.Clips.Select((a,i)=>$"第 {i+1} 处    ·    {a.Start:0.000} 秒").ToArray();
  Menu(ClipIndex,choices,v=>{int idx=Array.IndexOf(choices,v);SampleSeek.Value=l.Clips[idx].Start;ClipIndex.Content=$"第 {idx+1} 处   ▾";});
 }
 void TickSample(object s,EventArgs e){
  if(listening==null)return;
  tracking=true;
  try{SampleSeek.Value=listening.CurrentTime.TotalSeconds;}catch{StopListen();}finally{tracking=false;}
 }
 void ListenMatch(object s,RoutedEventArgs e){
  if(audition!=null){StopListen();return;}
  if(highlight is not MatchFile c||!c.Allow||!IsAudio(c.FileName))return;
  try{
   listening=Decode(c.FileName);
   var gain=new VolumeSampleProvider(listening.ToSampleProvider()){Volume=(float)data.Volume};
   var d=audition=new WaveOutEvent{DesiredLatency=120};
   d.Init(new SampleToWaveProvider16(gain));
   if(SampleSeek.Value>=SampleSeek.Maximum-.05)SampleSeek.Value=0;
   listening.CurrentTime=TimeSpan.FromSeconds(SampleSeek.Value);
   d.PlaybackStopped+=(_,_)=>Dispatcher.BeginInvoke(new Action(()=>{if(audition==d){StopListen();SampleSeek.Value=0;}}));
   d.Play();Listen.Content="停止";sampleTimer.Tick-=TickSample;sampleTimer.Tick+=TickSample;sampleTimer.Start();Pose("playing");
  }catch(Exception ex){StopListen();Say("试听失败 · "+ex.Message);}
 }
 async void ReviewMatch(object s,RoutedEventArgs e){
  StopListen();var l=targetLoss;if(l==null)return;
  var picks=losses.Where(t=>t.Item==l.Item&&t.Pending!=null).ToArray();
  if(picks.Length==0)return;
  await Busy("正在核对候选文件",async ct=>{
   SheetSummary.Text="读取候选时长和内容校验值…";
   var choices=await Task.Run(()=>picks.Select(t=>CheckChoice(t,t.Pending,ct)).ToArray(),ct);
   return ()=>ConfirmChoices(l.Item,choices);
  });
 }
 void ConfirmChoices(TrackFile item,LinkChoice[] choices){
  var summary=string.Join("\n\n",choices.Select(c=>$"原路径   ·   {c.Loss.Clips.Length} 处\n{c.Loss.Old}\n→  {c.Pick.FileName}\n{c.Pick.Caption}"));
  int left=choices[0].Loss.Scan.Lost.Count-choices.Length;
  string warning=(choices.Any(c=>c.Pick.Alternative)?"含跨格式替代，将同步更新副本中的来源类型。音频可能与原粘合内容不同。":"请确认版本和片段位置。")+(left>0?$" 另有 {left} 项仍将离线。":"");
  Dialog("核对《"+item.Title+"》",warning+"\n原工程与素材保持原样。下一步另存新的 RPP。",summary,"确认并另存副本…",()=>{
   var d=new SaveFileDialog{Title="保存重关联副本（仅限新文件名）",InitialDirectory=item.Dir,Filter="REAPER 工程|*.rpp",FileName=Clean(item.Title)+" - 重关联.rpp",OverwritePrompt=false};
   if(d.ShowDialog(this)==true)SaveRepaired(item,choices,d.FileName);
  });
 }
 async void SaveRepaired(TrackFile item,LinkChoice[] choices,string file){
  if(data.Items.Any(x=>eq(x.FileName,file))){Dialog("请选择新的文件名","该路径已在工程库中。");return;}
  await Busy("正在创建重关联副本",async ct=>{
   var output=await Task.Run(()=>LinkCopy(choices,file,ct));
   return ()=>{
    var x=AddFile(output,true);
    if(x!=null){x.Group=item.Group;x.Space=item.Space;x.Tags=item.Tags;x.Note=item.Note;x.Status="草稿";Save();}
    Dialog("已创建副本","工程结构与替代路径已复查。原文件保留。",output,x==null?"":"查看副本",()=>GoTo(x));
   };
  });
 }
}
