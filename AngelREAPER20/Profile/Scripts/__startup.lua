-- Start.cmd launches the workspace after REAPER has its own configuration.

-- Angel Grid | REAPER host bridge for canvas plug-ins
do
  local file = reaper.GetResourcePath() .. '/Scripts/AngelGrid/AngelGrid-Host.lua'
  if reaper.file_exists(file) then dofile(file) end
end

-- 仅修复钢琴窗已引用但在本次配置中缺失的分区动作。脚本未安装时不影响原启动顺序。
do
  local file=reaper.GetResourcePath()..'/Scripts/AngelPiano/Register.lua'
  if reaper.file_exists(file) then dofile(file) end
end
