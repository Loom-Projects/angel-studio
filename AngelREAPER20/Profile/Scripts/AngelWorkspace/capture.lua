local M=...
local r=reaper
local C={on=false,freeze=false,len=3,offset=0,frames=1048576}
r.gmem_attach('AngelStage_Capture2')
function C.index()
 local master=r.GetMasterTrack(0)
 for j=0,r.TrackFX_GetRecCount(master)-1 do
  local i=0x1000000+j
  local _,name=r.TrackFX_GetFXName(master,i,'')
  if name:find('Angel Capture 2',1,true) then return i end
 end
end
function C.start()
 local i=C.index()
 if not i then
  if r.MB('只在安格尔 2.0 的监听 FX 末尾添加 Angel Capture 2。启用后循环暂存监听输出，关闭书房面板后仍继续。停止按钮可结束本次捕捉，导出才会写文件。','开启监听回采',4)~=6 then return end
  local master=r.GetMasterTrack(0)
  r.TrackFX_AddByName(master,'JS: Angel Capture 2',true,-1)
  i=C.index()
 end
 if not i then return '未找到回采 JSFX，请在监听 FX 手动加入 Angel Capture 2' end
 if not r.TrackFX_GetEnabled(r.GetMasterTrack(0),i) then return '回采效果已旁通，请先检查监听链' end
 C.on=true;C.freeze=false;C.offset=0;C.tick=r.gmem_read(6);C.at=0
 C.begin=r.time_precise();r.gmem_write(4,0)
end
function C.tickAudio()
 if not C.on then return end
 local now=r.time_precise()
 local v=r.gmem_read(6)
 if v~=C.tick then C.at=now;C.tick=v end
 r.gmem_write(3,math.max(48000,r.gmem_read(2))*2)
 r.gmem_write(4,C.freeze and 1 or 0)
 C.live=C.at>0 and now-C.at<1
 C.rate=math.floor(r.gmem_read(2))
 C.available=math.min(C.frames,r.gmem_read(1),math.floor((now-C.begin)*C.rate))
end
function C.stop() C.on=false;C.live=false;C.freeze=false;r.gmem_write(3,0);r.gmem_write(4,0) end
function C.save()
 assert(C.freeze and C.live and r.gmem_read(5)==0,'等待音频线程冻结后再导出')
 local rate=C.rate
 local off=math.floor(rate*C.offset)
 local count=math.min(math.floor(rate*C.len),C.available-off)
 assert(count>0 and rate>0,'没有足够的缓冲')
 local first=math.floor(r.gmem_read(0)-off-count)%C.frames
 local dir=M.data..'Captures/'
 r.RecursiveCreateDirectory(dir,0)
 local wav=dir..os.date('Angel_%Y%m%d_%H%M%S_')..r.genGuid():sub(2,9)..'.wav'
 assert(not r.file_exists(wav))
 local f=assert(io.open(wav,'wb'))
 local ok,err=pcall(function()
  assert(f:write(string.pack('<c4I4c4c4I4I2I2I4I4I2I2c4I4','RIFF',36+count*8,'WAVE','fmt ',16,3,2,rate,rate*8,8,32,'data',count*8)))
  local buf={}
  for n=0,count-1 do
   local j=64+(first+n)%C.frames*2
   buf[#buf+1]=string.pack('<ff',r.gmem_read(j),r.gmem_read(j+1))
   if #buf>=4096 then assert(f:write(table.concat(buf)));buf={} end
  end
  assert(f:write(table.concat(buf)))
 end)
 local closed=f:close()
 if not ok or not closed then os.remove(wav);error(err or '写入失败') end
 C.last=wav;return wav
end
return C
