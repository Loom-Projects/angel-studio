// 离线同步的数据层。入口 SyncDesk70；只向双方明确选择的两个本地工作文件夹写入新文件。
// 不读取或合并运行中的 SQLite，不传播删除，不按时间推断胜出者。异名分歧保留在可人工检查的专用子目录。
// 首次同步与续传走同一套摘要复核，预览和确认都无需联网或注册设备。
using System.IO;
using System.Text.Json;
namespace Angel;
public partial class Study {
 const string ReviewFolder70="彼岸待合并";
 sealed record SyncFile70(string Relative,long Length,string Sha,DateTime Modified);
 sealed record SyncRow70(string Relative,SyncFile70 Left,SyncFile70 Right,string State);
 sealed record SyncWrite70(string Root,string Target,string Origin,SyncFile70 Source,bool Conflict);
 sealed record SyncPlan70(string Left,string Right,List<SyncRow70> Rows,List<SyncWrite70> Writes,int Excluded,string Seal){
  public int Matches=>Rows.Count(r=>r.State=="一致");
  public int Conflicts=>Rows.Count(r=>r.Left!=null&&r.Right!=null&&r.Left.Sha!=r.Right.Sha);
  public long Total=>Writes.Sum(f=>f.Source.Length);
  public string Brief=>$"相同跳过 {Matches}    分歧 {Conflicts}    跳过的其它项 {Excluded}\n新增 {Writes.Count} 份文件，预计 {Bytes(Total)}";
 }
 static string[] IgnoreSync70=["Library","Cache","Caches","Host","Profile","Backup","Backups","History","Migrations","$RECYCLE.BIN","System Volume Information",Pool60,ReviewFolder70];
 static void CheckRoot70(string dir){
  SafeDestination(dir);GuardTree60(dir);
  RequireVault60(!eq(Norm(dir),Norm(Path.GetPathRoot(dir)))&&
    !dir.Split('\\').Any(s=>IgnoreSync70.Contains(s,Paths30)),"请选择工作资料文件夹，不要选择整盘、书房数据、增量仓或待合并区。");
  RequireVault60(!File.Exists(Path.Combine(dir,"彼岸书房.exe"))&&!File.Exists(Path.Combine(dir,"projects.json"))&&
   !File.Exists(Path.Combine(dir,"index45.sqlite"))&&!File.Exists(Path.Combine(dir,StoreMark60)),"请勿直接同步运行目录或书房索引。先导出整库救援包。");
 }
 static string JoinSync70(string folder,string relative){
  string target=Path.GetFullPath(relative,folder);
  RequireVault60(!Path.IsPathRooted(relative)&&Under30(folder,target)&&LocalPath(target)&&target.Length<246,"路径过长或不是本地相对路径。请缩短目录名。");
  return target;
 }
 static SyncPlan70 PlanSync70(string a,string b,CancellationToken ct,Action<string> notify=null){
  a=Path.TrimEndingDirectorySeparator(Path.GetFullPath(a));b=Path.TrimEndingDirectorySeparator(Path.GetFullPath(b));
  CheckRoot70(a);CheckRoot70(b);
  RequireVault60(!eq(a,b)&&!Under30(a,b)&&!Under30(b,a),"同步两端必须相互独立，不能嵌套。");
  int excluded=0;int visited=0;
  Dictionary<string,SyncFile70> Catalog(string folder){
   Dictionary<string,SyncFile70> list=new(Paths30);
   Stack<string> stack=new();stack.Push(folder);
   while(stack.TryPop(out string dir)){
    ct.ThrowIfCancellationRequested();GuardTree60(dir);
    // 避开嵌套的备份根及个人数据库，即使它们已被用户改名。
    if(dir!=folder&&(File.Exists(Path.Combine(dir,"彼岸书房.exe"))||File.Exists(Path.Combine(dir,StoreMark60))||File.Exists(Path.Combine(dir,"projects.json")))){excluded++;continue;}
    foreach(var item in new DirectoryInfo(dir).EnumerateFileSystemInfos()){
     ct.ThrowIfCancellationRequested();
     RequireVault60(++visited<=300000,"扫描项过多，请按子文件夹同步。");
     if((item.Attributes&(FileAttributes.System|FileAttributes.Hidden|FileAttributes.ReparsePoint|FileAttributes.Offline|(FileAttributes)0x00440000))!=0||
       item.Name.StartsWith('.')||item.Name.StartsWith('~')){excluded++;continue;}
     if(item is DirectoryInfo){
      if(!IgnoreSync70.Contains(item.Name,Paths30))stack.Push(item.FullName);
      else if(!eq(item.Name,ReviewFolder70))excluded++;
      continue;
     }
     if(!eq(item.Extension,".rpp")&&!eq(item.Extension,".angelroom")&&!TransferKind30(item.Name)&&!MediaExtension(item.Name)){excluded++;continue;}
     string relative=Path.GetRelativePath(folder,item.FullName);
     RequireVault60(!list.ContainsKey(relative),"目录内有仅大小写不同的文件，请先更名。");
     var location=JoinSync70(folder,relative);
     if(list.Count%16==0)notify?.Invoke("逐文件核对    "+relative);
     using var src=InputVault60(location);
     list.Add(relative,new(relative,src.Length,FileDigest(src,ct),item.LastWriteTimeUtc));
    }
   }
   return list;
  }
  var left=Catalog(a);var right=Catalog(b);
  var rows=new List<SyncRow70>();var writes=new List<SyncWrite70>();
  void Add(string src,string dest,SyncFile70 source,bool conflict){
   var target=conflict?Path.Combine(ReviewFolder70,source.Sha[..16],source.Relative):source.Relative;
   string final=JoinSync70(dest,target);
   // 冲突副本按内容定位。用户若改动了待合并文件，只报告，绝不覆盖它。
   if(conflict&&File.Exists(final)){
    using var existing=InputVault60(final);
    RequireVault60(FileDigest(existing,ct)==source.Sha,"待合并区中的内容已被编辑，请先移出后再预览。");
    return;
   }
   RequireVault60(!Exists30(final),"目标路径已被占用，请先检查。");
   writes.Add(new(dest,target,src,source,conflict));
  }
  foreach(string relative in left.Keys.Union(right.Keys,Paths30).Order(Paths30)){
   ct.ThrowIfCancellationRequested();
   left.TryGetValue(relative,out var l);right.TryGetValue(relative,out var r);string note;
   if(l==null){note="右 → 左";Add(b,a,r,false);}
   else if(r==null){note="左 → 右";Add(a,b,l,false);}
   else if(l.Sha==r.Sha)note="一致";
   else{
    int prior=writes.Count;Add(a,b,l,true);Add(b,a,r,true);
    note=writes.Count==prior?"已保留双方":"分歧 · 保留双方";
   }
   rows.Add(new(relative,l,r,note));
  }
  var stamp=Digest30(JsonSerializer.SerializeToUtf8Bytes(new{A=ReadDisk40(a)?.Key,B=ReadDisk40(b)?.Key,rows,writes},Compact30));
  return new(a,b,rows,writes,excluded,stamp);
 }
 static int ApplySync70(SyncPlan70 proposed,bool leftToRight,bool rightToLeft,bool shareConflicts,CancellationToken ct,Action<string> notify=null){
  // 不信任预览后仍在线的旧路径。逐端重算摘要及卷标，包括同大小同时间但内容已换的文件。
  var now=PlanSync70(proposed.Left,proposed.Right,ct,notify);RequireVault60(now.Seal==proposed.Seal,"两端内容已变化，请重新预览。");
  var todo=now.Writes.Where(w=>(eq(w.Origin,now.Left)?leftToRight:rightToLeft)&&(!w.Conflict||shareConflicts))
   .OrderBy(w=>eq(Path.GetExtension(w.Target),".rpp")).ToList();
  foreach(var volume in todo.GroupBy(w=>Path.GetPathRoot(w.Root),Paths30))
   FreeSpace(volume.First().Root,volume.Sum(w=>w.Source.Length+4096));
  int completed=0;
  foreach(var op in todo){
   ct.ThrowIfCancellationRequested();CheckRoot70(op.Root);
   var target=JoinSync70(op.Root,op.Target);var src=JoinSync70(op.Origin,op.Source.Relative);
   notify?.Invoke($"写入 {completed+1} / {todo.Count}    "+op.Target);
   string dir=op.Root;
   foreach(string name in op.Target.Split('\\').SkipLast(1)){
    dir=Path.Combine(dir,name);
    if(!Directory.Exists(dir))Directory.CreateDirectory(dir);
    SafeDestination(dir);GuardNode60(dir);
   }
   CopyChecked70(src,target,op.Source.Sha,ct);completed++;
   // 文件已复核并原子发布。时间戳无法设置时保留内容，续传仍以摘要为准。
   try{GuardNode60(target);File.SetLastWriteTimeUtc(target,op.Source.Modified);}
   catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){Error40("同步版本时间",ex);}
  }
  return completed;
 }
}
