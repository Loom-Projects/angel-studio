-- 人工混音、回听及交付。图表只报告实际测量值，导出必须通过宿主窗口核对目标、范围和重名。
-- MCP 仅能登记轨道对、回听意见与区域；声音播放、停止、输出路径和真正渲染始终由人控制。
local M,C=...
local r=reaper
local B=assert(loadfile(M.dir..'EMonitors.lua'))(M,C)
local F={busy=B.busy,tick=B.tick,close=B.close,stopPreview=B.stop}
local sessions={}
local spans=M.span or assert(loadfile(M.dir..'Span23.lua'))(M)
local function state(p)
 if not sessions[p] then sessions[p]={draft='',name='成品',choice='mix'} end
 return sessions[p]
end
function F.forget(p) sessions[p]=nil end
local function pair(p)
 local a,b=C.raw(p,'low'):match('^([^|]+)|([^|]+)$')
 return {kick=a,bass=b}
end
local function master(p)
 local tr=r.GetMasterTrack(p)
 local l,rr=r.Track_GetPeakInfo(tr,0),r.Track_GetPeakInfo(tr,1)
 return 20*math.log(math.max(1e-8,l,rr),10)
end
-- 只在 MCP 查询或人工点检时枚举效果器，绝不逐帧遍历整套管弦模板。
function F.read(p)
 local extent=spans.get(p,true)
 -- 保持旧 length 表示宿主全长。成曲参考边界独立返回，不替用户改变原生渲染范围。
 local result={pair=pair(p),notes=C.notes(p,'review'),selected=C.selected(p),length=extent.host_end,
  host_end=extent.host_end,song_end=extent.song_end,rehearsals=extent.rehearsals,
  active_rehearsals=extent.active,stale_references=0,
  regions=select(3,r.CountProjectMarkers(p)),muted=0,offline_fx=0,master_peak_db=master(p)}
 for i=-1,r.CountTracks(p)-1 do
  local tr=i==-1 and r.GetMasterTrack(p) or r.GetTrack(p,i)
  if r.GetMediaTrackInfo_Value(tr,'B_MUTE')==1 then result.muted=result.muted+1 end
  for fx=0,r.TrackFX_GetCount(tr)-1 do
   if r.TrackFX_GetOffline(tr,fx) then result.offline_fx=result.offline_fx+1 end
  end
 end
 local s=state(p)
 local rev=r.GetProjectStateChangeCount(p)
 local stats={}
 if s.low and rev==s.low.rev then for k,v in pairs(s.low.metrics) do stats[k]=v end end
 for _,key in ipairs({'A','B'}) do
  local slot=s[key]
  if slot and not B.valid(p,slot,true) then result.stale_references=result.stale_references+1
  elseif slot then
   stats[key..'_integrated_lufs']=slot.lufs;stats[key..'_peak_dbtp']=slot.peak
   stats[key..'_max_short_lufs']=slot.short
  end
 end
 if next(stats) then result.analysis=stats end
 return result
end
local function span(p)
 return r.GetSet_LoopTimeRange2(p,false,false,0,0,false)
end
function F.plan(p,op,a)
 if not C.active(p) then return nil,'已切换工程或正在录音' end
 local x={}
 if op=='finish_note' then
  x.position=a.position or C.head(p)
  x.text=C.clean(a.text,256)
  if not x.text or not C.number(x.position,0,8640000) then return nil,'请输入 1–256 字及有效位置' end
  local room,why=C.room(p,'review',x.position,'review',x.text)
  if not room then return nil,why end
  x.summary='记下回听意见 · '..C.clock(x.position)
 elseif r.GetPlayStateEx(p)~=0 then return nil,'请先停播'
 elseif op=='finish_resolve' then
  local rows,why=C.notes(p,'review')
  if why or not C.int(a.id,1,#rows) or type(a.done)~='boolean' then return nil,why or '请检查意见序号与完成状态' end
  if rows[a.id].done==a.done then return nil,'已经是所选状态' end
  x.text=rows[a.id].text;x.id=a.id;x.done=a.done
  x.summary=(a.done and '完成' or '重开')..'意见 #'..a.id..' · '..C.clock(rows[a.id].position)
 elseif op=='finish_pair' then
  if type(a.kick)~='string' or type(a.bass)~='string' or a.kick==a.bass then return nil,'请指定两条不同的轨道' end
  local k,b=M.lookup(p,a.kick),M.lookup(p,a.bass)
  if not k or not b then return nil,'找不到对应的轨道，请重新选择' end
  x.value=a.kick..'|'..a.bass
  x.summary='记录低频对照 · '..select(2,r.GetTrackName(k))..' / '..select(2,r.GetTrackName(b))
 elseif op=='finish_range' then
  x.position,x.last=span(p)
  x.name=C.clean(a.name or '成品',48)
  if not x.name or x.position<0 or x.last<=x.position then return nil,'请先框选交付范围并填写 1–48 字名称' end
  x.summary='建立交付区域 · '..x.name..' · '..C.clock(x.position)..' – '..C.clock(x.last)
 else return nil,'未知交付操作' end
 x.signature=C.stamp(p,op,x.summary,x.text or '',x.value or '',x.position or '',x.last or '')
 return x
end
function F.apply(p,op,a)
 local x,why=F.plan(p,op,a)
 if not x then return false,why end
 return C.write(p,x.summary,function()
  if op=='finish_pair' then C.raw(p,'low',x.value)
  elseif op=='finish_note' then C.append(p,'review',x.position,'review',x.text)
  elseif op=='finish_resolve' then
   local rows=C.notes(p,'review');rows[x.id].done=x.done;C.store(p,'review',rows)
  elseif op=='finish_range' then
   assert(r.AddProjectMarker2(p,true,x.position,x.last,x.name,-1,0)>=0,'无法建立交付区域')
  end
 end,op=='finish_note')
end
local function send(ui,p,op,args)
 local yes,info=F.apply(p,op,args)
 ui.msg(info)
 return yes
end
local function mix(ui,p,s)
 local I,c=ui.I,ui.c
 ui.text('底鼓与低音 · 双轨检查',ui.pal.gold)
 local ids=pair(p)
 for _,row in ipairs({{'kick','底鼓'},{'bass','低音'}}) do
  local who=row[1]
  local tr=ids[who] and M.lookup(p,ids[who])
  local title=tr and select(2,r.GetTrackName(tr)) or '未指定'
  if ui.btn(row[2]..'   /   '..title..'##pick'..who,false,-1,nil,nil,'将当前唯一选中轨指定为'..row[2]) then
   if r.CountSelectedTracks(p)==1 then
    s[who]=r.GetTrackGUID(r.GetSelectedTrack(p,0))
    local args={kick=s.kick or ids.kick,bass=s.bass or ids.bass}
    if args.kick and args.bass then
     if send(ui,p,'finish_pair',args) then s.kick=nil;s.bass=nil end
    else ui.msg('已暂选'..row[2]..' · 请选择另一轨并点对应按钮') end
   else ui.msg('请仅选中一条轨道') end
  end
 end
 if s.kick or s.bass then
  ui.text('已暂选 '..(s.kick and '底鼓' or '低音')..' · 待配对',ui.pal.sub)
  if ui.btn('取消暂选') then s.kick=nil;s.bass=nil end
 end
 if ui.flow('按轨序配对',false,'按工程顺序将两条选中轨设为底鼓、低音') then
  if r.CountSelectedTracks(p)==2 then
   if send(ui,p,'finish_pair',{kick=r.GetTrackGUID(r.GetSelectedTrack(p,0)),bass=r.GetTrackGUID(r.GetSelectedTrack(p,1))}) then
    s.kick=nil;s.bass=nil
   end
  else ui.msg('请选择两条轨道，第一条为底鼓') end
 end
 if ui.flow('检查低频','go','分析选区前 4 秒，无选区时取光标后 2 秒') then local _,m=B.start(p,pair(p),s);ui.msg(m) end
 if ui.flow('交换角色') then send(ui,p,'finish_pair',{kick=ids.bass,bass=ids.kick}) end
 if ui.flow('路由') then ui.deck('routing') end
 if ui.flow('轨道混音') then ui.deck('mix') end
 B.plot(ui,p,s)
end
local function compare(ui,p,s)
 local I,c=ui.I,ui.c
 I.Separator(c);ui.text('打印文件 A / B',ui.pal.gold)
 I.TextWrapped(c,'选一个音频片段，测量该 Take 的响度。等响对照使用未剪辑的原始文件，独立于主输出效果。')
 for _,slot in ipairs({'A','B'}) do
  I.PushID(c,slot)
  if ui.flow('测量 '..slot,false,'停止走带后开始离线分析，长文件需要等待') then
   local _,m=B.measure(p,slot,s);ui.msg(m)
  end
  local a=s[slot]
  if a then
   local valid=B.valid(p,a,false)
   if valid and ui.flow('听 '..slot) then local _,m=B.listen(p,s,slot);ui.msg(m) end
   if ui.flow('清除 '..slot) then B.stop();s[slot]=nil end
   if not valid then ui.text(slot..' 已变化 · 请重测',ui.pal.accent_text)
   else
   I.TextWrapped(c,('%s   %.1f LUFS-I   %.1f LU   %.1f dBTP'):format(a.name,a.lufs,a.range,a.peak))
   I.TextWrapped(c,('短时最高 %.1f   瞬时最高 %.1f LUFS'):format(a.short,a.moment))
   end
  end
  I.PopID(c)
 end
 -- 参考文件通过 SWS 独立播放。切换等响和起点不改变主输出，也不改变真实音频片段。
 if ui.flow(s.raw and '原电平 · -12 dB' or '等响 · -12 dB',not s.raw) then
  s.raw=not s.raw;local _,why=B.relisten(p,s);if why then ui.msg(why) end
 end
 if ui.flow('从光标对照','go','以 A 片段在工程中的起点为共同零点') then
  local _,why=B.listen(p,s,'A',r.GetCursorPositionEx(p)-(s.A and s.A.start or 0));ui.msg(why)
 end
 if ui.flow('停止对照') then B.stop() end
 if ui.flow('混音版本') then ui.tool('版本') end
 if ui.flow('详细体检') then ui.tool('体检') end
end
-- 用固定宽度的原生时间选区作为交付边界，防止排练副本跟着整个工程一起导出。
-- 只准备宿主可见选项，从不执行“使用上次设置渲染”，不接管你的离线目录和文件覆盖选择。
local function prepare(p,kind)
 local a,b=span(p)
 if a>=b or not C.active(p) or r.GetPlayStateEx(p)~=0 then return false,'请停播并框选成曲范围（含尾音）' end
 if kind=='stems' and r.CountSelectedTracks(p)==0 then return false,'请选中要交付的分轨' end
 -- 排练区是真实媒体。仅在用户按下交付时检查相交的未静音副本，不依赖上次排练的内存记录。
 for i=0,r.CountMediaItems(p)-1 do
  local it=r.GetMediaItem(p,i)
  local t=r.GetMediaItemInfo_Value(it,'D_POSITION')
  if t<b-1e-7 and t+r.GetMediaItemInfo_Value(it,'D_LENGTH')>a+1e-7 and
    r.GetMediaItemInfo_Value(it,'B_MUTE')==0 and select(2,r.GetSetMediaItemInfo_String(it,'P_EXT:AngelPatternRehearsal1','',false))=='1' then
   return false,'选区含排练副本，请缩小范围或到乐段页选择副本并静音'
  end
 end
 local flags=kind=='stems' and 2 or 0
 local name=kind=='stems' and '$project - $tracknumber - $track' or '$project - MIX'
 local old={}
 local function get(k,v)
  if type(v)=='string' then return select(2,r.GetSetProjectInfo_String(p,k,'',false)) end
  return r.GetSetProjectInfo(p,k,0,false)
 end
 local function set(k,v)
  if type(v)=='string' then assert(r.GetSetProjectInfo_String(p,k,v,true),'设置格式失败')
  else r.GetSetProjectInfo(p,k,v,true) end
 end
 local config={RENDER_SETTINGS=flags,RENDER_BOUNDSFLAG=2,RENDER_FORMAT='evaw',RENDER_FORMAT2=kind=='mix' and 'l3pm' or '',
  RENDER_PATTERN=name,RENDER_CHANNELS=2,RENDER_NORMALIZE=0,RENDER_ADDTOPROJ=0,RENDER_TAILFLAG=0}
 for k,v in pairs(config) do old[k]=get(k,v) end
 local ok,err=pcall(function()
  for k,v in pairs(config) do set(k,v) end
  assert(get('RENDER_BOUNDSFLAG',2)==2 and get('RENDER_SETTINGS',flags)==flags,'宿主拒绝此次范围或源设置')
 end)
 if not ok then for k,v in pairs(old) do set(k,v) end;return false,err end
 -- 显式还原前验证当前值，用户在渲染窗口里改过的参数不能被旧状态覆盖。
 local after={}
 for k,v in pairs(config) do after[k]=get(k,v) end
 local s=state(p)
 -- 连续切换混音/分轨预设可以退回首次准备之前。期间若手改过参数，以最后的人工作业为基准。
 if s.after then
  for k,v in pairs(s.after) do if old[k]~=v then s.back=nil;break end end
 end
 if not s.back then s.back=old end
 s.after=after
 s.revert=function()
  for k,v in pairs(s.after) do if get(k,v)~=v then return false,'渲染设置已手动修改，保留现状' end end
  for k,v in pairs(s.back) do set(k,v) end
  s.back=nil;s.after=nil;s.revert=nil
  return true,'已还原导出设置'
 end
 return true,'已准备时间选区，请核对输出目录、格式与尾音'
end
-- 暴露给本机隔离测试，未注册为远程操作。
F.prepare=prepare
local function review(ui,p,s)
 local I,c,pal=ui.I,ui.c,ui.pal
 local pos=C.head(p)
 local extent=spans.get(p)
 local len=extent.song_end
 ui.skin.progress(len>0 and pos/len or 0)
 ui.skin.caption(C.clock(pos)..'   /   '..C.clock(len)..'     主输出 '..('%.1f dBFS'):format(master(p)),pal.gold)
 if extent.rehearsals>0 then
  ui.skin.caption(('成曲参考 %s · 工程 %s · 排练 %d 个，未静音 %d 个'):format(
   C.clock(len),C.clock(extent.host_end),extent.rehearsals,extent.active))
 end
 if ui.flow('播放 / 停止') and r.GetPlayStateEx(p)&4==0 then B.stop();r.Main_OnCommand(40044,0) end
 if ui.flow(s.quiet and '退出专听' or '专心回听',s.quiet) then s.quiet=not s.quiet end
 -- 书房、灵感与这里使用同一首字语义；外层继续保存旧 review 草稿格式。
 ui.capture(ui,p,s,'draft','when','review',ui.markNow)
 if ui.flow('导出清单') then local _,info=C.export(p,'review');ui.msg(info) end
 s.reviewView=s.reviewView or {}
 ui.records(ui,p,s.reviewView,'review')
end
local function draw(ui,p,delivery)
 local s=state(p)
 local I,c=ui.I,ui.c
 if not delivery then mix(ui,p,s);compare(ui,p,s);return end
 if M.bookLink and not s.quiet then M.bookLink.draw(ui,p) end
 review(ui,p,s)
 if s.quiet then return end
 I.Separator(c)
 ui.text('交付 · 时间选区',ui.pal.gold)
 local _,name=ui.skin.input('delivery','交付区域名称',s.name)
 s.name=name
 if ui.flow('登记交付区') then send(ui,p,'finish_range',{name=s.name}) end
 if ui.flow('工程备份') then local _,info=M.versions.backup(p);ui.msg(info) end
 if ui.flow('检查交付') then s.check=F.read(p) end
 if s.check then
  local o=s.check
  if o.stale_references>0 then ui.text('混音对照已失效 · 请回混音重测',ui.pal.accent_text) end
  I.TextWrapped(c,('上次检查 · 区域 %d   静音轨 %d   离线顶层效果 %d   意见 %d'):format(o.regions,o.muted,o.offline_fx,#o.notes))
 end
 I.TextWrapped(c,'请框选实际成曲和尾音，排除试验段。下方按钮按选区设置渲染源与格式，由你在宿主确认输出。')
 for _,item in ipairs({{'双格式 WAV + MP3','mix'},{'选中分轨 WAV','stems'}}) do
  if ui.flow(item[1]) then
   local ok,info=prepare(p,item[2])
   ui.msg(info)
   if ok then r.Main_OnCommand(40015,0) end
  end
 end
 -- 使用当前实际选区，避免渲染窗口临时改过设置后仍按旧选区填写起点。
 if M.bookLink then
  if ui.flow('登记实际导出…',s.register,'仅记录本人选中的本地文件，取消渲染不生成虚假记录') then
   s.register=not s.register;s.origin=select(1,span(p))
  end
  if s.register then
   local changed,at=I.InputDouble(c,'工程起点（秒）',s.origin,0,0,'%.3f')
   if changed then s.origin=at end
   for _,row in ipairs({{'登记混音','mix'},{'登记分轨','stems'}}) do
    if ui.flow(row[1]) and r.GetPlayStateEx(p)==0 then
     local picked,file=r.GetUserFileNameForRead('','选择实际导出的 WAV、FLAC 或 MP3','')
     if picked then local ok,msg=M.bookLink.register(p,file,s.origin,row[2]);ui.msg(msg);if ok then s.register=false end end
    end
   end
  end
 end
 if s.revert and ui.flow('还原导出设置') then local _,m=s.revert();ui.msg(m) end
 if ui.flow('区域渲染矩阵') then r.Main_OnCommand(41888,0) end
 if ui.flow('渲染窗口') then r.Main_OnCommand(40015,0) end
end
-- 回听稿的未提交正文与第一字时间一起恢复。A/B 文件、监听句柄和临时导出设置不跨会话。
function F.draw(ui,p,delivery)
 local s=state(p)
 if delivery and M.drafts and not s.reviewLoaded then
  local d=M.drafts.get(p,'review')
  if type(d)=='table' and d.version==1 then
   if type(d.text)=='string' then s.draft=d.text end
   if type(d.name)=='string' then s.name=d.name end
   if C.number(d.when,0,8640000) then s.when=d.when end
  end
  s.reviewLoaded=true
 end
 local text,time,name=s.draft,s.when,s.name
 draw(ui,p,delivery)
 if delivery and M.drafts and (text~=s.draft or time~=s.when or name~=s.name) then
  local ok,why=M.drafts.put(p,'review',{version=1,text=s.draft,when=s.when,name=s.name})
  if not ok then ui.msg(why) end
 end
end
return F
