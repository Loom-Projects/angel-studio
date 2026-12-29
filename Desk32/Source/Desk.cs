// 应用由托盘管理。轻量工作台、小窗和主窗口互斥，不留一个隐藏的 WebView2 在后台。
using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.Web.WebView2.WinForms;

namespace AngelDesk;
enum Mode { Desk, Mini, Tray, Quit, Light }
static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        bool check=false;
        string channel=@"Local\AngelDeskPublic32."+(check?"check":Environment.UserName);
        using var gate=new Mutex(true,channel,out bool first);
        using var signal=new EventWaitHandle(false,EventResetMode.AutoReset,channel+".show");
        string? offer;
        try{
            offer=Handoff.Argument(args);
            if(!first){// 已有实例时复用现成的临时交接通道，显式窗口选项同样有效，不常驻额外线程。
                var flag=new[]{"--tray","--mini","--light","--desk"}.FirstOrDefault(args.Contains);
                Handoff.Forward(channel,signal,offer??flag);return;}
        }catch(Exception e){
            if(!check)MessageBox.Show(e.Message,"本地交接");
            Environment.ExitCode=2;return;
        }
        string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                               check?"AngelDeskPublic32.Test":"AngelDeskPublic32");
        Directory.CreateDirectory(dir);
        try{
            using var ctx=new Desk(dir,check);
            var wake=ThreadPool.RegisterWaitForSingleObject(signal,(_,_)=>ctx.Restore(Handoff.Receive(channel)),null,-1,false);
            ctx.QueueHandoff(offer);
            ctx.Start(offer!=null?Mode.Desk:ctx.StartMode(args));
            Application.Run(ctx);
            wake.Unregister(null);
        }catch(Exception ex){
            if(check)File.WriteAllText(Path.Combine(dir,"failure.log"),ex.ToString());
            else MessageBox.Show(ex.Message,"彼岸工作站");
            Environment.ExitCode=1;
        }finally{gate.ReleaseMutex();}
    }
}

sealed partial class Desk:ApplicationContext
{
    readonly string dir,file;
    readonly bool check;
    readonly Icon emblem=Icon.ExtractAssociatedIcon(Application.ExecutablePath)!;
    readonly NotifyIcon tray;
    readonly ContextMenuStrip menu=new();
    readonly Control dispatcher=new();
    readonly ToolStripMenuItem[] quick=new ToolStripMenuItem[4];
    JsonObject state;
    string route="home",pocketDraft="";
    string? detail;
    JsonNode? draft;
    double scroll;
    string[] labels=["编曲工程","平面设计","创作合集","听音训练"];
    Form? main;
    WebView2? web;
    Pocket? mini;
    Mode mode=Mode.Tray;
    bool ready,changing,failedWrite,pinned;
    Rectangle? bounds;
    Point? miniLocation;

    public Desk(string folder,bool test)
    {
        dir=folder;check=test;file=Path.Combine(dir,"desk.json");
        // 测试目录与日常数据分离。解析失败时中止，不用空清单覆盖旧记录。
        state=check||!File.Exists(file)?Seed():JsonNode.Parse(File.ReadAllText(file))!.AsObject();
        if(state["tasks"] is not JsonArray)throw new InvalidDataException("待办记录格式无效，已保留原文件。");
        if(state["pocketNames"] is JsonArray names&&names.Count==4)
            labels=names.Select(v=>v!.ToString()).ToArray();
        _=dispatcher.Handle;
        menu.Items.Add("打开工作站",null,(_,_)=>Switch(Mode.Desk));
        menu.Items.Add("轻量工作台",null,(_,_)=>Switch(Mode.Light));
        menu.Items.Add("静止小窗",null,(_,_)=>Switch(Mode.Mini));
        menu.Items.Add("收至托盘",null,(_,_)=>Switch(Mode.Tray));
        menu.Items.Add(new ToolStripSeparator());
        for(int n=0;n<4;n++){
            int index=n;
            quick[n]=new ToolStripMenuItem();
            quick[n].Click+=(_,_)=>GoQuick(index);
            menu.Items.Add(quick[n]);
        }
        RefreshLabels();
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出工作站",null,(_,_)=>Switch(Mode.Quit));
        tray=new NotifyIcon{Icon=emblem,Text="彼岸工作站 · 单击打开，右键切换模式",ContextMenuStrip=menu,Visible=true};
        tray.MouseClick+=(_,e)=>{if(e.Button==MouseButtons.Left)Switch(PreferredMode());};
        releasePanel.Tick+=(_,_)=>DropPanel();
        Configure();InitDirect();InitIndex();InitFlows();InitRecording();InitTimeline();InitInbox();SetEnergy();
    }

    // 首次直接启动小窗时无需先打开主窗口。其余字段由网页按默认设置补齐。
    static JsonObject Seed()
    {
        // 分享版不预置任何待办或来源文件，允许用户从空列表开始。
        var tasks=new JsonArray();
        return new JsonObject{["tasks"]=tasks,["shortcuts"]=new JsonArray("library/music","library/design","projects/collection","projects/practice")};
    }

    public void Start(Mode first)
    {
        if(first!=Mode.Tray)dispatcher.BeginInvoke(()=>Switch(first));
    }
    public void Restore(string? offer=null)
    {
        if(!dispatcher.IsDisposed)dispatcher.BeginInvoke(()=>{
            if(offer is "--desk" or "--light" or "--mini" or "--tray"){Switch(StartMode([offer]));return;}
            QueueHandoff(offer);Switch(offer==null?PreferredMode():Mode.Desk);
        });
    }
    void RefreshLabels()
    {
        for(int n=0;n<4;n++)quick[n].Text=labels[n].Replace("&","&&");
    }
    void Warn(string text)
    {
        if(check){File.AppendAllText(Path.Combine(dir,"alerts.log"),text+Environment.NewLine);return;}
        if(ready&&web?.CoreWebView2!=null)web.CoreWebView2.PostWebMessageAsString(text);
        else tray.ShowBalloonTip(3500,"彼岸工作站",text,ToolTipIcon.Warning);
    }
    // 写完临时文件才替换上次的记录。用户切走时同步完成最后一次保存。
    void Store()
    {
        try{
            state["pocketNames"]=new JsonArray(labels.Select(x=>(JsonNode?)JsonValue.Create(x)).ToArray());
            File.WriteAllText(file+".tmp",state.ToJsonString());
            File.Move(file+".tmp",file,true);
            failedWrite=false;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){
            if(!failedWrite)Warn("无法写入本机记录，修改暂留内存。请检查可用空间。");
            failedWrite=true;
        }
    }
    void Accept(JsonObject snapshot)
    {
        // 桥接消息由此调用独占，移交子树即可。旧快照里没有后续使用者，避免每次编辑深复制全量状态。
        var next=snapshot["state"]!.AsObject();
        snapshot.Remove("state");state=next;
        KeepNativeTasks();
        if(snapshot["labels"] is JsonArray values&&values.Count==4){
            var names=values.Select(x=>x!.ToString()).ToArray();
            if(!labels.SequenceEqual(names)){labels=names;RefreshLabels();}
        }
        route=snapshot["route"]?.ToString()??"home";
        SetEnergy();
    }
    void GoQuick(int n)
    {
        string key=state["shortcuts"]![n]!.ToString();
        if(key.StartsWith("library/")||key.StartsWith("projects/"))Switch(Mode.Desk,key);
        else Switch(Mode.Desk,"home",key);
    }

    // 串行切换。最小化或系统繁忙时脚本会延迟，读取不到草稿时保留原窗口，避免静默丢掉输入。
    async void Switch(Mode target,string? path=null,string? entry=null,bool automatic=false,bool idle=false)
    {
        if(changing||stopping)return;
        changing=true;
        try{
            automaticHold=automatic&&target!=Mode.Desk;
            if(target==Mode.Quit){stopping=true;flowJob?.Cancel();monitor.Stop();StopRecording();}
            if(mode==Mode.Desk&&main!=null&&target==Mode.Desk){
                if(main.WindowState==FormWindowState.Minimized)main.WindowState=FormWindowState.Normal;
                main.Activate();
                if(ready&&path!=null){
                    string dest=System.Text.Json.JsonSerializer.Serialize(path);
                    string item=System.Text.Json.JsonSerializer.Serialize(entry);
                    await web!.ExecuteScriptAsync($"window.quickOpen({dest},{item})");
                }
                return;
            }
            if(main!=null){
                CancelIdle();
                if(ready&&web!=null){
                    try{
                        var result=await web.ExecuteScriptAsync("window.shelve()").WaitAsync(TimeSpan.FromSeconds(target==Mode.Quit?2:8));
                        // 在等待脚本返回期间用户可能已经切回窗口，闲置策略不能抢走焦点。
                        if(idle&&main.ContainsFocus){await web.ExecuteScriptAsync("updateMotion()");return;}
                        if(JsonNode.Parse(result) is JsonObject snap){
                            Accept(snap);draft=snap["draft"]?.DeepClone();
                            scroll=snap["scroll"]?.GetValue<double>()??0;
                        }else throw new InvalidDataException("网页未返回有效快照。");
                    }catch(Exception e){
                        if(target!=Mode.Quit){
                            automaticHold=false;
                            if(main.WindowState==FormWindowState.Minimized)main.WindowState=FormWindowState.Normal;
                            Warn("暂未收起，已保留当前编辑窗口。请稍后重试。"+e.Message);
                            return;
                        }
                        Warn("未能读取临时表单。"+e.Message);
                    }
                }
                bounds=main.WindowState==FormWindowState.Normal?main.Bounds:main.RestoreBounds;
                extraRead?.Cancel();tidyJob?.Cancel();mediaJob?.Cancel();StopStudy();pending?.Cancel();ready=false;main.Hide();
                CancelInsights();
                var detach=detachBrowser;detachBrowser=null;
                try{detach?.Invoke();}catch(Exception ex) when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException){
                    // 浏览器已异常终止时仍释放控件，确保原生小窗可以接手。
                }
                web?.Dispose();web=null;main.Dispose();main=null;
                Store();
            }
            if(target!=Mode.Light)ReleaseLight();
            if(mini!=null&&target!=Mode.Mini){
                miniLocation=mini.Location;pinned=mini.TopMost;
                pocketDraft=mini.InputText;
                mini.Dispose();mini=null;
            }
            mode=target;EnergyModeChanged();
            if(target==Mode.Quit){
                if(failedWrite)Store();
                tray.Visible=false;ExitThread();return;
            }
            if(target==Mode.Light)ShowLight(idle);
            if(target==Mode.Mini){
                if(mini==null)MakePocket(idle);
                else mini.Activate();
            }
            if(target==Mode.Desk){
                if(path!=null){route=path;scroll=0;}
                detail=entry;MakeMain(automatic);
            }
        }catch(Exception e){Warn(e.Message);}
        finally{changing=false;UpdateMonitor();}
    }
    // X 和最小化均收至托盘，系统注销除外。回调避开 WinForms 关闭事件的重入。
    void Wire(Form window)
    {
        window.Icon=emblem;
        window.FormClosing+=(_,e)=>{
            if(e.CloseReason==CloseReason.UserClosing){
                e.Cancel=true;dispatcher.BeginInvoke(()=>Switch(Mode.Tray));
            }else if(e.CloseReason==CloseReason.WindowsShutDown){StopRecording();Store();tray.Visible=false;}
        };
        window.Resize+=(_,_)=>{
            if(window.WindowState==FormWindowState.Minimized)dispatcher.BeginInvoke(()=>{
                if(window.IsDisposed||window.WindowState!=FormWindowState.Minimized)return;
                // 程序或系统直接设置 WindowState 时可能绕过系统菜单消息。
                // 先让网页恢复响应再收起，失败时仍可继续编辑。
                if(window==main&&ready)window.WindowState=FormWindowState.Normal;
                Switch(Mode.Tray);
            });
        };
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){
            stopping=true;CancelIdle();StopLink();flowJob?.Cancel();StopRecording();coalesce.Dispose();StopStudy();StopIndex();monitor.Dispose();StopDirect();hotkey.Dispose();inboxHotkey.Dispose();CloseInbox();DropPanel();releasePanel.Dispose();launcher?.Dispose();options?.Dispose();
            pending?.Cancel();tray.Visible=false;tray.Dispose();menu.Dispose();
            light?.Dispose();mini?.Dispose();main?.Dispose();dispatcher.Dispose();emblem.Dispose();
        }
        base.Dispose(disposing);
    }
}
