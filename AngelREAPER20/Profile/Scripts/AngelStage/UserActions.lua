-- Angel Stage: 常用动作列表（可在 Actions 窗口绑定快捷键）
local raw=reaper.GetExtState('Angel.SpiderLily.Stage','useractions') or ''
local list={}
for id,name in raw:gmatch('(%d+)|([^;]+)') do list[#list+1]={id=tonumber(id),name=name} end
if #list==0 then reaper.MB('还没有自定义动作，先在掌机常用页添加。','安格尔 ◆ 常用动作',0) return end
gfx.init('安格尔 ◆ 常用动作',10,10)
local names={}
for _,a in ipairs(list) do names[#names+1]=a.name:gsub('|','/') end
local i=gfx.showmenu(table.concat(names,'|'))
gfx.quit()
if list[i] then reaper.Main_OnCommand(list[i].id,0) end
