-- 安格尔 · 电子乐段实验入口。工作台在 busy() 期间调 tick(p)，面板调 draw(ui,p)，退出调用 close()。
-- MCP 与手动按钮只经 read/plan/apply 读写，演奏、播放与停止只接受本地手势。
-- plan 返回无路径的确定性说明；包含媒体块和宿主指针的执行闭包仅限 apply 同帧使用。
local M=...
local R=reaper
local S=assert(loadfile(M.dir..'EPatternStore.lua'))(M)
local A=assert(loadfile(M.dir..'EPatternMedia.lua'))(S)
local refs=assert(loadfile(M.dir..'EPatternRefs.lua'))(S,A,M.drafts)
local L=assert(loadfile(M.dir..'EPatternLive.lua'))(S,A,M.drafts,refs)
local P={}
local function check(ok,why) if not ok then error(why,0) end end
local function active(p)
 check(p and R.EnumProjects(-1,'')==p,'工程标签已变化，请重新选择')
end
local function count(n,max)
 return type(n)=='number' and n%1==0 and n>=1 and n<=max
end
local function rev(p) return R.GetProjectStateChangeCount(p) end
-- 只有人手展开落点或 MCP 明确查询时才需要统计曲尾。共享按工程修订缓存的结果，
-- 不把排练统计塞进每帧的矩阵行查询。单独加载乐段（例如离线验收）时按需初始化。
function P.span(p,force)
 active(p)
 M.span=M.span or assert(loadfile(M.dir..'Span23.lua'))(M)
 return M.span.get(p,force)
end
local fields={
 pattern_mix={choices=true},
 pattern_capture={name=true},pattern_save={name=true},pattern_variant={name=true},
 pattern_cell={track_guid=true,scene=true},pattern_lock={track_guid=true,locked=true},
 pattern_rename={scene=true,name=true},pattern_scene={scene=true},pattern_erase={scene=true},
 pattern_print={position=true,repeats=true,region=true,scene=true},
}
-- 禁止把拼写错误或多余参数解释成缺省值，例如 position 拼错时不能悄悄在工程尾落地。
local function validate(b,op,args)
 local allow=fields[op]
 check(allow and type(args)=='table','未知乐段操作')
 for k in pairs(args) do check(allow[k],'乐段操作包含不支持的参数') end
 local n,g=args.scene,args.track_guid
 if allow.scene and (op~='pattern_print' or n~=nil) then
  check(count(n,#b.scenes) or (op=='pattern_cell' and n==0),'场景编号不存在')
 end
 if allow.track_guid then check(type(g)=='string' and b.locked[g]~=nil,'轨道未在矩阵中登记') end
 if allow.locked then check(type(args.locked)=='boolean','请明确是否锁定') end
 if args.name~=nil then S.name(args.name) end
 if args.repeats~=nil then check(count(args.repeats,16),'重复次数应在 1–16 之间') end
 if args.region~=nil then check(type(args.region)=='boolean','请明确是否建立区域') end
 if args.position~=nil then
  check(type(args.position)=='number' and args.position>=0 and args.position<86400*7,'请核对写入位置，单位为秒')
 end
end
local function read(p,scratch)
 active(p)
 local b,raw
 if scratch then b,raw=scratch.bank,scratch.old else b,raw=S.read(p) end
 local index=A.index(p,b)
 local out={ok=true,rows={},scenes={},performing=L.playing(p),signature=S.mark(raw..'@'..rev(p))}
 -- 工作台的 B 方案属于作者的临时试验，MCP 只见状态与已确认的矩阵，不能取得草稿内容。
 local mem=L.state(p)
 out.trial_active=mem.trial~=nil
 out.trial_saved=mem.saved~=nil
 out.performance_count=#mem.order
 out.rehearsal_count=#mem.blocks
 out.rehearsal_tracked=refs.count(mem)
 for i,s in ipairs(b.scenes) do
  local row={scene=i,name=s.name,length_qn=s.length_qn,cells={}}
  for _,g in ipairs(b.rows) do
   if s.cells[g] then
    local issue=A.issue(p,index[g],s.cells[g])
    row.cells[#row.cells+1]={track_guid=g,count=#s.cells[g],available=issue==nil,issue=issue}
   end
  end
  out.scenes[i]=row
 end
 for _,g in ipairs(b.rows) do
  local selected=b.scenes[b.choices[g]]
  local issue=selected and A.issue(p,index[g],selected.cells[g])
  out.rows[#out.rows+1]={track_guid=g,name=index[g].name,scene=b.choices[g],locked=b.locked[g],
    available=index[g].tr~=nil and not issue,issue=issue}
 end
 return out
end
function P.read(p)
 local ok,s=pcall(read,p)
 if ok then
  -- 附加信息不可用时旧版调用方仍能读取登记矩阵。不给出凭空补零的长度和排练数。
  local valid,span=pcall(P.span,p)
  if valid and span then
   s.song_end=span.song_end;s.host_end=span.host_end
   s.rehearsals=span.rehearsals;s.active_rehearsals=span.active
  end
  return s
 end
 return {ok=false,error=tostring(s),rows={},scenes={},performing=false}
end

local function saveMatrix(p,old,new,description)
 if new==old then return true,'当前组合已是该状态' end
 R.Undo_BeginBlock2(p)
 local ok,why=pcall(S.write,p,old,new)
 R.Undo_EndBlock2(p,'安格尔 · '..description,-1)
 if not ok then return false,tostring(why) end
 return true,description..'，可一次撤销'
end
local function prepare(p,op,args)
 active(p)
 check(not L.state(p).trial,'临时试验尚未提交，请先在乐段页采用或放弃')
 check(not L.playing(p),'排练中请用现场切换，先停止排练再改矩阵')
 check(R.GetPlayStateEx(p)==0,'请先停止播放或录音')
 local b,old=S.read(p)
 validate(b,op,args)
 local n,g=args.scene,args.track_guid
 local summary,extra,batch
 local track
 if g then
  -- 确认时同时展示轨道编号和名称，区分重名轨。失联行仍可解锁或休止以修复组合。
  local tr=M.lookup(p,g)
  if tr then
   local _,label=R.GetTrackName(tr,'')
   track=('#%d「%s」'):format(R.GetMediaTrackInfo_Value(tr,'IP_TRACKNUMBER'),(label or ''):gsub('%c',' '))
  else track='失联轨道 '..g:sub(2,9) end
 end
 if op=='pattern_mix' then
  -- 按屏幕行顺序整体换搭配。逐行写会产生一串撤销，也可能只切换了一半就遇到失效片段。
  local list,changes=args.choices,{}
  check(type(list)=='table' and #list>0 and #list==#b.rows,'请每个声部指定一个列号，0 表示休止')
  for k in pairs(list) do check(count(k,#b.rows),'只能传连续的声部列号数组') end
  for i,guid in ipairs(b.rows) do
   local col=list[i]
   check(col==0 or count(col,#b.scenes) and b.scenes[col].cells[guid],'第 '..i..' 行没有该场景')
   check(not b.locked[guid] or col==b.choices[guid],'第 '..i..' 行已锁定，请保留原列')
   if b.choices[guid]~=col then
    changes[#changes+1]=i..'行→'..(col==0 and '休' or col)
    b.choices[guid]=col
   end
  end
  summary=#changes==0 and '当前搭配未变化' or '切换组合 · '..table.concat(changes,'，')
 elseif op=='pattern_capture' then
  local scene,hits=A.capture(p,S.name(args.name,'乐段 '..(#b.scenes+1)))
  local rows=#scene.order
  S.add(b,scene)
  summary=('登记「%s」· %d 个声部，%d 个片段，%.2f 拍'):format(scene.name,rows,hits,scene.length_qn)
 elseif op=='pattern_scene' then
  S.choose(b,n,false)
  summary='切到「'..b.scenes[n].name..'」，保留锁定行'
 elseif op=='pattern_cell' then
  check(n==0 or b.scenes[n].cells[g],'该格没有片段，选「休」可以留白')
  check(not b.locked[g],'请先手动解锁该行')
  b.choices[g]=n
  summary=track..(n==0 and '休止' or ('选用「'..b.scenes[n].name..'」'))
 elseif op=='pattern_lock' then
  b.locked[g]=args.locked
  summary=track..(args.locked and '锁定，切换场景时保留' or '解除锁定')
 elseif op=='pattern_save' then
  local s=S.mixed(b,nil,S.name(args.name,'组合 '..(#b.scenes+1)))
  S.add(b,s)
  summary='另存「'..s.name..'」· 引用现有素材'
 elseif op=='pattern_erase' then
  summary='移除登记「'..b.scenes[n].name..'」· 保留所有媒体'
  S.erase(b,n)
 elseif op=='pattern_rename' then
  local name=S.name(args.name)
  summary='「'..b.scenes[n].name..'」改名为「'..name..'」'
  b.scenes[n].name=name
 elseif op=='pattern_print' or op=='pattern_variant' then
  local variant=op=='pattern_variant'
  local name
  if variant then
   check(#b.scenes<S.maxScenes,'请先腾出一个场景位置')
   name=S.name(args.name,'变体 '..(#b.scenes+1))
  end
  local scene=S.mixed(b,n,name)
  local parts={}
  for i=1,(args.repeats or 1) do parts[i]={scene=scene} end
  batch=A.prepare(p,b,parts,args.position,args.region==true)
  summary=('%s「%s」· %d 个片段，%.3f–%.3f 秒%s'):format(variant and '独立变体' or '写入',scene.name,
    #batch.pieces,batch.from,batch.to,batch.regions and ('，新增 '..#parts..' 个区域') or '')
  extra={position=batch.from,finish=batch.to,count=#batch.pieces,regions=batch.regions and #parts or 0}
 end
 -- 登记允许保留暂时不可打印的轨道，但不能把失效引用作为成功的新选择或组合。
 if op=='pattern_mix' or op=='pattern_scene' or op=='pattern_save' or (op=='pattern_cell' and n~=0) then
  local index=A.index(p,b)
  for _,guid in ipairs(b.rows) do
   local src=b.scenes[b.choices[guid]]
   if src and (not g or guid==g) then
    local issue=A.issue(p,index[guid],src.cells[guid])
    if issue then error(index[guid].name..' · '..issue,0) end
   end
  end
 end
 local new=S.prepare(b)
 local state=rev(p)
 local plan=extra or {}
 plan.summary=summary
 plan.changed=batch~=nil or new~=old
 -- 既包含原状态、目标状态和参数，也包含新登记的选中片段身份。所选对象发生变化时即使宿主
 -- 不递增工程修改计数，也会得到不同签名。媒体事件内容交给宿主工程修改计数守卫。
 plan.signature=S.mark(table.concat({op,old,new,S.encode(args),S.encode(plan),tostring(state)},'|'))
 local function execute()
  active(p)
  check(state==rev(p) and not L.playing(p) and R.GetPlayStateEx(p)==0,'工程或走带已变化，请重新预览')
  if not batch then return saveMatrix(p,old,new,summary) end
  local register
  if op=='pattern_variant' then
   register=function(blocks)
    local first=blocks[1]
    S.add(b,{name=first.name,length_qn=first.length_qn,cells=first.cells})
    S.write(p,old,S.prepare(b))
   end
  end
  A.commit(p,batch,'安格尔 · '..summary,register)
  return true,summary..'，可一次撤销',batch.blocks
 end
 return plan,execute
end
function P.plan(p,op,args)
 local ok,value=pcall(prepare,p,op,args or {})
 if ok then return value end
 return nil,tostring(value)
end
function P.apply(p,op,args)
 local ok,done,why=pcall(function()
  local _,perform=prepare(p,op,args or {})
  return perform()
 end)
 if not ok then return false,tostring(done) end
 return done,why
end

-- 命令行与 MCP 单纯读写矩阵时无需载入 UI 或本地试验交互。
local draw,forget,release
local function loadView()
 if not draw then
  local lab=assert(loadfile(M.dir..'EPatternLab.lua'))(S,A,L,read,saveMatrix)
  local landing=assert(loadfile(M.dir..'EPatternLanding.lua'))(P,A)
  draw,forget,release=assert(loadfile(M.dir..'EPatternView.lua'))(P,S,A,L,lab,landing)
 end
end
-- 送编曲是本地选择手势，不能由 MCP 偷换用户选区。与普通打印共用预览和守卫。
function P.send(p,expected,args,stay)
 local plan,perform=prepare(p,'pattern_print',args or {})
 check(expected and plan.signature==expected,'工程已变，请重新预览')
 local ok,msg,blocks=perform()
 -- 「只写入」与「送往编曲」共用完全相同的预览和撤销。只写入不替作者改变当前选择。
 if not ok or stay then return ok,msg end
 local selected,done,why=pcall(A.select,p,blocks,false)
 if not selected then return false,'组合已写入，未能选择目标：'..tostring(done) end
 return done,why
end
function P.draw(ui,p) loadView();draw(ui,p) end
function P.busy() return L.busy() end
-- 离开页面时清掉鼠标手势和本页借用的走带，避免下一页仍在播放上一轮排练。
-- 演奏顺序由 L.close 保存；已被用户接管的播放则交由 L 自行判断归属。
function P.release()
 if release then release() end
 L.close()
end
function P.forget(p)
 if forget then forget(p) end
 if M.span and M.span.forget then M.span.forget(p) end
 L.forget(p)
end
function P.tick(p) L.tick(p) end
function P.close() L.close() end
return P
