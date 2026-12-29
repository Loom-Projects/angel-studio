// 5.0 留声室交互。单次进页共用同一播放管线，专注视图与迷你播放器只改变呈现。
// 队列、整曲、参考曲和上次对照共用现有解码器；这里不调用制作端，也不改变音频文件。
using System.IO;
using System.Windows;
using System.Windows.Controls;
namespace Angel;
public partial class Study {
 sealed partial class ListeningRoom30{
  Grid body50;
  Button menu50;
  bool focus50;
  public string Album50 {get;set;}
  const string ToolLabel50="听音  ▾";
  void Wire50(DockPanel heading,Grid body){
   body50=body;
   menu50=Button30(ToolLabel50,Menu50,"","参考曲、集中复核、版本变化、分段、增益与离线副本");
   menu50.Margin=new Thickness(6,0,0,0);DockPanel.SetDock(menu50,Dock.Right);heading.Children.Insert(0,menu50);
  }
  void Menu50(){
   if(focus50){SetFocus50(false);return;}
   if(Masked45){owner.Say("请先揭晓版本。");return;}
   owner.Menu(menu50,["参考曲库","审听报告","客户审听","批注集中复核","定位版本变化","分段与增益","核对指纹与移动","离线副本","当前与上次对照","专辑连播","无干扰模式"],s=>{
    if(dead||Masked45)return;
    switch(s){
     case "审听报告":owner.AnalyseFromListen60(ready?Audible.Audio:null,0);break;
     case "客户审听":owner.ClientReview60();break;
     case "当前与上次对照":CompareLast50();break;
     case "专辑连播":AlbumMenu50();break;
     case "无干扰模式":SetFocus50(true);break;
     default:ShowTools50(s switch{"参考曲库"=>6,"批注集中复核"=>7,"定位版本变化"=>8,"分段与增益"=>9,"核对指纹与移动"=>10,_=>11});break;
    }
   });
  }
  void SetFocus50(bool on){
   if(on&&(!ready||Masked45))return;
   owner.ListenFocus50(on);
   focus50=on;menu50.Content=on?"退出专注":ToolLabel50;
   menu50.ToolTip=on?"退出无干扰模式    Esc":"听音工具";
   // 右栏保留原可视树和草稿。仅折叠它并将现有播放器跨列，退出时不会丢失编辑状态。
   foreach(UIElement part in body50.Children){
    if(Grid.GetColumn(part)==0)Grid.SetColumnSpan(part,on?3:1);
    else part.Visibility=on?Visibility.Collapsed:Visibility.Visible;
   }
   count.Visibility=addNote.Visibility=on?Visibility.Collapsed:Visibility.Visible;
   if(on){owner.RetireMoment40();owner.Say("无干扰模式    ·    空格暂停    ·    Esc 返回");}
   else owner.Say("已恢复留声室。");
  }
  public void ShowTools50(int id){if(focus50)SetFocus50(false);ShowPanel(id);}
  IEnumerable<ListenTrack30> AlbumQueue50(){
   foreach(var item in AlbumTracks45(owner.data,Album50)){
    var track=all.FirstOrDefault(t=>!t.Local&&t.Item==item&&t.VersionId=="");
    if(track!=null)yield return track;
   }
  }
  void AlbumMenu50(){
   var names=owner.data.Items.Select(x=>x.Album40?.Trim()).Where(v=>!string.IsNullOrEmpty(v))
    .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(v=>v).ToArray();
   if(names.Length==0){owner.Say("先在作品档案填写专辑名。");return;}
   owner.Menu(menu50,names,owner.PlayAlbum50);
  }
  // 选择与点击播放分离。仅实际打开成功的新主版本才成为「当前」，不要让 B 或随机盲听覆盖历史。
  void TrackSelection50(ListenTrack30 first,ListenTrack30 second){
   if(second!=null||Masked45||IsOfflinePath50(first.Audio)||eq(owner.data.LastFocus50,first.Audio))return;
   owner.data.LastVersion50=owner.data.LastFocus50;owner.data.LastFocus50=first.Audio;owner.Save();
  }
  ListenTrack30 TrackByPath50(string path){
   var track=all.FirstOrDefault(t=>eq(path,t.Audio));
   if(track!=null)return track;
   var project=owner.data.Items.FirstOrDefault(x=>eq(x.Audio,path)||x.Prints.Any(p=>eq(p,path))||x.ListenNotes.Any(n=>eq(n.PathName,path)));
   if(project!=null)return Version45(project,path);
   var local=LocalTrack(path,State.Files.FirstOrDefault(f=>eq(f.Path,path))?.Id);all.Add(local);return local;
  }
  void CompareLast50(){
   string last=owner.data.LastVersion50;
   if(!ready||A==null||!Online45(last)||eq(last,A.Audio)){
    owner.Say("先依次试听两份在线音频，再比较当前与上次。");return;
   }
   ShowPanel(2);_=Compare(TrackByPath50(last));
  }
  // 手动衰减按音频记忆。A/B 或矩阵自动匹配时临时旁路，避免已配平的版本又被衰减一次。
  double ManualDb50(ListenTrack30 song)=>song==null?0:Source50(owner.data,song.Audio)?.Gain??0;
  void RefreshGain50(){
   if(reader==null)return;
   float Scale(ListenTrack30 song)=>(float)Math.Pow(10,ManualDb50(song)/20);
   bool automatic=matched||levelMatrix45;
   reader.GainA=gainA*MatrixGain45*(automatic?1:Scale(A));
   reader.GainB=gainB*(automatic?1:Scale(B));
  }
  async Task WarmVersion50(ListenTrack30 first,ListenTrack30 second,long serial,CancellationToken ct){
   // 页面先可试听，再在后台准备签署摘要。换乐曲或离页立即取消，在写回前核对路径和版本。
   try{
    foreach(var song in new[]{first,second}){
     if(song==null||IsOfflinePath50(song.Audio))continue;
     var revision=song==first?revisionA50:revisionB50;
     var digest=CachedHash50(song.Audio,revision);
     if(digest=="")digest=await Task.Run(()=>AudioHash50(song.Audio,ct),ct);
     if(dead||ct.IsCancellationRequested||serial!=requestId45||Revision50(song.Audio)!=revision)return;
     if(!song.Local){
      var v=RememberVersion45(song.Item,song.Audio,PrintStamp(song.Audio));
      if(string.IsNullOrEmpty(v.Fingerprint50)){v.Fingerprint50=digest;owner.Save();}
     }
     // 仅刷新无需输入的内容页。不得在输入批注、校准起点或设置预检目标时重建输入框。
     if(!Masked45&&toolsJob50==null){
      if(panel is 7 or 10)RefreshPanel40();
      else if(panel==3&&!inspector.IsKeyboardFocusWithin)RefreshPanel40();
      else if(panel==1&&!inspector.IsKeyboardFocusWithin&&!noteAnchor.HasValue&&ActiveDraft45==null)RefreshPanel40();
     }
     RenderMarks();
    }
   }catch(OperationCanceledException){}
   catch(Exception ex){if(!dead&&!ct.IsCancellationRequested&&!Masked45)owner.Say("指纹暂不可用    "+ex.Message);}
  }
  void DrawTools50(){
   var tabs=new[]{"参考","复核","变化","分段"};
   if(panel<10){
    AddControl(Columns40(tabs.Select((title,j)=>{
     var b=Small(title,()=>ShowTools50(j+6));Accent(b,panel==j+6);return b;
    }).ToArray()),1);
   }else{
    AddControl(Columns40(Small("指纹核对",()=>ShowTools50(10)),Small("离线副本",()=>ShowTools50(11))),1);
   }
   if(toolsJob50!=null){
    Hint("正在后台读取音频…");
    AddControl(Small("停止操作",()=>{CancelTools50();RefreshPanel40();}));return;
   }
   switch(panel){
    case 6:DrawReferences50();break;
    case 7:DrawDesk50();break;
    case 8:DrawChanges50();break;
    case 9:DrawParts50();break;
    case 10:DrawIdentity50();break;
    case 11:DrawOffline50();break;
   }
  }
  CancellationTokenSource toolsJob50;
  void CancelTools50(){toolsJob50?.Cancel();toolsJob50=null;}
  // 工具页所有耗时操作的共同边界。取消时保留现有结果，迟到回调不更新已经切换的页面。
  async Task ToolRun50<T>(Func<CancellationToken,T> work,Action<T> accept){
   if(dead||toolsJob50!=null)return;
   using var task=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
   toolsJob50=task;RefreshPanel40();
   try{
    var answer=await Task.Run(()=>work(task.Token),task.Token);
    if(!dead&&toolsJob50==task&&!task.IsCancellationRequested)accept(answer);
   }catch(OperationCanceledException){}
   catch(Exception ex){if(!dead&&toolsJob50==task)owner.Say("未完成    "+ex.Message);}
   finally{if(toolsJob50==task){toolsJob50=null;if(!dead)RefreshPanel40();}}
  }
 }
}
