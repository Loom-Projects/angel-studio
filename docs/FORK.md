# 让 AI 在自己的 Fork 里二改

先写一个你遇到的具体问题。例如“剪辑时我只想看到待配音、待混音和已交付三个入口”。先让助手查当前界面。有些需求在设置里就能完成。

## 可以直接复制给编程助手

~~~text
请以 https://github.com/Loom-Projects/angel-studio 为上游，先阅读 README.md、NOTICE.md、AGENTS.md 和 docs/FORK.md。
保留原作者和上游的许可声明。安格尔角色及美术只允许非商业使用，商业版本先移除或替换这些素材。REAPER 由使用者自备。
我希望实现的操作是【填写具体场景】。我希望保留的行为是【填写原有习惯】。
第一步请找现有设置。如果已有功能，写出点击路径并停下，不改代码。
如果需要开发，在我的 GitHub 账号下查找或创建独立 Fork，告诉我它的公开范围。
克隆自己的 Fork，验证 origin 指向我的副本，upstream 指向原项目。从 main 新建功能分支。
先列出要修改的文件和两个可以手动复现的验收场景，再做最小改动。
只使用虚构文件名、临时目录、空工程或替身接口。不要导入我的个人资料或复制本机应用目录。
构建受影响的组件，检查旧数据兼容、取消和撤销，提供修改前后的操作步骤及回退办法。
最后列出 diff 摘要和测试结果。先保留本地变更，等我明确同意再推送或开 PR。
~~~

## 你也可以先手动 Fork

1. 在仓库右上角选 **Fork**，选择自己的账号，保留主分支即可。公共 Fork 的代码和提交信息可被其他人看见。
2. 用 GitHub Desktop 或 Git 克隆自己的副本。把下面命令中的 ACCOUNT 换成自己的账号。

~~~sh
git clone https://github.com/ACCOUNT/angel-studio.git
cd angel-studio
git remote add upstream https://github.com/Loom-Projects/angel-studio.git
git remote -v
git switch -c feature/my-workflow
~~~

3. 在这个目录打开助手，让它先看当前版本的实现。使用命令行时可先运行 git status 和 git diff 查看实际变动。
4. 在自己的机器上试用。提交前运行 git diff --cached 和 git status --short，核对提交邮箱、文件列表、截图、日志和路径。只向自己的 Fork 推送。向上游贡献时说明解决了谁的哪一步操作、如何验收及如何撤回。

## 从哪里开始读

| 想改的行为 | 最小阅读范围 |
| --- | --- |
| 管理分类或快捷入口 | Desk32/Source/home.html 内的 taxonomy、groups，以及 LightBoard.cs、Launcher.cs |
| 作品总览与收工手记 | Book70/Source/Works70.cs、Sessions50.cs |
| 试听与反馈 | Book70/Source/Sound70Analysis.cs、Sound70Feedback.cs |
| 自定义工作空间 | AngelREAPER20/Profile/AngelData/Workspaces 和 Scripts/AngelWorkspace/manager.lua |
| MIDI 编辑 | AngelREAPER20/Profile/Scripts/AngelPiano/Transform.lua 与 Audition.lua |

### 如何验收一项分类改动

![管理分类与标签窗口，可直接新建、改名或删除资源分类](screenshots/categories.png)

先在「工程库 → 资源库 → 管理分类与标签」里给两个虚构文件添加分类。改名后核对两条引用是否仍在，取消删除后核对数量，重启后检查保存结果。最后检查磁盘文件名和修改时间是否保持不变。内置工程类型还影响软件识别和图标，不要把它与用户创建的资源分类混为一谈。
