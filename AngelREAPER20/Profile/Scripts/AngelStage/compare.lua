-- 安格尔 · 原轨 A/B。Main.lua 只持有一场比较；试听走 SWS 轨道预听总线，不碰走带、选区和源。
-- 仅确认时向原片段加入一个新 take，保留 A 与片段时间边界。B 太短时沿用该片段的循环/留白设置。
local C,R={},reaper
local plan=dofile(R.GetResourcePath()..'/Scripts/AngelStage/play_plan.lua')
local st

-- 每个候选都另开短生命周期的读源。绝不销毁宿主持有的原 take 源，也不向过期预览写参数。
local function source(path)
  if not R.file_exists(path) then return nil,'文件已离线' end
  local src=R.PCM_Source_CreateFromFile(path)
  if not src then return nil,'无法打开音频' end
  local len,beats=R.GetMediaSourceLength(src)
  if not len or len<=0 or beats or R.GetMediaSourceNumChannels(src)<1 then
    R.PCM_Source_Destroy(src)
    return nil,'请选择普通音频文件'
  end
  return src,len
end
-- 用短窗口包络估计衰减；缓存不可用时明确标出，避免把估计值当 LUFS 或悄悄提增益。
local function energy(src,start,span)
  local n=math.min(128,math.floor(span*20))
  if n<2 or not R.PCM_Source_GetPeaks then return end
  -- 宿主先写全部正峰值，再按「请求帧数 × 声道数」偏移写负峰值；右声道独有的瞬态也要计入。
  local channels=math.min(2,R.GetMediaSourceNumChannels(src))
  local width=n*channels
  local buf=R.new_array(width*2)
  local count=R.PCM_Source_GetPeaks(src,20,start,channels,n,0,buf)&0xfffff
  if count==0 then return end
  local t,sum=buf.table(),0
  for i=1,count*channels do sum=sum+math.max(math.abs(t[i]),math.abs(t[i+width]))^2 end
  if sum>0 then return math.sqrt(sum/(count*channels)) end
end
local function valid()
  local s=st
  if not s or R.EnumProjects(-1,'')~=s.p or R.GetPlayStateEx(s.p)~=0 then return false end
  if not R.ValidatePtr2(s.p,s.track,'MediaTrack*') or not R.ValidatePtr2(s.p,s.item,'MediaItem*')
    or R.GetMediaItem_Track(s.item)~=s.track or R.GetActiveTake(s.item)~=s.a then return false end
  if R.GetMediaItemInfo_Value(s.item,'C_LOCK')&1~=0 or R.GetMediaTrackInfo_Value(s.track,'I_AUTOMODE')>=2
    or R.GetGlobalAutomationOverride()>=2 then return false end
  return R.GetMediaItemTake_Source(s.a)==s.src and R.GetMediaItemInfo_Value(s.item,'D_POSITION')==s.pos
    and R.GetMediaItemInfo_Value(s.item,'D_LENGTH')==s.len
    and R.GetMediaItemTakeInfo_Value(s.a,'D_STARTOFFS')==s.A.start
    and R.GetMediaItemTakeInfo_Value(s.a,'D_PLAYRATE')==s.A.rate
end
local function stop()
  if st and st.obj then pcall(R.CF_Preview_Stop,st.obj);st.obj=nil end
end
function C.cancel() stop();st=nil;return true end
C.reset=C.cancel
function C.active() return st~=nil end
function C.status()
  if st then return {side=st.side,match=st.match,db=st.db,name=st.name} end
end
-- A/B 都从片段自身起点开始，避免比较鼓击时跳过瞬态；短预览由宿主收尾，长预览由 tick 截停。
local function listen(side)
  if not valid() then C.cancel();return nil,'片段已变化或走带已启动' end
  local s=st[side]
  local src,why=source(s.path)
  if not src then return nil,why end
  stop()
  local obj=R.CF_CreatePreview(src)
  R.PCM_Source_Destroy(src)
  if not obj then return nil,'无法准备试听' end
  local gain=st.gain
  if side=='B' and st.match and st.db then gain=gain*10^(st.db/20) end
  st.obj=obj
  local set=R.CF_Preview_SetValue
  if not R.CF_Preview_SetOutputTrack(obj,st.p,st.track) or not set(obj,'D_VOLUME',gain)
    or not set(obj,'D_PLAYRATE',s.rate) or not set(obj,'D_POSITION',s.start/s.rate) then
    stop();return nil,'无法配置原轨试听'
  end
  set(obj,'B_PPITCH',s.pitch)
  set(obj,'D_PITCH',s.transpose)
  if st.loop and s.start==0 then set(obj,'B_LOOP',1) end
  if not R.CF_Preview_Play(obj) then stop();return nil,'试听未能启动' end
  st.side=side
  st.untilTime=R.time_precise()+st.len
  return true
end
function C.tick()
  if not st then return end
  if not valid() then C.cancel()
  elseif st.obj and R.time_precise()>=st.untilTime then stop() end
end
function C.toggle() return listen(st and st.side=='A' and 'B' or 'A') end
function C.setMatch(on)
  if not st or not st.db then return nil,'无可用的峰值缓存，保留原增益' end
  st.match=on
  return listen(st.side)
end

-- 换候选时保留同一 A 和目标。速率、同步与常规插入使用同一计算，B 从文件开头读起。
function C.candidate(row)
  if not valid() or not row or not row.path then return nil,'比较目标已变化' end
  local src,len=source(row.path)
  -- 新候选离线时立即退出。若继续保留前一个 B，界面高亮和真正将被写入的内容就会不同。
  if not src then C.cancel();return nil,len end
  local s=st
  local rate=plan.plan{len=len,bpm=row.bpm,manual=s.opts.rate,sync=s.opts.sync,pos=s.pos}.rate
  local ok,b=pcall(energy,src,0,math.min(len,s.len*rate))
  R.PCM_Source_Destroy(src)
  local a=s.level
  s.B={path=row.path,rate=rate,start=0,pitch=1,transpose=0}
  s.name=row.name or row.path:match('[^/\\]+$')
  s.db=ok and a and b and math.max(-24,math.min(0,20*math.log(a/b,10))) or nil
  if not s.db then s.match=false end
  local played,why=listen('B')
  if not played then C.cancel() end
  return played,why
end
function C.start(row,guid,opts)
  if st then return C.candidate(row) end
  if not R.CF_Preview_SetOutputTrack then return nil,'原轨试听需要 SWS' end
  if R.GetPlayState()~=0 then return nil,'请先停止走带，再比较原轨采样' end
  local p=R.EnumProjects(-1,'')
  local tr
  for i=0,R.CountTracks(p)-1 do
    local t=R.GetTrack(p,i)
    if R.GetTrackGUID(t)==guid then tr=t;break end
  end
  if not tr then return nil,'请先选择目标轨道' end
  local item
  local n=R.CountTrackMediaItems(tr)
  for i=0,n-1 do
    local it=R.GetTrackMediaItem(tr,i)
    if n==1 or R.IsMediaItemSelected(it) then
      if item then return nil,'请只选一个目标片段' end
      item=it
    end
  end
  if not item then return nil,'请选择一个音频片段' end
  local a=R.GetActiveTake(item)
  if not a or R.TakeIsMIDI(a) then return nil,'只支持音频片段' end
  local src=R.GetMediaItemTake_Source(a)
  local file=src and R.GetMediaSourceFileName(src,'')
  -- 简单预览无法重建这些局部处理。原始 A 完整保留，但拒绝给出误导性的比较结果。
  if not file or file=='' or R.GetMediaSourceParent(src) or R.GetTakeNumStretchMarkers(a)>0
    or R.TakeFX_GetCount(a)>0 or R.GetMediaItemInfo_Value(item,'B_ALLTAKESPLAY')==1 then
    return nil,'请选择普通音频，暂不支持片段特效、拉伸标记、分段源或多条同时播放'
  end
  local function take(k) return R.GetMediaItemTakeInfo_Value(a,k) end
  local start,len=take('D_STARTOFFS'),R.GetMediaItemInfo_Value(item,'D_LENGTH')
  local rate=take('D_PLAYRATE')
  if start<0 or start>=R.GetMediaSourceLength(src) or rate<=0 then return nil,'原音频起点无效' end
  local ok,level=pcall(energy,src,start,len*rate)
  opts=opts or {}
  st={p=p,track=tr,item=item,a=a,src=src,len=len,pos=R.GetMediaItemInfo_Value(item,'D_POSITION'),
    A={path=file,start=start,rate=rate,pitch=take('B_PPITCH'),transpose=take('D_PITCH')},
    opts=opts,gain=plan.previewGain(opts.volDb)*math.min(1,math.abs(take('D_VOL')*R.GetMediaItemInfo_Value(item,'D_VOL'))),
    level=ok and level,loop=R.GetMediaItemInfo_Value(item,'B_LOOPSRC')==1,side='A'}
  if not valid() then C.cancel();return nil,'片段已锁定、正在写自动化或目标已变化' end
  local pass,why=C.candidate(row)
  if not pass then C.cancel() end
  return pass,why
end

-- 预览衰减仅用于听辨，不随候选写入。确认前再核验归属和原始片段快照；失败恢复整个片段。
function C.apply()
  if not valid() then C.cancel();return nil,'比较已过期' end
  local s=st
  stop()
  local path=s.B.path
  local _,target=R.GetTrackName(s.track,'')
  local msg=('在原位置加入新 take，保留原声与 %.3f 秒片长。\n目标轨道 %s · %.3f 秒\n%s\n速度 ×%.3f · %s'):format(
    s.len,target,s.pos,path,s.B.rate,s.opts.collectMedia and '收录到工程 Media' or '引用原文件')
  if R.MB(msg,'安格尔 · 确认采用 B',4)~=6 then return nil,'未写入，仍可比较' end
  if not valid() then C.cancel();return nil,'比较目标已变化' end
  local read,chunk=R.GetItemStateChunk(s.item,'',false)
  if not read or chunk=='' then return nil,'无法保存原片段快照' end
  if s.opts.collectMedia then
    local dest,why=s.opts.stageToMedia(path)
    if not dest then return nil,why end
    path=dest
  end
  local src,why=source(path)
  if not src then return nil,why end
  R.Undo_BeginBlock2(s.p)
  local ok,err=pcall(function()
    local take=assert(R.AddTakeToMediaItem(s.item),'无法添加新 take')
    assert(R.SetMediaItemTake_Source(take,src),'无法挂接音频')
    src=nil -- 从此处起源的释放由 REAPER 管理
    assert(R.SetMediaItemTakeInfo_Value(take,'D_PLAYRATE',s.B.rate))
    assert(R.SetMediaItemTakeInfo_Value(take,'B_PPITCH',1))
    for _,k in ipairs{'D_VOL','D_PAN'} do
      assert(R.SetMediaItemTakeInfo_Value(take,k,R.GetMediaItemTakeInfo_Value(s.a,k)))
    end
    R.GetSetMediaItemTakeInfo_String(take,'P_NAME',s.name,true)
    R.SetActiveTake(take)
    assert(R.GetActiveTake(s.item)==take and R.GetMediaItemInfo_Value(s.item,'D_LENGTH')==s.len,'新 take 校验失败')
  end)
  if src then R.PCM_Source_Destroy(src) end
  if not ok and not R.SetItemStateChunk(s.item,chunk,false) then err='片段恢复失败，请立即撤销' end
  R.Undo_EndBlock2(s.p,'安格尔 · 原位加入候选 take',4)
  C.cancel()
  R.UpdateArrange()
  return ok,err
end
return C
