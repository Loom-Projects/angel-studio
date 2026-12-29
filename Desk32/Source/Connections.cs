// 交接是一次明确操作。进程间只传清单路径，沿用单实例唤醒事件。
// 临时内存映射和应答事件由发起方持有，空闲时没有侦听进程、轮询或队列文件。
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
namespace AngelDesk;

static class Handoff
{
    const int Limit=8192;
    static readonly object receiving=new();
    public static string? Argument(string[] args){
        int at=Array.IndexOf(args,"--import");
        if(at<0)return null;
        if(at!=args.Length-2||args[at+1].Length>4000||!args[at+1].EndsWith(".json",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("请在 --import 后提供一个本机 JSON 清单的完整路径。");
        return args[at+1];
    }
    public static void Forward(string channel,EventWaitHandle wake,string? path){
        if(path==null){wake.Set();return;}
        // 串行提交，避免两个应用恰好同时交接时混读。应答只表示宿主接收路径，不表示用户已导入。
        using var gate=new Mutex(false,channel+".transfer");
        try{if(!gate.WaitOne(5000))throw new TimeoutException("工作站正接收其他清单。");}
        catch(AbandonedMutexException){}
        try{
            using var ack=new EventWaitHandle(false,EventResetMode.AutoReset,channel+".accepted");
            using var map=MemoryMappedFile.CreateNew(channel+".manifest",Limit);
            using var view=map.CreateViewAccessor();
            byte[] data=Encoding.Unicode.GetBytes(path);
            view.WriteArray(4,data,0,data.Length);
            view.Write(0,data.Length);
            wake.Set();
            if(!ack.WaitOne(5000))throw new TimeoutException("工作站未应答，请在设置中手动选择清单。");
        }finally{gate.ReleaseMutex();}
    }
    public static string? Receive(string channel){
        lock(receiving){
            try{
                using var ack=EventWaitHandle.OpenExisting(channel+".accepted");
                using var map=MemoryMappedFile.OpenExisting(channel+".manifest",MemoryMappedFileRights.ReadWrite);
                using var view=map.CreateViewAccessor();
                int n=view.ReadInt32(0);
                if(n<=0||n>Limit-4||n%2!=0)return null;
                byte[] data=new byte[n];
                view.ReadArray(4,data,0,n);view.Write(0,0);
                ack.Set();return Encoding.Unicode.GetString(data);
            }catch(Exception e) when(e is WaitHandleCannotBeOpenedException or IOException or UnauthorizedAccessException or ArgumentException){
                return null; // 通常是普通双击唤醒，发送方没有创建临时对象。
            }
        }
    }
}

sealed partial class Desk
{
    // 只解析路径与文字。工作流步骤、命令行、启动参数、书房健康状态等不属于该格式。
    sealed record CxDocument(string Format,string? Source,string? Project,string[]? Files,string[]? Assets,string? Note);
    sealed record CxRow(string Kind,string Path,IndexedFile? Item,string Issue);
    sealed record CxDraft(string Token,string File,string Source,string Project,string Note,List<CxRow> Rows);
    readonly Queue<string> cxQueue=new();
    CxDraft? cxPending;
    bool cxReading;
    const int CxBytes=512*1024;
    static readonly JsonSerializerOptions CxFormat=new(){
        PropertyNamingPolicy=JsonNamingPolicy.CamelCase,WriteIndented=true,MaxDepth=4,
        UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,AllowDuplicateProperties=false,
        Encoder=System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All)
    };
    static CxDocument CxParse(string text){
        var d=JsonSerializer.Deserialize<CxDocument>(text,CxFormat);
        if(d?.Format!="AngelDesk/1")throw new InvalidDataException("清单格式应为 AngelDesk/1。");
        if((d.Files?.Length??0)+(d.Assets?.Length??0)>256||d.Note?.Length>4000||d.Project?.Length>100||d.Source?.Length>80)
            throw new InvalidDataException("单份清单最多 256 条路径、4000 字交接笔记。");
        if(!(d.Files?.Length>0||d.Assets?.Length>0)&&string.IsNullOrWhiteSpace(d.Note))
            throw new InvalidDataException("清单中没有工程、素材或笔记。");
        return d;
    }
    static string CxPath(string? input){
        string path=input?.Replace('/','\\')??"";
        if(!Local(path)||path.Length>4000||path.IndexOfAny(['<','>','|'])>=0||path.Any(char.IsControl)
            ||path[3..].Split('\\').Any(x=>x.Length==0||x.EndsWith('.')||x.EndsWith(' ')))
            throw new InvalidDataException("需要本机完整文件路径");
        return Path.GetFullPath(path);
    }
    // 只读取清单一次，缓存驱动器判断。绝不递归目录、打开工程内容或触发书房重新分析。
    static CxDraft CxRead(string file){
        var drives=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
        string DiskPath(string? raw){
            string path=CxPath(raw),drive=path[..3];
            if(!drives.TryGetValue(drive,out var local))
                drives[drive]=local=new DriveInfo(drive).DriveType is DriveType.Fixed or DriveType.Removable or DriveType.Ram;
            if(!local)throw new InvalidDataException("磁盘离线或不属于本机");
            return path;
        }
        file=DiskPath(file);
        if(!file.EndsWith(".json",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("请选择 JSON 清单。");
        using var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length>CxBytes)throw new InvalidDataException("清单不能超过 512 KiB，请分批交接。");
        using var reader=new StreamReader(stream,new UTF8Encoding(false,true));
        var d=CxParse(reader.ReadToEnd());
        List<CxRow> rows=[];
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var (role,paths) in new[]{("files",d.Files),("assets",d.Assets)})
            foreach(string? raw in paths??[]){
                try{
                    string path=DiskPath(raw);
                    if(!seen.Add(path))continue;
                    var ext=Path.GetExtension(path).ToLowerInvariant();
                    if(!Readable(path)&&!openTypes.Contains(ext)&&ext is not (".rpp" or ".godot" or ".mid" or ".midi" or ".aac" or ".aif" or ".aiff" or ".m4a" or ".ttf" or ".otf" or ".tif" or ".tiff" or ".exr" or ".kra" or ".aseprite" or ".logicx"))
                        throw new InvalidDataException("不支持此文件类型");
                    var info=new FileInfo(path);
                    if(!info.Exists)throw new InvalidDataException("未找到文件");
                    var item=IndexRules.Describe(info);
                    rows.Add(new(role,path,item,item.backup?"备份不作为交接入口":""));
                }catch(Exception e) when(e is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException){
                    rows.Add(new(role,raw??"",null,e is InvalidDataException?e.Message:"无法读取文件属性"));
                }
            }
        return new(Guid.NewGuid().ToString("N"),file,d.Source??"",d.Project??"",d.Note?.Trim()??"",rows);
    }
    // 只保留待确认的第一份预览。其他来源排队的是短路径，防止连续调用把整批清单留在内存里。
    public void QueueHandoff(string? path){
        if(path==null)return;
        if(cxQueue.Count>=8){Warn("交接队列已满，请稍后手动选择清单。");return;}
        cxQueue.Enqueue(path);CxOffer();
    }
    void CxOffer(){
        if(cxQueue.Count>0)PostFlow(new{type="cxWake"});
    }
    async void CxReadNext(){
        if(cxReading||cxQueue.Count==0||stopping)return;
        cxReading=true;
        try{
            var file=cxQueue.Peek();
            cxPending??=await Task.Run(()=>CxRead(file));
            PostFlow(new{type="cxPreview",draft=cxPending});
        }catch(Exception e){
            cxQueue.Dequeue();Warn("交接预览失败。"+e.Message);CxOffer();
        }finally{cxReading=false;}
    }
    void CxFinish(JsonObject msg,bool confirmed){
        if(cxPending==null||msg["token"]?.ToString()!=cxPending.Token)return;
        var draft=cxPending;
        cxQueue.Dequeue();cxPending=null;
        try{
            if(!confirmed)return;
            // 网页先发送正常的索引关联快照。这里只取预览时已核对的文字与路径，不能传入任意执行动作。
            Store();
            string project=msg["project"]?.ToString()??"";
            if(!new ProjectMatcher(state).Titles.ContainsKey(project))throw new InvalidDataException("请重新选择企划。");
            bool takeNote=msg["note"]?.GetValue<bool>()==true&&draft.Note!="";
            if(takeNote){
                string path=msg["file"]?.ToString()??"";
                var file=draft.Rows.Find(r=>r.Path==path&&r.Kind=="files"&&r.Issue=="")?.Item;
                var link=new CreativeLink(file?.path??"",project,file?.name??"","本地交接 · "+(draft.Source!=""?draft.Source:"JSON"));
                inbox.Save(new(draft.Token,DateTimeOffset.Now.ToUnixTimeMilliseconds(),"备忘",draft.Note,link,""),false);
            }
            PostFlow(new{type="cxDone",note=takeNote,failedWrite});
        }catch(Exception e){Warn("请核对关联，笔记未写入。"+e.Message);}
        finally{CxOffer();}
    }

    static byte[] CxEncode(JsonObject msg){
        var data=new CxDocument("AngelDesk/1","彼岸工作站",msg["project"]?.ToString(),
            msg["files"]?.Deserialize<string[]>(),msg["assets"]?.Deserialize<string[]>(),msg["note"]?.ToString());
        string text=JsonSerializer.Serialize(data,CxFormat);
        // 导出的清单应可原样导入；保存前就拒绝超大批次，避免产生残缺清单。
        CxParse(text);
        byte[] bytes=Encoding.UTF8.GetBytes(text);
        if(bytes.Length>CxBytes)throw new InvalidDataException("清单超过 512 KiB，请减少路径数量。");
        return bytes;
    }
    static void CxWrite(string path,byte[] data){
        path=CxPath(path);
        if(!path.EndsWith(".json",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("请使用 .json 文件名。");
        // 不覆盖已有清单或工程设置文件，即使用户在保存对话框选中了同名 JSON。
        using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        stream.Write(data);
    }
    void CxDialog(JsonObject msg,bool save){
        if(picking||check)return;
        picking=true;
        dispatcher.BeginInvoke(()=>{
            try{
                if(!ready||main==null||stopping)return;
                const string filter="交接清单 (*.json)|*.json";
                if(save){
                    var data=CxEncode(msg);
                    using var picker=new SaveFileDialog{Title="交接清单 · 请使用新的文件名",Filter=filter,DefaultExt="json",
                        OverwritePrompt=false,FileName=$"AngelDesk-{DateTime.Now:yyyyMMdd-HHmmss}.json"};
                    if(picker.ShowDialog(main)!=DialogResult.OK)return;
                    CxWrite(picker.FileName,data);PostFlow(new{type="cxSaved"});
                }else{
                    using var picker=new OpenFileDialog{Title="预览来自其他软件的工程和素材",Filter=filter,CheckFileExists=true};
                    if(picker.ShowDialog(main)==DialogResult.OK){
                        // 主动关闭设置层再通知下一份预览，实际读取路径仅由原生选择器或命令行提供。
                        PostFlow(new{type="cxPicked"});QueueHandoff(picker.FileName);
                    }
                }
            }catch(Exception e){Warn("交接未完成。"+e.Message);}
            finally{picking=false;}
        });
    }
    void ConnectionsCommand(JsonObject msg){
        switch(msg["command"]?.ToString()){
            case "browse":CxDialog(msg,false);break;
            case "next":CxReadNext();break;
            case "apply":CxFinish(msg,true);break;
            case "cancel":CxFinish(msg,false);break;
            case "export":CxDialog(msg,true);break;
        }
    }
}
