-- 安格尔管弦 · 仅读取宿主当前 Profile 的技法表，供工作台和 MCP 检查历史 MIDI。
-- 只解释本项目 v0.5.13 所用的单一音符输出，不执行脚本，不写回 .reabank 或刷新插件。
-- 正在运行的 Reaticulate 可在内存中持有尚未重读的旧表，实时拦截仍以原面板对象为准。
local R,root,identity=...
local B={}
local banks,readError
-- 只认已记录 GUID、0–127 范围内的 PC 和完整的单键指令。遇到重号或未知语法保留告警。
function B.parse(s)
 local map,id,bank,out={}
 for raw in (s..'\n'):gmatch('([^\n]*)\n') do
  local line=raw:match('^%s*(.-)%s*$')
  local found=line:match('^//!%s+id=([%x%-]+)')
  local msb,lsb,title=line:match('^Bank%s+(%d+)%s+(%d+)%s+(.+)$')
  local pc,name=line:match('^(%d+)%s+(.+)$')
  if found then
   id,bank,out=found,nil,nil
  elseif msb then
   if id and not map[id] then
    bank={id=id,msb=tonumber(msb),lsb=tonumber(lsb),name=title,pcs={},keys={}}
    map[id]=bank
   else
    if id then map[id].error='技法库标识重复' end
    bank=nil
   end
   id,out=nil,nil
  elseif bank and line:sub(1,3)=='//!' then
   out=line:match('%so=(%S+)') or out
  elseif bank and pc then
   pc=tonumber(pc)
   local kind,key=(out or ''):match('^([%w%-]+):(%d+)$')
   key=tonumber(key)
   if pc>127 or bank.pcs[pc] then
    bank.error='程序号越界或重复'
   else
    local entry={pc=pc,title=name,kind=kind,key=key,output=out or ''}
    if not key or key>127 or (kind~='note' and kind~='note-hold' and kind~='key') then
     entry.problem='复杂输出，待核'
    elseif kind=='key' then
     entry.problem='旧 key 输出不适用于本机 Reaticulate 0.5.13'
    elseif identity.expected[bank.id] and identity.expected[bank.id][pc]~=key then
     entry.problem='与验证版键号不符'
    end
    bank.pcs[pc]=entry
    if key and key<=127 then bank.keys[key]=true end
   end
   out=nil
  end
 end
 return map
end

-- 显式重读由用户触发；避免在 500 轨检查中每轨打开一次文件。安装包里 Data 目录
-- 供 Reaticulate 使用，根目录文件供 MIDI 编辑器显示，二者不一致时禁止采信历史确认。
function B.refresh()
 banks,readError={},nil
 local function read(file)
  local f=io.open(root..file,'rb')
  if not f then return end
  local data=f:read(4*1024*1024+1)
  f:close()
  if data and #data<=4*1024*1024 then return (data:gsub('\r\n','\n')) end
 end
 local active=read('/Data/Reaticulate.reabank')
 local labels=read('/Reaticulate.reabank')
 if not active then readError='无法读取技法库';return nil,readError end
 banks=B.parse(active)
 if labels and active~=labels then readError='编辑器与技法表不同步' end
 return banks,readError
end
function B.get(guid)
 if not banks then B.refresh() end
 local bank=banks[guid]
 return bank,readError or (bank and bank.error)
end
-- Reaticulate 会按源通道和分配顺序查找。这里也核对已选择的 MSB/LSB；
-- 外部控制器可能只发送 PC，此时不虚构一个默认 MIDI Bank。
function B.route(ctx,channel,pc,msb,lsb)
 local why='本通道无对应技法库'
 for _,route in ipairs(ctx.routes) do
  if route.src==17 or route.src==channel then
   local bank,problem=B.get(route.v)
   if problem then return nil,nil,problem end
   if not bank then return nil,nil,'技法库不在本地表中' end
   if (not msb or bank.msb==msb) and (not lsb or bank.lsb==lsb) then
    if bank.pcs[pc] then return bank,bank.pcs[pc] end
    why='库中找不到此程序号'
   else
    why='Bank Select 与已分配的库不符'
   end
  end
 end
 return nil,nil,why
end

-- 只与接收方明确登记的键位比较。缺少绑定时不把未核听的音色标为通过。
function B.check(guid,pc,key,ctx)
 local expected=identity.expected[guid]
 if expected and expected[pc] and key~=expected[pc] then return '错键','预期 MIDI '..expected[pc] end
end

-- 用于比对复核记录。除 PC、键号外还保留输出类型和名称，改表后旧确认自然失效。
-- 直接比较短字段组合，避免用不可靠的轨名或文件日期当作版本。
function B.evidence(bank,entry)
 return identity.pack({bank.id,bank.msb,bank.lsb,entry.pc,entry.output,entry.title})
end
return B
