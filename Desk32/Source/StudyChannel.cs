// 书房与工作站共用的本机协议。请求按完整路径寻址，书房是唯一写入方，工作站仅读取小型快照。
// 不把摘要写回 RPP，不读取隐私模式清除前的 .prev，也不在进程间传递命令行或脚本。
#nullable disable
using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using System.Text;
using System.Security.Cryptography;
namespace AngelLink;

internal record DeskRequest(string Action,string File="",string Value="",string Expected="");
internal record DeskReply(bool Ok,string Message);
internal record Mark(string Title,string Note,string Date);
internal record Health(DateTime Stamp,long Bytes,DateTime Checked,bool Ok,int Missing,int Problems,int External,
    int Remote,int Attachments,string Error,string Short="");
internal static class StudyChannel
{
    internal static readonly string[] Stages=["未分类","草稿","制作中","待修改","待交付","已完成","归档"];
    internal static string Name(string root){
        string path=Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)).ToUpperInvariant();
        return "AngelStudyDesk25-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)))[..20];
    }
    internal static string ProjectList(string root)=>Path.Combine(root,"Library","projects.json");
    internal static string History(string root)=>Path.Combine(root,"Profile","AngelData","recent.tsv");
    internal static string Reports(string root)=>Path.Combine(root,"Library","study-health.json");
    internal static string Normalize(string path)=>Path.GetFullPath(path);
    internal static bool IsRpp(string path){
        if(string.IsNullOrEmpty(path)||path.Length<7||!char.IsAsciiLetter(path[0])||path[1]!=':'||
            path[2] is not ('\\' or '/')||path.IndexOf(':',2)>=0||path.IndexOfAny(['\r','\n','\0'])>=0)return false;
        return path.EndsWith(".rpp",StringComparison.OrdinalIgnoreCase);
    }
    internal static string Read(string file,string fallback){
        try{
            using var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            using var input=new StreamReader(stream);
            return input.ReadToEnd();
        }catch(Exception ex) when(ex is FileNotFoundException or DirectoryNotFoundException){return fallback;}
    }
    internal static Dictionary<string,Mark> Marks(string root){
        var marks=new Dictionary<string,Mark>(StringComparer.OrdinalIgnoreCase);
        foreach(string line in Read(History(root),"").Split('\n')){
            var parts=line.TrimEnd('\r').Split('|');
            if(parts.Length!=6)continue;
            string file=Uri.UnescapeDataString(parts[0]);
            if(!IsRpp(file))continue;
            // recent.tsv 按最近使用排序。摘要为空就清空显示，不能从备份或项目备注推测书签。
            var title=Uri.UnescapeDataString(parts[3]);
            marks.TryAdd(Normalize(file),new(title,title.Length==0?"":Uri.UnescapeDataString(parts[4]),Uri.UnescapeDataString(parts[5])));
        }
        return marks;
    }
    internal static Dictionary<string,Health> ReadHealth(string root)=>
        new(JsonSerializer.Deserialize<Dictionary<string,Health>>(Read(Reports(root),"{}"))??new(),StringComparer.OrdinalIgnoreCase);

    // 单次连接只允许一问一答，连接建立后绝不重发，防止迟到的响应造成重复启动。
    internal static NamedPipeServerStream Listen(string root)=>new(Name(root),PipeDirection.InOut,1,
        PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
    internal static async Task<T> Receive<T>(Stream pipe,CancellationToken cancel){
        byte[] size=new byte[4];
        await pipe.ReadExactlyAsync(size,cancel).ConfigureAwait(false);
        int length=BitConverter.ToInt32(size);
        if(length is <=0 or >262144)throw new InvalidDataException("书房消息长度异常");
        byte[] bytes=new byte[length];
        await pipe.ReadExactlyAsync(bytes,cancel).ConfigureAwait(false);
        return JsonSerializer.Deserialize<T>(bytes)??throw new InvalidDataException("书房消息为空");
    }
    internal static async Task Send<T>(Stream pipe,T packet,CancellationToken cancel){
        var bytes=JsonSerializer.SerializeToUtf8Bytes(packet);
        await pipe.WriteAsync(BitConverter.GetBytes(bytes.Length),cancel).ConfigureAwait(false);
        await pipe.WriteAsync(bytes,cancel).ConfigureAwait(false);
        await pipe.FlushAsync(cancel).ConfigureAwait(false);
    }
}
