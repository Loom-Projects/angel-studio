-- 编曲结构与时间线的双向衔接。EArrangeView 加载，按需展开，复用原按钮字体、日夜颜色和尺寸。
-- 「框选本段」才同时设置光标与时间。试听临时借用走带，定位落点只移动光标。
local A,drafts,buttons,invalidate,edited,selectRow=...
local R=reaper
local T={}
function T.focus(ui,d,x)
  buttons(ui,{'读取当前段','框选本段'},nil,function(i)
    if i==1 then
      local rows=A.timeline(d.p,d.rows)
      local chosen=rows[1]
      if not chosen then
        local cursor=R.GetCursorPositionEx(d.p)
        for _,row in ipairs(d.rows) do if row.start<=cursor and cursor<row.finish then chosen=row;break end end
      end
      if chosen then selectRow(chosen) else ui.msg('请选中区域、框出整段或将光标置于段内') end
    elseif R.GetPlayStateEx(d.p)==0 then
      R.GetSet_LoopTimeRange2(d.p,true,false,x.start,x.finish,false)
      R.SetEditCurPos2(d.p,x.start,true,false)
      invalidate()
    else ui.msg('请停播后框选段落') end
  end,2,'native')
end
-- 队列差异始终以段位呈现。相同的区域引用可以有不同长度、掩码和替换，故展示差异来源。
function T.compare(ui,d)
  local a,b=d.plans.A.queue,d.plans.B.queue
  if not a or not b or #a.queue==0 or #b.queue==0 then return end
  d.layout.fill,d.layout.follow=d.fill,d.follow
  local diff=drafts.compare(a,b)
  local msg=diff.count==0 and 'A/B 段位相同' or 'A/B 差异段位 '..table.concat(diff.positions,'、')
  if diff.settings then msg=msg..' · 声部或自动化设置不同' end
  ui.I.TextWrapped(ui.c,msg)
  if diff.count==0 then return end
  local function caption(q)
    local row=q.queue[d.section]
    if not row then return '无此段' end
    local x=d.byKey[row.key]
    local m=q.masks[d.section] or {}
    local swap,off=0,0
    for k,v in pairs(m) do
      if v==false then off=off+1 elseif k~='length' and type(v)=='string' then swap=swap+1 end
    end
    return (x and 'R'..x.id or '失效')..(m.length and ' · '..m.length..' 小节' or ' · 原长')..
      (' · %d 换 %d 休'):format(swap,off)
  end
  ui.I.TextWrapped(ui.c,'第 '..d.section..' 段    A '..caption(a)..'    B '..caption(b))
end
-- 两次点按只导入指向真实区域的 GUID，先看顺序后追加或覆盖。选择变化时清空预览重来。
function T.pull(ui,d)
  buttons(ui,{'导入选段','导入整曲'},nil,function(i)
    invalidate()
    local rows,source=A.timeline(d.p,d.rows,i==2)
    if #rows==0 then ui.msg('先选中原生区域，或框出包含完整段落的时间范围');return end
    if #rows>32 then ui.msg('超过 32 段，请分区导入');return end
    local names={}
    for j,x in ipairs(rows) do
      if x.duplicate or not x.g or x.finish<=x.start then ui.msg('请先核对重复编号、区域身份及长度');return end
      names[j]='R'..x.id
    end
    d.pull={rows=rows,source=source,all=i==2,slot=d.slot,names=table.concat(names,' → ')}
  end,2,'pull')
  local preview=d.pull
  if not preview then return end
  ui.I.TextWrapped(ui.c,preview.source..' · '..preview.names..'。覆盖将清空当前方案的重排设置，时间线不变。')
  buttons(ui,{'追加','覆盖 '..d.slot,'取消'},nil,function(i)
    d.pull=nil
    if i==3 then return end
    local current=A.timeline(d.p,d.rows,preview.all)
    local valid=preview.slot==d.slot and #current==#preview.rows
    for j,x in ipairs(current) do if x~=preview.rows[j] then valid=false;break end end
    if not valid then ui.msg('选段已变化，请重新导入');return end
    if i==1 and #d.queue+#current>32 then ui.msg('追加后超过 32 段，请缩小选区');return end
    drafts.pull(d,current,i==2)
    d.removed=nil
    edited()
    ui.msg('已导入 '..#current..' 段到方案 '..d.slot..'，时间线未改动')
  end,3,'accept')
end
-- 局部落地永远是现有队列的一个连续切片，保留原稿的段位与全部声部掩码。切页取消输出范围。
function T.scope(ui,d,n)
  if n<=1 then return 1,n end
  buttons(ui,{'全部写入','只写本段','连续几段'},not d.span and 1 or d.span==1 and 2 or 3,function(i)
    d.span=i>1 and i-1 or nil
    invalidate()
  end,3,'scope')
  if not d.span then return 1,n end
  if d.span>1 and d.section<n then
    local max=n-d.section+1
    local changed,value=ui.skin.integer('arr_span',math.min(d.span,max),1,max,'从当前段起 %d 段')
    if changed then d.span=value;invalidate() end
  end
  return d.section,math.min(n,d.section+d.span-1)
end
-- 范围与输出共用，跳过只作用于本轮试听。缺来源的行也可以跳过，故必须在校验输出参数前绘制。
-- 当焦点在末段时自动听上一个接缝，无需再退回上一个段位。
function T.trial(ui,d,first,last)
  local labels={first==1 and last==#d.queue and '试听顺序' or '试听范围'}
  local seam=math.min(d.section,#d.queue-1)
  if seam>=1 then labels[2]=d.section==seam and '听下接缝' or '听上接缝' end
  if first<last then labels[3]='跳过本段' end
  buttons(ui,labels,nil,function(i)
    local mode=i==2 and 'join' or i==3 and 'skip' or 'range'
    local a,b=first,last
    if i==2 then a,b=seam,seam+1 end
    local ok,msg=A.trial(d.p,d,a,b,mode)
    if ok then invalidate() end
    ui.msg(msg)
  end,3,'trial')
end
-- 同一工程中的排练副本不应拉长成曲。正式尾与宿主尾不同时再给第二个落点，
-- 并不假设两者之间没有媒体。正式预览仍核对每个目标位置，绝不自动清场。
function T.destination(ui,d,bar,at,clock)
  local span=A.span(d.p)
  local tail=span.song_end
  for _,x in ipairs(d.rows) do tail=math.max(tail,x.finish) end
  local function jump(t)
    if R.GetPlayStateEx(d.p)~=0 then ui.msg('请停播后定位落点');return end
    local m=bar(d.p,t)
    if at(d.p,m)<t-1e-6 then m=m+1 end
    R.SetEditCurPos2(d.p,at(d.p,m+1),true,false)
    invalidate()
  end
  if span.rehearsals>0 and span.host_end>tail+1e-6 then
    ui.I.TextWrapped(ui.c,'曲尾 '..clock(tail)..' · 之后有排练副本，填充前请核对空位')
    buttons(ui,{'到曲尾后','到工程尾后'},nil,function(i)
      jump(i==1 and tail or span.host_end)
    end,2,'dest')
  elseif ui.btn('定位到曲尾后##arr_tail',false,-1,nil,'home','只移动光标，留一个完整小节给尾音。媒体和选区保持不变。') then
    jump(tail)
  end
end
return T
