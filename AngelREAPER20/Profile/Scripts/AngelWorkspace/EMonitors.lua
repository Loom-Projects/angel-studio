-- 低频检查与母带回听。全部由人工触发；不会把分析器插到录音、监听或主输出链。
-- 低频图取同一工程区间的轨道 FX 前素材，仅代表音频层。合成器需先打印，不能把空采样当作无低频。
local M,C=...
local r=reaper
local B={}
local running,preview
local sr=24000
local function db(v) return 20*math.log(math.max(1e-8,v),10) end
local function stopRead()
 if not running then return end
 local refs=running.refs
 running=nil
 for _,acc in ipairs(refs) do r.DestroyAudioAccessor(acc) end
end
function B.stop()
 if preview then pcall(r.CF_Preview_Stop,preview.ptr);preview=nil end
end
-- 可见性不能代表资源所有权。隐藏窗口前仍需释放预览和未完成的访问器。
function B.busy() return running~=nil or preview~=nil end
function B.close() B.stop();stopRead() end
-- 最多读 4 秒，每帧只分析 2048 个采样点；曲线、相关度和叠加电平来自同一批样本。
function B.start(p,pair,state)
 B.close()
 if not C.active(p) or r.GetPlayStateEx(p)~=0 then return false,'请先停止走带' end
 local first,last=r.GetSet_LoopTimeRange2(p,false,false,0,0,false)
 if last<=first then first=r.GetCursorPositionEx(p);last=first+2 end
 local frames=math.floor(math.min(4,last-first)*sr)
 if frames<240 then return false,'请选取至少 10 毫秒' end
 local j={p=p,s=state,rev=r.GetProjectStateChangeCount(p),first=first,n=frames,i=0,
   refs={},filters={{0,0},{0,0}},bins={{},{}},aa=0,bb=0,ab=0,peak=0,buf=r.new_array(4096)}
 running=j
 for _,key in ipairs({'kick','bass'}) do
  local track=type(pair[key])=='string' and M.lookup(p,pair[key])
  if not track then stopRead();return false,'请先分别指定底鼓与低音轨' end
  local acc=r.CreateTrackAudioAccessor(track)
  if not acc then stopRead();return false,'无法取得音频，请先打印音源' end
  j.refs[#j.refs+1]=acc
 end
 state.low=nil;state.reason='正在读取 FX 前音频…'
 return true,'读取 FX 前音频 · '..C.clock(first)
end
-- 两级一阶低通，仅用于相对比较。双轨都按单声道折叠，波形不带峰值归一化后的幅度偏差。
local alpha=1-math.exp(-2*math.pi*140/sr)
local function block(j)
 local n=math.min(2048,j.n-j.i)
 local samples={}
 for side,acc in ipairs(j.refs) do
  j.buf.clear()
  local ret=r.GetAudioAccessorSamples(acc,sr,2,j.first+j.i/sr,n,j.buf)
  if ret<0 then error('采样读取失败') end
  samples[side]=j.buf.table()
 end
 for i=1,n do
  local bin=math.floor((j.i+i-1)*128/j.n)+1
  for side,v in ipairs(samples) do
   local pair=j.filters[side]
   local sample=(v[2*i]+v[2*i-1])*.5
   pair[1]=pair[1]+alpha*(sample-pair[1])
   pair[2]=pair[2]+alpha*(pair[1]-pair[2])
   local old=j.bins[side][bin] or 0
   j.bins[side][bin]=math.abs(pair[2])>math.abs(old) and pair[2] or old
  end
  local a,b=j.filters[1][2],j.filters[2][2]
  j.aa=j.aa+a*a;j.bb=j.bb+b*b;j.ab=j.ab+a*b
  j.peak=math.max(j.peak,math.abs(a),math.abs(b))
 end
 j.i=j.i+n
 if j.i>=j.n then
  if j.aa<1e-10 or j.bb<1e-10 then error('至少一轨无可读低频，请选中有声段或先打印合成器') end
  j.s.low={bins=j.bins,peak=j.peak,rev=j.rev,metrics={start_sec=j.first,duration_sec=j.n/sr,
    correlation=j.ab/math.sqrt(j.aa*j.bb),kick_rms_db=db(math.sqrt(j.aa/j.n)),bass_rms_db=db(math.sqrt(j.bb/j.n)),
    summed_rms_db=db(math.sqrt(math.max(0,j.aa+j.bb+2*j.ab)/j.n))}}
  j.s.reason=nil;stopRead()
 end
end
function B.tick(p)
 if preview and (p~=preview.p or r.GetPlayStateEx(p)~=0 or r.time_precise()>=preview.untilAt) then B.stop() end
 local j=running
 if not j then return end
 if j.p~=p or r.GetPlayStateEx(p)~=0 or r.GetProjectStateChangeCount(p)~=j.rev then
  j.s.reason='工程或走带已改变，请重新分析';stopRead();return
 end
 local ok,why=pcall(block,j)
 if not ok then j.s.reason=tostring(why);stopRead() end
end
function B.plot(ui,p,state)
 local I,c,col=ui.I,ui.c,ui.pal
 if state.reason then I.TextWrapped(c,state.reason) end
 local low=state.low
 if not low then return end
 if low.rev~=r.GetProjectStateChangeCount(p) then ui.text('工程已变化 · 需重新分析',col.gold);return end
 local m=low.metrics
 I.TextWrapped(c,('底鼓 %.1f   低音 %.1f   叠加 %.1f dBFS   相关 %+.2f'):format(m.kick_rms_db,m.bass_rms_db,m.summed_rms_db,m.correlation))
 local width=math.max(12,I.GetContentRegionAvail(c))
 local h=I.GetTextLineHeight(c)*6
 local x,y=I.GetCursorScreenPos(c)
 local dl=I.GetWindowDrawList(c)
 I.DrawList_AddRectFilled(dl,x,y,x+width,y+h,col.panel2,3)
 for side=1,2 do
  local ink=side==1 and col.accent_text or col.gold
  local mid=y+(side-.5)*h*.5
  I.DrawList_AddLine(dl,x,mid,x+width,mid,col.border,1)
  for i,v in ipairs(low.bins[side]) do
   local left=x+(i-.5)*width/128
   I.DrawList_AddLine(dl,left,mid,left,mid-v/low.peak*h*.22,ink,math.max(1,width/172))
  end
 end
 I.Dummy(c,width,h)
 I.TextWrapped(c,('上方底鼓，下方低音 · %s 起 %.2f 秒。仅比较 FX 前折叠低频的相对关系，未测混音输出。'):format(C.clock(m.start_sec),m.duration_sec))
end

-- SWS 离线测量只针对选中的音频 Take。干声对照要求普通未拉伸、无片段增益或 FX 的完整打印文件，
-- 否则听到的源文件与测量对象不同。保留测量结果，但不给出虚假的等响试听。
-- 只对测量/显式试听的文件做有界校验，不在绘制循环读取磁盘。JS 扩展可用时同时比较修改时间。
-- 长打印仅抽头、中、尾三块，避免每次切 A/B 都解码整首。这是变更检测，不是归档完整性校验。
local function printStamp(path)
 if not path or path=='' then return end
 local f=io.open(path,'rb')
 if not f then return end
 local size=f:seek('end')
 if not size or size<=0 then f:close();return end
 local data={tostring(size)}
 if r.JS_File_Stat then
  local ok,_,_,_,mtime=r.JS_File_Stat(path)
  if ok and mtime then data[#data+1]=tostring(mtime) end
 end
 for _,at in ipairs({0,math.floor(size/2),math.max(0,size-4096)}) do
  if not f:seek('set',at) then f:close();return end
  local part=f:read(4096)
  if not part then f:close();return end
  data[#data+1]=part
 end
 f:close()
 return table.concat(data,'|')
end
-- 不依赖全局修订号判断干声资格。改选片段、写一条意见也会增加修订号，但不改变原始文件的响度。
local function dry(it,tk,src,len)
 return math.abs(len-r.GetMediaSourceLength(src))<.001
  and r.GetMediaItemTakeInfo_Value(tk,'D_STARTOFFS')==0 and r.GetMediaItemTakeInfo_Value(tk,'D_PLAYRATE')==1
  and r.GetMediaItemTakeInfo_Value(tk,'D_PITCH')==0 and r.GetMediaItemTakeInfo_Value(tk,'D_VOL')==1
  and r.GetMediaItemInfo_Value(it,'D_VOL')==1 and r.TakeFX_GetCount(tk)==0
  and r.GetMediaItemTakeInfo_Value(tk,'I_CHANMODE')==0 and r.GetTakeNumStretchMarkers(tk)==0
end
-- 检查两端都仍是测量时的 Take。未满足干声条件的历史分析在修订变更后只能保守失效。
-- 首次检测到覆盖后锁定失效，用户明确重测才生成新的对照快照。
function B.valid(p,row,disk)
 if not row or row.stale then return false end
 if not r.ValidatePtr2(p,row.item,'MediaItem*') or not r.ValidatePtr2(p,row.take,'MediaItem_Take*')
   or r.GetActiveTake(row.item)~=row.take then return false end
 local src=r.GetMediaItemTake_Source(row.take)
 if not src or r.GetMediaSourceFileName(src,'')~=row.path
   or r.GetMediaItemInfo_Value(row.item,'D_POSITION')~=row.start
   or r.GetMediaItemInfo_Value(row.item,'D_LENGTH')~=row.len then return false end
 if row.dry then
  if not dry(row.item,row.take,src,row.len) then return false end
 elseif row.revision~=r.GetProjectStateChangeCount(p) then return false end
 if disk and row.stamp and row.stamp~=printStamp(row.path) then row.stale=true;return false end
 return true
end
function B.measure(p,slot,state)
 if r.GetPlayStateEx(p)~=0 or r.CountSelectedMediaItems(p)~=1 then return false,'请停播并选择一条已打印的音频片段' end
 local it=r.GetSelectedMediaItem(p,0)
 local tk=r.GetActiveTake(it)
 if not tk or r.TakeIsMIDI(tk) or not r.NF_AnalyzeTakeLoudness2 then return false,'需要音频片段及 SWS 响度分析' end
 local src=r.GetMediaItemTake_Source(tk)
 local len=r.GetMediaItemInfo_Value(it,'D_LENGTH')
 if not src or len<.4 or len>1200 then return false,'请选择 0.4 秒到 20 分钟的音频片段' end
 B.stop()
 local ok,lufs,range,tp,pos,short,moment=r.NF_AnalyzeTakeLoudness2(tk,true)
 if not ok or not C.number(lufs,-120,60) or not C.number(tp,-140,80) then return false,'没有有效的响度值，请检查素材' end
 local _,name=r.GetSetMediaItemTakeInfo_String(tk,'P_NAME','',false)
 local row={start=r.GetMediaItemInfo_Value(it,'D_POSITION'),name=name,lufs=lufs,range=range,peak=tp,peakPos=pos,short=short,moment=moment,len=len,
  take=tk,item=it,path=r.GetMediaSourceFileName(src,''),revision=r.GetProjectStateChangeCount(p)}
 row.stamp=printStamp(row.path)
 row.dry=row.stamp~=nil and dry(it,tk,src,len)
 state[slot]=row
 return true,slot..' · 已测量选中 Take'
end
function B.listen(p,s,slot,from)
 local row=s[slot]
 if not row or not row.dry then return false,'等响干声试听需要完整、未剪辑的打印文件' end
 if not r.CF_CreatePreview or not r.CF_Preview_SetValue or r.GetPlayStateEx(p)~=0 then return false,'请停播，并检查 SWS' end
 -- 优先读取 SWS 实际播放头，旧版接口再退回单调时钟。短版本尾部禁止取余跳回开头。
 local at=from or 0
 if not from and preview and preview.p==p then
  at=r.time_precise()-preview.began
  if r.CF_Preview_GetValue then
   local valid,v=r.CF_Preview_GetValue(preview.ptr,'D_POSITION')
   if valid and C.number(v,0,8640000) then at=v end
  end
 end
 if not C.number(at,0,row.len) or at>=row.len then return false,'该位置超过目标版本范围' end
 -- 对照电平由两端共同决定。另一端已被替换时也不能借用它上次的 LUFS。
 if not B.valid(p,row,true) then B.stop();return false,slot..' 片段或文件已变化，请重测' end
 local other=slot=='A' and 'B' or 'A'
 if not s.raw and s[other] and not B.valid(p,s[other],true) then
  B.stop();return false,other..' 已变化，请重测或清除后对照'
 end
 B.stop()
 -- 用较安静一侧做目标并另留 12 dB 余量，绝不将参考文件增益推高或改动项目主控。
 local target=math.min(s.A and s.A.lufs or row.lufs,s.B and s.B.lufs or row.lufs)
 local src=r.PCM_Source_CreateFromFile(row.path)
 if not src then return false,'原始文件不可用' end
 local obj=r.CF_CreatePreview(src);r.PCM_Source_Destroy(src)
 if not obj then return false,'SWS 试听器不可用' end
 local gain=10^(((s.raw and row.lufs or target)-row.lufs-12)/20)
 if not r.CF_Preview_SetValue(obj,'D_VOLUME',gain) or not r.CF_Preview_SetValue(obj,'D_POSITION',at)
   or not r.CF_Preview_Play(obj) then pcall(r.CF_Preview_Stop,obj);return false,'试听启动失败' end
 local now=r.time_precise()
 preview={slot=slot,p=p,ptr=obj,began=now-at,untilAt=now+row.len-at}
 return true,slot..(s.raw and ' · 原电平' or ' · 等响')..' · -12 dB 余量'
end
function B.relisten(p,s)
 if preview and preview.p==p then return B.listen(p,s,preview.slot) end
end
return B
