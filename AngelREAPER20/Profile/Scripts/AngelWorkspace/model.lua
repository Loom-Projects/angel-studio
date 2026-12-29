local r=reaper
local M={root=r.GetResourcePath():gsub('\\','/'),ns='AngelWorkspace2'}
M.dir=M.root..'/Scripts/AngelWorkspace/'
M.data=M.root..'/AngelData/'
function M.read(file)
 local f=io.open(file,'rb');if not f then return end
 local data=f:read('*a');f:close();return data
end
function M.norm(s) return (s or ''):gsub('\\','/'):lower() end
function M.file(s) return s and s:match('[^/\\]+$') or '' end
function M.name(path) return M.file(path):gsub('%.[rR][pP][pP]$','') end
function M.settings(k,v)
 if v~=nil then r.SetExtState(M.ns,k,tostring(v),true) end
 return r.GetExtState(M.ns,k)
end
function M.enc(s) return (tostring(s or ''):gsub('[%%\r\n\t|]',function(c)return ('%%%02X'):format(c:byte()) end)) end
function M.dec(s) return ((s or ''):gsub('%%(%x%x)',function(x)return string.char(tonumber(x,16)) end)) end
function M.get(p,k) local _,s=r.GetProjExtState(p,M.ns,k);return s end
function M.set(p,k,v)
 if M.get(p,k)==v then return end
 r.SetProjExtState(p,M.ns,k,v)
 assert(M.get(p,k)==v,'工程状态回读失败')
 r.MarkProjectDirty(p)
end
function M.config()
 local parse=dofile(M.dir..'json.lua')
 local root=M.data..'Workspaces/'
 local list,all,done={},{},{}
 for i=0,63 do
  local file=r.EnumerateFiles(root,i)
  if not file then break end
  if file:match('%.json$') then
   local raw=assert(M.read(root..file));assert(#raw<65536)
   local a=parse(raw:gsub('^\239\187\191',''))
   assert(a.schema==1 and type(a.id)=='string' and a.id:match('^[%w_-]+$') and not all[a.id],file..' ID 或版本有误')
   all[a.id]=a
  end
 end
 local function resolve(id,seen)
  if done[id] then return done[id] end
  assert(not seen[id],'配置继承循环');seen[id]=true
  local a=assert(all[id],'缺少基础配置 '..id)
  local b=a.extends and resolve(a.extends,seen) or {}
  local x={}
  for k,v in pairs(b) do x[k]=v end
  for k,v in pairs(a) do x[k]=v end
  x.dock={}
  for _,slot in ipairs({'top','left','right','bottom'}) do
   local arr=(a.dock or {})[slot] or (b.dock or {})[slot]
   assert(type(arr)=='table',id..' Dock 错误')
   for _,n in ipairs(arr) do assert(type(n)=='string') end
   x.dock[slot]=arr
  end
  if x.listed then
   assert(type(x.name)=='string' and type(x.templates)=='table',id..' 缺少名称或模板')
   for _,s in ipairs(x.templates) do assert(type(s)=='string' and not s:find('[/\\:*?"<>|]') and not s:find('%.%.',1),id..' 模板名错误') end
   list[#list+1]=x
  end
  done[id]=x;return x
 end
 local rank={electronic=1,pop=2,orchestra=3,film=4,video=5,game=6}
 for id in pairs(all) do resolve(id,{}) end
 table.sort(list,function(a,b) return (rank[a.id] or 99)<(rank[b.id] or 99) end)
 assert(#list>0,'没有工作空间')
 return list,done
end
function M.lookup(p,guid)
 for i=0,r.CountTracks(p)-1 do local tr=r.GetTrack(p,i);if r.GetTrackGUID(tr)==guid then return tr end end
end
function M.note(p,tr)
 local g=r.GetTrackGUID(tr)
 local src=M.get(p,'src'..g)
 local sws=r.APIExists('NF_GetSWSTrackNotes') and r.APIExists('NF_SetSWSTrackNotes')
 local _,ext=r.GetSetMediaTrackInfo_String(tr,'P_EXT:AngelNotesText','',false)
 if src=='local' or (src=='' and ext~='') then return ext,'local' end
 if sws then return r.NF_GetSWSTrackNotes(tr) or '','sws' end
 if src=='sws' then return '缺少 SWS，正文已保护。','locked' end
 return ext,'local'
end
function M.draft(p,tr)
 local g=r.GetTrackGUID(tr)
 local s,src=M.note(p,tr)
 local todo=M.get(p,'todo'..g)=='1'
 return {p=p,g=g,src=src,text=s,old=s,todo=todo,was=todo}
end
function M.commit(d)
 if d.text==d.old and d.todo==d.was then return true end
 if not r.ValidatePtr(d.p,'ReaProject*') then return false,'工程已关闭' end
 local tr=M.lookup(d.p,d.g)
 if not tr then return false,'原轨道已删除' end
 local now,src=M.note(d.p,tr)
 if src=='locked' or src~=d.src or now~=d.old or (M.get(d.p,'todo'..d.g)=='1')~=d.was then return false,'原文有变化，保留草稿' end
 if #d.text>16000 then return false,'正文不能超过 16000 字节' end
 r.Undo_BeginBlock2(d.p)
 local ok,err=pcall(function()
  if d.text~=d.old then
   if src=='sws' then r.NF_SetSWSTrackNotes(tr,d.text)
   else assert(r.GetSetMediaTrackInfo_String(tr,'P_EXT:AngelNotesText',d.text,true)) end
   local back=M.note(d.p,tr)
   if back:gsub('\r\n','\n')~=d.text:gsub('\r\n','\n') then
    if src=='sws' then r.NF_SetSWSTrackNotes(tr,d.old)
    else r.GetSetMediaTrackInfo_String(tr,'P_EXT:AngelNotesText',d.old,true) end
    error('正文回读不一致，已尝试恢复')
   end
   M.set(d.p,'src'..d.g,src);r.MarkProjectDirty(d.p);d.old=d.text
  end
  if d.todo~=d.was then M.set(d.p,'todo'..d.g,d.todo and '1' or '0');d.was=d.todo end
 end)
 r.Undo_EndBlock2(d.p,'安格尔 · 轨道笔记',-1)
 return ok,err
end
function M.mark(p,tr,id)
 local t=r.GetCursorPositionEx(p)
 local beat=not (id=='video' or id=='film' or id=='game')
 local position=beat and r.TimeMap2_timeToQN(p,t) or t
 local tag=r.GetTrackGUID(tr)..'|'..(beat and 'qn' or 'sec')..'|'..('%.16g'):format(position)
 M.set(p,'mark',tag)
end
function M.book(p)
 local g,typ,num=M.get(p,'mark'):match('^([^|]+)|(%a+)|(.+)$')
 if not g or not tonumber(num) then return end
 local tr=M.lookup(p,g);if not tr then return nil,'书签原轨已删除' end
 local t=typ=='qn' and r.TimeMap2_QNToTime(p,tonumber(num)) or tonumber(num)
 local _,name=r.GetTrackName(tr)
 local note=M.note(p,tr)
 local _,bar=r.TimeMap2_timeToBeats(p,t)
 return tr,t,(typ=='qn' and '第 '..(bar+1)..' 小节' or r.format_timestr_pos(t,'',5))..' · '..name,note
end
function M.jump(p)
 local tr,t=M.book(p);if not tr then return false,t or '此工程还没有书签' end
 if r.EnumProjects(-1,'')~=p then return false,'工程已切换' end
 r.SetOnlyTrackSelected(tr);r.Main_OnCommand(40913,0);r.SetEditCurPos2(p,t,true,false)
 return true
end
local session={}
function M.current(p)
 local key=tostring(p)
 local s=session[key] or r.GetExtState(M.ns,'tab'..key)
 return s~='' and s or M.get(p,'profile')
end
function M.use(p,id)
 session[tostring(p)]=id;r.SetExtState(M.ns,'tab'..tostring(p),id,false)
end
function M.forget(p)
 session[tostring(p)]=nil;r.DeleteExtState(M.ns,'tab'..tostring(p),false)
end
function M.addTrack(id)
 if r.GetPlayState()&4~=0 then return end
 -- 分享版不恢复第三方音源状态。管弦与影视新轨只设置名称，可用一次撤销移除。
 local names=({orchestra={'乐器'},film={'配乐'},pop={'主唱','歌声合成 MIDI','和声','伴奏'},electronic={'电子乐器','音频层','采样返回'},video={'配乐','对白','转场'},game={'起音层','主体层','尾音层'}})[id]
 if not names then return r.Main_OnCommand(40001,0) end
 local ok,name=r.GetUserInputs('安格尔 · 新轨道',1,'轨道名称',names[1])
 if not ok or name=='' or r.GetPlayState()&4~=0 then return end
 local i=r.CountTracks(0)
 r.Undo_BeginBlock()
 r.InsertTrackAtIndex(i,true)
 local tr=r.GetTrack(0,i)
 if tr then r.GetSetMediaTrackInfo_String(tr,'P_NAME',name,true);r.SetOnlyTrackSelected(tr) end
 r.Undo_EndBlock('安格尔 · 新建轨道',-1)
end
return M
