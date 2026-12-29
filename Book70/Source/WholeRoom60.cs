// 整库救援包。入口 Rescue60，保存当前书房的资料、布局、历史、操作数据库、封面、录音与离线文件。
// 外部工程及媒体不因备份书房而自动复制。其它分库独立，必须在对应窗口分别导出。
// 使用逻辑 SQL 快照避开 WAL/锁和用户提供的数据库代码，只在恢复目标中执行固定建表和参数化插入。
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
namespace Angel;
public partial class Study {
 const string RescueKind60="Angel/Room/1",LogicalName60="index.logical-60";
 sealed record Records60(List<string[]> Catalog,List<string[]> Actions,List<string[]> Media,List<string[]> Redo);
 sealed record RoomEntry60(string Name,long Size,long Ticks,string Hash);
 sealed record RoomList60(string Id,DateTime Created,List<RoomEntry60> Files,int Tracks,int Notes,int Actions){
  public long Size=>Files.Sum(x=>x.Size);
 }
 sealed record RoomSeed60(string Location,byte[] Projects,Records60 Records);
 sealed record RoomPlan60(RoomList60 List,RoomSeed60 Seed,byte[] Rows);
 static RoomSeed60 SnapshotRoom60(string dir,Database45 db){
  RequireVault60(db!=null,"请先在管理页修复数据库，避免丢失操作历史。");
  RoomSeed60 captured=null;
  db.Transaction(()=>{
   RequireVault60(db.Query("PRAGMA quick_check")[0][0]=="ok","操作数据库需要修复。");
   var rows=new Records60(db.Query("SELECT id,label,words FROM catalog"),db.Query("SELECT id,created,label,removed,changes,undone FROM actions"),
    db.Query("SELECT id,rules FROM media"),db.Query("SELECT seq,action,payload FROM redo50"));
   var source=Path.Combine(dir,"projects.json");
   using var handle=InputVault60(source);var bytes=Small301(source,128*1024*1024);
   var book=Parse30(bytes);
   RequireVault60(rows.Catalog.Select(r=>r[0]).ToHashSet().SetEquals(book.Items.Select(t=>t.ProjectId)),"索引与操作数据库不一致，请先在管理页重建索引。");
   captured=new(dir,bytes,rows);
  });
  return captured;
 }
 // 仅允许书房实际管理的数据路径。即使有人构造伪造的明文包，也不能借此释放脚本、快捷方式或可执行程序。
 static bool RoomNameOk60(string name){
  if(string.IsNullOrWhiteSpace(name)||name.Length>1500||name.Contains('/')||name.Contains(':'))return false;
  var parts=name.Split('\\');
  if(parts.Length>24||parts.Any(p=>p==""||p.Length>255||p!=p.TrimEnd(' ','.')||p.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
   Regex.IsMatch(p,@"^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³])\s*($|\.)",RegexOptions.IgnoreCase)))return false;
  if(parts.Length==1)return name is "projects.json" or "projects.json.bak" or "media-search.json" or LogicalName60 or "maintenance.log";
  return parts[0] switch{
   "History"=>parts.Length==2&&name.EndsWith(".json",StringComparison.OrdinalIgnoreCase),
   "Migrations"=>parts.Length==3&&Guid.TryParseExact(parts[1],"N",out _)&&parts[2] is "projects.json" or "projects.json.bak" or "media-search.json" or "manifest.json" or "backup.json",
   "Covers" or "Voice" or "Imported" or "Offline50"=>TransferKind30(name)||IsAudio(name),
   _=>false
  };
 }
 static async Task<RoomPlan60> PlanRoom60(RoomSeed60 seed,CancellationToken ct,Action<string> progress=null){
  return await Task.Run(()=>{
   var rows=JsonSerializer.SerializeToUtf8Bytes(seed.Records,Compact30);
   RequireVault60(rows.Length<=256*1024*1024,"操作历史超出 256 MiB，请先检查维护报告。");
   var book=Parse30(seed.Projects);
   var plan=new RoomList60(Guid.NewGuid().ToString("N"),DateTime.UtcNow,[],book.Items.Count,book.Ideas.Count,seed.Records.Actions.Count);
   void Logical(string name,byte[] raw)=>plan.Files.Add(new(name,raw.LongLength,DateTime.UtcNow.Ticks,Digest30(raw)));
   Logical("projects.json",seed.Projects);Logical(LogicalName60,rows);
   void Visit(string dir){
    GuardTree60(dir);
    foreach(var file in Directory.EnumerateFileSystemEntries(dir)){
     ct.ThrowIfCancellationRequested();
     string key=Path.GetRelativePath(seed.Location,file);
     if(key is "Rooms" or "Cache" or "projects.json" or "index45.sqlite" or "maintenance.log" or "index45.sqlite-journal" or "index45.sqlite-wal" or "index45.sqlite-shm"||key.StartsWith(".writing-"))continue;
     GuardNode60(file);
     if(Directory.Exists(file)){
      if(key.Contains('\\')||key is "History" or "Migrations" or "Covers" or "Voice" or "Imported" or "Offline50"){
       RequireVault60(key.Split('\\').Length<24);Visit(file);
      }
      continue;
     }
     if(!RoomNameOk60(key)||key==LogicalName60)continue;
     using var stream=InputVault60(file);
     progress?.Invoke($"正在清点本地资料    {plan.Files.Count} 份");
     plan.Files.Add(new(key,stream.Length,File.GetLastWriteTimeUtc(file).Ticks,FileDigest(stream,ct)));
    }
   }
   Visit(seed.Location);CheckRoomList60(plan);
   return new RoomPlan60(plan,seed,rows);
  },ct).ConfigureAwait(false);
 }
 static void CheckRoomList60(RoomList60 info){
  RequireVault60(info!=null&&Guid.TryParseExact(info.Id,"N",out _)&&info.Files?.Count is >=2 and <=150000);
  var set=new HashSet<string>(Paths30);
  foreach(var f in info.Files){
   RequireVault60(f!=null&&RoomNameOk60(f.Name)&&set.Add(f.Name)&&HashOk60(f.Hash)&&f.Size>=0&&f.Ticks>=0&&f.Ticks<=DateTime.MaxValue.Ticks,"路径、长度或清单重复，请核对备份。");
  }
  RequireVault60(info.Files[0].Name=="projects.json"&&info.Files[1].Name==LogicalName60&&info.Files[0].Size<=128*1024*1024&&info.Files[1].Size<=256*1024*1024);
  RequireVault60(info.Size>=0&&info.Size<64L*1024*GiB40,"整库体积超出支持范围。");
 }
 static void SaveRoom60(RoomPlan60 plan,string file,string password,CancellationToken ct,Action<string> progress=null){
  CheckRoomList60(plan.List);
  var parent=Path.GetDirectoryName(file);SafeDestination(parent);
  FreeSpace(parent,plan.List.Size+plan.List.Size/100+MaxManifest60+plan.List.Files.Count*128L);
  var seed=plan.Seed;
  RequireVault60(!Under30(seed.Location,file),"请将救援包保存在个人资料目录之外。");
  void Current(){
   RequireVault60(Fingerprint30(Path.Combine(seed.Location,"projects.json"),ct)==plan.List.Files[0].Hash,"个人资料在预览后已更新，请重新导出。");
  }
  Current();
  Publish60(file,dst=>{
   using var seal=Seal60.Create(dst,RescueKind60,password);
   seal.WriteIndex(dst,plan.List,"ROOM");
   foreach(var entry in plan.List.Files){
    ct.ThrowIfCancellationRequested();
    progress?.Invoke("备份   "+entry.Name);
    using Stream src=entry.Name switch{
     "projects.json"=>new MemoryStream(seed.Projects,false),
     LogicalName60=>new MemoryStream(plan.Rows,false),
     _=>InputVault60(Path.Combine(seed.Location,entry.Name))};
    seal.WriteFile(src,dst,entry.Size,entry.Hash,ct);
   }
  },src=>{
   using var seal=Seal60.Open(src,RescueKind60,password);
   var list=seal.ReadIndex<RoomList60>(src,"ROOM");RequireVault60(list.Id==plan.List.Id);
   foreach(var entry in plan.List.Files){
    progress?.Invoke("回读核验   "+entry.Name);seal.ReadFile(src,Stream.Null,entry.Size,entry.Hash,ct);
   }
   Current();
  },ct);
 }
 static RoomList60 ReadRoomInfo60(string file,string password){
  using var src=InputVault60(file);using var key=Seal60.Open(src,RescueKind60,password);
  var list=key.ReadIndex<RoomList60>(src,"ROOM");CheckRoomList60(list);
  RequireVault60(list.Size<=src.Length);return list;
 }
 // 编辑字段的前值/后值是独立 JSON 字符串。只替换已随书房带走的内部附件路径，不盲替换私人备注中的文本。
 static void RestoreRows60(string path,Records60 rows,Func<string,string> map){
  RequireVault60(rows?.Actions!=null&&rows.Catalog!=null&&rows.Media!=null&&rows.Redo!=null);
  string Patch(string text){
   var list=JsonSerializer.Deserialize<List<Edit45>>(text);
   string Remap(string raw){
    if(string.IsNullOrEmpty(raw))return raw;
    JsonNode Fix(JsonNode obj){
     if(obj is JsonObject dict)foreach(var pair in dict.ToArray()){
      var replacement=Fix(pair.Value);if(replacement!=pair.Value)dict[pair.Key]=replacement;
     }
     else if(obj is JsonArray a)for(int i=0;i<a.Count;i++){
      var replacement=Fix(a[i]);if(replacement!=a[i])a[i]=replacement;
     }
     else if(obj is JsonValue v&&v.TryGetValue<string>(out string val)&&map(val)!=val)return JsonValue.Create(map(val));
     return obj;
    }
    return Fix(JsonNode.Parse(raw))?.ToJsonString(Compact30)??"null";
   }
   return JsonSerializer.Serialize(list.Select(e=>e with {Before=Remap(e.Before),After=Remap(e.After)}),Compact30);
  }
  RequireVault60(!File.Exists(path));
  using var db=new Database45(path);
  db.Transaction(()=>{
   foreach(var r in rows.Catalog){RequireVault60(r?.Length==3);db.Query("INSERT INTO catalog VALUES(?,?,?)",r);}
   foreach(var r in rows.Actions){RequireVault60(r?.Length==6);db.Query("INSERT INTO actions VALUES(?,?,?,?,?,?)",r[0],r[1],r[2],r[3],Patch(r[4]),r[5]);}
   foreach(var r in rows.Media){RequireVault60(r?.Length==2);db.Query("INSERT INTO media VALUES(?,?)",r);}
   foreach(var r in rows.Redo){RequireVault60(r?.Length==3);db.Query("INSERT INTO redo50 VALUES(?,?,?)",r[0],r[1],Patch(r[2]));}
  });
  RequireVault60(db.Query("PRAGMA integrity_check")[0][0]=="ok"&&db.Query("SELECT id FROM actions").Count==rows.Actions.Count);
 }
 // 生成唯一目录；分库只有在校验结束后才发布 room.txt。不会从备份读取目标位置或执行保存过的启动命令。
 static string RestoreRoom60(string file,string password,RoomList60 preview,string parent,bool asRoom,CancellationToken ct,Action<string> progress=null){
  using var src=InputVault60(file);using var key=Seal60.Open(src,RescueKind60,password);
  var list=key.ReadIndex<RoomList60>(src,"ROOM");CheckRoomList60(list);
  RequireVault60(list.Size<=src.Length&&JsonSerializer.Serialize(list,Compact30)==JsonSerializer.Serialize(preview,Compact30),"备份已改变，请重新预览。");
  string id=Guid.NewGuid().ToString("N");string label="恢复书房 "+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+id[..4];
  if(asRoom){parent=RoomsPath45;GuardTree60(Path.Combine(appRoot45,"Library"));Directory.CreateDirectory(parent);}
  else SafeDestination(parent);
  GuardTree60(parent);FreeSpace(parent,list.Size+list.Files[1].Size*2+list.Files.Count*4096L+8*1024*1024);
  var final=asRoom?RoomRoot45(id):Path.Combine(parent,label);
  var temp=Path.Combine(parent,".angel-restore-"+id);var lib=Path.Combine(temp,"Library");
  RequireVault60(!Directory.Exists(temp)&&!Directory.Exists(final));
  // 只记录本次创建的文件。失败时不递归清理用户目录，保留意外出现的文件。
  var made=new List<string>();
  try{
   Directory.CreateDirectory(lib);GuardTree60(lib);
   byte[] projects=null,logic=null;
   foreach(var entry in list.Files){
    ct.ThrowIfCancellationRequested();progress?.Invoke("恢复到新目录    "+entry.Name);
    if(entry.Name is "projects.json" or LogicalName60){
     using var mem=new MemoryStream((int)entry.Size);key.ReadFile(src,mem,entry.Size,entry.Hash,ct);
     if(entry.Name=="projects.json")projects=mem.ToArray();else logic=mem.ToArray();
    }else{
     string dest=Path.GetFullPath(entry.Name,lib);
     RequireVault60(Under30(lib,dest));Directory.CreateDirectory(Path.GetDirectoryName(dest));GuardTree60(Path.GetDirectoryName(dest));
     using(var dst=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)){made.Add(dest);key.ReadFile(src,dst,entry.Size,entry.Hash,ct);}
     GuardNode60(dest);File.SetLastWriteTimeUtc(dest,new DateTime(entry.Ticks,DateTimeKind.Utc));
    }
   }
   NoMore60(src);var data=Parse30(projects);
   RequireVault60(data.Items.Count==list.Tracks&&data.Ideas.Count==list.Notes);
   var known=new Dictionary<string,string>(Paths30);
   if(!string.IsNullOrWhiteSpace(data.Base30)&&LocalPath(data.Base30))foreach(var f in list.Files)
    known[Path.Combine(data.Base30,"Library",f.Name)]=Path.Combine(final,"Library",f.Name);
   string Shift(string path)=>!string.IsNullOrEmpty(path)&&known.TryGetValue(path,out var target)?target:path;
   MapLocations30(data,Shift);Unbind30(data);data.VaultAlert60="";data.CheckedVault60=default;data.Base30=final+Path.DirectorySeparatorChar;
   var rows=JsonSerializer.Deserialize<Records60>(logic);
   RequireVault60(rows?.Actions?.Count==list.Actions&&rows.Catalog.Select(r=>r[0]).ToHashSet().SetEquals(data.Items.Select(t=>t.ProjectId)));
   var db=Path.Combine(lib,"index45.sqlite");GuardTree60(lib);RestoreRows60(db,rows,Shift);made.Add(db);
   var index=Path.Combine(lib,"projects.json");
   using(var dst=new FileStream(index,FileMode.CreateNew,FileAccess.Write,FileShare.None)){made.Add(index);JsonSerializer.Serialize(dst,data,Compact30);}
   RequireVault60(ReadData30(index).Paused30);
   if(asRoom){
    string meta=Path.Combine(temp,"room.txt");
    using var output=new StreamWriter(new FileStream(meta,FileMode.CreateNew));made.Add(meta);output.Write(label);
   }
   ct.ThrowIfCancellationRequested();GuardTree60(lib);Directory.Move(temp,final);return final;
  }catch{
   foreach(var f in made)try{GuardTree60(Path.GetDirectoryName(f));File.Delete(f);}catch{}
   // 避免留下空的暂存树；只尝试删除已经确认空置的目录。
   foreach(var folder in made.Select(Path.GetDirectoryName).Distinct().OrderByDescending(p=>p.Length).Append(lib).Append(temp))
    try{GuardTree60(folder);Directory.Delete(folder,false);}catch{}
   throw;
  }
 }
}
