-- 安格尔 2.0 · 工程内的多书签和本机草稿。由 main.lua 初始化，无后台工程写入。
-- 轨道只存 GUID，乐曲以四分音符保存位置，画面与音效以秒保存。旧 mark 键继续供书房读取。
local M=...
local r=reaper
local J={root=M.data..'Drafts/'}
local function uid() return r.genGuid():gsub('[^%x]','') end
local function stamp() return os.date('%Y-%m-%d %H:%M:%S') end
-- 一行一条记录。转义规则与工程历史共用，保留中文、制表符、换行和竖线。
function J.join(row)
 local a={}
 for i,v in ipairs(row)do a[i]=M.enc(v) end
 return table.concat(a,'|')
end
function J.split(line)
 local a={}
 for v in (line..'|'):gmatch('([^|]*)|') do a[#a+1]=M.dec(v) end
 return a
end
function J.active(p) return p and r.EnumProjects(-1,'')==p and r.GetPlayStateEx(p)&4==0 end
-- 发布方式只创建带随机 ID 的新文件。写失败时绝不删除上一版，Windows 不依赖同名覆盖。
function J.unique(dir,ext,body)
 r.RecursiveCreateDirectory(dir,0)
 local id=uid()
 local path=dir..id..ext
 if id=='' or r.file_exists(path) then return nil,'文件标识重复' end
 local f,why=io.open(path..'.part','wb')
 if not f then return nil,why end
 local ok=f:write(body)
 local closed=f:close()
 if not ok or not closed or not os.rename(path..'.part',path) then
  os.remove(path..'.part')
  return nil,'磁盘空间或写入权限不足，已保留上一版'
 end
 return id
end
-- 名称从工程指针回查，避免切标签时把 A 工程的草稿标成 B。未保存工程保留独立会话编号。
function J.source(p)
 if not p or not r.ValidatePtr(p,'ReaProject*') then return '' end
 local cur,path=r.EnumProjects(-1,'')
 if cur==p then return path or '' end
 for i=0,1023 do
  local q,s=r.EnumProjects(i,'')
  if not q then break end
  if q==p then return s or '' end
 end
 return ''
end
-- 正文首次变动后最多每两秒写一次。每次关闭编辑器强制落盘，保留每个编辑会话最后一个完整版本。
function J.protect(d,force)
 if not d or d.src=='locked' then return true end
 local changed=d.g and (d.old~=d.text or d.todo~=d.was) or (d.key and M.enc(d.text)~=d.prev)
 if not changed and not d.dirtyDraft then return true end
 local now=r.time_precise()
 if not force and now<(d.nextDraft or 0) then return true end
 if d.text==d.archiveText and d.todo==d.archiveTodo then return true end
 d.nextDraft=now+2
 d.source=d.source or J.source(d.p)
 local row=J.join({stamp(),d.source,d.g or '',d.key or '',d.todo and '1' or '0',d.text})
 local id,why=J.unique(J.root,'.draft',row)
 if not id then return false,why end
 local prior=d.archive
 d.archive=id; d.archiveText=d.text;d.archiveTodo=d.todo;d.dirtyDraft=nil
 if prior and prior:match('^%x+$') then os.remove(J.root..prior..'.draft') end
 return true
end
-- 只从专用目录读取新格式，兼容旧版残留的 sheet-/draft- 文本。路径未知的稿件仅允许复制。
function J.drafts(p,all)
 local src=J.source(p)
 local out={}
 for _,dir in ipairs({J.root,M.data}) do
  r.EnumerateFiles(dir,-1)
  for i=0,8191 do
   local f=r.EnumerateFiles(dir,i)
   if not f then break end
   if dir==J.root and f:match('^%x+%.draft$') then
    local row=J.split(M.read(dir..f) or '')
    if #row==6 and (all or src~='' and M.norm(row[2])==M.norm(src)) then
     out[#out+1]={date=row[1],source=row[2],g=row[3],key=row[4],todo=row[5]=='1',text=row[6]}
    end
   elseif dir==M.data and all and (f:match('^draft%-.+%.txt$') or f:match('^sheet%-.+%.txt$')) then
    out[#out+1]={date='旧稿',source=f,text=M.read(dir..f) or ''}
   end
  end
 end
 table.sort(out,function(a,b)return a.date>b.date end)
 return out
end
-- 清单写入前进行单行校验，过长标题拒绝写入。以完整回读验证避免 REAPER 扩展状态截断。
local function save(p,key,value,label)
 if not J.active(p) then return false,'工程已切换或正在录音' end
 local old=M.get(p,key)
 if old==value then return true end
 r.Undo_BeginBlock2(p)
 local ok,why=pcall(M.set,p,key,value)
 if not ok then pcall(M.set,p,key,old) end
 r.Undo_EndBlock2(p,'安格尔 · '..label,-1)
 return ok,why
end
function J.list(p)
 local out={}
 for id in M.get(p,'cue_index'):gmatch('%x+') do
  local a=J.split(M.get(p,'cue_'..id))
  local t=tonumber(a[3])
  if #a==8 and t and t>=0 and t<1e10 then
   local time=a[2]=='qn' and r.TimeMap2_QNToTime(p,t) or t
   out[#out+1]={id=id,guid=a[1],unit=a[2],pos=t,time=time,kind=a[4],title=a[5],done=a[6]=='1',item=a[7],space=a[8]}
  end
 end
 table.sort(out,function(a,b)return a.time<b.time end)
 return out
end
function J.row(q)
 return J.join({q.guid,q.unit,('%.16g'):format(q.pos),q.kind,q.title,q.done and '1' or '0',q.item,q.space})
end
-- 只在用户提交时绑定当前轨及可选的同轨片段。不修改原生标记、区域或 MIDI。
function J.add(p,space,kind,title,at)
 if not J.active(p) or not title:find('%S') or #title>1400 then return false,'请停止录音并填写简短内容' end
 local index=M.get(p,'cue_index')
 if #index>14000 then return false,'请先整理旧记录' end
 local tr=r.GetSelectedTrack(p,0)
 local it=r.GetSelectedMediaItem(p,0)
 local item=''
 if it and r.GetMediaItemTrack(it)==tr then item=select(2,r.GetSetMediaItemInfo_String(it,'GUID','',false)) end
 local t=at or r.GetCursorPositionEx(p)
 local beat=space=='electronic' or space=='orchestra' or space=='pop'
 local q={id=uid(),guid=tr and r.GetTrackGUID(tr) or '',unit=beat and 'qn' or 'sec',pos=beat and r.TimeMap2_timeToQN(p,t) or t,
          kind=kind,title=title,item=item,space=space or ''}
 r.Undo_BeginBlock2(p)
 local ok,why=pcall(function()
  M.set(p,'cue_'..q.id,J.row(q))
  M.set(p,'cue_index',index..q.id..' ')
 end)
 if not ok then pcall(M.set,p,'cue_index',index);pcall(M.set,p,'cue_'..q.id,'') end
 r.Undo_EndBlock2(p,'安格尔 · 记录'..kind,-1)
 return ok,why
end
function J.toggle(p,q)
 q.done=not q.done
 return save(p,'cue_'..q.id,J.row(q),'切换待办')
end
function J.remove(p,q)
 -- 隐去索引以保留撤销链，不重用已删除记录的 ID。
 return save(p,'cue_index',(M.get(p,'cue_index'):gsub(q.id..' ','')),'移除定位点')
end
function J.jump(p,q)
 if not J.active(p) then return false,'请停止录音再定位' end
 local tr=q.guid~='' and M.lookup(p,q.guid)
 if tr then
  r.SetOnlyTrackSelected(tr);r.Main_OnCommand(40913,0)
  if q.item~='' then
   for i=0,r.CountTrackMediaItems(tr)-1 do
    local it=r.GetTrackMediaItem(tr,i)
    local _,id=r.GetSetMediaItemInfo_String(it,'GUID','',false)
    if id==q.item then r.SelectAllMediaItems(p,false);r.SetMediaItemSelected(it,true);r.UpdateArrange();break end
   end
  end
 end
 r.SetEditCurPos2(p,q.time,true,false)
 if not tr and q.guid~='' then return false,'原轨已删除，已按时间定位' end
 return true
end
return J
