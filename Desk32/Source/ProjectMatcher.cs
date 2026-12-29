// 原生快捷面板不启动 WebView。打开面板时按当前规则计算企划搜索词，关闭后不保留逐文件结果。
// 匹配约定同 classification.js。两端共用 rules.json 和 desk.json 的覆盖，避免改变规则后重扫磁盘。
using System.Text.Json.Nodes;

namespace AngelDesk;
sealed class ProjectMatcher
{
    static readonly JsonObject Defaults=ReadDefaults();
    static JsonObject ReadDefaults()
    {
        using var stream=typeof(ProjectMatcher).Assembly.GetManifestResourceStream("rules.json")!;
        return JsonNode.Parse(stream)!.AsObject();
    }
    readonly record struct Rule(string Project,string Group,string[] Folders,string[] Files,string[] Words);
    readonly List<Rule> rules=[];
    readonly Dictionary<string,string> titles=new();
    public ProjectMatcher(JsonObject state)
    {
        foreach(var list in new[]{Defaults["projects"],state["custom"]}){
            if(list is JsonObject projects)
                foreach(var (id,labels) in projects)titles[id]=labels![0]!.ToString();
        }
        static string[] Terms(JsonNode? node)=>(node?.ToString()??"").Split([',','，','、',';','；','\n'],
            StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Select(s=>s.Replace('/','\\')).ToArray();
        foreach(var r in (state["rules"]??Defaults["rules"])!.AsArray()){
            var id=r!["project"]!.ToString();
            if(!titles.ContainsKey(id)||r["enabled"]?.GetValue<bool>()!=true)continue;
            string folder=(r["folder"]?.ToString()??"").Trim().Replace('/','\\');
            string[] parts=Path.IsPathFullyQualified(folder.Trim('"'))?[folder]:Terms(r["folder"]);
            var folders=parts.Select(p=>"\\"+p.Trim('"').TrimEnd('\\')+"\\").ToArray();
            rules.Add(new(id,r["group"]?.ToString()??"",folders,Terms(r["file"]),Terms(r["words"])));
        }
    }
    // null 表示未指定，空字符串是用户主动固定为独立工程。备用副本不主动分配企划。
    public IReadOnlyDictionary<string,string> Titles=>titles;
    public string Resolve(string? choice,string path,string name,string group,string note,bool directory,bool backup)
    {
        string id=choice??"@auto";
        if(id=="@auto"){
            id="";
            if(!backup){
                path=path.Replace('/','\\');
                string folder="\\"+(directory?path:Path.GetDirectoryName(path))+"\\";
                string file=Path.GetFileName(path);
                string text=path+"\n"+name.Replace('/','\\')+"\n"+note.Replace('/','\\');
                static bool Match(string[] terms,string value){
                    foreach(string part in terms)if(value.Contains(part,StringComparison.OrdinalIgnoreCase))return true;
                    return terms.Length==0;
                }
                foreach(var r in rules){
                    if(r.Group!=""&&r.Group!=group)continue;
                    if(!Match(r.Folders,folder)||!Match(r.Files,file)||!Match(r.Words,text))continue;
                    id=r.Project;break;
                }
            }
        }
        return id;
    }
    // 搜索展示与收件箱、时间轴持久化均使用同一企划 ID，不从展示名称反向推断。
    public string Keywords(string? choice,string path,string name,string group,string note,bool directory,bool backup)
    {
        string id=Resolve(choice,path,name,group,note,directory,backup);
        return id+" "+titles.GetValueOrDefault(id,"独立工程")+(id switch{
            "scores" or "artwork" or "zero" or "gallery"=>" 创作合集",
            "practice"=>" 视唱练耳",_=>""
        });
    }
}
