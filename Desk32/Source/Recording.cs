// 自动记录以进程寿命为界。前台事件只检查进程路径，命中名单才读取标题。
// 标题变化通知限定到使用中的宿主，短计时器只为合并事件启动，不常驻轮询。
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32.SafeHandles;
namespace AngelDesk;

sealed partial class Desk
{
    delegate void WinNotice(IntPtr hook,uint kind,IntPtr window,int obj,int child,uint thread,uint tick);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,WinNotice callback,uint pid,uint tid,uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr window,StringBuilder buffer,int count);
    [DllImport("kernel32.dll")] static extern SafeProcessHandle OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(SafeProcessHandle process,uint flags,StringBuilder path,ref int size);
    const uint ForegroundEvent=3,NameEvent=0x800C,SkipSelf=2;
    sealed record RecordingOptions(bool Enabled,bool Inherit,string[] Extra);
    sealed record SessionArchive(RecordingOptions Options,List<SavedSession> Entries);
    RecordingOptions recordOptions=new(true,true,["Photoshop.exe","Illustrator.exe","CLIPStudioPaint.exe","Affinity.exe",
        "Blender.exe","Godot_v4.8-stable_win64.exe","FL64.exe"]);
    string SessionFile=>Path.Combine(dir,"sessions.json");
    List<SavedSession> sessions=[];
    readonly ToolStripMenuItem finishCapture=new("结束创作并保存"){Visible=false};
    WinNotice? notices;
    IntPtr foregroundHook,titleHook,currentWindow;
    uint titlePid;
    long foregroundSince;
    bool locked,suspended;
    readonly System.Windows.Forms.Timer coalesce=new(){Interval=450};
    readonly Dictionary<uint,Process> observed=[];
    readonly List<(string Path,string Origin,long Since)> openedHints=[];
    readonly HashSet<string> allowedApps=new(StringComparer.OrdinalIgnoreCase);
    volatile CreativeTake? capture;
    bool brokenArchive;
    // 保存队列只在结束时使用。即使窗口已销毁也会写入独立文件，网页提交的旧快照无法将它清空。
    readonly List<Task<SavedSession>> resolving=[];
    void InitRecording(){
        if(!check&&File.Exists(SessionFile)){
            try{
                var archive=JsonSerializer.Deserialize<SessionArchive>(File.ReadAllText(SessionFile),WireJson);
                if(archive?.Options?.Extra==null||archive.Entries==null||archive.Entries.Any(x=>x?.Steps==null))throw new JsonException();
                recordOptions=archive.Options;sessions=archive.Entries.Take(12).ToList();
            }catch(Exception e) when(e is IOException or JsonException or UnauthorizedAccessException){
                brokenArchive=true;recordOptions=recordOptions with{Enabled=false};
                Warn("自动记录文件无法读取，已停用并保留原文件。");
            }
        }
        finishCapture.Click+=(_,_)=>FinishCapture();
        menu.Items.Insert(2,finishCapture);
        coalesce.Tick+=(_,_)=>{coalesce.Stop();ReadForeground();};
        // 锁屏和睡眠期间即使应用还在，也不累计前台时间。
        Microsoft.Win32.SystemEvents.SessionSwitch+=SessionSwitched;
        Microsoft.Win32.SystemEvents.PowerModeChanged+=PowerChanged;
        notices=OnWindowNotice;
        ConfigureRecording();
    }
    void SessionSwitched(object sender,Microsoft.Win32.SessionSwitchEventArgs e){
        if(e.Reason is Microsoft.Win32.SessionSwitchReason.SessionLock or Microsoft.Win32.SessionSwitchReason.SessionUnlock)
            Dispatch(()=>{locked=e.Reason==Microsoft.Win32.SessionSwitchReason.SessionLock;RefreshCaptureClock();});
    }
    void PowerChanged(object sender,Microsoft.Win32.PowerModeChangedEventArgs e){
        if(e.Mode is Microsoft.Win32.PowerModes.Suspend or Microsoft.Win32.PowerModes.Resume)
            Dispatch(()=>{suspended=e.Mode==Microsoft.Win32.PowerModes.Suspend;RefreshCaptureClock();});
    }
    void RefreshCaptureClock(){
        if(stopping)return;
        capture?.Blur(NowMs());foregroundSince=0;
        if(!locked&&!suspended&&foregroundHook!=0)coalesce.Start();
    }
    void ConfigureRecording(){
        if(foregroundHook!=0){UnhookWinEvent(foregroundHook);foregroundHook=0;}
        allowedApps.Clear();
        if(recordOptions.Inherit)allowedApps.UnionWith(prefs.Selected());
        allowedApps.UnionWith(recordOptions.Extra);
        if(recordOptions.Enabled&&!check&&!stopping&&allowedApps.Count>0){
            foregroundHook=SetWinEventHook(ForegroundEvent,ForegroundEvent,0,notices!,0,0,0);
            if(foregroundHook==0)Warn("无法订阅 Windows 前台切换通知，自动记录暂不可用。");
            else coalesce.Start();
        }
        SendSessions();
    }
    void OnWindowNotice(IntPtr hook,uint kind,IntPtr window,int obj,int child,uint thread,uint tick){
        // 在消息泵线程执行。避免在系统回调中做磁盘工作，也不让连续变化的标题无限推迟采样。
        if(stopping||window==0||!recordOptions.Enabled||hook!=foregroundHook&&hook!=titleHook)return;
        if(kind==NameEvent&&(window!=currentWindow||obj!=0||child!=0))return;
        if(kind==ForegroundEvent){
            // 也接收切回工作站的事件，以便立即停表；只查询名单内外部宿主的窗口标题。
            foregroundSince=NowMs();capture?.Blur(foregroundSince);
        }
        if(!coalesce.Enabled)coalesce.Start();
    }
    void FollowTitle(uint pid,IntPtr window){
        currentWindow=window;
        if(titlePid==pid)return;
        if(titleHook!=0){UnhookWinEvent(titleHook);titleHook=0;}
        titlePid=pid;
        if(pid!=0&&!check)titleHook=SetWinEventHook(NameEvent,NameEvent,0,notices!,pid,0,SkipSelf);
    }
    static string ProcessPath(uint pid){
        using var handle=OpenProcess(0x1000,false,pid); // PROCESS_QUERY_LIMITED_INFORMATION
        if(handle.IsInvalid)return "";
        int size=2048;var path=new StringBuilder(size);
        return QueryFullProcessImageName(handle,0,path,ref size)?path.ToString():"";
    }
    void ReadForeground(){
        if(stopping||locked||suspended||check||!recordOptions.Enabled)return;
        var sampleStart=foregroundSince>0?foregroundSince:NowMs();
        foregroundSince=0;
        var window=GetForegroundWindow();
        GetWindowThreadProcessId(window,out uint pid);
        if(pid==0||pid==Environment.ProcessId){capture?.Blur(sampleStart);FollowTitle(0,0);return;}
        string path=ProcessPath(pid);
        if(!Local(path)||!allowedApps.Contains(Path.GetFileName(path))){capture?.Blur(sampleStart);FollowTitle(0,0);return;}
        if(!observed.ContainsKey(pid)){
            Process? proc=null;
            try{
                proc=Process.GetProcessById((int)pid);
                proc.Exited+=(_,_)=>Dispatch(()=>HostExited(pid,proc));
                proc.EnableRaisingEvents=true;
                observed.Add(pid,proc);
            }catch(Exception e) when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){
                proc?.Dispose();return;
            }
        }
        FollowTitle(pid,window);
        var caption=new StringBuilder(768);
        if(GetForegroundWindow()!=window)return;
        GetWindowText(window,caption,caption.Capacity);
        ObserveHost(path,caption.ToString(),sampleStart);
    }
    void HostExited(uint pid,Process proc){
        if(!observed.TryGetValue(pid,out var existing)||existing!=proc)return;
        proc.Dispose();observed.Remove(pid);
        if(titlePid==pid){capture?.Blur(NowMs());FollowTitle(0,0);}
        if(observed.Count==0){
            // 最后一个宿主关闭时可能已有新软件切到前台，保留这一次待处理的激活通知。
            bool pending=coalesce.Enabled;FinishCapture();if(pending&&!stopping)coalesce.Start();
        }
    }
    void ObserveHost(string exe,string title,long? start=null){
        if(!recordOptions.Enabled||!allowedApps.Contains(Path.GetFileName(exe)))return;
        var take=capture??=new CreativeTake{Started=start??NowMs()};
        string? previous=take.Latest?.App;
        int count=take.Apps.Count;
        take.Observe(exe,title,start);
        AttachHints(take,exe);
        if(count!=take.Apps.Count)SendSessions();
        else if(ready&&previous!=exe)PostFlow(new{type="deckApp",app=Path.GetFileName(exe)});
    }
    // 工作流与书房只贡献已提交成功的目标。需在两分钟内看到对应软件，不能把模板未勾选的文件写进记录。
    void RememberOpened(string path,string origin){
        if(!recordOptions.Enabled||!ProjectPath(path))return;
        // 从历史记录再次恢复时继续关联最初的手写上下文，避免产生一串失效的历史引用。
        if(origin.StartsWith("auto-",StringComparison.Ordinal))origin=sessions.Find(s=>s.Id==origin)?.Origin??"";
        if(!allowedApps.Any(app=>KnownEditor(app,path)))return;
        openedHints.Add((path,origin,Environment.TickCount64));
        if(openedHints.Count>24)openedHints.RemoveAt(0);
        if(capture is {} take)foreach(var exe in take.Apps)AttachHints(take,exe);
    }
    static bool KnownEditor(string app,string path){
        string name=Path.GetFileNameWithoutExtension(app).ToLowerInvariant();
        return SessionTypes.Keys.Any(k=>name==k||k.Length>3&&name.StartsWith(k,StringComparison.Ordinal))&&Compatible(app,path);
    }
    void AttachHints(CreativeTake take,string exe){
        openedHints.RemoveAll(h=>{
            if(Environment.TickCount64-h.Since>120000)return true;
            if(!KnownEditor(exe,h.Path))return false;
            if(!take.Opened.Contains(h.Path,StringComparer.OrdinalIgnoreCase))take.Opened.Add(h.Path);
            if(h.Origin!="")take.Origin=h.Origin;
            return true;
        });
    }
    // 使用已有索引通知补充新建、另存为的路径。音频渲染、临时文件和单独的保存事件均不建立会话。
    void SessionChange(string path,long version){
        var take=capture;
        if(take==null||!ProjectPath(path))return;
        lock(take.Changed){
            if(capture!=take||version!=generation||take.Changed.Count>=128)return;
            take.Changed.Add(path);
        }
    }

    // 只在会话结束时读取目录块。用本次选中路径和标题匹配，省去常驻的第二份索引。
    IEnumerable<string> SessionFiles(string[] hand){
        foreach(string path in hand)yield return path;
        if(store==null)yield break;
        foreach(string path in store.WorkingPaths())yield return path;
    }
    string[] KnownFiles(){
        if(catalog==null){
            using var data=typeof(Desk).Assembly.GetManifestResourceStream("catalog.json")!;
            catalog=JsonNode.Parse(data)!.AsArray();
        }
        var list=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var i in catalog.Concat(state["added"]?.AsArray()??new JsonArray())){
            string id=i!["id"]!.ToString();
            list.Add((state["edits"]?[id]?["path"]??i["path"])?.ToString()??"");
        }
        foreach(string field in new[]{"contexts","flows"})
            foreach(var entry in state[field]?.AsArray()??new JsonArray())
                foreach(var step in entry?["steps"]?.AsArray()??new JsonArray())
                    if(step?["kind"]?.ToString()=="file")list.Add(step["path"]?.ToString()??"");
        return list.Where(ProjectPath).ToArray();
    }
    void ReleaseObserved(){
        coalesce.Stop();foregroundSince=0;FollowTitle(0,0);
        foreach(var proc in observed.Values)proc.Dispose();
        observed.Clear();openedHints.Clear();
    }
    void FinishCapture(bool discard=false){
        var take=capture;capture=null;
        ReleaseObserved();
        if(!discard&&take!=null&&take.Apps.Count>0){
            // 与文件通知线程交接。detach 之后没有新写入，等待已进入锁的那次写完即可。
            lock(take.Changed){}
            var hand=KnownFiles();
            long end=NowMs();take.Blur(end);
            var projectFor=BuildProjectLookup();
            var pending=Task.Run(()=>{
                try{return ResolveCapture(take,SessionFiles(hand),end,projectFor);}
                catch(Exception e) when(e is Microsoft.Data.Sqlite.SqliteException or IOException or JsonException){
                    return ResolveCapture(take,hand,end,projectFor);
                }
            });
            resolving.Add(pending);
            _=pending.ContinueWith(_=>Dispatch(()=>CollectSessions(false)),TaskScheduler.Default);
        }
        SendSessions();
    }
    void CollectSessions(bool wait){
        // 主线程独占列表和原子替换。退出时也会收齐已开始的任务，避免最近一次工作丢失。
        foreach(var task in resolving.ToArray()){
            if(!wait&&!task.IsCompleted)continue;
            resolving.Remove(task);
            try{
                var result=task.GetAwaiter().GetResult();
                // 09 的首页只需要最近 12 个恢复清单。分段细节仅交给时间轴，避免每次刷新都传给页面。
                // 时间轴先写入含分段的版本，避免恢复失败重试时误把简版最近记录当作旧数据迁入。
                TimelineSave(result);
                sessions=sessions.Prepend(result with{Spans=null}).OrderByDescending(r=>r.Updated).Take(12).ToList();
                StoreSessions();
            }catch(Exception e){Warn("自动记录未完成。"+e.GetBaseException().Message);}
        }
        SendSessions();
    }
    bool StoreSessions(){
        if(brokenArchive){Warn("请先检查 sessions.json，原文件已保留。");return false;}
        try{
            File.WriteAllText(SessionFile+".tmp",JsonSerializer.Serialize(new SessionArchive(recordOptions,sessions),WireJson));
            File.Move(SessionFile+".tmp",SessionFile,true);return true;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){
            Warn("自动记录暂时仅保存在内存中。"+e.Message);return false;
        }
    }
    object SessionData()=>new{type="recording",options=recordOptions,inherited=prefs.Selected(),entries=sessions,
        current=Path.GetFileName(capture?.Latest?.App),apps=capture?.Apps.Select(p=>Path.GetFileNameWithoutExtension(p)).ToArray()??[],saving=resolving.Count>0,
        available=!brokenArchive&&(check||foregroundHook!=0||!recordOptions.Enabled)};
    // 页面初始快照已经带有会话，只有初始化期间发生变化才再发一次。
    long sessionRevision;
    void SendSessions(){
        sessionRevision++;
        if(stopping)return;
        finishCapture.Visible=capture!=null;PublishStatus();
        if(ready)PostFlow(SessionData());
    }
    void RecordingCommand(JsonObject msg){
        try{
            switch(msg["command"]?.ToString()){
                case "finish":FinishCapture();return;
                case "discard":FinishCapture(true);return;
                case "delete":
                    var keep=sessions;
                    sessions=sessions.Where(s=>s.Id!=msg["id"]?.ToString()).ToList();
                    if(!StoreSessions())sessions=keep;
                    break;
                case "options":{
                    var opt=msg["options"]!.Deserialize<RecordingOptions>(WireJson)!;
                    var extra=opt.Extra.Select(x=>x.Trim()).Where(x=>x!="").Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                    if(extra.Any(name=>name.Length<=4||name.Length>255||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
                        !name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)))throw new ArgumentException("请填写 .exe 文件名，每行一项。");
                    var old=recordOptions;recordOptions=opt with{Extra=extra};
                    if(!StoreSessions()){recordOptions=old;break;}
                    FinishCapture();ConfigureRecording();return;
                }
            }
        }catch(Exception e){Warn("自动记录设置未完成。"+e.Message);}
        SendSessions();
    }
    void StopRecording(){
        Microsoft.Win32.SystemEvents.SessionSwitch-=SessionSwitched;
        Microsoft.Win32.SystemEvents.PowerModeChanged-=PowerChanged;
        if(foregroundHook!=0){UnhookWinEvent(foregroundHook);foregroundHook=0;}
        FinishCapture();CollectSessions(true);
    }
}
