// 审听页的版本与工程时间。所有编辑在书房内完成；只有显式提交的工作台批注使用 SyncStudy。
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace Angel;
public partial class Study {
 void LocateReview45(TrackFile item,ListenNote note){
  if(item==null||note==null)return;
  OpenListen40(item,false,note:note);room30.FocusNote45(item,note);
 }
 sealed partial class ListeningRoom30 {
  string stampA45="",stampB45="";
  string revisionA50="",revisionB50="";
  string ActiveRevision50=>switchB?revisionB50:revisionA50;
  double originA45,originB45;
  string ActiveStamp45=>switchB?stampB45:stampA45;
  double ActiveOrigin45=>switchB?originB45:originA45;
  double ProjectClock45=>start+LaneBase+ActiveOrigin45;
  long requestId45;
  bool mono45;
  ListenNote locate45;
  TrackFile missing45;
  bool Masked45=>blind||blindMatrix45;
  public void OpenTools45()=>ShowPanel(3);
  public void FocusNote45(TrackFile item,ListenNote note){
   locate45=note;missing45=item;ShowPanel(CurrentNote45(note)?1:3);
  }
  bool ValidSources45()=>A!=null&&revisionA50!=""&&Revision50(A.Audio)==revisionA50&&
    (B==null||revisionB50!=""&&Revision50(B.Audio)==revisionB50);
  // 后台数据不能重建输入框或抢走焦点。先发布正在播放的一版，再补另一版，回调必须同时匹配序号和戳。
  async Task ReadWaves45(ListenTrack30 a,ListenTrack30 b,long serial,CancellationToken token){
   try{
    foreach(var lane in (switchB?new[]{b,a}:new[]{a,b})){
     if(lane==null)continue;
     var result=await Task.Run(()=>Waveform(lane.Audio,token),token);
     if(token.IsCancellationRequested||serial!=requestId45||dead)return;
     if(!ValidSources45()){Release();ready=false;UpdateControls();owner.Say("导出在试听期间被替换，已暂停。");return;}
     if(lane==a)aPeaks=result.Item2;else bPeaks=result.Item2;
     PaintTrace45();Clock();
    }
   }catch(OperationCanceledException){}
   catch(Exception ex){if(!dead&&!token.IsCancellationRequested&&serial==requestId45)owner.Say("波形读取失败   "+ex.Message);}
  }
  ListenTrack30 Version45(TrackFile x,string path){
   var found=all.FirstOrDefault(t=>t.Item==x&&eq(t.Audio,path));
   if(found!=null)return found;
   var v=RememberVersion45(x,path,PrintStamp(path));
   var track=new ListenTrack30(x,path,false,v.Id);
   all.Add(track);owner.Save();return track;
  }
  // 同一工程可有不同导出起点。保留工程时间，目标不覆盖该点时只加载并提示，绝不从开头自动播放。
  async Task SwitchVersion45(ListenTrack30 song,double? seconds=null){
   if(song==null||dead)return;
   bool resume=Playing;
   if(!Online45(song.Audio)){if(resume)Toggle();owner.Say("该版已离线，当前试听已暂停。");return;}
   double time=seconds??(ready?ProjectClock45:PrintStart45(song.Item,song.Audio));
   var origin=song.Local?0:PrintStart45(song.Item,song.Audio);
   await Load(song,null,resume,time-origin);
  }
  void PickVersion45(TrackFile item){
   var d=new OpenFileDialog{Title="登记整曲导出",Multiselect=true,Filter="音频|*.wav;*.flac;*.mp3"};
   if(d.ShowDialog(owner)!=true)return;
   var stems=Exports45(item).Where(v=>v.Kind=="stems").Select(v=>v.File).ToHashSet(StringComparer.OrdinalIgnoreCase);
   var accepted=d.FileNames.Where(p=>Online45(p)&&IsAudio(p)&&!stems.Contains(p)).ToArray();
   if(accepted.Length==0){owner.Say("请选择在线的整曲导出。");return;}
   foreach(string file in accepted.Reverse()){
    item.Prints.RemoveAll(p=>eq(file,p));item.Prints.Insert(0,file);
   }
   owner.Save();_=SwitchVersion45(Version45(item,accepted[0]));
  }
  void NoExport45(){
   var item=missing45;
   AddControl(Text30(item.Title,16,true));Hint(item.Audio=="!"?"本作品已停用自动试听。":"当前版本没有可用的本地导出。");
   AddControl(Button30("登记整曲导出",()=>PickVersion45(item),"primary"));
   DrawHistory45(item);
  }
  void DrawReview45(){
   var tools=new Button[]{Small("版本",()=>ShowPanel(3)),Small("测量",()=>ShowPanel(4)),Small("矩阵",OpenMatrix45)};
   for(int i=0;i<3;i++){Accent(tools[i],i+3==panel);tools[i].IsEnabled=!blindMatrix45||i==2;}
   AddControl(Columns40(tools),1);
   if(panel==4){DrawMeter45();return;}
   if(panel==5){DrawMatrix45();return;}
   var track=Audible;
   var item=track.Item;
   if(track.Local){Hint("本地音频可在「测量」查看技术指标，或加入对照矩阵。工程批注与定稿需先在档案关联导出。");return;}
   string path=track.Audio,captured=ActiveStamp45;
   string status=FinalState45(item);
   bool current=eq(item.Approved,path)&&status=="current";
   AddControl(Text30(Path.GetFileName(path),15,true),13);
   Hint(FinalTitle45(item)+(status=="none"?"":"    "+Path.GetFileName(item.Approved)),status is "changed" or "offline" or "unverified"?"gold":"sub");
   AddControl(Columns40(Small("指纹核对",()=>ShowTools50(10)),Small("分段与增益",()=>ShowTools50(9))));
   AddControl(Columns40(Small(eq(item.Audio,path)?"已为首选":"设为首选",()=>{
    if(!ValidSources45()){owner.Say("该版已变化，请重新加载。");return;}
    item.Audio=path;owner.Save();RefreshPanel40();
   }),Small(current?"取消定稿":"确认定稿",()=>{
    if(current)item.Approved=item.ApprovedStamp=item.ApprovedFingerprint50="";
    else if(!ValidSources45()||!Approve45(item,path,captured)){owner.Say("正在核对内容或文件已变化，请稍后重试。");return;}
    owner.Save();RefreshPanel40();
   })));
   Hint("工程起点    "+Precise(ActiveOrigin45)+"   ·   秒");
   var baseText=new TextBox{Text=ActiveOrigin45.ToString("0.####"),MaxLength=15,Padding=new Thickness(7,6,7,6)};
   var source=new DockPanel();
   DockAdd(source,Small("校准起点",()=>{
    if((!double.TryParse(baseText.Text,NumberStyles.Float,CultureInfo.CurrentCulture,out double time)&&
        !double.TryParse(baseText.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out time))||
       !ValidSources45()||!Calibrate45(item,path,captured,time)){owner.Say("请检查非负工程秒数，或先重载已变化的音频。");return;}
    owner.Save();_=Load(track,null,false,start+LaneBase);
   }),Dock.Right);source.Children.Add(baseText);AddControl(source,4);
   if(HasChangedOrigin45(item,path))Hint("同名音频已被替换，旧起点暂停使用。请重新校准。","gold");
   AddControl(Columns40(Small("登记导出",()=>PickVersion45(item)),Small("加入矩阵",()=>AddMatrix45(track))));
   var versions=MixList45(item,true);
   Hint("整曲导出   "+versions.Count+"    ·    工程时刻同步");
   foreach(var v in versions.Take(80)){
    bool same=eq(path,v);bool online=Online45(v);
    var row=new DockPanel();
    var pick=Small("B",()=>_=Compare(Version45(item,v)),"设为同工程 B 版");
    pick.IsEnabled=online&&!eq(A.Audio,v);DockAdd(row,pick,Dock.Right);
    var matrixPick=Small("＋",()=>AddMatrix45(Version45(item,v)),"加入审听矩阵");
    matrixPick.IsEnabled=online;DockAdd(row,matrixPick,Dock.Right);
    var button=Small("",()=>_=SwitchVersion45(Version45(item,v)),v);
    button.Content=Ellipsis((same?"●  ":"")+(online?Precise(PrintStart45(item,v)):"离线")+"    "+Path.GetFileName(v));
    button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    button.IsEnabled=online;Accent(button,same);row.Children.Add(button);AddControl(row,5);
   }
   AddControl(Small(item.ShareReview?"关闭本作品 MCP 正文共享":"允许 MCP 读取本作品正文",()=>{
    item.ShareReview=!item.ShareReview;owner.Save();owner.SyncStudy(item);RefreshPanel40();
   }));
   Hint("授权范围仅含本工程的批注和下一步。默认关闭。");
   var flow=owner.FlowFor(item);
   foreach(var n in flow.Engineer)Hint("工作台   "+Precise(n.Time)+(n.Done?"   已完成    ":"   待听    ")+n.Text);
   DrawHistory45(item);
  }
 }
}
