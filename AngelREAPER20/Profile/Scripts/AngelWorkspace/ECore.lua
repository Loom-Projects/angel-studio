-- 电子工作台共用的工程读写约束。入口 EStudio(M)，无后台监听、无共享剪贴板。
-- 歌曲与交付页把笔记放在主轨 P_EXT。它与普通轨道状态一起撤销，另存 RPP 后随工程走。
local M=...
local r=reaper
local C={}
function C.active(p)
 return p and r.EnumProjects(-1,'')==p and r.GetPlayStateEx(p)&4==0
end
function C.number(n,lo,hi)
 return type(n)=='number' and n>=lo and n<=hi
end
function C.int(n,lo,hi)
 return C.number(n,lo,hi) and n%1==0
end
function C.clean(s,max)
 if type(s)~='string' or not utf8.len(s) or utf8.len(s)>max or s:find('%z') then return end
 s=s:gsub('%c',' '):match('^%s*(.-)%s*$')
 if s~='' then return s end
end
function C.clock(pos)
 local t=math.floor(pos*10+0.5)
 return ('%02d:%02d.%d'):format(t//600,(t//10)%60,t%10)
end
-- 只在用户点下记录时取走带位置，避免输入长句时位置随着播放漂移。
function C.head(p)
 return math.max(0,r.GetPlayStateEx(p)&1==1 and r.GetPlayPositionEx(p) or r.GetCursorPositionEx(p))
end
function C.selected(p)
 local rows={}
 for i=0,math.min(r.CountSelectedTracks(p),128)-1 do
  local tr=r.GetSelectedTrack(p,i)
  local _,name=r.GetTrackName(tr)
  rows[#rows+1]={guid=r.GetTrackGUID(tr),name=name}
 end
 return rows
end
-- 存储使用与工程手记相同的百分号转义。原始制表符和换行不能越过一条笔记的边界。
function C.raw(p,key,value)
 local master=r.GetMasterTrack(p)
 local id='P_EXT:AngelElectronic1_'..key
 if value~=nil then
  assert(#value<=60000,'本页记录已满，请先归档')
  -- 删除最后一行时写空值会移除 P_EXT 键，7.86 返回 false。仅空值允许按后续回读判定成功。
  local ok=r.GetSetMediaTrackInfo_String(master,id,value,true)
  assert(ok or value=='','主轨记录写入失败')
 end
 local _,s=r.GetSetMediaTrackInfo_String(master,id,'',false)
 if value~=nil then assert((s or '')==value,'主轨记录回读不一致') end
 return s or ''
end
function C.notes(p,key)
 local rows={}
 for line in C.raw(p,key):gmatch('[^\n]+') do
  local pos,kind,done,body=line:match('^([%d%.]+)|(%a+)|([01])|(.*)$')
  if not pos or not tonumber(pos) then return rows,'未知的笔记格式，请先备份工程' end
  rows[#rows+1]={id=#rows+1,position=tonumber(pos),text=M.dec(body),done=done=='1',kind=kind}
 end
 return rows
end
-- UI、MCP 批量事务和跨页移动用同一容量判断。先编码两页再写，避免只移走了原记录。
function C.pack(rows)
 if #rows>256 then return nil,'已有 256 条记录，请先归档' end
 local data={}
 for i,x in ipairs(rows) do
  if not C.number(x.position,0,8640000) or type(x.kind)~='string' or not x.kind:match('^%a+$')
    or type(x.text)~='string' or not utf8.len(x.text) then return nil,'记录内容或时间无效' end
  data[i]=('%.7f|%s|%d|%s'):format(x.position,x.kind,x.done and 1 or 0,M.enc(x.text))
 end
 local value=table.concat(data,'\n')
 if #value>60000 then return nil,'本页字节数已满，请先归档' end
 return value
end
function C.store(p,key,rows)
 local data,why=C.pack(rows);assert(data,why)
 C.raw(p,key,data)
end
function C.room(p,key,position,kind,text)
 local rows,why=C.notes(p,key)
 if why then return nil,why end
 rows[#rows+1]={position=position,kind=kind,text=text}
 return C.pack(rows)
end
-- signature 仅用作二次比对。包含目标、选择及工程修订号，不与 UI 标题或用户可见路径混用。
function C.stamp(p,...)
 local fields={r.GetProjectStateChangeCount(p),...}
 for k,v in ipairs(fields) do fields[k]=M.enc(v) end
 return table.concat(fields,'|')
end
-- 只在本次操作确实改变工程且撤销栈顶匹配时回退，不能把上一个手动操作误撤销。
function C.write(p,title,fn,allowPlaying)
 if not C.active(p) or (not allowPlaying and r.GetPlayStateEx(p)~=0) then return false,'请停止走带并确认当前工程' end
 local label='安格尔 · '..title
 local rev=r.GetProjectStateChangeCount(p)
 r.Undo_BeginBlock2(p)
 r.PreventUIRefresh(1)
 local ok,why=pcall(fn)
 r.PreventUIRefresh(-1)
 r.Undo_EndBlock2(p,label,-1)
 if not ok and rev~=r.GetProjectStateChangeCount(p) and r.Undo_CanUndo2(p)==label then r.Undo_DoUndo2(p) end
 r.TrackList_AdjustWindows(false)
 r.UpdateArrange()
 if not ok then return false,tostring(why) end
 return true,title
end
-- 一次点按只添加一条，最多 256 条。错误格式和容量超限均不回写原记录。
function C.append(p,key,position,kind,text)
 local rows,why=C.notes(p,key)
 assert(not why,why)
 assert(#rows<256,'已有 256 条记录，请先归档')
 rows[#rows+1]={position=position,kind=kind,text=text}
 C.store(p,key,rows)
end
-- 输出到本机专用目录，复用原子落盘与唯一名称，绝不覆盖工程同名文件。
function C.export(p,key)
 local rows,why=C.notes(p,key)
 if why or #rows==0 then return false,why or '暂无记录' end
 local lines={'# 安格尔 · '..(key=='ideas' and '创作手记' or '回听清单'),' '}
 for _,row in ipairs(rows) do
  local flag=(key=='review' or row.kind=='todo') and (row.done and '[x] ' or '[ ] ') or ''
  lines[#lines+1]='- '..flag..C.clock(row.position)..'  '..row.text
 end
 local root=M.data..'ElectronicNotes/'
 local id,err=M.studio.unique(root,'.md',table.concat(lines,'\n'))
 if id and r.CF_ShellExecute then r.CF_ShellExecute(root) end
 return id~=nil,id and ('已导出 '..id..'.md') or err
end
return C
