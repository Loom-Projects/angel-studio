// 21 · 主窗口和原生搜索共用正式工程投影。仍以 20 版的目录块为唯一事实来源，
// 纯备份目录不送往渲染进程，混合目录交给 SQLite 筛选。版本计数只缓存数字。
using Microsoft.Data.Sqlite;
using System.Text.Json;
namespace AngelDesk;

sealed partial class IndexStore
{
    public IEnumerable<string> MainBlocks(string[]? folders=null){
        using var db=Open();using var cmd=db.CreateCommand();
        cmd.CommandText="""
            SELECT CASE WHEN backups=0 THEN files ELSE
              (SELECT json_group_array(json(j.value)) FROM json_each(files) j
               WHERE NOT json_extract(j.value,'$.backup')) END
            FROM folders WHERE amount>backups
            """+(folders==null?"":" AND path=$p");
        if(folders==null){
            using var rows=cmd.ExecuteReader();
            while(rows.Read())yield return rows.GetString(0);
        }else{
            var p=cmd.Parameters.Add("$p",SqliteType.Text);
            foreach(var folder in folders){
                p.Value=folder;
                if(cmd.ExecuteScalar() is string block)yield return block;
            }
        }
    }

    // 一个写事务提交后才使缓存失效。并发读取若恰好跨越提交，不能污染下一次查询。
    long countRevision;
    (long Version,string Counts)? countCache;
    readonly object countLock=new();
    string VersionCounts(){
        long version=Interlocked.Read(ref countRevision);
        lock(countLock)if(countCache is {} cached&&cached.Version==version)return cached.Counts;
        using var db=Open();using var cmd=db.CreateCommand();
        cmd.CommandText="""
            SELECT json_extract(j.value,'$.family'),count(*)
            FROM folders d CROSS JOIN json_each(d.files) j
            WHERE d.backups>0 AND json_extract(j.value,'$.backup') GROUP BY 1
            """;
        using var rows=cmd.ExecuteReader();
        var groups=new Dictionary<string,int>();
        while(rows.Read())groups[rows.GetString(0)]=rows.GetInt32(1);
        string counts=JsonSerializer.Serialize(groups);
        lock(countLock)if(version==Interlocked.Read(ref countRevision))countCache=(version,counts);
        return counts;
    }
    public string MainPacket(string[]? part){
        return "{\"type\":\"scanRows\",\"counts\":"+VersionCounts()+",\"replace\":"+
            JsonSerializer.Serialize(part)+",\"blocks\":["+string.Join(',',MainBlocks(part))+"]}";
    }

    // 只在打开备份、整理建议、特定版本或已有备份引用时读取备份行。
    // 以参数绑定 family/ID，查询只访问 index.db，不列举磁盘目录。
    public string BackupPacket(int token,string family,string[] ids,CancellationToken ct){
        using var db=Open();using var cmd=db.CreateCommand();
        cmd.CommandText="""
            SELECT j.value FROM folders d CROSS JOIN json_each(d.files) j
            WHERE d.backups>0 AND json_extract(j.value,'$.backup')
            AND ($family='*' OR json_extract(j.value,'$.family')=$family
                 OR json_extract(j.value,'$.id') IN (SELECT value FROM json_each($ids)))
            """;
        cmd.Parameters.AddWithValue("$family",family);cmd.Parameters.AddWithValue("$ids",JsonSerializer.Serialize(ids));
        using var r=cmd.ExecuteReader();
        var b=new System.Text.StringBuilder("{\"type\":\"scanExtras\",\"token\":").Append(token).Append(",\"files\":[");
        bool first=true;
        while(r.Read()){
            ct.ThrowIfCancellationRequested();
            if(!first)b.Append(',');
            b.Append(r.GetString(0));first=false;
        }
        return b.Append("]}").ToString();
    }
}

sealed partial class Desk
{
    CancellationTokenSource? extraRead;
    async void ReadCopies(System.Text.Json.Nodes.JsonObject msg){
        extraRead?.Cancel();
        if(!ready||web==null||store==null||msg["cancel"]!=null)return;
        var view=web;
        int token=msg["token"]!.GetValue<int>();
        using var owner=new CancellationTokenSource();extraRead=owner;
        try{
            string family=msg["family"]?.ToString()??"";
            var ids=msg["ids"]?.Deserialize<string[]>()??[];
            string data=await Scheduled(()=>store.BackupPacket(token,family,ids,owner.Token),owner.Token);
            if(owner==extraRead&&!owner.IsCancellationRequested&&ready&&web==view)view.CoreWebView2.PostWebMessageAsJson(data);
        }catch(OperationCanceledException){}
        catch(Exception e){
            if(owner==extraRead&&ready&&web==view)view.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new{type="scanExtras",token,error=e.Message}));
        }finally{if(extraRead==owner)extraRead=null;}
    }
}
