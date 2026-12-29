// 时间轴保存独立于最近 12 项快捷恢复的长期记录。外部程序活动由 Recording.cs 采集，
// 本模块只在桌面初始化、会话结束和用户查询/整理时访问数据库，不创建定时器或目录监听。
using Microsoft.Data.Sqlite;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AngelDesk;
sealed partial class Desk
{
    const int TimelinePageSize=20;
    string TimelineFile=>Path.Combine(dir,check?"timeline-test.db":"timeline.db");
    string? timelineError;
    // 每次修订生成新 revision，两个交错到达的命令不能用已过期的记录覆盖新数据。
    sealed record TimelineRecord(SavedSession Entry,string[] Projects,string[] Media,string Revision,bool Adjusted=false,bool OverrideMedium=false);
    sealed record TimelineQuery(string? Day=null,string? Project=null,string? Medium=null,string? Path=null,string? Text=null,int Page=0);
    sealed record TimelineResult(int Total,long Elapsed,long Active,int Known,int Page,int Pages,TimelineRecord[] Rows);
    static readonly StringComparer TlCmp=StringComparer.OrdinalIgnoreCase;
    static string TlId()=>Guid.NewGuid().ToString("N");
    static string TlDay(long value)=>DateTimeOffset.FromUnixTimeMilliseconds(value).ToLocalTime().ToString("yyyy-MM-dd");
    static string TlMedium(string path)=>Path.GetExtension(path).ToLowerInvariant() switch{
        ".rpp" or ".als" or ".flp" or ".song" or ".cpr" or ".npr" or ".bwproject" or ".ptx"=>"music",
        ".psd" or ".psb" or ".clip" or ".af" or ".afdesign" or ".afphoto" or ".ai" or ".indd" or ".blend"=>"design",
        ".godot"=>"project",
        _=>"other"
    };
    static string TlKind(SessionSpan s){
        if(s.Path.Length!=0)return TlMedium(s.Path);
        if(KnownEditor(s.App,"x.rpp")||KnownEditor(s.App,"x.als")||KnownEditor(s.App,"x.cpr")||KnownEditor(s.App,"x.npr")||
           KnownEditor(s.App,"x.flp")||KnownEditor(s.App,"x.bwproject")||KnownEditor(s.App,"x.ptx")||KnownEditor(s.App,"x.song"))return "music";
        if(KnownEditor(s.App,"project.godot"))return "project";
        return SessionTypes.Keys.Any(k=>Path.GetFileNameWithoutExtension(s.App).StartsWith(k,StringComparison.OrdinalIgnoreCase))?"design":"other";
    }
    // 不把 09 版缺失的前台时段当作全程工作，null 在汇总及 UI 均单独保留。
    static SessionSpan[]? TlClip(SessionSpan[]? spans,long start,long end){
        if(spans==null)return null;
        var trimmed=new List<SessionSpan>();long cursor=start;
        foreach(var s in spans.OrderBy(s=>s.Start)){
            long a=Math.Max(cursor,s.Start),b=Math.Min(end,s.End);
            if(a>=b)continue;
            trimmed.Add(s with{Start=a,End=b});cursor=b;
        }
        return trimmed.ToArray();
    }
    static SavedSession TlSlice(SavedSession original,long start,long end,string id){
        var spans=TlClip(original.Spans,start,end);
        var steps=original.Steps;
        if(original.Spans!=null&&spans!=null&&(original.Started!=start||original.Updated!=end)){
            // 跨日或拆分后排除只在另一段出现的路径。缺少归属证据的候选仍由用户决定。
            var known=original.Spans.SelectMany(s=>new[]{s.App,s.Path}).ToHashSet(TlCmp);
            var here=spans.SelectMany(s=>new[]{s.App,s.Path}).ToHashSet(TlCmp);
            steps=steps.Where(s=>!known.Contains(s.Path)||here.Contains(s.Path)).ToArray();
        }
        return original with{Id=id,Started=start,Updated=end,Steps=steps,Spans=spans};
    }
    static TimelineRecord TlRow(SavedSession entry,bool adjusted=false){
        var spans=entry.Spans??[];
        var projects=spans.Select(s=>s.Project).Where(p=>!string.IsNullOrEmpty(p)).Distinct().ToArray();
        var media=spans.Select(TlKind).Concat(entry.Steps.Where(s=>s.Kind=="file").Select(s=>TlMedium(s.Path))).Distinct().ToArray();
        return new(entry,projects,media.Length==0?["other"]:media,TlId(),adjusted);
    }

    SqliteConnection TlOpen(){
        // SQLite provider 已由 InitIndex 初始化。关闭连接池，托盘状态不保留历史库连接。
        var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=TimelineFile,Pooling=false,ForeignKeys=true,DefaultTimeout=2}.ToString());
        try{db.Open();return db;}catch{db.Dispose();throw;}
    }
    static SqliteCommand TlSql(SqliteConnection db,SqliteTransaction? tx,string sql,params object[] values){
        var cmd=db.CreateCommand();cmd.Transaction=tx;cmd.CommandText=sql;
        for(int k=0;k<values.Length;k++)cmd.Parameters.AddWithValue("$p"+k,values[k]);
        return cmd;
    }
    static int TlExec(SqliteConnection db,SqliteTransaction? tx,string sql,params object[] values){
        using var cmd=TlSql(db,tx,sql,values);return cmd.ExecuteNonQuery();
    }
    void InitTimeline(){
        try{
            using var db=TlOpen();
            TlExec(db,null,"""
                PRAGMA journal_mode=WAL;
                CREATE TABLE IF NOT EXISTS imported(source TEXT PRIMARY KEY);
                CREATE TABLE IF NOT EXISTS entries(
                    id TEXT PRIMARY KEY, day TEXT NOT NULL, began INTEGER NOT NULL, ended INTEGER NOT NULL,
                    active INTEGER, words TEXT NOT NULL, payload TEXT NOT NULL);
                CREATE INDEX IF NOT EXISTS tl_time ON entries(began DESC,id);
                CREATE INDEX IF NOT EXISTS tl_day ON entries(day,began DESC);
                CREATE TABLE IF NOT EXISTS tags(id TEXT REFERENCES entries(id) ON DELETE CASCADE,
                    kind TEXT, value TEXT COLLATE NOCASE, PRIMARY KEY(id,kind,value));
                CREATE INDEX IF NOT EXISTS tl_tags ON tags(kind,value,id);
                CREATE TABLE IF NOT EXISTS spans(id TEXT REFERENCES entries(id) ON DELETE CASCADE,
                    path TEXT COLLATE NOCASE, project TEXT, medium TEXT, elapsed INTEGER NOT NULL);
                CREATE INDEX IF NOT EXISTS tl_intervals ON spans(id);
                """);
            using var tx=db.BeginTransaction();
            foreach(var entry in sessions)TlImport(db,tx,entry);
            tx.Commit();timelineError=null;
        }catch(Exception e){timelineError="无法打开时间轴。"+e.Message;}
    }
    void TimelineSave(SavedSession entry){
        try{
            if(timelineError!=null)InitTimeline();
            if(timelineError!=null)throw new IOException(timelineError);
            using var db=TlOpen();
            using var tx=db.BeginTransaction();
            TlImport(db,tx,entry);tx.Commit();
            PostFlow(new{type="timelineChanged"});
        }catch(Exception e){Warn("时间轴保存失败，最近记录仍可恢复。"+e.Message);}
    }
    void TlImport(SqliteConnection db,SqliteTransaction tx,SavedSession entry){
        // 使用独立来源表去重。时间轴上的修订、合并、拆分和删除不会在下次启动后被原记录复写。
        if(TlExec(db,tx,"INSERT OR IGNORE INTO imported VALUES($p0)",entry.Id)==0)return;
        var origin=state["contexts"]?.AsArray().FirstOrDefault(c=>c?["id"]?.ToString()==entry.Origin);
        string project=origin?["project"]?.ToString()??"";
        long start=entry.Started,end=Math.Max(start,entry.Updated);
        do{
            // 用本地日历下一次午夜处理夏令时变化，不能固定加 24 小时。
            var next=new DateTimeOffset(DateTimeOffset.FromUnixTimeMilliseconds(start).LocalDateTime.Date.AddDays(1));
            long stop=Math.Min(end,next.ToUnixTimeMilliseconds());
            if(stop<start||stop==start&&end>start)throw new InvalidDataException("无效的本地日期。");
            var part=TlSlice(entry,start,stop,"history-"+TlId());
            var row=TlRow(part);
            if(row.Projects.Length==0&&project!="")row=row with{Projects=[project]};
            if(row.Projects.Length==0&&entry.Spans==null&&part.Steps.Any(s=>s.Kind=="file")){
                // 旧版没有时段归属，优先沿用原上下文，其次根据已确认的工程套用已有规则。
                var lookup=BuildProjectLookup();
                row=row with{Projects=part.Steps.Where(s=>s.Kind=="file"&&s.On)
                    .Select(s=>lookup(s.Path)).Where(id=>id!="").Distinct().ToArray()};
            }
            TlWrite(db,tx,row);start=stop;
        }while(start<end);
    }
    static void TlWrite(SqliteConnection db,SqliteTransaction tx,TimelineRecord row){
        var e=row.Entry;
        string words=string.Join('\n',e.Steps.Select(s=>s.Name+"\n"+s.Path)
            .Concat((e.Spans??[]).Select(s=>s.Path+"\n"+s.App).Distinct(TlCmp)).Prepend(e.Name)).ToUpperInvariant();
        TlExec(db,tx,"INSERT INTO entries VALUES($p0,$p1,$p2,$p3,$p4,$p5,$p6)",
            e.Id,TlDay(e.Started),e.Started,e.Updated,e.Spans==null?DBNull.Value:e.Spans.Sum(s=>s.End-s.Start),words,JsonSerializer.Serialize(row,WireJson));
        void Tag(string kind,string value)=>TlExec(db,tx,"INSERT OR IGNORE INTO tags VALUES($p0,$p1,$p2)",e.Id,kind,value);
        foreach(var project in row.Projects)Tag("project",project);
        foreach(var medium in row.Media)Tag("medium",medium);
        foreach(var path in e.Steps.Where(s=>s.Kind=="file").Select(s=>s.Path)
            .Concat((e.Spans??[]).Select(s=>s.Path)).Where(s=>s!="").Distinct(TlCmp))Tag("path",path.ToUpperInvariant());
        // 按工程聚合前台时长，避免筛选一份工程时把同一会话内的全部工作都归到它身上。
        foreach(var group in (e.Spans??[]).GroupBy(s=>new{path=s.Path.ToUpperInvariant(),
            project=s.Project,
            medium=row.Media.Length==1&&row.OverrideMedium?row.Media[0]:TlKind(s)}))
            TlExec(db,tx,"INSERT INTO spans VALUES($p0,$p1,$p2,$p3,$p4)",e.Id,group.Key.path,group.Key.project,group.Key.medium,group.Sum(s=>s.End-s.Start));
    }
}
