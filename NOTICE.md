# 来源、授权与免责声明

## 上游和修改范围

安格尔的 REAPER 掌机与 MCP 直接使用并改编了 xunxs 的 [MARINE // POCKET STAGE](https://github.com/xunxs/Marine-Pocket-Stage)。本地移植记录对应[掌机基线 6f02fc9](https://github.com/xunxs/Marine-Pocket-Stage/tree/6f02fc9f9c8638816d54a89c044a291b388a3653)，随附的 [MCP 构建记录](AngelREAPER20/Profile/Scripts/MarineMCP/MARINE_BUILD.json)指向[版本 ec7ee86](https://github.com/xunxs/Marine-Pocket-Stage/tree/ec7ee86479e5a419e97243f637b10e94fd8a200d)。它们标识代码来源，不能用来断言当前目录与任一上游提交完全一致。

涉及目录包括 Profile/Scripts/AngelStage、MarineMCP 和相关 JSFX。修改覆盖安格尔界面、工作空间对接、电子乐段、检查工具及本地交接。上游自有代码按 [MIT](licenses/MARINE-MIT.txt) 授权。保留 xunxs 的版权声明和完整许可。上游明确将角色、标志、图片、动画、字形等与代码区分，详见[原始说明](https://github.com/xunxs/Marine-Pocket-Stage/blob/ec7ee86479e5a419e97243f637b10e94fd8a200d/NOTICE.md)及[随附副本](licenses/MARINE-NOTICE.md)。

## 第三方依赖

- 桌面程序使用 Microsoft .NET、Windows Desktop、WebView2、Microsoft.Data.Sqlite、SQLitePCLRaw 和 NAudio。具体版本以各 csproj 为准。保留 [NAudio 声明](Book70/Source/NAudio-LICENSE.txt)及 [Lucide 与相关图标声明](licenses/Lucide.txt)。
- REAPER、ReaImGui、js_ReaScriptAPI、SWS、Reaticulate、BirdBird Global Sampler、ReEQ2、FFmpeg 与第三方插件按各自许可提供。仓库内的适配代码不改变第三方产品的授权。用户自行安排软件许可、安装和版本兼容。
- 书房和工作站的项目名、REAPER 与上游名称用于说明来源及兼容关系。此项目没有获得第三方官方认证，也不代表其发布更新或提供支持。

## 工程、隐私与风险

软件按现状提供，不承诺适合特定工作流程、与指定宿主版本兼容、数据可恢复或处理结果准确。在适用法律允许的范围内，责任限制以各项许可条款为准。

- 首次使用请采用新目录和工程副本。保存、重关联、批处理、转移媒体或渲染前先制作独立备份，检查采样率、声卡输出和路径。自动分析不能替代人工核听。
- 本地索引、窗口记录、最近访问、快捷方式和插件状态都可能含有个人信息。不要上传 Library、用户配置、MCP 客户端文件、日志、真实工程、密钥或未脱敏的截图。
- 接入外部模型、云端编程助手或 MCP 客户端后，相关内容可能离开本机。只提供已获授权的最少资料。先用只读模式核对对象和范围。写工程或导出前需核对预览，隐藏窗口不能取消已授予的权限。
- Fork、修改或再分发时，请分别核对源码、标识、素材、插件及依赖条款。不要将修改版标注为官方版，也不要随包附带他人的作品、授权文件或音源。

## 本仓库的代码和美术

原创程序代码与文档文字按根目录的 [MIT 许可](LICENSE) 提供。上游代码及各依赖保留原许可与署名。安格尔角色、立绘、动画及相关美术单独适用[角色与美术非商业许可](licenses/CHARACTER-NC.md)，不在 MIT 授权范围内。该限制也适用于截图中呈现的角色形象。商业版本须移除或替换受限素材，或事先取得权利人的书面授权。

**REAPER 需自备。** 本仓库不提供 REAPER 主程序、注册码或使用许可。请从 [Cockos 官方网站](https://www.reaper.fm/download.php)获取宿主，并遵守[官方许可条件](https://www.reaper.fm/purchase.php)。
