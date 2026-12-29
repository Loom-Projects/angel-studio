// 查询只传一页摘要，统计直接在 SQLite 里做。整理操作与导入都用短事务，
// 版本已改变或存在跨日、重叠等冲突时整次回滚，绝不向文件系统提交工程操作。
using Microsoft.Data.Sqlite;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AngelDesk;
sealed partial class Desk
{
    static TimelineRecord TlDecode(string json)=>JsonSerializer.Deserialize<TimelineRecord>(json,WireJson)
        ??throw new InvalidDataException("未能读取时间轴条目。");
    TimelineResult ReadTimeline(TimelineQuery query,string[]? scope=null){
        using var db=TlOpen();
        using var tx=db.BeginTransaction(deferred:true);
        var values=new List<object>();var tests=new List<string>();var selected=new List<string>();
        string Param(string value){values.Add(value);return "$p"+(values.Count-1);}
        if(!string.IsNullOrEmpty(query.Day))tests.Add("e.day="+Param(query.Day));
        if(!string.IsNullOrWhiteSpace(query.Text))tests.Add("instr(e.words,"+Param(query.Text.Trim().ToUpperInvariant())+")>0");
        // kind 只能是本地固定列名，外部传入的路径、企划 ID 和查询词一律使用参数。
        void Tag(string kind,string? value){
            if(string.IsNullOrEmpty(value))return;
            string condition=kind=="project"?" IN (SELECT value FROM json_each("+Param(JsonSerializer.Serialize(scope??ProjectIds(value)))+"))":"="+Param(value);
            tests.Add($"e.id IN (SELECT id FROM tags WHERE kind='{kind}' AND value{condition})");
            selected.Add("s."+kind+condition);
        }
        Tag("project",query.Project);Tag("medium",query.Medium);Tag("path",query.Path?.ToUpperInvariant());
        string where=tests.Count==0?"":" WHERE "+string.Join(" AND ",tests);
        string metric=selected.Count==0?"e.active":
            "(SELECT SUM(elapsed) FROM spans s WHERE s.id=e.id AND "+string.Join(" AND ",selected)+")";
        int total,known;long elapsed,active;
        using(var summary=TlSql(db,tx,"SELECT COUNT(*),COALESCE(SUM(e.ended-e.began),0),COALESCE(SUM("+metric+"),0),COUNT(e.active) FROM entries e"+where,values.ToArray())){
            using var r=summary.ExecuteReader();r.Read();
            total=r.GetInt32(0);elapsed=r.GetInt64(1);active=r.GetInt64(2);known=r.GetInt32(3);
        }
        int pages=Math.Max(1,(total+TimelinePageSize-1)/TimelinePageSize),page=Math.Clamp(query.Page,0,pages-1);
        var rows=new List<TimelineRecord>();
        using(var read=TlSql(db,tx,"SELECT e.payload FROM entries e"+where+
            $" ORDER BY e.began DESC,e.id LIMIT {TimelinePageSize} OFFSET {page*TimelinePageSize}",values.ToArray())){
            using var data=read.ExecuteReader();
            while(data.Read())rows.Add(TlDecode(data.GetString(0)));
        }
        tx.Commit();return new(total,elapsed,active,known,page,pages,rows.ToArray());
    }
    // 时间轴不会将历史时段数组或多年的路径一次性塞进网页。详细前台数据只按应用与工程汇总。
    static object TlSummary(TimelineRecord row){
        var e=row.Entry;
        return new{entry=e with{Spans=null},row.Projects,row.Media,row.Revision,row.Adjusted,
            active=e.Spans?.Sum(s=>s.End-s.Start),
            detail=(e.Spans??[]).GroupBy(s=>new{s.App,s.Path}).Select(g=>new{g.Key.App,g.Key.Path,duration=g.Sum(s=>s.End-s.Start)})
                .OrderByDescending(r=>r.duration).Take(48).ToArray()};
    }
    sealed record TimelineEdit(string Command,string Id,string Revision,string? Other=null,string? OtherRevision=null,
        string? Name=null,string? Project=null,string? Medium=null,long At=0,long Start=0,long End=0);
    void EditTimeline(TimelineEdit edit){
        using var db=TlOpen();using var tx=db.BeginTransaction();
        TimelineRecord Current(string? id,string? revision){
            using var cmd=TlSql(db,tx,"SELECT payload FROM entries WHERE id=$p0",id??"");
            if(cmd.ExecuteScalar() is not string raw)throw new InvalidOperationException("这条记录已移除，请刷新后重试。");
            var stored=TlDecode(raw);
            if(stored.Revision!=revision)throw new InvalidOperationException("记录已被修改，请刷新后重试。");
            return stored;
        }
        void Remove(string id)=>TlExec(db,tx,"DELETE FROM entries WHERE id=$p0",id);
        var row=Current(edit.Id,edit.Revision);var e=row.Entry;
        void Rewrite(SavedSession next){
            var changed=TlRow(next,adjusted:true);
            // 手动指定的归属优先；仅拆分时重新计算各半段的企划与媒介，避免带入另一段的工作。
            if(changed.Projects.Length==0&&row.Entry.Spans==null)changed=changed with{Projects=row.Projects};
            if(row.OverrideMedium)changed=changed with{Media=row.Media,OverrideMedium=true};
            TlWrite(db,tx,changed);
        }
        switch(edit.Command){
            case "remove":Remove(e.Id);break;
            case "edit":{
                string caption=edit.Name?.Trim()??"";
                if(caption.Length is <1 or >120)throw new ArgumentException("请填写 1 至 120 字的工作名称。");
                if(edit.Medium is not (null or "" or "music" or "design" or "project" or "other"))throw new ArgumentException("不支持此媒介。");
                if(edit.Start<e.Started||edit.End>e.Updated||edit.Start>edit.End||edit.Start==edit.End&&e.Started!=e.Updated)
                    throw new ArgumentException("只能在原记录范围内裁剪，请核对起止时间。");
                var next=TlSlice(e,edit.Start,edit.End,e.Id) with{Name=caption};
                // 只在用户明确指定企划时重新归属所有前台区间。只改名称、裁剪或拆分时，
                // 不能因为本次只识别出一个企划，就把原本未知的区间一并统计进去。
                if(!string.IsNullOrEmpty(edit.Project)&&next.Spans!=null)
                    next=next with{Spans=next.Spans.Select(s=>s with{Project=edit.Project}).ToArray()};
                Remove(e.Id);
                TlWrite(db,tx,row with{Entry=next,Adjusted=true,Revision=TlId(),
                    Projects=string.IsNullOrEmpty(edit.Project)?row.Projects:[edit.Project],
                    OverrideMedium=row.OverrideMedium||!string.IsNullOrEmpty(edit.Medium),
                    Media=string.IsNullOrEmpty(edit.Medium)?row.Media:[edit.Medium]});
                break;
            }
            case "split":{
                if(edit.At<=e.Started||edit.At>=e.Updated)throw new ArgumentException("拆分点必须位于这段工作的起止时间之间。");
                Remove(e.Id);
                Rewrite(TlSlice(e,e.Started,edit.At,e.Id));
                Rewrite(TlSlice(e,edit.At,e.Updated,"history-"+TlId()) with{Name=e.Name+" · 续"});
                break;
            }
            case "merge":{
                var other=Current(edit.Other,edit.OtherRevision);var b=other.Entry;
                if(b.Started<e.Started){(e,b)=(b,e);(row,other)=(other,row);}
                if(b.Id==e.Id||b.Started<e.Updated||TlDay(e.Started)!=TlDay(b.Started))throw new ArgumentException("只能合并同一天内互不重叠的相邻记录。");
                if((e.Spans==null)!=(b.Spans==null))throw new ArgumentException("旧版记录没有前台时长，不能与新记录合并。");
                using var barrier=TlSql(db,tx,"SELECT COUNT(*) FROM entries WHERE began>=$p0 AND began<=$p1 AND id NOT IN ($p2,$p3)",e.Started,b.Started,e.Id,b.Id);
                if((long)barrier.ExecuteScalar()!>0)throw new ArgumentException("中间还有其他记录，请先清除筛选。");
                var items=e.Steps.Concat(b.Steps).GroupBy(s=>s.Path,TlCmp).Select(g=>g.OrderByDescending(s=>s.On).First()).ToArray();
                bool rpp=false;
                for(int n=0;n<items.Length;n++)if(items[n].On&&items[n].Path.EndsWith(".rpp",StringComparison.OrdinalIgnoreCase)){
                    if(rpp)items[n]=items[n] with{On=false};
                    rpp=true;
                }
                // 合并后的会话跨度包含中间间隔，前台使用只相加两个原有的时段。
                var combined=e with{Updated=b.Updated,Steps=items,Spans=e.Spans?.Concat(b.Spans!).ToArray(),
                    Origin=e.Origin==b.Origin?e.Origin:""};
                Remove(e.Id);Remove(b.Id);
                var media=row.Media.Union(other.Media).ToArray();
                TlWrite(db,tx,new(combined,row.Projects.Union(other.Projects).ToArray(),media,TlId(),true,
                    media.Length==1&&(row.OverrideMedium||other.OverrideMedium)));
                break;
            }
            default:throw new InvalidOperationException("无法识别时间轴操作。");
        }
        tx.Commit();
    }
    async void TimelineCommand(JsonObject msg){
        string token=msg["token"]?.ToString()??"";
        try{
            if(timelineError!=null)InitTimeline();
            if(timelineError!=null)throw new IOException(timelineError);
            if(msg["command"]?.ToString()=="page"){
                var query=msg["query"]?.Deserialize<TimelineQuery>(WireJson)??new();
                var scope=ProjectIds(query.Project);
                var result=await Task.Run(()=>ReadTimeline(query,scope));
                PostFlow(new{type="timelinePage",token,result.Total,result.Active,result.Elapsed,result.Known,result.Page,result.Pages,
                    rows=result.Rows.Select(TlSummary)});
            }else{
                var edit=msg.Deserialize<TimelineEdit>(WireJson)??throw new ArgumentException("请求缺少时间轴操作。");
                await Task.Run(()=>EditTimeline(edit));
                PostFlow(new{type="timelineUpdated",token});
            }
        }catch(Exception e){PostFlow(new{type="timelineError",token,message="时间轴操作未完成。"+e.GetBaseException().Message});}
    }
}
