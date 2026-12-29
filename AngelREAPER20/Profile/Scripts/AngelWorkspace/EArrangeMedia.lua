-- 编曲媒体引擎。只由 EArrange 的规划、提交两阶段调用。
-- 预览保存只读的宿主对象引用和片段数据，当次调用后释放；不会把原始项块交给 MCP。
-- 不依赖剪贴板、区间复制动作或鼠标焦点，不触碰原轨的路由、自动化模式与选区。
-- 默认保留目标自动化。明确勾选跟随后，仅在可验证的同轨空白区复制线性音量包络。
local M,must,bar,at=...
local R=reaper
local B={}
local EPS=1e-6
local min,max,abs=math.min,math.max,math.abs
local function qn(p,t) return R.TimeMap2_timeToQN(p,t) end
local function time(p,q) return R.TimeMap2_QNToTime(p,q) end
local function info(it,k) return R.GetMediaItemInfo_Value(it,k) end
local function stamp(job,x) job.stamp[#job.stamp+1]=x end
local function span(it)
  local a=info(it,'D_POSITION')
  return a,a+info(it,'D_LENGTH')
end
local function cache(job,tr)
  -- 一个预览只扫一遍每个参与的声部，避免四十余次重复段落展开时频繁查询宿主。
  job.tracks=job.tracks or {}
  if job.tracks[tr] then return job.tracks[tr] end
  local data={}
  must(R.GetMediaTrackInfo_Value(tr,'C_LOCK')==0,'请先解除目标轨的锁定')
  must(R.GetMediaTrackInfo_Value(tr,'I_FREEMODE')==0,'固定分层或自由排列轨请先在普通轨道上整理副本')
  local n=R.CountTrackMediaItems(tr)
  must(n<=16000,'单轨片段超过 16000 个，请缩小编排范围')
  for i=0,n-1 do
    local it=R.GetTrackMediaItem(tr,i)
    local a,b=span(it)
    data[#data+1]={it=it,a=a,b=b}
  end
  table.sort(data,function(a,b)return a.a<b.a end)
  job.tracks[tr]=data
  return data
end
local function chunk(job,x)
  if x.raw then return x.raw end
  -- 原 Loop 跨界、锁定、分组或包含第三方 Take FX 时，不劈开、不拆组、不复制不透明插件参数。
  local it=x.it
  must(info(it,'C_LOCK')==0,'片段已锁定')
  must(info(it,'I_GROUPID')==0,'含编组片段，请先准备独立副本')
  must(R.CountTakes(it)==1 and R.GetActiveTake(it),'仅支持单 Take 的 MIDI 或音频片段')
  local take=R.GetActiveTake(it)
  must(R.TakeFX_GetCount(take)==0,'含片段效果器，请先在新副本中渲染')
  local ok,raw=R.GetItemStateChunk(it,'',false)
  must(ok and raw and #raw<3800000 and raw:match('^<ITEM%s') and raw:match('>%s*$'),'片段块不完整或过大')
  -- 外部 MIDI 文件可被多个片段共同写回，不能承诺独立编辑。内置 MIDI 重建池 GUID。
  if R.TakeIsMIDI(take) then
    must(raw:find('<SOURCE MIDI%s') and not raw:match('\n%s*FILE%s'),'外部或引用池 MIDI 请先转成工程内独立片段')
  end
  job.memory=(job.memory or 0)+#raw
  must(job.memory<=24*1024*1024,'源片段合计超过 24 MiB，请分次展开')
  x.raw=raw
  local got,id=R.GetSetMediaItemInfo_String(it,'GUID','',false)
  must(got and id~='','源片段无有效身份')
  x.guid=id
  stamp(job,id);stamp(job,x.a);stamp(job,x.b)
  return raw
end
local function add(job,tr,x,pos)
  local raw=chunk(job,x)
  job.bytes=(job.bytes or 0)+#raw
  must(#job.clones<1536 and job.bytes<64*1024*1024,'副本超过 1536 个或 64 MiB，请分次展开')
  job.clones[#job.clones+1]={x=x,tr=tr,pos=pos,len=x.b-x.a}
end
-- 匹配两段的拍号图与速度图。时间换算只用于定位，不隐式拉伸音频或重解释 MIDI 节奏。
-- 比较两个窗口所有速度标记切点及各子区间中点，可识别线性速度渐变与拍号变化。
local function sameMap(job,from,to,qLen)
  local p=job.p
  local a,b=qn(p,from),qn(p,to)
  local split={0,qLen}
  -- 同一批预览只向宿主取一次速度图。之后按曲线切点二分截取，避免密集变速工程每个循环都全表扫描。
  if not job.tempo then
    job.tempo={}
    for i=0,R.CountTempoTimeSigMarkers(p)-1 do
      local ok,t=R.GetTempoTimeSigMarker(p,i)
      must(ok,'无法读取工程速度图')
      job.tempo[i+1]=qn(p,t)
    end
    table.sort(job.tempo)
  end
  for _,first in ipairs({a,b}) do
    local lo,hi=1,#job.tempo+1
    while lo<hi do
      local mid=(lo+hi)//2
      if job.tempo[mid]<=first+EPS then lo=mid+1 else hi=mid end
    end
    for i=lo,#job.tempo do
      local offset=job.tempo[i]-first
      if offset>=qLen-EPS then break end
      split[#split+1]=offset
    end
  end
  table.sort(split)
  local function check(offset)
    local ta,tb=time(p,a+offset),time(p,b+offset)
    if abs((ta-from)-(tb-to))>EPS then return false end
    if offset<qLen-EPS then
      local _,_,na,_,da=R.TimeMap2_timeToBeats(p,ta+EPS*.1)
      local _,_,nb,_,db=R.TimeMap2_timeToBeats(p,tb+EPS*.1)
      if na~=nb or da~=db then return false end
    end
    return true
  end
  for i,v in ipairs(split) do
    if not check(v) or i>1 and not check((v+split[i-1])/2) then return false end
  end
  return true
end
-- 分层复用同一份包络快照。同一轨的所有段共用回退块，提交前不插入任何点。
-- 没有音量包络的轨道可照常复制媒体；有隐藏曲线或自动化片段时不能暗中改变它们。
local function readVolume(job,tr)
  job.volumes=job.volumes or {}
  if job.volumes[tr]~=nil then return job.volumes[tr] end
  local env=R.GetTrackEnvelopeByChunkName(tr,'<VOLENV2')
  if not env or R.CountEnvelopePoints(env)==0 and R.CountAutomationItems(env)==0 then
    job.volumes[tr]=false;return false
  end
  must(R.GetTrackAutomationMode(tr)<=1 and (not R.GetGlobalAutomationOverride or R.GetGlobalAutomationOverride()<=1),
    '跟随音量时请使用修整或读取模式，关闭全局写入覆盖')
  must(R.CountAutomationItems(env)==0,'音量包络含自动化片段，请沿用目标自动化')
  local ok,raw=R.GetEnvelopeStateChunk(env,'',false)
  must(ok and raw and #raw<3700000 and raw:match('\n%s*ACT%s+1') and raw:match('\n%s*VIS%s+1'),
    '请先显示并启用待跟随的音量包络')
  local x={env=env,old=raw,points={},n=R.CountEnvelopePoints(env),source={}}
  must(x.n<=4096,'单轨音量包络超过 4096 点，请保留目标自动化')
  for i=0,x.n-1 do
    local got,t,v,shape=R.GetEnvelopePoint(env,i)
    must(got and shape==0 and (i==0 or t>x.source[i].time+EPS),'跟随仅支持线性、无重叠节点的音量包络')
    x.source[i+1]={time=t,value=v}
  end
  job.volumes[tr]=x
  return x
end
local function follow(job,tr,a,b,start,finish)
  local x=readVolume(job,tr)
  if not x then return end
  -- 空白目标必须处于恒定值，源头尾必须回到同一个值，否则复制会改变外侧斜率或形成跳变。
  local left,right
  local source={}
  for _,pt in ipairs(x.source) do
    local t=pt.time
    must(t<start-EPS or t>finish+EPS,'目标已有音量包络点，未覆盖')
    if t<start then left=pt.value elseif not right then right=pt.value end
    if t>a+EPS and t<b-EPS then source[#source+1]=pt end
  end
  local base=left or right
  local _,v1=R.Envelope_Evaluate(x.env,a,48000,1)
  local _,v2=R.Envelope_Evaluate(x.env,b,48000,1)
  must(base and (not left or not right or abs(left-right)<EPS) and abs(v1-base)<EPS and abs(v2-base)<EPS,
    '音量来源头尾与目标恒定值不符，请保留目标自动化')
  if #source==0 then return end
  local function point(t,v)
    local last=x.points[#x.points]
    -- 连续两次循环共用一个边界保护点，禁止写出同一时间的两种增益。
    if last and abs(last[1]-t)<EPS then
      must(abs(last[2]-v)<EPS,'相邻段落音量不连续')
      return
    end
    x.points[#x.points+1]={t,v}
    job.points=(job.points or 0)+1
    must(job.points<=8192,'跟随音量超过 8192 个点，请分段写入')
    stamp(job,t);stamp(job,v)
  end
  point(start,base)
  for _,pt in ipairs(source) do point(start+pt.time-a,pt.value) end
  point(finish,base)
end
-- 默认维持完整循环规则。仅当作者明确设定目标小节数或指定替换时才允许末次截短。
-- 源区两侧不切分。缩短操作只影响新副本的右边缘，隐藏的数据仍可在宿主拉回。
local function cycles(job,src,ending,start,finish,resize)
  local p=job.p
  local width=qn(p,ending)-qn(p,src)
  local count=(qn(p,finish)-qn(p,start))/width
  local loops=math.ceil(count-EPS)
  must(width>EPS and loops>=1 and loops<=128 and (resize or abs(count-loops)<EPS),
    '整小节模板需能完整放下循环，建议用 1、2、4 或 8 小节，或切换只建区域')
  local offsets={}
  for j=0,loops-1 do
    local dest=time(p,qn(p,start)+width*j)
    local len=min(width,qn(p,finish)-qn(p,dest))
    must(sameMap(job,src,dest,len),'源与目标的速度或拍号不一致，已保护片段。可先只建区域')
    offsets[#offsets+1]={start=dest,finish=time(p,qn(p,dest)+len)}
  end
  return offsets
end
function B.fill(job,src,ending,start,finish,mask,resize,swaps)
  local p=job.p
  local default
  for i=1,#mask do
    local tr=R.GetSelectedTrack(p,i-1)
    local _,label=R.GetTrackName(tr)
    local prefix='轨道「'..label..'」'
    local ref=swaps and swaps[i]
    local enabled=mask:sub(i,i)=='1'
    must(not ref or enabled,'休止格不能同时替换声部')
    local a,b=ref and ref.start or src,ref and ref.finish or ending
    local count=#job.clones
    local offsets
    if enabled then
      if ref then offsets=cycles(job,a,b,start,finish,true)
      else
        default=default or cycles(job,a,b,start,finish,resize)
        offsets=default
      end
    end
    -- 休止格也必须是空白，否则用户以为已静音的声部仍会响。原轨媒体绝不自动静音。
    for _,x in ipairs(cache(job,tr)) do
      if x.a>=max(b,finish)-EPS then break end
      must(x.b<=start+EPS or x.a>=finish-EPS,prefix..'目标有片段，未覆盖。请移到空白处')
      if enabled and x.a<b-EPS and x.b>a+EPS then
        must(x.a>=a-EPS and x.b<=b+EPS,prefix..'片段跨源边界，请先在副本切分或关闭该声部')
        for _,cycle in ipairs(offsets) do
          local pos=cycle.start+x.a-a
          if pos<cycle.finish-EPS then
            add(job,tr,x,pos)
            local clone=job.clones[#job.clones]
            if pos+clone.len>cycle.finish+EPS then
              clone.len=cycle.finish-pos
              job.trimmed=(job.trimmed or 0)+1
            end
          end
        end
      end
    end
    must(not ref or #job.clones>count,prefix..'替换区域内无可用片段')
    if job.follow and #job.clones>count then
      for _,cycle in ipairs(offsets) do follow(job,tr,a,a+cycle.finish-cycle.start,cycle.start,cycle.finish) end
    end
  end
end
local ramps={rise='渐强',fall='渐弱',pulse='脉冲',fade_in='音频淡入',fade_out='音频淡出'}
local function envelope(job,tr,kind,a,b)
  local p=job.p
  -- 只在用户主动建立过的可见、启用的音量包络上添加衰减，不创建隐形通道或覆盖 AI。
  local env=R.GetTrackEnvelopeByChunkName(tr,'<VOLENV2')
  must(env,'请先显示轨道音量包络，或使用音频淡入、淡出')
  must(R.GetTrackAutomationMode(tr)<=1,'请将轨道切到修整或读取模式')
  must(R.CountAutomationItems(env)==0,'音量包络含自动化片段，未写入')
  local ok,raw=R.GetEnvelopeStateChunk(env,'',false)
  must(ok and raw and #raw<3700000 and raw:match('\n%s*ACT%s+1') and raw:match('\n%s*VIS%s+1'),
    '音量包络未显示、未激活或过大')
  local mode=R.GetEnvelopeScalingMode(env)
  local n=R.CountEnvelopePoints(env)
  local left,right
  for i=0,n-1 do
    local got,t,v,shape=R.GetEnvelopePoint(env,i)
    must(got,'无法读取原包络')
    must(t<a-EPS or t>b+EPS,'目标段内或边界上已有包络点，已保持原状')
    if t<a then left={value=v,shape=shape} elseif not right then right=v end
  end
  -- 在有斜率和贝塞尔手柄的曲线上插点会改变区间外插值，保守地只接受恒定电平。
  must(not left or not right or (left.shape==0 and abs(left.value-right)<EPS),
    '两侧包络值或曲线不一致，已保护原曲线')
  local value=left and left.value or right
  if not value then local _,v=R.Envelope_Evaluate(env,a,48000,1);value=v end
  local base=R.ScaleFromEnvelopeMode(mode,value)
  must(base>0,'静音包络上无法制作衰减')
  local points={}
  local function pt(t,db)
    points[#points+1]={t,R.ScaleToEnvelopeMode(mode,base*10^(db/20))}
  end
  local d=b-a
  pt(a,0)
  if kind=='pulse' then
    -- 只衰减，每四分音符回到原始值。两端均保留 0 dB 相对增益，防止段外跳变。
    local q0,q1=qn(p,a),qn(p,b)
    must(q1-q0<=128,'脉冲超过 128 拍，请缩短过渡')
    local q=q0
    while q<q1-EPS do
      local w=min(1,q1-q)
      pt(time(p,q+w*.12),-8)
      pt(time(p,q+w*.78),0)
      q=q+w
    end
  else
    local edge=min(.02,d*.035)
    pt(a+edge,kind=='rise' and -15 or 0)
    pt(b-edge,kind=='fall' and -15 or 0)
  end
  pt(b,0)
  job.envelope={env=env,old=raw,points=points,n=n}
  stamp(job,base);stamp(job,n)
end
local function fade(job,tr,kind,a,b)
  local p=job.p
  -- 用单个选中源片段印到段尾。默认静音，试听开启由人决定，不在第一次写入就叠加电平。
  must(R.CountSelectedMediaItems(p)==1,'请单选一段音频作为过渡源，并选中它所在轨')
  local it=R.GetSelectedMediaItem(p,0)
  must(R.GetMediaItemTrack(it)==tr,'请选中源音频所在的轨道')
  local x={it=it}
  x.a,x.b=span(it)
  local take=R.GetActiveTake(it)
  must(take and not R.TakeIsMIDI(take) and R.GetTakeNumStretchMarkers(take)==0,'仅支持未拉伸标记的单 Take 音频')
  local source=R.GetMediaItemTake_Source(take)
  local kindSource=source and R.GetMediaSourceType(source,'')
  must(kindSource and kindSource~='VIDEO' and kindSource~='RPP_PROJECT' and R.GetMediaSourceNumChannels(source)>0,
    '请选择可读的音频素材')
  local n=R.CountTracks(p)
  local last=R.GetTrack(p,n-1)
  must(last and R.GetTrackDepth(last)+R.GetMediaTrackInfo_Value(last,'I_FOLDERDEPTH')==0,'请先闭合工程末尾的文件夹')
  local dur=min(b-a,x.b-x.a)
  must(dur>.001,'过渡素材太短')
  add(job,nil,x,b-dur)
  job.clones[1].len=dur
  job.fade=kind
  job.summary=job.summary..(' · 取素材前 %.2f 秒，贴齐段尾，新轨静音'):format(dur)
end
function B.transition(job,row,kind,bars)
  local p=job.p
  must(ramps[kind],'请选择过渡类型')
  must(R.CountSelectedTracks(p)==1,'请只选中一条要细化的轨道')
  local tr=R.GetSelectedTrack(p,0)
  local _,name=R.GetTrackName(tr)
  local b=row.finish
  -- 不跨过当前段开头，短段只影响段内。段尾不是小节线时使用最后若干个真实小节的剩余区间。
  local a=max(row.start,at(p,bar(p,max(row.start,b-EPS))+1-bars))
  must(b-a>.01,'段尾过短')
  stamp(job,R.GetTrackGUID(tr));stamp(job,a);stamp(job,b)
  job.summary=('R%d · %s · %s · %.2f 秒'):format(row.id,ramps[kind],name,b-a)
  if kind=='fade_in' or kind=='fade_out' then fade(job,tr,kind,a,b)
  else envelope(job,tr,kind,a,b) end
end
local function independent(raw)
  -- 逐行只识别已知标记。整体替换 GUID 可能破坏源引用。每个副本的内置 MIDI 池需要独立身份。
  return (raw:gsub('(\n[ \t]*)([%u_]+)([ \t]+)({[%x%-]+})',function(indent,key,space,value)
    if key=='IGUID' or key=='GUID' or key=='POOLEDEVTS' or key=='EGUID' then value=R.genGuid() end
    return indent..key..space..value
  end))
end
local function set(it,key,v)
  must(R.SetMediaItemInfo_Value(it,key,v) and abs(info(it,key)-v)<EPS,'片段属性回读异常 '..key)
end
function B.write(job,rollback)
  local p=job.p
  local function writeEnvelope(x)
    rollback[#rollback+1]=function()must(R.SetEnvelopeStateChunk(x.env,x.old,false),'恢复包络失败')end
    for _,pt in ipairs(x.points) do
      must(R.InsertEnvelopePoint(x.env,pt[1],pt[2],0,0,false,true),'添加音量包络点失败')
    end
    R.Envelope_SortPoints(x.env)
    must(R.CountEnvelopePoints(x.env)==x.n+#x.points,'包络点数回读不符')
    for _,pt in ipairs(x.points) do
      local i=R.GetEnvelopePointByTime(x.env,pt[1]+EPS)
      local ok,t,v=R.GetEnvelopePoint(x.env,i)
      must(ok and abs(t-pt[1])<EPS and abs(v-pt[2])<EPS,'过渡点回读不符')
    end
  end
  if job.envelope then writeEnvelope(job.envelope) end
  for _,x in pairs(job.volumes or {}) do
    if x and #x.points>0 then writeEnvelope(x) end
  end
  local dst
  if job.fade then
    local n=R.CountTracks(p)
    R.InsertTrackAtIndex(n,false)
    dst=must(R.GetTrack(p,n),'未能添加过渡轨')
    rollback[#rollback+1]=function()R.DeleteTrack(dst)end
    must(R.SetMediaTrackInfo_Value(dst,'B_MUTE',1) and R.GetMediaTrackInfo_Value(dst,'B_MUTE')==1,'无法静音过渡轨')
    must(R.GetSetMediaTrackInfo_String(dst,'P_NAME','过渡 · '..ramps[job.fade],true),'过渡轨命名失败')
  end
  for _,d in ipairs(job.clones) do
    local tr=d.tr or dst
    local it=must(R.AddMediaItemToTrack(tr),'不能新增片段')
    rollback[#rollback+1]=function()must(R.DeleteTrackMediaItem(tr,it),'回收副本失败')end
    must(R.SetItemStateChunk(it,independent(d.x.raw),false),'写入片段副本失败')
    local ok,g=R.GetSetMediaItemInfo_String(it,'GUID','',false)
    must(ok and g and g~=d.x.guid,'片段副本未取得新身份')
    set(it,'D_POSITION',d.pos)
    set(it,'D_LENGTH',d.len)
    R.SetMediaItemSelected(it,false)
    if job.fade then
      -- 只改副本的淡变包络，保留素材路径、偏移和速度；不对源文件做物理裁切。
      set(it,'D_FADEINLEN_AUTO',0)
      set(it,'D_FADEOUTLEN_AUTO',0)
      set(it,'D_FADEINLEN',job.fade=='fade_in' and d.len or min(.003,d.len*.1))
      set(it,'D_FADEOUTLEN',job.fade=='fade_out' and d.len or min(.003,d.len*.1))
    end
    R.UpdateItemInProject(it)
  end
  if dst then R.TrackList_AdjustWindows(false) end
end
return B
