// 版本批注与未提交草稿。编辑框只展示模型，不承担跨页存储，首字锁定文件时刻和工程起点。
// 正文只有提交后才进入 ANGEL22。草稿、历史与失效记录留在书房，导出清单不包含绝对路径。
using System.IO;
using System.Text;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace Angel;
public partial class Study {
 static string ReviewList45(TrackFile item){
  static string Cell(string raw){
   string value=(raw??"").Replace("\r"," ").Replace("\n"," ").Replace("\t"," ");
   if(value.TrimStart().Length>0&&"=+-@".Contains(value.TrimStart()[0]))value="'"+value;
   return "\""+value.Replace("\"","\"\"")+"\"";
  }
  var result=new StringBuilder("工程秒数,文件秒数,状态,版本,文件核对,批注\r\n");
  foreach(var n in item.ListenNotes.OrderBy(n=>n.Time+n.Start)){
   result.Append((n.Time+n.Start).ToString("0.0000",CultureInfo.InvariantCulture)).Append(',')
    .Append(n.Time.ToString("0.0000",CultureInfo.InvariantCulture)).Append(',').Append(Cell(n.Stage45)).Append(',')
    .Append(Cell(Path.GetFileName(n.PathName))).Append(',').Append(CurrentNote45(n)?"当前":"待核对").Append(',')
    .Append(Cell(n.Text)).Append("\r\n");
  }
  return result.ToString();
 }
 sealed partial class ListeningRoom30 {
  bool assigningDraft45;
  double? pointer45;
  List<ReviewDraft45> Drafts45=>Audible.Local?State.LocalDrafts45:Audible.Item.AudioDrafts45;
  ReviewDraft45 ActiveDraft45=>Audible==null?null:Drafts45.FirstOrDefault(d=>eq(d.PathName,Audible.Audio)&&d.Stamp==ActiveStamp45&&
    (string.IsNullOrEmpty(d.Revision50)||d.Revision50==ActiveRevision50));
  void ResetEditor45(){
   noteAnchor=null;pointer45=null;assigningDraft45=true;noteText.Clear();assigningDraft45=false;
  }
  void DraftTyped45(){
   if(assigningDraft45||!ready||Masked45||Audible==null)return;
   var draft=ActiveDraft45;
   if(noteText.Text.Length==0){
    if(draft!=null)Drafts45.Remove(draft);
    pointer45=null;owner.Save();return;
   }
   // 键入首字时只读一次位置。鼠标指向波形指定的位置优先于正在运行的播放指针。
   if(draft==null){
    draft=new ReviewDraft45{PathName=Audible.Audio,Stamp=ActiveStamp45,Revision50=ActiveRevision50,Time=pointer45??(start+LaneBase),Start=ActiveOrigin45};
    RememberFile(Audible);Drafts45.Add(draft);pointer45=null;
   }
   draft.Text=noteText.Text;noteAnchor=(Audible,draft.Time);owner.Save();
  }
  void BeginNote(double relative,bool pointer=false){
   if(!ready||Masked45)return;
   if(IsOfflinePath50(Audible.Audio)){owner.Say("离线副本仅供复听，请回到原文件写批注。");return;}
   double at=Math.Clamp(relative,0,Math.Max(0,span-.001))+LaneBase;
   if(ActiveDraft45==null&&pointer)pointer45=at;
   noteAnchor=(Audible,ActiveDraft45?.Time??at);
   ShowPanel(1);noteText.Focus();noteText.CaretIndex=noteText.Text.Length;
  }
  void MarkNow45(){
   if(!ready||Masked45)return;
   if(IsOfflinePath50(Audible.Audio)){owner.Say("请先切回原文件，以便将批注绑定到正确版本。");return;}
   if(ActiveDraft45!=null){SaveNote();return;}
   if(AddNote40(Audible,start+LaneBase,"此处需要复听")!=null){ShowPanel(1);owner.Say("已在当前工程时刻记录复听点。");}
  }
  void SaveNote(){
   var draft=ActiveDraft45;if(draft==null||string.IsNullOrWhiteSpace(draft.Text)){owner.Say("请先写下要核对的内容。");return;}
   if(draft.Stamp!=PrintStamp(draft.PathName)){owner.Say("音频已替换，原草稿已保留。请重新加载后核对。");return;}
   var note=AddNote40(Audible,draft.Time,draft.Text);
   if(note==null)return;
   Drafts45.Remove(draft);owner.Save();ResetEditor45();RefreshPanel40();
   owner.Say("已记录工程时间    "+Precise(draft.Start+draft.Time));
  }
  bool PublishNote45(ListenTrack30 song,ListenNote40 row){
   if(!ValidSources45()){owner.Say("版本已变化，请重新加载后核对。");return false;}
   if(song.Local)return true;
   var item=song.Item;
   if(item.ListenNotes.Count>=256){owner.Say("此工程已有 256 条批注，请先整理。");return false;}
   var signature=SigningHash50(song.Audio);
   if(signature==""){owner.Say("正在核对内容，草稿仍保留，请稍后重试。");return false;}
   var note=new ListenNote{Time=row.At,Start=ActiveDraft45?.Start??ActiveOrigin45,Fingerprint50=signature,
    Text=row.Text,Stamp=ActiveStamp45,PathName=song.Audio};
   item.ListenNotes.Add(note);row.NoteId45=note.Id;owner.Save();owner.SyncStudy(item);
   return true;
  }
  IEnumerable<ListenNote40> NotesFor45(ListenTrack30 track){
   if(track==null)return [];
   if(track.Local)return State.Notes.Where(n=>n.Key==track.Key);
   return track.Item.ListenNotes.Where(n=>eq(n.PathName,track.Audio)&&n.Stamp==ActiveStamp45&&CurrentNote45(n))
    .Select(n=>new ListenNote40{NoteId45=n.Id,Text=n.Text,At=n.Time,Key=track.Key});
  }
  void Edit45(TrackFile item,ListenNote n,string text,string stage){
   if(string.IsNullOrWhiteSpace(text))return;
   n.Text=text.Trim();SetStage45(n,stage);
   foreach(var row in State.Notes.Where(v=>v.NoteId45==n.Id))row.Text=n.Text;
   owner.Save();owner.SyncStudy(item);RefreshPanel40();
  }
  void NoteBar45(TrackFile item,ListenNote n,ListenNote40 row){
   var stage=Small(n.Stage45+"   ▾",()=>{});
   stage.Click+=(_,_)=>owner.Menu(stage,["待处理","已修改","待复核","已完成"],s=>Edit45(item,n,n.Text,s));
   var edit=Small("编辑",()=>{
    inspector.Children.Clear();
    var field=new TextBox{Text=n.Text,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,MaxLength=420,
      VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MinHeight=90,MaxHeight=160};
    Hint("工程时间    "+Precise(n.Time+n.Start));AddControl(field);
    AddControl(Columns40(Small("取消",RefreshPanel40),Small("保存更改",()=>Edit45(item,n,field.Text,"待处理"))));
    field.Focus();
   });
   AddControl(Columns40(stage,edit,Small("转待办",()=>ToTask(row))),5);
  }
  void ExportNotes45(TrackFile item){
   var dlg=new SaveFileDialog{Title="导出批注清单",FileName=item.Title+"-批注.csv",Filter="批注清单|*.csv"};
   if(dlg.ShowDialog(owner)!=true)return;
   try{
    using var dest=File.Open(dlg.FileName,FileMode.CreateNew,FileAccess.Write,FileShare.None);
    using var writer=new StreamWriter(dest,new UTF8Encoding(true));writer.Write(ReviewList45(item));
    owner.Say("批注清单已导出，未包含绝对路径。");
   }catch(Exception ex){owner.Say("写入失败，请换用新文件名。"+ex.Message);}
  }
  void DrawNotes(){
   var track=Audible;var item=track.Item;
   var draft=ActiveDraft45;
   AddControl(Text30((B==null?"":switchB?"B    ":"A    ")+Path.GetFileName(track.Audio),14,true),2);
   if(noteAnchor.HasValue||draft!=null){
    var at=draft?.Time??noteAnchor.Value.seconds;
    Hint("工程    "+Precise(at+(draft?.Start??ActiveOrigin45))+"     ·     文件    "+Precise(at),"gold");
    assigningDraft45=true;
    if(noteText.Text!=(draft?.Text??""))noteText.Text=draft?.Text??"";
    assigningDraft45=false;
    AddControl(noteText);AddControl(Columns40(Small("清空",()=>{noteText.Clear();ResetEditor45();RefreshPanel40();}),
      Button30("提交批注",SaveNote,"primary")));
   }else AddControl(Small("＋    写批注      ·      M 记复听点",()=>BeginNote(start)));
   if(!track.Local&&item.ListenNotes.Count>0)AddControl(Small("导出本工程的批注清单",()=>ExportNotes45(item)));
   var rows=NotesFor45(track).OrderBy(n=>n.At).ToList();
   Hint(rows.Count+" 条批注   ·   点击工程时间跳转");
   foreach(var row in rows){
    var n=item.ListenNotes.FirstOrDefault(a=>a.Id==row.NoteId45);
    if(n!=null&&string.IsNullOrEmpty(n.Fingerprint50)){
     Hint("旧格式批注    ·    尚未核验内容","gold");
     AddControl(Small("核对后绑定本版…",()=>owner.Dialog("核对旧版批注",
      "请确认这条批注属于正在试听的文件。",Path.GetFileName(n.PathName)+"\n\n"+n.Text,"已核对",()=>{
       if(!BindLegacy50(item,n)&&!dead)owner.Say("文件已变化或摘要尚未准备好，请稍后核对。");
      })));
    }
    var line=new DockPanel();
    DockAdd(line,Small("×",()=>EraseNote(row),"删除这条批注"),Dock.Right);
    var jump=Small(Precise((n?.Start??0)+row.At),()=>JumpNote(row),"文件内时间 "+Precise(row.At));
    jump.SetResourceReference(Control.ForegroundProperty,"coral");line.Children.Add(jump);AddControl(line,11);
    var words=Text30(row.Text,14);words.TextWrapping=TextWrapping.Wrap;words.LineHeight=21;AddControl(words,5);
    if(!track.Local&&n!=null)NoteBar45(item,n,row);
   }
   if(!track.Local)DrawHistory45(item);
  }
  // 只有用户对照过原文件后才补录旧批注的摘要。重发前刷新回执令牌，避免旧应答更改新确认。
  public bool BindLegacy50(TrackFile item,ListenNote note){
   if(dead||!ready||Masked45||Audible?.Item!=item||!item.ListenNotes.Contains(note)||
      !eq(note.PathName,Audible.Audio)||!string.IsNullOrEmpty(note.Fingerprint50)||!CurrentNote45(note)||!ValidSources45())return false;
   string hash=SigningHash50(note.PathName);if(hash=="")return false;
   note.Fingerprint50=hash;note.Token=Guid.NewGuid().ToString("N");
   owner.Save();owner.SyncStudy(item);RefreshPanel40();return true;
  }
  // 历史批注必须由人重新确认。新建独立的记录，保留旧 ID、草稿和原工程时间。
  // 不读取 ActiveDraft45 的起点，避免恰好在编辑的另一份草稿覆盖本次确认的工程位置。
  public bool Reconfirm45(TrackFile item,ListenNote old){
   if(dead||!ready||Masked45||Audible?.Item!=item||!ValidSources45()||!item.ListenNotes.Contains(old)||
      CurrentNote45(old)||!eq(old.PathName,Audible.Audio)||!(old.Time>=0&&old.Time<(switchB?bLength:aLength)))return false;
   if(item.ListenNotes.Count>=256){owner.Say("此工程已有 256 条批注，请先整理。");return false;}
   var signature=SigningHash50(Audible.Audio);
   if(signature==""||CurrentNote45(old))return false;
   var copy=new ListenNote{Time=old.Time,Start=ActiveOrigin45,Text=old.Text,Stamp=ActiveStamp45,PathName=Audible.Audio,Fingerprint50=signature};
   item.ListenNotes.Add(copy);owner.Save();owner.SyncStudy(item);RenderMarks();RefreshPanel40();return true;
  }
  void DrawHistory45(TrackFile item){
   var old=item.ListenNotes.Where(n=>!CurrentNote45(n)).ToArray();
   var drafts=item.AudioDrafts45.Where(d=>d.Stamp!=PrintStamp(d.PathName)||!string.IsNullOrEmpty(d.Revision50)&&d.Revision50!=Revision50(d.PathName)).ToArray();
   var legacy=State.Notes.Where(n=>n.Key=="p:"+item.ProjectId&&string.IsNullOrEmpty(n.NoteId45)).ToArray();
   if(old.Length+drafts.Length+legacy.Length==0)return;
   Hint("换版待核对   ·   历史内容不会自动套至新版","gold");
   foreach(var note in old){
    Hint(Precise(note.Start+note.Time)+"   "+Path.GetFileName(note.PathName)+"   "+note.Text);
    if(ready&&Audible.Item==item&&eq(note.PathName,Audible.Audio)&&note.Time<(switchB?bLength:aLength))
     AddControl(Small("核对后复制到本版…",()=>owner.Dialog("保留旧批注并新建",
      "在当前版本相同文件时刻创建一条新批注。",note.Text,"确认复制",()=>{
       if(!Reconfirm45(item,note)&&!dead)owner.Say("无法复用该条批注，请先核对当前版本和文件时长。");
      })));
   }
   foreach(var draft in drafts){
    Hint("旧版草稿    "+Precise(draft.Start+draft.Time)+"    "+draft.Text);
    if(ready&&Audible.Item==item&&ActiveDraft45==null)
     AddControl(Small("在当前播放点沿用文字",()=>{BeginNote(start,true);noteText.Text=draft.Text;}));
   }
   foreach(var row in legacy){
    Hint("旧版未核实    "+Precise(row.At)+"    "+row.Text);
    if(ready&&Audible.Item==item&&row.At<(switchB?bLength:aLength))
     AddControl(Small("确认属于当前音频",()=>{
      if(PublishNote45(Audible,row)){owner.Save();RenderMarks();RefreshPanel40();}
     }));
   }
  }
 }
}
