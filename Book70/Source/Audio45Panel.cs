// 技术审听面板。分析由当前页面拥有的取消源驱动，切版本或切页后忽略旧回调。
// 计算结果只读展示，不会联动播放增益。开关单声道只影响本次输出。
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Globalization;
namespace Angel;
public partial class Study {
 // 交付页指定的文件优先。指定文件离线时给出明确提示，不自动改听同名或其他版本。
 void VerifyMix45(TrackFile item,string path=null){
  if(item==null)return;
  if(!string.IsNullOrWhiteSpace(path)&&(!Online45(path)||!IsAudio(path))){Say("指定的审听版本不在线。");return;}
  OpenListen40(item,false,desiredPath:path);room30.ShowMeter45();
 }
 static bool GoalsValid45(double target,double tolerance,double limit)=>
  target is >=-70 and <=12&&tolerance is >=0 and <=20&&limit is >=-70 and <=12;
 // 仅将用户实际设置的三项用于预检。没有响度读数的短片或静音不能被标成通过。
 static (bool pass,string reason) InspectMix45(Meter45 m,double target,double tolerance,double limit){
  if(!GoalsValid45(target,tolerance,limit))return(false,"请核对目标与偏差范围。");
  if(m==null||m.Integrated<-199||m.TruePeak<-199)return(false,"读数不足，无法预检。");
  var feedback=new List<string>();
  double diff=m.Integrated-target;
  if(Math.Abs(diff)>tolerance)feedback.Add("综合响度"+(diff>0?"高":"低")+$"{Math.Abs(diff):0.00} LU");
  if(m.TruePeak>limit)feedback.Add($"真峰值超出 {m.TruePeak-limit:0.00} dB");
  return feedback.Count==0?(true,"符合当前响度和真峰值目标。"):(false,string.Join("    ·    ",feedback));
 }
 sealed partial class ListeningRoom30 {
  public void ShowMeter45()=>ShowPanel(4);
  void DrawGoal45(Meter45 m){
   var ownerSong=Audible;
   var saved=State.Goals45;
   var check=new Expander{IsExpanded=saved!=null,Header="按交付目标预检"};
   check.SetResourceReference(Control.ForegroundProperty,"ink");
   var fields=new StackPanel();check.Content=fields;AddControl(check,10);
   var values=new[]{saved?.Target??-14,saved?.Tolerance??1,saved?.Limit??-1};
   var labels=new[]{"目标 LUFS","允许 ± LU","限 dBTP"};
   var boxes=values.Select((v,i)=>new TextBox{Text=v.ToString("0.###"),Padding=new Thickness(4,5,4,5),MaxLength=9,ToolTip=labels[i]}).ToArray();
   fields.Children.Add(Columns40(labels.Select(v=>Text30(v,11,false,"sub")).ToArray()));
   fields.Children.Add(Columns40(boxes));
   var note=Text30("",12,false,"sub");note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(0,5,0,5);
   fields.Children.Add(note);
   void Review(bool save){
    if(ownerSong!=Audible||!ValidSources45()||PrintStamp(ownerSong.Audio)!=m.Stamp){note.Text="版本已改变，请重载后核对。";return;}
    for(int i=0;i<3;i++){
     string value=boxes[i].Text;
     if(!double.TryParse(value,NumberStyles.Float,CultureInfo.CurrentCulture,out values[i])&&
        !double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out values[i])){
      note.Text="请填写有效数字。";return;
     }
    }
    if(!GoalsValid45(values[0],values[1],values[2])){note.Text="目标和上限为 −70 至 12，偏差为 0 至 20。";return;}
    if(save){State.Goals45=new(values[0],values[1],values[2]);owner.Save();}
    var verdict=InspectMix45(m,values[0],values[1],values[2]);
    note.Text=verdict.reason;note.SetResourceReference(TextBlock.ForegroundProperty,verdict.pass?"ink":"coral");
   }
   if(saved==null)note.Text="示例值，可按交付要求修改。";else Review(false);
   foreach(var box in boxes)box.TextChanged+=(_,_)=>note.Text="目标已变更，请重新预检。";
   fields.Children.Add(Small("保存目标并预检",()=>Review(true)));
  }
  CancellationTokenSource meterToken45;
  Meter45 report45;
  TextBlock currentShort45;
  string readError45="";
  static string Level45(double v,string unit="")=>v<=-199?"—":v.ToString("0.0")+unit;
  void UpdateTime45(){
   if(report45!=null&&currentShort45!=null)
    currentShort45.Text=Level45(report45.ShortAt(start+LaneBase)," LUFS");
   UpdateMini45();
  }
  void CancelMeter45(){
   meterToken45?.Cancel();meterToken45=null;
   report45=null;currentShort45=null;readError45="";
  }
  async Task Measure45(){
   if(meterToken45!=null||!ready||dead)return;
   using var pending=CancellationTokenSource.CreateLinkedTokenSource(loading.Token,lifetime.Token);
   meterToken45=pending;var ct=pending.Token;
   var track=Audible;string stamp=ActiveStamp45;
   try{
    var result=await Task.Run(()=>Measured45(track.Audio,stamp,ct),ct);
    if(ct.IsCancellationRequested||pending!=meterToken45||Audible!=track)return;
    if(!ValidSources45()||stamp!=PrintStamp(track.Audio))throw new System.IO.IOException("文件已变化，请重新选择。");
    report45=result;
   }catch(OperationCanceledException){}
   catch(Exception e){if(meterToken45==pending)readError45=e.Message;}
   finally{
    if(pending==meterToken45){
     meterToken45=null;
     if(!dead&&panel==4)RefreshPanel40();
    }
   }
  }
  void DrawMeter45(){
   AddControl(Text30(System.IO.Path.GetFileName(Audible.Audio),14,true),12);
   if(report45==null){
    if(readError45!=""){
     Hint("无法测量    "+readError45,"gold");
     AddControl(Small("重新测量",()=>{CancelMeter45();RefreshPanel40();}));
    }else{
     Hint("正在读取音频，仍可播放和定位。");
     AddControl(Small("停止测量",()=>{CancelMeter45();readError45="已停止";RefreshPanel40();}));
     _=Measure45();
    }
    return;
   }
   var m=report45;
   bool clipped=m.TruePeak>=0||m.Clips>0;
   Hint($"{m.Rate/1000d:0.###} kHz     ·     {m.Channels} 声道     ·     "+Precise(m.Duration));
   var metrics=new Grid();
   metrics.ColumnDefinitions.Add(new ColumnDefinition());metrics.ColumnDefinitions.Add(new ColumnDefinition());
   int cell=0;
   TextBlock Metric(string label,string value,string tip,bool alert=false){
    int row=cell/2;
    if(cell%2==0)metrics.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
    var p=new StackPanel{ToolTip=tip,Margin=new Thickness(0,5,1,5)};
    p.Children.Add(Text30(label,12,false,"sub"));
    var read=Text30(value,15,true,alert?"coral":"ink");p.Children.Add(read);
    Place(metrics,p,row,cell++%2);return read;
   }
   Metric("综合响度",Level45(m.Integrated," LUFS"),"全曲 K 加权，400 毫秒块与双重门限。");
   currentShort45=Metric("短时响度",Level45(m.ShortAt(start+LaneBase)," LUFS"),"当前播放点之前完整 3 秒的响度。前三秒不显示。");
   Metric("True Peak",Level45(m.TruePeak," dBTP"),"4 倍插值估计，取所有声道的最大值。",clipped);
   Metric("LRA",Level45(m.Range," LU"),"3 秒短时响度经门控后的第 95 与第 10 百分位差。");
   Metric("RMS",Level45(m.Rms," dBFS"),"全部声道样本的线性均方根。");
   Metric("左右相关性",m.Correlation<-1?"—":m.Correlation.ToString("+0.00;-0.00;0.00"),"零延迟相关性。单声道、任一声道静音时不显示。",m.Correlation is >=-1 and <0);
   Metric("开头静音",m.Head.ToString("0.000")+" s","第一个达到 −60 dBFS 的样本之前。");
   Metric("结尾静音",m.Tail.ToString("0.000")+" s","最后一个达到 −60 dBFS 的样本之后。");
   AddControl(metrics,7);
   Hint(clipped?"需核对削波    ·    满幅 "+m.Clips+" 帧":m.TruePeak>=-1?"真峰值余量不足 1 dB":"未见满幅帧或超限真峰值",clipped?"coral":"sub");
   DrawGoal45(m);
   DrawSpectrum45(m);
   AddControl(Columns40(new[]{"20 Hz","100","1k","10k","20k"}.Select(v=>Text30(v,11,false,"sub")).ToArray()),1);
   Hint("整曲能量频谱    ·    对数频率");
   var mono=Small(mono45?"单声道试听    开":"单声道试听    关",()=>{
    mono45=!mono45;if(reader!=null)reader.Mono=mono45;RefreshPanel40();
   });Accent(mono,mono45);AddControl(mono);
   Hint("— 表示音频过短、静音或该指标不适用。技术读数供审听参考。");
  }
  void DrawSpectrum45(Meter45 m){
   var plot=new Grid{Height=80,ClipToBounds=true};
   for(int i=0;i<m.Spectrum.Length;i++){
    plot.ColumnDefinitions.Add(new ColumnDefinition());
    var hz=20*Math.Pow(10,3*(i+.5)/m.Spectrum.Length);
    var bar=new Rectangle{VerticalAlignment=VerticalAlignment.Bottom,Width=double.NaN,Margin=new Thickness(.5,0,.5,0),
     Height=Math.Clamp(m.Spectrum[i]+90,1,90)*80/90,ToolTip=$"{hz:0} Hz     "+Level45(m.Spectrum[i]," dBFS")};
    bar.SetResourceReference(Shape.FillProperty,"coral");Place(plot,bar,0,i);
   }
   AddControl(plot);
  }
 }
}
