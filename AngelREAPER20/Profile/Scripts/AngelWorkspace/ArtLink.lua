-- 安格尔管弦面板 · 多轨技法预检，仅供 Reaticulate 0.5.13 适配层调用。
-- 只读取当前工程的选择、库元数据与选中音符。禁止调用 presync、改轨道选择或重写 PC。
-- 在 管弦模板 第 63/65 轨共同写入 PC 23，原版会发同一程序号、产生相反音程。
-- 同一行的显示对象在不同轨道间共享，计算另一轨时一定要新建临时描述，参见 Proof/before.log。
local R,Json,DB,X=reaper,__mod_lib_json,__mod_reabank,__mod_rfx
local mod={}

-- 二进制旧数据需要经过原程序的迁移。预检只认已验证的 v2 JSON，不在绘制路径迁移。
-- 以 JSFX 是否存在作为前置条件，避免仅凭已经过期的扩展数据认定一轨参与联动。
local function routes(t)
 local index=X.get(t)
 if not index or index<0 then return false end
 local ok,s=R.GetSetMediaTrackInfo_String(t,'P_EXT:reaticulate','',false)
 if not ok or s:sub(1,1)~='2' then return nil end
 local good,data=pcall(Json.decode,s:sub(2))
 if good and type(data)=='table' and type(data.banks)=='table' then return data.banks end
end

-- 返回需预检的轨道集合。普通点击由选择决定；右键、双击与长按还可能命中
-- MIDI 编辑器中的可编辑 take。选中音符优先写入时，Reaticulate 可能回退到所选轨道，
-- 因此写入检查取两者并集。不扫描未打开的 MIDI 对象，也不改变编辑器或轨道焦点。
local function targets(source,includeNotes)
 local list,seen={},{[source]=true}
 local function add(t)
  if t and not seen[t] and R.ValidatePtr2(0,t,'MediaTrack*') then
   seen[t]=true
   list[#list+1]=t
  end
 end
 for i=0,R.CountSelectedTracks(0)-1 do add(R.GetSelectedTrack(0,i)) end
 local fromEditor=false
 if includeNotes and app.config.art_insert_at_selected_notes and R.MIDIEditor_EnumTakes then
  local editor=R.MIDIEditor_GetActive()
  if editor then
   for i=0,R.CountMediaItems(0) do
    local tk=R.MIDIEditor_EnumTakes(editor,i,true)
    if not tk or not R.ValidatePtr2(0,tk,'MediaItem_Take*') then break end
    if R.TakeIsMIDI(tk) and R.MIDI_EnumSelNotes(tk,-1)>=0 then
     local track=R.GetMediaItemTake_Track(tk)
     if track~=source then fromEditor=true end
     add(track)
    end
   end
  end
 end
 return list,fromEditor
end

-- 小提琴与大提琴的模板例外由 ArtProof 统一判定。遵守原程序按源通道和库顺序
-- 找第一个匹配 PC 的规则，17 表示任意通道。遇到未知格式保留“不确定”提示。
local function destination(target,channel,pc,describe,meter)
 if not target.routes then return nil,'库信息不全' end
 for _,route in ipairs(target.routes) do
  if type(route)~='table' then return nil,'库格式未知' end
  if route.src==17 or route.src==channel then
   local bank=route.t=='g' and DB.get_bank_by_guid(route.v)
   if not bank then return nil,'库未识别' end
   local art=bank:get_articulation_by_program(pc)
   if art then
    local copy=describe(art,bank)
    meter.annotate(copy,art,bank)
    meter.review(copy,target.name,target.kontakt,false,target.ctx)
    return copy
   end
  end
 end
 return nil,'无对应程序'
end

-- 创建窗口私有的检查器。缓存键包含工程、轨道身份、通道和库分配。外部状态可能变化，
-- 鼠标动作前始终重新检查目标，不直接相信上一次屏幕刷新时的绿灯。
function mod.new(describe,meter)
 local self={count=0,risks=0,issues={},allow=false}
 function self:update(source,banks,channel,includeNotes,force)
  if not source or not R.ValidatePtr2(0,source,'MediaTrack*') then return end
  local tracks,editor=targets(source,includeNotes)
  local session={tostring(R.EnumProjects(-1,'')),tostring(source),tostring(channel)}
  for _,track in ipairs(tracks) do session[#session+1]=tostring(track) end
  local key=table.concat(session,'|')
  local stamp=R.GetProjectStateChangeCount(0)
  if not force and key==self.key and stamp==self.stamp and editor==self.editor then return false end
  local list={}
  for _,track in ipairs(tracks) do
   local meta=routes(track)
   if meta~=false then
    local _,name=R.GetTrackName(track)
    local fx=meter.inspect(track)
    local ctx=meter.identity.resolve(track,fx)
    -- 非选中轨道只有通过编辑器的选音写入路径才可能受影响，左键和 Alt 光标写入要豁免。
    list[#list+1]={name=name,ctx=ctx,kontakt=fx.fx~=nil,routes=meta,editorOnly=not R.IsTrackSelected(track),
                  number=math.floor(R.GetMediaTrackInfo_Value(track,'IP_TRACKNUMBER'))}
   end
  end
  local n,risk,explain=0,{},{}
  -- 原程序把界面地址相同的 bank 复用于不同轨道。记录实际读取的映射，确保已放行
  -- 的组内再修改库或改轨名也会失效，即使正好仍产生同一句冲突摘要。
  local routing={}
  for _,target in ipairs(list) do
   routing[#routing+1]=target.ctx.signature
   if target.routes then
    for _,item in ipairs(target.routes) do
     if type(item)=='table' then
      routing[#routing+1]=tostring(item.v)..'/'..tostring(item.src)..'/'..tostring(item.dst)..'/'..tostring(item.dstbus)
     end
    end
   end
  end
  if #list>0 then
   local _,sourceName=R.GetTrackName(source)
   local srcInfo=meter.inspect(source)
   local srcCtx=meter.identity.resolve(source,srcInfo)
   self.sourceName,self.kontakt=sourceName,srcInfo.fx~=nil
   -- 轨名可改，且异名提示不一定会改变；把实例、通道路由和人工绑定一起纳入放行有效期。
   routing[#routing+1]=srcCtx.signature
   for _,bank in ipairs(banks) do
    routing[#routing+1]=tostring(bank.guid)..'/'..sourceName
    local src=bank:get_src_channel(channel)
    for _,art in ipairs(bank.articulations) do
     -- 原表开关仅改变显示。多轨比较仍使用该模板的实际技法，避免因切回原名漏报。
     local current=describe(art,bank)
     meter.annotate(current,art,bank)
     meter.review(current,self.sourceName,self.kontakt,false,srcCtx)
     -- 一次选择中可能同时出现可放行的“异名”和不可放行的“音区”。只记录首次冲突
     -- 会导致后续硬性保护失效。按用途分别保留选轨检查与编辑器合并检查的最高风险。
     local click,write
     for _,dest in ipairs(list) do
      local other,why=destination(dest,src,art.program,describe,meter)
      local reason,kind
      if not other then
       kind,reason='待核',dest.name..' · '..why
      elseif other.risk or current.risk then
       kind,reason='音区',(other.risk and dest.name or self.sourceName)..' · 可能触发演奏音'
      elseif other.invalid or current.invalid then
       kind,reason='待核',dest.name..' · 需核对输出'
      elseif other.pending or current.pending then
       kind,reason='待核',dest.name..' · '..(other.reason or current.reason)
      elseif other.name~=current.name then
       kind,reason='异名',dest.name..' · '..(other.zh or other.name)
      end
      if reason then
       local short=reason:gsub('^.- · ',''):gsub('^热键 · ','')
       local who=(kind=='音区' and current.risk) and '本轨' or (dest.number..' 轨')
       local item={tag=kind,reason=reason,tip=who..' · '..short,editorOnly=dest.editorOnly,
                   severity=kind=='音区' and 3 or kind=='待核' and 2 or 1}
       if not dest.editorOnly and (not click or click.severity<item.severity) then click=item end
       if not write or write.severity<item.severity then write=item end
       explain[#explain+1]=art.program..'='..reason..tostring(dest.editorOnly)
      end
     end
     if write then
      n=n+1
      risk[art]={tag=write.tag,reason=write.reason,tip=write.tip,editorOnly=write.editorOnly,click=click,write=write}
     end
    end
   end
  end
  -- 放行仅对当前选择和当前冲突清单有效，换轨、换通道或出现新目标后自动恢复保护。
  local signature=key..'|'..tostring(editor)..'|'..table.concat(routing,';')..'|'..table.concat(explain,';')
  if signature~=self.signature then self.allow=false end
  self.signature,self.key,self.stamp=signature,key,stamp
  self.count,self.editor,self.risks,self.issues=#list+1,editor,n,risk
  return true
 end
 return self
end
return mod
