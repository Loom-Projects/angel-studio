// 20 · 只读本地状态通道。默认关闭，仅使用当前 Windows 账户的命名管道。
// 编辑器不需要直接读取 desk.json 或 SQLite。写入工程关联仍走 --import 预览确认。
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AngelDesk;
sealed partial class Desk
{
    string LinkName=>check?"AngelDesk.Test."+Environment.ProcessId:"AngelDesk.Local.20";
    CancellationTokenSource? linkStop;
    string linkError="";
    int linkClients;
    // 快照只包含得到了明确分享许可的字段。I/O 线程永远不直接访问可变的工作站状态。
    sealed record LocalStatus(string View,bool Quiet,bool Recording,string? Project,string? Name,
        string? Stage,int Complete,int Total,int OpenTasks);
    readonly object linkGate=new();
    LocalStatus? liveStatus;
    long linkRevision=DateTime.UtcNow.Ticks;
    static TaskCompletionSource<long> NextChange()=>new(TaskCreationOptions.RunContinuationsAsynchronously);
    TaskCompletionSource<long> linkSignal=NextChange();
    void PublishStatus(){
        if(linkStop==null||stopping)return;
        string id=energy.Share?state["projectFocus"]?.ToString()??"":"";
        string? name=null,stage=null;
        int done=0,all=0;
        if(id!=""){
            name=state["pocketFocus"]?["name"]?.ToString();
            if(state["stagePlans"]?[id]?["steps"] is JsonArray steps){
                all=steps.Count;
                while(done<all&&!string.IsNullOrEmpty(steps[done]?["finished"]?.ToString()))done++;
                stage=done<all?steps[done]?["name"]?.ToString():"已完成";
            }
        }
        // 只分享未完成总数，不传待办正文。未授权分享时统一为 -1。
        int count=energy.Share?state["tasks"]!.AsArray().Count(t=>t?["done"]?.GetValue<bool>()!=true):-1;
        var next=new LocalStatus(mode.ToString(),LowWork,capture!=null,id==""?null:id,name,stage,done,all,count);
        lock(linkGate){
            if(next==liveStatus)return;
            liveStatus=next;
            linkSignal.TrySetResult(++linkRevision);linkSignal=NextChange();
        }
    }
    void StopLink(){
        var old=linkStop;linkStop=null;
        old?.Cancel();
        lock(linkGate){liveStatus=null;linkSignal.TrySetCanceled();linkSignal=NextChange();}
        linkError="";
    }
    void StartLink(){
        if(stopping||!energy.Link||linkStop!=null)return;
        linkStop=new();
        var owner=linkStop;var token=owner.Token;
        PublishStatus();
        // 最多三个客户端。所有等待挂在系统事件上，没有定时查库、轮询或额外常驻线程。
        // 后台启动失败时 ServeLocal 会排队通知 UI，先交还所有权再销毁。
        // 否则失败提示抵达时 StopLink 可能对已销毁的令牌源调用 Cancel。
        _=Task.Run(async ()=>{
            try{await ServeLocal(token);}
            finally{Dispatch(()=>{
                if(ReferenceEquals(linkStop,owner))StopLink();
                owner.Dispose();
            });}
        });
    }
    async Task ServeLocal(CancellationToken ct){
        using var slots=new SemaphoreSlim(3);
        var workers=new List<Task>();
        try{
            while(!ct.IsCancellationRequested){
                await slots.WaitAsync(ct);
                workers.RemoveAll(t=>t.IsCompleted);
                var pipe=new NamedPipeServerStream(LinkName,PipeDirection.InOut,3,PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly,1024,4096);
                try{await pipe.WaitForConnectionAsync(ct);}
                catch{pipe.Dispose();throw;}
                workers.Add(LocalReply(pipe,slots,ct));
            }
        }catch(OperationCanceledException){}
        catch(Exception e){
            if(!ct.IsCancellationRequested)Dispatch(()=>{
                if(ct.IsCancellationRequested)return;
                StopLink();linkError="通道未启动。"+e.Message;
                Warn(linkError);
            });
        }finally{await Task.WhenAll(workers);}
    }
    async Task LocalReply(NamedPipeServerStream pipe,SemaphoreSlim slots,CancellationToken ct){
        Interlocked.Increment(ref linkClients);
        try{
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(4000);
            var token=deadline.Token;
            byte[] buf=new byte[512];
            int used=0;
            // 每个连接一条 UTF-8 JSON 行。限定长度与等待时间，拒绝任意文件、脚本或命令。
            while(used<buf.Length){
                int n=await pipe.ReadAsync(buf.AsMemory(used),token);
                if(n==0)return;
                int end=Array.IndexOf(buf,(byte)10,used,n);
                if(end<0){used+=n;continue;}
                var req=JsonNode.Parse(buf.AsSpan(0,end),documentOptions:new(){MaxDepth=3})?.AsObject();
                string? op=req?["op"]?.GetValue<string>();
                if(op is not ("status" or "wait"))return;
                // revision 使用字符串，兼容 JavaScript 的安全整数范围。
                Task<long>? change=null;
                lock(linkGate){
                    if(op=="wait"&&req?["revision"]?.ToString()==linkRevision.ToString())change=linkSignal.Task;
                }
                if(change!=null){
                    deadline.CancelAfter(33000);
                    try{await change.WaitAsync(TimeSpan.FromSeconds(30),token);}catch(TimeoutException){}
                }
                string line;
                lock(linkGate){
                    token.ThrowIfCancellationRequested();
                    line=JsonSerializer.Serialize(new{format="AngelDesk/20",revision=linkRevision.ToString(),status=liveStatus},WireJson);
                }
                deadline.CancelAfter(2000);
                await pipe.WriteAsync(Encoding.UTF8.GetBytes(line+"\n"),token);
                return;
            }
        }catch(Exception e) when(e is IOException or JsonException or OperationCanceledException or InvalidOperationException or ArgumentException){}
        finally{pipe.Dispose();Interlocked.Decrement(ref linkClients);slots.Release();}
    }
}
