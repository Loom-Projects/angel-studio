// 主窗口只在用户需要完整界面时存在。页面和角色立绘直接从程序集读取，不需要本地服务器。
using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Text.Json;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;

namespace AngelDesk;
sealed partial class Desk
{
    const string Origin="https://angeldesk.invalid/";
    sealed class Workspace(bool passive,Action minimize):Form
    {
        protected override bool ShowWithoutActivation=>passive;

        // 标题栏、系统菜单与任务栏最小化都先交给托盘切换逻辑。
        // 系统先隐藏 WebView 时，渲染进程可能冻结，无法应答读取草稿的请求。
        protected override void WndProc(ref Message m){
            if(m.Msg==0x0112 && ((long)m.WParam&0xfff0)==0xf020){
                minimize();
                return;
            }
            base.WndProc(ref m);
        }
    }
    // WebView 的原生事件会持有回调与窗口闭包。切换到小窗或托盘时主动解除这些引用，
    // 不依赖下一次 GC 才断开脚本、资源和环境之间的联系。
    Action? detachBrowser;
    void MakeMain(bool passive)
    {
        main=new Workspace(passive,()=>{
            var owner=main;
            dispatcher.BeginInvoke(()=>{if(main==owner&&owner!=null)Switch(Mode.Tray);});
        }){Text="彼岸工作站  ·  Angel Workspace",StartPosition=FormStartPosition.Manual,
            BackColor=Color.White,MinimumSize=new Size(730,530)};
        var area=Screen.PrimaryScreen!.WorkingArea;
        int w=Math.Min(1440,area.Width-38),h=Math.Min(1020,area.Height-38);
        main.Bounds=bounds is Rectangle old&&Screen.AllScreens.Any(s=>s.WorkingArea.IntersectsWith(old))
            ?old:new Rectangle(area.Left+(area.Width-w)/2,area.Top+(area.Height-h)/2,w,h);
        if(check){main.Bounds=new Rectangle(-8000,-8000,1350,880);main.ShowInTaskbar=false;}
        Wire(main);
        web=new WebView2{Dock=DockStyle.Fill,DefaultBackgroundColor=Color.White};
        main.Controls.Add(web);
        main.Show();
        InitPage(web);
    }

    // 页面启动过程可能被托盘操作打断。每次 await 后检查控件身份，旧回调不能重新唤醒浏览器。
    async void InitPage(WebView2 view)
    {
        try{
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(dir,"WebView"));
            if(view!=web)return;
            await view.EnsureCoreWebView2Async(env);
            if(view!=web)return;
            var core=view.CoreWebView2;
            core.Settings.AreDevToolsEnabled=false;
            core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.IsStatusBarEnabled=false;
            core.Settings.AreHostObjectsAllowed=false;
            core.Settings.IsGeneralAutofillEnabled=false;
            core.Settings.IsPasswordAutosaveEnabled=false;
            core.Settings.AreBrowserAcceleratorKeysEnabled=false;
            // 窗口仍存在但用户转到 DAW 时让出资源，回到前台时恢复正常内存策略。
            var host=main!;
            void Deactivate(object? sender,EventArgs e){
                if(view==web&&ready){EnergyMemory(false);ArmIdle();}
            }
            void Activate(object? sender,EventArgs e){
                if(view==web){CancelIdle();if(ready)EnergyMemory(true);}
            }
            core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
            void Resource(object? sender,CoreWebView2WebResourceRequestedEventArgs e){
                string? resource=e.Request.Uri.Split('#')[0] switch{
                    Origin+"insights.js"=>"insights.js",Origin+"media.js"=>"media.js",Origin=>"home.html",Origin+"assets/character.png"=>"angel.png",_=>null
                };
                var stream=resource==null?null:typeof(Desk).Assembly.GetManifestResourceStream(resource);
                string mime=resource?.EndsWith(".js")==true?"text/javascript; charset=utf-8":resource=="angel.png"?"image/png":"text/html; charset=utf-8";
                e.Response=env.CreateWebResourceResponse(stream,stream==null?404:200,stream==null?"Not Found":"OK","Content-Type: "+mime+"\r\nCache-Control: no-store");
            }
            void Guard(object? sender,CoreWebView2NavigationStartingEventArgs e){if(e.Uri.Split('#')[0]!=Origin)e.Cancel=true;}
            void Popup(object? sender,CoreWebView2NewWindowRequestedEventArgs e)=>e.Handled=true;
            long initialSession=sessionRevision;
            void Message(object? sender,CoreWebView2WebMessageReceivedEventArgs e){
                if(web!=view||e.Source.Split('#')[0]!=Origin)return;
                if(JsonNode.Parse(e.WebMessageAsJson) is not JsonObject msg)return;
                switch(msg["action"]?.ToString()){
                    case "palette":dispatcher.BeginInvoke(ShowSearch);break;
                    case "energy":EnergyReport(msg);break;
                    case "cockpit":CockpitCommand(msg);break;
                    case "tidy":TidyCommand(msg);break;
                    case "materialMedia":MediaCommand(msg);break;
                    case "materials":MaterialCommand(msg["command"]?.ToString(),e);break;
                    case "workspace":WorkspaceCommand(msg);break;
                    case "insights":InsightCommand(msg);break;
                    case "timeline":TimelineCommand(msg);break;
                    case "connections":ConnectionsCommand(msg);break;
                    case "inbox":InboxCommand(msg);break;
                    case "recording":RecordingCommand(msg);break;
                    case "scene18":SceneCommand(msg);break;
                    case "workflow":WorkflowCommand(msg);break;
                    case "study":StudyCommand(msg);break;
                    case "index":IndexCommand(msg);break;
                    // 常用勾选只更新一项。找不到 ID 时让网页重发完整状态，保留旧版的保存路径。
                    case "taskDone":
                        var taskId=msg["id"]?.ToString();
                        if(taskId!=null&&state["tasks"]?.AsArray().FirstOrDefault(t=>t?["id"]?.ToString()==taskId) is JsonObject row){
                            row["done"]=msg["done"]!.GetValue<bool>();PublishStatus();DebounceStore();
                        }else PostFlow(new{type="snapshotNeeded"});
                        break;
                    case "save":case "ready":
                        Accept(msg);
                        if(msg["action"]!.ToString()=="ready"){ready=true;draft=null;detail=null;DebounceStore();RefreshStatus();IndexStatus();
                            indexRequested=msg["delayIndex"]?.GetValue<bool>()!=true;
                            if(!host.ContainsFocus)ArmIdle();
                            if(indexRequested)SendIndex(null);
                            SendFlowState();
                            if(initialSession!=sessionRevision)SendSessions();
                            CxOffer();
                            foreach(var task in pendingTasks.Values)PostFlow(new{type="deskTask",item=task});
                        }
                        else DebounceStore();
                        break;
                    case "open":OpenPath(msg["url"]?.ToString());break;
                    case "direct31":dispatcher.BeginInvoke(()=>DirectMessage(msg));break;
                    case "preferences":dispatcher.BeginInvoke(OpenPreferences);break;
                    case "copy":
                        try{Clipboard.SetText(msg["path"]!.ToString());Warn("路径已复制");}
                        catch{Warn("剪贴板正忙，请稍后重试。");}
                        break;
                    case "tray":dispatcher.BeginInvoke(()=>Switch(Mode.Tray));break;
                    case "light":dispatcher.BeginInvoke(()=>Switch(Mode.Light));break;
                    case "mini":dispatcher.BeginInvoke(()=>Switch(Mode.Mini));break;
                }
            }
            host.Deactivate+=Deactivate;host.Activated+=Activate;
            core.WebResourceRequested+=Resource;core.NavigationStarting+=Guard;
            core.NewWindowRequested+=Popup;core.WebMessageReceived+=Message;
            detachBrowser=()=>{
                host.Deactivate-=Deactivate;host.Activated-=Activate;
                core.WebResourceRequested-=Resource;core.NavigationStarting-=Guard;
                core.NewWindowRequested-=Popup;core.WebMessageReceived-=Message;
            };
            // 序列化只读快照不需要先构造第二份 JsonNode 树。页面初始化脚本只装入当前视图。
            var payload=JsonSerializer.Serialize(new{state,detail,scroll,draft,active=LowWork,recording=SessionData()},WireJson);
            await core.AddScriptToExecuteOnDocumentCreatedAsync("window.angelHost="+payload+";");
            if(view==web)core.Navigate(Origin+"#"+route);
        }catch(Exception ex){
            if(view!=web)return;
            Warn("主窗口启动失败。"+ex.Message);
            Switch(Mode.Mini);
        }
    }

    // 只合并相邻的输入保存，不使用驻留计时器。
    CancellationTokenSource? pending;
    async void DebounceStore()
    {
        pending?.Cancel();
        using var current=new CancellationTokenSource();
        pending=current;
        try{await Task.Delay(240,current.Token);Store();}
        catch(OperationCanceledException){}
        finally{if(pending==current)pending=null;}
    }
    // 目录交给资源管理器，文档交给默认阅读器。专业工程保留复制路径和定位，不自动启动 DAW。
    internal static bool Readable(string path)=>Path.GetExtension(path).ToLowerInvariant() is
        ".html" or ".htm" or ".png" or ".jpg" or ".jpeg" or ".webp" or ".pdf" or ".txt" or ".md";
    void OpenPath(string? raw)
    {
        if(!Uri.TryCreate(raw,UriKind.Absolute,out var uri)||!uri.IsFile||uri.IsUnc||uri.Host.Length!=0)return;
        var path=uri.LocalPath;
        if(!Directory.Exists(path)&&!(File.Exists(path)&&Readable(path)))
        {Warn("找不到目录或文件，请在详情里核对路径。");return;}
        try{Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
        catch(Exception ex){Warn("打开失败。"+ex.Message);}
    }
}
