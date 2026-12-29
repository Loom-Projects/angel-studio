// 30 · 仅完整主窗失焦时安排一次截止时间。没有后台输入钩子、驻留采样器或自动重开。
using System.Diagnostics;
namespace AngelDesk;
sealed partial class Desk {
    sealed record IdlePlan(int Minutes=0,Mode Target=Mode.Tray,int Budget=0);
    IdlePlan idlePlan=new();
    CancellationTokenSource? idleWait;
    void ApplyIdle(){
        var o=state["energy"];
        int Number(string name)=>int.TryParse(o?[name]?.ToString(),out var n)?n:0;
        int delay=Number("idle"),budget=Number("budget");
        var next=new IdlePlan(delay is 1 or 3 or 5 or 10 or 15 or 30?delay:0,
            o?["destination"]?.ToString() switch{"light"=>Mode.Light,"mini"=>Mode.Mini,_=>Mode.Tray},
            budget is 200 or 300 or 450 or 600?budget:0);
        if(next==idlePlan)return;
        idlePlan=next;CancelIdle();
        if(ready&&!changing&&main?.ContainsFocus==false)ArmIdle();
    }
    void CancelIdle(){
        idleWait?.Cancel();idleWait=null;
    }
    // 阈值是提前释放的提示线，不是强制内存上限。只读本实例的网页进程和宿主一次。
    static long PrivateTotal(int[] ids){
        long total=0;
        foreach(int id in ids){
            try{using var p=Process.GetProcessById(id);total+=p.PrivateMemorySize64;}
            catch(Exception e) when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){}
        }
        return total;
    }
    bool IdleAllowed()=>ready&&!stopping&&!changing&&mode==Mode.Desk&&main?.ContainsFocus==false&&
        main.Enabled&&web!=null&&launcher==null&&!InboxVisible&&options==null&&!picking&&flowJob==null&&
        mediaJob==null&&tidyJob==null&&!directBusy&&!studyBusy&&!manual;
    async void ArmIdle(){
        CancelIdle();
        if(idlePlan.Minutes==0||!ready||stopping||web==null)return;
        using var lease=new CancellationTokenSource();
        idleWait=lease;var token=lease.Token;
        try{
            int delay=idlePlan.Minutes*60000;
            if(check&&Environment.GetCommandLineArgs().Contains("--idle-only")&&idlePlan.Budget==0)delay=350;
            if(idlePlan.Budget!=0){
                // 先给 WebView 降低工作集的时间，短暂切窗不会触发取样。
                await Task.Delay(15000,token);
                if(!IdleAllowed())return;
                var ids=web.CoreWebView2.Environment.GetProcessInfos().Select(x=>x.ProcessId)
                    .Append(Environment.ProcessId).Distinct().ToArray();
                if(await Task.Run(()=>PrivateTotal(ids),token)>=idlePlan.Budget*1048576L)delay=15000;
                delay-=15000;
            }
            if(delay>0)await Task.Delay(delay,token);
            token.ThrowIfCancellationRequested();
            if(!IdleAllowed())return;
            // 不在表单、未完成选择或目录编辑中切窗。主窗口自己的保存协议仍保留最后一次快照。
            var view=web;
            var allowed=await view!.ExecuteScriptAsync("!modal.open&&!editingScan&&!document.querySelector('input:focus,textarea:focus,select:focus,[contenteditable]:focus')");
            if(allowed=="true"&&!token.IsCancellationRequested&&view==web&&IdleAllowed())Switch(idlePlan.Target,idle:true);
        }catch(OperationCanceledException){}
        catch(Exception e) when(e is InvalidOperationException or System.Runtime.InteropServices.COMException){
            // 网页正在退出时放弃此次操作，禁止根据不完整的检测结果强制收起。
        }finally{if(idleWait==lease)idleWait=null;}
    }
}
