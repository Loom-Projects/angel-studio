-- Angel Grid 1.3 | optional REAPER host service. No audio in Lua.
-- Only manage a main Grid followed by our tagged FX / relay pairs.
local r=reaper
local R,W=r.gmem_read,r.gmem_write
r.gmem_attach('AngelGridPatch11')
local clock=r.time_precise
if math.abs(clock()-R(40000))<1.5 then return end
W(40000,clock())
local root,relay='AngelGrid/AngelGrid.jsfx','AngelGrid/AngelGridRelay.jsfx'
local function hub(n) return 1048576+(n-1)*589824 end
local function prop(t,k,key)
 local ok,v=r.TrackFX_GetNamedConfigParm(t,k,key)
 return ok and v or ''
end
local function param(t,k,i) return math.floor(r.TrackFX_GetParam(t,k,i)+.5) end
local function writeText(p,s)
 local n=math.min(92,#s)
 W(p,n)
 for j=1,n do W(p+j,s:byte(j)) end
end
local function kind(s) return s:match('^VST3i?:') and 3 or s:match('^VSTi?:') and 2 or s:match('^JS:') and 1 or 0 end
local catalog={}
local function scan()
 catalog={}
 local i=0
 while #catalog<10000 do
  local ok,name,id=r.EnumInstalledFX(i)
  if not ok then break end
  local ty=kind(name)
  if ty~=0 and not id:match('^AngelGrid[/\\]') and not name:match('^JS: Angel Grid') then
   local p=65536+#catalog*96
   catalog[#catalog+1]={name=name,id=id,ty=ty}
   W(p,ty) writeText(p+1,name)
  end
  i=i+1
 end
 W(40001,#catalog)
 W(40002,clock())
end
scan()
local function ident(t,x) return prop(t,x,'fx_ident'):gsub('\\','/') end
local function tag(t,x)
 local ok,name=r.TrackFX_GetFXName(t,x)
 return ok and tonumber(name:match('^AG11 %[(%d+)%] ')) or nil
end
local function pairsAt(t,k)
 local list={}
 local i=k+1
 while i+1<r.TrackFX_GetCount(t) do
  local slot=tag(t,i)
  if not slot or slot<1 or slot>28 or ident(t,i+1)~=relay or param(t,i+1,11)~=slot then break end
  list[#list+1]={slot=slot,fx=i}
  i=i+2
 end
 return list
end
local function locate(list,slot)
 for _,pair in ipairs(list) do if pair.slot==slot then return pair.fx end end
end
local function findRoots()
 local out={}
 for j=0,r.CountTracks(0)-1 do
  local t=r.GetTrack(0,j)
  for k=0,r.TrackFX_GetCount(t)-1 do
   if ident(t,k)==root then
    out[#out+1]={t=t,k=k,link=param(t,k,10),nonce=param(t,k,11),guid=r.TrackFX_GetFXGUID(t,k)}
   end
  end
 end
 return out
end
local function vacant(all)
 local busy={}
 for _,a in ipairs(all)do busy[a.link]=true end
 for j=1,12 do if not busy[j] then return j end end
end
-- AR is an opt-in local derivative of a self-contained JSFX. Keep the
-- original source and notices intact. Only substitute simple slider reads
-- in @sample. Changes computed by @slider cannot safely be moved there.
local function isAR(id) return id:match('^AngelGrid/AG13_[%x]+%.jsfx$') end
-- REAPER indexes JSFX parameters densely, even when slider63 follows
-- slider11. Find our private control by its name and keep it out of menus.
local arLink={}
local function connectAR(t,x,number)
 local id=ident(t,x)
 if not isAR(id) then return true end
 if not arLink[id] then
  for j=0,r.TrackFX_GetNumParams(t,x)-1 do
   local _,name=r.TrackFX_GetParamName(t,x,j)
   if name:find('Grid AR link',1,true) then arLink[id]=j break end
  end
 end
 local n=arLink[id]
 if n and param(t,x,n)~=number then r.TrackFX_SetParam(t,x,n,number) end
 return n and param(t,x,n)==number
end
local function adapter(id)
 if id:find('..',1,true) or id:find(':',1,true) or id:match('^[/\\]') then return end
 local folder=r.GetResourcePath()..'/Effects/'
 local file=io.open(folder..id,'rb')
 if not file then return end
 local src=file:read(1048577)
 file:close()
 if not src or #src>1048576 then return end
 src=src:gsub('\r\n','\n')
 local lower=src:lower()
 if lower:find('agarp13') or lower:find('gmem') or lower:find('\n%s*import%s')
    or lower:find('slider63') or lower:find('slider64') or lower:find('<%?') then return end
 local a,b=src:find('\n@sample[^\n]*\n')
 local first=src:find('\n@')
 if not b or not first or not lower:find('desc:',1,true) then return end
 local last=src:find('\n@',b) or #src+1
 local header,prefix=src:sub(1,first-1),src:sub(first,a-1)
 local body,tail=src:sub(b+1,last-1),src:sub(last)
 local block=([[
agarp13pos=0;
agarp13bus=floor(slider63/32);
agarp13h=1048576+(agarp13bus-1)*589824;
agarp13p=agarp13h+400+128*(slider63%%32);
agarp13on=agarp13bus>=1&&agarp13bus<=12&&gmem[agarp13h+1]>0&&gmem[agarp13h+2]==samplesblock;
]]):gsub('%%%%','%%')
 local line,used,ordinal='',0,0
 header=header:gsub('slider(%d+):([^\n]+)',function(num,desc)
  ordinal=ordinal+1
  local declaration='slider'..num..':'..desc
  local lo,hi=desc:match('^%s*[-%.%d]+%s*<%s*([%d%.%-]+)%s*,%s*([%d%.%-]+)%s*[,>]')
  local key='slider'..num
  local token='%f[%w_]'..key..'%f[^%w_]'
  if prefix:find(token) or tail:find(token) or not tonumber(lo) or not tonumber(hi) or desc:find('[{:]') or not body:find(token)
     or body:find(token..'%s*[%+%-%*/%%|&]?=') or tonumber(num)>62 then return declaration end
  used=used+1
  local ptr='agarp13s'..num
  block=block..ptr..'=-1;\n'
  line=line..('agarp13id==%d?%s=agarp13h+118000+agarp13k*samplesblock;\n'):format(70000+ordinal,ptr)
  body=body:gsub(token,'('..ptr..'>=0?('..lo..')+(('..hi..')-('..lo..'))*gmem['..ptr..'+agarp13pos]:'..key..')')
  return declaration..' [AR]'
 end)
 if used==0 or header:find('slider%d+:%s*[%a_][%w_]*=') then return end
 block=block..[[
agarp13on?(agarp13k=0;loop(8,
agarp13id=gmem[agarp13p+(agarp13k<2?98:100)+agarp13k];
]]..line..'agarp13k+=1;););\n'
 header=header:gsub('desc:','desc:AG13 AR · ',1)..'\noptions:gmem=AngelGridPatch11\nslider63:0<0,412,1>-Grid AR link\n'
 if prefix:find('\n@block') then
  prefix=(prefix..'\n'):gsub('(\n@block[^\n]*\n)',function(m)return m..block end,1)
 elseif tail:find('\n@block') then
  tail=(tail..'\n'):gsub('(\n@block[^\n]*\n)',function(m)return m..block end,1)
 else prefix=prefix..'\n@block\n'..block end
 local out=header..prefix..src:sub(a,b)..body..'\n;agarp13pos+=1;\n'..tail
 -- A stable name lets a reopened project load the same local version even
 -- after the underlying JSFX has been updated. Never overwrite an old file.
 local key=0
 for j=1,#out do key=(key*131+out:byte(j))&0xffffffff end
 local path=('AngelGrid/AG13_%08x.jsfx'):format(key)
 file=io.open(folder..path,'rb')
 if file then
  local same=file:read('a')==out
  file:close()
  return same and path or nil
 end
 file=io.open(folder..path,'wb')
 if not file then return end
 local good=file:write(out)
 if file:close() and good then return path end
end
-- Only populate unused extra pins. Keep all custom routings and never
-- shrink a track, even if the user removes the last sidechain cable.
local function mapAux(t,x)
 local _,ins,outs=r.TrackFX_GetIOSize(t,x)
 for side=0,1 do
  for i=2,math.min(side==0 and ins or outs,8)-1 do
   local lo,hi=r.TrackFX_GetPinMappings(t,x,side,i)
   if lo==0 and hi==0 then r.TrackFX_SetPinMappings(t,x,side,i,1<<i,0) end
  end
 end
end
local function multi(a)
 local t,k=a.t,a.k
 if param(t,k,21)~=1 then a.multi=nil return end
 if a.multi and r.GetMediaTrackInfo_Value(t,'I_NCHAN')>=8 then return end
 if r.GetMediaTrackInfo_Value(t,'I_NCHAN')<8 then r.SetMediaTrackInfo_Value(t,'I_NCHAN',8) end
 mapAux(t,k)
 for _,pair in ipairs(pairsAt(t,k)) do mapAux(t,pair.fx) mapAux(t,pair.fx+1) end
 a.multi=true
end
-- Slots 6/7 use the two cells before the old A/B mapping to keep the
-- last panel below h+4096, where the shared graph starts.
local function status(p,k) return p+(k<2 and 100 or k>=6 and 90 or 106)+k end
local bound={}
local function bind(a,n)
 local t,k=a.t,a.k
 if a.link~=n then
  r.TrackFX_SetParam(t,k,10,n)
  for _,item in ipairs(pairsAt(t,k))do r.TrackFX_SetParam(t,item.fx+1,10,n) end
  a.link=n
 end
 local h=hub(n)
 if bound[n]~=a.guid then
  bound[n]=a.guid
  W(h+330,0) W(h+350,0) W(h+353,0)
  for i=1,28 do local p=h+400+i*128 W(p,0) for k=0,7 do W(status(p,k),0) end end
 end
end
local function enable(t,k,on)
 if r.TrackFX_GetEnabled(t,k)~=on then r.TrackFX_SetEnabled(t,k,on) end
end
local function info(t,x,h,slot,on)
 local p=h+400+128*slot
 local nm=prop(t,x,'fx_name')
 local ty=kind(nm)
 local d=on and math.max(0,tonumber(prop(t,x,'pdc')) or 0) or 0
 if param(t,x+1,12)~=d then r.TrackFX_SetParam(t,x+1,12,d) end
 W(p+1,d) W(p+2,on and 1 or 0)
 if R(p)==0 then
  writeText(p+3,nm:gsub('^[^:]+:%s*',''):gsub('%s+%([^()]+%)$',''))
  W(p,ty==0 and 1 or ty)
 end
end
-- Publish a page of normalized host parameters to the requesting canvas.
local function params(t,x,nonce)
 local total=math.min(r.TrackFX_GetNumParams(t,x),65536)
 local start=math.floor(math.max(0,R(40106)))*224
 local count=math.min(224,math.max(0,total-start))
 local ar=isAR(ident(t,x))
 for i=0,count-1 do
  local p=1025600+i*96
  local ok,name=r.TrackFX_GetParamName(t,x,start+i)
  W(p,(ar and name:find('[AR]',1,true) and 70000 or 0)+start+i+1)
  if ar and (name=='' or name:find('Grid AR link',1,true)) then W(p,0) end
  W(p+1,r.TrackFX_GetParamNormalized(t,x,start+i))
  if name=='Bypass' or name=='Delta' then W(p,0) end
  writeText(p+2,ok and name or ('#'..(start+i+1)))
 end
 W(40107,count) W(40108,total) W(40109,nonce)
end
local links={}
local function set(t,x,p,v)
 return r.TrackFX_SetNamedConfigParm(t,x,p,tostring(v))
end
local function ours(t,x,s,knob)
 if prop(t,x,s..'plink.active')~='1' then return false end
 local src=tonumber(prop(t,x,s..'plink.effect'))
 local nr=tonumber(prop(t,x,s..'plink.param'))
 if not src or src<0 or nr~=13+knob then return false end
 local id=ident(t,src)
 return id==root or id==relay
end
local function link(t,x,h,slot,k,want)
 local key=r.TrackFX_GetFXGUID(t,x)..k
 local prev=links[key]
 local panel=h+400+slot*128
 local label=h+108000+(slot*8+k)*43
 local from=x-1
 if prev and prev.want==want and prev.from==from and prev.label==label and prev.source==r.TrackFX_GetFXGUID(t,from) and math.abs(R(status(panel,k)))==want then return end
 if prev and prev.want>0 and prev.want<70000 and prev.want~=want then
  local s='param.'..(prev.want-1)..'.'
  if ours(t,x,s,k) then
   set(t,x,s..'plink.active',0)
   if prop(t,x,s..'acs.active')~='1' and prop(t,x,s..'lfo.active')~='1' then set(t,x,s..'mod.active',0) end
  end
 end
 local success=true
 W(label,0)
 if want>=70000 then
  if want==80001 or want==80002 then writeText(label,want==80001 and 'AR Wet' or 'AR Gain')
  else
   local ok,name=r.TrackFX_GetParamName(t,x,want-70001)
   success=isAR(ident(t,x)) and ok and name:find('[AR]',1,true)
   if success then writeText(label,name:sub(1,41)) end
  end
 elseif want>0 then
  local idx=want-1
  local s='param.'..idx..'.'
  local ok,name=r.TrackFX_GetParamName(t,x,idx)
  if not ok or name=='Bypass' or name=='Delta' or (prop(t,x,s..'mod.active')=='1' and not ours(t,x,s,k)) then
   success=false
  else
   -- The source is normalized. REAPER stores the target's baseline in its
   -- native units (for example -64 rather than 0 on a +/-64 semitone JSFX).
   local _,minimum=r.TrackFX_GetParam(t,x,idx)
   if not ours(t,x,s,k) or tonumber(prop(t,x,s..'plink.effect'))~=from or tonumber(prop(t,x,s..'mod.baseline'))~=minimum then
    success=set(t,x,s..'mod.active',1) and set(t,x,s..'mod.baseline',minimum)
     and set(t,x,s..'plink.effect',from) and set(t,x,s..'plink.param',13+k)
     and set(t,x,s..'plink.scale',1) and set(t,x,s..'plink.offset',0)
     and set(t,x,s..'plink.active',1) and ours(t,x,s,k)
   end
   if success then writeText(label,name:sub(1,41)) end
  end
 end
 W(status(panel,k),success and want or -want)
 links[key]={want=want,from=from,label=label,source=r.TrackFX_GetFXGUID(t,from)}
end
local function sync(a)
 multi(a)
 local t,k,h=a.t,a.k,hub(a.link)
 local list=pairsAt(t,k)
 local n=math.floor(R(h+330))-1
 local mask=math.floor(R(h+350))
 local function fail() W(h+353,1) end
 if n>=0 and n<=16 then
  for j=1,n do
   local slot=R(h+330+j)
   local old=locate(list,slot)
   if not old then return fail() end
   local target=k+2*j-1
   if old>target then
    -- Move both items upward, preserving their GUIDs and plug-in state.
    r.TrackFX_CopyToTrack(t,old,t,target,true)
    r.TrackFX_CopyToTrack(t,old+1,t,target+1,true)
    list=pairsAt(t,k)
    if not list[j] or list[j].slot~=slot then return fail() end
   end
  end
 end
 local live={}
 for j,item in ipairs(list) do
  local x,slot=item.fx,item.slot
  live[slot]=true
  if n>=0 then
   local run=j<=n and r.TrackFX_GetEnabled(t,k)
   enable(t,x,run and (mask & (1 << (slot-1)))==0)
   enable(t,x+1,run)
  end
  info(t,x,h,slot,r.TrackFX_GetEnabled(t,x))
  if j<=n then
   connectAR(t,x,a.link*32+slot)
   for k=0,7 do
    local p=h+400+slot*128
    local want=math.floor(R(p+(k<2 and 98 or 100)+k))
    if want>0 or R(status(p,k))~=0 then link(t,x,h,slot,k,want) end
   end
  end
 end
 for slot=1,28 do if not live[slot] then W(h+400+slot*128,0) end end
 W(h+353,0)
end
local function add(a,c)
 if not c then return 0,2 end
 local t,k=a.t,a.k
 local list=pairsAt(t,k)
 local slot=1
 while locate(list,slot) do slot=slot+1 end
 if slot>28 then return 0,4 end
 local x=k+1+2*#list
 if c.ty==1 and R(40110)==1 then
  local generated=adapter(c.id)
  if not generated then return 0,6 end
  c={ty=1,id=generated}
 end
 local name=c.ty==1 and ('JS: '..c.id) or c.ty==2 and ('VST: '..c.id) or c.name
 if r.TrackFX_AddByName(t,name,false,-1000-x)~=x then return 0,2 end
 local actual=prop(t,x,'fx_name')
 local function undoNew() r.TrackFX_Delete(t,x) return 0,3 end
 if kind(actual)~=c.ty or (c.ty~=1 and actual~=c.name) or (c.ty==1 and ident(t,x)~=c.id:gsub('\\','/')) then return undoNew() end
 -- MIDI-only processors (including in_pin:none JSFX) have zero audio outputs.
 if not r.TrackFX_SetNamedConfigParm(t,x,'renamed_name',('AG11 [%d] '):format(slot)..actual) or tag(t,x)~=slot then return undoNew() end
 if r.TrackFX_AddByName(t,'JS: '..relay,false,-1001-x)~=x+1 then return undoNew() end
 if not connectAR(t,x,a.link*32+slot) then
  -- A failed local compilation must not leave a broken insert/relay pair.
  r.TrackFX_Delete(t,x+1) r.TrackFX_Delete(t,x)
  return 0,6
 end
 r.TrackFX_SetParam(t,x+1,10,a.link)
 r.TrackFX_SetParam(t,x+1,11,slot)
 -- Keep the new pair silent until the canvas publishes the topology.
 enable(t,x,false) enable(t,x+1,false)
 info(t,x,hub(a.link),slot,false)
 return slot,0
end
local function request(all,nonce)
 local op,slot=R(40101),R(40102)
 local newslot,err=0,1
 for _,a in ipairs(all) do
  if a.nonce==nonce and nonce>0 then
   local n=a.link>0 and a.link or vacant(all)
   if not n then err=5 break end
   bind(a,n)
   if op>0 then
    r.Undo_BeginBlock2(0)
    newslot,err=add(a,catalog[op])
    r.Undo_EndBlock2(0,'Angel Grid · 插入外部插件',2)
   elseif op==-3 then
    local x=locate(pairsAt(a.t,a.k),slot)
    if x then params(a.t,x,nonce) newslot,err=slot,0 end
   elseif op==-1 then
    local x=locate(pairsAt(a.t,a.k),slot)
    if x then r.TrackFX_Show(a.t,x,3) newslot,err=slot,0 end
   end
   break
  end
 end
 W(40104,newslot) W(40105,err) W(40103,nonce)
end
local lastProject
local standalone={}
local nextScan,lastState,lastUpdate,active=0,-1,0,{}
local function update()
 local now=clock()
 W(40000,now)
 local cmd=R(40100)
 if cmd~=0 and cmd~=R(40103) then
  if R(40101)==-2 then scan() W(40103,cmd)
  else request(findRoots(),cmd) end
  lastState=-1
 end
 if now>nextScan then
  nextScan=now+.35
  local change=r.GetProjectStateChangeCount(0)
  local proj=r.EnumProjects(-1,'')
  if change~=lastState or proj~=lastProject then
   lastProject=proj
   local all=findRoots()
   active={} standalone={}
   for _,a in ipairs(all) do
    if a.link==0 then standalone[#standalone+1]=a end
    if a.link>0 then
     local link=not active[a.link] and a.link or vacant(all)
     if link then bind(a,link) active[link]=a end
    end
   end
   lastState=change
  end
  -- A JSFX graph edit need not increment the project revision. Watch
  -- standalone instances as well, without rescanning the entire FX catalog.
  for _,a in ipairs(standalone) do
   if r.ValidatePtr2(0,a.t,'MediaTrack*') and r.TrackFX_GetFXGUID(a.t,a.k)==a.guid then multi(a) end
  end
 end
 if now-lastUpdate>.075 then
  lastUpdate=now
  for _,a in pairs(active) do
   if r.ValidatePtr2(0,a.t,'MediaTrack*') and r.TrackFX_GetFXGUID(a.t,a.k)==a.guid then sync(a) end
  end
 end
end
local function loop()
 local ok,msg=pcall(update)
 if not ok then
  r.ShowConsoleMsg('Angel Grid 1.3 | '..tostring(msg)..'\n')
  W(40000,0)
  return
 end
 r.defer(loop)
end
r.atexit(function()W(40000,0)end)
loop()
