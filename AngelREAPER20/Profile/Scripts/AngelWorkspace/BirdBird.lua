-- Angel 2.0 host adapter. BirdBird's Lua + JSFX remain separate, unmodified files.
local r=reaper
local root=r.GetResourcePath():gsub('\\','/')
local path=root..'/Scripts/BirdBird/Global Sampler/'
local ns='AngelWorkspace2'
local function emit(k,v)r.SetExtState(ns,'bb_'..k,tostring(v),false) end
local function state(k)return r.GetExtState(ns,'bb_'..k) end
if r.time_precise()-(tonumber(state('tick')) or -100)<1.2 then return end
local token=state('session')
local tokens=dofile(root..'/Scripts/AngelStage/assets/theme_tokens.lua')
local function rgb(s)return {r=tonumber(s:sub(2,3),16),g=tonumber(s:sub(4,5),16),b=tonumber(s:sub(6,7),16)}end
local function pen(s,a)local v=rgb(s);gfx.set(v.r/255,v.g/255,v.b/255,a or 1)end
local function themeName()return (r.GetLastColorThemeFile() or ''):lower():find('_night',1,true) and 'night' or 'day' end
local mode=themeName()
local t=tokens[mode]
local angel={border_margin=5,waveform_fill_alpha=.68,crop_region_alpha=.29,wave_fade_len=35,wave_fade_alpha_intensity=.65,
 rainbow_waveform_col=false,trail_len=33,trail_pow=3,trail_alpha=.32}
local function refresh()
 t=tokens[mode]
 angel.bg=rgb(t.bg);angel.border=rgb(t.border);angel.waveform_line=rgb(t.coral)
 angel.writer_col=rgb(t.gold);angel.crop_region=rgb(t.accent)
end
refresh()
local slot=3
for i=0,15 do if r.DockGetPosition(i)==2 then slot=i;break end end
local dock=1+slot*256
local rack=setmetatable({},{__index=r})
local display=setmetatable({},{__index=gfx,__newindex=function(obj,k,v)
 if type(v)=='function' then rawset(obj,k,v) else gfx[k]=v end
end})
local env=setmetatable({reaper=rack,gfx=display},{__index=_G})
env._G=env
local function include(file)
 local result=assert(loadfile(file,'t',env))()
 if file:match('global_resampler_lib%.lua$') then
  local get,save=env.load_settings,env.save_settings
  local original
  env.load_settings=function()
   local st=get() or {}
   original=st.theme~='theme_angel' and st.theme or 'theme_reaper_default'
   st.theme='theme_angel'
   st.waveform_zoom=tonumber(st.waveform_zoom) or 1
   st.window_state=dock
   return st
  end
  -- The stand-alone BirdBird script does not know the adapter's runtime palette.
  env.save_settings=function(st)
   if not st then return end
   local copy={}
   for k,v in pairs(st) do copy[k]=v end
   if copy.theme=='theme_angel' then copy.theme=original end
   return save(copy)
  end
  -- Do not let automatic instance management bring offline FX online or disable project instances.
  env.validate_instances=function()end
 elseif file:match('themes%.lua$') then
  local get=env.get_themes
  env.get_themes=function()
   local list=get()
   list.theme_angel=angel
   return list
  end
 end
 return result
end
env.dofile=include
local function text(s,x,y,col,size)
 gfx.setfont(9,'Microsoft YaHei UI',math.floor((size or 14)*math.max(1,math.min(1.42,gfx.w/1080))))
 pen(col);gfx.x=x;gfx.y=y;gfx.drawstr(s)
end
local notice='在右侧工作台点「启用采样」，开始回采监听输出'
local function translate(s)
 if s:find('Insert the Global Sampler',1,true) then return notice end
 return s
end
display.measurestr=function(s)return gfx.measurestr(translate(s))end
display.drawstr=function(s,...)
 if s=='Paused' then return end
 return gfx.drawstr(translate(s),...)
end
display.setfont=function(id,font,sz,fl)
 if font=='Courier New' then return gfx.setfont(id,'Microsoft YaHei UI',math.min(16,sz)) end
 return gfx.setfont(id,font,sz,fl)
end
display.showmenu=function(s)
 if s=='Insert at edit cursor' then return gfx.showmenu('插入到编辑光标') end
 if s:find('Dock Window',1,true) then
  local i=gfx.showmenu('停靠到顶部||#配色||炭黑|REAPER 默认|彩虹|紫罗兰|BirdBird 经典|安格尔 · 跟随日夜')
  if i==8 then env.swap_theme('theme_angel');return 0 end
  return i
 end
 return gfx.showmenu(s)
end
display.init=function(_,w,h)return gfx.init('安格尔  ·  Global Sampler',w,h,dock)end
display.dock=function(n,...)if n==513 then n=dock end;return gfx.dock(n,...)end
local active=false
local poll=0
local lastWrite,liveAt=-1,-100
local function frame()
 local now=r.time_precise()
 if now>=poll then
  poll=now+.25
  emit('tick',now)
  local nextMode=themeName()
  if nextMode~=mode then
   mode=nextMode;refresh()
   env.swap_theme('theme_angel')
  end
  local pos=r.gmem_read(4)
  if pos~=lastWrite then lastWrite=pos;liveAt=now end
  active=state('enabled')=='1' and r.gmem_read(5)>0
  emit('state',not active and 'off' or r.gmem_read(13)==1 and 'paused' or now-liveAt<1.2 and 'live' or 'waiting')
  emit('dock',gfx.dock(-1));emit('mode',mode)
 end
end
rack.gmem_read=function(n)
 if n==5 and not active then return 0 end
 return r.gmem_read(n)
end
display.update=function()
 if gfx.w>200 and gfx.h>48 then
  local stateName=not active and '待启用' or r.gmem_read(13)==1 and '已暂停' or r.time_precise()-liveAt>1.2 and '等待信号' or '回采中'
  pen(t.bg,.91);gfx.rect(7,6,gfx.w-14,24,1)
  pen(active and t.coral or t.sub);gfx.circle(20,18,4.2,true,true)
  text('GLOBAL SAMPLER   /   BirdBird',34,7,t.ink,14)
  local edge=34+gfx.measurestr('GLOBAL SAMPLER   /   BirdBird')+38
  if gfx.w>edge+130 then text(stateName..'  ·  60 s',edge,7,t.gold,14) end
  if active and gfx.w>990 then
   local hint='拖选取样    ·    Alt 试听    ·    Ctrl 暂停    ·    右键插入'
   text(hint,gfx.w-gfx.measurestr(hint)-16,7,t.sub,14)
  end
 end
 gfx.update()
end
local function fail(e)emit('error',tostring(e));r.ShowConsoleMsg(tostring(e)..'\n')end
rack.defer=function(fn)
 r.defer(function()
  if token~=state('session') or state('open')~='1' or r.time_precise()-(tonumber(r.GetExtState(ns,'running'))or 0)>4 then return end
  local ok,err=xpcall(function()frame();fn()end,debug.traceback)
  if not ok then fail(err)end
 end)
end
local close
rack.atexit=function(fn)close=fn end
r.atexit(function()
 if close then pcall(close) end
 if token==state('session')then
  r.gmem_write(10,0)
  emit('tick',-100);emit('closed',token)
 end
 gfx.quit()
end)
emit('tick',r.time_precise())
local ok,err=xpcall(function()include(path..'BirdBird_Global Sampler.lua')end,debug.traceback)
if not ok then fail(err)end
