# 从源码运行

> **REAPER 需自备。** 只有制作工作台需要自行安装 [REAPER Windows x64](https://www.reaper.fm/download.php) 并按[官方许可](https://www.reaper.fm/purchase.php)使用。仓库与构建产物均不提供宿主或注册码。使用原版角色美术时，请遵守[非商业许可](../licenses/CHARACTER-NC.md)。

在 Windows x64 上准备 Git、PowerShell 7、.NET 10 SDK。完整工作站需要 Microsoft Edge WebView2 Runtime。REAPER 启动器使用 Windows 的 .NET Framework 4.x x64 编译器。

## 一次构建三个目录

请使用 Git 克隆，在仓库根目录执行。首次还原 NuGet 包需要网络或本机已有对应缓存。

~~~powershell
pwsh -File ./build.ps1
~~~

如果只用其中一项，可加 -Component Desk32、Book70 或 AngelREAPER20。再次构建请传入新的输出目录，例如下列命令。

~~~powershell
pwsh -File ./build.ps1 -Component Desk32 -Output ./out/second
~~~

脚本用 git ls-files 选取资源。新加的静态文件需要先纳入版本控制。工作站和书房可以独立启动。同级目录名保持 Desk32 和 Book70 时，可在工作站打开书房和只读查看进度。书房 7.0 没有旧版的跨进程写入接口，请在书房内修改进度、检查素材和继续工程。

- **工作站**　打开 out/Desk32/彼岸工作站.exe 或「轻量工作台.cmd」。首次运行不会预设索引目录。按需添加测试目录。退出请用托盘菜单。状态保存在当前用户的本地应用数据目录 AngelDeskPublic32，使用过同名分享版会复用其本地状态。
- **书房**　打开 out/Book70/彼岸书房.exe。资料保存在同目录下的 Library。先查看[完整使用说明](../Book70/书房使用说明.md)。独立整理、试听不要求安装 REAPER。
- **REAPER**　下文的独立配置需要另装宿主和扩展。工作台源码可在 Profile/Scripts/AngelWorkspace 阅读，掌机在 AngelStage，钢琴窗在 AngelPiano。

## 连接 REAPER

1. 准备自己合法安装的 Windows x64 版 REAPER。开发基线为 7.86。先关闭正在使用的工程，备份现有资料。
2. 从 [ReaImGui](https://github.com/cfillion/reaimgui) 和 [js_ReaScriptAPI](https://github.com/juliansader/ReaExtensions) 的可信发行渠道获取兼容的 Windows x64 扩展。把 reaper_imgui-x64.dll 和 reaper_js_ReaScriptAPI64.dll 放入 out/AngelREAPER20/Profile/UserPlugins。ReaImGui 的目标接口为 0.10。
3. 双击「启动安格尔.exe」，选择本机 reaper.exe。启动器用包内 reaper.ini 和 Open.lua 打开新实例。按住 Shift 再运行可重选宿主。绑定保存在输出目录的 AngelHost.txt，不要上传。
4. 首次只在空工程试用。Ctrl+Shift+D 打开掌机，Ctrl+Shift+W 切换工作空间。先确认声卡、MIDI、插件和撤销行为。书房里可从「设置 → 启动目标 → 连接已有工作台」选择 out/AngelREAPER20。
5. 主机外观使用本机可用的主题。原版日夜主题包、中文语言包、专用原生叠层、笔记扩展和 MCP 原生桥不在此仓库。缺少对应组件时，背景绘制、原生笔记、主题切换及 MCP 等功能不可用。目录内的 Python 客户端代码不能单独替代原生桥。

### 按需配置的依赖

- [SWS](https://www.sws-extension.org/) 提供扩展动作和轨道笔记。部分媒体分析依赖本机 FFmpeg。
- [Reaticulate](https://github.com/jtackaberry/reaticulate) 的适配层基于 0.5.13。管弦工作空间引用 Scripts/Reaticulate/actions/Reaticulate_Main.lua。原版集成对入口有额外适配，单独安装标准版不会自动获得相同面板。未安装时请先使用其他工作空间。
- [BirdBird Global Sampler](https://github.com/Bird-Bird/ReaScript_Testing/tree/1aaffb72ba539fcb3dafecce21d09ecc2b95b4d2/Global%20Sampler) 的 Lua 与 JSFX 需要单独安装。仅在你主动选择回采时使用。不要在含有私密通话的监听输出上试用。
- 专用音源、采样包和个性化技法映射未随源码提供。管弦模板只生成命名空轨。自行登记映射前请先核实键位与发声。

### 发布前

核对依赖的发行条款、授权声明和资源来源。build.ps1 生成的是本地试用目录。若要提供二进制发行包，请从干净克隆重建，另行随包附上实际使用的运行时与各依赖的许可和通知。不要打包已运行过的目录。
