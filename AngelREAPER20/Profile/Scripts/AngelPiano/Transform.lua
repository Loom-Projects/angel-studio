-- 安格尔钢琴窗 · 纯数据层。由 Panel.lua 调用，QA/notes.lua 在隔离工程中复测。
-- ppq 均为源内整数 tick，grid 与 quarter 由当前 take 提供。这里绝不读写 REAPER，失败即丢弃计划。
local T={}
local min,max,abs=math.min,math.max,math.abs
local function round(x) return math.floor(x+.5) end
local function requireThat(ok,reason) if not ok then error(reason,0) end end
local function key(ch,pitch) return 128*ch+pitch end

-- 保留原始 note-off 力度、静音标记、CC 形状及其紧邻的 CCBZ 元事件。
-- 同音同通道重叠时无法可靠地为 note-off 配对，遇到歧义的选中音只拒绝本次操作。
local function read(bytes)
  local stream,notes,active,ambiguous,notation={},{},{},{},{}
  local i,pos=1,0
  while i<=#bytes do
    local delta,flags,msg
    delta,flags,msg,i=string.unpack('i4Bs4',bytes,i)
    pos=pos+delta
    local ev={pos=pos,flags=flags,msg=msg,order=#stream+1}
    stream[#stream+1]=ev
    local status,p,v=msg:byte(1,3)
    if status and v and status>=128 and status<160 then
      local ch=status&15
      local k=key(ch,p)
      if status>=144 and v>0 then
        if active[k] then ambiguous[k]=true end
        local n={a=pos,p=p,v=v,ch=ch,on=ev,sel=flags&1==1}
        notes[#notes+1]=n
        active[k]=n
      elseif active[k] then
        local n=active[k]
        n.b,n.off,active[k]=pos,ev,nil
      end
    elseif status==255 and p==15 then
      local ch,pitch=msg:match('^..NOTE (%d+) (%d+)')
      if ch then notation[key(tonumber(ch),tonumber(pitch))..':'..pos]=true end
    end
  end
  local picked,other={},{}
  for _,n in ipairs(notes) do
    if n.sel then
      requireThat(n.b and n.b>n.a and not ambiguous[key(n.ch,n.p)],'选区含同音重叠或不完整的音符，请先修正重叠。')
      n.notated=notation[key(n.ch,n.p)..':'..n.a]
      picked[#picked+1]=n
    elseif n.b then other[#other+1]=n end
  end
  requireThat(#picked>0,'请在当前 MIDI 片段中选中要处理的音符。')
  return stream,picked,other
end

-- 逐通道按起点分组。扫弦和琶音只拆同起点和弦，单音既不丢失也不被挪进相邻和弦。
local function groups(notes)
  local channels={}
  for _,n in ipairs(notes) do
    local lane=channels[n.ch] or {}
    channels[n.ch]=lane
    local g=lane[#lane]
    if not g or g.a~=n.a then g={a=n.a,b=n.b};lane[#lane+1]=g end
    g[#g+1]=n
    g.b=max(g.b,n.b)
  end
  for _,lane in pairs(channels) do
    for _,g in ipairs(lane) do table.sort(g,function(a,b) return a.p<b.p end) end
  end
  return channels
end

-- 只在独立的 MPE 成员通道上插入居中的弯音曲线。不会更改乐器、RPN、通道路由或 MPE 分区。
-- 为免污染现有表情，整个通道已有弯音、同时有另一音或包含静音音符时都拒绝。
local function expression(stream,notes,other,op,arg,cfg)
  local used,extra={},{}
  local range=cfg.range or 48
  requireThat(range>=1 and range<=96,'请确认接收端的弯音范围（1–96 半音）。')
  for _,n in ipairs(notes) do
    requireThat(n.ch>0 and n.on.flags&2==0,'请使用独立的 MPE 成员通道 2–16，并取消音符静音。')
    requireThat(not used[n.ch] or used[n.ch]<n.a,'同通道的表情音符之间需留至少一 tick 间隙。')
    used[n.ch]=n.b
    for _,m in ipairs(other) do
      requireThat(m.ch~=n.ch or m.b<n.a or m.a>n.b,'表情范围内另有同通道音符，请分配独立通道。')
    end
    local len=n.b-n.a
    requireThat(len>=8,'音符太短，无法写入平滑表情。')
    local steps=min(128,len-1,max(16,round(len*48/cfg.quarter)))
    local function bend(tick,f)
      local pb=max(0,min(16383,8192+round(f*8191/range)))
      extra[#extra+1]={pos=tick,flags=0,msg=string.char(224+n.ch,pb&127,pb>>7),order=-1}
    end
    for i=0,steps-1 do
      local f=i/(steps-1)
      -- 滑入参数是起点相对目标的半音差。LFO 参数是每四分音符周期数，深度 20 音分。
      local semis=op=='glide' and arg*(1-f) or .20*math.sin(2*math.pi*arg*len*f/cfg.quarter)
      requireThat(abs(semis)<=range,'滑音超过了配置的弯音范围。')
      bend(n.a+round(f*(len-1)),semis)
    end
    bend(n.b,0)
    requireThat(#extra<=32000,'表情点超过 32000，请分段处理。')
  end
  for _,e in ipairs(stream) do
    local s=e.msg:byte()
    requireThat(not s or s<224 or s>239 or not used[s&15],'所选通道已有弯音，为保留原表情，本次未写入。')
  end
  return extra
end

local function plan(notes,op,arg,cfg)
  local q,grid=cfg.quarter,cfg.grid
  local a,b,last,low,high=notes[1].a,notes[1].b,notes[#notes].a,127,0
  for _,n in ipairs(notes) do
    b=max(b,n.b) low=min(low,n.p) high=max(high,n.p)
  end
  local result={}
  -- 新音继承原通道、释放力度和静音状态。谱面事件锚定在原音高和起点，禁止静默移走。
  local function emit(n,start,stop,pitch,vel)
    start,stop=round(start),round(stop)
    pitch=pitch or n.p
    requireThat(pitch>=0 and pitch<=127,'移调结果超出 MIDI 音域，未修改选区。')
    requireThat(start>=cfg.left and stop<=cfg.right and stop>start,'结果会超出片段边界或短于一 tick，请缩小变换范围。')
    requireThat(#result<32000,'结果超过 32000 个音符，请分段处理。')
    result[#result+1]={a=start,b=stop,p=pitch,v=min(127,max(1,round(vel or n.v))),ch=n.ch,src=n}
    if start==n.a and pitch==n.p then
      -- 粘合用副本延长末尾，原头音上的记谱标注仍锚定在同一 tick。
      local original=n.origin or n
      original.anchor=true
    end
  end
  if op=='arp' or op=='strum' or op=='connect' or op=='ornament' then
    for _,lane in pairs(groups(notes)) do
      for i,g in ipairs(lane) do
        local nextg=lane[i+1]
        if op=='arp' and #g>1 then
          local duration=g.b-g.a
          local step=min(grid,math.floor(duration/#g))
          requireThat(step>=1,'和弦太短，无法分配琶音。')
          local count=math.ceil(duration/step)
          for j=0,count-1 do
            local cycle=arg==2 and 2*#g-2 or #g
            local k=j%cycle
            if k>=#g then k=cycle-k end
            local n=g[arg==-1 and #g-k or k+1]
            emit(n,g.a+j*step,min(g.b,g.a+(j+1)*step))
          end
        else
          for j,n in ipairs(g) do
            if op=='connect' and nextg then
              emit(n,n.a,nextg.a)
            elseif op=='strum' and #g>1 then
              local d=(arg<0 and #g-j or j-1)*max(1,round(q*abs(arg)))
              emit(n,n.a+d,n.b)
            elseif op=='ornament' then
              local d=min(q/16,math.floor((n.b-n.a)/3))
              emit(n,n.a,n.a+d,n.p+arg,n.v*.76)
              emit(n,n.a+d,n.b)
            else emit(n,n.a,n.b) end
          end
        end
      end
    end
  elseif op=='glue' then
    -- 仅连接同键相邻片段。跨过真正的休止符会产生额外声音，所以不自动填空。
    local pend={}
    for _,n in ipairs(notes) do
      local k=key(n.ch,n.p)
      local prev=pend[k]
      if prev and prev.b==n.a and prev.on.flags==n.on.flags then
        prev.b,prev.off=n.b,n.off
      else
        if prev then emit(prev,prev.a,prev.b) end
        pend[k]={a=n.a,b=n.b,on=n.on,off=n.off,p=n.p,v=n.v,ch=n.ch,origin=n}
      end
    end
    for _,n in pairs(pend) do emit(n,n.a,n.b) end
  else
    for i,n in ipairs(notes) do
      local len=n.b-n.a
      local f=last==a and .5 or (n.a-a)/(last-a)
      if op=='chop' then
        local count=arg>0 and arg or math.ceil(len/grid)
        requireThat(count<=len,'切片长度小于一 tick。')
        local step=arg>0 and len/count or grid
        for j=0,count-1 do emit(n,n.a+j*step,min(n.b,n.a+(j+1)*step)) end
      elseif op=='quantize' then
        -- 网格锚定项目小节线，保留音长。奇数格按编辑器 swing 偏移，在相邻格中取最近值。
        local base=cfg.measure(n.a)
        local k=math.floor((n.a-base)/grid)
        local target,distance=n.a,math.huge
        for j=k-1,k+2 do
          local tick=base+grid*(j+(j%2)*(cfg.swing or 0)*.5)
          if abs(tick-n.a)<distance then target,distance=tick,abs(tick-n.a) end
        end
        local at=round(n.a+(target-n.a)*arg)
        emit(n,at,at+len)
      elseif op=='velocity' then
        local v=arg=='up' and 55+55*f or arg=='down' and 110-55*f or arg=='arch' and 64+46*math.sin(f*math.pi) or arg
        emit(n,n.a,n.b,nil,v)
      elseif op=='random' then
        emit(n,n.a,n.b,nil,n.v+math.random(-arg,arg))
      elseif op=='shift' then emit(n,n.a,n.b,n.p+arg)
      elseif op=='flip' then emit(n,n.a,n.b,low+high-n.p)
      elseif op=='reverse' then emit(n,a+b-n.b,a+b-n.a)
      elseif op=='span' then emit(n,n.a,n.a+(arg==0 and grid or max(1,len*arg)))
      elseif op=='warp' then
        -- 非线性拉伸用同一个单调函数映射起止点，选区两端保持固定。
        local function warp(x) return a+(b-a)*((x-a)/(b-a))^arg end
        emit(n,warp(n.a),warp(n.b))
      elseif op=='rotate' then
        local donor=notes[(i-1-arg)%#notes+1]
        emit(n,n.a,n.b,donor.p,donor.v)
      elseif op=='stamp' then
        for _,interval in ipairs(arg) do emit(n,n.a,n.b,n.p+interval) end
      elseif op=='flam' then
        local at=n.a+min(q/32,math.floor(len/3))
        emit(n,n.a,at,nil,n.v*.58) emit(n,at,n.b)
      else error('未注册的变换：'..tostring(op),0) end
    end
  end
  for _,n in ipairs(notes) do
    requireThat(not n.notated or n.anchor,'选区有记谱标注，本操作可能移动其锚点，请先检查谱面。')
  end
  return result
end

-- 把新旧音符按声道/音高分别验证。未选中的音可以彼此重叠，但不能被本次变换截断。
local function check(notes,other)
  local all={}
  for _,set in ipairs{notes,other} do for _,n in ipairs(set) do all[#all+1]=n end end
  table.sort(all,function(x,y) return x.a<y.a end)
  local ends,newEnds={},{}
  for _,n in ipairs(all) do
    local k=key(n.ch,n.p)
    requireThat(((n.src and ends or newEnds)[k] or -math.huge)<=n.a,'结果会造成同音重叠，请检查相邻音符或缩短音长。')
    ends[k]=max(ends[k] or n.b,n.b)
    if n.src then newEnds[k]=n.b end
  end
end

-- 返回可交给 MIDI_SetAllEvts 的完整新事件流。保留相同时刻的原事件顺序及源末尾的 All Notes Off。
function T.build(bytes,op,arg,cfg)
  local stream,picked,other=read(bytes)
  local extra={}
  for _,n in ipairs(picked) do
    requireThat(n.a>=cfg.left and n.b<=cfg.right,'选中音符跨越了当前可编辑片段。')
  end
  if op=='glide' or op=='lfo' then
    extra=expression(stream,picked,other,op,arg,cfg)
  else
    local changes=plan(picked,op,arg,cfg)
    check(changes,other)
    for _,n in ipairs(picked) do n.on.drop=true n.off.drop=true end
    for _,n in ipairs(changes) do
      local on,off=n.src.on,n.src.off
      local function put(tick,src,velocity,start)
        -- 新产生的同键相邻切片须先松后按。原 CC、文字和符号间的相对次序不变。
        local order=src.order
        if tick~=src.pos then order=start and #stream+1 or 0 end
        extra[#extra+1]={pos=tick,flags=src.flags,order=order,msg=string.char(src.msg:byte(),n.p,velocity)}
      end
      put(n.a,on,n.v,true) put(n.b,off,off.msg:byte(3),false)
    end
  end
  for _,e in ipairs(stream) do if not e.drop then extra[#extra+1]=e end end
  for i,e in ipairs(extra) do e.seq=i end
  table.sort(extra,function(x,y)
    if x.pos~=y.pos then return x.pos<y.pos end
    if x.order~=y.order then return x.order<y.order end
    return x.seq<y.seq
  end)
  local out,prev={},0
  for _,e in ipairs(extra) do
    out[#out+1]=string.pack('i4Bs4',e.pos-prev,e.flags,e.msg)
    prev=e.pos
  end
  return table.concat(out),#picked
end
-- 试听只发选中且非静音的音符，拒绝把控制器、程序切换或 SysEx 送给原轨乐器。
-- 逐音弯音只取本次构建涉及的成员通道；沿用正式路径的音符配对和歧义保护。
function T.listenEvents(bytes,expression)
  local stream,picked=read(bytes)
  local keep,channels={},{}
  for _,n in ipairs(picked) do
    if n.on.flags&2==0 then
      keep[n.on],keep[n.off],channels[n.ch]=true,true,true
    end
  end
  local out={}
  for _,e in ipairs(stream) do
    local s=e.msg:byte() or 0
    if keep[e] or (expression and s>=224 and s<240 and channels[s&15] and #e.msg==3 and e.flags&2==0) then
      out[#out+1]=e
    end
  end
  requireThat(#out>0,'选区没有可试听的非静音音符。')
  return out
end
return T
