-- Angel RACK / MIX+ / MACRO module v2 (0.62)
-- Rack model over the real container tree, real parallel branches, output stage,
-- structural templates (real crossover / M-S / drive), macros with GUID targets
-- stored in project state, LEARN via GetTouchedOrFocusedFX, automation guard.
local M = {}
local R = reaper
local PROJECT_NS = 'AngelStage'
local OUTPUT = 'JS: AngelStage/RackOutput_v1.jsfx'
local TOOLS = 'JS: AngelStage/RackTools_v1.jsfx'
local CURVES = { 'LINEAR', 'SLOW', 'FAST', 'SMOOTH' }
local dir = debug.getinfo(1, 'S').source:match('^@(.*[/\\])')
local F = dofile(dir .. 'fx.lua')

local function curve(k, v)
  if k == 'SLOW' then return v * v end
  if k == 'FAST' then return math.sqrt(v) end
  if k == 'SMOOTH' then return v * v * (3 - 2 * v) end
  return v
end

local function trackOf(guid)
  for i = 0, R.CountTracks(0) - 1 do
    local t = R.GetTrack(0, i)
    if R.GetTrackGUID(t) == guid then return t end
  end
end

local function clean(v) return tostring(v or ''):gsub('[|;]', ' ') end
local function fmt(v) return string.format('%.4f', v) end

-- ---------- project-scoped storage (falls back to legacy global read only) ----------
local function pget(key)
  local _, v = R.GetProjExtState(0, PROJECT_NS, key)
  if v == nil or v == '' then
    local legacy = R.GetExtState('Angel.SpiderLily.Stage', key)
    if legacy and legacy ~= '' then return legacy end
    return ''
  end
  return v
end
local function pset(key, val)
  R.SetProjExtState(0, PROJECT_NS, key, val)
  local _, v = R.GetProjExtState(0, PROJECT_NS, key)
  return v == val
end

local function tgKey(trackGuid) return 'macro_' .. tostring(trackGuid):gsub('[{}%-]', '') .. '_' end
local function cntKey(trackGuid) return 'macro_count_' .. tostring(trackGuid):gsub('[{}%-]', '') end

function M.macroCount(trackGuid)
  local n = tonumber(pget(cntKey(trackGuid))) or 4
  return math.max(1, math.min(64, n))
end

function M.macroGet(trackGuid, i)
  local raw = pget(tgKey(trackGuid) .. i)
  local name, value, targets = 'Macro ' .. i, 0, {}
  if raw ~= '' then
    local nm, val, ts = raw:match('^([^|]*)|([^|]*)|?(.*)$')
    if nm and nm ~= '' then name = nm end
    value = tonumber(val) or 0
    for item in tostring(ts or ''):gmatch('[^;]+') do
      local fxg, param, lo, hi, cv, alias = item:match('^([^|]+)|([^|]+)|([^|]+)|([^|]+)|([^|]+)|?(.*)$')
      if fxg then
        targets[#targets + 1] = { fxg = fxg, param = tonumber(param) or 0, lo = tonumber(lo) or 0,
          hi = tonumber(hi) or 1, curve = cv, alias = alias or '' }
      end
    end
  end
  return { name = name, value = value, targets = targets }
end

function M.macroSave(trackGuid, i, m)
  local parts = {}
  for _, t in ipairs(m.targets) do
    parts[#parts + 1] = table.concat({ t.fxg, tostring(t.param), fmt(t.lo), fmt(t.hi), t.curve, clean(t.alias) }, '|')
  end
  return pset(tgKey(trackGuid) .. i, clean(m.name) .. '|' .. tostring(m.value) .. '|' .. table.concat(parts, ';'))
end

-- ---------- target resolution (GUID based, re-read every time) ----------
local function rowByGuid(rows, guid)
  for _, r in ipairs(rows) do if r.guid == guid then return r end end
end
local function isOutputRow(r)
  local n = tostring(r.name or ''):lower()
  if n:find('marine rack output',1,true) or n:find('marinepocketstage/',1,true) then return false end
  return n:find('rack output', 1, true) or n:find('rackoutput', 1, true)
end
local function isToolRow(r)
  local n = tostring(r.name or ''):lower()
  return isOutputRow(r) or n:find('rack tools', 1, true)
end

local function resolveTargets(trackGuid, m)
  local rows = F.tree(trackGuid)
  local out, bad = {}, 0
  for _, tg in ipairs(m.targets) do
    local row = rowByGuid(rows, tg.fxg)
    if row and not row.isContainer then
      local n = R.TrackFX_GetNumParams(trackOf(trackGuid), row.addr) or 0
      if tg.param >= 0 and tg.param < n then out[#out + 1] = { tg = tg, row = row } else bad = bad + 1 end
    else
      bad = bad + 1
    end
  end
  return out, bad
end

local function macroGuard(t)
  if R.GetGlobalAutomationOverride and R.GetGlobalAutomationOverride() >= 2 then
    return nil, '全局自动化处于写入模式，请先退出'
  end
  if t and (R.GetMediaTrackInfo_Value(t, 'I_AUTOMODE') or 0) >= 2 then
    return nil, '轨道自动化处于写入模式，请先切回 Read'
  end
  return true
end

local function macroFxFind(t)
  if not t then return nil end
  for idx = 0, R.TrackFX_GetCount(t) - 1 do
    local ok, name = R.TrackFX_GetFXName(t, idx, '')
    if ok and name and name:find('Angel Macro Link') then return idx end
  end
  return nil
end
local function macroEnvVisible(t, i)
  local src = macroFxFind(t)
  if not src or not R.GetFXEnvelope then return false end
  local env = R.GetFXEnvelope(t, src, i - 1, false)
  if not env then return false end
  local _, chunk = R.GetEnvelopeStateChunk(env, '', false)
  return tostring(chunk or ''):match('\nVIS (%d+)') == '1'
end

function M.rows(trackGuid)
  if not trackGuid then return {} end
  local out = {}
  local rows = F.tree(trackGuid)
  for i = 1, M.macroCount(trackGuid) do
    local m = M.macroGet(trackGuid, i)
    local res, bad = resolveTargets(trackGuid, m)
    out[#out + 1] = { label = m.name, value = m.value, macro = i, targets = #m.targets, bad = bad, kind = 'macro',
      envVisible = macroEnvVisible(trackOf(trackGuid), i) }
    for _, it in ipairs(res) do
      local t = trackOf(trackGuid)
      local _, pname = R.TrackFX_GetParamName(t, it.row.addr, it.tg.param, '')
      out[#out + 1] = { label = ('%s › %s   %d%%–%d%%  [%s]'):format(it.row.name, pname or '',
          math.floor(it.tg.lo * 100 + 0.5), math.floor(it.tg.hi * 100 + 0.5), it.tg.curve),
        macro = i, fxg = it.tg.fxg, param = it.tg.param, lo = it.tg.lo, hi = it.tg.hi, kind = 'target' }
    end
    for _, tg in ipairs(m.targets) do
      local row = rowByGuid(rows, tg.fxg)
      if not (row and not row.isContainer and tg.param >= 0 and tg.param < (R.TrackFX_GetNumParams(trackOf(trackGuid), row.addr) or 0)) then
        out[#out + 1] = { label = ('失效目标  %s  参数 %d'):format(tostring(tg.alias ~= '' and tg.alias or tg.fxg), tg.param),
          macro = i, fxg = tg.fxg, param = tg.param, kind = 'invalid' }
      end
    end
  end
  return out
end

-- LINK/UNLINK via native PLINK: macro knob JSFX is the link source,
-- each target follows it (scale=hi-lo, offset=lo). Links live in the
-- project chunk, so they keep working with the deck closed.
local function macroFxAddr(t)
  for idx=0,R.TrackFX_GetCount(t)-1 do
    local ok,name=R.TrackFX_GetFXName(t,idx,'')
    if ok and name and name:find('Angel Macro Link') then return idx end
  end
  local idx=R.TrackFX_AddByName(t,'JS: AngelStage/MacroLink_v1',false,-1)
  if idx<0 then idx=R.TrackFX_AddByName(t,'MacroLink_v1',false,-1) end
  return idx
end
function M.linkMacro(trackGuid,i)
  local t=trackOf(trackGuid) if not t then return nil,'找不到轨道' end
  local m=M.macroGet(trackGuid,i)
  local res,bad=resolveTargets(trackGuid,m)
  if bad>0 then return nil,('有 %d 个目标已失效，先解绑再 LINK'):format(bad) end
  if #res==0 then return nil,'这个宏还没有目标，先 LEARN 绑定' end
  local src=macroFxAddr(t)
  if not src or src<0 then return nil,'宏旋钮 JSFX 加载失败' end
  R.TrackFX_SetParamNormalized(t,src,i-1,m.value or 0)
  for _,it in ipairs(res) do
    local pre=('param.%d.'):format(it.tg.param)
    local sets={{pre..'plink.effect',tostring(src)},{pre..'plink.param',tostring(i+15)},
      {pre..'plink.scale',tostring(it.tg.hi-it.tg.lo)},{pre..'plink.offset',tostring(it.tg.lo)},
      {pre..'plink.active','1'},{pre..'mod.baseline',tostring(it.tg.lo)},{pre..'mod.active','1'}}
    for _,kv in ipairs(sets) do
      if not R.TrackFX_SetNamedConfigParm(t,it.row.addr,kv[1],kv[2]) then
        return nil,('LINK 写入失败：%s %s'):format(it.row.name,kv[1])
      end
    end
  end
  return true,('已 LINK %d 个目标到 Macro %d 旋钮（关掌机也生效）'):format(#res,i)
end
function M.unlinkMacro(trackGuid,i)
  local t=trackOf(trackGuid) if not t then return nil,'找不到轨道' end
  local m=M.macroGet(trackGuid,i)
  local res=resolveTargets(trackGuid,m)
  local n=0
  for _,it in ipairs(res) do
    local pre=('param.%d.'):format(it.tg.param)
    if R.TrackFX_SetNamedConfigParm(t,it.row.addr,pre..'plink.active','0') then n=n+1 end
    R.TrackFX_SetNamedConfigParm(t,it.row.addr,pre..'mod.active','0')
  end
  return true,('已 UNLINK %d 个目标'):format(n)
end

-- Show/hide this macro's envelope lane in the arrange view.
function M.showMacroEnvelope(trackGuid, i)
  local t = trackOf(trackGuid)
  if not t then return nil, '找不到轨道' end
  local src = macroFxAddr(t)
  if not src or src < 0 then return nil, '宏旋钮 JSFX 加载失败' end
  local env = R.GetFXEnvelope(t, src, i - 1, false)
  local had = env ~= nil
  if not env then env = R.GetFXEnvelope(t, src, i - 1, true) end
  if not env then return nil, '无法创建宏包络' end
  local _, chunk = R.GetEnvelopeStateChunk(env, '', false)
  chunk = tostring(chunk or '')
  local cur = chunk:match('\nVIS (%d+)')
  local want = (not had) and '1' or ((cur == '1') and '0' or '1')
  if chunk:find('\nVIS ') then chunk = chunk:gsub('\nVIS %d+', '\nVIS ' .. want, 1) end
  R.SetEnvelopeStateChunk(env, chunk, false)
  local _, after = R.GetEnvelopeStateChunk(env, '', false)
  if tostring(after or ''):match('\nVIS (%d+)') ~= want then return nil, '宏包络显示状态回读失败' end
  return true, want == '1'
end

function M.macroSet(trackGuid, i, value)
  local t = trackOf(trackGuid)
  if not t then return nil, '找不到轨道' end
  local okG, whyG = macroGuard(t)
  if not okG then return nil, whyG end
  local m = M.macroGet(trackGuid, i)
  local v = math.max(0, math.min(1, value))
  local src = macroFxAddr(t)
  if not src or src < 0 then return nil, '宏旋钮 JSFX 加载失败' end
  R.TrackFX_SetParamNormalized(t, src, i - 1, v)
  m.value = v
  if not M.macroSave(trackGuid, i, m) then return nil, '宏状态写入失败' end
  return true
end


function M.bind(trackGuid, i, fxg, param, pname)
  local t = trackOf(trackGuid)
  if not t then return nil, '找不到轨道' end
  if type(param) ~= 'number' or param < 0 then return nil, '参数序号无效' end
  local rows = F.tree(trackGuid)
  local row = rowByGuid(rows, fxg)
  if not row or row.isContainer then return nil, '目标效果器不存在' end
  if isOutputRow(row) then return nil, '输出级不允许绑定到宏' end
  if param >= (R.TrackFX_GetNumParams(t, row.addr) or 0) then return nil, '参数序号超出范围' end
  local m = M.macroGet(trackGuid, i)
  for _, tg in ipairs(m.targets) do
    if tg.fxg == fxg and tg.param == param then return nil, '该参数已经绑定到这个宏' end
  end
  m.targets[#m.targets + 1] = { fxg = fxg, param = param, lo = 0, hi = 1, curve = 'LINEAR', alias = pname or '' }
  if not M.macroSave(trackGuid, i, m) then return nil, '宏状态写入失败' end
  M.linkMacro(trackGuid, i)
  return true
end

function M.unbind(trackGuid, i, fxg, param)
  local m = M.macroGet(trackGuid, i)
  local n = 0
  for k = #m.targets, 1, -1 do
    local tg = m.targets[k]
    if tg.fxg == fxg and tg.param == param then table.remove(m.targets, k) n = n + 1 end
  end
  if n == 0 then return nil, '没有找到该目标' end
  if not M.macroSave(trackGuid, i, m) then return nil, '宏状态写入失败' end
  return true
end

function M.range(trackGuid, i, fxg, param, lo, hi)
  local m = M.macroGet(trackGuid, i)
  local hit
  for _, tg in ipairs(m.targets) do
    if tg.fxg == fxg and tg.param == param then hit = tg end
  end
  if not hit then return nil, '没有这个目标' end
  lo, hi = tonumber(lo), tonumber(hi)
  if not lo or not hi then return nil, '范围无效' end
  hit.lo, hit.hi = math.max(0, math.min(1, lo)), math.max(0, math.min(1, hi))
  if not M.macroSave(trackGuid, i, m) then return nil, '宏状态写入失败' end
  return true
end

function M.curveCycle(trackGuid, i, fxg, param)
  local m = M.macroGet(trackGuid, i)
  local hit
  for _, tg in ipairs(m.targets) do if tg.fxg == fxg and tg.param == param then hit = tg end end
  if not hit then return nil, '没有这个目标' end
  for k, c in ipairs(CURVES) do
    if c == hit.curve then hit.curve = CURVES[(k % #CURVES) + 1] break end
  end
  if not M.macroSave(trackGuid, i, m) then return nil, '宏状态写入失败' end
  local t = trackOf(trackGuid)
  if t then local src = macroFxAddr(t)
    if src and src >= 0 then
      local cv = hit.curve == 'SLOW' and -0.6 or hit.curve == 'FAST' and 0.6 or 0
      R.TrackFX_SetParamNormalized(t, src, i + 7, (cv + 1) / 2)
    end
  end
  return true, hit.curve
end

function M.rename(trackGuid, i, name)
  local m = M.macroGet(trackGuid, i)
  if name and name ~= '' then m.name = name end
  if not M.macroSave(trackGuid, i, m) then return nil, '宏状态写入失败' end
  return true
end

function M.addMacro(trackGuid)
  local n = M.macroCount(trackGuid)
  if n >= 64 then return nil, '最多 64 个宏' end
  n = n + 1
  if not pset(cntKey(trackGuid), tostring(n)) then return nil, '宏数量写入失败' end
  local m = M.macroGet(trackGuid, n)
  M.macroSave(trackGuid, n, m)
  return true, n
end

function M.delMacro(trackGuid, idx)
  local n = M.macroCount(trackGuid)
  if n <= 1 then return nil, '至少保留 1 个宏' end
  idx = tonumber(idx) or n
  if idx < 1 or idx > n then return nil, '宏编号无效' end
  for i = idx, n - 1 do
    local _, nxt = R.GetProjExtState(0, PROJECT_NS, tgKey(trackGuid) .. (i + 1))
    pset(tgKey(trackGuid) .. i, nxt or '')
  end
  pset(tgKey(trackGuid) .. n, '')
  if not pset(cntKey(trackGuid), tostring(n - 1)) then return nil, '宏数量写入失败' end
  return true, n - 1
end

function M.macroNames(trackGuid)
  local out = {}
  for i = 1, M.macroCount(trackGuid) do
    local m = M.macroGet(trackGuid, i)
    out[#out + 1] = { index = i, name = m.name, targets = #m.targets }
  end
  return out
end

-- LEARN: GetTouchedOrFocusedFX, direct param index (no -1), exact GUID match.
function M.learn(trackGuid, i)
  local t = trackOf(trackGuid)
  if not t then return nil, '找不到轨道' end
  local ret, tridx, itidx, takeidx, fxidx, parmidx
  if R.GetTouchedOrFocusedFX then ret, tridx, itidx, takeidx, fxidx, parmidx = R.GetTouchedOrFocusedFX(0) end
  if not ret or ret == 0 then
    if R.GetLastTouchedFX then
      local ok, tn, fx, prm = R.GetLastTouchedFX()
      if ok then
        local mynum = R.CSurf_TrackToID(t, false)
        if tn == mynum then fxidx, parmidx, itidx, takeidx = fx, prm, -1, -1 ret = 1 end
      end
    end
  end
  if not ret or ret == 0 then return nil, '还没有触碰任何参数：先在插件窗口动一下参数再点 LEARN' end
  if (itidx or -1) >= 0 or (takeidx or -1) >= 0 then return nil, 'take / MIDI 效果器不支持，仅绑定轨道 FX' end
  if tridx == -1 then return nil, '主轨（Master）效果器不支持绑定，请在轨道上使用' end
  local myIdx = (R.GetMediaTrackInfo_Value(t, 'IP_TRACKNUMBER') or 1) - 1
  if tridx and tridx >= 0 and tridx ~= myIdx then return nil, '最后触碰的参数不在当前轨道' end
  if type(fxidx) ~= 'number' or fxidx < 0 then return nil, '没有得到效果器序号' end
  local fxg = R.TrackFX_GetFXGUID(t, fxidx)
  local rows = F.tree(trackGuid)
  local row = fxg and rowByGuid(rows, fxg)
  if not row and R.GetLastTouchedFX then
    local ok2, tn2, fx2, prm2 = R.GetLastTouchedFX()
    if ok2 then
      fxg = R.TrackFX_GetFXGUID(t, fx2)
      row = fxg and rowByGuid(rows, fxg)
      parmidx = prm2
    end
  end
  if not row then return nil, '最后触碰的效果器不在这条轨道上（或已被移出）' end
  if row.isContainer then return nil, '容器本身没有可绑定参数' end
  if isToolRow(row) then return nil, '输出级 / 机架工具不允许绑定到宏' end
  local param = parmidx
  if type(param) ~= 'number' or param < 0 then return nil, '没有得到参数序号' end
  local np = R.TrackFX_GetNumParams(t, row.addr) or 0
  if param >= np then return nil, ('参数序号 %d 超出范围（共 %d 个）'):format(param, np) end
  local _, pname = R.TrackFX_GetParamName(t, row.addr, param, '')
  local okb, why = M.bind(trackGuid, i, row.guid, param, pname or '')
  if not okb then return nil, why end
  return true, row.name .. ' › ' .. tostring(pname or ('参数 ' .. param))
end

-- ---------- rack model ----------
function M.racks(trackGuid)
  local rows = F.tree(trackGuid)
  local out = {}
  for _, r in ipairs(rows) do
    if r.isContainer and (r.depth or 0) == 0 and not (r.name or ''):match('^MPS Rack %- ') then
      out[#out + 1] = r
    end
  end
  return out, rows
end

local function selKey(trackGuid) return 'rack_sel_' .. tostring(trackGuid):gsub('[{}%-]', '') end

function M.selectRack(trackGuid, rackGuid)
  if not pset(selKey(trackGuid), rackGuid or '') then return nil, '机架选择写入失败' end
  return true
end

local function rackScore(trackGuid, rows, r)
  -- branches = child containers
  local branches = 0
  for _, c in ipairs(rows) do if c.parentAddr == r.addr and c.isContainer then branches = branches + 1 end end
  return branches
end

function M.rackOf(trackGuid)
  local racks, rows = M.racks(trackGuid)
  if #racks == 0 then return nil, rows end
  local sel = pget(selKey(trackGuid))
  if sel ~= '' then
    for _, r in ipairs(racks) do if r.guid == sel then return r, rows end end
  end
  -- prefer the newest usable rack: most branch containers, then later position
  local best
  for _, r in ipairs(racks) do
    local sc = rackScore(trackGuid, rows, r)
    if sc > 0 then best = r end
  end
  return best or racks[#racks], rows
end

local function findRow(rows, guid) return rowByGuid(rows, guid) end

local function setWet(trackGuid, rowGuid, v)
  local t = trackOf(trackGuid)
  local rows = F.tree(trackGuid)
  local r = findRow(rows, rowGuid)
  if not t or not r then return nil, '容器已变化' end
  local k = R.TrackFX_GetParamFromIdent(t, r.addr, ':wet')
  if not k or k < 0 then return nil, '该容器没有 Wet 参数' end
  R.TrackFX_SetParamNormalized(t, r.addr, k, v)
  local got = R.TrackFX_GetParamNormalized(t, r.addr, k)
  if type(got) ~= 'number' or math.abs(got - v) > 0.01 then return nil, 'Wet 回读失败' end
  return true
end
M.setWet = setWet

local function addChild(trackGuid, parentGuid, plugin)
  local t = trackOf(trackGuid)
  if not t then return nil, '找不到轨道' end
  local rows = F.tree(trackGuid)
  local p = findRow(rows, parentGuid)
  if not p then return nil, '父容器不存在' end
  local known = {}
  for _, r in ipairs(rows) do if r.parentAddr == p.addr then known[r.guid] = true end end
  local addr = p.cbase + p.cstep * (p.children + 1)
  local idx = R.TrackFX_AddByName(t, plugin or 'Container', false, -1000 - addr)
  if not idx or idx < 0 then return nil, '宿主拒绝添加 ' .. tostring(plugin or 'Container') end
  local rows2 = F.tree(trackGuid)
  local p2 = findRow(rows2, parentGuid)
  if p2 then
    for _, r in ipairs(rows2) do
      if r.parentAddr == p2.addr and not known[r.guid] then
        if plugin == nil and not r.isContainer then break end
        return r, p2
      end
    end
  end
  return nil, '回读失败：未找到新增项'
end
M._addChild = addChild

local function newTopContainer(trackGuid)
  local before = {}
  for _, r in ipairs(F.tree(trackGuid)) do if r.isContainer then before[r.guid] = true end end
  local ok, why = F.addContainer(trackGuid)
  if not ok then return nil, why end
  for _, r in ipairs(F.tree(trackGuid)) do
    if r.isContainer and (r.depth or 0) == 0 and not before[r.guid] then return r end
  end
  return nil, '新容器回读失败'
end

local function renameRow(trackGuid, rowGuid, name)
  local t = trackOf(trackGuid)
  local r = findRow(F.tree(trackGuid), rowGuid)
  if not t or not r then return nil, '容器已变化' end
  R.TrackFX_SetNamedConfigParm(t, r.addr, 'renamed_name', name)
  local _, v = R.TrackFX_GetNamedConfigParm(t, r.addr, 'renamed_name')
  if v ~= name then return nil, '改名回读失败' end
  return true
end
M.renameRow = renameRow

local function setParallel(trackGuid, rowGuid, on)
  local t = trackOf(trackGuid)
  local r = findRow(F.tree(trackGuid), rowGuid)
  if not t or not r then return nil, '容器已变化' end
  R.TrackFX_SetNamedConfigParm(t, r.addr, 'parallel', on and '1' or '0')
  local _, v = R.TrackFX_GetNamedConfigParm(t, r.addr, 'parallel')
  if (tonumber(v or 0) or 0) ~= (on and 1 or 0) then return nil, '并联标记回读失败' end
  return true
end

function M.newRack(trackGuid)
  local t = trackOf(trackGuid)
  if not t then return nil, '找不到轨道' end
  local rack, why = newTopContainer(trackGuid)
  if not rack then return nil, why end
  local b1, e1 = addChild(trackGuid, rack.guid, nil)
  if not b1 then return nil, e1 end
  local b2, e2 = addChild(trackGuid, rack.guid, nil)
  if not b2 then return nil, e2 end
  setParallel(trackGuid, b1.guid, false)
  local okp, whyp = setParallel(trackGuid, b2.guid, true)
  if not okp then return nil, whyp end
  setWet(trackGuid, b1.guid, 1)
  local okw = setWet(trackGuid, b2.guid, 0)
  M.selectRack(trackGuid, rack.guid)
  return true, { rack = rack.guid, branch1 = b1.guid, branch2 = b2.guid, silent = okw and true or false }
end

function M.addDry(trackGuid)
  local t = trackOf(trackGuid)
  if not t then return nil, '找不到轨道' end
  local rack, rows = M.rackOf(trackGuid)
  if not rack then return nil, '还没有并联机架（先新建并联组或结构模板）' end
  local b, why = addChild(trackGuid, rack.guid, nil)
  if not b then return nil, why end
  local okp, whyp = setParallel(trackGuid, b.guid, true)
  if not okp then return nil, whyp end
  renameRow(trackGuid, b.guid, '干声 DRY')
  setWet(trackGuid, b.guid, 1)
  return true, b.guid
end

function M.addSerialChain(trackGuid, name)
  local t = trackOf(trackGuid)
  if not t then return nil, '找不到轨道' end
  local c, why = newTopContainer(trackGuid)
  if not c then return nil, why end
  renameRow(trackGuid, c.guid, name or '串联链')
  setWet(trackGuid, c.guid, 0)
  M.selectRack(trackGuid, c.guid)
  return true, c.guid
end

-- templates with real DSP: Low protect (complementary 1st order crossover),
-- Parallel drive (dry + tanh drive), Dry + Wet, Mid + Side.
local TEMPLATES = {
  { kind = 'lowprotect', name = 'Low protect（低通/高通互补分频）' },
  { kind = 'drive', name = 'Parallel drive（干声 + 饱和）' },
  { kind = 'drywet', name = 'Dry + Wet（直通 + 处理）' },
  { kind = 'ms', name = 'Mid + Side（中侧分离）' },
}
M.templates = TEMPLATES

local function addBranchWith(trackGuid, rackGuid, parallel, name, items, wet)
  local b, why = addChild(trackGuid, rackGuid, nil)
  if not b then return nil, why end
  if parallel then
    local okp, whyp = setParallel(trackGuid, b.guid, true)
    if not okp then return nil, whyp end
  end
  if name then renameRow(trackGuid, b.guid, name) end
  for _, it in ipairs(items or {}) do
    local r2, e2 = addChild(trackGuid, b.guid, nil)
    if not r2 then return nil, e2 end
    -- 'Container'? no: item is a plugin name; add plugin into branch container
    -- addChild handles plugin == nil -> container; for plugin names use addChild with name
  end
  return b, nil
end

local function addFxTo(trackGuid, containerGuid, plugin, params)
  local r, why = addChild(trackGuid, containerGuid, plugin)
  if not r then return nil, why end
  local t = trackOf(trackGuid)
  if params then
    for idx, v in pairs(params) do
      R.TrackFX_SetParamNormalized(t, r.addr, idx, v)
    end
  end
  return r
end

function M.template(trackGuid, kind)
  local t = trackOf(trackGuid)
  if not t then return nil, '找不到轨道' end
  local rack, why = newTopContainer(trackGuid)
  if not rack then return nil, why end
  local label = kind
  for _, tp in ipairs(TEMPLATES) do if tp.kind == kind then label = tp.name end end
  renameRow(trackGuid, rack.guid, label)

  local function branch(name, parallel, wet)
    local b, e = addChild(trackGuid, rack.guid, nil)
    if not b then return nil, e end
    if parallel then setParallel(trackGuid, b.guid, true) end
    if name then renameRow(trackGuid, b.guid, name) end
    if wet then setWet(trackGuid, b.guid, wet) end
    return b
  end

  if kind == 'lowprotect' then
    local lo, e1 = branch('低频 LOW', false, 1)
    if not lo then return nil, e1 end
    if not addFxTo(trackGuid, lo.guid, TOOLS, { [0] = 0 }) then return nil, '无法添加分频工具' end
    local hi, e2 = branch('高频 HIGH（失真）', true, 1)
    if not hi then return nil, e2 end
    if not addFxTo(trackGuid, hi.guid, TOOLS, { [0] = 1 }) then return nil, '无法添加分频工具' end
  elseif kind == 'drive' then
    local dry, e1 = branch('干声 DRY', false, 1)
    if not dry then return nil, e1 end
    local dr, e2 = branch('饱和 DRIVE', true, 0.5)
    if not dr then return nil, e2 end
    if not addFxTo(trackGuid, dr.guid, TOOLS, { [0] = 4 }) then return nil, '无法添加驱动工具' end
  elseif kind == 'drywet' then
    local dry, e1 = branch('干声 DRY', false, 1)
    if not dry then return nil, e1 end
    local wetb, e2 = branch('处理 WET（放插件）', true, 0)
    if not wetb then return nil, e2 end
  elseif kind == 'ms' then
    local mid, e1 = branch('Mid', false, 1)
    if not mid then return nil, e1 end
    if not addFxTo(trackGuid, mid.guid, TOOLS, { [0] = 2 }) then return nil, '无法添加中侧工具' end
    local side, e2 = branch('Side', true, 1)
    if not side then return nil, e2 end
    if not addFxTo(trackGuid, side.guid, TOOLS, { [0] = 3 }) then return nil, '无法添加中侧工具' end
  else
    return nil, '未知模板：' .. tostring(kind)
  end
  M.selectRack(trackGuid, rack.guid)
  return true, rack.guid
end

function M.branches(trackGuid, rackGuid)
  local rack, rows = M.rackOf(trackGuid)
  if rackGuid then
    for _, r in ipairs(rows) do if r.guid == rackGuid then rack = r end end
  end
  if not rack then return {}, nil end
  local t = trackOf(trackGuid)
  local out = {}
  for _, r in ipairs(rows) do
    if r.parentAddr == rack.addr and r.isContainer then
      local k = t and R.TrackFX_GetParamFromIdent(t, r.addr, ':wet') or -1
      local level = (t and k and k >= 0) and R.TrackFX_GetParamNormalized(t, r.addr, k) or 1
      local js, mute, solo = nil, 0, 1
      local kids = 0
      for _, c in ipairs(rows) do
        if c.parentAddr == r.addr then
          kids = kids + 1
          if isOutputRow(c) then
            js = c.addr
            mute = R.TrackFX_GetParamNormalized(t, c.addr, 2) or 0
            solo = R.TrackFX_GetParamNormalized(t, c.addr, 3) or 1
          end
        end
      end
      out[#out + 1] = { addr = r.addr, guid = r.guid, label = r.label, parallel = r.parallel or 0,
        levelK = k, level = level, output = js, mute = mute, solo = solo, kids = kids }
    end
  end
  return out, rack
end

function M.enableMixPlus(trackGuid, rackGuid)
  do local g_,w_ = macroGuard(trackOf(trackGuid)) if not g_ then return nil, w_ end end
  local t = trackOf(trackGuid)
  if not t then return nil, '找不到轨道' end
  local branches, rack = M.branches(trackGuid, rackGuid)
  if not rack then return nil, '还没有机架（先新建并联组或结构模板）' end
  if #branches == 0 then return nil, '这不是并联机架：没有分支容器。请用「新建并联组」或「结构模板」' end
  local added = 0
  for _, b in ipairs(branches) do
    if not b.output then
      local rows = F.tree(trackGuid)
      local br = findRow(rows, b.guid)
      if br then
        local addr = br.cbase + br.cstep * (br.children + 1)
        R.TrackFX_AddByName(t, OUTPUT, false, -1000 - addr)
        added = added + 1
      end
    end
  end
  -- verify by readback
  local after, rack2 = M.branches(trackGuid, rack.guid)
  local missing, dup = 0, 0
  for _, b in ipairs(after) do
    if not b.output then missing = missing + 1 end
  end
  if missing > 0 then return nil, ('仍有 %d 条分支没有输出级（宿主拒绝插入）'):format(missing) end
  return true, { added = added, branches = #after, rack = rack.guid }
end

function M.setOutputsEnabled(trackGuid, on)
  do local g_,w_ = macroGuard(trackOf(trackGuid)) if not g_ then return nil, w_ end end
  local t = trackOf(trackGuid)
  local branches = M.branches(trackGuid)
  local n = 0
  for _, b in ipairs(branches) do
    if b.output then
      R.TrackFX_SetEnabled(t, b.output, on and true or false)
      local got = R.TrackFX_GetEnabled(t, b.output)
      if (got == true) == (on and true or false) then n = n + 1 end
    end
  end
  if n == 0 then return nil, '这条轨上没有输出级' end
  return true, n
end

function M.outputsEnabled(trackGuid)
  local t = trackOf(trackGuid)
  local branches = M.branches(trackGuid)
  local total, on = 0, 0
  for _, b in ipairs(branches) do
    if b.output then total = total + 1 if R.TrackFX_GetEnabled(t, b.output) then on = on + 1 end end
  end
  return total, on
end

function M.setLevel(trackGuid, branchAddr, v)
  do local g_,w_ = macroGuard(trackOf(trackGuid)) if not g_ then return nil, w_ end end
  local t = trackOf(trackGuid)
  if not t then return nil, '找不到轨道' end
  v = math.max(0, math.min(1, v))
  for _, b in ipairs(M.branches(trackGuid)) do
    if b.addr == branchAddr then
      if not b.levelK or b.levelK < 0 then return nil, '该分支没有 Wet 参数' end
      R.TrackFX_SetParamNormalized(t, b.addr, b.levelK, v)
      local got = R.TrackFX_GetParamNormalized(t, b.addr, b.levelK)
      if type(got) ~= 'number' or math.abs(got - v) > 0.01 then return nil, '电平回读失败' end
      return true
    end
  end
  return nil, '分支已变化，请刷新'
end

function M.mute(trackGuid, branchAddr, on)
  do local g_,w_ = macroGuard(trackOf(trackGuid)) if not g_ then return nil, w_ end end
  local t = trackOf(trackGuid)
  for _, b in ipairs(M.branches(trackGuid)) do
    if b.addr == branchAddr then
      if not b.output then return nil, '该分支还没有输出级（先补齐输出级）' end
      R.TrackFX_SetParamNormalized(t, b.output, 2, on and 1 or 0)
      return true
    end
  end
  return nil, '分支已变化'
end

function M.solo(trackGuid, branchAddr)
  do local g_,w_ = macroGuard(trackOf(trackGuid)) if not g_ then return nil, w_ end end
  local t = trackOf(trackGuid)
  local bs = M.branches(trackGuid)
  local found = false
  for _, b in ipairs(bs) do
    if b.output then
      if b.addr == branchAddr then found = true end
      R.TrackFX_SetParamNormalized(t, b.output, 3, b.addr == branchAddr and 1 or 0)
    end
  end
  if not found then return nil, '没有这个分支' end
  return true
end

function M.unsolo(trackGuid)
  local t = trackOf(trackGuid)
  for _, b in ipairs(M.branches(trackGuid)) do
    if b.output then R.TrackFX_SetParamNormalized(t, b.output, 3, 1) end
  end
  return true
end

function M.fxOnTrack(trackGuid)
  local rows = F.tree(trackGuid)
  local out = {}
  for _, r in ipairs(rows) do
    if not r.isContainer and not isOutputRow(r) then
      out[#out + 1] = { addr = r.addr, guid = r.guid, label = r.label, depth = r.depth or 0, name = r.name }
    end
  end
  return out
end

function M.fxInRack(trackGuid)
  local rack, rows = M.rackOf(trackGuid)
  local out = {}
  if not rack then return out end
  local inside, seen = {}, {}
  for _, r in ipairs(rows) do
    if r.parentAddr == rack.addr then inside[r.guid] = true end
  end
  for _, r in ipairs(rows) do
    if not r.isContainer and inside[r.guid] and not isOutputRow(r) and not seen[r.guid] then out[#out + 1] = { addr = r.addr, guid = r.guid, label = r.label } end
  end
  return out
end

function M.paramList(trackGuid, addr)
  local t = trackOf(trackGuid)
  local out = {}
  if not t then return out end
  for k = 0, (R.TrackFX_GetNumParams(t, addr) or 0) - 1 do
    local _, nm = R.TrackFX_GetParamName(t, addr, k, '')
    out[#out + 1] = { index = k, label = nm }
  end
  return out
end

-- 1.0 B02: hold-to-listen a branch (solo while held, exact restore on release).
local listenState=nil
function M.listenStart(trackGuid,branchAddr)
  if listenState then return nil,'已在试听中，先松开' end
  local branches=M.branches(trackGuid)
  if #branches==0 then return nil,'没有并联分支' end
  local missing=false for _,b in ipairs(branches) do if not b.output then missing=true end end
  if missing then
    local ok,why=M.enableMixPlus(trackGuid)
    if not ok then return nil,why end
    branches=M.branches(trackGuid)
  end
  local saved={}
  for _,b in ipairs(branches) do saved[#saved+1]={addr=b.addr,mute=b.mute,level=b.level} end
  local ok,why=M.solo(trackGuid,branchAddr)
  if not ok then return nil,why end
  listenState={track=trackGuid,saved=saved}
  return true
end
function M.listenEnd()
  if not listenState then return true end
  local st=listenState listenState=nil
  local ok=true
  for _,b in ipairs(st.saved) do
    if not M.mute(st.track,b.addr,(b.mute or 0)>0.5) then ok=false end
  end
  return ok or nil, ok and nil or '试听恢复未完全成功，请检查分支静音'
end
function M.listening() return listenState~=nil end

return M
