// 多版本审听矩阵。只在用户点选时测量和启用响度匹配。以最轻一版的 Integrated LUFS 为目标，
// 任何未完成、静音或换版都不自动改变电平。盲听随机重排编号，选票绑定文件版本而不是卡片顺序。
using System.IO;
using System.Windows;
using System.Windows.Controls;
namespace Angel;
public partial class Study {
 sealed partial class ListeningRoom30 {
  sealed class Slot45(ListenTrack30 track){
   public readonly ListenTrack30 Track=track;
   public readonly string Stamp=PrintStamp(track.Audio);
   public readonly string Revision=Revision50(track.Audio);
   public Meter45 Report;
   public float Gain=1;
   public string Error="";
  }
  readonly List<Slot45> matrix45=[];
  CancellationTokenSource analysisMatrix45;
  bool blindMatrix45,levelMatrix45,voted45;
  float MatrixGain45=>panel==5&&levelMatrix45?matrix45.FirstOrDefault(s=>s.Track==A)?.Gain??1:1;
  string MatrixLabel45(ListenTrack30 track){
   int n=matrix45.FindIndex(s=>s.Track==track);
   return n>=0?"版 "+(char)('A'+n):"试听";
  }
  void CancelMatrix45(){
   analysisMatrix45?.Cancel();analysisMatrix45=null;
  }
  void CloseMatrix45(){
   CancelMatrix45();levelMatrix45=false;
   RefreshGain50();
  }
  void AddMatrix45(ListenTrack30 song){
   if(song==null||blindMatrix45)return;
   if(matrix45.Any(v=>eq(v.Track.Audio,song.Audio))){owner.Say("这版已在矩阵中。");return;}
   if(matrix45.Count>=8){owner.Say("每次可同时比较 8 版。");return;}
   CloseMatrix45();matrix45.Add(new Slot45(song));owner.Say("已加入矩阵    "+song.Name);
   if(panel==5)RefreshPanel40();
  }
  void OpenMatrix45(){
   var current=Audible;
   if(current==null)return;
   if(!matrix45.Any(s=>s.Track==current))AddMatrix45(current);
   if(B!=null){
    var other=Audible==A?B:A;
    if(!matrix45.Any(s=>s.Track==other))AddMatrix45(other);
   }
   ShowPanel(5);
   if(B!=null)_=SwitchVersion45(current);
  }
  bool CheckMatrix45(){
   if(matrix45.Any(s=>s.Stamp==""||s.Revision!=Revision50(s.Track.Audio))){
    if(Playing)Toggle();CloseMatrix45();
    if(blindMatrix45){blindMatrix45=false;SelectLane(false);}
    owner.Say("某版已改变或离线。已暂停，请先移出再重新加入。");return false;
   }
   return true;
  }
  async Task MeasureMatrix45(){
   if(analysisMatrix45!=null||!CheckMatrix45())return;
   using var pending=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
   analysisMatrix45=pending;var ct=pending.Token;
   try{
    RefreshPanel40();
    foreach(var slot in matrix45.ToArray()){
     if(slot.Report!=null)continue;
     ct.ThrowIfCancellationRequested();slot.Error="";
     try{
      var result=await Task.Run(()=>Measured45(slot.Track.Audio,slot.Stamp,ct),ct);
      ct.ThrowIfCancellationRequested();slot.Report=result;
     }catch(Exception ex)when(ex is not OperationCanceledException){slot.Error="无法测量";}
     if(!ct.IsCancellationRequested&&!dead&&panel==5)RefreshPanel40();
    }
   }catch(OperationCanceledException){}
   finally{
    if(analysisMatrix45==pending){analysisMatrix45=null;if(panel==5&&!dead)RefreshPanel40();}
   }
  }
  bool MatchMatrix45(){
   if(!CheckMatrix45()||matrix45.Count<2||matrix45.Any(v=>v.Report==null||v.Report.Integrated<=-199)){
    owner.Say("请先完成所有版本的综合响度测量。静音或过短音频无法匹配。");return false;
   }
   double goal=matrix45.Min(v=>v.Report.Integrated);
   foreach(var slot in matrix45)slot.Gain=(float)Math.Pow(10,(goal-slot.Report.Integrated)/20);
   levelMatrix45=!levelMatrix45;
   RefreshGain50();
   owner.Say(levelMatrix45?$"试听目标   {goal:0.0} LUFS    ·    仅衰减":"已恢复原始试听电平。");
   RefreshPanel40();return true;
  }
  async Task MatrixBlind45(bool on){
   if(!ready||blindMatrix45==on)return;
   if(on&&(matrix45.Count<2||!CheckMatrix45())){owner.Say("盲听需要至少两份在线版本。");return;}
   blindMatrix45=on;
   if(on){
    voted45=false;
    for(int i=matrix45.Count-1;i>0;i--){
     int j=Random.Shared.Next(i+1);
     (matrix45[i],matrix45[j])=(matrix45[j],matrix45[i]);
    }
    owner.RetireMoment40();
    owner.Say("盲听已开启    ·    编号已随机重排，选出偏好后揭晓。");
    await SwitchVersion45(matrix45[0].Track);
   }else{
    owner.Say("已恢复版本名称。");SelectLane(false);
   }
  }
  bool Vote45(Slot45 pick){
   if(!blindMatrix45||voted45||!CheckMatrix45())return false;
   foreach(var slot in matrix45){
    var song=slot.Track;RememberFile(song);
    var versions=song.Local?State.LocalVotes45:song.Item.ReviewVersions45;
    var v=versions.FirstOrDefault(v=>eq(v.PathName,song.Audio)&&v.Stamp==slot.Stamp);
    if(v==null){v=new ReviewVersion45{PathName=song.Audio,Stamp=slot.Stamp};versions.Add(v);}
    v.Trials++;if(slot==pick)v.Preferred++;
   }
   voted45=true;owner.Save();owner.Say("本轮已记录偏好，揭晓后可查看统计。");RefreshPanel40();return true;
  }
  void DrawMatrix45(){
   var pick=Small("加入版本",()=>{});
   pick.Click+=(_,_)=>{
    var candidates=all.Where(s=>!matrix45.Any(v=>eq(v.Track.Audio,s.Audio))).ToArray();
    if(candidates.Length==0){owner.Say("先在版本页登记整曲，或拖入本地文件。");return;}
    var names=candidates.Select((s,i)=>(i+1)+"    "+Path.GetFileName(s.Audio)).ToArray();
    owner.Menu(pick,names,label=>AddMatrix45(candidates[Array.IndexOf(names,label)]));
   };
   var blindToggle=Small(blindMatrix45?"揭晓版本":"随机盲听",()=>_=MatrixBlind45(!blindMatrix45));
   Accent(blindToggle,blindMatrix45);pick.IsEnabled=!blindMatrix45;
   AddControl(Columns40(pick,blindToggle),9);
   if(!blindMatrix45){
    var match=Small(levelMatrix45?"取消匹配":"统一响度",()=>MatchMatrix45());
    Accent(match,levelMatrix45);
    var measure=Small(analysisMatrix45==null?"测量全部":"停止测量",()=>{
     if(analysisMatrix45==null)_=MeasureMatrix45();else{CancelMatrix45();RefreshPanel40();}
    });
    AddControl(Columns40(measure,match),5);
   }
   Hint(blindMatrix45?"本轮可投一票，点击编号切换。":"各版按工程时间切换    ·    最多 8 版");
   foreach(var slot in matrix45){
    var song=slot.Track;string label=blindMatrix45?MatrixLabel45(song):Path.GetFileName(song.Audio);
    var row=new DockPanel();
    if(!blindMatrix45)DockAdd(row,Small("×",()=>{CloseMatrix45();matrix45.Remove(slot);RefreshPanel40();},"移出矩阵"),Dock.Right);
    else if(!voted45)DockAdd(row,Small("偏好",()=>Vote45(slot)),Dock.Right);
    var listen=Small(label,()=>{if(CheckMatrix45())_=SwitchVersion45(song);},blindMatrix45?label:song.Audio);
    listen.Content=Ellipsis(label);listen.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    Accent(listen,A==song);row.Children.Add(listen);AddControl(row);
    if(blindMatrix45)continue;
    var m=slot.Report;
    if(m!=null)Hint(Level45(m.Integrated," LUFS")+"    "+Level45(m.TruePeak," dBTP")+"    "+Level45(m.Range," LU"));
    else if(slot.Error!="")Hint(slot.Error,"gold");
    var stat=(song.Local?State.LocalVotes45:song.Item.ReviewVersions45).FirstOrDefault(v=>eq(v.PathName,song.Audio)&&v.Stamp==slot.Stamp);
    if(stat?.Trials>0)Hint($"偏好   {stat.Preferred} / {stat.Trials}  轮     {100d*stat.Preferred/stat.Trials:0}%","gold");
   }
  }
 }
}
