// 7.0 留声室新增入口。作品选择、临时对照和建议只属于当前 ShelfData；切库时不复用界面引用。
// 只有用户明确确认过的锚点、改版说明、反馈流转与自定义规格写入书房，所有播放都沿用原试听引擎。
using Microsoft.Win32;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Path=System.IO.Path;
namespace Angel;
public sealed record SoundAnchor70(double A,double B);
public sealed record SoundMap70(string First,string Second,bool Align,List<SoundAnchor70> Anchors);
public sealed record SoundMemo70(string Digest,string Title,string Body);
public sealed partial class TrackFile {
 public List<SoundMap70> SoundMaps70 {get;set;}=[];
 public List<SoundMemo70> SoundMemos70 {get;set;}=[];
}
public partial class Study {
 sealed class SoundDesk70 {
  public TrackFile Item;
  public List<SoundLane70> Lanes=[];
  public List<Timeline70> Links=[];
  public int Active;
  public double Cursor;
  public int Pane;
  public string Round="";
  public string Profile="流行音乐";
  public Timeline70 Link=>Links.ElementAtOrDefault(Active);
  public void Clear(){Lanes.Clear();Links.Clear();Cursor=0;Active=0;Pane=0;}
  public void Reset(TrackFile x){Item=x;Round="";Clear();}
 }
 readonly ConditionalWeakTable<ShelfData,SoundDesk70> sounds70=new();
 SoundDesk70 Deck70 {
  get{
   var state=sounds70.GetValue(data,_=>new());
   // 空库也允许仅试听本地文件。不能在每次重绘时把 null 工程当成已经移出的作品。
   if(state.Item==null){var first=Current50();if(first!=null)state.Reset(first);}
   else if(!data.Items.Contains(state.Item))state.Reset(Current50());
   return state;
  }
 }
 // 选工程时同时展示父目录，同名时在悬停提示里核实完整路径。更换工程主动丢弃上次的临时分析。
 Button SongSelector70(Action redraw){
  var b=SButton30("切换作品  ▾",null);
  b.Click+=(_,_)=>{
   var state=Deck70;var owner=data;
   var input=Input40("","按工程名或路径筛选");var panel=new StackPanel{Width=360};
   panel.Children.Add(input);var rows=new StackPanel();var list=Scroll40(rows);list.MaxHeight=335;panel.Children.Add(list);
   var popup=new System.Windows.Controls.Primitives.Popup{PlacementTarget=b,
    Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,StaysOpen=false,Child=PCard(panel)};
   void Draw(){
    rows.Children.Clear();
    foreach(var x in owner.Items.Where(x=>(x.CardTitle30+" "+x.FileName).Contains(input.Text.Trim(),StringComparison.OrdinalIgnoreCase)).Take(60)){
     var action=SButton30(x.CardTitle30+"   /   "+Path.GetFileName(x.Dir),()=>{
      popup.IsOpen=false;
      if(owner==data&&data.Items.Contains(x)){if(state.Item!=x)state.Reset(x);redraw();}
     },x==state.Item);action.MaxWidth=325;action.ToolTip=x.FileName;rows.Children.Add(action);
    }
   }
   input.TextChanged+=(_,_)=>Draw();Draw();popup.IsOpen=true;input.Focus();
  };
  return b;
 }
 static string ClockSound70(double v)=>v<0?"—":$"{(int)(v/60):00}:{v%60:00.000}";
 static string DeltaSound70(double v)=>v.ToString("+0.000;-0.000;0.000");
 static bool IsSource70(ListenNote n,SoundLane70 lane)=>eq(n.PathName,lane.File)&&CurrentNote45(n)&&
   (string.IsNullOrEmpty(n.Fingerprint50)||n.Fingerprint50==lane.Report.Digest);
 // 重进页面只复用双端字节摘要匹配的锚点。坐标一旦损坏，整对退回尚未采用的静音估算。
 static bool RestoreCurve70(TrackFile song,Timeline70 pair){
  var found=song?.SoundMaps70?.LastOrDefault(p=>p?.First==pair.A.Report.Digest&&p.Second==pair.B.Report.Digest);
  if(found?.Anchors==null||found.Anchors.Count>512)return false;
  var draft=new Timeline70(pair.A,pair.B);
  if(found.Anchors.Any(k=>k==null||!draft.Accept(new(k.A,k.B))))return false;
  pair.Fixed.Clear();pair.Fixed.AddRange(draft.Fixed);pair.Align=found.Align;
  pair.Proposed.RemoveAll(s=>pair.Fixed.Any(f=>Math.Abs(s.A-f.A)<.001));return true;
 }
 static void RememberCurve70(TrackFile song,Timeline70 pair){
  if(song==null||!pair.A.Fresh||!pair.B.Fresh||pair.Fixed.Count>512)throw new IOException("请重新确认所属作品与两版音频。");
  var list=song.SoundMaps70??=[];
  list.RemoveAll(p=>p==null||p.First==pair.A.Report.Digest&&p.Second==pair.B.Report.Digest);
  list.Add(new(pair.A.Report.Digest,pair.B.Report.Digest,pair.Align,pair.Fixed.Select(c=>new SoundAnchor70(c.A,c.B)).ToList()));
 }
 static Timeline70 Append70(SoundDesk70 deck,SoundLane70 lane,List<Cue70> proposals){
  if(deck.Lanes.Count>=4||deck.Lanes.Any(l=>eq(l.File,lane.File)||l.Report.Digest==lane.Report.Digest))
   throw new IOException("本页最多选四个不同版本，请勿重复加入同一份音频。");
  if(deck.Lanes.Count==0){deck.Lanes.Add(lane);deck.Cursor=lane.Level.Head<lane.Seconds?lane.Level.Head:0;return null;}
  var map=new Timeline70(deck.Lanes[0],lane){Proposed=proposals};
  RestoreCurve70(deck.Item,map);deck.Lanes.Add(lane);deck.Links.Add(map);deck.Active=deck.Links.Count-1;return map;
 }
 async Task AddSources70(string[] files){
  if(files.Length==0)return;
  var book=data;var deck=Deck70;var song=deck.Item;var baseline=deck.Lanes.FirstOrDefault();
  if(files.Length+deck.Lanes.Count>4){Say("一次最多对照四个版本。");return;}
  var previous=deck.Lanes.ToArray();
  await Busy("测量各版音频，查找对应段落",async ct=>{
   var rows=await Task.Run(()=>{
    List<(SoundLane70 Lane,List<Cue70> Proposals)> items=[];
    var seen=previous.Select(l=>l.Report.Digest).ToHashSet();
    var first=baseline;
    foreach(var path in files){
     var lane=ReadLane70(path,ct);
     if(!seen.Add(lane.Report.Digest)||previous.Any(p=>eq(p.File,lane.File)))throw new IOException("同一文件或相同字节的版本只需选择一次。");
     var suggestions=first==null?new List<Cue70>():Suggest70(new(first,lane),ct);
     items.Add((lane,suggestions));first??=lane;
    }
    return items;
   },ct);
   return ()=>{
    if(book!=data||section45!="多版精听"||song!=Deck70.Item||!previous.SequenceEqual(deck.Lanes))return;
    if(rows.Any(x=>!x.Lane.Fresh)||previous.Any(x=>!x.Fresh)){Say("有音频已变化，请清空后重新测量。");return;}
    foreach(var row in rows)Append70(deck,row.Lane,row.Proposals);
    CompareSound70();
   };
  });
 }
 void SelectSources70(){
  var open=new OpenFileDialog{Title="选择音频，第一版作为基准 A",Multiselect=true,Filter="本地音频|*.wav;*.mp3;*.flac"};
  if(open.ShowDialog(this)==true)_=AddSources70(open.FileNames);
 }
 // 每个像素区间与基准 A 的同一时段对应。新区段跨度可能与原段不同，取区间峰值防止窄瞬态消失。
 // 限制绘制条数；不为每个采样点创建控件，也不访问文件。
 static FrameworkElement StripSound70(SoundLane70 lane,Timeline70 link,double seconds,string tone,Action<double> move,out Line cursor){
  const int bars=390;
  double At(double t)=>link?.Map(t)??t;
  double Index(double t)=>At(t)*SpectralHz70;
  // 透明底覆盖波形间隙，静音段也能精确点选。
  var panel=new Grid{Height=47,Margin=new Thickness(0,0,2,3),Cursor=System.Windows.Input.Cursors.Cross,Background=Brushes.Transparent};
  var path=new StreamGeometry();
  using(var pen=path.Open()){
   pen.BeginFigure(new Point(0,30),false,false);pen.LineTo(new Point(1170,30),true,false);
   for(int i=0;i<bars;i++){
    int lo=Math.Max(0,(int)Math.Floor(Index(i*seconds/bars)));
    int hi=Math.Min(lane.Peak.Length,(int)Math.Ceiling(Index((i+1)*seconds/bars)));
    if(hi<=lo)continue;
    float peak=0;
    for(int j=lo;j<hi;j++)peak=Math.Max(peak,lane.Peak[j]);
    double h=28*Math.Sqrt(Math.Min(1,peak));
    pen.BeginFigure(new Point(i*3+1,30-h),false,false);pen.LineTo(new Point(i*3+1,30+h),true,false);
   }
  }
  path.Freeze();
  var canvas=new Canvas{Width=1170,Height=60};
  var trace=new System.Windows.Shapes.Path{Data=path,StrokeThickness=2,Opacity=.88};
  trace.SetResourceReference(Shape.StrokeProperty,tone);canvas.Children.Add(trace);
  if(link!=null)foreach(var key in link.Fixed){
   var bar=new Line{X1=1170*key.A/seconds,X2=1170*key.A/seconds,Y1=0,Y2=60,StrokeThickness=2,Opacity=.7,StrokeDashArray=[3,2]};
   bar.SetResourceReference(Shape.StrokeProperty,"gold");canvas.Children.Add(bar);
  }
  cursor=new Line{Y1=0,Y2=60,StrokeThickness=3};
  cursor.SetResourceReference(Shape.StrokeProperty,"ink");canvas.Children.Add(cursor);
  panel.Children.Add(new Viewbox{Stretch=Stretch.Fill,Child=canvas,IsHitTestVisible=false});
  panel.MouseLeftButtonDown+=(_,e)=>{if(panel.ActualWidth>0)move(Math.Clamp(e.GetPosition(panel).X/panel.ActualWidth,0,.999999)*seconds);};
  return panel;
 }
 void CompareSound70(){
  var deck=Deck70;var song=deck.Item;
  Panel45("多版精听","各版对齐 A 的文件时间    ·    选择波形定位，局部对照保持原速。锚点与批注需分别确认。");
  var page=Head40(SettingsRoot,"多版精听",SongSelector70(CompareSound70),SButton30("反馈轮次",FeedbackSound70),SButton30("添加音频",SelectSources70,true));
  var body=new StackPanel();page.Children.Add(Scroll40(body));
  var desk=SGroup30(body,song?.CardTitle30??"独立音频",deck.Lanes.Count==0?"第一份音频作为 A 版。可加入 B、C、D，同时比较共同时间、频谱和声道。":"");
  var pick=SButton30("工程版本  ▾",null);
  pick.Click+=(_,_)=>{
   var paths=MixList45(song,true).Where(p=>Online45(p)&&!IsOfflinePath50(p)).Distinct(Paths30).Take(60).ToArray();
   if(paths.Length==0){Say("还没有登记导出，可以直接选择本地音频。");return;}
   var names=paths.Select((p,i)=>$"{i+1}    {Path.GetFileName(p)}    /    {Path.GetFileName(Path.GetDirectoryName(p))}").ToArray();
   Menu(pick,names,k=>_=AddSources70([paths[Array.IndexOf(names,k)]]));
  };
  var bar=SBar30();if(song!=null)bar.Children.Add(pick);
  if(deck.Lanes.Count==0){
   bar.Children.Add(SButton30("选择两至四个版本",SelectSources70,true));bar.Children.Add(SButton30("查看审听报告",SoundLab60));
   desk.Children.Add(bar);
   SGroup30(body,"对照后再决定是否迁移批注","先检查前导静音差和对应段落。版本结构不同，可手动标定多个时刻。原版批注不会被移动或替换。");
   return;
  }
  var first=deck.Lanes[0];
  var link=deck.Link;var clocks=new List<(TextBlock clock,Line cursor,Timeline70 pair)>();
  var current=ReportText60("","gold",15,true);current.VerticalAlignment=VerticalAlignment.Center;
  var keyA=Input40("","A 文件秒",16);keyA.Width=90;var keyB=Input40("","对照秒",16);keyB.Width=90;
  void At(double t){
   deck.Cursor=Math.Clamp(t,0,Math.Max(0,first.Seconds-.0001));
   foreach(var (clock,cur,map) in clocks){
    var show=map==null||map.Covered(deck.Cursor);cur.X1=cur.X2=1170*deck.Cursor/first.Seconds;
    clock.Text=show?ClockSound70(map?.Map(deck.Cursor)??deck.Cursor):"未覆盖";
   }
   current.Text="A   "+ClockSound70(deck.Cursor);
   keyA.Text=deck.Cursor.ToString("0.000");keyB.Text=link?.Map(deck.Cursor).ToString("0.000")??"";
  }
  if(link!=null){
   foreach(var pair in deck.Links){
    int n=deck.Links.IndexOf(pair);
    bar.Children.Add(SButton30("对照  "+(char)('B'+n),()=>{deck.Active=n;CompareSound70();},pair==link));
   }
   bar.Children.Add(SButton30("局部循环  ±2 s",()=>_=LoopSound70(link,deck.Cursor,2)));
  }
  bar.Children.Add(SButton30("清空",()=>Dialog("清空临时对照","未记住的锚点与未保存的表单将丢失。已保存的数据不会改变。","","清空",()=>{deck.Clear();CompareSound70();})));desk.Children.Add(bar);
  foreach(var lane in deck.Lanes){
   int ix=deck.Lanes.IndexOf(lane);var pair=ix==0?null:deck.Links[ix-1];
   string tone=ix==0?"coral":pair==link?"gold":"sub";
   var row=new DockPanel{LastChildFill=true,Margin=new Thickness(0,6,0,0)};
   var badge=new StackPanel{Width=181,VerticalAlignment=VerticalAlignment.Center};
   var name=PText($"{(char)('A'+ix)}    {SourceName60(lane.File)}",14,tone,true);
   name.TextTrimming=TextTrimming.CharacterEllipsis;name.ToolTip=lane.File;badge.Children.Add(name);
   badge.Children.Add(PText(lane.Fresh?MeterValue60(lane.Level.Integrated," LUFS")+"    /    "+lane.Seconds.ToString("0.0")+" s":"文件已变更，需重新读取",12,"sub"));
   row.Children.Add(badge);
   var time=PText("",13,tone,true);time.Margin=new Thickness(12,0,0,0);time.VerticalAlignment=VerticalAlignment.Center;time.Width=93;
   DockPanel.SetDock(time,Dock.Right);row.Children.Add(time);
   row.Children.Add(StripSound70(lane,pair,first.Seconds,tone,At,out var cursor));clocks.Add((time,cursor,pair));
   desk.Children.Add(row);
  }
  At(deck.Cursor);
  if(link==null){
   desk.Children.Add(SText30("已载入基准版 A。继续添加音频，或从工程版本选择一份修订。"));return;
  }
  var tabs=SBar30();
  foreach(string text in new[]{"频谱与声道","对齐与锚点","批注换版","修改说明"}){
   int index=tabs.Children.Count;
   tabs.Children.Add(SButton30(text,()=>{deck.Pane=index;CompareSound70();},index==deck.Pane));
  }
  tabs.Children.Add(current);desk.Children.Add(tabs);
  var split=Split40(1.15,1);var left=new StackPanel();var right=new StackPanel();
  Side40(split,left,0);Side40(split,right,1);body.Children.Add(split);
  string code=((char)('B'+deck.Active)).ToString();
  if(deck.Pane==0)Readout70(left,right,link,code);
  else if(deck.Pane==1)Anchors70(left,right,deck,link,keyA,keyB,code,At);
  else if(deck.Pane==2)CopyPanel70(left,right,song,link,code);
  else NotesPanel70(left,right,song,link,code);
 }
 // 使用原分析器的 48 段 Hann 窗 FFT 能量，显示两版绝对刻度和有方向的频带差。
 // 共同采样上限以外没有可比样本，不能填成修订版高频衰减；悬停可见精确频段和数值。
 static Grid ContrastChart70(Timeline70 map,string code){
  const int bands=48;
  var view=new Grid{Height=93,Margin=new Thickness(0,5,0,0)};
  for(int i=0;i<bands;i++){
   double lo=20*Math.Pow(10,i/16d),hi=20*Math.Pow(10,(i+1)/16d);
   double a=map.A.Level.Spectrum[i],b=map.B.Level.Spectrum[i];
   bool comparable=hi<=Math.Min(map.A.Level.Rate,map.B.Level.Rate)*.5&&a>-199&&b>-199;
   string comparison=comparable?(b-a).ToString("+0.00;-0.00;0.00")+" dB":"无共同读数";
   var band=new Grid{Background=Brushes.Transparent,Margin=new Thickness(.4,0,.4,0),
    ToolTip=$"{lo:0} – {hi:0} Hz\nA    {MeterValue60(a," dB")}\n{code}    {MeterValue60(b," dB")}\n差值    {comparison}"};
   band.ColumnDefinitions.Add(new ColumnDefinition());band.ColumnDefinitions.Add(new ColumnDefinition());
   void Plot(double db,string tone,int column){
    if(db<=-90)return;
    var rect=new Rectangle{Height=65*Math.Clamp((db+90)/90,0,1),VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(.25,0,.25,27)};
    rect.SetResourceReference(Shape.FillProperty,tone);Grid.SetColumn(rect,column);band.Children.Add(rect);
   }
   Plot(a,"coral",0);Plot(b,"gold",1);
   var zero=new Rectangle{Height=1,Margin=new Thickness(0,0,0,12),VerticalAlignment=VerticalAlignment.Bottom,Opacity=.4};
   zero.SetResourceReference(Shape.FillProperty,"sub");Grid.SetColumnSpan(zero,2);band.Children.Add(zero);
   if(comparable&&Math.Abs(b-a)>.08){
    double h=Math.Clamp(Math.Abs(b-a)*2,1,11);
    var delta=new Rectangle{Height=h,Margin=new Thickness(0,0,0,b>a?13:12-h),VerticalAlignment=VerticalAlignment.Bottom};
    delta.SetResourceReference(Shape.FillProperty,b>a?"gold":"coral");Grid.SetColumnSpan(delta,2);band.Children.Add(delta);
   }
   view.ColumnDefinitions.Add(new ColumnDefinition());Grid.SetColumn(band,i);view.Children.Add(band);
  }
  return view;
 }
 void Readout70(StackPanel left,StackPanel right,Timeline70 map,string code){
  string Stamp(SoundLane70 lane,string letter){
   var p=lane.Report.Probe;
   var correlation=lane.Level.Correlation<=-199?"—":lane.Level.Correlation.ToString("+0.00;-0.00;0.00");
   return $"{letter}    左 {MeterValue60(p.L)}    右 {MeterValue60(p.R)} dBFS    ·    相关 {correlation}";
  }
  var plot=SGroup30(left,"全曲频谱    /    A 与 "+code,Changes60(map.A.Report,map.B.Report).Replace("B 相对",code+" 相对"));
  plot.Children.Add(ContrastChart70(map,code));
  var line=new Grid{Margin=new Thickness(0,2,0,5)};
  foreach(var (text,column,align) in new[]{("20 Hz",0,HorizontalAlignment.Left),("200 Hz",1,HorizontalAlignment.Center),("2 kHz",2,HorizontalAlignment.Center),("20 kHz",3,HorizontalAlignment.Right)}){
   line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(column is 0 or 3?1:2,GridUnitType.Star)});
   var tick=PText(text,11,"sub");tick.HorizontalAlignment=align;Grid.SetColumn(tick,column);line.Children.Add(tick);
  }
  plot.Children.Add(line);
  plot.Children.Add(ReportText60(Stamp(map.A,"A"),"coral"));plot.Children.Add(ReportText60(Stamp(map.B,code),"gold"));
  var changes=Regions70(map);var regions=SGroup30(right,"局部动态变化    /    "+changes.Count,
   "按 0.2 秒分窗，平均能量差达到 4 dB 时列出，已扣整体电平差。点时间在留声室中设置局部循环。");
  if(map.Silent)regions.Children.Add(ReportText60("有版本为静音，请核对导出文件。","coral"));
  else regions.Children.Add(ReportText60("前导静音差    "+DeltaSound70(map.Lead)+" 秒","gold"));
  if(changes.Count==0)regions.Children.Add(SText30("本次未检出超阈值片段。相位、音色等差异仍需复听。"));
  foreach(var r in changes.OrderByDescending(x=>x.Contrast).Take(18)){
   var b=SButton30($"{ClockSound70(r.From)}   —   {ClockSound70(r.To)}      {r.Contrast:0.0} dB",()=>{
    var at=(r.From+r.To)*.5;_=LoopSound70(map,at,(r.To-r.From)*.5+.25);
   });
   regions.Children.Add(b);
  }
  if(changes.Count>18)regions.Children.Add(SText30("当前展示差异最大的 18 个区间。"));
 }
 void Anchors70(StackPanel left,StackPanel right,SoundDesk70 deck,Timeline70 pair,TextBox a,TextBox b,string code,Action<double> seek){
  string message=pair.Silent?"存在静音版，无法估计偏移。":"前导静音差 "+DeltaSound70(pair.Lead)+" 秒。加入锚点后优先按锚点插值，首尾以最近锚点的偏移向外延伸。";
  var manual=SGroup30(left,"文件秒数    /    A → "+code,message);
  void Add(Cue70 cue){
   if(!pair.Accept(cue)){Say("请核对时刻。锚点须在文件内，不能重叠或逆序。");return;}
   deck.Cursor=cue.A;CompareSound70();
  }
  manual.Children.Add(SBar30(Labeled40("基准 A",a),Labeled40("修订 "+code,b),SButton30("添加锚点",()=>{
   if(double.TryParse(a.Text,out double x)&&double.TryParse(b.Text,out double y))Add(new(x,y));else Say("请输入两版对应的文件秒数。");
  },true)));
  var toggle=SButton30(pair.Align?"关闭静音补偿":"按静音对齐",()=>{pair.Align=!pair.Align;CompareSound70();});toggle.IsEnabled=pair.Fixed.Count==0&&!pair.Silent;
  manual.Children.Add(SBar30(toggle,SButton30("记住本组对齐",()=>{
   RememberCurve70(deck.Item,pair);Save();Say("已记住对齐。两版内容变化后不再沿用。");
  })));
  foreach(var cue in pair.Fixed)manual.Children.Add(SBar30(SButton30(ClockSound70(cue.A)+"   →   "+ClockSound70(cue.B),()=>{
   deck.Cursor=cue.A;CompareSound70();
  }),SButton30("移除",()=>{pair.Fixed.Remove(cue);CompareSound70();})));
  var auto=SGroup30(right,"相似段落    /    "+pair.Proposed.Count,"两秒能量包络匹配，仅建议时刻。点击建议填入并预览，确认后再添加。");
  if(pair.Proposed.Count==0)auto.Children.Add(SText30("没有其余可靠锚点。重复段落与过于平稳的片段请手动核对。"));
  foreach(var s in pair.Proposed){
   auto.Children.Add(SButton30($"{ClockSound70(s.A)}   →   {ClockSound70(s.B)}     {s.Score:P0}",()=>{
    seek(s.A);b.Text=s.B.ToString("0.000");
    Say("候选已填入，可先复听这个偏移再确认。");
   }));
  }
  manual.Children.Add(SButton30("复听填入的两点",()=>{
   if(!double.TryParse(a.Text,out double x)||!double.TryParse(b.Text,out double y)){Say("请填写对应时刻。");return;}
   var trial=new Timeline70(pair.A,pair.B);if(!trial.Accept(new(x,y))){Say("时刻超出覆盖范围。");return;}
   _=LoopSound70(trial,x,2);
  }));
 }
 // 通过留声室原生的同步读头和选区循环播放，两个临时本地槽位只用于这次复听；
 // 不调用会写入长期 A/B 记录的 ApplyShift。离开页面由原播放会话释放输入、设备和任务。
 async Task LoopSound70(Timeline70 pair,double at,double radius){
  try{
   var window=pair.Window(at,radius);
   if(!pair.A.Fresh||!pair.B.Fresh){Say("对照版本已变化，请先重新分析。");return;}
   LeaveListen30();Go30(ListenRoot,ListenNav,"按空格开始循环，A / B 比较两版。");
   NormalizeListen40(data);
   var session=room30=new ListeningRoom30(this);
   await session.CompareLoop70(pair,window);
  }catch(Exception e){Dialog("复听未开始",e.GetBaseException().Message);}
 }
 sealed partial class ListeningRoom30 {
  public async Task CompareLoop70(Timeline70 lanes,(double from,double to,double shift) area){
   listId="";
   // 复用用户已登记的独立音频 ID。反复返回精听再循环时，不产生重复的试听历史条目。
   ListenTrack30 Existing(string path)=>LocalTrack(path,State.Files.FirstOrDefault(f=>eq(f.Path,path))?.Id);
   var first=Existing(lanes.A.File);var second=Existing(lanes.B.File);all.Add(first);all.Add(second);
   await Load(first,second,false,area.from);
   if(dead)return;
   if(!ready||A!=first||B!=second||!lanes.A.Fresh||!lanes.B.Fresh||Common(area.shift)<.1){
    owner.Say("版本已变化或交集不足，未设置循环。");return;
   }
   shift=area.shift;span=Common(shift);SelectLane(false);
   if(SetLoop40(area.from-BaseA,area.to-BaseA))owner.Say("局部同步循环已就绪。空格播放，A / B 切换版本。");
  }
 }
}
