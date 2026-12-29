// 一次创作结束时才匹配工程。只查已有索引、工作站选过的路径和本次收到的文件通知。
// 不读取工程内容，也不将原始窗口标题写入记录。模糊、同名的结果一律交给用户确认。
using System.Text.RegularExpressions;
namespace AngelDesk;
sealed partial class Desk
{
    sealed record RecordedItem(string Kind,string Name,string Path,bool On,string Evidence);
    // 旧记录无前台采样时为 null，不能把软件运行时长冒充为前台使用时长。
    sealed record SessionSpan(string App,string Path,string Project,long Start,long End);
    sealed record SavedSession(string Id,string Name,long Started,long Updated,string Origin,RecordedItem[] Steps,SessionSpan[]? Spans=null);
    sealed record WindowSample(string App,string Title);
    static long NowMs()=>DateTimeOffset.Now.ToUnixTimeMilliseconds();
    sealed record TimedSample(WindowSample Sample,long Start,long End);
    sealed class CreativeTake
    {
        public long Started=NowMs();
        public WindowSample? Latest;
        public readonly List<TimedSample> Segments=[];
        // 变动频繁的标题可能逐秒包含播放位置。只让最近一批时段持有这些字符串，
        // 久远且未识别的区段仍保留应用和起止时间。避免整日创作让标题缓存线性膨胀。
        int expired;
        void CompactTitles(){
            if(Segments.Count-expired<384)return;
            int write=expired,stop=Segments.Count-192;
            for(int read=expired;read<stop;read++){
                var part=Segments[read];
                var sample=Titles.FirstOrDefault(t=>t==part.Sample)??new WindowSample(part.Sample.App,"");
                if(write>0&&Segments[write-1].Sample==sample&&Segments[write-1].End==part.Start)
                    Segments[write-1]=Segments[write-1] with{End=part.End};
                else Segments[write++]=part with{Sample=sample};
            }
            if(write<stop)Segments.RemoveRange(write,stop-write);
            expired=write;
        }
        WindowSample? active;
        long entered;
        // 每个时刻至多有一个前台应用。离开即截断，等待下一次真实前台事件后再开始。
        // 仅保留内存中的标题样本，磁盘上只写已解析的路径、企划 ID 和时段。
        public void Focus(WindowSample sample,long start){
            Latest=sample;
            if(sample==active)return;
            Blur(start);
            entered=Math.Max(Started,Math.Max(start,Segments.LastOrDefault()?.End??0));
            active=sample;
        }
        public void Blur(long end){
            if(active!=null&&end>entered){
                var last=Segments.LastOrDefault();
                if(last!=null&&last.Sample==active&&last.End==entered)Segments[^1]=last with{End=end};
                else {Segments.Add(new(active,entered,end));CompactTitles();}
            }
            active=null;
        }
        public readonly List<string> Apps=[];
        public readonly List<WindowSample> Titles=[];
        public readonly List<string> Opened=[];
        public readonly HashSet<string> Changed=new(StringComparer.OrdinalIgnoreCase);
        public string Origin="";
        public void Observe(string exe,string title,long? start=null){
            Focus(new(exe,title),start??NowMs());
            if(!Apps.Contains(exe,StringComparer.OrdinalIgnoreCase))Apps.Add(exe);
            if(title.Length==0)return;
            var sample=new WindowSample(exe,title);
            if(Titles.LastOrDefault()==sample)return;
            Titles.Remove(sample);Titles.Add(sample);
            if(Titles.Count>48)Titles.RemoveAt(0);
        }
    }
    static readonly Dictionary<string,string> SessionTypes=new(){
        ["reaper"]="rpp",["ableton live"]="als",["cubase"]="cpr",["nuendo"]="npr",["fl64"]="flp",["fl"]="flp",
        ["studio one"]="song",["bitwig"]="bwproject",["protools"]="ptx",["photoshop"]="psd psb",["illustrator"]="ai",
        ["indesign"]="indd",["clipstudiopaint"]="clip",["affinity"]="af afdesign afphoto",["photo"]="af afphoto",
        ["designer"]="af afdesign",["blender"]="blend",["godot"]="godot"
    };
    static bool Compatible(string exe,string path){
        string app=Path.GetFileNameWithoutExtension(exe).ToLowerInvariant();
        string ext=Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
        if(ext.Length==0)return false;
        foreach(var (name,types) in SessionTypes)
            if(app==name||name.Length>3&&app.StartsWith(name,StringComparison.Ordinal))
                return (" "+types+" ").Contains(" "+ext+" ",StringComparison.Ordinal);
        return true; // 自定义软件仍需满足路径或完整标题片段匹配。
    }
    static bool ProjectPath(string path)=>Local(path)&&
        Path.GetExtension(path).ToLowerInvariant() is ".rpp" or ".als" or ".flp" or ".song" or ".cpr" or ".npr" or ".bwproject" or
        ".ptx" or ".godot" or ".blend" or ".psd" or ".psb" or ".clip" or ".ai" or ".af" or ".afphoto" or ".afdesign" or ".indd";
    static string ProjectName(string path)=>Path.GetFileName(path).Equals("project.godot",StringComparison.OrdinalIgnoreCase)
        ?Path.GetFileName(Path.GetDirectoryName(path))??"Godot":Path.GetFileNameWithoutExtension(path);
    // 常见宿主会在标题附加修改星号、版本、缩放率或工程格式。按分段完整比对，避免曲名 A 命中 AA。
    static readonly Regex titleParts=new(@"\s+[-–—|•]\s+|\s+@\s+|\s+\[|\s+\(",RegexOptions.CultureInvariant);
    // 少数软件直接在标题中显示未收录的完整路径。只接受确实存在的本机工程，
    // 不保存其余标题文本，禁止将推测到的文件名拼到任意目录尝试打开。
    static readonly Regex shownPath=new(@"[A-Za-z]:\\[^<>""|:*?\r\n]*?\.(?:rpp|als|flp|song|cpr|npr|bwproject|ptx|godot|blend|psd|psb|clip|ai|af|afphoto|afdesign|indd)(?=$|[\s\]\)*""'])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static int Evidence(string caption,string path,HashSet<string> pieces){
        string file=Path.GetFileName(path);
        if(caption.Contains(path,StringComparison.OrdinalIgnoreCase)&&shownPath.Matches(caption).Any(m=>m.Value.Equals(path,StringComparison.OrdinalIgnoreCase)))return 4;
        if(pieces.Contains(file)&&!file.Equals("project.godot",StringComparison.OrdinalIgnoreCase))return 3;
        var name=ProjectName(path);
        if(name.Length>0&&pieces.Contains(name))return 2;
        return 0;
    }
    static SavedSession ResolveCapture(CreativeTake take,IEnumerable<string> known,long finished,Func<string,string>? projectFor=null){
        var comparer=StringComparer.OrdinalIgnoreCase;
        // 先汇总最多 48 个窗口标题中真实出现过的名称。已知路径只走一遍，
        // 将命中的少量候选留给后续证据评分，避免每个标题都与整份工程库做笛卡尔积。
        var samples=take.Titles.AsEnumerable().Reverse().Select(sample=>{
            string text=sample.Title.Trim(' ','*','●');
            var pieces=titleParts.Split(text).Select(v=>v.Trim(' ','*','[',']','(',')','●'))
                .Append(text).ToHashSet(comparer);
            return (sample,text,pieces);
        }).ToArray();
        var paths=new HashSet<string>(take.Opened,comparer);
        if(samples.Length>0){
            var names=samples.SelectMany(x=>x.pieces).ToHashSet(comparer);
            var explicitPaths=samples.SelectMany(x=>shownPath.Matches(x.text).Select(m=>m.Value)).ToHashSet(comparer);
            // 完整路径与同名文件都要保留。后续仍按宿主兼容性、标题和保存证据区分，不直接选中同名工程。
            foreach(string path in known)
                if((explicitPaths.Contains(path)||names.Contains(Path.GetFileName(path))||names.Contains(ProjectName(path)))&&ProjectPath(path))
                    paths.Add(path);
            foreach(string path in take.Changed)if(ProjectPath(path)&&!IndexRules.BackupName(path))paths.Add(path);
            foreach(string path in explicitPaths)
                if(!paths.Contains(path)&&ProjectPath(path)&&!IndexRules.BackupName(path)&&File.Exists(path))paths.Add(path);
        }
        var files=new Dictionary<string,RecordedItem>(comparer);
        var resolved=new Dictionary<WindowSample,string>();
        void Include(string path,bool selected,string evidence){
            if(files.TryGetValue(path,out var old)&&old.On)return;
            files[path]=new("file",ProjectName(path),path,selected,evidence);
        }
        foreach(var path in take.Opened)Include(path,true,"工作站发起打开");
        foreach(var (sample,text,pieces) in samples){
            var hits=new List<string>();int best=0;
            foreach(string path in paths){
                int score=Evidence(text,path,pieces);
                if(score<=0||score<best||!Compatible(sample.App,path))continue;
                if(score>best){best=score;hits.Clear();}
                hits.Add(path);
            }
            if(hits.Count==1)resolved[sample]=hits[0];
            else if(hits.Count>1)resolved[sample]="";
            foreach(string path in hits.OrderByDescending(take.Changed.Contains).Take(6)){
                bool direct=best==4&&hits.Count==1;
                bool saved=take.Changed.Contains(path);
                Include(path,direct||saved&&hits.Count==1,direct?"标题含完整路径":hits.Count>1?"同名候选 · 请核对":saved?"标题与保存路径匹配":"标题候选 · 请核对");
            }
        }
        var items=files.Values.OrderByDescending(x=>x.On).Take(24).ToList();
        // 不默认同时恢复多个 RPP。只观察到软件时仍可选择单独打开它。
        bool rpp=false;
        for(int i=0;i<items.Count;i++){
            if(!items[i].On||!items[i].Path.EndsWith(".rpp",StringComparison.OrdinalIgnoreCase))continue;
            if(rpp)items[i]=items[i] with{On=false};
            rpp=true;
        }
        foreach(var app in take.Apps)
            items.Add(new("app",Path.GetFileNameWithoutExtension(app),app,false,"使用过的软件"));
        string label=items.FirstOrDefault(i=>i.On)?.Name??Path.GetFileNameWithoutExtension(take.Apps[0]);
        // 启动请求只说明曾尝试打开，不等于这段时间一直在编辑该工程。按前台标题
        // 分段归属，无法可靠区分时仍计软件时间，工程与企划留空供用户校正。
        var spans=new List<SessionSpan>();
        var projects=new Dictionary<string,string>(comparer);
        foreach(var part in take.Segments){
            string path=resolved.GetValueOrDefault(part.Sample,"");
            if(!projects.TryGetValue(path,out string? project))
                projects[path]=project=path==""?"":projectFor?.Invoke(path)??"";
            var previous=spans.LastOrDefault();
            if(previous!=null&&previous.App==part.Sample.App&&previous.Path==path&&previous.End==part.Start)
                spans[^1]=previous with{End=part.End};
            else spans.Add(new(part.Sample.App,path,project,part.Start,part.End));
        }
        return new("auto-"+Guid.NewGuid().ToString("N"),label,take.Started,finished,take.Origin,items.ToArray(),spans.ToArray());
    }
}
