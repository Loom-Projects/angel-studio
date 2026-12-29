local B={}
local R=reaper
local path=R.GetResourcePath()..'/AngelSamples.idx'
function B.row(full)
  local name=full:match('[^/]+$') or full
  local s=' '..name:lower():gsub('[_%.]',' ')..' '
  local raw=name:lower()
  local bpm=tonumber(raw:match('(%d+)%s*bpm')) or tonumber(raw:match('bpm[%s_%-]*(%d+)'))
  if bpm and (bpm<20 or bpm>400) then bpm=nil end
  local bars=tonumber(s:match('%f[%d](%d+)%s*bars?%f[%A]'))
  local key
  for token in s:gmatch('[^%s%-]+') do
    local n,acc,minor=token:match('^([a-g])([#b]?)(m?)$')
    if n then key=n:upper()..acc..minor end
  end
  if key and s:find('%f[%a]min[or]*%f[%A]') and key:sub(-1)~='m' then key=key..'m' end
  local tags=(bpm or '?')..' BPM · '..(key or '?')..' · '..(bars or '?')..' bars'
  return {path=full,lower=full:lower(),name=name,bpm=bpm,bars=bars,key=key,tags=tags,label=tags..'   '..name..'   '..(full:match('^(.*)/') or '')}
end
function B.matches(row,q)
  for v in q:lower():gmatch('%S+') do
    local a,b=v:match('^bpm:(%d+)%-(%d+)$')
    if a then
      if not row.bpm or row.bpm<tonumber(a) or row.bpm>tonumber(b) then return false end
    elseif v:sub(1,4)=='bpm:' then if not row.bpm or row.bpm~=tonumber(v:sub(5)) then return false end
    elseif v:sub(1,5)=='bars:' then if not row.bars or row.bars~=tonumber(v:sub(6)) then return false end
    elseif v:sub(1,4)=='key:' then if not row.key or row.key:lower()~=v:sub(5) then return false end
    elseif not row.lower:find(v,1,true) then return false end
  end
  return true
end
local function signature(roots) return 'QL16|'..table.concat(roots,'|') end
function B.save(roots,files)
  local f=io.open(path..'.part','wb') if not f then return false end
  local ok=f:write(signature(roots),'\n',#files,'\n')
  for _,v in ipairs(files) do if not ok then break end ok=f:write(v.path,'\n') end
  if not f:close() or not ok then return false end
  os.remove(path)
  return os.rename(path..'.part',path)
end
function B.restore(roots)
  local f=io.open(path,'rb') if not f then return end
  local function read()
    if f:read('*l')~=signature(roots) then return end
    local n=tonumber(f:read('*l')) if not n or n<0 or n>100000 or n%1~=0 then return end
    local list={}
    for i=1,n do
      local s=f:read('*l') if not s or s:find('\\',1,true) or s:find('/../',1,true) then return end
      local valid=false
      for _,base in ipairs(roots) do if s:sub(1,#base+1)==base..'/' then valid=true break end end
      if not valid then return end
      list[i]=s
    end
    if not f:read('*l') then return list end
  end
  local ok,data=pcall(read) f:close() if ok then return data end
end
function B.clear() B.peaks=nil B.title=nil B.pending=nil B.current=nil end

-- Peak cache keyed by file CONTENT (size + head/tail fingerprint), never by
-- name or path, so renaming or moving a sample keeps its cached waveform.
local cacheDir=R.GetResourcePath()..'/Scripts/AngelStage/peak_cache'
local function fingerprint(file)
  local f=io.open(file,'rb') if not f then return nil end
  local size=f:seek('end') or 0
  f:seek('set',0)
  local head=f:read(65536) or ''
  local tail=''
  if size>65536 then f:seek('set',size-65536) tail=f:read(65536) or '' end
  f:close()
  local h=2166136261
  local function feed(s)
    for i=1,#s do h=((h~s:byte(i))*16777619)&0xffffffff end
  end
  feed(tostring(size)..':') feed(head) feed(tail)
  return ('%08x_%d'):format(h,size)
end
local function cacheLoad(fp)
  local f=io.open(cacheDir..'/'..fp..'.pk','rb') if not f then return nil end
  local len=tonumber(f:read('*l') or '')
  local line=f:read('*l') or ''
  f:close()
  if not len or len<=0 then return nil end
  local peaks={}
  for v in line:gmatch('%S+') do peaks[#peaks+1]=tonumber(v) or 0 end
  if #peaks<16 then return nil end
  return peaks,len
end
local function cacheSave(fp,peaks,len)
  if R.RecursiveCreateDirectory then pcall(R.RecursiveCreateDirectory,cacheDir,0) end
  local f=io.open(cacheDir..'/'..fp..'.pk','wb') if not f then return end
  local parts={}
  for i,v in ipairs(peaks) do parts[i]=('%.4f'):format(v) end
  f:write(('%.3f\n'):format(len),table.concat(parts,' '),'\n')
  f:close()
end

function B.select(row)
  local same=B.current and B.current.path==row.path
  if not same then B.tries=0 end
  B.clear()
  B.current=row
  B.title=row.name..' · 文件离线'
  if not R.file_exists(row.path) then return nil,B.title end
  -- cached waveform first: instant, no peak build needed
  row._fp=row._fp or fingerprint(row.path)
  if row._fp then
    local peaks,len=cacheLoad(row._fp)
    if peaks then
      B.peaks=peaks
      B.title=('%.3f s · %s · %s'):format(len,row.tags,row.name)
      return true
    end
  end
  local src=R.PCM_Source_CreateFromFile(row.path)
  if not src then return nil,'无法读取文件' end
  local ok,why=pcall(function()
    local len,beats=R.GetMediaSourceLength(src)
    if beats or len<=0 then error('时长不可用') end
    B.title=('%.3f s · %s · %s'):format(len,row.tags,row.name)
    -- ask REAPER to build this file's peaks now (previewed/selected first)
    if R.PCM_Source_BuildPeaks then pcall(R.PCM_Source_BuildPeaks,src,0) end
    local channels=math.min(2,R.GetMediaSourceNumChannels(src))
    local count=512
    local data=R.new_array(count*channels*2)
    local n=R.PCM_Source_GetPeaks(src,count/len,0,channels,count,0,data)&0xfffff
    local peaks,peakMax={},0
    if n>0 then
      local samples=data.table()
      for i=0,math.min(n,count)-1 do
        local m=0
        for c=1,channels do
          local idx=i*channels+c
          m=math.max(m,math.abs(samples[idx]),math.abs(samples[idx+channels*count]))
        end
        peaks[i+1]=m
        if m>peakMax then peakMax=m end
      end
    end
    -- no peaks yet, or all-zero while REAPER is still building: keep retrying
    B.tries=(B.tries or 0)+1
    if (n==0 or peakMax<=0.0001) and B.tries<=24 then
      B.pending=row
      B.title='波形生成中… · '..B.title
      return
    end
    B.peaks=peaks
    if row._fp and #peaks>=16 then cacheSave(row._fp,peaks,len) end
  end)
  R.PCM_Source_Destroy(src)
  if not ok then return nil,why end
  return true
end

-- Previewing a sample puts its waveform first in line.
function B.prioritize(row)
  if B.current and B.current.path==row.path and (B.peaks or B.pending) then return end
  B.tries=0
  B.select(row)
end

local lastRetry=0
function B.retry()
  if not B.pending or B.peaks then return end
  local now=R.time_precise()
  if now-lastRetry<0.5 then return end
  lastRetry=now
  local row=B.pending
  B.pending=nil
  B.select(row)
end
return B
