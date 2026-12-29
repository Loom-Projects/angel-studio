-- 安格尔管弦 · 10 秒来键检查，只由工作台上显式按钮启动。读取 REAPER 最近 MIDI 历史，
-- 不发送或拦截 MIDI、不记录演奏或音频，不改变录音待命；只在本机显示对应设备、通道最近的音符、表情与动态。
-- 控件折叠后不轮询。切轨、换预置、录音、超时自动结束，历史序号用于忽略点击之前的事件。
local R,B=...
local state={}
local K={}
function K.message()return state.message end
function K.arm(ctx,input,now)
 if not R.MIDI_GetRecentInputEvent then return false,'当前宿主不支持来键检查' end
 if input<0 or input&4096==0 then return false,'请先为当前轨选择 MIDI 输入' end
 state={sig=ctx.signature,channel=input&31,device=(input>>5)&63,stop=now+10,
        last=R.MIDI_GetRecentInputEvent(0),input=input}
 return true
end
function K.cancel()state={}end
function K.tick(ctx,input,now,record)
 if state.sig~=ctx.signature or input~=state.input or record then K.cancel();return end
 if not state.stop then return end
 if now>=state.stop then state.stop=nil;return end
 local latest,found,got1,got11
 -- 历史区是宿主全局的。最多读最近 32 条，独立提取当前轨所选设备/通道最新的 NoteOn / PC 和 CC1、CC11，
 -- 跳过仅供控制的输入端，跳过 NoteOff 与 NoteOn(0)。只显示第一条匹配的最新消息。
 for i=0,31 do
  local seq,buf,_,device=R.MIDI_GetRecentInputEvent(i)
  if not seq or seq==0 or seq==state.last then break end
  latest=latest or seq
  if device and device&0x10000==0 and (state.device==63 or state.device==device&65535) and #buf>=2 then
   local code,x,y=buf:byte(1,3)
   local channel,kind=(code&15)+1,code&240
   local matches=state.channel==0 or channel==state.channel
   -- 逆序读取时每种消息只取最新值。密集的控制器事件不能掩盖上一个触键。
   if matches and kind==176 and y then
    if x==1 and not got1 then state.mod=y;got1=true end
    if x==11 and not got11 then state.expression=y;got11=true end
   elseif matches and not found and (kind==192 or (kind==144 and y and y>0)) then
    found=true
    local bank,entry,reason
    if kind==192 then bank,entry,reason=B.route(ctx,channel,x) end
    local key=kind==144 and x or entry and entry.key
    local warning=reason or (entry and entry.problem)
    for _,route in ipairs(ctx.routes) do
     if (route.src==17 or route.src==channel) and (not bank or bank.id==route.v) then
      local tag,issue=B.check(route.v,kind==192 and x or nil,key,ctx)
      if issue then warning=issue;break end
     end
    end
    local what=kind==192 and ('PC '..x..(entry and ' · '..entry.title or '')..(key and ' → '..key or ''))
     or ('MIDI '..x..' · 力度 '..y)
    if kind==144 then
     local b=ctx.role and B.get(ctx.role.bank)
     if b and b.keys and b.keys[x] then
      warning=warning or (ctx.low and ctx.high and x>=ctx.low and x<=ctx.high and '切换键与音域重合' or '技法切换键')
     elseif ctx.low and ctx.high and (x<ctx.low or x>ctx.high) then
      warning=warning or '超出登记音域'
     end
    end
    state.message='CH '..channel..' · '..what..(warning and ' · '..warning or ' · 已接收')
   end
  end
 end
 if latest then state.last=latest end
end
function K.values() return state.mod,state.expression end
-- 电平条为当前选定输入的最近读值，不代表 Kontakt 已响或某个音源已映射此控制器。
local function meter(I,c,pal,label,value)
 if not value then return end
 local text=label..'   '..value
 I.TextWrapped(c,text)
 local w,h=I.GetContentRegionAvail(c),math.max(2,I.GetTextLineHeight(c)*.22)
 if w<1 then return end
 local x,y=I.GetCursorScreenPos(c)
 local dl=I.GetWindowDrawList(c)
 I.DrawList_AddRectFilled(dl,x,y,x+w,y+h,pal.border)
 if value>0 then I.DrawList_AddRectFilled(dl,x,y,x+w*value/127,y+h,pal.accent or pal.btn) end
 I.Dummy(c,w,h)
end
function K.draw(p,tr,ctx,I,c,btn,msg,pal)
 local input=math.floor(R.GetMediaTrackInfo_Value(tr,'I_RECINPUT') or -1)
 local now=R.time_precise()
 local record=R.GetPlayStateEx(p)&4~=0
 K.tick(ctx,input,now,record)
 local label=state.stop and ('结束检查 · '..math.ceil(state.stop-now)..' s') or '检查来键 · 10 s'
 if btn(label..'##orchInput',state.stop~=nil,-1,nil,nil,'只读当前轨 MIDI 输入的最近一条来键，不会阻止音源发声') then
  if state.stop then K.cancel()
  elseif record then msg('录音期间暂停检查')
  else
   local ok,why=K.arm(ctx,input,now)
   if not ok then msg(why) end
  end
 end
 if state.message then I.TextWrapped(c,state.message) end
 if pal then
  meter(I,c,pal,'调制  CC1',state.mod)
  meter(I,c,pal,'表情  CC11',state.expression)
 end
end
return K
