-- 安格尔管弦 · 按住独听。由工作台当前手势借用选中轨的原生就地独奏，不写自动化、
-- 不清其他轨的独奏，不发送 MIDI。关闭侧栏、鼠标离开、切标签、异常或退出都经 stop 释放。
local R=...
local P={}
local held
local function trackOK(p,tr)
 return R.ValidatePtr(p,'ReaProject*') and R.ValidatePtr2(p,tr,'MediaTrack*')
end
-- 只释放仍为本次设置的值。轨道被删、工程被关、用户手工改成其它模式时，绝不写回旧快照。
function P.stop()
 local s=held
 held=nil
 if not s or not R.ValidatePtr(s.p,'ReaProject*') then return end
 for _,v in ipairs(s.tracks) do
  if trackOK(s.p,v.tr) and R.GetTrackGUID(v.tr)==v.guid and R.GetMediaTrackInfo_Value(v.tr,'I_SOLO')==2 then
   R.SetMediaTrackInfo_Value(v.tr,'I_SOLO',0)
  end
 end
 R.TrackList_AdjustWindows(false)
end
-- 空选择、录音、已有独奏和写自动化时不接管。只检查所选轨及其它独奏，拒绝半套成功。
function P.start(p)
 if held or R.EnumProjects(-1,'')~=p or R.GetPlayStateEx(p)&4~=0 then return false,'请结束录音或上一次独听' end
 local override=R.GetGlobalAutomationOverride and R.GetGlobalAutomationOverride() or -1
 local tracks={}
 for i=0,R.CountTracks(p)-1 do
  local tr=R.GetTrack(p,i)
  if R.GetMediaTrackInfo_Value(tr,'I_SOLO')~=0 then return false,'保留已有独奏，请先手动解除' end
  if R.IsTrackSelected(tr) then
   if (override>=0 and override or R.GetTrackAutomationMode(tr))>1 then return false,'请先退出自动化写入' end
   tracks[#tracks+1]={tr=tr,guid=R.GetTrackGUID(tr)}
  end
 end
 if #tracks==0 then return false,'请先选中声部' end
 held={p=p,tracks=tracks}
 for _,v in ipairs(tracks) do
  if not R.SetMediaTrackInfo_Value(v.tr,'I_SOLO',2) or R.GetMediaTrackInfo_Value(v.tr,'I_SOLO')~=2 then
   P.stop();return false,'独听未生效，已释放本次操作'
  end
 end
 R.TrackList_AdjustWindows(false)
 return true
end
function P.touch(p)
 if not held then return end
 if p~=held.p or R.EnumProjects(-1,'')~=p or R.GetPlayStateEx(p)&4~=0 or R.CountSelectedTracks(p)~=#held.tracks then P.stop();return end
 for _,v in ipairs(held.tracks) do
  if not trackOK(p,v.tr) or not R.IsTrackSelected(v.tr) or R.GetMediaTrackInfo_Value(v.tr,'I_SOLO')~=2 then P.stop();return end
 end
 held.alive=true
end
function P.endFrame()
 if not held then return end
 if not held.alive then P.stop() else held.alive=nil end
end
-- 只接受一次新的左键按下事件。焦点回来时即使鼠标仍按着，也不能再次抢占走带或混音。
function P.draw(p,I,c,btn,msg)
 btn('按住独听',held~=nil,-1,nil,nil,'可多选声部，按住临时就地独奏，移出或松开恢复。已有独奏时保留原状')
 if not I.IsItemHovered(c) or not I.IsItemActive(c) or not I.IsMouseDown(c,0)
  or not I.IsWindowFocused(c,I.FocusedFlags_RootAndChildWindows()) then return end
 if I.IsItemActivated(c) then
  local ok,why=P.start(p)
  if not ok then msg(why) end
 end
 P.touch(p)
end
return P
