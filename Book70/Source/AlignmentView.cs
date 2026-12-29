using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Angel;
public partial class Study {
 bool reviewOnLoad,issuesOnly;
 readonly List<Alignment> results=new();
 Timing activeTiming=>TimingList.SelectedItem as Timing;
 Alignment activeModel=>results.FirstOrDefault(m=>m.Rows.Contains(activeTiming));
 sealed record Request(Loss Loss,MatchFile Pick,string Path);
 WaveChart graph;
 void DetectMenu(object s,RoutedEventArgs e){
  var l=targetLoss;var c=highlight;if(c==null||l==null)return;
  Menu(DetectButton,["检测当前候选","选择参照文件或 ZIP…","选择历史导出文件夹…","批量预览各项首选候选"],v=>{
   if(v.StartsWith("批量"))DetectTopCandidates();
   else if(v.StartsWith("检测"))RunDetector([new(l,c,null)]);
   else ChooseReference(l,c,v.Contains("文件夹"));
  });
 }
 void DetectTopCandidates(){
  if(activePage!=Finder||discovery!=null)return;
  var set=losses.Select(l=>new Request(l,l.Pending??l.Options.FirstOrDefault(c=>c.Allow&&IsAudio(c.FileName)),null))
   .Where(q=>q.Pick!=null&&IsAudio(q.Pick.FileName)).ToArray();
  if(set.Length==0){Dialog("暂无音频候选","请先选中可用的 WAV、MP3 或 FLAC 文件。");return;}
  RunDetector(set);
 }
 void ChooseReference(Loss l,MatchFile c,bool folder){
  string path;
  if(folder){
   var dlg=new OpenFolderDialog{Title="选择含历史区域导出的本地文件夹",InitialDirectory=l.Item.Dir};
   if(dlg.ShowDialog(this)!=true)return;path=dlg.FolderName;
  }else{
   var dlg=new OpenFileDialog{Title="选择历史导出音频或 ZIP",Filter="音频或 ZIP|*.zip;*.mp3;*.wav;*.flac",InitialDirectory=l.Item.Dir};
   if(dlg.ShowDialog(this)!=true)return;path=dlg.FileName;
  }
  RunDetector([new(l,c,path)],activePage==AlignmentPage);
 }
 void ReferenceMenu(object s,RoutedEventArgs e){
  if(activeModel is not Alignment m)return;
  Menu((Button)s,["选择历史音频或 ZIP…","选择历史导出文件夹…","自动查找参照"],v=>{
   if(v.StartsWith("自动"))RunDetector([new(m.Choice.Loss,m.Choice.Pick,null)],true);
   else ChooseReference(m.Choice.Loss,m.Choice.Pick,v.Contains("文件夹"));
  });
 }
 void RetryAlignment(object s,RoutedEventArgs e){
  if(activeModel is Alignment m)RunDetector([new(m.Choice.Loss,m.Choice.Pick,m.ReferencePath)],true);
 }
 async void RunDetector(Request[] requests,bool replace=false){
  if(requests.Length==0||copyJob!=null)return;
  StopListen();
  await Busy("正在比对历史音频",async ct=>{
   var batch=new List<Alignment>();var errors=new List<string>();
   var stats=new Progress<string>(v=>{if(!ct.IsCancellationRequested&&SheetTitle.Text=="正在比对历史音频"&&copyJob?.Token==ct)SheetSummary.Text=v;});
   foreach(var request in requests){
    ct.ThrowIfCancellationRequested();
    SheetSummary.Text="正在读取 "+request.Pick.Title;
    try{
     var item=await Task.Run(()=>DetectAsync(request.Loss,request.Pick,request.Path??SuggestReference(request.Loss),ct,v=>((IProgress<string>)stats).Report(v)),ct);
     batch.Add(item);
    }catch(OperationCanceledException){throw;}
    catch(Exception ex){errors.Add(request.Loss.Title+"   ·   "+ex.GetBaseException().Message);}
   }
   ct.ThrowIfCancellationRequested();
   return ()=>{
    if(batch.Count>0){
     if(!replace)results.Clear();
     foreach(var m in batch){results.RemoveAll(r=>r.Choice.Loss==m.Choice.Loss);results.Add(m);}
     DisplayTiming(batch[0]);
    }
    if(errors.Count>0){
     var first=requests.First(q=>!batch.Any(a=>a.Choice.Loss==q.Loss));
     Dialog("部分音频未能检测","未生成任何工程副本。可手动指定该工程的参照，或返回更换候选。",string.Join("\n",errors),"选择参照…",()=>ChooseReference(first.Loss,first.Pick,false));
    }
   };
  });
 }
 void BackToMatches(object s,RoutedEventArgs e){
  var m=activeModel;
  ShowPage(Finder,Tidy,"reading");
  if(m!=null&&losses.Contains(m.Choice.Loss)){LossList.SelectedItem=m.Choice.Loss;MatchesList.SelectedItem=m.Choice.Pick;}
  Totals();Say("检测结果不代表已选用。可重新选择候选或只做重关联。");
 }
 void DisplayTiming(Alignment focus){
  ShowPage(AlignmentPage,Tidy,"reading");
  graph??=new WaveChart(this);
  if(TimingCanvas.Children.Count==0)TimingCanvas.Children.Add(graph);
  int total=results.Sum(a=>a.Rows.Count),valid=results.Sum(a=>a.Rows.Count(r=>r.Valid)),changes=results.Sum(a=>a.Changes);
  AlignmentOverview.Text=$"{results.Select(a=>a.Choice.Loss.Item.FileName).Distinct().Count()} 个工程    /    {total} 个区域    ·    {valid-changes} 已对齐"+(total>valid?$"    ·    {total-valid} 待核对":"");
  DetectionCount.Text=$"{changes} 处错位";
  issuesOnly=changes>0||valid<total;
  var initial=focus.Rows.FirstOrDefault(r=>r.Changed&&r.Valid)??focus.Rows.FirstOrDefault(r=>!r.Valid);
  ListTimings(initial);
  Say("只读预览   ·   波形按素材速率估算，未加载效果器。点击波形放大，滚轮可细看。");
  Count.Text="彼岸书房   2.4";
 }
 void FilterTiming(object s,RoutedEventArgs e){issuesOnly=!issuesOnly;ListTimings(activeTiming);}
 void ListTimings(Timing focus){
  var rows=results.SelectMany(a=>a.Rows).ToArray();
  TimingFilter.Content=issuesOnly?"显示全部":"只看异常";
  ClipHeading.Text=issuesOnly?"错位与待核对":"全部区域";
  TimingFilter.IsEnabled=rows.Any(r=>!r.Valid||r.Changed);
  if(issuesOnly)rows=rows.Where(r=>r.Changed||!r.Valid).OrderByDescending(r=>r.Valid).ToArray();
  TimingList.ItemsSource=rows;
  TimingList.SelectedItem=rows.Contains(focus)?focus:rows.FirstOrDefault();
  if(activeTiming!=null)TimingList.ScrollIntoView(activeTiming);
 }
 static string Describe(Timing t){
  if(!t.Valid)return t.Reason;
  if(!t.Changed)return "时间吻合，保留原片段";
  if(t.Split)return $"前段{t.Shift(t.First)}，后段{t.Shift(t.Next)}";
  return "整段"+t.Shift(t.First);
 }
 void TimingSelected(object s,SelectionChangedEventArgs e){
  var t=activeTiming;var m=activeModel;if(m==null||t==null)return;
  var c=t.Clip;var b=c.Region;
  TimingHeader.Text=m.Title+"   /   "+t.Label;
  TimingHeader.ToolTip=TimingHeader.Text;
  SourceDesc.Text="候选    "+m.Choice.Pick.FileName;SourceDesc.ToolTip=SourceDesc.Text;
  RefDesc.Text="参照    "+(t.Source?.Label??"未匹配")+"    ·    "+Path.GetFileName(m.ReferencePath);
  RefDesc.ToolTip=m.ReferencePath+"\n"+t.Source?.Member;
  TimingAction.Text=Describe(t);
  TimingNote.Text=!t.Valid?"此处不自动调整。可更换参照后重新检测。":t.Split?
   $"在工程 {c.Position+t.Cut:0.000} s 处分开，素材起点为 {t.First:0.000} s 和 {t.Next+t.Cut*c.Rate:0.000} s。衔接处淡入淡出 4 ms。":
   t.Changed?$"素材起点从 {c.Offset:0.000} s 调到 {t.First:0.000} s，工程位置与时长不变。":$"工程位置 {c.Position:0.000} s，长度 {c.Length:0.000} s。无需移动。";
  Confidence.Text=t.Valid?$"包络相关度    {t.Before:0.000}   →   {t.After:0.000}      /      速率 {c.Rate:0.####}×":"未通过匹配检查";
  TimingScope.Text="《"+m.Title+"》   "+m.Summary;
  TimingScopeNote.Text=m.Ready?"只处理当前素材，确认后另存新工程。":m.Uncertain!=0?"含待核对的缺失片段，已暂停自动校准。":"无需校准，可返回原页面仅重关联。";
  ReviewTiming.IsEnabled=m.Ready;
  ZoomTiming.IsEnabled=t.Peaks!=null;
  graph.Bind(t);
 }
 void ChangeZoom(object s,RoutedEventArgs e)=>graph?.Switch();
 void ReviewAlignment(object s,RoutedEventArgs e){
  if(activeModel is not Alignment m||!m.Ready)return;
  var l=m.Choice.Loss;
  var lines=m.Rows.Where(t=>t.Clip.Replace&&t.Valid&&t.Changed).Select(t=>
   $"{t.Label}    ·    {Describe(t)}"+(t.Split?$"    ·    在 {t.Clip.Position+t.Cut:0.000} s 剪开":"")+"\n参照    "+t.Source.Label);
  string detail="原工程    "+l.Item.FileName+"\n替代素材    "+l.Old+"\n改用    "+m.Choice.Pick.FileName+"\n参照    "+m.ReferencePath+"\n\n"+string.Join("\n\n",lines);
  int left=l.Scan.Missing-1;
  Dialog("确认校准《"+l.Title+"》",$"重新关联 {l.Clips.Length} 个片段，校准其中 {m.Changes} 处。保留工程时间和区域边界。"+(left>0?$"另有 {left} 项缺失素材未处理。":"")+"原工程与源文件均保留。",detail,"确认校准并另存…",()=>{
   var d=new SaveFileDialog{Title="另存校准副本，禁止覆盖现有工程",InitialDirectory=l.Item.Dir,Filter="REAPER 工程|*.rpp",FileName=Clean(l.Title)+" - 对齐校准.rpp",OverwritePrompt=false};
   if(d.ShowDialog(this)==true)SaveTiming(m,d.FileName);
  });
 }
 async void SaveTiming(Alignment m,string output){
  await Busy("校准并复核副本",async ct=>{
   var file=await Task.Run(()=>WriteAligned(m,output,ct),ct);
   return ()=>{
    var original=m.Choice.Loss.Item;
    var record=AddFile(file,true);
    if(record!=null){record.Group=original.Group;record.Space=original.Space;record.Tags=original.Tags;record.Note=original.Note;record.Status="草稿";Save();}
    Dialog("校准副本已保存","已核对来源、偏移、片段范围及区域数量。原工程保留。",file,record!=null?"查看副本":"",()=>GoTo(record));
   };
  });
 }
}
