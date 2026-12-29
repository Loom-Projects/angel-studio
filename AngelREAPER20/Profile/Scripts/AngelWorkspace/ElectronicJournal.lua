-- 灵感、音色、待办、回听与旧版定位点的共用视图。由 EStudio 按需载入。
-- 旧定位点保留原有节拍、轨道及片段绑定；两类电子手记继续沿用原生主轨字段，和旧工程兼容。
local M,C=...
local r,J=reaper,M.studio
local B={}
local names={idea='灵感',sound='音色',todo='待办',review='回听',cue='轨道定位',next='下次继续'}
local function source(kind) return kind=='review' and 'review' or 'ideas' end
-- 一个录入器，不合并工程内的节拍书签、普通秒数手记与书房锚点。编辑中只动本机草稿。
-- 首字锁定秒数；轨道定位额外使用提交时的所选轨和片段。空的回听点是唯一允许无正文的工程记录。
function B.record(p,kind,raw,at)
 if not C.active(p) or not C.number(at,0,8640000) then return false,'请停止录音并回到原工程' end
 if not names[kind] then return false,'记录分类无效' end
 local text=C.clean(raw,kind=='next' and 160 or 256)
 if kind=='review' and raw=='' then text='此处需要复听' end
 if not text then return false,kind=='next' and '请填写 1–160 字' or '请填写 1–256 字' end
 if kind=='next' then
  if not M.bookLink then return false,'书房交接暂不可用' end
  return M.bookLink.next(p,text,at)
 end
 if kind=='cue' then
  if r.CountSelectedTracks(p)~=1 then return false,'请选一条目标轨道' end
  local ok,why=J.add(p,'electronic','轨道定位',text,at)
  return ok,why or '已添加轨道定位'
 end
 local key=source(kind)
 local data,why=C.room(p,key,at,kind,text)
 if not data then return false,why end
 return C.write(p,'记入'..names[kind]..' · '..C.clock(at),function()
  C.raw(p,key,data)
 end,true)
end
-- 各页仍使用原草稿键。分类菜单直接提交到所选位置，取消菜单不改时间、正文或选区。
function B.capture(ui,p,s,key,clock,kind,mark)
 local I,c=ui.I,ui.c
 local before,stamp=s[key] or '',s[clock]
 local changed,value=ui.skin.input('jot_'..key,'记一下 · 首字锁定时间',before)
 if changed then
  if value=='' then s[clock]=nil elseif before=='' or not stamp then s[clock]=C.head(p) end
  s[key]=value
 end
 local function save(as)
  local draft=s[key] or ''
  local at=draft~='' and s[clock] or nil
  local ok,why=B.record(p,as,draft,at or C.head(p))
  if ok then s[key]='';s[clock]=nil end
  ui.msg(why)
 end
 local label=kind=='review' and '记录此刻 · M' or '记入'..names[kind]
 if s[clock] and (s[key] or '')~='' then label='记到 '..C.clock(s[clock])..' · '..names[kind] end
 if ui.flow(label,'go','按首次输入时间提交，空白回听只记录当前时刻') or mark then save(kind) end
 if ui.flow('其他分类',false,'直接记为待办、回听、轨道定位或书房续写点') then I.OpenPopup(c,'##jotAs') end
 if I.BeginPopup(c,'##jotAs') then
  for _,id in ipairs({'idea','sound','todo','review','cue','next'}) do
   if id~=kind and I.Selectable(c,names[id]) then save(id) end
  end
  I.EndPopup(c)
 end
 return (s[key] or '')~=before or stamp~=s[clock]
end
-- 记录编号由行号派生，只接受当前修订的整行匹配，防止撤销后旧菜单误操作下一行。
function B.change(p,key,old,kind)
 local rows,err=C.notes(p,key)
 local v=rows[old.id]
 if err or not v or v.position~=old.position or v.kind~=old.kind or v.done~=old.done or v.text~=old.text then
  return false,err or '记录有变化，请重新选择'
 end
 local other,data
 if kind=='toggle' then v.done=not v.done
 elseif names[kind] and kind~='cue' and kind~='next' then
  other=source(kind)
  v.done=false;v.kind=kind
  if other~=key then
   local dest,why=C.notes(p,other)
   if why then return false,why end
   dest[#dest+1]=table.remove(rows,old.id)
   data,why=C.pack(dest);if not data then return false,why end
  end
 else return false,'无法转换此类型' end
 local original,why=C.pack(rows);if not original then return false,why end
 return C.write(p,kind=='toggle' and '切换完成状态' or '移至'..names[kind],function()
  if data then C.raw(p,other,data) end
  C.raw(p,key,original)
 end)
end
-- 只有明确确认归档才释放容量。先持久化和逐字回读，写盘失败、切换工程或内容变化均不移除原记录。
-- 本机归档文件独立于工程撤销。撤销只恢复工程里的行，不删除用户的备份。
function B.archive(p,key,all,expected)
 if not C.active(p) or r.GetPlayStateEx(p)~=0 then return false,'请停止走带后归档' end
 local before=C.raw(p,key)
 if expected~=before then return false,'清单有变化，请重新确认' end
 local rows,err=C.notes(p,key)
 if err then return false,err end
 local keep,lines={}, {'# 安格尔 · '..(key=='review' and '回听' or '创作')..'归档',''}
 for _,row in ipairs(rows) do
  if all or row.done then
   lines[#lines+1]=('- [%s] %s  ·  %s  ·  %.7f 秒  ·  %s'):format(row.done and 'x' or ' ',
     names[row.kind] or row.kind,C.clock(row.position),row.position,row.text)
  else keep[#keep+1]=row end
 end
 if #rows==#keep then return false,'没有可归档的记录' end
 local root=M.data..'ElectronicNotes/'
 local body=table.concat(lines,'\n')
 local encoded,why=C.pack(keep);if not encoded then return false,why end
 local id,why=J.unique(root,'.md',body)
 if not id or M.read(root..id..'.md')~=body then return false,why or '备份回读失败，保留全部记录' end
 local ok,info=C.write(p,'归档 '..(#rows-#keep)..' 条记录',function()
  assert(C.raw(p,key)==before,'归档期间清单发生变化')
  C.raw(p,key,encoded)
 end)
 if ok and r.CF_ShellExecute then r.CF_ShellExecute(root) end
 return ok,info
end
local function refresh(p,s,key)
 local rev=r.GetProjectStateChangeCount(p)
 if s.rev==rev and s.key==key then return true end
 local list={}
 for _,field in ipairs({'ideas','review'}) do
  if field==key or key=='all' then
   local rows,why=C.notes(p,field)
   if why then return nil,why end
   for i=#rows,1,-1 do
    local q=rows[i]
    list[#list+1]={k=field,q=q,id=field..q.id,time=q.position,
      label=(names[q.kind] or q.kind)..'   '..q.text}
   end
  end
 end
 if key=='all' then
  for _,q in ipairs(J.list(p)) do
   list[#list+1]={k='cue',q=q,id='cue'..q.id,time=q.time,label=q.kind..'   '..q.title}
  end
  table.sort(list,function(a,b) if a.time==b.time then return a.id<b.id end;return a.time<b.time end)
 end
 s.rev=rev;s.key=key;s.rows=list;s.show=nil;s.selected=nil
 return true
end
-- 每页最多 12 行。搜索只在输入变化时执行，旧版定位点不复制到电子笔记，也不纳入手记批量归档。
function B.draw(ui,p,s,key)
 local I,c=ui.I,ui.c
 local ok,why=refresh(p,s,key)
 if not ok then I.TextWrapped(c,why);return end
 if #s.rows==0 then return end
 local function act(ok,msg) ui.msg(msg or (ok and '已更新' or '未完成')) end
 if key=='all' or #s.rows>8 then
  I.SetNextItemWidth(c,-1)
  local changed,term=I.InputTextWithHint(c,'##filter'..key,'搜索记录与类别',s.term or '')
  if changed then s.term=term;s.show=nil;s.page=1 end
 else s.term='' end
 if ui.flow('未完成##'..key,s.todo) then s.todo=not s.todo;s.show=nil;s.page=1 end
 if key~='all' and ui.flow('归档##'..key,false,'先备份并校验，再释放本页容量') then s.archive=not s.archive end
 if s.archive and key~='all' then
  I.TextWrapped(c,'范围为本类全部记录，包含筛选隐藏的条目。归档后可在工程中撤销。')
  for _,item in ipairs({{'归档已完成',false},{'归档全部',true}}) do
   if ui.flow(item[1]) then
    local stamp=C.raw(p,key)
    if r.MB('将'..(key=='review' and '回听清单' or '灵感、待办和音色')..'中的'..
       (item[2] and '全部记录' or '已完成记录')..'另存本机并从工程移除？','安格尔 · 归档',4)==6 then
     act(B.archive(p,key,item[2],stamp));s.archive=false;return
    end
   end
  end
 end
 if not s.show then
  s.show={}
  for _,row in ipairs(s.rows) do
   if (not s.todo or not row.q.done) and row.label:lower():find((s.term or ''):lower(),1,true) then
    s.show[#s.show+1]=row
   end
  end
 end
 local last=math.max(1,math.ceil(#s.show/12))
 s.page=math.max(1,math.min(last,s.page or 1))
 if last>1 then
  if ui.flow('上一页##'..key) then s.page=math.max(1,s.page-1) end
  if ui.flow('下一页##'..key) then s.page=math.min(last,s.page+1) end
  ui.text(('%d / %d    ·    %d 条'):format(s.page,last,#s.show),ui.pal.sub)
 end
 if #s.show==0 then I.TextWrapped(c,'没有与筛选条件匹配的记录') end
 for i=(s.page-1)*12+1,math.min(#s.show,s.page*12) do
  local row=s.show[i]
  local q,legacy=row.q,row.k=='cue'
  local label=C.clock(row.time)..'   '..row.label:gsub('##','＃＃')
  if ui.btn((q.done and '重开' or '完成')..'##done'..row.id,q.done,I.GetTextLineHeight(c)*3.4) then
   if legacy then act(J.toggle(p,q)) else act(B.change(p,row.k,q,'toggle')) end
   return
  end
  ui.same()
  if ui.btn(label..'##jump'..row.id,s.selected==row.id,-1,nil,nil,label..' · 定位并展开') then
   s.selected=s.selected~=row.id and row.id or nil
   if C.active(p) and s.selected and (not ui.flush or ui.flush()) then
    if legacy then local ok,msg=J.jump(p,q);if not ok then ui.msg(msg) end
    else r.SetEditCurPos2(p,row.time,true,true) end
   end
  end
  if s.selected==row.id then
   I.TextWrapped(c,row.label)
   if legacy then
    if ui.flow('移除定位点') and r.MB('移除此定位点？保留关联媒体。','安格尔',4)==6 then act(J.remove(p,q));return end
   else
    for _,k in ipairs({'idea','sound','todo','review'}) do
     if q.kind~=k and ui.flow('转为'..names[k]) then act(B.change(p,row.k,q,k));return end
    end
   end
  end
 end
end
return B
