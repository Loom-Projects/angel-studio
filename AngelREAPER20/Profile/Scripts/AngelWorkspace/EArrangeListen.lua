-- 安格尔 · 人工试听编曲。由 EArrange 首次点听时加载，不注册远程动作。
-- 按本机草稿的区域身份拼接原时间线的走带区间。没有临时媒体、静音、选区写入或撤销记录。
-- 试听关注顺序及段长。未落地的声部替换、休止、目标自动化与目标速度变化不能由走带模拟。
local scan,bar,at,display=...
local R=reaper
local Q={}
local abs,min,max,EPS=math.abs,math.min,math.max,1e-6
local session
local function qn(p,t) return R.TimeMap2_timeToQN(p,t) end
local function active(p) return p and R.EnumProjects(-1,'')==p end
local function check(ok,why) if not ok then error(why,0) end end

-- 强度图试听、接缝试听和整列试听共用一份走带所有权。用户接管编辑光标、暂停、
-- 改循环或录音后绝不执行下一跳，也不发送停止命令。旧工程关闭后不再访问宿主指针。
local function owned(s)
  return abs(R.GetCursorPositionEx(s.p)-s.cursorNow)<EPS and R.GetSetRepeatEx(s.p,-1)==0
end
function Q.shutdown()
  local s=session
  session=nil
  if not s or not R.ValidatePtr(s.p,'ReaProject*') then return end
  local p=s.p
  local mode=R.GetPlayStateEx(p)
  if (mode~=0 and mode~=1) or not owned(s) then return end
  if mode==1 then R.OnStopButtonEx(p) end
  -- 仅恢复我们确实借用过的两个值。时间选择与循环边界始终未动。
  if abs(R.GetCursorPositionEx(p)-s.cursorNow)<EPS then R.SetEditCurPos2(p,s.saved,false,false) end
  if s.repeatOn==1 then R.GetSetRepeatEx(p,1) end
end
function Q.status()
  local s=session
  if not s then return end
  local part=s.parts[s.index]
  return {section=s.kind=='pair' and 0 or part.section,id=part.id,kind=s.kind,first=part.a,last=part.b}
end
function Q.busy() return session~=nil end
function Q.forget(p)
  if session and session.p==p then Q.shutdown() end
end

-- 只在点击开始时检查所有轨道。播放写自动化可能给本来只读的试听留下节点。
-- 全局强制读取/修整时以覆盖值为准；关闭覆盖时单独检查主轨和普通轨道。
local function preflight(p)
  check(active(p),'请切回原工程再试听')
  check(not session and R.GetPlayStateEx(p)==0,'请先停止走带')
  local override=R.GetGlobalAutomationOverride and R.GetGlobalAutomationOverride() or -1
  local why='请先关闭自动化写入或切换到读取模式'
  if override>=0 then check(override<=1,why)
  elseif R.GetTrackAutomationMode then
    for i=-1,R.CountTracks(p)-1 do
      local track=i==-1 and R.GetMasterTrack(p) or R.GetTrack(p,i)
      check(R.GetTrackAutomationMode(track)<=1,why)
    end
  end
end
local function append(parts,row,index,a,b)
  check(a>=0 and b-a>=.08,'段落或裁切后的尾段过短，请调整长度再试听')
  parts[#parts+1]={id=row.id,section=index,a=a,b=b}
end
-- 用源区的真实拍号换算小节数，然后按四分音符长度循环或截短。接缝只截取
-- 左段末两小节和右段头两小节，长循环无需先生成整个列表。所有区间在按播放前校验。
local function project(p,parts,row,index,bars,edge)
  check(row and not row.duplicate and row.start>=0 and row.finish>row.start,
    '第 '..index..' 段缺失或编号重复，请重新选择')
  local base=qn(p,row.start)
  local width=qn(p,row.finish)-base
  local m=bar(p,row.start)
  local function span(n) return qn(p,at(p,m+n))-qn(p,at(p,m)) end
  local length=bars>0 and span(bars) or width
  check(width>EPS and length>EPS and length<=width*128+EPS,'段长无效或需重复超过 128 次')
  local lo,hi=0,length
  if edge=='left' then
    if bars>0 then lo=max(0,span(bars-2))
    else lo=max(0,qn(p,at(p,bar(p,max(0,row.finish-EPS))-1))-base) end
  elseif edge=='right' then hi=min(length,span(2)) end
  for cycle=math.floor((lo+EPS)/width),math.ceil((hi-EPS)/width)-1 do
    local offset=cycle*width
    local l=R.TimeMap2_QNToTime(p,base+max(0,lo-offset))
    local h=R.TimeMap2_QNToTime(p,base+min(width,hi-offset))
    append(parts,row,index,l,h)
  end
end

-- 构造只读播放清单。队列保存 GUID，重新查工程以免编号复用。只检查本次要听的段，
-- 因此遗漏来源可暂时跳过，不要求为一次试听清理整份创作草稿。
local function build(p,mode,args)
  local _,ids,guids=scan(p)
  local parts={}
  if mode=='single' then
    local row,n,edge=ids[args.id],args.bars,args.edge
    check(row and not row.duplicate,'段落编号已失效')
    local a,b=row.start,row.finish
    if edge then
      local t=edge=='in' and a or b
      -- 格线上从该小节算后文；弱起则完整包含边界所在小节。零秒之前没有小节，
      -- 不能把负值钳到零后又多加一小节，从而在曲首听到三小节的「后两小节」。
      local m=bar(p,t)
      local nextBar=m+(t>at(p,m)+EPS and 1 or 0)
      a,b=at(p,m-n),at(p,nextBar+n)
    elseif n>0 then
      a,b=at(p,bar(p,a)-n),at(p,bar(p,max(a,b-EPS))+1+n)
    end
    append(parts,row,0,a,b)
  elseif mode=='pair' then
    project(p,parts,ids[args.a],1,0,'left')
    project(p,parts,ids[args.b],2,0,'right')
  else
    local first,last=args.first,args.last
    check(first>=1 and last<=#args.queue and first<=last and last<=32,'请先选择有效的试听范围')
    if mode=='join' then check(last==first+1,'请选择相邻两段') end
    if mode=='skip' then check(args.skip>=first and args.skip<=last,'当前段不在选择范围内') end
    for i=first,last do
      if i~=args.skip then
        local row=guids[args.queue[i].key]
        local mask=args.masks[i] or {}
        local edge=mode=='join' and (i==first and 'left' or 'right')
        project(p,parts,row,i,mask.length or 0,edge)
      end
    end
  end
  check(#parts>0,'没有可试听的段落')
  return parts
end
function Q.start(p,mode,args)
  local ok,why=pcall(function()
    preflight(p)
    local parts=build(p,mode,args)
    local s={p=p,parts=parts,index=1,kind=mode,cursorNow=parts[1].a,
             saved=R.GetCursorPositionEx(p),repeatOn=R.GetSetRepeatEx(p,-1)}
    -- 计划无效时不能借走走带。仅在此后出错时回收这一轮，避免误停已经在播的另一轮。
    session=s
    local done,message=pcall(function()
      if s.repeatOn==1 then R.GetSetRepeatEx(p,0) end
      R.SetEditCurPos2(p,s.cursorNow,false,false)
      check(owned(s),'宿主未接受试听起点，请检查光标与循环开关')
      R.OnPlayButtonEx(p)
      s.rev=R.GetProjectStateChangeCount(p)
    end)
    if not done then Q.shutdown();error(message,0) end
  end)
  if not ok then return false,tostring(why) end
  local start=session.parts[1]
  return true,mode=='single' and ('试听 %s–%s · 到尾点自动恢复'):format(display(start.a),display(start.b))
    or '试听源段顺序与段长 · 不含未写入的声部和自动化变化'
end

-- 按工程分发，不用全局播放命令。相邻区域顺播不跳，反向重排时等待缓冲更新，
-- 避免旧位置刚好高于新段终点而连续误跳。defer 不保证采样级拼接。
function Q.tick(p)
  local s=session
  if not s then return end
  if p~=s.p or not active(p) or R.GetPlayStateEx(p)~=1 or not owned(s)
     or R.GetProjectStateChangeCount(p)~=s.rev then Q.shutdown();return end
  local position=R.GetPlayPositionEx(p)
  local current=s.parts[s.index]
  if s.waitAt then
    if position<current.a-EPS or position>=current.b then
      if R.time_precise()>=s.waitAt then Q.shutdown() end
      return
    end
    s.waitAt=nil
  end
  if position<current.b then return end
  local nextPart=s.parts[s.index+1]
  if not nextPart then Q.shutdown();return end
  s.index=s.index+1
  if abs(current.b-nextPart.a)>EPS then
    s.cursorNow=nextPart.a
    R.SetEditCurPos2(p,s.cursorNow,false,true)
    s.rev=R.GetProjectStateChangeCount(p)
    s.waitAt=R.time_precise()+1
  end
end
return Q
