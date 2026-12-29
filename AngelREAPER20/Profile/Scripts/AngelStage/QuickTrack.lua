-- 安格尔掌机 · 点「新轨道」时才载入。只枚举本配置的轨道模板，固定/最近记录写 ExtState。
-- 模板由宿主原生命令导入，不拆改 FX 或路由；工作区原有管弦等专门向导仍可直接进入。
local r=reaper
local ns='Angel.Stage.QuickTracks'
local function label(name)
  -- gfx 把 | 解释为分隔、>< 解释为子菜单，不能让文件名改变索引映射。
  return name:gsub('[<>|%c]',' '):gsub('^[#!]+','')
end

-- 限制扫描层数以避开子目录联接环。记录只认本次扫描中出现的相对文件名。
local function catalog(root)
  local names,files={},{}
  local budget=128
  local function visit(sub,depth)
    budget=budget-1
    local folder=(root..sub):sub(1,-2)
    for i=0,2047 do
      local f=r.EnumerateFiles(folder,i)
      if not f then break end
      if f:lower():match('%.rtracktemplate$') then
        local key=sub..f
        files[key]=root..key
        names[#names+1]=key
      end
    end
    if depth>=4 then return end
    for i=0,127 do
      local path=r.EnumerateSubdirectories(folder,i)
      if not path or budget<=0 then break end
      if path~='.' and path~='..' then visit(sub..path..'/',depth+1) end
    end
  end
  visit('',0)
  table.sort(names)
  return names,files
end
local function readList(k,files)
  local a={}
  for name in r.GetExtState(ns,k):gmatch('[^|]+') do
    if files[name] then a[#a+1]=name end
  end
  return a
end
local function remember(k,a,name,limit,toggle)
  local seen=false
  for i=#a,1,-1 do
    if a[i]==name then table.remove(a,i);seen=true end
  end
  if not toggle or not seen then table.insert(a,1,name) end
  while #a>limit do table.remove(a) end
  r.SetExtState(ns,k,table.concat(a,'|'),true)
end
return function(menu,notice)
  local p=r.EnumProjects(-1,'')
  local function ready()
    if r.EnumProjects(-1,'')==p and r.GetPlayStateEx(p)&4==0 then return true end
    notice('工程已切换或正在录音')
  end
  -- MIDI 输入设为所有设备和通道；不自动待录、开监听，避免误录和反馈。
  local function create(name,midi)
    if not ready() then return end
    local n=r.CountTracks(p)
    r.Undo_BeginBlock2(p)
    r.InsertTrackAtIndex(n,true)
    local tr=r.GetTrack(p,n)
    if tr then
      r.GetSetMediaTrackInfo_String(tr,'P_NAME',name,true)
      if midi then r.SetMediaTrackInfo_Value(tr,'I_RECINPUT',4096+63*32) end
      r.SetMediaTrackInfo_Value(tr,'I_RECARM',0)
      r.SetOnlyTrackSelected(tr)
      r.TrackList_AdjustWindows(false)
    else notice('未能新建轨道') end
    r.Undo_EndBlock2(p,'安格尔 · 新建'..name,-1)
  end
  local names,files=catalog(r.GetResourcePath()..'/TrackTemplates/')
  local pinned,recent=readList('pin',files),readList('recent',files)
  local function template(name)
    if not ready() or not r.file_exists(files[name]) then return notice('预设已不可用') end
    local count=r.CountTracks(p)
    r.Main_openProject(files[name])
    if p==r.EnumProjects(-1,'') and count<r.CountTracks(p) then
      remember('recent',recent,name,3)
    end
  end
  local show=function(name) return label(name:gsub('%.[^.]+$','')) end
  local function more(pin)
    local rows={}
    for _,name in ipairs(names) do
      local title=show(name)
      if pin then
        local on=false
        for _,v in ipairs(pinned) do if v==name then on=true end end
        rows[#rows+1]={(on and '取消固定 · ' or '固定 · ')..title,function()
          if not on and #pinned>=4 then return notice('最多固定四项，请先取消一项') end
          remember('pin',pinned,name,4,true)
        end}
      else rows[#rows+1]={title,function() template(name) end} end
    end
    menu(rows)
  end
  local rows={{'空白音频轨',function() create('音频') end},
    {'MIDI 乐器轨',function() create('乐器 MIDI',true) end},
    {'采样轨',function() create('采样') end},
    {'当前工作区向导…',function()
      if ready() then dofile(r.GetResourcePath()..'/Scripts/AngelWorkspace/NewTrack.lua') end
    end}}
  local marked={}
  for i,list in ipairs{pinned,recent} do
    for _,name in ipairs(list) do
      if not marked[name] then
        rows[#rows+1]={(i==1 and '固定 · ' or '最近 · ')..show(name),function() template(name) end}
        marked[name]=true
      end
    end
  end
  if #names>0 then
    rows[#rows+1]={'全部轨道预设…',function() more(false) end}
    rows[#rows+1]={'管理固定预设…',function() more(true) end}
  end
  menu(rows)
end
