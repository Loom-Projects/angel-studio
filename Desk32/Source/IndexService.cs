// 目录通知不在 UI 线程上扫描。合并连续保存和原子替换，最多保留 256 个待核对目录。
// 单次定时器仅在有工作时启动；暂停和设置变更通过取消令牌使未提交事务失效。
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AngelDesk;
sealed partial class Desk
{
    static readonly JsonSerializerOptions WireJson=new(JsonSerializerDefaults.Web);
    readonly object indexGate=new();
    readonly List<FileSystemWatcher> watchers=[];
    readonly HashSet<string> dirtyFolders=new(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> outgoing=new(StringComparer.OrdinalIgnoreCase);
    readonly List<string> watchErrors=[];
    readonly System.Windows.Forms.Timer merge=new(){Interval=2200};
    readonly System.Windows.Forms.Timer retryRoots=new(){Interval=120000};
    ScanConfig scan=ScanConfig.Default();
    IndexStore? store;
    CancellationTokenSource? running;
    bool checkHidden,delayed;
    bool reconcile,fullCheck,manual,paused,queued,overflow,sendAll,sending,picking;
    long generation;
    string scanError="",last="";
    int total,backups,read,reused,changed;
    long elapsed;
    string[] issues=[];
    string ConfigPath=>Path.Combine(dir,"scan.json");
    bool PausedByWork=>(LowWork&&!manual)||HoldIndex;
    bool waiting=>reconcile||fullCheck||queued;

    void InitIndex()
    {
        if(check)scan=scan with{Enabled=false,Roots=[]};
        else if(File.Exists(ConfigPath)){
            try{scan=JsonSerializer.Deserialize<ScanConfig>(File.ReadAllText(ConfigPath),WireJson)!.Normalize();}
            catch(Exception ex){scan=ScanConfig.Default() with{Enabled=false};scanError="请检查索引设置。"+ex.Message;}
        }
        try{store=new IndexStore(dir);(total,backups)=store.Counts();}
        catch(Exception ex){store=null;scanError="索引库暂不可用。"+ex.Message;}
        merge.Tick+=async (_,_)=>{merge.Stop();await ScanOnce();};
        retryRoots.Tick+=(_,_)=>{
            if(store==null||!scan.Enabled||paused||LowWork||HoldIndex||running!=null)return;
            // 只有目录实际离线或监听中断才需要重试，不定时重扫正常目录。
            if(watchErrors.Count>0||watchers.Any(w=>!Directory.Exists(w.Path))){
                StartWatches();reconcile=true;Schedule();
            }
        };
        menu.Items.Insert(5,new ToolStripMenuItem("工程自动索引…",null,(_,_)=>Switch(Mode.Desk,"library/index")));
        StartWatches();reconcile=scan.Enabled;Schedule();
    }
    void StopIndex()
    {
        generation++;running?.Cancel();
        merge.Dispose();retryRoots.Dispose();
        foreach(var watcher in watchers)watcher.Dispose();
        watchers.Clear();
    }
    void StartWatches()
    {
        generation++;delayed=false;
        foreach(var watcher in watchers)watcher.Dispose();
        watchers.Clear();watchErrors.Clear();retryRoots.Stop();
        lock(indexGate){dirtyFolders.Clear();queued=overflow=false;}
        if(!scan.Enabled||paused||store==null||DeepSleep)return;
        var rules=scan;
        long version=generation;
        var types=scan.Types.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(var root in rules.Roots){
            try{
                if(!Directory.Exists(root)||File.GetAttributes(root).HasFlag(FileAttributes.ReparsePoint)){
                    watchErrors.Add("不可监听："+root);continue;
                }
                var watcher=new FileSystemWatcher(root){
                    NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite|NotifyFilters.Size,
                    IncludeSubdirectories=true,InternalBufferSize=16384
                };
                // 忽略音频打印、波形缓存和其他非目标文件的持续写入。目录更名通知必须保留。
                void Mark(string path,WatcherChangeTypes change){
                    if(ScanConfig.Inside(path,dir))return;
                    if(!IndexRules.Wanted(path,types)&&
                        (change==WatcherChangeTypes.Changed||Path.HasExtension(path)&&
                         change==WatcherChangeTypes.Created&&!Directory.Exists(path)))return;
                    var folder=Path.GetDirectoryName(path);
                    if(folder==null||!rules.Includes(folder))return;
                    if(change!=WatcherChangeTypes.Deleted)SessionChange(path,version);
                    bool signal;
                    lock(indexGate){
                        if(version!=generation||stopping)return;
                        if(dirtyFolders.Count>=256)overflow=true;
                        else dirtyFolders.Add(folder);
                        signal=!queued;queued=true;
                    }
                    if(signal)Dispatch(()=>{if(version==generation){Schedule();IndexStatus();}});
                }
                watcher.Created+=(_,e)=>Mark(e.FullPath,e.ChangeType);
                watcher.Changed+=(_,e)=>Mark(e.FullPath,e.ChangeType);
                watcher.Deleted+=(_,e)=>Mark(e.FullPath,e.ChangeType);
                watcher.Renamed+=(_,e)=>{Mark(e.OldFullPath,e.ChangeType);Mark(e.FullPath,e.ChangeType);};
                watcher.Error+=(_,e)=>Dispatch(()=>{
                    if(version!=generation)return;
                    watchErrors.Add("监听需要恢复："+root);
                    fullCheck=true;Schedule();IndexStatus();
                });
                watchers.Add(watcher);watcher.EnableRaisingEvents=true;
            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){
                watchErrors.Add(root+" · "+ex.Message);
            }
        }
        retryRoots.Start();
    }
    void Dispatch(Action act)
    {
        try{if(!stopping&&!dispatcher.IsDisposed)dispatcher.BeginInvoke(act);}
        catch(InvalidOperationException) when(stopping){}
    }
    // 创作软件触发时取消当前自动批次。恢复时再核对，事件不会导致后台反复创建扫描线程。
    void IndexWorkChanged()
    {
        if(stopping||store==null)return;
        if(delayed){delayed=false;merge.Stop();}
        if(PausedByWork){merge.Stop();running?.Cancel();}
        else Schedule();
        IndexStatus();
    }
    void Schedule()
    {
        if(!stopping&&store!=null&&running==null&&waiting&&scan.Enabled&&!paused&&!PausedByWork&&!merge.Enabled&&!checkHidden){
            merge.Interval=delayed?60000:2200;
            merge.Start();
        }
    }
    async Task ScanOnce()
    {
        if(stopping||store==null||running!=null||!scan.Enabled||paused||PausedByWork||!waiting)return;
        // 手动小窗/托盘不常驻进程轮询。只有待处理的写入才检查创作软件，命中后最多一分钟复查一次。
        if(!manual&&!automaticHold&&mode!=Mode.Desk&&prefs.Automatic&&prefs.Selected().Length>0){
            checkHidden=true;
            long previous=generation;
            var prefsNow=prefs;
            try{delayed=(await Task.Run(()=>DetectNames(prefsNow))).Length>0;}
            catch(Exception ex) when(ex is InvalidOperationException or System.ComponentModel.Win32Exception){delayed=true;}
            finally{checkHidden=false;}
            if(stopping)return;
            if(previous!=generation||mode==Mode.Desk||prefsNow!=prefs)delayed=false;
            if(delayed||previous!=generation||running!=null||paused||!scan.Enabled||PausedByWork||!waiting){Schedule();return;}
        }
        delayed=false;
        string[]? dirty;bool full;
        lock(indexGate){
            full=fullCheck||overflow;
            dirty=reconcile||full?null:dirtyFolders.ToArray();
            dirtyFolders.Clear();queued=overflow=reconcile=fullCheck=false;
        }
        var config=scan;
        long version=generation;
        using var cancel=new CancellationTokenSource();running=cancel;
        IndexStatus();
        try{
            var result=await Scheduled(()=>store.Scan(config,dirty,full,cancel.Token),cancel.Token);
            if(stopping||generation!=version)return;
            total=result.Total;backups=result.Backups;read=result.Read;reused=result.Reused;
            changed=result.Changed;elapsed=result.Ms;issues=result.Issues;scanError="";
            last=DateTime.Now.ToString("MM-dd HH:mm:ss");
            if(changed!=0)SendIndex(result.Folders);
        }catch(OperationCanceledException){reconcile=true;}
        catch(Exception ex){scanError="索引未提交，保留上次结果。"+ex.Message;}
        finally{
            running=null;manual=false;
            if(!stopping){IndexStatus();Schedule();}
        }
    }
    void IndexStatus()
    {
        if(!ready||web==null||stopping)return;
        var status=store==null?"不可用":!scan.Enabled?"自动索引已关闭":paused?"已暂停":
            running!=null?"正在核对":HoldIndex?"收起时暂缓":PausedByWork?"创作中 · 暂缓自动扫描":waiting?"等待核对":"监听中";
        web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new{
            type="scanStatus",config=scan,status,busy=running!=null,paused,total,backups,last,read,reused,changed,elapsed,
            errors=watchErrors.Concat(issues).Append(scanError).Where(s=>s!="").Distinct().Take(8)
        },WireJson));
    }
    // 只给当前可见的网页发送数据。初次进入发送一次缓存，之后只替换变化的目录块。
    // 极简首页不消费文件行。未订阅期间丢弃增量通知，首次需求统一取当前快照。
    bool indexRequested;
    async void SendIndex(string[]? folders)
    {
        if(!indexRequested||!ready||web==null||store==null||stopping)return;
        if(folders==null||folders.Length>128)sendAll=true;
        else outgoing.UnionWith(folders);
        if(sending)return;
        sending=true;
        try{
            while(ready&&web!=null&&!stopping&&(sendAll||outgoing.Count>0)){
                var view=web;
                string[]? part=sendAll?null:outgoing.ToArray();
                outgoing.Clear();sendAll=false;
                string packet=await Task.Run(()=>store.MainPacket(part));
                if(view==web&&ready&&!stopping)view.CoreWebView2.PostWebMessageAsJson(packet);
            }
        }catch(Exception e){if(!stopping)Warn("索引读取失败。"+e.Message);}
        finally{sending=false;}
    }
    void IndexCommand(JsonObject msg)
    {
        if(store==null){Warn(scanError);return;}
        switch(msg["command"]?.ToString()){
            case "subscribe":
                if(!indexRequested){indexRequested=true;SendIndex(null);}
                return;
            case "copies":ReadCopies(msg);return;
            case "browse":
                if(picking)return;
                picking=true;
                dispatcher.BeginInvoke(()=>{
                    try{
                        using var chooser=new FolderBrowserDialog{Description="选择工程目录",UseDescriptionForTitle=true,Multiselect=true,ShowNewFolderButton=false};
                        if(chooser.ShowDialog(main)==DialogResult.OK&&ready)
                            web?.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new{type="scanPaths",paths=chooser.SelectedPaths}));
                    }catch(Exception e){Warn("未能打开文件夹选择器，请直接输入路径。"+e.Message);}
                    finally{picking=false;}
                });return;
            case "save":
                try{
                    var next=msg["config"]!.Deserialize<ScanConfig>(WireJson)!.Normalize();
                    File.WriteAllText(ConfigPath+".tmp",JsonSerializer.Serialize(next,WireJson));
                    File.Move(ConfigPath+".tmp",ConfigPath,true);
                    running?.Cancel();merge.Stop();scan=next;paused=manual=false;
                    issues=[];scanError="";StartWatches();reconcile=scan.Enabled;
                    Warn(scan.Enabled?"索引设置已保存":"已关闭监听，保留现有索引");
                }catch(Exception e){Warn("保存失败。"+e.Message);return;}
                break;
            case "pause":
                paused=!paused;merge.Stop();running?.Cancel();manual=false;
                StartWatches();reconcile=true;break;
            case "scan":case "full":
                if(running!=null||paused||!scan.Enabled)return;
                fullCheck=msg["command"]!.ToString()=="full";reconcile=true;manual=true;
                merge.Stop();_=ScanOnce();return;
        }
        IndexStatus();Schedule();
    }
}
