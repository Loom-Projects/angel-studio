// 工作站只读书房的三个小文件。仅在打开 REAPER 分区或 RPP 详情时监听，退出页面即释放。
// 写进度、看档案、检查媒体与启动统一交给指定安装目录的书房；不会自行打开 RPP 或运行脚本。
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using AngelLink;
namespace AngelDesk;
sealed partial class Desk
{
    // 两个发布目录平级，移动整组目录后仍按程序位置解析。缺失时由原有错误提示处理。
    string StudyRoot=>Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","Book70"));
    readonly List<FileSystemWatcher> studyWatches=[];
    CancellationTokenSource? studyRead;
    string[] studyPaths=[];
    string studyFocus="";
    bool studyBusy,includeLibrary;
    // 只在书房分区允许操作书房已登记、但在自动索引范围之外的文件。
    readonly HashSet<string> studyOnly=new(StringComparer.OrdinalIgnoreCase);
    int studyRevision;

    void StopStudy()
    {
        studyRevision++;studyRead?.Cancel();
        foreach(var w in studyWatches)w.Dispose();
        studyWatches.Clear();studyOnly.Clear();includeLibrary=false;studyPaths=[];studyFocus="";
    }
    void PostStudy(object packet)
    {
        if(ready&&!stopping&&web?.CoreWebView2!=null)
            web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(packet,WireJson));
    }
    // 原子改名也算更新。去抖等待多文件提交结束，不使用常驻刷新计时器。
    void ObserveStudy(string[] paths,string focus,bool include)
    {
        if(paths.Length==0&&!include){StopStudy();return;}
        includeLibrary=include;if(!include)studyOnly.Clear();
        studyPaths=paths;studyFocus=focus;
        if(studyWatches.Count==0){
            var root=StudyRoot;
            foreach(var file in new[]{StudyChannel.ProjectList(root),StudyChannel.History(root),StudyChannel.Reports(root)}){
                try{
                    var folder=Path.GetDirectoryName(file)!;
                    if(!Directory.Exists(folder))continue;
                    var w=new FileSystemWatcher(folder,Path.GetFileName(file)){NotifyFilter=NotifyFilters.FileName|NotifyFilters.LastWrite|NotifyFilters.Size};
                    void Change(object? sender,FileSystemEventArgs e)=>Dispatch(()=>RefreshStudy(350));
                    w.Changed+=Change;w.Created+=Change;w.Renamed+=Change;w.Deleted+=Change;
                    w.Error+=(_,_)=>Dispatch(()=>RefreshStudy(350));
                    studyWatches.Add(w);w.EnableRaisingEvents=true;
                }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){/* 下次展开时主动核对。 */}
            }
        }
        RefreshStudy(0);
    }
    static (object Data,string[] Extra) BookSnapshot(string root,string[] paths,string focus,bool include,CancellationToken ct)
    {
        var shelf=JsonNode.Parse(StudyChannel.Read(StudyChannel.ProjectList(root),"{}"))!.AsObject();
        var entries=new Dictionary<string,JsonNode>(StringComparer.OrdinalIgnoreCase);
        foreach(var row in shelf["Items"]?.AsArray()??[]){
            string file=row?["FileName"]?.ToString()??"";
            if(StudyChannel.IsRpp(file))entries[StudyChannel.Normalize(file)]=row!;
        }
        var hidden=(shelf["Hidden"]?.AsArray()??[]).Select(x=>x?.ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var marks=StudyChannel.Marks(root);
        var health=StudyChannel.ReadHealth(root);
        var rows=new List<object>();
        var extra=include?entries.Keys.Except(paths,StringComparer.OrdinalIgnoreCase).ToArray():[];
        foreach(var path in paths.Concat(extra)){
            ct.ThrowIfCancellationRequested();
            var entry=entries.GetValueOrDefault(path);
            // 列表复用工作站已有的文件大小和时间。只在当前详情重新核对一个文件，不扫描目录。
            bool? online=null;long? size=null,mtime=null;
            if(path.Equals(focus,StringComparison.OrdinalIgnoreCase)){
                var f=new FileInfo(path);online=f.Exists;
                if(f.Exists){size=f.Length;mtime=new DateTimeOffset(f.LastWriteTimeUtc).ToUnixTimeMilliseconds();}
            }
            rows.Add(new{path,online,size,mtime,known=entry!=null,hidden=entry==null&&hidden.Contains(path),
                status=entry?["Status"]?.ToString()??"未分类",mark=marks.GetValueOrDefault(path),health=health.GetValueOrDefault(path)});
        }
        return (new{type="studyData",rows,stages=StudyChannel.Stages,
            target=shelf["ReaperTarget"]?.ToString() switch{"stage"=>"安格尔 1.0","workspace"=>"安格尔 2.0",_=>"书房默认配置"}},extra);
    }
    async void RefreshStudy(int delay)
    {
        if(stopping||!ready||(studyPaths.Length==0&&!includeLibrary))return;
        studyRead?.Cancel();
        int revision=++studyRevision;
        var paths=studyPaths;var focus=studyFocus;bool include=includeLibrary;
        using var cancel=new CancellationTokenSource();studyRead=cancel;
        try{
            if(delay>0)await Task.Delay(delay,cancel.Token);
            var result=await Task.Run(()=>BookSnapshot(StudyRoot,paths,focus,include,cancel.Token));
            if(revision==studyRevision){
                studyOnly.Clear();studyOnly.UnionWith(result.Extra);
                PostStudy(result.Data);
            }
        }catch(OperationCanceledException){}
        catch(Exception e){
            if(revision==studyRevision)PostStudy(new{type="studyData",error="书房摘要暂不可用 · "+e.Message});
        }finally{if(studyRead==cancel)studyRead=null;}
    }
    // 书房 7.0 不支持旧版指令管道。只打开同组书房，不发送工程路径或写入库文件。
    // 旧工作流若请求自动续作，应暂停并提示，不能把显示首页计为已启动工程。
    static Task<DeskReply> CallBook(string root,DeskRequest request)
    {
        string exe=Path.Combine(root,"彼岸书房.exe");
        if(!File.Exists(exe))throw new IOException("请把 Book70 与 Desk32 放到同一父目录。");
        if(request.Action is not ("home" or "resume"))
            return Task.FromResult(new DeskReply(false,"请在书房内操作。"));
        bool open=false;
        foreach(var proc in Process.GetProcessesByName("彼岸书房")){
            using(proc){
                try{
                    if(exe.Equals(proc.MainModule?.FileName,StringComparison.OrdinalIgnoreCase)){open=true;break;}
                }catch(Exception ex) when(ex is InvalidOperationException or System.ComponentModel.Win32Exception){}
            }
        }
        if(!open){
            using var process=Process.Start(new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=root})
                ??throw new IOException("启动书房失败。");
        }
        bool home=request.Action=="home";
        return Task.FromResult(new DeskReply(home,home?(open?"书房已在运行，请切换至书房。":"正在打开书房。"):
            "请在书房内选择并继续工程。自动启动已暂停。"));
    }
    // 同一时刻只允许一个交接动作，避免双击“继续”时发出第二次启动。
    async void StudyCommand(JsonObject message)
    {
        var action=message["command"]?.ToString()??"home";
        string path=message["path"]?.ToString()??"";
        if(action=="observe"){
            var list=(message["paths"]?.AsArray()??[]).Select(v=>v?.ToString()??"")
                .Where(StudyChannel.IsRpp).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            ObserveStudy(list,path,message["include"]?.GetValue<bool>()==true);return;
        }
        if(action=="refresh"){RefreshStudy(0);return;}
        if(studyBusy||flowJob!=null){PostStudy(new{type="studyResult",ok=false,message="已有启动或书房请求正在处理"});return;}
        if(action is not ("home" or "locate" or "check" or "resume" or "progress"))return;
        if(action!="home"&&(!StudyChannel.IsRpp(path)||(!studyPaths.Contains(path,StringComparer.OrdinalIgnoreCase)&&!studyOnly.Contains(path)))){
            PostStudy(new{type="studyResult",ok=false,message="请重新选择工程"});return;
        }
        studyBusy=true;
        var request=new DeskRequest(action,path,message["value"]?.ToString()??"",message["expected"]?.ToString()??"");
        DeskReply result;
        try{
            if(check&&action is "home" or "resume")throw new IOException("自检不启动宿主。");
            result=await Task.Run(()=>CallBook(StudyRoot,request));
        }catch(Exception ex){
            result=new(false,ex is TimeoutException or OperationCanceledException?"书房响应超时，请在书房核对结果。":ex.Message);
        }finally{studyBusy=false;}
        if(result.Ok&&action=="resume"&&!stopping)RememberOpened(path,"");
        PostStudy(new{type="studyResult",ok=result.Ok,message=result.Message,path,command=action});
        if(!result.Ok&&!ready)Warn(result.Message);
        RefreshStudy(0);
    }
}
