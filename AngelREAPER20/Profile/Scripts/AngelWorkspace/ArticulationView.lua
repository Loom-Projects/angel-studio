-- 安格尔 2.0 技法面板。由 Reaticulate_Main.lua 加载，依赖 0.5.13 的 rtk 和内部屏幕结构。
-- ArtNames 提供双语基础名称，ArtProof 负责模板例外与音源状态。本文件只管理控件和交互。
-- 保留 Reaticulate 原有技法按钮的鼠标回调，左键激活、右键写入均由原脚本处理。
-- 复测入口位于 Workspaces30/ui-check.lua，切换到不兼容版本时需首先检查下方版本保护。
local dir=...
local R,K,S,X,J=reaper,rtk,__mod_screens_banklist,__mod_rfx,__mod_screens_installer
if not (S and S.create_banklist_ui and S.init and X and J and K and App and metadata and metadata._VERSION=='0.5.13') then return end
local describe=dofile(dir..'ArtNames.lua')
local ns='AngelArtView'
local meter=assert(loadfile(dir..'ArtProof.lua'))(dir)
-- 预检只装饰本窗口的按钮，不覆写 Reaticulate 全局激活函数或 MIDI 写入实现。
local link=dofile(dir..'ArtLink.lua').new(describe,meter)
-- state 是单个窗口的临时状态。只有星标持久化，实测开关和筛选不写进工程。
local state={tab=1,query='',picked={},buttons={},tabs={'全部','长音','短音','特殊','星标'}}
state.link=link
local day={base='#FBF6F3',panel='#F3E7E3',line='#E6D4CF',label='#402D33',muted='#83686C',sub='#795A5E',weak='#B79692',
 hot='#F2E2DF',pressed='#F7D7DC',accent='#BD1B38',gold='#996218',chip='#FFFDFC',ink='#FFFFFF',
 group={'#BD1B38','#AB3654','#8C5E27','#397677'},wash={'#F7D7DC','#F8E6EB','#F4EADA','#DFEFEE'}}
local night={base='#2D272E',panel='#392E3C',line='#493A49',label='#F6EAEB',muted='#BEA4AC',sub='#CAAEB4',weak='#916F7F',
 hot='#443545',pressed='#613744',accent='#FF7F95',gold='#E3B972',chip='#413445',ink='#FFFFFF',
 group={'#FF7F95','#F88BA0','#EDBF7C','#89C9C7'},wash={'#603843','#503441','#4A3B35','#2D4144'}}
-- 先识别安格尔主题的昼夜版本，第三方主题沿用 rtk 的明暗判断。
local function palette()
 local file=(R.GetLastColorThemeFile() or ''):lower()
 if file:find('angelspiderlily',1,true) then return file:find('night',1,true) and night or day end
 return K.theme.dark and night or day
end
-- 两种主题复用工作台色板的底色和文字；图标和几何在 rtk 逻辑坐标上绘制。
-- rtk.Font:set 已包含当前显示器倍率，字号不要再乘一次 DPI。
local ok,tokens=pcall(dofile,dir..'../AngelStage/assets/theme_tokens.lua')
if ok and tokens and tokens.day and tokens.night then
 for _,pair in ipairs({{day,tokens.day},{night,tokens.night}}) do
  local p,t=pair[1],pair[2]
  p.base,p.panel,p.line=t.bg,t.header,t.border
  p.label,p.hot,p.pressed=t.ink,t.hover,t.selected
  p.accent=p==night and t.accent_l or t.accent
  p.group[1]=p.accent
 end
end
local P=palette()
local fonts={}
-- 以正负字号区分常规和粗体，避免绘制每行都重新分配字体。
local function font(n,bold)
 local k=bold and -n or n
 if not fonts[k] then fonts[k]=K.Font('Microsoft YaHei UI',n,nil,bold and K.font.BOLD or 0) end
 return fonts[k]
end
local function tint(c,a)K.color.set(c,a or 1)end
local function box(c,x,y,w,h)if w>0 and h>0 then tint(c);gfx.rect(x,y,w,h,1)end end
-- 按真实字体宽度二分裁剪中文。utf8.offset 避免窄停靠栏切断多字节字符。
local function text(label,x,cy,width,c,n,bold,anchor)
 if not label or width<3 then return end
 local f=font(n,bold)
 local w,h=f:measure(label)
 if w>width then
  local len=utf8.len(label)
  if not len then return end
  local a,b=0,len
  while a<b do
   local m=(a+b+1)//2
   if f:measure(label:sub(1,utf8.offset(label,m+1)-1)..'…')>width then b=m-1 else a=m end
  end
  label=label:sub(1,utf8.offset(label,a+1)-1)..'…';w=f:measure(label)
 end
 tint(c)
 f:draw(label,math.floor(x+(width-w)*(anchor or 0)),math.floor(cy-h/2),width,h+2)
end
-- rtk 仍负责命中区域和事件。本适配层把局部坐标、缩放率和悬停状态交给绘制函数。
local function custom(widget,paint)
 widget.ondraw=function(b,ox,oy,alpha,ev)
  local c=b.calc
  paint(b,ox+c.x,oy+c.y,c.w,c.h,K.scale.value,b.hovering or c.hover,ev)
 end
 return widget
end
local function button(h,w,paint,tip)
 return custom(K.Button{flat=true,h=h,w=w,padding=0,label='',tooltip=tip},paint)
end
-- 星标有独立的点击区域，不能让收藏动作误触发试听。
local function star(x,y,s,chosen,c)
 tint(c)
 local px,py
 for i=0,10 do
  local a=i*math.pi/5
  local d=s*(i%2==0 and 6 or 2.85)
  local nx,ny=x+math.sin(a)*d,y-math.cos(a)*d
  if px then
   if chosen then gfx.triangle(x,y,px,py,nx,ny) end
   gfx.line(px,py,nx,ny,1)
  end
  px,py=nx,ny
 end
end
-- 按分类画矢量符号。坐标相对图标中心，s 是屏幕缩放倍数。
local function sign(icon,x,y,s,color)
 tint(color)
 local function line(x1,y1,x2,y2)
  gfx.line(x+x1*s,y+y1*s,x+x2*s,y+y2*s,1)
  if s>=1.2 then gfx.line(x+x1*s,y+y1*s+1,x+x2*s,y+y2*s+1,1)end
 end
 local function dot(a,b,r)gfx.circle(x+a*s,y+b*s,r*s,1,1)end
 if icon=='wave' or icon=='slur' then
  local prev=0
  for i=1,16 do local dy=-math.sin(math.pi*i*(icon=='wave' and 3 or 1)/16)*3
   line(i-9,prev,i-8,dy);prev=dy end
 elseif icon=='hold' then line(-7,0,7,0);line(-7,1,7,1)
 elseif icon=='pluck' then line(-5,0,5,0);line(0,-5,0,5)
 elseif icon=='short' then for i=-1,1 do dot(i*5,0,1.45) end
 elseif icon=='dot' then for i=-1,1,2 do line(i*4-3,-3,i*4,-1);line(i*4,-1,i*4+3,-3);dot(i*4,3,1.25) end
 elseif icon=='trill' then text('tr',x-9*s,y,18*s,color,14,true,.5)
 elseif icon=='trem' or icon=='repeat' then for i=-1,1 do line(-5,i*3+2,5,i*3-2) end
 elseif icon=='up' or icon=='down' then local d=icon=='up' and 1 or -1;line(-6,4*d,6,-4*d);dot(6,-4*d,1.5)
 elseif icon=='key' then line(-5,-4,5,-4);line(5,-4,5,4);line(-5,4,5,4);line(-5,-4,-5,4);line(0,-4,0,0)
 elseif icon=='grow' then line(-7,0,7,-4);line(-7,0,7,4)
 elseif icon=='accent' or icon=='fade' then line(-6,-4,6,0);line(-6,4,6,0)
 elseif icon=='fx' then for i=-1,1,2 do line(0,-6,i*4,0);line(i*4,0,0,6)end
 else dot(-2,3,2.55);line(0,3,0,-6);line(0,-6,4,-3)end
end
local function channel()
 return math.max(1,math.min(16,app.default_channel or 1))
end
-- 只读当前 MIDI 通道对应的激活位。源通道映射由库本身决定。
local function current()
 local ch=channel()
 for _,bank in ipairs(S.visible_banks) do
  for _,art in ipairs(bank.articulations) do
   if art.channels & (1<<(bank:get_src_channel(ch)-1))~=0 then return art end
  end
 end
end
-- 顶部显示 Reaticulate 的选择。Kontakt 是否在线由下方独立状态条说明。
local function header(b,x,y,w,h,s,hover)
 box(P.panel,x,y,w,h)
 local name=state.track or '未选择轨道'
 local art=current()
 local a=art and art.angel
 local live=a and (a.zh or a.name)
 if live and a.pc then
  live=live..'   PC '..a.pc..(a.midi and '  ·  '..(a.hk and 'HK ' or 'KS ')..a.midi or '')
  if a.invalid or a.risk or a.pending then live='待核对  ·  '..live end
 end
 local cy=y+h/2
 box(P.accent,x,y+9*s,2*s,h-18*s)
 text(name,x+12*s,y+15*s,w-16*s,P.label,17,true)
 tint(live and P.accent or P.weak);gfx.circle(x+15*s,y+36*s,2.1*s,1,1)
 text(live or '选择演奏技法',x+22*s,y+36*s,w-24*s,live and P.accent or P.muted,12)
end
local function chpaint(b,x,y,w,h,s,hover)
 box(P.panel,x,y,w,h)
 box(hover and P.pressed or P.chip,x,y+12*s,w-10*s,h-24*s)
 text(('CH  %02d'):format(channel()),x+3*s,y+h/2,w-26*s,P.label,12,true,.5)
 local mx=x+w-19*s;local my=y+h/2;local d=state.grid.visible and -1 or 1
 tint(P.gold);gfx.triangle(mx-3*s,my-d*s,mx+3*s,my-d*s,mx,my+2.5*d*s)
end
-- 星标的键依赖库 GUID、分组和 PC，修改翻译不会让已有收藏失效。
local function fav(a)
 if state.picked[a.key]==nil then state.picked[a.key]=R.GetExtState(ns,a.key)=='1' end
 return state.picked[a.key]
end
-- 同步音源信息及实测别名。force 用于换库、重建行或手动切换原表，不能只比较轨名。
-- 返回值说明是否需要刷新可见行，避免每帧都重排所有技法。
local function collect(track,force)
 if not state.source or not track or not R.ValidatePtr2(0,track,'MediaTrack*') then return false end
 local _,name=R.GetTrackName(track)
 local info=meter.inspect(track)
 local ctx=meter.identity.resolve(track,info)
 local changed=state.identity~=ctx.signature or state.target~=track or name~=state.track or info.label~=state.info.label or info.fx~=state.info.fx
 if not changed and not force then return false end
 -- 切换轨道后恢复默认收起行为，避免上次临时查看原表把下一条巴松轨的冲突键展开。
 if state.target~=track or state.identity~=ctx.signature then
  state.raw=false;link.allow=false
 end
 state.identity,state.identityWarning=ctx.signature,ctx.warning
 state.info,state.track,state.target=info,name,track
 local details,bad,invalid=0,0,0
 for _,bank in ipairs(S.visible_banks) do
  for _,art in ipairs(bank.articulations) do
   local a=art.angel
   if a then
    meter.review(a,name,info.fx~=nil,state.raw,ctx)
    if a.risk then bad=bad+1 elseif a.alternate then details=details+1 end
    if a.invalid then invalid=invalid+1 end
    -- 以初始提示为底稿重建，防止反复切换后同一段警告被重复拼接。
    local tip=a.hint or ''
    if a.risk then tip='注意  ·  实测此键会演奏音符，未切换技法。\n'..tip
    elseif a.invalid then tip='此版本不识别 key 输出。备份后退出宿主，在安装包勾选「启用管弦技法验证版」并点「开始修复」。\n'..tip
    elseif a.pending then tip=a.reason..'\n'..tip
    elseif a.alternate then tip='管弦模板 实测  ·  '..a.alternate[1]..'  /  '..a.alternate[2]..'\n原表  ·  '..tip end
    a.trackTip=tip
    art.button:attr('tooltip',tip)
   end
  end
 end
 state.bad,state.details,state.invalid=bad,details,invalid
 if bad+details>0 then state.lens:show() else state.lens:hide() end
 state.source:attr('tooltip',info.fx and (info.blocked and '查看效果链，不改变离线和旁通设置。' or '打开或关闭 Kontakt。在线仅指插件状态，不代表音色已恢复。') or '查看轨道效果链')
 state.lens:attr('tooltip',bad>0 and '按模板实测收起与演奏区冲突的技法。点此切换显示。已有 MIDI 和其他触发方式不受影响。' or '切换 管弦模板 的实测名称与原表。更换音色后请核对键位。')
 return true
end
-- 所有入口共用一条筛选路径。外层行与原按钮同时隐藏，避免留白或相对选择误命中。
-- reset 仅在用户改变搜索/分类时置真，后台状态刷新不应抢走当前滚动位置。
local function refresh(reset)
 S.clear_selected_articulation()
 local hits,total=0,0
 local q=state.query
 for _,bank in ipairs(S.visible_banks) do
  local count=0
  for _,art in ipairs(bank.articulations) do
   local a=art.angel
   local ok=state.tab==1 or state.tab==a.kind or (state.tab==5 and fav(a))
   if a.risk and not state.raw then ok=false end
   if ok and q~='' then ok=meter.match(a,q) end
   if ok then count=count+1;art.button:show();a.row:show() else art.button:hide();a.row:hide() end
  end
  bank.angelCount=count;total=total+#bank.articulations;hits=hits+count
  if count>0 or #S.visible_banks==1 then bank.vbox:show() else bank.vbox:hide() end
 end
 state.hits=hits
 if hits==0 and total>0 then state.empty:show() else state.empty:hide() end
 if reset then S.viewport:scrollto(nil,0,false) end
 app.window:queue_draw()
end
local function setTab(i)
 state.tab=i;refresh(true)
end
local function resetFilters()
 state.tab=1;S.clear_filter();state.query='';refresh(true)
end
-- 仅更新当前星标的 ExtState，再刷新星标页。不会重写技法库。
local function switchFavorite(art)
 local a=art.angel;local on=not fav(a)
 state.picked[a.key]=on
 if on then R.SetExtState(ns,a.key,'1',true) else R.DeleteExtState(ns,a.key,true) end
 refresh(false)
end
-- 保护条只在多轨、编辑器额外目标或操作受限时出现。常规单轨不额外占用高度。
local function showStatus()
 if not state.notice then return end
 local mayAllow=false
 for _,issue in pairs(link.issues) do if issue.tag=='异名' or (issue.click and issue.click.tag=='异名') then mayAllow=true;break end end
 if mayAllow then state.override:show() else state.override:hide() end
 if state.message or link.count>1 then state.notice:show() else state.notice:hide() end
 app.window:queue_draw()
end
local function notifyUser(msg)
 state.message=msg
 state.untilTime=R.time_precise()+3
 showStatus()
end

-- 频繁切轨时，先清除旧提示再标新行。只有映射或选择改变时才更新 tooltip。
local function checkLinks(force)
 if not state.notice or not state.target or state.target~=app.track or state.target~=X.current.track then return end
 local previous=link.signature
 if link:update(state.target,S.visible_banks,channel(),true,force) then
  -- 多选列表变化不一定触发 show_track_banks，旧提示不能继续指向已移除的轨道。
  if link.signature~=previous then state.message=nil end
  for _,bank in ipairs(S.visible_banks) do
   for _,art in ipairs(bank.articulations) do
    local problem=link.issues[art]
    local tip=art.angel.trackTip or art.angel.hint or ''
    if problem then tip='多轨核对  ·  '..problem.reason..'\n'..tip end
    art.button:attr('tooltip',tip)
   end
  end
  showStatus()
 end
end

-- 拦截范围只包含面板鼠标操作。返回 true 意味着已消费事件，不能继续触发原回调。
-- 右键、长按和双击都会显式写入；录音时连左键也可能经宿主进入录音输入。
local function intercept(art,event,writing)
 local tr=state.target
 if not tr or tr~=app.track or tr~=X.current.track or not R.ValidatePtr2(0,tr,'MediaTrack*')
    or not R.IsTrackSelected(tr) then
  notifyUser('轨道选择已变化，请重新选择技法')
  return true
 end
 if state.preview and (writing or R.GetAllProjectPlayStates(0)&4~=0) then
  notifyUser(writing and '仅切换模式 · 未写入 MIDI' or '录音中 · 已暂停面板触发')
  return true
 end
 -- 用户可能在同一帧换预置或手动改名。点击前重新读取身份和输出，避免用旧面板写入。
 local changed=collect(tr,false)
 if changed then refresh(false) end
 local item=art.angel
 if not item or changed then notifyUser('轨道信息已变化，请重新选择技法');return true end
 if item.invalid then
  notifyUser('旧 key 输出无效，请核对技法表');return true
 end
 if item.risk or item.pending then
  -- 展开原表只允许核查键号。即使已放行异名，也不能把已确认的演奏区按成切换音。
  notifyUser(item.reason or '输出待核，请先复核音源');return true
 end
 checkLinks(true)
 local issue=link.issues[art]
 local editorWrite=writing and not event.alt and R.GetAllProjectPlayStates(0)&4==0
 -- 只有异名允许临时放行，未知路由、无效输出和演奏音区始终受保护。
 if issue then
  if editorWrite then issue=issue.write else issue=issue.click end
 end
 if issue and (issue.tag~='异名' or not link.allow) then
  notifyUser('PC '..art.program..'  ·  '..issue.tip)
  return true
 end
 state.message=nil
 showStatus()
 return false
end

-- 每次重绘都读 art.angel。这里不能把别名缓存到闭包，切轨后行对象仍可能复用。
local function rowpaint(art)
 return function(b,x,y,w,h,s,hover)
  local a=art.angel
  local active=art.channels~=0
  local bg=active and P.pressed or hover and P.hot or P.base
  box(bg,x,y,w,h)
  local cy=y+h/2;local accent=P.group[a.kind]
  if active then box(P.accent,x,y,2*s,h)end
  box(active and P.accent or P.wash[a.kind],x+7*s,cy-10*s,21*s,20*s)
  sign(a.icon,x+17.5*s,cy,s,active and (P==night and P.base or P.ink) or accent)
  local tx=x+35*s
  local endx=x+w-4*s
  if active then
   local list={}
   for ch=1,16 do if art.channels & (1<<(ch-1))~=0 then list[#list+1]=ch end end
   text(#list>1 and #list..' CH' or ('CH %02d'):format(list[1]),endx-37*s,cy,37*s,P.accent,11,true,1)
   endx=endx-42*s
  end
  -- 同名技法用键号区分。停靠栏过窄时，激活行优先显示通道，键号可在标题查看。
  local issue=link.issues[art]
  if issue then
   text(issue.tag,endx-30*s,cy,30*s,P.gold,11,true,1);endx=endx-35*s
  elseif a.risk or a.invalid or a.pending then
   text('慎用',endx-30*s,cy,30*s,P.gold,11,true,1);endx=endx-35*s
  elseif a.midi and (w>=228*s or not active) then
   local code=(a.hk and 'HK ' or 'KS ')..a.midi
   text(code,endx-39*s,cy,39*s,a.hk and P.gold or P.muted,11,false,1)
   endx=endx-43*s
  end
  local max=endx-tx
  if a.zh then
   local tw=font(14,active):measure(a.zh)
   local ew=font(11):measure(a.name)
   if tw+ew+9*s<=max then
    text(a.zh,tx,cy,max,active and P.accent or P.label,14,active)
    text(a.name,tx+tw+9*s,cy+1*s,max-tw-9*s,P.muted,11)
   else
    text(a.zh,tx,cy-6*s,max,active and P.accent or P.label,13,active)
    text(a.name,tx,cy+7*s,max,P.muted,10)
   end
  else text(a.name,tx,cy,max,active and P.accent or P.label,14,active) end
  box(P.line,x+6*s,y+h-1,w-6*s,1)
  if a.flash and a.flash>R.time_precise() then tint(P.gold,(a.flash-R.time_precise())*.86);gfx.rect(x,y,w,h)end
 end
end
local function favpaint(art)
 return function(b,x,y,w,h,s,hover)
  box(art.channels~=0 and P.pressed or hover and P.hot or P.base,x,y,w,h)
  local on=fav(art.angel)
  star(x+w/2,y+h/2,s,on,(on or hover) and P.gold or P.weak)
  box(P.line,x,y+h-1,w-5*s,1)
 end
end
local function bankpaint(bank)
 return function(b,x,y,w,h,s,hover)
  box(P.base,x,y,w,h)
  local title=bank.shortname or bank.name
  local num=tostring(bank.angelCount or #bank.articulations)
  text(title,x+6*s,y+h/2,w-46*s,P.gold,13,true)
  text(num,x+w-38*s,y+h/2,31*s,P.muted,12,false,1)
  box(P.line,x+6*s,y+h-1,w-11*s,1)
 end
end
-- 先让原屏幕完成建库，再把原按钮移入双列布局。此处的子控件索引依赖 0.5.13。
local coreBank=S.create_banklist_ui
function S.create_banklist_ui(bank)
 coreBank(bank)
 local list=bank.vbox
 local old=list:remove_index(#list.children)
 local head=list:get_child(1)
 head:remove(bank.heading)
 bank.heading=button(29,nil,bankpaint(bank),bank.name)
 head:insert(1,bank.heading,{expand=1,fillw=true})
 head:remove_index(2)
 list:attr('spacing',0)
 list:update(head,{lpadding=4,rpadding=5,fillw=true})
 local rows=list:add(K.VBox{spacing=0},{fillw=true,lpadding=4,rpadding=5})
 for _,art in ipairs(bank.articulations) do
  local a=describe(art,bank);art.angel=a;meter.annotate(a,art,bank)
  local row=rows:add(K.HBox{spacing=0},{fillw=true,tpadding=art.spacer and math.min(10,(art.spacer&0xff)*5) or 0})
  local b=art.button
  old:remove(b)
  a.row=row
  local ok,output=pcall(art.describe_outputs,art)
  if not ok or not output then output='' end
  local info=(art.name or a.name)..'    PC '..art.program..(output~='' and '\n'..output or '')
  if art.message then info=info..'\n'..art.message end
  info=info..'\n左键切换    右键写入    中键清除'
  b:attr('label','');b:attr('icon',nil);b:attr('padding',0);b:attr('h',32);b:attr('thotzone',0);b:attr('bhotzone',0)
  a.hint=info;b:attr('tooltip',info)
  -- 保留原按键、Alt 定位与撤销逻辑。中键只清除选中状态，星标另有点击区域。
  local click,press,dbl=b.onclick,b.onlongpress,b.ondoubleclick
  b.onclick=function(self,ev)
   if ev.button~=K.mouse.BUTTON_MIDDLE and intercept(art,ev,ev.button==K.mouse.BUTTON_RIGHT) then return true end
   return click(self,ev)
  end
  b.onlongpress=function(self,ev)
   if intercept(art,ev,true) then return true end
   return press(self,ev)
  end
  b.ondoubleclick=function(self,ev)
   if intercept(art,ev,true) then return true end
   return dbl(self,ev)
  end
  custom(b,rowpaint(art))
  -- 写入动画只加闪光反馈，仍调用原动画，避免丢失其内部状态更新。
  local flash=b.start_insert_animation
  b.start_insert_animation=function()a.flash=R.time_precise()+.22;flash()end
  row:add(b,{expand=1,fillw=true})
  a.star=row:add(button(32,27,favpaint(art),'收藏或取消收藏此技法'))
  a.star.onclick=function(_,event)if event.button==1 then switchFavorite(art)end end
 end
 return list
end

local function tabpaint(i)
 return function(b,x,y,w,h,s,hover)
  local on=state.tab==i
  box(on and P.panel or hover and P.hot or P.base,x,y,w,h)
  text(state.tabs[i],x,y+h/2,w,on and P.accent or P.sub,13,on,.5)
  local line=on and math.max(2,1.65*s) or 1
  box(on and P.accent or P.line,x,y+h-line,w,line)
 end
end
local function channelpaint(i)
 return function(b,x,y,w,h,s,hover)
  local on=channel()==i
  box(on and P.pressed or hover and P.hot or P.chip,x,y,w,h)
  text(('%02d'):format(i),x,y+h/2,w,on and P.accent or P.sub,12,on,.5)
 end
end
local iconTips={edit='管理技法库',sync='刷新技法库',settings='Reaticulate 设置',undock_window='浮动窗口',dock_window='停靠窗口',
 view_list='设置当前轨道的技法库',pin_off='窗口置顶',pin_on='取消置顶'}
-- 切换主题时一并重染搜索框、工具栏和未配置轨道的安装界面。
local function applyTone()
 local e=S.filter_entry
 S.widget:attr('bg',P.base);S.banks:attr('bg',P.base)
 S.viewport:attr('bg',P.base)
 J.widget:attr('bg',P.base);J.message:attr('color',P.label)
 e:attr('bg',P.panel);e:attr('textcolor',P.label)
 e:attr('border',P.line);e:attr('border_hover',P.weak);e:attr('border_focused',P.accent)
 S.no_banks_box:get_child(1):attr('color',P.label)
 app.statusbar:attr('bg',P.base);app.statusbar.text:attr('color',P.muted)
 app.toolbar:attr('bg',P.panel)
 local function icon(b)
  if not b or not b.calc then return end
  local name=b.angelIcon or b.icon
  if type(name)=='string' and iconTips[name] then
   b.angelIcon=name
   b:attr('icon',K.Image.icon(name,P==day and 'dark' or 'light'))
   b:attr('tooltip',iconTips[name])
   b:attr('lpadding',7);b:attr('rpadding',7)
   b:attr('color',P.chip);b:attr('textcolor',P.label);b:attr('textcolor2',P.label)
  end
 end
 for _,item in ipairs(app.toolbar.children)do icon(item[1])end
 icon(S.toolbar:get_child(1))
 e:attr('icon',K.Image.icon('search',P==day and 'dark' or 'light'))
 local bg=P==night and '#704455' or '#AD203C'
 J.button:attr('color',bg);S.no_banks_box:get_child(2):attr('color',bg)
 app.window:queue_draw()
end
-- 先保存原实现再覆写，所有回调都应调用已保存的函数，防止递归进入自己。
local oldInit=S.init
local oldBanks=S.show_track_banks
local oldRel=S.get_relative_articulation
local oldScroll=S.scroll_articulation_into_view
local oldUpdate=App.handle_onupdate
local oldInstaller=J.update
local oldInstallInit=J.init
function J.init()
 oldInstallInit()
 J.message:attr('font','Microsoft YaHei UI');J.message:attr('fontsize',15)
 J.button:attr('label','为此轨添加 Reaticulate')
end
local messages={
 ['No track selected']='选择一条乐器轨道',
 ['Reaticulate is not enabled for this track']='这条轨道还未启用技法',
 ['The Reaticulate FX on this track is bypassed']='请先启用轨道上的 Reaticulate 效果',
 ['Unbypass FX chain to enable']='请先启用轨道效果链'}
function J.update(...)
 oldInstaller(...)
 local phrase=messages[J.message.text]
 if phrase then J.message:attr('text',phrase) end
end
-- 顶部控件只建一次。把通道选择、音源状态和搜索放在滚动区域外，长列表也能操作。
function S.init()
 oldInit()
 local bar=K.VBox{spacing=0}
 local old=S.widget:replace(1,bar,{fillw=true})
 local row=bar:add(K.HBox{spacing=0},{fillw=true})
 state.grid=K.VBox{spacing=2,visible=false}
 state.header=row:add(button(50,nil,header,'显示当前选择，点击后清空筛选并定位当前技法'),{expand=1,fillw=true})
 state.header.onclick=function(_,ev)
  if ev.button~=1 then return end
  resetFilters()
  -- 清除筛选后要等 rtk 完成下一次布局，再滚动到当前选择。期间若已切轨则放弃。
  local tr=state.target
  R.defer(function()
   if state.target==tr and app:current_screen()==S then
    local art=current()
    if art then S.scroll_articulation_into_view(art) end
   end
  end)
 end
 state.channel=row:add(button(50,76,chpaint,'展开或收起 16 个 MIDI 通道'))
 state.channel.onclick=function()state.grid:toggle()end
 bar:add(state.grid,{fillw=true,tpadding=5,lpadding=7,rpadding=7})
 for i,b in ipairs(S.midi_channel_buttons) do
  if i%8==1 then row=state.grid:add(K.HBox{spacing=2},{fillw=true}) end
  old:get_child(i<=8 and 1 or 2):remove(b)
  b:attr('h',22);b:attr('w',nil);b:attr('label','');b:attr('tooltip','切换到 MIDI 通道 '..i)
  local click=b.onclick
  b.onclick=function(self,event)click(self,event);if event.button==1 then state.grid:hide()end end
  row:add(custom(b,channelpaint(i)),{expand=1,fillw=true})
 end
 state.info={label='查看轨道 FX'}
 row=bar:add(K.HBox{spacing=3},{fillw=true,lpadding=7,rpadding=7,tpadding=5})
 state.source=row:add(button(24,nil,function(b,x,y,w,h,s,hover)
  local info=state.info
  box(hover and P.hot or P.panel,x,y,w,h)
  local color=info.blocked and P.gold or info.fx and P.group[4] or P.muted
  tint(color);gfx.circle(x+10*s,y+h/2,2.4*s,1,1)
  text((state.invalid or 0)>0 and '输出需核对' or info.label,x+19*s,y+h/2,w-37*s,(state.invalid or 0)>0 and P.gold or color,12,true)
  text('›',x+w-17*s,y+h/2,14*s,color,15,true,.5)
 end),{expand=1,fillw=true})
 -- 主程序和 Reaticulate 的切轨事件可能差一帧。两个指针一致后才能操作对应 FX。
 state.source.onclick=function(_,ev)
  if ev.button==1 and state.target==app.track and state.target==X.current.track then meter.open(state.target) end
 end
 state.lens=row:add(button(24,86,function(b,x,y,w,h,s,hover)
  box(hover and P.hot or P.panel,x,y,w,h)
  local warning=(state.bad or 0)>0
  local label=state.raw and '原表' or warning and ('收起 '..state.bad..' 项') or '实测名称'
  text(label,x+3*s,y+h/2,w-17*s,warning and P.gold or P.accent,12,true,.5)
  text('⇄',x+w-17*s,y+h/2,15*s,P.muted,11,false,.5)
 end))
 state.lens:hide()
 -- 默认保留右键写入习惯。此开关为窗口级状态，不随切轨丢失，也不持久化到工程。
 state.lock=row:add(button(24,62,function(b,x,y,w,h,s,hover)
  box(state.preview and P.pressed or hover and P.hot or P.panel,x,y,w,h)
  text(state.preview and '仅切换' or '可写入',x,y+h/2,w,state.preview and P.accent or P.sub,12,true,.5)
 end,'仅切换模式会拦截本面板的右键、长按和双击写入。录音中暂停面板触发。'))
 state.lock.onclick=function(_,ev)
  if ev.button~=1 then return end
  state.preview=not state.preview
  state.message=nil
  showStatus()
 end
 -- 多轨选择不一致时，点击保护条可临时放行，必须重新点击技法才会执行。
 -- 不排队重发上次被拒绝的事件，防止播放位置或选择已发生变化。
 -- 说明文字和放行按钮使用不同控件，防止点击提示本身意外解除保护。
 state.notice=bar:add(K.HBox{spacing=0},{fillw=true})
 state.notice:add(button(26,nil,function(b,x,y,w,h,s,hover)
  local warning=link.risks>0 or state.message
  box(P.panel,x,y,w,h)
  local label=state.message or (link.count..' 轨'..(link.editor and '含编辑器' or '联动')..
   (link.risks>0 and ' · '..link.risks..' 项需核对' or ' · 未见名称冲突'))
  text(label,x+10*s,y+h/2,w-16*s,warning and P.gold or P.group[4],12)
 end,'依据当前库和模板实测名核对。包含 MIDI 编辑器中选音的潜在写入目标。'),{expand=1,fillw=true})
 state.override=state.notice:add(button(26,67,function(b,x,y,w,h,s,hover)
  box(P.panel,x,y,w,h)
  box(link.allow and P.pressed or hover and P.hot or P.chip,x,y+3*s,w-6*s,h-6*s)
  text(link.allow and '已放行' or '保护中',x,y+h/2,w-6*s,link.allow and P.accent or P.gold,11,true,.5)
 end,'只允许本组异名按原 PC 联动，切轨、改通道或换音色后重置。音区与无效输出始终保护。'))
 state.notice:hide()
 state.override.onclick=function(_,ev)
  if ev.button~=1 then return end
  local previous=link.signature
  checkLinks(true)
  if previous~=link.signature or link.risks==0 then return end
  link.allow=not link.allow
  notifyUser(link.allow and '已放行 · 将按原 PC 联动' or '已恢复联动保护')
 end
 -- 只切换当前轨道的呈现，原有程序号、按键和工程内容均不改变。
 state.lens.onclick=function(_,ev)
  if ev.button~=1 or state.target~=app.track then return end
  -- collect 会重建基础提示，随后补回其他轨道的冲突信息。
  state.raw=not state.raw;collect(state.target,true);checkLinks(true);refresh(true)
 end
 local e=S.filter_entry
 old:get_child(3):remove(e)
 e:attr('font','Microsoft YaHei UI');e:attr('fontsize',13)
 e:attr('placeholder',nil);e:attr('h',27)
 custom(e,function(b,x,y,w,h,s)
  if b.value=='' and not b:focused() then
   text(w>208*s and '搜索技法   #程序号   @键号' or '技法  #PC  @键号',x+34*s,y+h/2,w-37*s,P.muted,13)
  end
 end)
 row=bar:add(K.HBox{spacing=3},{fillw=true,lpadding=7,rpadding=7,tpadding=7,bpadding=6})
 row:add(e,{expand=1,fillw=true})
 state.clear=row:add(button(27,25,function(b,x,y,w,h,s,hover)
  box(hover and P.hot or P.panel,x,y,w,h)
  text('×',x,y+h/2,w,hover and P.accent or P.sub,17,false,.5)
 end,'清空搜索与分类'))
 state.clear.onclick=resetFilters
 row=bar:add(K.HBox{spacing=1},{fillw=true,lpadding=6,rpadding=6})
 for i,v in ipairs(state.tabs)do
  local b=row:add(button(27,nil,tabpaint(i),i==5 and '只看本轨技法库中的星标' or nil),{expand=1,fillw=true})
  b.onclick=function()setTab(i)end
  state.buttons[i]=b
 end
 state.empty=button(50,nil,function(b,x,y,w,h,s,hover)
  box(P.base,x,y,w,h)
  text(state.tab==5 and state.query=='' and '点技法右侧的星号即可收藏' or (state.bad or 0)>0 and not state.raw and '未匹配，冲突键已收起' or '没有匹配的技法',x,y+16*s,w,P.muted,13,false,.5)
  text('查看全部',x,y+36*s,w,P.accent,13,true,.5)
 end)
 state.empty.onclick=resetFilters
 state.empty:hide()
 S.widget:insert(S.widget:get_child_index(S.viewport),state.empty,{fillw=true})
 S.banks:attr('spacing',6)
 local blank=S.no_banks_box
 local label=blank:get_child(1)
 label:attr('text','这条轨道还未分配技法库')
 label:attr('font','Microsoft YaHei UI');label:attr('fontsize',15);label:attr('alpha',1)
 blank:get_child(2):attr('label','打开轨道设置')
 local trackButton=S.toolbar:get_child(1)
 trackButton:attr('label','技法库');trackButton:attr('font','Microsoft YaHei UI');trackButton:attr('fontsize',13)
 S.minw=220
 applyTone()
end
function S.filter_articulations(filter)
 state.query=(filter or ''):lower():match('^%s*(.-)%s*$')
 refresh(true)
end
-- 即使两条轨道使用同一个库，也要重新计算实测别名，尤其是独奏小提琴和大提琴。
function S.show_track_banks()
 oldBanks()
 -- 切到没有技法插件的轨道时也要撤销临时放行，不把上一组权限带回面板。
 if not X.current.fx then link.allow=false;return end
 if state.lastTrack~=X.current.track then
  link.allow=false
  state.lastTrack=X.current.track;state.tab=1;state.grid:hide()
  if S.filter_entry.value~='' then S.clear_filter()end
 end
 collect(X.current.track,true)
 state.message=nil
 checkLinks(true)
 refresh(false)
end
-- 搜索无结果或指定组全被隐藏时，提前退出，避免旧版相对查找一直循环。
function S.get_relative_articulation(art,distance,group)
 if not state.hits or state.hits==0 then return end
 if group then
  local present=false
  for _,bank in ipairs(S.visible_banks) do
   for _,item in ipairs(bank.articulations)do
    if item.button.visible and item.group==group then present=true;break end
   end
  end
  if not present then return end
 end
 return oldRel(art,distance,group)
end
function S.scroll_articulation_into_view(art)
 if art.button and art.button.visible then oldScroll(art) end
end
-- 先执行原逻辑，面板低频轮询仅处理显示变化。绝不在此重启设备或自动上线插件。
function App:handle_onupdate()
 oldUpdate(self)
 local now=R.time_precise()
 if now<(state.poll or 0) then return end
 state.poll=now+.2
 local p=palette()
 if p~=P then P=p;applyTone() end
 local compact=gfx.w/K.scale.value<250
 if state.compact~=compact then
  state.compact=compact
  S.toolbar:get_child(1):attr('label',compact and '技法' or '技法库')
 end
 local tr=app.track
 if tr and tr==X.current.track and X.current.fx and app:current_screen()==S then
  local changed=collect(tr,false)
  if changed then refresh(false) end
  checkLinks(changed)
  if state.message and now>state.untilTime then state.message=nil;showStatus() end
 end
end
S.angel=state
