// 指令只解释约定前缀，始终在用户按 Enter 或点击后分派。别名只扩展一次，不能运行脚本或命令行。
// 面板隐藏时释放匹配结果、输入、拼音首字母和历史，不在空控件里保留上一轮查询。
using System.Text;
using System.Text.Json;

namespace AngelDesk;

sealed class CommandSearch
{
    List<Hit> data;
    Func<List<Hit>>? indexed,includingCopies;
    readonly Dictionary<string,int> rank;
    readonly HashSet<string> muted;
    readonly Dictionary<string,string> aliases;
    internal static IEnumerable<(string Id,string Title,string Hint)> DirectCommands()=>actions;
    static readonly (string Id,string Title,string Hint)[] actions=[
        ("light","轻量工作台","原生待办、最近访问和常用操作"),
        ("navigator","创作导航","按企划或空间查找资源、待办和恢复入口"),
        ("triage","待整理","查看未归属、缺分类标签和待处理的记录"),
        ("rooms","工作空间","打开工作空间与全部任务"),
        ("jumps","智能入口","查找和固定跨企划入口"),
        ("resources","资源库","按分类和标签查找入口"),
        ("resume","继续","选择上次创作需要恢复的内容"),
        ("note","灵感","打开快速记录窗口，可在指令后输入内容"),
        ("inbox","收件箱","查看和整理创作收件箱"),
        ("timeline","时间轴","回顾创作记录"),
        ("finish","结束","结束并保存这次创作，不会关闭软件"),
        ("quiet","低占用","暂停动效和自动索引"),
        ("release","结束低占用","释放手动设置的低占用，自动检测仍生效"),
        ("flows","工作流","查看组合与创作上下文"),
        ("tasks","待办","查看未完成待办，输入 + 内容 可直接新增"),
        ("direct","直达","配置全局直达快捷键和打开方式"),
        ("settings","设置","自定义快捷键、别名及创作性能")
    ];
    int Rank(Hit item)=>rank.TryGetValue(item.id,out int r)?-100+r:item.rank;
    public CommandSearch(List<Hit> items,string aliasText,string[] recent,Func<List<Hit>> loadIndex,Func<List<Hit>>? withCopies=null,IEnumerable<string>? ignore=null){
        muted=ignore?.ToHashSet()??[];
        includingCopies=withCopies;
        indexed=loadIndex;
        ReadAliases(aliasText,out aliases,out _);
        rank=recent.Take(24).Distinct().Select((id,i)=>(id,i)).ToDictionary(t=>t.id,t=>t.i);
        // 最近项目按稳定 ID 排序，不记录输入内容。备份仍不出现在默认列表中。
        data=items.Concat(actions.Select((a,i)=>new Hit("/"+a.Title,"指令","",a.Hint,false,"@cmd/"+a.Id,10+i)))
            .OrderBy(Rank).ToList();
    }
    public static bool ReadAliases(string text,out Dictionary<string,string> map,out string error){
        map=new(StringComparer.OrdinalIgnoreCase);error="";
        foreach(string line in text.Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)){
            int sep=line.IndexOf('=');
            if(sep<=0||sep==line.Length-1){error="请按「简称=查询」填写，每行一条。";return false;}
            string key=line[..sep].Trim(),value=line[(sep+1)..].Trim();
            if(key.Any(char.IsWhiteSpace)||key.Length>48||value.Length==0||value.Length>256||Prefix(key[0])!=0){
                error="简称不能包含空格或以指令符号开头，查询内容不能为空。";return false;
            }
            if(!map.TryAdd(key,value)){error="别名重复 · "+key;return false;}
        }
        return true;
    }
    static char Prefix(char key)=>key switch{
        '!' or '！'=>'!','/' or '／'=>'/','>' or '＞'=>'>','+' or '＋'=>'+','@' or '＠'=>'@','#' or '＃'=>'#',_=>'\0'
    };
    public IEnumerable<Hit> Search(string raw,CancellationToken stop=default){
        string query=raw.Trim();
        int split=query.IndexOfAny([' ','　']);
        if(aliases.TryGetValue(split==-1?query:query[..split],out var alias))
            query=alias+(split==-1?"":query[split..]);
        char mode=query.Length>0?Prefix(query[0]):'\0';
        string text=mode==0?query:query[1..].Trim();
        if(mode=='/'&&(text.StartsWith("灵感 ")||text.StartsWith("灵感　"))){mode='!';text=text[2..].Trim();}
        if(mode is '+' or '!'){
            bool task=mode=='+';
            if(task&&text=="")yield break;
            yield return new Hit(text==""?"记录灵感":text,task?"新增待办":"记录灵感","",
                task?"按 Enter 保存到待办清单":"打开快速记录，可核对关联工程和企划",false,task?"@cmd/add":"@cmd/note",0){Payload=text};
            yield break;
        }
        // 首次普通检索只读取正式文件。显式搜索备份后重用本次窗口的列表，避免重复载入正式文件。
        bool copies=(mode=='#'||mode==0)&&(text.Contains("备份")||text.Contains("bak",StringComparison.OrdinalIgnoreCase)||text.Contains("backup",StringComparison.OrdinalIgnoreCase));
        if(indexed!=null&&(mode=='#'||mode==0&&text!=""))data.RemoveAll(h=>h.PinnedSnapshot);
        if(copies&&includingCopies!=null){
            var seen=data.Select(h=>h.id).ToHashSet();
            data=data.Concat(includingCopies().Where(h=>seen.Add(h.id))).OrderBy(Rank).ToList();
            includingCopies=indexed=null;
        }
        if(indexed!=null&&(mode=='#'||mode==0&&text!="")){
            // 一次打开期间只读取一份快照；关闭后不再持有逐文件映射。
            data=data.Concat(indexed()).OrderBy(Rank).ToList();
            indexed=null;
        }
        string[] words=text.Split([' ','　'],StringSplitOptions.RemoveEmptyEntries);
        IEnumerable<Hit> Matches(){
            foreach(var hit in data){
                stop.ThrowIfCancellationRequested();
                bool accept=mode switch{
                    '/'=>hit.id.StartsWith("@cmd/"),
                    '>'=>hit.id.StartsWith("@flow/"),
                    '@'=>hit.id.StartsWith("@project/"),
                    '#'=>hit.path.Length>0,
                    _=>text==""||!hit.id.StartsWith("@cmd/")
                };
                if(!accept||hit.rank==200&&!copies||mode==0&&text==""&&muted.Contains(hit.id))continue;
                if(mode=='/'&&text!=""&&!hit.NameMatches(words))continue;
                if(hit.Matches(words))yield return hit;
            }
        }
        // 精确命名优先，避免搜索 “结束” 时最近执行的 “结束低占用” 抢在前面。
        var matches=Matches();
        if(text==""){foreach(var row in matches)yield return row;yield break;}
        var rest=new List<Hit>(100);
        foreach(var row in matches){
            if(row.name.TrimStart('/').Equals(text,StringComparison.OrdinalIgnoreCase))yield return row;
            else if(rest.Count<100)rest.Add(row);
        }
        foreach(var row in rest)yield return row;
    }

    // 仅在英文字母查询未直接命中时生成简体中文常用字首字母。
    // Windows 代码页 936 中 GB2312 一级汉字按拼音分区，二级区和扩展字仍可直接按原字查找。
    static readonly Lazy<Encoding?> chinese=new(()=>CodePagesEncodingProvider.Instance.GetEncoding(936));
    static readonly int[] starts=[0xB0A1,0xB0C5,0xB2C1,0xB4EE,0xB6EA,0xB7A2,0xB8C1,0xB9FE,0xBBF7,0xBFA6,0xC0AC,0xC2E8,0xC4C3,0xC5B6,0xC5BE,0xC6DA,0xC8BB,0xC8F6,0xCBFA,0xCDDA,0xCEF4,0xD1B9,0xD4D1];
    public static string Initials(string name){
        const string alphabet="ABCDEFGHJKLMNOPQRSTWXYZ";
        if(chinese.Value is not {} encoding)return "";
        var b=new StringBuilder(name.Length);
        Span<byte> bytes=stackalloc byte[8];
        for(int i=0;i<name.Length;i++){
            char c=name[i];
            if(char.IsAsciiLetterOrDigit(c)){b.Append(c);continue;}
            if(c<'一'||c>'龥'||encoding.GetBytes(name.AsSpan(i,1),bytes)!=2)continue;
            int pair=bytes[0]*256+bytes[1];
            if(pair<0xB0A1||pair>0xD7F9||bytes[1]<0xA1||bytes[1]>0xFE)continue;
            int pos=Array.BinarySearch(starts,pair);
            b.Append(alphabet[pos>=0?pos:~pos-1]);
        }
        return b.ToString();
    }
}

sealed partial class Desk
{
    string CommandFile=>Path.Combine(dir,"commands.json");
    string[] CommandRecent(){
        if(!File.Exists(CommandFile))return [];
        try{return (JsonSerializer.Deserialize<string[]>(File.ReadAllText(CommandFile))??[]).Where(id=>!string.IsNullOrEmpty(id)).Take(24).ToArray();}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){return [];}
    }
    void RememberChoice(string id){
        if(id=="@cmd/add")return;
        var ids=CommandRecent();
        if(ids.FirstOrDefault()==id)return;
        try{
            File.WriteAllText(CommandFile+".tmp",JsonSerializer.Serialize(ids.Prepend(id).Distinct().Take(24)));
            File.Move(CommandFile+".tmp",CommandFile,true);
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){
            // 排序缓存写入失败不影响本次打开，也不替换工作站或收件箱存档。
        }
    }
    void DispatchCommand(Hit hit){
        switch(hit.id){
            case "@cmd/add":QuickTask(hit.name);break;
            case "@cmd/note":OpenInbox(hit.Payload);break;
            case "@cmd/resume":OpenLatest();break;
            case "@cmd/light":Switch(Mode.Light);break;
            case "@cmd/navigator":Switch(Mode.Desk,"library/navigator");break;
            case "@cmd/triage":Switch(Mode.Desk,"library/triage");break;
            case "@cmd/rooms":Switch(Mode.Desk,"projects/rooms");break;
            case "@cmd/jumps":Switch(Mode.Desk,"home","@jumps");break;
            case "@cmd/resources":Switch(Mode.Desk,"library/resources");break;
            case "@cmd/inbox":Switch(Mode.Desk,"inbox");break;
            case "@cmd/timeline":Switch(Mode.Desk,"timeline");break;
            case "@cmd/flows":Switch(Mode.Desk,"flows");break;
            case "@cmd/tasks":Switch(Mode.Desk,"tasks/pending");break;
            case "@cmd/finish":
                if(capture!=null)FinishCapture();else Warn("当前没有正在记录的创作。");
                break;
            case "@cmd/quiet":SetQuiet(true);break;
            case "@cmd/release":SetQuiet(false);break;
            case "@cmd/direct":OpenDirect();break;
            case "@cmd/settings":OpenPreferences();break;
        }
    }
}

sealed class CommandAliases:DeskDialog
{
    public string Value {get;private set;}
    public CommandAliases(string current):base(494,380){
        Value=current;
        Text="彼岸工作站  ·  指令别名";
        Caption("指令别名",22,13,220,36,20,true);
        Caption("每行填写「简称=查询」，输入简称后按 Enter 执行。",22,58,452,23);
        Caption("例如  yy=> 配乐     sj=/时间轴     ag=# 安格尔     mv=@ 创作合集",22,82,452,23);
        var edit=At(new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,Text=current,MaxLength=8192,
            BorderStyle=BorderStyle.FixedSingle},22,117,450,154);
        var status=Caption("返回后点击「保存」使别名生效。",22,278,450,28);
        CancelButton=Btn("取消",270,319,90,39,Close);
        Btn("确定",370,319,102,39,()=>{
            if(!CommandSearch.ReadAliases(edit.Text,out _,out string error)){status.Text=error;status.ForeColor=Red;return;}
            Value=edit.Text;DialogResult=DialogResult.OK;Close();
        },true);
    }
}
