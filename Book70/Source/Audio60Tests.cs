#if DEBUG
// 6.0 本地审听专项。仅允许在新建的 StudyQA23 目录内执行。测试信号为定距噪声脉冲、静音、反相噪声。
// 不调用真实音频设备、不打开现有曲库或用户工程。环境变量 BOOK60_TEST_BROWSER=1 时额外验证浏览器回传。
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
namespace Angel;
public partial class Study {
 async Task TestListen60(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-",StringComparison.OrdinalIgnoreCase))throw new IOException("需要全新 7.0 调试沙盒。");
  var folder=Path.Combine(root,"ListenFixtures60");
  if(Directory.Exists(folder))throw new IOException("不能复用旧审听夹具目录。");
  Directory.CreateDirectory(folder);
  string Local(string file)=>Path.Combine(folder,file);
  string a=Local("云海  ·  现场.wav"),b=Local("云海  ·  修订.wav"),c=Local("单侧满幅.wav"),silence=Local("静音.wav");
  // 手写最小 RIFF/INFO，故意带入不可交付的文件信息。以实际输出字节检查封装时已去掉原始标签。
  void Fixture(string file,int mode){
   const int rate=24000;
   int frames=rate*(mode==1?10:9);
   var rng=new Random(603);
   using var stream=new BinaryWriter(File.Create(file));
   void Id(string s)=>stream.Write(Encoding.ASCII.GetBytes(s));
   Id("RIFF");stream.Write(0);Id("WAVE");Id("fmt ");stream.Write(16);
   stream.Write((short)1);stream.Write((short)2);stream.Write(rate);stream.Write(rate*4);
   stream.Write((short)4);stream.Write((short)16);
   Id("LIST");IdSize("INFO","INAM","私密作者标签");Id("data");stream.Write(frames*4);
   for(int i=0;i<frames;i++){
    double t=i/(double)rate;
    double noise=rng.NextDouble()-.5;
    double pulse=t>=1.2&&t<8.5&&(t-1.2)%.5<.08?.74:.07;
    short value=(short)(noise*pulse*32767);
    if(t<1.2||t>=8.5||mode==3)value=0;
    if(mode==2&&i>=frames-400)value=short.MaxValue;
    stream.Write(value);
    stream.Write((short)(mode switch{1=>-value*.28,2=>0,_=>value*.75}));
   }
   int len=checked((int)stream.BaseStream.Position);stream.Seek(4,SeekOrigin.Begin);stream.Write(len-8);
   void IdSize(string type,string key,string value){
    var bytes=Encoding.UTF8.GetBytes(value);
    stream.Write(12+bytes.Length+bytes.Length%2);Id(type);Id(key);stream.Write(bytes.Length);stream.Write(bytes);
    if(bytes.Length%2==1)stream.Write((byte)0);
   }
  }
  static bool Rejected(Action call){
   try{call();return false;}
   catch(Exception e)when(e is IOException or ArgumentException or InvalidDataException or JsonException or OperationCanceledException){return true;}
  }
  var old=data;var chosen=selected;bool previousNight=night;double w=Width,h=Height;
  async Task Capture(string title){await Task.Delay(275);Shot("60-"+title);}
  try{
   await Task.Run(()=>{Fixture(a,0);Fixture(b,1);Fixture(c,2);Fixture(silence,3);});
   string project=Local("云海 · 项目.rpp");File.WriteAllText(project,"<REAPER_PROJECT 0.1\n>\n");
   var item=new TrackFile{FileName=project,Prints=[a,b],Audio=a,Group="电子"};item.Refresh();
   data=new ShelfData{Volume=0,Items=[item],Motion="静止",Paused30=true,Guided45=true};
   selected=item;night=true;Paint();NormalizeFlow45(data);NormalizeReview45(data);NormalizeListen50(data);
   ok(Rejected(()=>MeasureAudio60(a,new CancellationToken(true))),"取消立即停止测量");
   var first=await Task.Run(()=>MeasureAudio60(a,default));
   var alt=await Task.Run(()=>MeasureAudio60(b,default));
   var side=await Task.Run(()=>MeasureAudio60(c,default));
   var silent=await Task.Run(()=>MeasureAudio60(silence,default));
   ok(first.Tags.Title=="私密作者标签"&&first.Meter.Rate==24000,"识别 WAV 的 INFO 标题及采样率");
   // 仅构建二进制标签头，单测文本读取无需编码任何乐曲。
   using(var comment=new MemoryStream()){
    var name=Encoding.UTF8.GetBytes("ARTIST=合成信号");
    using var output=new BinaryWriter(comment,Encoding.UTF8,true);
    output.Write("fLaC"u8);output.Write(new byte[]{132,0,0,(byte)(name.Length+12)});
    output.Write(0);output.Write(1);output.Write(name.Length);output.Write(name);
    ok(ReadTags60(comment).Artist=="合成信号","读取 FLAC 的 Vorbis Comment 文本");
   }
   using(var id3=new MemoryStream()){
    id3.Write("ID3"u8);id3.Write(new byte[]{4,0,0,0,0,0,14});
    id3.Write("TBPM"u8);id3.Write(new byte[]{0,0,0,4,0,0,3});id3.Write("127"u8);
    ok(ReadTags60(id3).Tempo=="127","读取 ID3v2.4 的速度标签");
    id3.SetLength(13);ok(ReadTags60(id3).Summary=="","标签截断时保留空值");
   }
   ok(Math.Abs(first.Bpm-120)<1&&first.RhythmFit>.7,"定距噪声起音估计 120 BPM");
   ok(silent.Bpm==0&&silent.Key==""&&Risks60(silent).Single().StartsWith("全曲静音"),"静音不推测调性与速度");
   var pitch=new Probe60();pitch.Prepare(48000);
   foreach(var pair in new[]{(261.626,1d),(329.628,.61),(391.995,.77)})pitch.Pitch(pair.Item1,pair.Item2);
   ok(pitch.Tonality().Name=="C 大调","合成的三组频带能量与大调模板匹配");
   ok(Math.Abs(first.Meter.Head-1.2)<.01&&Math.Abs(first.Meter.Tail-.5)<.01,"首尾静音长度与已知夹具一致");
   ok(first.Meter.Correlation>.99&&alt.Meter.Correlation<-.99&&Risks60(alt).Any(s=>s.Contains("相关性")),"识别相反极性的声道");
   ok(Risks60(side).Any(s=>s.Contains("右声道"))&&Risks60(side).Any(s=>s.Contains("尾音"))&&side.Meter.Clips==400,"声道缺失、满幅帧与突然截尾");
   ok(first.Meter.Spectrum.Length==48&&first.Meter.Spectrum.Max()>-90&&Changes60(first,alt).Contains("+1")&&alt.Meter.Integrated<first.Meter.Integrated,"频谱能量、响度差和时长变化");
   RememberMusic60(data,first,"118","C 小调","空间感",true);
   ok(data.AudioShelf50.Single().Group=="空间感"&&LabelFor60(data,first.Digest).Tempo=="118","手动修正并以用途加入跨工程参考曲库");
   ok(Rejected(()=>RememberMusic60(data,first,"-2","","",false))&&LabelFor60(data,first.Digest).Tempo=="118","非法速度不覆盖已确认的资料");
   await RunAnalysisPage();
   async Task RunAnalysisPage(){
    Lab60.Slots[0]=first;Lab60.Slots[1]=alt;SoundLab60();await Capture("审听报告");
    Width=940;Height=640;night=false;Paint();SoundLab60();await Capture("审听报告-窄窗");
    Width=w;Height=h;night=true;Paint();
   }
   var sources=await Task.Run(()=>new[]{PrepareClip60("A",a,3.25,default),PrepareClip60("B",b,1.5,default)});
   ok(Rejected(()=>BuildPacket60(sources,folder,false,default))&&Directory.GetDirectories(folder).Length==0,"未授权不创建任何试听目录");
   ok(Rejected(()=>BuildPacket60(sources,folder,true,new CancellationToken(true)))&&Directory.GetDirectories(folder).Length==0,"取消生成时未留半份交付物");
   ok(Rejected(()=>BuildPacket60([sources[0],sources[0] with{Slot="B"}],folder,true,default)),"同一内容不伪装为两个版本");
   var outcome=await Task.Run(()=>BuildPacket60(sources,folder,true,default));
   var packet=outcome.Packet;item.ReviewPacks60.Add(packet);
   string delivered=outcome.DirectoryName;
   ok(Directory.GetFiles(delivered).Length==3&&File.Exists(Path.Combine(delivered,"index.html")),"只交付 HTML 与 A、B 两份试听副本");
   var html=File.ReadAllText(Path.Combine(delivered,"index.html"));
   ok(!html.Contains("云海")&&!html.Contains(folder)&&!html.Contains(first.Digest)&&!html.Contains("私密作者标签")&&html.Contains(packet.Id),"客户页面不泄露路径、工程名、原始摘要或原标签");
   using(var wav=File.OpenRead(Path.Combine(delivered,"A.wav")))ok(ReadTags60(wav).Summary==""&&AudioHash50(wav.Name)==packet.Clips[0].Preview,"重封装去掉标签并登记试听摘要");
   var mapped=CopyData30(data);
   MapListen50(mapped,p=>p==a?c:p);
   ok(mapped.Items[0].ReviewPacks60[0].Clips[0].PathName==c&&mapped.Items[0].ReviewPacks60[0].Clips[0].Original==first.Digest&&LabelFor60(mapped,first.Digest).Key=="C 小调","迁移只重定位音源路径，保留批次、原始摘要和参考修正");
   Client60.Reset(item);Client60.Files=[a,b];ClientReview60();await Capture("客户审听");
   await PreviewPacket60(item,folder);
   ok(Sheet.IsVisible&&SheetSummary.Text.Contains("本地审听目录")&&SheetText.Text.Contains(a)&&SheetText.Text.Contains(b),"界面先核对授权、两版路径和输出目录");
   DismissSheet(null,null);ok(Directory.GetDirectories(folder).Length==1&&item.ReviewPacks60.Count==1,"取消确认不生成额外交付和登记");
   var row=new ReplyRow60("A",packet.Clips[0].Preview,1275,"优先","检查人声层次与留白。");
   var second=new ReplyRow60("B",packet.Clips[1].Preview,4375,"建议","副歌的空间可以再收一点。");
   byte[] Packet(params ReplyRow60[] rows)=>JsonSerializer.SerializeToUtf8Bytes(new ReplyFile60(1,packet.Id,[..rows]));
   ok(Rejected(()=>ParseReply60(item,Packet(row with{Preview=second.Preview})))&&Rejected(()=>ParseReply60(item,Packet(row with{At=-1})))&&Rejected(()=>ParseReply60(item,Packet(row with{At=999999}))),"拒绝错版本、负时间和越界批注");
   ok(Rejected(()=>ParseReply60(item,Packet(row with{Slot=@"..\A"})))&&Rejected(()=>ParseReply60(item,Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(Packet(row)).Replace("\"Slot\"","\"Path\":\"other\",\"Slot\"")))),"外部反馈不能引入文件路径或附加字段");
   ok(Rejected(()=>ParseReply60(item,Packet(row with{Text=new string('字',801)})))&&Rejected(()=>ParseReply60(item,Packet(Enumerable.Repeat(row,201).ToArray()))),"限制反馈大小与批注条数");
   ok(Rejected(()=>ParseReply60(new TrackFile(),Packet(row))),"批次不能关联到其他工程");
   var json=Local("反馈.json");File.WriteAllBytes(json,Packet(row,second,row));
   var approval=VerifyReply60(SnapshotReplies60(item),json,default);
   ok(approval.Check.Candidates.Count==2&&approval.Check.Duplicate==1&&item.ListenNotes.Count==0,"预览保留优先级并去重，不提前写入批注");
   Client60.Pending=approval;Client60.Picked.Add(approval.Check.Candidates[0].Key);ClientReview60();await Capture("客户反馈复核");
   ok(Rejected(()=>ApplyReplies60(item,approval,Client60.Picked,"反馈变化"))&&item.ListenNotes.Count==0,"确认后反馈文件变化则拒绝导入");
   int added=ApplyReplies60(item,approval,Client60.Picked,approval.Check.Hash);
   ok(added==1&&item.ListenNotes.Single().Time==1.275&&item.ListenNotes.Single().Start==3.25&&CurrentNote45(item.ListenNotes.Single()),"只采纳选中批注，保留文件时间、工程偏移和原音频指纹");
   ok(ApplyReplies60(item,approval,Client60.Picked,approval.Check.Hash)==0&&VerifyReply60(item,json,default).Check.Candidates.Count==1,"重复回传只保留其他未采纳项");
   if(Environment.GetEnvironmentVariable("BOOK60_TEST_BROWSER")=="1"){
    // 此开关仅供独立复测，主联合套件不依赖浏览器或 Python。脚本自身也会检查本轮路径。
    var basePath=Directory.GetParent(root.TrimEnd('\\')).Parent.FullName;
    var info=new ProcessStartInfo("python"){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=basePath,RedirectStandardError=true};
    foreach(var arg in new[]{"-B","-X","utf8",Path.Combine(basePath,"MigrationQA","OfflineReview60.py"),"--live"})info.ArgumentList.Add(arg);
    using var p=Process.Start(info);var errors=p.StandardError.ReadToEndAsync();await p.WaitForExitAsync();
    if(p.ExitCode!=0)throw new IOException(await errors);
    var check=VerifyReply60(item,Local("浏览器反馈.json"),default);
    var both=check.Check.Candidates.Select(c=>c.Key).ToHashSet();
    ok(ApplyReplies60(item,check,both,check.Check.Hash)==2&&item.ListenNotes.Last().PathName==b,"真实离线浏览器导出反馈并由原程序收回");
   }
   ok(AudioHash50(a)==first.Digest&&AudioHash50(b)==alt.Digest,"分析和审听包未写入源音频");
   string moved=Local("新位置.wav");
   File.Move(a,moved);
   try{
    var migrated=CopyData30(data);
    var proof=await Task.Run(()=>InspectFile50(moved,default));
    ok(Rebind50(migrated,a,proof.Sha,proof,true)&&migrated.Items[0].ReviewPacks60.Single().Clips[0].PathName==moved,
      "确认离线同摘要文件的新位置时更新审听批次原路径");
   }finally{File.Move(moved,a);}
   // 替换测试仅覆盖专用的合成夹具。恢复原始字节方便随后在浏览器重放客户页面。
   var previous=File.ReadAllBytes(b);var modified=File.GetLastWriteTimeUtc(b);
   try{
    File.Copy(c,b,true);File.SetLastWriteTimeUtc(b,modified);
    ok(Rejected(()=>VerifyReply60(item,json,default)),"原始音频覆写后不接受原版反馈");
   }finally{File.WriteAllBytes(b,previous);File.SetLastWriteTimeUtc(b,modified);}
  }finally{
   data=old;selected=chosen;Width=w;Height=h;night=previousNight;Paint();HomePage(null,null);Save();
  }
 }
}
#endif
