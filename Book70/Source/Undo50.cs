// 5.0 书房编辑历史。快捷键、状态栏和管理页调用同一个入口，文本编辑器先处理自己的撤销。
// 只修改当前库的 JSON 与检索库。磁盘上已复制的工程、导出批次及源音频不属于撤销对象。
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace Angel;
public partial class Study {
 // 批注恢复后会生成新的交接令牌，不得复用已撤回的令牌。状态比较仅检查受用户编辑的资料。
 static object NoteState50(ListenNote n){
  var json=JsonSerializer.SerializeToNode(n).AsObject();json.Remove("Token");return json;
 }
 // 打开空表单时会懒创建对象。空值与全默认表单视为相同，不产生虚假的撤销记录。
 // 独立交付凭证只追加，恢复较早的制作资料也必须保留后来发生的交付。
 static readonly string blankForm50=Form50(new());
 static string Form50(Production45 p){
  var form=JsonSerializer.SerializeToNode(p).AsObject();form.Remove("Deliveries");return form.ToJsonString();
 }
 static JsonNode FormState50(Production45 p){
  if(p==null)return null;
  var json=Form50(p);return json==blankForm50?null:JsonNode.Parse(json);
 }
 static string SharedState50(ShelfData d)=>JsonSerializer.Serialize(new{
  d.Clients45,d.Albums45,d.Pipelines45,d.IgnoredPairs45,d.InboxRules50,d.InboxSkips50,d.HoldList60,d.Walls60,d.DayNotes70,d.Aliases70,d.ReturnAfter70,
  LocalNotes50=d.Listening40.Notes,Collections50=d.Listening40.Lists
 },Compact30);
 static void RestoreShared50(ShelfData d,Edit45 p){
  var known=JsonNode.Parse(SharedState50(d)).AsObject();
  if(!known.ContainsKey(p.Key)||!JsonNode.DeepEquals(known[p.Key],JsonNode.Parse(p.After)))
   throw new IOException("该组资料已变化，先还原更近的编辑。");
  // 严格按允许的类型反序列化，不能把历史中的任意键作为配置项写回。
  T Read<T>()=>JsonSerializer.Deserialize<T>(p.Before)??throw new InvalidDataException("历史资料不完整。");
  switch(p.Key){
   case "Clients45":d.Clients45=Read<List<ClientCard45>>();break;
   case "Albums45":d.Albums45=Read<List<AlbumCard45>>();break;
   case "Pipelines45":d.Pipelines45=Read<List<Pipeline45>>();break;
   case "IgnoredPairs45":d.IgnoredPairs45=Read<List<NoPair45>>();break;
   case "DayNotes70":d.DayNotes70=Read<List<DayNote70>>();break;
   case "Aliases70":d.Aliases70=Read<List<Alias70>>();break;
   case "ReturnAfter70":d.ReturnAfter70=Read<Dictionary<string,DateTime>>();break;
   case "Walls60":d.Walls60=Read<List<Board60>>();break;
   case "HoldList60":d.HoldList60=Read<List<Hold60>>();break;
   case "InboxRules50":d.InboxRules50=Read<List<Rule50>>();break;
   case "InboxSkips50":d.InboxSkips50=Read<List<InboxSkip50>>();break;
   case "LocalNotes50":d.Listening40.Notes=Read<List<ListenNote40>>();break;
   case "Collections50":d.Listening40.Lists=Read<List<ListenList40>>();break;
   default:throw new InvalidDataException("不支持此类历史记录。");
  }
 }
 static string RemovalState50(TrackFile x){
  // 索引器可能刚刚刷新过磁盘时间，整个删除记录仍须核对作品身份、批注和版本元数据。
  var record=JsonSerializer.SerializeToNode(x).AsObject();
  foreach(string field in new[]{"CachedModified30","CachedSize30","Identity30","ExportStamp40"})record.Remove(field);
  return record.ToJsonString();
 }
 static List<Edit45> Reverse50(List<Edit45> edits,ShelfData restored){
  return edits.Select(e=>e.Key=="Removed"
    ?new Edit45(e.Id,"RemoveAgain50","",RemovalState50(restored.Items.Single(x=>x.ProjectId==e.Id)))
    :new Edit45(e.Id,e.Key,e.After,e.Before)).ToList();
 }
 // 顺序与 actions 同事务提交。redo 保存反向补丁，恢复后的任何并发编辑仍按字段验证。
 sealed record PendingUndo50(string Id,bool Redo,string Payload);
 PendingUndo50 pending50;
 void StoreUndo50(){
  if(pending50 is not {} p)return;
  db45.Query("UPDATE actions SET undone=? WHERE id=?",p.Redo?"0":"1",p.Id);
  if(p.Redo)db45.Query("DELETE FROM redo50 WHERE action=?",p.Id);
  else db45.Query("INSERT INTO redo50(action,payload) VALUES(?,?)",p.Id,p.Payload);
 }
 static string Cutoff50()=>DateTime.UtcNow.AddDays(-30).ToString("O");
 void StepHistory50(bool redo){
  try{
   if(!Write()||db45==null){Say("请检查当前书房的保存状态及索引。");return;}
   var rows=db45.Query(redo?
    "SELECT r.action FROM redo50 r JOIN actions a ON a.id=r.action WHERE a.undone=1 AND a.created>=? ORDER BY r.seq DESC LIMIT 1":
    "SELECT id FROM actions WHERE undone=0 AND created>=? ORDER BY id DESC LIMIT 1",Cutoff50());
   if(rows.Count==0){Say(redo?"没有可以重做的操作。":"没有可以撤销的操作。");return;}
   PerformHistory50(rows[0][0],redo);
  }catch(Exception e){Dialog("操作历史",e.GetBaseException().Message);}
 }
 void PerformHistory50(string id,bool redo){
  if(worker30!=null||copyJob!=null||scanning){Say("后台任务还在运行，请稍后重试。");return;}
  if(!Write()||db45==null)return;
  try{
   var rows=db45.Query(redo?
    "SELECT r.payload,a.label FROM redo50 r JOIN actions a ON a.id=r.action WHERE a.id=? AND a.undone=1 AND a.created>=?":
    "SELECT changes,label FROM actions WHERE id=? AND undone=0 AND created>=?",id,Cutoff50());
   if(rows.Count!=1)throw new IOException("该操作已失效或超出 30 天。");
   var patches=JsonSerializer.Deserialize<List<Edit45>>(rows[0][0]);
   var next=Revert45(data,patches);
   var returnPage=activePage;string focus=selected?.ProjectId,section=section45;
   pending50=new(id,redo,redo?"":JsonSerializer.Serialize(Reverse50(patches,next),Compact30));
   undoing45=true;
   try{Persist30(next);}finally{undoing45=false;pending50=null;}
   // 复用整库切换以清空旧引用，恢复常用编辑上下文时永不重新播放或重新调用外部程序。
   ActivateLibrary301(next,"已更新书房记录。");
   var x=next.Items.FirstOrDefault(t=>t.ProjectId==focus);
   if(returnPage==Library){LibraryPage(null,null);RefreshList(x);}
   else if(returnPage==Ideas)IdeasPage(null,null);
   else if(returnPage==BoardRoot&&x!=null)OpenWorks45(x);
   else if(returnPage==Details&&x!=null)GoTo(x);
   else if(section=="灵感墙")Wall60();
   else if(section=="工程用途")Context60();
   else if(section=="灵感阁")Inspiration50();
   else if(section=="作品时间线"&&x!=null)ShowTimeline50(x);
   else HistoryPage45(false);
   // 未授权的作品仍不向 MCP 开放。工作台侧只更新本机原已连接作品，不恢复外发许可。
   foreach(var t in next.Items.Where(t=>patches.Any(e=>e.Id==t.ProjectId&&e.Key=="ListenNotes")))SyncStudy(t);
   offerButton50.Visibility=Visibility.Collapsed;
   Say((redo?"已重做　":"已撤销　")+rows[0][1]+(db45==null?" · 查询库未同步，请检查数据库。":""));
  }catch(Exception e){Dialog("无法恢复这次修改",e.GetBaseException().Message);}
 }
 Button offerButton50;
 readonly DispatcherTimer offerTimer50=new(){Interval=TimeSpan.FromSeconds(6)};
 void OfferUndo50(string label){
  if(offerButton50==null||!IsVisible||Curtain40.IsVisible)return;
  offerButton50.ToolTip=label+"   ·   Ctrl+Z";offerButton50.Visibility=Visibility.Visible;
  offerTimer50.Stop();offerTimer50.Start();
 }
}
