-- 安格尔 · 片段对齐工作台。由 main.lua 逐帧调用；退出时 F.close 释放本模块的试听。
-- 单片段保留原微调操作；批量阶段只记录方案，明确确认后才写入当前工程。
-- 跨帧保留的只有数值快照和项目身份。任何写入由 SyncBatch 在同一帧重新检查。
local M=...
local R=reaper
local dir=M.dir or M.root..'/Scripts/AngelWorkspace/'
local S=assert(loadfile(dir..'SyncBatch.lua'))(M)
local Match=assert(loadfile(dir..'SyncMatch.lua'))()
local Health=assert(loadfile(dir..'Health.lua'))(M)
local F={step=10,health=Health.panel,startHealth=Health.start}
local sessions={}
local function session(p)
 local s=sessions[p]
 if not s then s={ab={},scope='selected',amount='0',index=1};sessions[p]=s end
 return s
end

-- 曲目切换和选择变化不抹去 A/B；换源、变速、裁剪后旧基准不再适用。
local function memory(p,row)
 local state=session(p)
 local entry=state.ab[row.guid]
 if not entry or entry.source~=row.source or entry.length~=row.length or entry.rate~=row.rate then
  entry={source=row.source,length=row.length,rate=row.rate,a=row.from,b=row.from}
  state.ab[row.guid]=entry
 end
 return entry
end
local function pick(p)
 if R.CountSelectedMediaItems(p)~=1 then return nil,'请选择单个普通音频片段，或切到批量预览。' end
 local row=S.describe(R.GetSelectedMediaItem(p,0),0)
 if row.skip then return nil,row.skip end
 return row,memory(p,row)
end
local function commit(p,plan,restoreA)
 local ok,why=S.apply(p,plan)
 if not ok then return false,why end
 for _,row in ipairs(plan.rows) do
  if not row.skip and not row.excluded and row.to~=row.from then
   local entry=memory(p,row)
   if not restoreA then entry.b=row.to end
  end
 end
 local state=session(p)
 state.last=plan;state.plan=nil;state.wave=nil
 return true,why
end
function F.adjust(p,ms)
 local row,entry=pick(p)
 if not row then return false,entry end
 if F.play then return false,'请先停止试听' end
 if ms=='a' then row.to=entry.a elseif ms=='b' then row.to=entry.b
 else
  local dest,why=S.propose(row,ms);if not dest then return false,why end
  row.to=dest
 end
 if math.abs(row.to-row.from)<1e-8 then return true,'已在该位置' end
 return commit(p,{rows={row}},ms=='a')
end

-- 原速 A/B 使用 SWS 的独立预览对象，不给工程插入临时片段，不改写混音或撤销历史。
-- 工程试听使用宿主传输条，只在用户未挪动编辑光标时恢复原位置。绝不停止录音。
function F.close()
 local a=F.play;F.play=nil
 if not a then return end
 if a.preview then pcall(R.CF_Preview_Stop,a.preview);return end
 if not R.ValidatePtr(a.p,'ReaProject*') or R.GetPlayStateEx(a.p)&4~=0 then return end
 if R.GetPlayStateEx(a.p)==1 then R.OnStopButtonEx(a.p) end
 if math.abs(R.GetCursorPositionEx(a.p)-a.pos)<.001 then R.SetEditCurPos2(a.p,a.back,false,false) end
end
function F.tick()
 local a=F.play
 local now=R.time_precise()
 if a and (not R.ValidatePtr(a.p,'ReaProject*') or R.EnumProjects(-1,'')~=a.p or now>a.timeout
  or (a.preview and R.GetPlayStateEx(a.p)~=0)
  or (not a.preview and (R.GetPlayStateEx(a.p)~=1 or R.GetPlayPositionEx(a.p)>=a.to))) then F.close() end
 if now>=(F.prune or 0) then
  F.prune=now+1
  for p in pairs(sessions) do if not R.ValidatePtr(p,'ReaProject*') then sessions[p]=nil end end
 end
end
local function monitor(p,row,side)
 if F.play then F.close() end
 if R.GetPlayStateEx(p)~=0 then return false,'请先停止播放或录音' end
 local tk,why=S.resolve(p,row)
 if not tk then return false,why end
 local back=R.GetCursorPositionEx(p)
 local ending=row.time+row.length
 local pos=(back>=row.time and back<ending) and math.max(row.time,back-.75) or row.time
 if side then
  if not (R.CF_CreatePreview and R.CF_Preview_Play and R.CF_Preview_SetValue and R.CF_Preview_Stop) then
   return false,'干声 A/B 需要 SWS，可用工程试听'
  end
  local dst=side=='A' and row.from or row.to
  if not dst then return false,'请先填写有效偏移' end
  local source=R.PCM_Source_CreateFromFile(row.source)
  if not source then return false,'无法打开素材' end
  local ok,preview=pcall(R.CF_CreatePreview,source)
  R.PCM_Source_Destroy(source)
  if not ok or not preview then return false,'无法创建试听对象' end
  F.play={p=p,preview=preview,timeout=R.time_precise()+math.min(3,(ending-pos)*row.rate)}
  local played,live=pcall(function()
   -- 原速干声用源秒定位；避免变速预览接口把位置当作变速后的秒数。
   if R.CF_Preview_SetValue(preview,'D_VOLUME',.25)==false then return false end
   if R.CF_Preview_SetValue(preview,'D_POSITION',dst+(pos-row.time)*row.rate)==false then return false end
   return R.CF_Preview_Play(preview)
  end)
  if not played or not live then F.close();return false,'无法启用干声试听' end
 else
  F.play={p=p,pos=pos,back=back,to=math.min(ending,pos+3),timeout=R.time_precise()+4}
  R.SetEditCurPos2(p,pos,false,false);R.OnPlayButtonEx(p)
 end
 return true
end
function F.preview(p)
 if F.play then F.close();return true end
 local row,why=pick(p)
 if not row then return false,why end
 return monitor(p,row)
end

-- 手动保存可核对的提交记录。文件名由 GUID 生成，脱离原工程目录；没有自动写盘或自动重放。
-- 每行保留工程秒、源秒、速率、头中尾偏移、判定和人工排除状态；不包含任何音频。
local function report(plan)
 local result={'片段 GUID\t轨道\t位置 s\t源文件\t速率\t源 A s\t源 B s\t参考名\t头中尾 ms\t最低相关\t结果'}
 for _,row in ipairs(plan.rows) do
  local e=row.evidence
  local status=row.skip or (row.excluded and '排除') or (row.from==row.to and '保留') or '已调整'
  local name=row.source:gsub('[\t\r\n]',' ')
  result[#result+1]=table.concat({row.guid,row.track,('%.10f'):format(row.time),name,row.rate or '',
    row.from and ('%.10f'):format(row.from) or '',row.to and ('%.10f'):format(row.to) or '',
    e and e.file or '',e and table.concat(e.points,'/') or '',e and ('%.3f'):format(e.score) or '',status},'\t')
 end
 return table.concat(result,'\n')..'\n'
end
function F.save(plan)
 local folder=M.data..'SyncReports/'
 -- 工作台统一用“临时文件 → 新 GUID”发布，保证磁盘不足不会留下半份报告。
 if M.studio and M.studio.unique then
  local id,why=M.studio.unique(folder,'.txt',report(plan))
  if id then return true,folder..id..'.txt' end
  return false,why
 end
 R.RecursiveCreateDirectory(folder,0)
 local file=folder..R.genGuid()..'.txt'
 if R.file_exists(file) then return false,'记录编号冲突，请重试' end
 local f,why=io.open(file,'wb')
 if not f then return false,why end
 local ok,err=f:write(report(plan))
 local closed,reason=f:close()
 if not ok or not closed then return false,err or reason or '报告保存失败' end
 return true,file
end

-- 同一坐标下绘制两条包络，不单独归一化。横向只取可显示的像素数，纵向随正文字号变化。
-- 缓存键还包括工程版本号，避免用户 Undo 后继续看上一个 take 的图形。
local function draw(p,s,row,I,c,pal)
 local width=I.GetContentRegionAvail(c)
 if width<40 or not row.to then return end
 local height=I.GetTextLineHeight(c)*3
 local n=math.max(24,math.min(720,math.floor(width*.75)))
 local key=table.concat({row.guid,row.from,row.to,n,R.GetProjectStateChangeCount(p)},'|')
 local w=s.wave
 if not w or w.key~=key then
  w={key=key};s.wave=w
  local tk,reason=S.resolve(p,row)
  if not tk then w.err=reason else
   local src=R.GetMediaItemTake_Source(tk)
   local step=row.length*row.rate/n
   w.a=Match.peaks(src,row.from,step,n)
   w.b=Match.peaks(src,row.to,step,n)
   if not w.a or not w.b then w.err='峰值未就绪，可重新预览' end
  end
 end
 if w.err then I.TextWrapped(c,w.err);return end
 local x,y=I.GetCursorScreenPos(c)
 local dl=I.GetWindowDrawList(c)
 I.Dummy(c,width,height)
 I.DrawList_AddRectFilled(dl,x,y,x+width,y+height,pal.panel)
 local max=.001
 for j=1,n do max=math.max(max,w.a[j],w.b[j]) end
 local dx,dy=width/(n-1),(height-2)/max
 for _,line in ipairs({{w.a,pal.muted,1.6},{w.b,pal.red,1}}) do
  local data,color,thickness=table.unpack(line)
  for j=2,n do
   I.DrawList_AddLine(dl,x+(j-2)*dx,y+height-1-data[j-1]*dy,x+(j-1)*dx,y+height-1-data[j]*dy,color,thickness)
  end
 end
end

-- 参照检测仅产生建议。分段、漂移或低置信时默认排除此行；用户仍可手动录入，
-- 但不能在核对失败后沿用前一份“吻合”标志。文件选择返回后重新检查工程和片段。
local function reference(p,row,scan)
 if R.GetPlayStateEx(p)~=0 or F.play then return '请先停止播放或试听' end
 local title=scan and '任选一份参考音频，将检查同目录常见音频（上限 256 项）' or '选择与片段或时间选区等长的历史音频'
 local ok,file=R.GetUserFileNameForRead('',title,'')
 if not ok then return end
 row.evidence=nil;row.excluded=true
 if R.EnumProjects(-1,'')~=p or R.GetPlayStateEx(p)~=0 then return '工程或播放状态变化，请重试' end
 local tk,err=S.resolve(p,row)
 if not tk then return err end
 local first,last=R.GetSet_LoopTimeRange2(p,false,false,0,0,false)
 if scan then
  local folder=file:match('^(.*[/\\])')
  if not folder or not R.EnumerateFiles then return '无法读参考目录' end
  row.search={folder=folder,first=first,last=last}
  return
 end
 local result,why=Match.match(R.GetMediaItemTake_Source(tk),row,file,first,last)
 if not result then return why end
 result.file=file:match('[^/\\]+$')
 row.evidence=result
end

-- 只推进正在显示的这一项。关闭、切换或隐藏面板不会在后台访问更多文件。
-- 恢复时再核对编辑状态。已保留锚点的位置不会跟随用户后来画出的选区移动。
local function advance(p,row)
 if F.play or R.GetPlayStateEx(p)~=0 then return end
 local tk,why=S.resolve(p,row)
 if not tk then row.search=nil;row.detectError=why;return end
 local ok,done,result,reason=pcall(Match.search,row.search,R.GetMediaItemTake_Source(tk),row)
 if not ok then row.search=nil;row.detectError='参考目录读取失败';return end
 if done then row.search=nil;row.evidence=result;row.detectError=reason end
end
local function change(row,ms)
 row.ms=ms
 row.to,row.skip=S.propose(row,ms)
end
local function amount(s)
 local ms=tonumber(s.amount)
 if not ms or ms~=ms or math.abs(ms)>3600000 then return end
 return ms
end

-- 主界面只使用外部传入的样式令牌与 button 组件。窄栏按可用宽度分栏，保持中文可读。
function F.panel(p,I,c,btn,same,msg,text,pal)
 local s=session(p)
 local function unit(n) return math.floor((I.GetContentRegionAvail(c)-(n-1)*I.GetTextLineHeight(c)*.55)/n) end
 local function notify(ok,why) if why then msg(why) end end
 local half=unit(2)
 if btn('微调##sync',not s.batch and 'tab' or 'offtab',half) then s.batch=false end
 same();if btn('批量对齐##sync',s.batch and 'tab' or 'offtab',half) then s.batch=true end
 if F.play and btn('停止试听##sync',false,-1) then F.close() end
 if s.last and btn('保存上次对齐记录##sync',false,-1) then notify(F.save(s.last)) end
 if not s.batch then
  local row,entry=pick(p)
  if not row then I.TextWrapped(c,entry);return end
  I.TextWrapped(c,('源 %.4f s   ·   %+.2f ms'):format(row.from,(row.from-entry.a)*1000/row.rate))
  local third=unit(3)
  for i,n in ipairs({1,10,100}) do
   if i~=1 then same()end
   if btn(n..' ms##sync',F.step==n,third)then F.step=n end
  end
  local function act(label,n)
   if btn(label..'##sync',false,half)then notify(F.adjust(p,n)) end
  end
  act('声音提前',F.step);same();act('声音延后',-F.step)
  act('A 初始','a');same();act('B 调整','b')
  if btn('工程试听 3s##sync',false,half) then notify(F.preview(p)) end
  same();if btn('重设基准##sync',false,half) then entry.a=row.from;entry.b=row.from end
  I.TextWrapped(c,'保留各片段的 A/B。微调立即生效，可撤销。')
  return
 end
 if btn('仅选中##sync',s.scope=='selected',half) then s.scope='selected';s.plan=nil end
 same();if btn('全部同源##sync',s.scope=='source',half) then s.scope='source';s.plan=nil end
 I.SetNextItemWidth(c,-1)
 local _,input=I.InputTextWithHint(c,'##sync-offset','毫秒 · 正数提前，负数延后',s.amount)
 s.amount=input
 local ms=amount(s)
 I.TextWrapped(c,'毫秒 · 正数提前，负数延后。先在副本核对。')
 if btn('生成清单##sync',false,half) then
  if not ms then msg('请输入 ±3600000 以内的毫秒数')
  else
   local plan=S.plan(p,ms,s.scope,10000)
   s.plan=nil;s.index=1;s.wave=nil
   if plan.error or plan.truncated then msg(plan.error or '超过一万条，请缩小范围') else s.plan=plan end
  end
 end
 same()
 if btn('清空方案##sync',false,half) then s.plan=nil;s.wave=nil end
 local plan=s.plan
 if not plan or #plan.rows==0 then return end
 local n=#plan.rows
 I.TextWrapped(c,('快照 %d 项 · 初始 %+.2f ms\n%d 项待改 · 未应用前不改工程'):format(n,plan.ms,S.count(plan)))
 if btn('上一项##sync',false,half) then s.index=(s.index-2)%n+1 end
 same();if btn('下一项##sync',false,half) then s.index=s.index%n+1 end
 local row=plan.rows[s.index]
 local label=row.source:match('[^/\\]+$') or '无来源'
 I.TextWrapped(c,('%d / %d · 轨 %d · %.3f s\n%s'):format(s.index,n,row.track,row.time,label))
 if row.reason then
  I.TextWrapped(c,'跳过 · '..row.reason)
 else
  if row.search then advance(p,row) end
  if row.search then
   I.TextWrapped(c,('已检查 %d 项 · 仅当前行，播放时暂停'):format(row.search.cursor or 0))
   if btn('取消目录检查##sync',false,-1) then row.search=nil end
   return
  end
  if btn('仅改本项##sync',false,-1) then
   if ms then change(row,ms) else msg('请输入有效毫秒数') end
  end
  if btn('三点检测##sync',false,half) then row.detectError=reference(p,row) end
  same();if btn('查参考目录##sync',false,half) then row.detectError=reference(p,row,true) end
  if row.search then return end
  if row.detectError then I.TextWrapped(c,row.detectError) end
  local e=row.evidence
  if e then
   if e.file then I.TextWrapped(c,'参照 · '..e.file) end
   I.TextWrapped(c,('%s · 最低相关 %.2f\n头 %+.0f   中 %+.0f   尾 %+.0f ms'):format(e.kind,e.score,table.unpack(e.points)))
   if e.ms and btn('仅采用本项建议##sync',false,-1) then change(row,e.ms);row.excluded=false end
  end
  if row.skip then
   I.TextWrapped(c,'跳过 · '..row.skip)
  else
   I.TextWrapped(c,('%.4f → %.4f 源秒 · %+.2f ms'):format(row.from,row.to,row.ms))
   draw(p,s,row,I,c,pal)
   if btn('A 原速##sync',false,half) then notify(monitor(p,row,'A')) end
   same();if btn('B 原速##sync',false,half) then notify(monitor(p,row,'B')) end
   if btn('当前混音##sync',false,half) then notify(monitor(p,row)) end
   same()
   if btn(row.excluded and '已排除##sync' or '已纳入##sync',not row.excluded,half) then row.excluded=not row.excluded end
   I.TextWrapped(c,'灰线 A · 红线 B。A/B 为原速干声，混音播放当前工程。')
  end
 end
 local count=S.count(plan)
 if count>0 and btn(('确认应用 %d 项##sync'):format(count),'go',-1) then
  if F.play or R.GetPlayStateEx(p)~=0 then msg('请先停止试听或播放')
  elseif R.MB(('将写入清单中 %d 个片段的源偏移，另有 %d 项不变。\n只应用已预览的数值，可一次撤销。确定继续？'):format(count,n-count),'安格尔 · 核对对齐方案',4)==6 then
   notify(commit(p,plan))
  end
 end
end
return F
