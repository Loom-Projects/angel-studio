// 客户审听界面。生成与收回分两段确认，默认空白选择。版本只来自当前工程或用户主动选中的文件。
// 离开页面保留本次书房的选择，换库不复用委托、文件或授权。共享依旧遵循原有每份工程的独立授权。
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Runtime.CompilerServices;
namespace Angel;
public partial class Study {
 sealed class ReviewState60 {
  public TrackFile Item;
  public string Recap="";
  public string[] Files=["",""];
  public ReplyApproval60 Pending;
  public HashSet<string> Picked=[];
  public void Reset(TrackFile item){
   Item=item;Recap="";Files=["",""];Pending=null;Picked.Clear();
  }
 }
 readonly ConditionalWeakTable<ShelfData,ReviewState60> reviews60=new();
 ReviewState60 Client60=>reviews60.GetValue(data,_=>new());
 bool SameProject60(TrackFile item)=>item!=null&&data.Items.Contains(item)&&Client60.Item==item&&section45=="客户审听";
 void ChooseReviewProject60(Button anchor){
  // 不按同名工程自动收件。用标题与完整路径定位。筛选结果分页避免一次创建所有工程按钮。
  var filter=Input40("","按作品名或路径定位");var body=new StackPanel{Width=350};
  var rows=new StackPanel();body.Children.Add(filter);
  var list=Scroll40(rows);list.MaxHeight=305;body.Children.Add(list);
  var popup=new System.Windows.Controls.Primitives.Popup{PlacementTarget=anchor,StaysOpen=false,
   Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,Child=PCard(body)};
  void Refresh(){
   rows.Children.Clear();
   foreach(var x in data.Items.Where(x=>x.CardTitle30.Contains(filter.Text.Trim(),StringComparison.OrdinalIgnoreCase)||
    x.FileName.Contains(filter.Text.Trim(),StringComparison.OrdinalIgnoreCase)).Take(80)){
    var button=SButton30(x.CardTitle30+"   ·   "+Path.GetFileName(x.Dir),()=>{
     popup.IsOpen=false;Client60.Reset(x);ClientReview60();
    });button.ToolTip=x.FileName;button.MaxWidth=322;rows.Children.Add(button);
   }
  }
  filter.TextChanged+=(_,_)=>Refresh();Refresh();popup.IsOpen=true;filter.Focus();
 }
 async Task PreviewPacket60(TrackFile item,string folder){
  if(!SameProject60(item)||!Write())return;
  string[] paths=Client60.Files.Where(p=>p!="").ToArray();
  if(Client60.Files[0]==""){Say("请先选择 A 版。");return;}
  var starts=paths.Select(p=>PrintStart45(item,p)).ToArray();
  await Busy("核对将要交给客户的音频",async ct=>{
   var recap=PublicRevision70(Client60.Recap);
   var sources=await Task.Run(()=>paths.Select((file,i)=>PrepareClip60(i==0?"A":"B",file,starts[i],ct)).ToArray(),ct);
   return ()=>{
    if(!SameProject60(item))return;
    if(sources.Length==2&&sources[0].Sha==sources[1].Sha){Dialog("请核对版本","两份音频内容相同，可只交付 A。");return;}
    string names=string.Join("\n\n",sources.Select(s=>s.Slot+"    "+s.File+"\n"+s.Expected.ToString("0.00")+" 秒    ·    工程起点 "+s.Start.ToString("0.000")+" 秒"));
    Dialog("确认你有权提供这些音频","将生成含完整音频的本地审听目录，约 "+Bytes(sources.Sum(t=>t.Bytes))+"。应用不会上传或发送。",
     names+(recap==""?"":"\n\n会交给合作方的说明\n"+recap)+"\n\n保存到    "+folder+"\n只交付 index.html 和重新封装的 16 位 WAV。原文件名、路径、封面和私有标签不进入页面。"+
     "\n音频本身可以复制，交给他人后无法撤回。请确认享有相应授权，且内容适合分享。",
     "有权提供，生成副本",()=>_=IssuePacket60(item,folder,sources,recap));
   };
  });
 }
 async Task IssuePacket60(TrackFile item,string folder,ClipInput60[] inputs,string recap){
  if(!SameProject60(item)||!Write())return;
  await Busy("正在生成离线审听目录",async ct=>{
   var result=await Task.Run(()=>BuildPacket60(inputs,folder,true,ct,recap),ct);
   return ()=>{
    if(!SameProject60(item)){Dialog("未登记","作品已切换，请勿交付该份副本。",result.DirectoryName);return;}
    item.ReviewPacks60.Add(result.Packet);Save();
    if(!Write()){
     item.ReviewPacks60.Remove(result.Packet);
     Dialog("请勿交付","副本已生成，但书房未能保存这次登记，无法接收反馈。请检查保存状态。",result.DirectoryName);return;
    }
    Client60.Files=["",""];Client60.Recap="";ClientReview60();
    Dialog("审听目录已就绪","请先自行试听。确认后将整个目录交给合作方。",result.DirectoryName+
     "\n\n打开 index.html 可在本地对照、标注和下载反馈。请让对方交回 JSON 文件。","复制目录位置",()=>Clipboard.SetText(result.DirectoryName));
   };
  });
 }
 async Task ReadFeedback60(TrackFile item,string file){
  if(!SameProject60(item))return;
  var snapshot=SnapshotReplies60(item);
  await Busy("核对反馈批次和原音频",async ct=>{
   var preview=await Task.Run(()=>VerifyReply60(snapshot,file,ct),ct);
   return ()=>{
    if(!SameProject60(item))return;
    Client60.Pending=preview;Client60.Picked.Clear();ClientReview60();
   };
  });
 }
 async Task CommitFeedback60(TrackFile item,ReplyApproval60 preview){
  if(!SameProject60(item)||Client60.Pending!=preview||!Write())return;
  var chosen=Client60.Picked.ToHashSet();var snapshot=SnapshotReplies60(item);
  await Busy("复核所选反馈",async ct=>{
   var proof=await Task.Run(()=>VerifyReply60(snapshot,preview.File,ct),ct);
   return ()=>{
    if(!SameProject60(item)||Client60.Pending!=preview)return;
    try{
     int before=item.ListenNotes.Count;
     int n=ApplyReplies60(item,proof,chosen,preview.Check.Hash);
     if(n>0){
      Save();
      if(!Write()){
       item.ListenNotes.RemoveRange(before,n);Say("索引保存失败，已撤回本次新增反馈。");return;
      }
     }
     Client60.Pending=null;Client60.Picked.Clear();ClientReview60();
     Say($"已加入 {n} 条待处理批注。未启动工作台。");
    }catch(Exception ex){Dialog("未导入反馈",ex.GetBaseException().Message);}
   };
  });
 }
 void ClientReview60(){
  var desk=Client60;
  if(desk.Item==null||!data.Items.Contains(desk.Item))desk.Reset(Current50());
  var item=desk.Item;
  Panel45("客户审听","本地交付    ·    只把专用目录交给合作方，收到反馈后请在原书房核对。");
  var select=SButton30("切换作品  ▾",null);select.Click+=(_,_)=>ChooseReviewProject60(select);
  var page=Head40(SettingsRoot,"客户审听",select,SButton30("审听报告",SoundLab60),SButton30("批注复核",ReviewDesk50));
  var left=new StackPanel();var right=new StackPanel();
  var grid=Split40(1,1.12);Side40(grid,Scroll40(left),0);Side40(grid,Scroll40(right),1);page.Children.Add(grid);
  if(item==null){
   var empty=SGroup30(left,"先选一份工程","反馈与寄出版本绑定。请先收录工程，再选择你有权交付的音频。");
   empty.Children.Add(SButton30("工程库",()=>LibraryPage(null,null),true));
   SGroup30(right,"合作方无需安装书房","本地浏览器打开 index.html，标注时刻、选择优先级，下载反馈后交回。");return;
  }
  var heading=SGroup30(left,item.CardTitle30,"每次寄出会单独登记。带回的反馈只关联到这次使用的原始文件。");heading.ToolTip=item.FileName;
  string[] files=MixList45(item,true).Where(p=>Online45(p)&&!IsOfflinePath50(p)).Take(50).ToArray();
  void Pick(int index,string p){
   if(p=="")return;
   if(eq(p,desk.Files[1-index])){Say("请选两份不同的音频。");return;}
   if(IsOfflinePath50(p)){Say("请使用原始音频。");return;}
   desk.Files[index]=p;ClientReview60();
  }
  foreach(int index in new[]{0,1}){
   var file=desk.Files[index];string code=index==0?"A  /  主版本":"B  /  对照版本（可选）";
   heading.Children.Add(ReportText60(code,index==0?"coral":"gold",14,true));
   if(file!=""){var name=ReportText60(Path.GetFileName(file));name.ToolTip=file;heading.Children.Add(name);}
   var bar=SBar30(SButton30("选择文件",()=>Pick(index,InputAudio60(this,"选择 "+code))));
   if(files.Length>0){
    var preset=SButton30("工程版本 ▾",null);
    var captions=files.Select((p,i)=>(i+1)+"   "+Path.GetFileName(p)).ToArray();
    preset.Click+=(_,_)=>Menu(preset,captions,name=>Pick(index,files[Array.IndexOf(captions,name)]));
    bar.Children.Add(preset);
   }
   if(file!="")bar.Children.Add(SButton30("移除",()=>{desk.Files[index]="";ClientReview60();}));
   bar.Margin=new Thickness(0,0,0,11);heading.Children.Add(bar);
  }
  // 与本地备注分开。只在用户明确填写且确认后，才交付这个字段。
  var recap=Input40(desk.Recap,"不自动摘录批注或私人说明",800);
  recap.TextWrapping=TextWrapping.Wrap;recap.AcceptsReturn=true;recap.MaxHeight=120;
  recap.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
  recap.TextChanged+=(_,_)=>desk.Recap=recap.Text;
  heading.Children.Add(Labeled40("本轮修改说明  ·  可选，随音频公开",recap));
  var export=SButton30("核对并生成审听目录",()=>{
   var folder=PickFolder("选择本地审听输出目录","");
   if(folder!=null)_=PreviewPacket60(item,folder);
  },true);
  export.IsEnabled=desk.Files[0]!="";heading.Children.Add(export);
  var history=SGroup30(left,"交付登记   ·   "+item.ReviewPacks60.Count,"仅保留本机版本信息。客户页面不展示工程名、原文件名或书房路径。");
  foreach(var packet in item.ReviewPacks60.AsEnumerable().Reverse().Take(12)){
   history.Children.Add(ReportText60(packet.Created.ToString("yyyy.MM.dd  HH:mm")+"    /    "+packet.Id[..8],"gold",13,true));
   foreach(var clip in packet.Clips)history.Children.Add(SText30(clip.Slot+"    "+Path.GetFileName(clip.PathName)+"    ·    "+clip.Seconds.ToString("0.0")+" s"));
  }
  var receive=SGroup30(right,"核对反馈","检查批次、版本摘要、时间与重复内容。请自行确认反馈人的身份。");
  var input=SButton30("选择反馈 JSON",()=>{
   var dialog=new OpenFileDialog{Title="从客户处收回的审听反馈",Filter="反馈清单|*.json"};
   if(dialog.ShowDialog(this)==true)_=ReadFeedback60(item,dialog.FileName);
  },true);receive.Children.Add(SBar30(input,SButton30("反馈轮次",()=>{
   if(Deck70.Item!=item)Deck70.Reset(item);FeedbackSound70();
  })));
  if(desk.Pending is not {} pending){
   var guide=SGroup30(right,"离线审听的三个步骤");
   foreach(var step in new[]{"01    选定音频，确认有权提供，再生成完整目录。","02    自行复听后交给对方，用浏览器打开 index.html，定位波形并添加反馈。","03    请对方下载 JSON 发回。核对后只把勾选项记为待处理批注。"})
    guide.Children.Add(ReportText60(step,"sub"));
   return;
  }
  var rows=pending.Check.Candidates;
  if(rows.Count==0){SGroup30(right,"这些反馈已收录","所有条目均已存在，未新增批注。");return;}
  var group=SGroup30(right,"批次   /   "+pending.Check.Packet.Id[..8],$"{rows.Count} 条待选    ·    {pending.Check.Duplicate} 条重复已跳过");
  var import=SButton30("",()=>{
   var subset=rows.Where(row=>desk.Picked.Contains(row.Key)).ToArray();
   if(subset.Length==0)return;
   Dialog("导入选中的反馈","即将加入 "+subset.Length+" 条工程批注。已关联工作台时，批注遵循原有交接规则。",
    string.Join("\n",subset.Select(s=>s.Row.Slot+"    "+(s.Row.At/1000d).ToString("0.000")+" s    "+s.Row.Text)),
    "加入批注",()=>_=CommitFeedback60(item,pending));
  },true);
  void Label(){import.Content="核对选中   "+desk.Picked.Count;import.IsEnabled=desk.Picked.Count>0;}
  Label();
  group.Children.Add(SBar30(import,SButton30(desk.Picked.Count==rows.Count?"全不选":"全选",()=>{
   if(desk.Picked.Count==rows.Count)desk.Picked.Clear();else desk.Picked.UnionWith(rows.Select(c=>c.Key));ClientReview60();
  }),SButton30("关闭",()=>{desk.Pending=null;desk.Picked.Clear();ClientReview60();})));
  foreach(var entry in rows.OrderBy(t=>t.Row.Priority=="优先"?0:1).ThenBy(t=>t.Row.At)){
   var row=entry.Row;
   var pick=new CheckBox{Content=row.Slot+"    "+(row.At/1000d).ToString("0.000")+" s    ·    "+row.Priority,
    IsChecked=desk.Picked.Contains(entry.Key),Margin=new Thickness(0,12,0,7),Padding=new Thickness(7,0,0,0)};
   pick.SetResourceReference(StyleProperty,"pickStyle");
   pick.Click+=(_,_)=>{if(pick.IsChecked==true)desk.Picked.Add(entry.Key);else desk.Picked.Remove(entry.Key);Label();};
   group.Children.Add(pick);group.Children.Add(ReportText60(row.Text));
  }
 }
}
