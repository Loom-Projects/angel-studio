// 11 · 将层级和手动链接冻结在 UI 线程，SQL 线程只处理只读快照。
// 不在托盘保留关系表、文件副本或数据库连接。
using System.Text.Json;
using System.Text.Json.Nodes;
namespace AngelDesk;
sealed partial class Desk
{
    string[] ProjectIds(string? id){
        if(string.IsNullOrEmpty(id))return [];
        var keys=new HashSet<string>{id};
        if(id=="collection")keys.UnionWith(["zero","scores","artwork","gallery"]);
        if(state["parents"] is JsonObject parents){
            var children=parents.GroupBy(p=>p.Value?.ToString()??"").ToDictionary(g=>g.Key,g=>g.Select(p=>p.Key).ToArray());
            var todo=new Queue<string>(keys);
            while(todo.TryDequeue(out var k))
                if(children.TryGetValue(k,out var group))foreach(var child in group)if(keys.Add(child))todo.Enqueue(child);
        }
        return keys.ToArray();
    }
    // 时间轴只存 ID。单独关联的历史不修改原有时段和统计归属。
    string[] ProjectLinks(string[] keys,string field)=>keys.SelectMany(k=>
        state["spaces"]?[k]?["links"]?[field]?.AsArray().Select(n=>n!.ToString())??Enumerable.Empty<string>()).Distinct().ToArray();
    async void WorkspaceCommand(JsonObject msg){
        int token=msg["token"]!.GetValue<int>();
        bool picker=msg["picker"]?.GetValue<bool>()==true;
        try{
            var keys=ProjectIds(msg["project"]?.ToString());
            var ids=picker?msg["ids"]?.Deserialize<string[]>():ProjectLinks(keys,"records");
            var paths=msg["paths"]?.Deserialize<string[]>()?.Select(p=>p.ToUpperInvariant()).ToArray()??[];
            var text=(msg["text"]?.ToString()??"").Trim().ToUpperInvariant();
            int page=Math.Max(0,msg["page"]?.GetValue<int>()??0);
            var result=await Task.Run(()=>{
                using var db=TlOpen();
                using var tx=db.BeginTransaction(deferred:true);
                var args=new List<object>();
                string Bind(string value){args.Add(value);return "$p"+(args.Count-1);}
                string Set(string[] values)=>"(SELECT value FROM json_each("+Bind(JsonSerializer.Serialize(values))+"))";
                // 空间仅多读一条用来判断是否还有下一页，无需聚合全部历史。选择器需要总数才能翻页。
                string where=picker?(ids==null?"1":"id IN "+Set(ids)):
                    "id IN (SELECT id FROM tags WHERE kind='project' AND value IN "+Set(keys)+") OR id IN "+Set(ids!);
                if(!picker&&paths.Length>0)
                    where+=" OR id IN (SELECT id FROM tags WHERE kind='path' AND value IN "+Set(paths)+")";
                if(picker&&text!="")where+=" AND instr(words,"+Bind(text)+")>0";
                int count=0;
                if(picker){
                    using var n=TlSql(db,tx,"SELECT COUNT(*) FROM entries WHERE "+where,args.ToArray());
                    count=Convert.ToInt32(n.ExecuteScalar());
                }
                var rows=new List<SavedSession>();
                using(var cmd=TlSql(db,tx,"SELECT payload FROM entries WHERE "+where+" ORDER BY began DESC,id "+
                    (picker?"LIMIT 24 OFFSET "+(24L*page):"LIMIT 7 OFFSET "+(6L*page)),args.ToArray())){
                    using var r=cmd.ExecuteReader();
                    while(r.Read())rows.Add(TlDecode(r.GetString(0)).Entry with{Spans=null});
                }
                tx.Commit();
                return new{type="workspace",picker,token,total=count,rows};
            });
            if(!stopping)PostFlow(result);
        }catch(Exception e){if(!stopping)PostFlow(new{type="workspace",picker,token,error="无法读取记录。"+e.GetBaseException().Message});}
    }
}
