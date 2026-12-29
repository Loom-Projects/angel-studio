-- 安格尔 2.1 · 轻量模块表。main 和 EStudio 各自持有一个小表；不扫描目录、不执行外来模块名。
-- 注册只保留本地闭包。加载一次后复用业务缓存，休眠停止 tick，关闭时只清理已加载服务。
local M=...
local R=reaper
local clock=R.time_precise or os.clock
local regs,order={},{}
local T={}
local function errorFor(d) return d.label..'暂不可用，请到诊断页重试' end
-- 只记录第一次异常，阻止每帧重复初始化、重复写工程或弹窗。详细堆栈只进本机日志。
local function fail(d,reason)
 d.failed=true;d.error=tostring(reason)
 if d.value and d.stop and d.value[d.stop] then pcall(d.value[d.stop]) end
 if M.data then
  if R.RecursiveCreateDirectory then R.RecursiveCreateDirectory(M.data..'Logs/',0) end
  local f=io.open(M.data..'Logs/modules.log','a')
  if f then f:write(os.date(), ' ',d.id,' ',tostring(reason),'\n');f:close() end
 end
 return nil,errorFor(d)
end
local function measure(d,start)
 d.last=(clock()-start)*1000
 d.peak=math.max(d.peak,d.last)
end
function T.add(id,label,factory,stop)
 assert(not regs[id] and type(factory)=='function')
 local d={id=id,label=label,make=factory,stop=stop,last=0,peak=0}
 regs[id]=d;order[#order+1]=d
end
function T.peek(id)
 local d=regs[id]
 if d and not d.failed then return d.value end
end
function T.get(id)
 local d=regs[id]
 if not d then return nil,'未注册的功能' end
 if d.failed then return nil,errorFor(d) end
 if not d.value then
  local t=clock()
  local ok,v=xpcall(d.make,debug.traceback)
  measure(d,t)
  if not ok or type(v)~='table' then return fail(d,v) end
  d.value=v
 end
 return d.value
end
-- 返回值完整保留原接口，包括 false,原因 和 nil,原因。业务校验失败不触发模块隔离。
function T.call(id,method,...)
 local v,why=T.get(id)
 if not v then return nil,why end
 if not v[method] then return nil,'当前模块不支持此操作' end
 local t=clock()
 local res=table.pack(xpcall(v[method],debug.traceback,...))
 local d=regs[id]
 measure(d,t)
 if not res[1] then return fail(d,res[2]) end
 return table.unpack(res,2,res.n)
end
-- 仅用于无可写字段的老服务。读取方法才实例化，旧调用者不用了解生命周期接口。
function T.proxy(id)
 return setmetatable({},{__index=function(_,key)
  local v,why=T.get(id)
  if v then return v[key] end
  return function() return nil,why end
 end})
end
function T.retry(id)
 local d=regs[id]
 if d and d.failed then d.failed=nil;d.error=nil;d.value=nil;return true end
end
-- 向 UI / MCP 只提供标量摘要，不暴露脚本路径、草稿内容、宿主指针与调用栈。
function T.status(active)
 local s={loaded={},active={},failures={},modules={}}
 for _,d in ipairs(order) do
  local loaded=d.value~=nil and not d.failed
  local on=loaded and active and active(d.id,d.value) or false
  if d.failed then s.failures[#s.failures+1]=d.id end
  if loaded then s.loaded[#s.loaded+1]=d.id end
  if on then s.active[#s.active+1]=d.id end
  s.modules[#s.modules+1]={id=d.id,label=d.label,loaded=loaded,active=on,failed=d.failed==true,
    last_ms=d.last,peak_ms=d.peak}
 end
 return s
end
function T.close()
 for i=#order,1,-1 do
  local d=order[i]
  if d.value and d.stop and not d.failed and d.value[d.stop] then pcall(d.value[d.stop]) end
  d.value=nil
 end
end
return T
