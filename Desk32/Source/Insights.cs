// 20 · 回顾只在用户打开面板或提交筛选时计算。单次只保留一天的端点，
// 发送给网页的是汇总数字和企划 ID，不需要传输历史路径、窗口标题或恢复步骤。
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AngelDesk;
sealed partial class Desk
{
    sealed class InsightTotals {
        public int Dated {get;set;}
        public int Unknown {get;set;}
        public int Switches {get;set;}
        public long Active {get;set;}
        public long Overlap {get;set;}
        public long[] Hours {get;}=new long[24];
        public Dictionary<string,long> Projects {get;}=[];
        public Dictionary<string,long> Media {get;}=[];
        public Dictionary<string,string> Latest {get;}=[];
    }
    readonly record struct InsightEdge(long At,string Project,string Medium,int Delta);
    // 按端点求前台时间并集。同一时刻出现互斥归属时计入「未归类」，不让两个企划同时拿到整段时长。
    // 切换仅计算当天相接的两个明确企划。未知归属、前台空档和日界切断链条。
    static void CountInsightDay(InsightTotals result,List<InsightEdge> events,HashSet<string> scope,CancellationToken token){
        if(events.Count==0)return;
        events.Sort((a,b)=>a.At.CompareTo(b.At));
        var projects=new Dictionary<string,int>();var media=new Dictionary<string,int>();
        static void Adjust(Dictionary<string,int> items,string k,int delta){
            var n=items.GetValueOrDefault(k)+delta;
            if(n==0)items.Remove(k);else items[k]=n;
        }
        long cursor=events[0].At;
        string previous="";int depth=0;bool marked=false;
        foreach(var point in events){
            token.ThrowIfCancellationRequested();
            if(point.At>cursor){
                string project=projects.Count==1?projects.Keys.First():"";
                if(depth>0&&(scope.Count==0||scope.Contains(project))){
                    var kind=media.Count==1?media.Keys.First():"unknown";
                    var duration=point.At-cursor;
                    if(previous!=""&&project!=""&&previous!=project)result.Switches++;
                    previous=project;
                    result.Projects[project]=result.Projects.GetValueOrDefault(project)+duration;
                    result.Media[kind]=result.Media.GetValueOrDefault(kind)+duration;
                    result.Active+=duration;
                    if(depth>1)result.Overlap+=duration;
                    if(!marked){result.Dated++;marked=true;}
                    // 先换算为本地时间，再按实际经过的毫秒切到下一整点。夏令时回拨的重复小时会累加。
                    while(cursor<point.At){
                        var local=DateTimeOffset.FromUnixTimeMilliseconds(cursor).ToLocalTime();
                        long chunk=Math.Min(point.At-cursor,3600000-local.Minute*60000L-local.Second*1000L-local.Millisecond);
                        result.Hours[local.Hour]+=chunk;
                        cursor+=chunk;
                    }
                }else previous="";
            }
            cursor=point.At;
            Adjust(projects,point.Project,point.Delta);Adjust(media,point.Medium,point.Delta);depth+=point.Delta;
        }
        events.Clear();
    }
    InsightTotals ReadInsights(string begin,string end,string[] ids,CancellationToken token){
        static DateOnly Parse(string raw)=>DateOnly.ParseExact(raw,"yyyy-MM-dd",CultureInfo.InvariantCulture);
        if(Parse(begin)>Parse(end))throw new ArgumentException("起始日期不能晚于结束日期。");
        var result=new InsightTotals();var scope=ids.ToHashSet();
        using var db=TlOpen();using var tx=db.BeginTransaction(deferred:true);
        // 利用时间轴既有日期索引，按天流式读取前台时段。分企划时也先去重，再筛选，保证各视图口径一致。
        using(var query=TlSql(db,tx,"""
            SELECT day,active,json_extract(payload,'$.entry.spans'),
                   CASE WHEN json_extract(payload,'$.overrideMedium')=1 THEN json_extract(payload,'$.media[0]') END,
                   CASE WHEN active IS NULL THEN json_extract(payload,'$.projects') END
            FROM entries WHERE day BETWEEN $p0 AND $p1 ORDER BY day
            """,begin,end)){
            using var rows=query.ExecuteReader();
            string current="";var events=new List<InsightEdge>();
            while(rows.Read()){
                token.ThrowIfCancellationRequested();
                if(rows.IsDBNull(1)||rows.IsDBNull(2)){
                    if(scope.Count==0||!rows.IsDBNull(4)&&(JsonSerializer.Deserialize<string[]>(rows.GetString(4))??[]).Any(scope.Contains))result.Unknown++;
                    continue;
                }
                string day=rows.GetString(0);
                if(day!=current){CountInsightDay(result,events,scope,token);current=day;}
                var medium=rows.IsDBNull(3)?null:rows.GetString(3);
                foreach(var span in JsonSerializer.Deserialize<SessionSpan[]>(rows.GetString(2),WireJson)??[]){
                    if(span.End<=span.Start)continue;
                    var kind=medium??TlKind(span);
                    events.Add(new(span.Start,span.Project,kind,1));events.Add(new(span.End,span.Project,kind,-1));
                }
            }
            CountInsightDay(result,events,scope,token);
        }
        // 最后活动含期初以前的记录，才能识别整个区间都没有出现过的企划。无记录时不推断搁置天数。
        using(var recent=TlSql(db,tx,"""
            SELECT t.value,MAX(e.day) FROM tags t JOIN entries e ON e.id=t.id
            WHERE t.kind='project' AND e.day<=$p0 GROUP BY t.value
            """,end)){
            using var rows=recent.ExecuteReader();
            while(rows.Read()){
                token.ThrowIfCancellationRequested();
                var k=rows.GetString(0);
                if(scope.Count==0||scope.Contains(k))result.Latest[k]=rows.GetString(1);
            }
        }
        tx.Commit();return result;
    }

    CancellationTokenSource? insightRead;
    readonly SemaphoreSlim insightGate=new(1,1);
    void CancelInsights(){insightRead?.Cancel();insightRead=null;}
    async void InsightCommand(JsonObject msg){
        CancelInsights();
        if(msg["cancel"]?.GetValue<bool>()==true)return;
        var ticket=msg["token"]?.ToString();
        using var own=new CancellationTokenSource();insightRead=own;
        try{
            var begin=msg["begin"]?.ToString()??"";var end=msg["end"]?.ToString()??"";
            var ids=ProjectIds(msg["project"]?.ToString());
            // 连续切换范围时只保留最后一个请求。关闭窗口时取消计算，不保留常驻连接或刷新任务。
            await insightGate.WaitAsync(own.Token);
            try{
                var result=await Scheduled(()=>ReadInsights(begin,end,ids,own.Token),own.Token);
                if(!stopping&&!own.IsCancellationRequested)PostFlow(new{type="insights",token=ticket,result});
            }finally{insightGate.Release();}
        }catch(OperationCanceledException){}
        catch(Exception ex){
            if(!stopping&&!own.IsCancellationRequested)PostFlow(new{type="insights",token=ticket,error="回顾读取失败。"+ex.Message});
        }finally{if(insightRead==own)insightRead=null;}
    }
}
