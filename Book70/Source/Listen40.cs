// 留声室持久层。与工程库共用一个原子索引，普通工程的引用只存 ProjectId。
// 本地音频仅在加入歌单、写批注、开始试听或保存对照时登记一次，供迁移按路径处理。
using System.IO;
using System.Windows;
namespace Angel;

public sealed class ListenFile40 {
 public string Id {get;set;}=Guid.NewGuid().ToString("N");
 public string Path {get;set;}="";
}
public sealed class ListenList40 {
 public string Id {get;set;}=Guid.NewGuid().ToString("N");
 public string Name {get;set;}="";
 public List<string> Keys {get;set;}=[];
}
public sealed class ListenNote40 {
 public string Key {get;set;}="";
 // 4.0 的旧批注没有版本指纹。只有用户明确确认后，才挂到具体版本的交接记录。
 public string NoteId45 {get;set;}="";
 // 始终用原音频的绝对秒数，换掉对照或改变 B 偏移后仍能找回同一处声音。
 public double At {get;set;}
 public string Text {get;set;}="";
}
public sealed class ListenPair40 {
 public string A {get;set;}="";
 public string B {get;set;}="";
 // B 时间减 A 时间，以秒计。反过来打开这两版时，界面读取相反符号。
 public double Offset {get;set;}
 public string Preferred {get;set;}="";
 public string Memo {get;set;}="";
 public string StampA45 {get;set;}="";
 public string StampB45 {get;set;}="";
 public bool Manual45 {get;set;}
 // 偏移属于校准当时的坐标系。沿用旧的歌曲对时，如果任一起点改过，就需要重新校准。
 public double? OriginA45 {get;set;}
 public double? OriginB45 {get;set;}
}
public sealed record ListenGoals45(double Target,double Tolerance,double Limit);
public sealed class ListenState40 {
 public ListenGoals45 Goals45 {get;set;}
 public int Skin45 {get;set;}
 public List<ReviewDraft45> LocalDrafts45 {get;set;}=[];
 public List<ReviewVersion45> LocalVotes45 {get;set;}=[];
 public List<ListenFile40> Files {get;set;}=[];
 public List<ListenList40> Lists {get;set;}=[];
 public List<ListenNote40> Notes {get;set;}=[];
 public List<ListenPair40> Pairs {get;set;}=[];
 public List<string> Recent {get;set;}=[];
 public string Current {get;set;}="";
 public double LastSecond {get;set;}
}
public sealed partial class ShelfData {
 public ListenState40 Listening40 {get;set;}=new();
}
public partial class Study {
 // 允许离线记录保留 ID。这里不访问磁盘，也不丢弃暂时无法匹配的歌单成员。
 static void NormalizeListen40(ShelfData book){
  var state=book.Listening40??=new();state.Current??="";
  if(!double.IsFinite(state.LastSecond)||state.LastSecond<0)state.LastSecond=0;
  static bool Known(string key)=>key?.Length>2&&(key.StartsWith("p:")||key.StartsWith("f:"));
  static List<string> Keys(List<string> keys)=>(keys??[]).Where(Known).Distinct().ToList();
  state.Recent=Keys(state.Recent).Take(100).ToList();
  state.Files=(state.Files??[]).Where(f=>!string.IsNullOrWhiteSpace(f?.Id)&&!string.IsNullOrWhiteSpace(f.Path))
    .DistinctBy(f=>f.Id).ToList();
  state.Lists=(state.Lists??[]).Where(l=>!string.IsNullOrWhiteSpace(l?.Id)&&!string.IsNullOrWhiteSpace(l.Name))
    .DistinctBy(l=>l.Id).ToList();
  foreach(var list in state.Lists)list.Keys=Keys(list.Keys);
  state.Notes=(state.Notes??[]).Where(n=>Known(n?.Key)&&double.IsFinite(n.At)&&n.At>=0&&!string.IsNullOrWhiteSpace(n.Text)).ToList();
  state.Pairs=(state.Pairs??[]).Where(p=>Known(p?.A)&&Known(p.B)&&p.A!=p.B).ToList();
  foreach(var p in state.Pairs){
   if(!double.IsFinite(p.Offset))p.Offset=0;
   if(p.Preferred!=p.A&&p.Preferred!=p.B)p.Preferred="";
   p.Memo??="";
  }
 }

 // 首页只查索引。盘符离线、导出被删除或重新关联的情况交给留声室的后台扫描处理。
 string RecentListen40(){
  var s=data.Listening40;
  string key=s?.Recent?.FirstOrDefault();
  if(string.IsNullOrEmpty(key))return "";
  string title=key.StartsWith("p:")?data.Items.FirstOrDefault(x=>"p:"+x.ProjectId==key.Split('@')[0])?.Title:
    Path.GetFileNameWithoutExtension(s.Files.FirstOrDefault(f=>"f:"+f.Id==key)?.Path);
  return string.IsNullOrWhiteSpace(title)?"":title;
 }
 void ResumeListen40(){
  var s=data.Listening40;
  if(string.IsNullOrEmpty(RecentListen40())){ListenFrom(null);return;}
  OpenListen40(null,true,s.Recent[0],s.LastSecond);
 }
 void Hear40(TrackFile x){
  if(x==null){Say("先选一份已有导出的工程。");return;}
  OpenListen40(x,true);
 }
 void OpenListen40(TrackFile x,bool play,string recent=null,double seconds=0,string desiredPath=null,ListenNote note=null,string album=null){
  LeaveListen30();
  Go30(ListenRoot,ListenNav,"留声室");
  NormalizeListen40(data);
  room30=new ListeningRoom30(this){Album50=album};
  room30.Populate(x,play,recent,seconds,desiredPath,note);
 }
 sealed partial class ListeningRoom30 {
  // 内置列表是动态查询，自定义列表只存顺序。状态变化不需要重写一份重复的工程数据。
  static readonly string[] presets40=["全部试听","近期试听","草稿","待修改","待交付","收藏"];
  ListenState40 State=>owner.data.Listening40;
  ListenList40 ActiveList=>State.Lists.FirstOrDefault(l=>l.Id==listId);
  string listId="";
  string CurrentName=>ActiveList?.Name??(presets40.Contains(listId)?listId:presets40[0]);
  ListenTrack30 Audible=>switchB?B:A;
  string lastLogged="";
  void RememberFile(ListenTrack30 track){
   if(IsOfflinePath50(track?.Audio))return;
   if(track?.Local==true&&State.Files.All(f=>f.Id!=track.Item.ProjectId))
    State.Files.Add(new ListenFile40{Id=track.Item.ProjectId,Path=track.Audio});
  }
  // 开始真正发声后才记一条试听。暂停、拖动和重建音频设备不会反复写同一条事件。
  void RememberPlayback(){
   var track=Audible;if(track==null||dead)return;
   if(IsOfflinePath50(track.Audio))return;
   RememberFile(track);
   if(State.Recent.FirstOrDefault()!=track.Key){
    State.Recent.Remove(track.Key);State.Recent.Insert(0,track.Key);
    if(State.Recent.Count>100)State.Recent.RemoveRange(100,State.Recent.Count-100);
   }
   State.LastSecond=start+LaneBase;
   if(lastLogged!=track.Key){
    lastLogged=track.Key;
    // 角色会回应试听事件，说出标题。盲听时先记续播位置，揭晓后再记实际听到的版本。
    if(!track.Local&&!Masked45)owner.Log40("试听",track.Item);
   }
   owner.Save();
  }
  void RememberPosition(){
   if(ready&&Audible!=null&&lastLogged==Audible.Key&&State.Recent.FirstOrDefault()==lastLogged){
    State.LastSecond=start+LaneBase;owner.Save();
   }
  }
  List<ListenTrack30> Tracks40(){
   IEnumerable<ListenTrack30> view=all;
   if(!string.IsNullOrEmpty(Album50))view=AlbumQueue50();
   else if(ActiveList!=null||listId=="近期试听"){
    var songs=all.DistinctBy(t=>t.Key).ToDictionary(t=>t.Key);
    view=(ActiveList?.Keys??State.Recent).Where(songs.ContainsKey).Select(id=>songs[id]);
   }else if(listId=="收藏")view=all.Where(t=>!t.Local&&t.Item.Pinned);
   else if(listId is "草稿" or "待修改" or "待交付")view=all.Where(t=>!t.Local&&t.Item.Status==listId);
   string words=query.Text.Trim();
   return view.Where(t=>words.Length==0||t.Name.Contains(words,StringComparison.OrdinalIgnoreCase)||
     Path.GetFileName(t.Audio).Contains(words,StringComparison.OrdinalIgnoreCase)).ToList();
  }
  void SwitchList(string id,bool save=true){
   Album50=null;
   listId=id??"";
   if(save){State.Current=listId;owner.Save();}
   query.Clear();Filter();UpdateControls();
   if(queue.Items.Count==0)owner.Say(ActiveList==null?"当前列表还没有可用导出。":"从其他列表右键加入作品，或直接拖入音频。");
  }
  ListenList40 NewList(string title,ListenTrack30 track=null){
   var list=new ListenList40{Name=title};State.Lists.Add(list);
   if(track!=null)AddToList(list,track);
   owner.Save();return list;
  }
  void AddToList(ListenList40 list,ListenTrack30 track){
   if(list==null||track==null||list.Keys.Contains(track.Key))return;
   RememberFile(track);list.Keys.Add(track.Key);owner.Save();
  }
  void RemoveFromList(ListenTrack30 track){
   if(ActiveList?.Keys.Remove(track.Key)!=true)return;
   owner.Save();Filter();owner.Say("已从这份播放列表移出，原音频与批注仍在。");
  }
  void DeleteList(ListenList40 list){
   State.Lists.Remove(list);
   if(ActiveList==null&&listId==list.Id)SwitchList("");
   owner.Save();
  }
  // 播放列表中的离线项目保留位置。拖动在线顺序时只调整对应的键。
  void OrderList(ListenTrack30 track,bool next){
   var list=ActiveList;if(list==null)return;
   if(!list.Keys.Remove(track.Key))return;
   int index=next&&A!=null?list.Keys.IndexOf(A.Key)+1:0;
   list.Keys.Insert(index,track.Key);owner.Save();Filter();
  }
 }
}
