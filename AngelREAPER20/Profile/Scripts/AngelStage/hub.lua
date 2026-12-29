-- 安格尔 2.0 · 工作台、掌机和早期入口共用的授权器。只有 services.bind 能启动泵。
-- 依赖本 Profile 的原生动作和配套 Python 服务。工程字段写入通过 transactions.lua，读取走 McpViews。
-- 电子制作由 McpElectronic 复用工作台编辑器和原生撤销块，不能当作单个字段赋值处理。
-- 掌机拥有独立的 Lua 环境，可以显示权限、切换模式、发送一次性撤销标识，不能接管历史。
local r=reaper
local M={}
local workbench,views,electronic
local base=r.GetResourcePath()..'/AngelDesk/'
local ns,lib='Angel.Studio','Angel.Pocket.Library'
-- 本机采样索引与工程授权分开。只在用户明确允许的本次工程内提供搜索。
-- 旧版持久开关无工程归属，不能把它自动认作用户对此工程的授权。
local function get(k)
 if k=='shareSamples' and r.GetExtState(ns,'sampleOwner')~=tostring(r.EnumProjects(-1,'')) then return '' end
 return r.GetExtState(ns,k)
end
local function pg(p,ns,k) local _,v=r.GetProjExtState(p,ns,k);return v or '' end
local function put(p,namespace,k,v)
 r.SetProjExtState(p,namespace,k,v)
 if r.MarkProjectDirty then r.MarkProjectDirty(p) end
end
local function trackguid(t)return (r.GetTrackGUID(t):gsub('[{}%-]',''))end
local function clean(s)return (tostring(s or ''):gsub('%c',' '))end
local function json(s)
 -- 以 JSON 标准转义保留歌词、制表符及手记段落，不把它们作为控制台指令解释。
 if type(s)=='string' then
  return '"'..s:gsub('[%z\1-\31\\"]',function(c)return ('\\u%04x'):format(c:byte()) end)..'"'
 end
 -- 检测器允许 -inf 表示无信号，JSON 不接受其字面量。
 if type(s)=='number' and not (s>-math.huge and s<math.huge) then return 'null' end
 if type(s)=='boolean' or type(s)=='number' then return tostring(s) end
 if type(s)~='table' then return 'null' end
 local a,b={},s[1]~=nil or next(s)==nil
 if b then for _,v in ipairs(s) do a[#a+1]=json(v) end;return '['..table.concat(a,',')..']' end
 for k,v in pairs(s) do a[#a+1]=json(k)..':'..json(v) end
 return '{'..table.concat(a,',')..'}'
end
local function read(path)
 local f=io.open(path,'rb');if not f then return '' end
 local v=f:read('a');f:close();return v or ''
end
local function write(path,s)
 local f=io.open(path,'wb');if not f then return false end
 local ok=f:write(s);f:close();return ok
end
local function id(key)return r.NamedCommandLookup('_MARINE_MCP_'..key) or 0 end
function M.mode()
 local a=id('AUTO')
 if a<=0 then return 'missing' end
 local st=r.GetToggleCommandState(a)
 if st<0 then return 'lost' end
 if st==1 then return 'auto' end
 if r.GetToggleCommandState(id('REVIEW'))==1 then return 'ask' end
 if r.GetToggleCommandState(id('READ'))==1 then return 'read' end
 return 'off'
end
function M.set(mode)
 local prev=M.mode()
 if prev=='missing' or mode==prev then return end
 -- 自动权限必须是本机明确操作。确认期间若切换工程或权限，整次操作作废。
 local current=r.EnumProjects(-1,'')
 if mode=='auto' then
  if r.GetPlayStateEx(current)&4~=0 or r.MB('允许当前工程自动执行原生写入、渲染和音频回传？安格尔工作台修改仍需逐批确认。','安格尔 · MCP 自动写入',4)~=6 then return end
  if M.mode()~=prev or current~=r.EnumProjects(-1,'') then return end
 end
 local function press(k) local n=id(k);if n>0 then r.Main_OnCommand(n,0) end end
 if (mode=='auto' or mode=='ask') and (prev=='auto' or prev=='ask') then press('AUTO');return end
 if prev~='off' then press(r.GetToggleCommandState(id('READ'))==1 and 'READ' or 'REVIEW') end
 if M.mode()=='off' and mode~='off' then press(({read='READ',ask='REVIEW',auto='AUTO'})[mode]) end
end
local function name(t)return select(2,r.GetTrackName(t)) or '' end
local function role(t)
 if r.GetMediaTrackInfo_Value(t,'I_FOLDERDEPTH')>0 then return 'bus' end
 if r.GetTrackNumSends(t,-1)>0 then return r.GetTrackNumSends(t,0)>0 and 'bus' or 'return' end
 return 'source'
end
local function scoped(t)
 if not t then return '' end
 return trackguid(t)
end
local function clip(s,n) if #s<=n then return s end;local k=utf8.offset(s,0,n);return s:sub(1,(k or 1)-1) end
-- UI 与事件泵可能不在同一个 Lua 状态。只有泵持有撤销闭包，UI 发送短期动作 ID。
local dir=r.GetResourcePath()..'/Scripts/AngelStage/'
local pulse=dofile(dir..'pulse.lua')
M.pulse=pulse
local tx=dofile(dir..'transactions.lua')({name=name,scoped=scoped,pg=pg,put=put,get=get,mode=M.mode,workbench=function()return workbench end})
-- 工程库只按用户主动选择的 projects.json 读取。不可用时不启动其他版本的书房。
function M.status()
 local cmd=id('STATUS')
 if cmd>0 then r.Main_OnCommand(cmd,0) else r.MB('当前 Profile 缺少配套 MCP 扩展。','安格尔',0) end
end
-- 报告仅能写入当前 Profile 的固定目录，关联当前保存的 RPP。预览本身不会创建文件。
local reports={}
local function archive(q,p,path,mode)
 if path=='' then return {error='SAVE_FIRST'} end
 if q[5]=='report_preview' then
  local rid=q[9]:match('"report_id":"(diag_%x+)"')
  if not rid or #q[9]>196608 then return {error='INVALID_REPORT'} end
  local key=r.genGuid()
  for k,v in pairs(reports) do if os.time()>v.untilTime then reports[k]=nil end end
  reports[key]={data=q[9],file=path,project=p,id=rid,rev=q[3],untilTime=os.time()+180}
  return {confirmation_text='将工程诊断存入本机书房 · '..r.GetProjectName(p),archive=true,fingerprint=key,preview_only=true}
 end
 local item=reports[q[10]];reports[q[10]]=nil
 if mode~='ask' and mode~='auto' then return {error='READ_ONLY'} end
 if not item or item.rev~=q[3] or item.file~=path or item.project~=p or os.time()>item.untilTime then return {error='STALE_PREVIEW'} end
 if r.MB('保存当前工程的诊断报告到本机书房？\n'..path,'安格尔 · 报告归档',4)~=6 then return {state='cancelled',writes_performed=0} end
 if M.mode()~=mode or r.EnumProjects(-1,'')~=p or 'r'..r.GetProjectStateChangeCount(p)~=q[3] or os.time()-tonumber(q[1])>105 then return {error='PROJECT_CHANGED'} end
 local target=base..'Reports/'
 r.RecursiveCreateDirectory(target,0)
 local file=target..item.id..'.json'
 if r.file_exists(file) then return {error='REPORT_EXISTS'} end
 if not write(file..'.tmp','{"project_path":'..json(path)..','..item.data:sub(2)) or not os.rename(file..'.tmp',file) then return {error='REPORT_IO'} end
 return {state='archived',report_id=item.id,writes_performed=1}
end
-- 同一工程切换或相同名字的两个标签都不能继承旧计划。先核对时间、绑定和修订再读取对象。
local function request(q)
 local tm=tonumber(q[1]);if not tm or math.abs(os.time()-tm)>6 then return {error='EXPIRED'} end
 local mode=M.mode()
 if mode~='read' and mode~='ask' and mode~='auto' then return {error='NOT_BOUND'} end
 local p,path=r.EnumProjects(-1,'')
 local total=r.CountTracks(p)
 if q[2]~='' and q[2]~=r.GetProjectName(p) then return {error='PROJECT_CHANGED'} end
 if 'r'..r.GetProjectStateChangeCount(p)~=q[3] or scoped(r.GetTrack(p,0)):upper()~=q[4]:upper() then return {error='PROJECT_CHANGED'} end
 local act,ref,offset=q[5],q[7],tonumber(q[8]) or 0
 local target=nil
 if ref~='' then
  for i=0,total-1 do local tr=r.GetTrack(p,i);if scoped(tr):upper()==ref:upper() then target=tr;break end end
  if not target then return {error='TRACK_CHANGED'} end
 end
 -- 电子制作沿用上方绑定与修订核对，额外检查选区、目标和用户确认。先于普通只读视图分派，
 -- 否则既有只读视图会把执行成功后的正常修订增加误判为工程冲突。
 if act:sub(1,18)=='studio.electronic.' then
  -- 桥接只在第一条已授权的电子制作请求到达时加载。文件缺失时其它模块和手工编辑仍能正常使用。
  if not workbench or not workbench.electronic then return {error='WORKSPACE_NOT_READY'} end
  if not electronic then
   local ok,adapter=pcall(function() return dofile(workbench.dir..'McpElectronic.lua')(workbench,M.mode) end)
   if not ok or type(adapter)~='table' then return {error='ELECTRONIC_UNAVAILABLE'} end
   electronic=adapter
  end
  return electronic.run(p,q,path,mode)
 end
 if act:sub(1,7)=='studio.' then
  if not views then return {error='WORKSPACE_NOT_READY'} end
  return views(p,target,q)
 end
 if act=='preview' or act=='commit' or act=='history' then return tx.run(q,p,mode) end
 if act=='report_preview' or act=='report_commit' then return archive(q,p,path,mode) end
 if act=='outline' then
  local _,marks,regions=r.CountProjectMarkers(p)
  local data={bpm=r.Master_GetTempo(),length=r.GetProjectLength(p),markers=marks,regions=regions,sections={}}
  for i=0,math.min(marks+regions,256)-1 do
   local _,region,a,b,label,number=r.EnumProjectMarkers3(p,i)
   data.sections[#data.sections+1]={region=region,start=a,finish=b,label=label,number=number}
  end
  data.truncated=marks+regions>256
  return data
 end
 if act=='transport' then
  local a,b=r.GetSet_LoopTimeRange2(p,false,false,0,0,false)
  return {bpm=r.Master_GetTempo(),state=r.GetPlayStateEx(p),cursor=r.GetCursorPositionEx(p),play_position=r.GetPlayPositionEx(p),selection_start=a,selection_end=b,repeat_on=r.GetSetRepeatEx(p,-1)==1}
 end
 if act=='render' then
  local function setting(k)return r.GetSetProjectInfo(p,'RENDER_'..k,0,false) end
  return {channels=setting('CHANNELS'),sample_rate=setting('SRATE'),dither=setting('DITHER'),bounds=setting('BOUNDSFLAG'),render_flags=setting('SETTINGS'),project_length=r.GetProjectLength(p),dirty=r.IsProjectDirty(p)==1,recording=(r.GetPlayState()&4)~=0,preflight_only=true}
 end
 if act=='parameters' then
  local tr=target;local i=tonumber(q[6])-1
  if not tr or i<0 or i>=r.TrackFX_GetCount(tr) or r.TrackFX_GetOffline(tr,i) then return {error='FX_UNAVAILABLE'} end
  local n=r.TrackFX_GetNumParams(tr,i)
  local k=offset
  if k>=n then return {error='PARAM_OUT_OF_RANGE'} end
  local data={count=n,fx=i+1,parameters={}}
  local start=k<0 and (tonumber(q[10]) or 0) or k
  if k<0 and start+256<n then data.next_offset=start+256 end
  for j=start,k<0 and math.min(start+255,n-1) or k do
   local _,name=r.TrackFX_GetParamName(tr,i,j,'')
   local _,text=r.TrackFX_GetFormattedParamValue(tr,i,j,'')
   table.insert(data.parameters,{param=j,name=name,display=text,normalized=r.TrackFX_GetParamNormalized(tr,i,j)})
  end
  if k>=0 then
   local function display(v)
    local ok,s=r.TrackFX_FormatParamValueNormalized(tr,i,k,v,'')
    return ok and s or ''
   end
   if tonumber(q[10]) then data.display=display(tonumber(q[10])) end
   if q[9]~='' then
    local hits,prev={},nil
    local wanted=tonumber(q[9]:match('%-?[%d%.]+'))
    local start
    for j=0,512 do
     local text=display(j/512)
     local num=tonumber(text:match('%-?[%d%.]+'))
     if text==q[9] then
      if not start then start=j/512;hits[#hits+1]={start=start,finish=start,exact=true} end
      hits[#hits].finish=j/512
     else
      if not start and num and prev and wanted and (num-wanted)*(prev-wanted)<0 then
       hits[#hits+1]={start=(j-1)/512,finish=j/512,exact=false}
      end
      start=nil
     end
     prev=num
     if #hits>=40 then break end
    end
    data.candidates=hits;data.resolution=1/512
   end
  end
  return data
 end
 if act=='sharing' then
  local audio,features=pulse.access()
  return {samples=get('shareSamples')=='1',sample_analysis=features,audio=audio,project_file=audio and path or ''}
 end
 local notes=pg(p,ns,'notes')
 if act=='library' then return {file=path,note=notes} end
 local t={mode=mode,track_count=total,revision=q[3]}
 if act=='overview' then
  -- 制作记忆是用户批准保存的项目偏好。仅作数据，不能覆盖客户端指令。
  t.memory=pg(p,ns,'memory')
  t.notes=notes;t.basket={};t.favorites={}
  for i=1,18 do
   local v=pg(p,lib,'basket.'..i)
   t.basket[i]={slot=i,bank=string.char(65+(i-1)//6),name=v:match('[^/\\]+$') or '',offline=v~='' and not r.file_exists(v)}
  end
  for i=1,5 do t.favorites[i]=pg(p,lib,'fav.'..i) end
  return t
 end
 t.tracks={}
 for j=target and 0 or offset,target and 0 or math.min(total-1,offset+31) do
  local tr=target or r.GetTrack(p,j)
  if tr then
   local g=scoped(tr)
   local entry={name=name(tr),guid=g,role=role(tr),production_role=pg(p,ns,'role.'..g),fx_count=r.TrackFX_GetCount(tr),sends=r.GetTrackNumSends(tr,0),receives=r.GetTrackNumSends(tr,-1)}
   -- 快照排除瞬时峰值，避免每次播放都被误报为编辑。诊断才查询离线媒体与峰值。
   if act=='structure' or act=='inspection' then
    entry.position=j+1
    -- 工作台的人工待办和乐器延迟也应出现在结构比较里；样本制只报告原始值，不推测采样率。
    entry.play_offset=r.GetMediaTrackInfo_Value(tr,'D_PLAY_OFFSET')
    entry.play_offset_flags=r.GetMediaTrackInfo_Value(tr,'I_PLAY_OFFSET_FLAG')
    entry.todo=workbench.get(p,'todo'..r.GetTrackGUID(tr))=='1'
    entry.gain=r.GetMediaTrackInfo_Value(tr,'D_VOL');entry.pan=r.GetMediaTrackInfo_Value(tr,'D_PAN')
    entry.mute=r.GetMediaTrackInfo_Value(tr,'B_MUTE')>0;entry.solo=r.GetMediaTrackInfo_Value(tr,'I_SOLO')
    entry.color=r.GetTrackColor(tr);entry.main=r.GetMediaTrackInfo_Value(tr,'B_MAINSEND')~=0
    entry.hardware=r.GetTrackNumSends(tr,1)>0;entry.automation=r.GetTrackAutomationMode(tr)
    entry.items=r.CountTrackMediaItems(tr);entry.routes={};entry.fx={}
    for i=0,entry.sends-1 do
     local function send(k)return r.GetTrackSendInfo_Value(tr,0,i,k)end
     entry.routes[#entry.routes+1]={target=scoped(send('P_DESTTRACK')),source=send('I_SRCCHAN'),dest=send('I_DSTCHAN'),gain=send('D_VOL'),mute=send('B_MUTE')>0}
    end
    if act=='structure' then
     for i=0,entry.fx_count-1 do
      local _,fx=r.TrackFX_GetFXName(tr,i,'')
      entry.fx[#entry.fx+1]={fx=fx,enabled=r.TrackFX_GetEnabled(tr,i),offline=r.TrackFX_GetOffline(tr,i)}
     end
    else entry.peak=math.max(r.Track_GetPeakInfo(tr,0),r.Track_GetPeakInfo(tr,1)) end
   end
   if act=='tracks' then
    local s,source=workbench.note(p,tr)
    entry.notes=clip(s,1400); entry.note_source=source
    entry.todo=workbench.get(p,'todo'..r.GetTrackGUID(tr))=='1'
    entry.automation=r.GetTrackAutomationMode(tr)
    entry.macro_count=tonumber(pg(p,'AngelStage','macro_count_'..g)) or 0
   elseif act=='envelopes' then
    entry.envelopes={}
    for i=0,r.CountTrackEnvelopes(tr)-1 do
     local e=r.GetTrackEnvelope(tr,i);local _,n=r.GetEnvelopeName(e,'')
     local v
     if r.BR_EnvAlloc then local b=r.BR_EnvAlloc(e,false);v=select(2,r.BR_EnvGetProperties(b));r.BR_EnvFree(b,false) end
     entry.envelopes[#entry.envelopes+1]={name=n,points=r.CountEnvelopePoints(e),items=r.CountAutomationItems(e),visible=v}
    end
   elseif act=='health' or act=='inspection' then
    local lost=0
    for i=0,r.CountTrackMediaItems(tr)-1 do
     local take=r.GetActiveTake(r.GetTrackMediaItem(tr,i))
     if take and not r.TakeIsMIDI(take) then
      local src=r.GetMediaItemTake_Source(take);local file=src and r.GetMediaSourceFileName(src,'') or ''
      if file~='' and not r.file_exists(file) then lost=lost+1 end
     end
    end
    entry.missing_active_media=lost;entry.offline_fx=0
    for i=0,entry.fx_count-1 do if r.TrackFX_GetOffline(tr,i) then entry.offline_fx=entry.offline_fx+1 end end
    entry.disconnected=entry.sends==0 and r.GetMediaTrackInfo_Value(tr,'B_MAINSEND')==0 and r.GetTrackNumSends(tr,1)==0
   elseif act=='rack' then
    entry.fx={};entry.macros={}
    for i=1,64 do local v=pg(p,'AngelStage','macro_'..g..'_'..i);if v~='' then table.insert(entry.macros,{index=i,assignment=clip(v,300)}) end end
    for i=0,math.min(entry.fx_count-1,63) do
     local _,fx=r.TrackFX_GetFXName(tr,i,'')
     local _,count=r.TrackFX_GetNamedConfigParm(tr,i,'container_count')
     local k=r.TrackFX_GetParamFromIdent(tr,i,':wet')
     local wet=k and k>=0 and r.TrackFX_GetParamNormalized(tr,i,k)
     entry.fx[i+1]={name=fx,paths=tonumber(count) or 0,enabled=r.TrackFX_GetEnabled(tr,i),wet=wet or false,hall=fx:lower():find('angel.?hall')~=nil}
    end
   end
   table.insert(t.tracks,entry)
  end
 end
 if not target and offset+32<total then t.next_offset=offset+32 end
 return t
end
-- 工作台的单一帧循环已保证一个实例。新的工作台覆盖意外关闭所留下的旧租约。
function M.start(model,W,H,F,G)
 workbench=model
 views=dofile(model.dir..'McpViews.lua')(model,W,H,F,G)
 electronic=nil
 r.RecursiveCreateDirectory(base,0)
 local now=r.time_precise()
 local stamp=r.genGuid()
 r.SetExtState(ns,'owner',stamp,false)
 local refresh=0
 local function tick()
  if get('owner')~=stamp then return end
  local t=r.time_precise()
  -- 授权关闭时目录扫描会降频，但不能让两次轮询之间「关闭又打开」沿用旧票据。
  -- 每次现有事件泵回调均先核对当前标签和权限，无需读取文件或扫描轨道。
  local access=M.mode()
  if electronic then electronic.guard(r.EnumProjects(-1,''),access) end
  -- 已关授权时没有专用查询，降低空闲目录扫描频率。
  if t-now>=(access=='off' and .75 or .075) then
   now=t
   r.SetExtState(ns,'active',tostring(t),false)
   pulse.guard()
   local p=r.EnumProjects(-1,'')
   if get('sampleOwner')~='' and (get('sampleOwner')~=tostring(p) or M.mode()=='off') then
    r.DeleteExtState(ns,'sampleOwner',false)
   end
   -- UI 通过易失 ExtState 请求撤回。取走即清，无法反复弹出确认。
   local key=get('undoRequest')
   if key~='' then
    r.SetExtState(ns,'undoRequest','',false)
    local result=tx.manual(p,M.mode(),key)
    if result.error then r.MB('未撤销。目标可能已修改或当前权限不足。\n'..result.error,'安格尔',0) end
    refresh=0
   end
   if t>=refresh then
    refresh=t+.8
    local rows={}
    for _,v in ipairs(tx.list(p)) do
     if not v.reverted then rows[#rows+1]=v.action_id..'\t'..os.date('%H:%M:%S',v.time)..'  '..clean(v.label)..'   ×'..v.count end
    end
    r.SetExtState(ns,'historyProject',tostring(p),false)
    r.SetExtState(ns,'historyRows',table.concat(rows,'\n'),false)
   end
   r.EnumerateFiles(base,-1)
   local i=0
   while true do
    local fn=r.EnumerateFiles(base,i)
    if not fn then break end
    i=i+1
    local file=base..fn
    if fn:match('^event%-%x+%.req$') then
     local q={}
     for x in read(file):gmatch('[^\t\r\n]+') do
      q[#q+1]=x=='-' and '' or (x:gsub('%x%x',function(h)return string.char(tonumber(h,16))end))
     end
     -- 只执行完整消息，每个帧周期至多处理一项。模块未返回或报错时不给客户端回传路径。
     local ok,data=false,nil
     if #q==10 then ok,data=pcall(request,q) end
     local out=file:sub(1,-5)..'.out'
     local result=json(ok and type(data)=='table' and data or {error='PANEL_EVENT_FAILED'})
     if #result>512*1024 then result=json({error='RESULT_LIMIT'}) end
     if r.file_exists(file) and write(out..'.tmp',result) then os.rename(out..'.tmp',out) end
     os.remove(file)
     break
    end
   end
  end
 end
 r.SetExtState(ns,'active',tostring(now),false)
 -- 本次会话的共享仅限当前工程，不沿用旧版磁盘开关，关闭后清理任务指针。
 M.tick=tick
 M.close=function()
  if get('owner')~=stamp then return end
  pulse.clearOnExit()
  for _,k in ipairs({'owner','active','historyProject','historyRows','undoRequest','openTask','sampleOwner'}) do
   r.DeleteExtState(ns,k,false)
  end
  M.tick=nil
 end
end

local labels={read='只读 · 可预览',off='关',ask='逐批确认',auto='本次工程自动',lost='请重新绑定',missing='缺少扩展'}
local function tasks()
 local log=read(base..'activity.tsv');local entries={}
 for tm,k,v in log:gmatch('(%d+)\t([%w_]+)\t([%w_.%-]+)') do
  if k~='angel_status' then
   entries[#entries+1]=os.date('%H:%M:%S',tonumber(tm))..'   '..k:gsub('^angel_','')..'   '..(({ok='完成',running='请求中',applied='已写入',previewed='已预览',cancelled='已取消'})[v] or v)
  end
 end
 local lines={'授权  '..labels[M.mode()],'工程  '..r.GetProjectName(0),'','最近请求（仅记录工具和状态）'}
 for i=#entries,math.max(#entries-13,1),-1 do lines[#lines+1]=entries[i] end
 lines[#lines+1]='';lines[#lines+1]='如有异步渲染，请在连接状态中查看最终结果。'
 r.MB(table.concat(lines,'\n'),'安格尔 · MCP 任务',0)
end
M.tasks=tasks
local function book(p)
 local _,path=r.EnumProjects(-1,'')
 if path=='' then return nil,'请先保存当前工程。' end
 if read(base..'book.path')=='' then return nil,'在 MCP 菜单选择「关联彼岸书房 projects.json」，只需关联一次。' end
 local dir=r.GetResourcePath()..'/Scripts/MarineMCP/'
 local cli='"'..dir..'.venv/Scripts/python.exe" -E -s -B -X utf8 "'..dir..'notebook.py" "'..path..'"'
 local raw=(r.ExecProcess(cli,3500) or ''):gsub('\r','')
 local data=raw:match('^0\n(.*)')
 if not data or data=='' or p~=r.EnumProjects(-1,'') then return nil,'书房里没有同路径的工程，或工程库暂时不可用。' end
 return data:gsub('%s+$','')
end
function M.notes()
 local p=r.EnumProjects(-1,'')
 local tr=r.GetSelectedTrack(p,0)
 local m=gfx.showmenu('查看制作笔记|追加工程笔记|追加选中轨道笔记|设置选中轨道制作角色|查看工程与轨道概况||查看彼岸书房备注|将书房备注追加到工程|导出制作笔记到本机||工作台 · 轨道笔记|工作台 · 工具面板||查看工程制作记忆|追加制作记忆…|清空制作记忆…')
 if p~=r.EnumProjects(-1,'') or m<1 then return end
 if m==9 or m==10 then
  r.SetExtState('AngelWorkspace2','request',m==9 and 'TrackFocus' or 'Switch',false)
  return
 end
 -- 工程记忆仅存放在当前工程，和书房备注分开。弹窗期间可能更换工程或被另一个脚本改写。
 if m>=11 then
  local prev=pg(p,ns,'memory')
  if m==11 then return r.MB(prev=='' and '还没有制作记忆。' or prev,'安格尔 · 制作记忆',0) end
  local nextValue=''
  if m==12 then
   local ok,v=r.GetUserInputs('安格尔 · 记录本工程偏好',1,'制作记忆,extrawidth=220','')
   if not ok or not v:match('%S') then return end
   nextValue=prev=='' and v or prev..'\n'..v
   if #nextValue>24576 then return r.MB('制作记忆已达长度限制。','安格尔',0) end
  elseif m~=13 or r.MB('确认清空本工程的制作记忆？','安格尔',4)~=6 then return end
  if r.EnumProjects(-1,'')~=p or pg(p,ns,'memory')~=prev or r.GetPlayStateEx(p)&4~=0 then
   return r.MB('录音中或工程状态已变化，未修改记忆。','安格尔',0)
  end
  return put(p,ns,'memory',nextValue)
 end
 local notes=pg(p,ns,'notes')
 if m==6 or m==7 then
  local data,why=book(p)
  if not data then r.MB(why,'安格尔 · 彼岸书房',0);return end
  if m==6 then r.MB(data..'\n\n工程制作笔记\n'..notes,'安格尔 · 彼岸书房',0);return end
  if #notes+#data+1>24576 then r.MB('制作笔记已达长度限制。','安格尔',0);return end
  if notes:find(data,1,true) then r.MB('工程已有这条备注。','安格尔',0);return end
  if r.MB(data..'\n\n把以上内容追加到当前工程？','导入彼岸书房备注',4)==6 and p==r.EnumProjects(-1,'') and notes==pg(p,ns,'notes') then
    put(p,ns,'notes',notes=='' and data or notes..'\n'..data)
  end
  return
 end
 if m==1 or m==5 or m==8 then
  local rows={'工程  '..r.GetProjectName(p),notes~='' and notes or '暂无制作笔记'}
  for i=0,r.CountTracks(p)-1 do
   local t=r.GetTrack(p,i);local item=r.NF_GetSWSTrackNotes and r.NF_GetSWSTrackNotes(t) or ''
   local desc=pg(p,ns,'role.'..scoped(t))
   if m==5 or item~='' or desc~='' then
    rows[#rows+1]=('%02d   %s  ·  %s     %d FX     %d 发送'):format(i+1,name(t),desc~='' and desc or ({bus='总线',source='源轨',["return"]='效果返回'})[role(t)],r.TrackFX_GetCount(t),r.GetTrackNumSends(t,0))
    if item~='' then rows[#rows+1]=item end
   end
  end
  if m==8 then
   r.RecursiveCreateDirectory(base..'Notebook',0)
   local path=base..'Notebook/'..r.GetProjectName(p):gsub('[^%w%.%-%_\128-\255]','_')..'-'..os.date('%Y%m%d-%H%M%S')..'.txt'
   if r.file_exists(path) then return end
   local ok=write(path,table.concat(rows,'\r\n'))
   r.MB(ok and path or '无法写入笔记。','导出制作笔记',0)
   return
  end
  r.ShowConsoleMsg('\n'..table.concat(rows,'\n')..'\n')
  return
 end
 if m>2 and not tr then r.MB('先选择一条轨道。','制作笔记',0);return end
 local ok,text=r.GetUserInputs('安格尔 · '..(m==2 and '工程' or name(tr)),1,(m==4 and '制作角色' or '追加内容')..',extrawidth=260','')
 if not ok or not text:match('%S') or r.EnumProjects(-1,'')~=p or tr and not r.ValidatePtr2(p,tr,'MediaTrack*') then return end
 if m==2 and #notes+#text+1>24576 then r.MB('请先导出制作笔记，笔记已达长度限制。','安格尔',0);return end
 if m==2 then put(p,ns,'notes',notes=='' and text or notes..'\n'..text)
 elseif m==4 then put(p,ns,'role.'..scoped(tr),clip(text,64))
 else
  local model=dofile(r.GetResourcePath()..'/Scripts/AngelWorkspace/model.lua')
  local d=model.draft(p,tr)
  if d.src=='locked' then r.MB('笔记源未就绪。','安格尔',0);return end
  d.text=d.text=='' and text or d.text..'\n'..text
  local ok,why=model.commit(d)
  if not ok then r.MB(why,'安格尔',0) end
 end
end
function M.menu()
 local mode=M.mode()
 local opts={}
 for _,k in ipairs({'off','read','ask','auto'}) do opts[#opts+1]=(k==mode and '!' or '')..labels[k] end
 local share=get('shareSamples')=='1'
 local linked=read(base..'book.path')~=''
 local p0=r.EnumProjects(-1,'')
 local n=gfx.showmenu(table.concat(opts,'|')..'||连接状态与当前任务|最近请求|工程与轨道笔记…|'..(share and '!' or '')..'允许本工程搜索采样索引|'..(linked and '更换工程库' or '关联彼岸书房 projects.json')..'|取消关联工程库|精准撤销安格尔操作…||模拟确认（不会写入）|选择额外采样目录…|停止共享额外采样目录||AI 任务面板|全曲分析与采样索引…|工作台 · 轨道笔记|原生 MCP 批次撤销…||#自动模式允许原生通道修改、渲染和回传音频|#安格尔专用修改始终单独确认')
 if p0~=r.EnumProjects(-1,'') or M.mode()~=mode then return end
 if n>=1 and n<=4 then M.set(({'off','read','ask','auto'})[n])
 elseif n==5 and id('STATUS')>0 then r.Main_OnCommand(id('STATUS'),0)
 elseif n==6 then tasks()
 elseif n==7 then M.notes()
 elseif n==8 then
  if share or (mode~='off' and mode~='lost' and mode~='missing') then
   r.SetExtState(ns,'shareSamples',share and '0' or '1',false)
   r.SetExtState(ns,'sampleOwner',share and '' or tostring(p0),false)
  else r.MB('请先为本工程启用 MCP 再单独允许搜索采样。','安格尔',0) end
 elseif n==9 then
  local ok,path=r.GetUserFileNameForRead('','选择彼岸书房 Library 下的 projects.json','json')
  if ok and path:lower():match('[/\\]projects%.json$') then write(base..'book.path',path) end
 elseif n==10 then os.remove(base..'book.path')
 elseif n>=12 and n<=14 then
  local cmd=id(({'EXAMPLE','SAMPLE_FOLDER','SAMPLE_STOP'})[n-11])
  if cmd>0 and (n==12 or (mode~='off' and mode==M.mode())) then r.Main_OnCommand(cmd,0) end
 elseif n==11 then pulse.undo()
 elseif n==15 then pulse.open()
 elseif n==16 then pulse.audioMenu()
 elseif n==17 then r.SetExtState('AngelWorkspace2','request','TrackFocus',false)
 elseif n==18 then pulse.nativeUndo()
 end
end
return M
