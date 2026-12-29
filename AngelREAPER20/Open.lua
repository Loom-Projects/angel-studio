local r=reaper
local root=debug.getinfo(1,'S').source:match('^@(.*)[/\\]')..'/Profile'
local function norm(n)return n:gsub('\\','/'):lower()end
if norm(root)~=norm(r.GetResourcePath()) then return r.MB('未进入 2.0 独立配置，已停止。','安格尔',0) end
-- 源码版不捆绑原主题。只有用户自行安装后才切换，缺失时沿用宿主当前外观。
local night=root..'/ColorThemes/AngelSpiderLilyStage_Night.ReaperThemeZip'
if r.file_exists(night) and not norm(r.GetLastColorThemeFile() or ''):find('angelspiderlilystage',1,true) then
 r.OpenColorThemeFile(night)
end
dofile(root..'/Scripts/AngelWorkspace/main.lua')
