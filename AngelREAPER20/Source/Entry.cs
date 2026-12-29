// Windows x64 独立配置入口。只在用户明确选中并验证宿主后写入本包的 AngelHost.txt。
// 文件格式和选项与书房对应。移动安装位置后可按 Shift 重选，取消时不改配置。
using System;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Windows.Forms;
internal static class Entry {
    [STAThread]
    static int Main(string[] args) {
        Application.EnableVisualStyles();
        string root = AppDomain.CurrentDomain.BaseDirectory;
        try {
            string ini = Path.Combine(root, @"Profile\reaper.ini");
            string script = Path.Combine(root, "Open.lua");
            // 先校验独立配置目录。缺文件时禁止退回日常 REAPER 配置。
            foreach (string f in new[]{ini,script,Path.Combine(root,@"Profile\Scripts\AngelWorkspace\main.lua"),Path.Combine(root,@"Profile\UserPlugins\reaper_imgui-x64.dll"),Path.Combine(root,@"Profile\UserPlugins\reaper_js_ReaScriptAPI64.dll")})
                if (!File.Exists(f)) throw new IOException("请完整解压。缺少 " + Path.GetFileName(f));
            // 自检只检查包内文件，绝不选择或启动宿主。
            if (Array.IndexOf(args,"--check")>=0) return 0;
            string file = Path.Combine(root,ReaperLocation.Setting);
            string host = null;
            if (File.Exists(file) && (Control.ModifierKeys & Keys.Shift)==0) {
                try { host=ReaperLocation.Resolve(root); ReaperLocation.Validate(host); }
                catch(IOException) { host=null; }
            }
            if (host==null) {
                using(var picker=new OpenFileDialog()) {
                    picker.Title="选择本机可信的 REAPER x64 主程序";
                    picker.Filter="REAPER|reaper.exe";
                    picker.CheckFileExists=true;
                    if(picker.ShowDialog()!=DialogResult.OK) return 0;
                    host=picker.FileName;
                }
                ReaperLocation.Validate(host);
                File.WriteAllText(file,ReaperLocation.Binding(root,host),new UTF8Encoding(false));
            }
            // 直接传给宿主，路径中的空格和 & 不经过命令解释器。
            var info=new ProcessStartInfo(host,"-newinst -cfgfile \""+ini+"\" -nosplash -new \""+script+"\"");
            info.UseShellExecute=false;
            info.WorkingDirectory=Path.GetDirectoryName(host);
            Process.Start(info);
            return 0;
        } catch(Exception ex) {
            if(Array.IndexOf(args,"--check")<0)MessageBox.Show(ex.Message,"安格尔 REAPER 2.0");
            return 1;
        }
    }
}
