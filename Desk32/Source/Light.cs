// 29 · 轻量工作台和小窗、完整工作站由同一个 Switch 管理。切走就销毁控件，
// 托盘中只留一份布局配置和本次未提交的待办草稿，不往网页快照里塞 UI 偏好。
using System.Text.Json;
using System.Text.Json.Nodes;
namespace AngelDesk;

sealed record LightPlan
{
    public static readonly Dictionary<string,string> Cards=new(){
        ["spaces"]="空间与企划",["today"]="今日待办",["recent"]="最近访问",
        ["fav"]="我的收藏",["quick"]="快捷入口",["flows"]="工作流与现场"
    };
    public static readonly Dictionary<string,string> Tools=new(){
        ["navigator"]="创作导航",["triage"]="待整理",["direct"]="直达设置",["note"]="记录灵感",["resume"]="选择恢复",["files"]="资源库",["mini"]="静止小窗",
        ["keys"]="快捷键",["tray"]="收至托盘",["inbox"]="收件箱",["rooms"]="工作空间",
        ["tasks"]="全部待办",["timeline"]="时间轴",["jumps"]="智能入口",["flows"]="工作流"
    };
    public string[] Modules {get;init;}=["spaces","today","recent","fav"];
    public string[] Actions {get;init;}=["note","resume","files","mini","keys","tray"];
    public int Rows {get;init;}=4;
    public int Columns {get;init;}=2;
    public int Startup {get;init;} // 与 Mode 枚举解耦，顺序同布局设置下拉框。

    // 损坏配置或来自未来版本的未知功能不能变成任意命令。空操作栏合法，空内容区回退默认值。
    public LightPlan Clean(){
        var cards=(Modules??[]).Where(k=>k!=null&&Cards.ContainsKey(k)).Distinct().ToArray();
        return this with{
            Modules=cards.Length>0?cards:new LightPlan().Modules,
            Actions=(Actions??[]).Where(k=>k!=null&&Tools.ContainsKey(k)).Distinct().Take(6).ToArray(),
            Rows=Math.Clamp(Rows,2,8),Columns=Columns==1?1:2,Startup=Startup is >=0 and <=3?Startup:0
        };
    }
}

sealed partial class Desk
{
    LightBoard? light;
    LightPlan? lightPlan;
    string lightDraft="";
    Point? lightLocation;
    string LightFile=>Path.Combine(dir,"light.json");
    LightPlan LayoutPlan=>lightPlan??=LoadLightPlan();
    LightPlan LoadLightPlan(){
        try{
            if(File.Exists(LightFile))return JsonSerializer.Deserialize<LightPlan>(File.ReadAllText(LightFile))?.Clean()??new();
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException){
            Warn("暂时不能读取轻量布局，已采用默认布局。");
        }
        return new();
    }
    bool SaveLightPlan(LightPlan plan){
        try{
            var next=plan.Clean();
            File.WriteAllText(LightFile+".tmp",JsonSerializer.Serialize(next));
            File.Move(LightFile+".tmp",LightFile,true);
            lightPlan=next;return true;
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){return false;}
    }
    // 首次托盘启动和显式命令行无需读布局。导入总是先进入完整工作站核对清单。
    public Mode StartMode(string[] args)=>args.Contains("--tray")?Mode.Tray:args.Contains("--mini")?Mode.Mini:
        args.Contains("--light")?Mode.Light:args.Contains("--desk")||check?Mode.Desk:
        LayoutPlan.Startup==3?Mode.Tray:PreferredMode();
    Mode PreferredMode()=>LayoutPlan.Startup switch{1=>Mode.Light,2=>Mode.Mini,_=>Mode.Desk};
    void ReleaseLight(){
        if(light==null)return;
        if(light.WindowState==FormWindowState.Normal)lightLocation=light.Location;
        lightDraft=light.Entry.Text;
        light.Dispose();light=null;
    }
    void ShowLight(bool passive=false){
        if(light!=null){light.Activate();light.RefreshToday();return;}
        var board=new LightBoard(this,LayoutPlan){Passive=passive};
        Wire(board);
        if(lightLocation is Point pos&&Screen.AllScreens.Any(s=>s.WorkingArea.Contains(new Rectangle(pos,board.Size))))
            board.Location=pos;
        if(check){board.Location=new Point(-8000,-8000);board.ShowInTaskbar=false;}
        light=board;board.Show();
    }
    void EditLight(){
        var owner=light;
        if(owner==null)return;
        using var dialog=new LightEditor(LayoutPlan,SaveLightPlan){Icon=emblem};
        if(dialog.ShowDialog(owner)==DialogResult.OK&&owner==light){
            ReleaseLight();ShowLight();
        }
    }
    void LightAction(string key){
        switch(key){
            case "search":ShowSearch();break;
            case "note":HandleInbox();break;
            case "navigator":case "triage":Switch(Mode.Desk,"library/"+key);break;
            case "direct":OpenDirect();break;
            case "keys":OpenPreferences();break;
            case "resume":OpenLatest();break; // 始终进入逐项核对，绝不直接执行。
            case "mini":Switch(Mode.Mini);break;
            case "tray":Switch(Mode.Tray);break;
            case "files":Switch(Mode.Desk,"library/resources");break;
            case "rooms":Switch(Mode.Desk,"projects/rooms");break;
            case "tasks":Switch(Mode.Desk,"tasks/pending");break;
            case "jumps":Switch(Mode.Desk,"home","@jumps");break;
            case "inbox":case "timeline":case "flows":Switch(Mode.Desk,key);break;
        }
    }

    sealed record LightLine(string Name,string Hint,Action Run,bool Done=false);
    // 只取本屏有可能展示的引用。手工入口覆盖同 ID 的旧索引快照；不跑分类规则、不读取 SQLite，
    // 更不在绘制时检查网络盘。Shift 点击和指令面板一致，强制在完整工作站里查看详情。
    Dictionary<string,Hit> LightFiles(LightPlan plan){
        var keep=new HashSet<string>();
        foreach(var key in plan.Modules){
            if(key is not ("recent" or "fav")||state[key] is not JsonArray ids)continue;
            foreach(var id in ids.Take(64))if(id!=null)keep.Add(id.ToString());
        }
        var result=new Dictionary<string,Hit>();
        if(keep.Count==0)return result;
        if(state["arch"] is JsonArray arch)foreach(var id in arch)if(id!=null)keep.Remove(id.ToString());
        void Resolve(string id,JsonNode row){
            string Field(string field)=>(state["edits"]?[id]?[field]??row[field])?.ToString()??"";
            if(bool.TryParse(Field("backup"),out bool backup)&&backup||Field("path")==""||Field("name")=="")return;
            result[id]=new Hit(Field("name"),Field("app"),Field("path"),"",bool.TryParse(Field("dir"),out bool folder)&&folder,id,0);
        }
        foreach(var fileRow in HandEntries()){
            if(keep.Count==0)break;
            if(fileRow?["id"]?.ToString() is {} id&&keep.Remove(id))Resolve(id,fileRow);
        }
        foreach(string id in keep)if(id.StartsWith("idx")&&state["preserved"]?[id] is {} old)Resolve(id,old);
        return result;
    }
    IEnumerable<LightLine> LightLines(string key,Dictionary<string,Hit> files){
        switch(key){
            case "quick":
                for(int i=0;i<labels.Length;i++){
                    int n=i;
                    yield return new(labels[n],"打开",()=>GoQuick(n));
                }
                break;
            case "spaces":
                var used=new HashSet<string>();
                var rooms=state["workrooms"] as JsonArray??[];
                // 用户固定到小窗的空间、聚焦企划先展示，其余沿用工作站顺序。
                var order=(state["shortcuts"] as JsonArray??[]).Select(k=>k?.ToString()).ToArray();
                var names=new ProjectMatcher(state).Titles;
                var focus=state["projectFocus"]?.ToString()??"";
                if(names.TryGetValue(focus,out string? name)){
                    used.Add(focus);yield return new(name,"聚焦",()=>Switch(Mode.Desk,"projects/"+focus));
                }
                foreach(var room in rooms.OrderByDescending(r=>order.Contains("projects/"+r?["id"]))){
                    if(room?["id"]?.ToString() is not {} id||!id.StartsWith("room")||!used.Add(id))continue;
                    yield return new(room["name"]?.ToString()??id,"工作空间",()=>Switch(Mode.Desk,"projects/"+id));
                }
                foreach(var (id,title) in names.OrderByDescending(p=>order.Contains("projects/"+p.Key))){
                    if(used.Add(id))yield return new(title,"企划",()=>Switch(Mode.Desk,"projects/"+id));
                }
                break;
            case "flows":
                foreach(var session in sessions)
                    yield return new(session.Name,"选择恢复",()=>Switch(Mode.Desk,"flows","@flow/"+session.Id));
                foreach(var field in new[]{"contexts","flows"})foreach(var flow in state[field] as JsonArray??[]){
                    if(flow?["id"]?.ToString() is not {} id)continue;
                    yield return new(flow["name"]?.ToString()??id,field=="flows"?"工作流":"现场",()=>Switch(Mode.Desk,"flows","@flow/"+id));
                }
                break;
            case "recent":case "fav":
                foreach(var id in (state[key] as JsonArray??[]).Take(64))
                    if(files.TryGetValue(id?.ToString()??"",out var hit))
                        yield return new(hit.name,hit.app,()=>LaunchResult(hit,(Control.ModifierKeys&Keys.Shift)!=0));
                break;
            case "today":
                string today=DateTime.Today.ToString("yyyy-MM-dd");
                var project=state["projectFocus"]?.ToString()??"";
                var scoped=project==""?null:(state["pocketFocus"]?["ids"] as JsonArray??[]).Select(k=>k?.ToString()).ToHashSet();
                // 优先列出未完成任务。两趟惰性读取，达到行数即停，避免生成全量排序副本。
                foreach(bool done in new[]{false,true})foreach(var task in state["tasks"]!.AsArray()){
                    if(task==null||(task["done"]?.GetValue<bool>()==true)!=done)continue;
                    if(scoped!=null&&task["link"]?.ToString()!="@"+project&&!scoped.Contains(task["id"]?.ToString()))continue;
                    string due=task["due"]?.ToString()??"";
                    if(due!=today&&(done||due==""||string.CompareOrdinal(due,today)>0))continue;
                    yield return new((done?"●    ":"○    ")+task["title"],done?"撤销完成":due==today?"今天":"逾期",()=>{
                        task["done"]=!done;Store();PublishStatus();light?.RefreshToday();
                    },done);
                }
                break;
        }
    }
}
