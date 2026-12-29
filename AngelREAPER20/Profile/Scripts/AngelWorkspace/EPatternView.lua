-- 安格尔 · 乐段实验手动工作台。状态按工程标签隔离，字体/悬停/描边均由共享 SkinVector 控件处理。
-- 直接操作仅用于可撤回的选择；追加媒体、现场布置和移除登记必须先看到影响范围再确认。
local P,S,A,L,X,landing=...
local R=reaper
local states={}
local function forget(p) states[p]=nil end
local function release()
 -- 标签切换时取消悬空的按住和拖放手势，下次回来必须重新按下。
 for _,u in pairs(states) do u.hold=nil;u.drag=nil;u.drop=nil end
end
local function view(p)
 local u=states[p]
 if not u then
  u={name='',page=1,index=1,repeats=1,category=1,region=false}
  states[p]=u
 end
 -- 只有工程发生变化才扫描引用轨，播放期间不在每帧遍历整首歌或加载素材块。
 local now=R.GetProjectStateChangeCount(p)
 if not u.snapshot or u.rev~=now then
  local ok,s=pcall(X.read,p)
  if not ok then s={ok=false,error=tostring(s),scenes={}} end
  u.rev=now;u.snapshot=s
  u.index=math.max(1,math.min(u.index,#s.scenes))
  u.cells={}
  for j,scene in ipairs(s.scenes) do
   local column={}
   for _,cell in ipairs(scene.cells) do column[cell.track_guid]=cell end
   u.cells[j]=column
  end
 end
 return u,u.snapshot
end
local function draw(ui,p)
 local u,s=view(p)
 local I,c=ui.I,ui.c
 local mem,live=L.state(p)
 local trial=mem.trial
 local listening=live and live.held
 -- 保持按住试听的按钮稳定，别在第一帧播放后切换成演奏界面，丢失鼠标释放事件。
 if live and live.held then live=nil end
 local flow,btn,same=ui.flow,ui.btn,ui.same
 local function line(t) I.TextWrapped(c,t) end
 if not s.ok then
  L.release()
  line(s.error)
  if trial and flow('放弃试验') then X.cancel(p);u.snapshot=nil end
  return
 end
 local function report(fn,...)
  local ok,done,result=pcall(fn,...)
  if not ok then ui.msg(tostring(done));return end
  if result then ui.msg(result) end
  if done then u.snapshot=nil;u.pending=nil end
  return done
 end
 local function run(op,args)
  if trial then return report(X.edit,p,op,args) end
  local ok=report(P.apply,p,op,args)
  if ok and (op=='pattern_capture' or op=='pattern_save' or op=='pattern_variant') then
   u.index=#s.scenes+1;u.name='';u.jump=true
  end
  return ok
 end
 local function confirm(plan,act)
  local ok,result,why=pcall(plan)
  if ok and result then u.pending={title=result.summary,signature=result.signature,act=act,plan=plan}
  else ui.msg(ok and why or tostring(result)) end
 end
 local function ask(op,args)
  confirm(function()return P.plan(p,op,args) end,function()run(op,args) end)
 end
 local function askStage(kind)
  confirm(function()return L.plan(p,kind) end,function(sig)
   if report(L.create,p,kind,sig) and kind~='ab' then u.category=2 end
  end)
 end
 if trial then u.category=1
 elseif live then
  u.category=2
  if btn('停止排练','go',-1) then report(function()L.close();return true,mem.notice end);return end
 else
  local w=ui.unit(2)
  for i,caption in ipairs({'组合','演奏'}) do
   if i>1 then same() end
   if btn(caption..'##patternTab'..i,u.category==i and 'tab' or 'offtab',w) then
    u.category=i;u.pending=nil;u.drop=nil
   end
  end
 end
 -- 不用模态对话框或系统窗口。确认按钮与预览在同一位置，参数/光标/工程改变则要求重新预览。
 if u.pending then
  local job=u.pending
  line(job.title)
  local w=ui.unit(2)
  if btn('确认##write','go',w) then
   u.pending=nil
   local ok,v,why=pcall(job.plan)
   if not ok or not v then ui.msg(ok and why or tostring(v))
   elseif v.signature~=job.signature then ui.msg('目标有变化，请重新预览')
   else job.act(job.signature) end
  end
  same();if btn('返回##write',false,w) then u.pending=nil end
  return
 end
 local function nameInput()
  local changed,text=ui.skin.input('patternName','名称可留空，自动编号',u.name)
  if changed then u.name=text end
 end
 local function named() return {name=u.name:find('%S') and u.name or nil} end
 if u.category==1 then
  if trial then
   -- 新的排练副本必须额外确认，普通按住手势只改变暂时的走带范围。每次按下只尝试一次。
   local held,over,activated
   local focused=I.IsWindowFocused(c,I.FocusedFlags_RootAndChildWindows()) and I.IsMouseDown(c,0)
   for side,title in ipairs({'按住听 A','按住听 B'}) do
    flow(title,listening==side,(side==1 and '原组合' or '试验组合')..' · 拖到另一侧同拍对照，松手退出')
    -- ImGui 在按住过程中把 Active ID 留在起始按钮；滑动目的地需用本帧的真实矩形判定。
    if focused and I.IsItemVisible(c) then
     if I.IsItemActive(c) then held=side;activated=I.IsItemActivated(c) end
     local x,y=I.GetMousePos(c)
     local l,t=I.GetItemRectMin(c)
     local right,bottom=I.GetItemRectMax(c)
     if x>=l and x<right and y>=t and y<bottom then over=side end
    end
   end
   if held then
    if not u.hold then
     if activated then report(L.hold,p,held) end
    elseif listening and over and over~=u.hold then report(L.slide,p,over) end
    -- 即便定位失败也要离开该按钮再重试，避免每帧扫描媒体或连续弹提示。
    u.hold=over or u.hold or held
    L.touch()
   else u.hold=nil;L.release() end
   if flow('准备 A/B',false,'原位置无法直接试听时，在工程尾创建两段实际排练副本') then askStage('ab') end
   if flow('采用 B','go','一次提交所有格子替换、锁定和搭配。可一次撤销') then
    if report(X.commit,p) then u.send=true;u.manage=false end
    return
   end
   if flow('暂存 B',false,'保留本机草稿并返回 A。再次打开需保持原登记不变') then report(X.park,p);return end
   if flow('放弃 B',false,'丢弃格子与搭配改动。已确认创建的排练副本可在演奏页撤回或停用') then report(X.cancel,p);return end
   if mem.ab==trial then
    if mem.label and R.Undo_CanUndo2(p)==mem.label then
     if flow('撤回排练副本') then report(L.withdraw,p) end
    elseif flow('停用本轮副本') then
     confirm(function()return L.retire(p)end,function(sig)report(L.retire,p,sig)end)
    end
   end
   line('同一行拖动替换 · 按住 A 或 B 后滑向另一侧同拍试听')
  else
   nameInput()
   if flow('登记选段','go','选中完整片段。也可只划时间选区，登记范围内全部完整片段') then
    if R.CountSelectedMediaItems(p)==0 then ask('pattern_capture',named())
    else run('pattern_capture',named()) end
   end
   if #s.scenes==0 then
    line('先选中一组鼓、贝斯或其他片段。要包含首尾留白，可同时划出完整的循环范围。')
    return
   end
   if mem.saved then
    if flow('继续 B',false,'恢复上次未采用的本机试验；原登记发生变动时会拒绝恢复') then report(X.resume,p);return end
    if flow('清除 B 草稿') then
     confirm(function()return {summary='仅清除本机未采用的 B 草稿，原组合保留。'}end,function()report(X.cancel,p)end)
    end
   elseif flow('试验 A/B',false,'临时换搭配，按住试听，确认后一次写入') then report(X.begin,p);return end
   if flow('送往编曲',u.send,'展开写入选项或拖动列号；确认前不改动工程') then
    u.send=not u.send;u.manage=false
   end
   if flow('管理',u.manage,'另存组合、独立变体、改名及移除登记') then
    u.manage=not u.manage;u.send=false
   end
   if u.manage then
    if flow('另存组合',false,'保存当前各行选择，继续跟随源片段的内容编辑') then run('pattern_save',named()) end
    if flow('独立变体',false,'复制到工程尾并登记。新 MIDI 可单独改写，音频沿用原文件') then ask('pattern_variant',named()) end
    if flow('改名',false,'使用顶部名称框') then run('pattern_rename',{scene=u.index,name=u.name}) end
    if flow('移除登记',false,'仅移除矩阵引用，不删除任何片段') then ask('pattern_erase',{scene=u.index}) end
   end
  end
  I.Separator(c)
  -- 轨道栏保留可读宽度。矩阵分页按当前可用宽度和字号计算，不以 Windows 缩放系数再次乘算。
  local width=I.GetContentRegionAvail(c)
  local em=I.GetTextLineHeight(c)
  local compact=width<em*14
  local fix=math.max(30,math.floor(em*2.25))
  local cells=math.max(1,math.min(8,#s.scenes,math.floor((width-(compact and 0 or em*5.5)-fix*2-20)/(fix+6))))
  local pages=math.ceil(#s.scenes/cells)
  if u.jump then u.page=math.ceil(u.index/cells);u.jump=nil end
  u.page=math.min(pages,u.page)
  if pages>1 then
   local w=ui.unit(3)
   if btn('上一页##patterns',false,w) then u.page=math.max(1,u.page-1) end
   same();btn(u.page..' / '..pages..'##page',false,w)
   same();if btn('下一页##patterns',false,w) then u.page=math.min(pages,u.page+1) end
  end
  local first=1+(u.page-1)*cells
  local last=math.min(first+cells-1,#s.scenes)
  local unit=ui.unit(cells+2+(compact and 0 or 2))
  local wide=unit*2+5
  if not compact then btn('声部##header',false,wide);same() end
  btn('锁##header',false,unit);same();btn('休##header',false,unit)
  for i=first,last do
   same()
   local item=s.scenes[i]
   local clicked=btn(i..'##select'..i,i==u.index,unit,nil,nil,item.name..' · 点击整列切换，拖到落点仅预览，保留锁定行')
   if not trial and I.IsItemActive(c) and I.IsMouseDragging(c,0) and not u.drop then
    u.drop={scene=i,signature=s.signature}
   end
   if clicked and not u.drop then u.index=i;run('pattern_scene',{scene=i}) end
  end
  -- 拖列头和按钮共用落点逻辑。跨页、切换工程、来源变动时中断拖放，不继续发送。
  if not trial and (u.drop or u.send) and not landing(ui,p,u,s,confirm,report) then return end
  for j,row in ipairs(s.rows) do
   local key=row.track_guid
   -- 不直接用任意轨道名作为 ID，防止同名轨道或名称中含 ## 时覆盖相邻按钮。
   local caption=row.name:gsub('##','＃＃')
   if btn(caption..'##track'..j,false,compact and -1 or wide,nil,nil,row.name..' · 定位轨道') then
    if R.GetPlayStateEx(p)==0 then
     for k=0,R.CountTracks(p)-1 do
      local tr=R.GetTrack(p,k)
      if R.GetTrackGUID(tr)==key then R.SetOnlyTrackSelected(tr);R.Main_OnCommand(40913,0);break end
     end
    end
   end
   if not compact then same() end
   if btn((row.locked and '锁' or '开')..'##lock'..j,row.locked,unit,nil,nil,'保留这行，切换其他场景时不换声音') then
    run('pattern_lock',{track_guid=key,locked=not row.locked})
   end
   same()
   if btn('休##rest'..j,row.scene==0,unit,nil,nil,'让该声部在组合内休止，不修改源轨') then
    run('pattern_cell',{track_guid=key,scene=0})
   end
   for i=first,last do
    local cell=u.cells[i][key]
    local caption=not cell and '–' or cell.issue and '!' or tostring(i)
    local hint=cell and (cell.issue or (s.scenes[i].name..' · '..row.name..' · '..cell.count..' 个片段')) or '该段没有此声部'
    same()
    local clicked=btn(caption..'##choice'..j..'_'..i,row.scene==i,unit,nil,nil,hint)
    if trial then
     -- 拖放手势只对本帧可见、同轨且未锁定的格子有效。坐标来自实际控件矩形，不假定屏幕 DPI。
     if I.IsItemActivated(c) and cell and not cell.issue and not row.locked then
      u.drag={guid=key,source=i}
     end
     local d=u.drag
     if d and d.guid==key and i~=d.source and I.IsItemVisible(c) then
      local x,y=I.GetMousePos(c)
      local l,t=I.GetItemRectMin(c)
      local r,b=I.GetItemRectMax(c)
      if x>=l and x<r and y>=t and y<b then
       I.SetTooltip(c,('松开将第 %d 格引用放入第 %d 格'):format(d.source,i))
       if I.IsMouseReleased(c,0) then
        run('replace',{track_guid=key,scene=d.source,dest=i})
        u.drag=nil
       end
      end
     end
    end
    if clicked then
     if cell and not cell.issue then run('pattern_cell',{track_guid=key,scene=i}) else ui.msg(hint) end
    end
   end
  end
  I.Separator(c)
  if trial then
   if not I.IsMouseDown(c,0) then u.drag=nil end
   return
  end
  local sel=s.scenes[u.index]
  if sel then
   line(('%02d　%s　%.2f 拍'):format(u.index,sel.name,sel.length_qn))
   if flow('定位原段',false,'定位对应的首个源片段，保留现有时间选区') then
    report(function()
     local b=S.read(p)
     local part=b.scenes[u.index]
     local index=A.index(p,b)
     for g,cell in pairs(part.cells) do
      local issue=A.issue(p,index[g],cell)
      if not issue then
       R.SetEditCurPos2(p,R.TimeMap2_QNToTime(p,cell[1].at-cell[1].off),true,false)
       return true
      end
     end
     return false,'找不到完整来源，请重新登记'
    end)
   end
  end
  line('点列号整段切换，点格子混搭。锁定行保持不变，休止行留白。感叹号表示源已变化。')
 else
  if not live then
   if flow('排练全组','go','将各列分别套用锁定行，在工程尾建立独立副本') then askStage('all') end
   if flow('排练当前') then askStage('single') end
   if flow('选排练副本',false,'选中所有带排练标记的片段，导出前可手动检查、静音或删除') then
    report(A.select,p,nil,true)
   end
   if flow('集中收回',false,'预览所有轮次的静音范围，已移位、编组或重新登记的副本由你手动核对') then
    confirm(function()return L.collect(p)end,function(sig)report(L.collect,p,sig)end)
   end
   if mem.warning then line(mem.warning) end
   if #mem.blocks==0 then
    line('建立排练区后，点击场景即可循环试听，再点击其他场景排队切换。')
    return
   end
   if flow(u.whole and '整段切换' or '小节切换',u.whole,'再次点击切换量化方式') then u.whole=not u.whole end
   if flow(u.record and '记录开' or '记录关',u.record,'记录演奏顺序，不录音。停止时补齐最后一段') then u.record=not u.record end
  end
  I.Separator(c)
  local cur=live and live.index
  for i,v in ipairs(mem.blocks) do
   local tag=live and live.pending==i and '待切换　' or i==cur and '播放中　' or ''
   if btn(tag..i..'　'..v.name..'##live'..i,i==cur,-1,nil,nil,'点击开始或排队，再点待切换场景取消') then
    report(L.launch,p,i,u.whole,u.record)
   end
  end
  if mem.notice then line(mem.notice) end
  if #mem.order>0 then
   local sequence={}
   for i,entry in ipairs(mem.order) do sequence[i]=tostring(entry.index) end
   line('演奏 '..#mem.order..' / 64　'..table.concat(sequence,' · '))
   if not live then
    if flow('印演奏','go') then confirm(function()return L.take(p) end,function(sig)report(L.take,p,sig)end) end
    if flow('清空记录') then
     confirm(function()return {summary='只清除本次演奏顺序，无法撤回。保留排练区和全部媒体。'}end,
      function()report(L.discard,p,false)end)
    end
   end
  elseif not live then
   if mem.label and R.Undo_CanUndo2(p)==mem.label then
    if flow('撤回排练副本',false,'仅当排练区仍处于撤销栈顶时可用') then report(L.withdraw,p) end
   elseif flow('停用本轮副本',false,'只静音身份与范围均未变的本轮片段，保留后续编辑') then
    confirm(function()return L.retire(p)end,function(sig)report(L.retire,p,sig)end)
   end
   if flow('解除关联',false,'遗忘本轮排练位置，不修改或移除时间线上任何片段') then
    confirm(function()return {summary='仅忘记排练位置。时间线上的排练副本仍会发声。'}end,
     function()report(L.discard,p,true)end)
   end
  end
  line('导出时请排除排练区。已保存工程可从本机草稿恢复排练引用与演奏顺序。')
 end
end
return draw,forget,release
