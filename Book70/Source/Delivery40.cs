// 本地交付预检和打包。书房只校验现有导出，不替用户转码或发送文件。
// 条目的“已核对”来自本轮真实读取；换源、迁移、修改规格或磁盘变化后，生成交付前必须再次检查。
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;
using NAudio.Wave;
namespace Angel;
public sealed partial class Output40 {
 public string Label {get;set;}="";
 public string Source {get;set;}="";
 public string Format {get;set;}="WAV";
 public string Expected {get;set;}="";
 public int Rate {get;set;}
 public int Bits {get;set;}
 public int Channels {get;set;}
 public double Seconds {get;set;}
}
public sealed partial class TrackFile {
 public List<Output40> Outputs40 {get;set;}=[];
}
public partial class Study {
 TrackFile dispatchItem40;
 sealed record Exam40(bool Pass,string Details,long Length,DateTime Date,string Digest="",string Version="");
 readonly Dictionary<Output40,Exam40> deliveryResult40=new();
 static Output40 Requirement40(string name,string format="WAV")=>new(){
  Label=name,Format=format,Rate=format=="WAV"?48000:0,Bits=format=="WAV"?24:0,Channels=format is "WAV" or "MP3"?2:0};
 static Output40[] DeliveryPreset40()=>[Requirement40("立体声母带"),Requirement40("试听版","MP3"),Requirement40("无旋律版本"),
  Requirement40("循环版本"),Requirement40("分轨文件","ZIP"),Requirement40("工程归档","ZIP")];
 // FLAC 使用 STREAMINFO 中的原始位深。压缩格式经系统解码后的 PCM 位数不能代表原始文件位深。
 static (int rate,int bits,int channels,double seconds) Specs40(string path,string fmt){
  if(fmt=="FLAC"){
   using var file=File.OpenRead(path);
   Span<byte> h=stackalloc byte[42];file.ReadExactly(h);
   if(!h[..4].SequenceEqual("fLaC"u8)||(h[4]&127)!=0||h[7]!=34)throw new InvalidDataException("无法核对 FLAC 信息");
   var packed=System.Buffers.Binary.BinaryPrimitives.ReadUInt64BigEndian(h.Slice(18,8));
   int rate=(int)(packed>>44),channels=(int)((packed>>41)&7)+1,bits=(int)((packed>>36)&31)+1;
   return (rate,bits,channels,(packed&0xfffffffffUL)/(double)rate);
  }
  using WaveStream stream=fmt=="WAV"?new WaveFileReader(path):Decode(path);
  var wave=stream.WaveFormat;
  int depth=fmt=="WAV"&&wave.Encoding is WaveFormatEncoding.Pcm or WaveFormatEncoding.IeeeFloat or WaveFormatEncoding.Extensible?wave.BitsPerSample:0;
  return(wave.SampleRate,depth,wave.Channels,stream.TotalTime.TotalSeconds);
 }
 static Exam40 Examine40(Output40 spec,TrackFile song=null,CancellationToken ct=default){
  if(string.IsNullOrWhiteSpace(spec.Source))return new(false,"待选择文件",0,default);
  try{
   ct.ThrowIfCancellationRequested();
   if(!Readable301(spec.Source,out string reason))return new(false,reason,0,default);
   // 核验中保持只读句柄，按项目额外执行可选的定稿与响度检查。
   using var guard=File.OpenRead(spec.Source);
   string revision=Revision50(spec.Source);
   var info=new FileInfo(spec.Source);string format=info.Extension.TrimStart('.').ToUpperInvariant();
   var issues=new List<string>();string detail=Bytes(info.Length);
   if(eq(info.Name,"交付清单.txt"))issues.Add("该名称已用于交付清单");
   if(!ValidSpec70(spec))issues.Add("交付规格无效");
   if(info.Length<=0)issues.Add("文件为空");
   if(!eq(format,spec.Format))issues.Add("需要 "+spec.Format);
   if(!string.IsNullOrEmpty(spec.Expected)&&!eq(spec.Expected,info.Name))issues.Add("文件名应为 "+spec.Expected);
   if(format is "WAV" or "MP3" or "FLAC"){
    var audio=Specs40(info.FullName,format);
    if(!double.IsFinite(audio.seconds)||audio.seconds<=0)issues.Add("时长无效");
    detail=$"{audio.rate} Hz   /   {(audio.bits==0?"压缩":audio.bits+" bit")}   /   {audio.channels} 声道   /   {audio.seconds:0.000} 秒";
    if(spec.Rate>0&&spec.Rate!=audio.rate)issues.Add("采样率不符");
    if(spec.Bits>0&&spec.Bits!=audio.bits)issues.Add("位深不符");
    if(spec.Channels>0&&spec.Channels!=audio.channels)issues.Add("声道数不符");
    if(spec.Seconds>0&&Math.Abs(spec.Seconds-audio.seconds)>.05)issues.Add("时长偏差超过 50 ms");
   }else if(format=="ZIP"){
    using var archive=System.IO.Compression.ZipFile.OpenRead(info.FullName);
    if(archive.Entries.Count==0)issues.Add("压缩包没有条目");
    detail+="   /   "+archive.Entries.Count+" 个条目";
   }else if(Auxiliary70.Contains(format))detail+="   /   "+CheckAuxiliary70(guard,format);
   else issues.Add("不支持的文件类型");
   // 逐文件摘要可在成品复制时发现“同名同长度且时间戳被复原”的覆盖，不能只比文件系统日期。
   guard.Position=0;
   string digest=FileDigest(guard,ct);
   if(spec.Measure70&&IsAudio(spec.Source)){
    var meter=Analyse45(info.FullName,PrintStamp(spec.Source),ct);
    var verdict=InspectMix45(meter,spec.Target70,spec.Tolerance70,spec.Ceiling70);
    if(!verdict.pass)issues.Add(verdict.reason);
    detail+="   /   "+MeterValue60(meter.Integrated," LUFS")+"    "+MeterValue60(meter.TruePeak," dBTP");
   }
   if(spec.Final70){
    if(song==null||!eq(song.Approved,info.FullName)||song.ApprovedStamp!=PrintStamp(info.FullName)||!IsProof60(song.ApprovedFingerprint50)||!eq(digest,song.ApprovedFingerprint50))
     issues.Add("与已确认定稿不一致或缺少定稿指纹");
    else detail+="   /   定稿一致";
   }
   return new(issues.Count==0,(issues.Count>0?string.Join("、",issues)+"   ·   ":"")+detail,info.Length,info.LastWriteTimeUtc,digest,revision);
  }catch(OperationCanceledException){throw;}
  catch(Exception e){return new(false,"无法核对　"+e.GetBaseException().Message,0,default);}
 }
 // 所有条目通过才创建独立目录。生成中只对本次创建的临时文件负责，不覆盖用户已有交付或源文件。
 static string Assemble40(string title,Output40[] specs,string folder,CancellationToken ct,Shipment45 receipt=null,TrackFile song=null){
  SafeDestination(folder);
  if(specs.Length==0)throw new IOException("请先添加交付内容。");
  var exams=new List<Exam40>();var files=new HashSet<string>(Paths30);
  foreach(var spec in specs){
   ct.ThrowIfCancellationRequested();var exam=Examine40(spec,song,ct);
   if(!exam.Pass)throw new IOException(spec.Label+"　"+exam.Details);
   if(!files.Add(Path.GetFileName(spec.Source)))throw new IOException("发现同名文件，请为不同交付项选择唯一的文件名。");
   exams.Add(exam);
  }
  FreeSpace(folder,exams.Sum(e=>e.Length));
  var key=Guid.NewGuid().ToString("N");
  var work=Path.Combine(folder,".export-"+key);
  string destination=Path.Combine(folder,"交付 - "+Clean(title)+" - "+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+key[..5]);
  if(Directory.Exists(work))throw new IOException("目标正在使用。");
  var verified=new List<DeliveryFile45>();
  var made=new List<string>();var lines=new List<string>{"项目\t文件\t规格\t字节\tSHA-256"};
  Directory.CreateDirectory(work);
  try{
   for(int index=0;index<specs.Length;index++){
    var spec=specs[index];var exam=exams[index];
    var name=Path.GetFileName(spec.Source);string copy=Path.Combine(work,name);
    using var input=new FileStream(spec.Source,FileMode.Open,FileAccess.Read,FileShare.Read);
    if(input.Length!=exam.Length||File.GetLastWriteTimeUtc(spec.Source)!=exam.Date)throw new IOException("检查后文件变化，请重新生成。");
    Piece part;
    using(var output=new FileStream(copy,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     made.Add(copy);part=Pump(input,output,name,ct);output.Flush(true);
    }
    using var verify=File.OpenRead(copy);
    if(!eq(exam.Digest,part.Hash)||FileDigest(verify,ct)!=part.Hash)throw new IOException("预检后源文件变化或交付副本校验失败。");
    // 历史只保存经过读回核对的成品快照，不把可变的 Output40 对象附到历史中。
    verified.Add(new DeliveryFile45(spec.Label,name,part.Hash,part.Length,exam.Details));
    // 导出为纯文本，避免表格应用将用户填写的名称解释为公式。
    lines.Add(string.Join("\t",spec.Label.Replace('\t',' ').ReplaceLineEndings(" "),name,exam.Details,part.Length,part.Hash));
   }
   ct.ThrowIfCancellationRequested();string manifest=Path.Combine(work,"交付清单.txt");
   File.WriteAllLines(manifest,lines,new UTF8Encoding(true));made.Add(manifest);
   ct.ThrowIfCancellationRequested();
   Directory.Move(work,destination);
   if(receipt!=null){receipt.Folder=destination;receipt.Created=DateTime.Now;receipt.Files=verified;}
   return destination;
  }catch{
   foreach(var path in made)try{File.Delete(path);}catch(IOException){}
   try{Directory.Delete(work,false);}catch(IOException){}
   throw;
  }
 }
 void DeliveryPage40(TrackFile item){
  Go30(DeliveryRoot40,DeliveryNav40,"检查音频、归档和配套资料，生成本机副本及摘要清单。不会上传或发送文件。");
  if(item==null||!data.Items.Contains(item))item=data.Items.FirstOrDefault();
  dispatchItem40=item;
  if(item==null){var empty=Head40(DeliveryRoot40,"交付管理");empty.Children.Add(SText30("工程库还没有作品。请先添加一个本地工程。"));return;}
  var x=item;
  var box=Head40(DeliveryRoot40,"交付管理",SButton30("换作品",()=>PickWork40(x)),SButton30("添加条目",()=>RequirementPage40(x,null)),
   SButton30("检查全部",()=>_=ReviewDelivery40(x)),SButton30("生成交付目录",()=>Publish40(x),true));
  var panel=new StackPanel();box.Children.Add(Scroll40(panel));
  var top=SGroup30(panel,x.CardTitle30,$"{Prefer40(x.Client40,x.Dossier.Client,"个人作品")}    /    最近核对通过 {x.Outputs40.Count(o=>deliveryResult40.TryGetValue(o,out var q)&&q.Pass&&SameExam70(o,q,x))} / {x.Outputs40.Count}    /    {x.DueDate?.ToString("yyyy.MM.dd")??"未设交期"}");
  if(!string.IsNullOrWhiteSpace(x.Dossier.Delivery))top.Children.Add(SText30(x.Dossier.Delivery));
  top.Children.Add(SBar30(SButton30("专业交付预设",()=>{if(Deck70.Item!=x)Deck70.Reset(x);DeliverySound70();},true),SButton30("查看作品资料",()=>OpenDossier(x)),SButton30("交付历史",()=>OpenHistory45(x)),SButton30("补充游戏配乐清单",()=>{
   foreach(var required in DeliveryPreset40())if(!x.Outputs40.Any(o=>o.Label==required.Label))x.Outputs40.Add(required);
   Save();DeliveryPage40(x);
  }),SButton30("关联现有试听",()=>{
   var audio=AudioPath(x);
   if(!File.Exists(audio)){Say("未找到已有试听文件。");return;}
   var fmt=Path.GetExtension(audio).TrimStart('.').ToUpperInvariant();
   if(!x.Outputs40.Any(o=>eq(o.Source,audio)))x.Outputs40.Add(new(){Label="试听",Source=audio,Format=fmt});
   Save();_=ReviewDelivery40(x);
  })));
  if(x.Outputs40.Count==0){
   var help=SGroup30(panel,"建立第一份交付清单","可按要求逐条添加，也可以从六类专业预设开始。采样率、位深、声道、时长、名称和目标响度都能单独设置。");
   help.Children.Add(SText30("书房不替你渲染、转码，也不判断内容是否为真正的无旋律版。ZIP 只核对可读取性与条目数量。"));
  }
  foreach(var o in x.Outputs40){
   var q=deliveryResult40.GetValueOrDefault(o);
   if(q is {Pass:true}&&!SameExam70(o,q,x))q=q with{Pass=false,Details="文件或定稿状态已变化，请重新检查。"};
   var row=new DockPanel();
   var tools=SBar30(SButton30("选择文件",()=>{
    var d=new OpenFileDialog{Title="选择交付文件",Filter=DeliveryFilter70};
    if(d.ShowDialog(this)!=true)return;
    o.Source=d.FileName;deliveryResult40.Remove(o);Save();_=ReviewDelivery40(x);
   }),SButton30("规格",()=>RequirementPage40(x,o)),SButton30("移除",()=>{
    Dialog("移除本条要求",o.Label+"　文件保留在磁盘上。","","移除",()=>{x.Outputs40.Remove(o);deliveryResult40.Remove(o);Save();DeliveryPage40(x);});
   }));
   // 交付版本未必是工程的默认试听。向审听页传递确切路径，离线时由审听页提示，不能替换成其他版本。
   if(!string.IsNullOrWhiteSpace(o.Source)&&IsAudio(o.Source))
    tools.Children.Add(SButton30("审听并核对",()=>VerifyMix45(x,o.Source)));
   DockPanel.SetDock(tools,Dock.Right);row.Children.Add(tools);
   var facts=new StackPanel();
   var label=PText((q?.Pass==true?"✓  ":"")+o.Label+"    ·    "+o.Format,16,q?.Pass==true?"gold":"ink",true);facts.Children.Add(label);
   var path=SText30(o.Source==""?"未选文件":Path.GetFileName(o.Source));path.ToolTip=o.Source;facts.Children.Add(path);
   var text=SText30(q?.Details??"等待核对");if(q is {Pass:false})text.SetResourceReference(ForegroundProperty,"coral");facts.Children.Add(text);row.Children.Add(facts);
   var view=PCard(row,15);view.Margin=new Thickness(0,0,9,10);panel.Children.Add(view);
  }
 }
 void PickWork40(TrackFile currentItem){
  var host=Head40(DeliveryRoot40,"选择交付作品",SButton30("返回",()=>DeliveryPage40(currentItem)));
  var query=Input40("","工程名、客户、风格或标签");DockPanel.SetDock(query,Dock.Top);host.Children.Add(query);
  var list=new ListBox{DisplayMemberPath="CardTitle30",Background=Brushes.Transparent,BorderThickness=new Thickness(0)};
  list.SetResourceReference(ForegroundProperty,"ink");host.Children.Add(list);
  void Draw()=>list.ItemsSource=data.Items.Where(x=>x.MatchesText30(query.Text)).OrderByDescending(x=>x.Recent).ToArray();
  query.TextChanged+=(_,_)=>Draw();Draw();
  list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is TrackFile t)DeliveryPage40(t);};
  query.Focus();
 }
 void RequirementPage40(TrackFile x,Output40 original,bool professional=false){
  void Back(){if(professional)DeliverySound70();else DeliveryPage40(x);}
  if(professional)Go30(DeliveryRoot40,DeliveryNav40,"按作品要求设置交付规格，保存后回到交付预检。");
  var o=original??Requirement40("母带");
  var host=Head40(DeliveryRoot40,"交付规格",SButton30("取消",Back));
  var panel=new StackPanel();host.Children.Add(Scroll40(panel));
  var card=SGroup30(panel,x.CardTitle30,"数字留空表示不限。时长按秒填写，允许 0.05 秒误差。文件名包含扩展名。");
  var inputs=new[]{o.Label,o.Format,o.Rate==0?"":o.Rate.ToString(),o.Bits==0?"":o.Bits.ToString(),o.Channels==0?"":o.Channels.ToString(),o.Seconds==0?"":o.Seconds.ToString(),o.Expected}.Select(v=>Input40(v,"")).ToList();
  string[] names=["交付项目","格式 · 扩展名（如 WAV、PDF）","采样率 Hz","位深 bit","声道数","目标时长 秒","指定文件名"];
  var grid=new UniformGrid{Columns=2};
  for(int i=0;i<names.Length;i++)grid.Children.Add(Labeled40(names[i],inputs[i]));card.Children.Add(grid);
  var check=RuleFields70(card,o);
  card.Children.Add(SBar30(SButton30("保存规格",()=>{
   var v=inputs.Select(t=>t.Text.Trim()).ToArray();var fmt=v[1].ToUpperInvariant();
   if(v[0]==""||!DeliveryFormats70.Contains(fmt)){Say("填写项目名并选用受支持的格式。");return;}
   int Positive(int index)=>v[index]==""?0:int.TryParse(v[index],out int value)&&value>0?value:-1;
   if(Positive(2)<0||Positive(3)<0||Positive(4)<0||!double.TryParse(v[5]==""?"0":v[5],out double sec)||sec<0||!double.IsFinite(sec)){Say("请核对数字要求，留空即不限制。");return;}
   bool audio=fmt is "WAV" or "FLAC" or "MP3";
   if(v[6].IndexOfAny(Path.GetInvalidFileNameChars())>=0){Say("只填写目标文件名，不能带目录。");return;}
   if(!check(audio))return;
   o.Label=v[0];o.Format=fmt;o.Rate=audio?Positive(2):0;o.Bits=fmt is "WAV" or "FLAC"?Positive(3):0;
   o.Channels=audio?Positive(4):0;o.Seconds=audio?sec:0;o.Expected=v[6];
   if(original==null)x.Outputs40.Add(o);
   deliveryResult40.Remove(o);Save();Back();
  },true)));
 }
 async Task ReviewDelivery40(TrackFile x){
  var list=x.Outputs40.ToArray();
  await Busy("核对交付文件",async ct=>{
   var checks=await Task.Run(()=>list.Select(o=>{ct.ThrowIfCancellationRequested();return Examine40(o,x,ct);}).ToList(),ct);
   return ()=>{for(int i=0;i<list.Length;i++)deliveryResult40[list[i]]=checks[i];DeliveryPage40(x);};
  });
 }
 void Publish40(TrackFile x){
  if(x.Outputs40.Count==0){Say("请先添加交付项目。");return;}
  var folder=PickFolder("选择交付目录的上级位置",null);if(folder==null)return;
  var list=x.Outputs40.ToArray();
  Dialog("生成交付副本",$"将重新核对 {list.Length} 个文件。通过后在目标位置新建文件夹，不覆盖已有文件。",folder,"生成副本",async()=>{
   await Busy("生成并校验交付文件",async ct=>{
    var ticket=ShipmentTicket45(x);
    var path=await Task.Run(()=>Assemble40(x.CardTitle30,list,folder,ct,ticket,x),ct);
    return ()=>{
     // 生成成功才登记，因用户取消或部分复制失败时没有可交付的版本。
     string status="交付目录仍在，当前书房已切换，请留存交付清单。";
     if(data.Items.Contains(x)){
      (x.Production??=new()).Deliveries.Add(ticket);
      Log40("交付",x,ticket.Version+" · "+list.Length+" 个文件");Save();
      status=Write()?"已核对并记入交付历史。"+ticket.Version:"文件已生成，书房历史尚未保存。请核对索引状态。";
     }
     Dialog("交付目录已生成",status,path,"查看目录",()=>FolderView30(path));
    };
   });
  });
 }
}
