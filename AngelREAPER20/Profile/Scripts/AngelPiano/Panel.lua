-- 安格尔钢琴窗 · 工具栏入口，MIDI 编辑器分区 32060。每次点击重新读取焦点和选区。
-- 本模块负责菜单、宿主边界与单次撤销。变换算法独立于宿主，见 Transform.lua 和 QA/notes.lua。
local r=reaper
local T=dofile(r.GetResourcePath()..'/Scripts/AngelPiano/Transform.lua')
local function hint(s)
  local x,y=r.GetMousePosition()
  r.TrackCtl_SetToolTip('安格尔 · '..tostring(s),x+12,y+18,true)
end

-- 每个叶节点含短标题、算法标识及参数。菜单用原生 DPI 和键盘导航，无常驻 defer 或悬浮窗。
local times={
  {'量化到网格 · 100%','quantize',1},{'柔和量化 · 50%','quantize',.5},
  {'连音到下一组','connect'},{'同音粘合','glue'},
  {'按网格切片','chop',0},{'二等分','chop',2},{'三等分','chop',3},{'四等分','chop',4},
  {'音长 · 一格','span',0},{'音长 · 50%','span',.5},{'音长 · 90%','span',.9},{'音长 · 150%','span',1.5},
  {'时间弯曲 · 前疏后密','warp',.75},{'时间弯曲 · 前密后疏','warp',1.35},{'时间反转','reverse'}
}
local chords={
  {'上行琶音','arp',1},{'下行琶音','arp',-1},{'往返琶音','arp',2},
  {'上扫 · 慢','strum',1/16},{'上扫 · 快','strum',1/32},{'下扫 · 快','strum',-1/32},
  {'上方倚音','ornament',2},{'下方倚音','ornament',-1},{'双击装饰 · Flam','flam'},
  {'重组 · 音高力度后移一位','rotate',1},{'重组 · 音高力度前移一位','rotate',-1}
}
local pitches={
  {'升八度','shift',12},{'降八度','shift',-12},{'升半音','shift',1},{'降半音','shift',-1},
  {'上下翻转','flip'},{'印章 · 大三和弦','stamp',{0,4,7}},{'印章 · 小三和弦','stamp',{0,3,7}},
  {'印章 · 属七和弦','stamp',{0,4,7,10}},{'印章 · 大七和弦','stamp',{0,4,7,11}},
  {'印章 · 小七和弦','stamp',{0,3,7,10}},{'印章 · 纯五度','stamp',{0,7}}
}
local dynamics={
  {'渐强 · 55 → 110','velocity','up'},{'渐弱 · 110 → 55','velocity','down'},
  {'拱形 · 64 → 110 → 64','velocity','arch'},{'固定力度 · 80','velocity',80},
  {'固定力度 · 100','velocity',100},{'力度随机 ±3','random',3},{'力度随机 ±6','random',6},{'力度随机 ±12','random',12}
}
local expression={
  {'下方滑入 · 2 半音','glide',-2},{'上方滑入 · 2 半音','glide',2},
  {'颤音 LFO · 每拍 2 周期','lfo',2},{'颤音 LFO · 每拍 4 周期','lfo',4}
}
local sections={{'节奏与音长',times},{'琶音与装饰',chords},{'音高与和弦印章',pitches},{'力度塑形',dynamics},{'逐音弯音 · MPE',expression}}
local shortcuts={Quantize=times[1],Connect=times[3],Glue=times[4],Chop=times[5],Arp=chords[1],
  Strum=chords[5],Humanize=dynamics[7],Flip=pitches[5],OctUp=pitches[1],OctDown=pitches[2]}

-- 入口保留单键直达。参数窗也能从任一工具按 Shift 点开；直接动作可选择一律先预览。
local function menu(key)
  if shortcuts[key] then return shortcuts[key] end
  local titles,choices={},{}
  if key=='Tools' then
    titles[1]='参数与试听…'
    choices[1]={'参数与试听','review'}
    local preview=r.GetExtState('Angel.Piano','preview')=='1'
    titles[2]=(preview and '!' or '')..'工具按钮先预览'
    choices[2]={'先预览','preference'}
  end
  for _,section in ipairs(sections) do
    if key=='Tools' or section[2]==dynamics then
      if key=='Tools' then titles[#titles+1]='>'..section[1] end
      for i,entry in ipairs(section[2]) do
        titles[#titles+1]=(key=='Tools' and i==#section[2] and '<' or '')..entry[1]
        choices[#choices+1]=entry
      end
    end
  end
  gfx.x,gfx.y=r.GetMousePosition()
  return choices[gfx.showmenu(table.concat(titles,'|'))]
end

-- 外层能从 QA 直接注入一个已选菜单项。所有限制仍执行，不能用测试入口跳过选区或录音保护。
local function prepare(ed,take,entry,range,expected)
  if r.MIDIEditor_GetActive()~=ed or r.MIDIEditor_GetTake(ed)~=take or not r.ValidatePtr2(0,take,'MediaItem_Take*') then
    return false,'活动片段已切换，请重新选择。'
  end
  if r.GetPlayState()&4~=0 then return false,'录音期间暂停音符编辑。' end
  local item=r.GetMediaItemTake_Item(take)
  if not item or r.GetMediaItemInfo_Value(item,'C_LOCK')&1~=0 then return false,'片段已锁定。' end
  local start=r.GetMediaItemInfo_Value(item,'D_POSITION')
  local stop=start+r.GetMediaItemInfo_Value(item,'D_LENGTH')
  local qn=r.MIDI_GetProjQNFromPPQPos(take,0)
  local quarter=r.MIDI_GetPPQPosFromProjQN(take,qn+1)
  local step,swing=r.MIDI_GetGrid(take)
  local left=r.MIDI_GetPPQPosFromProjTime(take,start)
  local right=r.MIDI_GetPPQPosFromProjTime(take,stop)
  local len=r.BR_GetMidiSourceLenPPQ and r.BR_GetMidiSourceLenPPQ(take) or right
  if r.GetMediaItemInfo_Value(item,'B_LOOPSRC')==1 and (not r.BR_GetMidiSourceLenPPQ or right>len+.5 or left<-.5) then
    return false,'该片段在循环复用 MIDI 源，请先将目标循环独立成片段。'
  end
  if not step or step<=0 or quarter<1 then return false,'无法读取当前钢琴窗网格。' end
  local cfg={quarter=quarter,grid=step*quarter,swing=swing,left=math.floor(left+.5),
    right=math.floor(math.min(right,len)+.5),range=range,
    measure=function(ppq) return r.MIDI_GetPPQPos_StartOfMeasure(take,ppq) end}
  local read,bytes=r.MIDI_GetAllEvts(take,'')
  if not read then return false,'无法读取 MIDI。' end
  if expected and expected~=bytes then return false,'音符或选区已变，请重新打开变换。' end
  return {item=item,bytes=bytes,cfg=cfg}
end

-- 只接受当前取样或同一次试听的原始字节。随机力度等不可重算，写入时沿用用户实际听到的 B。
local function execute(ed,take,entry,range,ref,preview)
  local info,reason=prepare(ed,take,entry,range,ref)
  if not info then return false,reason end
  local item,bytes,cfg=info.item,info.bytes,info.cfg
  local ok,draft,count=pcall(T.build,bytes,entry[2],entry[3],cfg)
  if preview then
    if not ok or type(preview)~='string' then return false,'变换已失效，请重新预听。' end
    draft=preview
  end
  if not ok then return false,draft end
  if draft==bytes then return false,'选区已经符合该操作，或缺少可处理的音符组合。' end

  -- 读回检查后再结束撤销块。失败时恢复原始字节，避免留下半套 CC、串音或丢失原释放力度。
  r.Undo_BeginBlock2(0)
  local wrote,err=pcall(function()
    assert(r.MIDI_SetAllEvts(take,draft),'写入失败')
    local good,actual=r.MIDI_GetAllEvts(take,'')
    assert(good and actual==draft,'宿主读回校验失败')
  end)
  if not wrote then
    local restored=r.MIDI_SetAllEvts(take,bytes)
    if not restored then err='恢复失败，请立即撤销。' end
  end
  r.Undo_EndBlock2(0,'安格尔钢琴窗 · '..entry[1],4)
  r.UpdateItemInProject(item)
  if not wrote then return false,err end
  return true,count
end

return function(key,selected,range)
  -- 没有开启编辑器和菜单取消都不制造撤销记录。每次点击只作用于当前 take。
  if not selected then r.defer(function() end) end
  local ed=r.MIDIEditor_GetActive()
  local take=ed and r.MIDIEditor_GetTake(ed)
  if not take or not r.TakeIsMIDI(take) then return hint('请先打开 MIDI 钢琴窗。') end
  local entry=selected or menu(key)
  if not entry then return end
  if not selected then
    local prefer=r.GetExtState('Angel.Piano','preview')=='1'
    if entry[2]=='preference' then
      r.SetExtState('Angel.Piano','preview',prefer and '0' or '1',true)
      return hint(prefer and '已恢复单击应用' or '已开启按钮预览')
    end
    local shift=r.JS_Mouse_GetState and r.JS_Mouse_GetState(8)==8
    if entry[2]=='review' or prefer or shift then
      if not r.ImGui_CreateContext then return hint('参数试听需要 ReaImGui') end
      local info,why=prepare(ed,take,entry)
      if not info then return hint(why) end
      local open=dofile(r.GetResourcePath()..'/Scripts/AngelPiano/Review.lua')
      return open(ed,take,info,entry,sections,T,execute,hint)
    end
  end
  if not range and (entry[2]=='glide' or entry[2]=='lfo') then
    local confirmed,value=r.GetUserInputs('逐音弯音 · 仅成员通道 2–16',1,'乐器弯音范围（±半音）','48')
    if not confirmed then return end
    range=tonumber(value)
    if not range or range<1 or range>96 then return hint('请填写 1–96 半音。') end
  end
  local ok,msg=execute(ed,take,entry,range)
  if not selected and not ok then hint(msg) end
  return ok,msg
end
