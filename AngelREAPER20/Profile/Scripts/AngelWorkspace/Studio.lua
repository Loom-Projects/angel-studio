-- 工作台的「制作 / 定位 / 版本 / 草稿 / 诊断」页。启动入口只装载模块，不读取素材或打开声卡。
-- 运行时对象按项目和工作空间重置，预览计划不能从一个工程标签带到另一个标签。
local M,J,V,C,A,W=...
local r=reaper
local T={perf={},began=r.time_precise(),initial=collectgarbage('count'),peak=0}
local u={}
local names={pop='歌词',film='配乐点',video='画面版本',electronic='采样',orchestra='配器',game='事件'}
local function confirm(label)
 return r.MB(label,'安格尔 · 核对操作',4)==6
end
-- 耗时来自主线程回调，缓冲区、混音 CPU 和实际声卡延迟须分别看待。
function T.sample(key,start)
 local ms=(r.time_precise()-start)*1000
 local v=T.perf[key] or {mean=ms,peak=0}
 v.mean=v.mean*.95+ms*.05;v.peak=math.max(v.peak,ms);T.perf[key]=v
 -- 低频抽样 Lua 堆，避免为诊断主动触发 GC，改变音频回调时序。
 if key=='整帧' and start>=(T.nextHeap or 0) then
  T.nextHeap=start+1;T.peak=math.max(T.peak,collectgarbage('count'))
 end
end
-- 每次设备验收独立成表，便于跨缓冲档、跨版本对照。明确区分报告的延迟与人工监听结论。
-- 表格字段单行化，避免用户备注中的回车或制表符把下一列错位。
function T.report(p,id,note)
 local function device(k)return select(2,r.GetAudioDeviceInfo(k)) or '' end
 local a,b=r.GetInputOutputLatency()
 local labels={'时间','宿主','工作空间','驱动','采样率_Hz','缓冲_样本','输入延迟_样本','输出延迟_样本',
  '轨数','片段数','观察秒数','起始Lua_MiB','当前Lua_MiB','峰值Lua_MiB','人工监听结果'}
 local heap=collectgarbage('count')
 local values={os.date('%Y-%m-%d %H:%M:%S'),r.GetAppVersion(),id,device('MODE'),device('SRATE'),device('BSIZE'),
  a or '',b or '',r.CountTracks(p),r.CountMediaItems(p),math.floor(r.time_precise()-T.began),
  T.initial/1024,heap/1024,math.max(T.peak,heap)/1024,note and note:find('%S') and note or '未登记'}
 for _,k in ipairs({'整帧','服务','制作页','主侧栏'})do
  local v=T.perf[k]
  labels[#labels+1]=k..'_平滑均值ms';labels[#labels+1]=k..'_峰值ms'
  values[#values+1]=v and v.mean or '';values[#values+1]=v and v.peak or ''
 end
 for i,v in ipairs(values)do
  local field=tostring(v):gsub('[\r\n\t]',' ')
  if type(v)=='string' and field:match('^%s*[=+@%-]') then field="'"..field end
  values[i]=field
 end
 return J.unique(M.data..'Logs/','.tsv','\239\187\191'..table.concat(labels,'\t')..'\r\n'..table.concat(values,'\t')..'\r\n')
end
function T.tick(msg)
 local why=A.tick()
 if why then msg(why) end
end
function T.close() A.close() end
function T.reset(p,id)
 -- 切换工程不应为了清理而启动从未用过的音频分析器。
 if not M.modules or M.modules.peek('signal') then A.close();A.data=nil end
 u={p=p,id=id,term='',entry='',delta='1.0',tail='0.25',event='Event',bpm='',page=1}
end
-- 用主窗口的可用宽度生成紧凑按钮，文字在窄栏按测量宽度省略，悬停显示全称。
function T.panel(page,p,I,c,skin,same,msg,text,pal,U,flush)
 local id=W.id or ''
 if u.p~=p or u.id~=id then T.reset(p,id) end
 local btn=skin.btn
 local function say(ok,s) msg(s or (ok and '已完成，请保存工程' or '未能完成')) end
 local function field(key,hint)
  local changed,value=skin.input('studio'..key,hint,u[key])
  if changed then u[key]=value end
 end
 local function info(s) I.TextWrapped(c,tostring(s)) end
 local function head(s) I.Separator(c);text(s,pal.gold) end
 local function pair(a,b,fn,gn)
  local w=skin.unit(2)
  if btn(a,false,w) then fn() end;same()
  if btn(b,false,w) then gn() end
 end
 local function rows(label,arr,draw)
  -- 大工程按页绘制，防止几千条标记或字幕每帧生成控件。
  local k='page'..label
  local last=math.max(1,math.ceil(#arr/12))
  u[k]=math.max(1,math.min(u[k] or 1,last))
  if last>1 then
   pair('上一页##'..k,'下一页##'..k,function()u[k]=math.max(1,u[k]-1)end,function()u[k]=math.min(last,u[k]+1)end)
   text(('%d / %d   ·   %d 项'):format(u[k],last,#arr),pal.muted)
  end
  for i=(u[k]-1)*12+1,math.min(#arr,u[k]*12)do draw(arr[i],i) end
 end
 local function fmt(t)return r.format_timestr_pos(t,'',(id=='film' or id=='video') and 5 or 0)end
 local function notes()
  head('按时间定位')
  -- 定位点有节拍和媒体绑定，继续保存在原字段。电子页统一检索，避免为了查看再复制一份。
  if id=='electronic' and M.electronic and M.electronic.records then
   u.journal=u.journal or {}
   local ui={I=I,c=c,skin=skin,pal=pal,same=same,btn=btn,text=text,msg=msg,flush=flush}
   skin.bind(ui)
   -- 从侧栏进入时以当前所选轨为默认定位；无唯一选轨时以灵感起笔，不强迫用户先建轨。
   M.electronic.quick(ui,p,r.CountSelectedTracks(p)==1 and 'cue' or 'idea')
   M.electronic.records(ui,p,u.journal,'all')
   return
  end
  field('entry','记录文字，可关联当前轨与片段')
  local function add(kind)
   local ok,s=J.add(p,id,kind,u.entry)
   if ok then u.entry='' end
   say(ok,s)
  end
  pair('记'..(names[id] or '位置'),'加待办',function()add(names[id] or '位置')end,function()add('待办')end)
  field('term','搜索类别和内容')
  local _,filter=I.Checkbox(c,'只显示未完成待办',u.todo or false);u.todo=filter
  local stamp=r.GetProjectStateChangeCount(p)
  if u.stamp~=stamp then u.cues=J.list(p);u.stamp=stamp end
  local list={}
  for _,q in ipairs(u.cues) do
   if (not filter or q.kind=='待办' and not q.done) and (q.title..q.kind):lower():find(u.term:lower(),1,true) then list[#list+1]=q end
  end
  if #list==0 then info('没有匹配记录。音乐记录跟随节拍，配乐点保留绝对时间。') end
  rows('cue',list,function(q)
   local label=fmt(q.time)..'   '..(q.done and '已完成' or q.kind)..'  '..q.title
   if btn(label..'##cue'..q.id,u.selected==q.id,-1,29,nil,label) and flush() then
    u.selected=q.id;local ok,s=J.jump(p,q);if not ok then msg(s) end
   end
   if u.selected==q.id then
    info(q.title)
    pair(q.done and '恢复待办' or '完成','移除记录',function()say(J.toggle(p,q))end,
     function()if confirm('移除此定位点？原有片段保留。')then say(J.remove(p,q))end end)
   end
  end)
 end
 local function signal()
  head('素材检测')
  if btn(A.job and '取消分析' or '分析选中片段',false,-1) then
   if A.job then A.close() else say(A.start(p)) end
  end
  if A.job then text(('读取 %d / %d 窗'):format(A.job.pos,A.job.total),pal.muted) end
  local a=A.data
  if not a then info('选择普通音频，停止走带后分析前 60 秒。');return end
  info(('峰值 %.1f dBFS   RMS %.1f dBFS\n瞬态 %d   估计速度 %s'):format(a.db,a.rms,#a.cuts,a.bpm and a.bpm..' BPM' or '待核'))
  if u.analyzed~=a then u.bpm=a.bpm and tostring(a.bpm) or '';u.analyzed=a end
  info('16 kHz 取样，只用于片段比较。请另核最终响度。')
  if id~='electronic' and id~='game' then return end
  field('bpm','核对源速度 BPM')
  pair('按瞬态分割','匹配速度',function()
   if confirm('按 '..#a.cuts..' 处瞬态分割所选片段？')then say(A.apply(p,true))end
  end,function()
   if confirm('按片段起点的工程速度改变播放速率和片段长度？')then say(A.apply(p,false,tonumber(u.bpm)))end
  end)
  rows('hit',a.cuts,function(t,i)
   if btn('瞬态 '..i..'   '..fmt(a.origin+t),false,-1) and J.active(p) then r.SetEditCurPos2(p,a.origin+t,true,false) end
  end)
 end
 local function conform()
  head('画面与时间码')
  if btn('记录当前版本首尾',false,-1)then say(M.tools.picture(p,id)) end
  head('改剪预览')
  info('光标为切点。插入画面填正秒数，删除填负数。只调整标记、区域和配乐点。')
  field('delta','改剪秒数')
  if btn('列出受影响位置',false,-1) then
   local x,s=C.plan(p,r.GetCursorPositionEx(p),tonumber(u.delta));u.move=x
   if not x then msg(s)end
  end
  local x=u.move
  if not x then return end
  info(('切点 %s   %+.3f 秒   %d 项'):format(fmt(x.cut),x.delta,#x.rows))
  rows('move',x.rows,function(a,i)
   local label=fmt(a.t)..' → '..(a.reason or fmt(a.new))..'  '..a.name
   if a.reason then info(label) else
    local _,v=I.Checkbox(c,'##shift'..i,a.pick);a.pick=v;same();info(label)
   end
  end)
  if btn('移动勾选项','go',-1) and confirm('只移动勾选的位置。画面和媒体片段保持原位。继续？')then
   say(C.apply(x));u.move=nil
  end
 end
 local function delivery()
  head('区域与交付')
  if id=='game' then
   field('event','事件名称');field('tail','尾音秒数')
   if btn('按所选片段生成编号区域',false,-1) then say(C.variants(p,u.event,tonumber(u.tail)));u.delivery=nil end
  end
  pair('检查区域','区域矩阵',function()u.delivery=C.deliver(p)end,function()r.Main_OnCommand(41888,0)end)
  local d=u.delivery
  if not d then return end
  if #d.rows==0 then info('暂无区域。可在手记页用选区创建。');return end
  if d.rev~=r.GetProjectStateChangeCount(p) then info('工程已变化，请重新检查。');return end
  pair('核对 WAV','导出清单',function()
   if not r.JS_Dialog_BrowseForFolder then msg('需要 JS 扩展');return end
   local ok,dir=r.JS_Dialog_BrowseForFolder('选择渲染输出目录','')
   if ok==1 and dir and dir~='' then C.checkFiles(d,dir)end
  end,function()
   local ok,s=C.export(d);if ok then I.SetClipboardText(c,s);msg('交付清单路径已复制') else msg(s) end
  end)
  rows('deliver',d.rows,function(a)
   if btn(a.file..'   '..fmt(a.t)..'##region'..a.id,false,-1) and J.active(p)then
    r.SetEditCurPos2(p,a.t,true,false)
   end
   if #a.warnings>0 then info(table.concat(a.warnings,' / ')) end
   if a.result then text(a.result,pal.muted) end
  end)
  info('核对文件名和 WAV 文件头。请试听尾音并在目标引擎复查。')
 end
 local function versions()
  -- 旧版 Versions 在装配时给 Journal 注册列表函数。先明确激活，否则首开版本页还没有列表。
  if M.modules then
   local v,why=M.modules.get('versions')
   if not v then info(why);return end
  end
  head('本机快照')
  info('整工程备份保留相对媒体路径。轨道快照不含外部音源、采样和其他轨发来的媒体。')
  pair('存轨道快照','备份 RPP',function()say(V.capture(p,r.GetSelectedTrack(p,0)))end,function()say(V.backup(p))end)
  if btn('导出轨道插件与媒体清单',false,-1)then
   local ok,path=V.inventory(p)
   if ok then I.SetClipboardText(c,path);msg('依赖清单路径已复制 · 不含插件内部采样')else msg(path)end
  end
  if u.compareBase then
   info('左侧 · '..u.compareBase.time..' '..u.compareBase.title)
   if btn('返回与当前轨道比较',false,-1) then u.compareBase=nil;u.diff=nil end
  end
  local list=J.versions(p)
  if #list==0 then info('当前路径没有已保存的轨道快照。') end
  rows('revision',list,function(v)
   if btn(v.time..'  '..v.title..'##'..v.id,u.diff and u.diff.row==v,-1)then
    local compare,s=V.compare(p,v,u.compareBase);u.diff=compare;if not compare then msg(s)end
   end
  end)
  local d=u.diff
  if not d then return end
  head('对比 · '..d.row.title)
  info(d.summary)
  if not d.other and btn('用这份快照和另一份比较',false,-1)then u.compareBase=d.row;u.diff=nil;return end
  if #d.params>0 then
   info('插件参数为归一值，左侧 → 右侧')
   for _,row in ipairs(d.params) do info(row) end
  end
  if d.other then
   for _,fx in ipairs(d.diffs) do info((fx.left and '仅左侧' or fx.available and '状态变化' or '仅右侧')..' · '..fx.name) end
   return
  end
  local function restore(which,label)
   if confirm('将恢复 '..label..'。先自动建立本轨快照，完成后可撤销。继续？')then say(V.restore(p,d,which));u.diff=nil end
  end
  pair('恢复整轨','恢复 FX 链',function()restore('track','整条轨道')end,function()restore('chain','完整效果链')end)
  for _,fx in ipairs(d.diffs)do
   if fx.available then
    if btn('恢复 '..fx.name..'##'..fx.id,false,-1) then restore(fx.id,fx.name)end
   else info((fx.left and '当前独有 · ' or '旧版独有 · ')..fx.name) end
  end
 end
 local function drafts()
  head('手记与笔记恢复')
  local change,all=I.Checkbox(c,'包括其他路径和旧稿',u.all or false)
  if not u.drafts or change or btn('刷新本机草稿',false,-1)then
   u.all=all;u.drafts=J.drafts(p,all);u.selectedDraft=nil
  end
  if #u.drafts==0 then info('没有匹配草稿。未命名工程请勾选其他路径。')end
  rows('drafts',u.drafts,function(a,i)
   if btn(a.date..'  '..((a.key or '')~='' and a.key or '笔记')..'##draft'..i,u.selectedDraft==a,-1)then u.selectedDraft=a end
  end)
  local a=u.selectedDraft
  if not a then return end
  info(a.source)
  local tr=a.g and a.g~='' and M.lookup(p,a.g)
  local key=a.key and a.key:match('^page_[%w_]+$')
  local current=tr and M.note(p,tr) or key and M.dec(M.get(p,key)) or ''
  local function show(label,s)text(label,pal.muted);I.InputTextMultiline(c,'##'..label,s,-1,I.GetTextLineHeight(c)*6+12,I.InputTextFlags_ReadOnly())end
  show('现有正文',current);show('本机草稿',a.text)
  if btn('复制草稿内容',false,-1)then I.SetClipboardText(c,a.text)end
  if a.source~='' and M.norm(a.source)==M.norm(J.source(p)) and (tr or key) and btn('载入到编辑框','go',-1) then
   if not flush()then return end
   if tr then
    local d=M.draft(p,tr)
    if d.src=='locked' then msg('缺少 SWS，请先复制文字');return end
    d.text=a.text;d.todo=a.todo;U.d=d;U.lock=d.g;U.sheetOpen=false
   elseif key=='page_'..id then
    U.sheet={p=p,key=key,text=a.text,prev=M.get(p,key)};U.sheetOpen=true
   else msg('请先切换到对应的工作空间');return end
   U.tool=nil;msg('已载入，核对后再提交')
  end
 end
 local function diagnostics()
  head('工作台性能 · 主线程')
  local sr=tonumber(({r.GetAudioDeviceInfo('SRATE')})[2])
  local _,buffer=r.GetAudioDeviceInfo('BSIZE')
  local _,driver=r.GetAudioDeviceInfo('MODE')
  info(('%s   %s Hz   %s 样本'):format(driver or '',sr or '—',buffer or '—'))
  local a,b=r.GetInputOutputLatency()
  if sr and sr>0 and a and b then info(('驱动报告输入 %.1f ms  输出 %.1f ms'):format(a*1000/sr,b*1000/sr))end
  info(('%d 轨   %d 个片段   Lua %.1f MiB'):format(r.CountTracks(p),r.CountMediaItems(p),collectgarbage('count')/1024))
  for _,k in ipairs({'整帧','服务','制作页','主侧栏'})do
   local v=T.perf[k]
   if v then info(('%s   均 %.2f ms   峰 %.2f ms'):format(k,v.mean,v.peak))end
  end
  info(('观察 %d 秒 · Lua 堆峰值 %.1f MiB'):format(math.floor(r.time_precise()-T.began),math.max(T.peak,collectgarbage('count'))/1024))
  -- 复用已有的诊断页，不另加常驻面板。只在用户查看时才汇总已装入的模块。
  if M.modules and M.electronic then
   if btn('模块负载与恢复',u.moduleInfo,-1) then u.moduleInfo=not u.moduleInfo end
   if u.moduleInfo then
    local function describe(stats,retry)
     for _,d in ipairs(stats.modules) do
      if d.failed then
       if btn(d.label..' · 重试##'..d.id,false,-1) then retry(d.id) end
      elseif d.loaded then
       info(('%s · %s · 峰值 %.2f ms'):format(d.label,d.active and '使用中' or '已加载',d.peak_ms))
      else info(d.label..' · 未加载') end
     end
    end
    describe(M.modules.status(),M.modules.retry)
    describe(M.electronic.status(p),M.electronic.retry)
    info('仅记录加载和受管调用。出错详情保存在本机 Logs/modules.log。')
   end
  end
  if btn('重置统计',false,-1)then
   T.perf={};T.began=r.time_precise();T.initial=collectgarbage('count');T.peak=T.initial
  end
  info('实机验证可分别记录 64、128、256、512 样本时的短录、回采和导出表现。')
  field('listening','人工监听结果或异常时间，可留空')
  if btn('导出诊断摘要',false,-1)then
   local file,s=T.report(p,id,u.listening)
   if file then u.listening='';I.SetClipboardText(c,M.data..'Logs/'..file..'.tsv');msg('诊断摘要路径已复制')else msg(s)end
  end
  info('仅统计工作台脚本。请用实际回采核对监听延迟与爆音。')
 end
 if page=='定位' then notes()
 elseif page=='版本' then versions()
 elseif page=='草稿' then drafts()
 elseif page=='诊断' then diagnostics()
 elseif page=='制作' then
  -- 工作流模板按需创建，避免切换工作空间自动改变音频信号。
  if btn('总线与预置',u.bus,-1)then u.bus=not u.bus end
  if u.bus then
   info('选中轨发送至一条新总线。无选中轨时创建本空间的四条总线。新总线默认静音，插件默认旁通。')
   local function build(withFX)
    local label=id=='orchestra' and 'Angel Hall' or 'ReaEQ + ReaComp'
    if confirm('新建'..(withFX and label or '空白')..'总线并保留原路由？') then say(M.tools.bus(p,id,withFX)) end
   end
   pair('空白总线','附带效果',function()build(false)end,function()build(true)end)
  end
  if id=='film' or id=='video' then conform() end
  if id=='game' or id=='video' or id=='film' then delivery() end
  if id=='electronic' or id=='game' or id=='pop' or id=='video' then signal() end
  if id=='pop' then
   head('人声与调声')
   pair('人声效果链','段落列表',function()W.deckShow('fx')end,function()r.Main_OnCommand(40326,0)end)
   info('每句歌词、读音或版本可绑定光标和选中片段。调声参数保留在对应引擎。')
  end
  -- 侧栏制作只提供采样和总线工具，记录统一归入已有的「定位」页。
  if id~='electronic' then notes() end
 end
end
return T
