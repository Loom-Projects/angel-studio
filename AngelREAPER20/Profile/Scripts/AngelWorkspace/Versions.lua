-- 版本页只读当前工程或用户点选的本机快照。快照不嵌入 RPP，不借用剪贴板。
-- 用户可比较、恢复同一轨道、效果链或单个同 ID 的插件。外部媒体和第三方采样库仍由原路径引用。
local M,J=...
local r=reaper
local root=M.data..'TrackRevisions/'
local V={}
local review=assert(loadfile(M.root..'/Scripts/AngelWorkspace/MixReview.lua'))(M,J)
V.inventory=review.inventory
local function path(id,ext)
 assert(id and id:match('^%x+$') and #id<=64,'无效快照编号')
 return root..id..ext
end
-- 读写前固定轨序。REAPER 的 AUXRECV 保存索引，工程重排后禁止整轨回填，避免接错总线。
local function topology(p)
 local a={}
 for i=0,r.CountTracks(p)-1 do a[#a+1]=r.GetTrackGUID(r.GetTrack(p,i)) end
 return table.concat(a,';')
end
local function read(tr)
 local ok,data=r.GetTrackStateChunk(tr,'',false)
 if not ok or not data:match('^<TRACK[%s>]') or not data:match('>%s*$') then return nil end
 return data
end
-- 按原始字节边界定位一级子块。VST、CONTAINER 与 TAKE 内即使出现相同字段也不参与匹配。
-- 对不认识的结构仅允许比较，拒绝部分写入。插件区间以成对的 BYPASS / WAK 及 FXID 为依据。
function V.sections(data)
 local result={fx={},parts={},items=0,events=0,sends=0,midi={},routing={}}
 local depth,chain,start,fxid,fxname=0,nil,nil,nil,nil
 for pos,line,nextpos in data:gmatch('()([^\n]*)\n?()') do
  local s=line:match('^%s*(.-)%s*$')
  if depth==1 then
   if s=='<FXCHAIN' then chain=pos
   elseif s:match('^<ITEM') then result.items=result.items+1
   elseif s:match('^AUXRECV ') then result.sends=result.sends+1;result.routing[#result.routing+1]=s end
  end
  -- 保存原始事件行用于比较。只看事件数会漏掉等数量的音高、时值或力度变化。
  if s:match('^[Ee] %-?%d+ ') then result.events=result.events+1;result.midi[result.events]=s end
  if chain and depth==2 then
   if s:match('^BYPASS ') then start=pos;fxid=nil;fxname=nil
   elseif start and s:sub(1,1)=='<' and not fxname then fxname=s:match('^<%S+ "([^"]+)"') or s:match('^<(%S+)')
   elseif start and s:match('^FXID ') then fxid=s:match('^FXID ({[%x%-]+})')
   elseif start and s:match('^WAK ') then
    if fxid and fxname then
     result.fx[fxid]={first=start,last=nextpos-1,name=fxname}
     result.parts[#result.parts+1]=fxid
    end
    start=nil
   elseif s=='>' then result.chain={first=chain,last=nextpos-1};chain=nil end
  end
  if s:sub(1,1)=='<' then depth=depth+1 elseif s=='>' then depth=depth-1 end
  if depth<0 then return nil end
 end
 if depth==0 and not chain then return result end
end
local function section(body,range)
 return range and body:sub(range.first,range.last) or ''
end
function V.splice(current,old,which)
 local a,b=V.sections(current),V.sections(old)
 if not a or not b then return nil,'状态块不完整，请在副本中检查' end
 if which=='track' then return old end
 local x=which=='chain' and a.chain or a.fx[which]
 local y=which=='chain' and b.chain or b.fx[which]
 if not x or not y or x.name~=y.name then return nil,'插件身份或链结构已改变' end
 return current:sub(1,x.first-1)..section(old,y)..current:sub(x.last+1)
end
-- 快照先落盘数据，再写短索引。未完成的 .part 或孤立数据不会出现在恢复列表。
-- 电子工作台可以给快照加一个短名称，轨道绑定仍严格使用 GUID，不改原始轨道名。
function V.capture(p,tr,alias)
 if not J.active(p) or not tr or r.GetPlayStateEx(p)~=0 then return false,'停止走带并选择轨道后再快照' end
 local source=J.source(p)
 if source=='' then return false,'请先将工程另存为 RPP' end
 local data=read(tr)
 if not data or not V.sections(data) then return false,'轨道状态过大或不完整，请备份整个工程' end
 local id,why=J.unique(root,'.track',data)
 if not id then return false,why end
 local _,name=r.GetTrackName(tr)
 if alias and alias~='' then name=alias..' · '..name end
 -- 详细参数是辅助索引，单独保存。老版本七列索引仍可读，也不把参数名写回工程。
 local mix,message=J.unique(root,'.mix',review.sample(tr))
 if not mix then return false,message end
 local header=J.join({id,source,r.GetTrackGUID(tr),name,os.date('%Y-%m-%d %H:%M:%S'),topology(p),#data,mix})
 local meta,err=J.unique(root,'.meta',header)
 if not meta then return false,err end
 V.cache=nil
 return true,'已保存 '..name..' 的轨道快照'
end
function J.versions(p)
 local source=M.norm(J.source(p))
 local out={}
 if source=='' then return out end
 if V.cache and V.cache.source==source then return V.cache.rows end
 r.EnumerateFiles(root,-1)
 for i=0,16383 do
  local f=r.EnumerateFiles(root,i)
  if not f then break end
  if f:match('^%x+%.meta$') then
   local row=J.split(M.read(root..f) or '')
   if (#row==7 or #row==8) and M.norm(row[2])==source and row[1]:match('^%x+$') and #row[1]<=64 then
    local mix=row[8] and #row[8]<=64 and row[8]:match('^%x+$')
    out[#out+1]={id=row[1],title=row[4],guid=row[3],time=row[5],order=row[6],bytes=tonumber(row[7]),mix=mix}
   end
  end
 end
 table.sort(out,function(a,b)return a.time>b.time end)
 V.cache={source=source,rows=out}
 return out
end
-- 左侧默认取实时轨道。传入第二份快照时只提供比较，禁止拿历史状态作为恢复前基准。
function V.compare(p,v,other)
 if not J.active(p) or r.GetPlayStateEx(p)~=0 then return nil,'请先停止走带再比较' end
 if other and other.guid~=v.guid then return nil,'请对比同一轨道的两次快照' end
 local tr=M.lookup(p,v.guid)
 if not tr and not other then return nil,'原轨已删除，可通过完整 RPP 快照打开旧版' end
 local old,now=M.read(path(v.id,'.track'))
 if other then
  now=M.read(path(other.id,'.track'))
  if not now or #now~=other.bytes then return nil,'左侧快照读取不完整' end
 else now=read(tr) end
 if not old or #old~=v.bytes or not now then return nil,'快照或现状读取不完整' end
 local a,b=V.sections(now),V.sections(old)
 if not a or not b then return nil,'快照格式不完整' end
 local diffs={}
 for _,id in ipairs(b.parts) do
  if section(old,b.fx[id])~=section(now,a.fx[id]) then
   diffs[#diffs+1]={name=b.fx[id].name,id=id,available=a.fx[id]~=nil}
  end
 end
 for _,id in ipairs(a.parts)do
  if not b.fx[id] then diffs[#diffs+1]={name=a.fx[id].name,id=id,available=false,left=true} end
 end
 local function mix(x)return x.mix and M.read(path(x.mix,'.mix')) end
 local first
 if other then first=mix(other) else first=review.sample(tr) end
 local params,legend=review.diff(first,mix(v))
 local changes={}
 for _,pair in ipairs({{'midi','MIDI 事件内容'},{'routing','接收路由'}}) do
  if table.concat(a[pair[1]],'\n')~=table.concat(b[pair[1]],'\n') then changes[#changes+1]=pair[2]..'有改动' end
 end
 local summary=('%s → %s\n片段 %d → %d   MIDI 事件 %d → %d\n接收 %d → %d   FX %d → %d\n%s')
 :format(other and other.time or '当前',v.time,a.items,b.items,a.events,b.events,a.sends,b.sends,#a.parts,#b.parts,legend)
 return {p=p,row=v,other=other,old=old,now=now,diffs=diffs,params=params,summary=summary..(#changes>0 and '\n'..table.concat(changes,'，') or '')}
end
-- 还原前重新核对本轨内容及接收轨序，并保存恢复前的完整快照。REAPER 会重排部分字段，
-- 回读按身份和结构判断，不能要求插件二进制状态逐字节保持不变。
function V.restore(p,c,which)
 if c.other then return false,'两份历史快照仅用于比较' end
 if not J.active(p) or p~=c.p or r.GetPlayStateEx(p)~=0 then return false,'已切换工程或走带未停止' end
 local tr=M.lookup(p,c.row.guid)
 if not tr or read(tr)~=c.now then return false,'轨道已变化，请重新比较' end
 if which=='track' and topology(p)~=c.row.order then return false,'轨序已变，仅可恢复 FX' end
 local target,why=V.splice(c.now,c.old,which)
 if not target then return false,why end
 if target==c.now then return false,'与快照相同' end
 local expected=V.sections(target)
 if not expected then return false,'快照拼接校验失败' end
 if which=='track' then
  -- 跨轨剪切后原 GUID 可能已被占用。不允许复制出重复的片段身份。
  for i=0,r.CountMediaItems(p)-1 do
   local it=r.GetMediaItem(p,i)
   if r.GetMediaItemTrack(it)~=tr then
    local _,g=r.GetSetMediaItemInfo_String(it,'GUID','',false)
    if g and g~='' and target:find(g,1,true) then return false,'部分片段已移到其他轨，请用副本检查' end
   end
  end
 end
 local ok,err=V.capture(p,tr)
 if not ok then return false,err end
 r.Undo_BeginBlock2(p)
 local pass=pcall(function()
  assert(r.SetTrackStateChunk(tr,target,false))
  local got=assert(V.sections(assert(read(tr))))
  assert(r.GetTrackGUID(tr)==c.row.guid and got.items==expected.items and table.concat(got.parts)==table.concat(expected.parts))
 end)
 local back=pass or r.SetTrackStateChunk(tr,c.now,false)
 r.Undo_EndBlock2(p,'安格尔 · 从快照恢复',-1)
 r.UpdateArrange()
 if not pass then return false,back and '回读失败，已尝试恢复' or '回读和恢复失败，请使用撤销并核对' end
 return true,'已恢复，保留操作前快照'
end
-- 同目录副本能保留相对素材引用。只备份已保存且干净的工程，不操作当前工程的保存路径。
function V.backup(p)
 local src=J.source(p)
 if not J.active(p) or not src:lower():match('%.rpp$') or r.IsProjectDirty(p)~=0 then return false,'请先保存工程' end
 local dst=src:sub(1,-5)..os.date(' · %Y%m%d-%H%M%S')..'-'..r.genGuid():sub(2,7)..'.rpp-bak'
 local input=io.open(src,'rb')
 if not input or r.file_exists(dst) then if input then input:close() end;return false,'请核对工程位置' end
 local out=io.open(dst..'.part','wb')
 if not out then input:close();return false,'工程目录不可写' end
 local size=input:seek('end');input:seek('set',0)
 local bytes=0
 while true do
  local block=input:read(1024*1024)
  if not block or not out:write(block) then break end
  bytes=bytes+#block
 end
 input:close()
 if not out:close() or bytes~=size or bytes==0 or not os.rename(dst..'.part',dst) then
  os.remove(dst..'.part');return false,'副本写入失败'
 end
 return true,'已备份到 '..dst
end
return V
