-- 安格尔 · 乐段库数据层。由 EPatterns.lua 加载。只写当前工程主轨 P_EXT，
-- 不写外部文件、源音频或其他工程。RPP 保存时携带场景，跨设备使用轨道/片段 GUID 重定位。
-- 每个场景是一份有长度的乐谱引用；每行对应一条真实轨道。0 表示明确关闭该声部。
local M=...
local R=reaper
local decode=dofile(M.dir..'json.lua')
local S={key='ElectronicPatternBank1',maxScenes=16,maxRows=32,maxItems=256,maxRefs=2048}
local prefix='P_EXT:AngelPatternBank1_'
local function ensure(ok,why) if not ok then error(why,0) end end
local function finite(v) return type(v)=='number' and v==v and math.abs(v)<1e10 end
local function guid(v) return type(v)=='string' and #v==38 and v:match('^%{%x+%-%x+%-%x+%-%x+%-%x+%}$') end

-- 只接受可作为场景名的短 UTF-8 文本。禁止换行、空名与 ImGui 的隐藏 ID 分隔符。
function S.name(s,fallback)
 if s==nil then s=fallback end
 ensure(type(s)=='string','请填写场景名')
 s=s:match('^%s*(.-)%s*$')
 ensure(s~='' and #s<=160 and (utf8.len(s) or 41)<=40 and not s:find('[%c]') and not s:find('##',1,true),
        '场景名请用 1–40 个字符，不含换行或 ##')
 return s
end

-- 固定排序使 MCP 预览签名与二次核验一致。数值用 17 位精度，避免长工程反复保存后拍点漂移。
local function encode(x)
 if type(x)=='string' then
  return '"'..x:gsub('[%c"\\]',function(c) return ('\\u%04x'):format(c:byte()) end)..'"'
 end
 if type(x)=='boolean' then return tostring(x) end
 if type(x)=='number' and finite(x) then return ('%.17g'):format(x) end
 ensure(type(x)=='table','乐段数据类型无效')
 local fields={}
 if #x>0 then
  for i,v in ipairs(x) do fields[i]=encode(v) end
  return '['..table.concat(fields,',')..']'
 end
 local keys={}
 for k in pairs(x) do keys[#keys+1]=k end
 table.sort(keys)
 for i,k in ipairs(keys) do fields[i]=encode(k)..':'..encode(x[k]) end
 return '{'..table.concat(fields,',')..'}'
end
S.encode=encode

-- 非安全用途的确定性变更标记，供本地预览比对。实际写入仍按当前 GUID、区间和播放状态重新解析。
function S.mark(s)
 local a,b=0,1
 for i=1,#s do
  local c=s:byte(i)
  a=(a*33+c)&0xffffffff
  b=(b*65599+c)&0xffffffff
 end
 return ('%08x%08x-%d'):format(a,b,#s)
end
local function validate(b)
 local why='乐段库格式不受支持，未覆盖原数据'
 ensure(b.schema==1 and #b.scenes<=S.maxScenes and #b.rows<=S.maxRows,why)
 local rows,refs={},0
 for _,g in ipairs(b.rows) do
  ensure(guid(g) and not rows[g] and type(b.locked[g])=='boolean',why)
  rows[g]=true
 end
 for _,s in ipairs(b.scenes) do
  S.name(s.name)
  ensure(finite(s.length_qn) and s.length_qn>0 and next(s.cells),why)
  local items,seen=0,{}
  for g,cell in pairs(s.cells) do
   ensure(rows[g] and #cell>0,why)
   for _,item in ipairs(cell) do
    ensure(guid(item.id) and not seen[item.id] and finite(item.at) and finite(item.off)
      and finite(item.len) and item.len>0 and item.off>=-1e-6 and item.off+item.len<=s.length_qn+1e-6,why)
    seen[item.id]=true
    items=items+1
   end
  end
  refs=refs+items
  ensure(items<=S.maxItems and refs<=S.maxRefs,'单个场景最多 256 个片段，全库最多 2048 个引用')
 end
 for _,g in ipairs(b.rows) do
  local n=b.choices[g]
  ensure(n==0 or (b.scenes[n] and b.scenes[n].cells[g]),why)
 end
 for g in pairs(b.choices) do ensure(rows[g],why) end
 for g in pairs(b.locked) do ensure(rows[g],why) end
end
local function parse(raw)
 if raw=='' then return {schema=1,scenes={},rows={},locked={},choices={}} end
 ensure(#raw<=512000,'乐段库数据量异常，请先保留工程副本')
 local ok,b=pcall(decode,raw)
 ensure(ok and type(b)=='table','乐段库无法读取，已保留工程原数据')
 validate(b)
 return b
end

-- 主轨 P_EXT 与新增片段一起进入同一个宿主撤销块。每段不超过 3000 字节，
-- 按 UTF-8 字符边界分片，避免某些版本读写长扩展字符串时静默截断。无外部历史栈。
local function field(master,i,v)
 local key=prefix..i
 -- 删除分片（例如清空乐段库）可能返回 false，以重新读取的值作为清除结果。
 if v~=nil then
  local accepted=R.GetSetMediaTrackInfo_String(master,key,v,true)
  ensure(accepted or v=='','无法写入乐段库')
 end
 local ok,value=R.GetSetMediaTrackInfo_String(master,key,'',false)
 return ok and value or ''
end
local function rawBank(master)
 local count=field(master,0)
 if count=='' then return '',0 end
 count=tonumber(count)
 ensure(count and count>=1 and count<=176 and count%1==0,'乐段库索引异常，未覆盖原件')
 local pages={}
 for i=1,count do
  pages[i]=field(master,i)
  ensure(#pages[i]>0 and #pages[i]<=3000,'乐段库分片无效')
 end
 return table.concat(pages),count
end
function S.read(p)
 local raw=rawBank(R.GetMasterTrack(p))
 return parse(raw),raw
end
function S.prepare(b)
 validate(b)
 local raw=encode(b)
 ensure(#raw<=512000,'乐段库已满，请整理重复的场景')
 return raw
end
local function store(master,raw,prev)
 local n,at=0,1
 while at<=#raw do
  local last=math.min(#raw,at+2999)
  if last<#raw then last=utf8.offset(raw,0,last+1)-1 end
  n=n+1
  local page=raw:sub(at,last)
  ensure(field(master,n,page)==page,'分片回读失败')
  at=last+1
 end
 for i=n+1,prev do field(master,i,'') end
 field(master,0,n>0 and tostring(n) or '')
 ensure(rawBank(master)==raw,'乐段库回读不一致')
end
-- 调用者须已建立撤销块，变体登记和副本因此能被 Ctrl+Z 同时撤回。
function S.write(p,old,new)
 if old==new then return end
 local master=R.GetMasterTrack(p)
 local raw,n=rawBank(master)
 ensure(raw==old,'乐段库已变化，请重新预览')
 if not pcall(store,master,new,n) then
  local back=pcall(store,master,old,math.max(n,math.ceil(#new/2997)))
  error(back and '乐段库未通过回读，已恢复原状态' or '乐段库回退失败，请先核对工程',0)
 end
end

-- 组合场景时只替换未锁定的行。场景没有这个声部即休止；锁住空行也有意义。
function S.choose(b,index,force)
 local scene=b.scenes[index]
 ensure(scene,'所选场景已不存在')
 for _,g in ipairs(b.rows) do
  if force or not b.locked[g] then b.choices[g]=scene.cells[g] and index or 0 end
 end
end
function S.add(b,s)
 ensure(#b.scenes<S.maxScenes,'最多 16 个场景，请先整理')
 b.scenes[#b.scenes+1]=s
 for _,g in ipairs(s.order or {}) do
  if b.locked[g]==nil then
   ensure(#b.rows<S.maxRows,'一个工程最多登记 32 个声部')
   b.rows[#b.rows+1]=g;b.locked[g]=false;b.choices[g]=0
  end
 end
 s.order=nil
 S.choose(b,#b.scenes,false)
end
function S.erase(b,index)
 ensure(b.scenes[index],'找不到要移除的场景')
 table.remove(b.scenes,index)
 for i=#b.rows,1,-1 do
  local g=b.rows[i]
  local active=b.choices[g]
  if active==index then b.choices[g]=0 elseif active>index then b.choices[g]=active-1 end
  local used=false
  for _,s in ipairs(b.scenes) do if s.cells[g] then used=true;break end end
  if not used then table.remove(b.rows,i);b.locked[g]=nil;b.choices[g]=nil end
 end
end

-- 短声部在长段落末尾自动留白，不截尾、不偷偷增加重复。指定 scene 时保留人手锁定的声部。
function S.mixed(b,index,name)
 local scene=index and b.scenes[index]
 if index then ensure(scene,'所选场景已不存在') end
 local out={name=name or (scene and scene.name or '当前组合'),cells={},length_qn=scene and scene.length_qn or 0}
 for _,g in ipairs(b.rows) do
  local choice=b.choices[g]
  if scene and not b.locked[g] then choice=scene.cells[g] and index or 0 end
  if choice~=0 then
   local src=b.scenes[choice]
   out.cells[g]=src.cells[g]
   out.length_qn=math.max(out.length_qn,src.length_qn)
  end
 end
 ensure(next(out.cells),'组合没有发声行，请打开声部或检查锁定')
 return out
end
return S
