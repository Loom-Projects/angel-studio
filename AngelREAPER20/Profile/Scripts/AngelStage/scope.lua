-- Audio scope helpers: pre-FX track samples, FFT spectrum, stereo correlation.
local Q={}
local R=reaper
local SR=48000
local N=1024
Q.SR=SR
Q.N=N

local function findTrack(guid)
  for i=0,R.CountTracks(0)-1 do
    local t=R.GetTrack(0,i)
    if R.GetTrackGUID(t)==guid then return t end
  end
end

function Q.fetch(guid,count)
  Q.SR=SR
  local tr=guid and findTrack(guid)
  if not tr then return nil end
  local pos=R.GetPlayPosition()
  if not pos or pos<0 then pos=R.GetCursorPosition() end
  local start=math.max(0,pos-count/SR)
  local acc=R.CreateTrackAudioAccessor(tr)
  if not acc then return nil end
  local buf=R.new_array(count*2)
  local got=R.GetAudioAccessorSamples(acc,SR,2,start,count,buf)
  R.DestroyAudioAccessor(acc)
  if not got or got<=0 then return nil end
  local t=buf.table()
  local L,Rr={},{}
  for i=1,count do L[i]=t[2*i-1] Rr[i]=t[2*i] end
  return L,Rr
end

-- Interleaved signed 16-bit samples, hex encoded by the extension on the UI thread.
function Q.output()
  if not R.Angel_ReadOutput then return end
  local data=R.Angel_ReadOutput()
  if not data or #data~=8+N*8 then return end
  local sr=tonumber(data:sub(1,8),16)
  if not sr or sr<8000 then return end
  Q.SR=sr
  local function sample(pos)
    local v=tonumber(data:sub(pos,pos+3),16)
    if v>=32768 then v=v-65536 end
    return v/32768
  end
  local l,r={},{}
  for i=1,N do l[i],r[i]=sample(i*8+1),sample(i*8+5) end
  return l,r
end

function Q.fft(L,Rr,n)
  n=n or N
  local re,im={},{}
  for i=1,n do
    local w=0.5-0.5*math.cos(2*math.pi*(i-1)/(n-1))
    re[i]=((L[i] or 0)+(Rr[i] or 0))*0.5*w
    im[i]=0
  end
  local j=0
  for i=1,n do
    local other=j+1
    if i<other then re[i],re[other]=re[other],re[i] im[i],im[other]=im[other],im[i] end
    local bit=n>>1
    while j>=bit and bit>0 do j=j-bit bit=bit>>1 end
    j=j+bit
  end
  local len=2
  while len<=n do
    local ang=-2*math.pi/len
    local wr,wi=math.cos(ang),math.sin(ang)
    for i=1,n,len do
      local cr,ci=1,0
      for k=0,len/2-1 do
        local a=i+k local b=a+len/2
        local tr=re[b]*cr-im[b]*ci
        local ti=re[b]*ci+im[b]*cr
        re[b]=re[a]-tr im[b]=im[a]-ti
        re[a]=re[a]+tr im[a]=im[a]+ti
        cr,ci=cr*wr-ci*wi,cr*wi+ci*wr
      end
    end
    len=len<<1
  end
  local mags={}
  local norm=math.max(1,(n-1)/4)
  for k=1,n//2 do mags[k]=math.sqrt(re[k]*re[k]+im[k]*im[k])/norm end
  mags[1]=mags[1]/2
  return mags
end

function Q.corr(L,Rr)
  local sl,sr,sxy=0,0,0
  for i=1,#L do local a,b=L[i],Rr[i] sl=sl+a*a sr=sr+b*b sxy=sxy+a*b end
  if sl<=0 or sr<=0 then return nil end
  return sxy/math.sqrt(sl*sr)
end
return Q
