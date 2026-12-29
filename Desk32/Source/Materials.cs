// 19 · 接收 WebView2 拖放的文件或用户在原生对话框中明确选择的路径。
// UI 线程只复制路径，文件元数据在后台一次读取，不启动预览程序，不遍历目录。
using Microsoft.Web.WebView2.Core;
namespace AngelDesk;
sealed partial class Desk
{
    bool addingMaterials;
    void MaterialCommand(string? command,CoreWebView2WebMessageReceivedEventArgs e){
        if(addingMaterials||picking){Warn("请等待上一次选择完成");return;}
        if(command=="drop"){
            try{
                var files=e.AdditionalObjects.OfType<CoreWebView2File>().Take(101).Select(f=>f.Path).ToArray();
                AddMaterials(files);
            }catch(Exception){Warn("拖放不可用，请改用选择文件。");}
            return;
        }
        if(command!="pick")return;
        picking=true;
        dispatcher.BeginInvoke(()=>{
            try{
                using var chooser=new OpenFileDialog{Title="收进素材中转区",Multiselect=true,CheckFileExists=true,
                    Filter="素材及工程 (*.*)|*.*"};
                if(chooser.ShowDialog(main)==DialogResult.OK)AddMaterials(chooser.FileNames);
            }catch(Exception e){Warn("无法选择素材。"+e.Message);}
            finally{picking=false;}
        });
    }
    static IndexedFile[] ReadMaterialPaths(IEnumerable<string> paths){
        var rows=new List<IndexedFile>();
        foreach(var path in paths.Distinct(StringComparer.OrdinalIgnoreCase)){
            if(!Local(path)||path.Length>4000)continue;
            try{
                var disk=new DriveInfo(path[..3]);
                if(disk.DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram))continue;
                var fi=new FileInfo(path);
                if(!fi.Exists||(fi.Attributes & FileAttributes.ReparsePoint)!=0)continue;
                if(fi.Extension.ToLowerInvariant() is ".exe" or ".cmd" or ".bat" or ".com" or ".ps1" or ".vbs" or ".js" or ".lnk" or ".url" or ".msi" or ".scr")continue;
                var i=IndexRules.Describe(fi);
                if(!i.backup)rows.Add(i);
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){}
        }
        return rows.ToArray();
    }
    async void AddMaterials(string[] paths){
        if(paths.Length is 0 or >100){Warn("一次请选择 1 到 100 个本机文件。");return;}
        var view=web;
        addingMaterials=true;
        try{
            var files=await Task.Run(()=>ReadMaterialPaths(paths));
            if(!stopping&&ready&&view==web)PostFlow(new{type="materialFiles",files,skipped=paths.Length-files.Length});
            else if(!stopping)Warn("窗口已切换，未收录本批素材。请再次选择。");
        }catch(Exception e){Warn("无法收录素材。"+e.Message);}
        finally{addingMaterials=false;}
    }
}
