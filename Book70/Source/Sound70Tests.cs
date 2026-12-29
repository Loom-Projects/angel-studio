#if DEBUG
// 从独立 Book70 的 Tests.cs 执行。只创建可丢弃的测试工程、非音乐随机噪声和虚拟清单。
// 真实 WPF 切页、导出和复听读头都要运行；不发声、不打开外部应用或修改真实书房。
using System.IO;
using System.Text;
using System.Text.Json;
namespace Angel;
public partial class Study {
 async Task TestSound70(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-",StringComparison.OrdinalIgnoreCase))throw new IOException("必须从本轮隔离调试目录运行审听测试。");
  var dir=Path.Combine(root,"SoundFixtures70");if(Directory.Exists(dir))throw new IOException("禁止复用现有夹具。");
  Directory.CreateDirectory(dir);string Here(string name)=>Path.Combine(dir,name);
  string a=Here("远 岸   ·   初版.wav"),b=Here("远 岸   ·   第二版.wav"),c=Here("远 岸   ·   第三版.wav"),d=Here("远 岸   ·   第四版.wav");
  string silent=Here("留白.wav");
  // 使用固定随机种子创建具有能量起伏的宽带信号。B 在原文件第 6 秒处插入 1 秒静音，
  // 开头同时多 0.4 秒静音。由此分别检验局部结构变化与全局起点偏差。
  void Noise(string file,int version){
   const int rate=24000;
   int delay=version==1?rate*2/5:0,extra=version==1?rate:0;
   int frames=rate*12+extra+delay;
   var rng=new Random(702);var shape=new Random(947);
   var blocks=Enumerable.Range(0,12*50).Select(i=>.01+shape.NextDouble()*.50).ToArray();
   using var stream=new BinaryWriter(File.Create(file));
   void Tag(string s)=>stream.Write(Encoding.ASCII.GetBytes(s));
   Tag("RIFF");stream.Write(frames*4+36);Tag("WAVE");Tag("fmt ");stream.Write(16);
   stream.Write((short)1);stream.Write((short)2);stream.Write(rate);stream.Write(rate*4);stream.Write((short)4);stream.Write((short)16);
   Tag("data");stream.Write(frames*4);
   for(int i=0;i<frames;i++){
    var j=i-delay;
    if(j>=rate*6&&j<rate*6+extra)j=-1;else if(j>=rate*6+extra)j-=extra;
    double gain=j<rate/5||version==4?0:blocks[j/(rate/50)];
    double noise=(rng.NextDouble()-.5)*gain;
    short left=(short)(noise*32767*(version==3?.55:1));
    short right=(short)(left*(version switch{1=>-.92,2=>.22,3=>.41,_=>.86}));
    stream.Write(left);stream.Write(right);
   }
  }
  static bool Denied(Action action){
   try{action();return false;}
   catch(Exception e)when(e is IOException or InvalidDataException or ArgumentException or OperationCanceledException){return true;}
  }
  var prior=data;var focus=selected;double oldWidth=Width,oldHeight=Height;bool oldTheme=night;
  async Task Capture(string name){await Task.Delay(190);Shot("70-"+name);}
  try{
   Width=1296;Height=846;night=true;Paint();
   await Task.Run(()=>{Noise(a,0);Noise(b,1);Noise(c,2);Noise(d,3);Noise(silent,4);});
   string project=Here("远岸 · 片尾.rpp");File.WriteAllText(project,"<REAPER_PROJECT 0.1\n>\n");
   var song=new TrackFile{FileName=project,Audio=a,Prints=[a,b,c,d],Group="影视",Client40="灯塔放映室"};song.Refresh();
   data=new(){Items=[song],Paused30=true,Motion="静止",Volume=0,Guided45=true};
   selected=song;NormalizeFlow45(data);NormalizeReview45(data);NormalizeListen50(data);
   var deck=Deck70;deck.Reset(song);
   ok(Denied(()=>ReadLane70(a,new CancellationToken(true))),"已取消的多版分析不读取文件");
   var files=new[]{a,b,c,d,silent};
   var all=await Task.Run(()=>files.Select(f=>ReadLane70(f,default)).ToArray());
   ok(all.All(l=>l.Fresh)&&all[0].Energy.Length==600&&all[1].Peak.Length==670,"二十毫秒全曲波形与内容摘要");
   Append70(deck,all[0],[]);
   var proposal=Suggest70(new(all[0],all[1]),default);
   var link=Append70(deck,all[1],proposal);
   ok(Math.Abs(link.Lead-.4)<.001&&Math.Abs(link.Map(3)-3.4)<.001,"自动识别前导静音差，保留两版文件时间");
   ok(proposal.Any(k=>Math.Abs(k.B-k.A-.4)<.025)&&proposal.Any(k=>Math.Abs(k.B-k.A-1.4)<.025),"结构插入前后都能给出对应时刻");
   ok(Regions70(link).Count>0&&link.Fixed.Count==0,"局部能量差提示不会自动采用锚点");
   ok(Suggest70(new(all[4],all[0]),default).Count==0&&new Timeline70(all[4],all[0]).Silent,"全静音版本不猜测段落");
   ok(Denied(()=>Append70(deck,all[0],[]))&&deck.Lanes.Count==2,"重复音频不会清空现有比较");
   Append70(deck,all[2],[]);Append70(deck,all[3],[]);deck.Active=0;
   ok(deck.Lanes.Count==4&&Denied(()=>Append70(deck,all[4],[])),"四版同屏，超额版本明确拒绝");
   ok(all[1].Level.Correlation<-.9&&all[0].Level.Correlation>.9&&all[2].Report.Probe.R<all[2].Report.Probe.L-10,"区分反相声道和左右电平变化");
   CompareSound70();await Capture("多版精听");
   ok(link.Accept(new(2,2.4))&&link.Accept(new(5.8,6.2))&&link.Accept(new(6.2,7.6))&&link.Accept(new(9,10.4)),"手工标定插入段前后的两组锚点");
   ok(!link.Accept(new(2,3))&&!link.Accept(new(6,6))&&!link.Accept(new(-1,0))&&!link.Accept(new(7,double.NaN)),"阻止同刻、多义、逆序及非法锚点");
   ok(Math.Abs(link.Map(4)-4.4)<1e-6&&Math.Abs(link.Map(8)-9.4)<1e-6&&Math.Abs(link.Map(11)-12.4)<1e-6,"按相邻锚点映射，首尾延续最近偏移");
   var clipped=new Timeline70(all[1],all[0]);
   ok(!clipped.Covered(.1)&&Denied(()=>clipped.Window(.1,1))&&Denied(()=>link.Window(4,.02)),"无交集和过短循环不误跳到文件开头");
   RememberCurve70(song,link);
   var roundTrip=CopyData30(data);var restored=new Timeline70(all[0],all[1]);
   ok(RestoreCurve70(roundTrip.Items[0],restored)&&restored.Fixed.Count==4&&!RestoreCurve70(roundTrip.Items[0],new(all[0],all[2])),"双端摘要相同才恢复已保存的锚点");
   deck.Cursor=8;deck.Pane=1;CompareSound70();await Capture("结构锚点");
   var window=link.Window(8,.5);
   ok(Math.Abs(window.shift-1.4)<1e-6&&Math.Abs(window.from-7.5)<1e-6,"局部复听精确定位新版原速区间");
   using(var reader=new PairReader30(a,b,window.from,window.shift,window.from,window.to)){
    var buffer=new float[44100*2*2];reader.Alternate=true;
    ok(reader.Read(buffer,0,buffer.Length)==buffer.Length&&buffer.Any(s=>s!=0)&&reader.Position<=window.to+.001,"双版原速循环跨过边界后继续提供样本");
   }
   int pairs=data.Listening40.Pairs.Count;
   await LoopSound70(link,8,.5);
   ok(room30!=null&&room30.VerifiedLoop70&&data.Listening40.Pairs.Count==pairs,"真实留声室局部循环已就绪，未启动设备或覆盖手调偏移");
   LeaveListen30();
   // 将客户反馈放回与寄出一致的正式音频摘要。对照修改与复核均以独立批注 ID 存在。
   var ca=PrepareClip60("A",a,1.25,default);var cb=PrepareClip60("A",b,.6,default);
   var packet=BuildPacket60([ca],dir,true,default).Packet;
   var next=BuildPacket60([cb],dir,true,default,"已调整结尾空间。<br>仅作普通文字");
   song.ReviewPacks60.AddRange([packet,next.Packet]);
   var page=File.ReadAllText(Path.Combine(next.DirectoryName,"index.html"));
   ok(page.Contains("book.recap")&&page.Contains("recap")&&!page.Contains("<br>仅作普通文字")&&!page.Contains(dir),"客户页面仅携带确认的处理摘要并转义标记");
   ok(Denied(()=>PublicRevision70(project))&&Denied(()=>PublicRevision70("test@example.org"))&&Denied(()=>PublicRevision70(new string('x',801))),"公开修改说明排除本地路径、邮箱和超长输入");
   void Receive(ReviewPacket60 p,int time,string text){
    var row=new ReplyRow60("A",p.Clips[0].Preview,time,"优先",text);
    var json=Here("反馈-"+p.Id+".json");
    File.WriteAllBytes(json,JsonSerializer.SerializeToUtf8Bytes(new ReplyFile60(1,p.Id,[row])));
    var proof=VerifyReply60(SnapshotReplies60(song),json,default);
    ApplyReplies60(song,proof,proof.Check.Candidates.Select(n=>n.Key).ToHashSet(),proof.Check.Hash);
   }
   Receive(packet,8000,"尾声前的停顿再长一点。");Receive(next.Packet,9400,"请再听一次，确认衔接。");
   var source=song.ListenNotes.First();
   ok(source.ReplyPacket70==packet.Id&&source.Received70!=default&&ReceivedList70(song,packet.Id).Count()==1,"新增反馈带接收时刻、轮次和版本");
   Receive(packet,8000,"尾声前的停顿再长一点。");
   ok(song.ListenNotes.Count==2,"同一轮次反馈重复回传只收一次");
   song.ListenNotes.Add(new(){SourceReply60="旧反馈",PathName=a,Text="请核对前奏片段。",Stamp=PrintStamp(a),Time=1});
   ok(ReceivedList70(song,"?").Single().Received70==default,"无法溯源的旧记录不虚构轮次和接收日期");
   var picks=MapOffers70(song,link).Where(o=>o.Id==source.Id).ToArray();
   ok(picks.Length==1&&Math.Abs(picks[0].Now-9.4)<1e-6&&ApplyOffers70(song,link,picks,false)==0,"只预览不改变任何原始批注");
   deck.Pane=2;CompareSound70();await Capture("批注换版");
   SetStage45(source,"已修改");
   ok(Denied(()=>ApplyOffers70(song,link,picks,true))&&song.ListenNotes.Count==3,"跨确认窗口的旧状态令牌不能提交");
   picks=MapOffers70(song,link).Where(o=>o.Id==source.Id).ToArray();
   ok(ApplyOffers70(song,link,picks,true)==1&&Denied(()=>ApplyOffers70(song,link,picks,true)),"显式确认只复制一次到目标版本");
   var child=ChildList70(song,source).Single();
   ok(child.Stage45=="待复核"&&child.PathName==b&&child.Received70==default&&child.Id!=source.Id&&source.PathName==a&&source.Time==8,"新版复核独立留痕，不改旧版或重复统计客户反馈");
   next.Packet.PublicRevision70="已调整结尾空间。请复听尾声前的停顿。";FeedbackSound70();await Capture("反馈轮次");
   deck.Pane=3;CompareSound70();ok(section45=="多版精听","修改说明界面可打开");
   var kits=Defaults70();ok(kits.Count==6&&kits.SelectMany(k=>k.Rules).All(ValidSpec70),"流行、术曲、影视、游戏音效、游戏音乐和管弦预设规格有效");
   var target=kits.Single(k=>k.Name=="影视配乐");
   ok(AddKit70(song,target)==target.Rules.Count&&AddKit70(song,target)==0,"补充预设保留已有条目并避免重复");
   var main=song.Outputs40[0];main.Source=a;main.Rate=24000;main.Bits=16;main.Measure70=true;
   main.Target70=all[0].Level.Integrated;main.Ceiling70=0;main.Tolerance70=.1;
   ok(Examine40(main,song).Pass,"按文件实测目标核对 LUFS 和真峰值");
   main.Target70+=5;ok(!Examine40(main,song).Pass,"拒绝响度偏离目标的交付");
   main.Target70-=5;main.Ceiling70=-60;ok(!Examine40(main,song).Pass,"超过真峰值上限拒绝交付");main.Ceiling70=0;
   main.Final70=true;ok(!Examine40(main,song).Pass,"缺定稿摘要不允许标记通过");
   song.Approved=a;song.ApprovedStamp=PrintStamp(a);song.ApprovedFingerprint50=all[0].Report.Digest;
   var verdict=Examine40(main,song);
   ok(verdict.Pass&&SameExam70(main,verdict,song),"定稿路径、版本戳和内容摘要全部匹配");
   song.Approved=c;ok(!SameExam70(main,verdict,song),"更换定稿后不显示旧通过徽记");song.Approved=a;
   var kit=NewKit70("节目 A",song.Outputs40);
   ok(kit.Rules.All(r=>r.Source=="")&&kit.Rules[0].Final70&&kit.Rules[0].Measure70,"自定义预设带核验规则但无源路径");
   data.DeliveryKits70.Add(kit);
   var cue=song.Outputs40[1];cue.Source=Here("Cue 表.csv");File.WriteAllText(cue.Source,"序号,开始,时长\n01,0,12");
   var bad=new Output40{Source=Here("总谱.pdf"),Format="PDF",Label="总谱"};File.WriteAllText(bad.Source,"错误的文件头");
   ok(Examine40(cue).Pass&&!Examine40(bad).Pass,"配套文本可交付，伪装 PDF 拒绝");
   ok(Denied(()=>Assemble40("不完整清单",song.Outputs40.ToArray(),dir,default,null,song)),"未满足全部条目不会发布成品目录");
   var shipment=Assemble40("交付演练",[main,cue],dir,default,null,song);
   ok(AudioHash50(Path.Combine(shipment,Path.GetFileName(a)))==all[0].Report.Digest&&File.ReadAllText(Path.Combine(shipment,"交付清单.txt")).Contains("LUFS"),"核验同一份成品和清单记录的技术规格");
   deck.Profile=target.Name;DeliverySound70();await CheckKit70(song);await Capture("交付预检");
   RequirementPage40(song,main,true);ok(DeliveryRoot40.IsVisible,"从专业清单能进入可见的技术规格表");await Capture("交付技术规格");
   Width=940;Height=650;night=false;Paint();DeliverySound70();await Capture("交付预检-窄窗");
   data=new(){Items=[],Paused30=true,Motion="静止",Volume=0,Guided45=true};selected=null;
   Append70(Deck70,all[0],[]);Append70(Deck70,all[1],[]);
   CompareSound70();ok(Deck70.Lanes.Count==2&&Deck70.Item==null,"无工程时重绘不会清空独立音频对照");
   data=new(){Items=[song],Paused30=true,Motion="静止",Volume=0,Guided45=true};selected=song;
   var originalTime=File.GetLastWriteTimeUtc(a);
   // 只覆盖一次性噪声夹具以模拟同名重导出，强摘要必须阻止交付。
   File.Copy(c,a,true);File.SetLastWriteTimeUtc(a,originalTime);
   ok(!Examine40(main,song).Pass&&!all[0].Fresh&&MapOffers70(song,link).Count==0,"同名同长度同时间戳替换仍不能迁移或交付");
   ok(AudioHash50(b)==all[1].Report.Digest&&File.ReadAllText(project)=="<REAPER_PROJECT 0.1\n>\n","第二版和测试工程始终只读");
  }finally{
   LeaveListen30();data=prior;selected=focus;night=oldTheme;Width=oldWidth;Height=oldHeight;Paint();HomePage(null,null);Save();
  }
 }
 sealed partial class ListeningRoom30 {
  public bool VerifiedLoop70=>ready&&Looping&&!Playing&&B!=null;
 }
}
#endif
