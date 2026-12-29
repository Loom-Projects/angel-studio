local M=...
local r=reaper
local H={list={}}
function H.find(path)
 for i,v in ipairs(H.list) do if M.norm(v.path)==M.norm(path) then return v,i end end
end
function H.add(path,id)
 if path=='' or M.norm(path):find('/projecttemplates/',1,true) then return end
 local e,i=H.find(path)
 if i then table.remove(H.list,i) else e={path=path} end
 if id and id~='' then e.id=id end
 table.insert(H.list,1,e)
 return e
end
function H.save()
 local rows={}
 for i,e in ipairs(H.list) do
  if i<=60 or e.pin then
   rows[#rows+1]=table.concat({M.enc(e.path),M.enc(e.id),e.pin and '1' or '0',M.enc(e.title),M.enc(e.desc),M.enc(e.date)},'|')
  end
 end
 local file=M.data..'recent.tsv'
 local f=assert(io.open(file..'.new','wb'));assert(f:write(table.concat(rows,'\n')));assert(f:close())
 if r.file_exists(file) then os.remove(file..'.prev');assert(os.rename(file,file..'.prev')) end
 assert(os.rename(file..'.new',file))
end
local raw=M.read(M.data..'recent.tsv') or M.read(M.data..'recent.tsv.prev')
if raw then
 for row in raw:gmatch('[^\r\n]+') do
  local t={};for v in (row..'|'):gmatch('([^|]*)|') do t[#t+1]=M.dec(v) end
  if #t==6 then H.list[#H.list+1]={path=t[1],id=t[2],pin=t[3]=='1',title=t[4],desc=t[5],date=t[6]} end
 end
end
function H.refresh(p,path,id)
 local e=H.add(path,id);if not e then return end
 local tr,t,title,desc=M.book(p)
 if not tr or M.settings('private')=='1' or r.IsProjectDirty(p)~=0 then title='';desc='' end
 e.title=title;e.desc=(desc or ''):gsub('[\n\r]+',' ')
 local pos=utf8.offset(e.desc,81)
 if pos then e.desc=e.desc:sub(1,pos-1)..'…' end
 e.date=os.date('%Y-%m-%d %H:%M');H.save()
end
return H
