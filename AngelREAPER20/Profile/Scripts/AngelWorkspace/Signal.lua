-- 电子 / 人声 / 片场共用素材分析，由 Studio.lua 调用。仅在用户发起后读取活动 Take，
-- 每帧最多 0.5 秒，合计 60 秒。16 kHz、前两声道、Take FX 前的 RMS 和峰值只用于素材比较。
-- 分析只读；只有 A.apply 在主线程执行切片或变速，且必须先取得可回填的片段状态。
local r=reaper
local A={}
local sr,n=16000,160 -- 一窗 10 ms；时间一律从完整采样计数得到，不累加浮点秒。
local function finite(v)return type(v)=='number' and v==v and math.abs(v)<math.huge end
local function db(v)return 20*math.log(math.max(1e-8,v),10)end
function A.close()
 local x=A.job
 if x then
  A.job=nil
  -- 结果表可跨帧引用，不能把已销毁的 accessor 或整块临时采样交给 UI。
  local acc=x.acc;x.acc=nil;x.buf=nil
  if acc then r.DestroyAudioAccessor(acc) end
 end
end
local function ready(p,it)
 return it and r.EnumProjects(-1,'')==p and r.ValidatePtr2(p,it,'MediaItem*')
   and r.CountSelectedMediaItems(p)==1 and r.GetSelectedMediaItem(p,0)==it
end
local function current(x)
 return ready(x.p,x.it) and x.tk==r.GetActiveTake(x.it) and x.rev==r.GetProjectStateChangeCount(x.p)
end
function A.start(p)
 A.close();A.data=nil
 if r.EnumProjects(-1,'')~=p then return false,'请切回原工程' end
 local it=r.GetSelectedMediaItem(p,0)
 local tk=ready(p,it) and r.GetActiveTake(it)
 if not tk or r.TakeIsMIDI(tk) or r.GetPlayStateEx(p)~=0 then return false,'请停止播放并选择一个音频片段' end
 local src=r.GetMediaItemTake_Source(tk)
 if not src then return false,'找不到素材' end
 local ch=math.min(2,r.GetMediaSourceNumChannels(src))
 local len=r.GetMediaItemInfo_Value(it,'D_LENGTH')
 if ch<1 or not finite(len) or len<=0 then return false,'声道或时长不可用' end
 local acc=r.CreateTakeAudioAccessor(tk)
 if not acc then return false,'宿主无法读取片段' end
 local start=r.GetAudioAccessorStartTime(acc)
 local span=r.GetAudioAccessorEndTime(acc)-start
 if not finite(span) or span<=0 then r.DestroyAudioAccessor(acc);return false,'没有可读的音频范围' end
 local frames=math.floor(math.min(60,len,span)*sr+.5)
 if frames==0 then r.DestroyAudioAccessor(acc);return false,'素材不足一个采样点' end
 -- 有些宿主以片段相对时间提供 Take，有些访问器带非零起点。读音频从访问器起点开始；
 -- 写切点以编排时间 D_POSITION 为原点，不把二者相加。范围明显不符时只展示分析结果。
 A.job={it=it,p=p,tk=tk,acc=acc,ch=ch,len=len,rev=r.GetProjectStateChangeCount(p),
  start=start,frames=frames,total=(frames+n-1)//n,pos=0,env={},attack={},peak=0,sum=0,
  viewOnly=math.abs(span-len)>.002,buf=r.new_array(n*ch*50),origin=r.GetMediaItemInfo_Value(it,'D_POSITION')}
 return true,'正在读取片段'
end

-- 局部门限与 90 ms 最小间距抑制一次起音的二次切分。第一个拍点可以为速度投票，
-- 但距首尾不足 20 ms 的起音绝不生成切点，避免残片。折半/加倍只在 70–180 BPM 外执行。
function A.analyse(x)
 local onsets,beats,avg={},{},0
 local limit=(x.frames or (#x.env*n))/sr
 for i,v in ipairs(x.env) do
  local t=(i-1)*.01+((x.attack and x.attack[i]) or 0)
  local gap=t-(beats[#beats] or -1)
  if v>.008 and v>avg*2.2 and v>(x.env[i-1] or 0)*1.45 and gap>=.09-1e-8 then
   beats[#beats+1]=t
   if t>=.02 and t<=limit-.02 then onsets[#onsets+1]=t end
  end
  avg=avg*.84+.16*v
 end
 -- 相邻起音间隔在非整拍或采样抖动时会落在邻近 BPM。近邻投票后取加权平均，
 -- 仅一个间隔、低支持率或近乎并列均返回待核；界面允许手填源速度。
 local estimates,votes={},{}
 for i=2,#beats do
  local interval=beats[i]-beats[i-1]
  if interval<=2 then
   local bpm=60/interval
   while bpm>180 do bpm=bpm/2 end
   while bpm<70 do bpm=bpm*2 end
   estimates[#estimates+1]=bpm
   for bin=math.max(70,math.floor(bpm-4)),math.min(180,math.ceil(bpm+4)) do
    local weight=math.max(0,1-math.abs(bpm-bin)/4)
    votes[bin]=(votes[bin] or 0)+weight
   end
  end
 end
 local best,top=0,0
 for bin=70,180 do if (votes[bin] or 0)>top then best,top=bin,votes[bin] end end
 local runner,hits,sum=0,0,0
 for bin,score in pairs(votes) do if math.abs(bin-best)>4 then runner=math.max(runner,score) end end
 for _,v in ipairs(estimates) do if math.abs(v-best)<=4 then hits=hits+1;sum=sum+v end end
 x.bpm=nil
 if hits>=2 and hits>=#estimates*.5 and top>runner*1.1 then x.bpm=math.floor(sum/hits+.5) end
 x.cuts=onsets
 x.rms=db(math.sqrt(x.sum/math.max(1,(x.frames or x.total*n)*x.ch)))
 x.db=db(x.peak)
 return x
end

-- 各声道交错排列。最后一窗不满 10 ms 时按实际帧数计算 RMS，避免漏掉末尾或读旧数据。
-- 相对窗峰值的 25% 首次穿越用于细化定位，结果仍只是候选，需人工确认。
local function read(x)
 local blocks=math.min(50,x.total-x.pos)
 local frames=math.min(n*blocks,x.frames-x.pos*n)
 x.buf.clear()
 local ok=r.GetAudioAccessorSamples(x.acc,sr,x.ch,x.start+x.pos*n/sr,frames,x.buf)
 if ok==0 then return '当前范围没有可读音频' end
 if ok~=1 then return '音频读取失败' end
 local data=x.buf.table()
 for i=1,blocks do
  local sum,peak=0,0
  local first,last=(i-1)*n*x.ch+1,math.min(i*n,frames)*x.ch
  for k=first,last do
   local v=data[k]
   if not finite(v) then return '检测到不可用采样，分析已停止' end
   sum=sum+v*v;peak=math.max(peak,math.abs(v))
  end
  local shift=0
  if peak>.008 then
   for k=first,last do
    if math.abs(data[k])>=peak*.25 then shift=((k-first)//x.ch)/sr;break end
   end
  end
  x.sum=x.sum+sum;x.peak=math.max(x.peak,peak)
  x.env[#x.env+1]=math.sqrt(sum/(last-first+1));x.attack[#x.attack+1]=shift
 end
 x.pos=x.pos+blocks
end
function A.tick()
 local x=A.job
 if not x then
  if A.data and not current(A.data) then A.data=nil end
  return
 end
 if not current(x) or r.GetPlayStateEx(x.p)~=0 or (r.AudioAccessorStateChanged and r.AudioAccessorStateChanged(x.acc)) then
  A.close();return '工程或片段已变化，分析已取消'
 end
 local ok,why=pcall(read,x)
 if not ok or why then A.close();return tostring(why or '音频读取失败') end
 if x.pos>=x.total then A.close();A.data=A.analyse(x) end
end

-- B_LOOPSRC 是“允许循环”。默认开启的普通短片段照常编辑；真正跨过素材边界才拒绝。
-- 分段源、反向包装、拉伸锚点等具有额外时间映射，不能直接按活动 take 的播放率外推。
local function eligibility(x)
 local it,tk=x.it,x.tk
 if r.GetMediaItemInfo_Value(it,'C_LOCK')~=0 or r.GetMediaItemInfo_Value(it,'I_GROUPID')~=0 then return '锁定或编组的片段仅支持查看' end
 if x.viewOnly or r.CountTakes(it)~=1 or r.GetTakeNumStretchMarkers(tk)~=0 then return '多 Take、拉伸或非标准时间范围仅支持查看' end
 local src=r.GetMediaItemTake_Source(tk)
 if not src or (r.GetMediaSourceParent and r.GetMediaSourceParent(src)) then return '分段、反向或无效音频源仅支持查看' end
 local kind=r.GetMediaSourceType(src,'')
 if kind=='RPP_PROJECT' or kind=='VIDEO' or kind=='EMPTY' or kind=='SECTION' then return '请选择普通音频片段' end
 local len,qn=r.GetMediaSourceLength(src)
 local rate,start=r.GetMediaItemTakeInfo_Value(tk,'D_PLAYRATE'),r.GetMediaItemTakeInfo_Value(tk,'D_STARTOFFS')
 if qn or not finite(rate) or rate<=0 or not finite(start) or not finite(len) or len<=0 or start<0 or start+x.len*rate>len+1e-8 then
  return '片段实际跨过源边界，请核对循环或源偏移'
 end
end
-- 删除本次分出的右侧片段，随后恢复原始左片段及循环、淡入淡出和 Take 属性。
-- 不尝试全局撤销，避免出错时误撤用户其他编辑。失败会明确报告需要人工核对。
local function rollback(x,parts,old)
 local ok=true
 for _,it in ipairs(parts) do
  local call,done=pcall(function()return r.DeleteTrackMediaItem(r.GetMediaItemTrack(it),it)end)
  if not call or not done then ok=false end
 end
 local call,restored=pcall(r.SetItemStateChunk,x.it,old,false)
 return call and restored and ok
end
function A.apply(p,split,bpm)
 local x=A.data
 if not x or p~=x.p or not current(x) or r.GetPlayStateEx(p)~=0 then return false,'请重新分析当前片段' end
 local why=eligibility(x)
 if why then return false,why end
 local ratio=1
 if split then
  if #x.cuts==0 or #x.cuts>128 then return false,'仅允许 1–128 个切点' end
 else
  if not finite(bpm) or bpm<20 or bpm>400 then return false,'请核对源 BPM' end
  ratio=r.TimeMap_GetDividedBpmAtTime(x.origin)/bpm
  if not finite(ratio) or ratio<.5 or ratio>2 then return false,'速率超出 0.5–2 倍' end
  if math.abs(ratio-1)<1e-8 then return true,'已与片段起点速度一致' end
 end
 local ok,old=r.GetItemStateChunk(x.it,'',false)
 if not ok or not old or not old:match('^%s*<ITEM') or not old:match('>%s*$') then return false,'无法建立完整回退点' end
 local parts={}
 r.Undo_BeginBlock2(p)
 r.PreventUIRefresh(1)
 local success=pcall(function()
  if split then
   -- 从右向左切，宿主保留原指针作为左片段。记录每个新对象以支持中途回退。
   for i=#x.cuts,1,-1 do parts[#parts+1]=assert(r.SplitMediaItem(x.it,x.origin+x.cuts[i])) end
  else
   local new=r.GetMediaItemTakeInfo_Value(x.tk,'D_PLAYRATE')*ratio
   assert(r.SetMediaItemTakeInfo_Value(x.tk,'D_PLAYRATE',new))
   assert(r.SetMediaItemInfo_Value(x.it,'D_LENGTH',x.len/ratio))
   assert(math.abs(r.GetMediaItemTakeInfo_Value(x.tk,'D_PLAYRATE')-new)<1e-7)
   assert(math.abs(r.GetMediaItemInfo_Value(x.it,'D_LENGTH')-x.len/ratio)<1e-7)
  end
 end)
 local restored=success or rollback(x,parts,old)
 r.PreventUIRefresh(-1)
 r.UpdateArrange();r.Undo_EndBlock2(p,split and '安格尔 · 瞬态切片' or '安格尔 · 匹配工程速度',4)
 A.data=nil
 if not restored then return false,'恢复未完成，请核对撤销历史再保存' end
 return success,success and '已完成，可一次撤销' or '编辑失败，已恢复原片段'
end
return A
