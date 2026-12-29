-- Services belong to the workspace, including when its sidebar or deck is hidden.
local M=...
local r=reaper
local S={}
local function pref(k,d,limit)
  local n=tonumber(M.settings(k))
  if n and n%1==0 and n>=0 and n<=limit then return n end
  return d
end
local art={'首页','彼岸花','立绘','半身'}
local day={'关闭','17%','28%','39%'}
local night={'关闭','6%','10%','15%'}
local dll=M.root..'/Scripts/AngelStage/assets/AngelCanvas.dll'
local api={}
for _,name in ipairs({'Stage','Wings','Sing','Wink','Midnight','Soft','Normal','Bright','Dim','Dusk','Glow',
 'Detach','Playback','PlaybackEnd','Ruler','RulerQuiet','RulerOff','PianoPlay','PianoStop','FocusLight','FocusDark','FoldedLight','FoldedDark','ClearTab'}) do
 local fn,why=package.loadlib(dll,name)
 if not fn then S.error='背景模块未加载 · '..tostring(why);break end
 api[name]=fn
end
local keys={'Stage','Wings','Sing','Wink'}
local function set(k,v)
 M.settings(k,v)
 S.nextPaint=0
end
-- 主题包的原值优先。仅用户主动指定时覆盖绘制模式的透明度字节，保留混合模式和红色色相。
-- 选区与鼠标框选是两项原生参数，与第五轨等选中轨道的高亮完全独立。
local opacityTitles={'跟随主题','5%','8%','10%','12%','16%','20%'}
local alpha={0,13,20,26,31,41,51}
local overlays={{'timesel_drawmode','时间选区'},{'marquee_drawmode','鼠标框选'}}
local held={}
local function overlayKey(name)return (S.dark and 'night_' or 'day_')..name end
function S.selection(path,closing)
 if not r.GetThemeColor or not r.SetThemeColor then return end
 local changed=false
 for _,pair in ipairs(overlays) do
  local name=pair[1]
  local want=S.theme and not closing and pref(overlayKey(name),0,#alpha-1) or 0
  local state=held[name]
  -- 换主题时 REAPER 自行载入该主题的原值。不得拿旧主题的值覆盖新主题。
  if state and state.path~=path then held[name]=nil;state=nil end
  if state or want~=0 then
   local live=r.GetThemeColor(name,0)
   if live and live>=0 then
    if state and state.last~=live then
     -- 主题编辑器刚做的实时修改优先。相同的偏好不在每次刷新时与编辑器争写。
     held[name]=nil;state=nil
     if not closing and want~=0 then set(overlayKey(name),0);want=0 end
    end
    local base=state and state.base or live
    local target=want>0 and ((base & ~0xff00) | (alpha[want+1]<<8)) or base
    if live~=target then r.SetThemeColor(name,target,0);changed=true end
    if want==0 then held[name]=nil
    elseif r.GetThemeColor(name,0)==target then held[name]={path=path,base=base,last=target} end
   end
  end
 end
 if changed then r.UpdateArrange() end
end
function S.paint(now)
 if S.error then return end
 if now>=(S.nextPaint or 0) then
  S.nextPaint=now+.25
  local path=M.norm(r.GetLastColorThemeFile())
  S.dark=path:find('angelspiderlilystage_night.reapertheme',1,true)~=nil
  S.theme=S.dark or path:find('angelspiderlilystage.reapertheme',1,true)~=nil
  S.selection(path,false)
  local level=S.theme and pref(S.dark and 'nightLevel' or 'dayLevel',3,3) or 0
  local image=S.dark and 'Midnight' or keys[1+pref('canvasArt',0,3)]
  local opacity=(S.dark and {'Dim','Dusk','Glow'} or {'Soft','Normal','Bright'})[level]
  local signature=level>0 and image..opacity or ''
  if S.paintKey~=signature then
   if S.moving then api.PlaybackEnd();S.moving=false end
   if level>0 then api[image]();api[opacity]() else api.Detach() end
   S.paintKey=signature;S.levelKey=opacity
  end
  local ruler='RulerOff'
  if S.theme and M.settings('ruler')~='0' then
   ruler=(r.CountProjectMarkers(0)>0 or r.CountTempoTimeSigMarkers(0)>0) and 'RulerQuiet' or 'Ruler'
  end
  if S.ruler~=ruler then api[ruler]();S.ruler=ruler end
  S.pianoEnabled=S.theme and M.settings('piano')~='0'
 end
 if S.paintKey~='' and S.levelKey and now>=(S.checkRange or 0) then
  S.checkRange=now+.05
  local first,last=r.GetSet_LoopTimeRange2(0,false,false,0,0,false)
  if first~=S.startTime or last~=S.endTime then
   S.startTime,S.endTime=first,last
   S.refreshRange=now+.055
  elseif S.refreshRange and now>S.refreshRange then
   api[S.levelKey]()
   S.refreshRange=nil
  end
 end
 local state=r.GetPlayState()
 if S.paintKey~='' and (state&5)~=0 and (state&2)==0 then api.Playback();S.moving=true
 elseif S.moving then api.PlaybackEnd();S.moving=false end
 local e=S.pianoEnabled and (state&7)==1 and r.MIDIEditor_GetActive()
 if e and r.MIDIEditor_GetMode(e)==0 then api.PianoPlay();S.piano=true
 elseif S.piano then api.PianoStop();S.piano=false end
end

-- 新笔记标志由工作台绘制。过去的版本直接改 P_NAME，会使按轨名识别的乐器失配。
-- 只清理由本工作台打上所有权标签的旧前缀，用户自有的同形名称不能动。
local function cleanupTags()
 local p=r.EnumProjects(-1,'')
 if r.GetPlayStateEx(p)~=0 then return end
 local get=r.GetSetMediaTrackInfo_String
 local prefix='📝 '
 local tag='P_EXT:AngelWorkspaceNotePrefix'
 local changed=0
 for i=0,r.CountTracks(p)-1 do
  local tr=r.GetTrack(p,i)
  local _,own=get(tr,tag,'',false)
  local _,name=get(tr,'P_NAME','',false)
  if own=='1' and name:sub(1,#prefix)==prefix then
   if changed==0 then r.Undo_BeginBlock2(p) end
   changed=changed+1
   if get(tr,'P_NAME',name:sub(#prefix+1),true) then get(tr,tag,'',true) end
  end
 end
 if changed>0 then r.Undo_EndBlock2(p,'安格尔 · 整理旧笔记标志',-1) end
end
-- 工作台接管原有三处入口的生命周期。授权由当前 Profile 的原生扩展持有，
-- 工作台只按需读取命令状态；读/预览永不切成写权限，自动模式另有本机确认。
local modes={'关闭','只读与预览','逐批确认','自动写入'}
local grants={'off','read','ask','auto'}
function S.bind(W,H,F,G)
 local hub=dofile(M.root..'/Scripts/AngelStage/hub.lua')
 hub.start(M,W,H,F,G)
 S.mcp=hub
 S.workspace=W
end
local function mode()
 if S.mcp then
  local id=S.mcp.mode()
  for i,v in ipairs(grants) do if v==id then return i-1 end end
 end
 return -1
end
function S.connect(want)
 if S.mcp and grants[want+1] then S.mcp.set(grants[want+1]) end
end
local function pick(I,c,title,items,index)
 -- 选项按实际字号分配宽度，给右侧标签留足位置。
 local h=I.GetTextLineHeight(c)
 I.SetNextItemWidth(c,math.max(4*h, math.min(8*h,I.GetContentRegionAvail(c)-I.CalcTextSize(c,title)-h)))
 if I.BeginCombo(c,title,items[index+1]) then
  for i,s in ipairs(items) do
   if I.Selectable(c,s,i-1==index) then index=i-1 end
  end
  I.EndCombo(c)
 end
 return index
end
function S.controls(I,c)
 I.Separator(c)
 if S.error then I.TextWrapped(c,S.error)
 else
  if not S.dark then
   local old=pref('canvasArt',0,3)
   local nextArt=pick(I,c,'编排背景',art,old)
   if old~=nextArt then set('canvasArt',nextArt) end
  end
  local k=S.dark and 'nightLevel' or 'dayLevel'
  local old=pref(k,3,3)
  local value=pick(I,c,S.dark and '夜间背景' or '日间强度',S.dark and night or day,old)
  if old~=value then set(k,value) end
  if S.theme then
   for _,pair in ipairs(overlays) do
    local key=overlayKey(pair[1])
    local before=pref(key,0,#alpha-1)
    local after=pick(I,c,pair[2],opacityTitles,before)
    if before~=after then set(key,after) end
   end
  end
  for _,pair in ipairs({{'ruler','星空标尺'},{'piano','钢琴窗平滑播放线'}}) do
   local ch,v=I.Checkbox(c,pair[2],M.settings(pair[1])~='0')
   if ch then set(pair[1],v and 1 or 0) end
  end
 end
 local ch,v=I.Checkbox(c,'显示笔记图标',M.settings('notePrefix')~='0')
 if ch then set('notePrefix',v and 1 or 0) end
 if I.Button(c,'整理旧笔记前缀',-1) and r.MB('停止走带后，仅清除旧工作台自动添加的前缀。可撤销。','安格尔',4)==6 then cleanupTags() end
 I.Separator(c)
 local cur=mode()
 if cur<0 then I.TextWrapped(c,'MCP 扩展未就绪，请检查安装或重新绑定')
 else
  local target=pick(I,c,'MCP 权限',modes,cur)
  if target~=cur then S.connect(target) end
 end
 if S.mcp then
  if I.Button(c,'连接状态') then S.mcp.status() end
  I.SameLine(c)
  if I.Button(c,'最近请求') then S.mcp.tasks() end
  if I.Button(c,'AI 任务与撤销',-1) then
   -- 任务页使用掌机自己的 gfx 上下文。只发送短时请求，避免跨 Lua 状态复用窗口句柄。
   r.SetExtState('Angel.Studio','openTask',tostring(r.time_precise()),false)
   S.workspace.deckShow()
  end
  I.TextWrapped(c,'Codex · angel-studio-2')
 end
 I.Separator(c)
end
function S.tick()
 local now=r.time_precise()
 if S.mcp and S.mcp.tick then
  -- 即使客户端文件临时被占用，也保留编排、笔记和其他工作台服务。
  local ok=pcall(S.mcp.tick)
  if not ok then S.mcp.lastError=now end
 end
 S.paint(now)

end
function S.tabButton(needed,focus)
 if S.error then return false end
 if not needed then
  if S.placed then api.ClearTab();S.placed=false end
  return false
 end
 api[(focus and 'Focus' or 'Folded')..(S.dark and 'Dark' or 'Light')]()
 S.placed=true
 local h=r.JS_Window_FindChildByID(r.GetMainHwnd(),0xA276)
 if h and r.JS_Window_GetTitle(h)=='Angel.Workspace.Restore' then
  api.ClearTab();S.placed=false;return true
 end
 return false
end

function S.close()
 S.selection(M.norm(r.GetLastColorThemeFile()),true)
 if S.placed then api.ClearTab() end
 if S.mcp and S.mcp.close then S.mcp.close() end
 if not S.error then
  if S.piano then api.PianoStop() end
  if S.moving then api.PlaybackEnd() end
  api.RulerOff();api.Detach()
 end
end
return S
