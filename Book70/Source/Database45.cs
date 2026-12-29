// 4.3 数据层，依赖 Windows x64 自带的 winsqlite3。只在当前书房的 Library 下建库。
// projects.json 是可独立搬迁的兼容快照。SQLite 负责查询、局部更新、操作日志及回收站。
// 若崩溃发生在 JSON 替换与 SQL 提交之间，下次打开以成功落盘的 JSON 为准重建检索行。
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
namespace Angel;

internal sealed class Database45:IDisposable {
 const string Native="winsqlite3.dll";
 const int Row=100,Done=101;
 IntPtr db;
 [DllImport(Native,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode)] static extern int sqlite3_open16(string path,out IntPtr db);
 [DllImport(Native,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close_v2(IntPtr db);
 [DllImport(Native,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_busy_timeout(IntPtr db,int ms);
 [DllImport(Native,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode)] static extern int sqlite3_prepare16_v2(IntPtr db,string sql,int size,out IntPtr stmt,IntPtr tail);
 [DllImport(Native,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode)] static extern int sqlite3_bind_text16(IntPtr stmt,int key,string value,int bytes,IntPtr lifetime);
 [DllImport(Native,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
 [DllImport(Native,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_column_count(IntPtr stmt);
 [DllImport(Native,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text16(IntPtr stmt,int key);
 [DllImport(Native,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
 [DllImport(Native,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_errmsg16(IntPtr db);
 public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close_v2(db);db=IntPtr.Zero;}}
 void Test(int code){if(code!=0)throw new IOException("书房数据库 · "+(db==IntPtr.Zero?"打开失败":Marshal.PtrToStringUni(sqlite3_errmsg16(db))));}
 // 所有 SQL 均为固定字面量。作品名、中文路径、备注等通过 UTF-16 参数传入，SQLite 复制后即释放针脚。
 public List<string[]> Query(string sql,params string[] args){
  if(db==IntPtr.Zero)throw new ObjectDisposedException("书房索引");
  Test(sqlite3_prepare16_v2(db,sql,-1,out var stmt,IntPtr.Zero));
  try{
   for(int i=0;i<args.Length;i++){
    var s=args[i]??"";Test(sqlite3_bind_text16(stmt,i+1,s,s.Length*2,new IntPtr(-1)));
   }
   var rows=new List<string[]>();int result;
   while((result=sqlite3_step(stmt))==Row){
    var cols=new string[sqlite3_column_count(stmt)];
    for(int k=0;k<cols.Length;k++)cols[k]=Marshal.PtrToStringUni(sqlite3_column_text16(stmt,k))??"";
    rows.Add(cols);
   }
   if(result!=Done)Test(result);
   return rows;
  }finally{sqlite3_finalize(stmt);}
 }
 public Database45(string path){
  try{
   Test(sqlite3_open16(path,out db));sqlite3_busy_timeout(db,900);
   Query("PRAGMA trusted_schema=OFF");Query("PRAGMA synchronous=FULL");
   Query("CREATE TABLE IF NOT EXISTS catalog (id TEXT PRIMARY KEY, label TEXT NOT NULL, words TEXT NOT NULL)");
   Query("CREATE TABLE IF NOT EXISTS actions (id INTEGER PRIMARY KEY, created TEXT, label TEXT, removed INTEGER, changes TEXT, undone INTEGER DEFAULT 0)");
   Query("CREATE INDEX IF NOT EXISTS action_order ON actions(removed,created)");
   Query("CREATE TABLE IF NOT EXISTS media (id TEXT PRIMARY KEY, rules TEXT)");
   // 重做按撤销顺序入栈。栈只含本次真正恢复的值，防止重做时误删已经重新收录的工程。
   Query("CREATE TABLE IF NOT EXISTS redo50 (seq INTEGER PRIMARY KEY, action INTEGER UNIQUE, payload TEXT NOT NULL)");
   Query("PRAGMA user_version=6");
  }catch{Dispose();throw;}
 }
 // 先完成整个批次才可见。进程中断由 SQLite 回滚日志恢复。维护只清理超过 30 天的书房元数据。
 public void Transaction(Action body){
  Query("BEGIN IMMEDIATE");
  try{body();Query("COMMIT");}catch{try{Query("ROLLBACK");}catch(IOException){}throw;}
 }
}
public partial class Study {
 Database45 db45;
 string databaseNote45="";
 // 观察对象只缓存上次成功提交的逻辑值。除移除的记录外，撤销不会回写整个工程或覆盖后续其他字段。
 sealed record Before45(TrackFile Item,string Terms,string Json);
 sealed record Edit45(string Id,string Key,string Before,string After);
 sealed record Frame45(Dictionary<string,Before45> Tracks,string Shelves,string Rules,string Ideas,string Shared);
 Frame45 baseline45;
 bool undoing45;
 static string Terms45(TrackFile x)=>string.Join("\n",x.Title,x.CardTitle30,x.FileName,x.Purpose60,string.Join(" ",x.Linked60.Select(a=>Path.GetFileName(a.File))),x.Dossier.Alias,x.Note,x.Tags,x.Group,x.Anchor45,
  x.Status,x.Domain40,x.Kind40,x.Client40,x.Style40,x.Year40,x.Dossier.Tempo,x.Dossier.Key,x.Dossier.Client,x.Dossier.Music,
  x.Dossier.Arrangement,x.Dossier.Mix,x.Dossier.Note,x.Dossier.Genre,x.Album40,x.Series40,x.RevisionNote,x.Audio,
  string.Join(" ",x.ProjectTasks.Select(t=>t.Name)),string.Join(" ",x.ListenNotes.Select(n=>n.Text)),string.Join(" ",x.Prints)).ToLowerInvariant();
 static string Editable45(TrackFile x)=>JsonSerializer.Serialize(new{x.Anchor45,x.Group,x.Tags,x.Note,x.Pinned,x.Status,x.Domain40,x.Kind40,x.Style40,x.Client40,x.Year40,
  x.Purpose60,x.Linked60,x.Cover,x.Jacket40,x.Album40,x.Series40,x.SeriesNo40,x.Spine40,x.Audio,x.Family,x.Dossier,x.DueDate,x.Priority,x.ProjectTasks,x.ParentVersionId,x.IsMainVersion,x.RevisionNote,
  Production=FormState50(x.Production),x.ExportTypes50,x.Stems50,x.References50,x.Space,x.Prints,x.References,x.Bundle,
  // Token 是一次交接的回执凭据，变更在恢复时重新产生，不能把它作为用户编辑重复记录。
  ListenNotes=x.ListenNotes.Select(a=>NoteState50(a))},Compact30);
 static Frame45 FrameFor45(ShelfData d){
  var rows=new Dictionary<string,Before45>();
  foreach(var t in d.Items)rows[t.ProjectId]=new(t,Terms45(t),Editable45(t));
  return new(rows,JsonSerializer.Serialize(d.Stacks40,Compact30),JsonSerializer.Serialize(d.Rules40,Compact30),JsonSerializer.Serialize(d.Ideas,Compact30),SharedState50(d));
 }
 static List<Edit45> Differences45(Frame45 old,Frame45 next){
  var edits=new List<Edit45>();
  void Collection(string name,string a,string b){if(a!=b)edits.Add(new("",name,a,b));}
  Collection("Stacks40",old.Shelves,next.Shelves);Collection("Rules40",old.Rules,next.Rules);Collection("Ideas",old.Ideas,next.Ideas);
  if(old.Shared!=next.Shared){
   using var before=JsonDocument.Parse(old.Shared);using var after=JsonDocument.Parse(next.Shared);
   foreach(var field in before.RootElement.EnumerateObject())Collection(field.Name,field.Value.GetRawText(),after.RootElement.GetProperty(field.Name).GetRawText());
  }
  foreach(var (id,was) in old.Tracks){
   if(!next.Tracks.TryGetValue(id,out var now)){edits.Add(new(id,"Removed",JsonSerializer.Serialize(was.Item,Compact30),""));continue;}
   if(was.Json==now.Json)continue;
   using var a=JsonDocument.Parse(was.Json);using var b=JsonDocument.Parse(now.Json);
   foreach(var field in a.RootElement.EnumerateObject()){
    var left=field.Value.GetRawText();var right=b.RootElement.GetProperty(field.Name).GetRawText();
    if(left!=right)edits.Add(new(id,field.Name,left,right));
   }
  }
  return edits;
 }
 static string EditTitle45(List<Edit45> edits){
  if(edits.Any(t=>t.Key=="Removed"))return "移出工程　"+edits.Count(t=>t.Key=="Removed")+" 项";
  string change=edits[0].Key switch{
   "Production" or "Pipelines45"=>"制作资料与阶段","Clients45"=>"委托资料","Albums45"=>"专辑资料","ListenNotes" or "LocalNotes50"=>"审听批注",
   "Cover" or "Jacket40" or "Spine40"=>"更换封面与书脊","Stacks40"=>"调整书架","Ideas"=>"编辑灵感","Rules40"=>"目录规则",
   "Note"=>"编辑备注","Pinned"=>"调整收藏","Status" or "ProjectTasks"=>"更新进度","Dossier"=>"作品资料","Audio"=>"更换试听",
   "Domain40" or "Kind40" or "Style40" or "Client40" or "Year40" or "Group" or "Tags"=>"调整分类",_=>"整理作品"};
  int count=edits.Where(t=>t.Id!="").DistinctBy(t=>t.Id).Count();
  return change+(count>0?"　"+count+" 部":"");
 }
 static string DbFile45=>Path.Combine(LibraryDir30,"index45.sqlite");
 void BeginDb45(){
  try{
   db45?.Dispose();db45=new(DbFile45);
   if(db45.Query("PRAGMA quick_check")[0][0]!="ok")throw new IOException("数据库未通过一致性检查。");
   baseline45=null;Index45(data,false);
  }catch(Exception ex){DbFailure45(ex);}
 }
 void DbFailure45(Exception ex){
  db45?.Dispose();db45=null;baseline45=null;Error40("数据库",ex);
  databaseNote45="数据库暂不可用，当前使用 JSON。请在管理中复核。";Say(databaseNote45);
 }
 // 数据库失败不能撤销已经成功落盘的 JSON。批量导入不生成旧库的撤销动作，隔离不同作品身份。
 void Index45(ShelfData next,bool record){
  if(db45==null)return;
  try{
   var frame=FrameFor45(next);var old=baseline45;
   var changes=record&&old!=null&&!undoing45?Differences45(old,frame):[];
   db45.Transaction(()=>{
    // 重新打开同一书房时保留完全一致的行。仍逐项比对，处理异常退出后的脏行和已撤下项目。
    Dictionary<string,string[]> cached=null;
    if(old==null){
     cached=db45.Query("SELECT id,label,words FROM catalog").ToDictionary(r=>r[0]);
     foreach(var id in cached.Keys.Except(frame.Tracks.Keys))db45.Query("DELETE FROM catalog WHERE id=?",id);
     db45.Query("DELETE FROM actions WHERE created < ?",DateTime.UtcNow.AddDays(-30).ToString("O"));
    }else{
     foreach(var id in old.Tracks.Keys.Except(frame.Tracks.Keys))db45.Query("DELETE FROM catalog WHERE id=?",id);
     if(!record){db45.Query("DELETE FROM actions");db45.Query("DELETE FROM media");}
    }
    foreach(var (id,row) in frame.Tracks){
     if(cached!=null&&cached.TryGetValue(id,out var same)&&same[1]==row.Item.CardTitle30&&same[2]==row.Terms)continue;
     if(old!=null&&old.Tracks.TryGetValue(id,out var lastRow)&&row.Terms==lastRow.Terms)continue;
     db45.Query("INSERT OR REPLACE INTO catalog VALUES(?,?,?)",id,row.Item.CardTitle30,row.Terms);
    }
    // 修改分叉后，已撤销的旧记录仍可查询，但不允许把旧分支重新拼入当前编辑。
    if(changes.Count>0||(!record&&old!=null))db45.Query("DELETE FROM redo50");
    if(old==null)db45.Query("DELETE FROM redo50 WHERE action NOT IN (SELECT id FROM actions WHERE undone=1)");
    if(undoing45)StoreUndo50();
    if(changes.Count>0)db45.Query("INSERT INTO actions(created,label,removed,changes) VALUES(?,?,?,?)",
     DateTime.UtcNow.ToString("O"),EditTitle45(changes),changes.Any(x=>x.Key=="Removed")?"1":"0",JsonSerializer.Serialize(changes,Compact30));
   });
   if(changes.Count>0)OfferUndo50(EditTitle45(changes));
   baseline45=frame;databaseNote45="SQLite · "+frame.Tracks.Count+" 份工程已编目";
  }catch(Exception ex){DbFailure45(ex);}
 }
}
