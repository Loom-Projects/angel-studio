-- 乐段页的排练副本登记簿。EPatterns 加载，只有创建/撤回排练和人手点按集中收回时才运行。
-- 本地仅留 GUID、拍点、时长；媒体及音色仍属于原工程。不能凭片段上可继承的标签推断编辑权。
local S,A,drafts=...
local R=reaper
local H={}
local max=2048
local function remember(mem,blocks,remove)
 for _,block in ipairs(blocks) do
  for g,cell in pairs(block.cells) do
   for _,it in ipairs(cell) do
    if remove then mem.refs[it.id]=nil
    else mem.refs[it.id]={g=g,at=it.at,len=it.len} end
   end
  end
 end
end
-- 旧工程只补录经过既有排练校验的最后一轮。未登记的历史标记始终留给作者手动核对。
function H.restore(p,mem)
 mem.refs={}
 if drafts then
  local ok,d=pcall(drafts.get,p,'patternRefs')
  if ok and type(d)=='table' and d.schema==1 and type(d.refs)=='table' then
   local n=0
   for id,v in pairs(d.refs) do
    if n<max and type(id)=='string' and #id==38 and type(v)=='table' and
       type(v.g)=='string' and #v.g==38 and type(v.at)=='number' and v.at>=0 and
       type(v.len)=='number' and v.len>0 then
     mem.refs[id]=v;n=n+1
    end
   end
  end
 end
 remember(mem,mem.blocks)
end
function H.count(mem)
 local n=0
 for _ in pairs(mem.refs) do n=n+1 end
 return n
end
function H.update(p,mem,remove)
 remember(mem,mem.blocks,remove)
 if not drafts then return end
 -- 只淘汰工程里已消失的 ID，避免长期试验膨胀。容量耗尽时保留磁盘旧本，不静默丢掉仍在发声的副本。
 if H.count(mem)>max then
  local alive={}
  for i=0,R.CountMediaItems(p)-1 do
   local _,id=R.GetSetMediaItemInfo_String(R.GetMediaItem(p,i),'GUID','',false)
   if id and mem.refs[id] then alive[id]=mem.refs[id] end
  end
  mem.refs=alive
 end
 if H.count(mem)>max then mem.warning='登记已满，当前排练只记在本轮草稿。请整理旧副本。';return end
 local ok,done=pcall(drafts.put,p,'patternRefs',{schema=1,refs=mem.refs})
 if not ok or not done then mem.warning='排练登记未保存，请在本次会话收回副本' end
end
-- 每次预览和确认重新扫描。换轨、切分、移动、锁定、编组、已转为正式乐段引用的片段都不接管。
-- 只有仍在发声且身份与位置完全匹配的副本参与单次原生静音撤销，绝不删除任何文件或后续编辑。
function H.retire(p,mem,signature)
 local bank,raw=S.read(p)
 local sources={}
 for _,s in ipairs(bank.scenes) do
  for _,cell in pairs(s.cells) do for _,ref in ipairs(cell) do sources[ref.id]=true end end
 end
 local rows,seen={},{}
 for _,v in pairs(mem.refs) do
  if not seen[v.g] then rows[#rows+1]=v.g;seen[v.g]=true end
 end
 local index=A.index(p,{rows=rows})
 local hits,skip,off=0,0,0
 local cells={}
 for i=0,R.CountMediaItems(p)-1 do
  local it=R.GetMediaItem(p,i)
  local _,flag=R.GetSetMediaItemInfo_String(it,'P_EXT:AngelPatternRehearsal1','',false)
  if flag=='1' then
   local _,id=R.GetSetMediaItemInfo_String(it,'GUID','',false)
   local v=mem.refs[id]
   local ref=v and {id=id,at=v.at,len=v.len}
   if R.GetMediaItemInfo_Value(it,'B_MUTE')~=0 then off=off+1
   elseif not v or sources[id] or R.GetMediaItemInfo_Value(it,'I_GROUPID')~=0 or
       A.issue(p,index[v.g],{ref}) then skip=skip+1
   else
    cells[v.g]=cells[v.g] or {}
    table.insert(cells[v.g],ref)
    hits=hits+1
   end
  end
 end
 local detail=('已静音 %d，需手动检查 %d'):format(off,skip)
 if hits==0 then return nil,'没有可集中收回的副本 · '..detail end
 local sig=S.mark(S.encode(cells)..raw..'/'..R.GetProjectStateChangeCount(p)..detail)
 if not signature then
  return {signature=sig,summary=('集中收回 · 静音 %d 个已登记排练副本，%s。保留原件、全部剪辑和磁盘文件。'):format(hits,detail)}
 end
 if sig~=signature then return false,'排练区已变化，请重新预览' end
 A.retire(p,{{cells=cells}},index,true)
 return true,('已静音 %d 个排练副本，Ctrl+Z 可恢复 · %s'):format(hits,detail)
end
return H
