// 原生偏好与网页数据分开持久化。快捷键依靠 Windows 消息，工作站不采集全局按键流。
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace AngelDesk;

sealed record DesktopOptions
{
    public bool Hotkey {get;init;}=true;
    public Keys Chord {get;init;}=Keys.Control|Keys.Alt|Keys.K;
    public int Wake {get;init;} // 0 指令面板，1 工作站，2 小窗，3 轻量工作台。原有设置无需迁移。
    public bool InboxHotkey {get;init;}=true;
    public Keys InboxChord {get;init;}=Keys.Control|Keys.Alt|Keys.I;
    public string Aliases {get;init;}="";
    public bool Automatic {get;init;}=true;
    public bool Background {get;init;}
    public bool UseMini {get;init;}
    public bool Restore {get;init;}=true;
    public string[] Programs {get;init;}=["reaper.exe","Ableton Live 12 Suite.exe","Cubase 16.exe","Nuendo15.exe"];
    public string[] Disabled {get;init;}=[];
    public string[] Selected()=>Programs.Except(Disabled,StringComparer.OrdinalIgnoreCase).ToArray();

    public static string Display(Keys chord)
    {
        var parts=new List<string>();
        if(chord.HasFlag(Keys.Control))parts.Add("Ctrl");
        if(chord.HasFlag(Keys.Alt))parts.Add("Alt");
        if(chord.HasFlag(Keys.Shift))parts.Add("Shift");
        var key=chord&Keys.KeyCode;
        parts.Add(key is >=Keys.D0 and <=Keys.D9?((int)key-48).ToString():key.ToString());
        return string.Join(" + ",parts);
    }
    public static bool Valid(Keys chord)
    {
        var key=chord&Keys.KeyCode;
        if((chord & (Keys.Control|Keys.Alt|Keys.Shift))==0)return false;
        return key is (>=Keys.A and <=Keys.Z) or (>=Keys.D0 and <=Keys.D9) or (>=Keys.F1 and <=Keys.F24)
            or (>=Keys.NumPad0 and <=Keys.NumPad9) or Keys.Space or Keys.Home or Keys.End or Keys.Insert;
    }
}

sealed class WakeWindow : NativeWindow, IDisposable
{
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr h,int id);
    int slot;
    public Keys Current {get;private set;}
    public event Action? Wake;
    public WakeWindow()=>CreateHandle(new CreateParams{Caption="AngelDesk.Wake",Parent=new IntPtr(-3)});

    // 两个注册槽交替使用，新组合被占用时旧组合保持有效。MOD_NOREPEAT 避免长按反复开关。
    public bool Bind(Keys value,out string error)
    {
        error="";
        if(value==Current)return true;
        int next=slot==71?72:71;
        if(value!=Keys.None){
            if(!DesktopOptions.Valid(value)){error="请选择修饰键和字母、数字、功能键或空格。";return false;}
            uint mods=0x4000u|(value.HasFlag(Keys.Alt)?1u:0u)|(value.HasFlag(Keys.Control)?2u:0u)|(value.HasFlag(Keys.Shift)?4u:0u);
            if(!RegisterHotKey(Handle,next,mods,(uint)(value&Keys.KeyCode))){
                error=DesktopOptions.Display(value)+" 已被占用或由系统保留，请换一组。";return false;
            }
        }
        if(slot!=0)UnregisterHotKey(Handle,slot);
        slot=value==Keys.None?0:next;Current=value;return true;
    }
    protected override void WndProc(ref Message m)
    {
        if(m.Msg==0x0312&&slot!=0&&m.WParam.ToInt32()==slot){Wake?.Invoke();return;}
        base.WndProc(ref m);
    }
    // 隔离测试走同一消息分支，不向用户正在运行的软件发送按键。
    internal void TestMessage(){
        var msg=Message.Create(Handle,0x0312,slot,0);WndProc(ref msg);
    }
    public void Dispose(){Bind(Keys.None,out _);DestroyHandle();}
}

sealed partial class Desk
{
    WakeWindow hotkey=new(),inboxHotkey=new();
    readonly ToolStripMenuItem inboxMenu=new("记录灵感");
    readonly System.Windows.Forms.Timer monitor=new(){Interval=4500};
    readonly ToolStripMenuItem perfStatus=new(){Enabled=false};
    readonly ToolStripMenuItem findMenu=new("全局指令");
    DesktopOptions prefs=new();
    Preferences? options;
    Launcher? launcher;
    string PrefFile=>Path.Combine(dir,"preferences.json");
    string[] matches=[];
    bool automaticHold,scanning,stopping;
    int misses;
    bool creating=>matches.Length>0;
    bool performance=>prefs.Automatic&&creating;
    string HotkeyLabel=>hotkey.Current!=Keys.None?DesktopOptions.Display(hotkey.Current):prefs.Hotkey?"快捷键冲突":"已关闭";

    string InboxKeyLabel=>inboxHotkey.Current!=Keys.None?DesktopOptions.Display(inboxHotkey.Current):prefs.InboxHotkey?"快捷键冲突":"已关闭";

    // 热键可能在本次保存中互换。用收到消息的窗口判断动作，延迟至 UI 队列再处理。
    void WireWake(WakeWindow source){
        source.Wake+=()=>dispatcher.BeginInvoke(()=>{
            if(stopping||source!=hotkey&&source!=inboxHotkey)return;
            if(directEditor!=null){directEditor.RegisteredChord(source.Current);return;}
            if(options!=null){options.RegisteredChord(source.Current);return;}
            if(source==hotkey)HandleWake();else HandleInbox();
        });
    }
    void HandleInbox(){
        if(options!=null){options.Activate();return;}
        launcher?.Close();
        OpenInbox();
    }
    void Configure()
    {
        if(check)prefs=new DesktopOptions{Automatic=false,Hotkey=false,InboxHotkey=false};
        else if(File.Exists(PrefFile)){
            try{prefs=ReadPrefs();}
            catch(Exception ex) when(ex is IOException or JsonException or UnauthorizedAccessException){
                Warn("无法载入快捷设置，暂用默认值。");
            }
        }
        WireWake(hotkey);WireWake(inboxHotkey);
        if(prefs.Hotkey&&!hotkey.Bind(prefs.Chord,out string error))Warn(error);
        if(prefs.InboxHotkey&&!inboxHotkey.Bind(prefs.InboxChord,out string inboxError))Warn("记录灵感 · "+inboxError);
        findMenu.Click+=(_,_)=>ShowSearch();
        inboxMenu.Click+=(_,_)=>HandleInbox();
        menu.Items.Insert(0,findMenu);
        menu.Items.Insert(4,new ToolStripMenuItem("快捷键与创作性能…",null,(_,_)=>OpenPreferences()));
        menu.Items.Insert(5,perfStatus);
        menu.Items.Insert(1,inboxMenu);
        monitor.Tick+=async (_,_)=>await Detect();
        RefreshStatus();
    }
    DesktopOptions ReadPrefs()
    {
        var p=JsonSerializer.Deserialize<DesktopOptions>(File.ReadAllText(PrefFile));
        if(p==null||p.Wake is <0 or >3||p.Programs==null||p.Disabled==null||!DesktopOptions.Valid(p.Chord)||!DesktopOptions.Valid(p.InboxChord)||p.Aliases==null)
            throw new JsonException("无效设置");
        return p;
    }
    // 注册成功再提交配置。写盘失败时回滚热键，网页快照永远不会覆盖桌面偏好。
    string ApplyOptions(DesktopOptions next)
    {
        Keys primary=next.Hotkey?next.Chord:Keys.None,secondary=next.InboxHotkey?next.InboxChord:Keys.None;
        if(primary!=Keys.None&&primary==secondary)return "全局唤醒与记录灵感请使用不同的组合键。";
        if(!CommandSearch.ReadAliases(next.Aliases,out _,out var aliasError))return aliasError;

        // 两个注册组成一次事务。先保留旧窗口，新增的临时窗口仅在两键均可用且写盘成功后生效。
        // 直接互换组合键时复用旧注册，避免注销后被其他程序抢占。
        var old=new List<WakeWindow>{hotkey,inboxHotkey};
        var staged=new List<WakeWindow>();
        WakeWindow Prepare(Keys key,out string reason){
            reason="";
            var source=old.FirstOrDefault(w=>w.Current==key);
            if(source!=null){old.Remove(source);return source;}
            source=new WakeWindow();staged.Add(source);WireWake(source);
            source.Bind(key,out reason);
            return source;
        }
        string Rollback(string reason){
            foreach(var window in staged)window.Dispose();
            return reason;
        }
        var first=Prepare(primary,out string error);
        if(error!="")return Rollback("全局唤醒 · "+error);
        var second=Prepare(secondary,out error);
        if(error!="")return Rollback("记录灵感 · "+error);
        try{
            File.WriteAllText(PrefFile+".tmp",JsonSerializer.Serialize(next,new JsonSerializerOptions{WriteIndented=true}));
            File.Move(PrefFile+".tmp",PrefFile,true);
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){
            return Rollback("设置未保存。"+e.Message);
        }
        hotkey=first;inboxHotkey=second;
        foreach(var window in old)window.Dispose();
        bool changed=recordOptions.Inherit&&!prefs.Selected().SequenceEqual(next.Selected(),StringComparer.OrdinalIgnoreCase);
        prefs=next;misses=0;RefreshStatus();
        if(changed){FinishCapture();ConfigureRecording();}else SendSessions();
        return "";
    }
    void OpenPreferences()
    {
        if(options!=null){options.Activate();return;}
        launcher?.Close();
        if(InboxVisible){OpenInbox();return;}
        using var dialog=new Preferences(prefs,HotkeyLabel,ApplyOptions,InboxKeyLabel){Icon=emblem};
        options=dialog;
        try{dialog.ShowDialog(main??(Form?)mini??light);}
        finally{options=null;RefreshStatus();UpdateMonitor();}
    }
    void HandleWake()
    {
        if(options!=null){options.Activate();return;}
        if(InboxVisible){OpenInbox();return;}
        if(prefs.Wake==0)ShowSearch();
        else Switch(prefs.Wake switch{1=>Mode.Desk,3=>Mode.Light,_=>Mode.Mini});
    }
    void RefreshStatus()
    {
        PublishStatus();EnergyMemory(main?.ContainsFocus==true);
        perfStatus.Text=flowJob!=null?"正在启动工作流":flowQuiet?"工作流 · 低占用":!prefs.Automatic?"创作性能已关闭":performance?"创作中 · "+string.Join("、",matches.Take(2)):
            mode!=Mode.Desk&&!automaticHold?"低占用 · 无需检测":"创作性能 · 待命";
        findMenu.ShortcutKeyDisplayString=prefs.Wake==0&&hotkey.Current!=Keys.None?HotkeyLabel:"";
        inboxMenu.ShortcutKeyDisplayString=inboxHotkey.Current!=Keys.None?InboxKeyLabel:"";
        var tip="彼岸工作站 · "+perfStatus.Text;
        tray.Text=tip[..Math.Min(tip.Length,62)];
        if(ready&&web!=null)web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new{
            type="desktop",key=HotkeyLabel,inboxKey=InboxKeyLabel,wake=prefs.Wake,active=LowWork,apps=matches,enabled=prefs.Automatic
        }));
    }

    // 仅在完整窗口或需要自动恢复时检查。用户手动留在小窗/托盘时连轮询计时器也关闭。
    void UpdateMonitor()
    {
        if(stopping)return;
        if(!prefs.Automatic||prefs.Selected().Length==0){
            monitor.Stop();Evaluate([],true);return;
        }
        if(mode!=Mode.Desk&&!automaticHold){
            monitor.Stop();matches=[];misses=0;RefreshStatus();IndexWorkChanged();return;
        }
        monitor.Start();
        if(delayed)IndexWorkChanged();
        _=Detect();
    }

    // 同名多进程只计一次。默认在可见主窗中过滤，只有显式包括后台实例时才枚举进程。
    internal static string[] DetectNames(DesktopOptions p)
    {
        var wanted=p.Selected().ToHashSet(StringComparer.OrdinalIgnoreCase);
        if(!p.Background)return VisibleEditors(wanted);
        var found=new List<string>();
        foreach(var proc in Process.GetProcesses()){
            using(proc){
                try{
                    if(wanted.Count==0)continue;
                    var name=proc.ProcessName+".exe";
                    if(wanted.Contains(name)){
                        found.Add(name);wanted.Remove(name);
                    }
                }catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){
                    // 启动器切换进程、应用刚好退出或没有权限时，等下轮再判断。
                }
            }
        }
        return found.Order(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    async Task Detect()
    {
        if(scanning||changing||stopping||options!=null||!monitor.Enabled)return;
        var config=prefs;scanning=true;
        try{
            var seen=await Task.Run(()=>DetectNames(config));
            if(!stopping&&!changing&&monitor.Enabled&&config==prefs&&options==null)Evaluate(seen,false);
        }catch(Exception ex) when(ex is InvalidOperationException or System.ComponentModel.Win32Exception){
            // 查询失败不视为创作结束，避免短暂故障使主窗口重新加载。
        }finally{scanning=false;}
    }

    // 软件退出须连续两轮未检出。只恢复由规则自动收起的主窗口，手动选择的小窗/托盘优先。
    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();
    void Evaluate(string[] seen,bool force)
    {
        if(seen.Length==0&&creating&&!force&&++misses<2)return;
        misses=0;
        if(!matches.SequenceEqual(seen)||force){matches=seen;RefreshStatus();IndexWorkChanged();}
        if(!performance){
            if(automaticHold){
                automaticHold=false;
                if(prefs.Restore)Switch(Mode.Desk,automatic:true);
                else {monitor.Stop();RefreshStatus();}
            }
            return;
        }
        // 用户手动展开时停动效、允许工作；之后离开主窗口自动让出资源。避免打断输入。
        // WebView 控件在切出后可能仍报告子控件焦点。直接比较当前前台顶层窗口。
        if(mode==Mode.Desk&&ready&&main!=null&&(!main.Visible||GetForegroundWindow()!=main.Handle)
            &&launcher==null&&options==null&&!InboxVisible&&!menu.Visible&&!picking&&flowJob==null)
            Switch(prefs.UseMini?Mode.Mini:Mode.Tray,automatic:true);
        else if(automaticHold&&mode!=(prefs.UseMini?Mode.Mini:Mode.Tray))
            Switch(prefs.UseMini?Mode.Mini:Mode.Tray,automatic:true);
    }
}
