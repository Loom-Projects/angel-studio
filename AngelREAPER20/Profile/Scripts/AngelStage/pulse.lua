-- 安格尔任务页。占用掌机已有 gfx 画布，避免新建窗口抢焦点。
-- 只在可见时读取进度。MCP 和主界面可处在不同的 ReaScript 状态，跨状态仅传短期 ID。
local r,g=reaper,gfx
local dir=r.GetResourcePath()..'/Scripts/AngelStage/'
local D=dofile(dir..'McpSkin.lua')
local P={active=false,scroll=0}
local base=r.GetResourcePath()..'/AngelDesk/'
local ns='Angel.Studio'
local function get(k)return r.GetExtState(ns,k)end
local function flag(k,v)r.SetExtState(ns,k,v,false)end
local function project()return tostring(r.EnumProjects(-1,''))end
local function slurp(path)
  local f=io.open(path,'rb');if not f then return '' end
  local v=f:read('a');f:close();return v or ''
end
local function put(path,data)
  local f=io.open(path,'wb')
  if not f then return false end
  local ok=f:write(data);f:close();return ok
end
-- 本地选择是唯一的文件输入。授权只保留到本次工程关闭或主动撤销，切换时清理路径。
function P.clear()
  for _,k in ipairs({'a','b'}) do os.remove(base..'audio-'..k..'.path') end
  flag('audioOwner','');flag('featuresOwner','')
end
function P.guard()
  local who=get('audioOwner')
  if who~='' and who~=project() then P.clear() end
  if get('featuresOwner')~='' and get('featuresOwner')~=project() then flag('featuresOwner','') end
end
function P.access()
  P.guard()
  return get('audioOwner')==project(),get('featuresOwner')==project()
end
local function choose(k)
  local p=project()
  local ok,path=r.GetUserFileNameForRead('','安格尔 · 允许当前工程本地分析 '..k:upper(),'')
  if not ok or project()~=p or not r.file_exists(path) then return end
  local ext=path:lower():match('%.(%w+)$')
  if not ({wav=true,flac=true,mp3=true,aiff=true,aif=true,m4a=true,ogg=true,opus=true,wv=true})[ext] then
    r.MB('请选择音频文件。','安格尔',0);return
  end
  if get('audioOwner')~=p then P.clear() end
  if put(base..'audio-'..k..'.path',path) then flag('audioOwner',p) end
end
-- 仅运行安装内的固定 CLI，耗时的解码和索引由其工作进程异步执行。
local function cli(action)
  local path=r.GetResourcePath()..'/Scripts/MarineMCP/'
  local cmd='"'..path..'.venv/Scripts/python.exe" -E -s -B -X utf8 "'..path..'angel_analysis.py" '..action
  if action:match('^start ') and action~='start index' then
    local _,file=r.EnumProjects(-1,'')
    if file~='' and not file:find('"',1,true) then cmd=cmd..' --project "'..file..'"' end
  end
  local raw=(r.ExecProcess(cmd,4500) or ''):gsub('\r','')
  return raw:match('^0\n(.*)') or '任务未启动，请检查音频授权与依赖。'
end
function P.audioMenu()
  local enabled,features=P.access()
  local function title(k)
    local path=enabled and slurp(base..'audio-'..k..'.path') or ''
    return ((path:match('[^/\\]+$') or '未选择'):gsub('[!#|<>]',' '))
  end
  local n=g.showmenu('授权 A　'..title('a')..'|授权 B　'..title('b')..'||分析 A|分析 B|对比 A 与 B|刷新采样索引|'
    ..(features and '!' or '')..'允许本工程采样特征分析|查看任务状态|取消最近任务|打开最近报告|撤销文件与特征授权')
  if n==1 or n==2 then choose(n==1 and 'a' or 'b')
  elseif n>=3 and n<=6 then
    if n<6 and not enabled then r.MB('请先选择授权音频。','安格尔',0);return end
    local reply=cli('start '..({'a','b','compare','index'})[n-2])
    if reply:find('job_id',1,true) then P.open() else r.MB(reply,'分析任务',0) end
  elseif n==7 then flag('featuresOwner',features and '' or project())
  elseif n==8 then r.MB(cli('summary'),'安格尔 · 分析进度',0)
  elseif n==9 then cli('cancel')
  elseif n==10 then
    local k=cli('latest'):match('"report_id":"([%w_%-]+)"')
    local path=k and base..'reports/analysis-'..k..'.html'
    if path and r.file_exists(path) and r.CF_ShellExecute then r.CF_ShellExecute(path)
    else r.MB('暂无可打开的本地分析报告。','安格尔',0) end
  elseif n==11 then P.clear() end
  P.refresh=0
end
function P.open()
  P.active=true;P.pressed=true;P.scroll=0;P.refresh=0
end
-- 撤销指令只给宿主动作标识。真正执行时还要核对属性旧值，并由用户再次确认。
function P.undo()
  local ids,labels={},{}
  if get('historyProject')==project() then
    for id,label in get('historyRows'):gmatch('(%x+)\t([^\n]+)') do
      ids[#ids+1]=id;labels[#labels+1]=(label:gsub('[|#!<>]',' '))
    end
  end
  if #ids==0 then r.MB('当前工程暂无可撤回的安格尔操作。原生批次请在任务页单独核对。','精准撤销',0);return end
  local n=g.showmenu(table.concat(labels,'|'))
  if ids[n] then flag('undoRequest',ids[n]) end
end
-- 原生扩展申明的撤销名称固定。只在明确位于栈顶、修订未变化时允许用户撤回这个批次。
function P.nativeUndo()
  local p=r.EnumProjects(-1,'')
  local title=r.Undo_CanUndo2(p) or ''
  local rev=r.GetProjectStateChangeCount(p)
  if not title:match('^MARINE MCP %- %d+ operation%(s%)$') then
    r.MB('当前撤销栈顶不是原生 MCP 批次。保留之后的手动操作。','安格尔',0);return
  end
  if r.MB('仅撤回当前工程栈顶的原生批次？\n'..title,'安格尔 · 原生批次',4)==6 and
    r.EnumProjects(-1,'')==p and (r.GetPlayStateEx(p)&4)==0 and r.GetProjectStateChangeCount(p)==rev and r.Undo_CanUndo2(p)==title then
    r.Undo_DoUndo2(p)
  end
end
local names={studio='工作台',health='工程体检',sync_plan='对齐预检',orchestra='管弦检查',status='连接状态',stage_apply='提交修改',stage_preview='单项预览',changes_preview='原生预览',
  changes_apply='原生批次',changes_status='原生状态',workflow_preview='批量预览',history='修改记录',undo_preview='撤销预览',
  workspace='工作区',project_get='工程概况',tracks_list='轨道',fx_list='效果链',audio_listen='试听',
  parameters='插件参数',long_audio='音频分析',samples='采样库',snapshot='工程快照',diagnose='混音诊断',batch='批量查询'}
local states={running='请求中',ok='完成',applied='已写入',previewed='已预览',cancelled='已取消',NOT_BOUND='未授权',READ_ONLY='只读拒写',STALE_PREVIEW='预览过期',UNDO_CONFLICT='属性已变'}
local function refresh()
  local rows={}
  for tm,k,status in slurp(base..'activity.tsv'):gmatch('(%d+)\tangel_([%w_]+)\t([%w_.%-]+)') do
    if status~='running' and #rows>0 and rows[#rows].op==k and rows[#rows].state=='running' then rows[#rows]=nil end
    rows[#rows+1]={op=k,time=os.date('%H:%M:%S',tonumber(tm)),state=status}
  end
  -- 进度和活动共用刷新节奏，避免在绘制每帧时打开文件。
  P.progress=slurp(base..'progress.tsv'):gsub('%c+$','')
  P.rows=rows
end
-- 使用目标窗口像素绘制并命中。文字按实际宽度截断，保留 UTF-8 字符边界。
function P.draw(now,ch,night,settings,hub)
  if ch==27 then P.active=false;return end
  if now>=(P.refresh or 0) then refresh();P.refresh=now+.6 end
  local w,h=g.w,g.h
  local s=D.scale(g)
  local c=night and D.night or D.day
  local pad=math.floor(16*s)
  local function box(x,y,b,t,tone)g.set(tone[1],tone[2],tone[3],1,0);g.rect(x,y,b,t,1)end
  local function label(txt,x,y,b,t,tone,weight)
    if b<8 or y+t>h then return end
    local size=D.font(weight and 15 or 14,t,s)
    g.setfont(weight and 14 or 13,D.face,size,weight and 98 or 0)
    txt=tostring(txt):gsub("[%c]"," ")
    local width,th=g.measurestr(txt)
    if width>b then
      -- 任务名包含中文和长状态时，按实际字宽二分截断。留不下省略号时不绘制越界文字。
      local lo,hi=0,utf8.len(txt) or 0
      if g.measurestr('…')>b then return end
      while lo<hi do
        local mid=(lo+hi+1)//2
        if g.measurestr(txt:sub(1,utf8.offset(txt,mid+1)-1)..'…')<=b then lo=mid else hi=mid-1 end
      end
      txt=lo==0 and '…' or txt:sub(1,utf8.offset(txt,lo+1)-1)..'…'
    end
    g.x,g.y=x,y+(t-th)//2;g.set(tone[1],tone[2],tone[3],1);g.drawstr(txt,0,x+b,y+t)
  end
  g.dest=-1;box(0,0,w,h,c.bg)
  local down=g.mouse_cap&1==1;local click=down and not P.pressed;P.pressed=down
  local cursor=32512
  local function button(txt,x,y,b,t,fn)
    local hot=g.mouse_x>=x and g.mouse_x<x+b and g.mouse_y>=y and g.mouse_y<y+t
    box(x,y,b,t,hot and c.hover or c.sheet)
    if hot then cursor=32649;box(x,y+t-2,b,2,c.accent) end
    label(txt,x+6*s,y,b-12*s,t,hot and c.accent or c.ink,true)
    if hot and click then g.x,g.y=x,y+t;fn();P.refresh=0 end
  end
  local mode=({off='未授权',read='只读',ask='逐批确认',auto='自动',lost='失联'})[hub.mode()] or '未连接'
  box(pad,pad,3,23*s,c.accent)
  label((w<490*s and 'AI 任务 · ' or 'ANGEL   /   AI 任务     ·     ')..mode,pad+12*s,pad,w-2*pad-115*s,24*s,c.ink,true)
  button('返回   Esc',w-pad-100*s,pad,100*s,26*s,function()P.active=false end)
  local cols=w>600*s and 5 or 3
  local tile=(w-2*pad+5)/cols
  local actions={{'精准撤销',P.undo},{'原生撤销',P.nativeUndo},{'分析与采样',P.audioMenu},{'权限',hub.menu},{'原生任务',function()local cmd=r.NamedCommandLookup('_MARINE_MCP_STATUS');if cmd>0 then r.Main_OnCommand(cmd,0) end end}}
  for i,v in ipairs(actions) do button(v[1],pad+((i-1)%cols)*tile,pad+38*s+((i-1)//cols)*36*s,tile-5,31*s,v[2]) end
  local top=pad+42*s+math.ceil(5/cols)*36*s
  local status=P.progress or ''
  local pct,desc=status:match('^(%d+)\t(.+)')
  local msg=desc or '按工程授权    /    本地历史仅记录工具与状态'
  label(msg,pad,top,w-2*pad,26*s,c.gold,false)
  top=top+28*s
  box(pad,top,w-2*pad,2,c.line)
  if pct then box(pad,top,math.min(1,tonumber(pct)/100)*(w-2*pad),2,c.gold) end
  top=top+6*s
  local rows=P.rows or {};local count=math.max(0,math.floor((h-top)/(30*s)))
  P.scroll=math.max(0,math.min(#rows-count,P.scroll-math.floor(g.mouse_wheel/120)));g.mouse_wheel=0
  if #rows==0 then label('等待 Codex 连接    ·    angel-studio-2',pad,top,w-pad*2,45*s,c.muted) end
  for i=1,count do
    local row=rows[#rows-P.scroll-i+1];if not row then break end
    local y=top+(i-1)*30*s
    if i%2==1 then box(pad,y,w-pad*2,29*s,c.sheet) end
    label(row.time,pad+7*s,y,86*s,29*s,c.muted)
    label(names[row.op] or row.op,pad+96*s,y,(w-pad*2-96*s)*.56,29*s,c.ink)
    local x=pad+96*s+(w-pad*2-96*s)*.57
    label(states[row.state] or row.state,x,y,w-pad-x-4,29*s,row.state=='ok' and c.muted or c.accent)
  end
  if g.setcursor then g.setcursor(cursor,'') end
  g.update()
end
-- 完整退出时撤销临时音频共享。工作台收起和切换布局不触发此清理。
function P.clearOnExit()
 if get('audioOwner')~='' or get('featuresOwner')~='' then P.clear() end
end
return P
