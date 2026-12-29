local r,g=reaper,gfx
local dir=debug.getinfo(1,'S').source:match('^@(.*[/\\])')
local function load(name) return dofile(dir..name..'.lua') end
local E,F,S,C,Q,M,X=load('engine'),load('fx'),load('samples'),load('compare'),load('scope'),load('mix'),load('final')
local palettes=load('assets/theme_tokens')
-- 分析页只读采样快照，重绘不会重复申请轨道音频访问器。
Q.draw=load('ScopeView')
-- 工具页嵌入已有掌机画布。控制器的工程事务和历史由工作台独占，掌机不启动第二个事件泵。
local _studioHub=load('hub')
local floor,min,max=math.floor,math.min,math.max
local ns='Angel.SpiderLily.Stage'
local title='安格尔   ◆   SPIDER LILY STAGE'
local page,offset,query,stars,history='home',0,'',{},{}
local pin,project,selected,mode,P,hover,last,pressed,drag,dragSample,pressSample,pressXY,dragMap,pressMap,listenArm,prevWinMode,geoSaved,pressCap,menu,mapGeom,candMap,candXY,geoHold
local scopeMode,scopeData,scopeTime,scopeId='meter',nil,0,nil
local scopeSource=r.GetExtState(ns,'scope_src')=='out' and 'out' or 'pre'
local scopeHz=tonumber(r.GetExtState(ns,'scope_hz')) or 10
local lastRows,cursorRow,lastVisible
local now,untilTime,message=0,0,''
local portrait=load('portrait').new(dir)
local cache,images,colors={}, {}, {}
local master,play,position,bpm,w,h,mx,my
local tabs={{'tracks','轨道'},{'fx','效果链'},{'mark','标记'},{'routing','路由'},{'samples','采样'},{'vu','电平'},{'fav','收藏'},{'loop','区域'},{'user','常用'},{'rack','全局 FX'}}
local AUTO_NAMES={[0]='Trim/Read',[1]='Read',[2]='Touch',[3]='Write',[4]='Latch',[5]='Latch Preview'}
local labels={library='插件库',basket='候选',tags='标签',send='普通发送',side='侧链发送',all='全局搜索',params='参数'}
local selSample,tagFilter,prevCap,floatTip
local focus
for _,v in ipairs(tabs) do labels[v[1]]=v[2] end
local function notice(s) message,untilTime=tostring(s),r.time_precise()+3 end
local function act(fn,...)
  local pass,ok,why=pcall(fn,...)
  if not pass then notice(ok) elseif not ok and why then notice(why) end
  cache={}
  return pass and ok
end
local paramsFx,paramsFxLabel,paramsFxGuid,pinnedParam,lastTouchedKey,pinnedVal,lastTouchedFxGuid,lastTouchedParam,lastTouchedVal
local animEnabled,reduceMotion,wallLevel,charShow,wallPct,deckKeys,posText,toggleTimeMode,tapApply,tapPending,winMode,applyWinMode
local function go(name)
  cursorRow=nil lastRows=nil
  pinnedParam,pinnedVal=nil,nil
  if name=='params' and paramsFxGuid and lastTouchedFxGuid==paramsFxGuid then pinnedParam=lastTouchedParam end
  S.stop()
  C.cancel() -- 离开采样页不允许遗留指向旧轨道的试听
  S.browser.clear()
  if not focus then history[page]={offset,query} end
  focus=nil
  page=name
  offset,query=table.unpack(history[page] or {0,''})
  cache,pressed,drag={},nil,nil
end
local function back()
  if focus then return go('all') end
  go(({recent='tracks',over='tracks',library='fx',basket='samples',tags='samples',side='routing',send='routing',params='fx',env='tracks',mix='tracks'})[page] or 'home')
end
local function parseColor(v)
  v=tostring(v or '')
  local hex=v:match('#(%x%x%x%x%x%x)')
  if hex then return tonumber(hex,16) end
  local r,g,b=v:match('(%d+)%s*,%s*(%d+)%s*,%s*(%d+)')
  if r then
    r,g,b=tonumber(r),tonumber(g),tonumber(b)
    if r<=255 and g<=255 and b<=255 then return r*65536+g*256+b end
  end
  return nil
end
local function randomColor()
  math.randomseed(os.time()+math.floor(r.time_precise()*1000)%100000)
  local h,s,v=math.random(),0.62,0.82
  local i,f=floor(h*6),h*6-floor(h*6)
  local p1,q,t=v*(1-s),v*(1-f*s),v*(1-(1-f)*s)
  local r,g,b
  if i==0 then r,g,b=v,t,p1 elseif i==1 then r,g,b=q,v,p1 elseif i==2 then r,g,b=p1,v,t elseif i==3 then r,g,b=p1,q,v elseif i==4 then r,g,b=t,p1,v else r,g,b=v,p1,q end
  return floor(r*255)*65536+floor(g*255)*256+floor(b*255)
end
local function paletteFile() return dir..'assets/color_palette.txt' end
local function paletteColors()
  local out={}
  local f=io.open(paletteFile(),'r')
  if f then
    for line in f:lines() do
      local s0=line:gsub('\r',''):match('^%s*(.-)%s*$')
      if s0~='' and s0:sub(1,1)~='#' and s0:sub(1,1)~=';' then
        local name,hex=s0:match('^([^=]+)=(.*)$')
        if name then
          local v=parseColor(hex)
          if v then out[#out+1]={name=(name:match('^%s*(.-)%s*$')),rgb=v,hex=('#%06X'):format(v)} end
        end
      end
    end
    f:close()
  end
  if #out==0 then
    out={{name='红',rgb=0xC81E3A,hex='#C81E3A'},{name='粉',rgb=0xE5566B,hex='#E5566B'},{name='金',rgb=0xB98F3E,hex='#B98F3E'}}
  end
  return out
end
local function openPalette()
  local path=paletteFile()
  if not r.file_exists(path) then
    local f=io.open(path,'w')
    if f then f:write('# 安格尔 · 轨道色卡（名称=#RRGGBB）\n') f:close() end
  end
  if r.CF_ShellExecute then pcall(r.CF_ShellExecute,path) else pcall(os.execute,'notepad "'..path..'"') end
  notice('色卡文件：'..path)
end
local function input(label,value,fn)
  local ok,v=r.GetUserInputs(title,1,label,tostring(value or ''))
  if ok and project==r.EnumProjects(-1,'') then fn(v) end
end
local function find()
  input(page=='samples' and '例 bpm:120-140 key:F#m bars:2,extrawidth=140' or '搜索',query,function(s) query,offset,cache=s,0,{} end)
end
local function findAll()
  input('全局搜索',history.all and history.all[2] or '',function(s)
    if s:find('%S') then go('all') query,offset=s,0 end
  end)
end
local function tone(key)
  local code=P[key] or P.ink
  if not colors[code] then
    local red,green,blue=code:match('#(%x%x)(%x%x)(%x%x)')
    colors[code]={tonumber(red,16)/255,tonumber(green,16)/255,tonumber(blue,16)/255,1}
  end
  g.set(table.unpack(colors[code]))
end
local function box(x,y,b,t,c)
  if b<=0 or t<=0 then return end
  tone(c) g.rect(floor(x),floor(y),floor(b),floor(t),1)
end
local function decodeNative(rgbv)
  -- REAPER stores colours as 0x01BBGGRR (R in the low byte)
  return rgbv%256, floor(rgbv/256)%256, floor(rgbv/65536)%256
end
local function rgbHex(rgbv)
  local r,gg,bb=decodeNative(rgbv)
  return ('#%02X%02X%02X'):format(r,gg,bb)
end
local function boxRGB(x,y,b,t,rgbv)
  if b<=0 or t<=0 then return end
  local r,gg,bb=decodeNative(rgbv)
  g.set(r/255,gg/255,bb/255,1) g.rect(floor(x),floor(y),floor(b),floor(t),1)
end
-- gfx 以客户区坐标绘制。缩放跟随所在屏幕，宽度不足时先按真实字体测量，
-- 数字和中文使用同一字族；仅为非关键长标签做 UTF-8 省略。
local outline=load('Outline')
local uiScale=1
local function text(x,y,b,t,s,c,size,align,num)
  if b<6 or t<5 then return end
  s=tostring(s or ''):gsub('[\r\n\t]',' ')
  local height=max(9,floor(min((size or 15)*uiScale,t*.88)+.5))
  local function measure(n)
    g.setfont(num and 2 or 1,'Microsoft YaHei UI',n)
    return g.measurestr(s)
  end
  local width=measure(height)
  if width>b and (num or #s<30) then
    height=max(min(height,12),floor(height*b/width))
    width=measure(height)
  end
  if width>b then
    local lo,hi=0,utf8.len(s) or 0
    while lo<hi do
      local mid=(lo+hi+1)//2
      if g.measurestr(s:sub(1,utf8.offset(s,mid+1)-1)..'…')<=b then lo=mid else hi=mid-1 end
    end
    s=lo>0 and s:sub(1,utf8.offset(s,lo+1)-1)..'…' or '…'
  end
  tone(c or 'ink')
  g.x,g.y=floor(x),floor(y)
  g.drawstr(s,4+(align or 0),floor(x+b),floor(y+t))
end
local function toneA(key,alpha)
  local code=P[key] or P.ink
  if not colors[code] then
    local red,green,blue=code:match('#(%x%x)(%x%x)(%x%x)')
    colors[code]={tonumber(red,16)/255,tonumber(green,16)/255,tonumber(blue,16)/255}
  end
  local c=colors[code]
  g.set(c[1],c[2],c[3],alpha)
end
local function backdrop(name)
  local id=images[name]
  if not id then
    id=images.next or 1
    if id>=portrait.firstSlot then return end
    images.next=id+1
    if g.loadimg(id,dir..'assets/'..name..'.png')<0 then id=-1 end
    images[name]=id
  end
  if id<0 then return end
  local iw,ih=g.getimgdim(id)
  if iw<1 or ih<1 then return end
  local sc=max(w/iw,h/ih)
  g.x,g.y=floor((w-iw*sc)/2),floor((h-ih*sc)/2)
  g.a=1
  g.blit(id,sc,0)
  toneA('bg',0.84)
  g.rect(0,0,w,h,1)
end
local function image(name,x,y,b,t)
  local id=name:match('^op_(.-)_day_') or name:match('^op_(.-)_night_') or name:match('^page_glyph_(.-)_%a+$')
  if id then
    local side=min(b,t,22*uiScale)
    tone(mode=='day' and 'accent_d' or 'accent_l')
    if outline(id,x+(b-side)*.5,y+(t-side)*.5,side,function(a,d,e,f,width)
      g.line(a,d,e,f,1)
      if width>=1.65 then
        if math.abs(e-a)>math.abs(f-d) then g.line(a,d+1,e,f+1,1) else g.line(a+1,d,e+1,f,1) end
      end
    end)then return true end
  end
  local id=images[name]
  if not id then
    id=images.next or 1
    if id>=portrait.firstSlot then return end
    images.next=id+1
    if g.loadimg(id,dir..'assets/'..name..'.png')<0 then id=-1 end
    images[name]=id
  end
  if id<0 then return end
  local a,d=g.getimgdim(id)
  if a<1 or d<1 then return end
  local scale=min(b/a,t/d)
  g.x,g.y=floor(x+(b-a*scale)/2),floor(y+(t-d*scale)/2)
  g.a=1
  g.blit(id,scale,0)
  return true
end
local function hit(key,x,y,b,t,tip,fn,slide)
  local hot=mx>=x and my>=y and mx<x+b and my<y+t
  if hot and fn then hover={key=key,tip=tip,fn=fn,slide=slide} end
  return hot and fn~=nil
end
local function button(key,x,y,b,t,label,fn,on,tip,icon)
  local hot=hit(key,x,y,b,t,tip or label,fn)
  box(x,y,b,t,not fn and 'panel' or hot and 'hover' or on and 'selected' or 'panel2')
  if hot then box(x,y,b,2,'accent') end
  if on then box(x,y+t-3,b,3,'accent') end
  if icon and t>=58 then image('op_'..icon..'_'..mode..'_24px',x+4,y+3,b-8,25) end
  local labelY=icon and t>=58 and 29 or 0
  text(x+3,y+labelY,b-6,t-labelY,label,not fn and 'disabled' or 'ink',15,1)
end
local function theme()
  if play&4~=0 then return notice('录音期间无法切换主题') end
  local path=r.GetResourcePath()..'/ColorThemes/AngelSpiderLilyStage'..(mode=='day' and '_Night' or '')..'.ReaperThemeZip'
  if not r.file_exists(path) then return notice('未找到主题文件') end
  r.OpenColorThemeFile(path)
end
local function toggle()
  if play&4==0 then r.Main_OnCommand(40073,0) end
end
local function newTrack()
  if r.GetPlayState()&4~=0 then return end
  -- 只在点按时枚举模板，不占用掌机逐帧绘制的时间。
  local ok,err=pcall(load('QuickTrack'),menu,notice)
  if not ok then notice(err) end
end
local function transport(x,y,b,t)
  local items={{'home','回起点',function() r.Main_OnCommand(40042,0) end},
    {'play','播放',r.OnPlayButton,play&1~=0},{'pause','暂停',r.OnPauseButton,play&2~=0},
    {'stop','停止',r.OnStopButton},{'loop','循环',function() r.GetSetRepeat(2) end,r.GetSetRepeat(-1)==1},
    {'metronome','节拍器',function() r.Main_OnCommand(40364,0) end,r.GetToggleCommandState(40364)==1},{'save','保存',function() r.Main_OnCommand(40026,0) end}}
  local order = b<272 and {2,3,4} or b<350 and {2,3,4,7} or b<510 and {2,3,4,7,1} or {1,2,3,4,7,5}
  local n=#order
  local step=(b+4)/n
  for j=1,n do
    local item=items[order[j]]
    button('tr:'..item[1],x+(j-1)*step,y,step-4,t,item[2],(play&4==0 or item[1]=='stop') and item[3] or nil,item[4],item[2],item[1])
  end
end
local function timecode(t)
  return ('%02d:%02d.%03d'):format(floor(t/60),floor(t)%60,floor(t*1000)%1000)
end
-- 峰值独立按轨道、声道保持 0.85 秒，超载停留 1.5 秒。切工程立即清空。
-- 同时只为真实出现的轨道分配状态；静音不画有色的假底格。
local meters,scopeProject={},nil
local function meter(tr,x,y,b,t)
  if not tr or b<4 or t<5 then return end
  if scopeProject~=project then meters={};scopeProject=project end
  local id=r.GetTrackGUID(tr) or tostring(tr)
  local pair=meters[id] or {{hold=0,clip=0},{hold=0,clip=0}}
  meters[id]=pair
  for ch=0,1 do
    local value=math.max(0,r.Track_GetPeakInfo(tr,ch))
    local db=value>0 and 20*math.log(value,10) or -120
    local v=max(0,min(1,(db+60)/66))
    local a=pair[ch+1]
    if v>=a.hold or now>=(a.untilAt or 0) then a.hold=v;a.untilAt=now+.85 end
    if db>0 then a.clip=now+1.5 end
    local sy=y+ch*t/2
    local sh=max(2,t/2-2)
    box(x,sy,b,sh,'groove')
    box(x,sy,b*v,sh,mode=='day' and 'accent_d' or 'accent_l')
    if db>-9 then box(x+b*51/66,sy,b*(v-51/66),sh,'gold') end
    if db>0 then box(x+b*60/66,sy,b*(v-60/66),sh,'overload') end
    box(x+b*60/66,sy,1,sh,'sub')
    if a.hold>0 then box(x+min(b-2,b*a.hold),sy,2,sh,'ink') end
    if a.clip>now then box(x+b-3,sy,3,sh,'overload') end
  end
end
local function status()
  return play&4~=0 and '录音中' or play&2~=0 and '已暂停' or play&1~=0 and '播放中' or '已停止'
end
local function header()
  box(0,0,w,48,'header')
  local left=w-(w>=520 and 262 or 178)
  if page=='home' then
    local addX=left-120
    local searchX=addX-54
    local space=(searchX>=6 and searchX or addX)-18
    if space>=90 then
      text(12,0,space,48,space>=336 and '◆  安格尔   /   SPIDER LILY STAGE' or '◆ 安格尔','ink',16)
    end
    if searchX>=6 then
      local hot=hit('findAll',searchX,5,48,38,'全局搜索 /',findAll)
      box(searchX,5,48,38,hot and 'hover' or 'panel2')
      image('op_search_'..mode..'_24px',searchX+12,12,24,24)
    end
    button('insertTrack',addX,5,114,38,'＋ 新轨道',play&4==0 and newTrack or nil,false,'新建轨道')
  else
    button('back',6,5,44,38,'←',back,false,'返回','back')
    text(60,0,left-68-(w>780 and 266 or 0),48,labels[page],'ink',17)
    if w>780 then transport(left-266,5,260,38) end
  end
  button('theme',w-178,5,82,38,mode=='day' and '夜间' or '日间',theme)
  button('dock',w-90,5,82,38,g.dock(-1)&1==1 and '浮窗' or '停靠',function() g.dock(g.dock(-1)~1) if r.GetExtState('AngelWorkspace2','deckSeat')=='' then r.SetExtState(ns,'dock',tostring(g.dock(-1)),true) end end)
  if w>=520 then button('winmode',left,5,78,38,({normal='窗口',vertical='竖窗',wide='宽屏',focus='专注'})[winMode] or '窗口',function() menu({{'竖窗 380×640',function() applyWinMode('vertical') end},{'宽屏 1280×520',function() applyWinMode('wide') end},{'专注模式',function() applyWinMode('focus') end},{'默认 860×500',function() applyWinMode('normal') end}}) end,winMode~='normal') end
end
local function slider(key,x,y,b,value,lo,hi,caption)
  local id=selected
  local a=drag and drag.key==key and drag.v or value
  local f=max(0,min(1,(a-lo)/(hi-lo)))
  local obj={id=id,key=key,lo=lo,hi=hi,x=x,w=b,before=value}
  hit(key,x,y,b,46,caption,function() end,obj)
  text(x,y,b,28,('%s  %.1f'):format(caption,a),'sub',14)
  box(x,y+35,b,5,'groove') box(x,y+35,b*f,5,'accent')
  tone('ink') local p=floor(x+f*b)
  g.circle(p,y+37,6,1,1)
end
local function choosePortrait(i)
  portrait:select(i)
  notice('角色：'..portrait:label(i))
end
local function portraitMenu()
  local choices={}
  for i=0,portrait.count do
    choices[#choices+1]={(i==portrait.choice and '!' or '')..portrait:label(i),function() choosePortrait(i) end}
  end
  menu(choices)
end
-- Low, wide docker layout. The original Stage pages and transport handlers remain in use.
local function consoleHome()
 local y=58
 local th=h-y-44
 local left=12
 if charShow and w>=1170 then
  local b=math.min(192,math.floor(th*.82))
  box(left,y,b,th,'panel')
  portrait:draw(g,now,play,animEnabled and not reduceMotion,left+4,y+4,b-8,th-8)
  hit('hero',left,y,b,th,'安格尔 · 点击切换角色，Shift 恢复自动',function()
   choosePortrait((pressCap or 0)&8~=0 and 0 or (portrait.choice+1)%(portrait.count+1))
  end)
  box(left,y+th-3,b,3,play&4~=0 and 'record' or play&1~=0 and 'accent' or 'border')
  left=left+b+12
 end
 local b=math.floor(math.min(638,(w-left)*.384))
 local lcd=math.floor(th*.34)
 local bar=math.floor(th*.32)
 local bottom=th-lcd-bar-12
 box(left,y,b,lcd,'lcd')
 local num,den=r.TimeMap_GetTimeSigAtTime(0,position)
 text(left+12,y,b*.54-12,lcd,posText(position),'lcd_fg',b>490 and 30 or 21,0,true)
 hit('lcdmode',left,y,b*.54,lcd,'时间 / 小节',function()toggleTimeMode()end)
 text(left+b*.54,y,b*.31,lcd,('%.1f BPM'):format(bpm),'lcd_fg',b>490 and 20 or 15,1,true)
 text(left+b*.85,y,b*.15,lcd,('%d/%d'):format(num,den),'gold',17,1,true)
 transport(left,y+lcd+6,b,bar)
 local low=y+lcd+bar+12
 box(left,low,b,bottom,'panel')
 local tr=E.resolve(selected)
 local label='选择轨道'
 if tr then
  local _,nm=r.GetTrackName(tr,'')
  label=('%02d    %s'):format(math.floor(r.GetMediaTrackInfo_Value(tr,'IP_TRACKNUMBER')),nm)
 end
 text(left+10,low,b*.45-14,bottom,label,'ink',17)
 hit('choose',left,low,b*.45,bottom,'打开轨道列表',function()go('tracks')end)
 meter(master,left+b*.45+4,low+math.floor((bottom-24)/2),b*.55-16,24)
 local start=left+b+12
 local cards={table.unpack(tabs)}
 cards[#cards+1]={'library','插件库','insert'}
 cards[#cards+1]={'tags','采样标签','search'}
 local stride=(w-start-6)/6
 local cell=math.floor((th-6)/2)
 for i,v in ipairs(cards) do
  local px=start+floor((i-1)%6*stride)
  local py=y+floor((i-1)/6)*(cell+6)
  local cw=math.floor(stride-6)
  local hot=hit(v[1],px,py,cw,cell,v[2],function()go(v[1])end)
  box(px,py,cw,cell,hot and 'hover' or 'panel')
  if hot then box(px,py,cw,2,'accent')end
  local gy=py+floor((cell-59)*.5)
  if v[3] then image('op_'..v[3]..'_'..mode..'_24px',px+3,gy+3,cw-6,24)
  else image('page_glyph_'..v[1]..'_'..mode,px+3,gy,cw-6,30) end
  text(px,gy+31,cw,28,v[2],'ink',16,1)
 end
end

local function home()
  if w>=1050 and h>=268 and h<460 and g.dock(-1)&1==1 then return consoleHome() end
  local x=14
  if w>=790 and h>=440 and charShow then
    local b=min(205,floor(w*.215))
    box(x,62,b,h-104,'panel')
    local moving=animEnabled and not reduceMotion
    if not portrait:draw(g,now,play,moving,x+8,66,b-16,h-202) then
      text(x,60,b,h-190,'◆','accent',52,1)
    end
    local label=portrait:label(portrait.active)
    local how=portrait.choice==0 and '自动' or '固定'
    hit('hero',x,62,b,h-104,how..' · '..label..'    点击切换  /  Shift+点击恢复自动',function()
      if (pressCap or 0)&8~=0 then choosePortrait(0)
      else choosePortrait((portrait.choice+1)%(portrait.count+1)) end
    end)
    local stateCol=play&4~=0 and 'record' or play&1~=0 and 'accent' or play&2~=0 and 'gold' or 'border2'
    box(x,62,b,3,stateCol) box(x,h-45,b,3,stateCol) box(x,62,3,h-107,stateCol) box(x+b-3,62,3,h-107,stateCol)
    text(x,h-123,b,34,'安格尔','ink',24,1)
    text(x,h-88,b,24,status(),play&4~=0 and 'record' or 'sub',17,1,true)
    local start=x+math.floor((b-130)/2)
    for j=0,portrait.count do
      local hot=hit('hero:'..j,start+j*10,h-61,10,17,portrait:label(j),function() choosePortrait(j) end)
      local c=j==portrait.choice and 'accent' or hot and 'ink' or (portrait.choice==0 and j==portrait.active) and 'sub' or 'border'
      box(start+1+j*10,h-53,7,3,c)
    end
    x=x+b+14
  end
  local b=w-x-14
  local y=62
  if h>=360 then
    local th=h>=520 and 72 or 48
    local num,den=r.TimeMap_GetTimeSigAtTime(0,position)
    box(x,y,b,th,'lcd')
    local split=b<420 and .52 or .48
    text(x+10,y,b*split-12,th,posText(position),'lcd_fg',b>=650 and 33 or b>=420 and 24 or 18,0,true)
    hit('lcdmode',x+10,y,b*split-12,th,'切换时间 / 小节显示',function() toggleTimeMode() cache={} end)
    text(x+b*split,y,b*(b<420 and 1-split or .36)-6,th,('%.2f BPM'):format(bpm),'lcd_fg',b>=650 and 23 or 15,1,true)
    if b>=420 then text(x+b*.84,y,b*.16-5,th,('%d/%d'):format(num,den),'lcd_fg',17,1,true) end
    hit('bpm',x+b*split,y,b*(1-split),th,'设置速度（固定速度或在光标处插入速度点）',function()
      local cur=('%.2f'):format(bpm)
      menu({
        {'修改工程速度（固定速度工程）',function() input('工程 BPM',cur,function(v) local n=tonumber(v) if n then act(E.tempo,n) end end) end},
        {'在编辑光标处插入速度点',function() input('光标处 BPM',cur,function(v) local n=tonumber(v) if n then act(E.tempoAtCursor,n) end end) end},
      })
    end)
    y=y+th+9
  end
  local bar=h>=520 and 62 or 40
  transport(x,y,b,bar) y=y+bar+9
  local columns=max(2,min(5,floor((b+6)/108)))
  local cards=tabs
  if columns==3 and r.GetExtState('AngelWorkspace2','deckSeat'):match('^mixer') then
    cards={table.unpack(tabs)}
    cards[#cards+1]={'library','插件库','insert'}
    cards[#cards+1]={'tags','采样标签','search'}
  end
  local tabRows=math.ceil(#cards/columns)
  local tabReserve=tabRows*60+38
  if h-y>=tabReserve+96 then
    local id=selected
    local tr=E.resolve(id)
    local th=tr and b>=480 and h-y>=tabReserve+158 and 148 or 88
    box(x,y,b,th,'panel')
    local name='未选择轨道'
    if tr then
      local _,s=r.GetTrackName(tr,'')
      name=('%02d   %s'):format(floor(r.GetMediaTrackInfo_Value(tr,'IP_TRACKNUMBER')),s)
      local db,pan,mute,solo=E.level(id)
      button('mute',x+b-194,y+6,60,36,'静音',function() act(E.set,id,'mute',not mute) end,mute,'静音')
      button('solo',x+b-130,y+6,60,36,'独奏',function() act(E.set,id,'solo',not solo) end,solo,'独奏')
      button('pin',x+b-66,y+6,58,36,pin and '解锁' or '锁定',function() if pin then pin=nil else pin=id end end,pin,'锁定目标','lock')
      if th>100 then
        slider('db',x+16,y+50,b*.55-25,db,-60,12,'增益 dB')
        slider('pan',x+b*.55+10,y+50,b*.45-28,pan,-1,1,'声像')
      end
    end
    if tr then
      text(x+14,y+3,b-218,40,name,'ink',18)
      hit('choose',x,y,b-204,44,'选轨',function() go('tracks') end)
    else
      button('choose',x+10,y+7,b-20,36,'选择轨道 · 打开轨道列表',function() go('tracks') end)
    end
    text(x+14,y+th-34,100,28,'MASTER','sub',14,0,true)
    meter(master,x+118,y+th-29,b-134,22)
    y=y+th+9
  end
  if h>=400 and h-y>=tabReserve+70 then
    local plen=r.GetProjectLength(0)
    local bh=18
    box(x,y,b,bh,'panel2')
    if plen and plen>0 then
      for _,m in ipairs(E.markers()) do
        local px=x+floor(max(0,min(1,m.pos/plen))*b)
        if m.finish then
          local ex=x+floor(max(0,min(1,m.finish/plen))*b)
          box(px,y+3,max(2,ex-px),bh-6,'selected')
        else
          box(px,y,2,bh,'gold')
        end
      end
      local frac=max(0,min(1,position/plen))
      box(x+floor(frac*(b-4)),y,4,bh,'accent')
    end
    hit('seek',x,y,b,bh,'进度条：点击定位编辑光标',function()
      if not plen or plen<=0 then return end
      local t=max(0,min(1,(mx-x)/b))*plen
      r.SetEditCurPos(t,true,false)
    end)
    y=y+bh+6
  end
  local rows=tabRows
  local count=columns
  local cell=(b+4)/count
  local height=min(96,(h-y-36)/rows-6)
  if height<36 then
    button('more',x,y,b,min(40,max(28,h-y-32)),'工具与页面',function()
    local extra={{'保存',function() r.Main_OnCommand(40026,0) end},{'另存为…',function() r.Main_OnCommand(40022,0) end},{'节拍器',function() r.Main_OnCommand(40364,0) end},{'TAP：应用预览速度',function() tapApply() end},{'时间显示：时间 ↔ 小节',function() toggleTimeMode() cache={} end},{'快捷键表…',function() menu({{'Space          播放 / 暂停',function() end},{'N              切换日 / 夜主题',function() end},{'T              TAP 测速预览（Enter 应用 / Esc 取消）',function() end},{'B              时间显示：分秒 ↔ 小节.拍',function() end},{'L              循环播放 开/关',function() end},{'C              收起专注 / 展开回原窗口',function() end},{'Shift+点轨道行   直达效果链；Alt+点 直达 MIX',function() end},{'M              静音选中轨',function() end},{'S              独奏选中轨',function() end},{'↑ / ↓          采样页：逐条试听；列表页：上下选行',function() end},{'1–6            采样页：试听对应候选槽',function() end},{'/              搜索当前页（首页为全局搜索）',function() end},{'Enter          应用 TAP 预览 / 打开选中行',function() end},{'Esc            逐层退出 / 取消',function() end},{'Ctrl+Shift+P   （宿主）原生切换 / 唤回掌机',function() end},{'F9             （宿主）插入标记',function() end},{'Ctrl+Alt+T     （宿主）新轨',function() end}}) end},{'窗口：竖窗 380×640',function() applyWinMode('vertical') end},{'窗口：宽屏 1280×520',function() applyWinMode('wide') end},{'窗口：专注模式',function() applyWinMode('focus') end},{'窗口：恢复 860×500',function() applyWinMode('normal') end}}
      for _,tab in ipairs(tabs) do
        local target=tab[1]
        extra[#extra+1]={tab[2],function() go(target) end}
      end
      menu(extra)
    end)
    return
  end
  for i,v in ipairs(cards) do
    local a=x+((i-1)%count)*cell
    local top=y+floor((i-1)/count)*(height+6)
    local hot=hit(v[1],a,top,cell-4,height,v[2],function() go(v[1]) end)
    box(a,top,cell-4,height,hot and 'hover' or 'panel')
    if hot then box(a,top,cell-4,2,'accent') end
    if height>=68 then
      if v[3] then image('op_'..v[3]..'_'..mode..'_24px',a+3,top+9,cell-10,24)
      else image('page_glyph_'..v[1]..'_'..mode,a+3,top+4,cell-10,min(36,height-34))end
    end
    text(a,top+(height>=68 and height-32 or 0),cell-4,height>=68 and 30 or height,v[2],'ink',15,1)
  end
end

local function choose(id)
  if act(E.select,id) then pin=nil go('home') end
end
menu = function(a)
  g.x,g.y=mx,my
  local list={}
  for i,v in ipairs(a) do list[i]=v[1] end
  local i=g.showmenu(table.concat(list,'|'))
  if a[i] then a[i][2]() end
end
local function userActions()
  local raw=r.GetExtState(ns,'useractions') or ''
  local list={}
  for id,name in raw:gmatch('(%d+)|([^;]+)') do list[#list+1]={id=tonumber(id),name=name} end
  return list
end
local function userActionMenu()
  local list=userActions()
  if #list==0 then notice('还没有自定义动作，去常用页添加') return end
  local m={}
  for _,a in ipairs(list) do m[#m+1]={a.name,function() r.Main_OnCommand(a.id,0) notice('已运行：'..a.name) end} end
  menu(m)
end
local function saveUserActions(list)
  local parts={}
  for _,v in ipairs(list) do parts[#parts+1]=tostring(v.id)..'|'..v.name end
  r.SetExtState(ns,'useractions',table.concat(parts,';'),true)
end
local function globalRows()
  if not query:find('%S') then return {} end
  local rev=r.GetProjectStateChangeCount(0)
  local samples=S.rows(query)
  if cache.p~='all' or cache.rev~=rev or cache.q~=query or cache.samples~=samples then
    local rows={}
    local function include(list,target,kind)
      for i,v in ipairs(list) do
        local title=v.label or v.name
        local ok=X.rank(query,title)>=0
        if ok then rows[#rows+1]={label=kind..'    '..(v.n and (v.n..' · ') or '')..title,target=target,idx=i,refLabel=title} end
      end
    end
    include(E.tracks(),'tracks','轨道')
    include(F.rack(),'rack','工程 FX')
    include(F.library(''),'library','插件库')
    for i,m in ipairs(E.markers()) do
      rows[#rows+1]={label=(m.finish and '区域    ' or '标记    ')..(m.label or ''),target='mark',idx=i,refLabel=m.label or ''}
    end
    rows=X.sortRows(rows,query)
    cache={p='all',rev=rev,q=query,rows=rows,samples=samples,done=0}
  end
  for i=cache.done+1,#samples do
    cache.rows[#cache.rows+1]={label='采样    '..samples[i].label,target='samples',idx=i,refLabel=samples[i].label}
  end
  cache.done=#samples
  return cache.rows
end
local A=load('activity')
labels.recent='最近发声'
labels.over='过载历史'
local function getrows()
  if page=='recent' or page=='over' then return A.rows(page=='over',query) end
  if page=='all' then return globalRows() end
  if page=='samples' then if tagFilter then return S.rowsByTag(tagFilter) elseif query=='' then return S.tree() else return S.rows(query) end end
  if page=='tags' then return S.tagList() end
  if page=='basket' then return S.basket() end
  local rev=r.GetProjectStateChangeCount(0)
  if page~="user" and cache.rev==rev and cache.id==selected and cache.q==query and cache.p==page and now-cache.time<1 then return cache.rows end
  local list={}
  if page=='fx' then
    list=selected and F.chain(selected) or {}
    if lastTouchedFxGuid and lastTouchedParam~=nil then
      local expanded={}
      for _,row in ipairs(list) do
        expanded[#expanded+1]=row
        if row.guid==lastTouchedFxGuid and not row.isContainer then
          for _,pr in ipairs(F.params(row.ref)) do
            if pr.param==lastTouchedParam then
              pr.kind='touchedparam'
              expanded[#expanded+1]=pr
              break
            end
          end
        end
      end
      list=expanded
    end
  elseif page=='params' then
    list=paramsFx and F.params(paramsFx) or {}
    if pinnedParam~=nil and query=='' then
      for i,row in ipairs(list) do
        if row.param==pinnedParam then
          table.remove(list,i)
          row.pinned=true
          table.insert(list,1,row)
          break
        end
      end
    end
    if query~='' then
      local q=query:lower() local kept={}
      for _,row in ipairs(list) do if (row.label or ''):lower():find(q,1,true) then kept[#kept+1]=row end end
      list=kept
    end
  elseif page=='env' then
    list=(selected and E.envelopes(selected)) or {}
    for _,c in ipairs((selected and E.envCandidates(selected)) or {}) do list[#list+1]=c end
  elseif page=='rack' then list=F.rack()
  elseif page=='mix' then list=selected and M.rows(selected) or {}
  elseif page=='map' then
    list={}
    for _,r0 in ipairs(selected and F.tree(selected) or {}) do
      r0.label=string.rep('    ',r0.depth or 0)..(r0.isContainer and ('▣ ') or ('· '))..(r0.name or '')..((not r0.isContainer and r0.enabled==false) and '  (旁通)' or '')
      list[#list+1]=r0
    end
  elseif page=='library' then list=F.library(query)
  elseif page=='routing' then list=selected and E.sends(selected) or {}
  elseif page=='mark' or page=='loop' then list=E.markers()
  elseif page=='user' then
    -- 编排画布、播放线和 MIDI 平滑设置已由工作台统一管理，避免出现旧扩展状态。
    list={{label='工作台设置 · 编排背景、标尺与播放线',fn=function()
      r.SetExtState('AngelWorkspace2','request','Settings',false)
    end},{label='Codex · MCP 权限与设置',fn=_studioHub.menu},
    {label='AI 任务与撤销',fn=_studioHub.pulse.open},
    {label=reduceMotion and '减少动态效果：开（角色只显示静帧）' or '减少动态效果：关',fn=function() reduceMotion=not reduceMotion r.SetExtState(ns,'char_motion',reduceMotion and '0' or '1',true) notice(reduceMotion and '减少动态效果：开' or '减少动态效果：关') end},{label='角色图库：'..portrait:label(portrait.choice)..'（选择动画）',fn=portraitMenu},{label=deckKeys and '键盘占用：开（关掉可避免抢键盘）' or '键盘占用：关（掌机不响应键盘）',fn=function() deckKeys=not deckKeys r.SetExtState(ns,'deck_keys',deckKeys and '1' or '0',true) notice(deckKeys and '掌机键盘：开' or '掌机键盘：关（只用鼠标）') end},{label='撤销 1 步',fn=function() local pass,ok2=pcall(r.Undo_DoUndo2,0) if pass and ok2 and ok2~=0 then cache={} notice('已撤销') else notice('没有可撤销的操作') end end},{label='重做 1 步',fn=function() local pass,ok2=pcall(r.Undo_DoRedo2,0) if pass and ok2 and ok2~=0 then cache={} notice('已重做') else notice('没有可重做的操作') end end},{label='新建轨道',fn=newTrack},{label='媒体资源管理器',cmd=50124},{label='调音台',cmd=40078},{label='原生走带',cmd=40259},{label='动作列表',cmd=40605},{label='撤销上一步',cmd=40029},{label='重做',cmd=40030},{label='设置拍号（如 4/4）',fn=function() input('拍号 (分子/分母)','4/4',function(v) local n,d=v:match('^(%d+)%s*/%s*(%d+)$') if n then if r.CountTempoTimeSigMarkers(0)>0 then act(E.timeSigAtCursor,tonumber(n),tonumber(d)) else act(E.timeSig,tonumber(n),tonumber(d)) end else notice('格式如 4/4') end end) end},{label='设置拍号（菜单：工程 / 光标处插入）',fn=function() menu({{'设置工程拍号',function() input('拍号 (分子/分母)','4/4',function(v) local n,d=v:match('^(%d+)%s*/%s*(%d+)$') if n then act(E.timeSig,tonumber(n),tonumber(d)) else notice('格式如 4/4') end end) end},{'在编辑光标处插入拍号点',function() input('拍号 (分子/分母)','4/4',function(v) local n,d=v:match('^(%d+)%s*/%s*(%d+)$') if n then act(E.timeSigAtCursor,tonumber(n),tonumber(d)) else notice('格式如 4/4') end end) end}}) end},{label='跟拍测速：连续按 T 键',fn=function() notice('在掌机窗口连续按 T 键测速，按 Enter 前完成') end},{label=charShow and '角色：显示（点击隐藏）' or '角色：已隐藏（点击显示）',fn=function() charShow=not charShow r.SetExtState(ns,'char_show',charShow and '1' or '0',true) notice(charShow and '角色：显示' or '角色：已隐藏') end},{label=('首页壁纸强度：'..(({'关','低','中','高'})[math.min(3,math.max(0,wallLevel))+1] or '中')),fn=function() wallLevel=(math.max(0,wallLevel)+1)%4 r.SetExtState(ns,'wall_level',tostring(wallLevel),true) local d=wallPct('day') local n=wallPct('night') notice(wallLevel==0 and '首页壁纸：关（纯色）' or ('首页壁纸强度：'..({'关','低','中','高'})[wallLevel+1]..('（日 %d%% / 夜 %d%%）'):format(d,n))) end},{label=animEnabled and '角色动画：开' or '角色动画：关',fn=function()
      animEnabled=not animEnabled
      r.SetExtState(ns,'char_anim',animEnabled and '1' or '0',true)
      notice(animEnabled and (reduceMotion and '动画已开，请关闭「减少动态效果」后播放' or '角色动画：开') or '角色动画：关')
    end}}
  else
    local raw=E.tracks()
    local items,depth={},0
    for _,v in ipairs(raw) do
      local t=E.resolve(v.id)
      local fd=t and (r.GetMediaTrackInfo_Value(t,'I_FOLDERDEPTH') or 0) or 0
      local compact=t and (r.GetMediaTrackInfo_Value(t,'I_FOLDERCOMPACT') or 0) or 0
      items[#items+1]={v=v,depth=depth,fd=fd,compact=compact}
      if fd>0 then depth=depth+1 elseif fd<0 then depth=max(0,depth+fd) end
    end
    local stack={}
    list={}
    for _,it in ipairs(items) do
      local d=it.depth
      for k=#stack,d+1,-1 do stack[k]=nil end
      local hidden=false
      for k=1,#stack do if stack[k] then hidden=true end end
      if not hidden then
        it.v.depth=d
        list[#list+1]=it.v
      end
      if it.fd>0 then stack[d+1]=(it.compact~=0) end
    end
  end
  local out={}
  for i,row in ipairs(list or {}) do
    row.row=i
    local ok=not (page=='fav' and not stars[row.id] and not S.slots.favorites[row.id] or page=='loop' and not row.finish or (page=='side' or page=='send') and row.id==selected)
    local label=(row.label or row.name or ''):lower()
    for word in query:lower():gmatch('%S+') do if not label:find(word,1,true) then ok=false end end
    if ok then out[#out+1]=row end
  end
  cache={rev=rev,id=selected,p=page,q=query,time=now,rows=out}
  return out
end
local function workspace()
  local id=selected
  local tr=E.resolve(id)
  local target=tr and select(2,r.GetTrackName(tr,'')) or '未选轨'
  local actions={}
  local function add(label,fn) actions[#actions+1]={label,fn} end
  if page=='recent' or page=='over' then
    add('窗口 '..(A.span==0 and '关' or A.span..'s'),function() menu({{'关闭并清空',function() A.set(0) end},{'5 秒',function() A.set(5) end},{'15 秒',function() A.set(15) end},{'30 秒',function() A.set(30) end}}) end)
    add(page=='recent' and '过载' or '最近',function() go(page=='recent' and 'over' or 'recent') end)
    add('模式 '..({recent='RECENT',hold='HOLD',hot='HOT'})[A.mode],function() A.mode=A.mode=='recent' and 'hold' or A.mode=='hold' and 'hot' or 'recent' cache={} notice('监看模式：'..A.mode) end)
    add('清空',function() A.clear() end)
  elseif page=='fx' then
    add('快照',function() if not selected then notice('请先选择轨道') return end local pass,ok2,n=pcall(F.saveSnapshot,selected) if pass and ok2 then notice(('已保存链快照（%s 项）'):format(tostring(n))) elseif pass then notice(n) else notice(ok2) end end)
    add('恢复',function() if not selected then notice('请先选择轨道') return end local pass,ok2,n=pcall(F.restoreSnapshot,selected) if pass and ok2 then cache={} notice(('已恢复链快照（%s 项）'):format(tostring(n))) elseif pass then notice(n) else notice(ok2) end end)
    add('新建容器',function() if not selected then notice('请先选择轨道') return end if act(F.addContainer,selected) then cache={} notice('已在链尾新建 FX 容器') end end)
    add('插件库',function() go('library') end)
    add('复制链',function()
      if not selected then notice('请先选源轨') return end
      local sid=selected local m={}
      for _,v in ipairs(E.tracks()) do if v.id~=sid then m[#m+1]={('%02d %s'):format(v.n,v.name),function() act(F.copyChain,sid,v.id) end} end end
      if #m==0 then notice('没有其他轨道') else menu(m) end
    end)
    add('存预设',function() input('预设名称','',function(v) if v~='' then act(F.savePreset,v,selected) end end) end)
    add('导出',function() if not selected then notice('请先选择轨道') return end input('导出路径 (.RfxChain)','',function(v) local ok,why=F.exportChain(selected,v) notice(ok and ('已导出整链：'..tostring(why)) or why) end) end)
    add('导入',function() if not selected then notice('请先选择轨道') return end input('导入路径 (.RfxChain)','',function(v) if act(F.importChain,selected,v) then cache={} notice('整链已导入（一次撤销可恢复）') end end) end)
    add('预设',function()
      local names=F.presets() local m={}
      for _,n in ipairs(names) do m[#m+1]={n,function() act(F.applyPreset,n,selected) end} end
      if #m==0 then notice('还没有保存的效果链预设') else menu(m) end
    end)
  elseif page=='params' then
    add('切换效果器…',function()
      if not selected then notice('请先选择轨道') return end
      local chain=F.chain(selected) local m={}
      for _,fx in ipairs(chain) do m[#m+1]={fx.label or 'FX',function() paramsFx=fx.ref paramsFxLabel=fx.label paramsFxGuid=fx.guid pinnedParam=(lastTouchedFxGuid==fx.guid) and lastTouchedParam or nil pinnedVal=nil cache={} offset=0 end} end
      if #m==0 then notice('该轨道没有效果器') else menu(m) end
    end)
  elseif page=='map' then
    add('返回效果链',function() go('fx') end)
    add('并联',function() local pass,ok,n=pcall(M.newRack,selected) if pass and ok then cache={} notice('已新建并联组') elseif pass then notice(n) else notice(ok) end end)
    add('串联',function() local pass,ok,n=pcall(M.addSerialChain,selected) if pass and ok then cache={} notice('已新建串联容器') elseif pass then notice(n) else notice(ok) end end)
  elseif page=='mix' then
    local function sel() if not selected then notice('请先选择轨道') end return selected end
    add('MAP',function() go('map') end)
    add('试听',function()
      local m={}
      for _,b in ipairs(M.branches(selected)) do m[#m+1]={b.label,function() listenArm={track=selected,addr=b.addr,label=b.label} notice('已选 '..b.label..'：在窗口内按住鼠标试听，松开恢复，Esc 取消') end} end
      if #m==0 then notice('没有并联分支') else menu(m) end
    end)
    add('＋ 新建宏',function() local pass,ok2,n=pcall(M.addMacro,selected) if pass and ok2 then cache={} offset=0 notice(('已新建 Macro %d'):format(n)) elseif pass then notice(n) else notice(ok2) end end)
    add('－ 删除宏…',function() local m={} for _,x in ipairs(M.macroNames(selected)) do m[#m+1]={('%d · %s（%d 目标）'):format(x.index,x.name,x.targets),function() local pass,ok2,n=pcall(M.delMacro,selected,x.index) if pass and ok2 then cache={} notice(('已删除，剩 %d 个宏'):format(n)) elseif pass then notice(n) else notice(ok2) end end} end menu(m) end)
    add('并联',function() local pass,ok,n=pcall(M.newRack,selected) if pass and ok then cache={} notice('已新建并联组（2 分支；第 2 支先静音，用「分支电平」开启）') elseif pass then notice(n) else notice(ok) end end)
    add('结构模板…',function() local m={} for _,tp in ipairs(M.templates) do m[#m+1]={tp.name,function() local pass,ok,n=pcall(M.template,selected,tp.kind) if pass and ok then cache={} notice('已建立：'..tp.name) elseif pass then notice(n) else notice(ok) end end} end menu(m) end)
    add('＋ 干声支路',function() local pass,ok,n=pcall(M.addDry,selected) if pass and ok then cache={} notice('已加干声支路') elseif pass then notice(n) else notice(ok) end end)
    add('串联',function() local pass,ok,n=pcall(M.addSerialChain,selected) if pass and ok then cache={} notice('已新建串联容器（Wet 0，先放插件再调电平）') elseif pass then notice(n) else notice(ok) end end)
    add('输出级…',function()
      local total,on=M.outputsEnabled(selected)
      menu({{'补齐输出级（每支一个）',function() local pass,ok,n=pcall(M.enableMixPlus,selected) if pass and ok then cache={} notice(('补齐完成：新增 %d，共 %d 条分支'):format(n.added,n.branches)) elseif pass then notice(n) else notice(ok) end end},
        {'旁通全部输出级（保留参数）',function() local pass,ok,n=pcall(M.setOutputsEnabled,selected,false) if pass and ok then cache={} notice(('已旁通 %d 个输出级'):format(n)) elseif pass then notice(n) else notice(ok) end end},
        {'恢复全部输出级',function() local pass,ok,n=pcall(M.setOutputsEnabled,selected,true) if pass and ok then cache={} notice(('已恢复 %d 个输出级'):format(n)) elseif pass then notice(n) else notice(ok) end end},
        {('当前状态：%d 个输出级，%d 个启用'):format(total,on),function() end}})
    end)
    add('当前机架…',function()
      local racks=M.racks(selected)
      if #racks==0 then notice('没有容器机架') return end
      local m={}
      for _,rk in ipairs(racks) do m[#m+1]={(rk.label or '机架')..(' #%d'):format(rk.pos),function() M.selectRack(selected,rk.guid) cache={} notice('当前机架：'..tostring(rk.label)) end} end
      menu(m)
    end)
    add('分支电平…',function()
      local bs=M.branches(selected)
      if #bs==0 then notice('没有并联分支') return end
      local m={}
      for _,b in ipairs(bs) do
        m[#m+1]={('%s   %d%%'):format(b.label,math.floor(b.level*100+.5)),function()
          menu({{'0%',function() if act(M.setLevel,selected,b.addr,0) then cache={} end end},{'25%',function() if act(M.setLevel,selected,b.addr,0.25) then cache={} end end},{'50%',function() if act(M.setLevel,selected,b.addr,0.5) then cache={} end end},{'71%（−3 dB）',function() if act(M.setLevel,selected,b.addr,0.71) then cache={} end end},{'100%',function() if act(M.setLevel,selected,b.addr,1) then cache={} end end}})
        end}
      end
      menu(m)
    end)
    add('静/独',function()
      local bs=M.branches(selected)
      if #bs==0 then notice('没有并联分支') return end
      local m={{'取消独奏（全部分支开）',function() if act(M.unsolo,selected) then cache={} end end}}
      for _,b in ipairs(bs) do
        m[#m+1]={'独奏 '..b.label,function() if act(M.solo,selected,b.addr) then cache={} end end}
        m[#m+1]={b.mute>0.5 and ('取消静音 '..b.label) or ('静音 '..b.label),function() if act(M.mute,selected,b.addr,b.mute<=0.5) then cache={} end end}
      end
      menu(m)
    end)
  elseif page=='routing' then
    add('占用',function() local lines=X.channelMap(selected) if lines then r.MB(table.concat(lines,'\n'),'安格尔 · 通道占用',0) else notice('请先选择轨道') end end)
    add('发送',function() go('send') end) add('侧链',function() go('side') end) add('FX 返回',function() input('返回轨名称','FX 返回',function(v) local g=act(E.createReturn,selected,v~='' and v or 'FX 返回') if g then cache={} end end) end)
  elseif page=='samples' or page=='basket' then
    add('原位比较 A/B',function()
      if not selSample then return notice('请先点选一个采样') end
      S.stop()
      if act(C.start,selSample,id,S) then notice('原轨试听 B · 点其他采样换 B · Esc 取消') end
    end)
    add('停止',function() S.stop() end)
    add('手柄',function()
      local row=lastRows and cursorRow and lastRows[cursorRow] or lastRows and lastRows[offset+1]
      if not row or not row.path then notice('先点选一个采样') return end
      local hd=S.handles(row.path)
      menu({
        {('插入起点 %.0f%%'):format(hd.start*100),function() input('起点百分比 0-95',tostring(math.floor(hd.start*100)),function(v) hd.start=(tonumber(v) or 0)/100 S.setHandles(row.path,hd) notice('手柄已记住（按文件）') end) end},
        {('终点 %.0f%%'):format(hd.finish*100),function() input('终点百分比 1-100',tostring(math.floor(hd.finish*100)),function(v) hd.finish=(tonumber(v) or 100)/100 S.setHandles(row.path,hd) notice('手柄已记住（按文件）') end) end},
        {('增益 %+.1f dB'):format(hd.gainDb),function() input('增益 dB (-24 到 +12)',tostring(hd.gainDb),function(v) hd.gainDb=tonumber(v) or 0 S.setHandles(row.path,hd) notice('手柄已记住（按文件）') end) end},
        {'重置手柄',function() S.setHandles(row.path,{start=0,finish=1,gainDb=0}) notice('手柄已重置') end},
      })
    end)
    add('离线候选',function()
      input('素材目录（候选来源，可留空只用已索引库）','',function(v)
        local list=S.relinkCandidates(v)
        if #list==0 then notice('工程里没有离线素材') return end
        local m={}
        for _,o in ipairs(list) do
          m[#m+1]={('%s · %d 个候选'):format(o.name,#o.candidates),function()
            if #o.candidates==0 then notice('没有候选：'..o.name) return end
            local cm={}
            for _,c in ipairs(o.candidates) do cm[#cm+1]={c,function() local ok,why=S.relinkOne(o,c) notice(ok and '已重定位：'..o.name or why) cache={} end} end
            menu(cm)
          end}
        end
        menu(m)
      end)
    end)
    add('加目录',function() input('目录完整路径','',function(v) local ok,why=S.addRootIncremental(v) notice(ok and why or why) end) end)
    add('索引',function() local st=S.indexStats() notice(('索引：%d 目录 · %d 文件 · %s'):format(st.roots,st.files,st.finished and '已完成' or '扫描中')) end)
    add('离线',function()
      input('素材目录（在原库或此目录内按文件名唯一匹配）', '',function(v)
        local pass,ok,res=pcall(S.relink,v)
        if pass and ok then notice(res and res.msg or '重定位完成') cache={} elseif pass then notice(res or '重定位失败') else notice(ok) end
      end)
    end)
    add(S.collectMedia and 'Media 开' or 'Media 关',function() local v=S.setCollect(not S.collectMedia) cache={} notice(v and '插入前会复制到工程 Media（先确认，同名不覆盖）' or '收录到 Media：关（直接引用原文件）') end)
    add('标签',function() go('tags') end)
    if tagFilter then add('清筛选',function() tagFilter=nil cache={} notice('已清除标签筛选') end) end
    if page=='samples' then add('库管理',function() act(S.library) end) add(S.sync and '同步 开' or '同步 关',function() S.setSync(not S.sync) cache={} notice(S.sync and '同步试听：开（按工程 BPM 变速保调，需采样文件名含 BPM）' or '同步试听：关（原速）') end) add('速率 '..S.rate..'×',function() S.setRate(S.rate==1 and 0.5 or S.rate==0.5 and 2 or 1) notice('试听速率 '..S.rate..'×（保调）') end) add('候选',function() go('basket') end) end
  elseif page=='tags' then
    add('新建标签',function() input('标签名','',function(v) if v:find('%S') then local ok,why=S.addTag(v,randomColor()) cache={} notice(ok and ('已建标签：'..v..'（点标签行给选中采样打标）') or why) end end) end)
    add('返回采样',function() go('samples') end)
  elseif page=='user' then
    add('添加动作',function()
      input('动作编号 (Actions 窗口的数字 ID)','',function(v)
        local id=tonumber(v)
        if not id then notice('请输入数字编号') return end
        input('显示名称','动作 '..id,function(name)
          if name=='' then name='动作 '..id end
          local list=userActions()
          list[#list+1]={id=id,name=name:gsub('[|;]','')}
          saveUserActions(list) cache={}
        end)
      end)
    end)
    add('删除动作',function()
      local list=userActions()
      if #list==0 then notice('没有自定义动作') return end
      local m={}
      for i,v in ipairs(list) do m[#m+1]={v.name,function() table.remove(list,i) saveUserActions(list) cache={} end} end
      menu(m)
    end)
  elseif page=='fav' then
    add('存槽',function()
      if not selected then notice('请先选择轨道') return end
      local m={}
      for i=1,5 do m[#m+1]={'收藏槽 '..i,function() if E.resolve(selected) and act(S.slots.pin,project,i,selected) then notice('已存入收藏槽 '..i) end end} end
      menu(m)
    end)
    add('跳槽',function()
      local m={}
      for i=1,5 do
        local id=S.slots.slot(i)
        if id~='' then
          local t=E.resolve(id)
          m[#m+1]={('槽 %d · %s'):format(i,t and select(2,r.GetTrackName(t,'')) or '失效'),function() if t then if act(E.select,id) then cache={} end else notice('收藏槽 '..i..' 的轨道已不存在') end end}
        else m[#m+1]={'槽 '..i..' · 空',function() notice('收藏槽 '..i..' 为空') end} end
      end
      menu(m)
    end)
  elseif page=='loop' then
    for _,nb in ipairs({1,2,4,8,16}) do
      add(nb..' 小节循环',function() local pass,ok,why=pcall(E.loopBars,nb) if pass and ok then notice(why) cache={} elseif pass then notice(why) end end)
    end
    add('SEL',function()
      local s0,e0=math.huge,-math.huge
      for i=0,r.CountSelectedMediaItems(0)-1 do
        local it=r.GetSelectedMediaItem(0,i)
        local p0=r.GetMediaItemInfo_Value(it,'D_POSITION')
        local ln=r.GetMediaItemInfo_Value(it,'D_LENGTH')
        if p0<s0 then s0=p0 end
        if p0+ln>e0 then e0=p0+ln end
      end
      if s0==math.huge then notice('没有选中片段') return end
      local ta,tb=r.GetSet_LoopTimeRange2(0,false,false,0,0,false)
      local la,lb=r.GetSet_LoopTimeRange2(0,false,true,0,0,false)
      local linked=math.abs(ta-la)<1e-6 and math.abs(tb-lb)<1e-6
      r.GetSet_LoopTimeRange2(0,true,false,s0,e0,false)
      if linked then r.GetSet_LoopTimeRange2(0,true,true,s0,e0,false) end
      notice(('已取选区 %.3f–%.3f 秒'):format(s0,e0))
    end)
    add('清时选',function() r.GetSet_LoopTimeRange2(0,true,false,0,0,false) notice('已清除时间选区') end)
    add('清循环并关闭',function() r.GetSet_LoopTimeRange2(0,true,true,0,0,false) r.GetSetRepeat(0) notice('已清除循环并关闭循环播放') end)
    add('上一段',function() act(E.regionStep,-1) end) add('下一段',function() act(E.regionStep,1) end)
    add('速度',function()
      local m={
        {'BPM +1',function() local ok,why=X.bpmStep(1,false) notice(ok and ('BPM '..ok) or why) end},
        {'BPM −1',function() local ok,why=X.bpmStep(-1,false) notice(ok and ('BPM '..ok) or why) end},
        {'BPM +0.01',function() local ok,why=X.bpmStep(0.01,false) notice(ok and ('BPM '..ok) or why) end},
        {'BPM −0.01',function() local ok,why=X.bpmStep(-0.01,false) notice(ok and ('BPM '..ok) or why) end},
        {'下一拍号点',function() local ok,why=X.timeSigStep(1) notice(why) end},
        {'上一拍号点',function() local ok,why=X.timeSigStep(-1) notice(why) end},
      }
      for _,ts in ipairs(X.timeSigs) do m[#m+1]={('拍号 %d/%d（光标处）'):format(ts[1],ts[2]),function() act(E.timeSigAtCursor,ts[1],ts[2]) end} end
      menu(m)
    end)
    add('添加区域',function() input('区域名称','',function(v) act(E.addRegion,v) end) end)
    if E.hasSavedLoop() then add('恢复循环',function() act(E.restoreLoop) end) end
  elseif page=='mark' then
    add('添加标记',function() input('标记名称','',function(v) act(E.addMarker,v) end) end)
    add('添加区域',function() input('区域名称','',function(v) act(E.addRegion,v) end) end)
  elseif page=='env' then
    add('参数包络…',function()
      if not selected then notice('请先选择轨道') return end
      local chain=F.chain(selected)
      if #chain==0 then notice('该轨道没有效果器') return end
      local m={}
      for _,fx in ipairs(chain) do
        m[#m+1]={fx.label or 'FX',function()
          local pm={}
          for _,p in ipairs(F.params(fx.ref)) do
            pm[#pm+1]={p.label..(p.modified and '   ◆' or ''),function() if act(F.showParamEnvelope,p.ref) then cache={} notice('已创建/显示包络：'..p.label) end end}
          end
          menu(pm)
        end}
      end
      menu(m)
    end)
    add('音量包络',function() if act(E.showEnv,selected,'vol') then cache={} end end)
    add('声像包络',function() if act(E.showEnv,selected,'pan') then cache={} end end)
  elseif page=='tracks' then add('全不独奏',function() if act(E.unsoloAll) then cache={} end end) add('全不静音',function() if act(E.unmuteAll) then cache={} end end) add('最近发声',function() go('recent') end) add('新轨道',newTrack) add('音量包络',function() act(E.showEnv,selected,'vol') end) add('声像包络',function() act(E.showEnv,selected,'pan') end) end
  local samplePage=page=='samples' or page=='basket'
  local comparing=C.active() and samplePage
  if comparing then actions={} end
  local right=w-10
  if (w<640 or w-98*#actions<210) and #actions>0 then
    -- 原位比较与采样选区紧密相关，常规宽度不必钻进「更多」。极窄时仍保留完整菜单。
    if samplePage and w>=395 then
      local compare=table.remove(actions,1)
      right=right-96
      button('compare',right,58,92,38,'原位比较',compare[2],false,'停播后点选目标片段与样本 · 比较 A/B')
    end
    right=right-90
    button('options',right,58,86,38,'更多',function() menu(actions) end)
  else for i,a in ipairs(actions) do right=right-98 button('opt'..i,right,58,94,38,a[1],a[2]) end end
  if page~='vu' then
    if comparing then
      local cs=C.status()
      box(10,58,w-20,38,'header')
      -- 窄停靠位先收起标题和较长措辞，控件保持与同排搜索框相同的原生字号。
      local bw=math.min(92,math.floor((w-24)/4))
      local info=w-28-bw*4
      if info>96 then
        local db=cs.match and cs.db and (' · %+.1f dB'):format(cs.db) or ''
        text(16,58,info,38,'原轨 '..cs.side..db..' · '..cs.name,'ink',15)
      end
      local bx=w-10
      local function cb(label,fn,on,tip)
        bx=bx-bw
        button('cmp:'..label,bx,60,bw-4,34,label,fn,on,tip)
      end
      cb('取消',function() act(C.cancel) end,false,'停止预听，不修改片段')
      cb('采用 B',function() if act(C.apply) then notice('B 已加入原位置，原 take 仍保留') end end,false,'将 B 添为新 take，片长不变')
      cb(not cs.db and '无峰值' or cs.match and '匹配 开' or '匹配 关',cs.db and function() act(C.setMatch,not cs.match) end,cs.match,'按峰值包络估算 B 的衰减，仅影响试听')
      cb(cs.side=='A' and 'A → B' or 'B → A',function() act(C.toggle) end,true,'比较原声与候选 · '..cs.name)
      right=10
    else
    local qwidth=min(220,max(90,(right-16)*.5))
    button('search',10,58,qwidth,38,query=='' and '搜索列表' or query,find,false,'搜索当前列表')
    if query~='' then button('clear',14+qwidth,58,38,38,'×',function() query='' offset=0 end) qwidth=qwidth+42 end
    text(22+qwidth,58,right-28-qwidth,38,(pin and '锁定 · ' or '目标 · ')..target,'sub',14)
    end
  end
  if page=='vu' then
    local modes={{'meter','电平'},{'wave','示波器'},{'fft','频谱'},{'vec','立体声'}}
    -- 按客户区分配宽度，DPI 已由 text 处理，不对物理坐标重复缩放。
    local narrow=w<590
    local refreshW=min(110,floor((w-32)*.18))
    local signalW=min(132,floor((w-32)*.215))
    local cell=min(92,floor((w-40-refreshW-signalW)/4))
    for i,m in ipairs(modes) do
      local label=narrow and ({"电平","波形","频谱","向量"})[i] or m[2]
      button('scope:'..m[1],16+(i-1)*cell,58,cell-4,36,label,function() scopeMode=m[1] scopeData=nil scopeTime=0 end,scopeMode==m[1])
    end
    button('scope:src',16+4*cell,58,signalW,36,scopeSource=='out' and (narrow and '输出' or '信号：输出 1/2') or (narrow and '前级' or '信号：FX 前'),function()
      scopeSource=scopeSource=='out' and 'pre' or 'out'
      r.SetExtState(ns,'scope_src',scopeSource,true)
      scopeData=nil scopeTime=0
    end,false,'示波器信号源：选中轨 FX 前 / 输出 1/2')
    button('scope:hz',w-16-refreshW,58,refreshW,36,((narrow and '' or '刷新 ')..scopeHz..' Hz'),function()
      menu({
        {'5 Hz',function() scopeHz=5 r.SetExtState(ns,'scope_hz','5',true) end},
        {'10 Hz',function() scopeHz=10 r.SetExtState(ns,'scope_hz','10',true) end},
        {'20 Hz',function() scopeHz=20 r.SetExtState(ns,'scope_hz','20',true) end},
        {'30 Hz',function() scopeHz=30 r.SetExtState(ns,'scope_hz','30',true) end},
        {'60 Hz',function() scopeHz=60 r.SetExtState(ns,'scope_hz','60',true) end},
        {'120 Hz',function() scopeHz=120 r.SetExtState(ns,'scope_hz','120',true) end},
        {'自定义…',function() input('刷新频率 Hz (1–240)',tostring(scopeHz),function(v) local n=tonumber(v) if n then scopeHz=max(1,min(240,math.floor(n))) r.SetExtState(ns,'scope_hz',tostring(scopeHz),true) end end) end},
      })
    end,false,'示波器刷新频率：预设 5–120 Hz 或自定义')
    local top=102
    local bottom=h-36
    if scopeMode=='meter' then
      for i=1,2 do
        local t=i==1 and master or tr
        local bh=floor((bottom-top)/2)
        local y=top+(i-1)*bh
        text(16,y,w-32,30,i==1 and '主输出   ·   峰值' or target,'ink',16)
        if t then
          meter(t,16,y+36,w-32,max(12,bh-76))
          local function peak(ch) local v=r.Track_GetPeakInfo(t,ch) return v>0 and ('%.1f dB'):format(20*math.log(v,10)) or '−∞' end
          text(16,y+bh-32,w-32,26,'L   '..peak(0)..'       R   '..peak(1),'sub',16,0,true)
        end
      end
    else
      if scopeId~=selected then scopeData=nil scopeTime=0 scopeId=selected end
      if scopeMode~='meter' and now-scopeTime>1/scopeHz then
        scopeTime=now
        local L,Rr
        if scopeSource=='out' then L,Rr=Q.output()
        elseif selected then L,Rr=Q.fetch(selected,1024) end
        if scopeSource~='out' or (scopeData and now-scopeData.time>0.25) then scopeData=nil end
        if L then
          scopeData={L=L,R=Rr,time=now,sr=Q.SR}
          if scopeMode=='fft' then scopeData.mags={Q.fft(L,L,#L),Q.fft(Rr,Rr,#Rr)} end
          if scopeMode=='vec' then scopeData.corr=Q.corr(L,Rr) end
        end
      end
      Q.draw(scopeData,scopeMode,scopeSource,w,top,bottom,box,text,tone,mode=='night')
    end
    return
  end
  local rows=getrows() or {}
  local waveHeight=samplePage and h>=274 and 82 or 0
  if samplePage then S.browser.retry() end
  if waveHeight>0 then
    local B=S.browser
    box(10,106,w-21,76,'panel')
    text(18,106,w-36,26,(B.title or '点文件名查看波形   ·   搜索 bpm:120-140 key:F#m bars:2')..(S.syncNote and ('   ·   '..S.syncNote) or ''),'sub',14)
    if not comparing then hit('wave',18,108,w-36,74,'波形：左键设起点 · 右键从此处播放',function() S.offsetFrac=max(0,min(0.95,(mx-18)/(w-36))) notice(('试听起点 %.0f%%'):format(S.offsetFrac*100)) end) end
    if B.peaks then
      tone('accent_d')
      for i,v in ipairs(B.peaks) do
        local x=18+(i-1)*(w-36)/#B.peaks
        local d=math.min(14,v*14)
        g.line(x,148-d,x,148+d)
      end
      if not comparing and S.offsetFrac and S.offsetFrac>0 then box(18+floor(S.offsetFrac*(w-36))-1,110,3,72,'gold') end
      local cur=lastRows and cursorRow and lastRows[cursorRow]
      if comparing then
        text(18,164,w-36,18,'空格切换 A/B · 点其他样本换 B · Esc 退出','accent_text',14)
      elseif cur and cur.path then
        local hd=S.handles(cur.path)
        box(18+floor(hd.start*(w-36))-1,110,3,72,'accent')
        box(18+floor(hd.finish*(w-36))-2,110,3,72,'accent')
        text(18,164,w-36,18,('三点手柄 起 %.0f%% · 终 %.0f%% · 增益 %+.1f dB（采样页动作里调整，按文件记住）'):format(hd.start*100,hd.finish*100,hd.gainDb),'sub',12)
      end
    end
  end
  local activityPage=page=='recent' or page=='over'
  if activityPage and #rows==0 then
    text(10,110,w-20,60,A.span==0 and '点「窗口 关」选择记录时长' or '当前窗口没有匹配的记录','sub',15,1)
    last=A.status() return
  end
  local visible=max(0,floor((h-waveHeight-144)/48))
  offset=max(0,min(offset,#rows-visible))
  if #rows==0 then
    local needsTrack=not tr and (page=='fx' or page=='routing' or page=='side' or page=='send')
    text(10,110+waveHeight,w-20,max(38,h-220-waveHeight),needsTrack and '请选择目标轨道' or page=='basket' and '候选为空\n左键选择 · 右键试听 · 中键插入到选中轨 · 左键拖到轨道插入\nShift+左键 加入/移出候选 · 数字键 1-6 试听候选 · 上下方向键移动并试听' or page=='tags' and '还没有标签，点上方「新建标签」\n建好后左键点标签行，给当前选中的采样打标/取消' or query~='' and '未找到匹配项' or page=='samples' and (tagFilter and ('标签「'..tagFilter..'」下还没有采样') or S.status()) or page=='env' and '该轨道还没有可创建包络的参数：先在 FX 页添加效果器，再用上方「参数包络…」' or '暂无内容','sub',16,1)
    if needsTrack and h>=240 then button('emptyChoose',max(10,(w-220)/2),h-94,min(220,w-20),42,'打开轨道列表',function() go('tracks') end) end
  end
  if #rows>visible and visible>0 then box(w-7,108+waveHeight+visible*48*offset/#rows,3,visible*visible*48/#rows,'accent') end
  for i=offset+1,min(#rows,offset+visible) do
    local row=rows[i]
    local y=108+waveHeight+(i-1-offset)*48
    local key=page..':'..i..':'..(row.id or row.path or row.label or '')
    local edge=w-14
    local label=row.label or row.name or ''
    local click
    local rowActions={}
    box(10,y,w-21,44,row.id and row.id==id and 'selected' or mx>=10 and mx<w-11 and my>=y and my<y+44 and 'hover' or 'panel')
    if cursorRow==i then box(10,y,w-21,3,'accent') end
    if row.id and row.id==id then box(10,y,3,44,'accent') end
    if row.swatch and row.swatch>=0x1000000 and page=='tracks' then boxRGB(10,y,8,44,row.swatch % 0x1000000) end
    local function control(s,fn,on,width,tip)
      if w<560 then if fn then rowActions[#rowActions+1]={s,fn} end return end
      local size=max(44,floor((width or 60)*1.2))
      edge=edge-size
      button(key..s,edge,y+4,size-4,36,s,fn,on,tip)
    end
    if focus and focus.idx==i and focus.refLabel==label and query==focus.term then box(10,y,4,44,'gold') end
    if activityPage then
      label=('%02d · %s    L %s  R %s dB'):format(row.n,row.name,row.left,row.right)
      click=function() if act(E.select,row.id) then pin=nil end end
      control(timecode(row.pos),function()
        if not E.resolve(row.id) then notice('轨道已失效') return end
        r.SetEditCurPos(row.pos,true,false)
      end,false,118,'定位到观测时间')
    elseif page=='all' then
      click=function()
        local term=query
        go(row.target)
        query=row.target=='samples' and term or ''
        focus={idx=row.idx,refLabel=row.refLabel,term=query}
        offset=row.idx-1
      end
      control('定位',click)
    elseif page=='tracks' or page=='fav' then
      label=('%02d   %s%s'):format(row.n,row.depth and row.depth>0 and string.rep('· ',row.depth) or '',row.name)
      if row.automode and row.automode>0 then label=label..'   ['..(AUTO_NAMES[row.automode] or ('模式'..row.automode))..']' end
      click=function()
        local cap=pressCap or g.mouse_cap or 0
        if cap&8~=0 then if act(E.select,row.id) then pin=nil go('fx') end
        elseif cap&16~=0 then if act(E.select,row.id) then pin=nil go('mix') end
        else choose(row.id) end
      end
      -- 快速星标仅在会话中有效，项目收藏槽由 MCP 和掌机共享，点击已固定项只清除选定槽位。
      local pinned=S.slots.favorites[row.id]
      control((pinned or stars[row.id]) and '★' or '☆',function()
        if pinned then
          local options={}
          for n=1,5 do
            if S.slots.slot(n)==row.id then
              options[#options+1]={'移出收藏槽 '..n,function()
                if S.slots.slot(n)==row.id and act(S.slots.pin,project,n,'') then stars[row.id]=nil end
              end}
            end
          end
          if #options>0 then menu(options) end
        else stars[row.id]=not stars[row.id];cache={} end
      end,pinned or stars[row.id],36,pinned and '管理工程收藏槽' or '临时收藏轨道')
      control('FX',function() if act(E.select,row.id) then pin=nil go('fx') end end,false,40)
      control('改名',function() input('轨名',row.name,function(v) if v~='' then act(E.set,row.id,'name',v) end end) end)
      control('MIX',function() if act(E.select,row.id) then pin=nil go('mix') end end,false,44,'本轨的并联组 / MIX+ / 宏')
      control('自动',function()
        local m={}
        for i=0,5 do m[#m+1]={AUTO_NAMES[i] or ('模式'..i),function() act(E.set,row.id,'automode',i) end} end
        menu(m)
      end,row.automode and row.automode>0,48,'轨道自动化模式')
      control(row.muted and '已静' or '静音',function() act(E.set,row.id,'mute',not row.muted) end,row.muted,48,'静音 / 取消静音')
      control(row.solo and '独奏' or '独',function() act(E.set,row.id,'solo',not row.solo) end,row.solo,40,'独奏 / 取消独奏')
      control('高',function()
        menu({{'自动',function() act(E.set,row.id,'height',0) end},{'小 40',function() act(E.set,row.id,'height',40) end},
          {'中 64',function() act(E.set,row.id,'height',64) end},{'大 96',function() act(E.set,row.id,'height',96) end},
          {'超高 140',function() act(E.set,row.id,'height',140) end}})
      end,(row.height or 0)>0,36,'轨道高度')
      control('颜色',function()
        local cur=(row.swatch and row.swatch>=0x1000000) and rgbHex(row.swatch) or ''
        menu({
          {'自定义颜色…',function() input('颜色 #RRGGBB 或 R,G,B（留空＝清除）',cur,function(v)
            if v:find('%S')==nil then act(E.set,row.id,'color',0) return end
            local rgb=parseColor(v)
            if rgb then act(E.set,row.id,'color',rgb) else notice('格式：#C81E3A 或 200,30,58') end
          end) end},
          {'随机颜色',function() act(E.set,row.id,'color',randomColor()) end},
          {'色卡…',function()
            local pal=paletteColors()
            local pm={}
            for _,c in ipairs(pal) do pm[#pm+1]={('%s   %s'):format(c.name,c.hex),function() act(E.set,row.id,'color',c.rgb) end} end
            pm[#pm+1]={'编辑色卡文件…',openPalette}
            menu(pm)
          end},
        })
      end,(row.swatch and row.swatch>=0x1000000) and true or false,48,'轨道颜色')
      if E.isFolder(row.id) then
        local collapsed=E.folderCompact(row.id)~=0
        control(collapsed and '展开' or '收起',function() act(E.folderToggle,row.id) cache={} end,collapsed,58,'折叠/展开文件夹轨')
      end
    elseif (page=='fx' or page=='rack') and row.kind~='touchedparam' and row.kind~='paramdetail' then
      if row.depth and row.depth>0 then label=string.rep('   ',row.depth)..'· '..label end
      if row.isContainer then label='▣ '..label end
      if row.parallel and row.parallel~=0 then label='∥ '..label end
      click=function() act(F.open,row.ref) end
      control(row.offline and '离线' or row.enabled and '启用' or '旁通',not row.offline and function() act(F.bypass,row.ref) end or nil,row.enabled)
      if page=='fx' then
        control('↓',function() act(F.move,row.ref,1) end,false,34,'下移')
        control('↑',function() act(F.move,row.ref,-1) end,false,34,'上移')
        control('删除',function() act(F.delete,row.ref) end,false,48,'删除效果器')
        control('参数',function() paramsFx=row.ref paramsFxLabel=row.label paramsFxGuid=row.guid go('params') end,false,48,'查看/调整参数与包络')
        control('改名',function() input('效果器名称（留空恢复原名）',row.name or '',function(v) if act(F.rename,row.ref,v) then cache={} notice('已重命名') end end) end,false,48,'重命名（写入 renamed_name）')
        control('容器',function()
          if row.isContainer then
            menu({{'把选中轨道链尾 FX 移入本容器',function()
              local chain=F.chain(selected) local m={}
              for _,fx in ipairs(chain) do if not fx.isContainer and fx.ref~=row.ref and (fx.depth or 0)==0 then
                m[#m+1]={fx.label,function() if act(F.moveIntoContainer,fx.ref,row.ref,false) then cache={} notice('已移入容器') end end} end end
              if #m==0 then notice('没有可移入的顶层效果器') else menu(m) end
            end}})
          else
            local m={}
            for _,fx in ipairs(F.chain(selected)) do if fx.isContainer and fx.ref~=row.ref then
              m[#m+1]={'移入 ▣ '..fx.label,function() if act(F.moveIntoContainer,row.ref,fx.ref,false) then cache={} notice('已移入容器') end end}
              m[#m+1]={'复制到 ▣ '..fx.label,function() if act(F.moveIntoContainer,row.ref,fx.ref,true) then cache={} notice('已复制到容器') end end}
            end end
            if #m==0 then notice('该轨道还没有容器：先用顶部「新建容器」') else menu(m) end
          end
        end,false,48,'移入/复制到容器')
        if row.parentAddr then
          control(row.parallel~=0 and '∥并联' or '串联',function() if act(F.setParallel,row.ref,row.parallel==0) then cache={} end end,row.parallel~=0,56,'在并联分支与串联之间切换')
        end
        control('转轨',function()
          local targets={}
          for _,t in ipairs(E.tracks()) do if t.id~=selected then targets[#targets+1]=t end end
          if #targets==0 then notice('没有其他轨道') return end
          local ref=row.ref
          menu({
            {'复制到…',function()
              local m={}
              for _,t in ipairs(targets) do m[#m+1]={('%02d  %s'):format(t.n,t.name),function() act(F.copyToTrack,ref,t.id) end} end
              menu(m)
            end},
            {'移到…',function()
              local m={}
              for _,t in ipairs(targets) do m[#m+1]={('%02d  %s'):format(t.n,t.name),function() act(F.moveToTrack,ref,t.id) end} end
              menu(m)
            end},
          })
        end,false,58,'把效果器复制或移动到另一条轨道')
      end
    elseif page=='library' then
      control('添加',function() if act(F.add,row.ref,id) then go('fx') end end)
    elseif row.kind=='paramdetail' then
      label=row.label or ''
      row.color='accent'
    elseif page=='params' or row.kind=='touchedparam' then
      label=('%s   %s'):format(row.label or '',row.text or ('%.2f'):format(row.value or 0))
      if row.modified then label='◆ '..label..('   %d 点'):format(row.points or 0) row.color='gold'
      elseif row.hasEnv then label='◇ '..label..'   （包络，光标处无点）' row.color='gold' end
      if row.pinned then label='◆ 置顶 · '..label row.color='gold' end
      if row.kind=='touchedparam' then label='◆ 最近动过 · '..label row.color='gold' end
      click=function() input(row.label or '参数值',row.text or ('%.2f'):format(row.value or 0),function(v) local ok,actual=F.inputParam(row.ref,v) cache={} notice(ok and ('回读值：'..tostring(actual)) or actual) end) end
      control('包络',function()
        local pass,ok,showing=pcall(F.toggleParamEnvelope,row.ref)
        if not pass then notice(ok) elseif not ok then notice(showing or '操作失败') else cache={} notice(showing and '包络已显示（编排区可见）' or '包络已隐藏') end
      end,row.hasEnv and row.visible or false,48,'创建 / 显示或隐藏该参数的包络')
      control('点',function() menu({{'在编辑光标处加点（取当前值）',function() if act(F.envPoint,row.ref,'add') then cache={} notice('已在光标处添加包络点') end end},{'删除光标附近包络点（±0.08 s）',function() if act(F.envPoint,row.ref,'del') then cache={} notice('已删除光标附近包络点') end end},{'跳到下一个包络点',function() local pass,ok2,tm=pcall(F.envStep,row.ref,1) if pass and ok2 then cache={} notice(('已跳到 %.3f s'):format(tm)) elseif pass then notice(tm) else notice(ok2) end end},{'跳到上一个包络点',function() local pass,ok2,tm=pcall(F.envStep,row.ref,-1) if pass and ok2 then cache={} notice(('已跳到 %.3f s'):format(tm)) elseif pass then notice(tm) else notice(ok2) end end}}) end,false,40,'包络点操作（编辑光标处）')
      control('−',function() act(F.setParam,row.ref,math.max(0,(row.value or 0)-0.05)) end,false,40)
      control('+',function() act(F.setParam,row.ref,math.min(1,(row.value or 0)+0.05)) end,false,40)
    elseif page=='mix' then
      if row.kind=='target' or row.kind=='invalid' then
        label=(row.kind=='invalid' and '⚠ ' or '↳ ')..(row.label or '')
        if row.kind=='invalid' then row.color='gold' end
        control('解绑',function() if act(M.unbind,selected,row.macro,row.fxg,row.param) then cache={} end end,false,48,'从该宏解绑这个目标')
        if row.kind=='target' then
          control('最小',function() input('最小百分比 (0–100)',tostring(math.floor((row.lo or 0)*100+.5)),function(v) local n=tonumber(v) if n then if act(M.range,selected,row.macro,row.fxg,row.param,n/100,row.hi) then cache={} end end end) end,false,48,'映射下限')
          control('最大',function() input('最大百分比 (0–100)',tostring(math.floor((row.hi or 1)*100+.5)),function(v) local n=tonumber(v) if n then if act(M.range,selected,row.macro,row.fxg,row.param,row.lo,n/100) then cache={} end end end) end,false,48,'映射上限')
          control('曲线',function() local ok,c=pcall(M.curveCycle,selected,row.macro,row.fxg,row.param) if ok and c then cache={} notice('曲线已切换') elseif not ok then notice(c) end end,false,48,'LINEAR/SLOW/FAST/SMOOTH')
        end
      else
        local inv=row.bad and row.bad>0
        label=('%s   %d%%   目标 %d%s'):format(row.label or '',math.floor((row.value or 0)*100+.5),row.targets or 0,inv and ('   ⚠ '..row.bad..' 失效') or '')
        if inv then row.color='gold' end
        control('−',function() act(M.macroSet,selected,row.macro,math.max(0,(row.value or 0)-0.05)) end,false,40)
        control('+',function() act(M.macroSet,selected,row.macro,math.min(1,(row.value or 0)+0.05)) end,false,40)
        control('目标',function()
          local fx=M.fxOnTrack(selected)
          if #fx==0 then notice('这条轨道没有效果器') return end
          local m={}
          for _,f in ipairs(fx) do m[#m+1]={f.label,function()
            local pm={}
            for _,pp in ipairs(M.paramList(selected,f.addr)) do pm[#pm+1]={pp.label,function() local pass,ok,why=pcall(M.bind,selected,row.macro,f.guid,pp.index,pp.label) if pass and ok then cache={} notice('已绑定：'..f.name..' › '..pp.label) elseif pass then notice(why) else notice(ok) end end} end
            menu(pm)
          end} end
          menu(m)
        end,false,56,'把轨道上任意插件（含并联组内）的参数绑定到这个宏')
        control('LEARN',function() local pass,ok2,why=pcall(M.learn,selected,row.macro) if pass and ok2 then cache={} notice('已绑定最后触碰的参数：'..tostring(why)) elseif pass then notice(why or 'learn 失败') else notice(ok2) end end,false,58,'在插件窗口动一下参数再点：绑定到本宏')
        control('包络',function() local pass,ok,showing=pcall(M.showMacroEnvelope,selected,row.macro) if not pass then notice(ok) elseif not ok then notice(showing or '操作失败') else cache={} notice(showing and '宏包络已显示（编排区可见）' or '宏包络已隐藏') end end,row.envVisible,48,'在编排区显示/隐藏这个宏的包络轨道')
        control('改名',function() input('宏名称',row.label or '',function(v) if v~='' then act(M.rename,selected,row.macro,v) cache={} end end) end,false,48,'给宏起别名')
      end
    elseif page=='map' then
      if row.isContainer then row.color='gold' end
      click=function() end
      control('上移',function() if act(F.move,row.ref,-1) then cache={} end end,false,44,'在同一层向上移动')
      control('下移',function() if act(F.move,row.ref,1) then cache={} end end,false,44,'在同一层向下移动')
      control(row.parallel and row.parallel>0 and '并联✓' or '并联',function() if act(F.setParallel,row.ref,(row.parallel or 0)==0) then cache={} end end,(row.parallel or 0)>0,52,'切换并联标记（仅容器内项）')
      control('移入',function()
        local m={}
        for _,c in ipairs(F.tree(selected)) do
          if c.isContainer and c.guid~=row.guid then m[#m+1]={c.label,function() if act(F.moveIntoContainer,row.ref,c.ref,false) then cache={} notice('已移入 '..(c.name or '')) end end} end
        end
        if #m==0 then notice('没有可用的目标容器') else menu(m) end
      end,false,44,'移到另一个容器')
      control('复制',function()
        local m={}
        for _,c in ipairs(F.tree(selected)) do
          if c.isContainer and c.guid~=row.guid then m[#m+1]={c.label,function() if act(F.moveIntoContainer,row.ref,c.ref,true) then cache={} notice('已复制到 '..(c.name or '')) end end} end
        end
        if #m==0 then notice('没有可用的目标容器') else menu(m) end
      end,false,44,'复制到另一个容器')
      control('改名',function() input('名称（留空还原）',row.name or '',function(v) if act(F.rename,row.ref,v) then cache={} end end) end,false,44,'容器 / 插件改名')
      control('窗口',function() act(F.open,row.ref) end,false,44,'打开原生插件窗口')
      control('删',function() if act(F.delete,row.ref) then cache={} end end,false,32,'删除该项')
    elseif page=='env' then
      if row.candidate then
        label='· '..(row.label or '')..'   未创建包络'
        row.color='sub'
        control('创建',function() if act(E.envCreate,selected,row.fx,row.param) then cache={} notice('已创建包络：'..row.label) end end,false,56,'为该参数创建并显示包络')
      else
        label=(row.modified and '◆ ' or '')..(row.name or '')..('   %d 点'):format(row.points or 0)..(row.visible and '   · 显示中' or '   · 已隐藏')
        if row.modified then row.color='gold' end
        control(row.visible and '隐藏' or '显示',function() act(E.envVisible,selected,row.sel,not row.visible) end,row.visible,56,'显示/隐藏该包络')
        control('加点',function() act(E.envPoint,selected,row.sel,'add') end,false,48,'在编辑光标处加包络点（取当前值）')
        control('删点',function() act(E.envPoint,selected,row.sel,'del') end,false,48,'删除光标附近包络点（±0.08 s）')
      end
    elseif page=='routing' then
      label=label..('  %+.1f dB  %s'):format(row.db or 0,row.panstr or 'C')..(row.modename~='' and ('  ['..row.modename..']') or '')
      control('通道',function() menu({{'发送到 1/2',function() if act(E.sendSetChan,row.ref,0) then cache={} notice('发送通道：1/2') end end},{'发送到 3/4',function() if act(E.sendSetChan,row.ref,2) then cache={} notice('发送通道：3/4') end end},{'发送到 5/6',function() if act(E.sendSetChan,row.ref,4) then cache={} notice('发送通道：5/6') end end},{'发送到 7/8',function() if act(E.sendSetChan,row.ref,6) then cache={} notice('发送通道：7/8') end end}}) end,false,52,'改这条发送的目标通道（目标轨通道数不够会自动扩展）')
      control('模式',function() menu({{'推子后（Post-Fader）',function() act(E.sendSetMode,row.ref,0) end},{'Post-FX（推子前）',function() act(E.sendSetMode,row.ref,3) end},{'Pre-FX',function() act(E.sendSetMode,row.ref,1) end}}) end,row.mode~=0,58)
      control(row.muted and '已静音' or '静音',function() act(E.sendMute,row.ref) end,row.muted,76)
      control('−1dB',function() act(E.sendSet,row.ref,'db',(row.db or 0)-1) end,false,44)
      control('+1dB',function() act(E.sendSet,row.ref,'db',(row.db or 0)+1) end,false,44)
      control('声像',function() menu({{'左 −100%',function() act(E.sendSet,row.ref,'pan',-1) end},{'偏左 −50%',function() act(E.sendSet,row.ref,'pan',-0.5) end},{'居中',function() act(E.sendSet,row.ref,'pan',0) end},{'偏右 +50%',function() act(E.sendSet,row.ref,'pan',0.5) end},{'右 +100%',function() act(E.sendSet,row.ref,'pan',1) end}}) end,false,58)
    elseif page=='side' or page=='send' then
      label=('%02d   %s'):format(row.n,row.name)
      control(page=='side' and '→ 3/4' or '→ 1/2',function() if act(E.route,id,row.id,page=='side') then go('routing') end end,false,74)
      control('通道…',function()
        local lines=X.channelMap(row.id)
        local m={{lines and table.concat(lines,'  ·  ') or '通道占用未知',function() end}}
        for pair=0,3 do
          local ch=pair*2
          m[#m+1]={('发送到 %d/%d'):format(ch+1,ch+2),function() if act(E.route,id,row.id,ch>0,ch) then go('routing') end end}
        end
        menu(m)
      end,false,64,'查看占用并选择目标通道对')
    elseif page=='samples' or page=='basket' then
      if row.isFolder then
        label=string.rep('    ',row.depth or 0)..(S.expanded[row.dir] and '▾ ' or '▸ ')..row.name..('   (%d)'):format(row.count or 0)
        row._tip=row.dir..('   ·   %d 个采样 · 左键展开/收起'):format(row.count or 0)
        click=function() S.toggleDir(row.dir) cache={} end
      else
        local tgs=S.tagsOf(row.path)
        label=string.rep('    ',page=='samples' and not tagFilter and query=='' and (row.depth or 0) or 0)..row.name
        row._tip=('%s BPM · %s · %s bars · %s'):format(row.bpm or '?',row.key or '?',row.bars or '?',row.path)
        if #tgs>0 then
          local c=tgs[1].color
          g.set(floor(c/65536)%256/255,floor(c/256)%256/255,c%256/255,0.16)
          g.rect(10,y,w-21,44,1)
          -- tag colour blocks at the right end, extending leftwards;
          -- hovering a block floats the tag name next to the mouse
          for ti,tg in ipairs(tgs) do
            local cc=tg.color
            local bx=w-11-ti*16
            g.set(floor(cc/65536)%256/255,floor(cc/256)%256/255,cc%256/255,1)
            g.rect(bx,y,15,44,1)
            if mx>=bx and mx<bx+15 and my>=y and my<y+44 then floatTip=tg.name end
          end
        end
        click=function()
          cursorRow=i selSample=row
          if (pressCap or 0)&8~=0 then if act(S.collect,row) then notice('候选 '..#S.basket()..' / 18') end return end
          if C.active() then act(C.candidate,row) end
          S.offsetFrac=0 act(S.browser.select,row)
        end
      end
    elseif page=='tags' then
      local tagged=selSample and S.hasTag(selSample.path,row.name)
      label=row.name..('   ·   %d 个采样'):format(S.tagCount(row.name))..(tagged and '   ✓ 已打标' or '')
      row._tip=selSample and ('左键给「'..selSample.name..'」打标/取消') or '先在采样页左键选择一个采样，再回来打标'
      local cc=row.color
      g.set(floor(cc/65536)%256/255,floor(cc/256)%256/255,cc%256/255,1)
      g.rect(10,y,10,44,1)
      click=function()
        if not selSample then notice('先在采样页左键选择一个采样') return end
        local on=S.toggleTag(selSample.path,row.name)
        cache={} notice((on and '已打标「' or '已取消「')..row.name..'」：'..selSample.name)
      end
      control('改名',function() input('标签名',row.name,function(v) local ok,why=S.renameTag(row.name,v) cache={} if not ok then notice(why) end end) end,false,48)
      control('染色',function()
        local m={}
        for _,c in ipairs(paletteColors()) do m[#m+1]={c.name..'   '..c.hex,function() S.setTagColor(row.name,c.rgb) cache={} end} end
        m[#m+1]={'自定义颜色…',function() input('颜色 #RRGGBB',('#%06X'):format(row.color),function(v) local rgb=parseColor(v) if rgb then S.setTagColor(row.name,rgb) cache={} else notice('格式：#C81E3A') end end) end}
        m[#m+1]={'随机颜色',function() S.setTagColor(row.name,randomColor()) cache={} end}
        menu(m)
      end,false,48)
      control('筛选',function() tagFilter=row.name go('samples') notice('只看标签「'..row.name..'」') end,false,48)
      control('删除',function() if r.MB('删除标签「'..row.name..'」？采样文件不受影响。','安格尔',4)==6 then S.deleteTag(row.name) if tagFilter==row.name then tagFilter=nil end cache={} end end,false,48)
    elseif page=='loop' or page=='mark' then
      label=(row.finish and '区域 ' or '标记 ')..timecode(row.pos)..'    '..label
      click=function() act(E.jump,row.row) end
      if row.finish then control('循环',function() act(E.loop,row.row) end) end
      control('删除',function() if r.MB('删除'..(row.finish and '区域' or '标记')..' "'..(row.label or '')..'"？','安格尔',4)==6 then act(E.deleteMarker,row.index,row.finish~=nil) cache={} end end,false,48)
    elseif page=='user' then
      click=function() if play&4==0 then if row.fn then row.fn() else r.Main_OnCommand(row.cmd,0) end end end
    end
    if #rowActions>0 then
      edge=edge-84
      button(key..':actions',edge,y+4,80,36,'操作',function() menu(rowActions) end)
    end
    text(21,y,edge-29,44,label,row.color or 'ink',15)
    hit(key,10,y,edge-14,44,row._tip or label,click)
    if (page=='samples' or page=='basket') and hover and hover.key==key then hover.dragRow=row end
    if page=='map' then mapGeom=mapGeom or {} mapGeom[#mapGeom+1]={y=y,row=row,index=i} if hover and hover.key==key then hover.mapRow=row hover.mapIndex=i end end
    row.click=click
  end
  lastRows,lastVisible=rows,visible
  local extra=''
  if page=='samples' then extra='    '..S.status()
  elseif page=='params' then
    local mc=0 for _,r in ipairs(rows) do if r.modified then mc=mc+1 end end
    extra=('    %s'):format(paramsFxLabel or '参数')..(mc>0 and (' · ◆ 已改包络 %d 项已置顶'):format(mc) or '')
  elseif page=='env' then
    local mc,cc=0,0 for _,r in ipairs(rows) do if r.modified then mc=mc+1 elseif r.candidate then cc=cc+1 end end
    extra=('    ◆ 已改包络 %d 项已置顶 · 可创建 %d'):format(mc,cc)
  end
  last=activityPage and A.status() or ('%d / %d'):format(min(#rows,offset+visible),#rows)..extra
end

local taps={}
local function reset()
  taps={}
  if C.active() then C.cancel() end
  tapPending=nil
  cursorRow,lastRows,pressSample,dragSample,pressMap,dragMap=nil,nil,nil,nil,nil,nil
  E.pruneLoopHistory()
  selSample=nil
  A.set(0) S.reset() project=r.EnumProjects(-1,'')
  stars,history,cache,focus={}, {}, {},nil
  pin,drag,pressed=nil,nil,nil
  page,offset,query='home',0,''
end
tapPending=nil
local function tapTempo()
  local t=r.time_precise()
  if #taps>0 and t-taps[#taps]>2.5 then taps={} end
  taps[#taps+1]=t
  if #taps>6 then table.remove(taps,1) end
  if #taps>=2 then
    local sum=0
    for i=2,#taps do sum=sum+(taps[i]-taps[i-1]) end
    local bpm=60/(sum/(#taps-1))
    if bpm>=20 and bpm<=400 then
      tapPending={bpm=floor(bpm*100+0.5)/100,t=t}
      notice(('TAP 预览 %.2f BPM —— Enter 应用 · Esc 取消'):format(tapPending.bpm))
    end
  else
    notice('TAP：继续点按 T 测速（只预览，Enter 应用）')
  end
end
function tapApply()
  if not tapPending then notice('没有待应用的 TAP 速度') return end
  if r.time_precise()-tapPending.t>3 then tapPending=nil notice('TAP 预览已超时取消') return end
  local v=tapPending.bpm
  if act(E.tempo,v) then tapPending=nil taps={} notice(('已应用 TAP %.2f BPM'):format(v)) end
end
local timeMode=tonumber(r.GetExtState(ns,'time_mode')) or 0
function toggleTimeMode()
  timeMode=timeMode==0 and 1 or 0
  r.SetExtState(ns,'time_mode',tostring(timeMode),true)
  notice(timeMode==1 and '时间显示：小节.拍' or '时间显示：分:秒')
end
function posText(pos)
  if timeMode==1 and r.format_timestr_pos then
    local ok,str=pcall(r.format_timestr_pos,pos,'',2)
    if ok and type(str)=='string' and str~='' then return str end
  end
  return timecode(pos)
end
local prev=0
wallLevel=tonumber(r.GetExtState(ns,'wall_level')) or 2
charShow=r.GetExtState(ns,'char_show')~='0'
wallPct=function(mode)
  if wallLevel<=0 then return 0 end
  local t=mode=='night' and {6,10,15} or {17,28,39}
  return t[math.min(3,math.max(1,wallLevel))]
end
animEnabled=r.GetExtState(ns,'char_anim')~='0'
reduceMotion=r.GetExtState(ns,'char_motion')=='0'
deckKeys=r.GetExtState(ns,'deck_keys')~='0'
local function windowSize(m)
  local sizes={normal={860,500},vertical={380,640},wide={1280,520},focus={860,320}}
  local gw,gh=X.geometry(m)
  if gw and gh and gw>=320 and gh>=190 and ((m=='vertical' and gw<gh) or (m=='wide' and gw>gh)
      or (m=='focus' and gh<=420) or m=='normal') then return {gw,gh} end
  return sizes[m] or sizes.normal
end
function applyWinMode(m)
  local names={normal='默认',vertical='竖窗',wide='宽屏',focus='专注'}
  if not names[m] then m='normal' end
  winMode=m
  r.SetExtState(ns,'win_mode',m,true)
  local sz=windowSize(m)
  geoHold=(r.time_precise and r.time_precise() or 0)+2
  local dk=g.dock(-1)
  local docked=dk or 0
  g.quit()
  g.init(title,sz[1],sz[2],docked)
  images={} portrait:resetImages() geoSaved=nil
  cache={}
  notice('窗口：'..names[m])
end
winMode=r.GetExtState(ns,'win_mode')
if winMode=='' or not ({normal=true,vertical=true,wide=true,focus=true})[winMode] then winMode='normal' end
local function focusLayout()
  box(8,8,w-16,h-16,'panel')
  local num,den=r.TimeMap_GetTimeSigAtTime(0,position)
  box(14,14,w-28,h-68,'lcd')
  text(24,20,w-48,h-110,posText(position),'lcd_fg',math.max(16,math.min(h-112,64,math.floor((w-48)/7))),0,true)
  text(24,h-88,w-48,30,(w<460 and '%.2f BPM   %d/%d' or '%.2f BPM   %d/%d   ·   专注模式'):format(bpm,num,den),'lcd_fg',16,1,true)
  transport(14,h-46,w-110,36)
  button('expand',w-104,h-46,90,34,'展开',function() applyWinMode(prevWinMode or 'normal') end)
end
local function barJump(delta)
  local pos=r.GetCursorPosition()
  local _,bar=r.TimeMap2_timeToBeats(0,pos)
  if not bar then return false end
  local t=r.TimeMap_GetMeasureInfo(0,max(0,bar+delta))
  if not t then return false end
  r.SetEditCurPos(t,true,false)
  return true
end
local function frame()
  now=r.time_precise()
  if project~=r.EnumProjects(-1,'') then reset() end
  if S.slots.refresh() then cache={} end
  local ch=g.getchar()
  if ch<0 then return false end
  local opened=tonumber(r.GetExtState('Angel.Studio','openTask'))
  if opened then
    r.DeleteExtState('Angel.Studio','openTask',false)
    if math.abs(opened-now)<5 then _studioHub.pulse.open() end
  end
  if _studioHub.pulse.active then
    -- 释放普通页的悬停/拖动状态。切换工程或进入录音时不得保留采样试听。
    hover,pressed,drag,dragSample,pressSample,dragMap=nil,nil,nil,nil,nil,nil
    if C.active() then C.cancel() end
    S.stop()
    _studioHub.pulse.draw(now,ch,(r.GetLastColorThemeFile() or ''):lower():find('night',1,true),{text=1},_studioHub)
    return true
  end
  if not deckKeys and ch>0 then ch=0 end
  w,h,mx,my=g.w,g.h,g.mouse_x,g.mouse_y
  uiScale=min(2,max(1,tonumber(g.ext_retina) or 1))*min(19,max(13,tonumber(r.GetExtState('AngelWorkspace2','reading')) or 15))/15
  if tapPending and now-tapPending.t>3 then tapPending=nil taps={} end
  local dk=g.dock(-1)
  if r.GetExtState('AngelWorkspace2','deckSeat')=='' and tonumber(r.GetExtState(ns,'dock'))~=dk then r.SetExtState(ns,'dock',tostring(dk),true) end
  local geoKey=winMode..':'..w..'x'..h
  if dk&1==0 and geoSaved~=geoKey and w>=320 and h>=190 and now>(geoHold or 0) then geoSaved=geoKey X.geometry(winMode,w,h) end
  selected=pin or E.selected()
  if pin and not E.resolve(pin) then pin=nil selected=nil notice('锁定目标已失效') end
  master=r.GetMasterTrack(0)
  play=r.GetPlayState()
  C.tick()
  if play&4~=0 then S.stop() drag=nil end
  position=play&3~=0 and r.GetPlayPosition() or r.GetCursorPosition()
  bpm=r.TimeMap_GetDividedBpmAtTime(position)
  mode=(r.GetLastColorThemeFile() or ''):lower():find('night',1,true) and 'night' or 'day'
  P=palettes[mode]
  if r.GetLastTouchedFX then
    local okT,tn,fxi,prm=r.GetLastTouchedFX()
    if okT and tn and tn>=0 then
      local tr=tn==0 and r.GetMasterTrack(0) or r.GetTrack(0,tn-1)
      local guid=tr and r.TrackFX_GetFXGUID(tr,fxi)
      local val=tr and r.TrackFX_GetParamNormalized(tr,fxi,prm)
      local key=tn..':'..fxi..':'..prm
      local moved=false
      if lastTouchedKey==nil then
        -- baseline only; remember it so entering the params page can pin it
        if guid then lastTouchedFxGuid,lastTouchedParam=guid,prm end
      elseif key~=lastTouchedKey then moved=true
      elseif val and lastTouchedVal and math.abs(val-lastTouchedVal)>0.000001 and play&1==0 then moved=true end
      if moved and guid then
        lastTouchedFxGuid,lastTouchedParam=guid,prm
        if page=='params' and guid==paramsFxGuid and pinnedParam~=prm then
          pinnedParam=prm pinnedVal=nil cache={} offset=0
        elseif page=='params' and guid==paramsFxGuid then
          cache={}
        elseif page=='fx' then
          cache={}
        end
      end
      lastTouchedKey,lastTouchedVal=key,val
      if page=='params' and pinnedParam~=nil and guid==paramsFxGuid and prm==pinnedParam and val~=pinnedVal then
        pinnedVal=val cache={}
      end
    end
  end
  A.tick(now,play,position)
  S.tick()
  hover,last,mapGeom,floatTip=nil,nil,nil,nil
  box(0,0,w,h,'bg')
  if page=='home' and w>=320 and h>=190 then
    local pct=wallPct(mode)
    if pct>0 then backdrop(('wallpaper_home_%s_%d'):format(mode,pct)) end
  end
  if w<320 or h<190 then transport(4,5,w-8,min(44,h-10))
  elseif winMode=='focus' then
    focusLayout()
  else
    header()
    if page=='home' then home() else workspace() end
    if floatTip then
      local tw=#floatTip*9+24
      local tx=min(mx+14,w-tw-6)
      local ty=max(4,my-36)
      box(tx,ty,tw,28,'header')
      box(tx,ty,tw,2,'accent')
      text(tx+8,ty,tw-16,28,floatTip,'ink',15)
    end
    box(0,h-34,w,34,'header')
    text(12,h-32,w-24,30,now<untilTime and message or hover and hover.tip or last or ('SPIDER LILY   /   '..status()),'ink',16)
    if dragSample then
      local rows=dragSample.tracks
      local rh=40
      local maxRows=min(#rows,floor((h-120)/rh))
      local px=floor(w*.22)
      local pw=w-2*px
      local py=86
      box(px-6,py-38,pw+12,maxRows*rh+48,'header')
      text(px,py-36,pw,30,'拖到轨道上松开 → 插入（Shift=吸附网格 · Alt=小节首 · Esc 取消）','ink',14)
      dragSample.hoverId=nil
      for i=1,maxRows do
        local row=rows[i]
        local ty=py+(i-1)*rh
        local hot=mx>=px and mx<px+pw and my>=ty and my<ty+rh-4
        box(px,ty,pw,rh-4,hot and 'selected' or 'panel2')
        text(px+10,ty,pw-20,rh-4,('%02d   %s'):format(row.n,row.name),'ink',15)
        if hot then dragSample.hoverId=row.id end
      end
    end
  end
  local down=g.mouse_cap&1
  local capNow=g.mouse_cap or 0
  -- 比较状态下所有候选入口只替换 B；屏蔽中键/拖拽直接插入，避免误写工程。
  if C.active() then
    if hover and hover.dragRow and hover.dragRow.path and capNow&2~=0 and (prevCap or 0)&2==0 then
      selSample=hover.dragRow
      act(C.candidate,selSample)
      act(S.browser.select,selSample)
    end
  elseif (page=='samples' or page=='basket') and hover and hover.key=='wave' and capNow&2~=0 and (prevCap or 0)&2==0 then
    -- right-click on the waveform: preview from the clicked position
    local srow=selSample or (lastRows and cursorRow and lastRows[cursorRow])
    if srow and srow.path then
      S.offsetFrac=max(0,min(0.99,(mx-18)/(w-36)))
      local pass,ok,why=pcall(S.preview,srow)
      if pass and ok then notice(('从 %.0f%% 处试听'):format(S.offsetFrac*100)..(S.syncNote and ('  ·  '..S.syncNote) or ''))
      elseif pass and why then notice(why) end
    else notice('先左键选择一个采样') end
  elseif (page=='samples' or page=='basket') and hover and hover.dragRow and hover.dragRow.path then
    local srow=hover.dragRow
    if capNow&2~=0 and (prevCap or 0)&2==0 then
      -- right-click a sample: play from the start / pause (no resume)
      selSample=srow
      local wasPlaying=S.playingPath==srow.path
      if not wasPlaying then act(S.browser.select,srow) end
      local pass,ok,why=pcall(S.previewToggle,srow)
      if pass and ok then
        if why then notice(why) elseif S.syncNote then notice(S.syncNote) end
      elseif pass and why then notice(why) end
    elseif capNow&64~=0 and (prevCap or 0)&64==0 then
      selSample=srow act(S.insert,srow,selected)
    end
  end
  prevCap=capNow
  if ch==27 then
    pressed=nil
    if C.active() then C.cancel() notice('已退出比较') elseif tapPending then tapPending=nil notice('已取消 TAP 预览') elseif listenArm then listenArm=nil M.listenEnd() notice('已取消按住试听') elseif dragMap then dragMap=nil pressMap=nil elseif dragSample then dragSample=nil pressSample=nil elseif drag then drag=nil elseif page~='home' then back() else return false end
  elseif ch==32 then if C.active() then act(C.toggle) else toggle() end
  elseif ch==47 and page=='home' then findAll()
  elseif ch==47 and page~='vu' then find()
  elseif ch==78 or ch==110 then theme()
  elseif ch==84 or ch==116 then tapTempo()
  elseif ch==66 or ch==98 then toggleTimeMode() cache={}
  elseif ch==67 or ch==99 then
    local prev,nextMode=X.collapseState(prevWinMode,winMode)
    prevWinMode=prev applyWinMode(nextMode)
  elseif ch==76 or ch==108 then
    r.GetSetRepeat(2)
    notice(r.GetSetRepeat(-1)==1 and '循环播放：开' or '循环播放：关')
    cache={}
  elseif ch==77 or ch==109 then
    local t=selected and E.resolve(selected)
    if not t then notice('请先选择轨道') else
      local m=r.GetMediaTrackInfo_Value(t,'B_MUTE')>0
      if act(E.set,selected,'mute',not m) then notice(m and '已取消静音' or '已静音') end
    end
  elseif ch==83 or ch==115 then
    local t=selected and E.resolve(selected)
    if not t then notice('请先选择轨道') else
      local s0=r.GetMediaTrackInfo_Value(t,'I_SOLO')>0
      if act(E.set,selected,'solo',not s0) then notice(s0 and '已取消独奏' or '已独奏') end
    end
  elseif (page=='samples' or page=='basket') and (ch==30064 or ch==1685026670 or ch==38 or ch==40) and lastRows and #lastRows>0 then
    local delta=(ch==30064 or ch==38) and -1 or 1
    if not cursorRow then cursorRow=offset+1 else cursorRow=max(1,min(#lastRows,cursorRow+delta)) end
    if cursorRow>offset+(lastVisible or 1) then offset=cursorRow-(lastVisible or 1) end
    if cursorRow<=offset then offset=cursorRow-1 end
    local rr=lastRows[cursorRow]
    if rr and rr.path then
      selSample=rr
      if C.active() then act(S.browser.select,rr) end
      local pass,ok,why=pcall(C.active() and C.candidate or S.preview,rr)
      if pass and ok then notice('试听 '..tostring(rr.name)..(S.syncNote and ('  ·  '..S.syncNote) or '')) elseif pass and why then notice(why) end
    end
  elseif (ch>=49 and ch<=54) and (page=='samples' or page=='basket') then
    local i=ch-48
    -- 数字键对应固定槽。Shift 选 B 组，Ctrl 选 C 组，空槽绝不会错播后一项。
    local bank=(g.mouse_cap&4~=0 and 2 or g.mouse_cap&8~=0 and 1 or 0)
    i=i+bank*6
    local b={}
    for _,row in ipairs(S.basket()) do b[row.slot]=row end
    if b[i] then
      selSample=b[i]
      if C.active() then act(S.browser.select,b[i]) end
      local pass,ok,why=pcall(C.active() and C.candidate or S.preview,b[i])
      if pass and ok then notice(('候选 %d：%s%s'):format(i,b[i].name,S.syncNote and ('  ·  '..S.syncNote) or '')) elseif pass and why then notice(why) end
    else notice(('候选 %d 为空'):format(i)) end
    cache={}
  elseif (ch==30064 or ch==1685026670 or ch==38 or ch==40) and page~='home' and lastRows and #lastRows>0 then
    if not cursorRow then cursorRow=offset+1
    else cursorRow=max(1,min(#lastRows,cursorRow+((ch==30064 or ch==38) and -1 or 1))) end
    if cursorRow>offset+(lastVisible or 1) then offset=cursorRow-(lastVisible or 1) end
    if cursorRow<=offset then offset=cursorRow-1 end
  elseif (ch==13 or ch==10) and tapPending then tapApply()
  elseif ch==13 and page~='home' and lastRows and #lastRows>0 and not cursorRow then cursorRow=offset+1
  elseif ch==13 and page~='home' and cursorRow and lastRows and lastRows[cursorRow] and lastRows[cursorRow].click then
    lastRows[cursorRow].click()
  elseif ch==13 and page~='home' and (not lastRows or #lastRows==0) then
    notice('当前列表为空')
  end
  if g.mouse_wheel~=0 then
    local handled=false
    if page=='home' and hover and (hover.key=='lcdmode' or hover.key=='bpm')
        and not drag and not dragSample and play&4==0 then
      local step=(g.mouse_cap&8~=0) and 4 or 1
      local delta=(g.mouse_wheel>0 and 1 or -1)*step
      if barJump(delta) then
        handled=true
        notice(delta>0 and ('跳到下一小节 (+'..step..')') or ('跳到上一小节 (−'..step..')'))
      end
    end
    if not handled and page~='home' then offset=max(0,offset-(g.mouse_wheel>0 and 3 or -3)) end
    g.mouse_wheel=0
  end
  if down==1 and prev==0 then
    pressed=hover pressCap=g.mouse_cap or 0 drag=hover and hover.slide pressSample=hover and hover.dragRow pressXY={mx,my}
    pressMap=hover and hover.mapRow and {row=hover.mapRow,index=hover.mapIndex} or nil
    if listenArm and not M.listening() then
      local ok,why=M.listenStart(listenArm.track,listenArm.addr)
      notice(ok and ('试听中：'..listenArm.label..'（松开恢复）') or why)
      if not ok then listenArm=nil end
    end
  end
  if down==0 and prev==1 and M.listening() then
    listenArm=nil
    local ok,why=M.listenEnd()
    notice(ok and '试听结束，已恢复分支状态' or why)
  end
  if not C.active() and pressSample and down==1 and not dragSample and (math.abs(mx-pressXY[1])+math.abs(my-pressXY[2])>12) then
    dragSample={row=pressSample,tracks=E.tracks()}
    pressed=nil
  end
  if dragSample and down==0 then
    local target=dragSample.hoverId
    local row=dragSample.row
    local cap=pressCap or g.mouse_cap or 0
    dragSample=nil pressSample=nil
    if target then
      local mode=cap&8~=0 and 'snap' or cap&16~=0 and 'bar' or 'cursor'
      act(S.insertAt,row,target,mode)
    end
  end
  if pressMap and down==1 and not dragMap and pressXY and math.abs(my-pressXY[2])>14 then
    dragMap=pressMap pressed=nil
    notice('拖到目标行松开：容器行=移入，普通行=排序（Esc 取消）')
  end
  if not dragMap and down==0 and prev==1 and candMap and candXY and math.abs(my-candXY[2])>14 then dragMap=candMap end
  if dragMap and down==0 then
    local src=dragMap dragMap=nil pressMap=nil candMap=nil
    local target=hover and hover.mapRow local tIndex=hover and hover.mapIndex
    if mapGeom then for _,g2 in ipairs(mapGeom) do if my>=g2.y and my<g2.y+48 then target=g2.row tIndex=g2.index end end end
    if target and target.guid~=src.row.guid then
      if target.isContainer then
        if act(F.moveIntoContainer,src.row.ref,target.ref,false) then cache={} notice('已移入 '..(target.name or '容器')) end
      else
        local delta=(tIndex or src.index)-src.index
        local steps=math.abs(delta)
        local ok=true
        for _=1,steps do if not act(F.move,src.row.ref,delta>0 and 1 or -1) then ok=false break end end
        if ok and steps>0 then cache={} notice('已拖动排序') end
      end
    end
  end
  if down==0 and hover and hover.mapRow then candMap={row=hover.mapRow,index=hover.mapIndex} candXY={mx,my} end
  if drag then
    drag.v=drag.lo+(drag.hi-drag.lo)*max(0,min(1,(mx-drag.x)/drag.w))
    if down==0 then
      local db,pan=E.level(drag.id)
      if selected==drag.id and mx>=0 and my>=0 and mx<w and my<h and (drag.key=='db' and db or pan)==drag.before then act(E.set,drag.id,drag.key,drag.v) end
      drag=nil pressed=nil
    end
  elseif down==0 and prev==1 then
    if hover and pressed and pressed.key==hover.key and (play&4==0 or hover.key=="tr:stop") then pressed.fn() end
    pressed=nil
  end
  prev=down
  -- 每帧重设默认箭头，避免离开推子后仍显示水平拖动。记录中不可用的按钮不显示手型。
  if g.setcursor then g.setcursor((drag or hover and hover.slide) and 32644 or hover and 32649 or 32512) end
  g.update()
  return true
end
-- 在首次创建窗口之前声明支持高分辨率显示，宿主返回实际比例。
g.ext_retina=1
local ws='AngelWorkspace2'
local managedSeat,normalDock
local function seat()
 if r.time_precise()-(tonumber(r.GetExtState(ws,'running')) or -100)>4 then return '' end
 return r.GetExtState(ws,'deckSeat')
end
local function desk(where)
 local id=tonumber(where:match('^mixer(%d+)$'))
 if id and id>=0 and id<16 then return 1+256*id end
 return normalDock
end
local function place(where)
 if where==managedSeat then return end
 if not managedSeat then normalDock=tonumber(r.GetExtState(ns,'dock')) or 0
 elseif managedSeat=='' then normalDock=g.dock(-1) end
 if managedSeat and managedSeat~='fold' then
  S.stop()
  pressed,drag,pressSample,dragSample=nil,nil,nil,nil
  g.quit()
 end
 if where~='fold' then
  local size=windowSize(winMode)
  g.init(title,size[1],size[2],desk(where))
  images={} portrait:resetImages() geoSaved=nil;cache={}
  geoHold=r.time_precise()+1
 end
 managedSeat=where
 r.SetExtState(ws,'deckPlaced',where,false)
end

local function run()
  r.SetExtState('AngelWorkspace2','deckAlive',tostring(r.time_precise()),false)
  local target=r.GetExtState('AngelWorkspace2','deckTarget')
  if target~='' then
    r.DeleteExtState('AngelWorkspace2','deckTarget',false)
    if target=='hide' then return end
    -- 电子工作台只导航现有掌机页面，禁止把外部状态当作动作号或脚本名。
    if ({home=true,fx=true,tracks=true,samples=true,basket=true,params=true,
         library=true,env=true,mix=true,routing=true,mark=true})[target] then go(target) end
  end
  place(seat())
  if managedSeat=='fold' then
    if C.active() then C.cancel() end
    S.tick()
    r.defer(run)
    return
  end
  local ok,keep=xpcall(frame,debug.traceback)
  if not ok then r.ShowConsoleMsg(keep..'\n') return end
  if keep then r.defer(run) end
end
place(seat())
r.atexit(function()
  r.DeleteExtState('AngelWorkspace2','deckAlive',false)
  r.DeleteExtState('AngelWorkspace2','deckPlaced',false)
  pcall(C.cancel)
  pcall(S.stop)
  -- Dock position is saved while the gfx window is still live.
  g.quit()
end)
run()
