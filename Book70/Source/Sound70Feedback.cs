// 7.0 批注换版、反馈轮次及导出修改说明。客户反馈与派生复核批注是两件事。
// 只给客户导入的原始记录分配接收时间。换版生成新的批注 ID 和令牌，不重放导入标识或客户时间。
using System.IO;
using System.Windows;
using System.Windows.Controls;
namespace Angel;
public sealed partial class ListenNote {
 public DateTime Received70 {get;set;}
 public string ReplyPacket70 {get;set;}="";
 public string ReplySlot70 {get;set;}="";
 public string ParentNote70 {get;set;}="";
}
public partial class Study {
 static string PublicRevision70(string value){
  value=(value??"").ReplaceLineEndings("\n").Trim();
  if(value.Length>800||value.Any(c=>char.IsControl(c)&&c is not ('\t' or '\n')))throw new IOException("公开说明不超过 800 字，不能含控制字符。");
  // 与公开作品集复用明显本地路径及联系信息的排除条件。用户仍须审阅所有主动提供的文字。
  return PublicText45(value);
 }
 sealed record NoteOffer70(string Id,string Token,string Text,double Was,double Now,double Origin);
 static List<NoteOffer70> MapOffers70(TrackFile item,Timeline70 link){
  List<NoteOffer70> offers=[];
  if(item==null||link.Silent||!link.A.Fresh||!link.B.Fresh)return offers;
  foreach(var source in item.ListenNotes.OrderBy(n=>n.Time)){
   if(source.Done||!IsSource70(source,link.A)||!link.Covered(source.Time)||string.IsNullOrWhiteSpace(source.Text))continue;
   if(item.ListenNotes.Any(n=>n.ParentNote70==source.Id&&n.Fingerprint50==link.B.Report.Digest))continue;
   offers.Add(new(source.Id,source.Token,source.Text,source.Time,link.Map(source.Time),PrintStart45(item,link.B.File)));
  }
  return offers;
 }
 // 检查用户曾看到的建议与当前建议逐项一致。源时间、文字、状态令牌、新版起点变化都要求重审。
 // 整批构造成功之后才一次性加入；确认前不改原批注、偏移、进度或工作台数据。
 static int ApplyOffers70(TrackFile item,Timeline70 link,NoteOffer70[] chosen,bool confirmed){
  if(!confirmed||chosen.Length==0)return 0;
  var now=MapOffers70(item,link).ToHashSet();
  if(chosen.Select(n=>n.Id).Distinct().Count()!=chosen.Length||chosen.Any(o=>!now.Contains(o)))throw new IOException("版次或批注已更改，请重新预览。");
  var additions=chosen.Select(o=>new ListenNote{ParentNote70=o.Id,Fingerprint50=link.B.Report.Digest,
   PathName=link.B.File,Stamp=PrintStamp(link.B.File),Start=o.Origin,Time=o.Now,Text=o.Text,Stage45="待复核"}).ToArray();
  if(!link.A.Fresh||!link.B.Fresh||additions.Any(n=>!CurrentNote45(n)))throw new IOException("音频已变化，请重新读取。");
  item.ListenNotes.AddRange(additions);return additions.Length;
 }
 async Task CommitMapping70(TrackFile item,Timeline70 link,NoteOffer70[] chosen){
  if(!data.Items.Contains(item)||!Write())return;
  var book=data;
  await Busy("核对音频字节与批注版本",async ct=>{
   // 文件可能被同名覆盖并还原时间戳；对两版做完整读取后再回到 UI 线程提交。
   await Task.Run(()=>{
    foreach(var lane in new[]{link.A,link.B})if(AudioHash50(lane.File,ct)!=lane.Report.Digest)throw new IOException("版本内容已改变，未复制任何批注。");
   },ct);
   return ()=>{
    if(data!=book||!data.Items.Contains(item)||Deck70.Link!=link||Deck70.Item!=item||section45!="多版精听")return;
    try{
     int start=item.ListenNotes.Count;
     int count=ApplyOffers70(item,link,chosen,true);
     Save();
     if(!Write()){item.ListenNotes.RemoveRange(start,count);Say("保存失败，已撤回新增批注。");return;}
     CompareSound70();Say("已新增 "+count+" 条待复核批注，原记录保留。");
    }catch(Exception e){Dialog("换版未提交",e.GetBaseException().Message);}
   };
  });
 }
 void CopyPanel70(StackPanel left,StackPanel right,TrackFile item,Timeline70 pair,string code){
  if(item==null){SGroup30(left,"尚未选择工程","换版批注需要先选择所属作品。");return;}
  var offers=MapOffers70(item,pair);
  var group=SGroup30(left,"可复制的批注    /    "+offers.Count,"左侧为 A 文件时刻，右侧为 "+code+" 的估计位置。勾选后还需确认。");
  var selected=new HashSet<NoteOffer70>();
  var confirm=SButton30("核对所选批注",()=>{
   var chosen=offers.Where(selected.Contains).ToArray();
   if(chosen.Length==0){Say("先选择要复制的批注。");return;}
   var text=string.Join("\n",chosen.Select(o=>ClockSound70(o.Was)+" → "+ClockSound70(o.Now)+"   "+o.Text));
   Dialog("确认复制至 "+Path.GetFileName(pair.B.File),"将新增 "+chosen.Length+" 条待复核批注。原版不变，已启用的工作台共享规则继续适用。",
    text,"复制至新版",()=>_=CommitMapping70(item,pair,chosen));
  },true);
  group.Children.Add(confirm);
  if(offers.Count==0)group.Children.Add(SText30("未发现可用的未完成批注。请确认基准版 A、映射范围和原音频状态。"));
  foreach(var entry in offers){
   // 选择只是当前页内的临时确认，不能触发通用 SCheck30 的 Save。
   var check=new CheckBox{Padding=new Thickness(8,0,0,0),Content=ClockSound70(entry.Was)+"      →      "+ClockSound70(entry.Now),Margin=new Thickness(0,9,0,5)};
   check.SetResourceReference(StyleProperty,"pickStyle");
   check.Click+=(_,_)=>{if(check.IsChecked==true)selected.Add(entry);else selected.Remove(entry);confirm.Content="核对所选    "+selected.Count;};
   group.Children.Add(check);group.Children.Add(ReportText60(entry.Text));
   group.Children.Add(SButton30("复听此处",()=>_=LoopSound70(pair,entry.Was,2)));
  }
  var help=SGroup30(right,"先对齐，再复制","只列出 A 版未完成、原文件仍一致且能映射到新版的批注。已产生该版副本的记录会跳过。");
  help.Children.Add(ReportText60(pair.Fixed.Count==0?"当前没有人工锚点。如果剪辑结构变化，请先添加对应时刻。":"当前采用 "+pair.Fixed.Count+" 个锚点，插值区间请复听。","gold"));
  help.Children.Add(SButton30("查看锚点",()=>{Deck70.Pane=1;CompareSound70();}));
  var existing=item.ListenNotes.Where(n=>!string.IsNullOrEmpty(n.ParentNote70)&&n.Fingerprint50==pair.B.Report.Digest).ToArray();
  if(existing.Length==0)return;
  var linked=SGroup30(right,"本版已复制    /    "+existing.Length);
  foreach(var note in existing){
   linked.Children.Add(SButton30(ClockSound70(note.Time)+"    "+note.Stage45,()=>LocateReview45(item,note)));
   linked.Children.Add(ReportText60(note.Text));
  }
 }
 void NotesPanel70(StackPanel left,StackPanel right,TrackFile item,Timeline70 map,string code){
  if(item==null){SGroup30(left,"需要工程","先选择工程，再按版本保存说明。");return;}
  void Show(StackPanel pane,SoundLane70 lane,string index){
   var edits=item.SoundMemos70??=[];
   var memo=edits.LastOrDefault(m=>m?.Digest==lane.Report.Digest);
   var block=SGroup30(pane,index+"    /    "+Path.GetFileName(lane.File),"只保存在书房，按文件内容识别。同名覆盖不会继承此备注。");
   var name=Input40(memo?.Title??"","版次或用途",72);
   var body=Input40(memo?.Body??"","修改范围与复听结论",2400);
   body.AcceptsReturn=true;body.Height=96;body.TextWrapping=TextWrapping.Wrap;body.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
   block.Children.Add(Labeled40("版本名称",name));block.Children.Add(Labeled40("修改说明",body));
   block.Children.Add(SButton30("保存本版说明",()=>{
    if(!lane.Fresh||!data.Items.Contains(item)){Say("文件已变更，请重新读取。");return;}
    edits.RemoveAll(m=>m==null||m.Digest==lane.Report.Digest);
    if(name.Text.Trim()!=""||body.Text.Trim()!="")edits.Add(new(lane.Report.Digest,name.Text.Trim(),body.Text.Trim()));
    Save();Say("本版备注已更新。客户页面只包含另行确认的公开说明。");
   },true));
  }
  Show(left,map.A,"A");Show(right,map.B,code);
 }
 // 6.0 的 SourceReply60 只有防重键，无法可靠还原是第几轮。保留“未分轮次”而不按相同文件猜测。
 static IEnumerable<ListenNote> ReceivedList70(TrackFile item,string packet)=>item.ListenNotes
  .Where(n=>!string.IsNullOrEmpty(n.SourceReply60)&&
   (packet==""||(packet=="?"?!item.ReviewPacks60.Any(p=>p.Id==n.ReplyPacket70):n.ReplyPacket70==packet)))
  .OrderBy(n=>n.Done).ThenBy(n=>n.Time);
 static IEnumerable<ListenNote> ChildList70(TrackFile item,ListenNote initial){
  // 允许 A→B→C 连续换版。损坏数据中的意外循环不可令界面死锁。
  var queue=new Queue<string>();var seen=new HashSet<string>{initial.Id};queue.Enqueue(initial.Id);
  while(queue.TryDequeue(out var id)){
   foreach(var n in item.ListenNotes.Where(n=>n.ParentNote70==id)){
    if(!seen.Add(n.Id))continue;
    queue.Enqueue(n.Id);yield return n;
   }
  }
 }
 // 只有主动选择、二次预览的单条处理结果才进入下一轮对外草稿。后台不复制客户身份、
 // 本机路径、工程名或未选择的同批反馈。最终交付还会再次显示完整对外说明。
 void OfferPublic70(TrackFile song,ListenNote note){
  if(!data.Items.Contains(song)||!song.ListenNotes.Contains(note))return;
  if(Client60.Item!=null&&Client60.Item!=song&&
     (Client60.Pending!=null||Client60.Files.Any(x=>x!="")||Client60.Recap!="")){
   Say("其他作品还有审听草稿，请先到客户审听页处理。");return;
  }
  string candidate=ClockSound70(note.Time)+"    "+note.Stage45+"    "+note.Text;
  string recap=PublicRevision70(string.Join("\n",new[]{Client60.Item==song?Client60.Recap:"",candidate}.Where(v=>!string.IsNullOrEmpty(v))));
  Dialog("加入下一轮公开说明","请确认下列内容可交给合作方。现在只会存入临时草稿，生成审听目录前仍可修改。",recap,"加入草稿",()=>{
   if(!data.Items.Contains(song)||!song.ListenNotes.Contains(note))return;
   if(Client60.Item!=song)Client60.Reset(song);
   Client60.Recap=recap;Say("已加入公开说明草稿。点击客户审听可编辑或清空。");
  });
 }
 void FeedbackSound70(){
  var deck=Deck70;var song=deck.Item;
  Panel45("反馈轮次","批次按本机生成顺序排列。修改状态跟随对应音频文件，换版后保留上轮反馈。");
  void Exchange(){
   if(Client60.Item!=song)Client60.Reset(song);ClientReview60();
  }
  var page=Head40(SettingsRoot,"反馈轮次",SongSelector70(FeedbackSound70),SButton30("多版精听",CompareSound70),SButton30("客户审听",Exchange,true));
  var split=Split40(.84,1.42);page.Children.Add(split);
  var left=new StackPanel();var right=new StackPanel();Side40(split,Scroll40(left),0);Side40(split,Scroll40(right),1);
  if(song==null){SGroup30(left,"先收录作品","在工程库添加一份工程后即可查看轮次。");return;}
  string key=deck.Round;
  var rounds=song.ReviewPacks60;
  var top=SGroup30(left,song.CardTitle30,Prefer40(song.Client40,song.Dossier.Client,"个人作品")+"    /    "+rounds.Count+" 轮审听");
  void Choose(string id){deck.Round=id;FeedbackSound70();}
  top.Children.Add(SButton30("全部原始反馈    "+ReceivedList70(song,"").Count(),()=>Choose(""),key==""));
  if(ReceivedList70(song,"?").Any())top.Children.Add(SButton30("未分轮次",()=>Choose("?"),key=="?"));
  foreach(var packet in rounds.AsEnumerable().Reverse()){
   string title=$"第 {rounds.IndexOf(packet)+1:D2} 轮    /    {packet.Created:MM.dd   HH:mm}";
   var block=SGroup30(left,title);
   var notes=ReceivedList70(song,packet.Id).ToList();
   foreach(var clip in packet.Clips)block.Children.Add(ReportText60(clip.Slot+"    "+Path.GetFileName(clip.PathName),"sub"));
   block.Children.Add(SButton30($"查看本轮    {notes.Count(n=>!n.Done)} / {notes.Count} 待办",()=>Choose(packet.Id),key==packet.Id));
   if(!string.IsNullOrEmpty(packet.PublicRevision70))block.Children.Add(ReportText60(packet.PublicRevision70,"gold"));
  }
  var rows=ReceivedList70(song,key).ToList();
  if(rows.Count==0){SGroup30(right,"尚未收到此范围的反馈","选择「客户审听」寄出版本或收回客户下载的 JSON。生成下一轮时，可在公开说明栏写明上次修改情况。");return;}
  int offset=0;
  void More(){
   foreach(var original in rows.Skip(offset).Take(24)){
    int round=rounds.FindIndex(p=>p.Id==original.ReplyPacket70)+1;
    string caption=round==0?"未分轮次":"第 "+round+" 轮    /    "+original.ReplySlot70;
    var card=SGroup30(right,caption+"    ·    "+ClockSound70(original.Time),Path.GetFileName(original.PathName)+
     (original.Received70==default?"":"    ·    "+original.Received70.ToString("yyyy.MM.dd HH:mm")+"  收到"));
    card.Children.Add(ReportText60(original.Text,"ink",15,true));
    void Actions(ListenNote n){
     var stage=SButton30(n.Stage45+"   ▾",null);
     stage.Click+=(_,_)=>Menu(stage,["待处理","已修改","待复核","已完成"],s=>{
      if(!data.Items.Contains(song)||!song.ListenNotes.Contains(n)||!CurrentNote45(n)){Say("无法确认音频版本，请先核对。");return;}
      SetStage45(n,s);Save();FeedbackSound70();
     });
     card.Children.Add(SBar30(stage,SButton30("定位复听",()=>LocateReview45(song,n)),SButton30("公开草稿",()=>OfferPublic70(song,n)),SButton30("与新版对照",()=>{
      if(!CurrentNote45(n)){Say("原版已离线、变化或尚未核验。请先核对。");return;}
      var f=InputAudio60(this,"选择要复核的新版");
      if(f=="")return;
      if(eq(f,n.PathName)){Say("请选择不同版本。");return;}
      void Compare(){deck.Clear();CompareSound70();_=AddSources70([n.PathName,f]);}
      if(deck.Lanes.Count>0)Dialog("更换对照组","已有临时精听内容将清空，已保存的记录保留。","","更换并读取",Compare);else Compare();
     })));
    }
    Actions(original);
    foreach(var child in ChildList70(song,original)){
     card.Children.Add(ReportText60("↳    "+Path.GetFileName(child.PathName)+"    /    "+ClockSound70(child.Time),"gold"));
     if(child.Text!=original.Text)card.Children.Add(ReportText60(child.Text));
     Actions(child);
    }
   }
   offset+=24;
   if(offset<rows.Count){
    var more=SButton30("更多反馈",null);more.Click+=(_,_)=>{right.Children.Remove(more);More();};right.Children.Add(more);
   }
  }
  More();
 }
}
