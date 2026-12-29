-- Angel Spider Lily Stage 1.0 final helpers.
-- Pure logic here is exercised by tests/final_accept.lua with a fake host;
-- host-touching helpers always read back and never report unverified success.
local X={}
local R=reaper
local ns='Angel.SpiderLily.Stage'

-- A02: unified read -> plan -> confirm -> write -> readback session.
function X.session(opts)
  opts=opts or {}
  local s={label=opts.label or '安格尔操作',state='new'}
  function s:read(fn) self.before=fn and fn() or nil self.state='read' return self.before end
  function s:plan(fn) self.planned=fn and fn(self.before) or nil self.state='planned' return self.planned end
  function s:confirm(text)
    if opts.confirm==false then self.state='confirmed' return true end
    local ok=R.MB(text or self.label,'安格尔 · 确认',4)==6
    self.state=ok and 'confirmed' or 'cancelled'
    return ok
  end
  function s:write(fn)
    if self.state~='confirmed' and self.state~='planned' and self.state~='read' then return nil,'会话状态不允许写入：'..self.state end
    local proj=R.EnumProjects(-1,'')
    R.Undo_BeginBlock2(proj)
    local ok,a,b=pcall(fn,self.planned)
    R.Undo_EndBlock2(proj,self.label,-1)
    if not ok then self.state='failed' return nil,a end
    if a==nil or a==false then self.state='failed' return nil,b or '写入失败' end
    self.result=a self.state='written' return a,b
  end
  function s:verify(fn)
    local ok,v=pcall(fn,self.result)
    if not ok or not v then self.state='unverified' return nil,'回读校验未通过' end
    self.state='verified' return true
  end
  function s:run(spec)
    if spec.read then self:read(spec.read) end
    if spec.plan then self:plan(spec.plan) end
    if spec.confirm and not self:confirm(spec.confirm) then return nil,'已取消' end
    local a,b=self:write(spec.write)
    if not a then return nil,b end
    if spec.verify then local ok,why=self:verify(spec.verify) if not ok then return nil,why end end
    return a,b
  end
  return s
end

-- C02: ranked unified search. Exact > prefix > word > substring > subsequence.
local function subseq(needle,hay)
  local i=1
  for c in hay:gmatch('.') do if c==needle:sub(i,i) then i=i+1 if i>#needle then return true end end end
  return #needle==0
end
function X.rank(query,title)
  query=(query or ''):lower():gsub('^%s+',''):gsub('%s+$','')
  title=(title or ''):lower()
  if query=='' then return 0 end
  if title==query then return 100 end
  if title:sub(1,#query)==query then return 90 end
  local score=0
  for word in query:gmatch('%S+') do
    if title:find('%f[%w]'..word:gsub('%W','%%%0')) then score=score+40
    elseif title:find(word,1,true) then score=score+25
    elseif subseq(word,title) then score=score+8
    else return -1 end
  end
  return score
end
function X.sortRows(rows,query)
  local kept={}
  for i,row in ipairs(rows) do
    local s=X.rank(query,row.refLabel or row.label or row.name or '')
    if s>=0 then row._score=s row._ord=i kept[#kept+1]=row end
  end
  table.sort(kept,function(a,b) if a._score==b._score then return a._ord<b._ord end return a._score>b._score end)
  return kept
end

-- C01: window geometry memory + collapse/expand state machine.
function X.geometry(mode,w,h)
  if w and h and w>=300 and h>=180 then
    R.SetExtState(ns,'geo_'..mode,math.floor(w)..'x'..math.floor(h),true)
    return w,h
  end
  local s=R.GetExtState(ns,'geo_'..mode) or ''
  local a,b=s:match('^(%d+)x(%d+)$')
  if a then return tonumber(a),tonumber(b) end
  return nil
end
function X.collapseState(prev,current)
  if current=='focus' then return prev,prev or 'normal' end
  return current,'focus'
end

-- D01: BPM integer / hundredth steps and time-signature marker navigation.
function X.bpmStep(delta,atCursor)
  local pos=atCursor and R.GetCursorPosition() or 0
  local cur=R.TimeMap_GetDividedBpmAtTime(pos)
  if not cur or cur<=0 then return nil,'读不到当前速度' end
  local target=math.max(20,math.min(400,math.floor((cur+delta)*100+0.5)/100))
  local s=X.session{label='安格尔：调整速度'}
  return s:run{
    read=function() return cur end,
    write=function()
      if atCursor then
        local idx=R.FindTempoTimeSigMarker(0,pos)
        local ok
        if idx and idx>=0 then
          local _,t,_,_,bpm,num,den=R.GetTempoTimeSigMarker(0,idx)
          ok=R.SetTempoTimeSigMarker(0,idx,t,-1,-1,target,num,den,false)
        else
          local num,den=R.TimeMap_GetTimeSigAtTime(0,pos)
          ok=R.AddTempoTimeSigMarker(0,pos,target,num,den,false)
        end
        if not ok then return nil,'写入速度点失败' end
      else
        R.SetCurrentBPM(0,target,true)
      end
      return target
    end,
    verify=function() return math.abs(R.TimeMap_GetDividedBpmAtTime(pos)-target)<0.011 end,
  }
end
function X.timeSigStep(dir)
  local pos=R.GetCursorPosition()
  local n=R.CountTempoTimeSigMarkers(0)
  if n==0 then return nil,'工程里没有速度/拍号点' end
  local best,bestT
  for i=0,n-1 do
    local _,t,_,_,bpm,num,den=R.GetTempoTimeSigMarker(0,i)
    if dir>0 and t>pos+1e-6 and (not bestT or t<bestT) then best,bestT={t,bpm,num,den},t end
    if dir<0 and t<pos-1e-6 and (not bestT or t>bestT) then best,bestT={t,bpm,num,den},t end
  end
  if not best then return nil,dir>0 and '后面没有拍号点了' or '前面没有拍号点了' end
  R.SetEditCurPos(best[1],true,false)
  return true,('%.3f s · %.2f BPM · %d/%d'):format(best[1],best[2],best[3],best[4])
end
X.timeSigs={{4,4},{3,4},{6,8},{7,8},{5,4},{12,8},{2,4},{9,8},{5,8},{7,4}}

-- D03: channel occupancy of a destination track.
function X.channelMap(destGuid)
  local dest
  for i=0,R.CountTracks(0)-1 do local t=R.GetTrack(0,i) if R.GetTrackGUID(t)==destGuid then dest=t break end end
  if not dest then return nil,'目标轨道不存在' end
  local chans=R.GetMediaTrackInfo_Value(dest,'I_NCHAN')
  local used={}
  for i=0,R.GetTrackNumSends(dest,0)-1 do
    local src=R.GetTrackSendInfo_Value(dest,0,i,'P_SRCTRACK')
    local _,name=R.GetTrackName(src,'')
    local dst=R.GetTrackSendInfo_Value(dest,0,i,'I_DSTCHAN')
    local n=R.GetTrackSendInfo_Value(dest,0,i,'I_NCHAN')
    if n==0 then n=2 end
    for c=dst,dst+n-1 do used[c+1]=(used[c+1] or '')..name..' ' end
  end
  local lines={('目标通道数 %d'):format(chans)}
  for pair=0,3 do
    local a,b=pair*2+1,pair*2+2
    lines[#lines+1]=('%d/%d：%s'):format(a,b,(used[a] or used[b]) and ('占用 · '..(used[a] or used[b])) or '空闲')
  end
  return lines,used,chans
end

-- E01: three-point sample handles (start / end / gain), remembered per file.
-- Keep the full UTF-8 path and encode punctuation and non-ASCII bytes losslessly.
-- Old lossy keys cannot be attributed to one file, so leave them untouched.
local function handleKey(path)
  local full=tostring(path):gsub('\\','/'):lower()
  return 'sample2_'..full:gsub('[^a-z0-9]',function(c) return ('_%02x'):format(c:byte()) end)
end
function X.handles(path)
  local s=R.GetExtState(ns,handleKey(path)) or ''
  local a,b,c=s:match('^([%d%.]+),([%d%.]+),([%d%.%-]+)$')
  if a then return {start=tonumber(a),finish=tonumber(b),gainDb=tonumber(c)} end
  return {start=0,finish=1,gainDb=0}
end
function X.setHandles(path,h)
  h.start=math.max(0,math.min(0.95,h.start or 0))
  h.finish=math.max(h.start+0.01,math.min(1,h.finish or 1))
  h.gainDb=math.max(-24,math.min(12,h.gainDb or 0))
  R.SetExtState(ns,handleKey(path),('%.4f,%.4f,%.2f'):format(h.start,h.finish,h.gainDb),true)
  return h
end

-- G01/G02 pure helpers (also used by the MCP bridge).
function X.page(list,offset,limit,sample)
  offset=math.max(0,math.floor(offset or 0))
  limit=math.max(1,math.min(500,math.floor(limit or 100)))
  local total=#list
  local out={}
  if sample and total>limit then
    local step=total/limit
    for i=0,limit-1 do out[#out+1]=list[math.floor(i*step)+1] end
    return out,{total=total,offset=0,limit=limit,sampled=true,next_offset=nil}
  end
  for i=offset+1,math.min(total,offset+limit) do out[#out+1]=list[i] end
  local nxt=offset+limit<total and offset+limit or nil
  return out,{total=total,offset=offset,limit=limit,sampled=false,next_offset=nxt}
end
-- Find every normalised value whose display matches target, scanning finely
-- so non-monotonic mappings return all candidates instead of one guess.
function X.intervalCandidates(displayFn,target,steps)
  steps=steps or 200
  local hits={} local prevMatch=false
  for i=0,steps do
    local v=i/steps
    local d=displayFn(v)
    local m=(d==target)
    if m and not prevMatch then hits[#hits+1]=v end
    prevMatch=m
  end
  return hits
end

X.version='1.0'
return X
