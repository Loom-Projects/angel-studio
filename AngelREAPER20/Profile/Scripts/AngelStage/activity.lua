local A={span=0}
local R=reaper
local recent,events,live,clock,last,prev,refresh,cache,hold,hot
A.mode='recent'
function A.clear()
  recent,events,live,clock,last,prev,refresh,cache,hold,hot={},{},{},0,nil,nil,0,nil,{},{}
end
function A.set(span)
  if span==0 or A.span==0 then A.clear() end
  A.span=span cache=nil
end
A.clear()
local function fmt(v) return v>0 and ('%.1f'):format(20*math.log(v,10)) or '−∞' end
function A.tick(now,play,pos)
  if A.span==0 then return end
  if play&1==0 then last=nil prev=nil live={} return end
  if last and now-last<.099 then return end
  if last then clock=clock+now-last end
  if prev and (pos<prev or math.abs(pos-prev-(now-last))>.4) then live={} end
  last,prev=now,pos
  for i=0,R.CountTracks(0)-1 do
    local tr=R.GetTrack(0,i)
    local id=R.GetTrackGUID(tr)
    local l,r=R.Track_GetPeakInfo(tr,0),R.Track_GetPeakInfo(tr,1)
    local peak=math.max(l,r)
    if peak>.001 then
      recent[id]={id=id,stamp=clock,pos=pos,l=l,r=r}
      local hd=hold[id]
      if not hd or peak>math.max(hd.l,hd.r) then hold[id]={id=id,stamp=clock,pos=pos,l=l,r=r} end
      local ht=hot[id] or {id=id,count=0,l=0,r=0,pos=pos,stamp=clock}
      ht.count=ht.count+1 ht.stamp=clock ht.pos=pos
      if peak>math.max(ht.l,ht.r) then ht.l,ht.r=l,r end
      hot[id]=ht
    end
    if peak>=1 then
      local ev=live[id]
      if not ev then
        ev={id=id,l=0,r=0,pos=pos} live[id]=ev events[#events+1]=ev
        if #events>512 then local old=table.remove(events,1) if live[old.id]==old then live[old.id]=nil end end
      end
      if peak>math.max(ev.l,ev.r) then ev.pos=pos end
      ev.stamp=clock ev.l=math.max(ev.l,l) ev.r=math.max(ev.r,r)
    else live[id]=nil end
  end
  for id,v in pairs(recent) do if clock-v.stamp>30 then recent[id]=nil end end
  for id,v in pairs(hold) do if clock-v.stamp>30 then hold[id]=nil end end
  for id,v in pairs(hot) do if clock-v.stamp>30 then hot[id]=nil end end
  for i=#events,1,-1 do if clock-events[i].stamp>30 then table.remove(events,i) end end
  cache=nil
end
function A.rows(over,q)
  if A.span==0 then return {} end
  local rev=R.GetProjectStateChangeCount(0)
  if cache and cache.rev==rev and cache.over==over and cache.q==q then return cache.rows end
  local tracks,out={},{}
  for i=0,R.CountTracks(0)-1 do
    local tr=R.GetTrack(0,i)
    local _,name=R.GetTrackName(tr,'')
    tracks[R.GetTrackGUID(tr)]={n=i+1,name=name}
  end
  local src=over and events or (A.mode=='hold' and hold or A.mode=='hot' and hot or recent)
  for _,v in pairs(src) do
    local tr=tracks[v.id]
    if tr and clock-v.stamp<=A.span and tr.name:lower():find(q:lower(),1,true) then
      out[#out+1]={id=v.id,name=tr.name..(v.count and ('  · 热度 '..v.count) or ''),n=tr.n,pos=v.pos,stamp=v.stamp,count=v.count,left=fmt(v.l),right=fmt(v.r)}
    end
  end
  table.sort(out,function(x,y)
    if A.mode=='hot' and not over then if (x.count or 0)==(y.count or 0) then return x.n<y.n end return (x.count or 0)>(y.count or 0) end
    if x.stamp==y.stamp then return x.n<y.n end return x.stamp>y.stamp end)
  cache={rev=rev,over=over,q=q,rows=out}
  return out
end
function A.status()
  if A.span==0 then return '监看关闭' end
  return (last and '监看中' or '已冻结')..' · '..({recent='RECENT 最近',hold='HOLD 峰值保持',hot='HOT 热度'})[A.mode]..' · '..A.span..' s  /  约 10 Hz   ·   点击时间定位'
end
return A
