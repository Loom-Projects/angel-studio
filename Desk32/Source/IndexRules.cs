// 工程索引只读路径、字节数、修改时间。识别标记只影响展示，永不改名、覆盖或删除工程。
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
namespace AngelDesk;

sealed record ScanConfig(string[] Roots,string[] Types,string[] Skip,bool Enabled=true)
{
    public static ScanConfig Default()=>new(
        // 初始目录为空。用户选好范围后再显式开启索引。
        [],
        "als rpp rpp-bak flp cpr npr bak bwproject song logicx ptx af afdesign afphoto clip psd psb ai indd godot blend".ToLowerInvariant().Split(' '),
        [".git",".godot",".cache","node_modules","__pycache__","Cache","ReaPeaks","Ableton Project Info"],false);
    public ScanConfig Normalize()
    {
        string[] Clean(string[] values)=>values.Select(v=>v.Trim()).Where(v=>v.Length>0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var types=Clean(Types.Select(s=>s.Trim().TrimStart('*','.').ToLowerInvariant()).ToArray());
        if(types.Length==0||types.Any(x=>!Regex.IsMatch(x,@"^[\p{L}\d][\p{L}\d_+-]*$")))
            throw new ArgumentException("请填写扩展名，例如 als、rpp、psd。");
        var paths=new List<string>();
        foreach(string raw in Clean(Roots)){
            string path=raw.Trim('"').Replace('/','\\');
            if(!Regex.IsMatch(path,@"^[a-zA-Z]:\\")||path[2..].IndexOfAny(['*','?','|','<','>',':','"'])>=0)
                throw new ArgumentException("请指定本地文件夹的完整路径。");
            path=Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            if(paths.Any(p=>Inside(path,p)))continue;
            paths.RemoveAll(p=>Inside(p,path));
            paths.Add(path);
        }
        if(paths.Count==0&&Enabled)throw new ArgumentException("请添加至少一个扫描目录，或关闭自动索引。");
        return new(paths.ToArray(),types,Clean(Skip),Enabled);
    }
    public static bool Inside(string path,string root)=>path.Equals(root,StringComparison.OrdinalIgnoreCase)||
        path.StartsWith(Path.EndsInDirectorySeparator(root)?root:root+"\\",StringComparison.OrdinalIgnoreCase);
    public bool Includes(string path)
    {
        foreach(var r in Roots){
            if(!Inside(path,r))continue;
            return !path[r.Length..].Split('\\',StringSplitOptions.RemoveEmptyEntries)
                .Any(s=>Skip.Contains(s,StringComparer.OrdinalIgnoreCase));
        }
        return false;
    }
}

sealed record IndexedFile(string id,string path,string name,string group,string app,long mtime,long bytes,
                          string family,string version,bool backup);
static class IndexRules
{
    // 路径 ID 与遍历顺序无关。格式和所在目录进入组键，防止把不同委托或 PSD 与 CLIP 合并。
    static string Key(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value.ToUpperInvariant())),0,16);
    public static string FileId(string path)=>"idx"+Key(path);
    public static string GroupFor(string path){
        string ext=Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
        return Music.ContainsKey(ext)?"music":Design.ContainsKey(ext)?"design":
            ext is "md" or "txt" or "html" or "pdf" or "docx"?"doc":"project";
    }
    static readonly Dictionary<string,string> Music=new(){
        ["als"]="Ableton Live",["rpp"]="REAPER",["flp"]="FL Studio",["npr"]="Nuendo",
        ["cpr"]="Cubase",["song"]="Studio One",["bwproject"]="Bitwig",["ptx"]="Pro Tools",["logicx"]="Logic Pro"
    };
    static readonly Dictionary<string,string> Design=new(){
        ["psd"]="Photoshop",["psb"]="Photoshop",["af"]="Affinity",["afdesign"]="Affinity Designer",
        ["afphoto"]="Affinity Photo",["clip"]="CLIP STUDIO",["ai"]="Illustrator",["indd"]="InDesign",
        ["blend"]="Blender",["png"]="PNG",["jpg"]="JPEG",["jpeg"]="JPEG",["svg"]="SVG"
    };
    static readonly HashSet<string> BackupDirs=new(StringComparer.OrdinalIgnoreCase){
        "Backup","Backups","Auto Saves","Auto Save","AutoSaves","AutoSave","备份","自动保存","自动备份","历史备份","Backup Files"
    };
    static readonly Regex Version=new(@"(?i)(?:[ ._-]*)(?<v>(?:v(?:er(?:sion)?)?\.?|版本|第)\s*\d+(?:\.\d+){0,3}(?:版)?|[0-9]+(?:\.[0-9]+){1,3}版|\d+版)$");
    static readonly Regex DateSuffix=new(@"(?i)[ _.-]*[\[(]?(?<date>(?:19|20)\d\d[-_.]?[01]\d[-_.]?[0-3]\d(?:[T _-]?\d{4,6})?)[\])]?$");
    static readonly Regex Copies=new(@"(?i)[\s._-]*(?:\((?:copy|backup|副本|备份)\)|(?:backup|autosave|副本|备份|自动保存|copy)(?:[ _-]*\d+)?)[\s._-]*$");
    static readonly Regex Fl=new(@"(?i)\s*\((?:overwritten|autosaved|saved) on .+\)(?:_\d+)?$");
    static readonly Regex Steinberg=new(@"-\d{2,4}-(?:\(.*\)|.+)$");
    static readonly Regex Engine=new(@"^(.+?)[ _-]v?(\d+\.\d+(?:\.\d+)*)$",RegexOptions.IgnoreCase);
    public static bool Wanted(string file,HashSet<string> types)
    {
        string ext=Path.GetExtension(file).TrimStart('.').ToLowerInvariant();
        return types.Contains(ext)||
            types.Contains("blend")&&Regex.IsMatch(ext,"^blend[0-9]+$");
    }
    // 只判断路径，不调用文件系统。用于实时保存通知和标题匹配，防止将自动备份当作正稿。
    public static bool BackupName(string path){
        string stem=Path.GetFileNameWithoutExtension(path);
        return BackupDirs.Contains(Path.GetFileName(Path.GetDirectoryName(path))??"")||
               Fl.IsMatch(stem)||Copies.IsMatch(stem)||Copies.IsMatch(DateSuffix.Replace(stem,""));
    }
    public static IndexedFile Describe(FileInfo file)
    {
        string path=file.FullName,dir=file.DirectoryName!,stem=Path.GetFileNameWithoutExtension(path);
        string ext=file.Extension.TrimStart('.').ToLowerInvariant(),v="";
        bool backup=false;
        // 只剥离直接相邻的明确备份目录，不把名称碰巧带有 “Backup” 的整个项目降级。
        while(BackupDirs.Contains(Path.GetFileName(dir))){
            backup=true;dir=Path.GetDirectoryName(dir)!;
        }
        if(ext=="rpp-bak"){
            backup=true;ext="rpp";
            // REAPER 为带日期的工程再附加一次备份时间，先还原工程原名再识别其版本。
            stem=Regex.Replace(stem,@"-\d{4}-\d{2}-\d{2}_\d{6}$","");
        }
        if(Regex.IsMatch(ext,"^blend[0-9]+$")){backup=true;ext="blend";}
        if(ext=="bak"){
            backup=true;
            string inner=Path.GetExtension(stem).TrimStart('.').ToLowerInvariant();
            if(Music.ContainsKey(inner)||Design.ContainsKey(inner)){
                ext=inner;stem=Path.GetFileNameWithoutExtension(stem);
            }else{
                stem=Steinberg.Replace(stem,"");
                // Steinberg 可能在同目录放置两种格式。只有唯一同名候选才按它归组。
                bool cpr=File.Exists(Path.Combine(dir,stem+".cpr")),npr=File.Exists(Path.Combine(dir,stem+".npr"));
                if(cpr!=npr)ext=cpr?"cpr":"npr";
            }
        }
        if(Fl.IsMatch(stem)){stem=Fl.Replace(stem,"");backup=true;}
        if(Copies.IsMatch(stem)){stem=Copies.Replace(stem,"");backup=true;}
        var stamp=DateSuffix.Match(stem);
        if(stamp.Success&&stamp.Index>0){v=stamp.Groups["date"].Value;stem=stem[..stamp.Index].TrimEnd();}
        if(Copies.IsMatch(stem)){stem=Copies.Replace(stem,"");backup=true;}
        string name=Path.GetFileNameWithoutExtension(path);
        // Godot 主文件一律叫 project.godot，版本信息要从紧邻的目录读取。
        if(ext=="godot"&&stem.Equals("project",StringComparison.OrdinalIgnoreCase)){
            name=Path.GetFileName(dir);if(name.Length==0)name="project";stem=name;
            var match=Engine.Match(name);
            if(match.Success){stem=match.Groups[1].Value;v="v"+match.Groups[2].Value;dir=Path.GetDirectoryName(dir)!;}
            else if(!string.IsNullOrEmpty(Path.GetDirectoryName(dir)))dir=Path.GetDirectoryName(dir)!;
        }
        var version=Version.Match(stem);
        if(version.Success&&version.Index>0){v=version.Groups["v"].Value;stem=stem[..version.Index];}
        // “配乐 1” 等原名保留数字。-01 仅在同目录确有未编号工程时才解释为版本。
        var num=Regex.Match(stem,@"(?:[-_]\d{2,3}| \(\d+\))$");
        if(num.Success&&num.Index>0&&File.Exists(Path.Combine(dir,stem[..num.Index]+"."+ext))){
            v=num.Value.Trim();stem=stem[..num.Index];
        }
        if(string.IsNullOrWhiteSpace(stem))stem=name;
        string group="project",app=ext.ToUpperInvariant();
        if(Music.TryGetValue(ext,out var audio)){group="music";app=audio;}
        else if(Design.TryGetValue(ext,out var graphic)){group="design";app=graphic;}
        else if(ext=="godot")app="Godot";
        else if(ext is "md" or "txt" or "pdf" or "docx" or "html")group="doc";
        return new(FileId(path),path,name,group,app,new DateTimeOffset(file.LastWriteTimeUtc).ToUnixTimeMilliseconds(),
            file.Length,Key(dir+"|"+stem.Trim()+"|"+ext),v,backup);
    }
}
