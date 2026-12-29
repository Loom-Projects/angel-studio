-- 安格尔 · 乐段的实际媒体操作。由 EPatterns 及 EPatternLive 共用。
-- 片段块只在当前调用栈短暂存在，不能交给界面、工程扩展状态或 MCP。源轨的乐器、
-- 发送和自动化保持原样，所有试听副本和打印结果只落在原轨的空白区间。
local S=...
local R=reaper
local A={}
local eps=1e-6
local function must(value,why) if not value then error(why,0) end;return value end
local function info(it,k) return R.GetMediaItemInfo_Value(it,k) end
local function identity(it)
 local ok,g=R.GetSetMediaItemInfo_String(it,'GUID','',false)
 return must(ok and g~='' and g,'片段缺少唯一标识')
end
local function bounds(p,it)
 local at,len=info(it,'D_POSITION'),info(it,'D_LENGTH')
 return R.TimeMap2_timeToQN(p,at),R.TimeMap2_timeToQN(p,at+len)
end
local function trname(tr)
 local _,n=R.GetTrackName(tr,'')
 return (n or ''):gsub('[%c]',' ')
end
function A.capture(p,name)
 local count=R.CountSelectedMediaItems(p)
 local ta,tb=R.GetSet_LoopTimeRange2(p,false,false,0,0,false)
 local range=tb>ta+eps
 must(count>0 or range,'先选中片段，或在编排区划出一段时间')
 must(count<=S.maxItems,'一次最多登记 256 个片段')
 local scene={name=name,cells={},order={}}
 local a=range and R.TimeMap2_timeToQN(p,ta) or math.huge
 local b=range and R.TimeMap2_timeToQN(p,tb) or -math.huge
 local hits=0
 -- 明确选中了片段就仅看所选，完全未选时才扫描时间选区。拒绝跨边界而不擅自截断延音或 CC。
 for i=0,(count>0 and count or R.CountMediaItems(p))-1 do
  local it=count>0 and R.GetSelectedMediaItem(p,i) or R.GetMediaItem(p,i)
  local x,y=bounds(p,it)
  if not range or (y>a+eps and x<b-eps) then
   local tr=R.GetMediaItemTrack(it)
   local guid=R.GetTrackGUID(tr)
   must(not range or (x>=a-eps and y<=b+eps),'「'..trname(tr)..'」跨过选区，请扩大选区或先手动切开')
   if not range then a=math.min(a,x);b=math.max(b,y) end
   must(y>x+eps,'存在长度为零的片段')
   if not scene.cells[guid] then scene.cells[guid]={};scene.order[#scene.order+1]=guid end
   local cell=scene.cells[guid]
   cell[#cell+1]={id=identity(it),at=x,len=y-x}
   hits=hits+1
   must(hits<=S.maxItems,'选区超过 256 个片段，请缩小范围')
  end
 end
 must(hits>0,'范围内没有选中的完整片段，请检查时间选区')
 scene.length_qn=b-a
 -- 音符、打击乐或音效单个可能短于一拍；只在演奏时要求足够长，打印和登记保留原长度。
 for _,cell in pairs(scene.cells) do for _,v in ipairs(cell) do v.off=math.max(v.at-a,0) end end
 return scene,hits
end
-- 按登记轨重新解析 GUID。重排轨道不失联，移动到其他轨不允许悄悄套用不同乐器和路由。
function A.index(p,b)
 local index,seen={},{}
 for _,g in ipairs(b.rows) do index[g]={items={},name='轨道已删除'} end
 for i=0,R.CountTracks(p)-1 do
  local tr=R.GetTrack(p,i)
  local g=R.GetTrackGUID(tr)
  local row=index[g]
  if row then
   must(not row.tr,'轨道标识重复，请核对工程')
   row.tr=tr;row.name=trname(tr)
   for j=0,R.CountTrackMediaItems(tr)-1 do
    local it=R.GetTrackMediaItem(tr,j)
    local id=identity(it)
    must(not seen[id],'片段标识重复，请核对工程')
    seen[id]=true;row.items[id]=it
   end
  end
 end
 return index
end
function A.issue(p,row,cell)
 if not row or not row.tr then return '源轨道已删除' end
 if R.GetMediaTrackInfo_Value(row.tr,'I_FREEMODE')~=0 then return '请先在普通轨道上合并自由位置或固定分轨' end
 if R.GetMediaTrackInfo_Value(row.tr,'C_LOCK')~=0 then return '源轨道已锁定' end
 for _,ref in ipairs(cell) do
  local it=row.items[ref.id]
  if not it then return '源片段已删除或换轨，请重新登记' end
  local start,finish=bounds(p,it)
  if math.abs(start-ref.at)>eps or math.abs(finish-start-ref.len)>eps then return '源位置或长度有变化，请重新登记' end
  if info(it,'C_LOCK')~=0 then return '源片段已锁定' end
  if not R.GetActiveTake(it) then return '源片段没有活动素材' end
 end
end
-- 取工程尾之后的整小节，主动留一个小节给尾音。显式鼠标定位则尊重实际编辑光标。
function A.tail(p)
 local endQN=R.TimeMap2_timeToQN(p,R.GetProjectLength(p))
 local _,a,b=R.TimeMap_QNToMeasures(p,endQN)
 local _,_,c=R.TimeMap_QNToMeasures(p,b+1e-5)
 return math.abs(a-endQN)<eps and b or c
end
-- 正式曲尾和工程尾是两个不同的落点。贴着正式段落续写时只进位至下一条小节线，
-- 若已经落在小节线上就接着写。实验副本仍走 A.tail，留足一小节的尾音缓冲。
function A.songTail(p,seconds)
 local q=R.TimeMap2_timeToQN(p,seconds)
 local _,a,b=R.TimeMap_QNToMeasures(p,q)
 return R.TimeMap2_QNToTime(p,math.abs(q-a)<eps and a or b)
end
-- 启动走带前只扫一遍媒体。原位试听和已存的整轮排练都要求每一段独占自己的时段，
-- 尤其要覆盖排练区生成后作者在其它轨道加进来的素材。只检查，不代为静音。
function A.exclusive(p,blocks)
 local windows={}
 for i,block in ipairs(blocks) do
  local ids={}
  for _,cell in pairs(block.cells) do for _,ref in ipairs(cell) do ids[ref.id]=true end end
  windows[i]={a=block.a,b=block.b,ids=ids}
 end
 for j=0,R.CountMediaItems(p)-1 do
  local it=R.GetMediaItem(p,j)
  if info(it,'B_MUTE')==0 then
   local x,y=bounds(p,it)
   for _,v in ipairs(windows) do
    if x<v.b-eps and y>v.a+eps then
     must(v.ids[identity(it)],'试听范围叠有其他素材，请检查时间线或重新准备排练')
    end
   end
  end
 end
end
-- 零副本试听只借用一段已经存在、完整且独占的工程时间。跨位置混搭或该段还有其他素材时，
-- 单纯跳转会听到错误组合；宁可让作者另建排练区，也不临时改静音、独奏、路由或录音预备。
function A.origin(p,b,scene)
 local index=A.index(p,b)
 local start
 for g,cell in pairs(scene.cells) do
  local why=A.issue(p,index[g],cell)
  must(not why,why)
  for _,ref in ipairs(cell) do
   local pos=ref.at-ref.off
   start=start or pos
   must(math.abs(pos-start)<eps,'混搭来自不同位置，请先准备 A/B 排练')
   must(info(index[g].items[ref.id],'B_MUTE')==0,'来源片段已静音，请先核对')
  end
 end
 must(start and start>=-eps,'没有完整的源位置')
 local block={a=start,b=start+scene.length_qn,length_qn=scene.length_qn,name=scene.name,cells=scene.cells}
 A.exclusive(p,{block})
 return block
end

-- 按 GUID 和排练标签双重核对，绝不批量删除原轨上的音频。即使已有新编辑，作者仍可
-- 显式选择将本轮副本统一静音，并以一个原生撤销块恢复。手工切开、移位或编组时拒绝接管。
function A.retire(p,blocks,index,apply)
 local targets={}
 -- 人手可能已把副本登记成正式素材。集中收回和本轮停用必须采用同一条保护规则，
 -- 不论 Undo 栈中是否还能找到创建排练的那次操作，都不能让它随排练一起被静音。
 local protected={}
 for _,scene in ipairs(S.read(p).scenes) do
  for _,cell in pairs(scene.cells) do for _,ref in ipairs(cell) do protected[ref.id]=true end end
 end
 for _,block in ipairs(blocks) do
  for guid,cell in pairs(block.cells) do
   local row=index[guid]
   local why=A.issue(p,row,cell)
   must(not why,why)
   for _,ref in ipairs(cell) do
    local it=row.items[ref.id]
    local _,flag=R.GetSetMediaItemInfo_String(it,'P_EXT:AngelPatternRehearsal1','',false)
    must(flag=='1' and info(it,'I_GROUPID')==0,'排练身份或编组已改变，请手动处理')
    if info(it,'B_MUTE')==0 then
     must(not protected[ref.id],'副本已登记为正式乐段，请在演奏页用集中收回跳过该片段')
     targets[#targets+1]=it
    end
   end
  end
 end
 must(#targets>0,'本轮排练副本都已静音')
 if not apply then return #targets end
 R.Undo_BeginBlock2(p)
 local ok,why=pcall(function()
  for _,it in ipairs(targets) do
   must(R.SetMediaItemInfo_Value(it,'B_MUTE',1) and info(it,'B_MUTE')~=0,'静音未生效')
  end
 end)
 if not ok then for _,it in ipairs(targets) do R.SetMediaItemInfo_Value(it,'B_MUTE',0) end end
 R.Undo_EndBlock2(p,'安格尔 · 停用本轮排练副本',-1)
 R.UpdateArrange()
 must(ok,why)
end
local function sourceChunk(it)
 local ok,s=R.GetItemStateChunk(it,'',false)
 must(ok and s and #s<4000000 and s:match('^%s*<ITEM') and s:match('>%s*$'),'片段过大或不完整，无法建立独立副本')
 -- 文件型 MIDI 的底层音符可能在 DAW 外共享。拒绝冒充独立草稿。嵌入 MIDI 另分配媒体池标识。
 must(not s:find('<SOURCE MIDIPOOL',1,true) and not s:match('<SOURCE MIDI%s+FILE%s'),'请先把文件型 MIDI 转成工程内片段')
 return s
end
local function independent(chunk)
 -- 仅替换结构行的标识。不能在整块里正则替换任意 GUID，否则可能改写路径、插件参数或备注。
 local keys={IGUID=true,GUID=true,POOLEDEVTS=true,FXID=true,EGUID=true}
 return (chunk:gsub('(\n[ \t]*)([%u_]+)([ \t]+)(%{[%x%-]+%})',function(prefix,key,space,g)
  return prefix..key..space..(keys[key] and R.genGuid() or g)
 end))
end
local function clear(p,row,left,right)
 for _,it in pairs(row.items) do
  local a,b=bounds(p,it)
  must(a>=right-eps or b<=left+eps,'「'..row.name..'」目标范围已有内容，请移动光标或改为追加到尾部')
 end
end
local function timing(p,ref,start,span)
 local at,final=R.TimeMap2_QNToTime(p,start),R.TimeMap2_QNToTime(p,start+span)
 local src=R.TimeMap2_QNToTime(p,ref.at)
 -- 音频、Take 速率、MIDI CC 与延音均按原位置读取。变速情况下不自动决定是否拉伸素材。
 for j=1,4 do
  local offset=span*j/4
  local x=R.TimeMap2_QNToTime(p,ref.at+offset)-src
  local y=R.TimeMap2_QNToTime(p,start+offset)-at
  must(math.abs(x-y)<1e-5,'源和目标速度不一致，请先选用相同速度，或另行渲染音频')
 end
 return at,final-at
end

-- 每个 section 包含一个已混合场景，可以指定 span 截短本轮演奏。所有边界都按四分音符计算，
-- 仅最后落地时转秒。先检查整段占用、内存与所有源，再创建第一个对象。
function A.prepare(p,b,sections,position,regions)
 local index=A.index(p,b)
 local cursor=position and R.TimeMap2_timeToQN(p,position) or A.tail(p)
 local batch={pieces={},blocks={},start=cursor,cuts=0,regions=regions}
 local chunks,total={},0
 for _,part in ipairs(sections) do
  local s=part.scene
  local length=part.span or s.length_qn
  must(length>eps and length<=s.length_qn+eps,'演奏时长无效')
  local block={a=cursor,b=cursor+length,name=s.name,cells={},length_qn=length}
  must(R.TimeMap2_QNToTime(p,block.b)<=86400*7,'目标位置超出可用范围')
  batch.blocks[#batch.blocks+1]=block
  for _,g in ipairs(b.rows) do
   local cell=s.cells[g]
   if cell then
    local row=index[g]
    local issue=A.issue(p,row,cell)
    must(not issue,'「'..row.name..'」'..(issue or ''))
    clear(p,row,block.a,block.b)
    for _,ref in ipairs(cell) do
     if ref.off<length-eps then
      local source=row.items[ref.id]
      if not chunks[ref.id] then chunks[ref.id]=sourceChunk(source) end
      local chunk=chunks[ref.id]
      total=total+#chunk
      must(#batch.pieces<1024 and total<=64000000,'一次最多写入 1024 个片段或 64 MB 状态，请分段进行')
      local start=cursor+ref.off
      local span=math.min(ref.len,length-ref.off)
      if span<ref.len-eps then batch.cuts=batch.cuts+1 end
      local at,seconds=timing(p,ref,start,span)
      batch.pieces[#batch.pieces+1]={track=row.tr,source=source,g=g,chunk=chunk,at=at,seconds=seconds,
       start=start,span=span,off=ref.off,block=block}
     end
    end
   end
  end
  cursor=block.b
 end
 must(#batch.pieces>0,'当前范围内没有可以写入的片段')
 batch.finish=cursor
 batch.from=R.TimeMap2_QNToTime(p,batch.start)
 batch.to=R.TimeMap2_QNToTime(p,cursor)
 -- 手选光标或曲尾时，目标轨即使空白，其他轨正在发声的排练片段也可能混进成品。
 -- 默认追加在工程尾的路径无需全局扫描。预览与确认共用此门禁，不自动移动或静音。
 if position then
  for i=0,R.CountMediaItems(p)-1 do
   local it=R.GetMediaItem(p,i)
   local at=info(it,'D_POSITION')
   if at<batch.to-eps and at+info(it,'D_LENGTH')>batch.from+eps and info(it,'B_MUTE')==0 then
    local _,tag=R.GetSetMediaItemInfo_String(it,'P_EXT:AngelPatternRehearsal1','',false)
    must(tag~='1','写入范围有正在发声的排练副本，请先停用或改选工程尾')
   end
  end
 end
 return batch
end
local function duplicate(piece,it,rehearsal)
 local function property(k,v)
  must(R.SetMediaItemInfo_Value(it,k,v),'无法设置副本属性 '..k)
 end
 must(R.SetItemStateChunk(it,independent(piece.chunk),false),'宿主拒绝写入副本')
 -- 成品导出检查使用原生片段扩展标记。普通变体与演奏回印必须显式解除继承的排练身份。
 local tag='P_EXT:AngelPatternRehearsal1'
 local _,was=R.GetSetMediaItemInfo_String(it,tag,'',false)
 if rehearsal or (was and was~='') then
  local flag=rehearsal and '1' or ''
  -- 删除扩展字段时部分宿主即使成功也返回 false，依据回读而非返回码判断。
  R.GetSetMediaItemInfo_String(it,tag,flag,true)
  local _,written=R.GetSetMediaItemInfo_String(it,tag,'',false)
  must((written or '')==flag,'排练标记未能核验')
 end
 -- 解除原编组和原选择。既不移动源片段，也不把新副本混入用户的当前多选。
 property('I_GROUPID',0)
 R.SetMediaItemSelected(it,false)
 property('D_POSITION',piece.at);property('D_LENGTH',piece.seconds)
 must(math.abs(info(it,'D_POSITION')-piece.at)<eps and math.abs(info(it,'D_LENGTH')-piece.seconds)<eps,
      '副本位置或时长回读失败')
 local id=identity(it)
 must(id~=identity(piece.source) and R.CountTakes(it)==R.CountTakes(piece.source),'副本身份或 Take 数不一致')
 for n=0,R.CountTakes(it)-1 do
  local ta,tb=R.GetTake(piece.source,n),R.GetTake(it,n)
  if ta and R.TakeIsMIDI(ta) then
   local _,uid=R.GetSetMediaItemTakeInfo_String(ta,'GUID','',false)
   local _,uid2=R.GetSetMediaItemTakeInfo_String(tb,'GUID','',false)
   local ok,a,c,t=R.MIDI_CountEvts(ta)
   local ok2,a2,c2,t2=R.MIDI_CountEvts(tb)
   must(uid~=uid2 and ok and ok2 and a==a2 and c==c2 and t==t2,'MIDI 副本未独立或事件丢失')
  end
 end
 local cells=piece.block.cells
 cells[piece.g]=cells[piece.g] or {}
 local refs=cells[piece.g]
 refs[#refs+1]={id=id,at=piece.start,off=piece.off,len=piece.span}
end
-- 单次编辑只创建媒体和可选区域。若任何一项失败，按逆序删除本次新对象，
-- 不调用全局 Undo，避免撤销到用户手动操作。after 仅用于登记成功的独立变体。
function A.commit(p,batch,label,after)
 must(R.EnumProjects(-1,'')==p and R.GetPlayStateEx(p)==0,'写入前请切回原工程并停止走带')
 local created,regions={},{}
 R.Undo_BeginBlock2(p)
 R.PreventUIRefresh(1)
 local ok,why=pcall(function()
  for _,piece in ipairs(batch.pieces) do
   local it=must(R.AddMediaItemToTrack(piece.track),'无法创建片段')
   created[#created+1]={tr=piece.track,item=it}
   duplicate(piece,it,batch.rehearsal)
  end
  if batch.regions then
   for _,block in ipairs(batch.blocks) do
    local id=R.AddProjectMarker2(p,true,R.TimeMap2_QNToTime(p,block.a),R.TimeMap2_QNToTime(p,block.b),block.name,-1,0)
    must(id and id>=0,'无法建立段落区域')
    regions[#regions+1]=id
   end
  end
  if after then after(batch.blocks) end
 end)
 local recovered=true
 if not ok then
  local function undo(fn,...)
   local called,result=pcall(fn,...)
   if not called or not result then recovered=false end
  end
  for i=#regions,1,-1 do undo(R.DeleteProjectMarker,p,regions[i],true) end
  for i=#created,1,-1 do undo(R.DeleteTrackMediaItem,created[i].tr,created[i].item) end
 end
 R.PreventUIRefresh(-1)
 R.Undo_EndBlock2(p,ok and label or '安格尔 · 乐段复制未完成',-1)
 R.UpdateArrange()
 if not ok then
  error(recovered and (tostring(why)..'，已移除本次新增内容') or '副本回退未完成，请先核对撤销历史',0)
 end
 return batch.blocks
end
-- 仅人手点击后选择真实时间线对象。送编曲需要轨道、片段和源时间范围三个条件同时满足。
-- 查到所有 GUID 后才替换原选择，绝不通过选择整轨或同名区域来推定哪些片段属于排练。
function A.select(p,blocks,rehearsal)
 must(R.EnumProjects(-1,'')==p and R.GetPlayStateEx(p)==0,'请在停止状态选择')
 local ids,items,tracks={}, {},{}
 local expected=0
 if blocks then
  for _,block in ipairs(blocks) do
   for _,cell in pairs(block.cells) do
    for _,clip in ipairs(cell) do
     ids[clip.id]=true;expected=expected+1
    end
   end
  end
 end
 for i=0,R.CountMediaItems(p)-1 do
  local it=R.GetMediaItem(p,i)
  local found=ids[identity(it)]
  if rehearsal then
   local _,v=R.GetSetMediaItemInfo_String(it,'P_EXT:AngelPatternRehearsal1','',false)
   found=v=='1'
  end
  if found then
   items[#items+1]=it
   tracks[R.GetMediaItemTrack(it)]=true
  end
 end
 must(#items>0 and (rehearsal or #items==expected),'找不到完整的落地片段，请检查时间线')
 R.SelectAllMediaItems(p,false)
 for _,it in ipairs(items) do R.SetMediaItemSelected(it,true) end
 if not rehearsal then
  local first=next(tracks)
  R.SetOnlyTrackSelected(first)
  for tr in pairs(tracks) do R.SetTrackSelected(tr,true) end
  local start=R.TimeMap2_QNToTime(p,blocks[1].a)
  local finish=R.TimeMap2_QNToTime(p,blocks[#blocks].b)
  R.GetSet_LoopTimeRange2(p,true,false,start,finish,false)
  R.SetEditCurPos2(p,start,true,false)
 end
 R.UpdateArrange()
 return true,('已选中 %d 个%s片段'):format(#items,rehearsal and '排练' or '组合')
end
return A
