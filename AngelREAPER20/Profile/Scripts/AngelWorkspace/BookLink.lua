-- 工作台与彼岸书房之间的本机交接。入口 main.tick / ESong / EFinish；文件格式见 LibraryApp/Handoff.cs。
-- 书房只写 .study，工作台只写交替快照 .a/.b。不会启动外部程序、改写书房 JSON 或在打开时导入音频。
local M=...
local r=reaper
local C=assert(loadfile(M.dir..'ECore.lua'))(M)
local B,cache={},{}
local pending=os.getenv('ANGEL2_CONTINUE')
local folder=M.data..'Handoff/'
local function identity(s) return (s:gsub('\\','/'):gsub('[A-Z]',string.lower)) end
local function base(key)
 local n=5381
 for i=1,#key do n=(n*33+key:byte(i))&0xffffffff end
 return folder..('%08x'):format(n)
end
local function line(...)
 local row={...}
 for i,x in ipairs(row) do row[i]=M.enc(x) end
 return table.concat(row,'|')..'\n'
end
local function audio(file)
 local ext=file and file:match('%.(%w+)$')
 return ext and ({wav=true,flac=true,mp3=true})[ext:lower()] and file:match('^%a:[/\\]') and not file:find('[%c]',1)
end
-- 哈希只缩短文件名。即使两个 RPP 目录碰撞，也要完整匹配身份；尾行用来识别中途断电的旧槽。
local function loadRows(file,key)
 local f=io.open(file,'rb')
 if not f then return 0 end
 local text=f:read(524289) or '';f:close()
 local k,n=text:match('^ANGEL22|([^|]+)|(%d+)\n')
 if k and M.dec(k)~=key then return -1 end
 if #text>524288 or not n or not utf8.len(text) or text:match('\nend|(%d+)\n$')~=n then return 0 end
 local rows={}
 for s in text:gmatch('[^\n]+') do
  local a={}
  for v in (s..'|'):gmatch('(.-)|') do a[#a+1]=M.dec(v) end
  rows[#rows+1]=a
 end
 return tonumber(n),rows
end
local function guid(s) return s and #s==32 and s:match('^%x+$') end
local function refresh(s)
 local _,rows=loadRows(s.file..'.study',s.key)
 s.notes,s.samples,s.share={},{},false
 local keep={}
 for _,a in ipairs(rows or {}) do
  if a[1]=='share' then s.share=a[2]=='1'
  elseif a[1]=='sample' and audio(a[2]) and #s.samples<18 then s.samples[#s.samples+1]=a[2]
  elseif a[1]=='note' and guid(a[2]) and guid(a[3]) and C.number(tonumber(a[4]),0,8640000) and a[7] then
   local ack=s.acks[a[2]]
   if ack and ack.token==a[3] then keep[a[2]]=ack else ack=nil end
   s.notes[#s.notes+1]={id=a[2],token=a[3],position=tonumber(a[4]),text=a[5],version=M.file(a[7]),
    done=(ack or {value=a[6]=='1'}).value}
  end
 end
 -- 原子替换瞬间的读取失败不能清掉未送达的回执。书房主动删除或重开才让旧回执失效。
 if rows then s.acks=keep end
end
local function state(p)
 local active,path=r.EnumProjects(-1,'')
 if p~=active or not path or not path:lower():match('^%a:[/\\].+%.rpp$') then return end
 local key=identity(path)
 local s=cache[p]
 if s and s.key==key then return s end
 s={key=key,file=base(key),serial=0,next='',page='',pos=0,prints={},acks={},poll=0}
 local best
 for _,ext in ipairs({'.a','.b'}) do
  local serial,rows=loadRows(s.file..ext,key)
  if serial<0 then s.conflict=true end
  if serial>s.serial then s.serial=serial;best=rows end
 end
 for _,a in ipairs(best or {}) do
  if a[1]=='state' and a[4] then s.page=a[2];s.pos=tonumber(a[3]) or 0;s.next=a[4]
  elseif a[1]=='done' and guid(a[2]) and guid(a[3]) then s.acks[a[2]]={token=a[3],value=a[4]=='1'}
  elseif a[1]=='print' and audio(a[2]) and tonumber(a[3]) and a[4] then s.prints[#s.prints+1]=a end
 end
 refresh(s);cache[p]=s
 return s
end
local function publish(p,s)
 if s.conflict then return false,'交接键冲突，未写入' end
 -- 发布批注、回执和导出都不能顺带改变位置或页签。仅 tick 与主动记录可以更新二者。
 local body={line('state',s.page,('%.4f'):format(s.pos),s.next)}
 for _,note in ipairs(C.notes(p,'review')) do
  body[#body+1]=line('review',note.position,note.text,note.done and '1' or '0')
 end
 for id,v in pairs(s.acks) do body[#body+1]=line('done',id,v.token,v.value and '1' or '0') end
 for _,a in ipairs(s.prints) do body[#body+1]=line(table.unpack(a)) end
 local raw=table.concat(body)
 if raw==s.last then return true end
 local n=s.serial+1
 local content=line('ANGEL22',s.key,n)..raw..line('end',n)
 if #content>524288 then return false,'交接清单过大，请先整理批注' end
 r.RecursiveCreateDirectory(folder,0)
 local target=s.file..(n%2==1 and '.a' or '.b')
 -- 避免另一个工作台的迟到写入。旧槽在新一轮完整写入之前一直可读。
 for _,ext in ipairs({'.a','.b'}) do
  local seq=loadRows(s.file..ext,s.key)
  if seq<0 or seq>s.serial then s.conflict=true;return false,'交接已由另一实例更新，请重开工作台' end
 end
 local f=io.open(target,'wb')
 if not f then return false,'无法写入书房交接目录' end
 local wrote=f:write(content)
 if not f:close() or not wrote or loadRows(target,s.key)~=n then return false,'交接保存失败，上次完整快照仍保留' end
 s.last=raw;s.serial=n
 return true
end
-- 仅“继续创作”携带指定工程，普通双击和切标签不移走光标。轮询每两秒一次，仅变更时落盘。
function B.tick(p,force)
 if not p or p~=r.EnumProjects(-1,'') or r.GetPlayStateEx(p)~=0 then return end
 local now=r.time_precise()
 if not force and cache[p] and now<cache[p].poll then return end
 local s=state(p)
 if not s then return end
 s.poll=now+2
 if pending and identity(pending)==s.key then
  pending=nil
  if s.serial>0 then
   if C.number(s.pos,0,8640000) then r.SetEditCurPos2(p,s.pos,true,false) end
   if s.page~='' then M.electronic.open(p,s.page);M.electronic.sessions[p].offer=nil end
  end
 end
 local session=M.electronic and M.electronic.sessions and M.electronic.sessions[p]
 refresh(s)
 -- 非空的“下次继续”固定位置和页签。自动位置仍随 workspace 本机草稿保存。
 -- 未确认恢复、收起或隐藏时，浏览也不能改变未固定的书房记录。仍同步已提交的工程回听意见。
 if not session then return end
 local borrowing=M.electronic.auditioning and M.electronic.auditioning(p)
 if s.next=='' and session.show and session.visible and not session.offer and not borrowing then
  s.pos=C.head(p);s.page=session.page
 end
 local ok,msg=publish(p,s)
 s.error=not ok and msg or nil
end
function B.forget(p) cache[p]=nil end
function B.list(p) local s=state(p);return s and s.notes or {} end
function B.next(p,text,position)
 local s=state(p)
 if not s then return nil,'请先保存工程' end
 if text==nil then return s.next end
 if position~=nil and not C.number(position,0,8640000) then return false,'无效续写时间' end
 local prev,pos,page=s.next,s.pos,s.page
 s.next=text=='' and '' or C.clean(text,160)
 if not s.next then s.next=prev;return false,'请用 160 字以内的一句话' end
 local session=M.electronic and M.electronic.sessions and M.electronic.sessions[p]
 s.pos=position or C.head(p);s.page=session and session.page or s.page
 -- 直接在电子侧栏记下一步时，制作窗口可能从未打开。旧版书房依赖非空页签识别续写入口。
 if s.page=='' then s.page='idea' end
 local ok,msg=publish(p,s)
 if not ok then s.next,s.pos,s.page=prev,pos,page
 else s.edit=nil end
 return ok,msg or (s.next~='' and '已固定续写点 · '..C.clock(s.pos) or '已解除固定，恢复自动续写')
end
function B.resolve(p,id,value)
 local s=state(p)
 if not s or type(value)~='boolean' then return false,'请检查工程和批注' end
 local token
 for _,a in ipairs(s.notes) do if a.id==id then token=a.token end end
 refresh(s)
 for _,a in ipairs(s.notes) do
  if a.id==id and a.token==token then
   local prev=s.acks[id]
   s.acks[id]={token=a.token,value=value}
   local ok,msg=publish(p,s)
   if ok then a.done=value else s.acks[id]=prev end
   return ok,msg or '已更新书房批注'
  end
 end
 return false,'书房记录已变更，请重新选择'
end
-- 只有文件已经存在且作者核对过范围，才登记渲染结果。打开或取消渲染对话框不代表导出成功。
function B.register(p,path,start,kind)
 local s=state(p)
 if not s or not audio(path) or not r.file_exists(path) or not C.number(start,0,8640000) or
    (kind~='mix' and kind~='stems') then return false,'请保存工程，选择可用的本地试听或分轨文件' end
 local prev=s.prints
 s.prints={{'print',path,tostring(start),kind}}
 for _,v in ipairs(prev) do if identity(path)~=identity(v[2]) and #s.prints<64 then s.prints[#s.prints+1]=v end end
 local ok,msg=publish(p,s)
 if not ok then s.prints=prev end
 return ok,msg or '已登记到书房，起点 '..C.clock(start)
end
-- MCP 只读已提交的作品字段，显式共享前不传正文、文件名、目录或未提交输入。
function B.context(p,offset,limit)
 local s=state(p)
 if not s then return {saved=false} end
 refresh(s)
 local out={saved=true,shared=s.share,open_count=0,samples=#s.samples,prints=#s.prints}
 out.pinned=s.next~=''
 if s.share then
  out.next_action=s.next;out.comments={}
  if out.pinned then out.anchor_position=s.pos;out.anchor_page=s.page end
 end
 for i,a in ipairs(s.notes) do
  if not a.done then out.open_count=out.open_count+1 end
  if s.share and i>offset and i<=offset+limit then
   out.comments[#out.comments+1]={id=a.id,position=a.position,text=a.text,done=a.done,version=a.version}
  end
 end
 if s.share and #s.notes>offset+limit then out.next_offset=offset+limit end
 return out
end
-- 借用掌机候选管理器的空槽判断、撤销与工程修订校验。重复点击不会触发原来的“再点一次移除”语义。
function B.accept(p,file)
 if not C.active(p) or not audio(file) or not r.file_exists(file) then return false,'附件离线或工程已切换' end
 local slots=dofile(M.dir..'../AngelStage/McpSlots.lua')({row=function(path)return {label=M.file(path),lower=identity(path)} end})
 slots.refresh()
 for _,row in ipairs(slots.items) do if row.lower==identity(file) then return false,'附件已在候选中' end end
 local ok,msg=slots.collect({path=file})
 return ok,msg or '已加入采样候选'
end
function B.draw(ui,p)
 local I,c=ui.I,ui.c
 local s=state(p)
 if not s then ui.text('保存工程后可与彼岸书房接续',ui.pal.muted);return end
 local count=0
 for _,a in ipairs(s.notes) do if not a.done then count=count+1 end end
 if ui.flow(('彼岸书房 · %d 待听 · %d 附件'):format(count,#s.samples),s.show) then refresh(s);s.show=not s.show end
 if s.error then I.TextWrapped(c,s.error) end
 if not s.show then
  if s.next~='' then I.TextWrapped(c,'下次继续 · '..C.clock(s.pos)..'   '..s.next) end
  return
 end
 local changed,text=ui.skin.input('bookNext','下次继续 · 用一句话给自己留个落点',s.edit or s.next)
 if changed then s.edit=text end
 local function tell(_,msg) ui.msg(msg) end
 if ui.flow('记到书房',false,'固定当前时间、页面与文字，之后浏览不会移动续写点') then tell(B.next(p,s.edit or s.next)) end
 if s.next~='' and ui.flow('解除固定 · '..C.clock(s.pos),false,'清空下次继续，恢复自动记录') then tell(B.next(p,'')) end
 if ui.flow(s.all and '只看待听' or '含已完成') then s.all=not s.all end
 for _,a in ipairs(s.notes) do
  if s.all or not a.done then
   I.PushID(c,a.id)
   I.TextWrapped(c,a.version..'   ·   '..a.text)
   if ui.flow('定位 '..C.clock(a.position)) and r.GetPlayStateEx(p)==0 then r.SetEditCurPos2(p,a.position,true,false) end
   if ui.flow(a.done and '重开' or '完成') then tell(B.resolve(p,a.id,not a.done)) end
   I.PopID(c)
  end
 end
 for i,file in ipairs(s.samples) do
  I.PushID(c,i);I.TextWrapped(c,M.file(file))
  if ui.flow('加入采样候选',false,file) then tell(B.accept(p,file)) end
  I.PopID(c)
 end
 I.Separator(c)
end
return B
