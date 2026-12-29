-- 安格尔电子工作台 · 编曲与细化。主界面与 MCP 通过同一份只读规划器建立预览。
-- 入口 EArrange(M)。read/plan 不写工程，apply 仅在停播时落一个撤销块。
-- tick / shutdown 只收回本模块人工触发的上下文试听，不发全局播放指令。
local M=...
local R=reaper
local A={}
local abs, min, max=math.abs,math.min,math.max
local EPS=1e-6
local audition
local function must(ok,msg) if not ok then error(msg,0) end return ok end
local function integer(x,lo,hi)
  return type(x)=='number' and x%1==0 and x>=lo and x<=hi
end
local function active(p)
  return p and R.EnumProjects(-1,'')==p
end
local function time(p,q) return R.TimeMap2_QNToTime(p,q) end
local function qn(p,t) return R.TimeMap2_timeToQN(p,t) end
local function bar(p,t)
  -- 在边界附近只向右补一个微小容差，防止 15.99999999 误归入上一小节。
  local _,n=R.TimeMap2_timeToBeats(p,t+EPS*.1)
  return n
end
local function at(p,n) return (R.TimeMap_GetMeasureInfo(p,max(0,n))) end
local function display(t) return ('%02d:%05.2f'):format(math.floor(t/60),t%60) end
local media=assert(loadfile(M.dir..'EArrangeMedia.lua'))(M,must,bar,at)
local drafts=assert(loadfile(M.dir..'EArrangeDraft.lua'))(M)
-- 单模块测试可直接加载，共享工作台则复用同一个按修订缓存的曲尾服务。
-- 只读适配器没有时长接口时不猜测曲尾，由调用者用实际区域作下界。
local span=M.span
function A.span(p)
  if not span and R.GetProjectLength then span=assert(loadfile(M.dir..'Span23.lua'))(M) end
  if span then return span.get(p) end
  return {host_end=0,song_end=0,rehearsals=0,active=0}
end
-- 强度是创作者的意图，不是响度计读数。模板只组织结构和声部，不创作 MIDI 或下载素材。
local templates={
  dance={{'引子',8,20},{'主段',16,48},{'蓄力',8,68},{'落点 A',16,91},
    {'间奏',16,33},{'再蓄力',8,78},{'落点 B',16,100,4},{'尾声',8,18}},
  song={{'引子',8,18},{'主歌 A',16,41},{'预副歌 A',8,67},{'副歌 A',16,87},
    {'主歌 B',16,46,2},{'预副歌 B',8,71,3},{'副歌 B',16,94,4},{'桥段',8,38},
    {'末段副歌',16,100,4},{'尾声',8,16}},
  short={{'动机',8,32},{'发展',8,60},{'释放',8,95},{'收束',8,30}}
}
A.templates={}
for key,list in pairs(templates) do
  A.templates[key]={}
  for i,s in ipairs(list) do
    A.templates[key][i]={name=s[1],bars=s[2],energy=s[3],variation_of=s[4]}
  end
end
local function markerId(p,i)
  -- 区域号可以被用户重排，绝不能用它长期关联变奏。7.86 优先取区域对象的 GUID。
  local ok,g
  if R.GetRegionOrMarker and R.GetSetRegionOrMarkerInfo_String then
    local obj=R.GetRegionOrMarker(p,i,'')
    if obj then ok,g=R.GetSetRegionOrMarkerInfo_String(p,obj,'GUID','',false) end
  end
  if (not ok or not g or g=='') and R.GetSetProjectInfo_String then
    ok,g=R.GetSetProjectInfo_String(p,'MARKER_GUID:'..i,'',false)
  end
  return ok and g and g~='' and g or nil
end
local function metadata(p,g,data)
  if not g then return '' end
  -- P_EXT 跟随工程及宿主的轨道状态撤销。只在主轨写每区域一条小记录，不污染原生名称或自定义颜色。
  local key='P_EXT:AngelArrange1_'..g:gsub('[^%x]','')
  local tr=R.GetMasterTrack(p)
  if data~=nil then must(R.GetSetMediaTrackInfo_String(tr,key,data,true),'无法写入段落属性') end
  local ok,raw=R.GetSetMediaTrackInfo_String(tr,key,'',false)
  raw=ok and raw or ''
  if data~=nil then must(raw==data,'段落属性回读异常') end
  return raw
end
local function scan(p)
  local all,ids,guids={},{},{}
  for i=0,R.CountProjectMarkers(p)-1 do
    local ok,isRegion,t,e,name,id=R.EnumProjectMarkers3(p,i)
    if ok and ok~=0 and isRegion then
      local g=markerId(p,i)
      local energy,parent=metadata(p,g):match('^(%d+)|(.*)$')
      local a={nativeIndex=i,start=t,finish=e,name=name or '',id=id,g=g,energy=tonumber(energy),parent=parent~='' and parent or nil}
      if ids[id] then ids[id].duplicate=true;a.duplicate=true end
      ids[id]=a;all[#all+1]=a
      if g then guids[g]=a end
    end
  end
  table.sort(all,function(a,b)return a.start<b.start or a.start==b.start and a.id<b.id end)
  for _,a in ipairs(all) do
    if a.parent then
      local source=guids[a.parent]
      if source then a.source=source.id else a.missing_source=true end
    end
  end
  return all,ids,guids
end
local function expose(a)
  -- 不将宿主句柄和原生 GUID 交给客户端。源段已删除时要明确标记，不跟随复用的编号。
  return {id=a.id,name=a.name,start=a.start,finish=a.finish,energy=a.energy,source=a.source,
    duplicate=a.duplicate,missing_source=a.missing_source}
end
local function tracks(p)
  local result={}
  for i=0,min(32,R.CountSelectedTracks(p))-1 do
    local tr=R.GetSelectedTrack(p,i)
    local _,name=R.GetTrackName(tr)
    result[#result+1]={index=R.GetMediaTrackInfo_Value(tr,'IP_TRACKNUMBER'),name=name or ''}
  end
  return result
end
-- 原生区域选中优先；未选区域时使用时间选区完整包住的段落，绝不自动补齐相交的半段。
-- B_UISEL 可能不增加工程修订，仅读取快照、点击导入及确认时查询，不能缓存到每帧的编曲视图。
function A.timeline(p,rows,all)
  if all then return rows,'整曲' end
  local a,b=R.GetSet_LoopTimeRange2(p,false,false,0,0,false)
  local native,inside={},{}
  for _,x in ipairs(rows) do
    if R.GetRegionOrMarker and R.GetRegionOrMarkerInfo_Value then
      local obj=R.GetRegionOrMarker(p,x.nativeIndex,'')
      if obj and R.GetRegionOrMarkerInfo_Value(p,obj,'B_UISEL')==1 then native[#native+1]=x end
    end
    if b>a+EPS and x.start>=a-EPS and x.finish<=b+EPS then inside[#inside+1]=x end
  end
  if #native>0 then return native,'已选区域' end
  return inside,'时间选区'
end
-- MCP 默认只返回前 128 段，UI 使用完整列表，实际应用始终检查未显示区域。
function A.read(p)
  if not active(p) then return {error='工程已切换'} end
  local rows,_,guids=scan(p)
  local a,b=R.GetSet_LoopTimeRange2(p,false,false,0,0,false)
  local out={regions={},total=#rows,truncated=#rows>128,cursor=R.GetCursorPositionEx(p),
    selection_start=a,selection_end=b,selected_tracks=tracks(p),selected_count=R.CountSelectedTracks(p),
    templates=A.templates}
  local length=A.span(p)
  out.song_end,out.host_end=length.song_end,length.host_end
  out.rehearsals,out.active_rehearsals=length.rehearsals,length.active
  -- 只报告本地试听状态，不把启动、跳段或停止动作暴露给远程客户端。
  local status=A.status()
  out.auditioning=status~=nil
  out.audition_section=status and status.section or 0
  out.plans,out.plan_diff=drafts.describe(p,guids)
  local selected,source=A.timeline(p,rows)
  out.selected_regions={};out.selection_source=source
  for _,x in ipairs(selected) do
    if x.g and not x.duplicate and x.finish>x.start then
      out.selected_regions[#out.selected_regions+1]=x.id
      if #out.selected_regions==32 then break end
    end
  end
  for i=1,min(128,#rows) do out.regions[i]=expose(rows[i]) end
  return out
end
local function signature(t)
  -- 非安全用途的一致性指纹。只用于预览失效检测；宿主的事务权限仍由调用层判定。
  local n=2166136261
  for _,s in ipairs(t) do
    s=tostring(s)
    for i=1,#s do n=((n~s:byte(i))*16777619)&0xffffffff end
    n=((n~255)*16777619)&0xffffffff
  end
  return ('%08x'):format(n)
end
local function plan(p,op,args)
  must(active(p),'当前工程已切换')
  must(R.GetPlayStateEx(p)==0 and not A.busy(),'请先停止播放、录音或段落试听')
  must(type(args)=='table','缺少编曲参数')
  local all,ids,guids=scan(p)
  local cursor=R.GetCursorPositionEx(p)
  local a,b=R.GetSet_LoopTimeRange2(p,false,false,0,0,false)
  local job={p=p,regions={},clones={},stamp={op,R.GetProjectStateChangeCount(p),cursor,a,b}}
  local function stamp(...) for _,v in ipairs({...}) do job.stamp[#job.stamp+1]=v end end
  local function find(id)
    local row=integer(id,0,2147483647) and ids[id]
    must(row and not row.duplicate and row.finish>row.start,'区域不存在、编号重复或范围异常，请刷新')
    must(row.g,'请使用支持区域身份的 REAPER')
    stamp(row.g,row.start,row.finish,row.name)
    return row
  end
  local function newRegion(label,start,finish,energy,source)
    must(type(label)=='string' and label:match('%S') and not label:find('%c') and
      (utf8.len(label) or 500)<=80,'请输入 1 至 80 个有效字符作为名称')
    must(finish>start+EPS and start>=0,'请先框选有效的时间范围')
    must(integer(energy,0,100),'能量需为 0 到 100 的整数')
    for _,row in ipairs(all) do
      if op=='arrange_region' then
        must(abs(start-row.start)>EPS or abs(finish-row.finish)>EPS,'此选区已有区域，请选择它并编辑')
      else
        must(row.start>=finish-EPS or row.finish<=start+EPS,'目标与区域 '..row.id..' 重叠，请将光标放到空白处')
      end
    end
    job.regions[#job.regions+1]={name=label,start=start,finish=finish,energy=energy,parent=source}
    stamp(label,start,finish,energy,source or '-')
  end
  if op=='arrange_region' then
    local parent=args.source and args.source~=0 and find(args.source) or nil
    newRegion(args.name,a,b,args.energy or 50,parent and parent.g)
    job.summary=('建立「%s」 · %s–%s · 强度 %d'):format(args.name,display(a),display(b),args.energy or 50)
    if parent then job.summary=job.summary..' · 变奏自 R'..parent.id end
  elseif op=='arrange_tag' then
    local target=find(args.region)
    must(integer(args.energy,0,100),'强度需为 0 到 100 的整数')
    local g=target.parent
    if args.source~=nil then
      local parent=args.source~=0 and find(args.source) or nil
      g=parent and parent.g
      local visited={[target.g]=true}
      while parent do
        must(not visited[parent.g],'主题与变奏不能环形引用')
        visited[parent.g]=true
        parent=guids[parent.parent]
      end
    end
    must(target.energy~=args.energy or target.parent~=g,'段落标注未改变')
    stamp(args.energy,g or '-')
    job.tag={g=target.g,energy=args.energy,parent=g}
    job.summary=('标注 R%d「%s」 · 强度 %d · %s'):format(target.id,target.name,args.energy,
      g and guids[g] and ('变奏自 R'..guids[g].id) or g and '源段已失效' or '独立段落')
  elseif op=='arrange_copy' or op=='arrange_template' then
    local copy=op=='arrange_copy'
    local preset=copy and args.order or A.templates[args.preset or 'dance']
    if copy then preset=args.order end
    must(type(preset)=='table' and #preset>0 and #preset<=32,'缺少模板或段落序列，应在 1 至 32 段之间')
    must(args.fill==nil or type(args.fill)=='boolean','填充开关无效')
    must(not args.layers or args.fill and type(args.layers)=='table' and #args.layers==#preset,'声部分配应与段落数相同')
    local n=R.CountSelectedTracks(p)
    -- 两个入口共享结构描述。0 表示继承原长；替换按段序、选轨序解析，随预览一起绑定 GUID。
    must(args.lengths==nil or (type(args.lengths)=='table' and #args.lengths==#preset),
      '小节长度表与段数不一致')
    must(args.automation==nil or args.automation=='keep' or (args.fill and args.automation=='volume'),
      '音量跟随要求开启声部填充')
    job.follow=args.automation=='volume'
    stamp(job.follow)
    local swaps={}
    if args.swaps~=nil then
      must(args.fill and type(args.swaps)=='table' and #args.swaps>=1 and #args.swaps<=64,
        '每次可替换 1 至 64 格，须开启声部填充')
      for _,code in ipairs(args.swaps) do
        must(type(code)=='string' and #code<=16,'声部替换编码无效')
        local i,j,id=code:match('^([1-9]%d?):([1-9]%d?):(%d+)$')
        i,j,id=tonumber(i),tonumber(j),tonumber(id)
        must(integer(i,1,#preset) and integer(j,1,n),'替换序号超出段落或所选声部')
        swaps[i]=swaps[i] or {}
        must(not swaps[i][j],'不能重复替换同一格')
        stamp(i,j,id)
        swaps[i][j]=find(id)
      end
    end
    if args.fill then
      must(n>=1 and n<=32,'填充请先选择 1 至 32 条声部轨道')
      if not copy then must(b>a+EPS,'请先在时间线上框选要发展的乐段') end
      for i=0,n-1 do stamp(R.GetTrackGUID(R.GetSelectedTrack(p,i))) end
    end
    -- 模板按工程真实小节生成，光标处于源 Loop 内时自动从其后一个空白小节开始。
    -- 重排按原段落的 QN 长度，允许有意的弱起；不能把源区附近的拍号硬套到全曲。
    local start=cursor
    if not copy then
      if args.fill and cursor>=a-EPS and cursor<b-EPS then start=b end
      local m=bar(p,start)
      if at(p,m)<start-EPS then m=m+1 end
      start=at(p,m)
    end
    local t=start
    local totalBars=0
    for i,entry in ipairs(preset) do
      local src=copy and find(entry) or nil
      local ending
      local length=args.lengths and args.lengths[i]
      if args.lengths==nil then length=0 end
      must(integer(length,0,128),'每段可设 1 至 128 小节，0 表示沿用原长')
      stamp(length)
      if copy then
        if length>0 then
          must(abs(t-at(p,bar(p,t)))<EPS,'自定义长度需从整小节线开始')
          ending=at(p,bar(p,t)+length)
        else ending=time(p,qn(p,t)+qn(p,src.finish)-qn(p,src.start)) end
        newRegion(src.name~='' and src.name or '段落 '..src.id,t,ending,src.energy or 50,src.g)
      else
        totalBars=totalBars+(length==0 and entry.bars or length)
        ending=at(p,bar(p,start)+totalBars)
        newRegion(entry.name,t,ending,entry.energy,entry.variation_of)
      end
      if args.fill then
        local mask=args.layers and args.layers[i] or string.rep('1',n)
        must(type(mask)=='string' and #mask==n and not mask:find('[^01]'),'第 '..i..' 段的声部与当前选轨不符')
        stamp(mask)
        media.fill(job,src and src.start or a,src and src.finish or b,t,ending,mask,length>0,swaps[i])
      end
      t=ending
    end
    if args.fill then must(#job.clones>0,'未找到可填充的片段，请检查时间选区、轨道及声部开关') end
    job.summary=('%s · %d 段%s · %s–%s · %s'):format(copy and '重排副本' or '新建结构',#preset,
      copy and '' or (' / '..totalBars..' 小节'),display(start),display(t),
      args.fill and ('原轨空白处 '..#job.clones..' 个独立副本') or '只建区域')
    if args.swaps then job.summary=job.summary..' · 替换 '..#args.swaps..' 格' end
    if job.trimmed then job.summary=job.summary..' · 缩短副本 '..job.trimmed..' 个' end
    if job.follow then
      must(job.points and job.points>0,'未找到可跟随的音量变化，请改为沿用目标自动化')
      job.summary=job.summary..' · 音量包络新增 '..job.points..' 点'
    end
  elseif op=='arrange_transition' then
    local target=find(args.region)
    must(integer(args.bars,1,8),'过渡长度为 1 至 8 小节')
    stamp(args.kind or '-',args.bars)
    media.transition(job,target,args.kind,args.bars)
  else error('编曲动作不存在',0) end
  stamp(job.summary)
  -- 公共对象不能泄漏媒体块、原始文件名或宿主指针；应用时从当前工程再规划一次。
  local public={summary=job.summary,signature=signature(job.stamp),sections={},copies=#job.clones}
  for i,row in ipairs(job.regions) do public.sections[i]=expose(row) end
  return public,job
end
function A.plan(p,op,args)
  local ok,public=pcall(plan,p,op,args)
  if ok then return public end
  return nil,tostring(public)
end
local function write(job,rollback)
  local p=job.p
  local function tag(g,energy,parent)
    local old=metadata(p,g)
    rollback[#rollback+1]=function() metadata(p,g,old) end
    metadata(p,g,energy..'|'..(parent or ''))
  end
  if job.tag then tag(job.tag.g,job.tag.energy,job.tag.parent) end
  for i,row in ipairs(job.regions) do
    -- 使用宿主分配的原生编号。每次创建后重查时间排序的索引，不能假设新段永远排在末尾。
    local id=R.AddProjectMarker2(p,true,row.start,row.finish,row.name,-1,0)
    must(id and id>=0,'新建区域失败')
    rollback[#rollback+1]=function()must(R.DeleteProjectMarker(p,id,true),'移除新区域失败')end
    local found
    for idx=0,R.CountProjectMarkers(p)-1 do
      local ok,isRegion,t,e,name,rid=R.EnumProjectMarkers3(p,idx)
      if ok and isRegion and rid==id and abs(row.start-t)<EPS and abs(row.finish-e)<EPS and row.name==name then
        found=markerId(p,idx);break
      end
    end
    row.g=must(found,'区域名称、边界或身份回读失败')
    local parent=row.parent
    if type(parent)=='number' then parent=must(job.regions[parent].g,'主题区域缺失') end
    tag(row.g,row.energy,parent)
  end
  media.write(job,rollback)
end
function A.apply(p,op,args,expected)
  local ok,public,job=pcall(plan,p,op,args)
  if not ok then return false,tostring(public) end
  if expected and expected~=public.signature then return false,'工程、目标或选区已变化，请刷新预览' end
  local rollback,failed={},0
  R.Undo_BeginBlock2(p)
  R.PreventUIRefresh(1)
  local done,err=pcall(write,job,rollback)
  if not done then
    -- 绝不调用全局 Undo，空操作或低内存时可能误撤用户上一笔。逆序只回收本轮产生的数据。
    for i=#rollback,1,-1 do if not pcall(rollback[i]) then failed=failed+1 end end
  end
  R.PreventUIRefresh(-1)
  R.Undo_EndBlock2(p,done and '安格尔 · '..public.summary or '安格尔 · 编曲操作未完成',-1)
  R.UpdateArrange()
  if not done then
    return false,tostring(err)..(failed>0 and ' · 有回退失败，请核对撤销记录' or ' · 已回退本次改动')
  end
  return true,public.summary
end
-- 首次人工触发时才加载走带控制。保留旧的单段与双段入口以兼容已有面板及脚本。
local function start(p,kind,args)
  audition=audition or assert(loadfile(M.dir..'EArrangeListen.lua'))(scan,bar,at,display)
  return audition.start(p,kind,args)
end
function A.listen(p,id,bars,edge)
  return start(p,'single',{id=id,bars=bars or 0,edge=edge})
end
function A.join(p,id,nextId)
  return start(p,'pair',{a=id,b=nextId})
end
-- 参数为本地重排草案和包含首尾的段位范围。只在调用当下读取，切换方案不影响正在播放的清单。
function A.trial(p,d,first,last,mode)
  if d.p~=p or (mode~='range' and mode~='skip' and mode~='join') then return false,'请重新选择试听方案' end
  return start(p,mode,{queue=d.queue,masks=d.masks,first=first,last=last,skip=mode=='skip' and d.section})
end
function A.status() if audition then return audition.status() end end
function A.tick(p) if audition then audition.tick(p) end end
function A.shutdown() if audition then audition.shutdown() end end
A.auditioning=function() return audition~=nil and audition.busy() end
A.busy=A.auditioning
-- MCP 只读查询不需要创建绘图闭包。视图和草稿对象仍由所在工作台管理。
local draw,forget
function A.draw(...)
  if not draw then
    local timeline=assert(loadfile(M.dir..'EArrangeTimeline.lua'))
    draw,forget=assert(loadfile(M.dir..'EArrangeView.lua'))(A,scan,tracks,bar,at,display,drafts,timeline)
  end
  return draw(...)
end
function A.forget(p)
  if audition then audition.forget(p) end
  if span and span.forget then span.forget(p) end
  if forget then forget(p) end
end
return A
