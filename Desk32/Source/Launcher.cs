// 轻量全局搜索直接使用本地文件索引，只有用户要求打开工作台时才构造 WebView2。
using System.Text.Json.Nodes;

namespace AngelDesk;
sealed partial class Desk
{
    JsonArray? catalog;
    IEnumerable<Hit> Results(bool withIndex=true,bool onlyIndex=false,bool mainOnly=false)
    {
        return Query(state,catalog??=Catalog(),sessions.ToArray(),store,withIndex,onlyIndex,mainOnly,default);
    }
    static JsonArray Catalog(){
        using var data=typeof(Desk).Assembly.GetManifestResourceStream("catalog.json")!;
        return JsonNode.Parse(data)!.AsArray();
    }
    // 每次面板会话独占一份轻量快照。后台线程不遍历正在编辑的 JSON，也不操作窗体。
    static IEnumerable<Hit> Query(JsonObject state,JsonArray catalog,SavedSession[] sessions,
        IndexStore? store,bool withIndex,bool onlyIndex,bool mainOnly,CancellationToken stop){
        var matcher=new ProjectMatcher(state);
        // 分类名称和标签通过稳定 ID 解析。用户重命名后，下次打开面板即可检索，无需重建文件索引。
        var tax=state["taxonomy"];
        string ResourceWords(string id){
            if(tax?["byId"]?[id] is not JsonObject meta)return "";
            string category=meta["category"]?.ToString()??"";
            var names=(meta["tags"] as JsonArray??[]).Select(k=>tax["tags"]?[k!.ToString()]?.ToString());
            return " "+tax["categories"]?[category]?.ToString()+" "+string.Join(" ",names);
        }
        var archived=state["arch"]?.AsArray().Select(x=>x!.ToString()).ToHashSet()??[];
        var recent=state["recent"]?.AsArray().Select(x=>x!.ToString()).ToList()??[];
        var fav=state["fav"]?.AsArray().Select(x=>x!.ToString()).ToHashSet()??[];
        var listed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // 手工重定位沿用旧索引 ID，即使原路径再次出现也只能有一个命中。
        HashSet<string>? relocated=null;
        foreach(var file in catalog.Concat(state["added"]?.AsArray()??new JsonArray())){
            string id=file!["id"]!.ToString();

            string Value(string field)=>(state["edits"]?[id]?[field]??file[field])?.ToString()??"";
            var path=Value("path");
            listed.Add(path);
            if(withIndex&&id.StartsWith("idx",StringComparison.Ordinal))(relocated??=[]).Add(id);
            if(onlyIndex||archived.Contains(id))continue;
            var directory=bool.TryParse(Value("dir"),out var folder)&&folder;
            string app=Value("app");
            string? choice=state["edits"]?[id]?["project"]?.ToString()??(Value("project")==""?null:Value("project"));
            string extra=matcher.Keywords(choice,path,Value("name"),Value("group"),Value("note"),directory,false)+" "+Value("note")+" "+(Value("group") switch{
                "music"=>"编曲工程 音乐","design"=>"平面设计","doc"=>"文档笔记",_=>"项目入口"
            });
            int rank=recent.IndexOf(id);
            yield return new Hit(Value("name"),app,path,extra+ResourceWords(id),dir:directory,id:id,rank:fav.Contains(id)?-1:rank<0?100:rank);
        }
        // 唤醒面板时才读取磁盘缓存。手工入口优先，包括已归档的路径，避免自动索引将其重新展示。
        if(withIndex&&store!=null)foreach(var block in mainOnly?store.MainBlocks():store.Blocks())foreach(var f in IndexStore.Parse(block)){
            stop.ThrowIfCancellationRequested();
            string id=f.id;
            if(relocated?.Contains(id)==true||listed.Contains(f.path)||archived.Contains(id))continue;
            string Edit(string field,string fallback="")=>state["edits"]?[id]?[field]?.ToString()??fallback;
            int rank=recent.IndexOf(id);
            string? choice=state["edits"]?[id]?["project"]?.ToString();
            string extra=matcher.Keywords(choice,f.path,Edit("name",f.name),Edit("group",f.group),Edit("note"),false,f.backup)+" "+Edit("note")+" "+f.version+" "+(f.backup?"备份":"")+
                (f.group=="music"?" 编曲工程 音乐":f.group=="design"?" 平面设计":"");
            yield return new Hit(Edit("name",f.name),Edit("app",f.app)+(f.backup?" · 备份":""),
                f.path,extra+ResourceWords(id),false,id,f.backup?200:fav.Contains(id)?-1:rank<0?110:rank);
        }
        if(onlyIndex)yield break;
        // 搜索命中只到选择界面，不能绕过逐项确认直接启动。
        foreach(var entry in sessions)
            yield return new Hit(entry.Name,"自动记录","","自动记录 "+string.Join(" ",entry.Steps.Select(s=>s.Name)),false,"@flow/"+entry.Id,64);
        foreach(string field in new[]{"contexts","flows"})
            foreach(var entry in state[field]?.AsArray()??new JsonArray()){
                string label=field=="contexts"?"创作上下文":"工作流";
                yield return new Hit(entry!["name"]!.ToString(),label,"",label+" "+entry["now"]+" "+entry["next"],false,"@flow/"+entry["id"],65);
            }
        // 空间名和所属企划共用 @ 过滤，直接按稳定路由跳转，不切换用户的单项聚焦。
        foreach(var room in state["workrooms"] as JsonArray??[]){
            if(room?["id"]?.ToString() is not string rid||!rid.StartsWith("room"))continue;
            var members=room["projects"] as JsonArray??[];
            string names=string.Join(" ",members.Select(k=>matcher.Titles.GetValueOrDefault(k!.ToString(),"")));
            yield return new Hit(room["name"]!.ToString(),"工作空间","","工作空间 "+names,false,"@project/"+rid,56);
        }
        foreach(var (key,label) in matcher.Titles)
            yield return new Hit(label,"企划","",matcher.Keywords(key,"","","","",true,false),false,"@project/"+key,55);
        foreach(var task in state["tasks"]!.AsArray()){
            if(task!["done"]?.GetValue<bool>()==true)continue;
            yield return new Hit(task["title"]!.ToString(),"待办","","待办 "+task["due"],false,"@task/"+task["id"],70);
        }
    }
    // 只暂存空的控件壳。查询、路径、输入历史和选择在收起时立即释放。
    // 一次性计时器只在 30 秒复用期运行，切到极简模式主动销毁。
    Launcher? standby;
    readonly System.Windows.Forms.Timer releasePanel=new(){Interval=30000};
    void DropPanel(){
        releasePanel.Stop();
        standby?.Dispose();standby=null;
    }
    Launcher NewPanel(){
        var panel=new Launcher(labels,GoQuick,LaunchResult,DirectHit,
            ()=>Switch(Mode.Desk),()=>OpenPreferences()){Icon=emblem};
        panel.FormClosing+=ReturnPanel;
        if(check){
            panel.Location=new Point(-8000,-8000);panel.TopMost=false;
            panel.PassiveTest=false; // 分享版未包含内部压力测试。
        }
        return panel;
    }
    // 用户显式选中「优先响应」才预建不可见控件。没有数据委托，不查工程库或枚举软件。
    void PreparePanel(){
        if(stopping||DeepSleep||energy.Reuse!=1||launcher!=null||standby!=null)return;
        var panel=NewPanel();
        try{
            _=panel.Handle;
            foreach(Control c in panel.Controls)_=c.Handle;
            panel.ResetShell();standby=panel;
        }catch{panel.Dispose();} // 预建属于可选优化，失败时下一次唤醒仍从常规入口创建。
    }
    void ReturnPanel(object? sender,FormClosingEventArgs e){
        if(sender is not Launcher panel||panel!=launcher)return;
        launcher=null;
        if(stopping||e.CloseReason!=CloseReason.UserClosing||energy.Reuse==0||DeepSleep)return;
        e.Cancel=true;
        panel.ResetShell();standby=panel;
        if(energy.Reuse==30)releasePanel.Start();
    }
    // 面板只读取用户已有的固定和忽略清单；精细的时段和企划排序交给用户打开的智能入口。
    IEnumerable<string> JumpKeys(string key){
        if(state["jumps"]?[key] is not JsonArray list)yield break;
        foreach(var value in list){
            string raw=value?.ToString()??"";
            if(raw.Length<=2||raw[1]!=':')continue;
            string id=raw[2..];
            yield return raw[0] switch{'f'=>id,'p' or 'r'=>"@project/"+id,'t'=>"@task/"+id,'w'=>"@flow/"+id,_=>""};
        }
    }
    void ShowSearch()
    {
        if(stopping)return;
        if(options!=null){options.Activate();return;}
        if(InboxVisible){OpenInbox();return;}
        if(launcher!=null){launcher.Close();return;}
        // 快捷键可能早于标题合并计时器到达。显示面板前先留住现场，记录灵感时仍能关联宿主工程。
        ReadForeground();
        var panel=standby;standby=null;releasePanel.Stop();
        if(panel!=null&&!panel.IsDisposed&&panel.ScreenArea==Screen.FromPoint(Cursor.Position).WorkingArea)
            panel.RefreshLabels(labels);
        else{
            panel?.Dispose();
            panel=NewPanel();
        }
        launcher=panel;panel.StartSession(Snapshot);
        panel.Show();
        if(!panel.PassiveTest){if(!panel.ContainsFocus)panel.Activate();panel.FocusInput();}
    }

    // 首帧绘制后才拷贝搜索需要的字段，排除耗费空间的时间轴、素材报告和还原历史。
    Func<CommandSearch> Snapshot(CancellationToken stop){
        var copy=new JsonObject();
        foreach(string key in new[]{"taxonomy","arch","recent","fav","added","edits","custom","rules","contexts","flows","workrooms","tasks"})
            copy[key]=state[key]?.DeepClone();
        var pins=JumpKeys("pins").Take(24).ToArray();
        // 保留区还包括任务、阶段和工作空间的引用。面板首屏只需要最多 24 个固定入口。
        var kept=new JsonObject();
        foreach(string id in pins)
            if(id.StartsWith("idx")&&state["preserved"]?[id] is {} row)kept[id]=row.DeepClone();
        copy["preserved"]=kept;
        var ignore=JumpKeys("ignore").ToArray();
        var saved=sessions.ToArray();var db=store;var aliases=prefs.Aliases;
        return ()=>BuildSearch(copy,saved,db,aliases,pins,ignore,stop);
    }
    CommandSearch BuildSearch(JsonObject state,SavedSession[] saved,IndexStore? db,string aliases,string[] pins,string[] ignore,CancellationToken stop){
        stop.ThrowIfCancellationRequested();
        var entries=Catalog();
        List<Hit> LoadIndex(bool copies){
            try{return Query(state,entries,saved,db,true,true,!copies,stop).ToList();}
            catch(Exception e) when(e is Microsoft.Data.Sqlite.SqliteException or System.Text.Json.JsonException or IOException){
                Dispatch(()=>{if(!stop.IsCancellationRequested){scanError="暂时无法读取自动索引。"+e.Message;IndexStatus();}});
                return [];
            }
        }
        var baseHits=Query(state,entries,saved,db,false,false,false,stop).ToList();
        // 索引文件的快捷引用只参与本次面板，不跑目录扫描。显式检索时由最新索引替代快照。
        foreach(var id in pins){
            if(!id.StartsWith("idx")||state["preserved"]?[id] is not JsonObject old||
               old["backup"]?.ToString()=="true"||baseHits.Any(h=>h.id==id)||
               state["arch"]?.AsArray().Any(k=>k?.ToString()==id)==true)continue;
            baseHits.Add(new Hit(old["name"]!.ToString(),"固定资源",old["path"]!.ToString(),"",false,id,50){PinnedSnapshot=true});
        }
        return new CommandSearch(baseHits,aliases,pins.Concat(CommandRecent()).ToArray(),()=>LoadIndex(false),()=>LoadIndex(true),ignore);
    }
    // 原生指令仅按白名单分派。资源按用户设置的动作执行，未配置时专业工程只定位目录。
    void LaunchResult(Hit hit,bool details)
    {
        RememberChoice(hit.id);
        if(hit.id.StartsWith("@cmd/")){DispatchCommand(hit);return;}
        if(hit.id.StartsWith("@project/")){Switch(Mode.Desk,"projects/"+hit.id[9..]);return;}
        if(hit.id.StartsWith("@flow/")){Switch(Mode.Desk,"flows",hit.id);return;}
        if(hit.id.StartsWith("@task/")){Switch(Mode.Desk,"tasks/pending",hit.id);return;}
        if(details){Switch(Mode.Desk,"home",hit.id);return;}
        DirectHit(hit,"default");
    }
}
sealed record Hit(string name,string app,string path,string extra,bool dir,string id,int rank)
{
    public override string ToString()=>name+"    /    "+app;
    public string Payload {get;init;}="";
    public bool PinnedSnapshot {get;init;}
    string? initials;
    bool NameContains(string word)=>name.Contains(word,StringComparison.OrdinalIgnoreCase)||
        word.Length>=2&&char.IsAsciiLetter(word[0])&&(initials??=CommandSearch.Initials(name)).Contains(word,StringComparison.OrdinalIgnoreCase);
    public bool NameMatches(string[] words)=>words.All(NameContains);
    public bool Matches(string[] words)
    {
        // 避免每次按键为整个索引重新拼接长字符串。简拼仅在名称查询需要时计算。
        foreach(var word in words)
            if(!NameContains(word)&&!app.Contains(word,StringComparison.OrdinalIgnoreCase)&&
               !path.Contains(word,StringComparison.OrdinalIgnoreCase)&&!extra.Contains(word,StringComparison.OrdinalIgnoreCase))return false;
        return true;
    }
}

sealed class Launcher:DeskDialog
{
    // 压测在屏幕外重复显示窗口，不抢走用户当前软件的焦点。常规热键和延迟测量仍走真实激活路径。
    internal bool PassiveTest;
    protected override bool ShowWithoutActivation=>PassiveTest;
    internal readonly TextBox input;
    internal readonly ListBox hits;
    string hint="";
    readonly List<(Rectangle area,string title,Action act,int style)> chips=[];
    readonly Font small,titleFace;
    internal Rectangle ScreenArea {get;}=Screen.FromPoint(Cursor.Position).WorkingArea;
    CancellationTokenSource? session;
    CommandSearch? data;
    TaskCompletionSource? ready;
    bool filtering;
    int revision;
    Keys queued;
    internal Task ReadyAsync()=>ready!.Task.WaitAsync(TimeSpan.FromSeconds(20));
    void EndSession(){
        closing=true;session?.Cancel();session?.Dispose();session=null;
        data=null;ready?.TrySetCanceled();ready=null;queued=Keys.None;
    }
    protected override void Dispose(bool disposing){
        if(disposing)EndSession();
        base.Dispose(disposing);
    }
    internal void ResetShell(){
        EndSession();Hide();
        input.Clear();input.ClearUndo();hits.Items.Clear();hint="";
        RefreshLabels(["","","",""]);
    }
    internal void RefreshLabels(string[] labels){
        for(int i=0;i<4;i++)chips[i+2]=chips[i+2] with{title=labels[i]};
    }
    internal void StartSession(Func<CancellationToken,Func<CommandSearch>> snapshot){
        closing=false;filtering=false;session=new();
        ready=new(TaskCreationOptions.RunContinuationsAsynchronously);
        hint="正在整理常用入口…";
        var stop=session.Token;
        // 等待窗口可见、输入框取得焦点。旧壳重新使用时用独立令牌隔离迟到的结果。
        ShownOrReady();
        async void ShownOrReady(){
            await Task.Yield();
            if(stop.IsCancellationRequested)return;
            try{
                var search=await Task.Run(snapshot(stop),stop);
                if(stop.IsCancellationRequested)return;
                data=search;RunFilter();
            }catch(OperationCanceledException) when(stop.IsCancellationRequested){}
            catch(Exception){if(!stop.IsCancellationRequested)Failed();}
        }
    }
    void Failed(){
        hint="暂时无法检索，请重新打开面板。";queued=Keys.None;
        ready?.TrySetResult();Invalidate();
    }
    // 不改变系统动画策略，只禁用这个瞬时工具窗口的 DWM 过渡。
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        int enabled=1;DwmSetWindowAttribute(Handle,3,ref enabled,sizeof(int));
    }
    readonly Action<Hit,bool> open;
    readonly Action<Hit,string> direct;
    bool closing;
    public Launcher(string[] labels,Action<int> quick,Action<Hit,bool> execute,Action<Hit,string> direct,Action desk,Action configure):base(640,476)
    {
        SuspendLayout();open=execute;this.direct=direct;
        Text="彼岸工作站  ·  全局指令";
        ShowInTaskbar=false;TopMost=true;KeyPreview=true;
        small=Face(12);titleFace=Face(19,true);
        Chip("设置",438,14,72,31,()=>Finish(configure));
        Chip("工作站",520,14,98,31,()=>Finish(desk),1);
        input=At(new TextBox{PlaceholderText="输入名称、拼音首字母或指令…",Font=Face(16),
            BorderStyle=BorderStyle.FixedSingle,AutoSize=false},22,58,596,37);
        for(int i=0;i<4;i++){
            int k=i;
            Chip(labels[i],22+151*i,153,143,34,()=>Finish(()=>quick(k)));
        }
        string[] prefix=["/ 指令","> 工作流","@ 企划","# 素材","+ 待办","! 灵感"];
        for(int i=0;i<prefix.Length;i++){
            string caption=prefix[i];
            Chip(caption,22+101*i,104,91,31,()=>{
                input.Text=caption[0]+" "+input.Text.TrimStart(' ','/','>','@','#','+','!');
                input.SelectionStart=input.TextLength;FocusInput();
            },2);
        }
        hits=At(new ListBox{IntegralHeight=false,BorderStyle=BorderStyle.None,DrawMode=DrawMode.OwnerDrawFixed,
            ItemHeight=Px(32),Font=Face(14)},22,201,596,194);
        hits.DrawItem+=DrawHit;
        hits.MouseClick+=(_,e)=>{if(hits.IndexFromPoint(e.Location)>=0)Choose(false);};
        input.TextChanged+=(_,_)=>{
            if(closing||session==null)return;
            revision++;queued=Keys.None;
            if(ready!.Task.IsCompleted)ready=new(TaskCreationOptions.RunContinuationsAsynchronously);
            hits.Items.Clear();hint="检索中…";Invalidate();
            RunFilter();
        };
        hits.SelectedIndexChanged+=(_,_)=>Describe();
        ResumeLayout(false);
        Deactivate+=(_,_)=>{if(!closing&&Visible&&!IsDisposed&&!Disposing)Close();};
    }
    // 工具条合并绘制，保留原生输入、中文输入法和结果列表。Alt + 1…4 可直达常用入口。
    Rectangle Box(int x,int y,int w,int h)=>new(Px(x),Px(y),Px(w),Px(h));
    void Chip(string label,int x,int y,int w,int h,Action run,int style=0)=>chips.Add((Box(x,y,w,h),label,run,style));
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        const TextFormatFlags flags=TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
        void Line(string label,Font font,Rectangle area,Color color,bool center=false){
            if(area.IntersectsWith(e.ClipRectangle))TextRenderer.DrawText(e.Graphics,label,font,area,color,flags|(center?TextFormatFlags.HorizontalCenter:0));
        }
        Line("彼岸  /  全局指令",titleFace,Box(21,12,240,35),Ink);
        using var border=new Pen(Rule);
        using var primary=new SolidBrush(Red);
        foreach(var (area,label,_,style) in chips){
            if(!area.IntersectsWith(e.ClipRectangle))continue;
            if(style==1)e.Graphics.FillRectangle(primary,area);
            if(style==0)e.Graphics.DrawRectangle(border,area);
            Line(label,Font,area,style==1?Color.White:style==2?Red:Ink,true);
        }
        Line(hint,small,Box(22,402,596,24),Gray);
        Line(hits.SelectedItem is Hit {path.Length:>0}?"Enter  默认    Shift ↵  详情    Ctrl ↵  定位    Alt ↵  选软件    Ctrl C  路径    Esc  收起":"↑ ↓  选择     Enter  执行     Alt + 1–4  常用     Esc  收起",small,Box(22,435,596,24),Gray);
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);Cursor=chips.Any(c=>c.area.Contains(e.Location))?Cursors.Hand:Cursors.Default;
    }
    protected override void OnMouseClick(MouseEventArgs e){
        base.OnMouseClick(e);
        if(e.Button==MouseButtons.Left)chips.FirstOrDefault(c=>c.area.Contains(e.Location)).act?.Invoke();
    }
    public void FocusInput()=>input.Focus();
    // 单个消费者复用本次匹配器。连打只补算最后一次，既不排队读库，也不把旧结果交给 Enter。
    async void RunFilter(){
        if(filtering||data==null||session==null)return;
        var search=data;var stop=session.Token;
        filtering=true;
        try{
            while(!stop.IsCancellationRequested){
                int version=revision;string raw=input.Text;
                var rows=await Task.Run(()=>search.Search(raw,stop).Take(100).ToArray(),stop);
                if(stop.IsCancellationRequested)return;
                if(version!=revision)continue;
                hits.BeginUpdate();
                try{
                    hits.Items.Clear();hits.Items.AddRange(rows);
                    if(rows.Length>0)hits.SelectedIndex=0;
                }finally{hits.EndUpdate();}
                Describe();ready!.TrySetResult();
                var key=queued;queued=Keys.None;
                if(key!=Keys.None)ReplayKey(key);
                break;
            }
        }catch(OperationCanceledException) when(stop.IsCancellationRequested){}
        catch(Exception){if(!stop.IsCancellationRequested)Failed();}
        finally{if(!stop.IsCancellationRequested)filtering=false;}
    }
    void Describe(){
        Invalidate(Box(22,402,596,59));
        if(hits.SelectedItem is not Hit h){
            hint=input.Text.Trim() is "+" or "＋"?"输入待办内容，例如  + 复听第二段":"没有匹配项，可用 ! 记录灵感";
            return;
        }
        hint=h.id.StartsWith("@task/")?"打开这条待办":h.id.StartsWith("@cmd/")?h.extra:
            h.id.StartsWith("@project/room")?"切换工作空间，保留单项聚焦":h.id.StartsWith("@project/")?"打开企划工作空间":h.id.StartsWith("@flow/")?"先选择需要恢复的工程和软件":h.path;
    }
    void DrawHit(object? sender,DrawItemEventArgs e){
        if(e.Index<0||e.Index>=hits.Items.Count)return;
        var hit=(Hit)hits.Items[e.Index];
        bool chosen=e.State.HasFlag(DrawItemState.Selected);
        using var brush=new SolidBrush(chosen?Color.FromArgb(249,237,239):Color.White);
        e.Graphics.FillRectangle(brush,e.Bounds);
        var r=e.Bounds;r.X+=Px(10);r.Width-=Px(160);
        const TextFormatFlags style=TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine;
        TextRenderer.DrawText(e.Graphics,hit.name,hits.Font,r,chosen?Red:Ink,style);
        r.X=r.Right;r.Width=Px(136);
        TextRenderer.DrawText(e.Graphics,hit.app,Font,r,Gray,style|TextFormatFlags.Right);
    }
    void Finish(Action act){closing=true;Close();act();}
    void Choose(bool detail){
        if(hits.SelectedItem is Hit hit)Finish(()=>open(hit,detail));
    }
    // 只给隔离自检使用，不向别的应用发送模拟键盘事件。
    internal bool TestKey(Keys key)=>ReplayKey(key);
    bool ReplayKey(Keys key){
        Message message=default;
        return ProcessCmdKey(ref message,key);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key)
    {
        if(key==Keys.Escape){Close();return true;}
        int slot=(int)(key&Keys.KeyCode)-(int)Keys.D1;
        if((key&Keys.Modifiers)==Keys.Alt&&slot is >=0 and <4){chips[slot+2].act();return true;}
        // 输入框选中文字时保留系统复制行为。未选中时才将 Ctrl+C 交给资源操作。
        bool copy=key==(Keys.Control|Keys.C)&&(!input.Focused||input.SelectionLength==0);
        if((copy||(key&Keys.KeyCode)==Keys.Enter)&&ready?.Task.IsCompleted==false){queued=key;return true;}
        if(copy||key==(Keys.Control|Keys.Enter)||key==(Keys.Alt|Keys.Enter)){
            if(hits.SelectedItem is Hit {path.Length:>0} file)
                Finish(()=>direct(file,copy?"copy":key.HasFlag(Keys.Alt)?"choose":"locate"));
            return true;
        }
        if(key==Keys.Enter||key==(Keys.Shift|Keys.Enter)){Choose(key!=Keys.Enter);return true;}
        if(key is Keys.Up or Keys.Down){
            if(hits.Items.Count>0)hits.SelectedIndex=Math.Clamp(hits.SelectedIndex+(key==Keys.Down?1:-1),0,hits.Items.Count-1);
            return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }
}
