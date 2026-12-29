// 5.0 版本变化定位。与播放器共用解码和重采样路径，按两版共同区间对齐。
// 每 0.2 秒比较左右声道的残差 RMS。结果是待复听提示，不能推断哪件乐器或哪道效果被改动。
using System.IO;
namespace Angel;
public partial class Study {
 sealed record Change50(double From,double To,double Db);
 static List<Change50> FindChanges50(string first,string second,double shift,double seconds,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  var revA=Revision50(first);var revB=Revision50(second);
  if(revA==""||revB==""||!double.IsFinite(shift)||!double.IsFinite(seconds)||seconds<=0)throw new IOException("需要两个有重叠时间的在线版本。");
  using var a=new PairReader30(first,null,Math.Max(0,-shift));
  using var b=new PairReader30(second,null,Math.Max(0,shift));
  int rate=a.WaveFormat.SampleRate;
  var x=new float[rate/5*2];var y=new float[x.Length];
  long total=(long)Math.Floor(seconds*rate),frame=0;
  var ranges=new List<Change50>();
  while(frame<total){
   ct.ThrowIfCancellationRequested();
   int count=(int)Math.Min((total-frame)*2,x.Length);
   int n=Math.Min(a.Read(x,0,count),b.Read(y,0,count));
   if(n<=1)break;
   double err=0;
   for(int i=0;i<n;i++){double delta=x[i]-y[i];err+=delta*delta;}
   double db=PowerDb45(err/n),from=frame/(double)rate;
   frame+=n/2;double to=frame/(double)rate;
   if(db< -55)continue;
   // 连续的变化合并成一句，容忍一个 0.2 秒的低电平间隙。
   if(ranges.Count>0&&from-ranges[^1].To<.21){
    var prior=ranges[^1];ranges[^1]=new(prior.From,to,Math.Max(db,prior.Db));
   }else ranges.Add(new(from,to,db));
  }
  if(frame==0||Revision50(first)!=revA||Revision50(second)!=revB)throw new IOException("文件没有可比样本或在对照期间发生变化。");
  return ranges;
 }
 sealed partial class ListeningRoom30 {
  List<Change50> changes50;
  string changesKey50="";
  string ChangeId50=>revisionA50+"|"+revisionB50+"|"+A?.Audio+"|"+B?.Audio+"|"+shift.ToString("R");
  void DrawChanges50(){
   AddControl(Text30("两版变化定位",16,true),13);
   if(!ready||B==null){
    Hint("在版本页选择 B，或直接把当前版本与上次打开的版本作对照。");
    AddControl(Columns40(Small("与上次对照",CompareLast50),Small("选择版本",()=>ShowPanel(3))));return;
   }
   Hint("使用当前偏移，按 0.2 秒检查共同区间。整体音量、延时或编码差异也可能触发变化。");
   AddControl(Button30("比较两个版本",()=>{
    if(!ValidSources45()){owner.Say("音频已经变化，请重新加载。");return;}
    var a=A.Audio;var b=B.Audio;var offset=shift;var length=span;var key=ChangeId50;
    _=ToolRun50(token=>FindChanges50(a,b,offset,length,token),found=>{
     if(key==ChangeId50&&ValidSources45()){changes50=found;changesKey50=key;RenderMarks();}
    });
   },"primary"));
   if(changes50==null||changesKey50!=ChangeId50)return;
   Hint(changes50.Count==0?"共同区间没有超过 −55 dBFS 的残差。":changes50.Count+" 处变化    ·    点工程时间循环复听","gold");
   foreach(var v in changes50.Take(100)){
    double t=originA45+BaseA;
    var b=Small(Precise(t+v.From)+"  —  "+Precise(t+v.To),()=>{
     if(!ValidSources45()){owner.Say("文件已变化，请重新比较。");return;}
     SetLoop40(Math.Max(0,v.From-.25),Math.Min(span,v.To+.25));
    });
    AddControl(b);Hint($"时长 {v.To-v.From:0.0} 秒    ·    残差峰值窗 {v.Db:0.0} dBFS");
   }
   if(changes50.Count>100)Hint("仅显示前 100 处，先核对两版起点与响度。");
  }
  bool AddPart50(string title){
   if(!ready||!Looping||string.IsNullOrWhiteSpace(title)||!ValidSources45()||IsOfflinePath50(Audible.Audio))return false;
   var local=Source50(owner.data,Audible.Audio,true);
   double from=loopFrom+LaneBase,to=loopTo+LaneBase;
   if(local.Parts.Any(p=>Math.Abs(p.From-from)<.001&&Math.Abs(p.To-to)<.001))return false;
   local.Parts.Add(new(title.Trim(),from,to));owner.Save();return true;
  }
  void DrawParts50(){
   if(!ready){Hint("请先选择要分段的音频。");return;}
   var path=Audible.Audio;
   if(IsOfflinePath50(path)){Hint("离线副本仅供复听，请回到原文件设置分段与增益。");return;}
   var entry=Source50(owner.data,path);
   AddControl(Text30("试听增益    "+ManualDb50(Audible).ToString("0.#")+" dB",15,true),14);
   void Adjust(double? amt){
    var item=Source50(owner.data,path,true);item.Gain=amt==null?0:Math.Clamp(item.Gain+amt.Value,-30,0);
    RefreshGain50();owner.Save();RefreshPanel40();
   }
   AddControl(Columns40(Small("−1 dB",()=>Adjust(-1)),Small("复位",()=>Adjust(null)),Small("＋1 dB",()=>Adjust(1))));
   Hint(matched||levelMatrix45?"已自动匹配电平，暂时旁路手动衰减。":"按文件记住 0 至 −30 dB 的试听衰减。");
   AddControl(Text30("常听段落",16,true),15);
   Hint("按住 Shift 拖选波形，再为副歌、片头或转场保存一个循环。");
   AddControl(Columns40(Small("保存选区",()=>{
    if(!Looping){owner.Say("请先在波形上选择一段。");return;}
    owner.Dialog("命名试听段落",Precise(loopFrom+LaneBase)+"  —  "+Precise(loopTo+LaneBase),"","保存",()=>{
     if(!dead&&eq(path,Audible?.Audio)&&AddPart50(owner.SheetInput.Text))RefreshPanel40();
     else owner.Say("请填写段落名或检查是否已保存这段。");
    },true);
   }),Small("结束循环",StopLoop40)));
   foreach(var p in entry?.Parts.OrderBy(p=>p.From)??Enumerable.Empty<ListenPart50>()){
    var bar=new System.Windows.Controls.DockPanel();
    DockAdd(bar,Small("×",()=>{entry.Parts.Remove(p);owner.Save();RefreshPanel40();},"移除这个段落"),System.Windows.Controls.Dock.Right);
    var jump=Small("",()=>{
     if(p.From<LaneBase||p.To>LaneBase+span+.001){owner.Say("当前区间未覆盖此段，请先结束对照。");return;}
     SetLoop40(p.From-LaneBase,p.To-LaneBase);
    });
    jump.Content=Ellipsis(p.Label);bar.Children.Add(jump);AddControl(bar);
    Hint(Precise(p.From)+"  —  "+Precise(p.To));
   }
  }
 }
}
