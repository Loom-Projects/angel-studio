-- 安格尔钢琴窗 · 启动检查。仅补齐现存菜单中缺失的 MIDI 动作，不改已有快捷键、菜单或工程。
-- 白名单由 menu.py 使用宿主分配的分区 ID 生成，移动脚本目录后须重跑 QA/probe.lua。
local r=reaper
local home=r.GetResourcePath()
local f=io.open(home..'/reaper-menu.ini','rb')
if not f then return end
local menu=f:read('a')
f:close()
local commands={
  Tools="_RS7d3c_90d3849c9a49c3308d1aec98c8e997ec6c805029",
  Quantize="_RS7d3c_6171f94b1f8ea1e8b2c72db2d582d0305911f57d",
  Connect="_RS7d3c_12becc22a4b54be0a12f4a7b1f1a21636fb95eb4",
  Chop="_RS7d3c_58e1af764de104f36fdda210058fe5ec0546131d",
  Glue="_RS7d3c_2853ee2dcd91f542cdacaa32ed403442a4e4c00e",
  Arp="_RS7d3c_6640fbc7634e8d495cb64a6e3048643b80b87299",
  Strum="_RS7d3c_3849a2c76df4e1df68e189660465c56cb42dbb1a",
  Velocity="_RS7d3c_880a420382db1cd5e90f6d02532b0225f47afceb",
  Humanize="_RS7d3c_97d5016410f17f5ecc2aaf061d7cac7f4920aa75",
  Flip="_RS7d3c_654dd4f3aa313acb3129f3511507fbc65a58d5bd",
  OctDown="_RS7d3c_095a3329dfe27aa7e929c3382c3e024474b46956",
  OctUp="_RS7d3c_de630e5b48a514f77f97027f574207e2efce9cd3",
}
for name,id in pairs(commands) do
  -- 第一次打开已绑定菜单的编辑器时，宿主可能先分配一个空动作号，需再检查分区中的实际动作。
  local cmd=r.NamedCommandLookup(id)
  if menu:find(id,1,true) and (cmd==0 or (r.CF_GetCommandText and r.CF_GetCommandText(32060,cmd)=='')) then
    local path=home..'/Scripts/AngelPiano/'..name..'.lua'
    if r.file_exists(path) then r.AddRemoveReaScript(true,32060,path,true) end
  end
end
