// 驾驶舱只在首页挂载可见模块时读取本机历史。复用现有企划范围，不建立第二套索引。
using System.Text.Json.Nodes;
namespace AngelDesk;
sealed partial class Desk
{
    async void CockpitCommand(JsonObject msg){
        int token=msg["token"]!.GetValue<int>();
        var project=msg["project"]?.ToString()??"";
        var scope=ProjectIds(project);
        var linked=ProjectLinks(scope,"records");
        var paths=msg["paths"]?.AsArray().Select(p=>p!.ToString().ToUpperInvariant()).ToArray()??[];
        int Limit(string key)=>Math.Clamp(msg[key]?.GetValue<int>()??0,0,8);
        int history=Limit("history"),ideas=Limit("ideas");
        try{
            var result=await Task.Run(()=>{
                // 不计算全库统计，最多返回八条恢复清单，完整时段只供时间轴自己使用。
                var recent=new List<SavedSession>();
                if(history>0){
                    using var db=TlOpen();
                    string filter=project==""?"":" WHERE id IN (SELECT id FROM tags WHERE kind='project' AND value IN (SELECT value FROM json_each($p0)))"+
                        " OR id IN (SELECT value FROM json_each($p1)) OR id IN (SELECT id FROM tags WHERE kind='path' AND value IN (SELECT value FROM json_each($p2)))";
                    var args=project==""?Array.Empty<object>():new[]{scope,linked,paths}.Select(a=>(object)System.Text.Json.JsonSerializer.Serialize(a)).ToArray();
                    using var cmd=TlSql(db,null,"SELECT payload FROM entries"+filter+" ORDER BY began DESC,id LIMIT "+history,args);
                    using var r=cmd.ExecuteReader();
                    while(r.Read())recent.Add(TlDecode(r.GetString(0)).Entry with{Spans=null});
                }
                var notes=ideas>0?inbox.RecentIdeas(ideas,scope):null;
                return new{type="cockpit",token,history=recent,ideas=notes};
            });
            if(!stopping)PostFlow(result);
        }catch(Exception ex){if(!stopping)PostFlow(new{type="cockpit",token,error=ex.GetBaseException().Message});}
    }
}
