# Angel Studio · 安格尔创作套件

把昨天没写完的段落接着写下去。**彼岸工作站**帮你找到当前企划，**彼岸书房**保留工程、试听和修改记录，**安格尔 REAPER**把常用的编曲工具放进宿主。三者可独立使用，默认从空数据开始。

> [!IMPORTANT]
> **REAPER 需自备。** 使用安格尔 REAPER 2.0 需要自行安装 [REAPER Windows x64](https://www.reaper.fm/download.php) 并按[官方许可](https://www.reaper.fm/purchase.php)使用。仓库不含宿主、注册码或授权文件。工作站与书房可以独立运行。
>
> **原创代码采用 MIT，安格尔角色及相关美术仅限非商业使用。** 欢迎非商业 Fork 和二改。商业发行前须移除或替换角色及受限美术，或另行取得书面授权。详见[角色与美术许可](licenses/CHARACTER-NC.md)。

[从源码运行](docs/BUILD.md) · [让 AI 帮你 Fork 和二改](docs/FORK.md) · [来源与使用边界](NOTICE.md) · [代码许可](LICENSE)

| 你想做的事 | 从这里开始 | 当前版本 |
| --- | --- | --- |
| 在不同软件和企划之间切换，收集灵感或整理待办 | [彼岸工作站](Desk32/Source) · WinForms、WebView2、SQLite | 32 |
| 比对导出版本、记录收工进度、找回缺失素材 | [彼岸书房](Book70/Source) · WPF、NAudio · [使用手册](Book70/书房使用说明.md) | 7.0 |
| 在 REAPER 里切换编曲场景，编辑 MIDI、检查工程 | [安格尔 REAPER](AngelREAPER20/Profile/Scripts) · Lua、JSFX、Python | 2.0 |

## 界面预览

| 彼岸工作站 · 从待办回到企划 | 彼岸书房 · 在书架和手记间找回作品 |
| --- | --- |
| [![工作站首页的快捷跳转和今日重点](docs/screenshots/desk.png)](docs/screenshots/desk.png) | [![夜间沉浸书房里的灵感墙、藏书室和留声室](docs/screenshots/study.png)](docs/screenshots/study.png) |

**安格尔 REAPER · 掌机**　播放、节拍、轨道与电平集中在同一处。点击图片可查看原图，也可以单独查看[双声道示波器](docs/screenshots/scope.png)。

[![掌机的夜间界面与未命名测试轨道](docs/screenshots/deck.png)](docs/screenshots/deck.png)

工作站截图来自本仓库的前端，书房和掌机截图来自隔离测试。图中的作品与待办均为示例。宿主主题和可选扩展会影响实际外观。

## 第一次使用

Windows x64 需要 Git、PowerShell 7 和 .NET 10 SDK。在克隆的仓库根目录执行下列命令。只想用工作站时，在命令后加上 -Component Desk32 即可。

~~~powershell
pwsh -File ./build.ps1
~~~

打开 out/Desk32 下的「轻量工作台.cmd」，或 out/Book70 下的「彼岸书房.exe」。工作站的「工程库 → 资源库 → 管理分类与标签」已经支持自己新建和重命名资源分类。自动索引初始关闭，先添加一个测试目录即可体验。工作站与书房并排放置时可以打开书房并读取进度，修改和续作在书房中完成。

REAPER 部分提供独立配置、脚本与启动器源码。请按[依赖说明](docs/BUILD.md#连接-reaper)自行安装宿主和扩展。没有附带第三方插件 DLL、原版主题包、音源或私人工程。当前源码发行不能完整复现原安装包的原生叠层、采样回录、技法面板与 MCP 集成。

## 这套工具的灵感

- 工作站起于一个常见困扰。昨天开过的工程、设计稿和待办分别留在几个软件里，今天很难记起应该从哪里继续。所以它把企划、入口、工作流和上次的现场放在一起。
- 书房借用书架、唱片和手记的整理方式。一个作品可以有多个工程版本、试听和反馈，打开旧作时还能看到当时的决定。
- REAPER 部分受 [xunxs 的 MARINE // POCKET STAGE](https://github.com/xunxs/Marine-Pocket-Stage) 启发，直接移植和改编了其中的掌机与 MCP 代码。安格尔在此基础上连接多种工作空间、工程体检、技法与书房交接。[上游许可](licenses/MARINE-MIT.txt)和[素材说明](licenses/MARINE-NOTICE.md)随附。

## 想改成自己的版本？

可以[创建自己的 Fork](https://github.com/Loom-Projects/angel-studio/fork)，或把下面这段话和仓库链接一起发给你常用的编程助手。

> 阅读这个仓库的 AGENTS.md、NOTICE.md 和 docs/FORK.md。我希望【描述一步经常重复的操作】。先告诉我当前版本能否通过设置完成。确实需要开发时，帮我在自己账号下 Fork，在独立分支做最小修改。保留代码和角色美术的各自许可，不要打包 REAPER 或授权文件。用虚构数据验证，给出试用和回退步骤。不要读取我的真实工程或配置，推送前先让我检查改动。

[完整提示词与操作步骤](docs/FORK.md)包括如何选代码入口、核对远程仓库和验收改动。使用桌面工具不要求接入 AI。

## 使用前请留意

这是独立社区项目，与 Cockos、MARINE 及其他依赖的作者没有官方隶属或背书关系。软件按现状提供。请先在副本中测试，尤其是批量改动、重关联、归档、渲染与 AI 写入。不要将运行过的工作目录直接推到公开仓库。详见[免责声明与第三方说明](NOTICE.md)。
