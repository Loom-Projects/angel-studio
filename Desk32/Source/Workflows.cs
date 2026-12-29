// 工作流仅在用户确认后执行。顺序提交启动请求，间隔期间不占用线程；不挂钩窗口、按键或宿主生命周期。
// 用户勾选的是本机绝对路径，软件通过原生对话框选择，不拼接命令行，不支持自定义脚本。
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using AngelLink;
namespace AngelDesk;

sealed partial class Desk
{
    sealed record FlowStep(string Kind,string Path,string Name,bool On=true);
    sealed record FlowPlan(string Id,string Name,FlowStep[] Steps,double Delay,bool Skip,bool Quiet,string After);
    sealed record FlowLine(string Name,string Path,string Result,bool Failed=false);
    sealed record FlowLog(string Id,string Name,DateTime Time,FlowLine[] Lines,bool Cancelled);
    readonly ToolStripMenuItem endFocus=new("结束工作流性能模式"){Visible=false};
    readonly ToolStripMenuItem cancelFlow=new("停止后续启动"){Visible=false};
    CancellationTokenSource? flowJob;
    FlowLog? lastRun;
    bool flowQuiet;
    bool LowWork=>performance||flowQuiet||flowJob!=null;
    string FlowHistory=>Path.Combine(dir,"workflow-last.json");
    static string GodotExe=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        @"Programs\Godot-4.8-stable\Godot_v4.8-stable_win64.exe");
    const string LiveExe=@"C:\ProgramData\Ableton\Live 12 Suite\Program\Ableton Live 12 Suite.exe";
    static readonly HashSet<string> openTypes=new(StringComparer.OrdinalIgnoreCase){
        ".als",".flp",".cpr",".npr",".bwproject",".song",".ptx",".af",".afdesign",".afphoto",".clip",".psd",".psb",
        ".ai",".indd",".blend",".svg",".docx",".xlsx",".pptx",".wav",".mp3",".flac",".ogg",".mp4",".mov",".json",".csv"
    };
    void InitFlows(){
        menu.Items.Insert(1,new ToolStripMenuItem("创作上下文与工作流",null,(_,_)=>Switch(Mode.Desk,"flows")));
        endFocus.Click+=(_,_)=>{flowQuiet=false;UpdateFlowMode();};
        cancelFlow.Click+=(_,_)=>flowJob?.Cancel();
        menu.Items.Insert(2,endFocus);menu.Items.Insert(3,cancelFlow);
        if(!check&&File.Exists(FlowHistory)){
            try{lastRun=JsonSerializer.Deserialize<FlowLog>(File.ReadAllText(FlowHistory),WireJson);}
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){Warn("上次启动记录暂不可读。");}
        }
    }
    void PostFlow(object data){
        if(ready&&web?.CoreWebView2!=null&&!stopping)web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(data,WireJson));
    }
    void SendFlowState()=>PostFlow(new{type="flowState",quiet=flowQuiet,busy=flowJob!=null,log=lastRun});
    void UpdateFlowMode(){
        if(stopping)return;
        endFocus.Visible=flowQuiet;cancelFlow.Visible=flowJob!=null;
        RefreshStatus();IndexWorkChanged();SendFlowState();
    }
    // 对话框返回的路径只加入编辑草稿。选择软件或文件本身不会启动它们。
    void PickFlow(string kind,string token){
        if(picking||kind is not ("folder" or "app" or "file"))return;
        picking=true;
        dispatcher.BeginInvoke(()=>{
            try{
                string[] chosen;
                if(kind=="folder"){
                    using var dialog=new FolderBrowserDialog{Multiselect=true,ShowNewFolderButton=false,Description="加入工作流的文件夹",UseDescriptionForTitle=true};
                    if(dialog.ShowDialog(main)!=DialogResult.OK)return;
                    chosen=dialog.SelectedPaths;
                }else{
                    using var dialog=new OpenFileDialog{Title=kind=="app"?"选择需要启动的软件":"选择工程或参考文件",Multiselect=true,
                        CheckFileExists=true,Filter=kind=="app"?"应用程序 (*.exe)|*.exe":"文件 (*.*)|*.*"};
                    if(dialog.ShowDialog(main)!=DialogResult.OK)return;
                    chosen=dialog.FileNames;
                }
                PostFlow(new{type="flowPicked",token,steps=chosen.Select(p=>new FlowStep(kind,p,Path.GetFileName(p),kind!="app"))});
            }catch(Exception e){Warn("选择失败。"+e.Message);}
            finally{picking=false;}
        });
    }
    // 只按精确的可执行文件路径判断重复。已经打开某个 DAW 不代表它打开了选定的工程。
    static bool IsOpen(string path){
        var processes=Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path));
        try{
            foreach(var proc in processes){
                try{if(string.Equals(proc.MainModule?.FileName,path,StringComparison.OrdinalIgnoreCase))return true;}
                catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException){}
            }
        }finally{
            // 同名软件可能有多个进程，提前命中时也要释放剩余句柄。
            foreach(var proc in processes)proc.Dispose();
        }
        return false;
    }
    static bool Local(string path)=>!string.IsNullOrWhiteSpace(path)&&path.Length>=3&&char.IsAsciiLetter(path[0])&&
        path[1]==':'&&path[2]=='\\'&&path.IndexOf(':',2)<0&&path.IndexOfAny(['\0','\r','\n','*','?','"'])<0;
    static string? Editor(string path)=>Path.GetExtension(path).ToLowerInvariant() switch{
        ".godot" when File.Exists(GodotExe)=>GodotExe,
        ".als" when File.Exists(LiveExe)=>LiveExe,_=>null
    };
    // 预检和启动共用解析器。勾选工程可能隐含启动宿主，应在确认前说明。
    static string Handler(FlowStep s){
        if(s.Kind!="file"||!Local(s.Path))return "";
        if(StudyChannel.IsRpp(s.Path))return "彼岸书房 · REAPER";
        return Editor(s.Path) switch{
            LiveExe=>"Ableton Live 12 Suite",
            null=>"Windows 默认应用",
            _=>"Godot 4.8 · 编辑器"
        };
    }
    static string Issue(FlowStep s){
        if(!Local(s.Path))return "请输入本机完整路径";
        if(s.Kind=="folder")return Directory.Exists(s.Path)?"":"目录不可用";
        if(s.Kind=="locate")return Directory.Exists(Path.GetDirectoryName(s.Path))?"":"所在目录不可用";
        if(!File.Exists(s.Path))return "文件不存在或离线";
        var ext=Path.GetExtension(s.Path).ToLowerInvariant();
        if(s.Kind=="app")return ext==".exe"?"":"请选择 .exe 软件";
        if(s.Kind!="file")return "未知启动方式";
        if(ext==".godot"&&Editor(s.Path)==null)return "未找到 Godot 4.8，可改为定位目录";
        if(ext==".rpp"||ext==".godot"||Readable(s.Path)||openTypes.Contains(ext))return "";
        return "此类型仅支持定位目录";
    }
    // 书房 7.0 没有续作管道，RPP 步骤暂停并提示用户在书房继续。
    async Task<string> LaunchStep(FlowStep s){
        if(check)return "已模拟启动";
        if(s.Kind=="file"&&StudyChannel.IsRpp(s.Path)){
            var answer=await CallBook(StudyRoot,new("resume",s.Path));
            if(!answer.Ok)throw new IOException(answer.Message);
            return answer.Message;
        }
        var command=BuildLaunch(s);
        using var proc=Process.Start(command);
        return s.Kind is "locate" or "folder"?"已请求打开目录":"已发送启动请求";
    }
    static ProcessStartInfo BuildLaunch(FlowStep s){
        if(s.Kind=="app")return new(s.Path){WorkingDirectory=Path.GetDirectoryName(s.Path)!,UseShellExecute=false};
        if(s.Kind=="file"&&Editor(s.Path) is string exe){
            var info=new ProcessStartInfo(exe){WorkingDirectory=Path.GetDirectoryName(exe)!,UseShellExecute=false};
            if(exe==GodotExe){
                info.ArgumentList.Add("--editor");info.ArgumentList.Add("--path");info.ArgumentList.Add(Path.GetDirectoryName(s.Path)!);
            }else info.ArgumentList.Add(s.Path);
            return info;
        }
        return new(s.Kind=="locate"?Path.GetDirectoryName(s.Path)!:s.Path){UseShellExecute=true,Verb="open"};
    }
    async Task RunFlow(FlowPlan plan,SceneLayout[]? layouts=null){
        if(flowJob!=null||studyBusy){Warn("已有启动请求正在处理。");SendFlowState();return;}
        if((plan.Steps.Length==0&&layouts is not {Length:>0})||!double.IsFinite(plan.Delay)||plan.Delay<0||plan.Delay>60||
            plan.Steps.Count(s=>s.Kind=="file"&&StudyChannel.IsRpp(s.Path))>1)throw new InvalidDataException("请核对启动间隔，每次只选一份 RPP。");
        using var source=new CancellationTokenSource();
        flowJob=source;
        var token=source.Token;
        var lines=new List<FlowLine>();
        bool launched=false;
        UpdateFlowMode();
        try{
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // 一次建立由工程负责唤起的宿主列表，避免每个软件重复检查整组工程路径。
            var editors=await Task.Run(()=>plan.Steps.Where(s=>s.Kind=="file"&&Issue(s)=="")
                .Select(s=>StudyChannel.IsRpp(s.Path)?"reaper.exe":Editor(s.Path))
                .OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase),token);
            bool wait=false;
            for(int n=0;n<plan.Steps.Length;n++){
                token.ThrowIfCancellationRequested();
                var s=plan.Steps[n];
                PostFlow(new{type="flowProgress",name=s.Name,number=n+1,total=plan.Steps.Length});
                try{
                    string problem=await Task.Run(()=>Issue(s),token);
                    if(problem!="")throw new IOException(problem);
                    string target=Path.TrimEndingDirectorySeparator(Path.GetFullPath(s.Kind=="locate"?Path.GetDirectoryName(s.Path)!:s.Path));
                    if(!seen.Add(target)){lines.Add(new(s.Name,s.Path,"已合并重复项"));continue;}
                    if(s.Kind=="app"&&(editors.Contains(s.Path)||editors.Contains(Path.GetFileName(s.Path)))){
                        lines.Add(new(s.Name,s.Path,"交由所选工程启动"));continue;
                    }
                    if(wait&&plan.Delay>0)await Task.Delay(TimeSpan.FromSeconds(plan.Delay),token);
                    wait=false;
                    if(plan.Skip&&s.Kind=="app"&&await Task.Run(()=>IsOpen(s.Path),token)){
                        lines.Add(new(s.Name,s.Path,"软件已运行，已跳过"));continue;
                    }
                    token.ThrowIfCancellationRequested();
                    // 外部程序不加入工作站的进程树。取消只终止尚未提交的步骤。
                    string result=await Task.Run(()=>LaunchStep(s),token);
                    if(s.Kind=="file"&&!stopping)RememberOpened(s.Path,plan.Id);
                    launched=true;wait=true;lines.Add(new(s.Name,s.Path,result));
                }catch(OperationCanceledException) when(token.IsCancellationRequested){throw;}
                catch(Exception e){lines.Add(new(s.Name,s.Path,e.GetBaseException().Message,true));}
            }
            if(layouts is {Length:>0})await RestoreSceneLayouts(layouts,launched,lines,token);
        }catch(OperationCanceledException) when(token.IsCancellationRequested){}
        finally{
            flowJob=null;
            if(!stopping){
                lastRun=new(plan.Id,plan.Name,DateTime.Now,lines.ToArray(),token.IsCancellationRequested);
                try{
                    File.WriteAllText(FlowHistory+".tmp",JsonSerializer.Serialize(lastRun,WireJson));
                    File.Move(FlowHistory+".tmp",FlowHistory,true);
                }catch(Exception e){Warn("未能保存启动记录。"+e.Message);}
                bool ok=!token.IsCancellationRequested&&!lines.Any(x=>x.Failed);
                if(launched&&plan.Quiet&&!token.IsCancellationRequested)flowQuiet=true;
                UpdateFlowMode();
                if(ok&&mode==Mode.Desk&&(plan.After is "mini" or "tray"))Switch(plan.After=="mini"?Mode.Mini:Mode.Tray);
                else if(!ok&&!ready)Warn("工作流未全部完成，可在工作流页面查看记录。");
            }
        }
    }
    async void WorkflowCommand(JsonObject msg){
        try{
            string token=msg["token"]?.ToString()??"";
            switch(msg["command"]?.ToString()){
                case "pick":PickFlow(msg["kind"]?.ToString()??"",token);break;
                case "cancel":flowJob?.Cancel();break;
                case "end":flowQuiet=false;UpdateFlowMode();break;
                case "inspect":{
                    var steps=msg["steps"]!.Deserialize<FlowStep[]>(WireJson)!;
                    var checks=await Task.Run(()=>steps.Select(s=>new{issue=Issue(s),handler=Handler(s),running=s.Kind=="app"&&Local(s.Path)&&IsOpen(s.Path)}).ToArray());
                    PostFlow(new{type="flowChecks",token,checks});break;
                }
                case "run":await RunFlow(msg["plan"]!.Deserialize<FlowPlan>(WireJson)!);break;
            }
        }catch(Exception e){Warn("工作流未完成。"+e.Message);SendFlowState();}
    }
}
