-- 安格尔 2.0 · 管弦轨身份和证据。ArtDesk 与 ArtProof 各自载入，只读查询，不注册后台任务。
-- 输入是工作台脚本路径（带分隔符）。数据只来自当前工程、静态证据表及 Reaticulate v2 元数据。
-- 历史记录见 Workspaces29/Proof、Workspaces30/Proof。展示名可改，匹配不能只看显示文字或轨号。
local dir=...
local R=reaper
local decode=dofile(dir..'json.lua')
local book=dofile(dir..'ArtRoles.lua')
local A={roles=book.roles,expected=book.expected,key='P_EXT:AngelOrchRoleV1'}
local byName,byGuid,bySlot,byPlugin={},{},{},{}
for _,role in ipairs(A.roles) do
 byName[role.name],byGuid[role.id],bySlot[role.n],byPlugin[role.fx]=role,role,role,role
end

-- 旧笔记服务会在 P_NAME 中留下可见图标，兼容旧工程和折叠空白。只剥除自身的标记，
-- 不剥除乐器编号、括号或用户标点，避免把两种音色合并到同一角色。
function A.clean(name)
 local s=(name or ''):match('^%s*(.-)%s*$')
 return (s:gsub('^📝%s+',''))
end
function A.slot(n) return bySlot[n] end
function A.roleByName(name) return byName[A.clean(name)] end

-- 已分配多个库时保留原顺序和通道。旧二进制数据由原脚本负责迁移，这里只能提示待核。
function A.routes(track)
 local ok,s=R.GetSetMediaTrackInfo_String(track,'P_EXT:reaticulate','',false)
 if not ok or not s or s=='' then return {},nil,'' end
 if s:sub(1,1)~='2' or #s>524288 then return {},'技法元数据需重读','?' end
 local good,obj=pcall(decode,s:sub(2))
 if not good or type(obj)~='table' or type(obj.banks)~='table' then return {},'技法库记录不完整','?' end
 local routes,signature={},{}
 for _,item in ipairs(obj.banks) do
  if type(item)~='table' or item.t~='g' or type(item.v)~='string'
     or type(item.src)~='number' or item.src%1~=0 or item.src<1 or item.src>17 then
   return {},'技法路由待核','?'
  end
  routes[#routes+1]=item
  signature[#signature+1]=table.concat({item.v,item.src,tostring(item.dst),tostring(item.dstbus)},'/')
 end
 return routes,nil,table.concat(signature,';')
end

-- 用转义后的单行字段存储人工复核。REAPER 的轨道扩展字段会随复制轨一起复制，
-- 因此记录必须同时锁定轨道、实例、预置和通道路由。未知版本不自动覆盖。
local function encode(s)
 return (tostring(s or ''):gsub('[%%|\r\n\t]',function(c)return ('%%%02X'):format(c:byte()) end))
end
function A.pack(values)
 local fields={}
 for i,v in ipairs(values) do fields[i]=encode(v) end
 return table.concat(fields,'|')
end
local function unpackFields(s)
 local fields={}
 for f in (s..'|'):gmatch('(.-)|') do
  fields[#fields+1]=(f:gsub('%%(%x%x)',function(h)return string.char(tonumber(h,16)) end))
 end
 return fields
end

-- 调用端先用 ArtProof.inspect 确认 Kontakt 的真实容器索引。不能用预置名判断 NKI
-- 已就绪；宿主的预置名可能为空，同名音色替换必须由使用者主动重置复核。
function A.resolve(track,info)
 local _,display=R.GetTrackName(track)
 local guid=(R.GetTrackGUID and R.GetTrackGUID(track) or ''):upper()
 local fxid,preset='',''
 if info.fx~=nil then
  if R.TrackFX_GetFXGUID then fxid=(R.TrackFX_GetFXGUID(track,info.fx) or ''):upper() end
  if R.TrackFX_GetPreset and not info.blocked then
   local _,v=R.TrackFX_GetPreset(track,info.fx,'')
   preset=v or ''
  end
 end
 local routes,problem,routing=A.routes(track)
 local _,stored=R.GetSetMediaTrackInfo_String(track,A.key,'',false)
 stored=stored or ''
 local binding=unpackFields(stored)
 local stamp=A.pack({guid,fxid,preset,routing})
 local role,method
 local old=stored~=''
 if old and binding[1]=='1' and binding[2]==stamp then
  role=bySlot[tonumber(binding[3])]
  if role then method='人工绑定' end
 end
 local manual=method~=nil
 local candidate=byGuid[guid] or byPlugin[fxid] or A.roleByName(display)
 if not role then
  role=candidate
  method=byGuid[guid] and '模板轨道' or byPlugin[fxid] and '模板实例' or role and '轨名候选' or '未绑定'
 end
 -- 角色改变、已知轨与另一已知 FX 错配、旧确认失效，一律不应用该角色的例外别名。
 -- 身份不明时仍保留巴松音区保护和独奏弦乐多选提示；不按轨序推断音色。
 local assigned=false
 if role then
  for _,route in ipairs(routes) do if route.v==role.bank then assigned=true;break end end
  if not assigned then problem=problem or '角色与技法库不符' end
  if not manual and byGuid[guid] and fxid~='' and fxid~=role.fx then problem='音源实例已变更' end
  if not manual and byPlugin[fxid] and byPlugin[fxid]~=role then problem='轨道与音源身份不符' end
 end
 if old and not manual then problem='原复核已失效' end
 if info.multiple then problem='多个 Kontakt 待核' end
 if info.truncated then problem='容器未完整检查' end
 local allowed=role and not problem and info.fx~=nil and assigned
 return {
  guid=guid,fxid=fxid,preset=preset,name=display or '',routes=routes,stamp=stamp,
  source=method,role=role,warning=problem,stored=stored,
  -- 旧模板副本可能重置 GUID，因此允许“精确角色名 + 已知库”作为可见候选。
  -- 候选没有人工确认权限，不能凭它作自动写入或显示已验收。
  resolved=allowed and role.name or '',manual=manual and not problem or false,
  version=manual and binding[4] or '',checks=manual and binding[5] or '',
  low=manual and tonumber(binding[6]) or nil,high=manual and tonumber(binding[7]) or nil,
  history=manual and binding[8] or '',checkedAt=manual and binding[9] or '',
  signature=A.pack({stamp,stored,problem or '',display or '',info.label or ''})
 }
end
return A
