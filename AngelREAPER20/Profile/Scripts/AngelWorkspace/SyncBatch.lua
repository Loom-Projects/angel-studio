-- 安格尔 2.0 · 工程内对齐事务。由工作台 fine.lua 和 MCP 只读预检加载。
-- plan() 仅返回值类型，既不保留 REAPER 指针，也不把选择状态当作写入句柄。
-- apply() 仅开放给本地确认界面。只改活动 take 的 D_STARTOFFS，绝不修改源文件、
-- 片段位置、时长、播放率或原有拉伸锚点。不会保存工程、移动音频或改写 RPP 文件。
local R=reaper
local S={}
local itemValue,takeValue=R.GetMediaItemInfo_Value,R.GetMediaItemTakeInfo_Value
local abs=math.abs
local function finite(x) return type(x)=='number' and x==x and abs(x)<math.huge end
local function active(p)
 local current=R.EnumProjects(-1,'')
 if p==0 or p==nil or p==current then return current end
end
-- 秒级偏移可能由不同采样率换算而来。容差只吸收浮点舍入，不放行超过素材终点的一帧。
local epsilon=1e-8
local function within(x,limit)
 return finite(x) and finite(limit) and x>=-epsilon and limit>=0 and x<=limit+epsilon
end
local function path(s)
 -- 比较 Windows 完整路径。同名异目录素材不可合并，UNC 的双前导分隔符保留。
 return (s or ''):gsub('\\','/'):lower()
end
function S.source(src)
 if not src then return '',false end
 local wrapped=false
 if R.GetMediaSourceParent then
  -- 反向、分段源可能嵌套。只用于发现同源关系，绝不把外层偏移套到原文件。
  for i=1,12 do
   local parent=R.GetMediaSourceParent(src)
   if not parent then break end
   src=parent;wrapped=true
  end
 end
 return R.GetMediaSourceFileName(src,'') or '',wrapped
end
local function offset(row,ms)
 -- 界面使用工程时间，REAPER 存的是源秒。加大偏移即声音提前。
 local target=row.from+ms*.001*row.rate
 if not within(target,row.limit) then return nil,'调整后超出素材范围' end
 return math.max(0,math.min(row.limit,target))
end
function S.propose(row,ms)
 if row.reason then return nil,row.reason end
 if not finite(ms) then return nil,'无效的毫秒数' end
 return offset(row,ms)
end

-- 输入必须是本帧中从项目取得的片段。source 缓存仅限一次扫描，不在重连后沿用。
function S.describe(it,ms,exists)
 local tr=R.GetMediaItemTrack(it)
 local row={time=itemValue(it,'D_POSITION'),length=itemValue(it,'D_LENGTH'),
  track=math.floor(R.GetMediaTrackInfo_Value(tr,'IP_TRACKNUMBER')),trackGuid=R.GetTrackGUID(tr),
  source='',guid='',ms=ms or 0}
 local function reject(s) row.reason=s;row.skip=s;return row end
 local tk=R.GetActiveTake(it)
 if not tk then return reject('无活动片段源') end
 local _,id=R.GetSetMediaItemTakeInfo_String(tk,'GUID','',false)
 row.guid=id or ''
 local src=R.GetMediaItemTake_Source(tk)
 local file,wrapped=S.source(src)
 row.source=file
 if row.guid=='' then return reject('没有可核对的 take GUID') end
 if R.TakeIsMIDI(tk) then return reject('MIDI 不参与音频对齐') end
 if not src then return reject('没有素材源') end
 local kind=R.GetMediaSourceType(src,'')
 if wrapped or kind=='SECTION' then return reject('分段或反向源，需手工复核') end
 if kind=='VIDEO' or kind=='EMPTY' or kind=='RPP_PROJECT' or file=='' then
  return reject('非独立文件音频')
 end
 row.from=takeValue(tk,'D_STARTOFFS')
 row.rate=takeValue(tk,'D_PLAYRATE')
 if itemValue(it,'C_LOCK')~=0 then return reject('片段已锁定') end
 if itemValue(it,'B_ALLTAKESPLAY')~=0 and R.CountTakes(it)>1 then return reject('多条 take 同时播放') end
 if R.GetTakeNumStretchMarkers(tk)~=0 then return reject('有拉伸标记') end
 if exists then
  if exists[file]==nil then exists[file]=R.file_exists(file) end
  if not exists[file] then return reject('素材离线，请先在书房重关联') end
 end
 local dur,qn=R.GetMediaSourceLength(src)
 row.duration=dur
 if qn or not finite(dur) or dur<=0 or not finite(row.rate) or row.rate<=0 or not finite(row.length) or row.length<=0 then
  return reject('无效源时长或播放率')
 end
 row.limit=math.max(-1,dur-row.length*row.rate)
 if row.limit<0 and row.limit>=-epsilon then row.limit=0 end
 if not within(row.from,row.limit) then return reject('片段已越界或正在循环跨界') end
 row.to,row.skip=offset(row,row.ms)
 return row
end

-- scope=source 只允许一个锚片段；scope=selected 则按当前选择逐个判断。
-- limit 限制传回的行数而非统计范围。UI 绝不允许提交只显示前 N 行的截断清单。
function S.plan(p,ms,scope,limit)
 p=active(p)
 ms=ms or 0;scope=scope or 'selected'
 local out={scope=scope,ms=ms,rows={},eligible=0,skipped=0,truncated=false}
 local function fail(reason) out.error=reason;return out end
 if not p then return fail('请切回原工程') end
 if not finite(ms) then out.ms=0;return fail('偏移必须是毫秒数字') end
 if scope~='selected' and scope~='source' then return fail('无效的筛选范围') end
 limit=math.max(1,math.min(10000,math.floor(tonumber(limit) or 100)))
 local selected=R.CountSelectedMediaItems(p)
 if selected==0 then return fail('请先选择音频片段') end
 local key
 if scope=='source' then
  if selected~=1 then return fail('请只选一个源片段') end
  local tk=R.GetActiveTake(R.GetSelectedMediaItem(p,0))
  if not tk or R.TakeIsMIDI(tk) then return fail('请选择有素材文件的音频片段') end
  key=path(S.source(R.GetMediaItemTake_Source(tk)))
  if key=='' then return fail('没有可匹配的文件路径') end
 end
 local exists={}
 for i=0,(key and R.CountMediaItems(p) or selected)-1 do
  local it=(key and R.GetMediaItem or R.GetSelectedMediaItem)(p,i)
  local tk=key and R.GetActiveTake(it)
  if not key or (tk and path(S.source(R.GetMediaItemTake_Source(tk)))==key) then
   local row=S.describe(it,ms,exists)
   if row.skip then out.skipped=out.skipped+1 else out.eligible=out.eligible+1 end
   if #out.rows<limit then out.rows[#out.rows+1]=row else out.truncated=true end
  end
 end
 return out
end

-- 撤销、切换 take、移动或换源后不能对旧快照写入。即便 GUID 未变，源路径、
-- 速率、项目位置和起始偏移均须一致。返回的两类指针只在本次调用栈内使用。
local function resolve(p,row,byId,exists)
 local tk
 if byId then tk=byId[row.guid]
 elseif R.GetMediaItemTakeByGUID then
  -- 部分宿主仅为 C++ 导出 GUID 指针接口。Lua 不支持时按活动 take 回退。
  local ok,result=pcall(R.GetMediaItemTakeByGUID,p,row.guid)
  if ok then tk=result end
 end
 if not byId and not tk then
  for i=0,R.CountMediaItems(p)-1 do
   local t=R.GetActiveTake(R.GetMediaItem(p,i))
   if t and select(2,R.GetSetMediaItemTakeInfo_String(t,'GUID','',false))==row.guid then tk=t;break end
  end
 end
 if not tk or not R.ValidatePtr2(p,tk,'MediaItem_Take*') then return nil,'片段已删除或活动 take 变化，请刷新' end
 local it=R.GetMediaItemTake_Item(tk)
 if not it or R.GetActiveTake(it)~=tk then return nil,'活动 take 已切换，请刷新' end
 local now=S.describe(it,0,exists or {})
 if now.skip then return nil,now.skip end
 if now.guid~=row.guid or now.trackGuid~=row.trackGuid or now.source~=row.source then return nil,'轨道或素材身份已改变' end
 for _,key in ipairs({'from','rate','time','duration','length'}) do
  if not finite(row[key]) or abs(row[key]-now[key])>epsilon then return nil,'片段已编辑，需重新预览' end
 end
 return tk,it,now
end
function S.resolve(p,row)
 p=active(p);if not p then return nil,'工程已切换' end
 return resolve(p,row)
end
function S.count(plan)
 local n=0
 for _,row in ipairs(plan.rows) do
  if not row.skip and not row.excluded and row.to and abs(row.to-row.from)>epsilon then n=n+1 end
 end
 return n
end

-- 单条和批量共用事务。任何一步写入回读失败时，先反向恢复已尝试的 take。
-- 不调用全局 Undo_DoUndo2，防止无效撤销块误回退用户上一步操作。
function S.apply(p,plan)
 p=active(p)
 if not p then return false,'工程已切换' end
 if R.GetPlayStateEx(p)~=0 then return false,'请先停止播放或录音' end
 if plan.error or plan.truncated then return false,plan.error or '清单已截断，请缩小范围' end
 local prepared,seen,exists={},{},{}
 local count=S.count(plan)
 if count==0 then return false,'没有需要修改的片段' end
 -- 提交前只扫一次目录。用户可能在清单打开后又复制了同源片段；发生该情况时
 -- 不静默漏掉也不自动扩大写入范围，须先刷新再由用户确认。
 local byId,expected,source={},{},nil
 if plan.scope=='source' then
  source=path(plan.rows[1].source)
  for _,row in ipairs(plan.rows) do expected[row.guid]=true end
 end
 for i=0,R.CountMediaItems(p)-1 do
  local tk=R.GetActiveTake(R.GetMediaItem(p,i))
  if tk then
   local _,id=R.GetSetMediaItemTakeInfo_String(tk,'GUID','',false)
   if id and id~='' then
    -- 旧版或手工拼接工程偶有重复 GUID，涉及的片段全部视作不可定位。
    if byId[id]~=nil then byId[id]=false else byId[id]=tk end
   end
   if source and path(S.source(R.GetMediaItemTake_Source(tk)))==source then
    if not expected[id] then return false,'同源片段列表已变化，请重新生成清单' end
    expected[id]=nil
   end
  end
 end
 if source and next(expected) then return false,'同源片段已删除或换源，请重新生成清单' end
 for i,row in ipairs(plan.rows) do
  if not row.skip and not row.excluded then
   if seen[row.guid] then return false,'重复的 take GUID，停止应用' end
   seen[row.guid]=true
   local tk,it,now=resolve(p,row,byId,exists)
   if not tk then return false,('%d · %s'):format(i,it) end
   if not within(row.to,now.limit) then return false,'调整后超出素材范围' end
   if abs(row.to-now.from)>epsilon then
    prepared[#prepared+1]={tk=tk,it=it,old=now.from,new=math.max(0,math.min(now.limit,row.to)),row=row}
   end
  end
 end
 local function set(item,dst)
  local ok=R.SetMediaItemTakeInfo_Value(item.tk,'D_STARTOFFS',dst)
  R.UpdateItemInProject(item.it)
  return ok and abs(takeValue(item.tk,'D_STARTOFFS')-dst)<=epsilon
 end
 local attempted,failed=0,0
 R.Undo_BeginBlock2(p)
 R.PreventUIRefresh(1)
 local ok,why=pcall(function()
  for k,item in ipairs(prepared) do
   attempted=k
   if not set(item,item.new) then error('源偏移回读不一致',0) end
  end
 end)
 if not ok then
  for k=attempted,1,-1 do
   local item=prepared[k]
   local restored,done=pcall(function()
    if abs(takeValue(item.tk,'D_STARTOFFS')-item.old)<=epsilon then return true end
    return set(item,item.old)
   end)
   if not restored or not done then failed=failed+1 end
  end
 end
 R.PreventUIRefresh(-1)
 R.Undo_EndBlock2(p,ok and ('安格尔 · 素材对齐 %d 项'):format(#prepared) or '安格尔 · 检查未完成的素材对齐',4)
 R.UpdateArrange()
 if not ok then
  return false,tostring(why)..(failed==0 and '，已恢复所有源偏移' or ('，%d 项未还原，请停止保存并检查撤销历史'):format(failed))
 end
 return true,('已调整 %d 项 · 可一次撤销'):format(#prepared)
end
return S
