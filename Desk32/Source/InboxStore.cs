// 创作收件箱单独落盘。SQLite 连接只在读写期间存在，托盘待机时没有连接池、定时器或页面。
// 只保留附件的文本引用。工程路径、来源和企划在记录时定格，日后自动归类变化不会改写历史。
using Microsoft.Data.Sqlite;

namespace AngelDesk;
sealed partial class Desk
{
    static readonly string[] InboxKinds=["灵感","待办","问题","备忘"];
    sealed record InboxEntry(string Id,long Created,string Kind,string Text,CreativeLink Link,string Reference,
                             bool Archived=false,bool Converted=false);
    sealed record InboxResult(InboxEntry[] Rows,int Count,int Page,int Pages);
    sealed class InboxStore(string home)
    {
        readonly string connection=new SqliteConnectionStringBuilder{
            DataSource=Path.Combine(home,"inbox.db"),Pooling=false,DefaultTimeout=2
        }.ToString();
        const int PageSize=24;
        readonly object gate=new();
        bool initialized;
        SqliteConnection Open(){
            var db=new SqliteConnection(connection);
            try{
                db.Open();
                // 第一次查询可来自列表后台线程，第一次写入可同时来自原生速记窗。
                lock(gate){
                    if(!initialized){
                        using var cmd=db.CreateCommand();
                        cmd.CommandText="""
                            PRAGMA journal_mode=WAL;
                            CREATE TABLE IF NOT EXISTS notes(
                              id TEXT PRIMARY KEY,created INTEGER NOT NULL,kind TEXT NOT NULL,body TEXT NOT NULL,
                              path TEXT NOT NULL,project TEXT NOT NULL,name TEXT NOT NULL,evidence TEXT NOT NULL,
                              reference TEXT NOT NULL,archived INTEGER NOT NULL DEFAULT 0,converted INTEGER NOT NULL DEFAULT 0);
                            CREATE INDEX IF NOT EXISTS ordered_notes ON notes(archived,created DESC,id);
                            """;
                        cmd.ExecuteNonQuery();
                        initialized=true;
                    }
                }
                return db;
            }catch{db.Dispose();throw;}
        }
        const string Fields="id,created,kind,body,path,project,name,evidence,reference,archived,converted";
        static InboxEntry Read(SqliteDataReader row)=>new(row.GetString(0),row.GetInt64(1),row.GetString(2),row.GetString(3),
            new(row.GetString(4),row.GetString(5),row.GetString(6),row.GetString(7)),row.GetString(8),row.GetBoolean(9),row.GetBoolean(10));
        public InboxEntry Get(string id){
            using var db=Open();using var cmd=db.CreateCommand();
            cmd.CommandText="SELECT "+Fields+" FROM notes WHERE id=$id";
            cmd.Parameters.AddWithValue("$id",id);
            using var row=cmd.ExecuteReader();
            return row.Read()?Read(row):throw new InvalidOperationException("条目已移除，请刷新后重试。");
        }
        // 首页只显示有限条摘要，不查总数或读取附件。
        public object[] RecentIdeas(int limit,string[] keys){
            using var db=Open();using var cmd=db.CreateCommand();
            string filter=keys.Length==0?"":" AND project IN (SELECT value FROM json_each($scope))";
            cmd.CommandText="SELECT id,substr(body,1,140) FROM notes WHERE archived=0 AND kind='灵感'"+filter+" ORDER BY created DESC,id LIMIT $limit";
            if(keys.Length>0)cmd.Parameters.AddWithValue("$scope",System.Text.Json.JsonSerializer.Serialize(keys));
            cmd.Parameters.AddWithValue("$limit",limit);
            using var r=cmd.ExecuteReader();
            var rows=new List<object>();
            while(r.Read())rows.Add(new{id=r.GetString(0),kind="灵感",text=r.GetString(1)});
            return rows.ToArray();
        }
        public InboxResult List(string query,string kind,string project,bool archived,int requested,string[]? scope=null){
            // 搜索只解析文本，无通配符或 SQL 语法。两次读取共用快照，归档末页最后一项时自动退页。
            using var db=Open();using var tx=db.BeginTransaction(deferred:true);
            using var cmd=db.CreateCommand();cmd.Transaction=tx;
            string where=" FROM notes WHERE archived=$archived";
            cmd.Parameters.AddWithValue("$archived",archived);
            if(kind!=""){where+=" AND kind=$kind";cmd.Parameters.AddWithValue("$kind",kind);}
            if(scope?.Length>1){
                where+=" AND project IN (SELECT value FROM json_each($scope))";
                cmd.Parameters.AddWithValue("$scope",System.Text.Json.JsonSerializer.Serialize(scope));
            }else if(project=="collection")where+=" AND project IN ('collection','zero','artwork','scores','gallery')";
            else if(project!=""){
                where+=" AND project=$project";cmd.Parameters.AddWithValue("$project",project=="@none"?"":project);
            }
            if(query!=""){
                where+=" AND instr(lower(body||char(10)||name||char(10)||path||char(10)||reference),lower($q))>0";
                cmd.Parameters.AddWithValue("$q",query);
            }
            cmd.CommandText="SELECT COUNT(*)"+where;
            int count=Convert.ToInt32(cmd.ExecuteScalar()),pages=Math.Max(1,(count+PageSize-1)/PageSize);
            int page=Math.Clamp(requested,1,pages);
            cmd.CommandText="SELECT "+Fields+where+" ORDER BY created DESC,id LIMIT $size OFFSET $offset";
            cmd.Parameters.AddWithValue("$size",PageSize);cmd.Parameters.AddWithValue("$offset",(page-1)*PageSize);
            var items=new List<InboxEntry>(PageSize);
            using(var rows=cmd.ExecuteReader())while(rows.Read())items.Add(Read(rows));
            tx.Commit();return new(items.ToArray(),count,page,pages);
        }
        public void Save(InboxEntry item,bool edit){
            if(!InboxKinds.Contains(item.Kind)||string.IsNullOrWhiteSpace(item.Text))throw new ArgumentException("请先输入内容。");
            using var db=Open();using var cmd=db.CreateCommand();
            cmd.CommandText=edit
                ?"UPDATE notes SET kind=$kind,body=$body,path=$path,project=$project,name=$name,evidence=$why,reference=$ref WHERE id=$id"
                :"INSERT INTO notes(id,created,kind,body,path,project,name,evidence,reference) VALUES($id,$time,$kind,$body,$path,$project,$name,$why,$ref)";
            if(!edit)cmd.Parameters.AddWithValue("$time",item.Created);
            cmd.Parameters.AddWithValue("$id",item.Id);cmd.Parameters.AddWithValue("$kind",item.Kind);
            cmd.Parameters.AddWithValue("$body",item.Text);cmd.Parameters.AddWithValue("$path",item.Link.Path);
            cmd.Parameters.AddWithValue("$project",item.Link.Project);cmd.Parameters.AddWithValue("$name",item.Link.Name);
            cmd.Parameters.AddWithValue("$why",item.Link.Evidence);cmd.Parameters.AddWithValue("$ref",item.Reference);
            if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("找不到原记录，未写入。");
        }
        public void Change(string id,bool? archived){
            using var db=Open();using var cmd=db.CreateCommand();
            cmd.CommandText=archived==null?"DELETE FROM notes WHERE id=$id":"UPDATE notes SET archived=$archive WHERE id=$id";
            cmd.Parameters.AddWithValue("$id",id);
            if(archived.HasValue)cmd.Parameters.AddWithValue("$archive",archived.Value);
            cmd.ExecuteNonQuery();
        }
        // 先在同一写事务内抢占转换标记，防止双击重复创建。待办写入失败会回滚标记，原笔记继续保留。
        public bool ConvertTask(string id,Action<string,CreativeLink> add){
            var item=Get(id);
            using var db=Open();using var tx=db.BeginTransaction();using var cmd=db.CreateCommand();
            cmd.Transaction=tx;cmd.CommandText="UPDATE notes SET converted=1 WHERE id=$id AND converted=0";
            cmd.Parameters.AddWithValue("$id",id);
            if(cmd.ExecuteNonQuery()!=1)return false;
            add(item.Text,item.Link);tx.Commit();return true;
        }
    }
}
