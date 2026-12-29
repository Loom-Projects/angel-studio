-- 安格尔 · 乐段临时试验。仅在打开乐段页时载入。A 为工程已登记矩阵，B 的手动操作存为本机增量。
-- 点选、锁定、同轨拖放与取消均不触碰项目。只有明确采用时才把完整 B 方案写成一个撤销动作。
local S,A,L,read,saveMatrix=...
local R=reaper
local X={}
local function check(v,reason) if not v then error(reason,0) end end
local function idle(p)
 check(R.EnumProjects(-1,'')==p and R.GetPlayStateEx(p)==0 and not L.busy(),'请先结束试听并停播')
end
-- B 只记「原 A 的哪一列」及每行选择和锁定，绝不从草稿构造片段或接受新的 GUID。
-- 拖 A→B 再 B→C 时 C 也必须引用最初的 A。用单元表身份追踪来源列，保存量与片段数无关。
local function trial(bank,raw)
 local t={bank=bank,old=raw,origin={},base=S.mark(raw)}
 for col,scene in ipairs(bank.scenes) do
  for _,cell in pairs(scene.cells) do t.origin[cell]=col end
 end
 return t
end
local function save(p)
 local t=L.state(p).trial
 local data={schema=1,base=t.base,rows={}}
 for i,g in ipairs(t.bank.rows) do
  local row={choice=t.bank.choices[g],locked=t.bank.locked[g],cells={}}
  for j,scene in ipairs(t.bank.scenes) do row.cells[j]=t.origin[scene.cells[g]] or 0 end
  data.rows[i]=row
 end
 return L.saveTrial(p,data)
end
function X.begin(p)
 idle(p)
 local mem=L.state(p)
 check(not mem.trial and not mem.saved,'已有试验方案，请先继续或清除旧草稿')
 local bank,old=S.read(p)
 check(#bank.scenes>0,'请先登记乐段')
 mem.trial=trial(bank,old)
 return true
end
-- 续写只重建 B，不自动重开走带、试听或写入项目。无效列、越界长度和不匹配的 A 一律保留旧稿。
function X.resume(p)
 idle(p)
 local mem=L.state(p)
 local d=mem.saved
 local b,old=S.read(p)
 check(not mem.trial and d and d.schema==1 and d.base==S.mark(old) and
    type(d.rows)=='table' and #d.rows==#b.rows,'原组合已更改，保留 B 草稿；恢复对应 A 后再试')
 local src=S.read(p)
 local t=trial(b,old)
 for i,g in ipairs(b.rows) do
  local row=d.rows[i]
  check(type(row)=='table' and type(row.cells)=='table' and #row.cells==#b.scenes,'试验声部无效')
  b.choices[g],b.locked[g]=row.choice,row.locked
  for j,scene in ipairs(b.scenes) do
   local col=row.cells[j]
   if col~=0 then
    local cell=src.scenes[col] and src.scenes[col].cells[g]
    check(cell,'试验来源格无效')
    for _,ref in ipairs(cell) do check(ref.off+ref.len<=scene.length_qn+1e-6,'试验格超长') end
    t.origin[cell]=col;scene.cells[g]=cell
   else check(not scene.cells[g],'原格不可被草稿清空') end
  end
 end
 S.prepare(b)
 mem.trial=t
 return true,'已恢复 B，采用前仍可试听和修改'
end
function X.park(p)
 idle(p)
 local done,why=save(p)
 if not done then return false,why end
 local mem=L.state(p)
 mem.trial=nil;mem.ab=nil
 return true,'B 已暂存，原组合不变。请保存工程以便重开续写'
end
function X.cancel(p)
 local mem=L.state(p)
 L.release()
 local ok,why=L.saveTrial(p,nil)
 if not ok then return false,why end
 mem.trial=nil;mem.ab=nil
 return true,'已放弃 B，未改动原组合'
end
-- 每次人手操作按原库内容核验，允许作者在另一页做无关编辑；引用失效则在采用前逐格拦截。
local function current(p)
 idle(p)
 local t=L.state(p).trial
 check(t and select(2,S.read(p))==t.old,'已登记的组合有变化，请放弃试验后重开')
 return t,t.bank
end
function X.read(p)
 local t=L.state(p).trial
 return read(p,t)
end
function X.edit(p,op,args)
 local _,b=current(p)
 local g,n=args.track_guid,args.scene
 if op=='pattern_scene' then S.choose(b,n,false)
 else
  check(b.locked[g]~=nil,'声部已变化')
  if op=='pattern_lock' then b.locked[g]=args.locked
  else
   check(not b.locked[g],'请先解锁该声部')
   local src=b.scenes[n]
   local cell=src and src.cells[g]
   if op=='replace' then
    -- 只允许同一轨道内的替换，保留原本的速度、乐器和偏移。引用共用，不修改媒体或移动源格。
    local dst=b.scenes[args.dest]
    check(cell and dst and src~=dst,'请拖往同一行的另一个格子')
    for _,ref in ipairs(cell) do
     check(ref.off+ref.len<=dst.length_qn+1e-6,'目标列太短，不能裁掉尾音')
    end
    -- 用大格替换小格可能超过场景或全库上限。先做内存预检，避免留下下次无法重开的 B。
    local previous=dst.cells[g]
    dst.cells[g]=cell
    local ok,why=pcall(S.prepare,b)
    if not ok then dst.cells[g]=previous;error(why,0) end
    b.choices[g]=args.dest
   else
    check(op=='pattern_cell' and (cell or n==0),'该格没有内容')
    b.choices[g]=n
   end
  end
 end
 -- 防抖和落盘由 Drafts 管理。磁盘不可写时保留当前 B 并通知作者，仍可手动采用。
 local ok,why=save(p)
 if not ok then return true,why end
 return true
end
-- 采用前校验所有正在发声的格子和被替换的非活动格子。无关旧场景失联不应妨碍修复其它行。
function X.commit(p)
 local t,b=current(p)
 local original=S.read(p)
 local index=A.index(p,b)
 local changed=0
 for i,scene in ipairs(b.scenes) do
  for guid,cell in pairs(scene.cells) do
   local src=original.scenes[i].cells[guid]
   local replaced=not src or S.encode(cell)~=S.encode(src)
   if replaced then changed=changed+1 end
   if replaced or b.choices[guid]==i then
    local why=A.issue(p,index[guid],cell)
    check(not why,why)
   end
  end
 end
 local done,msg=saveMatrix(p,t.old,S.prepare(b),'采用试验组合 · 替换 '..changed..' 格')
 if done then
  local mem=L.state(p);mem.trial=nil;mem.ab=nil
  local ok,why=L.saveTrial(p,nil)
  if not ok then msg=msg..' · '..why end
 end
 return done,msg
end
return X
