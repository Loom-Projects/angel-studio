// 20 · 中转预览与内容核对。所有工作只由显式点击触发。每次仅一个后台任务，
// 窗口隐藏或用户取消时释放只读流。结果仅发给原视图，不写缓存和历史。
using System.Buffers.Binary;
using System.Drawing.Imaging;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace AngelDesk;
sealed partial class Desk
{
    CancellationTokenSource? mediaJob;
    const int MediaUnit=1024*1024, MediaBlock=64*1024;
    static FileStream MediaOpen(string path){
        if(!Local(path)||path.Length>4000||new DriveInfo(path[..3]).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram))
            throw new InvalidDataException("仅支持本机磁盘上的文件");
        if((File.GetAttributes(path)&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)
            throw new InvalidDataException("不读取目录或链接文件");
        return new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,4096,FileOptions.SequentialScan);
    }
    // 分组先看长度，再同步读取每个候选组的同一块。上一块不一致的分组绝不重新合并。
    // 每个字节最多读取一次，每个文件保留 64 KiB，不靠摘要或文件名推断相同。
    static int[][] MediaEqual(string[] paths,CancellationToken stop){
        if(paths.Length is <2 or >16)throw new InvalidDataException("一次请选择 2 至 16 个文件");
        var files=new List<FileStream>();
        try{
            long bytes=0;
            foreach(var path in paths){
                stop.ThrowIfCancellationRequested();
                var f=MediaOpen(path);files.Add(f);
                if(f.Length>512L*MediaUnit-bytes)throw new InvalidDataException("本批文件总体积超过 512 MiB，请分批核对");
                bytes+=f.Length;
            }
            if(files.Select(f=>f.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=files.Count)
                throw new InvalidDataException("请勿重复选择同一路径");
            var buffers=files.Select(_=>new byte[MediaBlock]).ToArray();
            var result=new List<int[]>();
            foreach(var size in Enumerable.Range(0,files.Count).GroupBy(i=>files[i].Length)){
                var groups=new List<List<int>>{size.ToList()};
                for(long at=0;at<size.Key&&groups.Count!=0;at+=MediaBlock){
                    int n=(int)Math.Min(MediaBlock,size.Key-at);
                    var next=new List<List<int>>();
                    foreach(var group in groups){
                        if(group.Count<2)continue;
                        var parts=new List<List<int>>();
                        foreach(int i in group){
                            stop.ThrowIfCancellationRequested();
                            files[i].ReadExactly(buffers[i],0,n);
                            var same=parts.Find(p=>buffers[i].AsSpan(0,n).SequenceEqual(buffers[p[0]].AsSpan(0,n)));
                            if(same==null)parts.Add([i]);else same.Add(i);
                        }
                        next.AddRange(parts.Where(p=>p.Count>1));
                    }
                    groups=next;
                }
                result.AddRange(groups.Where(g=>g.Count>1).Select(g=>g.ToArray()));
            }
            return result.ToArray();
        }finally{foreach(var f in files)f.Dispose();}
    }
    // 仅支持常规 RIFF PCM16。跳过额外区块时核对边界和偶数字节对齐，限制区块数。
    static int[] MediaWave(Stream f,CancellationToken stop){
        if(f.Length>64L*MediaUnit)throw new InvalidDataException("波形预览上限为 64 MiB");
        using var r=new BinaryReader(f,System.Text.Encoding.ASCII,true);
        if(r.ReadUInt32()!=0x46464952||r.ReadUInt32()!=f.Length-8||r.ReadUInt32()!=0x45564157)throw new InvalidDataException("需要标准 RIFF WAV");
        int channels=0;
        for(int chunks=0;chunks<128&&f.Position+8<=f.Length;chunks++){
            stop.ThrowIfCancellationRequested();
            uint id=r.ReadUInt32(),n=r.ReadUInt32();
            if(n>f.Length-f.Position)break;
            long next=f.Position+n+(n&1);
            if(id==0x20746d66&&n>=16){
                int pcm=r.ReadUInt16();channels=r.ReadUInt16();f.Position+=8;
                if(pcm!=1||channels is <1 or >2||r.ReadUInt16()!=channels*2||r.ReadUInt16()!=16)break;
            }
            if(id==0x61746164&&n!=0&&channels>0&&n%(channels*2)==0){
                var peaks=new int[Math.Min(360,(int)n/(2*channels))];
                var block=new byte[MediaBlock];
                for(int offset=0;offset<n;offset+=MediaBlock){
                    stop.ThrowIfCancellationRequested();
                    int read=Math.Min(block.Length,(int)n-offset);
                    f.ReadExactly(block,0,read);
                    for(int i=0;i<read;i+=channels*2){
                        int k=(int)((long)(offset+i)*peaks.Length/n);
                        for(int c=0;c<channels;c++)
                            peaks[k]=Math.Max(peaks[k],Math.Abs((int)BinaryPrimitives.ReadInt16LittleEndian(block.AsSpan(i+c*2,2))));
                    }
                }
                return peaks;
            }
            f.Position=next;
        }
        throw new InvalidDataException("仅支持单声道或双声道 16 位 PCM WAV");
    }
    // 仅解码静态 8 位 PNG。先检查 IHDR 长宽、像素和位深；只给解码器图像必要区块，
    // 不展开附带的压缩元数据，不解码原始设计文件。输出固定上限 420×240。
    static string MediaPng(Stream f,CancellationToken stop){
        if(f.Length>8L*MediaUnit)throw new InvalidDataException("PNG 预览上限为 8 MiB");
        Span<byte> header=stackalloc byte[33];f.ReadExactly(header);
        if(!header[..8].SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})||
            BinaryPrimitives.ReadInt32BigEndian(header[8..])!=13||!header[12..16].SequenceEqual("IHDR"u8))throw new InvalidDataException("PNG 文件头无效");
        int w=BinaryPrimitives.ReadInt32BigEndian(header[16..]),h=BinaryPrimitives.ReadInt32BigEndian(header[20..]);
        if(w is <1 or >4096||h is <1 or >4096||w*h>4_194_304||header[24]!=8||header[28]!=0)
            throw new InvalidDataException("仅支持 8 位非交错 PNG，单边 ≤4096，最多 419 万像素");
        using var input=new MemoryStream((int)f.Length);
        input.Write(header);
        var part=new byte[MediaBlock];Span<byte> chunk=stackalloc byte[8];
        bool done=false;
        for(int k=0;k<1024&&!done;k++){
            f.ReadExactly(chunk);
            int n=BinaryPrimitives.ReadInt32BigEndian(chunk);
            if(n<0||n>f.Length-f.Position-4)break;
            uint type=BinaryPrimitives.ReadUInt32BigEndian(chunk[4..]);
            if(type==0x6163544c)throw new InvalidDataException("不预览动画文件");
            done=type==0x49454e44;
            if(!done&&type is not (0x504c5445 or 0x49444154 or 0x74524e53)){f.Position+=n+4;continue;}
            input.Write(chunk);
            for(int left=n+4;left>0;){
                stop.ThrowIfCancellationRequested();
                int m=Math.Min(left,part.Length);f.ReadExactly(part,0,m);input.Write(part,0,m);left-=m;
            }
        }
        if(!done)throw new InvalidDataException("PNG 数据不完整或区块过多");
        input.Position=0;stop.ThrowIfCancellationRequested();
        using var src=Image.FromStream(input,false,true);
        double scale=Math.Min(1d,Math.Min(420d/w,240d/h));
        using var thumb=new Bitmap(Math.Max(1,(int)(w*scale)),Math.Max(1,(int)(h*scale)));
        using(var g=Graphics.FromImage(thumb))g.DrawImage(src,new Rectangle(0,0,thumb.Width,thumb.Height));
        using var output=new MemoryStream();thumb.Save(output,ImageFormat.Png);
        return Convert.ToBase64String(output.GetBuffer(),0,(int)output.Length);
    }
    static object MediaInspect(string[] paths,bool compare,CancellationToken stop){
        if(compare)return new{groups=MediaEqual(paths,stop)};
        if(paths.Length!=1)throw new InvalidDataException("请只选一份文件预览");
        var ext=Path.GetExtension(paths[0]).ToLowerInvariant();
        if(ext is not (".png" or ".wav"))throw new InvalidDataException("当前只预览 PNG 图片和 PCM16 WAV 波形");
        using var f=MediaOpen(paths[0]);
        if(ext==".wav")return new{peaks=MediaWave(f,stop)};
        return new{image=MediaPng(f,stop)};
    }
    async void MediaCommand(JsonObject msg){
        string id=msg["token"]?.ToString()??"";
        if(msg["command"]?.ToString()=="cancel"){mediaJob?.Cancel();return;}
        if(mediaJob!=null){PostFlow(new{type="materialMedia",token=id,error="上一项尚未结束，请稍后重试"});return;}
        var view=web;
        using var task=new CancellationTokenSource();mediaJob=task;
        try{
            string[] paths=msg["paths"]?.Deserialize<string[]>()??[];
            bool compare=msg["command"]?.ToString()=="compare";
            var data=await Scheduled(()=>MediaInspect(paths,compare,task.Token),task.Token);
            if(!task.IsCancellationRequested&&!stopping&&ready&&view==web)PostFlow(new{type="materialMedia",token=id,data});
        }catch(OperationCanceledException){}
        catch(Exception e){
            string error=e is InvalidDataException?e.Message:"文件无法读取或格式无效，请检查路径、大小和占用状态";
            if(!stopping&&ready&&view==web)PostFlow(new{type="materialMedia",token=id,error});
        }finally{mediaJob=null;}
    }
}
