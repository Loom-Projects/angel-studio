local M,H=...
local r=reaper
local W={owned={},tabs={},deck=false,rea=false}
function W.alive(key) return r.time_precise()-(tonumber(r.GetExtState(M.ns,key)) or -100)<1.3 end
function W.script(path)
 local cmd=r.AddRemoveReaScript(true,0,M.root..'/Scripts/'..path,true)
 assert(cmd and cmd>0,'无法注册 '..path)
 r.Main_OnCommand(cmd,0)
end
-- Resolve the native mixer by its child class, independently of the language pack.
local function stage(key,value)
 r.SetExtState(M.ns,'deck'..key,value or '',false)
end
local function mixer()
 local child=r.JS_Window_FindChild(r.GetMainHwnd(),'master',true)
 if child and r.JS_Window_GetClassName(child)=='REAPERMCPDisplay' then
  return r.JS_Window_GetParent(child)
 end
end
local function unit()
 local win=r.JS_Window_FindChild(r.GetMainHwnd(),'安格尔   ◆   SPIDER LILY STAGE',true)
 if win and r.JS_Window_GetClassName(win)=='Lua_LICE_gfx_standalone' then return win end
end
local function ensureMixer()
 local hwnd=mixer()
 if not hwnd and r.GetToggleCommandState(40078)==0 then
  r.Main_OnCommand(40078,0)
  W.mixerOwned=true
  hwnd=mixer()
 end
 return hwnd
end
local function seat()
 local hwnd=ensureMixer()
 local id=hwnd and r.DockIsChildOfDock(hwnd) or -1
 if not id or id<0 then id=0 end
 return 'mixer'..id
end
function W.deckShow(page)
 if not W.autoDeck then
  W.deckOwned=not W.alive('deckAlive') or r.GetExtState(M.ns,'deckTarget')=='hide'
  W.autoDeck=true
 end
 if page or r.GetExtState(M.ns,'deckTarget')=='hide' then stage('Target',page) end
 local dock=seat()
 stage('Seat',dock)
 if W.alive('deckAlive') then
  local win=unit()
  if win then r.DockWindowActivate(win) end
 elseif not W.deckAt or r.time_precise()-W.deckAt>1.5 then
  W.deckAt=r.time_precise();W.script('AngelStage/Main.lua')
 end
 W.mixing=false
end
function W.releaseDeck()
 if not W.autoDeck then return end
 if W.deckOwned and W.alive('deckAlive') then stage('Target','hide') end
 if W.mixerOwned then
  local hwnd=mixer()
  if hwnd and r.GetToggleCommandState(40078)==0 then r.DockWindowActivate(hwnd) end
  if r.GetToggleCommandState(40078)==1 then r.Main_OnCommand(40078,0) end
 end
 stage('Seat','')
 W.autoDeck=false;W.deckOwned=false;W.deckAt=nil;W.mixerOwned=nil
end
function W.setDeck(want)
 if want then W.deckShow() else W.releaseDeck() end
end
function W.mix()
 local win=ensureMixer()
 if win then r.DockWindowActivate(win) end
 W.mixing=r.GetToggleCommandState(40078)==1
end
function W.fold(fold)
 r.SetExtState(M.ns,'folded',fold and '1' or '0',false)
end
-- REAPER manages docker visibility and retains the original tabs and sizes.
function W.focus(value)
 if value==W.focused then return end
 if value then
  if r.GetToggleCommandState(40279)~=1 then return end
  r.Main_OnCommand(40279,0)
  W.focused=r.GetToggleCommandState(40279)==0
 else
  if W.focused and r.GetToggleCommandState(40279)==0 then r.Main_OnCommand(40279,0) end
  W.focused=false
 end
 r.SetExtState(M.ns,'focusMode',W.focused and '1' or '0',false)
end
function W.follow()
 if W.focused and r.GetToggleCommandState(40279)~=0 then W.focus(false) end
 W.mixing=r.GetToggleCommandState(40078)==1
 if r.time_precise()>=(W.nextDeck or 0) then
  W.nextDeck=r.time_precise()+.22
  local w=W.alive('deckAlive') and unit()
  W.deckActive=w and r.JS_Window_IsVisible(w) or false
 end
end

function W.toggle(cmd,want)
 local s=r.GetToggleCommandStateEx(0,cmd)
 local managed=cmd==50124 or cmd==50125
 local key='managed_dock_'..cmd
 if managed and M.settings(key)=='1' then W.owned[cmd]=true end
 if want and s==0 then r.Main_OnCommand(cmd,0);W.owned[cmd]=true
 elseif not want and W.owned[cmd] then
  if s==1 then r.Main_OnCommand(cmd,0) end
  W.owned[cmd]=nil
 end
 if managed then
  local state=W.owned[cmd] and '1' or '0'
  if M.settings(key)~=state then M.settings(key,state) end
 end
end

function W.technical(want)
 -- 公开源码不再随附 Reaticulate。缺少可选脚本时跳过注册，避免切换管弦工作空间触发断言。
 if want and not r.file_exists(M.root..'/Scripts/Reaticulate/actions/Reaticulate_Main.lua') then
  W.wantRea=false
  return
 end
 W.wantRea=not not want
 if want and W.quitting then return end
 if want and not W.alive('reaAlive') and (not W.reaAt or r.time_precise()-W.reaAt>2) then
  r.SetExtState(M.ns,'reaDock','left',false)
  W.script('Reaticulate/actions/Reaticulate_Main.lua'); W.rea=true;W.reaAt=r.time_precise()
 elseif not want and W.rea then
  if W.alive('reaAlive') then r.SetExtState('reaticulate','command','quit=0',false);W.quitting=r.time_precise()
  else W.cancelPending=r.time_precise() end
  W.rea=false
 end
end
function W.service()
 if W.cancelPending then
  if W.wantRea or r.time_precise()-W.cancelPending>2 then W.cancelPending=nil
  elseif W.alive('reaAlive') then W.cancelPending=nil;W.rea=true;W.technical(false) end
 end
 if W.quitting and not W.alive('reaAlive') then
  W.quitting=nil;W.reaAt=nil
  if W.wantRea then W.technical(true) end
 end
end
function W.apply(p,profile)
 if not profile or not profile.listed then return false,'未知配置' end
 if r.GetPlayState()&4~=0 then return false,'录音中，暂不切换' end
 if r.EnumProjects(-1,'')~=p then return false,'工程已切换' end
 if W.focused then W.focus(false) end
 local slot=tonumber(M.settings('window_'..profile.id)) or 0
 if slot%1==0 and slot>=1 and slot<=10 then r.Main_OnCommand(40453+slot,0) end
 local d=profile.dock
 local function has(a,n)for _,x in ipairs(a)do if x:find(n,1,true) then return true end end end
 local localConfig=M.norm(M.dir)==M.norm(M.root..'/Scripts/AngelWorkspace/')
 W.toggle(50124,(not localConfig and profile.id=='electronic') or has(d.left,'媒体浏览器') or has(d.left,'素材'))
 W.toggle(50125,has(d.right,'视频'))
 W.technical(has(d.left,'技法'))
 W.capture=has(d.top,'Sampler') or false
 W.id=profile.id;W.profile=profile;M.use(p,profile.id)
 if localConfig then W.setDeck(has(d.bottom,'掌机')) end
 return true
end
-- 空轨骨架也供书房静态解析，保持一行一组，不引用真实工程或插件状态。
local templates={
 ['管弦编制']={'木管','铜管','打击乐','弦乐'},
 ['室内乐']={'小提琴','中提琴','大提琴','钢琴'},
 ['电子编曲']={'鼓组','贝斯','和声','合成器主奏','采样返回','过门'},
 ['声音设计']={'输入素材','起音','主体','低频','空间尾音','重采样'},
 ['流行 · 真人录唱']={'参考','导唱','主唱','叠唱 L','叠唱 R','和声','鼓','贝斯','和声乐器','主奏'},
 ['术曲 · 歌声合成']={'主旋律 MIDI','歌词草稿','歌声工程引用','主唱打印','和声打印','鼓','贝斯','伴奏','音效返回'},
 ['分场写作']={'画面','对白','参考音乐','草稿','乐团','音效'},
 ['全片总览']={'全片画面','对白','参考','配乐 A','配乐 B','转场'},
 ['品牌短片']={'画面','对白','音乐','转场','片尾标识'},
 ['口播视频']={'画面','口播','音乐底','提示音'},
 ['音效分层']={'起音','主体','材质','低频','尾音'},
 ['批量变体']={'源素材','变体 A','变体 B','变体 C','变体 D'}
}
function W.create(profile,name,first)
 if r.GetPlayState()&4~=0 then return nil,'录音中' end
 local path=M.root..'/ProjectTemplates/'..name..'.rpp'
 local spec=templates[name]
 if not spec and name~='空工程' and not r.file_exists(path) then return nil,'缺少模板 '..name end
 local previous,oldpath=r.EnumProjects(-1,'')
 local reuse=first and oldpath=='' and r.CountTracks(previous)==0 and r.IsProjectDirty(previous)==0
 if not reuse then r.Main_OnCommand(41929,0) end
 local p,file=r.EnumProjects(-1,'')
 if (not reuse and p==previous) or file~='' or r.CountTracks(p)~=0 then return nil,'未能创建干净标签，已停止' end
 if spec then
  r.Undo_BeginBlock2(p)
  for i,n in ipairs(spec) do
   r.InsertTrackAtIndex(i-1,false)
   local tr=r.GetTrack(p,i-1)
   r.GetSetMediaTrackInfo_String(tr,'P_NAME',n,true)
   local palette={{207,83,102},{204,153,84},{77,153,154},{93,125,176}}
   local c=palette[math.floor((i-1)/2)%4+1]
   r.SetTrackColor(tr,r.ColorToNative(table.unpack(c))|0x1000000)
  end
  r.SetOnlyTrackSelected(r.GetTrack(p,0));r.TrackList_AdjustWindows(false)
  r.Undo_EndBlock2(p,'安格尔 · '..name,-1)
 elseif name~='空工程' then
  r.Main_openProject('template:'..path)
  p,file=r.EnumProjects(-1,'')
  if file~='' or (not reuse and p==previous) or r.CountTracks(p)==0 then return nil,'模板加载未完成' end
 end
 M.set(p,'profile',profile.id)
 return p
end
return W
