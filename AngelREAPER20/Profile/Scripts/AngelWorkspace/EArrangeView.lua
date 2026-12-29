-- 安格尔 · 人工编曲台与过渡页。由 EArrange 在工作台的 ReaImGui 上下文中绘制。
-- A/B 方案只用本地草稿服务，预览只留内存。最终写入必须由 A.apply 重新规划并核验。
-- 不缓存 Item 或轨道指针。颜色取自日夜令牌，所有尺寸由实际字高和本帧可用宽度决定。
local A,scan,tracks,bar,at,clock,drafts,initTimeline=...
local R=reaper
local ceil,floor,min,max=math.ceil,math.floor,math.min,math.max
local D={}
local presets={'dance','song','short'}
local transitions={{'淡入','fade_in'},{'淡出','fade_out'},{'渐强','rise'},{'渐弱','fall'},{'脉冲','pulse'}}
local function reset(p)
  D={p=p,page=1,preset='dance',energy=50,input='',kind='fade_in',length=2,prev=0}
  drafts.restore(D)
end
local function invalidate()
  D.pending,D.pull=nil,nil
end
local function edited()
  D.dirty=true
  D.overwrite=nil
  invalidate()
end
-- 每种模板、重排队列有独立的声部草案。从重排返回模板时不会抹掉逐段勾选。
-- 切页只丢弃实际写入的预览，回到旧草案时必须重新核对光标和目标集合。
local function switchLayout(page,preset,slot)
  D.removed=nil
  drafts.switch(D,page,preset,slot)
  edited()
end
local function rowKey(x) return x and (x.g or 'idx:'..x.id) end
local function selectRow(x)
  invalidate()
  D.focus=rowKey(x)
  D.energy=x and x.energy or 50
  D.source=x and x.parent
end
-- 大工程只在修订号变化时重建区域索引。保留同一工程内的选段，删除后不可把旧动作指向复用的区域编号。
local function refresh(p)
  local rev=R.GetProjectStateChangeCount(p)
  if D.rev==rev then return end
  D.rows,D.ids,D.guid=scan(p)
  D.rev=rev
  D.byKey={}
  local cursor=R.GetCursorPositionEx(p)
  local nearby
  for i,x in ipairs(D.rows) do
    x.index=i;D.byKey[rowKey(x)]=x
    if x.start<=cursor and cursor<x.finish then nearby=x end
  end
  if not D.byKey[D.focus] then selectRow(nearby or D.rows[1])
  elseif D.pending or D.pull then invalidate() end
end
local function execute(ui,op,args,preview)
  local public,reason=A.plan(D.p,op,args)
  if not public then ui.msg(reason);invalidate();return end
  if preview then
    D.pull,D.overwrite=nil,nil
    D.pending={op=op,args=args,plan=public}
  else
    local ok,why=A.apply(D.p,op,args,public.signature)
    ui.msg(why)
    if ok then
      invalidate();D.rev=nil
      if op=='arrange_region' then D.input='';D.focus=nil;edited() end
    end
  end
end
local function confirm(ui,detail)
  local pending=D.pending
  if not pending or (pending.op=='arrange_transition')~=detail then return end
  local I,c=ui.I,ui.c
  I.Separator(c)
  I.TextWrapped(c,pending.plan.summary)
  if pending.plan.sections and #pending.plan.sections>0 then
    local titles={}
    for _,x in ipairs(pending.plan.sections) do titles[#titles+1]=x.name end
    I.TextWrapped(c,table.concat(titles,' → '))
  end
  local w=ui.unit(2)
  if ui.btn('确认写入##arr','go',w) then
    local ok,msg=A.apply(D.p,pending.op,pending.args,pending.plan.signature)
    invalidate();ui.msg(msg)
    if ok then D.rev=nil end
  end
  ui.same()
  if ui.btn('取消预览##arr',false,w) then invalidate() end
end
-- 原生按钮画法由工作台提供。保持单行按钮真实宽度一致，窄栏按字数自动分组换行。
local function buttons(ui,list,selected,act,maximum,prefix)
  if #list==0 then return end
  local I,c=ui.I,ui.c
  -- 按最长标签实测。中文、数字和混排不是等宽，窄窗优先折行，不让几个不同操作都只显示「听…」。
  local width=I.GetTextLineHeight(c)*2
  for _,name in ipairs(list) do width=max(width,(I.CalcTextSize(c,name))) end
  local n=min(#list,maximum or 3,max(1,floor(I.GetContentRegionAvail(c)/(width+24))))
  local unit=ui.unit(n)
  for i,label in ipairs(list) do
    if (i-1)%n~=0 then ui.same() end
    if ui.btn(label..'##arr_'..prefix..i,selected==i,unit) then act(i) end
  end
end
local timeline=initTimeline(A,drafts,buttons,invalidate,edited,selectRow)
local function pages(ui,key,total)
  D[key]=max(1,min(total,D[key] or 1))
  if total<2 then return end
  local w=ui.unit(2)
  if ui.btn('上页 '..D[key]..'/'..total..'##a_'..key,false,w) then D[key]=max(1,D[key]-1) end
  ui.same()
  if ui.btn('下页##a_'..key,false,w) then D[key]=min(total,D[key]+1) end
end
local function title(x) return x.name=='' and 'R'..x.id or x.name end
local function energy(ui)
  local I,c,pal=ui.I,ui.c,ui.pal
  if #D.rows==0 then
    I.TextWrapped(c,'框选时间创建段落，或从模板开始。')
    return
  end
  local em=I.GetTextLineHeight(c)
  -- GetContentRegionAvail 返回宽、高两个值。这里必须只传宽度，避免高窄侧栏被高度撑出界。
  local width=max(1,(I.GetContentRegionAvail(c)))
  local n=max(1,min(16,floor(width/(em*2.55))))
  local selected=D.byKey[D.focus]
  if D.lastN~=n or D.lastFocus~=D.focus then
    D.prev=selected and ceil(selected.index/n) or 1;D.lastFocus=D.focus;D.lastN=n
  end
  pages(ui,'prev',ceil(#D.rows/n))
  local first=(D.prev-1)*n+1
  local count=min(#D.rows-first+1,n)
  local w=min(width/count,em*7)
  local h=em*4.1
  local x,y=I.GetCursorScreenPos(c)
  local dl=I.GetWindowDrawList(c)
  -- 横向等宽，反映段落次序而非秒数。未知强度用短线显示，不能把未标注解读成零响度。
  local click=I.InvisibleButton(c,'##arr_energy',width,h)
  local hover=I.IsItemHovered(c)
  local mouse=I.GetMousePos(c)
  local point=hover and floor((mouse-x)/w)+1 or 0
  for k=1,count do
    local row=D.rows[first+k-1]
    local left=x+(k-1)*w
    local focus=D.focus==rowKey(row)
    local hot=k==point
    local col=focus and pal.accent_text or pal.ink
    I.DrawList_AddRectFilled(dl,left,y,left+w-2,y+h,hot and pal.hover or focus and pal.selected or pal.panel2,2)
    local floorY=y+h-em-5
    if row.energy then
      local peak=floorY-(h-em-12)*row.energy/100
      I.DrawList_AddRectFilled(dl,left+w*.24,peak,left+w*.76,floorY+1,focus and pal.accent or pal.gold,1)
    else I.DrawList_AddLine(dl,left+w*.25,floorY-2,left+w*.75,floorY-2,pal.sub,1) end
    local label=tostring(row.id)
    if I.CalcTextSize(c,label)>w-6 then label='…' end
    I.DrawList_AddText(dl,left+(w-I.CalcTextSize(c,label))*.5,y+h-em-3,col,label)
    if focus then I.DrawList_AddLine(dl,left,y+h-1,left+w-2,y+h-1,pal.accent,2) end
    if hot then
      I.SetMouseCursor(c,I.MouseCursor_Hand())
      I.SetTooltip(c,('R%d · %s · %s\n%s–%s'):format(row.id,title(row),
        row.energy and '强度 '..row.energy or '未标注',clock(row.start),clock(row.finish)))
      if click then selectRow(row) end
    end
  end
end
local function focusPanel(ui,p,detail)
  local I,c=ui.I,ui.c
  local x=D.byKey[D.focus]
  if not x then return end
  local ref=x.source and ' · 来自 R'..x.source or x.missing_source and ' · 源段已移除' or ''
  I.TextWrapped(c,('R%d  %s · %s–%s%s'):format(x.id,title(x),clock(x.start),clock(x.finish),ref))
  if x.duplicate then I.TextWrapped(c,'区域编号重复，请先在区域管理器中重新编号。');return end
  -- 重排页只保留队列的试听入口，避免误把强度图中选中的来源当作正在修改的目标段。
  if D.page==3 and not detail then return end
  buttons(ui,{'定位','听本段','前后 2 节','听段首','听段尾'},nil,function(i)
    if i==1 then R.SetEditCurPos2(p,x.start,true,false);invalidate()
    else local _,msg=A.listen(p,x.id,i==2 and 0 or 2,i==4 and 'in' or i==5 and 'out' or nil);ui.msg(msg) end
  end,5,'transport')
  if detail then return end
  if D.page==1 then
    timeline.focus(ui,D,x)
    local changed,v=ui.skin.integer('arr_strength',D.energy,0,100,'强度 %d')
    if changed then D.energy=v;invalidate() end
    local source=D.guid[D.source]
    local src=source and source.id or D.source and nil
    local parent=D.guid[D.parent]
    buttons(ui,{'记作主题','关联主题','解除关联'},nil,function(i)
      if i==1 then D.parent=x.g;ui.msg('记住 R'..x.id..'，请选择变奏段后关联')
      elseif i==2 then
        if not parent then ui.msg('请先选一段并记作主题');return end
        execute(ui,'arrange_tag',{region=x.id,energy=D.energy,source=parent.id})
      else execute(ui,'arrange_tag',{region=x.id,energy=D.energy,source=0}) end
    end,3,'theme')
    if parent then I.TextWrapped(c,'主题 R'..parent.id..' · '..title(parent)) end
    if ui.btn('保存本段强度##arr',false,-1) then
      execute(ui,'arrange_tag',{region=x.id,energy=D.energy,source=src})
    end
  end
end
local function manual(ui,p)
  local I,c=ui.I,ui.c
  local a,b=R.GetSet_LoopTimeRange2(p,false,false,0,0,false)
  I.Separator(c)
  I.TextWrapped(c,b>a and ('选区 '..clock(a)..'–'..clock(b)) or '先框选时间，再输入段名。')
  local changed,v=ui.skin.input('arr_new','新段落名称',D.input)
  if changed then D.input=v;edited() end
  if #D.rows==0 then
    local update,e=ui.skin.integer('arr_init_energy',D.energy,0,100,'强度 %d')
    if update then D.energy=e end
  end
  if ui.btn('选区建段##arr','go',-1) then
    execute(ui,'arrange_region',{name=D.input,energy=D.energy})
  end
end
-- 两份方案仅切换草稿。复制覆盖另一份前再点一次，避免把有意保留的改版误抹掉。
local function compare(ui)
  local other=D.slot=='A' and 'B' or 'A'
  local function label(k)
    local q=D.plans[k].queue
    return '方案 '..k..(D.page==3 and ' · '..(q and #q.queue or 0) or '')
  end
  buttons(ui,{label('A'),label('B'),D.overwrite and '确认覆盖 '..other or '复制到 '..other},
    D.slot=='A' and 1 or 2,function(i)
      if i~=3 then switchLayout(D.page,nil,i==1 and 'A' or 'B')
      elseif D.overwrite==other then drafts.duplicate(D);edited()
      else D.overwrite=other;invalidate();ui.msg('再次点击覆盖另一份当前布局，切换方案可取消') end
    end,3,'plans')
end
-- 拖放和按钮复用同一移动原语。小节数与替换来源绑定在 mask 行，重复出现的同一段也能独立调整。
local function move(src,dest)
  if src==dest then return end
  local row=table.remove(D.queue,src)
  local mask=table.remove(D.masks,src)
  -- 移除只影响草稿，宿主 Ctrl+Z 无法撤销。保留最后一次移除的来源和整行分层，
  -- 恢复时一并插回。切换方案或导入后不能把旧数据插进新队列。
  D.removed=nil
  if dest then
    table.insert(D.queue,dest,row)
    table.insert(D.masks,dest,mask)
  else D.removed={index=src,row=row,mask=mask,queue=D.queue} end
  D.section=max(1,min(#D.queue,dest or src))
  D.drag=nil;edited()
end
local function strip(ui)
  local I,c=ui.I,ui.c
  local n=max(1,min(#D.queue,8,floor(I.GetContentRegionAvail(c)/(I.GetTextLineHeight(c)*3.2+12))))
  local width=ui.unit(n)
  local mx,my=I.GetMousePos(c)
  local dest
  for i,v in ipairs(D.queue) do
    D.masks[i]=D.masks[i] or {}
    local ref=D.byKey[v.key]
    if (i-1)%n~=0 then ui.same() end
    local name=ref and 'R'..ref.id or '失效'
    local hint=ref and title(ref)..' · 拖到其他段位可重排，原区域不移动' or '源段已移除，请移除本段'
    if ui.btn(name..'##arr_order'..i,D.section==i,width,nil,nil,hint) then
      D.section=i;D.dirty=true;invalidate()
    end
    -- 原生可用时才启用拖放。鼠标释放在空白处直接取消，不修改工程或全局拖放载荷。
    if R.ImGui_IsMouseDragging then
      if I.IsItemActive(c) and I.IsMouseDragging(c,0) then D.drag=i end
      if D.drag and (not I.IsItemVisible or I.IsItemVisible(c)~=false) then
        local x,y=I.GetItemRectMin(c)
        local right,bottom=I.GetItemRectMax(c)
        if mx>=x and mx<right and my>=y and my<bottom then
          dest=i
          I.DrawList_AddLine(I.GetWindowDrawList(c),x,y,right,y,ui.pal.accent,2)
          I.SetTooltip(c,'第 '..D.drag..' 段移至第 '..i..' 位')
        end
      end
    end
  end
  if D.drag and not I.IsMouseDown(c,0) then
    local focused=not R.ImGui_IsWindowFocused or I.IsWindowFocused(c,I.FocusedFlags_RootAndChildWindows())
    if focused and dest and D.queue[D.drag] and I.IsMouseReleased(c,0) then move(D.drag,dest) end
    D.drag=nil
  end
end
local function reorder(ui)
  local I,c=ui.I,ui.c
  timeline.pull(ui,D)
  local removed=D.removed
  if removed and removed.queue==D.queue and #D.queue<32 then
    if ui.btn('恢复移除的第 '..removed.index..' 段##arr_undo',false,-1) then
      table.insert(D.queue,removed.index,removed.row)
      table.insert(D.masks,removed.index,removed.mask)
      D.section=removed.index;D.removed=nil;edited()
    end
  end
  -- 队列存的是原区域身份，可重复入队。移动按钮调整创作副本，不对原编排执行波纹编辑。
  local x=D.byKey[D.focus]
  if ui.btn('加入顺序 · '..(#D.queue)..'/32##append',false,-1) then
    if x and x.g and not x.duplicate and #D.queue<32 then
      table.insert(D.queue,{key=rowKey(x)})
      D.section=#D.queue;D.removed=nil;edited()
    else ui.msg('请选择有效段落，最多排 32 段') end
  end
  if #D.queue==0 then I.TextWrapped(c,'点上方强度图选段，依次加入。原段保留。');return end
  D.section=min(max(1,D.section),#D.queue)
  strip(ui)
  timeline.compare(ui,D)
  buttons(ui,{'前移','后移','移除','重复'},nil,function(i)
    local pos=D.section
    if i==3 then move(pos,nil)
    elseif i==4 then
      if #D.queue>=32 then ui.msg('每份方案最多排 32 段');return end
      -- 重复段继承长度和声部，但之后改任一格都不会改动另一个段位。
      local mask={}
      for k,v in pairs(D.masks[pos]) do mask[k]=v end
      table.insert(D.queue,pos+1,{key=D.queue[pos].key})
      table.insert(D.masks,pos+1,mask)
      D.section=pos+1;D.removed=nil;edited()
    else move(pos,min(#D.queue,max(1,pos+(i==1 and -1 or 1)))) end
  end,4,'move')
end
-- 横列按段，纵行为当前选中的原轨。范围随字高分页，避免宽矩阵把预览和确认挤出窗口。
-- 单元只有三种存储值：nil 本段、false 休止、区域 GUID 取同一轨的另一段。
local function matrix(ui,list,rows,ids,name)
  local I,c=ui.I,ui.c
  local x=D.byKey[D.focus]
  if #D.rows>0 then
    buttons(ui,{'开关','取 '..(x and 'R'..x.id or '区域'),'还原格'},D.swapMode or 1,
      function(i) D.swapMode=i;invalidate() end,3,'brush')
    if D.swapMode==2 then
      if D.page==2 then energy(ui);x=D.byKey[D.focus] end
      I.TextWrapped(c,'点强度图选来源，再点下方目标格。只替换对应轨道。')
    end
  else D.swapMode=nil end
  local cols=max(1,min(#list,8,floor(I.GetContentRegionAvail(c)/(I.GetTextLineHeight(c)*2.65+10))-2))
  local first=floor((D.section-1)/cols)*cols+1
  local last=min(#list,first+cols-1)
  local unit=ui.unit(cols+2)
  local wide=unit*2+5
  local function head(label,id,tip)
    ui.btn(label:gsub('##','＃＃')..'##arr_head'..id,false,wide,nil,nil,tip)
  end
  pages(ui,'trackpage',ceil(#ids/5))
  head('声部',0,'列为目标段次序，行按工程选轨排列')
  for j=first,last do
    ui.same()
    if ui.btn(tostring(j)..'##arr_col'..j,D.section==j,unit,nil,nil,name(j)) then
      D.section=j;D.dirty=true;invalidate()
    end
  end
  for i=(D.trackpage-1)*5+1,min(#ids,D.trackpage*5) do
    local id=ids[i]
    local label=rows[i].index..' '..rows[i].name
    head(label,i,label)
    for j=first,last do
      local mask=D.masks[j]
      local v=mask[id]
      local src=type(v)=='string' and D.guid[v]
      local mark=src and 'R'..src.id or v==false and '休' or v and '失效' or '用'
      local tip=label..' · '..name(j)..' · '..(src and '取自 '..title(src) or mark)
      ui.same()
      if ui.btn(mark..'##arr_cell'..i..'_'..j,v~=false,unit,nil,nil,tip) then
        if D.swapMode==2 then
          if x and x.g then mask[id]=x.g else ui.msg('请先选择来源区域') end
        elseif D.swapMode==3 or v==false then mask[id]=nil
        else mask[id]=false end
        D.section=j;edited()
      end
    end
  end
end
-- 用户常在编曲时切回某一轨改音色。返回时不应把同一张矩阵意外打印成单轨版本。
-- 只在明确点按时查找全部轨道。先收齐所有 GUID 再改选择，避免删除某轨后只恢复一半。
local function members(ui,p,ids)
  local old=D.layout.members
  if old then
    local same=#ids==#old
    local has={}
    for _,id in ipairs(ids) do has[id]=true end
    for _,v in ipairs(old) do if not has[v] then same=false end end
    if same then return true end
    ui.I.TextWrapped(ui.c,'方案原选 '..#old..' 条轨道，当前选择已变化。')
    local w=ui.unit(2)
    if ui.btn('恢复方案选轨##arr_restore',false,w) then
      if R.GetPlayStateEx(p)~=0 then ui.msg('请停播后恢复选轨')
      else
        local found={}
        for i=0,R.CountTracks(p)-1 do
          local tr=R.GetTrack(p,i)
          found[R.GetTrackGUID(tr)]=tr
        end
        for _,g in ipairs(old) do
          if not found[g] then ui.msg('原轨已删除，请重新选轨');return false end
        end
        R.SetOnlyTrackSelected(found[old[1]])
        for i=2,#old do R.SetTrackSelected(found[old[i]],true) end
        invalidate()
      end
    end
    ui.same()
    if ui.btn('用当前选轨##arr_use',false,w) and #ids>0 then D.layout.members=ids;edited() end
    invalidate()
    return false
  end
  if #ids>0 then D.layout.members=ids;D.dirty=true end
  return true
end
local function fillPanel(ui,p,copy)
  local I,c=ui.I,ui.c
  local list=copy and D.queue or A.templates[D.preset]
  if #list==0 then return end
  local args={fill=D.fill}
  local op=copy and 'arrange_copy' or 'arrange_template'
  if not copy then args.preset=D.preset end
  local function name(i)
    if not copy then return list[i].name end
    local row=D.byKey[list[i].key]
    return row and title(row) or '失效'
  end
  D.section=min(#list,max(D.section,1))
  for i=1,#list do D.masks[i]=D.masks[i] or {} end
  local function change(i) D.section=min(#list,max(1,D.section+i));D.trackpage=1;D.dirty=true;invalidate() end
  local w=ui.unit(2)
  if ui.btn('上一段##arr',false,w) then change(-1) end
  ui.same()
  if ui.btn('下一段##arr',false,w) then change(1) end
  I.TextWrapped(c,('%d / %d · %s'):format(D.section,#list,name(D.section)))
  local row=D.masks[D.section]
  local length=row.length or 0
  local inherited=copy and '原段长度' or '模板 '..list[D.section].bars..' 小节'
  if copy then
    local src=D.byKey[list[D.section].key]
    if src then
      local a,b=bar(p,src.start),bar(p,src.finish)
      if b>a and math.abs(at(p,a)-src.start)<1e-6 and math.abs(at(p,b)-src.finish)<1e-6 then
        inherited='原长 '..(b-a)..' 小节'
      else inherited='原长 '..clock(src.finish-src.start) end
    end
  end
  local changed,v=ui.skin.integer('arr_bars',length,0,128,length==0 and '%d · '..inherited or '%d 小节',nil,'0 沿用原长 · 延长重复，缩短只裁副本右端 · Ctrl 点按可输入')
  if changed then row.length=v>0 and v or nil;edited() end
  -- 只校验要输出的段。其他失效段仍可留待修复。下游参数全部从 1 起算，不能沿用原队列下标。
  local first,last=1,#list
  if copy then
    first,last=timeline.scope(ui,D,#list)
    timeline.trial(ui,D,first,last)
    args.order={}
    for i=first,last do
      local row=D.byKey[list[i].key]
      if not row then I.TextWrapped(c,'第 '..i..' 段失效，请移除或缩小输出范围');invalidate();return end
      args.order[i-first+1]=row.id
    end
  end
  args.lengths={}
  for i=first,last do args.lengths[i-first+1]=D.masks[i].length or 0 end
  buttons(ui,{'只建区域','填充声部'},D.fill and 2 or 1,function(i)
    D.fill=i==2;args.fill=D.fill;edited()
  end,2,'mode')
  if D.fill then
    local n=R.CountSelectedTracks(p)
    if n>32 then invalidate();I.TextWrapped(c,'请选中不超过 32 条轨道。');return end
    local rows=tracks(p)
    -- 轨道被移动、重命名或勾选变化时依然绑定 GUID。新加入的轨道默认参与，非活动轨道不打印。
    local ids={}
    for i=1,n do ids[i]=R.GetTrackGUID(R.GetSelectedTrack(p,i-1)) end
    if not members(ui,p,ids) then return end
    if n==0 then invalidate();I.TextWrapped(c,'在编排区选择 1 至 32 条轨道，再分配每段声部。');return end
    matrix(ui,list,rows,ids,name)
    local mask=D.masks[D.section]
    buttons(ui,{'本段全开','本段留白','沿用上段'},nil,function(i)
      if i==3 and D.section==1 then ui.msg('当前是第一段');return end
      for _,id in ipairs(ids) do
        if i==3 then mask[id]=D.masks[D.section-1][id]
        elseif i==2 then mask[id]=false else mask[id]=nil end
      end
      edited()
    end,3,'mask')
    buttons(ui,{'沿用目标自动化','音量跟随'},D.follow and 2 or 1,
      function(i) D.follow=i==2;edited() end,2,'follow')
    args.automation=D.follow and 'volume' or 'keep'
    if D.follow then I.TextWrapped(c,'只复制已显示的线性音量包络，保护目标点和段外曲线。') end
    args.layers={}
    for i=first,last do
      local bits={}
      for j,id in ipairs(ids) do
        local value=D.masks[i][id]
        bits[j]=value==false and '0' or '1'
        if type(value)=='string' then
          local src=D.guid[value]
          if not src then I.TextWrapped(c,'第 '..i..' 段来源已删除，请还原失效格。');return end
          args.swaps=args.swaps or {}
          table.insert(args.swaps,(i-first+1)..':'..j..':'..src.id)
        end
      end
      args.layers[i-first+1]=table.concat(bits)
    end
    I.TextWrapped(c,copy and '落在原轨空白处。替换或改长度将重复来源或缩短副本。' or '使用选区内的完整循环。拖到 0 恢复模板长度。')
  end
  I.TextWrapped(c,('输出第 %d–%d 段 · 编辑光标 '):format(first,last)..clock(R.GetCursorPositionEx(p)))
  timeline.destination(ui,D,bar,at,clock)
  if ui.btn('预览编排##arr','go',-1) then execute(ui,op,args,true) end
end
local function detailPanel(ui)
  local I,c=ui.I,ui.c
  local x=D.byKey[D.focus]
  if not x then I.TextWrapped(c,'请先在编曲页建立区域。');return end
  I.Separator(c)
  local labels,idx={}
  for i,pair in ipairs(transitions) do labels[i]=pair[1];if pair[2]==D.kind then idx=i end end
  buttons(ui,labels,idx,function(i)D.kind=transitions[i][2];invalidate()end,5,'type')
  local changed,v=ui.skin.integer('arr_length',D.length,1,8,'段尾 %d 小节')
  if changed then D.length=v;invalidate() end
  local fade=D.kind=='fade_in' or D.kind=='fade_out'
  I.TextWrapped(c,fade and '选一段音频和所在轨道。截取素材开头对齐段尾，输出到新静音轨，原件保留。'
    or '选择一条已显示音量包络的轨道。仅写入衰减，遇到已有节点或曲线即停止。')
  if ui.btn('预览过渡##arr','go',-1) then
    execute(ui,'arrange_transition',{region=x.id,kind=D.kind,bars=D.length},true)
  end
end
return function(ui,p,detail)
  -- 与 EStudio 的工程会话同寿命。切换标签页保留声部草案，但清空预览，禁止跨项目直接提交。
  if ui.state and ui.state.arrange~=D then
    D=ui.state.arrange or {}
    D.pending,D.drag,D.overwrite,D.pull=nil,nil,nil,nil
  end
  if D.p~=p then reset(p) end
  if ui.state then ui.state.arrange=D end
  if D.detail~=detail then A.shutdown();invalidate();D.drag=nil;D.overwrite=nil;D.playScroll=nil;D.detail=detail end
  refresh(p)
  local I,c=ui.I,ui.c
  -- 试听中只显示进度、真实段位和停止入口，避免边听边改导致屏幕队列与播放清单不同。
  -- 切页、收起、换工程的收尾另由 EStudio.leave / tick 接管，不能依赖按钮可见。
  local playing=A.status()
  if playing then
    if R.ImGui_GetScrollY and R.ImGui_SetScrollY and not D.playScroll then D.playScroll=I.GetScrollY(c) end
    local section=playing.section>0 and ('第 '..playing.section..' 段 · ') or ''
    ui.skin.caption(section..'R'..playing.id..'    '..clock(playing.first)..' – '..clock(playing.last),ui.pal.accent_text)
    local pos=R.GetPlayPositionEx(p)
    ui.skin.progress(max(0,min(1,(pos-playing.first)/(playing.last-playing.first))))
    if ui.btn('停止试听并恢复##arr',true,-1) then A.shutdown() end
    I.TextWrapped(c,'按原时间线试听 · 未写入的声部替换、休止和目标自动化不参与')
    return
  end
  -- 从长队列下部发起试听，结束后保留原滚动位置，避免每次试听后都要重新寻找当前段。
  if D.playScroll then I.SetScrollY(c,D.playScroll);D.playScroll=nil end
  if not detail then
    buttons(ui,{'段落','模板','重排'},D.page,function(i)
      if D.page~=i then switchLayout(i) end
    end,3,'pages')
    if D.page~=1 then compare(ui) end
  end
  if detail or D.page~=2 then
    if #D.rows>0 then ui.text('段落强度 · '..#D.rows..' 段',ui.pal.gold) end
    energy(ui)
    focusPanel(ui,p,detail)
  end
  if detail then detailPanel(ui)
  elseif D.page==1 then manual(ui,p)
  elseif D.page==2 then
    local which=D.preset=='dance' and 1 or D.preset=='song' and 2 or 3
    buttons(ui,{'舞曲','主副歌','短版'},which,function(i)
      if D.preset~=presets[i] then switchLayout(2,presets[i]) end
    end,3,'preset')
    local list=A.templates[D.preset]
    local names,n={},0
    for i,x in ipairs(list) do names[i]=x.name;n=n+((D.masks[i] or {}).length or x.bars) end
    I.TextWrapped(c,n..' 小节 · '..#list..' 段')
    buttons(ui,names,D.section,function(i)D.section=i;D.trackpage=1;D.dirty=true end,5,'sections')
    fillPanel(ui,p,false)
  elseif D.page==3 then reorder(ui);fillPanel(ui,p,true) end
  confirm(ui,detail)
  local ok,why=drafts.flush(D)
  if not ok then ui.msg(why or '编曲草稿未保存，请查看本地空间') end
end,function(p)
  -- EStudio 回收标签页时释放最后一次绘制的列表和手势，避免关闭工程后仍保留大草稿。
  if D.p==p then D={} end
end
