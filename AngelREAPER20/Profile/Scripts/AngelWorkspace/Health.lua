-- 安格尔 · 工程健康检查。入口 H.scan(p,limit) 供 MCP 同步读取；H.panel 由工作台按帧扫描。
-- 对工程、音频设备、采样器及插件一律只读。仅用户点击定位才改变轨道选择和编辑光标。
-- 任何插件在线状态、空区域推断、峰值保持均不能替代实际监听和最终渲染。
local M=...
local R=reaper
local H={}
local dir=(M.dir or M.root..'/Scripts/AngelWorkspace/')
local S=assert(loadfile(dir..'SyncBatch.lua'))(M)
local function orchestra()
 local init=loadfile(dir..'ArtDesk.lua')
 if init then
  local ok,module=pcall(init,M)
  if ok and module and module.inspect then return module end
 end
end
local function finite(n) return type(n)=='number' and n==n and math.abs(n)<math.huge end
local function scan(p,limit,yield)
 local art=orchestra()
 local report={issues={},counts={error=0,warn=0,info=0},tracks=R.CountTracks(p),
  items=R.CountMediaItems(p),regions=0,truncated=false}
 limit=math.min(3000,math.max(1,math.floor(tonumber(limit) or 100)))
 local function add(level,kind,message,track,at,guid)
  report.counts[level]=report.counts[level]+1
  if #report.issues>=limit then report.truncated=true;return end
  report.issues[#report.issues+1]={level=level,kind=kind,message=message,track=track,time=at,guid=guid}
 end
 local function number(tr)
  return math.max(0,math.floor(R.GetMediaTrackInfo_Value(tr,'IP_TRACKNUMBER')))
 end
 local samplers=0
 -- 顺着 REAPER 容器提供的子 FX 索引访问，不能把容器子序号直接当作 FX 编号。
 local function inspectFX(tr,id,n,guid,depth,monitor)
  local _,label=R.TrackFX_GetFXName(tr,id,'')
  label=label or ''
  local name=(monitor and '监听 · ' or '')..(label~='' and label or ('FX '..id))
  if R.TrackFX_GetOffline(tr,id) then
   add('warn','fx_offline',name..' 已离线',n,nil,guid)
  elseif label=='' or label:lower():find('not available',1,true) or label:find('不可用',1,true) then
   add('warn','fx_missing',name..' 可能缺失，请查看效果链',n,nil,guid)
  elseif label:lower():find('global sampler',1,true) and R.TrackFX_GetEnabled(tr,id) then samplers=samplers+1 end
  if depth<10 and R.TrackFX_GetNamedConfigParm then
   local _,count=R.TrackFX_GetNamedConfigParm(tr,id,'container_count')
   for j=0,math.min(tonumber(count) or 0,256)-1 do
    local ok,c=R.TrackFX_GetNamedConfigParm(tr,id,'container_item.'..j)
    if ok and tonumber(c) then inspectFX(tr,tonumber(c),n,guid,depth+1,monitor) end
   end
  end
 end
 local checked,intervals={},{}
 for i=0,report.items-1 do
  local it=R.GetMediaItem(p,i)
  local tr=R.GetMediaItemTrack(it)
  local pos=R.GetMediaItemInfo_Value(it,'D_POSITION')
  local _,guid=R.GetSetMediaItemInfo_String(it,'GUID','',false)
  if R.GetActiveTake(it) and R.GetMediaItemInfo_Value(it,'B_MUTE')==0 then
   intervals[#intervals+1]={pos,pos+R.GetMediaItemInfo_Value(it,'D_LENGTH')}
  end
  -- 备用录音同样影响归档和恢复，不能只检查活动 take。
  for j=0,R.CountTakes(it)-1 do
   local tk=R.GetTake(it,j)
   if tk and not R.TakeIsMIDI(tk) then
    local src=R.GetMediaItemTake_Source(tk)
    local file=S.source(src)
    if file~='' then
     if checked[file]==nil then checked[file]=R.file_exists(file) end
     -- 此报告也会由 MCP 转发。仅显示文件名；轨号、片段 GUID 和位置足以定位同名素材。
     local title=file:match('[^/\\]+$') or '媒体'
     if not checked[file] then add('error','missing_media','缺失 '..title,number(tr),pos,guid)
     elseif R.GetMediaSourceLength(src)<=0 then add('warn','media_unreadable','源时长不可用 '..title,number(tr),pos,guid) end
    elseif not src then add('warn','empty_source','未连接媒体源',number(tr),pos,guid) end
   end
  end
  yield('媒体',i+1,report.items)
 end
 for n=0,report.tracks do
  local tr=n==0 and R.GetMasterTrack(p) or R.GetTrack(p,n-1)
  local guid=R.GetTrackGUID(tr)
  for id=0,R.TrackFX_GetCount(tr)-1 do inspectFX(tr,id,n,guid,0,false) end
  if n==0 then
   for id=0,R.TrackFX_GetRecCount(tr)-1 do inspectFX(tr,id|0x1000000,n,guid,0,true) end
  else
   local out=R.GetMediaTrackInfo_Value(tr,'B_MAINSEND')>0
   local seen={}
   for cat=0,1 do
    for id=0,R.GetTrackNumSends(tr,cat)-1 do
     local function attr(k) return R.GetTrackSendInfo_Value(tr,cat,id,k) end
     local dest=cat==0 and attr('P_DESTTRACK') or nil
     local src,mid=math.floor(attr('I_SRCCHAN')),math.floor(attr('I_MIDIFLAGS'))
     if cat==0 and (not dest or not R.ValidatePtr2(p,dest,'MediaTrack*')) then
      add('error','bad_route','发送目标不可用',n,nil,guid)
     elseif attr('B_MUTE')==0 and (src>=0 or (cat==0 and (mid&31)~=31)) then
      out=true
      local key=table.concat({cat,tostring(dest),src,attr('I_DSTCHAN'),mid,attr('I_SENDMODE')},'/')
      if seen[key] then add('warn','duplicate_route','存在相同通道及模式的活动发送',n,nil,guid) end
      seen[key]=true
      if dest==tr then add('warn','feedback_route','发送指向本轨，请核对反馈路由',n,nil,guid) end
     end
    end
   end
   if not out and R.CountTrackMediaItems(tr)>0 then add('info','no_route','未发现活动输出，检查是否有意断开',n,nil,guid) end
   if art then
    local ok,meta=pcall(art.inspect,p,tr)
    if not ok then add('warn','art_inspect','技法检查未完成',n,nil,guid)
    elseif meta and type(meta.warning)=='string' and meta.warning~='' then
     add('warn','articulation',meta.warning,n,nil,guid)
    end
   end
  end
  -- REAPER 的保持读数以 dB/100 返回。clear=false，保留用户混音台上的峰值记录。
  if R.Track_GetPeakHoldDB then
   local top=-math.huge
   for channel=0,1 do
    local v=R.Track_GetPeakHoldDB(tr,channel,false)
    if finite(v) then top=math.max(top,v*100) end
   end
   if top>0 then add('warn','peak',('峰值保持 %+.2f dB，检查输出余量'):format(top),n,nil,guid) end
  end
  yield('轨道',n,report.tracks)
 end
 if samplers>1 then add('warn','sampler','检测到 '..samplers..' 个启用的 Global Sampler，请复查监听链') end

 -- 前缀最大结束时间 + 二分查找，兼容区域嵌套和乱序轨道。此项只描述时间相交，
 -- 外部输入、自动化音源及混响尾音可以使“无片段”的区域依然有声。
 table.sort(intervals,function(a,b)return a[1]<b[1] end)
 local far=-math.huge
 for _,row in ipairs(intervals) do far=math.max(far,row[2]);row[3]=far end
 local total=R.CountProjectMarkers(p)
 local names={}
 for i=0,total-1 do
  local _,region,a,b,name,id=R.EnumProjectMarkers3(p,i)
  if region then
   report.regions=report.regions+1
   local key=(name or ''):match('^%s*(.-)%s*$'):lower()
   local label='区域 '..id..' '..(name or '')
   if key=='' then add('info','unnamed_region',label..' 未命名',nil,a)
   elseif names[key] then add('warn','duplicate_region',label..' 与区域 '..names[key]..' 重名',nil,a)
   else names[key]=id end
   local lo,hi=1,#intervals
   while lo<=hi do
    local mid=(lo+hi)//2
    if intervals[mid][1]<b then lo=mid+1 else hi=mid-1 end
   end
   if b<=a then add('error','region_length',label..' 长度无效',nil,a)
   elseif hi<1 or intervals[hi][3]<=a then add('warn','empty_region',label..' 无未静音片段相交',nil,a)
   elseif intervals[hi][3]>b+.001 then add('info','region_tail',label..' 终点落在片段内，请试听尾音',nil,b) end
  end
  yield('区域',i+1,total)
 end
 if R.GetSetProjectInfo and R.GetAudioDeviceInfo and R.GetSetProjectInfo(p,'PROJECT_SRATE_USE',0,false)>0 then
  local hz=R.GetSetProjectInfo(p,'PROJECT_SRATE',0,false)
  local ok,value=R.GetAudioDeviceInfo('SRATE','')
  local device=tonumber(value)
  if ok and device and device>0 and hz>0 and math.abs(hz-device)>.1 then
   add('info','sample_rate',('工程 %.0f Hz 与设备 %.0f Hz 不同'):format(hz,device))
  end
 end
 return report
end
-- MCP 同步调用只接受当前工程。项目切换时不返回先前工程的缓存结果。
function H.scan(p,limit)
 local current=R.EnumProjects(-1,'')
 if p and p~=0 and p~=current then return {error='工程已切换'} end
 return scan(current,limit,function()end)
end

-- 本机手记只在用户点选时读取。区别可能来自旧存档或未提交内容，不能自动覆盖。
-- 不向 MCP 暴露这部分内容，也不在扫描插件时隐式枚举用户的草稿文件。
local function draftSummary(p)
 local seen,differences={},0
 if M.studio.source(p)=='' then return '未保存工程请在草稿页核对。' end
 for _,d in ipairs(M.studio.drafts(p,false)) do
  local id=d.g..'|'..d.key
  if not seen[id] then
   seen[id]=true
   if d.g~='' then
    local tr=M.lookup(p,d.g)
    if not tr or M.note(p,tr)~=d.text or (M.get(p,'todo'..d.g)=='1')~=d.todo then differences=differences+1 end
   elseif d.key:match('^page_[%w_]+$') and M.dec(M.get(p,d.key))~=d.text then
    differences=differences+1
   end
  end
 end
 if differences==0 then return '本工程最近草稿未发现内容差异。' end
 return ('最近草稿有 %d 处差异，请在草稿页核对。'):format(differences)
end

-- 工作台扫描分帧运行，超过 3 ms 预算交还宿主。跨帧时核对项目变更计数，
-- 项目删除、写入、换工程后只丢弃旧任务，不继续遍历悬空指针。
local job
local function start(p)
 local untilAt
 local function visit(phase,n,total)
  if R.time_precise()>=untilAt then
   coroutine.yield(('%s %d / %d'):format(phase,n,total))
   untilAt=R.time_precise()+.003
  end
 end
 job={p=p,stamp=R.GetProjectStateChangeCount(p),index=1,
  thread=coroutine.create(function()
   untilAt=R.time_precise()+.003
   return scan(p,1000,visit)
  end)}
end
-- 书房的显式「打开并检查」与工作台手动按钮共用同一份协程和取消逻辑。
H.start=start
function H.panel(p,I,c,btn,same,msg,text,pal)
 if R.GetPlayStateEx(p)&4~=0 then
  job=nil;I.TextWrapped(c,'录音期间暂停工程检查。');return
 end
 if job and (p~=job.p or R.GetProjectStateChangeCount(p)~=job.stamp) then job=nil end
 if btn(job and job.thread and '停止检查' or '检查当前工程',false,-1) then
  if job and job.thread then job=nil else start(p) end
 end
 if not job then I.TextWrapped(c,'检查媒体、效果器、发送、管弦警告、峰值、设备和区域。工程更改后请重新检查。');return end
 if job.thread then
  local ok,result=coroutine.resume(job.thread)
  if not ok then job=nil;msg('体检未完成 · '..tostring(result));return end
  if coroutine.status(job.thread)~='dead' then text(result,pal.muted);return end
  job.thread=nil;job.report=result
 end
 local report=job.report
 local count=report.counts
 if M.studio and M.studio.drafts and btn('核对本机草稿##health',false,-1) then
  local ok,description=pcall(draftSummary,p)
  job.drafts=ok and description or '草稿核对未完成，请检查草稿页。'
 end
 if job.drafts then I.TextWrapped(c,job.drafts) end
 I.TextWrapped(c,('%d 轨 · %d 片段 · %d 区域\n错误 %d  /  警告 %d  /  提示 %d'):format(
   report.tracks,report.items,report.regions,count.error,count.warn,count.info))
 if report.truncated then I.TextWrapped(c,'只显示前 1000 条。') end
 local n=#report.issues
 if n==0 then I.TextWrapped(c,'未发现上述异常。音色就绪及实际听感仍需试听。');return end
 local w=math.floor((I.GetContentRegionAvail(c)-I.GetTextLineHeight(c))*.5)
 if btn('上一项##health',false,w) then job.index=(job.index-2)%n+1 end
 same();if btn('下一项##health',false,w) then job.index=job.index%n+1 end
 local row=report.issues[job.index]
 local level=({warn='警告',error='错误',info='提示'})[row.level]
 local label=row.track and (row.track==0 and '总线' or '轨 '..row.track) or ''
 text(('%d/%d · %s  %s'):format(job.index,n,level,label),row.level=='error' and pal.red or pal.ink)
 I.TextWrapped(c,row.message)
 if (row.time or row.track) and btn('定位##health',false,-1) then
  if R.GetPlayStateEx(p)~=0 then msg('请先停止播放或录音');return end
  if row.track then
   local tr=row.track==0 and R.GetMasterTrack(p) or R.GetTrack(p,row.track-1)
   if tr then R.SetOnlyTrackSelected(tr);R.Main_OnCommand(40913,0) end
  end
  if row.time then R.SetEditCurPos2(p,row.time,true,false) end
  -- 只改变选择时保持当前位置；下一帧仍按新版本号检查是否有其他编辑。
  job.stamp=R.GetProjectStateChangeCount(p)
 end
end
return H
