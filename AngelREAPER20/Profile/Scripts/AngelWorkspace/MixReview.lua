-- 安格尔版本页与 MCP 共用的混音差异。仅在主动快照/比较时读取，不在播放帧轮询插件。
-- 参数以宿主公开的归一值比较。不会加载音色、打开 FX 窗口或自行解析厂商私有数据。
local M,J=...
local r=reaper
local D={}
-- 用标识而非列表下标匹配同一插件。限制大音源枚举开销，截断状态必须进入结果。
function D.sample(tr)
 local rows={}
 local function add(k,title,val,display)
  rows[#rows+1]=J.join({k,title,('%.10g'):format(val),display})
 end
 local function volume(n)return n>0 and ('%.2f dB'):format(20*math.log(n,10)) or '−∞ dB' end
 local v=r.GetMediaTrackInfo_Value(tr,'D_VOL')
 add('vol','音量',v,volume(v))
 v=r.GetMediaTrackInfo_Value(tr,'D_PAN')
 add('pan','声像',v,('%+.2f'):format(v))
 for _,k in ipairs({'B_MUTE','I_SOLO','I_RECARM','B_MAINSEND','D_WIDTH'}) do
  local names={B_MUTE='静音',I_SOLO='独奏',I_RECARM='录音待命',B_MAINSEND='主发送',D_WIDTH='宽度'}
  v=r.GetMediaTrackInfo_Value(tr,k)
  add(k,names[k],v,('%.3g'):format(v))
 end
 local repeated={}
 for i=0,r.GetTrackNumSends(tr,0)-1 do
  local dst=r.GetTrackSendInfo_Value(tr,0,i,'P_DESTTRACK')
  if dst then
   local id=r.GetTrackGUID(dst)
   repeated[id]=(repeated[id] or 0)+1
   local name='发送 '..select(2,r.GetTrackName(dst))..' #'..repeated[id]
   local key='aux/'..id..'/'..repeated[id]
   local n=r.GetTrackSendInfo_Value(tr,0,i,'D_VOL')
   add(key,name,n,volume(n))
   local m=r.GetTrackSendInfo_Value(tr,0,i,'B_MUTE')
   add(key..'/mute',name..' 静音',m,tostring(m))
  end
 end
 local budget=1024
 local clipped=false
 for i=0,r.TrackFX_GetCount(tr)-1 do
  local id=r.TrackFX_GetFXGUID(tr,i)
  local _,name=r.TrackFX_GetFXName(tr,i,'')
  local enabled=r.TrackFX_GetEnabled(tr,i)
  add(id,name,enabled and 1 or 0,enabled and '开启' or '旁通')
  -- 离线状态必须保持原状。避免每个参数都跨进程向插件请求一次格式化文字。
  if not r.TrackFX_GetOffline(tr,i) then
   local n=r.TrackFX_GetNumParams(tr,i)
   local count=math.min(n,budget,256)
   if count<n then clipped=true end
   for j=0,count-1 do
    local value=r.TrackFX_GetParamNormalized(tr,i,j)
    local _,label=r.TrackFX_GetParamName(tr,i,j,'')
    if value and value==value then
     add(id..'/'..j,name..' · '..(label~='' and label or ('#'..j)),value,('%.5f'):format(value))
    end
   end
   budget=budget-count
  else clipped=true end
 end
 return table.concat(rows,'\n')..(clipped and '\n!partial' or '')
end
-- 两边都保留原始显示值，区分真正删除和因离线/上限造成的不可比。仅回传前 24 项。
function D.diff(left,right)
 if not left or not right then return {},'旧快照没有参数记录' end
 local function parse(body)
  local keys,map={},{}
  for line in body:gmatch('[^\n]+') do
   local a=J.split(line)
   if #a==4 and tonumber(a[3]) then keys[#keys+1]=a[1];map[a[1]]=a end
  end
  return keys,map
 end
 local keys,a=parse(left)
 local all,b=parse(right)
 for _,k in ipairs(all) do if not a[k] then keys[#keys+1]=k end end
 local result,n={},0
 for _,k in ipairs(keys) do
  local x,y=a[k],b[k]
  if not x or not y or math.abs(tonumber(x[3])-tonumber(y[3]))>1e-6 then
   n=n+1
   if n<=24 then result[n]=(x or y)[2]..'    '..(x and x[4] or '未记录')..' → '..(y and y[4] or '未记录') end
  end
 end
 local partial=left:find('!partial',1,true) or right:find('!partial',1,true)
 return result,('混音差异 %d 项'):format(n)..(n>24 and ' · 显示前 24 项' or '')..(partial and ' · 参数未覆盖全部' or '')
end
-- 生成本机依赖表供换盘时复查。只列实际路径和宿主可见名称，Kontakt 内部采样不作无依据推断。
function D.inventory(p)
 if not J.active(p) or r.GetPlayStateEx(p)~=0 then return false,'请停止走带后导出' end
 local rows={'轨号\t轨道\t类别\t名称或路径\t状态'}
 local function clean(s)
  local label=tostring(s or ''):gsub('[\t\r\n]',' ')
  if label:match('^%s*[=+@%-]') then return "'"..label end
  return label
 end
 for n=-1,r.CountTracks(p)-1 do
  local tr=n==-1 and r.GetMasterTrack(p) or r.GetTrack(p,n)
  local name=select(2,r.GetTrackName(tr))
  local function emit(kind,label,status)
   rows[#rows+1]=table.concat({n+1,clean(name),kind,clean(label),clean(status)},'\t')
  end
  local visited={}
  local function fx(i)
   if visited[i] then return end
   visited[i]=true
   local _,label=r.TrackFX_GetFXName(tr,i,'')
   emit('轨道 FX',label,r.TrackFX_GetOffline(tr,i) and '离线' or r.TrackFX_GetEnabled(tr,i) and '启用' or '旁通')
   local ok,count=r.TrackFX_GetNamedConfigParm(tr,i,'container_count')
   if ok then
    for j=0,(tonumber(count) or 0)-1 do
     local valid,id=r.TrackFX_GetNamedConfigParm(tr,i,'container_item.'..j)
     if valid and tonumber(id) then fx(tonumber(id)) end
    end
   end
  end
  for i=0,r.TrackFX_GetCount(tr)-1 do fx(i) end
  local seen={}
  for i=0,r.CountTrackMediaItems(tr)-1 do
   local item=r.GetTrackMediaItem(tr,i)
   for j=0,r.CountTakes(item)-1 do
    local tk=r.GetTake(item,j)
    local src=tk and r.GetMediaItemTake_Source(tk)
    while src and r.GetMediaSourceParent(src) do src=r.GetMediaSourceParent(src) end
    local file=src and r.GetMediaSourceFileName(src,'') or ''
    if file~='' and not seen[file] then seen[file]=true;emit('媒体',file,r.file_exists(file) and '存在' or '未找到') end
   end
  end
 end
 local folder=M.data..'Reports/'
 local id,why=J.unique(folder,'.tsv','\239\187\191'..table.concat(rows,'\r\n'))
 if not id then return false,why end
 return true,folder..id..'.tsv'
end
return D
