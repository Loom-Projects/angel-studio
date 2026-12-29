-- Live REAPER timeline. Navigation never adds markers or overwrites a project.
local I,c,W=...
local r=reaper
local H={}
local titles={orchestra='管弦   /   拍号与配器',pop='流行／术曲   /   曲式',film='影视配乐   /   命中点',video='视频配乐   /   交付时间'}
local function barAt(p,t)
 local _,measure,num,_,denom=r.TimeMap2_timeToBeats(p,t)
 return ('第 %d 小节    ·    %d / %d    ·    %.1f BPM'):format(measure+1,num,denom,r.TimeMap_GetDividedBpmAtTime(t))
end
function H.draw(p,dock,btn,same,text,pal)
 local label=titles[W.id]
 if not label then H.last=nil;return end
 if H.last~=W.id then H.last=W.id;H.closed=false;dock(3,2) end
 if H.closed then return end
 local visible,open=I.Begin(c,'安格尔 · 段落导航###angelTimeline',true,I.WindowFlags_NoScrollbar())
 if visible then
  local play=r.GetPlayStateEx(p)&1==1
  local t=play and r.GetPlayPositionEx(p) or r.GetCursorPositionEx(p)
  local screen=W.id=='film' or W.id=='video'
  text(label,pal.gold)
  same()
  if screen then
   text(r.format_timestr_pos(t,'',5),pal.red);same()
   local fps=r.TimeMap_curFrameRate(p)
   text(('%g fps    ·    时长  %s'):format(fps,r.format_timestr_pos(r.GetProjectLength(p),'',0)),pal.muted)
  else
   text(barAt(p,t),pal.muted)
  end
  I.Separator(c)
  local n=r.CountProjectMarkers(p)
  local marker,idx=r.GetLastMarkerAndCurRegion(p,t)
  local center=math.max(idx,marker,0)
  local width=I.GetContentRegionAvail(c)
  local count=math.min(n,math.max(1,math.floor(width/132)),7)
  local start=math.max(0,math.min(center-math.floor(count/2),n-count))
  if count==0 then
   text('尚无区域或标记',pal.muted);same()
   if btn('管理段落') then r.Main_OnCommand(40326,0)end
  end
  for j=start,start+count-1 do
   local _,region,s,e,name,id=r.EnumProjectMarkers3(p,j)
   if j>start then same()end
   local selected=region and s<=t and t<e or not region and j==center
   local caption=name~='' and name or (region and '区域 ' or '标记 ')..id
   if btn(caption..'##jump'..j,selected and 'go' or false,(width-5*(count-1))/count,29) and r.GetPlayStateEx(p)&4==0 then
    r.SetEditCurPos2(p,s,true,play)
   end
   if I.IsItemHovered(c)then
    I.SetTooltip(c,caption..'    '..r.format_timestr_pos(s,'',screen and 5 or 2)..(region and ' – '..r.format_timestr_pos(e,'',screen and 5 or 2) or ''))
   end
  end
  I.End(c)
 end
 if not open then H.closed=true end
end
return H
