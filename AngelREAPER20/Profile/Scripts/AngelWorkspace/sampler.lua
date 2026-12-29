local M,W=...
local r=reaper
local G={}
local function put(k,v)r.SetExtState(M.ns,'bb_'..k,tostring(v),false)end
local function get(k)return r.GetExtState(M.ns,'bb_'..k)end
local function master()return r.GetMasterTrack(0)end
function G.locate(monitorOnly)
 local found={}
 local function check(tr,monitor)
  local i=r.TrackFX_AddByName(tr,'Global Sampler',monitor,0)
  if i>=0 then
   for n=0,(monitor and r.TrackFX_GetRecCount(tr) or r.TrackFX_GetCount(tr))-1 do
    local idx=monitor and n|0x1000000 or n
    local _,name=r.TrackFX_GetFXName(tr,idx)
    if name:find('Global Sampler',1,true) then
     found[#found+1]={tr=tr,id=idx,monitor=monitor,on=not r.TrackFX_GetOffline(tr,idx) and r.TrackFX_GetEnabled(tr,idx)}
    end
   end
  end
 end
 check(master(),true)
 if monitorOnly then return found end
 check(master(),false)
 for i=0,r.CountTracks(0)-1 do check(r.GetTrack(0,i),false)end
 return found
end
function G.inspect(monitorOnly)
 local fx=G.locate(monitorOnly)
 G.fx=fx[1];G.multi=#fx>1
 G.enabled=G.fx and G.fx.on and not G.multi
 put('enabled',G.enabled and 1 or 0)
end
function G.enable()
 if r.GetPlayState()&4~=0 then return false,'录音中，暂不改变监听链' end
 G.inspect()
 if G.multi then return false,'检测到多个采样器，先检查工程与监听链' end
 if G.fx then
  if G.enabled then return true end
  if not G.fx.monitor or r.TrackFX_GetOffline(G.fx.tr,G.fx.id) then return false,'请手动检查采样器的离线或旁通状态' end
  r.TrackFX_SetEnabled(G.fx.tr,G.fx.id,true)
 else
  local i=r.TrackFX_AddByName(master(),'JS: Global Sampler',true,-1)
  if i<0 then return false,'未找到 BirdBird JSFX，请重新扫描效果器' end
 end
 G.inspect()
 if not G.enabled then return false,'请在监听 FX 确认 Global Sampler 已启用' end
 r.gmem_attach('BB_Sampler');r.gmem_write(13,0)
 return true
end
function G.stop()
 if r.GetPlayState()&4~=0 then return end
 G.inspect(true)
 if G.enabled and G.fx.monitor then
  r.gmem_attach('BB_Sampler');r.gmem_write(10,0)
  r.TrackFX_SetEnabled(G.fx.tr,G.fx.id,false);G.inspect()
 end
end
function G.close()
 if G.session and G.session==get('session') then put('open',0) end
 G.visible=false
end
function G.show()
 if not r.APIExists('JS_ReaScriptAPI_Version') or not r.APIExists('CF_GetSWSVersion') then G.error='缺少 SWS 或 JS_ReaScriptAPI';W.capture=false;return end
 if not r.file_exists(M.root..'/Scripts/BirdBird/Global Sampler/BirdBird_Global Sampler.lua')then G.error='未安装 BirdBird Global Sampler';W.capture=false;return end
 G.inspect()
 G.session=r.genGuid();G.visible=true;G.error=nil
 put('session',G.session);put('open',1);put('closed','');put('error','')
 G.started=r.time_precise()
 W.script('AngelWorkspace/BirdBird.lua')
end
function G.tick()
 local now=r.time_precise()
 if G.visible and not W.capture then G.close()
 elseif not G.visible and W.capture then
  if not G.session or get('closed')==G.session or now-(tonumber(get('tick'))or -100)>1.5 then G.show() end
 elseif G.visible then
  if get('closed')==G.session or now-G.started>3 and now-(tonumber(get('tick'))or 0)>2 then
   G.error=get('error')~='' and '采样器运行异常，详见控制台' or nil
   G.close();W.capture=false
  elseif now>=(G.check or 0)then G.check=now+.8;G.inspect() end
 elseif now>=(G.check or 0)then
  G.check=now+2
  G.inspect(true)
 end
end
function G.controls(btn,same,msg,text,pal)
 if W.capture then
  if btn('收起采样器') then W.capture=false end
  same()
  if G.multi then text('多个实例',pal.red)
  elseif not G.enabled then
   if btn('启用采样','go') and r.MB('在安格尔 2.0 的监听 FX 加入或启用 BirdBird Global Sampler。它将循环缓存最近 60 秒的监听输出，切换工作空间后仍在后台运行。可用「停用采样」旁通。','安格尔 · Global Sampler',4)==6 then
    local ok,why=G.enable();if not ok then msg(why)end
   end
  elseif G.fx.monitor then
   if btn('停用采样')then G.stop()end
  else text('工程内实例',pal.gold) end
 else
  if W.id=='electronic' or W.id=='game' then
   if btn('显示采样器')then W.capture=true end
   if G.enabled and G.fx.monitor then same();if btn('停用采样')then G.stop() end end
  elseif G.enabled and G.fx.monitor then
   if btn('停用后台采样')then G.stop()end
  end
 end
 if G.error then text(G.error,pal.red) end
end
return G
