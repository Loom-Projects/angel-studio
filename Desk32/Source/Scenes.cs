// 18 · 创作现场。只在用户选择「从本轮提取」「记录位置」或「确认恢复」时工作。
// 窗口布局独立于启动步骤。不保存 HWND、PID、窗口标题、屏幕内容或桌面全局清单。
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace AngelDesk;

sealed partial class Desk
{
    sealed record SceneLayout(string Exe,string ClassName,string Screen,int X,int Y,int Width,int Height,int AreaWidth,int AreaHeight);
    readonly record struct SceneTarget(IntPtr Handle,uint Pid,string ClassName,Rectangle Rect);
    [StructLayout(LayoutKind.Sequential)] struct SceneRect{public int Left,Top,Right,Bottom;}
    delegate bool SceneEnum(IntPtr window,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread,SceneEnum callback,IntPtr data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window,uint command);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int SceneStyle(IntPtr window,int index);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window,StringBuilder text,int max);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out SceneRect rect);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int w,int h,uint flags);

    // 只查看已点选的可执行路径，多个实例、多个独立窗口、模式对话框或状态不明时宁可跳过。
    // 排除工具窗以及大小失真的最小化/最大化窗口，避免误把悬浮插件当作编辑器主窗。
    // GW_OWNER、GWL_EXSTYLE、WS_EX_TOOLWINDOW 只用于排除带所有者的弹窗和浮动工具栏。
    static bool SceneCandidate(IntPtr h)=>IsWindowVisible(h)&&GetWindow(h,4)==IntPtr.Zero&&(SceneStyle(h,-20)&0x80)==0;
    static SceneTarget? SceneFind(string path){
        if(!Local(path)||!path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return null;
        var matches=Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path));
        try{
            SceneTarget? hit=null;
            foreach(var p in matches){
                if(p.Id==Environment.ProcessId||!string.Equals(ProcessPath((uint)p.Id),path,StringComparison.OrdinalIgnoreCase))continue;
                var windows=new HashSet<IntPtr>();
                foreach(ProcessThread t in p.Threads){
                    try{
                        EnumThreadWindows((uint)t.Id,(h,_)=>{
                            if(SceneCandidate(h))windows.Add(h);
                            return windows.Count<2;
                        },0);
                    }finally{t.Dispose();}
                }
                if(windows.Count==0)continue;
                if(hit!=null||windows.Count!=1)return null;
                IntPtr h=windows.Single();
                GetWindowThreadProcessId(h,out var pid);
                if(pid!=p.Id||!IsWindowEnabled(h)||IsIconic(h)||IsZoomed(h)||!GetWindowRect(h,out var r))return null;
                var cls=new StringBuilder(256);
                if(GetClassName(h,cls,cls.Capacity)==0||cls.ToString()=="#32770")return null;
                var rect=Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
                if(rect.Width<128||rect.Height<96)return null;
                hit=new(h,pid,cls.ToString(),rect);
            }
            return hit;
        }finally{foreach(var p in matches)p.Dispose();}
    }
    // 按工作区而非物理分辨率映射，处理负坐标副屏和任务栏。若显示器离线，回到当前主屏。
    static Rectangle SceneBounds(SceneLayout v,Rectangle area){
        if(v.AreaWidth<1||v.AreaHeight<1||v.Width<=0||v.Height<=0||area.IsEmpty)throw new InvalidDataException("窗口区域无效");
        int Scale(int value,int old,int size,int low,int high)=>(int)Math.Clamp(Math.Round(value*(double)size/old),low,high);
        int w=Scale(v.Width,v.AreaWidth,area.Width,Math.Min(240,area.Width),area.Width);
        int h=Scale(v.Height,v.AreaHeight,area.Height,Math.Min(160,area.Height),area.Height);
        return new(area.Left+Scale(v.X,v.AreaWidth,area.Width,0,area.Width-w),
                   area.Top+Scale(v.Y,v.AreaHeight,area.Height,0,area.Height-h),w,h);
    }
    SceneLayout? SceneCapture(string exe){
        // --check 仅使用隔离的模拟窗口数据，绝不读取用户程序的窗口。
        if(check)return new(exe,"Fixture","TEST",100,50,800,480,1600,900);
        var match=SceneFind(exe);
        if(match is not {} t)return null;
        var monitor=Screen.FromHandle(t.Handle);
        var a=monitor.WorkingArea;
        return new(exe,t.ClassName,monitor.DeviceName,t.Rect.Left-a.Left,t.Rect.Top-a.Top,t.Rect.Width,t.Rect.Height,a.Width,a.Height);
    }
    // 只有用户明确勾选的布局才会进入此处。再次核对窗口所有者，拒绝 HWND 复用或不明确的匹配。
    FlowLine? SceneMove(SceneLayout v,CancellationToken cancel){
        var label="布局 · "+Path.GetFileNameWithoutExtension(v.Exe);
        if(check)return new(label,v.Exe,"已模拟恢复窗口");
        if(SceneFind(v.Exe) is not {} t||t.ClassName!=v.ClassName)return null;
        var target=Screen.AllScreens.FirstOrDefault(m=>m.DeviceName==v.Screen)??Screen.PrimaryScreen;
        if(target==null)return new(label,v.Exe,"显示器不可用",true);
        var rect=SceneBounds(v,target.WorkingArea);
        var h=t.Handle;
        GetWindowThreadProcessId(h,out var pid);
        if(pid!=t.Pid||!string.Equals(ProcessPath(pid),v.Exe,StringComparison.OrdinalIgnoreCase)||
           !SceneCandidate(h)||!IsWindowEnabled(h)||IsIconic(h)||IsZoomed(h))return null;
        cancel.ThrowIfCancellationRequested();
        // NOZORDER | NOACTIVATE | ASYNCWINDOWPOS。不抢焦点，不等待对方界面响应。
        bool ok=SetWindowPos(h,0,rect.X,rect.Y,rect.Width,rect.Height,0x0004|0x0010|0x4000);
        return new(label,v.Exe,!ok?"系统拒绝调整":target.DeviceName==v.Screen?"已请求还原位置":"原屏幕离线，已请求移至主屏",!ok);
    }
    async Task RestoreSceneLayouts(SceneLayout[] selected,bool launched,List<FlowLine> log,CancellationToken token){
        // 启动后最多再等约 4 秒。全部窗口共享等待预算，布局单独恢复时不做任何轮询。
        var pending=selected.DistinctBy(v=>v.Exe,StringComparer.OrdinalIgnoreCase).ToList();
        foreach(var wait in new[]{0,650,1250,2100}){
            if(pending.Count==0||(!launched&&wait>0))break;
            if(wait>0)await Task.Delay(wait,token);
            foreach(var v in pending.ToArray()){
                token.ThrowIfCancellationRequested();
                try{
                    var result=await Task.Run(()=>SceneMove(v,token),token);
                    if(result==null)continue;
                    log.Add(result);
                }catch(OperationCanceledException){throw;}
                catch(Exception){log.Add(new("窗口布局",v.Exe,"无法安全调整此窗口",true));}
                pending.Remove(v);
            }
        }
        foreach(var v in pending)log.Add(new("布局 · "+Path.GetFileNameWithoutExtension(v.Exe),v.Exe,"未找到唯一可用的普通主窗，请稍后单独恢复布局",true));
    }
    async void SceneCommand(JsonObject msg){
        var token=msg["token"]?.ToString()??"";
        try{
            switch(msg["command"]?.ToString()){
            case "capture":{
                string exe=msg["exe"]?.ToString()??"";
                if(!Local(exe)||!exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("请先添加软件");
                var layout=await Task.Run(()=>SceneCapture(exe));
                PostFlow(new{type="sceneLayout",token,layout});break;
            }
            case "active":{
                // 从已有前台采样做一次副本。本次提取不终止正在记录的会话，也不会在数据库中新增历史。
                if(capture is not {} current)throw new InvalidOperationException("当前没有创作记录，可以从下方选择历史或手动添加");
                var snap=new CreativeTake{Started=current.Started};
                snap.Apps.AddRange(current.Apps);snap.Titles.AddRange(current.Titles);snap.Opened.AddRange(current.Opened);
                lock(current.Changed)snap.Changed.UnionWith(current.Changed);
                var hand=KnownFiles();
                var result=await Task.Run(()=>ResolveCapture(snap,SessionFiles(hand),NowMs()));
                PostFlow(new{type="sceneSteps",token,steps=result.Steps});
                break;
            }
            case "run":{
                var plan=msg["plan"]!.Deserialize<FlowPlan>(WireJson)!;
                var scene=state["scenes"]?.AsArray().FirstOrDefault(c=>c?["id"]?.ToString()==plan.Id)
                    ??throw new InvalidDataException("现场已变化，请重新选择");
                var allowed=scene["steps"]!.Deserialize<FlowStep[]>(WireJson)!;
                var layouts=scene["layouts"]!.Deserialize<SceneLayout[]>(WireJson)!;
                // 界面只传选中下标，坐标和软件路径从已保存的快照重取。普通工作流无法附带窗口操作。
                var chosen=msg["selected"]!.Deserialize<int[]>()!.Distinct().Select(i=>layouts[i]).ToArray();
                if(chosen.Length>24||plan.Steps.Length>96||plan.Steps.Any(s=>!s.On||!allowed.Any(v=>v.Kind==s.Kind&&v.Path==s.Path)))
                    throw new InvalidDataException("请重新核对待恢复的内容");
                await RunFlow(plan,chosen);
                break;
            }
            }
        }catch(Exception e){
            PostFlow(new{type="sceneError",token,error="现场操作未完成。"+e.GetBaseException().Message});
            SendFlowState();
        }
    }
}
