-- 安格尔钢琴窗 · 人工挑选参数、对照选区和提交。Panel 以冻结的字节和上下界打开本窗口。
-- 自己不写 MIDI；采用时仍走 Panel 的复核及单次撤销。切换编辑器、工程或进入录音都会结束会话。
-- 一次参数变化只重算一次；试听不跨帧持有宿主源，工程改变后旧计划一律不可覆盖。
local r=reaper
local root=r.GetResourcePath()
local I=setmetatable({},{__index=function(_,k)return assert(r['ImGui_'..k],k) end})
local theme=dofile(root..'/Scripts/AngelStage/assets/theme_tokens.lua')
local audition=dofile(root..'/Scripts/AngelPiano/Audition.lua')
local function colors(src)
  local t={}
  for k,v in pairs(src) do t[k]=tonumber(v:sub(2)..'ff',16) end
  t.btn,t.muted=t.accent_d,t.sub
  return t
end
local day,night=colors(theme.day),colors(theme.night)
local shades={Text='ink',WindowBg='bg',PopupBg='panel',Border='border',FrameBg='panel2',
  FrameBgHovered='hover',FrameBgActive='selected',TitleBg='header',TitleBgActive='header_sel',
  Button='panel2',ButtonHovered='hover',ButtonActive='selected',Header='panel2',HeaderHovered='hover',
  HeaderActive='selected',SliderGrab='accent',SliderGrabActive='accent_l',CheckMark='accent_text',
  ScrollbarBg='panel',ScrollbarGrab='border2',ScrollbarGrabHovered='coral',ScrollbarGrabActive='accent'}
-- 扫弦和时间弯曲统一使用整数滑条，提交前按算法原单位换算，避免浮点输入漂出合法范围。
local specs={
  quantize={1,100,100,'量化力度 %d%%'},span={0,400,100,'相对音长 %d%% · 0 为一格'},
  chop={0,32,1,'切片份数 %d · 0 按网格'},warp={25,300,100,'时间曲率 %d%%'},
  strum={-32,32,128,'扫弦间隔 %d / 128 拍'},shift={-36,36,1,'移调 %d 半音'},
  velocity={1,127,1,'力度 %d'},random={1,32,1,'随机力度 ±%d'},
  rotate={-16,16,1,'重组位移 %d'},ornament={-12,12,1,'倚音 %d 半音'},
  lfo={1,12,1,'每拍 %d 周期'},glide={-24,24,1,'滑入 %d 半音'}
}
return function(ed,take,info,entry,sections,T,execute,hint)
  local p=r.EnumProjects(-1,'')
  local track=r.GetMediaItem_Track(info.item)
  local token=r.genGuid()
  r.SetExtState('Angel.Piano','owner',token,false)
  local c=I.CreateContext('安格尔 · 音符变换')
  local font=I.CreateFont('Microsoft YaHei UI')
  I.Attach(c,font)
  local skin=assert(loadfile(root..'/Scripts/AngelWorkspace/SkinVector.lua'))(I,c,root)
  local current,spec,value,range,changed,selectedCount,draft,reason
  local saved=info.bytes
  local revision=r.GetProjectStateChangeCount(p)
  local message,untilTime,side='',0,nil
  local applied=false
  local function stop()
    audition.stop()
    side=nil
  end
  local function pick(choice)
    stop()
    current=choice
    spec=type(choice[3])=='number' and specs[choice[2]] or nil
    value=spec and math.floor(choice[3]*spec[3]+.5) or nil
    range=48
    changed=true
    message=''
  end
  pick(entry[2]=='review' and sections[1][2][1] or entry)
  local function arg() return spec and value/spec[3] or current[3] end
  local function valid()
    return r.GetExtState('Angel.Piano','owner')==token and r.EnumProjects(-1,'')==p
      and r.ValidatePtr2(p,take,'MediaItem_Take*') and r.MIDIEditor_GetActive()==ed
      and r.MIDIEditor_GetTake(ed)==take and r.GetPlayStateEx(p)&4==0
      and r.GetProjectStateChangeCount(p)==revision
  end
  -- 滚动、选择可能不改变工程修订号，实际试听/提交前再逐字节核对。
  local function same()
    if not valid() then return false end
    local ok,bytes=r.MIDI_GetAllEvts(take,'')
    return ok and bytes==(applied and draft or saved)
  end
  local function rebuild()
    stop()
    info.cfg.range=range
    local ok,bytes,n=pcall(T.build,saved,current[2],arg(),info.cfg)
    selectedCount=n
    draft=ok and bytes or nil
    reason=not ok and tostring(bytes) or draft==saved and '本组参数未改变音符' or nil
    message=''
    changed=false
  end
  local function play(which)
    stop()
    if not same() then message='选区已变化，请重开变换';return end
    local ok,err=pcall(function()
      local original=T.listenEvents(saved,false)
      local target=draft and T.listenEvents(draft,current[2]=='lfo' or current[2]=='glide') or original
      -- 两次试听使用相同锚点，量化、起拍和重音的前后关系可直接比较。
      local function seconds(tick) return r.MIDI_GetProjTimeFromPPQPos(take,tick) end
      local anchor=seconds(math.min(original[1].pos,target[1].pos))
      local bytes,length=audition.encode(which=='A' and original or target,seconds,anchor)
      local pass,why=audition.play(p,track,bytes)
      if not pass then error(why,0) end
      side=which
      untilTime=r.time_precise()+length+.2
      message='试听 '..which..' · 当前轨道 · 仅选中音符'
    end)
    if not ok then message=tostring(err) end
  end
  local function button(label,width,mode,icon,tip)
    return skin.btn(label,mode,width,nil,icon,tip)
  end
  local function content()
    if not applied then
      -- 每种变换仍由 Panel 单一菜单定义，旧按钮、快捷键及此处选择共享同一条目。
      I.SetNextItemWidth(c,-1)
      if I.BeginCombo(c,'##op',current[1]) then
        for j,group in ipairs(sections) do
          I.TextColored(c,skin.pal.accent_text,group[1])
          for i,choice in ipairs(group[2]) do
            if I.Selectable(c,choice[1]..'##'..j..':'..i,current==choice) then pick(choice) end
          end
        end
        I.EndCombo(c)
      end
      if spec then
        local ok,v=skin.integer('变换参数',value,spec[1],spec[2],spec[4])
        if ok then value=v;changed=true end
      end
      if current[2]=='lfo' or current[2]=='glide' then
        local ok,v=skin.integer('弯音',range,1,96,'乐器弯音范围 ±%d 半音')
        if ok then range=v;changed=true end
      end
      if changed then rebuild() end
    else
      skin.caption('已采用 · '..current[1],skin.pal.accent_text)
    end
    local w=skin.unit(3)
    if button('原始 A',w,side=='A','play','选中且未静音的原始音符') then play('A') end
    I.SameLine(c)
    if not draft then I.BeginDisabled(c) end
    if button('变换 B',w,side=='B','play','使用相同起点预听新参数') then play('B') end
    if not draft then I.EndDisabled(c) end
    I.SameLine(c)
    if button('停止',w) then stop();message='' end
    local width=skin.unit(2)
    if applied then
      if button('撤销本次',width,false,'back') then
        stop()
        -- 不允许本窗口误撤别人刚做的编辑。工程修订、目标字节和撤销栈顶必须同时一致。
        if same() and r.Undo_CanUndo2(p)=='安格尔钢琴窗 · '..current[1] then
          if r.Undo_DoUndo2(p)~=0 then return false end
        end
        message='请使用宿主撤销历史核对'
      end
    else
      if reason then I.BeginDisabled(c) end
      if button('采用 B',width,'go','save','一次写入，原工程可撤销') then
        stop()
        if same() then
          local op={current[1],current[2],arg()}
          local ok,why=execute(ed,take,op,range,saved,draft)
          if ok then
            applied=true;revision=r.GetProjectStateChangeCount(p)
            message='已应用，可对照后撤销'
          else message=tostring(why) end
        else message='选区已变化，未应用' end
      end
      if reason then I.EndDisabled(c) end
    end
    I.SameLine(c)
    if button(applied and '完成' or '取消',width) then return false end
    local default=selectedCount and ('已选 '..selectedCount..' 音 · 按 Esc 关闭') or '请检查选区'
    skin.caption(message~='' and message or reason or default)
    if I.IsWindowFocused(c) and I.IsKeyPressed(c,I.Key_Escape()) then return false end
    return true
  end
  local function frame()
    if not valid() then return end
    if side and r.time_precise()>untilTime then stop();message='' end
    if not side then audition.clean() end
    local light=not (r.GetLastColorThemeFile() or ''):lower():find('night',1,true)
    local palette=light and day or night
    skin.theme(light,palette)
    local n=0
    for k,v in pairs(shades) do I.PushStyleColor(c,I['Col_'..k](),palette[v]);n=n+1 end
    I.PushStyleVar(c,I.StyleVar_FramePadding(),9,6)
    I.PushStyleVar(c,I.StyleVar_ItemSpacing(),5,5)
    local size=math.min(19,math.max(13,tonumber(r.GetExtState('AngelWorkspace2','reading')) or 15))
    I.PushFont(c,font,size)
    I.SetNextWindowSize(c,size*24,size*16,I.Cond_FirstUseEver())
    I.SetNextWindowSizeConstraints(c,size*19,size*10,4096,4096)
    local visible,keep=I.Begin(c,'安格尔 · 音符变换###AngelTransform',true)
    if visible then
      if not content() then keep=false end
      I.End(c)
    end
    I.PopFont(c);I.PopStyleVar(c,2);I.PopStyleColor(c,n)
    if keep then r.defer(frame) end
  end
  r.atexit(function()
    stop()
    if r.GetExtState('Angel.Piano','owner')==token then r.DeleteExtState('Angel.Piano','owner',false) end
  end)
  frame()
end
