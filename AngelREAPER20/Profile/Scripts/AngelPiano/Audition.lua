-- 钢琴窗 · 只在「听原始 / 听变换」时生成选中音符的临时 MIDI 源。
-- 调用方为 Review.lua，依赖 SWS 的轨道预览，不触碰工程、走带、轨道录音和键盘输入。
-- 异常或停止后移除本次命名的文件。SWS 可能异步关句柄，故在后续帧重试清理。
local R=reaper
local A={}
local pending,preview={},nil

-- SMF 的时间差为 7 位大端变长数。固定 120 BPM 只是离线时钟，时间由工程速度图换算。
local function delta(n)
  assert(n>=0 and n<0x10000000,'试听跨度过长，请缩小选区')
  local s=string.char(n&127)
  while n>=128 do n=n>>7;s=string.char((n&127)|128)..s end
  return s
end
function A.encode(events,seconds,anchor)
  local out={'\0\255\81\3\7\161\32'}
  local last=0
  for _,e in ipairs(events) do
    local tick=math.max(last,math.floor((seconds(e.pos)-anchor)*1920+.5))
    out[#out+1]=delta(tick-last)..e.msg
    last=tick
  end
  out[#out+1]=delta(96)..'\255\47\0'
  local bytes=table.concat(out)
  return 'MThd'..string.pack('>I4I2I2I2',6,0,1,960)..'MTrk'..string.pack('>I4',#bytes)..bytes,last/1920+.05
end

-- 文件名只从本台机器的临时目录和宿主 GUID 生成，绝不以工程名、曲名或音轨名建文件。
function A.clean()
  for name in pairs(pending) do
    if os.remove(name) or not R.file_exists(name) then pending[name]=nil end
  end
end
function A.stop()
  if preview then pcall(R.CF_Preview_Stop,preview);preview=nil end
  A.clean()
end
function A.play(p,track,bytes)
  A.stop()
  if not R.CF_Preview_SetOutputTrack then return false,'请检查 SWS 轨道试听扩展' end
  if R.EnumProjects(-1,'')~=p or R.GetPlayStateEx(p)~=0 or not R.ValidatePtr2(p,track,'MediaTrack*') then
    return false,'请停播并返回原工程'
  end
  if R.GetMediaTrackInfo_Value(track,'I_AUTOMODE')>=2 or R.GetGlobalAutomationOverride()>=2 then
    return false,'请先退出自动化写入'
  end
  local dir=os.getenv('TEMP') or os.getenv('TMP')
  if not dir or not dir:match('^%a:[/\\]') then return false,'本地临时目录不可用' end
  local path=dir..'/AngelPiano-'..R.genGuid():gsub('[^%x]','')..'.mid'
  if R.file_exists(path) then return false,'临时路径冲突' end
  local f=io.open(path,'wb')
  if not f then return false,'无法创建试听缓存' end
  pending[path]=true
  local write=f:write(bytes)
  if not f:close() or not write then A.clean();return false,'写入试听缓存失败' end
  local src=R.PCM_Source_CreateFromFile(path)
  if not src then A.clean();return false,'无法读取试听缓存' end
  preview=R.CF_CreatePreview(src)
  R.PCM_Source_Destroy(src)
  if not preview or not R.CF_Preview_SetOutputTrack(preview,p,track) or not R.CF_Preview_Play(preview) then
    A.stop();return false,'轨道无法试听，请检查乐器和 SWS'
  end
  return true
end
return A
