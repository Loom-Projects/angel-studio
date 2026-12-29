-- 制作页补充工具。总线仅在用户主动创建时生成，既有工程的路由和主输出不自动改写。
-- 恢复浮窗只移动当前工程及监视器工作区以外的窗口，不遍历系统应用。
local M,J=...
local R=reaper
local X={}
local presets={
 electronic={'鼓组','低频','合成器','采样'},
 pop={'主唱','叠唱','和声','伴奏'},
 orchestra={'弦乐','木管','铜管','打击乐'},
 film={'配乐','对白','环境','效果'},
 video={'口播','音乐','转场','提示音'},
 game={'起音','主体','尾音','低频'}
}
-- 只为用户选择的轨道加一个并行总线，保持原音量和路径。新发送初始静音，以免重复叠音。
-- 若选择空白工程，则生成对应工作空间的总线组。任何失败只回退本次新建的轨道。
function X.bus(p,id,fx)
 if not J.active(p) or R.GetPlayStateEx(p)~=0 then return false,'请先停止播放和录音' end
 local tracks={}
 for i=0,R.CountSelectedTracks(p)-1 do tracks[#tracks+1]=R.GetSelectedTrack(p,i) end
 if #tracks>128 then return false,'一次最多选择 128 轨' end
 local labels=#tracks==0 and (presets[id] or {'主组'}) or {id=='pop' and '人声' or id=='game' and '变体' or '选中轨'}
 local made={}
 R.Undo_BeginBlock2(p)
 local ok,why=pcall(function()
  for _,name in ipairs(labels) do
   local n=R.CountTracks(p)
   local last=n>0 and R.GetTrack(p,n-1)
   if last and R.GetTrackDepth(last)+R.GetMediaTrackInfo_Value(last,'I_FOLDERDEPTH')~=0 then error('请先闭合最后一个文件夹',0) end
   R.InsertTrackAtIndex(n,false)
   local dest=assert(R.GetTrack(p,n));made[#made+1]=dest
   assert(R.GetSetMediaTrackInfo_String(dest,'P_NAME','BUS · '..name,true))
   R.SetTrackColor(dest,R.ColorToNative(172,53,79)|0x1000000)
   R.SetMediaTrackInfo_Value(dest,'B_MUTE',1)
   if fx then
    -- 插件不可用时整批回滚，避免把缺少处理器的干声发送当成效果返回。
    local chain=id=='orchestra' and {'JS: AngelHall/AngelHall.jsfx'} or {'ReaEQ (Cockos)','ReaComp (Cockos)'}
    for _,plugin in ipairs(chain) do
     local idx=R.TrackFX_AddByName(dest,plugin,false,-1)
     if idx<0 then error('无法载入 '..plugin,0) end
     R.TrackFX_SetEnabled(dest,idx,false)
    end
   end
   for _,tr in ipairs(tracks)do
    local send=R.CreateTrackSend(tr,dest)
    assert(send>=0 and R.SetTrackSendInfo_Value(tr,0,send,'D_VOL',.12589254),'无法创建发送')
   end
  end
 end)
 if not ok then for i=#made,1,-1 do R.DeleteTrack(made[i]) end end
 R.TrackList_AdjustWindows(false);R.UpdateArrange()
 R.Undo_EndBlock2(p,'安格尔 · 新建并行总线',-1)
 return ok,ok and ('新增 '..#made..' 条总线，已静音。核对发送和效果后启用。') or tostring(why)
end
-- 原生窗口位置使用与 REAPER 视口同一坐标系。仅修复标题区已不可达的窗口。
-- 在多屏仍在用时保留其原位置，包括位于主屏左侧的负坐标。
function X.recover(p)
 if not R.JS_Window_GetRect or not R.JS_Window_SetPosition or not R.my_getViewport then return false,'需要 JS 扩展和宿主视口接口' end
 if not J.active(p) then return false,'录音中暂不调整窗口' end
 local count,seen=0,{}
 local ok,x,y,x2,y2=R.JS_Window_GetRect(R.GetMainHwnd())
 if not ok then return false,'无法定位主窗口' end
 local l,t,bottomX,bottomY=R.my_getViewport(x,y,x2,y2,x,y,x2,y2,true)
 local function move(h)
  if not h or seen[h] then return end
  seen[h]=true
  local yes,a,b,c,d=R.JS_Window_GetRect(h)
  if not yes or c<=a or d<=b then return end
  local u,v,w,z=R.my_getViewport(a,b,c,d,a,b,c,b+24,true)
  if b>=v-4 and b<=z-14 and a<w-28 and c>u+28 then return end
  local n=(count%6)*18+12
  local width=math.min(c-a,bottomX-l-n)
  local height=math.min(d-b,bottomY-t-n)
  if width>0 and height>0 and R.JS_Window_SetPosition(h,l+n,t+n,width,height) then count=count+1 end
 end
 for i=-1,R.CountTracks(p)-1 do
  local tr=i==-1 and R.GetMasterTrack(p) or R.GetTrack(p,i)
  for j=0,R.TrackFX_GetCount(tr)-1 do move(R.TrackFX_GetFloatingWindow(tr,j)) end
 end
 for i=0,R.CountMediaItems(p)-1 do
  local tk=R.GetActiveTake(R.GetMediaItem(p,i))
  if tk then for j=0,R.TakeFX_GetCount(tk)-1 do move(R.TakeFX_GetFloatingWindow(tk,j)) end end
 end
 local deck=R.JS_Window_Find('安格尔   ◆   SPIDER LILY STAGE',true)
 -- 掌机窗口可能还属于另一个 REAPER 实例。只允许移动已证实属于当前主窗口的浮窗。
 if deck and R.JS_Window_GetParent(deck)==R.GetMainHwnd() and R.DockIsChildOfDock(deck)<0 then move(deck) end
 return true,'已找回 '..count..' 个浮窗'
end
-- 画面版本的头尾同步点保留秒、帧率、路径及素材起点，避免同名不同目录被混淆。
function X.picture(p,id)
 if not J.active(p) or R.CountSelectedMediaItems(p)~=1 then return false,'请选择一个视频或口播片段' end
 local it=R.GetSelectedMediaItem(p,0)
 local tk=R.GetActiveTake(it)
 if not tk or R.TakeIsMIDI(tk) then return false,'请选音视频片段' end
 local source=R.GetMediaItemTake_Source(tk)
 local path=source and R.GetMediaSourceFileName(source,'') or ''
 if path=='' then return false,'没有外部素材路径' end
 local a=R.GetMediaItemInfo_Value(it,'D_POSITION')
 local b=a+R.GetMediaItemInfo_Value(it,'D_LENGTH')
 local name=('%.3f – %.3f s  ·  %g fps  ·  源 %.3f s  × %.4f  ·  %s'):format(a,b,R.TimeMap_curFrameRate(p),
  R.GetMediaItemTakeInfo_Value(tk,'D_STARTOFFS'),R.GetMediaItemTakeInfo_Value(tk,'D_PLAYRATE'),path)
 return J.add(p,id,'画面版本',name,a)
end
return X
