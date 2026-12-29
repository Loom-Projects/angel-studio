-- 安格尔 2.0 · 工作台管弦侧栏。由 ArtDesk 首次展开时加载，依赖工作台已有 ImGui 上下文和色板。
-- 读操作按需执行；保存核对、登记建议、清除记录和确认整轨偏移进入可撤销写入路径。
-- 选择本地音色库只在 Profile 存放路径偏好。来键检查只在用户启动后的 10 秒内更新。
local D,summarize=...
local R,A,B=reaper,D.identity,D.bank
local U={open=false,tab=2,now=0,drafts={}}
local function seed(ctx)
 local data={version=ctx.version,confirmed={},delays={},n=ctx.role and ctx.role.n,
             low=ctx.low,high=ctx.high,base=ctx,pc=ctx.role and ctx.role.probe[1] or 1,ms=0}
 for _,row in ipairs(D.probes(ctx.role,ctx.checks,true)) do
  if row.confirmed then data.confirmed[row.pc]=row.token end
 end
 for pc,ms in ctx.history:gmatch('(%d+)=([%d+%.%-]+)') do data.delays[tonumber(pc)]=tonumber(ms) end
 data.ms=data.delays[data.pc] or 0
 return data
end
-- 画两行音区。第一行切换音，第二行为注册的演奏范围。红色只用于实际冲突。
-- 采用 ImGui 当前行高和可用宽度，避免重复乘系统 DPI。窄栏可悬停逐键核对 MIDI 编号。
local function keyboard(I,c,pal,ctx,d,role)
 local bank=role and B.get(role.bank)
 if not bank then return end
 local w=I.GetContentRegionAvail(c)
 if w<90 then return end
 local x,y=I.GetCursorScreenPos(c)
 local h=I.GetTextLineHeight(c)
 local dl=I.GetWindowDrawList(c)
 local size=w/128
 I.Dummy(c,w,h*2)
 local function box(a,b,m,n,col)
  if b>a then I.DrawList_AddRectFilled(dl,x+a*size,y+h*m,x+b*size,y+h*n,col) end
 end
 box(0,128,.1,.75,pal.soft);box(0,128,1,1.65,pal.soft)
 if d.low and d.high then box(math.max(0,d.low),math.min(128,d.high+1),1,1.65,pal.btn) end
 for pitch in pairs(bank.keys) do
  local tag=B.check(role.bank,nil,pitch,ctx)
  local conflict=tag=='音区' or d.low and pitch>=d.low and pitch<=d.high
  box(pitch,pitch+1,.1,.75,conflict and pal.red or pal.gold)
 end
 for k=12,120,12 do box(k,k+.45,0,1.8,pal.border) end
 if I.IsItemHovered(c) then
  local mx=I.GetMousePos(c)
  local p=math.max(0,math.min(127,math.floor((mx-x)/size)))
  local tips={'MIDI '..p}
  if d.low and p>=d.low and p<=d.high then tips[#tips+1]='演奏范围' end
  for pc,e in pairs(bank.pcs) do
   if e.key==p then
    tips[#tips+1]='PC '..pc..' · '..e.title
    local _,why=B.check(role.bank,pc,p,ctx)
    if why or e.problem then tips[#tips+1]=why or e.problem end
   end
  end
  I.SetTooltip(c,table.concat(tips,'\n'))
 end
end

-- 角色选择仅展示当前通道路由中的候选。工程仍按真实 GUID 和音源实例做最终验证。
local function form(I,c,d,ctx,btn,same,msg,pal,p,tr)
 local w=I.GetContentRegionAvail(c)
 local half=math.max(20,math.floor((w-7)*.5))
 I.SetNextItemWidth(c,-1)
 local role=A.slot(d.n)
 if I.BeginCombo(c,'##角色',role and role.name or '选择音色角色') then
  local assigned={}
  for _,route in ipairs(ctx.routes) do assigned[route.v]=true end
  for _,cand in ipairs(A.roles) do
   if assigned[cand.bank] and I.Selectable(c,cand.name,cand.n==d.n) and d.n~=cand.n then
    d.n,d.version,d.confirmed,d.delays=cand.n,'',{},{}
    d.cache=nil;d.first=1
    d.pc,d.ms,d.low,d.high=cand.probe[1],0,nil,nil
    role=cand
   end
  end
  I.EndCombo(c)
 end
 if not role then I.TextWrapped(c,'请先为自己的技法库配置 ArtRoles.lua。');return end
 I.SetNextItemWidth(c,-1)
 local changed,v=I.InputTextWithHint(c,'##Instrument','音色名和版本 · 仅登记本工程',d.version)
 if changed then d.version=v;d.confirmed={} end
 if role.missing then
  I.TextWrapped(c,'首轮未载入。请在 Kontakt 内先恢复音色与采样并核对版本。')
  D.locate.draw(I,c,btn,same,msg,role.n)
 end
 if role.n==15 or role.n==16 then I.TextWrapped(c,'MIDI 34 可切换，35 起为演奏区。已有片段和外部键盘仍可触发。') end
 if role.n==30 or role.n==31 then I.TextWrapped(c,'同时复查相邻键。PC 3 验证版使用 MIDI 36，旧表为 23。') end
 if role.n==55 then I.TextWrapped(c,'尺八原表只有长音与乐句，短音请在音源中独立核听。') end
 local custom,enabled=I.Checkbox(c,'登记演奏音域',d.low~=nil)
 if custom then
  if enabled then d.low,d.high=(role.n==15 or role.n==16) and 35 or 0,127
  else d.low,d.high=nil,nil end
 end
 if d.low then
  I.SetNextItemWidth(c,half)
  local a,lo=I.InputInt(c,'##最低音',d.low,1,12)
  same();I.SetNextItemWidth(c,half)
  local b,hi=I.InputInt(c,'##最高音',d.high,1,12)
  if a then d.low=math.max(0,math.min(127,lo)) end
  if b then d.high=math.max(0,math.min(127,hi)) end
 end
 keyboard(I,c,pal,ctx,d,role)
 I.TextWrapped(c,'上排切换键，下排演奏区。悬停查看键号，红色提示范围重合。')
 -- 核对列表只在角色或手动重读发生变化时构造。翻页不丢失其它页的勾选，提交前仍重读验证。
 if not d.cache then
  local all,_,err=D.probes(role,'',true)
  d.cache={all=all,short=D.probes(role,''),err=err}
 end
 if d.cache.err then I.TextWrapped(c,d.cache.err) end
 if btn('重点抽核',d.full and 'offtab' or 'tab',half) then d.full=false;d.first=1 end
 same()
 if btn('全部键位',d.full and 'tab' or 'offtab',half) then d.full=true;d.first=1 end
 local probes=d.full and d.cache.all or d.cache.short
 local first=d.first or 1
 local last=math.min(#probes,first+5)
 local checked,protected=0,0
 for _,r in ipairs(d.cache.all) do
  if r.problem then protected=protected+1
  elseif d.confirmed[r.pc] then checked=checked+1 end
 end
 I.TextWrapped(c,('已勾选 %d / %d · 保护或待核 %d'):format(checked,#d.cache.all,protected))
 I.TextWrapped(c,'请核对键号、音源显示并耳听。只勾选本次已通过的项。')
 for i=first,last do
  local r=probes[i]
  local label=('PC %d  ·  %s'):format(r.pc,r.key or '?')
  if r.problem or ctx.info.blocked or not ctx.info.fx then
   I.TextWrapped(c,label..'  '..r.title..' · '..(r.problem or ctx.info.blocked or '缺少音源'))
  else
   local changed,yes=I.Checkbox(c,label..'##check'..r.pc,d.confirmed[r.pc]~=nil)
   if changed then d.confirmed[r.pc]=yes and r.token or nil end
   if I.GetContentRegionAvail(c)>10 and w>I.CalcTextSize(c,label)+I.CalcTextSize(c,r.title)+48 then same() end
   I.TextWrapped(c,r.title)
  end
 end
 if #probes>6 then
  I.TextWrapped(c,('第 %d–%d 项，共 %d 项'):format(first,last,#probes))
  if btn('上一页##orch',false,half) then d.first=math.max(1,first-6) end
  same()
  if btn('下一页##orch',false,half) and last<#probes then d.first=last+1 end
 end
 if ctx.checkedAt~='' then I.TextWrapped(c,'上次抽核 '..ctx.checkedAt) end
 if btn('保存核对',false,half) then
  local ok,why=D.commit(p,tr,d.base,d)
  msg(why);if ok then U.refresh=true end
 end
 same()
 if btn('清除记录',false,half) and R.MB('清除本轨绑定、已核听项目及延迟建议？现有 MIDI 和实际播放偏移将保留。','安格尔 · 管弦核对',4)==6 then
  local ok,why=D.commit(p,tr,d.base,nil)
  msg(why);if ok then U.refresh=true end
 end
end

-- 每个程序号可以记录不同的建议值。REAPER 原生偏移作用于整轨，因此应用与保存建议分开。
local function delays(I,c,d,status,btn,same,msg,p,tr)
 I.TextWrapped(c,'负值提前，正值延后。建议按 PC 分别保存，实际播放偏移会影响整轨。')
 I.TextWrapped(c,status.delayMs and ('当前 %+.2f ms'):format(status.delayMs) or '当前为样本制')
 local w=I.GetContentRegionAvail(c)
 local half=math.max(20,math.floor((w-7)*.5))
 I.SetNextItemWidth(c,half)
 local pc,v=I.InputInt(c,'程序号 PC',d.pc,1,10)
 if pc then d.pc=math.max(0,math.min(127,v));d.ms=d.delays[d.pc] or 0 end
 I.SetNextItemWidth(c,half)
 local ms,n=I.InputInt(c,'偏移 ms',d.ms,1,10)
 if ms then d.ms=math.max(-500,math.min(500,n)) end
 if btn('登记建议',false,half) then
  d.delays[d.pc]=d.ms
  local ok,why=D.commit(p,tr,d.base,d)
  msg(why);if ok then U.refresh=true end
 end
 same()
 if btn('应用整轨',false,half) and R.MB(('%s\n轨内所有媒体播放偏移将设为 %+.0f ms。只改播放，不移动片段。'):format(status.name,d.ms),'安格尔 · 确认整轨偏移',4)==6 then
  local ok,why=D.offset(p,tr,d.base,d.ms)
  msg(why);if ok then U.now=0 end
 end
 if status.offsetFlags&3~=0 then I.TextWrapped(c,'轨道处于旁通或样本制，已保护原设置。') end
 for k=0,127 do
  if d.delays[k] and btn(('PC %d    %+.0f ms'):format(k,d.delays[k]),d.pc==k,-1) then
   d.pc,d.ms=k,d.delays[k]
  end
 end
end

-- 仅按需扫描。结果与同一工程的变更计数绑定，编辑之后不得跳到过期位置。
local function audit(I,c,btn,same,msg,p,tr)
 if btn('检查本轨已有 MIDI',false,-1) then
  B.refresh()
  U.audit=D.audit(p,tr,200);U.page=1;U.stamp=R.GetProjectStateChangeCount(p)
 end
 local report=U.audit
 if not report then return end
 if U.stamp~=R.GetProjectStateChangeCount(p) then I.TextWrapped(c,'工程已变化，请重新检查。');return end
 local cts=report.counts
 I.TextWrapped(c,('%d 个音符 · %d 个程序事件 · %d 项提示%s'):format(cts.notes,cts.programs,cts.issues,report.truncated and ' · 已限量' or ''))
 I.TextWrapped(c,report.scope)
 local n=#report.issues
 local function show(i)
  local row=report.issues[i]
  local label=row.kind..(row.channel and ' · CH '..row.channel or '')
  if row.time then
   if btn(label..' · '..R.format_timestr_pos(row.time,'',0)..'##issue'..i,false,-1) then
    if R.GetPlayStateEx(p)&4==0 and R.EnumProjects(-1,'')==p then R.SetEditCurPos2(p,row.time,true,false)
    else msg('录音或工程切换中，暂不定位') end
   end
  else I.TextWrapped(c,label) end
  I.TextWrapped(c,row.message)
 end
 for i=U.page,math.min(n,U.page+5) do show(i) end
 if n>6 then
  if btn('上一组') then U.page=math.max(1,U.page-6) end
  same();if btn('下一组') and U.page+6<=n then U.page=U.page+6 end
 end
end

return function(p,I,c,btn,same,msg,text,pal)
 if btn('管弦演奏',U.open,-1,nil,nil,'按住独听、演奏音域、MIDI 动态、技法核听与延迟') then
  U.open=not U.open;U.now=0
  if not U.open then D.input.cancel() end
 end
 if not U.open then return end
 local tr=R.GetSelectedTrack(p,0)
 if not tr then I.TextWrapped(c,'选择一条管弦轨道。');return end
 local id=tostring(p)..'/'..R.GetTrackGUID(tr)
 if id~=U.id then U.now=0;U.id=id;U.audit=nil;U.refresh=nil;D.input.cancel() end
 if U.now<=R.time_precise() or U.refresh then
  U.now=R.time_precise()+.45
  local ctx=D.context(p,tr)
  if not ctx then U.ctx=nil;return end
  U.ctx,U.status=ctx,summarize(ctx)
  if U.refresh then U.drafts[id]=nil;U.refresh=nil;U.audit=nil end
  local d=U.drafts[id]
  if not d or d.base.signature~=ctx.signature then
   -- 切换标签或音色后拒绝复用另一实例的未确认状态，普通切轨保留本次会话的草稿。
   U.drafts[id]=seed(ctx)
  elseif d.base.offset~=ctx.offset or d.base.flags~=ctx.flags then
   d.base=ctx
  end
 end
 local ctx,status,d=U.ctx,U.status,U.drafts[id]
 if not d or not ctx then return end
 local w=I.GetContentRegionAvail(c)
 local half=math.max(20,math.floor((w-7)*.5))
 -- 演奏反馈优先；核听清单和重读操作仅在作者展开核听时出现。
 for i,label in ipairs({'核听','演奏','延迟'}) do
  if i>1 then same() end
  if btn(label..'##orchTab'..i,i==U.tab and 'tab' or 'offtab',math.max(20,math.floor((w-12)/3))) then U.tab=i end
 end
 if U.tab~=2 then D.input.cancel() end
 if U.tab==2 then
  D.inputVisible=true
  I.TextWrapped(c,(ctx.role and ctx.role.name or ctx.name or '当前乐器')..' · '..status.pluginState)
  if ctx.low and ctx.high then I.TextWrapped(c,('演奏音域   %d – %d'):format(ctx.low,ctx.high)) end
  keyboard(I,c,pal,ctx,ctx,ctx.role)
  D.input.draw(p,tr,ctx,I,c,btn,msg,pal)
  D.play.draw(p,I,c,btn,msg)
  if btn('查看音源',false,-1) then D.meter.open(tr) end
  audit(I,c,btn,same,msg,p,tr)
 elseif U.tab==1 then
  I.TextWrapped(c,status.pluginState..' · '..status.source..' · '..status.readiness)
  if status.warning then I.TextWrapped(c,status.warning) end
  if status.invalidOutputs>0 then
   I.TextWrapped(c,'如遇旧 key 输出，请先备份工程，退出宿主后在安装包中勾选「启用管弦技法验证版」再修复。')
  end
  if btn('查看音源',false,half) then D.meter.open(tr) end
  same()
  if btn('重读数据',false,half) and R.MB('重新读取技法表与音源状态，并丢弃本轨未保存的核对项？','安格尔 · 管弦核对',4)==6 then
   B.refresh();U.refresh=true;return
  end
  form(I,c,d,ctx,btn,same,msg,pal,p,tr)
 else delays(I,c,d,status,btn,same,msg,p,tr) end
 I.Separator(c)
end
