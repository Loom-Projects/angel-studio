// 7.0 专业交付。预设只复制规格和命名规则，不会带出另一部作品的音频路径或定稿证据。
// 复用 Delivery40 的临时目录、摘要、签收记录；任何一份不通过时都不发布半成品。
using Microsoft.Win32;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
namespace Angel;
public sealed partial class Output40 {
 public bool Measure70 {get;set;}
 public double Target70 {get;set;}=-14;
 public double Tolerance70 {get;set;}=1;
 public double Ceiling70 {get;set;}=-1;
 public bool Final70 {get;set;}
}
public sealed record SoundKit70(string Name,string Intro,List<Output40> Rules);
public sealed partial class ShelfData {
 public List<SoundKit70> DeliveryKits70 {get;set;}=[];
}
public partial class Study {
 static readonly string[] Auxiliary70=["PDF","TXT","LRC","SRT","CSV","PNG","JPG","JPEG","MP4","MOV","MID","MIDI","USTX","VSQX","VPR","SVP"];
 static readonly string[] DeliveryFormats70=["WAV","FLAC","MP3","ZIP",..Auxiliary70];
 static readonly string DeliveryFilter70="交付文件|"+string.Join(";",DeliveryFormats70.Select(f=>"*."+f.ToLowerInvariant()));
 static bool ValidSpec70(Output40 o){
  if(o==null||string.IsNullOrWhiteSpace(o.Label)||o.Label.Length>120||!DeliveryFormats70.Contains(o.Format)||
   o.Expected==null||o.Expected.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return false;
  if(o.Rate<0||o.Channels<0||o.Bits<0||!double.IsFinite(o.Seconds)||o.Seconds<0)return false;
  if(o.Measure70&&!GoalsValid45(o.Target70,o.Tolerance70,o.Ceiling70))return false;
  if(o.Format is "WAV" or "FLAC" or "MP3")return true;
  return !o.Measure70&&!o.Final70&&o.Rate==0&&o.Bits==0&&o.Seconds==0&&o.Channels==0;
 }
 // 辅助资料不经过渲染器。识别常见头部和样本文本，绝不执行文档、宏或容器内内容。
 // 不声称核验了 MV 编码、总谱排版、工程能否在第三方软件中载入，交付前仍需人工复核。
 static string CheckAuxiliary70(Stream source,string format){
  byte[] raw=new byte[(int)Math.Min(1024,source.Length)];source.ReadExactly(raw);
  var span=raw.AsSpan();
  bool text=raw.Length>0&&(!span.Contains((byte)0)||span.StartsWith(new byte[]{255,254})||span.StartsWith(new byte[]{254,255}));
  bool good=format switch{
   "PDF"=>span.StartsWith("%PDF-"u8),
   "PNG"=>span.StartsWith(new byte[]{137,80,78,71,13,10,26,10}),
   "JPG" or "JPEG"=>span.StartsWith(new byte[]{255,216,255}),
   "MP4" or "MOV"=>span.Length>=12&&(span[4..].StartsWith("ftyp"u8)||format=="MOV"&&
       (span[4..].StartsWith("moov"u8)||span[4..].StartsWith("mdat"u8))),
   "MID" or "MIDI"=>span.Length>=14&&span.StartsWith("MThd"u8),
   "VPR"=>span.StartsWith("PK"u8),
   "TXT" or "CSV" or "SRT" or "LRC" or "USTX" or "VSQX" or "SVP"=>text,
   _=>false
  };
  if(!good)throw new InvalidDataException("文件头与 "+format+" 不符。");
  return format+(format is "TXT" or "CSV" or "SRT" or "LRC" or "USTX" or "VSQX" or "SVP"?" 文本抽检":" 文件头核对");
 }
 // 预设初值只是常用占位。所有规格均可更改，短音效不默认套整曲响度门限。
 static List<SoundKit70> Defaults70(){
  Output40 File(string name,string ext)=>Requirement40(name,ext);
  Output40 Wave(string name)=>Requirement40(name);
  return [
   new("流行音乐","母带、伴奏、干声与宣传资料",[Wave("立体声母带"),Wave("伴奏"),File("干声归档","ZIP"),File("歌词","LRC"),File("封面","PNG")]),
   new("术曲","调校、成品、歌词与视频",[Wave("成品"),Wave("伴奏"),File("调校工程","USTX"),File("歌词","TXT"),File("MV","MP4")]),
   new("影视配乐","整曲、分轨和不同时长的剪辑版",[Wave("整曲"),File("Cue 表","CSV"),File("分轨归档","ZIP"),new(){Label="30 秒短版",Format="WAV",Rate=48000,Bits=24,Channels=2,Seconds=30},new(){Label="15 秒短版",Format="WAV",Rate=48000,Bits=24,Channels=2,Seconds=15}]),
   new("游戏音效","单次与循环素材，附分类命名清单",[File("单次音效","ZIP"),File("循环音效","ZIP"),File("音效分类与命名","CSV"),Wave("试听示例")]),
   new("游戏音乐","分层、循环、过渡和接入位置",[Wave("主循环"),Wave("过渡片段"),File("分层归档","ZIP"),File("循环点与播放条件","CSV")]),
   new("管弦作品","供排练与听审使用的总谱和分谱",[File("总谱","PDF"),File("分谱归档","ZIP"),File("MIDI","MID"),Wave("试听文件")])
  ];
 }
 static Output40 RuleOnly70(Output40 o)=>new(){Label=o.Label,Format=o.Format,Expected=o.Expected,Rate=o.Rate,Bits=o.Bits,
  Channels=o.Channels,Seconds=o.Seconds,Measure70=o.Measure70,Final70=o.Final70,Target70=o.Target70,Tolerance70=o.Tolerance70,Ceiling70=o.Ceiling70};
 static SoundKit70 NewKit70(string name,List<Output40> specs){
  name=name.Trim();
  if(name.Length is <1 or >40||specs.Count is <1 or >200||specs.Any(o=>!ValidSpec70(o))||
     specs.DistinctBy(o=>o.Label,StringComparer.OrdinalIgnoreCase).Count()!=specs.Count)
   throw new IOException("请填写 1–40 字的预设名。清单需有 1–200 项有效且名称不重复的规格。");
  return new(name,"自定规格    ·    不记录文件路径",specs.Select(RuleOnly70).ToList());
 }
 static int AddKit70(TrackFile song,SoundKit70 kit){
  var source=NewKit70(kit.Name,kit.Rules);
  var labels=song.Outputs40.Select(o=>o.Label).ToHashSet(StringComparer.OrdinalIgnoreCase);
  var fresh=source.Rules.Where(o=>labels.Add(o.Label)).ToList();
  song.Outputs40.AddRange(fresh);return fresh.Count;
 }
 // 仅保存按钮提交表单；取消时没有一项被写入原规格。
 Func<bool,bool> RuleFields70(StackPanel container,Output40 rule){
  var enabled=new CheckBox{Content="核对综合响度和真峰值",IsChecked=rule.Measure70};
  var final=new CheckBox{Content="须与本作品确认的定稿一致",IsChecked=rule.Final70};
  foreach(var c in new[]{enabled,final}){c.Margin=new Thickness(0,8,18,10);c.SetResourceReference(StyleProperty,"pickStyle");}
  var level=Input40(rule.Target70.ToString(),"示例目标，可按客户要求修改");
  var range=Input40(rule.Tolerance70.ToString(),"上下偏差");var ceil=Input40(rule.Ceiling70.ToString(),"真峰值上限");
  level.Width=range.Width=ceil.Width=102;
  container.Children.Add(SText30("可用格式    "+string.Join("  /  ",DeliveryFormats70)));
  container.Children.Add(SBar30(enabled,final));
  container.Children.Add(SBar30(Labeled40("目标 LUFS",level),Labeled40("容差 ± LU",range),Labeled40("上限 dBTP",ceil)));
  container.Children.Add(SText30("仅音频可启用。示例值不代表平台要求。短音效、纯静音或缺失的测量值不能通过响度预检。"));
  return audio=>{
   bool test=enabled.IsChecked==true,lockFile=final.IsChecked==true;
   if((test||lockFile)&&!audio){Say("配套资料不能启用音频核验，请先取消勾选。");return false;}
   double a=rule.Target70,b=rule.Tolerance70,c=rule.Ceiling70;
   if(test&&(!double.TryParse(level.Text,out a)||!double.TryParse(range.Text,out b)||!double.TryParse(ceil.Text,out c)||!GoalsValid45(a,b,c))){Say("目标与峰值应在 −70 到 12 之间，容差 0 到 20。");return false;}
   rule.Measure70=test;rule.Final70=lockFile;rule.Target70=a;rule.Tolerance70=b;rule.Ceiling70=c;return true;
  };
 }
 static bool SameExam70(Output40 o,Exam40 exam,TrackFile song){
  if(exam==null||exam.Length==0)return false;
  // 上次通过徽记也必须与文件系统修订号和用户当前选定的定稿相符。正式生成仍重新计算完整指纹。
  if(o.Final70&&(!eq(o.Source,song.Approved)||!eq(exam.Digest,song.ApprovedFingerprint50)||PrintStamp(o.Source)!=song.ApprovedStamp))return false;
  try{var f=new FileInfo(o.Source);return f.Exists&&f.Length==exam.Length&&f.LastWriteTimeUtc==exam.Date&&exam.Version==Revision50(o.Source);}
  catch(Exception err)when(err is IOException or UnauthorizedAccessException or ArgumentException){return false;}
 }
 async Task CheckKit70(TrackFile song){
  var batch=song.Outputs40.ToArray();var book=data;
  await Busy("核对规格、文件摘要与定稿状态",async ct=>{
   var rows=await Task.Run(()=>{
    var taken=batch.Where(o=>o.Source!="").GroupBy(o=>Path.GetFileName(o.Source),StringComparer.OrdinalIgnoreCase)
     .Where(g=>g.Count()>1).Select(g=>g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
    return batch.Select(o=>{
     ct.ThrowIfCancellationRequested();
     var report=Examine40(o,song,ct);
     return taken.Contains(Path.GetFileName(o.Source))?report with{Pass=false,Details="交付文件名重复    /    "+report.Details}:report;
    }).ToArray();
   },ct);
   return ()=>{
    if(book!=data||Deck70.Item!=song||!batch.SequenceEqual(song.Outputs40)||section45!="交付预检")return;
    for(int i=0;i<rows.Length;i++)deliveryResult40[batch[i]]=rows[i];
    DeliverySound70();
   };
  });
 }
 void DeliverySound70(){
  Panel45("交付预检","预设可自行修改    ·    生成前再次核对所有原件，单独保存副本和交付摘要。");
  var state=Deck70;var song=state.Item;
  var page=Head40(SettingsRoot,"交付预检",SongSelector70(DeliverySound70),SButton30("交付管理",()=>DeliveryPage40(song)),
   SButton30("核对全部",()=>{if(song?.Outputs40.Count>0)_=CheckKit70(song);else Say("请先补充清单。");},true));
  var split=Split40(.8,1.35);page.Children.Add(split);
  var left=new StackPanel();var right=new StackPanel();Side40(split,Scroll40(left),0);Side40(split,Scroll40(right),1);
  var templates=Defaults70();var custom=data.DeliveryKits70??=[];
  templates.AddRange(custom.Where(k=>k?.Rules!=null&&k.Rules.All(ValidSpec70)));
  var chosen=templates.FirstOrDefault(p=>p.Name==state.Profile)??templates[0];
  var list=SGroup30(left,"交付场景","只补充缺少的项目，已经选好的规格和文件不会改变。");
  foreach(var kit in templates){
   var choose=SButton30(kit.Name,()=>{state.Profile=kit.Name;DeliverySound70();},kit==chosen);
   choose.ToolTip=kit.Intro;choose.HorizontalContentAlignment=HorizontalAlignment.Left;list.Children.Add(choose);
  }
  var detail=SGroup30(left,chosen.Name+"    /    "+chosen.Rules.Count+" 项",chosen.Intro);
  foreach(var part in chosen.Rules)detail.Children.Add(ReportText60(part.Label+"    ·    "+part.Format,"sub",13));
  if(song==null){SGroup30(right,"先选择要交付的作品","从工程库收录作品后再添加规格。");return;}
  var add=SButton30("补充到本作品",()=>{
   int count=AddKit70(song,chosen);if(count>0)Save();DeliverySound70();Say("补充了 "+count+" 项要求，已有条目保留。");
  },true);
  // 预设较长时，主操作仍在上半屏可见。
  list.Children.Add(add);
  if(custom.Contains(chosen))detail.Children.Add(SButton30("移除自定预设",()=>Dialog("移除该预设",chosen.Name+"    已有作品清单不会改变。","","移除",()=>{
   custom.Remove(chosen);state.Profile="流行音乐";Save();DeliverySound70();
  })));
  var items=song.Outputs40;
  bool Good(Output40 o)=>deliveryResult40.TryGetValue(o,out var q)&&q.Pass&&SameExam70(o,q,song);
  var header=SGroup30(right,song.CardTitle30,$"上次通过 {items.Count(Good)} / {items.Count}    ·    {FinalTitle45(song)}");
  header.Children.Add(SBar30(SButton30("添加规格",()=>RequirementPage40(song,null,true)),SButton30("存为预设",()=>{
   Dialog("保存本地预设","只保留规格、项目名和指定文件名，不保存来源路径。","","保存",()=>{
    try{
     var kit=NewKit70(SheetInput.Text,items);
     if(templates.Any(t=>eq(t.Name,kit.Name)))throw new IOException("名称已使用，请另取预设名称。");
     custom.Add(kit);state.Profile=kit.Name;Save();DeliverySound70();
    }catch(IOException ex){Say(ex.Message);}
   },true);
  }),SButton30("生成交付副本",()=>Publish40(song),true)));
  if(items.Count==0)header.Children.Add(SText30("选择左侧场景后点「补充到本作品」。所有要求都可以在规格中单独修改。"));
  foreach(var o in items){
   var r=deliveryResult40.GetValueOrDefault(o);
   string goal=o.Measure70?$"    {o.Target70:0.#} ± {o.Tolerance70:0.#} LUFS    ≤ {o.Ceiling70:0.#} dBTP":"";
   string source=o.Source==""?"未选择文件":Path.GetFileName(o.Source);
   var card=SGroup30(right,(Good(o)?"✓   ":"")+o.Label+"    /    "+o.Format,source+goal+(o.Final70?"    ·    须定稿":""));
   card.ToolTip=o.Source;
   if(r!=null)card.Children.Add(ReportText60(r.Length>0&&!SameExam70(o,r,song)?"文件状态已变化，请重新核对。":r.Details,Good(o)?"gold":"coral",13));
   card.Children.Add(SBar30(SButton30("选择文件",()=>{
    var d=new OpenFileDialog{Title="选择 "+o.Label,Filter=DeliveryFilter70};
    if(d.ShowDialog(this)==true){o.Source=d.FileName;deliveryResult40.Remove(o);Save();DeliverySound70();}
   }),SButton30("规格",()=>RequirementPage40(song,o,true)),SButton30("移除",()=>Dialog("移除清单要求",o.Label+"    磁盘文件保留。","","移除",()=>{
    song.Outputs40.Remove(o);deliveryResult40.Remove(o);Save();DeliverySound70();
   }))));
  }
 }
}
