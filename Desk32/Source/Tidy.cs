// 25 · 整理助手只读取用户勾选目标或当前页的文件属性。没有目录遍历、数据库写入或常驻监听器。
// 请求按窗口串行取消，桌面元数据在后台读取。刚发给旧窗口的结果不会被用于新窗口的重定位。
using System.Text.Json.Nodes;
namespace AngelDesk;
sealed partial class Desk
{
    CancellationTokenSource? tidyJob;
    int tidyToken;
    sealed record TidyInput(string Id,string Path,bool Dir);
    sealed record TidyResult(string Id,string Path,string Status,string Stamp="",long Mtime=0);

    // 每一级都先核对属性，不穿过链接或离线占位符。保留权限/离线/类型错误与文件缺失的区别。
    // Stamp 只用于确认前的变更检查，不表示两个文件内容相同。
    static TidyResult InspectEntry(TidyInput entry,CancellationToken ct)
    {
        string path=entry.Path;
        TidyResult Fail(string note)=>new(entry.Id,path,note);
        try{
            ct.ThrowIfCancellationRequested();
            if(!Local(path)||path.Length>4000||path!=Path.GetFullPath(path))return Fail("路径格式异常");
            var disk=new DriveInfo(path[..3]);
            if(disk.DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram)||!disk.IsReady)
                return Fail("磁盘离线或非本地盘");
            var parts=path[3..].Split('\\',StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length>64)return Fail("路径层级过深");
            string current=path[..3];
            foreach(string part in parts){
                ct.ThrowIfCancellationRequested();
                if(part.EndsWith(' ')||part.EndsWith('.'))return Fail("路径格式异常");
                current=Path.Combine(current,part);
                var attrs=File.GetAttributes(current);
                if((attrs&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)return Fail("跳过链接或离线项");
            }
            bool folder=(File.GetAttributes(path)&FileAttributes.Directory)!=0;
            if(folder!=entry.Dir)return Fail("文件与文件夹类型不符");
            FileSystemInfo info=folder?new DirectoryInfo(path):new FileInfo(path);
            info.Refresh();
            if(!info.Exists)return Fail("暂不可访问");
            long length=info is FileInfo file?file.Length:0;
            return new(entry.Id,path,"可访问",$"{length}:{info.LastWriteTimeUtc.Ticks}:{info.CreationTimeUtc.Ticks}",
                new DateTimeOffset(info.LastWriteTimeUtc).ToUnixTimeMilliseconds());
        }catch(Exception ex) when(ex is FileNotFoundException or DirectoryNotFoundException){return Fail("路径未找到");}
        catch(UnauthorizedAccessException){return Fail("权限不足");}
        catch(Exception ex) when(ex is IOException or ArgumentException or NotSupportedException){return Fail("暂不可访问");}
    }
    void TidyCommand(JsonObject msg)
    {
        if(msg["token"] is not JsonValue tok||!tok.TryGetValue<int>(out int token))return;
        string op=msg["command"]?.ToString()??"";
        if(op=="cancel"){if(tidyToken==token)tidyJob?.Cancel();return;}
        if(op is not ("inspect" or "pick"))return;
        tidyJob?.Cancel();tidyToken=token;
        var view=web;
        if(op=="pick"){
            if(picking){PostFlow(new{type="tidy",token,error="请先完成上一次选择"});return;}
            bool directory=msg["dir"]?.ToString()=="true";
            picking=true;
            dispatcher.BeginInvoke(()=>{
                try{
                    if(view!=web||!ready||stopping||token!=tidyToken)return;
                    string? path=null;
                    if(directory){
                        using var chooser=new FolderBrowserDialog{Description="选择原入口的新位置",ShowNewFolderButton=false};
                        if(chooser.ShowDialog(main)==DialogResult.OK)path=chooser.SelectedPath;
                    }else{
                        using var chooser=new OpenFileDialog{Title="选择原入口的新文件",CheckFileExists=true,Filter="所有文件 (*.*)|*.*"};
                        if(chooser.ShowDialog(main)==DialogResult.OK)path=chooser.FileName;
                    }
                    if(view==web&&ready&&!stopping)PostFlow(new{type="tidy",token,
                        rows=path==null?Array.Empty<TidyResult>():[new TidyResult("",path,"")]});
                }catch(Exception){if(view==web&&ready&&!stopping)PostFlow(new{type="tidy",token,error="无法选择目标，请手动填写"});}
                finally{picking=false;}
            });
            return;
        }
        if(msg["paths"] is not JsonArray list||list.Count is 0 or >16||list.Any(n=>n is not JsonObject)){
            PostFlow(new{type="tidy",token,error="每次核对 1 至 16 项"});return;
        }
        var inputs=list.Select(n=>new TidyInput(n!["id"]?.ToString()??"",n["path"]?.ToString()??"",
            n["dir"]?.ToString()=="true")).ToArray();
        InspectPage(token,inputs);
    }
    async void InspectPage(int token,TidyInput[] inputs)
    {
        var view=web;
        using var job=new CancellationTokenSource();
        tidyJob=job;
        bool Active()=>!stopping&&ready&&view==web&&job==tidyJob&&!job.IsCancellationRequested;
        try{
            var rows=await Scheduled(()=>inputs.Select(i=>InspectEntry(i,job.Token)).ToArray(),job.Token);
            if(Active())PostFlow(new{type="tidy",token,rows});
        }catch(OperationCanceledException){}
        catch(Exception){if(Active())PostFlow(new{type="tidy",token,error="无法核对路径，保留原入口"});}
        finally{if(job==tidyJob)tidyJob=null;}
    }
}
