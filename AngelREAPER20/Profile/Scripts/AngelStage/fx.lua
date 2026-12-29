-- REAPER FX operations. References belong to this module instance and project.
local F = {}
local R = reaper
local ns = "Angel.SpiderLily.Stage"
local refs = setmetatable({}, { __mode = "k" })
local installed

local function available(...)
  if type(R) ~= "table" then return nil, "当前环境不是 REAPER。" end
  for _, name in ipairs({...}) do
    if type(R[name]) ~= "function" then
      return nil, "当前 REAPER 缺少接口 " .. name .. "。"
    end
  end
  return true
end

local function project()
  return R.EnumProjects(-1, "")
end

local function findTrack(proj, guid)
  if project() ~= proj then return nil, "工程已切换，请刷新列表。" end
  if type(guid) ~= "string" or guid == "" then return nil, "轨道标识无效。" end
  local master = R.GetMasterTrack(proj)
  if master and R.GetTrackGUID(master) == guid then return master end
  for i = 0, R.CountTracks(proj) - 1 do
    local track = R.GetTrack(proj, i)
    if track and R.GetTrackGUID(track) == guid then return track end
  end
  return nil, "轨道已删除或不属于当前工程，请刷新列表。"
end

local function reference(data)
  local ref = {}
  refs[ref] = data
  return ref
end

local core = { "EnumProjects", "GetMasterTrack", "GetTrackGUID", "CountTracks",
  "GetTrack", "TrackFX_GetCount", "TrackFX_GetFXGUID" }

local findNode

local function resolve(ref)
  local ok, err = available(table.unpack(core))
  if not ok then return nil, err end
  local data = refs[ref]
  if not data or data.kind ~= "fx" then return nil, "效果器引用无效，请刷新列表。" end
  local track, why = findTrack(data.project, data.track)
  if not track then return nil, why end
  -- Resolve the GUID every time across the container tree, so deletion,
  -- reordering and moving into containers cannot retarget an action.
  local node = findNode(track, data.guid)
  if node then return track, node.addr, data.project, node end
  return nil, "效果器已删除，请刷新列表。"
end

local ROOT_BASE, ROOT_STEP = 0x2000000, 1

local function cfg(track, idx, key)
  if not R.TrackFX_GetNamedConfigParm then return nil end
  local ok, v = R.TrackFX_GetNamedConfigParm(track, idx, key)
  if ok then return v end
  return nil
end

-- REAPER encodes FX inside containers as addresses (>= 0x2000000) that can be
-- passed to TrackFX_* in place of an index.  Layout: root {base=0x2000000, step=1};
-- child base = parent.base + pos*parent.step; child step = parent.step*(kids+1).
local function walk(proj, track, output, rack, parent, depth)
  local p = parent or { idx = -1, base = ROOT_BASE, step = ROOT_STEP }
  local guid = R.GetTrackGUID(track)
  local _, trackName = R.GetTrackName(track, "")
  trackName = trackName or "未命名轨道"
  if track == R.GetMasterTrack(proj) then trackName = "主轨" end
  local count = (p.idx == -1) and R.TrackFX_GetCount(track) or tonumber(cfg(track, p.idx, "container_count") or 0)
  count = count or 0
  for j = 1, count do
    local index = (p.idx == -1) and (j - 1) or tonumber(cfg(track, p.idx, "container_item." .. (j - 1)))
    if index then
      local fxGUID = R.TrackFX_GetFXGUID(track, index)
      if fxGUID and fxGUID ~= "" then
        local _, name = R.TrackFX_GetFXName(track, index, "")
        name = (name and name ~= "") and name or "未命名效果器"
        name = name:gsub("^%a+%d*:%s*", ""):gsub("%s*%b()%s*$", "")
        if name == "" then name = "未命名效果器" end
        local fxtype = cfg(track, index, "fx_type") or ""
        local kids = 0
        if fxtype == "Container" then
          kids = tonumber(cfg(track, index, "container_count") or 0) or 0
          name = "容器（" .. kids .. " 项）"
        end
        local alias = cfg(track, index, "renamed_name")
        if type(alias) == "string" and alias ~= "" then name = alias end
        local base = p.base + j * p.step
        local step = p.step * (count + 1)
        output[#output + 1] = {
          isContainer = fxtype == "Container", children = kids, guid = fxGUID,
          depth = depth, addr = index, pos = j, parentAddr = (p.idx ~= -1) and p.idx or nil,
          cbase = base, cstep = step,
          parallel = tonumber(cfg(track, index, "parallel") or 0) or 0,
          label = rack and (trackName .. " · " .. name) or name,
          name = name, trackName = trackName, trackGUID = guid,
          enabled = R.TrackFX_GetEnabled(track, index) == true,
          offline = R.TrackFX_GetOffline(track, index) == true,
          ref = reference({kind = "fx", project = proj, track = guid, guid = fxGUID})
        }
        if fxtype == "Container" and kids > 0 then
          walk(proj, track, output, rack, { idx = index, base = base, step = step }, depth + 1)
        end
      end
    end
  end
end

local function collect(proj, track, output, rack)
  walk(proj, track, output, rack, nil, 0)
end

-- find a node by GUID across the whole container tree
findNode = function(track, guid)
  local rows = {}
  walk(project(), track, rows, false, nil, 0)
  for _, row in ipairs(rows) do
    if R.TrackFX_GetFXGUID(track, row.addr) == guid then return row end
  end
end

local function listReady()
  local ok, err = available(table.unpack(core))
  if not ok then return nil, err end
  return available("GetTrackName", "TrackFX_GetFXName", "TrackFX_GetEnabled", "TrackFX_GetOffline")
end

function F.chain(trackGUID)
  local ok, err = listReady()
  if not ok then return {}, err end
  local proj = project()
  local track, why = findTrack(proj, trackGUID)
  if not track then return {}, why end
  local result = {}
  collect(proj, track, result, false)
  return result
end

function F.rack()
  local ok, err = listReady()
  if not ok then return {}, err end
  local proj, result = project(), {}
  local master = R.GetMasterTrack(proj)
  if master then collect(proj, master, result, true) end
  for i = 0, R.CountTracks(proj) - 1 do
    collect(proj, R.GetTrack(proj, i), result, true)
  end
  return result
end

function F.library(query)
  local ok, err = available("EnumInstalledFX")
  if not ok then return {}, err end
  if query ~= nil and type(query) ~= "string" then return {}, "搜索词必须是文字。" end
  if not installed then
    local cache, index = {}, 0
    while true do
      local found, name, ident = R.EnumInstalledFX(index)
      if not found or found == 0 then break end
      if type(name) == "string" and name ~= "" then
        cache[#cache + 1] = {label = name, ref = reference({
          kind = "plugin", name = name, ident = ident
        })}
      end
      index = index + 1
    end
    table.sort(cache, function(a, b) return a.label:lower() < b.label:lower() end)
    installed = cache
  end
  local result, needle = {}, (query or ""):lower()
  for _, item in ipairs(installed) do
    if needle == "" or item.label:lower():find(needle, 1, true) then
      result[#result + 1] = {label = item.label, ref = item.ref}
    end
  end
  return result
end

local function undo(proj, title, action)
  if R.GetPlayState() & 4 ~= 0 or R.GetGlobalAutomationOverride() >= 2 then return nil,'正在录音或写入自动化' end
  local ok, err = available("Undo_BeginBlock2", "Undo_EndBlock2")
  if not ok then return nil, err end
  R.Undo_BeginBlock2(proj)
  local success, result, why = pcall(action)
  local ended, endError = pcall(R.Undo_EndBlock2, proj, title, -1)
  if not success then return nil, "效果器操作失败。" .. tostring(result) end
  if not ended then return nil, "撤销记录创建失败。" .. tostring(endError) end
  if not result then return nil, why or "效果器操作未完成。" end
  return true
end

function F.open(ref)
  local ok, err = available("TrackFX_Show")
  if not ok then return nil, err end
  local track, index = resolve(ref)
  if not track then return nil, index end
  local success, why = pcall(R.TrackFX_Show, track, index, 3)
  if not success then return nil, "无法打开效果器窗口。" .. tostring(why) end
  return true
end

function F.bypass(ref)
  local ok, err = available("TrackFX_GetEnabled", "TrackFX_SetEnabled")
  if not ok then return nil, err end
  local track, index, proj = resolve(ref)
  if not track then return nil, index end
  local target = not R.TrackFX_GetEnabled(track, index)
  return undo(proj, "切换效果器旁通", function()
    R.TrackFX_SetEnabled(track, index, target)
    if R.TrackFX_GetEnabled(track, index) ~= target then return nil, "效果器旁通状态未改变。" end
    return true
  end)
end

function F.move(ref, delta)
  if delta ~= -1 and delta ~= 1 then return nil, "移动方向必须是 -1 或 1。" end
  local ok, err = available("TrackFX_CopyToTrack")
  if not ok then return nil, err end
  local track, index, proj, node = resolve(ref)
  if not track then return nil, index end
  local rows = {}
  walk(proj, track, rows, false, nil, 0)
  local siblings = {}
  for _, row in ipairs(rows) do
    if (row.parentAddr or -1) == (node.parentAddr or -1) then siblings[#siblings + 1] = row end
  end
  local pos = nil
  for i, row in ipairs(siblings) do if row.addr == node.addr then pos = i end end
  if not pos then return nil, "效果器位置已变化，请刷新列表。" end
  local target = pos + delta
  if target < 1 or target > #siblings then return nil, "效果器已位于链的边界。" end
  local parent = nil
  if node.parentAddr then
    for _, row in ipairs(rows) do if row.addr == node.parentAddr then parent = row end end
    if not parent then return nil, "容器已变化，请刷新列表。" end
  end
  local dest
  if parent then dest = parent.cbase + parent.cstep * target else dest = target - 1 end
  if node.parentAddr then return nil, "容器内排序请在 REAPER 原生窗口拖动。" end
  local guid = R.TrackFX_GetFXGUID(track, index)
  return undo(proj, "移动效果器", function()
    R.TrackFX_CopyToTrack(track, index, track, dest, true)
    local after = {}
    walk(proj, track, after, false, nil, 0)
    local okMove = false
    for _, row in ipairs(after) do
      if R.TrackFX_GetFXGUID(track, row.addr) == guid and row.pos == target then okMove = true end
    end
    if not okMove then return nil, "效果器顺序未按预期改变，请刷新列表。" end
    return true
  end)
end

function F.moveIntoContainer(ref, containerRef, copy)
  local ok, err = available("TrackFX_CopyToTrack")
  if not ok then return nil, err end
  local track, index, proj, node = resolve(ref)
  if not track then return nil, index end
  local ctrack, caddr, _, cnode = resolve(containerRef)
  if not ctrack or ctrack ~= track then return nil, "目标容器无效。" end
  if not cnode.isContainer then return nil, "目标不是容器。" end
  if node.addr == caddr then return nil, "不能把容器移入自己。" end
  local dest = cnode.cbase + cnode.cstep * (cnode.children + 1)
  local guid = R.TrackFX_GetFXGUID(track, index)
  local containerGuid = R.TrackFX_GetFXGUID(track,caddr)
  -- Encoded addresses change after inserting/removing any sibling.
  local before, known = F.chain(node.trackGUID), {}
  for _,v in ipairs(before) do
    if v.parentAddr==caddr then known[R.TrackFX_GetFXGUID(track,v.addr)] = true end
  end
  if not copy and node.parentAddr==caddr then return nil, "已在目标容器中。" end
  local ancestor=cnode
  while ancestor do
    if ancestor.addr==index then return nil,"不能移入自己的子容器。" end
    local parent=ancestor.parentAddr
    ancestor=nil
    if parent then for _,row in ipairs(before) do if row.addr==parent then ancestor=row break end end end
  end
  return undo(proj, copy and "复制到容器" or "移入容器", function()
    R.TrackFX_CopyToTrack(track, index, track, dest, not copy)
    local parent=findNode(track,containerGuid)
    if parent and parent.children==cnode.children+1 then
      for _,row in ipairs(F.chain(node.trackGUID)) do
        if row.parentAddr==parent.addr then
          local id=R.TrackFX_GetFXGUID(track,row.addr)
          if (copy and not known[id] and id~=guid and findNode(track,guid)) or (not copy and id==guid) then return true end
        end
      end
    end
    return nil, "目标容器未通过回读，请先检查实际链结构。"
  end)
end

function F.setParallel(ref, on)
  local ok, err = available("TrackFX_SetNamedConfigParm")
  if not ok then return nil, err end
  local track, index, proj, node = resolve(ref)
  if not track then return nil, index end
  if not node.parentAddr then return nil, "只有容器内的效果器可以设为并联分支。" end
  return undo(proj, "切换并联分支", function()
    if not R.TrackFX_SetNamedConfigParm(track, index, "parallel", on and "1" or "0") then
      return nil, "REAPER 拒绝写入并联标记。"
    end
    local v = tonumber(cfg(track, index, "parallel") or 0) or 0
    if (v ~= 0) ~= (on and true or false) then return nil, "并联标记回读失败。" end
    return true
  end)
end

function F.rename(ref, name)
  local ok, err = available("TrackFX_SetNamedConfigParm")
  if not ok then return nil, err end
  if type(name) ~= "string" then return nil, "名称无效。" end
  local track, index, proj = resolve(ref)
  if not track then return nil, index end
  return undo(proj, "重命名效果器", function()
    if not R.TrackFX_SetNamedConfigParm(track, index, "renamed_name", name) then
      return nil, "REAPER 拒绝写入名称。"
    end
    local v = cfg(track, index, "renamed_name") or ""
    if v ~= name then return nil, "名称回读失败。" end
    return true
  end)
end

function F.add(pluginRef, trackGUID)
  local ok, err = available(table.unpack(core))
  if not ok then return nil, err end
  ok, err = available("TrackFX_AddByName", "ShowMessageBox", "GetTrackName")
  if not ok then return nil, err end
  local plugin = refs[pluginRef]
  if not plugin or plugin.kind ~= "plugin" then return nil, "插件引用无效，请从插件库重新选择。" end
  local proj = project()
  local track, why = findTrack(proj, trackGUID)
  if not track then return nil, why end
  local _, name = R.GetTrackName(track, "")
  if R.ShowMessageBox("将插件“" .. plugin.name .. "”添加到轨道“" .. (name or "未命名轨道") .. "”？", "确认添加插件", 4) ~= 6 then
    return nil, "已取消添加插件。"
  end
  -- A modal confirmation can outlive the selected project or track.
  track, why = findTrack(proj, trackGUID)
  if not track then return nil, why end
  return undo(proj, "添加效果器", function()
    local before = R.TrackFX_GetCount(track)
    -- -1 forces a new instance and appends it to the normal FX chain.
    local index = R.TrackFX_AddByName(track, plugin.name, false, -1)
    if not index or index < 0 or R.TrackFX_GetCount(track) ~= before + 1 then
      return nil, "插件加载失败，请检查安装、授权或插件扫描结果。"
    end
    return true
  end)
end


function F.params(ref)
  local ok, err = available("TrackFX_GetNumParams", "TrackFX_GetParamName", "TrackFX_GetParamNormalized")
  if not ok then return {}, err end
  local track, index = resolve(ref)
  if not track then return {}, index end
  local out, mod, norm = {}, {}, {}
  local n = R.TrackFX_GetNumParams(track, index)
  for k = 0, n - 1 do
    local _, name = R.TrackFX_GetParamName(track, index, k, "")
    local points, hasEnv, effective, visible = 0, false, nil, false
    if R.GetFXEnvelope then
      local env = R.GetFXEnvelope(track, index, k, false)
      if env then
        hasEnv = true
        if R.CountEnvelopePoints then points = R.CountEnvelopePoints(env) or 0 end
        if R.GetEnvelopeStateChunk then
          local _, ec = R.GetEnvelopeStateChunk(env, "", false)
          visible = tostring(ec or ""):match("\nVIS (%d+)") == "1"
        end
        if R.Envelope_Evaluate then
          local _, ev = R.Envelope_Evaluate(env, R.GetCursorPosition(), 0, 0)
          if type(ev) == "number" then effective = ev end
        end
      end
    end
    local text = nil
    if R.TrackFX_GetFormattedParamValue then
      local okf, fv = R.TrackFX_GetFormattedParamValue(track, index, k, "")
      if okf and type(fv) == "string" and fv ~= "" then text = fv end
    end
    local row = {param = k, label = name or ("P" .. k), value = effective or R.TrackFX_GetParamNormalized(track, index, k) or 0,
      text = text, points = points, modified = points > 0, hasEnv = hasEnv, visible = visible,
      ref = reference({kind = "param", project = refs[ref].project, track = refs[ref].track, guid = refs[ref].guid, param = k})}
    if row.modified then mod[#mod + 1] = row else norm[#norm + 1] = row end
  end
  for _, r in ipairs(mod) do out[#out + 1] = r end
  for _, r in ipairs(norm) do out[#out + 1] = r end
  return out
end
function F.setParam(paramRef, value)
  local ok, err = available("TrackFX_SetParamNormalized", "TrackFX_GetParamNormalized")
  if not ok then return nil, err end
  local data = refs[paramRef]
  if not data or data.kind ~= "param" then return nil, "参数引用无效，请重新打开参数页。" end
  if type(value) ~= "number" or value ~= value or value < 0 or value > 1 then return nil, "参数值必须在 0–1 之间。" end
  local track, index, proj = resolve(reference({kind = "fx", project = data.project, track = data.track, guid = data.guid}))
  if not track then return nil, index end
  local env = R.GetFXEnvelope and R.GetFXEnvelope(track, index, data.param, false)
  if env and R.Envelope_Evaluate and R.InsertEnvelopePoint then
    local time = R.GetCursorPosition()
    return undo(proj, "调整包络点", function()
      local target = nil
      for i = 0, (R.CountEnvelopePoints(env) or 0) - 1 do
        local okp, t = R.GetEnvelopePoint(env, i)
        if okp and math.abs(t - time) <= 0.05 then target = i break end
      end
      if target then
        R.SetEnvelopePoint(env, target, time, value, 0, 0, false, true)
      else
        R.InsertEnvelopePoint(env, time, value, 0, 0, false, true)
      end
      R.Envelope_SortPoints(env)
      local _, got = R.Envelope_Evaluate(env, time, 0, 0)
      if not got or math.abs(got - value) > 0.03 then return nil, "包络回读失败。" end
      return true
    end)
  end
  return undo(proj, "调整效果器参数", function()
    R.TrackFX_SetParamNormalized(track, index, data.param, value)
    local got = R.TrackFX_GetParamNormalized(track, index, data.param)
    if not got or math.abs(got - value) > 0.02 then return nil, "参数回读失败。" end
    return true
  end)
end
function F.toggleParamEnvelope(paramRef)
  local ok, err = available("GetFXEnvelope", "GetEnvelopeStateChunk", "SetEnvelopeStateChunk")
  if not ok then return nil, err end
  local data = refs[paramRef]
  if not data or data.kind ~= "param" then return nil, "参数引用无效，请重新打开参数页。" end
  local track, index, proj = resolve(reference({kind = "fx", project = data.project, track = data.track, guid = data.guid}))
  if not track then return nil, index end
  local showing = false
  local done, why = undo(proj, "切换参数包络显示", function()
    local env = R.GetFXEnvelope(track, index, data.param, false)
    local had = env ~= nil
    if not env then env = R.GetFXEnvelope(track, index, data.param, true) end
    if not env then return nil, "无法创建包络。" end
    local _, chunk = R.GetEnvelopeStateChunk(env, "", false)
    chunk = tostring(chunk or "")
    local cur = chunk:match("\nVIS (%d+)")
    local want = (not had) and "1" or ((cur == "1") and "0" or "1")
    if chunk:find("\nVIS ") then chunk = chunk:gsub("\nVIS %d+", "\nVIS " .. want, 1) end
    R.SetEnvelopeStateChunk(env, chunk, false)
    local _, after = R.GetEnvelopeStateChunk(env, "", false)
    if tostring(after or ""):match("\nVIS (%d+)") ~= want then return nil, "包络显示状态回读失败。" end
    showing = want == "1"
    return true
  end)
  if not done then return nil, why end
  return true, showing
end
function F.inputParam(paramRef, text)
  local ok, err = available("TrackFX_FormatParamValueNormalized")
  if not ok then return nil, err end
  local data = refs[paramRef]
  if not data or data.kind ~= "param" then return nil, "参数引用无效，请重新打开参数页。" end
  local track, index = resolve(reference({kind = "fx", project = data.project, track = data.track, guid = data.guid}))
  if not track then return nil, index end
  local target = tonumber((tostring(text or ""):gsub(",", ".")):match("[-+]?%d*%.?%d+"))
  if not target then return nil, "请输入数值，如 100 或 -3.5" end
  local function numAt(v)
    local okf, s = R.TrackFX_FormatParamValueNormalized(track, index, data.param, v, "")
    if not okf or type(s) ~= "string" then return nil end
    return tonumber(s:match("[-+]?%d*%.?%d+"))
  end
  local best, bestDiff, found = nil, math.huge, false
  for i = 0, 400 do
    local v = i / 400
    local n = numAt(v)
    if n then
      found = true
      local d = math.abs(n - target)
      if d < bestDiff then best, bestDiff = v, d end
    end
  end
  if not found then return nil, "该参数不能按数值输入，请用 ＋ / − 调整。" end
  -- Refine around the best coarse sample for both increasing and decreasing controls.
  local step=1/400
  for _=1,16 do
    if bestDiff<1e-9 then break end
    step=step/2
    local center=best
    for _,v in ipairs({math.max(0,center-step),math.min(1,center+step)}) do
      local value=numAt(v)
      if value and math.abs(value-target)<bestDiff then best,bestDiff=v,math.abs(value-target) end
    end
  end
  local done,why=F.setParam(paramRef,best)
  if not done then return nil,why end
  local formatted,display=R.TrackFX_FormatParamValueNormalized(track,index,data.param,best,"")
  if not R.GetFXEnvelope(track,index,data.param,false) then
    formatted,display=R.TrackFX_GetFormattedParamValue(track,index,data.param,"")
  end
  return true,formatted and display or tostring(best)
end
function F.envStep(paramRef, dir)
  local ok, err = available("GetFXEnvelope", "CountEnvelopePoints", "GetEnvelopePoint")
  if not ok then return nil, err end
  local data = refs[paramRef]
  if not data or data.kind ~= "param" then return nil, "参数引用无效，请重新打开参数页。" end
  local track, index = resolve(reference({kind = "fx", project = data.project, track = data.track, guid = data.guid}))
  if not track then return nil, index end
  local env = R.GetFXEnvelope(track, index, data.param, false)
  if not env then return nil, "该参数还没有包络。" end
  local now = R.GetCursorPosition()
  local best = nil
  for i = 0, (R.CountEnvelopePoints(env) or 0) - 1 do
    local okp, t = R.GetEnvelopePoint(env, i)
    if okp and type(t) == "number" then
      if dir > 0 and t > now + 1e-4 and (not best or t < best) then best = t end
      if dir < 0 and t < now - 1e-4 and (not best or t > best) then best = t end
    end
  end
  if not best then return nil, dir > 0 and "后面没有更多包络点" or "前面没有更多包络点" end
  R.SetEditCurPos(best, true, false)
  return true, best
end
function F.envPoint(paramRef, action)
  local ok, err = available("GetFXEnvelope", "CountEnvelopePoints")
  if not ok then return nil, err end
  local data = refs[paramRef]
  if not data or data.kind ~= "param" then return nil, "参数引用无效，请重新打开参数页。" end
  local track, index, proj = resolve(reference({kind = "fx", project = data.project, track = data.track, guid = data.guid}))
  if not track then return nil, index end
  local time = R.GetCursorPosition()
  return undo(proj, action == "del" and "删除包络点" or "添加包络点", function()
    local env = R.GetFXEnvelope(track, index, data.param, action == "add")
    if not env then return nil, "该参数还没有包络，请先点「包络」显示。" end
    if action == "add" then
      local value = R.TrackFX_GetParamNormalized(track, index, data.param) or 0.5
      R.InsertEnvelopePoint(env, time, value, 0, 0, false, true)
      R.Envelope_SortPoints(env)
    elseif action == "del" then
      if not R.DeleteEnvelopePointRange then return nil, "当前 REAPER 缺少删除包络点接口" end
      local before = R.CountEnvelopePoints(env) or 0
      R.DeleteEnvelopePointRange(env, time - 0.08, time + 0.08)
      local after = R.CountEnvelopePoints(env) or 0
      if after >= before then return nil, "光标附近没有包络点（±0.08 秒）" end
    else
      return nil, "未知操作"
    end
    return true
  end)
end
local function snapDir()
  local dir = R.GetResourcePath() .. "/Scripts/AngelStage/snapshots"
  if R.RecursiveCreateDirectory then R.RecursiveCreateDirectory(dir, 0) end
  return dir
end

-- Locate only the direct FXCHAIN child. Never touch FXCHAIN_REC, ITEM or nested TAKEFX.
local function splitTrack(s)
  local depth,first,last,insert=0
  if not s:match("^<TRACK[%s>]") then return end
  for pos,line,nextpos in s:gmatch("()([^\n]*)\n()") do
    local head=line:match("^%s*<([^%s]+)")
    if head then
      if depth==1 and head=="FXCHAIN" then
        if first then return end
        first=pos
      elseif depth==1 and (head=="ITEM" or head=="FXCHAIN_REC") then insert=insert or pos end
      depth=depth+1
    elseif line:match("^%s*>%s*$") then
      depth=depth-1
      if depth==1 and first and not last then last=nextpos end
      if depth==0 then
        if nextpos<=#s or (first and not last) then return end
        local at=first or insert or pos
        return s:sub(1,at-1), first and s:sub(first,last-1) or "", s:sub(last or at)
      end
    end
  end
end

local function trackParts(t)
  local ok,str=R.GetTrackStateChunk(t,"",false)
  if not ok or not str then return end
  return splitTrack(str:gsub("\r\n","\n"):gsub("\n?$","\n"))
end

local function snapshotPath(guid)
  return snapDir().."/"..guid:gsub("[{}%-]","")..".txt"
end

function F.saveSnapshot(trackGUID)
  local track,why=findTrack(project(),trackGUID)
  if not track then return nil,why end
  local _,fx=trackParts(track)
  if not fx or (fx=="" and R.TrackFX_GetCount(track)>0) then return nil,"无法完整读取效果链。" end
  local path=snapshotPath(trackGUID)
  local body="ANGEL_FX_1 "..R.TrackFX_GetCount(track).."\n"..fx
  local f=io.open(path..".tmp","wb")
  if not f then return nil,"无法写入快照。" end
  local ok=f:write(body)
  if not f:close() or not ok then return nil,"写入快照失败。" end
  local old=io.open(path,"rb")
  if old then
    old:close()
    os.remove(path..".bak")
    if not os.rename(path,path..".bak") then return nil,"无法备份原快照。" end
  end
  if not os.rename(path..".tmp",path) then
    if old then os.rename(path..".bak",path) end
    return nil,"快照保存失败。"
  end
  return true,#F.chain(trackGUID)
end

function F.restoreSnapshot(trackGUID)
  if R.GetPlayState() & 4 ~= 0 or R.GetGlobalAutomationOverride() >= 2 then return nil,'正在录音或写入自动化' end
  local proj=project()
  local track,why=findTrack(proj,trackGUID)
  if not track then return nil,why end
  local f=io.open(snapshotPath(trackGUID),"rb")
  if not f then return nil,"该轨道还没有链快照。" end
  local body=f:read("*a"):gsub("\r\n","\n") f:close()
  local count,fx=body:match("^ANGEL_FX_1 (%d+)\n(.*)$")
  if not fx then
    -- Legacy 0.57 files contain a full track. Extract just FX, never apply the file.
    local _,legacy=splitTrack(body:gsub("\n?$","\n"))
    if not legacy or legacy=="" then return nil,"旧快照没有可识别的 FX 链。" end
    fx=legacy
  end
  local prefix,parsed,suffix=splitTrack("<TRACK\n"..fx..">\n")
  if prefix~="<TRACK\n" or parsed~=fx or suffix~=">\n" then return nil,"快照结构无效。" end
  local a,current,b=trackParts(track)
  if not a then return nil,"轨道数据不完整，已取消。" end
  if tonumber(count)==0 and R.TrackFX_GetCount(track)>0 and
      R.ShowMessageBox("快照为空，将清空当前 FX 链，继续？","恢复链快照",4)~=6 then return nil,"已取消。" end
  -- Flush outstanding media edits (including API-created MIDI items) before
  -- the FX undo block. REAPER coalesces unchanged state automatically.
  local item=R.GetTrackMediaItem(track,0)
  if item then R.MarkTrackItemsDirty(track,item) end
  R.Undo_OnStateChangeEx2(proj, "恢复链快照前的编辑", -1, -1)
  local ok,err=undo(proj,"恢复 FX 链快照",function()
    local beforeItems=R.CountTrackMediaItems(track)
    local success=R.SetTrackStateChunk(track,a..fx..b,false)
    if not success or (count and R.TrackFX_GetCount(track)~=tonumber(count))
        or beforeItems~=R.CountTrackMediaItems(track) then
      if not R.SetTrackStateChunk(track,a..current..b,false) then return nil,"回滚失败，请立即撤销。" end
      return nil,"快照恢复校验失败，已回滚。"
    end
    return true
  end)
  if not ok then return nil,err end
  return true,#F.chain(trackGUID)
end

function F.addContainer(trackGUID)
  local ok, err = available("TrackFX_AddByName")
  if not ok then return nil, err end
  local track, why = findTrack(project(), trackGUID)
  if not track then return nil, why end
  return undo(project(), "新建 FX 容器", function()
    local before = R.TrackFX_GetCount(track)
    local idx = R.TrackFX_AddByName(track, "Container", false, -1)
    if not idx or idx < 0 or R.TrackFX_GetCount(track) ~= before + 1 then return nil, "无法新建容器。" end
    return true
  end)
end
function F.showParamEnvelope(paramRef)
  local ok, err = available("GetFXEnvelope", "GetEnvelopeStateChunk", "SetEnvelopeStateChunk")
  if not ok then return nil, err end
  local data = refs[paramRef]
  if not data or data.kind ~= "param" then return nil, "参数引用无效，请重新打开参数页。" end
  local track, index, proj = resolve(reference({kind = "fx", project = data.project, track = data.track, guid = data.guid}))
  if not track then return nil, index end
  return undo(proj, "显示参数包络", function()
    local env = R.GetFXEnvelope(track, index, data.param, true)
    if not env then return nil, "无法创建包络。" end
    local _, chunk = R.GetEnvelopeStateChunk(env, "", false)
    chunk = tostring(chunk or "")
    if chunk:find("\nVIS ") then chunk = chunk:gsub("\nVIS %d+", "\nVIS 1", 1) end
    R.SetEnvelopeStateChunk(env, chunk, false)
    return true
  end)
end
function F.copyToTrack(ref, dstGuid)
  local ok, err = available("TrackFX_CopyToTrack")
  if not ok then return nil, err end
  local track, index, proj = resolve(ref)
  if not track then return nil, index end
  local dst, why = findTrack(proj, dstGuid)
  if not dst then return nil, why end
  if dst == track then return nil, "目标轨与当前轨相同。" end
  local _, name = R.TrackFX_GetFXName(track, index, "")
  if R.ShowMessageBox("把效果器“" .. tostring(name or "?") .. "”复制到目标轨末尾？", "跨轨复制", 4) ~= 6 then return nil, "已取消。" end
  track, index, proj = resolve(ref)
  if not track then return nil, index end
  dst, why = findTrack(proj, dstGuid)
  if not dst then return nil, why end
  return undo(proj, "跨轨复制效果器", function()
    local before = R.TrackFX_GetCount(dst)
    R.TrackFX_CopyToTrack(track, index, dst, -1, false)
    if R.TrackFX_GetCount(dst) ~= before + 1 then return nil, "复制未完成。" end
    return true
  end)
end
function F.moveToTrack(ref, dstGuid)
  local ok, err = available("TrackFX_CopyToTrack")
  if not ok then return nil, err end
  local track, index, proj = resolve(ref)
  if not track then return nil, index end
  local dst, why = findTrack(proj, dstGuid)
  if not dst then return nil, why end
  if dst == track then return nil, "目标轨与当前轨相同。" end
  local _, name = R.TrackFX_GetFXName(track, index, "")
  if R.ShowMessageBox("把效果器“" .. tostring(name or "?") .. "”移动到目标轨末尾？", "跨轨移动", 4) ~= 6 then return nil, "已取消。" end
  track, index, proj = resolve(ref)
  if not track then return nil, index end
  dst, why = findTrack(proj, dstGuid)
  if not dst then return nil, why end
  return undo(proj, "跨轨移动效果器", function()
    local guid, db = R.TrackFX_GetFXGUID(track,index), R.TrackFX_GetCount(dst)
    R.TrackFX_CopyToTrack(track, index, dst, -1, true)
    if findNode(track,guid) or R.TrackFX_GetCount(dst) ~= db + 1 then return nil, "移动未完成。" end
    return true
  end)
end
function F.copyChain(srcGuid, dstGuid)
  local ok, err = available("TrackFX_CopyToTrack", "CountTracks", "GetTrack")
  if not ok then return nil, err end
  local proj = project()
  local src, why = findTrack(proj, srcGuid)
  if not src then return nil, why end
  local dst
  dst, why = findTrack(proj, dstGuid)
  if not dst then return nil, why end
  if src == dst then return nil, "源轨与目标轨相同。" end
  local n = R.TrackFX_GetCount(src)
  if n == 0 then return nil, "源轨没有效果器。" end
  if R.ShowMessageBox("将源轨的 " .. n .. " 个效果器复制到目标轨末尾？", "复制效果链", 4) ~= 6 then return nil, "已取消。" end
  src, why = findTrack(proj, srcGuid)
  if not src then return nil, why end
  dst, why = findTrack(proj, dstGuid)
  if not dst then return nil, why end
  if R.TrackFX_GetCount(src) ~= n then return nil, "源轨效果链已变化，请重试。" end
  return undo(proj, "复制效果链", function()
    local before = R.TrackFX_GetCount(dst)
    for i = 0, n - 1 do R.TrackFX_CopyToTrack(src, i, dst, -1, false) end
    if R.TrackFX_GetCount(dst) ~= before + n then return nil, "效果链复制未完整完成。" end
    return true
  end)
end

local function presetKey(name) return "fxpreset_" .. name end
function F.presets()
  local names, seen = {}, {}
  local raw = R.GetExtState(ns, "fxpresets")
  for name in (raw or ""):gmatch("[^|]+") do
    if not seen[name] then seen[name] = true names[#names + 1] = name end
  end
  return names
end
function F.savePreset(name, trackGuid)
  name = tostring(name or ""):gsub("[\n|]", ""):sub(1, 40)
  if name == "" then return nil, "预设名称不能为空。" end
  local proj = project()
  local tr, why = findTrack(proj, trackGuid)
  if not tr then return nil, why end
  local n = R.TrackFX_GetCount(tr)
  if n == 0 then return nil, "当前轨没有效果器。" end
  local names = {}
  for i = 0, n - 1 do
    local _, fxname = R.TrackFX_GetFXName(tr, i, "")
    names[#names + 1] = fxname or ""
  end
  local value = table.concat(names, "|")
  R.SetExtState(ns, presetKey(name), value, true)
  local list = F.presets()
  local found = false
  for _, v in ipairs(list) do if v == name then found = true end end
  if not found then list[#list + 1] = name end
  R.SetExtState(ns, "fxpresets", table.concat(list, "|"), true)
  return true
end
function F.applyPreset(name, trackGuid)
  local proj = project()
  local tr, why = findTrack(proj, trackGuid)
  if not tr then return nil, why end
  local value = R.GetExtState(ns, presetKey(name))
  if not value or value == "" then return nil, "预设不存在。" end
  local names = {}
  for n in value:gmatch("[^|]+") do names[#names + 1] = n end
  if #names == 0 then return nil, "预设为空。" end
  if R.ShowMessageBox("把预设“" .. name .. "”的 " .. #names .. " 个效果器追加到目标轨末尾？", "应用效果链预设", 4) ~= 6 then return nil, "已取消。" end
  tr, why = findTrack(proj, trackGuid)
  if not tr then return nil, why end
  return undo(proj, "应用效果链预设", function()
    local before = R.TrackFX_GetCount(tr)
    local added = 0
    for _, fxname in ipairs(names) do
      local idx = R.TrackFX_AddByName(tr, fxname, false, -1)
      if idx and idx >= 0 then added = added + 1 end
    end
    if added ~= #names or R.TrackFX_GetCount(tr) ~= before + #names then
      return nil, "部分插件未能添加（" .. added .. "/" .. #names .. "）。"
    end
    return true
  end)
end

function F.delete(ref)
  local ok, err = available("TrackFX_Delete")
  if not ok then return nil, err end
  local track, index, proj = resolve(ref)
  if not track then return nil, index end
  local _, name = R.TrackFX_GetFXName(track, index, "")
  if R.ShowMessageBox("从轨道移除效果器“" .. tostring(name or "?") .. "”？", "删除效果器", 4) ~= 6 then return nil, "已取消。" end
  track, index, proj = resolve(ref)
  if not track then return nil, index end
  return undo(proj, "删除效果器", function()
    local guid = R.TrackFX_GetFXGUID(track,index)
    R.TrackFX_Delete(track, index)
    if findNode(track,guid) then return nil, "效果器删除失败。" end
    return true
  end)
end
function F.tree(trackGUID)
  local ok, err = listReady()
  if not ok then return {}, err end
  local track, why = findTrack(project(), trackGUID)
  if not track then return {}, why end
  local rows = {}
  walk(project(), track, rows, false, nil, 0)
  return rows
end

-- 1.0 B05: whole-chain preset (.RfxChain + .angelrack.json sidecar).
local function fxchainBlock(chunk)
  local s=chunk:find('<FXCHAIN',1,true) if not s then return nil end
  local depth,pos=0,s
  while pos<=#chunk do
    local nl=chunk:find('\n',pos,true)
    local line=chunk:sub(pos,nl and nl-1 or #chunk)
    if line:match('^%s*<') then depth=depth+1
    elseif line:match('^%s*>%s*$') then
      depth=depth-1
      if depth==0 then return chunk:sub(s,(nl and nl-1 or #chunk)) end
    end
    if not nl then break end
    pos=nl+1
  end
  return nil
end
F._fxchainBlock=fxchainBlock
function F.exportChain(trackGuid,path)
  local tr,why=findTrack(project(),trackGuid) if not tr then return nil,why end
  if not path or path=='' then return nil,'请给出导出路径（.RfxChain）' end
  if not path:lower():match('%.rfxchain$') then path=path..'.RfxChain' end
  local _,chunk=R.GetTrackStateChunk(tr,'',false)
  local block=fxchainBlock(tostring(chunk or ''))
  if not block then return nil,'这条轨道没有效果链' end
  local fh,err=io.open(path,'wb') if not fh then return nil,'无法写入：'..tostring(err) end
  fh:write(block,'\n') fh:close()
  local names={}
  for _,row in ipairs(F.tree(trackGuid)) do names[#names+1]=('    {"name":%q,"container":%s,"parallel":%s}'):format(row.name or '',tostring(row.isContainer or false),tostring(row.parallel or 0)) end
  local meta=path:gsub('%.[Rr]fx[Cc]hain$','.angelrack.json')
  local mh=io.open(meta,'wb')
  if mh then mh:write('{\n  "format":"angelrack/1",\n  "version":"1.0",\n  "fx":\n[\n',table.concat(names,',\n'),'\n]\n}\n') mh:close() end
  local chk=io.open(path,'rb') local got=chk and chk:read('*a') or '' if chk then chk:close() end
  if not got:find('<FXCHAIN',1,true) then return nil,'导出回读校验失败' end
  return true,path
end
function F.importChain(trackGuid,path)
  local tr,why=findTrack(project(),trackGuid) if not tr then return nil,why end
  local fh=io.open(path or '','rb') if not fh then return nil,'读不到 .RfxChain 文件' end
  local data=fh:read('*a') fh:close()
  local block=fxchainBlock(data) or (data:find('<FXCHAIN',1,true) and data)
  if not block then return nil,'文件里没有 FXCHAIN 块' end
  if R.ShowMessageBox('用导入的效果链替换当前轨整条链？（一次撤销可恢复）','安格尔 · 整链预设',4)~=6 then return nil,'已取消' end
  tr,why=findTrack(project(),trackGuid) if not tr then return nil,why end
  return undo(project(),'安格尔：导入整链预设',function()
    local _,chunk=R.GetTrackStateChunk(tr,'',false)
    chunk=tostring(chunk or '')
    local old=fxchainBlock(chunk)
    local merged
    if old then merged=chunk:gsub(old:gsub('%W','%%%0'),function() return block end,1)
    else merged=chunk:gsub('>%s*$',block..'\n>',1) end
    if not R.SetTrackStateChunk(tr,merged,false) then return nil,'整链写入失败' end
    local _,after=R.GetTrackStateChunk(tr,'',false)
    if not tostring(after or ''):find('<FXCHAIN',1,true) then return nil,'整链回读失败' end
    return true
  end)
end

return F
