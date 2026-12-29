-- 电子编曲的两个工作方案。入口 EArrange 的读视图与 ReaImGui 面板。
-- 只保存原生区域/轨道身份、声部开关和长度，不记录路径、媒体、句柄、待执行计划或权限。
-- 草稿服务未启用时维持本次会话，不能将个人试验状态写入主轨或改变工程脏标记。
local M=...
local H={}
local allowed={queue=32,dance=8,song=10,short=4}
local function layout()
  return {section=1,masks={},queue={},fill=false,follow=false}
end
local function number(n,max)
  return type(n)=='number' and n%1==0 and n>0 and n<=max
end
local function identity(g)
  return type(g)=='string' and #g>0 and #g<=80 and not g:find('%c')
end
local function load(p)
  if not M.drafts then return end
  local raw=M.drafts.get(p,'arrange')
  if type(raw)=='table' and raw.schema==1 and type(raw.plans)=='table' then return raw end
end
-- 修改态从原记录复制，避免写入防抖期间借同一 Lua 表修改上一版记录。
-- 缺失区域使用不可解析的占位键，不能按新的同编号区域悄悄恢复。
local function clean(source,limit)
  local out=layout()
  if type(source)~='table' then return out end
  out.fill=source.fill==true
  out.follow=source.follow==true
  -- 用轨道身份保留每套方案的人选，重开时绝不自动改动宿主选轨。
  if type(source.members)=='table' and #source.members>0 and #source.members<=32 then
    out.members={}
    for i,g in ipairs(source.members) do
      if not identity(g) then out.members=nil;break end
      out.members[i]=g
    end
  end
  if number(source.section,limit) then out.section=source.section end
  if limit==32 and type(source.queue)=='table' then
    for i=1,math.min(32,#source.queue) do
      local entry=source.queue[i]
      local key=type(entry)=='table' and entry.key
      out.queue[i]={key=identity(key) and key or 'missing'}
    end
  end
  if type(source.masks)=='table' then
    for i=1,math.min(limit,#source.masks) do
      local row={}
      if type(source.masks[i])=='table' then
        for key,v in pairs(source.masks[i]) do
          if key=='length' then
            if number(v,128) then row.length=v end
          elseif identity(key) and (v==false or identity(v)) then row[key]=v end
        end
      end
      out.masks[i]=row
    end
  end
  return out
end
function H.restore(d)
  d.slot,d.plans='A',{A={},B={}}
  local raw=load(d.p)
  if raw then
    d.slot=raw.slot=='B' and 'B' or 'A'
    d.page=number(raw.page,3) and raw.page or 1
    if allowed[raw.preset] and raw.preset~='queue' then d.preset=raw.preset end
    if type(raw.input)=='string' and #raw.input<=1024 then d.input=raw.input end
    for slot,plan in pairs(d.plans) do
      local source=raw.plans[slot]
      if type(source)=='table' then
        for k,n in pairs(allowed) do plan[k]=clean(source[k],n) end
      end
    end
  end
  H.switch(d,d.page)
end
-- 每个方案均保存独立模板参数和重排队列。切回任意视图都取消旧预览和拖拽。
function H.switch(d,page,preset,slot)
  local old=d.layout
  if old then old.section,old.fill,old.follow=d.section,d.fill,d.follow end
  d.page,d.preset,d.slot=page,preset or d.preset,slot or d.slot
  local key=page==2 and d.preset or 'queue'
  local plan=d.plans[d.slot]
  plan[key]=plan[key] or layout()
  local current=plan[key]
  d.layout,d.queue,d.masks=current,current.queue,current.masks
  d.section,d.fill,d.follow=current.section,current.fill,current.follow
  d.trackpage,d.pending,d.drag,d.swapMode=1,nil,nil,false
  d.pull,d.span=nil,nil
end
-- 仅复制当前方案的当前编排视图，保留另一方案的其他模板与队列。
function H.duplicate(d)
  local dst=d.slot=='A' and 'B' or 'A'
  local key=d.page==2 and d.preset or 'queue'
  d.layout.section,d.layout.fill,d.layout.follow=d.section,d.fill,d.follow
  d.plans[dst][key]=clean(d.layout,allowed[key])
  H.switch(d,d.page,nil,dst)
end
function H.flush(d)
  if not d.dirty then return true end
  d.dirty=nil
  if not M.drafts then return true end
  d.layout.section,d.layout.fill,d.layout.follow=d.section,d.fill,d.follow
  return M.drafts.put(d.p,'arrange',{schema=1,slot=d.slot,page=d.page,preset=d.preset,
    plans=d.plans,input=d.input})
end
-- 手动导入只改当前队列。覆盖时重置声部掩码及成员，防止旧模板的留白悄悄套到新段。
-- 追加时保留既有段的设置和位置，不克隆真实对象，也不触碰另一套方案。
function H.pull(d,rows,replace)
  if replace then
    d.plans[d.slot].queue=layout()
    H.switch(d,3)
  end
  d.section=#d.queue+1
  for _,x in ipairs(rows) do
    d.queue[#d.queue+1]={key=x.g}
    d.masks[#d.queue]={}
  end
  d.span=nil
end
local function equal(a,b)
  for k,v in pairs(a) do if b[k]~=v then return false end end
  for k,v in pairs(b) do if a[k]~=v then return false end end
  return true
end
-- A/B 以段位比较。不能只比区域编号，还要看长度、声部替换及休止。
-- 成员和自动化属于整套方案，单独列出，避免一个开关变化导致所有段落都被误报重排。
function H.compare(a,b)
  a=a or layout();b=b or layout()
  local changed={}
  for i=1,math.max(#a.queue,#b.queue) do
    local x,y=a.queue[i],b.queue[i]
    if not x or not y or x.key~=y.key or not equal(a.masks[i] or {},b.masks[i] or {}) then
      changed[#changed+1]=i
    end
  end
  return {count=#changed,positions=changed,
    settings=a.fill~=b.fill or a.follow~=b.follow or not equal(a.members or {},b.members or {})}
end
-- MCP 只得到队列概览，不可远程切换、覆盖或触发回放。两个方案使用同一次读取的快照。
function H.describe(p,guids)
  local raw=load(p)
  if not raw then return {},H.compare() end
  local result,queues={},{}
  for _,slot in ipairs({'A','B'}) do
    local plan=raw.plans[slot]
    local q=clean(type(plan)=='table' and plan.queue,32)
    queues[slot]=q
    local order,missing,swaps,lengths={},0,0,{}
    for i,entry in ipairs(q.queue) do
      lengths[i]=(q.masks[i] or {}).length or 0
      local row=guids[entry.key]
      order[i]=row and 'R'..row.id or '?'
      if not row then missing=missing+1 end
      for _,v in pairs(q.masks[i] or {}) do
        if type(v)=='string' then
          swaps=swaps+1
          if not guids[v] then missing=missing+1 end
        end
      end
    end
    result[#result+1]={slot=slot,active=slot==raw.slot,count=#order,order=table.concat(order,' → '),
      missing=missing,swaps=swaps,lengths=lengths,members=#(q.members or {}),fill=q.fill,automation=q.follow and 'volume' or 'keep'}
  end
  return result,H.compare(queues.A,queues.B)
end
return H
