-- Angel Deck host engine.  The module deliberately keeps all REAPER calls here.
local E = {}
local R = reaper

local function fail(message) return nil, message end
local function valid_guid(g) return type(g) == 'string' and g ~= '' end
local function project() return 0 end
local function recording()
  local ok, state = pcall(R.GetPlayState)
  return ok and type(state) == 'number' and (state & 4) ~= 0
end
local function protected_edit()
  if recording() then return fail('录音进行中，已保护工程') end
  if R.GetGlobalAutomationOverride and R.GetGlobalAutomationOverride() >= 2 then
    return fail('全局自动化模式不安全，已拒绝编辑')
  end
  local count = R.CountTracks(project())
  for i = 0, count - 1 do
    local t = R.GetTrack(project(), i)
    local mode = R.GetMediaTrackInfo_Value(t, 'I_AUTOMODE')
    if mode and mode ~= 0 and mode ~= 1 then
      return fail('轨道自动化模式不安全，已拒绝编辑')
    end
  end
  return true
end
local function with_edit(label, body, guard)
  if guard ~= false then
    local ok, err = protected_edit()
    if not ok then return nil, err end
  elseif recording() then
    return nil, '录音进行中，已保护工程'
  end
  local began, refresh = false, false
  local result, message
  local function cleanup()
    if refresh then pcall(R.PreventUIRefresh, -1) end
    if began then pcall(R.Undo_EndBlock2, project(), label, -1) end
  end
  local worked, value, why = xpcall(function()
    R.Undo_BeginBlock2(project())
    began = true
    R.PreventUIRefresh(1)
    refresh = true
    return body()
  end, debug.traceback)
  cleanup()
  if not worked then return fail('工程编辑异常：' .. tostring(value)) end
  if value == nil then return nil, why end
  result, message = value, why
  return result, message
end
local function track_by_guid(guid)
  if not valid_guid(guid) then return nil end
  for i = 0, R.CountTracks(project()) - 1 do
    local t = R.GetTrack(project(), i)
    if R.GetTrackGUID(t) == guid then return t end
  end
  return nil
end
local function name_of(t)
  local ok, name = R.GetSetMediaTrackInfo_String(t, 'P_NAME', '', false)
  if not ok or name == '' then name = 'Track ' .. tostring((R.GetMediaTrackInfo_Value(t, 'IP_TRACKNUMBER') or 0)) end
  return name
end

function E.tracks()
  local out = {}
  for i = 0, R.CountTracks(project()) - 1 do
    local t = R.GetTrack(project(), i)
    out[#out + 1] = { id = R.GetTrackGUID(t), name = name_of(t), n = i + 1,
      automode = math.floor(R.GetMediaTrackInfo_Value(t, 'I_AUTOMODE') or 0),
      swatch = math.floor(R.GetMediaTrackInfo_Value(t, 'I_CUSTOMCOLOR') or 0),
      height = math.floor(R.GetMediaTrackInfo_Value(t, 'I_HEIGHTOVERRIDE') or -1),
      muted = (R.GetMediaTrackInfo_Value(t, 'B_MUTE') or 0) ~= 0,
      solo = (R.GetMediaTrackInfo_Value(t, 'I_SOLO') or 0) ~= 0 }
  end
  return out
end

function E.selected()
  local t = R.GetSelectedTrack(project(), 0)
  return t and R.GetTrackGUID(t) or nil
end
function E.resolve(id) return track_by_guid(id) end
function E.select(id)
  local t = track_by_guid(id)
  if not t then return fail('找不到目标轨道') end
  R.SetOnlyTrackSelected(t)
  return R.GetSelectedTrack(project(), 0) == t and true or fail('选轨回读失败')
end
function E.level(id)
  local t = track_by_guid(id)
  if not t then return fail('找不到目标轨道') end
  local gain = R.GetMediaTrackInfo_Value(t, 'D_VOL') or 0
  local db = gain <= 0 and -math.huge or 20 * math.log(gain, 10)
  local solo = (R.GetMediaTrackInfo_Value(t, 'I_SOLO') or 0) ~= 0
  return db, R.GetMediaTrackInfo_Value(t, 'D_PAN') or 0,
    (R.GetMediaTrackInfo_Value(t, 'B_MUTE') or 0) ~= 0,
    solo
end

function E.set(id, key, value)
  local t = track_by_guid(id)
  if not t then return fail('找不到目标轨道') end
  if key ~= 'db' and key ~= 'pan' and key ~= 'mute' and key ~= 'solo' and key ~= 'name' and key ~= 'automode' and key ~= 'color' and key ~= 'height' then
    return fail('不支持的轨道字段')
  end
  if key == 'automode' and (type(value) ~= 'number' or value < 0 or value > 5) then return fail('自动化模式必须是 0–5') end
  if key == 'color' and (type(value) ~= 'number' or value < 0 or value > 0xFFFFFF) then return fail('颜色必须是 0（默认）或 0xRRGGBB') end
  if key == 'height' and (type(value) ~= 'number' or value < -1 or value > 400) then return fail('轨道高度必须是 -1（自动）或 24–400') end
  if (key == 'mute' or key == 'solo') and type(value) ~= 'boolean' then return fail('静音和独奏必须是布尔值') end
  if key == 'name' and type(value) ~= 'string' then return fail('轨道名称必须是字符串') end
  if (key == 'db' or key == 'pan') and (type(value) ~= 'number' or value ~= value or value == math.huge or value == -math.huge) then return fail('数值无效') end
  if key == 'pan' and (value < -1 or value > 1) then return fail('声像必须在 -1 到 1 之间') end
  return with_edit('安格尔：修改轨道', function()
    local ok
    if key == 'db' then ok = R.SetMediaTrackInfo_Value(t, 'D_VOL', value == -math.huge and 0 or 10 ^ (value / 20))
    elseif key == 'pan' then ok = R.SetMediaTrackInfo_Value(t, 'D_PAN', value)
    elseif key == 'mute' then ok = R.SetMediaTrackInfo_Value(t, 'B_MUTE', value and 1 or 0)
    elseif key == 'solo' then ok = R.SetMediaTrackInfo_Value(t, 'I_SOLO', value and 2 or 0)
    elseif key == 'automode' then ok = R.SetMediaTrackInfo_Value(t, 'I_AUTOMODE', math.floor(value))
    elseif key == 'height' then ok = R.SetMediaTrackInfo_Value(t, 'I_HEIGHTOVERRIDE', value < 0 and 0 or value)
    elseif key == 'color' then
      local col = 0
      if value > 0 then
        local rr = math.floor(value / 65536) % 256
        local gg = math.floor(value / 256) % 256
        local bb = value % 256
        col = R.ColorToNative(rr, gg, bb) | 0x1000000
      end
      ok = R.SetMediaTrackInfo_Value(t, 'I_CUSTOMCOLOR', col)
    else ok = R.GetSetMediaTrackInfo_String(t, 'P_NAME', value, true) end
    if not ok then return fail('宿主拒绝写入') end
    local actual = key == 'name' and name_of(t) or E.level(id)
    if key == 'name' then return actual == value and true or fail('轨道名称回读失败') end
    if key == 'db' then return math.abs((actual or 0) - value) < 0.01 and true or fail('音量回读失败') end
    if key == 'pan' then return math.abs((select(2, E.level(id)) or 0) - value) < 0.0001 and true or fail('声像回读失败') end
    if key == 'automode' then
      return math.floor(R.GetMediaTrackInfo_Value(t, 'I_AUTOMODE') or -1) == math.floor(value) and true or fail('自动化模式回读失败')
    end
    if key == 'height' then
      local want = value < 0 and 0 or value
      local got = R.GetMediaTrackInfo_Value(t, 'I_HEIGHTOVERRIDE') or 0
      if R.TrackList_AdjustWindows then R.TrackList_AdjustWindows(false) end
      R.UpdateArrange()
      return math.abs(got - want) < 0.5 and true or fail('轨道高度回读失败')
    end
    if key == 'color' then
      local got = math.floor(R.GetMediaTrackInfo_Value(t, 'I_CUSTOMCOLOR') or 0)
      if value == 0 then return got == 0 and true or fail('颜色清除失败') end
      return got ~= 0 and true or fail('颜色回读失败')
    end
    local field = key == 'mute' and 'B_MUTE' or 'I_SOLO'
    if (R.GetMediaTrackInfo_Value(t, field) ~= 0) ~= value then return fail('状态回读失败') end
    return true
  end, key ~= 'automode' and key ~= 'color' and key ~= 'height')
end

function E.sends(id)
  local t = track_by_guid(id)
  if not t then return fail('找不到目标轨道') end
  local out = {}
  for i = 0, R.GetTrackNumSends(t, 0) - 1 do
    local _,label = R.GetTrackSendName(t, i, '')
    local dst = R.GetTrackSendInfo_Value(t, 0, i, 'P_DESTTRACK')
    local a,b=R.GetTrackSendInfo_Value(t,0,i,'I_SRCCHAN'),R.GetTrackSendInfo_Value(t,0,i,'I_DSTCHAN')
    local muted=R.GetTrackSendInfo_Value(t,0,i,'B_MUTE')~=0
    local vol=R.GetTrackSendInfo_Value(t,0,i,'D_VOL') or 1
    local pan=R.GetTrackSendInfo_Value(t,0,i,'D_PAN') or 0
    local db=vol>0 and 20*math.log(vol,10) or -math.huge
    local panstr=math.abs(pan)<0.005 and 'C' or ('%s%.0f%%'):format(pan<0 and 'L' or 'R',math.abs(pan)*100)
    local channels=a==0 and (b==0 or b==2 or b==4 or b==6) and ('  1/2 → '..(b+1)..'/'..(b+2)) or '  [复杂映射]'
    local mode=math.floor(R.GetTrackSendInfo_Value(t,0,i,'I_SENDMODE') or 0)
    local modename=mode==1 and 'Pre-FX' or mode==3 and 'Post-FX' or mode==0 and '' or ('M'..mode)
    out[#out+1]={label=(label or '发送')..channels,muted=muted,db=db,pan=pan,panstr=panstr,mode=mode,modename=modename,
      ref={source=id,index=i,dst=dst and R.GetTrackGUID(dst),a=a,b=b,muted=muted,db=db,pan=pan,mode=mode}}
  end
  return out
end
function E.sendMute(ref)
  if type(ref) ~= 'table' or not valid_guid(ref.source) or type(ref.index) ~= 'number' then return fail('发送引用无效') end
  local t = track_by_guid(ref.source)
  if not t or ref.index < 0 or ref.index >= R.GetTrackNumSends(t, 0) then return fail('发送已失效') end
  local found=0
  for _,row in ipairs(E.sends(ref.source)) do
    local other=row.ref
    if other.dst==ref.dst and other.a==ref.a and other.b==ref.b then
      if other.index~=ref.index or other.muted~=ref.muted then return fail('发送已变化') end
      found=found+1
    end
  end
  if found~=1 or not ref.dst then return fail('无法唯一识别发送') end
  return with_edit('安格尔：切换发送静音', function()
    local old = R.GetTrackSendInfo_Value(t, 0, ref.index, 'B_MUTE') or 0
    local ok = R.SetTrackSendInfo_Value(t, 0, ref.index, 'B_MUTE', old == 0 and 1 or 0)
    if not ok then return fail('发送静音写入失败') end
    local got = R.GetTrackSendInfo_Value(t, 0, ref.index, 'B_MUTE') or 0
    return (got ~= 0) == (old == 0) and true or fail('发送静音回读失败')
  end)
end

local function verifySend(ref)
  local t=track_by_guid(ref.source)
  if not t or ref.index<0 or ref.index>=R.GetTrackNumSends(t,0) then return nil,'发送已失效' end
  local found=0
  for _,row in ipairs(E.sends(ref.source)) do
    local o=row.ref
    if o.dst==ref.dst and o.a==ref.a and o.b==ref.b then
      if o.index~=ref.index or o.muted~=ref.muted then return nil,'发送已变化' end
      found=found+1
    end
  end
  if found~=1 or not ref.dst then return nil,'无法唯一识别发送' end
  return t
end
function E.sendSet(ref,key,value)
  if type(ref)~='table' or type(value)~='number' or value~=value then return fail('发送参数无效') end
  if key~='db' and key~='pan' then return fail('不支持的发送参数') end
  if key=='pan' and (value<-1 or value>1) then return fail('声像必须在 -1 到 1 之间') end
  if key=='db' and (value<-150 or value>12) then return fail('发送增益超出范围') end
  local t,why=verifySend(ref)
  if not t then return fail(why) end
  return with_edit('安格尔：调整发送',function()
    local ok
    if key=='db' then ok=R.SetTrackSendInfo_Value(t,0,ref.index,'D_VOL',value==-math.huge and 0 or 10^(value/20))
    else ok=R.SetTrackSendInfo_Value(t,0,ref.index,'D_PAN',value) end
    if not ok then return fail('发送写入失败') end
    local got=R.GetTrackSendInfo_Value(t,0,ref.index,key=='db' and 'D_VOL' or 'D_PAN') or 0
    if key=='db' then
      local db=got>0 and 20*math.log(got,10) or -math.huge
      return math.abs(db-value)<0.05 and true or fail('发送增益回读失败')
    end
    return math.abs(got-value)<0.001 and true or fail('发送声像回读失败')
  end)
end

function E.sendSetMode(ref,mode)
  if mode~=0 and mode~=1 and mode~=3 then return fail('发送模式必须是 0/1/3') end
  local t,why=verifySend(ref)
  if not t then return fail(why) end
  return with_edit('安格尔：发送模式',function()
    local ok=R.SetTrackSendInfo_Value(t,0,ref.index,'I_SENDMODE',mode)
    if not ok then return fail('发送模式写入失败') end
    local got=math.floor(R.GetTrackSendInfo_Value(t,0,ref.index,'I_SENDMODE') or -1)
    return got==mode and true or fail('发送模式回读失败')
  end)
end
function E.sendSetChan(ref,ch)
  if ch~=0 and ch~=2 and ch~=4 and ch~=6 then return fail('通道必须是 1/2、3/4、5/6 或 7/8') end
  local t,why=verifySend(ref)
  if not t then return fail(why) end
  return with_edit('安格尔：发送通道',function()
    local dst=R.GetTrackSendInfo_Value(t,0,ref.index,'P_DESTTRACK')
    if dst and (R.GetMediaTrackInfo_Value(dst,'I_NCHAN') or 2)<ch+2 then R.SetMediaTrackInfo_Value(dst,'I_NCHAN',ch+2) end
    if not R.SetTrackSendInfo_Value(t,0,ref.index,'I_DSTCHAN',ch) then return fail('发送通道写入失败') end
    local got=math.floor(R.GetTrackSendInfo_Value(t,0,ref.index,'I_DSTCHAN') or -1)
    return got==ch and true or fail('发送通道回读失败')
  end)
end
function E.createReturn(srcGuid,name)
  local src=track_by_guid(srcGuid)
  if not src then return fail('请先选择源轨') end
  if R.GetPlayState()&4~=0 then return fail('录音中不能操作') end
  name=name or 'FX 返回'
  return with_edit('安格尔：新建 FX 返回轨',function()
    local n=R.CountTracks(project())
    R.InsertTrackAtIndex(n,true)
    local t=R.GetTrack(project(),n)
    if not t then return fail('新建轨道失败') end
    R.GetSetMediaTrackInfo_String(t,'P_NAME',name,true)
    local idx=R.CreateTrackSend(src,t)
    if not idx or idx<0 then return fail('创建发送失败') end
    local _,got=R.GetTrackName(t,'')
    return got==name and R.GetTrackGUID(t) or fail('返回轨创建失败')
  end)
end
function E.route(sourceGUID, destGUID, sidechain, dstChan)
  local src, dst = track_by_guid(sourceGUID), track_by_guid(destGUID)
  if not src or not dst then return fail('源轨或目标轨不存在') end
  if src == dst then return fail('禁止建立自发送') end
  local function reaches(start_guid, wanted_guid, seen)
    if start_guid == wanted_guid then return true end
    seen = seen or {}
    if seen[start_guid] then return false end
    seen[start_guid] = true
    local t = track_by_guid(start_guid)
    if not t then return false end
    for i = 0, R.GetTrackNumSends(t, 0) - 1 do
      local next_track = R.GetTrackSendInfo_Value(t, 0, i, 'P_DESTTRACK')
      if next_track and reaches(R.GetTrackGUID(next_track), wanted_guid, seen) then return true end
    end
    local parent = R.GetParentTrack and R.GetParentTrack(t)
    if parent and (R.GetMediaTrackInfo_Value(t, 'B_MAINSEND') or 0) ~= 0 then
      if reaches(R.GetTrackGUID(parent), wanted_guid, seen) then return true end
    end
    return false
  end
  if reaches(destGUID, sourceGUID) then return fail('现有路由会形成反馈环，已拒绝') end
  for i = 0, R.GetTrackNumSends(src, 0) - 1 do
    if R.GetTrackSendInfo_Value(src, 0, i, 'P_DESTTRACK') == dst then return fail('相同源和目标的发送已存在') end
  end
  local nch = R.GetMediaTrackInfo_Value(dst, 'I_NCHAN') or 2
  local nsend = R.GetTrackNumSends(dst, 0) or 0
  local info = '将建立路由：\n' .. name_of(src) .. ' → ' .. name_of(dst)
    .. '\n目标通道：' .. nch .. (sidechain and (nch >= 4 and '（已有 4 通道，可直接 1/2→3/4 侧链）' or '（不足 4 通道：将自动扩展到 4 通道供 3/4 侧链）') or '')
    .. (nsend > 0 and ('\n目标已有 ' .. nsend .. ' 条接收（IN）') or '\n目标当前没有接收（IN）')
    .. '\n确认后为目标单次撤销；侧链参数还需在压缩器侧链设置里选择 3/4 输入。'
  local answer = R.ShowMessageBox(info, '安格尔路由预览', 4)
  if answer ~= 6 then return fail('已取消路由') end
  return with_edit('安格尔：建立路由', function()
    src, dst = track_by_guid(sourceGUID), track_by_guid(destGUID)
    if not src or not dst or src == dst then return fail('确认后源轨或目标轨已变化，请重新预览') end
    if reaches(destGUID, sourceGUID) then return fail('确认后路由已变化，会形成反馈环，请重新预览') end
    for i = 0, R.GetTrackNumSends(src, 0) - 1 do
      if R.GetTrackSendInfo_Value(src, 0, i, 'P_DESTTRACK') == dst then return fail('确认后相同发送已存在，请重新预览') end
    end
    local old_channels = R.GetMediaTrackInfo_Value(dst, 'I_NCHAN') or 2
    local expanded = false
    local index = R.CreateTrackSend(src, dst)
    if not index or index < 0 then return fail('创建发送失败') end
    local function rollback(message)
      local removed = R.RemoveTrackSend(src, 0, index)
      local restored = true
      if expanded and (R.GetMediaTrackInfo_Value(dst, 'I_NCHAN') or old_channels) ~= old_channels then
        restored = R.SetMediaTrackInfo_Value(dst, 'I_NCHAN', old_channels)
      end
      if removed and restored then return fail(message .. '，已回滚') end
      return fail(message .. '，回滚状态未知')
    end
    if sidechain or (dstChan and dstChan>0) then
      local need=(dstChan or 2)+2
      if old_channels < need then
        if not R.SetMediaTrackInfo_Value(dst, 'I_NCHAN', need) then return rollback('目标声道扩展失败') end
        expanded = true
        if (R.GetMediaTrackInfo_Value(dst, 'I_NCHAN') or 0) < need then return rollback('目标声道扩展回读失败') end
      end
      if not R.SetTrackSendInfo_Value(src, 0, index, 'I_SRCCHAN', 0) then return rollback('源声道写入失败') end
      if not R.SetTrackSendInfo_Value(src, 0, index, 'I_DSTCHAN', dstChan or 2) then return rollback('侧链声道写入失败') end
      if not R.SetTrackSendInfo_Value(src, 0, index, 'I_SENDMODE', 0) then return rollback('发送模式写入失败') end
      if not R.SetTrackSendInfo_Value(src, 0, index, 'I_MIDIFLAGS', 31) then return rollback('MIDI 禁用写入失败') end
      if (R.GetTrackSendInfo_Value(src, 0, index, 'I_SRCCHAN') or -1) ~= 0 or
         (R.GetTrackSendInfo_Value(src, 0, index, 'I_DSTCHAN') or -1) ~= (dstChan or 2) or
         (R.GetTrackSendInfo_Value(src, 0, index, 'I_SENDMODE') or -1) ~= 0 or
         ((R.GetTrackSendInfo_Value(src, 0, index, 'I_MIDIFLAGS') or 0) & 31) ~= 31 then
        return rollback('路由参数回读失败')
      end
    end
    if not R.SetTrackSendInfo_Value(src, 0, index, 'D_VOL', 1) then return rollback('发送增益写入失败') end
    if not R.SetTrackSendInfo_Value(src, 0, index, 'B_MUTE', 0) then return rollback('发送静音写入失败') end
    if (R.GetTrackSendInfo_Value(src, 0, index, 'P_DESTTRACK') ~= dst) or
       (R.GetTrackSendInfo_Value(src, 0, index, 'D_VOL') or 0) ~= 1 or
       (R.GetTrackSendInfo_Value(src, 0, index, 'B_MUTE') or 1) ~= 0 then return rollback('路由回读失败') end
    return true
  end)
end

function E.showEnv(id,which)
  local t=track_by_guid(id)
  if not t then return fail('找不到目标轨道') end
  local chunkName = which=='pan' and '<PANENV2' or '<VOLENV2'
  return with_edit('安格尔：显示轨道包络',function()
    local env=R.GetTrackEnvelopeByChunkName(t,chunkName)
    if not env then return fail('无法创建包络') end
    local _,chunk=R.GetEnvelopeStateChunk(env,'',false)
    chunk=tostring(chunk or '')
    if chunk:find('\nVIS ') then chunk=chunk:gsub('\nVIS %d+','\nVIS 1',1) end
    R.SetEnvelopeStateChunk(env,chunk,false)
    return true
  end)
end
function E.folderToggle(id)
  local t=track_by_guid(id)
  if not t then return fail('找不到目标轨道') end
  if (R.GetMediaTrackInfo_Value(t,'I_FOLDERDEPTH') or 0)<=0 then return fail('该轨不是文件夹轨') end
  local cur=R.GetMediaTrackInfo_Value(t,'I_FOLDERCOMPACT') or 0
  local nxt=cur==0 and 2 or 0
  return with_edit('安格尔：折叠/展开文件夹',function()
    R.SetMediaTrackInfo_Value(t,'I_FOLDERCOMPACT',nxt)
    local got=R.GetMediaTrackInfo_Value(t,'I_FOLDERCOMPACT') or -1
    return got==nxt and true or fail('文件夹状态回读失败')
  end)
end
function E.isFolder(id)
  local t=track_by_guid(id)
  return t and (R.GetMediaTrackInfo_Value(t,'I_FOLDERDEPTH') or 0)>0
end
function E.folderCompact(id)
  local t=track_by_guid(id)
  return t and (R.GetMediaTrackInfo_Value(t,'I_FOLDERCOMPACT') or 0) or 0
end
function E.tempoAtCursor(number)
  if type(number)~='number' or number~=number or number<20 or number>400 then return fail('速度必须在 20 到 400 之间') end
  if R.GetPlayState()~=0 then return fail('请先停止播放') end
  local pos=R.GetCursorPosition()
  return with_edit('安格尔：插入速度点',function()
    local idx=R.SetTempoTimeSigMarker(project(),-1,pos,-1,-1,number,-1,-1,false)
    if idx==nil or idx==false or (type(idx)=='number' and idx<0) then return fail('速度点写入失败') end
    local got=R.TimeMap_GetDividedBpmAtTime(pos+0.01)
    return got and math.abs(got-number)<0.05 and true or fail('速度点回读失败')
  end)
end
function E.timeSigAtCursor(num,den)
  if type(num)~='number' or type(den)~='number' or num<1 or num>32 or (den~=1 and den~=2 and den~=4 and den~=8 and den~=16 and den~=32) then return fail('拍号无效，如 4/4 或 3/8') end
  if R.GetPlayState()~=0 then return fail('请先停止播放再修改拍号') end
  local pos=R.GetCursorPosition()
  return with_edit('安格尔：插入拍号点',function()
    local idx=R.SetTempoTimeSigMarker(project(),-1,pos,-1,-1,-1,num,den,false)
    if idx==nil or idx==false or (type(idx)=='number' and idx<0) then return fail('拍号点写入失败') end
    local n,d=R.TimeMap_GetTimeSigAtTime(project(),pos+0.01)
    return n==num and d==den and true or fail('拍号点回读失败')
  end)
end
function E.tempo(number)
  if R.CountTempoTimeSigMarkers(0)>0 or R.GetPlayState()~=0 then return fail('仅支持停止状态下的固定速度工程') end
  if type(number) ~= 'number' or number ~= number or number <= 0 or number > 999 then return fail('速度必须是 0 到 999 之间的有限数字') end
  if (R.GetPlayState() & 1) ~= 0 then return fail('播放中禁止修改固定速度') end
  return with_edit('安格尔：修改固定速度', function()
    R.SetCurrentBPM(project(), number, false)
    local actual = R.Master_GetTempo and R.Master_GetTempo() or R.GetCurrentBPM()
    return math.abs(actual - number) < 0.01 and true or fail('速度回读失败')
  end)
end
function E.markers()
  local out = {}
  for i = 0, R.CountProjectMarkers(project()) - 1 do
    local ok, isrgn, pos, finish, label, marker_index
    if R.EnumProjectMarkers3 then
      ok, isrgn, pos, finish, label, marker_index = R.EnumProjectMarkers3(project(), i)
    else
      ok, isrgn, pos, finish, label = R.EnumProjectMarkers(i)
      marker_index = i
    end
    if ok and not isrgn then out[#out + 1] = { index = marker_index, label = label or '', pos = pos, finish = nil } end
    if ok and isrgn then out[#out + 1] = { index = marker_index, label = label or '', pos = pos, finish = finish } end
  end
  return out
end
function E.addMarker(name)
  if R.GetPlayState()~=0 then return fail('请先停止播放') end
  local pos=R.GetCursorPosition()
  local before=R.CountProjectMarkers(project())
  return with_edit('安格尔：添加标记',function()
    R.AddProjectMarker2(project(),false,pos,0,name or '',-1,0)
    return R.CountProjectMarkers(project())==before+1 and true or fail('标记添加失败')
  end)
end
function E.addRegion(name)
  if R.GetPlayState()~=0 then return fail('请先停止播放') end
  local a,b=R.GetSet_LoopTimeRange2(project(),false,false,0,0,false)
  if not b or b<=a then return fail('请先在编排区拖出一个时间选区') end
  local before=R.CountProjectMarkers(project())
  return with_edit('安格尔：添加区域',function()
    R.AddProjectMarker2(project(),true,a,b,name or '',-1,0)
    return R.CountProjectMarkers(project())==before+1 and true or fail('区域添加失败')
  end)
end
function E.deleteMarker(index,isRegion)
  for _,m in ipairs(E.markers()) do
    if m.index==index and (m.finish~=nil)==isRegion then
      return with_edit('安格尔：删除标记/区域',function()
        local ok=R.DeleteProjectMarker(project(),index,isRegion)
        return ok and true or fail('删除失败')
      end)
    end
  end
  return fail('标记不存在')
end
function E.regions()
  local out={}
  for _,m in ipairs(E.markers()) do if m.finish then out[#out+1]=m end end
  table.sort(out,function(x,y) return x.pos<y.pos end)
  return out
end
function E.regionStep(delta)
  local rs=E.regions()
  if #rs==0 then return fail('没有区域') end
  local cur=R.GetCursorPosition()
  local target
  if delta>0 then
    for _,r in ipairs(rs) do if r.pos>cur+0.001 then target=r break end end
    target=target or rs[1]
  else
    for i=#rs,1,-1 do if rs[i].pos<cur-0.001 then target=rs[i] break end end
    target=target or rs[#rs]
  end
  R.SetEditCurPos(target.pos,true,false)
  return true
end
function E.jump(row)
  local m = E.markers()[row]
  if not m then return fail('标记不存在') end
  R.SetEditCurPos(m.pos, true, false)
  return true
end
local function projKey()
  return R.EnumProjects(-1,'')
end
local savedLoops={}
local function loopForMe() return savedLoops[projKey()] end
function E.pruneLoopHistory()
  local open={}
  local i=0
  while true do
    local proj=R.EnumProjects(i,'')
    if not proj then break end
    open[proj]=true
    i=i+1
  end
  for proj in pairs(savedLoops) do
    if not open[proj] then savedLoops[proj]=nil end
  end
end
function E.hasSavedLoop() return loopForMe()~=nil end
function E.clearLoopHistory() savedLoops[projKey()]=nil end
function E.restoreLoop()
  local s=loopForMe()
  if not s then return fail('没有可恢复的循环范围') end
  savedLoops[projKey()]=nil
  R.GetSet_LoopTimeRange2(project(), true, false, s.a, s.b, false)
  R.GetSet_LoopTimeRange2(project(), true, true, s.la, s.lb, false)
  R.GetSetRepeat(s.rep)
  return true
end
function E.loopBars(n)
  n=tonumber(n) or 1
  if n<1 or n>64 then return fail('小节数无效') end
  if R.GetPlayState()&4~=0 then return fail('录音期间不能改循环') end
  local pos=R.GetCursorPosition()
  local _,bar=R.TimeMap2_timeToBeats(project(),pos)
  if not bar or bar<0 or n%1~=0 then return fail('小节位置无效') end
  local s0=R.TimeMap_GetMeasureInfo(project(),bar)
  local e0=R.TimeMap_GetMeasureInfo(project(),bar+n)
  if not s0 or not e0 or e0<=s0 then return fail('无法读取小节边界') end
  if not loopForMe() then
    local a,b=R.GetSet_LoopTimeRange2(project(),false,false,0,0,false)
    local la,lb=R.GetSet_LoopTimeRange2(project(),false,true,0,0,false)
    savedLoops[projKey()]={a=a,b=b,la=la,lb=lb,rep=R.GetSetRepeat(-1)}
  end
  R.GetSet_LoopTimeRange2(project(),true,true,s0,e0,false)
  R.GetSetRepeat(1)
  local a,b=R.GetSet_LoopTimeRange2(project(),false,true,0,0,false)
  if math.abs(a-s0)<1e-3 and math.abs(b-e0)<1e-3 then
    return true,('循环：第 %d 小节起 %d 小节（%.3f–%.3f 秒）'):format(bar+1,n,s0,e0)
  end
  return fail('循环范围回读失败')
end
function E.timeSig(num,den)
  if type(num)~='number' or type(den)~='number' or num<1 or num>32 or (den~=1 and den~=2 and den~=4 and den~=8 and den~=16 and den~=32) then return fail('拍号无效，如 4/4 或 3/8') end
  if R.GetPlayState()~=0 then return fail('请先停止播放再修改拍号') end
  if R.CountTempoTimeSigMarkers(project())>0 then return fail('已有多段速度/拍号，请使用原生对话框编辑') end
  local ok=R.SetTempoTimeSigMarker(project(),-1,0,-1,-1,-1,num,den,false)
  local n,d=R.TimeMap_GetTimeSigAtTime(project(),0)
  return ok and n==num and d==den and true or fail('拍号写入失败')
end
function E.loop(row)
  local m = E.markers()[row]
  if not m or not m.finish then return fail('只有区域可以设置循环') end
  if not loopForMe() then
    local a,b=R.GetSet_LoopTimeRange2(project(),false,false,0,0,false)
    local la,lb=R.GetSet_LoopTimeRange2(project(),false,true,0,0,false)
    savedLoops[projKey()]={a=a,b=b,la=la,lb=lb,rep=R.GetSetRepeat(-1)}
  end
  R.GetSet_LoopTimeRange2(project(), true, true, m.pos, m.finish, false)
  R.GetSetRepeat(1)
  local a, b = R.GetSet_LoopTimeRange2(project(), false, true, 0, 0, false)
  return math.abs(a - m.pos) < 0.0001 and math.abs(b - m.finish) < 0.0001 and true or fail('循环范围回读失败')
end

function E.envelopes(id)
  local t=track_by_guid(id)
  if not t then return {} end
  local out,mod,seen={},{},{}
  local function add(env,sel)
    if not env then return end
    local _,name=R.GetEnvelopeName(env,'')
    local pts=R.CountEnvelopePoints(env) or 0
    local _,chunk=R.GetEnvelopeStateChunk(env,'',false)
    local vis=tostring(chunk or ''):match('\nVIS (%d+)')=='1'
    local row={sel=sel,name=(name~='' and name or '包络'),points=pts,visible=vis,modified=pts>0}
    if row.modified then mod[#mod+1]=row else out[#out+1]=row end
  end
  local n=R.CountTrackEnvelopes(t)
  for i=0,n-1 do
    local env=R.GetTrackEnvelope(t,i)
    if env then seen[tostring(env)]=true add(env,{index=i}) end
  end
  local _,tchunk=R.GetTrackStateChunk(t,'',false)
  tchunk=tostring(tchunk or '')
  for _,chunkName in ipairs({'<VOLENV2','<PANENV2','<WIDTHENV2'}) do
    if tchunk:find(chunkName,1,true) then
      local env=R.GetTrackEnvelopeByChunkName(t,chunkName)
      if env and not seen[tostring(env)] then seen[tostring(env)]=true add(env,{chunk=chunkName}) end
    end
  end
  for _,r in ipairs(mod) do out[#out+1]=r end
  return out
end
local function env_of(t,sel)
  if type(sel)~='table' then return nil end
  if sel.chunk then return R.GetTrackEnvelopeByChunkName(t,sel.chunk) end
  if type(sel.index)=='number' then return R.GetTrackEnvelope(t,sel.index) end
  return nil
end
function E.envVisible(id,sel,on)
  local t=track_by_guid(id)
  if not t then return fail('找不到目标轨道') end
  local env=env_of(t,sel)
  if not env then return fail('包络已变化，请返回刷新') end
  return with_edit('安格尔：显示/隐藏包络',function()
    local _,chunk=R.GetEnvelopeStateChunk(env,'',false)
    chunk=tostring(chunk or '')
    if chunk:find('\nVIS ') then chunk=chunk:gsub('\nVIS %d+','\nVIS '..(on and '1' or '0'),1) end
    R.SetEnvelopeStateChunk(env,chunk,false)
    local _,after=R.GetEnvelopeStateChunk(env,'',false)
    return (tostring(after or ''):match('\nVIS (%d+)')==(on and '1' or '0')) and true or fail('包络显示状态回读失败')
  end)
end
function E.envPoint(id,sel,action)
  local t=track_by_guid(id)
  if not t then return fail('找不到目标轨道') end
  local time=R.GetCursorPosition()
  return with_edit(action=='add' and '安格尔：添加包络点' or '安格尔：删除包络点',function()
    local env=env_of(t,sel)
    if not env then return fail('包络已变化，请返回刷新') end
    if action=='add' then
      local _,value=R.Envelope_Evaluate(env,time,0,0)
      if not value then return fail('无法读取包络当前值') end
      R.InsertEnvelopePoint(env,time,value,0,0,false,true)
      R.Envelope_SortPoints(env)
    else
      local before=R.CountEnvelopePoints(env) or 0
      if not R.DeleteEnvelopePointRange then return fail('当前 REAPER 缺少删除包络点接口') end
      R.DeleteEnvelopePointRange(env,time-0.08,time+0.08)
      if (R.CountEnvelopePoints(env) or 0)>=before then return fail('光标附近没有包络点（±0.08 秒）') end
    end
    return true
  end)
end
function E.envCandidates(id)
  local t=track_by_guid(id)
  if not t then return {} end
  local out={}
  local n=R.TrackFX_GetCount(t)
  for f=0,n-1 do
    local _,fxname=R.TrackFX_GetFXName(t,f,'')
    fxname=(fxname~='' and fxname or 'FX'):gsub('^%a+%d*:%s*',''):gsub('%s*%b()%s*$','')
    local pn=R.TrackFX_GetNumParams(t,f)
    for k=0,pn-1 do
      if not (R.GetFXEnvelope and R.GetFXEnvelope(t,f,k,false)) then
        local _,pname=R.TrackFX_GetParamName(t,f,k,'')
        out[#out+1]={candidate=true,fx=f,param=k,points=0,modified=false,visible=false,
          label=(pname~='' and pname or ('P'..k))..' / '..(fxname~='' and fxname or 'FX')}
      end
    end
  end
  return out
end
function E.envCreate(id,fx,param)
  local t=track_by_guid(id)
  if not t then return fail('找不到目标轨道') end
  if not R.GetFXEnvelope then return fail('当前 REAPER 缺少包络接口') end
  return with_edit('安格尔：创建参数包络',function()
    local env=R.GetFXEnvelope(t,fx,param,true)
    if not env then return fail('无法创建包络') end
    local _,chunk=R.GetEnvelopeStateChunk(env,'',false)
    chunk=tostring(chunk or '')
    if chunk:find('\nVIS ') then chunk=chunk:gsub('\nVIS %d+','\nVIS 1',1) end
    R.SetEnvelopeStateChunk(env,chunk,false)
    return true
  end)
end
function E.unsoloAll()
  return with_edit('安格尔：取消全部独奏', function()
    local n = 0
    for i = 0, R.CountTracks(project()) - 1 do
      local t = R.GetTrack(project(), i)
      if (R.GetMediaTrackInfo_Value(t, 'I_SOLO') or 0) ~= 0 then R.SetMediaTrackInfo_Value(t, 'I_SOLO', 0) n = n + 1 end
    end
    return true, n
  end)
end
function E.unmuteAll()
  return with_edit('安格尔：取消全部静音', function()
    local n = 0
    for i = 0, R.CountTracks(project()) - 1 do
      local t = R.GetTrack(project(), i)
      if (R.GetMediaTrackInfo_Value(t, 'B_MUTE') or 0) ~= 0 then R.SetMediaTrackInfo_Value(t, 'B_MUTE', 0) n = n + 1 end
    end
    return true, n
  end)
end
return E
