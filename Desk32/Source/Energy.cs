// 20 · 所有性能采样都由用户发起。只查当前宿主和本窗口 WebView2 进程，
// 不建立定时采样线程。原生设置和网页快照一起交接，托盘启动时可直接使用。
using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Runtime.InteropServices;
using System.Text;
namespace AngelDesk;
sealed partial class Desk
{
    sealed record EnergySettings(bool Saver=false,bool Hold=false,int Interval=4500,bool Link=false,bool Share=false,bool Sleep=false,int Reuse=30);
    EnergySettings energy=new();
    bool DeepSleep=>energy.Sleep&&mode is Mode.Tray or Mode.Mini or Mode.Light;
    bool HoldIndex=>DeepSleep||energy.Hold&&mode!=Mode.Desk&&!manual;
    // 重型读取共享一个槽位，普通唤醒、快捷保存及用户输入不排队。
    readonly SemaphoreSlim resourceSlot=new(1,1);
    async Task<T> Scheduled<T>(Func<T> read,CancellationToken token){
        await resourceSlot.WaitAsync(token);
        try{return await Task.Run(read,token);}
        finally{resourceSlot.Release();}
    }
    bool watchersSleeping;
    void SyncSleep(){
        if(stopping||watchersSleeping==DeepSleep)return;
        watchersSleeping=DeepSleep;
        if(watchersSleeping){DropPanel();manual=false;merge.Stop();running?.Cancel();}
        StartWatches();reconcile=scan.Enabled;
        IndexWorkChanged();
    }
    void EnergyMemory(bool front){
        if(!ready||web?.CoreWebView2 is not {} core)return;
        core.MemoryUsageTargetLevel=energy.Saver||LowWork||!front?
            CoreWebView2MemoryUsageTargetLevel.Low:CoreWebView2MemoryUsageTargetLevel.Normal;
    }
    void SetEnergy(){
        ApplyIdle();
        var o=state["energy"];
        bool Flag(string name)=>bool.TryParse(o?[name]?.ToString(),out bool enabled)&&enabled;
        int interval=o?["interval"]?.ToString() switch{"8000"=>8000,"15000"=>15000,_=>4500};
        var next=new EnergySettings(Flag("saver"),Flag("hold"),interval,Flag("link"),Flag("link")&&Flag("share"),Flag("sleep"),o?["reuse"]?.ToString() switch{"0"=>0,"1"=>1,_=>30});
        if(next!=energy){
            bool policy=next.Hold!=energy.Hold;
            if(!next.Link||next.Share!=energy.Share)StopLink();
            if(energy.Reuse!=next.Reuse)DropPanel();
            energy=next;
            if(energy.Reuse==1)dispatcher.BeginInvoke(PreparePanel);
            SyncSleep();
            monitor.Interval=energy.Interval;
            if(policy)IndexWorkChanged();
            EnergyMemory(main?.ContainsFocus==true);
            StartLink();
        }
        PublishStatus();
    }
    void EnergyModeChanged(){
        SyncSleep();
        if(!stopping&&energy.Reuse==1)dispatcher.BeginInvoke(PreparePanel);
        if(energy.Hold&&!stopping)IndexWorkChanged();
        PublishStatus();
    }
    async void EnergyReport(JsonObject msg){
        int token=msg["token"]!.GetValue<int>();
        try{
            if(web?.CoreWebView2==null)return;
            var view=web;
            if(msg["retry"]?.GetValue<bool>()==true&&energy.Link&&linkStop==null){linkError="";StartLink();}
            var ids=view.CoreWebView2.Environment.GetProcessInfos().Select(x=>x.ProcessId)
                .Append(Environment.ProcessId).Distinct().ToArray();
            var memory=await Task.Run(()=>{
                long host=0,browser=0;
                int count=0;
                foreach(int id in ids){
                    try{
                        using var proc=Process.GetProcessById(id);
                        if(proc.HasExited)continue;
                        if(id==Environment.ProcessId)host=proc.PrivateMemorySize64;
                        else browser+=proc.PrivateMemorySize64;
                        count++;
                    }catch(Exception e) when(e is ArgumentException or System.ComponentModel.Win32Exception or InvalidOperationException){}
                }
                long cache=0;
                foreach(var file in new[]{Path.Combine(dir,"index.db"),TimelineFile,Path.Combine(dir,"inbox.db")}){
                    try{if(File.Exists(file))cache+=new FileInfo(file).Length;}catch(IOException){}
                }
                return new{host,browser,count,cache};
            });
            if(web!=view||stopping||!ready)return;
            PostFlow(new{type="energy",token,memory,quiet=LowWork,monitor=monitor.Enabled,
                recording=recordOptions.Enabled,apps=capture?.Apps.Count??0,watchers=watchers.Count,
                pending=waiting,busy=running!=null,total,backups,study=studyPaths.Length,
                link=linkStop!=null,linkError,clients=Volatile.Read(ref linkClients)});
        }catch(Exception e){if(!stopping)PostFlow(new{type="energy",token,error=e.GetBaseException().Message});}
    }

    [DllImport("user32.dll",EntryPoint="EnumWindows")]
    static extern bool EnergyWindows(SceneEnum callback,IntPtr data);
    // 默认只关心有可见主窗的创作软件。一个批次复用路径缓冲区，每个窗口所属进程只核对一次。
    // 只有用户明确要求包括无窗口实例时，才回到原有的进程枚举路径。
    static string[] VisibleEditors(HashSet<string> wanted){
        var found=new List<string>();
        var seen=new HashSet<uint>();
        var path=new StringBuilder(2048);
        if(wanted.Count==0)return [];
        bool ok=EnergyWindows((window,_)=>{
            if(!SceneCandidate(window))return true;
            GetWindowThreadProcessId(window,out var pid);
            if(pid==0||!seen.Add(pid))return true;
            using var process=OpenProcess(0x1000,false,pid);
            if(process.IsInvalid)return true;
            int capacity=path.Capacity;path.Clear();
            if(QueryFullProcessImageName(process,0,path,ref capacity)){
                var name=Path.GetFileName(path.ToString());
                if(wanted.Remove(name))found.Add(name);
            }
            return wanted.Count!=0;
        },IntPtr.Zero);
        if(!ok&&wanted.Count>0)throw new InvalidOperationException("未能核对创作窗口");
        return found.Order(StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
