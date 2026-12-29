-- 安格尔 2.3 · 工作台共享的成曲范围。只读活动工程，绝不重设时间选区或替作者决定导出边界。
-- 同一修订中乐段、编曲、成品和 MCP 共用一份秒数快照，缓存不持有轨道或媒体指针。
local R=reaper
local S={}
local last
function S.get(p,force)
 local rev=R.GetProjectStateChangeCount and R.GetProjectStateChangeCount(p)
 local host=R.GetProjectLength and R.GetProjectLength(p) or 0
 local count=R.CountMediaItems and R.CountMediaItems(p)
 -- 宿主一次脚本调用内可能尚未递增修订号，显式交付检查重读，绘制另查长度与对象数。
 if not force and rev and last and last.project==p and last.rev==rev and last.count==count
    and last.value.host_end==host then return last.value end
 local x={host_end=host,song_end=host,rehearsals=0,active=0}
 -- 旧宿主或无媒体的只读测试适配器无法识别标记，回落到宿主范围，不能猜测某个静音片段属于排练。
 if not R.CountMediaItems or not R.GetSetMediaItemInfo_String then return x end
 local tail=0
 for i=0,count-1 do
  local it=R.GetMediaItem(p,i)
  local _,tag=R.GetSetMediaItemInfo_String(it,'P_EXT:AngelPatternRehearsal1','',false)
  if tag=='1' then
   x.rehearsals=x.rehearsals+1
   if R.GetMediaItemInfo_Value(it,'B_MUTE')==0 then x.active=x.active+1 end
  else
   tail=math.max(tail,R.GetMediaItemInfo_Value(it,'D_POSITION')+R.GetMediaItemInfo_Value(it,'D_LENGTH'))
  end
 end
 if x.rehearsals>0 then
  -- 保留作者的留白、尾奏和正式区域。未标记媒体即使静音也不能认定为废稿。
  if R.CountProjectMarkers and R.EnumProjectMarkers3 then
   local n=R.CountProjectMarkers(p)
   for i=0,n-1 do
    local ok,region,_,b=R.EnumProjectMarkers3(p,i)
    if ok~=0 and region and b then tail=math.max(tail,b) end
   end
  end
  x.song_end=tail
 end
 last={project=p,rev=rev,count=count,value=x}
 return x
end
-- 工程关闭后，宿主可能复用同一个指针和修订号。
function S.forget(p) if last and last.project==p then last=nil end end
return S
