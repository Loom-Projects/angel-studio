-- 安格尔 2.0 · 单轨只读 MIDI 审计。供工作台及 Codex 共用；不移动光标，不修改选区、音符或 FX。
-- 调用者传入真实轨道及同一时刻的身份信息。每次限制项目数和事件数，保证长工程不无限阻塞界面。
local R,B=...
local function visible(t,start,stop) return t>=start-.000001 and t<stop end

-- 仅检查活跃 Take 在片段可见区中的原始事件。循环源的后续实例不会重复计数。
-- 多 Take 同播、片段裁剪、外部键盘或脚本的实时输入均无法静态还原，结果保留明确边界。
return function(tr,ctx,status,limit)
 limit=math.max(1,math.min(500,math.floor(tonumber(limit) or 100)))
 local result={issues={},counts={takes=0,notes=0,programs=0,events=0,ignored=0,issues=0},truncated=false,
  scope='活动 MIDI Take 可见原始事件，不展开循环，不跟踪实时键盘'}
 local c=result.counts
 local function report(kind,message,time,channel,detail)
  c.issues=c.issues+1
  if #result.issues>=limit then result.truncated=true;return end
  local item={kind=kind,message=message,time=time,channel=channel}
  if detail then for k,v in pairs(detail) do item[k]=v end end
  result.issues[#result.issues+1]=item
 end
 if status.warning then report('状态',status.warning) end
 -- 历史音色已知未加载时不把空白误报成当前的实时检测结果。
 local count=R.CountTrackMediaItems(tr)
 if count>4096 then result.truncated=true end
 local function visit(tk,first,last)
  c.takes=c.takes+1
  local ok,notes,cc=R.MIDI_CountEvts(tk)
  if not ok or not notes or not cc then report('读取','MIDI 事件读取失败',first);return end
  local channels={}
  for j=1,16 do channels[j]={held={},notes=0} end
  -- MSB、LSB 按通道分开。遇到跨片段延续的 Bank Select 时，不把其它 Take 的值移植过来。
  local function tick()
   if c.events>=60000 then result.truncated=true;return false end
   c.events=c.events+1
   return true
  end
  for n=0,cc-1 do
   if not tick() then return end
   local valid,_,muted,pos,msg,ch,x,y=R.MIDI_GetCC(tk,n)
   if valid and not muted and (msg==192 or msg==176 and (x==0 or x==32)) then
    local channel=ch+1
    local state=channels[channel]
    local t=R.MIDI_GetProjTimeFromPPQPos(tk,pos)
    if state and visible(t,first,last) then
     if msg==176 then
      if x==0 then state.msb=y else state.lsb=y end
     else
      c.programs=c.programs+1
      if not state.firstPC or t<state.firstPC then state.firstPC=t end
      local bank,entry,why=B.route(ctx,channel,x,state.msb,state.lsb)
      local detail={pc=x}
      if entry then detail.key=entry.key end
      if why then
       report('程序',('PC %d · %s'):format(x,why),t,channel,detail)
      else
       local kind,risk=B.check(bank.id,x,entry.key,ctx)
       if risk then report(kind,('PC %d · %s'):format(x,risk),t,channel,detail) end
       if entry.problem then report('输出',('PC %d · %s'):format(x,entry.problem),t,channel,detail) end
      end
     end
    end
   end
  end
  for n=0,notes-1 do
   if not tick() then return end
   local valid,_,muted,pos,finish,ch,pitch,vel=R.MIDI_GetNote(tk,n)
   if valid and not muted then
    local channel=ch+1
    local state=channels[channel]
    local t=R.MIDI_GetProjTimeFromPPQPos(tk,pos)
    if state and visible(t,first,last) then
     c.notes=c.notes+1
     local detail={key=pitch,velocity=vel}
     if finish<=pos then report('时值','音符时长为零或负数',t,channel,detail) end
     local prior=state.held[pitch]
     if prior and prior.start==pos and prior.stop==finish then report('重复','重复 MIDI '..pitch,t,channel,detail)
     elseif prior and prior.stop>pos and prior.start<=pos then report('重叠','同音重叠 MIDI '..pitch,t,channel,detail) end
     state.held[pitch]={start=pos,stop=math.max(prior and prior.stop or finish,finish)}
     if vel==1 or vel==127 then report('力度','边界力度 '..vel..'，请核听',t,channel,detail) end
     local key=false
     for _,route in ipairs(ctx.routes) do
      if route.src==17 or route.src==channel then
       local b=B.get(route.v)
       if b and b.keys[pitch] then
        -- 巴松高位键属于演奏区，不能把普通的低音音符标成切换错误。
        local k=B.check(route.v,nil,pitch,ctx)
        if k~='音区' then key=true end
       end
      end
     end
     if key then
      report('切换键','直接音符 MIDI '..pitch..' 可能触发技法，请核对',t,channel,detail)
     else
      if ctx.low and ctx.high and (pitch<ctx.low or pitch>ctx.high) then
       report('音域',('MIDI %d 超出登记音域 %d–%d'):format(pitch,ctx.low,ctx.high),t,channel,detail)
      end
      if not state.firstNote or t<state.firstNote then state.firstNote=t end
     end
    end
   end
  end
  -- 仅提示每个通道的首音，避免大量重复项。技法可能从上一段延续，不自动插入 PC。
  if #ctx.routes>0 then
   for ch,state in ipairs(channels) do
    if state.firstNote and (not state.firstPC or state.firstPC>state.firstNote+.000001) then
     report('起始','段首未见本段技法事件，核对上段延续',state.firstNote,ch)
    end
   end
  end
 end
 for i=0,math.min(count,4096)-1 do
  if c.events>=60000 then result.truncated=true;break end
  local it=R.GetTrackMediaItem(tr,i)
  local tk=it and R.GetActiveTake(it)
  if tk and R.TakeIsMIDI(tk) and R.GetMediaItemInfo_Value(it,'B_MUTE')==0 then
   local first=R.GetMediaItemInfo_Value(it,'D_POSITION')
   visit(tk,first,first+R.GetMediaItemInfo_Value(it,'D_LENGTH'))
  else c.ignored=c.ignored+1 end
 end
 return result
end
