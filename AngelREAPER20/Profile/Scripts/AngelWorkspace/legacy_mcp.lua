-- 兼容旧工程已注册的动作文件。仅展示当前授权，绝不轮询独立脚本指令。
-- 实际消息由工作台 services.bind 启动，Codex 只连接本安装的 angel-studio-2。
local hub=dofile(reaper.GetResourcePath()..'/Scripts/AngelStage/hub.lua')
hub.status()
