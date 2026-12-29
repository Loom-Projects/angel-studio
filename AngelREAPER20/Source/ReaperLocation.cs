// 书房、安装器及直接启动入口共用此文件。安装器用 .NET Framework C# 5 编译，
// 不要在这里引入 .NET 10 专有 API。检查宿主只读取文件，不启动、不写入用户的 REAPER。
using System;
using System.IO;
using System.Diagnostics;

internal static class ReaperLocation {
    internal const string Setting="AngelHost.txt";
    internal const string BuiltIn=@"Host\reaper.exe";
    internal const string Alongside=@"..\reaper.exe";
    static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;

    // 只接受本地盘上的确切程序或包含该程序的文件夹。禁用把任意命令行当作路径传入。
    internal static string Normalize(string input){
        string text=(input??"").Trim().Trim('"');
        if(text.Length<3||!Char.IsLetter(text[0])||text[1]!=':'||(text[2]!='\\'&&text[2]!='/')||text.Substring(2).Contains(":"))
            throw new IOException("请选择本地的 REAPER 文件夹或 reaper.exe。");
        string path=Path.GetFullPath(text);
        if(Directory.Exists(path))path=Path.Combine(path,"reaper.exe");
        if(!CI.Equals(Path.GetFileName(path),"reaper.exe"))throw new IOException("请选择名为 reaper.exe 的 REAPER 主程序。");
        return path;
    }
    // 版本属性用来提示选错文件，检查 PE 的机器类型以拦截 x86 / ARM64 版本。
    // 这是组件兼容性检查，不验证厂商签名。仅选择你自己信任的程序。
    internal static string Validate(string program){
        string full=Normalize(program);
        if(!File.Exists(full))throw new IOException("找不到 REAPER。请连接对应磁盘或重新运行安装程序选择路径。\n"+full);
        var disk=new DriveInfo(Path.GetPathRoot(full));
        if(disk.DriveType!=DriveType.Fixed&&disk.DriveType!=DriveType.Removable)
            throw new IOException("请选择本机硬盘或可移动盘中的 REAPER。");
        var info=FileVersionInfo.GetVersionInfo(full);
        if(!CI.Equals(info.ProductName,"REAPER"))throw new IOException("选中的文件不是 REAPER 主程序。");
        using(var reader=new BinaryReader(File.OpenRead(full))){
            var s=reader.BaseStream;
            s.Position=60;
            int offset=reader.ReadInt32();
            if(offset<64||offset>s.Length-6)throw new IOException("REAPER 程序文件不完整。");
            s.Position=offset;
            if(reader.ReadUInt32()!=0x4550||reader.ReadUInt16()!=0x8664)
                throw new IOException("安格尔的插件需要 Windows x64 版 REAPER。");
        }
        return info.FileVersion;
    }
    // 若安格尔是宿主的直接子目录，只记上一级相对位置。正常安装到其他盘时使用绝对路径。
    internal static string Binding(string root,string external){
        if(String.IsNullOrWhiteSpace(external))return BuiltIn;
        string full=Normalize(external);
        string folder=Path.GetFullPath(root).TrimEnd('\\');
        if(full.StartsWith(folder+"\\",StringComparison.OrdinalIgnoreCase))
            throw new IOException("安格尔需要独立子目录。请选择「装在旁边」，或更改安格尔安装位置。");
        return CI.Equals(Path.GetFullPath(Path.Combine(folder,Alongside)),full)?Alongside:full;
    }
    // 裸便携版与旧安装没有绑定文件，保持其内置启动行为。已绑定的磁盘离线时不暗中换宿主。
    internal static string Resolve(string root){
        string config=Path.Combine(root,Setting);
        string token=File.Exists(config)?File.ReadAllText(config).Trim():BuiltIn;
        if(CI.Equals(token,BuiltIn)||CI.Equals(token,Alongside))return Path.GetFullPath(Path.Combine(root,token));
        return Normalize(token);
    }
}