-- 分场、改剪与游戏交付。由制作页调用，扫描仅构建预览对象。改剪只移动确认的标记、
-- 区域与秒制配乐点，绝不改变媒体、包络、节拍图或原视频路径。导出只生成清单。
local M,J=...
local r=reaper
local C={}
local function markers(p)
 local out,seen={},{}
 for i=0,r.CountProjectMarkers(p)-1 do
  local ok,reg,t,e,name,id,color=r.EnumProjectMarkers3(p,i)
  if ok and ok~=0 then
   local key=(reg and 'r' or 'm')..id
   local a={reg=reg,t=t,e=e,name=name,id=id,color=color or 0}
   if seen[key] then seen[key].duplicate=true;a.duplicate=true end
   out[#out+1]=a;seen[key]=a
  end
 end
 return out
end
-- 负改剪量表示从切点向后删去画面。落在删除段内的点、跨切点的区域无法
-- 单凭长度推断新语义，列出但禁用。绝不把「跨切点」误当作整体右移。
function C.plan(p,cut,delta)
 if not delta or delta~=delta or math.abs(delta)<1e-7 or math.abs(delta)>86400 or cut<0 then return nil,'请输入非零改剪秒数，删除用负数' end
 local x={p=p,rev=r.GetProjectStateChangeCount(p),rows={},delta=delta,cut=cut}
 local after=cut+math.max(0,-delta)
 local function add(a)
  if a.t<cut and (not a.reg or a.e<=cut) then return end
  if a.duplicate then a.reason='编号重复'
  elseif a.t<cut then a.reason='区域跨切点'
  elseif a.t<after then a.reason='位于删除段内' end
  a.pick=not a.reason;a.new=a.t+delta
  x.rows[#x.rows+1]=a
 end
 for _,a in ipairs(markers(p)) do add(a) end
 for _,q in ipairs(J.list(p)) do
  if q.unit=='sec' and (q.space=='film' or q.space=='video') then
   add({t=q.time,name=q.title,q=q,reg=false})
  end
 end
 table.sort(x.rows,function(a,b)return a.t<b.t end)
 return x
end
function C.apply(x)
 local p=x.p
 if not J.active(p) or r.GetPlayStateEx(p)~=0 or x.rev~=r.GetProjectStateChangeCount(p) then return false,'工程或走带已变化，请重新预览' end
 local todo={}
 for _,a in ipairs(x.rows) do if a.pick and not a.reason then todo[#todo+1]=a end end
 if #todo==0 then return false,'没有可移动的项目' end
 local function set(a,dt)
  if a.q then
   local q={}
   for k,v in pairs(a.q) do q[k]=v end
   q.pos=a.t+dt
   M.set(p,'cue_'..q.id,J.row(q))
  else
   assert(r.SetProjectMarker3(p,a.id,a.reg,a.t+dt,a.reg and a.e+dt or 0,a.name,a.color))
  end
 end
 r.Undo_BeginBlock2(p)
 local n=0
 local ok=pcall(function()
  for i,a in ipairs(todo) do n=i;set(a,x.delta) end
  -- 回读原生标记，防止宿主拒绝移动时 UI 仍报告成功。
  local got={}
  for _,m in ipairs(markers(p)) do got[(m.reg and 'r' or 'm')..m.id]=m end
  for _,a in ipairs(todo) do
   if not a.q then
    local m=got[(a.reg and 'r' or 'm')..a.id]
    assert(m and math.abs(m.t-a.new)<1e-6 and (not a.reg or math.abs(m.e-a.e-x.delta)<1e-6))
   end
  end
 end)
 local rollback=true
 if not ok then for i=n,1,-1 do local restored=pcall(set,todo[i],0);rollback=rollback and restored end end
 r.Undo_EndBlock2(p,'安格尔 · 改剪移位',-1);r.UpdateArrange()
 if not ok then return false,rollback and '操作未通过回读，已尝试回退' or '回退异常，请立即核对撤销记录' end
 return true,('已调整 %d 个定位点或区域'):format(n)
end
-- 只取布局元数据，空区域和尾音仅作编辑级预警。混响尾音须另核最终 WAV。
function C.deliver(p)
 local rows,seen={},{}
 local items={}
 for i=0,r.CountMediaItems(p)-1 do
  local it=r.GetMediaItem(p,i)
  if r.GetMediaItemInfo_Value(it,'B_MUTE')==0 then
   local a=r.GetMediaItemInfo_Value(it,'D_POSITION')
   items[#items+1]={a,a+r.GetMediaItemInfo_Value(it,'D_LENGTH')}
  end
 end
 table.sort(items,function(a,b)return a[1]<b[1] end)
 for _,m in ipairs(markers(p)) do
  if m.reg then
   local name=m.name:gsub('[<>:"/\\|?*%c]','_'):gsub('[%. ]+$','')
   local key=name:lower()
   local a={name=name,file=name..'.wav',t=m.t,e=m.e,id=m.id,warnings={},count=0}
   local function warn(s) a.warnings[#a.warnings+1]=s end
   if name=='' or name~=m.name or key:match('^com%d$') or key:match('^lpt%d$') or key=='nul' or key=='con' or key=='aux' or key=='prn' then warn('需改名') end
   if seen[key] then
    warn('重名')
    if not seen[key].dup then table.insert(seen[key].warnings,'重名');seen[key].dup=true end
   else seen[key]=a end
   local tail=false
   for _,it in ipairs(items) do
    if it[1]>=m.e then break end
    if it[2]>m.t then a.count=a.count+1;tail=tail or it[2]>m.e+.0001 end
   end
   if a.count==0 then warn('空区域') end
   if tail then warn('片段跨越尾点') end
   rows[#rows+1]=a
  end
 end
 return {rows=rows,rev=r.GetProjectStateChangeCount(p),p=p}
end
-- 用户选择导出目录时只检查同名 WAV 是否存在和 RIFF 头。不凭存在性推断已被引擎导入。
function C.checkFiles(plan,dir)
 for _,a in ipairs(plan.rows) do
  local file=io.open(dir..'/'..a.file,'rb')
  local head=file and file:read(12)
  if file then file:close() end
  a.result=(head and #head==12 and head:sub(9)=='WAVE' and (head:sub(1,4)=='RIFF' or head:sub(1,4)=='RF64')) and 'WAV 可见' or '缺失或格式异常'
 end
end
local function clean(v)
 local s=tostring(v):gsub('[\t\n\r]',' ')
 if s:find('^%s*[=+@%-]') then s="'"..s end
 return s
end
function C.export(plan)
 if plan.rev~=r.GetProjectStateChangeCount(plan.p) then return false,'区域已变化，请刷新' end
 local lines={'区域编号\t文件名\t开始秒\t结束秒\t长度秒\t片段数\t检查提示\t渲染文件'}
 for _,a in ipairs(plan.rows) do
  lines[#lines+1]=table.concat({a.id,clean(a.file),a.t,a.e,a.e-a.t,a.count,table.concat(a.warnings,' / '),a.result or '未核对'},'\t')
 end
 if #lines==1 then return false,'尚无区域' end
 local dir=M.data..'Deliveries/'
 local id,err=J.unique(dir,'.tsv','\239\187\191'..table.concat(lines,'\r\n'))
 return id~=nil,id and dir..id..'.tsv' or err
end
-- 按时间排序将选中片段转换为事件变体区域。已有命名一律跳过本批，禁止悄悄改变交付名。
function C.variants(p,prefix,tail)
 if not J.active(p) or r.GetPlayStateEx(p)~=0 or not prefix:find('%S') or prefix:find('[<>:"/\\|?*%c]') then return false,'请停止走带并检查事件名' end
 if not tail or tail<0 or tail>60 then return false,'尾音须在 0 到 60 秒之间' end
 local count=r.CountSelectedMediaItems(p)
 if count==0 or count>256 then return false,'请选择 1–256 个变体片段' end
 local rows,names={},{}
 for _,a in ipairs(markers(p)) do if a.reg then names[a.name:lower()]=true end end
 for i=0,count-1 do
  local item=r.GetSelectedMediaItem(p,i)
  local t=r.GetMediaItemInfo_Value(item,'D_POSITION')
  rows[#rows+1]={start=t,stop=t+r.GetMediaItemInfo_Value(item,'D_LENGTH')+tail,order=i}
 end
 table.sort(rows,function(a,b)if a.start==b.start then return a.order<b.order end;return a.start<b.start end)
 for i,row in ipairs(rows)do
  row.title=('%s_%02d'):format(prefix,i)
  if names[row.title:lower()] then return false,'已存在 '..row.title end
 end
 local ids={}
 r.Undo_BeginBlock2(p)
 for _,row in ipairs(rows) do
  local id=r.AddProjectMarker2(p,true,row.start,row.stop,row.title,-1,0)
  if not id or id<0 then break end
  ids[#ids+1]=id
 end
 if #ids<#rows then for _,id in ipairs(ids)do r.DeleteProjectMarker(p,id,true) end end
 r.Undo_EndBlock2(p,'安格尔 · 生成变体区域',-1)
 return #ids==#rows,#ids==#rows and '已生成 '..#ids..' 个区域' or '区域生成失败，已尝试回退'
end
return C
