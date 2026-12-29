// 三个原生入口共用轻量关联器。只在用户记录、创建待办或保存时间轴时求值。
// 不保留第二份完整工程库，不从窗口标题直接创建可打开的路径。
using System.Text.Json.Nodes;
namespace AngelDesk;
sealed partial class Desk
{
    sealed record CreativeLink(string Path,string Project,string Name,string Evidence);
    readonly Dictionary<string,JsonObject> pendingTasks=new();

    IEnumerable<JsonNode?> HandEntries(){
        if(catalog==null){
            using var data=typeof(Desk).Assembly.GetManifestResourceStream("catalog.json")!;
            catalog=JsonNode.Parse(data)!.AsArray();
        }
        return catalog.Concat(state["added"]?.AsArray()??new JsonArray());
    }
    // 规则和覆盖项在界面线程取快照。返回的函数可交给后台匹配线程，同一批不会混入中途修改的归属。
    Func<string,string> BuildProjectLookup(){
        var matcher=new ProjectMatcher(state);
        var manual=new Dictionary<string,(string Id,string Name,string Group,string Note,string? Choice)>(StringComparer.OrdinalIgnoreCase);
        var edits=state["edits"]?.DeepClone();
        foreach(var row in HandEntries()){
            string id=row!["id"]!.ToString();
            string Value(string key)=>(edits?[id]?[key]??row[key])?.ToString()??"";
            manual[Value("path")]=(id,Value("name"),Value("group"),Value("note"),
                edits?[id]?["project"]?.ToString()??(Value("project")==""?null:Value("project")));
        }
        return path=>{
            if(!Local(path))return "";
            if(manual.TryGetValue(path,out var m))return matcher.Resolve(m.Choice,path,m.Name,m.Group,m.Note,false,false);
            var edit=edits?[IndexRules.FileId(path)];
            return matcher.Resolve(edit?["project"]?.ToString(),path,edit?["name"]?.ToString()??ProjectName(path),
                edit?["group"]?.ToString()??IndexRules.GroupFor(path),edit?["note"]?.ToString()??"",false,IndexRules.BackupName(path));
        };
    }
    CreativeLink LinkForPath(string path){
        if(!Local(path))return new("","","","未关联");
        var project=BuildProjectLookup()(path);
        return new(path,project,ProjectName(path),project.Length>0?"工程库与归类规则":"当前工程");
    }
    CreativeLink ManualLink(){
        var id=state["currentContext"]?.ToString();
        var ctx=state["contexts"]?.AsArray().FirstOrDefault(x=>x?["id"]?.ToString()==id);
        var focus=state["projectFocus"]?.ToString()??"";
        if(focus!=""&&!ProjectIds(focus).Contains(ctx?["project"]?.ToString()))return new("",focus,"","聚焦企划 · 可改选");
        if(ctx==null)return new("","","","未识别到当前工程");
        var project=ctx["project"]?.ToString()??"";
        var flow=state["flows"]?.AsArray().FirstOrDefault(x=>x?["id"]?.ToString()==ctx["flowId"]?.ToString());
        var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var list in new[]{flow?["steps"],ctx["steps"]})
            foreach(var step in list?.AsArray()??new JsonArray()){
                string path=step?["path"]?.ToString()??"";
                if(step?["kind"]?.ToString()!="file"||!ProjectPath(path))continue;
                bool selected=ctx["selection"]?["file|"+path.ToLowerInvariant()]?.GetValue<bool>()??step["on"]?.GetValue<bool>()??false;
                if(selected)paths.Add(path);
            }
        if(paths.Count!=1)return new("",project,"",project==""?"可手选工程":"当前上下文 · 仅企划");
        var file=LinkForPath(paths.First());
        return file with{Project=project==""?file.Project:project,Evidence="当前上下文 · 可改选"};
    }
    // 在记录窗口获取焦点前，先复制当前前台样本。后台只查缓存，不能让后续的切窗改变本次灵感的归属。
    async Task<CreativeLink> CurrentLinkAsync(){
        ReadForeground();
        var take=capture;
        if(take?.Latest is not {} latest)return ManualLink();
        var snapshot=new CreativeTake();
        snapshot.Observe(latest.App,latest.Title);
        lock(take.Changed)snapshot.Changed.UnionWith(take.Changed);
        var launched=take.Opened.Where(p=>KnownEditor(latest.App,p)).ToArray();
        // 标题已给出完整工程路径时没有必要反序列化整份 SQLite 索引。
        // 仍走统一的 ResolveCapture，确保路径必须真实存在或已有对应入口。
        bool direct=shownPath.IsMatch(latest.Title);
        var hand=KnownFiles().Concat(launched).ToArray();
        var projectFor=BuildProjectLookup();
        string focus=state["projectFocus"]?.ToString()??"";
        return await Task.Run(()=>{
            SavedSession result;
            try{result=ResolveCapture(snapshot,direct?hand:SessionFiles(hand),NowMs());}
            catch(Exception ex) when(ex is Microsoft.Data.Sqlite.SqliteException or IOException or System.Text.Json.JsonException){
                result=ResolveCapture(snapshot,hand,NowMs());
            }
            var matches=result.Steps.Where(s=>s.Kind=="file").ToArray();
            if(matches.Length==1){
                var item=matches[0];
                return new CreativeLink(item.Path,projectFor(item.Path),item.Name,item.On?item.Evidence:"唯一标题匹配 · 请核对");
            }
            if(matches.Length>1)return new CreativeLink("",focus,"","存在同名工程，请手选");
            if(launched.Length==1){
                string path=launched[0];
                return new CreativeLink(path,projectFor(path),ProjectName(path),"本轮启动目标 · 请核对");
            }
            return new CreativeLink("",focus,"","当前软件未显示明确的工程名");
        });
    }
    // 原生快捷入口可在主页面载入或切回托盘的交接期间新增待办。网页确认收到前，
    // 对旧快照做幂等合并，避免尚未处理通知的 WebView 用过期 tasks 数组覆盖新任务。
    void KeepNativeTasks(){
        var list=state["tasks"]!.AsArray();
        foreach(var (key,value) in pendingTasks.ToArray()){
            if(list.Any(t=>t?["id"]?.ToString()==key))pendingTasks.Remove(key);
            else list.Insert(0,value.DeepClone());
        }
    }
    void AddLinkedTask(string text,CreativeLink link){
        text=text.Trim();
        if(text=="")throw new ArgumentException("请先填写待办内容");
        string target=link.Project==""?"":"@"+link.Project;
        if(Local(link.Path)){
            foreach(var row in HandEntries()){
                string k=row!["id"]!.ToString();
                if(string.Equals((state["edits"]?[k]?["path"]??row["path"])?.ToString(),link.Path,StringComparison.OrdinalIgnoreCase)){
                    target=k;break;
                }
            }
            // 索引以目录为块，按主键单查。未收录工程仍可通过关联企划找到待办。
            if((target==""||target.StartsWith('@'))&&store!=null){
                try{
                    var file=store.Blocks([Path.GetDirectoryName(link.Path)!]).SelectMany(IndexStore.Parse)
                        .FirstOrDefault(f=>string.Equals(f.path,link.Path,StringComparison.OrdinalIgnoreCase));
                    if(file!=null)target=file.id;
                }catch(Exception e) when(e is IOException or Microsoft.Data.Sqlite.SqliteException or System.Text.Json.JsonException){}
            }
            if(link.Project!=""&&BuildProjectLookup()(link.Path)!=link.Project)target="@"+link.Project;
        }
        var id="n"+Guid.NewGuid().ToString("N");
        var rowTask=new JsonObject{["id"]=id,["title"]=text,["link"]=target,
            ["due"]=DateTime.Today.ToString("yyyy-MM-dd"),["done"]=false};
        var tasks=state["tasks"]!.AsArray();
        tasks.Insert(0,rowTask);
        Store();
        if(failedWrite){tasks.RemoveAt(0);throw new IOException("未能保存待办，请检查工作站数据目录。");}
        mini?.RefreshRows();light?.RefreshToday();
        if(web!=null){
            pendingTasks[id]=rowTask;
            PostFlow(new{type="deskTask",item=rowTask});
        }
    }
    async void QuickTask(string text){
        try{
            var link=await CurrentLinkAsync();
            if(!stopping){AddLinkedTask(text,link);Warn("已加入今日待办");}
        }catch(Exception e){Warn("无法新增待办。"+e.Message);}
    }
    void OpenLatest(){
        // 聚焦时让页面沿用首页的范围判断，避免全局继续工作绕开筛选取到上次的其他企划。
        if(!string.IsNullOrEmpty(state["projectFocus"]?.ToString())){
            Switch(Mode.Desk,"flows","@focused");return;
        }
        var manual=state["contexts"]?.AsArray().FirstOrDefault(x=>x?["id"]?.ToString()==state["currentContext"]?.ToString());
        long stamp=Math.Max(manual?["updated"]?.GetValue<long>()??0,state["preferManual"]?.GetValue<long>()??0);
        string? id=sessions.FirstOrDefault() is {} latest&&latest.Updated>stamp?latest.Id:manual?["id"]?.ToString();
        Switch(Mode.Desk,"flows",id==null?null:"@flow/"+id);
    }
    void SetQuiet(bool enabled){flowQuiet=enabled;UpdateFlowMode();}
}
