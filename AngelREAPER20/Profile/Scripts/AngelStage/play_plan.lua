-- Angel play plan: one calculation shared by preview, drag ghost and insert.
-- Rate = manual rate x (quarter-note BPM at target / source BPM); length = source length / rate.
local P = {}
local R = reaper

-- Quarter-note BPM at time t (independent of time-signature denominator).
function P.tempoAt(t, proj)
  proj = proj or 0
  t = t or 0
  if R.TimeMap2_timeToQN and R.TimeMap2_QNToTime then
    local q0 = R.TimeMap2_timeToQN(proj, t)
    local q1 = R.TimeMap2_timeToQN(proj, t + 0.05)
    if q0 and q1 then
      local dq = q1 - q0
      if dq > 0 then return dq / 0.05 * 60 end
    end
  end
  return R.Master_GetTempo()
end

-- o = { len = source seconds, bpm = source BPM or nil, manual = 0.5|1|2, sync = bool, pos = target time }
function P.plan(o)
  o = o or {}
  local len = tonumber(o.len) or 0
  local rate = tonumber(o.manual) or 1
  local synced, dst = false, P.tempoAt(o.pos or 0)
  if o.sync and o.bpm and o.bpm > 0 then
    local sr = dst / o.bpm
    if sr >= 0.25 and sr <= 4 then rate = rate * sr synced = true end
  end
  return { rate = rate, length = len / rate, synced = synced, srcBpm = o.bpm, dstBpm = dst, pitch = true }
end

-- -18 dB default preview, never above -12 dB
function P.previewGain(db)
  db = tonumber(db) or -18
  if db < -36 then db = -36 end
  if db > -12 then db = -12 end
  return 10 ^ (db / 20)
end

return P
