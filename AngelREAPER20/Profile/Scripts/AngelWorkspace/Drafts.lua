-- 2.1 本机创作草稿。由工作台按需初始化，状态键固定，不接收客户端传来的文件名。
-- 保存过的工程以规范化路径区分。未命名标签暂存内存，首次保存后迁入自己的目录。
-- 只保存编辑意图，绝不反序列化可执行 Lua、媒体、走带状态、确认票据或宿主指针。
local M=...
local r=reaper
local decode=dofile(M.dir..'json.lua')
local D={}
local cache,dirty={},{}
local keys={song=true,pattern=true,patternTrial=true,patternRefs=true,arrange=true,review=true,workspace=true,jot=true}
local root=M.data..'Drafts/Electronic/'
local limit=512*1024
local function quote(s)
 assert(utf8.len(s) and #s<=limit,'无效草稿文本')
 return '"'..s:gsub('[%c\\"]',function(c) return ('\\u%04x'):format(c:byte()) end)..'"'
end
-- 确定顺序，便于比较是否真正变化。空表由读取端按字段定义解释。稀疏的数字索引必须先在业务层补齐。
local function encode(t)
 local n=0
 local function emit(v,depth)
  n=n+1
  assert(depth<=16 and n<=40000,'草稿结构过大')
  local k=type(v)
  if k=='string' then return quote(v) end
  if k=='boolean' then return tostring(v) end
  if k=='number' then
   assert(v==v and math.abs(v)<math.huge,'草稿数字越界')
   return ('%.17g'):format(v):gsub('e%+','e')
  end
  assert(k=='table' and not getmetatable(v),'草稿必须是普通数据')
  local a,fields={},{}
  if #v>0 then
   for key in pairs(v) do assert(type(key)=='number' and key%1==0 and key>=1 and key<=#v,'数组有缺项') end
   for i=1,#v do a[i]=emit(v[i],depth+1) end
   return '['..table.concat(a,',')..']'
  end
  for name in pairs(v) do assert(type(name)=='string','草稿字段名必须为文本');fields[#fields+1]=name end
  table.sort(fields)
  for i,name in ipairs(fields) do a[i]=quote(name)..':'..emit(v[name],depth+1) end
  return '{'..table.concat(a,',')..'}'
 end
 assert(type(t)=='table','无效草稿')
 local raw=emit(t,1)
 assert(#raw<=limit,'本条草稿超过 512 KiB')
 return raw
end
-- 短文件名仅用于本机索引，读写仍逐字核对完整工程路径。相同文件同时开两个标签时拒绝覆盖较新内容。
local function location(path,key)
 local x=5381
 for i=1,#path do x=(x*33+path:byte(i))&0x7fffffffffffffff end
 return root..('%016x'):format(x)..'-'..key..'.draft'
end
local function read(path)
 local f=io.open(path,'rb')
 if not f then return end
 local data=f:read(limit+32768) or ''
 f:close()
 return data
end
local function slot(p,key)
 assert(keys[key],'未知草稿类型')
 local s=cache[p]
 if not s then s={path=M.norm(M.studio.source(p)),cells={}};cache[p]=s end
 if s.cells[key] then return s,s.cells[key] end
 local c={};s.cells[key]=c
 if s.path~='' then
  local file=location(s.path,key)
  local header='ANGEL21|'..M.enc(s.path)..'\n'
  c.old=read(file)
  for _,data in ipairs({c.old or '',read(file..'.prev') or ''}) do
   if data:sub(1,#header)==header then
    local raw=data:sub(#header+1)
    local ok,t=pcall(decode,raw)
    if ok and type(t)=='table' and pcall(encode,t) then c.raw=raw;break end
   end
  end
  if c.old and c.old:sub(1,#header)~=header then c.blocked=true end
 end
 return s,c
end
function D.get(p,key)
 local _,c=slot(p,key)
 -- 每次显式请求返回独立快照，页面上的编辑不能反向污染上次备份。
 if c.raw then return decode(c.raw) end
end
function D.put(p,key,value)
 local ok,raw=pcall(encode,value)
 if not ok then return false,tostring(raw) end
 local s,c=slot(p,key)
 if c.blocked then return false,'本机草稿身份异常，已保留原文件' end
 if c.raw~=raw then
  c.raw=raw;c.pending=true;dirty[p]=s
  s.next=s.next or r.time_precise()+1.2
 end
 return true
end
function D.clear(p,key) return D.put(p,key,{}) end
local function persist(path,key,c)
 local file=location(path,key)
 local tmp,prev=file..'.'..r.genGuid():gsub('[^%x]','')..'.part',file..'.prev'
 local body='ANGEL21|'..M.enc(path)..'\n'..c.raw
 if c.blocked or read(file)~=c.old then return false,'草稿已被其他窗口更新，保留磁盘版本' end
 r.RecursiveCreateDirectory(root,0)
 local f=io.open(tmp,'wb')
 if not f then return false,'无法创建草稿文件' end
 local wrote=f:write(body);local closed=f:close()
 if not wrote or not closed or read(tmp)~=body or read(file)~=c.old then
  os.remove(tmp);return false,'草稿回读失败或磁盘内容已变化'
 end
 -- Windows rename 不覆盖目标。先轮换一份旧版，失败时只恢复本次移动的文件。
 if c.old then
  if r.file_exists(prev) then os.remove(prev) end
  if not os.rename(file,prev) then os.remove(tmp);return false,'草稿正在使用' end
 end
 if not os.rename(tmp,file) then
  if c.old then os.rename(prev,file) end
  os.remove(tmp);return false,'草稿替换失败'
 end
 c.old=body;c.pending=nil
 return true
end
function D.flush(p)
 local s=cache[p]
 if not s then return true end
 local path=M.norm(M.studio.source(p))
 if path~='' and path~=s.path then
  -- 首次保存或另存为。不能把同名旧档的内容当成本窗口已经见过的版本。
  s.path=path
  for _,c in pairs(s.cells) do c.old=nil;c.pending=c.raw~=nil end
 end
 if s.path=='' then s.next=r.time_precise()+2;return true end
 for key,c in pairs(s.cells) do
  if c.pending then
   local ok,msg=persist(s.path,key,c)
   if not ok then s.next=r.time_precise()+12;return false,msg end
  end
 end
 s.next=nil;dirty[p]=nil
 return true
end
-- 主事件泵仅检查待写时间；录音时推迟磁盘操作。退出或关闭标签时只处理已知的本地数据。
function D.pending() return next(dirty)~=nil end
function D.tick(report)
 if not next(dirty) then return end
 local now=r.time_precise()
 if r.GetPlayState()&4~=0 then return end
 for p,s in pairs(dirty) do
  if now>=s.next then
   local ok,msg=D.flush(p)
   if not ok and report then report(msg) end
   break
  end
 end
end
function D.forget(p)
 local ok,msg=D.flush(p)
 cache[p]=nil;dirty[p]=nil
 return ok,msg
end
function D.close()
 for p in pairs(cache) do D.forget(p) end
end
return D
