-- 安格尔工作台主循环。模型、面板和服务复用同一工程指针；切换前先保存草稿。
-- 入口 Open.lua。后台只做有界检查，生成报告与写工程均由显式操作发起。
local r=reaper
local mydir=debug.getinfo(1,'S').source:match('^@(.*[/\\])'):gsub('\\','/')
if mydir:lower()~=r.GetResourcePath():gsub('\\','/'):lower()..'/scripts/angelworkspace/' then return r.MB('请从 2.0 独立启动器进入。','安格尔',0) end
if not r.ImGui_CreateContext then return r.MB('缺少 ReaImGui 0.10，请检查 2.0 的独立插件目录。','安格尔',0) end
local M=dofile(mydir..'model.lua')
if r.time_precise()-(tonumber(r.GetExtState(M.ns,'running')) or -100)<1.5 then r.SetExtState(M.ns,'request','Switch',false);return end
local function loadmod(name,...) return assert(loadfile(mydir..name..'.lua'))(...) end
local H=loadmod('history',M)
local W=loadmod('manager',M,H)
local G=loadmod('sampler',M,W)
-- 通用区与电子子页共享轻量生命周期实现。依赖由固定工厂传入，未打开专业页时不装入扫描器。
local modules=loadmod('Modules',M)
M.modules=modules
modules.add('fine','对齐与体检',function() return loadmod('fine',M) end,'close')
local F=modules.proxy('fine')
local J=loadmod('Journal',M)
modules.add('versions','版本',function() return loadmod('Versions',M,J) end)
modules.add('cues','画面与事件',function() return loadmod('CueTools',M,J) end)
modules.add('tools','路由与窗口',function() return loadmod('WorkspaceTools',M,J) end)
modules.add('orch','配器',function() return loadmod('ArtDesk',M) end,'close')
modules.add('signal','素材分析',function() return loadmod('Signal') end,'close')
modules.add('drafts','创作草稿',function() return loadmod('Drafts',M) end,'close')
M.drafts=modules.proxy('drafts')
local V=modules.proxy('versions')
local T=loadmod('Studio',M,J,V,modules.proxy('cues'),modules.proxy('signal'),W)
M.studio=J
-- 同一进程只持有一个书房桥。通过本地数据续接，反复切换电子工作台不会重复初始化。
M.bookLink=loadmod('BookLink',M)
M.versions=V
M.tools=modules.proxy('tools')
-- 在 MCP 事件泵启动前装配同一份创作状态，AI 读取的就是作者手中的乐段版本。
local electronic=loadmod('EStudio',M)
M.electronic=electronic
local ok,profiles,byid=pcall(M.config)
if not ok then return r.MB(tostring(profiles),'配置错误 · 安格尔',0) end
local I=setmetatable({},{__index=function(_,k)return assert(r['ImGui_'..k],k) end})
local c=I.CreateContext('安格尔 2.0 · 制作工具')
local font=I.CreateFont('Microsoft YaHei UI')
I.Attach(c,font)
local images={['07']=I.CreateImage(mydir..'07.png')}
I.Attach(c,images['07'])
local theme=dofile(M.root..'/Scripts/AngelStage/assets/theme_tokens.lua')
local function colors(t)
 local out={}
 for k,v in pairs(t) do out[k]=tonumber(v:sub(2)..'ff',16) end
 out.soft=out.panel2;out.active=out.selected;out.btn=out.accent_d;out.red=out.coral;out.muted=out.sub
 return out
end
local light,dark=colors(theme.day),colors(theme.night)
local day=not M.norm(r.GetLastColorThemeFile() or ''):find('_night',1,true)
local pal=day and light or dark
local U={show=false,needDock=true,search="",message="",untilAt=0}
local function msg(s) U.message=tostring(s or '');U.untilAt=r.time_precise()+7 end
local function status() if U.untilAt>r.time_precise() then I.TextWrapped(c,U.message) end end
local function same() I.SameLine(c) end
local function text(s,color) I.TextColored(c,color or pal.ink,tostring(s)) end
local skin=loadmod('SkinVector',I,c,M.root)
local btn=skin.btn
local function beginStyle()
 day=not M.norm(r.GetLastColorThemeFile() or ''):find('_night',1,true)
 pal=day and light or dark
 skin.theme(day,pal)
 for _,p in ipairs({{'CheckMark','coral'},{'FrameBgActive','active'},{'WindowBg','bg'},{'Text','ink'},{'Button','soft'},{'ButtonHovered','hover'},{'ButtonActive','active'},{'FrameBg','soft'},{'FrameBgHovered','hover'},{'Border','border'},{'Header','active'},{'Separator','border'},{'TitleBgActive','soft'},{'PopupBg','bg'},{'ChildBg','bg'},
  {'ScrollbarBg','bg'},{'ScrollbarGrab','border2'},{'ScrollbarGrabHovered','sub'},{'ScrollbarGrabActive','accent'},
  {'SeparatorHovered','accent'},{'TextSelectedBg','selected'},{'HeaderHovered','hover'},{'HeaderActive','header_sel'},
  {'SliderGrab','accent'},{'SliderGrabActive','accent_l'},{r.ImGui_Col_NavCursor and 'NavCursor' or 'Border','accent'}}) do
  I.PushStyleColor(c,I['Col_'..p[1]](),pal[p[2]])
 end
 I.PushStyleVar(c,I.StyleVar_FrameRounding(),2)
 I.PushStyleVar(c,I.StyleVar_FramePadding(),9,6)
 I.PushStyleVar(c,I.StyleVar_ItemSpacing(),5,5)
 I.PushFont(c,font,math.min(19,math.max(13,tonumber(M.settings('reading')) or 15)))
end
local function endStyle() I.PopFont(c);I.PopStyleVar(c,3);I.PopStyleColor(c,26) end
local function cleanup(d)
 if not d then return true end
 -- 先保留未落盘文本。切换轨道、关闭侧栏和正常退出共用同一份持久草稿。
 if d.text~=d.old or d.todo~=d.was then
  local ok,s=J.protect(d,true)
  if not ok then msg(s);return false end
 end
 local ok,why=M.commit(d)
 if not ok then msg(why);return false end
 return true
end
local function storeSheet()
 local e=U.sheet
 if not e or M.enc(e.text)==e.prev then return true end
 local kept,err=J.protect(e,true)
 if not kept then msg(err);return false end
 if #e.text>16000 or not r.ValidatePtr(e.p,'ReaProject*') or M.get(e.p,e.key)~=e.prev then
  U.sheet=nil
  msg('冲突稿已保留，请到草稿页核对')
  return true
 end
 r.Undo_BeginBlock2(e.p)
 M.set(e.p,e.key,M.enc(e.text))
 r.Undo_EndBlock2(e.p,'安格尔 · 保存手记',-1)
 e.prev=M.enc(e.text);return true
end
local function flush()
 -- 关闭工程后失效的轨道只能留稿，不能为了重试提交一直阻止切换。
 if U.d and (not r.ValidatePtr(U.d.p,'ReaProject*') or not M.lookup(U.d.p,U.d.g)) then
  local ok,why=J.protect(U.d,true)
  if not ok then msg(why);return false end
  U.d=nil
 end
 if not cleanup(U.d) or not storeSheet() then return false end
 U.d=nil;U.lock=nil;return true
end
local function active() return r.EnumProjects(-1,'') end
local function apply(a,remember)
 if not flush() then return end
 local p=active()
 local ok,err=W.apply(p,a)
 if not ok then return msg(err) end
 if remember then M.set(p,'profile',a.id) end
 U.tool=nil;U.pick=a;U.show=true;U.needDock=true;U.settings=false;U.align=false;U.folded=false;W.fold(false)
 U.sheetOpen=a.id=='pop' or a.id=='film' or a.id=='video' or a.id=='game'
 U.savedProfile=a.id;U.p=p
 U.untilAt=0
end

local services=loadmod('services',M)
services.bind(W,H,F,G)
local ribbon=loadmod('ribbon',I,c,W)
local function settings()
 text('工具设置',pal.gold)
 local size=math.max(13,math.min(19,tonumber(M.settings('reading')) or 15))
 local fontw=skin.unit(3)
 if btn('字小',false,fontw)then M.settings('reading',math.max(13,size-1))end
 same();if btn('默认字号',false,fontw)then M.settings('reading',15)end
 same();if btn('字大',false,fontw)then M.settings('reading',math.min(19,size+1))end
 services.controls(setmetatable({Button=function(ctx,s,w,h)return btn(s,false,w,h)end},{__index=I}),c)
 if btn('重读配置') then
  local good,list,map=pcall(M.config)
  if good then profiles,byid=list,map;U.pick=map[W.id];msg('已载入 '..#list..' 套配置') else msg(list) end
 end
 same();if btn('音频设备') then r.Main_OnCommand(40099,0) end
 if btn('找回屏幕外的浮窗',false,-1)then local _,s=M.tools.recover(active());msg(s)end
 if W.id then
  local k='window_'..W.id
  local idx=tonumber(M.settings(k)) or 0
  I.SetNextItemWidth(c,108)
  local changed,slot=I.InputInt(c,'窗口集 0–10',idx,1,1)
  if changed then idx=math.min(10,math.max(0,slot));M.settings(k,idx) end
  if idx>0 and btn('保存窗口集 '..idx) and r.MB('请确认窗口集槽位可覆盖。','保存布局',4)==6 then r.Main_OnCommand(40473+idx,0) end
 end
 local ch,v=I.Checkbox(c,'不记录书签摘要',M.settings('private')=='1')
 if ch then
  M.settings('private',v and 1 or 0)
  if v then for _,e in ipairs(H.list) do e.title='';e.desc='' end;H.save();os.remove(M.data..'recent.tsv.prev') end
 end
end
local function dock(index,pos)
 if r.DockGetPosition(index)~=pos then
  for j=0,15 do if r.DockGetPosition(j)==pos then index=j;break end end
 end
 I.SetNextWindowDockID(c,~index,I.Cond_Always())
end
local function notes(p)
 local tr=U.lock and M.lookup(p,U.lock) or r.GetSelectedTrack(p,0)
 local g=tr and r.GetTrackGUID(tr)
 local d=U.d
 if d and (d.p~=p or d.g~=g) then
  if cleanup(d) then U.d=nil;d=nil
  else
   I.TextWrapped(c,'原笔记发生冲突。请复制草稿后再载入原文。')
   I.InputTextMultiline(c,'##copy',d.text,-1,115,I.InputTextFlags_ReadOnly())
   if btn('复制草稿') then I.SetClipboardText(c,d.text) end;same()
   if btn('重新载入') then U.d=nil;U.lock=nil end
   return
  end
 end
 if tr then
  if not d then d=M.draft(p,tr);U.d=d end
  local _,name=r.GetTrackName(tr)
  I.Image(c,images['07'],37,44);same()
  I.BeginGroup(c);text('当前轨道',pal.gold)
  if d.text:find('%S') and M.settings('notePrefix')~='0' then skin.note();same() end
  I.TextWrapped(c,name);I.EndGroup(c)
  if d.src=='locked' then text(d.text,pal.red);return end
  local change,s=I.InputTextMultiline(c,'##body'..g,d.text,-1,math.min(200,math.max(72,I.GetWindowHeight(c)*.20)))
  if change then d.text=s;d.dirtyDraft=true end
  local finished=I.IsItemDeactivatedAfterEdit(c)
  local cell=skin.unit(3)
  local ch=btn(d.todo and '✓ 待处理' or '待处理',d.todo and 'go',cell,26,nil,'标记为待处理')
  if ch then d.todo=not d.todo end
  if finished or ch then cleanup(d) end
  same();if btn(U.lock and '跟随' or '锁定',U.lock,cell) then U.lock=not U.lock and g or nil end
  same();if btn('提交',false,cell) and cleanup(d) then msg('已提交到工程，请保存 RPP') end
  if btn('留在这里',false,cell) and cleanup(d) then
   M.mark(p,tr,W.id);msg('已留书签，保存工程后更新主页')
  end
  same();if btn('回到书签',false,cell) and cleanup(d) then local ok,err=M.jump(p);if not ok then msg(err) else U.lock=nil end end
  same();if btn('搜索',U.noteSearch,cell) then U.noteSearch=not U.noteSearch end
  if btn('复制文字',false,cell) then I.SetClipboardText(c,d.text) end
  same();if btn('重读',false,cell) and ((d.old==d.text and d.todo==d.was) or r.MB('丢弃本轨未提交文字？','重读',4)==6) then U.d=nil end
  same();I.AlignTextToFramePadding(c)
  text(r.IsProjectDirty(p)~=0 and '未存盘' or d.src=='sws' and 'SWS' or '本地',pal.muted)
  if not change and not I.IsAnyItemActive(c) and d.old==d.text and d.was==d.todo and r.time_precise()>(U.nextRefresh or 0) then
   U.nextRefresh=r.time_precise()+1;U.d=M.draft(p,tr)
  end
 else
  I.TextWrapped(c,'选择一条轨道后可以写笔记。')
 end
 if tr and not U.noteSearch then return end
 I.Separator(c)
 I.SetNextItemWidth(c,-1)
 local changed,s=I.InputTextWithHint(c,'##noteQuery','检索轨名或正文',U.search)
 U.search=s
 local dirty,todo=I.Checkbox(c,'仅看待办',U.todo or false);U.todo=todo
 if changed or dirty or U.listP~=p or (r.time_precise()>(U.scanAt or 0) and U.listVer~=r.GetProjectStateChangeCount(p)) then
  U.scanAt=r.time_precise()+.5;U.listVer=r.GetProjectStateChangeCount(p);U.listP=p
  U.results={}
  for i=0,r.CountTracks(p)-1 do
   local x=r.GetTrack(p,i)
   local _,nm=r.GetTrackName(x);local id=r.GetTrackGUID(x)
   local task=M.get(p,'todo'..id)=='1'
   if not todo or task then
    local line=M.note(p,x)
    if (task or line~='' or s~='') and (nm..line):lower():find(s:lower(),1,true) then
     U.results[#U.results+1]={id,(task and '◇  ' or '')..nm}
    end
   end
  end
 end
 for _,item in ipairs(U.results or {}) do
  if btn(item[2]..'##'..item[1],false,-1) and flush() then
   local dest=M.lookup(p,item[1]);if dest then r.SetOnlyTrackSelected(dest);r.Main_OnCommand(40913,0) end
  end
 end
end
local function pageSheet(p)
 local key='page_'..(W.id or 'all')
 local cur=M.get(p,key)
 if not U.sheet or U.sheet.p~=p or U.sheet.key~=key then
  U.sheet={p=p,key=key,text=M.dec(cur),prev=cur}
 end
 local e=U.sheet
 local label=({pop='歌词、读音与调声版本',film='场次、画面版本与同步点',video='旁白、片尾与交付版本',game='事件、材质与变体编号',electronic='音色来源与处理链',orchestra='配器与奏法说明'})[W.id] or '工程手记'
 text(label,pal.gold)
 local changed,v=I.InputTextMultiline(c,'##sheet'..key,e.text,-1,(W.id=='film' or W.id=='video') and 92 or 166)
 if changed then e.text=v;e.dirtyDraft=true end
 local deactivated=I.IsItemDeactivatedAfterEdit(c)
 if btn('插入位置') then
  local time=r.format_timestr_pos(r.GetCursorPositionEx(p),'',(W.id=='film' or W.id=='video') and 5 or 2)
  e.text=e.text..(e.text~='' and '\n' or '')..'['..time..'] ';deactivated=true
 end
 same();local save=btn('提交手记')
 if (save or deactivated) and e.prev~=M.enc(e.text) then
  if not J.protect(e,true) then msg('草稿写入失败，请复制文字')
  elseif cur~=e.prev then msg('手记有外部修改，请复制后重读')
  elseif #e.text>16000 then msg('手记过长，请先复制并缩短')
  else
   r.Undo_BeginBlock2(p);M.set(p,key,M.enc(e.text));r.Undo_EndBlock2(p,'安格尔 · '..label,-1)
   e.prev=M.enc(e.text);msg('手记已提交到工程，记得存盘')
  end
 end
 if btn('复制手记') then I.SetClipboardText(c,e.text) end
 same();if btn('重读手记') and (e.prev==M.enc(e.text) or r.MB('丢弃未提交的手记？','安格尔',4)==6) then U.sheet=nil end
 I.Separator(c)
 if btn('标记段落') then
  local ok,name=r.GetUserInputs('新建标记或区域',1,'名称','')
  if ok and name~='' and active()==p and r.GetPlayState()&4==0 then
   local st,en=r.GetSet_LoopTimeRange2(p,false,false,0,0,false)
   if en<=st then st=r.GetCursorPositionEx(p);en=st end
   r.Undo_BeginBlock2(p);r.AddProjectMarker2(p,en>st,st,en,name,-1,0);r.Undo_EndBlock2(p,'安格尔 · 标记段落',-1)
  end
 end
 same();if btn('区域列表') then r.Main_OnCommand(40326,0) end
 local count=r.CountProjectMarkers(p)
 for i=0,count-1 do
  local _,reg,t,en,name,id=r.EnumProjectMarkers3(p,i)
  local caption=(reg and '◇ ' or '· ')..r.format_timestr_pos(t,'',0)..'  '..name
  if btn(caption..'##'..i,false,-1) then r.SetEditCurPos2(p,t,true,false) end
 end
end
local function openSidebar(page)
 if W.focused then W.focus(false) end
 U.show=true;U.needDock=true;U.folded=false
 W.fold(false)
 if page then W.deckShow(page) end
end
local function foldSidebar()
 if not flush() then U.show=true;return end
 U.show=false;U.folded=true;U.settings=false
 W.fold(true)
end
local function orchestraPanel(p)
 local _,err=modules.call('orch','panel',p,I,c,btn,same,msg,text,pal)
 if err and not modules.peek('orch') then text(err,pal.accent_text) end
end
local function sidebar()
 if U.needDock then dock(2,3);U.needDock=false end
 local visible,o=I.Begin(c,'安格尔 · 工作台###angelSide',true)
 if visible then
  local p=active()
  local width=I.GetContentRegionAvail(c)
  local small=width<273
  if btn((W.profile and W.profile.name or '工作空间')..'##choose',false,width-(small and 132 or 161),28,'selector','切换工作空间') then I.OpenPopup(c,'##spaces') end
  same()
  if btn('专注',false,small and 42 or 54,28,nil,'专注编曲 · 暂时隐藏所有停靠面板') then
   if cleanup(U.d) and storeSheet() then U.focusRequest=true end
  end
  same()
  if btn('##utility',U.settings,29,28,'settings','工具设置') then U.settings=not U.settings end
  same()
  if btn(small and '收起##side' or '收起',false,small and 43 or 63,28,nil,'收起右栏    Ctrl+Shift+W 展开')then foldSidebar() end
  if I.BeginPopup(c,'##spaces') then
   text('工作空间',pal.gold)
   local list=profiles
   for j,a in ipairs(list) do
    if j%2==0 then same() end
    if btn(a.name..'##'..a.id,W.id==a.id,120,28) then
     apply(a,false)
     I.CloseCurrentPopup(c)
    end
   end
   I.Separator(c)
   if btn('设为本工程默认',false,245,26) and W.id then
    M.set(p,'profile',W.id);msg('已记为默认，请保存工程');I.CloseCurrentPopup(c)
   end
   I.EndPopup(c)
  end
  if U.settings then
   settings()
   if btn('返回工作台',false,-1) then U.settings=false end
  else
   local unit=skin.unit(4)
   if btn('新轨',false,unit) then M.addTrack(W.id) end;same()
   if btn('保存',false,unit) and flush() then r.Main_OnCommand(40026,0) end;same()
   if btn('混音',W.mixing,unit) then W.mix() end;same()
   if btn('掌机',W.deckActive,unit) then W.deckShow(W.deckActive and 'home' or nil) end
   if ribbon.closed and W.id~='game' and W.id~='electronic' and btn('显示段落导航',false,-1)then ribbon.closed=false;ribbon.last=nil end
   if W.id then
    unit=skin.unit(3)
    if W.id=='electronic' then
     if btn('电子制作',true,-1,nil,nil,'打开灵感、乐段、编曲、混音与成品工作台') then electronic.open(p) end
     unit=skin.unit(3)
     if btn('写段落',false,unit) then
      local item=r.GetSelectedMediaItem(0,0)
      local take=item and r.GetActiveTake(item)
      if take and r.TakeIsMIDI(take) and r.CountSelectedMediaItems(0)==1 then r.Main_OnCommand(40153,0)
      else electronic.open(p,'write') end
     end
     same();if btn('做音色',false,unit) then W.deckShow('fx') end
    elseif W.id=='orchestra' or W.id=='film' then
     if btn('技法表',false,unit) then W.technical(true) end;same()
     if btn('轨道管理',false,unit) then r.Main_OnCommand(40906,0) end
    elseif W.id=='pop' then
     if btn('段落管理',false,unit) then r.Main_OnCommand(40326,0) end;same()
     if btn('人声效果',false,unit) then W.deckShow('fx') end
    elseif W.id=='video' or W.id=='game' then
     if btn('区域矩阵',false,unit) then r.Main_OnCommand(41888,0) end;same()
     if btn('管理区域',false,unit) then r.Main_OnCommand(40326,0) end
    end
    same()
   end
   if btn('对齐',U.align,W.id and unit or -1,26,nil,'对齐、试听与批量修复') and flush() then U.align=not U.align;U.tool=nil end
   local half=skin.unit(2)
   G.controls(function(s,m)return btn(s,m,half) end,same,msg,text,pal)
   -- 常用入口统一为四个；宽度不足时 2×2。维护子页仍保留旧标识，深链和启动体检无需改动。
   local count=width>=4*(I.CalcTextSize(c,'维护')+14)+15 and 4 or 2
   local size=skin.unit(count)
   local extra=U.tool=='体检' or U.tool=='草稿' or U.tool=='诊断'
   for j,name in ipairs({'制作','定位','版本','维护'}) do
    if (j-1)%count~=0 then same() end
    local more=name=='维护'
    local selected=U.tool==name or more and extra
    local title=more and extra and U.tool or name
    if btn(title..'##studio',selected and 'tab' or 'offtab',size,nil,nil,
       more and (extra and '返回工作台' or '工程体检、本机草稿与运行诊断') or nil) then
     if more and not extra then I.OpenPopup(c,'##maintenance')
     elseif flush() then
      if selected then U.tool=nil else U.tool=name end
      U.align=false
     end
    end
   end
   if I.BeginPopup(c,'##maintenance') then
    for _,name in ipairs({'体检','草稿','诊断'}) do
     if I.Selectable(c,name) and flush() then U.tool=name;U.align=false end
    end
    I.EndPopup(c)
   end
   if U.align then
    text('素材对齐',pal.gold);modules.call('fine','panel',p,I,c,btn,same,msg,text,pal)
   elseif U.tool=='体检' then modules.call('fine','health',p,I,c,btn,same,msg,text,pal)
   elseif U.tool then
    local tick=r.time_precise()
    if U.tool=='制作' and (W.id=='orchestra' or W.id=='film') then orchestraPanel(p) end
    T.panel(U.tool,p,I,c,skin,same,msg,text,pal,U,flush)
    T.sample('制作页',tick)
   elseif p==active() then
    if W.id=='orchestra' or W.id=='film' then orchestraPanel(p) end
    local caption=({pop='歌词与调声',film='场次与配乐点',game='变体与命名',video='版本与修改',orchestra='配器手记',electronic='音色手记'})[W.id] or '工程手记'
    if btn('轨道笔记',not U.sheetOpen and 'tab' or 'offtab',half,26) and storeSheet() then U.sheetOpen=false end
    same()
    if btn(caption,U.sheetOpen and 'tab' or 'offtab',half,26) and flush() then U.sheetOpen=true end
    if U.sheetOpen then pageSheet(p) else notes(p) end
   end
  end
  if U.untilAt>r.time_precise() then
   local x,y=I.GetWindowPos(c)
   local w,h=I.GetWindowSize(c)
   local dl=I.GetForegroundDrawList(c)
   local tw=I.CalcTextSize(c,U.message)
   if tw<=w-20 then
    local line=I.GetTextLineHeight(c)
    I.DrawList_AddRectFilled(dl,x+4,y+h-line-13,x+w-4,y+h-3,pal.header,2)
    I.DrawList_AddText(dl,x+9,y+h-line-8,pal.gold,U.message)
   else status() end
  end
  I.End(c)
 end
 if not o and U.show then foldSidebar() end
end

local boot=true
local function startup()
 local id=os.getenv('ANGEL2_SPACE') or ''
 local chosen=byid[id]
 local index=tonumber(os.getenv('ANGEL2_TEMPLATE') or '')
 local p,path=active()
 if index and chosen and chosen.listed then
  local tpl=index==0 and '空工程' or chosen.templates[index]
  if not tpl then msg('模板不可用');return end
  local created,why=W.create(chosen,tpl,true)
  if not created then msg(why);U.show=true;return end
 end
 if chosen and chosen.listed then apply(chosen,false) end
 if os.getenv('ANGEL2_JUMP')=='1' and path~='' then
  local ok,err=M.jump(p);if not ok then msg(err);U.show=true end
 end
end
local function update()
 if boot then
  boot=false
  if r.GetExtState(M.ns,'launched')~='1' then
   r.SetExtState(M.ns,'launched','1',false)
   startup()
   U.openCheck=os.getenv('ANGEL2_CHECK')=='1'
  end
 end
 local p,path=active()
 local now=r.time_precise()
 local rec=r.GetPlayState()&4~=0
 if now>(U.nextTabs or 0) then
  U.nextTabs=now+.5
  local live={}
  for i=0,1023 do local tab=r.EnumProjects(i,'');if not tab then break end;live[tab]=true end
  for tab in pairs(W.tabs) do if not live[tab] then electronic.forget(tab)
   M.bookLink.forget(tab)
   if modules.peek('drafts') then
    local ok,why=modules.call('drafts','forget',tab);if not ok then msg(why) end
   end
   M.forget(tab);W.tabs[tab]=nil end end
  for tab in pairs(live) do W.tabs[tab]=true end
 end
 if U.p~=p and not rec then
  if not flush() then U.show=true;return end
  U.p=p;U.lastPath=nil;U.lock=nil;U.tool=nil;U.align=false;T.reset(p,'')
  local e=H.find(path)
  local profile=byid[M.current(p)] or (e and byid[e.id])
  if profile then apply(profile,false)
  elseif W.profile then M.use(p,W.id)
  -- 从直接入口启动的空工程没有工作空间元数据，展示完整工作台；打开已有作品不会改写其选择。
  elseif path=='' and byid.electronic then apply(byid.electronic,false)
  else U.show=true;U.needDock=true end
 end
 if U.openCheck and not rec and path~='' and U.p==p then
  U.openCheck=false;openSidebar();U.tool='体检';U.align=false;modules.call('fine','startHealth',p)
 end
 local dirty=r.IsProjectDirty(p)~=0
 if path~='' and not dirty and (path~=U.lastPath or U.wasDirty) then
  -- 首次保存和另存为之后重新核对路径。不能让两个同名工程共用一份草稿。
  if path~=U.lastPath and modules.peek('drafts') then
   local ok,why=modules.call('drafts','flush',p);if not ok then msg(why) end
  end
  H.refresh(p,path,W.id);U.lastPath=path
 end
 U.wasDirty=dirty
 local req=r.GetExtState(M.ns,'request')
 if req~='' then
  r.DeleteExtState(M.ns,'request',false)
  if W.focused then W.focus(false) end
  if req:sub(1,6)=='Space:' and byid[req:sub(7)] then apply(byid[req:sub(7)],false)
  elseif req=='TrackFocus' then openSidebar();U.tool=nil;U.align=false;U.sheetOpen=false;U.lock=nil
  elseif req=='Notes' then
   if U.tool or U.align then U.tool=nil;U.align=false;U.sheetOpen=true end
   if U.show and not U.sheetOpen then foldSidebar() else openSidebar();U.sheetOpen=false end
  elseif req=='Settings' then openSidebar();U.settings=true
  elseif req=='Switch' then openSidebar()
  elseif req=='Fold' then foldSidebar()
  elseif req=='Deck' then if U.folded then openSidebar() end;W.deckShow() end
 end
 local serviceStart=r.time_precise()
 W.service();W.follow();G.tick();services.tick()
 local fine=modules.peek('fine')
 if fine and (fine.play or r.time_precise()>=(fine.prune or 0)) then modules.call('fine','tick') end
 local sig=modules.peek('signal')
 if sig and sig.job then local why=modules.call('signal','tick');if why then msg(why) end end
 -- 临时试听即使在面板折叠时也要到点收回，不能把停播逻辑绑在可见性上。
 electronic.tick(p)
 M.bookLink.tick(p)
 local drafts=modules.peek('drafts')
 if drafts and drafts.pending() then modules.call('drafts','tick',msg) end
 -- 只有编辑中的对象需要定时留稿。禁用路径不会为工程增加脏标记。
 if U.d then local ok,why=J.protect(U.d,false);if not ok then msg(why)end end
 if U.sheet then local ok,why=J.protect(U.sheet,false);if not ok then msg(why)end end
 T.sample('服务',serviceStart)
end
local function frame()
 local started=r.time_precise()
 if U.focusRequest~=nil then W.focus(U.focusRequest);U.focusRequest=nil end
 if services.tabButton(W.focused or U.folded,W.focused) then
  if W.focused then W.focus(false) else openSidebar() end
 end
 r.SetExtState(M.ns,'running',tostring(r.time_precise()),false)
 update()
 beginStyle()
 if U.show and U.p==active() then local ts=r.time_precise();sidebar();T.sample('主侧栏',ts) end
 -- 侧栏关闭或切页时仍需回收上帧的独听；日常不为此装载管弦模块。
 local orch=modules.peek('orch')
 if orch and orch.play then modules.call('orch','endFrame') end
 ribbon.draw(active(),dock,btn,same,text,pal)
 electronic.window({I=I,c=c,skin=skin,btn=btn,text=text,same=same,pal=pal,unit=skin.unit,
  deck=W.deckShow,sampler=function() W.capture=true end,
  tool=function(page)
   if flush() then openSidebar();U.settings=false;U.align=false;U.tool=page end
  end},active(),W.id=='electronic' and not W.focused and U.p==active())

 endStyle()
 T.sample('整帧',started)
end
local function run()
 local worked,err=xpcall(frame,debug.traceback)
 if not worked then
  local f=io.open(M.data..'Logs/workspace.log','a')
  if f then f:write(os.date(),'\n',err,'\n');f:close() end
  r.ShowConsoleMsg(err..'\n');return
 end
 r.defer(run)
end
r.atexit(function()
 -- 最后两秒内移动过的编辑光标也应写回，关闭中的宿主可能已无活动工程。
 pcall(M.bookLink.tick,active(),true)
 electronic.close()
 W.focus(false);services.close()
 G.close();modules.close();W.releaseDeck();r.DeleteExtState(M.ns,'folded',false)
 r.DeleteExtState(M.ns,'running',false)
 -- 退出时仅保留本机草稿，绝不在宿主关闭期间修改工程。
 J.protect(U.sheet,true);J.protect(U.d,true)
end)
if mydir:lower():find('/angel20/qa/',1,true) and ...=='test' then return {M=M,U=U,W=W,H=H,G=G,F=F,frame=frame,apply=apply,I=I,c=c} end
r.defer(run)
