// A/B 的试听算法。响度比较按共同片段的均方根计算，只衰减较响的一版，不提升较轻的一版。
// 文件从不改写。时间批注使用原文件坐标，播放、区间循环与进度条使用共同区间内的相对坐标。
using System.IO;
using System.Windows;
using NAudio.Wave;
namespace Angel;
public partial class Study {
 sealed partial class ListeningRoom30 {
  bool blind,flip,matched;
  bool ShownB=>switchB^flip;
  double shift,loopFrom,loopTo,dragAnchor=-1;
  double BaseA=>Math.Max(0,-shift);
  double BaseB=>Math.Max(0,shift);
  double LaneBase=>switchB?BaseB:BaseA;
  bool Looping=>loopTo-loopFrom>=.1;
  ListenPair40 pair;
  CancellationTokenSource matching;
  float gainA=1,gainB=1;

  void SelectVisible(bool b)=>SelectLane(b^flip);
  void ClearPair40(){
   matching?.Cancel();matching=null;
   blind=flip=matched=false;gainA=gainB=1;
   pair=null;shift=0;loopFrom=loopTo=0;dragAnchor=loopAnchor=-1;
   noteAnchor=null;
   RenderMarks(false);
  }
  double Common(double offset)=>Math.Min(aLength-Math.Max(0,-offset),bLength-Math.Max(0,offset));
  bool LoadPair40(double aSeconds){
   span=aLength;
   if(B!=null){
    pair=State.Pairs.FirstOrDefault(p=>(p.A==A.Key&&p.B==B.Key)||(p.B==A.Key&&p.A==B.Key));
    bool reversed=pair?.B==A.Key;
    if(pair!=null&&pair.StampA45!=""&&(pair.StampA45!=(reversed?stampB45:stampA45)||pair.StampB45!=(reversed?stampA45:stampB45))){
     owner.Say("导出已覆盖，旧版对照记录保留在历史中。请重新确认偏移。");pair=null;
    }
    // 共用时钟取工程秒数。A 文件时刻 + A 起点 = B 文件时刻 + B 起点。
    bool sameOrigins=pair!=null&&
     (pair.OriginA45??0)==(reversed?originB45:originA45)&&
     (pair.OriginB45??0)==(reversed?originA45:originB45);
    var old=sameOrigins&&(pair.Manual45||pair.Offset!=0)?(reversed?-pair.Offset:pair.Offset):originA45-originB45;
    // 重导出后时长可能变化。只在本次试听忽略已越界的旧偏移，不改用户记录。
    if(double.IsFinite(old)&&Common(old)>=.1)shift=old;
    else if(old!=0)throw new IOException("两版没有重叠的工程时间。已暂停，请先核对起点。");
    span=Common(shift);
   }
   start=aSeconds>=BaseA+span?0:Math.Max(0,aSeconds-BaseA);
   return aSeconds>=BaseA&&aSeconds<BaseA+span;
  }
  void EnsurePair(){
   if(pair!=null||B==null)return;
   RememberFile(A);RememberFile(B);
   pair=new ListenPair40{A=A.Key,B=B.Key,StampA45=stampA45,StampB45=stampB45};
   State.Pairs.Insert(0,pair);
  }
  void SaveChoice(string key,string memo){
   if(B==null||!ready)return;
   EnsurePair();pair.Preferred=key;pair.Memo=memo.Trim();
   owner.Save();
  }
  bool ApplyShift(double seconds){
   if(!ready||B==null||blind||!double.IsFinite(seconds)||Common(seconds)<.1){
    owner.Say("请留下至少 0.1 秒共同区间。正数跳过 B 的开头，负数跳过 A 的开头。");return false;
   }
   bool playing=Playing;
   double original=start+BaseA;
   Release();EndMatch();ClearLoop40();
   shift=seconds;span=Common(shift);start=Math.Clamp(original-BaseA,0,Math.Max(0,span-.1));
   EnsurePair();pair.Offset=pair.A==A.Key?seconds:-seconds;pair.Manual45=true;
   pair.OriginA45=pair.A==A.Key?originA45:originB45;
   pair.OriginB45=pair.A==A.Key?originB45:originA45;
   owner.Save();
   SelectLane(switchB);if(playing)Toggle();
   return true;
  }
  void SetBlind(bool on){
   if(!ready||B==null||blind==on)return;
   // 每次进入都重新抽签，以显示 A 开场。按钮和键盘用同一映射，偏好按真实版本 ID 保存。
   // 切回普通模式保持正在听的真实音轨不变，便于直接核对自己的判断。
   blind=on;flip=on&&Random.Shared.Next(2)==1;blindVoted=false;
   noteAnchor=null;
   if(on){owner.RetireMoment40();ShowPanel(2);owner.Say("盲听中    ·    使用 A / B 切换，选定偏好后揭晓。");}
   else{
    if(lastLogged==Audible.Key&&!Audible.Local)owner.Log40("试听",Audible.Item);
    owner.Say("已揭晓    ·    "+(pair?.Preferred==A.Key?"偏好 A":pair?.Preferred==B.Key?"偏好 B":"未记录偏好"));
   }
   SelectLane(on?flip:switchB);
  }
  // 均方根采用实际解码的数据。静音、非有限样本和损坏文件不可作分母，避免噪底被抬起。
  static double Rms(string path,double begin,double seconds,double fullDuration,CancellationToken ct){
   ct.ThrowIfCancellationRequested();
   // 无偏移且完整覆盖整曲时复用波形扫描得到的 RMS。两个长度不等或有偏移的版本
   // 仍需对重叠区间单独计算，避免多出的片头静音或片尾改变对比音量。
   if(begin==0&&Math.Abs(seconds-fullDuration)<1e-7)return PeakData45(path,ct).rms;
   using var source=Decode(path);
   if(begin>0)source.CurrentTime=TimeSpan.FromSeconds(begin);
   var samples=source.ToSampleProvider();
   var format=samples.WaveFormat;
   long remaining=(long)Math.Floor(seconds*format.SampleRate)*format.Channels;
   double sum=0;long count=0;
   var block=new float[4096*format.Channels];
   while(remaining>0){
    ct.ThrowIfCancellationRequested();
    int n=samples.Read(block,0,(int)Math.Min(remaining,block.Length));if(n<=0)break;
    for(int i=0;i<n;i++)if(float.IsFinite(block[i])){double x=block[i];sum+=x*x;count++;}
    remaining-=n;
   }
   return count==0?0:Math.Sqrt(sum/count);
  }
  static (float a,float b) Levels(double a,double b){
   if(!double.IsFinite(a)||!double.IsFinite(b)||a<1e-7||b<1e-7)
    throw new InvalidDataException("至少一版接近静音，请检查导出。");
   return ((float)Math.Min(1,b/a),(float)Math.Min(1,a/b));
  }
  void EndMatch(){
   matching?.Cancel();matching=null;matched=false;
   gainA=gainB=1;
   RefreshGain50();
  }
  async Task Match40(){
   if(dead||!ready||B==null)return;
   if(matched||matching!=null){EndMatch();SelectLane(switchB);return;}
   var pathA=A.Audio;var pathB=B.Audio;var a0=BaseA;var b0=BaseB;var seconds=span;
   double totalA=aLength,totalB=bLength;
   // 独立解码器只用于后台测量，避免争用设备拉取线程。中途换歌、改偏移或离页后不能回填旧增益。
   using var pending=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token,loading.Token);
   matching=pending;var ct=pending.Token;
   owner.Say("正在测量共同区间 RMS。完成前保持原音量，完成后只衰减较响版本。");
   RefreshPanel40();
   try{
    var gains=await Task.Run(()=>Levels(Rms(pathA,a0,seconds,totalA,ct),Rms(pathB,b0,seconds,totalB,ct)),ct);
    if(ct.IsCancellationRequested||matching!=pending||dead)return;
    if(!ValidSources45())throw new IOException("文件已被替换，请重新选择。");
    (gainA,gainB)=gains;matched=true;owner.Say("已应用 RMS 衰减，仅影响本机试听。");
    RefreshGain50();
   }catch(OperationCanceledException){}
   catch(Exception ex){if(!ct.IsCancellationRequested)owner.Say(blind?"无法匹配音量，请核对两份导出。":"音量匹配未启用    "+ex.Message);}
   finally{
    if(matching==pending){matching=null;if(!dead)SelectLane(switchB);}
   }
  }
  bool SetLoop40(double a,double b){
   double left=Math.Max(0,Math.Min(a,b)),right=Math.Min(span,Math.Max(a,b));
   if(!ready||!double.IsFinite(left+right)||right-left<.1){
    owner.Say("循环区间需至少 0.1 秒。按住 Shift 拖动波形即可选区。");return false;
   }
   loopAnchor=-1;loopFrom=left;loopTo=right;SeekTo(loopFrom);
   RenderMarks();Controls40();owner.Say("循环    "+Precise(left)+"  —  "+Precise(right)+"    ·    点击区间外的波形可退出。");
   return true;
  }
  void ClearLoop40(){loopAnchor=-1;loopFrom=loopTo=0;RenderMarks();Controls40();}
  void StopLoop40(){ClearLoop40();SeekTo(start);}
  ListenNote40 AddNote40(ListenTrack30 track,double seconds,string text){
   if(!ready||track==null||string.IsNullOrWhiteSpace(text)||!double.IsFinite(seconds)||seconds<0)return null;
   RememberFile(track);
   var note=new ListenNote40{Key=track.Key,At=seconds,Text=text.Trim()};
   if(!PublishNote45(track,note))return null;
   State.Notes.Add(note);owner.Save();RenderMarks();return note;
  }
  void EraseNote(ListenNote40 note){
   if(Audible?.Local==false&&!string.IsNullOrEmpty(note.NoteId45)){
    Audible.Item.ListenNotes.RemoveAll(n=>n.Id==note.NoteId45);owner.SyncStudy(Audible.Item);
   }
   State.Notes.RemoveAll(v=>ReferenceEquals(v,note)||!string.IsNullOrEmpty(note.NoteId45)&&v.NoteId45==note.NoteId45);
   owner.Save();RenderMarks();RefreshPanel40();
  }
  // 批注转待办后是独立记录。删除批注不等于取消待办，也不会重复添加同名同时间任务。
  bool ToTask(ListenNote40 note){
   var file=owner.data.Items.FirstOrDefault(x=>"p:"+x.ProjectId==note.Key.Split('@')[0]);
   if(file==null){owner.Say("本地音频没有对应的工程待办。");return false;}
   var stored=file.ListenNotes.FirstOrDefault(x=>x.Id==note.NoteId45);
   if(stored==null||!CurrentNote45(stored)){owner.Say("旧版批注需先核对当前导出。");return false;}
   string task="试听 "+Precise(stored.Start+stored.Time)+"  "+note.Text;
   if(file.ProjectTasks.Any(t=>t.Name==task)){owner.Say("这条批注已转为工程待办。");return false;}
   file.ProjectTasks.Add(new ProjectTask30{Name=task});owner.Save();
   owner.Say("已加到「"+file.Title+"」待办。");return true;
  }
  void JumpNote(ListenNote40 note){
   if(Audible?.Key!=note.Key)return;
   double relative=note.At-LaneBase;
   if(relative<0||relative>=span){owner.Say("该批注不在当前区间内，请退出对照或核对导出。");return;}
   SeekTo(relative);
  }
 }
}
