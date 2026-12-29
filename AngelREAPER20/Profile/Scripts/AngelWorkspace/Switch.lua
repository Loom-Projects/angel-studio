local r=reaper
local ns='AngelWorkspace2'
local last=tonumber(r.GetExtState(ns,'running')) or -100
r.SetExtState(ns,'request','Switch',false)
if r.time_precise()-last>2 then dofile(r.GetResourcePath()..'/Scripts/AngelWorkspace/main.lua') end
