-- 技法显示层不写入 MIDI。只有接收方补充并验证映射后才应用别名。
local R=reaper
local dir=... or debug.getinfo(1,'S').source:match('^@(.*[/\\])')
local identity=assert(loadfile(dir..'ArtIdentity.lua'))(dir)
local B=assert(loadfile(dir..'ArtBank.lua'))(R,R.GetResourcePath(),identity)
local M={identity=identity,bank=B}

-- 输入为当前轨道指针。返回第一个 Kontakt 的 FX 索引、阻塞原因和面板文案。
-- 插件在线只证明 REAPER 允许它处理音频，空机架、缺库和实际发声情况需另行核对。
function M.inspect(track)
 -- REAPER 允许在脚本 defer 的两帧间关闭工程、撤销或删除轨道，旧指针可能失效。
 if not track or not R.ValidatePtr2(0,track,'MediaTrack*') then return {label='未选择轨道'} end
 local count,found=0,nil
 local multiple,overflow=false,false
 -- 模板的 Kontakt 位于 Inst 容器。用 API 返回的完整子索引递归，不能把第几个子项
 -- 直接当成 TrackFX 的索引。深度和数量上限用于控制后台轮询成本。
 local function walk(idx,disabled,depth)
  if count>=128 or depth>10 then overflow=true;return end
  count=count+1
  -- 父级已关时，子插件本身的 Enabled 为真也无法正常工作，沿途保留首个阻塞原因。
  local mode=disabled or (R.TrackFX_GetOffline(track,idx) and '离线')
                      or (not R.TrackFX_GetEnabled(track,idx) and '旁通')
  local ok,sz=R.TrackFX_GetNamedConfigParm(track,idx,'container_count')
  if ok and tonumber(sz) then
   for k=0,math.min(128,tonumber(sz))-1 do
    local valid,child=R.TrackFX_GetNamedConfigParm(track,idx,'container_item.'..k)
    if valid and tonumber(child) then walk(tonumber(child),mode,depth+1) end
    if overflow then break end
   end
   return
  end
  -- 同时查询可重命名的面板名称和插件原名，兼容模板内已自定义显示名的实例。
  local _,name=R.TrackFX_GetFXName(track,idx,'')
  local _,ident=R.TrackFX_GetNamedConfigParm(track,idx,'fx_name')
  if ((ident or '')..' '..(name or '')):lower():find('kontakt',1,true) then
   if found then multiple=true;return end
   found={fx=idx,blocked=mode,label=mode=='引擎停止' and '音频引擎停止' or 'Kontakt '..(mode or '在线')}
  end
 end
 -- 后台设备可能自动释放。先检查引擎状态，再检查整轨 FX，避免显示虚假的“在线”。
 local disabled=R.Audio_IsRunning()==0 and '引擎停止'
                or R.GetMediaTrackInfo_Value(track,'I_FXEN')==0 and 'FX 关闭'
 for idx=0,R.TrackFX_GetCount(track)-1 do
  walk(idx,disabled,0)
  if overflow then break end
 end
 if found then
  -- 复数实例下不猜测实际接收通道。仍允许打开 FX 链，但不套用单实例的人工确认。
  found.multiple,found.truncated=multiple,overflow
  if multiple then found.label='多个 Kontakt' end
  return found
 end
 return {label='查看轨道 FX',truncated=overflow}
end

-- 仅响应面板的音源按钮。重新查找索引，以容忍点击前刚发生的 FX 重排。
function M.open(track)
 if not track or not R.ValidatePtr2(0,track,'MediaTrack*') then return end
 local info=M.inspect(track)
 -- TrackFX_Show 的 1 打开效果链，2 / 3 关闭或显示浮窗。离线时只打开效果链。
 if not info.fx or info.blocked or info.multiple or info.truncated then
  if R.TrackFX_GetCount(track)>0 then R.TrackFX_Show(track,info.fx or 0,1) end
 else
  R.TrackFX_Show(track,info.fx,R.TrackFX_GetFloatingWindow(track,info.fx) and 2 or 3)
 end
end
-- 创建行时执行一次。a 属于界面，art 和 bank 属于 Reaticulate 并只读使用。
function M.annotate(a,art,bank)
 -- 木管 Vibrato 的持续音高波动和 Trill 的交替装饰音需分开搜索。保留英文原名。
 if (bank.name or ''):find('Winds',1,true) and (art.name or ''):lower():find('vibrato',1,true) and a.zh then
  a.zh=a.zh:gsub('长音颤音','长音带颤'):gsub('增强颤音','增强颤动'):gsub('减弱颤音','减弱颤动')
  a.text=(art.name..' '..a.name..' '..a.zh..' '..art.program):lower()
 end
 -- 共用同一个库的多条轨道会复用行对象。提前备份整组原值，切轨时成组还原。
 a.baseZh,a.baseName,a.baseText,a.baseKind,a.baseIcon=a.zh,a.name,a.text,a.kind,a.icon
 a.pc=art.program
 local outputs=art:get_outputs()
 -- 仅简单的单一音符输出适合标一个键号。多输出、纯 CC 等保持原有提示信息。
 if #outputs==1 then
  local out=outputs[1]
  -- 本机 Reaticulate 0.5.13 不识别 key。显示警告，避免静默发错或自动改库。
  a.invalid=out.type=='key'
  if out.type=='note' or out.type=='note-hold' or a.invalid then a.midi=tonumber(out.args[1]) end
 end
 a.bank=bank.guid
 -- HK 是这份技法表的命名约定，不代表对 JSFX 持续时间做了干预。
 a.hk=art.name and art.name:match('^HK ')~=nil
end

-- #13 匹配程序号，@33 匹配 MIDI 音高。均为精确数字匹配，避免 @3 命中 @33。
function M.match(a,q)
 local tag,num=q:match('^([#@])%s*(%d+)$')
 if tag=='#' then return a.pc==tonumber(num) end
 if tag=='@' then return a.midi==tonumber(num) end
 if a.text:find(q,1,true) then return true end
 -- 中文按原字符串查找。只有纯英文才放宽为依序匹配，沿用旧面板的拼写习惯。
 if q:match('^[a-z]+$') then
  local i=1
  for c in a.name:lower():gmatch('.') do if c==q:sub(i,i) then i=i+1 end end
  return i>#q
 end
 return false
end
-- 只显示当前技法库的原名。分享版不含任何绑定到既有工程的演奏记录。
local rules={}
-- 面板和关联目标共用同一身份算法。兼容旧测试只传四个参数的调用方式。
-- 移除笔记图标仅用于兼容显示，真实操作优先使用模板 GUID/显式绑定。换库后不套用旧结论。
function M.review(a,name,hasFX,raw,ctx)
 a.zh,a.name,a.text,a.kind,a.icon=a.baseZh,a.baseName,a.baseText,a.baseKind,a.baseIcon
 a.risk,a.alternate,a.pending,a.reason=false,nil,nil,nil
 name=ctx and ctx.resolved or identity.clean(name)
 local kind,why=B.check(a.bank,a.pc,a.midi,ctx or {resolved=name})
 if kind=='音区' then a.risk=true else a.pending=kind end
 a.reason=why
 if not hasFX or not a.midi or a.invalid then return end
 local rule=rules[name]
 local item=rule and rule.id==a.bank and rule.changes[a.pc]
 if item and a.midi==item[3] then
  a.alternate=item
  if not raw then
   a.zh,a.name,a.kind,a.icon=item[1],item[2],item[4],item[5]
   a.text=(a.zh..' '..a.name..' '..a.pc):lower()
  end
 end
end
return M
