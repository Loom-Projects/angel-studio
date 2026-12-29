-- 安格尔电子制作入口。由工作台 main.lua 创建一次，交互面板和本机 MCP 共用同一实例。
-- 切页只更改会话视图；不自动切换音色、静音、走带、窗口集或项目文件。
local M=...
local r=reaper
local function load(name,...) return assert(loadfile(M.dir..name..'.lua'))(M,...) end
local C=load('ECore')
M.span=M.span or load('Span23')
-- 轻量外壳不加载具体工作页。MCP 只查询乐段时也不需要音频分析、编曲和交付代码。
local modules=load('Modules')
modules.add('song','创作',function() return load('ESong',C) end)
modules.add('patterns','乐段',function() return load('EPatterns') end,'close')
modules.add('arrange','编曲',function() return load('EArrange') end,'shutdown')
modules.add('finish','混音与交付',function() return load('EFinish',C) end,'close')
local group={idea='song',write='song',sound='song',patterns='patterns',arrange='arrange',detail='arrange',mix='finish',finish='finish'}
local pages={{'idea','灵感'},{'write','构思'},{'patterns','乐段'},{'sound','音色'},
 {'arrange','编曲'},{'detail','细化'},{'mix','混音'},{'finish','成品'}}
local label={}
for _,row in ipairs(pages) do label[row[1]]=row[2] end
-- 一级导航只描述人手制作的五个环节。原有 1–8 键、草稿 ID 和掌机跳转继续直接定位叶子页。
-- 子页选择跟随工程标签，不跨作品共用；再次点击「创作」「编曲」回到本作品上次的子页。
local stages={
 {name='创作',ids={'idea','write','sound'},keys='1 灵感 · 2 构思 · 4 音色'},
 {name='乐段',ids={'patterns'},keys='3 乐段'},
 {name='编曲',ids={'arrange','detail'},keys='5 结构 · 6 细化'},
 {name='混音',ids={'mix'},keys='7 混音'},
 {name='成品',ids={'finish'},keys='8 成品 · M 记回听点'}
}
local stageOf={}
for i,v in ipairs(stages) do for _,id in ipairs(v.ids) do stageOf[id]=i end end
local function navigate(s,id)
 if not stageOf[id] then return end
 s.page=id
 s.lastChild=s.lastChild or {}
 s.lastChild[stageOf[id]]=id
end
local function navigation(ui,s,line)
 local width=ui.I.GetContentRegionAvail(ui.c)
 local cols=math.min(#stages,math.max(1,math.floor((width+5)/(line*2.6+14))))
 -- 4+1 会把成品单独挤到第二排，窄窗均衡分成 3+2。
 if cols==4 then cols=3 end
 local w
 for i,v in ipairs(stages) do
  local index=(i-1)%cols
  if index~=0 then ui.same() else w=ui.unit(math.min(cols,#stages-i+1)) end
  if ui.btn(v.name..'##epage'..i,stageOf[s.page]==i and 'tab' or 'offtab',w,line+15,nil,v.keys) then
   navigate(s,s.lastChild[i] or v.ids[1])
  end
 end
 local children=stages[stageOf[s.page]].ids
 if #children>1 then
  for i,id in ipairs(children) do
   local text=id=='arrange' and '结构' or label[id]
   if ui.flow(text..'##epageSub'..i,s.page==id) then navigate(s,id) end
  end
  ui.I.Separator(ui.c)
 end
end
local E={sessions={},retry=modules.retry}
local inputs={}
local function state(p)
 if not E.sessions[p] then
  local prior=M.drafts and M.drafts.get(p,'workspace')
  local valid=type(prior)=='table' and prior.version==1
  E.sessions[p]={page=valid and label[prior.page] and prior.page or 'idea',
    resume=valid and C.number(prior.position,0,8640000) and prior.position or nil}
 end
 return E.sessions[p]
end
-- 只有人手点击入口才展开面板。旧工程不强制选择电子空间，未提交的步进与笔记按标签页隔离。
function E.open(p,page)
 local s=state(p)
 navigate(s,label[page] and page or s.page)
 -- 只在作者主动打开时提供返回上次位置，绝不在启动/切标签时移动编辑光标。
 if not s.show and s.resume and math.abs(s.resume-r.GetCursorPositionEx(p))>0.001 then s.offer=true end
 s.show=true;s.raise=true
end
function E.forget(p)
 E.sessions[p]=nil;inputs[p]=nil
 M.span.forget(p)
 for _,id in ipairs({'patterns','arrange','finish'}) do
  local v=modules.peek(id)
  if v and v.forget then modules.call(id,'forget',p) end
 end
end
function E.read(p,key,args)
 if p~=r.EnumProjects(-1,'') then return nil,'当前工程或模块无效' end
 return modules.call(key,'read',p,args)
end
function E.plan(p,key,op,args)
 if not C.active(p) or r.GetPlayStateEx(p)~=0 then return nil,'请停播并切回目标工程' end
 return modules.call(key,'plan',p,op,args or {})
end
function E.apply(p,key,op,args,expected)
 -- MCP 还会在 hub 核对用户本机授权、工程修订、参数、时效和二次确认。
 -- 即使测试程序直接进入此处，仍重新规划，禁止另一个标签页复用已核对的签名。
 local current,why=E.plan(p,key,op,args)
 if not current or (expected and current.signature~=expected) then return false,why or '编辑目标已改变，请重新预览' end
 return modules.call(key,'apply',p,op,args or {})
end
-- 只为正在试听、排练或读取音频的实例续帧。后台检查不能因切页或切工程而漏掉收尾。
local services={'patterns','arrange','finish'}
local function busy(v,p) return v and v.tick and (not v.busy or v.busy(p)) end
-- 发出播放命令到宿主返回播放位之间可能隔一帧。此时的临时光标也不能作为普通停播位置入稿。
function E.auditioning(p)
 return busy(modules.peek('patterns'),p) or busy(modules.peek('arrange'),p) or false
end
function E.tick(p)
 for _,id in ipairs(services) do
  local v=modules.peek(id)
  if busy(v,p) then modules.call(id,'tick',p) end
 end
end
function E.status(p)
 local s=E.sessions[p]
 local visible=s and s.visible==true or false
 local out=modules.status(function(id,v) return (visible and group[s.page]==id) or busy(v,p) end)
 out.visible=visible;out.page=s and s.page
 return out
end
function E.close() modules.close() end
local function leave(page)
 -- 折叠、关闭及切换模块都收尾。由编曲模块判别走带所有权，不能对用户启动的回放发停止。
 local a=modules.peek('arrange')
 if page~='arrange' and page~='detail' and a and busy(a) then modules.call('arrange','shutdown') end
 local f=modules.peek('finish')
 if page~='mix' and f and f.busy and f.busy() then modules.call('finish','stopPreview') end
 local m=modules.peek('patterns')
 if page~='patterns' and m and m.release and busy(m) then modules.call('patterns','release') end
end
-- 电子空间的「定位」与创作、混音页指向同一批记录，过滤和展开状态各自保存。
local journal
function E.records(ui,p,view,key)
 journal=journal or load('ElectronicJournal',C)
 return journal.draw(ui,p,view,key)
end
-- 乐段、编曲等页共享一个折叠输入框。打开它不抢走播放头，不启动音频分析或切到另一页。
-- 当前草稿跨页保留类别。M 只在面板聚焦且输入法不占用时响应，空回听以外均需显式提交。
function E.capture(...)
 journal=journal or load('ElectronicJournal',C)
 return journal.capture(...)
end
-- 侧栏和折叠输入框是同一草稿的两个入口。只在第一字之前更新建议类型，不让切页替作者改分类。
function E.quick(ui,p,default)
 if not inputs[p] then
  local d=M.drafts and M.drafts.get(p,'jot')
  inputs[p]={text=''}
  if type(d)=='table' and d.version==1 and type(d.text)=='string' then
   inputs[p].text=d.text
   if C.number(d.when,0,8640000) then inputs[p].when=d.when end
   if d.kind=='cue' or d.kind=='review' or d.kind=='todo' or d.kind=='idea' then inputs[p].kind=d.kind end
  end
 end
 local j=inputs[p]
 if j.text=='' or not j.kind then
  j.kind=default
 end
 if E.capture(ui,p,j,'text','when',j.kind,false) then
  if M.drafts then
   local ok,why=M.drafts.put(p,'jot',{version=1,text=j.text,when=j.when,kind=j.kind})
   if not ok then ui.msg(why) end
  end
 end
end
local function jot(ui,p,s)
 local inline=s.page=='finish' or s.page=='idea' or s.page=='sound'
 if inline then return end
 if ui.flow('记一下 · M',s.jotOpen,'记录灵感、待办或当前轨的节拍定位') or ui.markNow then
  s.jotOpen=ui.markNow or not s.jotOpen
 end
 if not s.jotOpen then return end
 E.quick(ui,p,s.page=='mix' and 'review' or s.page=='write' and 'idea' or 'todo')
 ui.I.Separator(ui.c)
end
function E.window(ui,p,enabled)
 local s=E.sessions[p]
 if not s or not s.show or not enabled then
  if s then s.visible=false end
  leave();return
 end
 local I,c,pal=ui.I,ui.c,ui.pal
 -- 载入字体/切换主题时，宿主同一绘制帧可能执行两次 defer。ImGui 对第二次同名 Begin
 -- 采用追加布局，导致第二组导航接到前一次子页末端。按上下文帧号去重并保留真实可见状态。
 if r.ImGui_GetFrameCount then
  local frame=I.GetFrameCount(c)
  if s.drawnFrame==frame then return end
  s.drawnFrame=frame
 end
 s.visible=false
 ui.state=s
 -- 只由本地按钮请求切页。「送往编曲」在落地与选择成功后才执行这里。
 ui.gotoPage=function(id) navigate(s,id) end
 ui.msg=function(m) s.message=tostring(m or '');s.untilAt=r.time_precise()+5 end
 local line=I.GetTextLineHeight(c)
 I.SetNextWindowSize(c,line*45,line*33,I.Cond_FirstUseEver())
 if s.raise then I.SetNextWindowFocus(c);s.raise=nil end
 local visible,open=I.Begin(c,'安格尔  ·  电子制作###angelElectronic',true)
 s.show=open
 if not visible then leave();return end
 s.visible=open
 ui.skin.bind(ui)
 ui.records=E.records
 ui.capture=E.capture
 if s.offer then
  if ui.flow('返回 '..C.clock(s.resume),false,'仅移动编辑光标，保留当前选区') and r.GetPlayStateEx(p)==0 then
   r.SetEditCurPos2(p,s.resume,true,false);s.offer=nil
  end
  if ui.flow('留在当前位置') then s.offer=nil end
  I.Separator(c)
 end
 -- 快捷键只在本窗口有焦点且没有任何活动输入时生效。完全保留编排区、钢琴窗及中文输入法的键位。
 local scoped=I.IsWindowFocused(c,I.FocusedFlags_RootAndChildWindows()) and
  not I.IsAnyItemActive(c) and I.GetKeyMods(c)==0
 ui.markNow=false
 if scoped then
  for i,page in ipairs(pages) do
   if I.IsKeyPressed(c,I['Key_'..i](),false) then navigate(s,page[1]) end
  end
  ui.markNow=I.IsKeyPressed(c,I.Key_M(),false)
 end
 navigation(ui,s,line)
 -- 反馈留在电子面板内。长消息允许换行，避免覆盖底部的输入或确认键。
 if (s.untilAt or 0)>r.time_precise() then
  ui.skin.caption(s.message,pal.gold)
 elseif r.GetPlayStateEx(p)&4==4 then ui.text('录音中 · 工程编辑已锁定',pal.accent_text)
 else
  local a,b=r.GetSet_LoopTimeRange2(p,false,false,0,0,false)
  local stamp=b>a and ('选区 '..C.clock(a)..' – '..C.clock(b)) or '光标 '..C.clock(r.GetCursorPositionEx(p))
  ui.text(stamp..'    ·    '..r.CountSelectedTracks(p)..' 轨    '..r.CountSelectedMediaItems(p)..' 片段',pal.sub)
 end
 I.Separator(c)
 -- 不同页的滚动、输入焦点与控件 ID 隔离。切到宽矩阵不会继承长清单底部的滚动值。
 if I.BeginChild(c,'##eBody'..s.page,0,0) then
  local page=s.page
  jot(ui,p,s)
  local key=group[page]
  local component,why=modules.get(key)
  if component then
   local arg=key=='song' and page or page=='detail' or page=='finish'
   local _,err=modules.call(key,'draw',ui,p,arg)
   if not modules.peek(key) then why=err end
  end
  if why then I.TextWrapped(c,why);if ui.flow('重新加载') then modules.retry(key) end end
  I.EndChild(c)
 end
 -- 离开混音时只停本面板借用的 SWS 预听，绝不打断用户工程的走带和其他采样预听。
 -- 图形窗口布局由 ReaImGui 自己记忆。这里只存最后一页和停播光标，不能恢复监听或播放。
 if M.drafts and not s.offer and r.GetPlayStateEx(p)==0 and not E.auditioning(p) and
   (s.lastPage~=s.page or not open or r.time_precise()>=(s.sampleAt or 0)) then
  s.sampleAt=r.time_precise()+1
  local pos=r.GetCursorPositionEx(p)
  if s.resume~=pos or s.lastPage~=s.page then
   s.resume=pos;s.lastPage=s.page
   local ok,why=M.drafts.put(p,'workspace',{version=1,position=pos,page=s.page})
   if not ok then ui.msg(why) end
  end
 end
 leave(open and s.page or nil)
 I.End(c)
end
return E
