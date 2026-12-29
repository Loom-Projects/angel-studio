// 6.0 审听报告。SoundLab60 从留声室、参考曲或导航进入；两个槽位在同一书房内保留。
// 用户修正的标签按字节摘要绑定。只保存确认过的资料，不向解码文件写元数据或改播放电平。
using Microsoft.Win32;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Path=System.IO.Path;
namespace Angel;
public sealed record MusicLabel60(string Sha,string Tempo,string Key,string Use);
public sealed partial class ShelfData {
 public List<MusicLabel60> MusicLabels60 {get;set;}=[];
}
public partial class Study {
 sealed class LabState60 {
  public readonly LabReport60[] Slots=new LabReport60[2];
  public int Editing;
 }
 readonly ConditionalWeakTable<ShelfData,LabState60> labs60=new();
 LabState60 Lab60=>labs60.GetValue(data,_=>new());
 static MusicLabel60 LabelFor60(ShelfData d,string sha)=>d.MusicLabels60.FirstOrDefault(x=>x.Sha==sha);
 static string InputAudio60(Window window,string title){
  var picker=new OpenFileDialog{Title=title,Filter="本地音频|*.wav;*.mp3;*.flac"};
  if(picker.ShowDialog(window)!=true)return "";
  if(!Online45(picker.FileName)||!IsAudio(picker.FileName))throw new IOException("请选择可读取的本地音频文件。");
  return picker.FileName;
 }
 static string SourceName60(string file)=>Path.GetFileNameWithoutExtension(file);
 static TextBlock ReportText60(string content,string color="ink",double size=14,bool bold=false){
  var t=PText(content,size,color,bold);
  t.TextWrapping=TextWrapping.Wrap;t.Margin=new Thickness(0,0,0,8);return t;
 }
 static void RememberMusic60(ShelfData book,LabReport60 report,string tempo,string key,string use,bool asReference){
  if(!report.IsFresh||HashState50(report.File,report.Digest)!="current")throw new IOException("原文件状态变化，请先重新分析。");
  tempo=tempo.Trim();key=key.Trim();use=use.Trim();
  if(tempo!=""&&(!double.TryParse(tempo,out double value)||!double.IsFinite(value)||value is <1 or >999))throw new IOException("速度应在 1 到 999 之间，或留空。");
  if(asReference&&IsOfflinePath50(report.File))throw new IOException("请用原音频加入参考曲库。");
  book.MusicLabels60.RemoveAll(x=>x.Sha==report.Digest);
  book.MusicLabels60.Add(new(report.Digest,tempo,key,use));
  if(asReference){
   var src=Source50(book,report.File,true);
   src.Group=use==""?"参考曲":use;
   // 已缓存的副本还绑定在旧版本上，不能因写标签而悄悄改掉它的摘要。
   if(!src.Cached&&src.Sha=="")src.Sha=report.Digest;
  }
 }
 async Task RunLab60(int slot,string file){
  if(string.IsNullOrEmpty(file))return;
  var book=data;var lab=Lab60;
  await Busy("审听分析   ·   "+Path.GetFileName(file),async ct=>{
   var result=await Task.Run(()=>MeasureAudio60(file,ct),ct);
   ct.ThrowIfCancellationRequested();
   return ()=>{
    if(data!=book||section45!="审听报告")return;
    lab.Slots[slot]=result;lab.Editing=slot;SoundLab60();
   };
  });
 }
 void AnalyseFromListen60(string file,int slot){
  SoundLab60();if(!string.IsNullOrWhiteSpace(file))_=RunLab60(slot,file);
 }
 // 柱状图每格使用相同的绝对 dB 刻度。所有数据均来自实际 FFT，不用装饰性曲线填充空频段。
 static FrameworkElement Spectra60(LabReport60 a,LabReport60 b){
  var layer=new Grid{Height=134,Margin=new Thickness(2,5,8,6)};
  for(int i=0;i<48;i++){
   layer.ColumnDefinitions.Add(new ColumnDefinition());
   var slot=new Grid{Margin=new Thickness(.5,0,.5,0)};
   var lo=20*Math.Pow(10,i/16d);var hi=lo*Math.Pow(10,1/16d);
   slot.ToolTip=$"{lo:0} – {hi:0} Hz";
   // 使用两列并排绘制而非叠加。较强的 B 不会挡住较弱的 A，窄窗下也保持独立宽度。
   if(a!=null&&b!=null){
    slot.ColumnDefinitions.Add(new ColumnDefinition());slot.ColumnDefinitions.Add(new ColumnDefinition());
   }
   void Plot(LabReport60 row,string color,string code,int index){
    if(row==null)return;
    double db=row.Meter.Spectrum[i];
    slot.ToolTip+="\n"+code+"    "+MeterValue60(db," dB");
    if(db<=-90)return;
    var bar=new Rectangle{VerticalAlignment=VerticalAlignment.Bottom,Height=134*Math.Clamp((db+90)/90d,0,1)};
    bar.SetResourceReference(Shape.FillProperty,color);Grid.SetColumn(bar,index);slot.Children.Add(bar);
   }
   Plot(a,"coral","A",0);Plot(b,"gold","B",a==null?0:1);
   Grid.SetColumn(slot,i);layer.Children.Add(slot);
  }
  return layer;
 }
 static readonly string[] purposes60=["低频","鼓组","人声","空间感","编曲","音色","动态","整体平衡"];
 void DrawLabel60(StackPanel panel,LabReport60 report,string code){
  var saved=LabelFor60(data,report.Digest);
  var group=SGroup30(panel,code+"    /    参考笔记",saved==null?"可修正估计值。保存只修改书房。":"已保存   ·   同一份音频可跨作品参考");
  var bpm=Input40(saved?.Tempo??(report.Bpm>0?report.Bpm.ToString("0.#"):""),"速度",8);bpm.Width=84;
  var key=Input40(saved?.Key??report.Key,"调性",20);key.Width=118;
  var use=Input40(saved?.Use??Source50(data,report.File)?.Group??"","例如  ·  鼓组、空间感",48);
  var preset=SButton30("常用用途  ▾",null);
  preset.Click+=(_,_)=>Menu(preset,purposes60,s=>use.Text=s);
  group.Children.Add(SBar30(Labeled40("BPM",bpm),Labeled40("调性",key),preset));
  group.Children.Add(Labeled40("参考用途 / 收藏分组",use));
  void Apply(bool add){
   RememberMusic60(data,report,bpm.Text,key.Text,use.Text,add);
   Save();SoundLab60();Say(add?"已登记参考曲。可在参考曲库中选 B 进行对照。":"已保存参考笔记。");
  }
  group.Children.Add(SBar30(SButton30("保存笔记",()=>Apply(false)),SButton30("加入参考曲库",()=>Apply(true),true)));
 }
 void SoundLab60(){
  Panel45("审听报告","速度与调性为前 3 分钟的估计。电平与频谱分析整曲。试听文件保持原样。");
  var slots=Lab60.Slots;
  var layout=Head40(SettingsRoot,"审听报告",SButton30("参考曲库",ReferenceShelf50),SButton30("客户审听",ClientReview60),SButton30("返回留声室",()=>OpenListen40(null,false)));
  var grid=Split40(.89,1.25);layout.Children.Add(grid);
  var left=new StackPanel();var right=new StackPanel();Side40(grid,Scroll40(left),0);Side40(grid,Scroll40(right),1);
  void Source(int n){
   string code=n==0?"A":"B";var report=slots[n];
   var card=SGroup30(left,code+"    /    "+(report==null?(n==0?"待分析音频":"对照版本"):SourceName60(report.File)));
   var actions=SBar30(SButton30("选择 "+code,()=>_=RunLab60(n,InputAudio60(this,"选择 "+code+" 版音频")),n==0));
   if(report!=null){
    actions.Children.Add(SButton30("重测",()=>_=RunLab60(n,report.File)));
    if(slots[1-n]!=null&&Lab60.Editing!=n)actions.Children.Add(SButton30("修正",()=>{Lab60.Editing=n;SoundLab60();}));
    actions.Children.Add(SButton30("移除",()=>{slots[n]=null;SoundLab60();}));
    card.ToolTip=report.File;
    var label=LabelFor60(data,report.Digest);
    var estimate=report.TempoText+"    ·    "+report.KeyText;
    card.Children.Add(ReportText60(estimate,n==0?"coral":"gold",16,true));
    if(label!=null)card.Children.Add(SText30("笔记   "+string.Join("    ",new[]{label.Tempo==""?"":label.Tempo+" BPM",label.Key,label.Use}.Where(v=>v!=""))));
    if(report.Tags.Summary!="")card.Children.Add(SText30("标签   "+report.Tags.Summary));
    card.Children.Add(SText30($"{report.Meter.Rate/1000d:0.###} kHz    /    {report.Meter.Channels} 声道    /    {report.Meter.Duration:0.000} s"));
    if(!report.IsFresh)card.Children.Add(ReportText60("仅上次快照，请重新测量。","gold"));
   }else{
    card.Children.Add(SText30("可从听音工具或参考曲菜单送入。"));
    if(Online45(data.LastFocus50))actions.Children.Add(SButton30("上次试听",()=>_=RunLab60(n,data.LastFocus50)));
   }
   card.Children.Add(actions);
  }
  Source(0);Source(1);
  var a=slots[0];var b=slots[1];
  if(a==null&&b==null){
   var intro=SGroup30(right,"为版本留一份听前检查","单独选择一份做技术预检，或带入两版直接比较。分析不会自动播放。");
   foreach(var pair in new[]{("01     听感和音色","48 段频谱    ·    综合响度    ·    立体声相关性"),("02     导出范围","首尾静音    ·    结束能量    ·    时长变化"),("03     电平和风险","真峰值    ·    满幅帧    ·    声道缺失")}){
    intro.Children.Add(ReportText60(pair.Item1,"gold",16,true));intro.Children.Add(SText30(pair.Item2));
   }
   return;
  }
  if(slots[Lab60.Editing]==null)Lab60.Editing=1-Lab60.Editing;
  DrawLabel60(left,slots[Lab60.Editing],Lab60.Editing==0?"A":"B");
  var chart=SGroup30(right,"全曲频谱    /    48 段","A   珊瑚红      B   琥珀金      ·      −90 到 0 dB");
  chart.Children.Add(Spectra60(a,b));
  // 频率按对数等距，末端与绘图边界对齐。
  var ticks=new Grid();
  for(int i=0;i<3;i++)ticks.ColumnDefinitions.Add(new ColumnDefinition());
  int pos=0;
  foreach(string text in new[]{"20 Hz","200","2k","20 kHz"}){
   var t=PText(text,12,"sub");t.HorizontalAlignment=pos==3?HorizontalAlignment.Right:HorizontalAlignment.Left;
   Grid.SetColumn(t,Math.Min(pos++,2));ticks.Children.Add(t);
  }
  chart.Children.Add(ticks);
  var table=SGroup30(right,"版本读数",a!=null&&b!=null?Changes60(a,b):"补充另一版后可对比响度、时长和真峰值。");
  void Row(string caption,Func<LabReport60,string> pick){
   var row=Split40(1.1,1);row.ColumnDefinitions.Add(new ColumnDefinition());
   row.Children.Add(ReportText60(caption,"sub",13));
   for(int i=0;i<2;i++){
    var t=ReportText60(slots[i]==null?"—":pick(slots[i]),i==0?"coral":"gold",13,true);
    Grid.SetColumn(t,i+1);row.Children.Add(t);
   }
   table.Children.Add(row);
  }
  Row("响度  LUFS",t=>MeterValue60(t.Meter.Integrated));Row("真峰  dBTP",t=>MeterValue60(t.Meter.TruePeak));
  Row("满幅帧",t=>t.Meter.Clips.ToString());Row("相关性",t=>MeterValue60(t.Meter.Correlation,"","0.000"));
  Row("L / R  dBFS",t=>MeterValue60(t.Probe.L)+" / "+MeterValue60(t.Probe.R));
  Row("首 / 尾静音  s",t=>$"{t.Meter.Head:0.00} / {t.Meter.Tail:0.00}");
  foreach(int i in new[]{0,1})if(slots[i] is {} sample){
   string prefix=i==0?"A    ":"B    ";
   var warnings=Risks60(sample).ToArray();
   foreach(var warn in warnings.DefaultIfEmpty("未触发预设风险，仍需复听。"))
    table.Children.Add(ReportText60(prefix+warn,warnings.Length==0?"sub":"gold",13));
  }
  right.Children.Add(SText30("静音阈值 −60 dBFS。整曲相关性和尾音提示仅供定位，不判定听感或修改原因。"));
 }
}
