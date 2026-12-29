// 31 · 直达只使用 Windows 注册热键。配置独立于网页快照，网页不能写入程序路径或命令行。
// 资源和企划按稳定 ID 绑定，重名也能区分。外部程序只接受原生选择框确认的本地 .exe。
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AngelLink;

namespace AngelDesk;

sealed record DirectRule(string Id,string Label,string Path="",string Kind="entry",Keys Chord=Keys.None,
                         string Action="inherit",string Editor="")
{
    public static DirectRule Resource(Hit h)=>new(h.id,h.name,h.path,h.dir?"folder":"file");
    public static readonly DirectRule Default=new("","全局默认 · 文件和文件夹","","global",Action:"auto");
    [JsonIgnore] public bool BrowseOnly=>Kind=="entry";
    [JsonIgnore] public bool Standalone=>Id.StartsWith("@local/");
    public override string ToString()=>Label+(Chord==Keys.None?"":"    /    "+DesktopOptions.Display(Chord));
}

sealed record DirectConfig(DirectRule Global,DirectRule[] Rules)
{
    public static DirectConfig Empty=>new(DirectRule.Default,[]);
}

sealed partial class Desk
{
    string DirectPath=>Path.Combine(dir,"direct.json");
    DirectConfig directConfig=DirectConfig.Empty;
    Dictionary<Keys,WakeWindow> directKeys=[];
    DirectEditor? directEditor;
    bool directBusy;
    // 无配置时不创建原生热键窗口，也不读取索引或工作台目录。
    void InitDirect(){
        menu.Items.Insert(Math.Min(4,menu.Items.Count),new ToolStripMenuItem("直达快捷键与打开方式…",null,(_,_)=>OpenDirect()));
        if(check||!File.Exists(DirectPath))return;
        try{
            var loaded=JsonSerializer.Deserialize<DirectConfig>(File.ReadAllText(DirectPath));
            string reason=ApplyDirect(loaded,true);
            if(reason!="")Warn("直达快捷键 · "+reason);
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException){
            Warn("直达设置暂不可读，已保留原文件。");
        }
    }
    void StopDirect(){
        foreach(var key in directKeys.Values)key.Dispose();
        directKeys.Clear();directEditor?.Dispose();
    }
    static bool ValidDirect(DirectRule? d,bool global){
        if(d==null||d.Id==null||d.Label==null||d.Path==null||d.Editor==null||
           d.Chord!=Keys.None&&(!DesktopOptions.Valid(d.Chord)||(d.Chord&~(Keys.KeyCode|Keys.Control|Keys.Shift|Keys.Alt))!=0))return false;
        if(global){
            if(d.Kind!="global"||d.Id!=""||d.Chord!=Keys.None||d.Action=="inherit")return false;
        }else if(d.Id.Length==0||d.Kind is not ("file" or "folder" or "app" or "entry"))return false;
        if(d.BrowseOnly)return d.Action=="inherit"&&d.Id.StartsWith('@')&&!d.Standalone;
        if(!global&&(!Local(d.Path)||d.Id.StartsWith('@')&&!d.Standalone))return false;
        if(d.Kind=="app"&&(!d.Standalone||!DirectSoftware(d.Path)))return false;
        return d.Action switch{
            "inherit"=>!global&&!d.Standalone,
            "details"=>!d.Standalone,
            "auto" or "open" or "locate" or "copy"=>true,
            "choose"=>global||d.Kind=="file",
            "editor"=>(global||d.Kind=="file")&&DirectSoftware(d.Editor),
            _=>false
        };
    }
    // 先复用仍在的组合，再注册新增组合，文件原子落盘后才切换映射。
    // 开机遇到其他应用占用时保留其余映射，在编辑器标明缺失的组合供修复。
    string ApplyDirect(DirectConfig? next,bool loading=false){
        if(next?.Rules==null||!ValidDirect(next.Global,true)||next.Rules.Any(r=>!ValidDirect(r,false))||
           next.Rules.DistinctBy(r=>r.Id).Count()!=next.Rules.Length)return "入口或打开方式无效，请重新选择。";
        var active=next.Rules.Where(d=>d.Chord!=Keys.None).ToArray();
        if(active.DistinctBy(d=>d.Chord).Count()!=active.Length)return "两个入口不能使用同一快捷键。";
        var prepared=new Dictionary<Keys,WakeWindow>();
        var staged=new List<WakeWindow>();
        var failures=new List<string>();
        try{
            foreach(var d in active){
                Keys chord=d.Chord;
                if(directKeys.TryGetValue(chord,out var existing)){prepared.Add(chord,existing);continue;}
                var key=new WakeWindow();staged.Add(key);
                if(!key.Bind(chord,out string reason)){
                    if(!loading)return reason;
                    failures.Add(reason);continue;
                }
                key.Wake+=()=>{
                    // 捕获消息到达时的目标，避免正在更改键位时执行新入口。
                    var binding=directConfig.Rules.FirstOrDefault(r=>r.Chord==chord);
                    if(binding==null||stopping)return;
                    dispatcher.BeginInvoke(()=>{
                        if(stopping||directKeys.GetValueOrDefault(chord)!=key||!directConfig.Rules.Contains(binding))return;
                        if(directEditor!=null){directEditor.RegisteredChord(chord);return;}
                        if(options!=null){options.RegisteredChord(chord);return;}
                        if(InboxVisible||picking||changing||directBusy)return;
                        launcher?.Close();ExecuteDirect(binding);
                    });
                };
                prepared.Add(chord,key);
            }
            if(!loading){
                File.WriteAllText(DirectPath+".tmp",JsonSerializer.Serialize(next,new JsonSerializerOptions{WriteIndented=true}));
                File.Move(DirectPath+".tmp",DirectPath,true);
            }
            foreach(var (chord,key) in directKeys)if(!prepared.ContainsKey(chord))key.Dispose();
            directKeys=prepared;directConfig=next;
            return failures.FirstOrDefault()??"";
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception){
            return "保存失败，原配置仍有效。"+e.Message;
        }finally{
            foreach(var key in staged)if(!directKeys.ContainsValue(key))key.Dispose();
        }
    }

    // 仅打开设置时枚举手工入口、常用索引引用和工作流。其余索引入口可从详情直接加入。
    // 永远不为快捷键全量读取 SQLite 或将索引复制到常驻内存。
    IEnumerable<DirectRule> DirectTargets(){
        foreach(var a in CommandSearch.DirectCommands())
            yield return new("@cmd/"+a.Id,"指令　"+a.Title);
        yield return new("@desk","完整工作站");
        yield return new("@mini","静止小窗");
        yield return new("@palette","全局指令面板");
        foreach(var h in Results(false)){
            if(h.id.StartsWith('@'))yield return new(h.id,h.app+"　"+h.name);
            else if(Local(h.path))yield return DirectRule.Resource(h);
        }
        foreach(var s in state["scenes"] as JsonArray??[])
            if(s?["id"]?.ToString() is string id)yield return new("@directScene/"+id,"创作现场　"+s["name"]);
        if(state["preserved"] is JsonObject saved)foreach(var (id,row) in saved)
            if(row?["path"]?.ToString() is string f&&IndexRules.FileId(f)==id&&!DirectArchived(id))
                yield return new(id,row["name"]?.ToString()??Path.GetFileName(f),f,"file");
    }
    bool DirectArchived(string id)=>state["arch"] is JsonArray list&&list.Any(v=>v?.ToString()==id);
    void OpenDirect(DirectRule? target=null){
        if(directEditor!=null){directEditor.Activate();return;}
        if(stopping||picking||changing||InboxVisible||options!=null)return;
        launcher?.Close();
        using var editor=new DirectEditor(directConfig,DirectTargets(),target,directKeys.Keys.ToHashSet(),c=>ApplyDirect(c)){Icon=emblem};
        if(check){editor.Location=new Point(-8000,-8000);editor.ShowInTaskbar=false;}
        directEditor=editor;picking=true;
        try{editor.ShowDialog(main??(Form?)mini??light);}
        finally{directEditor=null;picking=false;}
    }
    // 入口重定位后优先采用用户重新指定的路径。已删除或归档的手工入口不会退回旧路径。
    // 索引 ID 来自完整路径，独立固定的快捷键在索引暂停时也可用，启动前仍须检查存在性。
    Hit? DirectResource(string id,string path){
        if(id.Length==0||id.StartsWith('@')||DirectArchived(id))return null;
        catalog??=Catalog();
        var row=(state["added"] as JsonArray??[]).Concat(catalog).FirstOrDefault(x=>x?["id"]?.ToString()==id);
        if(row!=null){
            string Field(string key)=>(state["edits"]?[id]?[key]??row[key])?.ToString()??"";
            return new Hit(Field("name"),Field("app"),Field("path"),"",bool.TryParse(Field("dir"),out var folder)&&folder,id,0);
        }
        return Local(path)&&id==IndexRules.FileId(path)?new Hit(Path.GetFileName(path),"",path,"",false,id,0):null;
    }
    void DirectMessage(JsonObject message){
        string id=message["id"]?.ToString()??"",verb=message["verb"]?.ToString()??"";
        if(verb=="settings"){OpenDirect();return;}
        var h=DirectResource(id,message["path"]?.ToString()??"");
        if(h==null){Warn("入口已变更，请重新选择。");return;}
        if(verb=="edit"){OpenDirect(DirectRule.Resource(h));return;}
        if(verb is "default" or "choose" or "locate" or "copy")DirectHit(h,verb);
    }
    void ExecuteDirect(DirectRule d){
        if(d.Standalone){RunDirect(d);return;}
        if(!d.BrowseOnly){
            var resource=DirectResource(d.Id,d.Path);
            if(resource==null){Warn("直达入口已移除或归档，请重新设置。");return;}
            DirectHit(resource,"default");return;
        }
        if(d.Id=="@desk"){Switch(Mode.Desk);return;}
        if(d.Id=="@mini"){Switch(Mode.Mini);return;}
        if(d.Id=="@palette"){ShowSearch();return;}
        if(d.Id.StartsWith("@cmd/")){
            if(CommandSearch.DirectCommands().Any(c=>"@cmd/"+c.Id==d.Id))
                DispatchCommand(new Hit(d.Label,"指令","","",false,d.Id,0));
            return;
        }
        // 现场与工作流只传入稳定编号，交由页面生成全不勾选的预览，从不提交启动方案。
        if(d.Id.StartsWith("@directScene/")){Switch(Mode.Desk,"flows",d.Id);return;}
        if(d.Id.StartsWith("@flow/")){Switch(Mode.Desk,"flows","@direct/"+d.Id[6..]);return;}
        // 只核对所需的编号。避免为了跳一个企划而重新匹配所有手工文件或重写面板排序缓存。
        if(d.Id.StartsWith("@project/")){
            string project=d.Id[9..];
            if((state["workrooms"] as JsonArray??[]).Any(r=>r?["id"]?.ToString()==project)
                ||new ProjectMatcher(state).Titles.ContainsKey(project)){
                Switch(Mode.Desk,"projects/"+project);return;
            }
        }
        if(d.Id.StartsWith("@task/")&&(state["tasks"] as JsonArray??[]).Any(
            t=>t?["id"]?.ToString()==d.Id[6..]&&t["done"]?.GetValue<bool>()!=true)){
            Switch(Mode.Desk,"tasks/pending",d.Id);return;
        }
        Warn("直达目标已移除或完成，请重新设置。");
    }
    void DirectHit(Hit hit,string action){
        if(hit.path.Length==0||hit.id.StartsWith('@'))return;
        var rule=directConfig.Rules.FirstOrDefault(r=>r.Id==hit.id);
        var pref=rule==null||rule.Action=="inherit"?directConfig.Global:rule;
        string verb=action=="default"?pref.Action:action;
        if(hit.dir&&(verb is "editor" or "choose"))verb="auto";
        RunDirect(DirectRule.Resource(hit) with{Action=verb,Editor=pref.Editor});
    }

    // 原生选择器不允许参数、URL、快捷方式或脚本解释器。仅向应用传递一个经白名单验证的文件。
    internal static bool DirectSoftware(string path){
        if(!Local(path)||!Path.GetExtension(path).Equals(".exe",StringComparison.OrdinalIgnoreCase))return false;
        string name=Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
        return name is not ("cmd" or "powershell" or "powershell_ise" or "pwsh" or "mshta" or "wscript" or "cscript"
            or "rundll32" or "regsvr32" or "msiexec" or "bash" or "sh" or "wsl" or "wt" or "node" or "py" or "pyw"
            or "perl" or "ruby" or "java" or "javaw" or "dotnet" or "explorer")&&!name.StartsWith("python");
    }
    // 未显式指定时延续旧策略，图片和文档打开，其余工程只定位。选择「继续」时使用工作流的 RPP 书房通道。
    static FlowStep DirectStep(DirectRule d){
        string kind=d.Action=="locate"?(d.Kind=="folder"?"folder":"locate"):
            d.Action=="auto"&&d.Kind=="file"&&!Readable(d.Path)?"locate":d.Kind;
        return new FlowStep(kind,d.Path,d.Label);
    }
    static ProcessStartInfo DirectLaunch(DirectRule d){
        if(!DirectSoftware(d.Editor)||!Local(d.Path)||d.Kind!="file"||!DirectFile(d.Path))
            throw new InvalidOperationException("请选择可信的软件和支持的创作文件。");
        var info=new ProcessStartInfo(d.Editor){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(d.Editor)!};
        info.ArgumentList.Add(d.Path);return info;
    }
    static bool DirectFile(string path)=>Readable(path)||openTypes.Contains(Path.GetExtension(path))||
        Path.GetExtension(path).ToLowerInvariant() is ".godot" or ".rpp" or ".logicx";
    // check 只记录最终动作，真实启动、书房通讯和剪贴板写入全部隔离。
    string? directTrace;
    async void RunDirect(DirectRule d){
        if(stopping||directBusy)return;
        if(!Local(d.Path)){Warn("请先核对本地完整路径。");return;}
        if(d.Action=="details"&&!d.Standalone){Switch(Mode.Desk,"home",d.Id);return;}
        if(d.Action=="copy"){
            if(check){directTrace="copy "+d.Path;return;}
            try{Clipboard.SetText(d.Path);Warn("路径已复制");}catch{Warn("剪贴板正忙，请稍后重试。");}
            return;
        }
        if(flowJob!=null||studyBusy||picking){Warn("已有启动请求，稍后再试。");return;}
        var step=DirectStep(d);
        bool book=d.Action=="open"&&step.Kind=="file"&&StudyChannel.IsRpp(d.Path);
        directBusy=true;
        try{
            if(d.Action=="choose"){
                if(check){directTrace="choose "+d.Path;return;}
                if(!DirectFile(d.Path))throw new InvalidOperationException("此类型仅支持定位目录或复制路径。");
                using var pick=new OpenFileDialog{Title="仅本次使用此软件打开",Filter="应用程序 (*.exe)|*.exe",CheckFileExists=true};
                picking=true;
                try{if(pick.ShowDialog(main??(Form?)mini??light)!=DialogResult.OK)return;}
                finally{picking=false;}
                d=d with{Editor=pick.FileName,Action="editor"};
            }
            if(book)studyBusy=true;
            // 离线目录、已卸载的宿主和进程创建都可能很慢，不占用唤醒面板的消息线程。
            var result=await Task.Run(async ()=>{
                if(d.Action=="editor"){
                    var info=DirectLaunch(d);
                    if(!File.Exists(info.FileName)||!File.Exists(d.Path))throw new IOException("文件或指定软件已失效，请重新选择。");
                    if(!check){using var process=Process.Start(info);}
                    return "editor "+info.FileName+" "+d.Path;
                }
                if(step.Kind=="app"&&(!d.Standalone||!DirectSoftware(d.Path)))throw new IOException("请在原生选择框重新指定软件。");
                string issue=Issue(step);
                if(issue!="")throw new IOException(issue);
                await LaunchStep(step);
                return (book?"study":step.Kind)+" "+step.Path;
            });
            if(check)directTrace=result;
            if(step.Kind=="file"&&!stopping&&!check)RememberOpened(d.Path,"");
        }catch(Exception e){
            if(check)directTrace="error";
            if(!stopping)Warn("直达失败。"+e.Message);
        }finally{directBusy=false;if(book)studyBusy=false;}
    }
}
