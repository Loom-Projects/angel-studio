// SQLite 按目录保存小块快照。一次工作批次用独立写事务，失败、取消或退出均保留上次完整快照。
// 文件夹通知只触发局部核对；冷启动必须另查已入库文件的时间与大小，因为原地保存不会更新目录时间。
using System.Text.Json;
using Microsoft.Data.Sqlite;
using System.Diagnostics;

namespace AngelDesk;
sealed record ScanReport(int Total,int Backups,int Read,int Reused,int Changed,long Ms,string[] Issues,string[] Folders);
sealed partial class IndexStore
{
    static IndexStore()=>SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
    readonly string connection,storage;
    static readonly StringComparer Paths=StringComparer.OrdinalIgnoreCase;
    public IndexStore(string home)
    {
        storage=home;
        connection=new SqliteConnectionStringBuilder{DataSource=Path.Combine(home,"index.db"),Pooling=false}.ToString();
        using var db=Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText="""
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS folders(
                path TEXT PRIMARY KEY COLLATE NOCASE,stamp INTEGER,files TEXT,amount INTEGER,backups INTEGER);
            CREATE TABLE IF NOT EXISTS meta(k TEXT PRIMARY KEY,v TEXT);
            """;
        cmd.ExecuteNonQuery();
    }
    SqliteConnection Open(){var db=new SqliteConnection(connection);db.Open();return db;}
    public static IndexedFile[] Parse(string block)=>JsonSerializer.Deserialize<IndexedFile[]>(block)??[];
    public IEnumerable<string> Blocks(string[]? folders=null)
    {
        using var db=Open();
        using var query=db.CreateCommand();
        query.CommandText="SELECT files FROM folders WHERE amount>0"+(folders==null?"":" AND path=$path");
        if(folders==null){
            using var data=query.ExecuteReader();
            while(data.Read())yield return data.GetString(0);
        }else{
            var param=query.Parameters.Add("$path",SqliteType.Text);
            foreach(var path in folders){
                param.Value=path;
                if(query.ExecuteScalar() is string json)yield return json;
            }
        }
    }
    // 记录创作时只需要正式文件路径。跳过纯备份目录，在已有缓存上投影，
    // 避免托盘唤起速记时反序列化版本链、备注、时间戳和几千份自动备份。
    public IEnumerable<string> WorkingPaths(){
        using var db=Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText="""
            SELECT json_extract(f.value,'$.path')
            FROM folders AS d CROSS JOIN json_each(d.files) AS f
            WHERE d.amount>d.backups AND NOT json_extract(f.value,'$.backup')
            """;
        using var r=cmd.ExecuteReader();
        while(r.Read())yield return r.GetString(0);
    }
    public (int total,int backups) Counts()
    {
        using var db=Open();
        return Counts(db,null);
    }
    static (int,int) Counts(SqliteConnection db,SqliteTransaction? tx)
    {
        using var cmd=db.CreateCommand();cmd.Transaction=tx;
        cmd.CommandText="SELECT COALESCE(SUM(amount),0),COALESCE(SUM(backups),0) FROM folders";
        using var row=cmd.ExecuteReader();row.Read();return (row.GetInt32(0),row.GetInt32(1));
    }

    public ScanReport Scan(ScanConfig config,string[]? dirty,bool full,CancellationToken token)
    {
        var watch=Stopwatch.StartNew();
        using var db=Open();
        using var tx=db.BeginTransaction();
        SqliteCommand Query(string sql){
            var q=db.CreateCommand();q.Transaction=tx;q.CommandText=sql;return q;
        }
        using var meta=Query("SELECT v FROM meta WHERE k='scope'");
        var scope=JsonSerializer.Serialize(new{config.Roots,config.Types,config.Skip,Format=1});
        if((meta.ExecuteScalar() as string)!=scope){dirty=null;full=true;}
        var known=new Dictionary<string,long>(Paths);
        var children=new Dictionary<string,List<string>>(Paths);
        // 单个保存无需把整个缓存树加载到内存。先定位已知祖先，再通过主键范围查询其子树。
        // 下界以反斜线结尾，上界以紧邻的 ] 结尾，避免把同名前缀的兄弟目录也算进去。
        void Load(SqliteCommand list){
            using var rows=list.ExecuteReader();
            while(rows.Read()){
                token.ThrowIfCancellationRequested();
                var key=rows.GetString(0);
                if(!known.TryAdd(key,rows.GetInt64(1)))continue;
                string parent=Path.GetDirectoryName(key)??"";
                if(!children.TryGetValue(parent,out var bucket))children[parent]=bucket=[];
                bucket.Add(key);
            }
        }
        if(dirty==null){
            using var list=Query("SELECT path,stamp FROM folders");
            Load(list);
        }else{
            using var find=Query("SELECT 1 FROM folders WHERE path=$path");
            find.Parameters.Add("$path",SqliteType.Text);
            using var tree=Query("SELECT path,stamp FROM folders WHERE path=$path OR (path>=$lo AND path<$hi)");
            foreach(string name in new[]{"$path","$lo","$hi"})tree.Parameters.Add(name,SqliteType.Text);
            foreach(string folder in dirty.OrderBy(x=>x.Length)){
                if(!config.Includes(folder)||known.ContainsKey(folder))continue;
                string anchor=folder;
                while(!config.Roots.Contains(anchor,Paths)){
                    find.Parameters[0].Value=anchor;
                    if(find.ExecuteScalar()!=null)break;
                    anchor=Path.GetDirectoryName(anchor)!;
                }
                if(known.ContainsKey(anchor))continue;
                string prefix=Path.EndsInDirectorySeparator(anchor)?anchor:anchor+"\\";
                tree.Parameters[0].Value=anchor;tree.Parameters[1].Value=prefix;
                tree.Parameters[2].Value=prefix[..^1]+"]";
                Load(tree);
            }
        }
        using var read=Query("SELECT files FROM folders WHERE path=$path");
        read.Parameters.Add("$path",SqliteType.Text);
        using var remove=Query("DELETE FROM folders WHERE path=$path");
        remove.Parameters.Add("$path",SqliteType.Text);
        using var write=Query("INSERT OR REPLACE INTO folders VALUES($path,$stamp,$data,$amount,$backups)");
        foreach(string name in new[]{"$path","$stamp","$data","$amount","$backups"})
            write.Parameters.Add(name,name is "$path" or "$data"?SqliteType.Text:SqliteType.Integer);
        var changed=new HashSet<string>(Paths);
        var errors=new List<string>();
        void Issue(string message){if(errors.Count<8)errors.Add(message);}
        void Drop(string folder){
            token.ThrowIfCancellationRequested();
            remove.Parameters["$path"].Value=folder;remove.ExecuteNonQuery();
            changed.Add(folder);
        }
        // 只在父目录已完整列出且确实缺少对应子目录时，移除旧缓存。离线根目录和拒绝访问不能视为删除。
        void DropTree(string folder){
            Drop(folder);
            if(children.TryGetValue(folder,out var subs))foreach(var child in subs)DropTree(child);
        }
        if(dirty==null)foreach(string path in known.Keys)if(!config.Includes(path))Drop(path);
        var work=new Queue<string>();
        var visited=new HashSet<string>(Paths);
        var types=config.Types.ToHashSet(Paths);
        var skip=config.Skip.ToHashSet(Paths);
        int enumerated=0,reused=0,units=0;
        void Yield(){
            token.ThrowIfCancellationRequested();
            // 一个串行工作线程，小批量让出磁盘与 CPU；创作模式下可在批次中途取消并回滚。
            if(++units%160==0)Thread.Sleep(6);
        }
        foreach(var dir in dirty??config.Roots){
            if(!config.Includes(dir))continue;
            var parent=dir;
            // 事件先后到达时，先从最近已知父目录处理，确保新建的多层目录一并入库。
            while(!known.ContainsKey(parent)&&!config.Roots.Contains(parent,Paths))
                parent=Path.GetDirectoryName(parent)!;
            work.Enqueue(parent);
        }
        bool IsLink(string dir){
            // 事件可能直接指向嵌套目录，不能只检查最后一段。
            for(string? p=dir;p!=null;p=Path.GetDirectoryName(p))
                if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return true;
            return false;
        }
        while(work.Count>0){
            Yield();
            string dir=work.Dequeue();
            if(!visited.Add(dir))continue;
            try{
                var info=new DirectoryInfo(dir);
                if(!info.Exists){if(config.Roots.Contains(dir,Paths))Issue("目录离线或不可访问："+dir);continue;}
                if(ScanConfig.Inside(dir,storage))continue;
                if(IsLink(dir)){Issue("跳过链接："+dir);continue;}
                long stamp=info.LastWriteTimeUtc.Ticks;
                string? before=null;
                if(known.TryGetValue(dir,out long previous)){
                    read.Parameters["$path"].Value=dir;before=read.ExecuteScalar() as string;
                }
                var subs=children.GetValueOrDefault(dir)??[];
                if(!full&&dirty==null&&before!=null&&previous==stamp){
                    bool same=true;
                    foreach(var f in Parse(before)){
                        Yield();
                        var current=new FileInfo(f.path);
                        if(!current.Exists||current.Length!=f.bytes||current.Attributes.HasFlag(FileAttributes.ReparsePoint)
                          ||new DateTimeOffset(current.LastWriteTimeUtc).ToUnixTimeMilliseconds()!=f.mtime){
                            same=false;break;
                        }
                    }
                    if(same){reused++;foreach(var child in subs)work.Enqueue(child);continue;}
                }
                enumerated++;
                var files=new List<IndexedFile>();
                var fresh=new HashSet<string>(Paths);
                foreach(var obj in info.EnumerateFileSystemInfos()){
                    Yield();
                    if((obj.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                    if(obj is DirectoryInfo nested){
                        if(!skip.Contains(nested.Name)&&!Paths.Equals(nested.FullName,storage)){
                            fresh.Add(nested.FullName);
                            if(dirty==null||!known.ContainsKey(nested.FullName))work.Enqueue(nested.FullName);
                        }
                    }else if(obj is FileInfo f&&IndexRules.Wanted(f.Name,types)&&!f.Name.StartsWith("~$")){
                        files.Add(IndexRules.Describe(f));
                    }
                }
                foreach(string child in subs)if(!fresh.Contains(child))DropTree(child);
                files.Sort((a,b)=>Paths.Compare(a.path,b.path));
                string json=JsonSerializer.Serialize(files);
                if(before!=json)changed.Add(dir);
                if(before==json&&previous==stamp)continue;
                write.Parameters["$path"].Value=dir;write.Parameters["$stamp"].Value=stamp;
                write.Parameters["$data"].Value=json;write.Parameters["$amount"].Value=files.Count;
                write.Parameters["$backups"].Value=files.Count(f=>f.backup);
                write.ExecuteNonQuery();
            }catch(Exception ex) when(ex is UnauthorizedAccessException or IOException or System.Security.SecurityException){
                Issue(dir+" · "+ex.Message);
            }
        }
        token.ThrowIfCancellationRequested();
        if(full){
            using var save=Query("INSERT OR REPLACE INTO meta VALUES('scope',$scope)");
            save.Parameters.AddWithValue("$scope",scope);save.ExecuteNonQuery();
        }
        var counts=Counts(db,tx);
        tx.Commit();
        if(changed.Count>0)Interlocked.Increment(ref countRevision);
        return new(counts.Item1,counts.Item2,enumerated,reused,changed.Count,watch.ElapsedMilliseconds,errors.ToArray(),changed.ToArray());
    }
}
