-- 安格尔 2.0 · 管弦工作台入口。由 main.lua 载入，也可由健康检查 / MCP 仅调用 inspect 与 audit。
-- 输入 M.root 是 Profile 绝对路径。模块加载、扫描和 UI 展开不写工程，不加载离线音色，不发送 MIDI。
-- 绑定和偏移通过 commit / offset 独立撤销。按住独听仅在演奏页临时改变所选轨的独奏位。
local M=...
local R=reaper
local dir=M.root..'/Scripts/AngelWorkspace/'
local meter=assert(loadfile(dir..'ArtProof.lua'))(dir)
local A,B=meter.identity,meter.bank
local scan=assert(loadfile(dir..'ArtAudit.lua'))(R,B)
local D={identity=A,bank=B,meter=meter}
D.locate=dofile(dir..'ArtLocate.lua')
D.input=assert(loadfile(dir..'ArtInput.lua'))(R,B)
local function active(p,tr)
 local project=R.EnumProjects(-1,'')
 return (p==0 or p==project) and tr and R.ValidatePtr2(p,tr,'MediaTrack*')
end

-- 每个核对标记同时记录 PC、输出类型、键号和标签。改名或改键后不能沿用旧确认。
-- 使用可打印 ASCII 保存嵌套字段，避免手记中的分隔符或汉字影响解码。
local function evidence(bank,e)
 return (B.evidence(bank,e):gsub('.',function(c)return ('%02X'):format(c:byte()) end))
end
-- 默认只列首轮与冲突项。完整模式取验证版记录和本地键位的并集，防止删行后被判为已全部通过。
function D.probes(role,stored,full)
 local rows,confirmed={},0
 if not role then return rows,0 end
 local bank,err=B.get(role.bank)
 if not bank then return rows,0,err or '当前库没有该角色' end
 local list=role.probe
 if full then
  list={}
  local expected=A.expected[role.bank] or {}
  for pc=0,127 do
   if bank.pcs[pc] or expected[pc] then list[#list+1]=pc end
  end
 end
 for _,pc in ipairs(list) do
  local e=bank.pcs[pc]
  local value=e and evidence(bank,e) or ''
  local why=err or (not e and '缺少程序号') or e.problem
  local key=e and e.key
  local _,risk=B.check(role.bank,pc,key,{resolved=role.name})
  local row={pc=pc,key=key,title=e and e.title or '未找到',token=value,problem=risk or why}
  -- 复用面板同一套例外，避免在侧栏、MCP 与图表分别维护一份译名判断。
  if not row.problem then
   local description={pc=pc,bank=role.bank,midi=key}
   meter.review(description,role.name,true,false)
   row.title=description.zh or row.title
  end
  row.confirmed=not why and (','..(stored or '')..','):find(','..value..',',1,true)~=nil
  if row.confirmed then confirmed=confirmed+1 end
  rows[#rows+1]=row
 end
 return rows,confirmed,err
end

-- 读取身份与宿主播放偏移。I_PLAY_OFFSET_FLAG 的位 0 是旁通，位 1 表示样本制；
-- 样本制不猜测声卡采样率，原始数值保留给检查工具。音频引擎/FX 状态与人工核听分开。
function D.context(p,tr)
 if not active(p,tr) then return nil,'轨道无效或工程不是当前标签' end
 local fx=meter.inspect(tr)
 local ctx=A.resolve(tr,fx)
 ctx.info=fx
 ctx.flags=math.floor(R.GetMediaTrackInfo_Value(tr,'I_PLAY_OFFSET_FLAG') or 0)
 ctx.offset=R.GetMediaTrackInfo_Value(tr,'D_PLAY_OFFSET') or 0
 return ctx
end
local function summarize(ctx)
 local info,role=ctx.info,ctx.role
 local probes,checked,err=D.probes(role,ctx.checks)
 local warning=ctx.warning or err
 local blocked=info.blocked or (info.fx==nil and (role or #ctx.routes>0) and '未发现 Kontakt' or nil)
 local bankId=role and role.bank or ctx.routes[1] and ctx.routes[1].v or ''
 local bank=B.get(bankId)
 local keyError=0
 if bank then
  for _,entry in pairs(bank.pcs) do if entry.problem then keyError=keyError+1 end end
 end
 if role or #ctx.routes>0 then
  warning=warning or blocked
  if not warning and role and role.missing and (checked<#probes or checked==0) then warning='历史未载入，需在 Kontakt 恢复并核听' end
  if not warning and keyError>0 then warning=('有 %d 个输出待核对'):format(keyError) end
  if not warning and role and ctx.source=='轨名候选' then warning='请核对音色并绑定角色' end
 end
 local ready=not blocked and not warning and ctx.manual and checked>0 and checked==#probes and ctx.version~=''
 local all,allChecked=D.probes(role,ctx.checks,true)
 local hard=0
 for _,row in ipairs(all) do if row.problem then hard=hard+1 end end
 return {
  name=ctx.name,guid=ctx.guid,role=role and role.name or '',source=ctx.source,bank=bankId,
  plugin=info.fx~=nil and 'Kontakt' or '',fxGuid=ctx.fxid,pluginState=info.label,blocked=blocked or nil,
  ready=not not ready,readiness=ready and '人工抽核通过' or (blocked or '未核听或待复核'),
  version=ctx.version,preset=ctx.preset,warning=warning,checked=checked,required=#probes,
  offsetFlags=ctx.flags,delayMs=ctx.flags&2==0 and ctx.offset*1000 or nil,
  delaySamples=ctx.flags&2~=0 and ctx.offset or nil,low=ctx.low,high=ctx.high,
  checkedAt=ctx.checkedAt,invalidOutputs=keyError,totalPrograms=#all,
  checkedPrograms=allChecked,protectedPrograms=hard
 }
end

-- 两个入口仅返回无指针、可序列化字段。未找到 Kontakt 时仅对目标管弦轨提示，
-- 普通音频轨、文件夹和其他非技法轨不会因此报缺失。
function D.inspect(p,tr)
 local ctx,err=D.context(p,tr)
 if not ctx then return {ready=false,warning=err} end
 return summarize(ctx)
end
function D.audit(p,tr,limit)
 local ctx,err=D.context(p,tr)
 if not ctx then return {issues={{kind='状态',message=err}},counts={issues=1},truncated=true} end
 return scan(tr,ctx,summarize(ctx),limit)
end

-- UI 与实际写入之间可能出现切轨、改通道、换音色或另一个窗口提交。
-- 再读一次完整的身份、偏移和选择，拒绝覆盖旧帧之后的新数据。
local function guard(p,tr,base)
 if not active(p,tr) or R.GetSelectedTrack(p,0)~=tr then return nil,'所选轨道已变化' end
 if R.GetPlayStateEx(p)~=0 then return nil,'请先停止播放或录音' end
 if (math.floor(R.GetMediaTrackInfo_Value(tr,'C_LOCK') or 0)&1)~=0 then return nil,'轨道已锁定' end
 local live=D.context(p,tr)
 if not live or live.signature~=base.signature or live.flags~=base.flags or live.offset~=base.offset then
  return nil,'音源或轨道已变化，请重读后再试'
 end
 return live
end
local function apply(p,title,write,rollback)
 R.Undo_BeginBlock2(p)
 local ok,success=pcall(write)
 local restored=false
 if not ok or not success then
  local good,done=pcall(rollback)
  restored=good and done
 end
 R.Undo_EndBlock2(p,'安格尔 · '..title,-1)
 if not ok or not success then return false,restored and '写入未通过，已恢复原值' or '回读异常，请撤销并复核' end
 R.UpdateArrange()
 return true,'已提交，可撤销。请保存工程。'
end

-- 输入 draft 包含本轨角色、版本、人工选择的复核项、可选演奏范围、分奏法延迟建议。
-- 记录只用于本轨，快捷键或实时输入不会因此被拦截。已有记录可以单独清除。
function D.commit(p,tr,base,draft)
 local live,err=guard(p,tr,base)
 if not live then return false,err end
 local value=''
 if draft then
  local role=A.slot(draft.n)
  if not role or live.fxid=='' or live.info.multiple or live.info.truncated then return false,'需确认唯一 Kontakt 实例' end
  local assigned=false
  for _,route in ipairs(live.routes) do if route.v==role.bank then assigned=true end end
  if not assigned then return false,'角色与本轨技法库不符' end
  local version=(draft.version or ''):match('^%s*(.-)%s*$')
  if #version>160 or version=='' then return false,'请填写音色及版本（最多 160 字节）' end
  if draft.low and (not draft.high or draft.low<0 or draft.high>127 or draft.high<draft.low or draft.low%1~=0 or draft.high%1~=0) then
   return false,'演奏音域应在 0–127 之间'
  end
  local output={}
  -- 防止控件展开后编辑了键位表，仍把屏幕上旧的核听结果写给新键。
  B.refresh()
  local pending=0
  for _ in pairs(draft.confirmed) do pending=pending+1 end
  for _,r in ipairs(D.probes(role,'',true)) do
   if draft.confirmed[r.pc] then
    pending=pending-1
    if live.info.blocked then return false,'音源未在线，无法确认核听' end
    if r.problem or draft.confirmed[r.pc]~=r.token then return false,'技法表已变更或键号待核，请重新检查' end
    output[#output+1]=r.token
   end
  end
  if pending>0 then return false,'部分技法已移除，请重读后核对' end
  local delays={}
  for pc,ms in pairs(draft.delays or {}) do
   if type(pc)=='number' and pc%1==0 and pc>=0 and pc<=127 and type(ms)=='number' and math.abs(ms)<=500 then
    delays[#delays+1]=('%d=%g'):format(pc,ms)
   end
  end
  table.sort(delays)
  local at=#output>0 and os.date('%Y-%m-%d %H:%M') or ''
  value=A.pack({'1',live.stamp,role.n,version,table.concat(output,','),draft.low or '',draft.high or '',table.concat(delays,','),at})
  if #value>14500 then return false,'核对记录过长，请减少延迟预设' end
 end
 if value==live.stored then return true,'记录无变化' end
 local function set(v)
  local ok=R.GetSetMediaTrackInfo_String(tr,A.key,v,true)
  local _,read=R.GetSetMediaTrackInfo_String(tr,A.key,'',false)
  return ok and (read or '')==v
 end
 return apply(p,draft and '绑定与核对管弦角色' or '清除管弦核对记录',function()return set(value)end,function()return set(live.stored)end)
end

-- 负数代表提前。仅修改当前活动秒制轨道的播放偏移，不移动片段或节拍点，不改已有旁通和样本制配置。
function D.offset(p,tr,base,ms)
 local live,err=guard(p,tr,base)
 if not live then return false,err end
 if live.flags&3~=0 then return false,'当前为旁通或样本制，请先在轨道设置中确认' end
 if type(ms)~='number' or ms~=ms or math.abs(ms)>500 then return false,'建议范围为 −500 到 500 ms' end
 local seconds=ms*.001
 if math.abs(live.offset-seconds)<1e-8 then return true,'轨道偏移未变化' end
 local function set(v)
  return R.SetMediaTrackInfo_Value(tr,'D_PLAY_OFFSET',v)
   and math.abs(R.GetMediaTrackInfo_Value(tr,'D_PLAY_OFFSET')-v)<1e-7
 end
 return apply(p,'修改轨道播放偏移',function()return set(seconds)end,function()return set(live.offset)end)
end

-- MCP 只读查询不需要建立 UI 或获取 ImGui 上下文，首次展开工作台时再载入控件。
function D.close()
 if D.play then D.play.stop() end
 D.input.cancel()
end
function D.endFrame()
 if D.play then D.play.endFrame() end
 if not D.inputVisible then D.input.cancel() end
 D.inputVisible=nil
end
function D.panel(...)
 D.play=assert(loadfile(dir..'ArtPlay.lua'))(R)
 D.panel=assert(loadfile(dir..'ArtControls.lua'))(D,summarize)
 return D.panel(...)
end
return D
