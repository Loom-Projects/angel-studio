-- Fixed startup script for a disposable offline instance. No bridge, no
-- arbitrary actions. Use the host planner and writer on a fresh copy per round.
local r=reaper
local root=r.GetResourcePath():gsub("\\","/").."/"
if not root:match("/MarineMCP/Render%-%x+/$") then return end
local project=root.."snapshot.rpp"
local function evaluate(request,renderCopy)
local reader=(function()
-- Read-only REAPER helpers. Built into both the deck and the optional query Action.
-- No gfx, project writes, service state, or module-level host access.
local r=reaper
local floor=math.floor
local function get_tr_num(tr, key, def)
  if not tr or not reaper.GetMediaTrackInfo_Value then return def end
  local ok, v = pcall(reaper.GetMediaTrackInfo_Value, tr, key)
  if ok and v ~= nil then return v end
  return def
end

local function guidOf(t) return t and r.GetTrackGUID and r.GetTrackGUID(t) or nil end
local function channelOffset(v)
  if type(v)~="number" or v~=v or v<0 or v~=floor(v) then return 0 end
  v=floor(v%1024)
  if v>=2 then return v end
  return 0
end
local function sendOffset(tr,cat,idx,key)
  if not r.GetTrackSendInfo_Value then return 0 end
  local ok,v=pcall(r.GetTrackSendInfo_Value,tr,cat,idx,key)
  if not ok then return 0 end
  return channelOffset(v)
end
local function pairName(off) return (off+1).."/"..(off+2) end

local function guid(tr) return guidOf(tr) or "" end
local function name(tr)
  if not tr then return "" end
  local _,s=r.GetSetMediaTrackInfo_String(tr,"P_NAME","",false)
  return s~="" and s or ("TR "..floor(get_tr_num(tr,"IP_TRACKNUMBER",0)))
end
local function sendSide(tr,kind,idx)
  if kind~=0 and kind~=-1 then return 0 end
  local off=sendOffset(tr,kind,idx,"I_DSTCHAN")
  if off>=2 then return off end
  return sendOffset(tr,kind,idx,"I_SRCCHAN")
end

local function modeName(mode)
  if mode==0 then return "POST" end
  if mode==3 then return "PRE" end
  if mode==1 then return "PRE-FX" end
  if mode==2 then return "POST-FX" end
  if mode==8 then return "PRE-RCV" end
  return "MODE "..tostring(mode)
end
-- Used by both the panel and the non-writing preview. The panel translates
-- these findings into its existing notices. No action or UI state is needed.
local WRITE_MODES={[2]=true,[3]=true,[4]=true}
local function routeWriteBlocked(tr,number)
  if (r.GetPlayState()&4)~=0 then return "RECORDING" end
  if r.GetGlobalAutomationOverride then
    local g=r.GetGlobalAutomationOverride()
    if WRITE_MODES[g] then return "AUTOMATION WRITE" end
    if g>=0 then return nil end
  end
  if tr and WRITE_MODES[(number or get_tr_num)(tr,"I_AUTOMODE",0)] then return "AUTOMATION WRITE" end
  return nil
end

local function requiredChannels(current,dstChan)
  local n=math.max(current,dstChan+2)
  return n+n%2
end

-- Find a path back to the proposed source, including enabled parent sends.
-- Record predecessors so a headless caller can explain the exact cycle.
local function feedbackPath(src,dst,number,graph)
  local queue,prev={dst},{[dst]=false}
  local head=1
  local function visit(t,d)
    if d and prev[d]==nil then
      prev[d]=t
      queue[#queue+1]=d
    end
  end
  while head<=#queue do
    local t=queue[head]
    head=head+1
    if t==src then
      local path={}
      while t do path[#path+1]=t; t=prev[t] end
      local cycle={src}
      for i=#path,1,-1 do cycle[#cycle+1]=path[i] end
      return cycle
    end
    local virtual=graph and graph.virtual[t]
    if graph and graph.edges[t] then
      for _,d in ipairs(graph.edges[t]) do visit(t,d) end
    end
    for j=0,(virtual and 0 or r.GetTrackNumSends(t,0))-1 do
      local d=r.GetTrackSendInfo_Value(t,0,j,"P_DESTTRACK")
      if not d and number then error({error="ROUTE_UNAVAILABLE"},0) end
      visit(t,d)
    end
    if not virtual and r.GetParentTrack then
      local main=graph and graph.main and graph.main[t]
      if main==nil then main=(number or get_tr_num)(t,"B_MAINSEND",0) end
      if main>0 then visit(t,r.GetParentTrack(t)) end
    end
  end
end

-- UI uses the compact pair label. The query API also needs exact widths,
-- disabled audio and mono destinations. Preserve encoded flags separately.
local function channels(src,dst)
  if src<0 then return 0,0,0,0 end
  local width=src>>10
  width=width==0 and 2 or width==1 and 1 or 2*width
  return (src&1023)+1,width,(dst&1023)+1,(dst&1024)~=0 and 1 or width
end

-- A new connection may already use the channels we just enabled.
local function canShrink(t,limit)
  for cat=-1,1 do
    for i=0,r.GetTrackNumSends(t,cat)-1 do
      local a=r.GetTrackSendInfo_Value(t,cat,i,"I_SRCCHAN")
      local b=r.GetTrackSendInfo_Value(t,cat,i,"I_DSTCHAN")
      if type(a)~="number" or type(b)~="number" or not math.tointeger(a) or not math.tointeger(b) then return false end
      local src,n,dst,m=channels(a,b)
      if (cat==-1 and dst+m-1 or src+n-1)>limit then return false end
    end
  end
  return true
end

-- A matching mapping needs a closer look before a preview can call it a no-op.
-- Return the first match and its count, never a track chosen by name.
local function sendError(src,dst,opts)
  if not src or not dst then return "TRACK NOT FOUND" end
  if src==dst then return "SAME TRACK" end
  if not r.GetTrackNumSends or not r.GetTrackSendInfo_Value then return "ROUTING WRITE UNAVAILABLE" end
  opts=opts or {}
  local first,count=nil,0
  local to,from=opts.dstChan or 0,opts.srcChan or 0
  local virtual=opts.graph and opts.graph.virtual[src]
  for i=0,(virtual and 0 or r.GetTrackNumSends(src,0))-1 do
    local peer=r.GetTrackSendInfo_Value(src,0,i,"P_DESTTRACK")
    if not peer and opts.number then error({error="ROUTE_UNAVAILABLE"},0) end
    if peer==dst then
      local a=r.GetTrackSendInfo_Value(src,0,i,"I_SRCCHAN")
      local b=r.GetTrackSendInfo_Value(src,0,i,"I_DSTCHAN")
      if opts.number and (type(a)~="number" or type(b)~="number") then
        error({error="ROUTE_UNAVAILABLE"},0)
      end
      local match
      if opts.exactStereo then
        -- Only the in-place level editor specifies both widths. A panel
        -- pair label also groups mono, disabled and offset sends.
        if not math.tointeger(a) or not math.tointeger(b) or a < -1 or b<0 or b>=2048 or (b&1023)>=128 then
          error({error="ROUTE_UNAVAILABLE"},0)
        end
        local s,n,d,m=channels(a,b)
        if s+n-1>128 or d+m-1>128 then error({error="ROUTE_UNAVAILABLE"},0) end
        match=s==from+1 and n==2 and d==to+1 and m==2
      else
        match=channelOffset(a)==from and channelOffset(b)==to
      end
      if match then
        first,count=first or i,count+1
      end
    end
  end
  local cycle=(not first or opts.number) and feedbackPath(src,dst,opts.number,opts.graph)
  if cycle then return "FEEDBACK BLOCKED",cycle end
  if first then
    return (opts.sidechain or to>=2 or from>=2) and "SIDECHAIN EXISTS" or "SEND EXISTS",first,count
  end
end

local R={prefix="MPS Rack - ",branch="MPS Chain - ",file="MarinePocketStage/RackOutput_v1.jsfx"}
local function get(t,i,k)
  local ok,v=r.TrackFX_GetNamedConfigParm(t,i,k)
  if ok then return v end
  return nil
end

-- The Rack and headless callers both require a round trip through the
-- plug-in's parameter identifier. Never bind by display label alone.
local function fxBinding(t,n,k)
  if k<0 or k>=r.TrackFX_GetNumParams(t,n.idx) then return end
  local ok,key=r.TrackFX_GetParamIdent(t,n.idx,k,"")
  local _,name=r.TrackFX_GetParamName(t,n.idx,k,"")
  if not ok or not key or key=="" or r.TrackFX_GetParamFromIdent(t,n.idx,key)~=k
    or not name or name=="" then return end
  return {id=n.id,key=key,name=name,fx=n.ident,lo=0,hi=1}
end

local function fxParamSafe(t,n,k,editingEnvelope)
  local base="param."..k.."."
  local env=r.GetFXEnvelope(t,n.idx,k,false)
  -- REAPER sets mod.active on a plain FX envelope too. Only the dedicated
  -- point editor can operate there, with every actual modulation source off.
  return (editingEnvelope or not env)
     and (get(t,n.idx,base.."mod.active")~="1" or (editingEnvelope and env
          and get(t,n.idx,base.."lfo.active")=="0" and get(t,n.idx,base.."acs.active")=="0"))
     and get(t,n.idx,base.."plink.active")~="1"
     and (n.parent.idx==-1 or not get(t,n.parent.idx,"container_map.get."..n.idx.."."..k))
end

-- Render preflight uses the same order and ancestors as the Rack. Only
-- tracks needed for later control lookup retain a budgeted tree as well.
local function readFx(s,limit,consume)
  local t=s.tr
  local stream=consume and not limit
  local root={idx=-1,id="",name="",path="",kids={},base=0x2000000,step=1}
  s.tree,s.nodes,s.order=root,{},{}
  local function visit(parent,level)
    local raw
    if parent==root then raw=r.TrackFX_GetCount(t) else raw=get(t,parent.idx,"container_count") end
    local n=tonumber(raw)
    if consume and (parent==root or raw~=nil or parent.ident=="__builtin_container") and (not n or n<0 or n%1~=0) then
      error({error="SNAPSHOT_CHANGED"},0)
    end
    -- Report the actual width, including zero, before streaming the children.
    if consume and parent~=root then consume(parent,n) end
    if not n then return end
    assert(level<48 and n<8192,"FX hierarchy too large")
    parent.kids={}
    for j=1,n do
      if limit and #s.order>=limit then error({error="RESULT_TOO_LARGE"},0) end
      local i=parent==root and j-1 or tonumber(get(t,parent.idx,"container_item."..(j-1)))
      if consume and (not i or i<0 or i%1~=0) then error({error="SNAPSHOT_CHANGED"},0) end
      assert(i,"FX hierarchy changed")
      local id=r.TrackFX_GetFXGUID(t,i)
      assert(id and id~="","FX identity unavailable")
      local key=stream and id:gsub("[{}%-]","") or id
      if s.nodes[key] then
        if consume then error({error="AMBIGUOUS_FX"},0) end
        error("FX identity unavailable")
      end
      local _,title=r.TrackFX_GetFXName(t,i,"")
      local alias=get(t,i,"renamed_name") or ""
      local name=alias~="" and alias or title or "FX"
      local kind=alias:sub(1,#R.prefix)==R.prefix and "rack" or
                 alias:sub(1,#R.branch)==R.branch and "chain" or "fx"
      if kind=="rack" then name=name:sub(#R.prefix+1)
      elseif kind=="chain" then name=name:sub(#R.branch+1)
      else name=name:gsub("^[%w]+:%s*",""):gsub("%s+%([^()]+%)$","") end
      local ident=get(t,i,"fx_ident") or ""
      if ident:gsub("\\","/"):sub(-#R.file)==R.file then kind="trim" end
      local base=parent.base+j*parent.step
      -- A missing mode is not evidence of serial routing for a render.
      local parallel=tonumber(get(t,i,"parallel"))
      if not consume then parallel=parallel or 0 end
      local node={idx=i,id=id,pos=j,parent=parent,name=name,kind=kind,alias=alias,title=title or name,ident=ident,
        path=stream and "" or (parent.path=="" and name or parent.path.." / "..name),base=base,step=parent.step*(n+1),
        parallel=parallel}
      if stream then
        s.nodes[key]=true
      else
        parent.kids[j]=node;s.nodes[id]=node;s.order[#s.order+1]=node
      end
      visit(node,level+1)
      if not node.kids and (kind=="rack" or kind=="chain") then node.kind="fx" end
      if kind=="chain" and node.kids then
        local last=node.kids[#node.kids]
        if last and last.kind=="trim" then node.trim=last end
      end
    end
    if consume and parent~=root and tonumber(get(t,parent.idx,"container_count"))~=n then
      error({error="SNAPSHOT_CHANGED"},0)
    end
  end
  visit(root,1)
  if stream then return end
  s.version=r.GetProjectStateChangeCount(0)
  s.nextCheck=r.time_precise()+.35
  return root
end

return {
  guid=guid, guidOf=guidOf, name=name, number=get_tr_num,
  pairName=pairName, sendOffset=sendOffset, sendSide=sendSide,
  modeName=modeName, channels=channels, canShrink=canShrink, fxSpec=R, fxGet=get, readFx=readFx,
  fxBinding=fxBinding, fxParamSafe=fxParamSafe,
  feedbackPath=feedbackPath,sendError=sendError, routeWriteBlocked=routeWriteBlocked, requiredChannels=requiredChannels
}

end)()

local function array() return setmetatable({},{__array=true}) end
local compactJSON,trimEnvelopes
local shortEscape={['"']='"',["\\"]="\\",["\b"]="b",["\f"]="f",["\n"]="n",["\r"]="r",["\t"]="t"}
local function encode(x)
  if type(x)=="string" then
    return '"'..x:gsub('[%z\1-\31\\"]',function(c)
      if compactJSON and shortEscape[c] then return "\\"..shortEscape[c] end
      return string.format("\\u%04x",string.byte(c))
    end)..'"'
  end
  if type(x)=="number" then
    if x~=x or math.abs(x)==math.huge then return "null" end
    if compactJSON and math.tointeger(x) and not (x==0 and 1/x<0) then return tostring(math.tointeger(x)) end
    return tostring(x)
  end
  if type(x)=="boolean" then return tostring(x) end
  local parts={}
  if getmetatable(x) then
    for i,v in ipairs(x) do parts[i]=encode(v) end
    return "["..table.concat(parts,",").."]"
  end
  for k,v in pairs(x) do
    local text=encode(v)
    if ((x.time_ms and x.shape) or x.curve_id) and type(v)=="number" and tonumber(text)~=v then
      text=string.format("%.17g",v)
    end
    parts[#parts+1]=encode(k)..":"..text
  end
  return "{"..table.concat(parts,",").."}"
end

local function requireThat(ok,code)
  if not ok then error({error=code},0) end
end
local function label(s)
  if not s or s:find("[A-Za-z]:[/\\]") or s:match("^/") or s:match("^\\\\") then
    return "[hidden]"
  end
  return s
end
local function displayControl(ch)
  return ch<32 or (ch>=127 and ch<=159) or (ch>=0x2028 and ch<=0x202e)
    or (ch>=0x2066 and ch<=0x2069)
end
local function safe(s)
  if not s or #s>256 or not utf8.len(s) or label(s)=="[hidden]" then return false end
  for _,ch in utf8.codes(s) do
    if displayControl(ch) then return false end
  end
  return true
end
local function db(v)
  return v>0 and math.floor(2000*math.log(v,10)+.5)/100 or nil
end
local function number(t,field)
  local value=reader.number(t,field)
  if type(value)~="number" or value~=value or math.abs(value)==math.huge then
    error({error="READ_UNAVAILABLE",field=field},0)
  end
  return value
end

-- Page identity describes order and membership. It deliberately excludes the
-- project edit counter. Values are always fresh; no page caches a track handle.
local function fold(hash,value)
  for j=1,#value do hash=hash*33+value:byte(j) end
  return hash*33+255
end
local proof,pcm,briefRead,briefTitles
local renderScanMs,replyLimit=300,512*1024
local function read()
  local a={}
  for part in request:gmatch("%S+") do a[#a+1]=part end
  local key,ticks,op=a[1],tonumber(a[2]),a[3]
  local proj=r.EnumProjects(-1,"")
  local revision="r"..r.GetProjectStateChangeCount(proj)
  local count=r.CountTracks(proj)
  local result={project_ref="p_"..key,revision=revision,sampled_at_host_seconds=r.time_precise()}
  local function unpackName(hex)
    if not hex or hex=="-" then return nil end
    requireThat(#hex<=512 and #hex%2==0 and hex:match("^%x+$"),"BAD_QUERY")
    return (hex:gsub("%x%x",function(pair) return string.char(tonumber(pair,16)) end)):lower()
  end
  local function ref(t)
    local guid=reader.guid(t)
    requireThat(guid~="","TRACK_CHANGED")
    return "t_"..key:sub(1,12).."_"..guid:gsub("[{}%-]","")
  end
  local function identity(t,want)
    local row={track_ref=ref(t),name=label(reader.name(t)),number=number(t,"IP_TRACKNUMBER")}
    local parentRef,parentName=not want or want("parent_ref"),not want or want("parent_name")
    if parentRef or parentName then
      local parent=r.GetParentTrack(t)
      if parent and parentRef then row.parent_ref=ref(parent) end
      if parent and parentName then row.parent_name=label(reader.name(parent)) end
    end
    return row
  end
  local function track(t,want)
    local row=identity(t,want)
    if want("gain_db") or want("silent_gain") then
      local vol=number(t,"D_VOL")
      if want("gain_db") then row.gain_db=db(vol) end
      if want("silent_gain") then row.silent_gain=vol<=0 end
    end
    if want("channels") then row.channels=number(t,"I_NCHAN") end
    if want("muted") then row.muted=number(t,"B_MUTE")~=0 end
    if want("solo") then row.solo=number(t,"I_SOLO")~=0 end
    if want("selected") then row.selected=r.IsTrackSelected(t) end
    if want("folder") then row.folder=number(t,"I_FOLDERDEPTH")>0 end
    if want("item_count") then row.item_count=r.CountTrackMediaItems(t) end
    if want("fx_count") then row.fx_count=r.TrackFX_GetCount(t) end
    if want("sends") then row.sends=r.GetTrackNumSends(t,0) end
    if want("receives") then row.receives=r.GetTrackNumSends(t,-1) end
    return row
  end
-- The offline worker reopens the frozen snapshot before each render. Compare
-- live audio state, excluding selection, before accepting another decision.
local function renderStamp(includeMarkers,previous,guard)
  local clock
  if previous then
    clock=(function()
-- Some VST3 serializers make a fresh ZIP at every read. A strictly timed
-- single-entry archive can be checked against the *original* raw fingerprint
-- by reproducing its two clock fields in a private comparison string. No
-- track, plug-in state, RPP, or audio is ever written here.
local alphabet="ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/"
local digit={}
for i=1,64 do digit[alphabet:byte(i)]=i-1 end
local function decode(s)
  if #s%4~=0 or not s:match("^[A-Za-z0-9+/]+=*$") then return end
  local n=s:sub(-2)=="==" and 2 or s:sub(-1)=="=" and 1 or 0
  if n>0 and s:find("=",1,true)~=#s-n+1 then return end
  local bytes={}
  for i=1,#s,4 do
    local a,b,c,d=s:byte(i,i+3)
    local v=digit[a]<<18 | digit[b]<<12 | (digit[c] or 0)<<6 | (digit[d] or 0)
    if i+3==#s and v & ((1<<(8*n))-1)~=0 then return end
    bytes[#bytes+1]=string.pack(">I3",v)
  end
  return table.concat(bytes):sub(1,#s//4*3-n)
end

local function dos(epoch)
  local t=os.date("*t",epoch)
  if t.year<1980 or t.year>2107 then return end
  return t.sec//2 | t.min<<5 | t.hour<<11 | t.day<<16 | t.month<<21 | (t.year-1980)<<25
end

-- All positions below are one-based. No extraction, decompression, or file
-- access. Unknown layouts, encryption, ZIP64, comments, extra fields and
-- ambiguous headers take the ordinary byte-exact path.
local function archive(s)
  local a=s:find("PK\3\4",1,true)
  local e=s:find("PK\5\6",1,true)
  if not a or not e or e<a+76 or e+21>#s or s:find("PK\3\4",a+1,true)
      or s:find("PK\5\6",e+1,true) then return end
  local disk,dirDisk,count,total,size,offset,comment=string.unpack("<I2I2I2I2I4I4I2",s,e+4)
  local c=a+offset
  if disk~=0 or dirDisk~=0 or count~=1 or total~=1 or comment~=0 or c+size~=e
      or size<47 or c<a+31 or s:sub(c,c+3)~="PK\1\2" then return end
  local version,flags,method,stamp,crc,packed,raw,name,extra=string.unpack("<I2I2I2I4I4I4I4I2I2",s,a+4)
  local check,n,m,len,x,note,volume,_,_,relative=string.unpack("<I4I4I4I2I2I2I2I2I4I4",s,c+16)
  if version~=20 or flags & ~0x808~=0 or method~=8 or raw==0xffffffff
      or name==0 or len~=name or size~=46+name or extra+x+note+volume+relative~=0
      or s:sub(a+4,a+13)~=s:sub(c+6,c+15) or s:sub(a+30,a+29+name)~=s:sub(c+46,e-1)
      or n==0 or m==0 or m==0xffffffff then return end
  local finish=a+30+name+n
  if flags & 8~=0 then
    if crc+packed+raw~=0 or finish+16~=c or s:sub(finish,finish+3)~="PK\7\8"
        or s:sub(finish+4,c-1)~=s:sub(c+16,c+27) then return end
  elseif finish~=c or check~=crc or n~=packed or m~=raw then return end
  return stamp,a+10,c+12
end

-- Change only the bits encoding four timestamp bytes. Preserve wrapping,
-- padding and the adjacent data bits, even across a REAPER line boundary.
local function atTime(text,raw,pos,stamp)
  local first=(pos-1)//3*3+1
  local bytes=raw:sub(first,pos-1)..string.pack("<I4",stamp)..raw:sub(pos+4,first+5)
  local function quartet(i)
    local v=string.unpack(">I3",bytes,i)
    local function char(shift) local n=(v>>shift & 63)+1;return alphabet:sub(n,n) end
    return char(18)..char(12)..char(6)..char(0)
  end
  local i=(first-1)//3*4+1
  return text:sub(1,i-1)..quartet(1)..quartet(4)..text:sub(i+8)
end

local function wrap(text)
  local lines={}
  for i=1,#text,280 do lines[#lines+1]=text:sub(i,i+279) end
  return table.concat(lines,"\n")
end

-- The initial tag always covers the unmodified chunk. Additional private
-- evidence binds the observed clock, exact field positions and revision.
-- On recheck use one fold of the complete project, including all payloads.
return function(previous,revision,fold)
  local original,epoch,layout,rev=previous:match("^(%x+)z(%d+)z(%x+)z(r%d+)$")
  if previous~="" and not original then return end
  local reference=epoch and revision==rev and dos(tonumber(epoch))
  local limit,places=65536,5381
  local captured,adjusted
  local function map(index,chunk,started,finished)
    if (original and not reference) or limit<=0 or not chunk:find('\n<VST "VST3',1,true) then return chunk end
    local now=dos(started)
    if not now or (started~=finished and now~=dos(finished)) then return chunk end
    local pos,keep,out=1,1,{}
    while limit>0 do
      local i=chunk:find('\n<VST "VST3',pos,true)
      if not i then break end
      pos=i+1
      if not chunk:match('^<VST "VST3i?:',pos) then goto skip end
      local h=chunk:find("\n",pos,true)
      local b=h and chunk:find("\n",h+1,true)
      if not b or b-h>1025 then goto skip end
      -- Fast rejection only. PK\3\4 in each base64 alignment. Decode
      -- just a bounded VST state, never the rest of a large track.
      local head=chunk:sub(b+1,b+280)
      if not (head:find("UEsDB",1,true) or head:find("BLAwQ",1,true) or head:find("QSwME",1,true)) then goto skip end
      local header=decode(chunk:sub(h+1,b-1))
      if not header or #header<12 then goto skip end
      local length=string.unpack("<I4",header,#header-11)
      if length<100 or length>limit then goto skip end
      local chars=(length+2)//3*4
      local last=b+chars+(chars-1)//280
      if chunk:sub(last+1,last+1)~="\n" then goto skip end
      local encoded=chunk:sub(b+1,last)
      local text=encoded:gsub("\n","")
      if #text~=chars or encoded~=wrap(text) then goto skip end
      limit=limit-length
      local raw=decode(text)
      if not raw or #raw~=length then goto skip end
      local stamp,left,right=archive(raw)
      if stamp~=now or (captured and dos(captured)~=now) then goto skip end
      captured=started
      places=fold(places,string.pack("<i4I4I4I4",index,b,left,right))
      if reference and reference~=now then
        adjusted=true
        text=atTime(atTime(text,raw,left,reference),raw,right,reference)
        out[#out+1]=chunk:sub(keep,b)
        out[#out+1]=wrap(text)
        keep=last+1
      end
      pos=last+1
      ::skip::
    end
    if keep==1 then return chunk end
    out[#out+1]=chunk:sub(keep)
    return table.concat(out)
  end
  local function result(tag)
    if not original and captured then
      return tag.."z"..captured.."z"..string.format("%016x",places).."z"..revision
    end
    if original==tag and (not adjusted or
        (revision==rev and layout==string.format("%016x",places) and captured>=tonumber(epoch))) then
      return previous
    end
    return tag
  end
  return {map=map,result=result}
end

    end)()(previous,revision,fold)
  end
  local n,d,bpm=r.TimeMap_GetTimeSigAtTime(proj,0)
  local hash,bytes=fold(5381,string.pack("iid",n,d,bpm)),0
  for i=0,r.CountTempoTimeSigMarkers(proj)-1 do
    local ok,time,_,_,tempo,num,den,ramp=r.GetTempoTimeSigMarker(proj,i)
    requireThat(ok,"SNAPSHOT_UNAVAILABLE")
    hash=fold(hash,string.pack("ddiiB",time,tempo,num,den,ramp and 1 or 0))
  end
  if includeMarkers then
    for i=0,r.CountProjectMarkers(proj)-1 do
      local ok,region,start,finish,name,id,color=r.EnumProjectMarkers3(proj,i)
      requireThat(ok and ok>0,"SNAPSHOT_UNAVAILABLE")
      hash=fold(fold(hash,string.pack("Bddii",region and 1 or 0,start,finish,id,color)),name)
    end
  end
  for i=-1,count-1 do
    local t=i<0 and r.GetMasterTrack(proj) or r.GetTrack(proj,i)
    local started=clock and os.time()
    local ok,chunk=r.GetTrackStateChunk(t,"",false)
    local finished=clock and os.time()
    if guard then guard() end
    requireThat(ok and chunk~="","SNAPSHOT_UNAVAILABLE")
    bytes=bytes+#chunk
    if bytes>8*1024*1024 then
      error({error="SNAPSHOT_TOO_LARGE",details=guard and {phase="render_preflight",
        resource="snapshot_bytes",track_number=i+1,observed=bytes,limit=8*1024*1024} or nil},0)
    end
    chunk=chunk:gsub("\n%s*SEL [^\n]*",""):gsub("\n%s*LASTSEL [^\n]*","")
    if clock then chunk=clock.map(i,chunk,started,finished) end
    hash=fold(fold(hash,chunk),string.format("%.17g",number(t,"D_VOL")))
  end
  local tag=string.format("%016x",hash)
  if clock then return clock.result(tag) end
  return tag
end

-- Resolve the actual media source inside the same Action as the track lookup.
-- No file paths, raw samples or native pointers cross the IPC boundary.
local function window(start,length)
  start,length=tonumber(start),tonumber(length)
  requireThat(start and start%1==0 and start>=0 and start<=86400000 and
    length and length%1==0 and length>=20 and length<=4000,"BAD_WINDOW")
  requireThat((r.GetPlayState()&4)==0,"RECORDING")
  pcm={string.format("@pcm %d %d",start,length)}
  return {start_ms=start,end_ms=start+length,duration_ms=length,position="pre_fx",sample_rate_hz=48000,channels=2}
end
local function mediaReason(t,w)
  if w.position~="pre_fx" then return "POSITION_UNAVAILABLE" end
  local start,finish=w.start_ms/1000,(w.start_ms+w.duration_ms)/1000
  local midi,audio=false,false
  for j=0,r.CountTrackMediaItems(t)-1 do
    local item=r.GetTrackMediaItem(t,j)
    local pos=r.GetMediaItemInfo_Value(item,"D_POSITION")
    if pos<finish and pos+r.GetMediaItemInfo_Value(item,"D_LENGTH")>start
      and r.GetMediaItemInfo_Value(item,"B_MUTE")==0 then
      if r.GetMediaItemInfo_Value(item,"B_ALLTAKESPLAY")~=0 then return "MULTIPLE_TAKES" end
      local take=r.GetActiveTake(item)
      if take and r.TakeIsMIDI(take) then midi=true
      elseif take then
        local source=r.GetMediaItemTake_Source(take)
        if not source or r.GetMediaSourceNumChannels(source)<1 or
          r.GetMediaSourceSampleRate(source)<=0 then return "SOURCE_UNAVAILABLE" end
        audio=true
      end
    end
  end
  if audio then return end
  return midi and "MIDI_BEFORE_INSTRUMENT" or "NO_MEDIA_IN_WINDOW"
end
local function stem(t,w,before,after)
  requireThat(#pcm<=4,"BAD_TARGETS")
  local reason=mediaReason(t,w)
  pcm[#pcm+1]=string.format("%d %s %.17g %.17g %s",number(t,"IP_TRACKNUMBER"),ref(t),
                            before,after,reason or "ok")
end

  -- Only the host can supply a root. Older extensions reject this query.
  local function sampleRoot()
    if renderCopy or not r.MarineRead_Sample then return end
    local token,folder=(r.MarineRead_Sample("?") or ""):match("^ROOT (sr_[0-9a-f]+) (.+)$")
    if token and #token==35 and safe(folder) and not folder:find("[%.:\\|]")
      and not folder:find("//",1,true) and folder:sub(-1)~="/"
      and folder:match("^[^/]+"):lower()~="media" then
      return {root_ref=token,folder=folder}
    end
  end
  if op=="project" then
    result.pre_fx_available=a[5]=="pcm"
    local state=r.GetPlayState()
    local name=r.GetProjectName(proj)
    result.name=label(name)
    local _,file=r.EnumProjects(-1,"")
    result.saved=file~=nil and file~=""
    if result.saved then result.sample_root=sampleRoot() end
    result.dirty=r.IsProjectDirty(proj)~=0
    result.features=array()
    result.render_scan_ms=renderScanMs
    for i,v in ipairs({"fx.installed","fx.writable_enum","fx.param_search","tempo.write","midi.cc","midi.transpose","midi.edit_notes",
      "midi.edit_pitch_bend","midi.insert_pitch_bend","midi.ppq_window","midi.digest","midi.note_channels",
        "routing.set_main_send","routing.send_modes","changes.delete","media.synthesize_batch","project.render_levels",
        "project.save_first","envelope.dense","routing.set_send","fx.set_sample","fx.set_preset","fx.copy","fx.state","render.streamed_preflight"}) do result.features[i]=v end
    result.track_count=count
    result.playing=(state&1)~=0
    result.paused=(state&2)~=0
    result.recording=(state&4)~=0
    result.position_seconds=result.playing and r.GetPlayPosition() or r.GetCursorPosition()
    local num,den,bpm=r.TimeMap_GetTimeSigAtTime(proj,result.position_seconds)
    result.time_signature={numerator=num,denominator=den}
    result.tempo_bpm=bpm
    result.position_qn=r.TimeMap2_timeToQN(proj,result.position_seconds)
    result.length_seconds=r.GetProjectLength(proj)
    result.host_ticks=ticks
    result.read_only=a[4]~="reviewed"
    result.reaper_version=r.GetAppVersion()
    return result
  end

  local rows=array()
  result.tracks=rows
  if op=="tracks" then
    local first,limit=tonumber(a[4]),tonumber(a[5])
    requireThat(first and first>=0 and limit and limit>=1 and limit<=256 and a[6],"BAD_QUERY")
    local needle=unpackName(a[6])
    local all,fields=not a[8] or a[8]=="-",{}
    if not all then
      for f in a[8]:gmatch("[^,]+") do fields[f]=true end
    end
    local function want(f) return all or fields[f] end
    -- Host counters can stay unchanged during script edits. Track order and
    -- membership of a filtered result must not silently shift between pages.
    if first>0 or count>limit then
      local hash=fold(5381,key)
      for i=0,count-1 do
        local t=r.GetTrack(proj,i)
        if not needle or label(reader.name(t)):lower():find(needle,1,true) then
          hash=fold(hash,i.."|"..ref(t).."|"..number(t,"I_FOLDERDEPTH"))
          if needle then
            local parent=r.GetParentTrack(t)
            if parent then hash=fold(hash,ref(parent)) end
          end
        end
      end
      local token="t"..string.format("%016x",hash)
      requireThat((a[7]=="-" and first==0) or a[7]==token,"STALE_CURSOR")
      result.page_version=token
    else
      requireThat(a[7]=="-","STALE_CURSOR")
    end
    for i=first,count-1 do
      local t=r.GetTrack(proj,i)
      if not needle or label(reader.name(t)):lower():find(needle,1,true) then
        if #rows==limit then result.next_offset=i;break end
        rows[#rows+1]=track(t,want)
      end
    end
  else
    local budget=512
    local sendPositions={[0]="post_fader_post_pan",[1]="pre_fx",[3]="post_fx"}
    local function route(t,cat,i)
      budget=budget-1
      requireThat(budget>=0,"RESULT_TOO_LARGE")
      local function get(field)
        local v=r.GetTrackSendInfo_Value(t,cat,i,field)
        requireThat(v~=nil and v==v,"ROUTE_UNAVAILABLE")
        return v
      end
      local other=get(cat==0 and "P_DESTTRACK" or "P_SRCTRACK")
      requireThat(other and r.ValidatePtr2(proj,other,"MediaTrack*"),"TRACK_CHANGED")
      local from,n,to,m=reader.channels(get("I_SRCCHAN"),get("I_DSTCHAN"))
      local side=reader.sendSide(t,cat,i)
      local mode,level=get("I_SENDMODE"),get("D_VOL")
      return {peer=identity(other),index=i,source_first=from,source_count=n,
              destination_first=to,destination_count=m,
              panel_pair=n>0 and side>=2 and m==2 and reader.pairName(side) or nil,
              mode=reader.modeName(mode),mode_id=mode,position=sendPositions[mode],
              muted=get("B_MUTE")~=0,gain_db=db(level),silent_gain=level<=0,
              midi_enabled=(get("I_MIDIFLAGS")&31)~=31},level
    end
-- Session-scoped identifiers only. The installed path stays inside REAPER.
local catalog
local function installedFX()
  if catalog then return catalog end
  requireThat(r.EnumInstalledFX,"CATALOG_UNAVAILABLE")
  local list,byRef,byName={}, {}, {}
  for i=0,65535 do
    local ok,name,id=r.EnumInstalledFX(i)
    if not ok then break end
    local format,inst=name:match("^(VST3?)(i?): ")
    if format and id and id~="" and #name<=256 and utf8.len(name) and not name:find("%c")
        and label(name)==name and not name:find("\\",1,true) and not name:find(": /",1,true) then
      local token="v_"..string.format("%016x",fold(fold(fold(5381,key),name),id))
      local p={plugin_ref=token,name=name,format=format,instrument=inst=="i"}
      local other=byRef[token] or byName[name:lower()]
      if other then p.ambiguous=true;other.row.ambiguous=true end
      local entry={row=p,ident=id}
      byRef[token],byName[name:lower()]=entry,entry
      list[#list+1]=p
    end
  end
  catalog={list=list,byRef=byRef}
  return catalog
end
if op=="fx" and a[4]=="installed" then
  local term,fmt,inst=unpackName(a[5]),a[6],a[7]
  local offset,limit,version=tonumber(a[8]),tonumber(a[9]),a[10]
  requireThat(version and not a[11] and offset and offset>=0 and offset%1==0 and limit
    and limit%1==0 and limit>=1 and limit<=64 and (fmt=="-" or fmt=="VST" or fmt=="VST3")
    and (inst=="-" or inst=="0" or inst=="1"),"BAD_QUERY")
  local rows=array()
  local hash,total=5381,0
  for _,p in ipairs(installedFX().list) do
    if (not term or p.name:lower():find(term,1,true)) and (fmt=="-" or fmt==p.format)
        and (inst=="-" or (inst=="1")==p.instrument) then
      if total>=offset and #rows<limit then rows[#rows+1]=p end
      hash=fold(hash,p.plugin_ref)
      total=total+1
    end
  end
  local tag=string.format("f%016x",hash)
  requireThat(offset<=total and (version==tag or (offset==0 and version=="-")),"STALE_CURSOR")
  result.tracks,result.installed,result.total=nil,rows,total
  if offset+#rows<total then result.next_offset=offset+#rows;result.page_version=tag end
  return result
end

-- Per-Action FX lookup. Never cache a host index across requests.
local trees,sampler={}
local function fxTree(t,inspect)
  if trees[t] then
    if inspect then for _,node in ipairs(trees[t].order) do inspect(node,node.kids and #node.kids) end end
    return trees[t]
  end
  local s={tr=t,byRef={}}
  reader.readFx(s,budget,inspect)
  budget=budget-#s.order
  local prefix=ref(t).."_fx_"
  for _,n in ipairs(s.order) do
    -- RS5k derives this title from the loaded filename and can even cut a
    -- UTF-8 character in half. Only the verified slot may report that name.
    if n.alias=="" and sampler.stock(n.ident) then
      n.sampleTitle,n.name=n.name,"ReaSamplOmatic5000"
    end
    n.ref=prefix..n.id:gsub("[{}%-]","")
    requireThat(not s.byRef[n.ref],"AMBIGUOUS_FX")
    s.byRef[n.ref]=n
  end
  trees[t]=s
  return s
end
local function resolveFx(t,id)
  local n=fxTree(t).byRef[id]
  requireThat(n and r.TrackFX_GetFXGUID(t,n.idx)==n.id,"STALE_FX")
  return n
end

local function fxInfo(t,n)
  local enabled=r.TrackFX_GetEnabled(t,n.idx)
  local offline=r.TrackFX_GetOffline(t,n.idx)
  local chain=number(t,"I_FXEN")~=0
  local ancestors=true
  local p=n.parent
  while p and p.id~="" do
    if r.TrackFX_GetOffline(t,p.idx) or not r.TrackFX_GetEnabled(t,p.idx) then ancestors=false end
    p=p.parent
  end
  local original=reader.fxGet(t,n.idx,"fx_name")
  return {fx_ref=n.ref,parent_fx_ref=n.parent.ref,name=label(n.name),kind=n.kind,
    plugin_name=original and original~="" and label(original) or nil,
    alias=n.alias~="" and label(n.alias) or nil,
    position=n.pos,container=n.kids~=nil,enabled=enabled,bypassed=not enabled,offline=offline,
    chain_enabled=chain,ancestors_enabled=ancestors,
    effective_enabled=enabled and not offline and chain and ancestors,
    param_count=not offline and r.TrackFX_GetNumParams(t,n.idx) or nil}
end

local function fxOnline(t,n)
  requireThat(r.TrackFX_GetFXGUID(t,n.idx)==n.id,"STALE_FX")
  local offline=r.TrackFX_GetOffline(t,n.idx)
  requireThat(type(offline)=="boolean","FX_UNAVAILABLE")
  requireThat(not offline,"FX_OFFLINE")
end

-- A fixed slot carries its own identity. Only edits can follow an
-- approved address change, using the full tree below.
local function fxAtSlot(t,n)
  fxOnline(t,n)
  requireThat(n.ident and n.ident~="" and reader.fxGet(t,n.idx,"fx_ident")==n.ident,"FX_UNAVAILABLE")
  return n
end

-- For a nested edit, follow the approved positions even when the old
-- address still returns the right GUID. A move can mask an address change.
-- Only this track's own outstanding appends may change the encoding.
local function fxAvailable(t,n,appended)
  local parent=n.parent
  if parent.idx~=-1 then
    parent=fxAvailable(t,parent,appended)
    if appended~=nil then
      requireThat(tonumber(reader.fxGet(t,parent.idx,"container_count"))==#parent.kids,"STALE_FX")
      local idx=tonumber(reader.fxGet(t,parent.idx,"container_item."..(n.pos-1)))
      requireThat(idx and idx>=0 and idx%1==0 and (idx==n.idx or appended>0),"STALE_FX")
      if idx~=n.idx or parent~=n.parent then
        local copy={}
        for k,v in pairs(n) do copy[k]=v end
        copy.parent,copy.idx=parent,idx
        n=copy
      end
    end
  elseif appended~=nil then
    requireThat(n.idx==n.pos-1 and r.TrackFX_GetCount(t)==#parent.kids+appended,"STALE_FX")
  end
  return fxAtSlot(t,n)
end
local function valid(o)
  return r.EnumProjects(-1,"")==proj and r.ValidatePtr2(proj,o.t,"MediaTrack*")
    and ref(o.t)==o.actual
end
local function currentFx(o,n)
  requireThat(n,"STALE_FX")
  if o.actual then requireThat(valid(o),"STALE_TARGET") end
  -- Top-level copies maintain their own layout. Never rescan or edit the
  -- approved tree: compensation may visit it again after deleting an append.
  return fxAvailable(o.t,n,n.parent.idx~=-1 and (o.appended or 0) or nil)
end
local function setFxParam(step,n,k,value)
  local t=step.dst.t
  local ok,changed=pcall(r.TrackFX_SetParamNormalized,t,n.idx,k,value)
  -- End even a refused edit, but never close a gesture on a replacement.
  requireThat(currentFx(step.dst,step.node or step.added).idx==n.idx,"STALE_FX")
  local ended,closed=pcall(r.TrackFX_EndParamEdit,t,n.idx,k)
  return ok and changed and ended and closed
end

local function fxDisplay(t,n,k,v)
  if not r.TrackFX_FormatParamValueNormalized then return end
  local ok,text=r.TrackFX_FormatParamValueNormalized(t,n.idx,k,v)
  if ok and text and text~="" and #text<=256 then return label(text) end
end
-- Ask the plug-in about hypothetical values. Never move a live knob to probe it.
-- Match explicit unit labels only. A bare number doesn't establish a scale.
local displayUnits={["分贝"]="db",["分貝"]="db",["毫秒"]="ms",["秒"]="s",
  ["赫兹"]="hz",["赫茲"]="hz",["千赫兹"]="khz",["千赫茲"]="khz",["％"]="%"}
local function numericDisplay(text)
  if not text then return end
  -- Match typographic spaces and the Unicode minus on both sides of numeric
  -- comparisons. Leave the original plug-in display and enum labels intact.
  if text:find("[\x80-\xFF]") then
    text=text:gsub("\u{202F}"," "):gsub("\u{00A0}"," "):gsub("\u{2009}"," "):gsub("\u{2212}","-")
  end
  text=text:lower()
  local value,unit=text:match("^%s*([+%-]?%d+%.?%d*)%s*(.-)%s*$")
  -- A floor such as "-inf 分贝" still names its unit, but is never a numeric target.
  unit=unit or text:match("^%s*[+%-]?inf%s+(%S+)%s*$")
  if not unit then return end
  local v=tonumber(value)
  unit=unit:gsub("%s+","")
  unit=displayUnits[unit] or unit
  if unit=="khz" then return v and v*1000,"hz" end
  if unit=="s" or unit=="sec" then return v and v*1000,"ms" end
  if unit==":1" then return v,"ratio" end
  if unit=="" or unit=="hz" or unit=="ms" or unit=="db" or unit=="dbtp" or
      unit=="%" or unit=="cents" or unit=="8n" then
    return v,unit
  end
end
local function resolveNumeric(text,format,lo,hi)
  local goal,unit=numericDisplay(text)
  requireThat(goal and math.abs(goal)<1e12,"BAD_DISPLAY_VALUE")
  local function at(x)
    local v,u=numericDisplay(format(x))
    requireThat(v and u==unit,"DISPLAY_UNIT_UNAVAILABLE")
    return v
  end
  -- Plug-ins commonly show -inf/+inf at the exact endpoints. Walk inward
  -- until the host gives us a numeric display instead of guessing a fixed
  -- epsilon that may still land on the same sentinel label.
  local function finiteEndpoint(edge,other)
    local v,u=numericDisplay(format(edge))
    if v and u==unit then return edge,v,u end
    local span=other-edge
    for i=0,32 do
      local x=edge+span*2^(i-32)
      v,u=numericDisplay(format(x))
      if v and u==unit then return x,v,u end
    end
  end
  local loValue,loDisplay,loUnit=finiteEndpoint(lo,hi)
  local hiValue,hiDisplay,hiUnit=finiteEndpoint(hi,lo)
  requireThat(loValue and hiValue and loUnit==unit and hiUnit==unit,"DISPLAY_UNIT_UNAVAILABLE")
  lo,hi=loValue,hiValue
  local left,right=loDisplay,hiDisplay
  local sign=right>left and 1 or -1
  local last=left
  for i=1,16 do
    local v=at(lo+(hi-lo)*i/16)
    requireThat((v-last)*sign>=0 and left~=right,"DISPLAY_NOT_MONOTONIC")
    last=v
  end
  if (goal-left)*sign<0 or (goal-right)*sign>0 then
    error({error="DISPLAY_OUT_OF_RANGE",unit=unit,min=math.min(left,right),max=math.max(left,right)},0)
  end
  local function boundary(upper)
    local a,b=lo,hi
    for _=1,27 do
      local x=(a+b)/2
      local diff=(at(x)-goal)*sign
      if diff<0 or (upper and diff==0) then a=x else b=x end
    end
    return (a+b)/2
  end
  local x=goal==left and lo or goal==right and hi or (boundary(false)+boundary(true))/2
  if at(x)~=goal then error({error="DISPLAY_NOT_REPRESENTABLE",nearest=format(x)},0) end
  return x
end
-- Automatable parameters can still be commands. Veto these in either
-- the control or its choices; never grant access based on an FX name.
local commands={internal=true,bypass=true,freeze=true,reset=true,learn=true,clear=true,
  trigger=true,randomize=true,record=true,load=true,save=true,preset=true,program=true,
  delete=true,undo=true,redo=true,store=true,initialize=true,init=true,panic=true}
local function commandLabel(s)
  for word in s:gsub("(%u)(%u%l)","%1 %2"):gsub("(%l)(%u)","%1 %2"):lower():gmatch("%a+") do
    if commands[word] then return true end
  end
end

-- Probe only advertised detents. A malformed map must not look writable
-- even on a compact page. No live parameter changes during discovery.
local function enumOptions(t,n,k,step,toggle)
  local intervals=toggle and 1 or math.floor(1/step+.5)
  if intervals<1 or intervals>=32 or (not toggle and math.abs(step*intervals-1)>1e-6) then return end
  local options,seen=array(),{}
  for i=0,intervals do
    local s=fxDisplay(t,n,k,i/intervals)
    if not safe(s) or #s>40 or not s:find("%S") or seen[s:lower()] then return end
    if commandLabel(s) then return end
    seen[s:lower()]=true
    options[i+1]=s
  end
  return options
end
local function inspectSteps(t,n,k,row,readback)
  if not r.TrackFX_GetParameterStepSizes then return end
  local known,step,_,_,toggle=r.TrackFX_GetParameterStepSizes(t,n.idx,k)
  if not known or not (toggle or step>0) then return end
  row.discrete=true
  if row.blocked_reason then return end
  if not safe(row.name) or commandLabel(row.name)
      or tonumber(reader.fxGet(t,n.idx,"param."..k..".automatable"))~=1 then
    row.blocked_reason="DISCRETE_PARAM"
    return
  end
  local ok,text=r.TrackFX_GetFormattedParamValue(t,n.idx,k,"")
  local actual=ok and safe(text) and text or nil
  if readback then
    -- A stale live label must not certify a write or its rollback. Allow
    -- rounding within a detent when both host displays still agree.
    if actual~=row.display then row.display=nil end
  else
    local options=actual and actual==row.display and enumOptions(t,n,k,step,toggle)
    if not options or options[1+math.floor(row.value_normalized*(#options-1)+.5)]~=actual then
      row.blocked_reason="ENUM_UNAVAILABLE"
      return
    end
    row.options=options
  end
  row.writable_enum=true
end
local function parameter(t,n,k,readback)
  local binding=reader.fxBinding(t,n,k)
  local _,name=r.TrackFX_GetParamName(t,n.idx,k,"")
  local row={index=k,name=label(name),unit="normalized"}
  local v=r.TrackFX_GetParamNormalized(t,n.idx,k)
  if type(v)~="number" or not (v>=0 and v<=1) then
    row.blocked_reason="PARAM_UNAVAILABLE"
    return row
  end
  row.value_normalized=v
  row.display=fxDisplay(t,n,k,v)
  if not row.display then
    local ok,text=r.TrackFX_GetFormattedParamValue(t,n.idx,k,"")
    if ok and text and text~="" and #text<=256 then row.display=label(text) end
  end
  local _,unit=numericDisplay(row.display)
  if unit then row.display_unit=unit=="" and "number" or unit end
  if not binding then
    row.blocked_reason="PARAM_ID_UNAVAILABLE"
  else
    local h=fold(fold(fold(fold(5381,n.ref),n.ident),binding.key),binding.name)
    row.param_ref="k"..k.."_"..string.format("%016x",h)
    if k==r.TrackFX_GetParamFromIdent(t,n.idx,":bypass") then row.blocked_reason="USE_FX_BYPASS"
    elseif k==r.TrackFX_GetParamFromIdent(t,n.idx,":delta") or n.kind=="trim"
        or (n.kids and k~=r.TrackFX_GetParamFromIdent(t,n.idx,":wet")) then
      row.blocked_reason="PROTECTED_PARAM"
    elseif not reader.fxParamSafe(t,n,k) then row.blocked_reason="PARAM_CONTROLLED"
    end
    inspectSteps(t,n,k,row,readback)
  end
  return row
end

-- The optional native scan returns the same stamp and ordered indices as
-- the Lua loop. Fall back for older hosts and names requiring redaction.
local function scanParams(t,n,count,offset,limit,term,hash)
  if term then hash=fold(hash,term) end
  local page={}
  if r.MarineRead_ParamPage and not (term and term:find("\0",1,true)) then
    local total,encoded=r.MarineRead_ParamPage(t,n.idx,count,offset,limit,term or "",
                                              string.format("%016x",hash),"")
    if total>=0 then
      local stamp=encoded:sub(1,16)
      requireThat(#stamp==16 and stamp:match("^%x+$") and total<=count,"SNAPSHOT_CHANGED")
      for index in encoded:sub(17):gmatch(" (%d+)") do
        local k=tonumber(index)
        requireThat(k<count and k>(page[#page] or -1),"SNAPSHOT_CHANGED")
        page[#page+1]=k
      end
      requireThat(#page==math.max(0,math.min(limit,total-offset)),"SNAPSHOT_CHANGED")
      return total,page,"f"..stamp
    end
  end
  local total=0
  for k=0,count-1 do
    local _,name=r.TrackFX_GetParamName(t,n.idx,k,"")
    name=label(name)
    if not term or name:lower():find(term,1,true) then
      if total>=offset and #page<limit then page[#page+1]=k end
      local ok,key=r.TrackFX_GetParamIdent(t,n.idx,k,"")
      hash=fold(fold(fold(hash,tostring(k)),name),ok and key or "")
      total=total+1
    end
  end
  return total,page,string.format("f%016x",hash)
end

local tones=(function()
-- Only host-visible facts. Never enumerate a dropdown by switching a live FX,
-- read a plug-in chunk, or interpret the current label as a clean preset.
local T={}
local check=requireThat
local function component(id)
  if not id or not id:match("<19192%d+$") then return end
  local file=id:lower():gsub("\\","/")
  local root=r.GetExePath():lower():gsub("\\","/").."/plugins/fx/"
  if file==root.."reaeq.dll<1919247729" then return "ReaEQ" end
  if file==root.."reasynth.dll<1919251321" then return "ReaSynth" end
end
local function selected(t,k)
  local p={status="unknown",modified="unknown"}
  if not r.TrackFX_GetPreset or not r.TrackFX_GetPresetIndex then return p end
  local index,count=r.TrackFX_GetPresetIndex(t,k)
  if not count or count<0 or count%1~=0 then return p end
  p.count=count
  local ok,name=r.TrackFX_GetPreset(t,k,"")
  if ok and safe(name) and name~="" and not name:find("[/\\:]") then p.name=name end
  if index and index>=0 and index<count and index%1==0 then
    p.index=index
    p.status=p.name and "observed" or "index_only"
  elseif index==-1 and ok and name=="" then p.status="none" end
  return p
end

-- Preserve the exact map, including both words of channels 65..128.
-- Compare in a fixed order even when re-reading the pins in reverse.
local function pinMap(t,k,ins,outs,reverse)
  local pins,standard={},true
  local size=2*(ins+outs)
  for offset=0,size-1 do
    local i=reverse and size-1-offset or offset
    local d=i<2*ins and 0 or 1
    local pin=i//2-d*ins
    local lo,hi=r.TrackFX_GetPinMappings(t,k,d,pin+(i%2)*0x1000000)
    check(lo and hi and lo>=-0x80000000 and lo<=0xffffffff and hi>=-0x80000000 and hi<=0xffffffff,
          "FX_STATE_UNAVAILABLE")
    if hi~=0 or lo~=(i%2==0 and 1<<pin or 0) then standard=false end
    pins[i+1]=string.pack("II",lo&0xffffffff,hi&0xffffffff)
  end
  return table.concat(pins),standard
end

-- Private to one append journal entry. A public preset description can
-- omit its label or hide a path. Never use that redaction as an identity.
function T.appendHost(t,k,reverse)
  local fmt,ins,outs=r.TrackFX_GetIOSize(t,k)
  check(fmt and fmt>=0 and ins>=0 and ins<=128 and outs>=0 and outs<=128
    and ins%1==0 and outs%1==0,"FX_STATE_UNAVAILABLE")
  local pins=pinMap(t,k,ins,outs,reverse)
  local mode=reader.fxGet(t,k,"parallel")
  local index,count=r.TrackFX_GetPresetIndex(t,k)
  local ok,name=r.TrackFX_GetPreset(t,k,"")
  check((mode=="0" or mode=="1" or mode=="2") and ok==true and type(name)=="string"
    and count>=0 and index>=-1 and index<count,"FX_STATE_UNAVAILABLE")
  return string.pack("iiiiis4s4",fmt,ins,outs,index,count,mode,name)..pins
end

local function extra(t,k,kind,count)
  local p=selected(t,k)
  check(p.status~="unknown","FX_STATE_UNAVAILABLE")
  local fmt,ins,outs=r.TrackFX_GetIOSize(t,k)
  check(fmt and fmt>=0 and ins==(kind=="ReaEQ" and 2 or 0) and outs==2,"FX_STATE_UNAVAILABLE")
  local pinKey,standard=pinMap(t,k,ins,outs)
  local bands,flags=array(),{}
  if kind=="ReaEQ" then
    check(count>=7 and (count-4)%3==0,"FX_STATE_UNAVAILABLE")
    for i=0,(count-4)//3-1 do
      local typ=tonumber(reader.fxGet(t,k,"BANDTYPE"..i) or "")
      local on=reader.fxGet(t,k,"BANDENABLED"..i)
      check(typ and typ>=0 and typ%1==0 and (on=="0" or on=="1"),"FX_STATE_UNAVAILABLE")
      bands[i+1]={type=typ,enabled=on=="1"}
      flags[i+1]=string.pack("iB",typ,tonumber(on))
    end
  else check(count==18,"FX_STATE_UNAVAILABLE") end
  local mode=reader.fxGet(t,k,"parallel") or "0"
  local key=string.pack("iis4s4s4s4",p.index or -1,p.count,p.status,p.name or "",mode,pinKey)..table.concat(flags)
  return key,p,pinKey,kind=="ReaEQ" and bands or nil,mode,standard
end
function T.addedStamp(t,k)
  local kind=component(reader.fxGet(t,k,"fx_ident"))
  if not kind then return "" end
  local ok,value=pcall(extra,t,k,kind,r.TrackFX_GetNumParams(t,k))
  if ok then return value end
end

local function trackSafe(t)
  check(number(t,"I_FXEN")~=0 and number(t,"I_RECARM")==0,"PROTECTED_FX")
end
function T.uncontrolled(t,n,i)
  local prefix="param."..i.."."
  local function setting(s) return reader.fxGet(t,n.idx,prefix..s) end
  return reader.fxParamSafe(t,n,i) and setting("lfo.active")~="1" and setting("acs.active")~="1"
    and tonumber(setting("learn.midi1") or "0")==0 and (setting("learn.osc") or "")==""
end
local function observe(t,n,reverse)
  local k=n.idx
  fxAvailable(t,n)
  local kind=component(n.ident)
  check(kind and reader.fxGet(t,k,"fx_type")==(kind=="ReaEQ" and "VST" or "VSTi"),"FX_STATE_UNSUPPORTED")
  check(n.parent.idx==-1 and not n.kids and r.TrackFX_GetEnabled(t,k),"PROTECTED_FX")
  trackSafe(t)
  local count=r.TrackFX_GetNumParams(t,k)
  check(count and count>0 and count<=256,"FX_STATE_UNAVAILABLE")
  local ext,p,pins,bands,mode,standard=extra(t,k,kind,count)
  check(mode=="0","PROTECTED_FX")
  local alias=reader.fxGet(t,k,"renamed_name") or ""
  check(safe(alias),"UNSAFE_FX_NAME")
  local base=string.pack("s4s4s4s4",n.ident,alias,reader.fxGet(t,k,"fx_name") or "",pins)
  local parts,ids,values={base,ext},{},{}
  for offset=0,count-1 do
    local i=reverse and count-1-offset or offset
    local b=reader.fxBinding(t,n,i)
    check(b,"PARAM_ID_UNAVAILABLE")
    check(T.uncontrolled(t,n,i),"PARAM_CONTROLLED")
    local v=r.TrackFX_GetParamNormalized(t,k,i)
    check(v and v>=0 and v<=1,"FX_STATE_UNAVAILABLE")
    ids[i+1],values[i+1]=string.pack("s4s4",b.key,b.name),v
    parts[i+3]=ids[i+1]..string.pack("d",v)
  end
  -- The host controls move when the band count changes. Resolve by actual
  -- identity on both sides, even when the two layouts have the same size.
  for j,id in ipairs({":bypass",":wet",":delta"}) do
    check(r.TrackFX_GetParamFromIdent(t,k,id)==count-4+j,"PARAM_ID_UNAVAILABLE")
  end
  check(values[count-2]==0 and values[count]==0,"PROTECTED_FX")
  check(extra(t,k,kind,count)==ext,"FX_STATE_CHANGED")
  fxAvailable(t,n)
  check(r.TrackFX_GetNumParams(t,k)==count and r.TrackFX_GetEnabled(t,k),"FX_STATE_CHANGED")
  local stamp=table.concat(parts)
  return {kind=kind,preset=p,base=base,stamp=stamp,bands=bands,ids=ids,values=values,standard=standard,
    state_ref=string.format("s%016x",fold(fold(5381,n.ref),stamp))}
end
-- During an undo block the project counter can stand still while reading
-- slot B changes an earlier slot A. Cross-check in the opposite order and
-- fail on drift. REAPER provides no atomic compare-and-delete operation.
local function capture(t,n)
  local x=observe(t,n,false)
  check(observe(t,n,true).stamp==x.stamp,"FX_STATE_CHANGED")
  return x
end
function T.describe(t,n,info,detail)
  local available,p=pcall(selected,t,n.idx)
  info.preset=available and p or {status="unknown",modified="unknown"}
  if not detail then return end
  info.private_state_verified,info.audio_verified=false,false
  info.external_dependencies="unknown"
  local ok,x=pcall(capture,t,n)
  if not ok then
    info.state_blocked_reason=type(x)=="table" and x.error or "FX_STATE_UNAVAILABLE"
    return
  end
  info.preset,info.state_ref,info.eq_bands=x.preset,x.state_ref,x.bands
  info.state_component,info.external_dependencies=x.kind,"stock_self_contained"
end

-- Mirror only the top-level order of touched chains in this Action.
-- Update the existing node objects so later FX steps still address the
-- original GUID even if an earlier insertion moved its slot.
local function bind(o,depend)
  if o.layout then return end
  local list={}
  if not o.new then
    trackSafe(o.t)
    depend(number(o.t,"I_NCHAN"))
    for i,n in ipairs(fxTree(o.t).tree.kids) do
      check(not n.kids and n.parallel==0,"PROTECTED_FX")
      list[i]=n
      depend(n.id);depend(n.ident);depend(n.alias)
      depend(r.TrackFX_GetEnabled(o.t,n.idx));depend(r.TrackFX_GetOffline(o.t,n.idx))
    end
  end
  o.layout=list
  o.fxCount=o.fxCount or #list
end
local function order(o)
  local t=o.t
  check(r.TrackFX_GetCount(t)==#o.layout,"FX_STATE_CHANGED")
  for i,n in ipairs(o.layout) do
    check(r.TrackFX_GetFXGUID(t,i-1)==n.id,"FX_STATE_CHANGED")
  end
end
-- A later copy may have been taken over and kept. Only the exact layout
-- already maintained for copy/preset plans can explain a shifted append.
function T.appendPosition(step)
  local o,n=step.dst,step.added
  if not o.layout then return step.index,step.index+1+(o.retained or 0) end
  order(o)
  check(n and o.layout[n.idx+1]==n,"FX_STATE_CHANGED")
  return n.idx,#o.layout
end
function T.insert(o,n)
  if not o.layout then return end
  table.insert(o.layout,n.idx+1,n)
  for i=n.idx+1,#o.layout do o.layout[i].idx,o.layout[i].pos=i-1,i end
  order(o)
end
local function remove(o,k)
  if not o.layout then return end
  table.remove(o.layout,k+1)
  for i=k+1,#o.layout do o.layout[i].idx,o.layout[i].pos=i-1,i end
  order(o)
end
T.remove=remove

function T.plan(src,n,dst,value,guard,depend)
  check(value and value%1==0 and (guard=="-" or (#guard==17 and guard:match("^s%x+$"))),"BAD_QUERY")
  bind(src,depend)
  if dst then bind(dst,depend) end
  local x=capture(src.t,n)
  check(guard=="-" or guard==x.state_ref,"FX_STATE_CHANGED")
  depend(n.id);depend(x.stamp)
  local step={dst=dst or src,src=src,node=n,before=x}
  local item={track_ref=step.dst.id,plugin=x.kind}
  if dst then
    check(x.standard,"FX_PIN_MAPPING")
    check(value>=1 and value<=dst.fxCount+1,"INVALID_FX_POSITION")
    step.index=value-1
    item.op,item.source_fx_ref,item.source_state_ref,item.position="fx.copy",n.ref,x.state_ref,value
    dst.fxCount=dst.fxCount+1
  else
    check(x.kind=="ReaEQ","FX_STATE_UNSUPPORTED")
    check(value>=0 and value<x.preset.count,"INVALID_PRESET")
    step.wanted=value
    item.op,item.fx_ref,item.preset_index,item.before,item.state_ref="fx.set_preset",n.ref,value,x.preset,x.state_ref
  end
  return step,item
end

local function sameHost(a,b)
  return a.base==b.base and a.preset.count==b.preset.count and
    a.values[#a.values-1]==b.values[#b.values-1]
end
local function difference(a,b)
  local d={bindings_changed=0,values_changed=0,bands_changed=0,private_state_verified=false,
           audio_verified=false,parameters_before=#a.ids,parameters_after=#b.ids}
  for i=1,math.max(#a.ids,#b.ids) do
    if a.ids[i]~=b.ids[i] then d.bindings_changed=d.bindings_changed+1
    elseif a.values[i]~=b.values[i] then
      d.values_changed=d.values_changed+1
      d.first_value_change=d.first_value_change or {index=i-1,before=a.values[i],after=b.values[i]}
    end
  end
  for i=1,math.max(#a.bands,#b.bands) do
    local x,y=a.bands[i],b.bands[i]
    if not x or not y or x.type~=y.type or x.enabled~=y.enabled then
      d.bands_changed=d.bands_changed+1
      d.first_band_change=d.first_band_change or {index=i-1,before=x,after=y}
    end
  end
  return d
end
local function readSource(step)
  local src=step.src
  order(src)
  local x=capture(src.t,step.node)
  check(x.stamp==step.before.stamp,"FX_STATE_CHANGED")
end
function T.verify(step)
  local o,n=step.dst,step.added or step.node
  if step.added then readSource(step) end
  order(o)
  local x=capture(o.t,n)
  check(step.confirmed and x.stamp==step.confirmed.stamp,"FX_STATE_CHANGED")
  local row={op=step.added and "fx.copy" or "fx.set_preset",track_ref=o.actual,fx_ref=n.ref,
             plugin=x.kind,position=n.idx+1,preset=x.preset,state_ref=x.state_ref,state_evidence=step.evidence}
  if step.added then row.source_fx_ref,row.source_state_ref=step.node.ref,step.before.state_ref end
  return row
end
local function routes(t)
  local info={number(t,"I_NCHAN"),number(t,"B_MAINSEND")}
  for cat=-1,1 do
    local count=r.GetTrackNumSends(t,cat)
    check(count<=512,"RESULT_TOO_LARGE")
    info[#info+1]=count
    for j=0,count-1 do
      for _,field in ipairs({"I_SRCCHAN","I_DSTCHAN","I_MIDIFLAGS","I_SENDMODE","B_MUTE","D_VOL","D_PAN"}) do
        info[#info+1]=string.pack("d",r.GetTrackSendInfo_Value(t,cat,j,field))
      end
    end
  end
  return table.concat(info,":")
end
function T.apply(step,remember)
  local src,o,n,b=step.src,step.dst,step.node,step.before
  local t=o.t
  trackSafe(t)
  order(o)
  local prior=routes(t)
  readSource(step)
  remember(step)
  if step.wanted then
    check(r.TrackFX_SetPresetByIndex(t,n.idx,step.wanted),"PRESET_WRITE_FAILED")
    local x=capture(t,n)
    check(x.preset.index==step.wanted and sameHost(b,x),"PRESET_UNVERIFIED")
    local d=difference(b,x)
    step.evidence=d
    if d.bindings_changed+d.values_changed+d.bands_changed==0 then
      step.unchanged=x.stamp==b.stamp
      check(false,"PRESET_UNVERIFIED")
    end
    step.confirmed=x
  else
    local k=step.index
    -- CopyToTrack returns void. Check the sole insertion and capture the
    -- first observable GUID before querying any other plug-in property.
    r.TrackFX_CopyToTrack(src.t,n.idx,t,k,false)
    local id=r.TrackFX_GetFXGUID(t,k)
    check(id and id~="" and id~=n.id and r.TrackFX_GetCount(t)==#o.layout+1,"FX_COPY_FAILED")
    for _,old in ipairs(src.layout) do check(old.id~=id,"FX_COPY_FAILED") end
    for _,old in ipairs(o.layout) do check(old.id~=id,"FX_COPY_FAILED") end
    step.added={id=id,idx=k,ident=n.ident,parent={idx=-1,id=""},ref=o.actual.."_fx_"..id:gsub("[{}%-]","")}
    T.insert(o,step.added)
    local x=capture(t,step.added)
    check(x.stamp==b.stamp,"FX_COPY_FAILED")
    step.confirmed=x
    step.evidence={parameters_checked=#x.ids,bands_checked=x.bands and #x.bands or nil,
                   private_state_verified=false,audio_verified=false}
  end
  check(prior==routes(t),"FX_ROUTING_CHANGED")
  return T.verify(step)
end

-- Restore only an acknowledged selection still in the exact observed state.
-- Reapplying the previous slot alone would discard hand adjustments.
local function restore(step)
  local t,n,b=step.dst.t,step.node,step.before
  local x=capture(t,n)
  if x.stamp==b.stamp then return true end
  if not step.confirmed or x.stamp~=step.confirmed.stamp then return false end
  if x.preset.index~=b.preset.index then
    -- In the stock ReaEQ, -2 restores the unselected factory layout.
    -- Never forward a negative caller index or the read error sentinel.
    if not b.preset.index then
      if b.preset.status~="none" or #b.ids~=19 then return false end
      for i,typ in ipairs({0,8,8,1,4}) do
        if b.bands[i].type~=typ then return false end
      end
    end
    if not r.TrackFX_SetPresetByIndex(t,n.idx,b.preset.index or -2) then return false end
    x=capture(t,n)
  end
  local diff=difference(b,x)
  if x.preset.index~=b.preset.index or x.preset.name~=b.preset.name or not sameHost(b,x)
    or diff.bindings_changed~=0 then return false end
  -- Absolute band slots are not interchangeable with the type-relative
  -- indices used by the EQ helper. Never guess the latter during recovery.
  for i,band in ipairs(b.bands) do
    if x.bands[i].type~=band.type then return false end
  end
  -- Restore acknowledged dials before the absolute band switch. The
  -- switch can take effect while returning false, which must end writes.
  for i=1,#b.values-3 do
    if x.values[i]~=b.values[i] then
      if capture(t,n).stamp~=x.stamp then return false end
      local ok=r.TrackFX_SetParamNormalized(t,n.idx,i-1,b.values[i])
      if not r.TrackFX_EndParamEdit(t,n.idx,i-1) or not ok then return false end
      local after=capture(t,n)
      local delta=difference(x,after)
      if after.values[i]~=b.values[i] or delta.values_changed~=1 or delta.bindings_changed~=0
        or delta.bands_changed~=0 or not sameHost(x,after) or x.preset.index~=after.preset.index then return false end
      x=after
    end
  end
  for i,band in ipairs(b.bands) do
    if x.bands[i].enabled~=band.enabled then
      if capture(t,n).stamp~=x.stamp then return false end
      -- The documented absolute switch can return false after taking effect.
      -- Verify the exact one-field difference before doing anything further.
      local ack=r.TrackFX_SetNamedConfigParm(t,n.idx,"BANDENABLED"..(i-1),band.enabled and "1" or "0")
      local after=capture(t,n)
      local delta=difference(x,after)
      if not ack then return after.stamp==b.stamp end
      if after.bands[i].enabled~=band.enabled or after.bands[i].type~=band.type
        or delta.bands_changed~=1 or delta.values_changed~=0 or delta.bindings_changed~=0
        or not sameHost(x,after) or x.preset.index~=after.preset.index then return false end
      x=after
    end
  end
  return capture(t,n).stamp==b.stamp
end
function T.reverse(step)
  local o=step.dst
  if step.wanted then return restore(step) end
  local n,t=step.added,o.t
  if not n then order(o);return true end
  order(o)
  if not step.confirmed or capture(t,n).stamp~=step.confirmed.stamp then return false end
  fxAvailable(t,n)
  if not r.TrackFX_Delete(t,n.idx) then return false end
  remove(o,n.idx)
  return true
end
return T

end)()
sampler=(function()
-- A stock RS5k exposes a public slot list and two identifiable key controls.
-- Keep native paths and the file object token inside this synchronous Action.
local S={}
local function norm(path) return (path:gsub("\\","/")) end
local function stock(id,installed)
  if type(id)~="string" or not id:lower():find("reasamplomatic.dll",1,true) then return false end
  local expected=norm(r.GetExePath()):lower().."/plugins/fx/reasamplomatic.dll"
  id=norm(id):lower()
  return id==expected.."<1920167789" or (installed and id==expected)
end
S.stock=stock
-- State lives for one synchronous Action only. Never resolve a revoked
-- reference against a fresh selection while unwinding a failed step.
local unavailable="SAMPLE_ROOT_UNAVAILABLE"
local selected,used,lost
local function permitted()
  if used and not lost and r.MarineRead_Sample("!")~="OK" then lost=true end
  return not lost
end
function S.guard()
  requireThat(permitted(),unavailable)
end
local function extra()
  if not permitted() then return end
  if selected==nil then selected=sampleRoot() or false end
  return selected
end
local function projectDir()
  local current,path=r.EnumProjects(-1,"")
  if current~=proj then return nil,"PROJECT_CHANGED" end
  local base=path and path:match("^(.*[/\\])[^/\\]+$")
  if not base then return nil,"SAVE_PROJECT_FIRST" end
  return norm(base)
end
local function asset(name,ref,clip)
  local base,err=projectDir()
  if not base then return nil,err end
  -- Keep control commands and the root delimiter out of legacy filenames.
  if name:find("|",1,true) or name=="?" or name=="!" then return nil,"INVALID_MEDIA_NAME" end
  local folder
  if ref then
    local v=extra()
    if not v or v.root_ref~=ref then return nil,unavailable end
    folder,used=v.folder,true
  end
  if not r.MarineRead_Sample then return nil,"SAMPLE_UNAVAILABLE" end
  local reply=r.MarineRead_Sample(clip and "|"..name or ref and ref.."|"..name or name) or ""
  if ref and (reply=="ERR "..unavailable or not permitted()) then
    lost=true
    return nil,unavailable
  end
  local sha,id,size,channels,sr,frames
  if clip then
    sha,id,size=reply:match("^CLIP (%x+) (%x+) (%d+)$")
  else
    sha,id,size,channels,sr,frames=reply:match("^OK (%x+) (%x+) (%d+) ([12]) (%d+) (%d+)$")
  end
  if not sha or #sha~=64 or #id~=64 then
    return nil,reply:match("^ERR ([A-Z_]+)$") or "SAMPLE_UNAVAILABLE"
  end
  return {path=(base..(folder or "Media").."/"..name):gsub("/","\\"),token=id,
          public={file=name,root_ref=ref,folder=folder,sha256=sha,bytes=tonumber(size),
          channels=tonumber(channels),sample_rate_hz=tonumber(sr),frames=tonumber(frames)}}
end
-- Match a whole directory prefix. Never infer a root from the leaf name.
local function localSlot(path,mediaOnly)
  local base,err=projectDir()
  if not base then return nil,err end
  path=norm(path)
  local prefix,ref=base.."Media/"
  if path:sub(1,#prefix)~=prefix then
    if mediaOnly then return nil,"SAMPLE_OUTSIDE_PROJECT" end
    local v=extra()
    if not v then return nil,"SAMPLE_OUTSIDE_PROJECT" end
    prefix,ref=base..v.folder.."/",v.root_ref
  end
  local name=path:sub(#prefix+1)
  if path:sub(1,#prefix)~=prefix or not safe(name) or not name:match("^[^.:|]+%.wav$") or name:find("//",1,true) then
    return nil,"SAMPLE_OUTSIDE_PROJECT"
  end
  return name,nil,ref
end

-- Only sampler slots may use a selected folder. Both the requested relative
-- name and the actual source reported by REAPER must resolve under Media.
function S.clipFile(name)
  return asset(norm(name),nil,true)
end
function S.mediaSource(path,clip)
  local name,err=localSlot(path,true)
  if not name then return nil,err end
  return asset(name,nil,clip)
end

-- A missing reply and an empty string can both be observed on an empty
-- instance. Neither one proves the sampler's playback cache has been cleared.
local function slots(t,k,detail)
  local function get(key) return reader.fxGet(t,k,key) end
  local first=get("FILE")
  local list,paths,complete,gap=array(),{},true,false
  local primary
  for i=0,128 do
    local path=get("FILE"..i)
    if i==0 and first~=path then complete=false end
    if not path or path=="" then
      if path=="" and i>0 then complete=false end
      gap=true
    elseif i==128 then complete=false
    else
      if gap then complete=false end
      paths[#paths+1]=string.pack("I4s4",i,path)
      local name,why,ref=localSlot(path)
      local item={slot=i,file=name,error=why,root_ref=ref,folder=ref and selected.folder}
      if name and detail then
        local a,err=asset(name,ref)
        if a then
          -- Preserve the exact, already validated spelling for recovery.
          a.path=path
          item=a.public
          item.slot=i
          if i==0 then primary=a end
        elseif err=="INVALID_MEDIA_NAME" or err==unavailable then
          item={slot=i,error=err==unavailable and unavailable or "SAMPLE_OUTSIDE_PROJECT"}
        else item.error=err end
      end
      list[#list+1]=item
    end
  end
  if not gap or first~=get("FILE0") then complete=false end
  return list,complete,primary,table.concat(paths)
end
local keys={key_start={id="3:_Note_range_start",name="Note range start"},
            key_end={id="4:_Note_range_end",name="Note range end"}}
local function endpoint(t,n,field)
  local pin=keys[field]
  local i=r.TrackFX_GetParamFromIdent(t,n.idx,pin.id)
  local b=i and reader.fxBinding(t,n,i)
  if not b or b.key~=pin.id or b.name~=pin.name then return nil,"SAMPLE_KEYS_UNAVAILABLE" end
  local value=r.TrackFX_GetParamNormalized(t,n.idx,i)
  if type(value)~="number" or not (value>=0 and value<=1) then return nil,"SAMPLE_KEYS_UNAVAILABLE" end
  local key=math.floor(value*127+.5)
  local ok,text=r.TrackFX_GetFormattedParamValue(t,n.idx,i,"")
  if math.abs(value-key/127)>1e-7 or not ok or text~=tostring(key)
    or fxDisplay(t,n,i,key/127)~=text then return nil,"SAMPLE_KEYS_UNAVAILABLE" end
  if not reader.fxParamSafe(t,n,i) then return key,"PARAM_CONTROLLED" end
  return key
end
function S.inspect(t,n)
  if not stock(n.ident) or reader.fxGet(t,n.idx,"fx_type")~="VSTi" then return end
  local mode=reader.fxGet(t,n.idx,"MODE")
  local list,complete,active,pathKey=slots(t,n.idx,true)
  local low,why=endpoint(t,n,"key_start")
  local high,why2=endpoint(t,n,"key_end")
  local keyError=why or why2
  local slotError
  if not complete then slotError="SAMPLE_LIST_INCOMPLETE"
  elseif #list>1 then slotError="SAMPLE_MULTIPLE" end
  if not mode or not mode:match("^%d+$") then mode=nil;slotError="SAMPLE_UNSUPPORTED" end
  keyError=slotError or keyError
  local fileError=slotError or (#list==0 and "SAMPLE_EMPTY") or (list[1] and list[1].error)
  if not fileError and not active then fileError="SAMPLE_UNAVAILABLE" end
  if #list>0 and not active then keyError=keyError or fileError end
  if not fileError and not (low and high) then fileError="SAMPLE_KEYS_UNAVAILABLE" end
  local info={instance_guid=n.id,mode=mode,slots=list,slots_complete=complete,key_start=low,key_end=high,
    file_writable=not fileError,file_blocked_reason=fileError,
    keys_writable=not keyError,keys_blocked_reason=keyError,trigger_verified=false,reopen_verified=false}
  return {info=info,active=active,pathKey=pathKey,low=low,high=high,mode=mode}
end

-- Capture only public state, never plug-in chunks. A chain position or a
-- surviving GUID alone is not evidence that a failed batch still owns an FX.
local function surface(t,k,skipKeys,guardControls,reverse,deleting)
  local count=r.TrackFX_GetNumParams(t,k)
  if not count or count<0 or count>4096 then return end
  local n=guardControls and {idx=k,parent={idx=-1}}
  local parts={string.pack("s4s4s4BBI4",reader.fxGet(t,k,"fx_ident") or "",
    reader.fxGet(t,k,"renamed_name") or "",reader.fxGet(t,k,"fx_name") or "",
    r.TrackFX_GetOffline(t,k) and 1 or 0,r.TrackFX_GetEnabled(t,k) and 1 or 0,count)}
  for offset=0,count-1 do
    local i=reverse and count-1-offset or offset
    local ok,id=r.TrackFX_GetParamIdent(t,k,i,"")
    local x=r.TrackFX_GetParamNormalized(t,k,i)
    if type(x)~="number" or not (x>=0 and x<=1) then return end
    -- An envelope, modulation or parameter link need not move the dial.
    if deleting then
      if not tones.uncontrolled(t,n,i) then return end
    elseif n and not reader.fxParamSafe(t,n,i) then return end
    local skip=skipKeys and ok and (id==keys.key_start.id or id==keys.key_end.id)
    parts[i+2]=skip and "" or string.pack("s4d",ok and id or "",x)
  end
  return table.concat(parts)
end
local function stamp(step,reverse,deleting)
  local t,k,initializing=step.dst.t,step.added.idx,step.sample
  local state=surface(t,k,initializing,true,reverse,deleting)
  -- Initialized slots and keys have their own acknowledged history. Never
  -- refresh the other controls from a later, possibly unrelated read.
  if initializing then return state end
  if not state then return end
  local extra=tones.addedStamp(t,k)
  if not extra then return end
  state=state..extra
  if stock(reader.fxGet(t,k,"fx_ident")) then
    local _,ok,_,paths=slots(t,k,false)
    if not ok then return end
    for _,pin in pairs(keys) do
      local i=r.TrackFX_GetParamFromIdent(t,k,pin.id)
      if not i or i<0 then return end
    end
    state=state..string.pack("s4s4",reader.fxGet(t,k,"MODE") or "",paths)
  end
  return state,extra~=""
end
-- Missing or unstable host evidence disallows deletion, not insertion.
-- Keep it separate from the sampler's acknowledged slot and key changes.
local function hostState(step,reverse)
  local ok,value=pcall(tones.appendHost,step.dst.t,step.added.idx,reverse)
  if ok then return value end
end
function S.capture(step)
  local host=hostState(step,false)
  local state,guard=stamp(step,false)
  -- Only stock tones with an observed preset and pin map promise this
  -- extra check on success. Unknown additions keep their prior contract.
  if guard then requireThat(stamp(step,true)==state,"FX_STATE_CHANGED") end
  if host and hostState(step,true)==host then step.appendHost=host end
  step.snapshot,step.guardState=state,guard
end

local function equalAsset(x,y)
  return x==y or x and y and x.public.root_ref==y.public.root_ref
    and x.token==y.token and x.public.sha256==y.public.sha256
end
local function summary(a,low,high)
  local x={key_start=low,key_end=high,slot_empty=not a}
  if a then for k,v in pairs(a.public) do x[k]=v end end
  return x
end
local function decodeSpec(spec,decode)
  local fields,ref=spec:match("^(.*),(sr_[0-9a-f]+)$")
  if ref then
    requireThat(#ref==35 and fields:sub(1,1)~="-","BAD_QUERY")
    spec=fields
  end
  local file,start,finish,hash=spec:match("^([%x%-]+),([%d%-]+),([%d%-]+)(.*)$")
  requireThat(file and spec~="-,-,-","BAD_QUERY")
  if hash=="" then hash=nil
  else
    hash=hash:match("^,([0-9a-f]+)$")
    requireThat(file~="-" and hash and #hash==64,"BAD_QUERY")
  end
  local function key(s)
    if s=="-" then return end
    local n=tonumber(s)
    requireThat(n and n%1==0 and n>=0 and n<=127,"INVALID_KEY_RANGE")
    return n
  end
  return file~="-" and norm(decode(file)) or nil,key(start),key(finish),hash,ref
end
local function describe(x)
  local prefix=x.root_ref and ("["..x.root_ref.."] "..x.folder.."/") or "Media/"
  local f=x.file and (prefix..x.file.." [SHA-256 "..x.sha256.."]") or "空文件槽"
  return f.." · MIDI "..x.key_start.."–"..x.key_end
end
function S.plan(t,n,entry,spec,decode,depend)
  local name,start,finish,hash,ref=decodeSpec(spec,decode)
  local s={keys=start~=nil or finish~=nil}
  local function available(ok,reason,field)
    if ok then return end
    local path=array()
    path[1],path[2]="operations",result.operation_index-1
    if not n then path[3]="sample" end
    path[#path+1]=field
    error({error=reason,operation_index=result.operation_index,path=path},0)
  end
  if ref then
    local v=extra()
    available(v and v.root_ref==ref,unavailable,"root_ref")
    s.extra=true
  end
  local old
  if n then
    old=S.inspect(t,n)
    requireThat(old,"SAMPLE_UNSUPPORTED")
    local info=old.info
    if name then available(info.file_writable,info.file_blocked_reason,"fx_ref") end
    if s.keys then available(info.keys_writable,info.keys_blocked_reason,"fx_ref") end
    depend(old.mode);depend(old.low);depend(old.high)
    depend(old.pathKey);depend(old.active and old.active.token or "-")
    depend(old.active and old.active.public.sha256 or "-")
    if old.active and old.active.public.root_ref then
      depend(old.active.public.root_ref)
      s.extra=true
    end
    s.before=old
  else
    requireThat(entry and entry.row.instrument and stock(entry.ident,true),"SAMPLE_UNSUPPORTED")
  end
  local low,high=old and old.low or 0,old and old.high or 127
  s.low,s.high=start or low,finish or high
  requireThat(s.low<=s.high,"INVALID_KEY_RANGE")
  if name then
    local a,reason=asset(name,ref)
    available(a,reason,reason==unavailable and "root_ref" or "file")
    -- A matching slot name after a project move does not attest its content.
    -- Check the caller's prior digest before considering an operation a no-op.
    available(not hash or a.public.sha256==hash,"SAMPLE_HASH_MISMATCH","if_sha256")
    depend(a.token);depend(a.public.sha256)
    if ref then depend(ref) end
    a.public.slot=0
    s.file=a
  end
  local before=summary(old and old.active,low,high)
  local after=summary(s.file or old and old.active,s.low,s.high)
  local text=(old and describe(before) or "新建空实例").." → "..describe(after).."（未试听、未重开）"
  local same=old and (not s.file or equalAsset(s.file,old.active)) and s.low==low and s.high==high
  return s,{before=before,after=after,trigger_verified=false,reopen_verified=false},text,same
end

local function currentNode(step)
  return currentFx(step.dst,step.node or step.added)
end
local function read(step)
  if step.sample.extra then S.guard() end
  local t,n=step.dst.t,currentNode(step)
  local x=S.inspect(t,n)
  if step.sample.extra then S.guard() end
  requireThat(x and x.mode and x.info.slots_complete and #x.info.slots<=1 and
    (#x.info.slots==0 or x.active) and x.low and x.high,"SAMPLE_READBACK_FAILED")
  requireThat(currentNode(step).idx==n.idx,"STALE_FX")
  return x
end
local function matches(x,file,low,high,mode)
  return equalAsset(x.active,file) and x.low==low and x.high==high and x.mode==mode
end
local function sameState(x,y)
  return matches(x,y.active,y.low,y.high,y.mode) and x.pathKey==y.pathKey
end
local function matchesNow(step,reverse,deleting)
  local s=step.sample
  if not step.snapshot or (s and (s.pending or not s.confirmed)) then return false end
  if stamp(step,reverse,deleting)~=step.snapshot then return false end
  if not s then return true end
  local ok,x=pcall(read,step)
  return ok and sameState(x,s.confirmed)
end
function S.owns(step,deleting)
  local host=step.appendHost
  if deleting and (not host or hostState(step,false)~=host) then return false end
  return matchesNow(step,false,deleting) and matchesNow(step,true,deleting)
    and (not deleting or hostState(step,true)==host)
end
local function writable(x,s)
  if s.keys then requireThat(x.info.keys_writable,x.info.keys_blocked_reason) end
end
local function write(step,x,field,target,writeTarget,remember)
  local t,n=step.dst.t,currentNode(step)
  local s=step.sample
  local function begin()
    writeTarget(step,n.idx)
    if s.extra then S.guard() end
    if remember and #s.owned==0 then remember(step) end
  end
  local a,lo,hi=x.active,x.low,x.high
  local other=surface(t,n.idx,true,step.added)
  requireThat(other,"SAMPLE_UNSUPPORTED")
  -- A previous field's successful readback cannot authorize overwriting
  -- a later edit, even when the instance predates this plan.
  local current=read(step)
  requireThat((not step.added or other==step.snapshot) and sameState(current,x),"SAMPLE_READBACK_FAILED")
  if field=="file" then
    local checked,err=asset(target.public.file,target.public.root_ref)
    requireThat(equalAsset(checked,target),err==unavailable and unavailable or "SAMPLE_CHANGED")
    -- FILE0 may take effect before DONE. Do not claim an unacknowledged
    -- assignment as our own, even if the slot currently names the target.
    begin()
    s.pending=true
    requireThat(r.TrackFX_SetNamedConfigParm(t,n.idx,"FILE0",target.path),"SAMPLE_WRITE_FAILED")
    a=target
    local staged=read(step)
    requireThat(matches(staged,a,lo,hi,x.mode) and surface(t,n.idx,true)==other,"SAMPLE_READBACK_FAILED")
    writeTarget(step,n.idx)
    if s.extra then S.guard() end
    requireThat(r.TrackFX_SetNamedConfigParm(t,n.idx,"DONE",""),"SAMPLE_WRITE_FAILED")
  else
    requireThat(current.info.keys_writable,current.info.keys_blocked_reason)
    local k=r.TrackFX_GetParamFromIdent(t,n.idx,keys[field].id)
    if field=="key_start" then lo=target else hi=target end
    requireThat(lo<=hi and fxDisplay(t,n,k,target/127)==tostring(target),"INVALID_KEY_RANGE")
    begin()
    requireThat(setFxParam(step,n,k,target/127),"SAMPLE_WRITE_FAILED")
  end
  local after=read(step)
  requireThat(matches(after,a,lo,hi,x.mode) and surface(t,n.idx,true)==other,"SAMPLE_READBACK_FAILED")
  if field=="file" then s.pending=nil end
  return after
end

function S.verify(step)
  local s=step.sample
  local now=read(step)
  writable(now,s)
  requireThat(matches(now,s.file or s.before.active,s.low,s.high,s.before.mode),"SAMPLE_READBACK_FAILED")
  local result=summary(now.active,now.low,now.high)
  result.instance_guid=now.info.instance_guid
  result.slots_verified,result.keys_verified=true,true
  result.trigger_verified,result.reopen_verified=false,false
  return result
end
function S.apply(step,writeTarget,remember)
  local s=step.sample
  local x=read(step)
  if step.added then
    requireThat(not x.active and x.low==0 and x.high==127,"SAMPLE_DEFAULT_CHANGED")
    s.before,s.confirmed=x,x
  else
    requireThat(sameState(x,s.before),"PLAN_CHANGED")
  end
  writable(x,s)
  s.owned={}
  local function change(field,old,want)
    if old==want then return end
    x=write(step,x,field,want,writeTarget,remember)
    s.owned[#s.owned+1]={field=field,old=old,value=want}
    if step.added then
      s.confirmed=x
      requireThat(matchesNow(step,false),"SAMPLE_READBACK_FAILED")
    end
  end
  if s.file and not equalAsset(x.active,s.file) then change("file",x.active,s.file) end
  -- Moving a range above its previous top must raise the top first. In
  -- every other case the new bottom is already legal. Reverse in LIFO order.
  if s.low>x.high then change("key_end",x.high,s.high) end
  change("key_start",x.low,s.low)
  change("key_end",x.high,s.high)
  return S.verify(step)
end
function S.reverse(step,writeTarget)
  local s=step.sample
  local function undo(a)
    local x=read(step)
    if a.field=="file" then
      if equalAsset(x.active,a.value) then write(step,x,a.field,a.old,writeTarget) end
    elseif x.info[a.field]==a.value then
      write(step,x,a.field,a.old,writeTarget)
    end
  end
  for i=#s.owned,1,-1 do pcall(undo,s.owned[i]) end
  local x,b=read(step),s.before
  return not s.pending and sameState(x,b)
end
function S.residue(step,index)
  local s=step.sample
  local n=step.node or step.added
  local row={journal_step=index,operation_index=step.operation,fx_ref=n and n.ref,track_ref=step.dst.actual,
             trigger_verified=false,reopen_verified=false}
  local ok,x=pcall(read,step)
  if not ok then row.error=s.extra and lost and unavailable or "SAMPLE_UNVERIFIED";return row end
  row.instance_retained=step.added and true or nil
  row.observed=summary(x.active,x.low,x.high)
  local b=s.before
  row.slot_unrestored=s.pending or not b or not equalAsset(x.active,b.active) or x.pathKey~=b.pathKey
  row.key_start_unrestored=not b or x.low~=b.low
  row.key_end_unrestored=not b or x.high~=b.high
  return row
end
return S

end)()

local function describeFx(row,t)
  local s=fxTree(t)
  if not a[5] then
    row.fx=array()
    for i,n in ipairs(s.order) do row.fx[i]=fxInfo(t,n) end
    return
  end
  local n=resolveFx(t,a[5])
  fxAvailable(t,n)
  local offset,limit=tonumber(a[6]),tonumber(a[7])
  local count=r.TrackFX_GetNumParams(t,n.idx)
  local term=unpackName(a[10])
  requireThat(offset and offset>=0 and offset%1==0 and limit and limit%1==0 and limit>=1 and limit<=64
    and (not a[9] or a[9]=="options" or (a[9]=="-" and (term or a[11]))) and
    (not a[11] or a[11]=="state") and not a[12],"BAD_QUERY")
  requireThat(offset<=count,"STALE_CURSOR")
  local total,page,token=count,{}
  if term or count>limit or a[8]~="-" then
    -- A preset may replace or reorder controls without changing the count.
    -- Read identity only for matching slots, values only for the current page.
    local hash=fold(fold(fold(5381,n.ref),n.ident),tostring(count))
    total,page,token=scanParams(t,n,count,offset,limit,term,hash)
  else
    for k=offset,math.min(count,offset+limit)-1 do page[#page+1]=k end
  end
  requireThat(offset<=total and ((offset==0 and a[8]=="-") or (token and a[8]==token)),"STALE_CURSOR")
  local info=fxInfo(t,n)
  tones.describe(t,n,info,a[11]=="state")
  local sample=sampler.inspect(t,n)
  if sample then info.sampler=sample.info end
  row.fx=array()
  row.fx[1]=info
  info.parameters=array()
  for _,k in ipairs(page) do
    local p=parameter(t,n,k)
    if a[9]~="options" then p.options=nil end
    info.parameters[#info.parameters+1]=p
  end
  requireThat(count==r.TrackFX_GetNumParams(t,n.idx) and r.TrackFX_GetFXGUID(t,n.idx)==n.id,
              "SNAPSHOT_CHANGED")
  result.total=total
  if offset+limit<total then result.next_offset=offset+limit;result.page_version=token end
end

-- Positions are absolute musical ticks. No tempo chunk or file path crosses IPC.
local tempoIO=(function()
  local function read()
    local n,d,b=r.TimeMap_GetTimeSigAtTime(proj,0)
    local initial={numerator=n,denominator=d,tempo_bpm=b}
    local hash=fold(5381,string.format("%d/%d:%.9f",n,d,b))
    local points=array()
    for i=0,r.CountTempoTimeSigMarkers(proj)-1 do
      local ok,t,bar,_,bpm,num,den,linear=r.GetTempoTimeSigMarker(proj,i)
      requireThat(ok,"TEMPO_UNAVAILABLE")
      local tick=r.TimeMap2_timeToQN(proj,t)*960
      if math.abs(tick-math.floor(tick+.5))<1e-5 then tick=math.floor(tick+.5) end
      -- The host serializes times with finite precision. A restored map can
      -- differ by a fraction of a nanosecond, but must retain musical positions.
      hash=fold(hash,string.format("|%.9f:%.9f:%.6f:%d/%d:%d",t,bpm,tick,num,den,linear and 1 or 0))
      points[i+1]={tick=tick,start_ms=t*1000,bar=bar+1,tempo_bpm=bpm,linear=linear,
        numerator=num>0 and num or nil,denominator=den>0 and den or nil}
    end
    return string.format("%016x",hash),points,initial
  end
  local function same(a,b)
    return a and b and math.abs(a.tempo_bpm-b.tempo_bpm)<1e-7 and a.numerator==b.numerator
      and a.denominator==b.denominator and a.linear==b.linear and math.abs(a.tick-b.tick)<1e-5
  end
  local function prepare(version,raw)
    local stamp,points,initial=read()
    requireThat(stamp==version,"TEMPO_CHANGED")
    requireThat(#raw>0 and #raw%28==0 and #raw<=256*28,"INVALID_TEMPO")
    local edits,expected=array(),{}
    local last,i=-1,1
    local function keep()
      expected[#expected+1]=points[i];i=i+1
    end
    for j=1,#raw,28 do
      local data=raw:sub(j,j+27):gsub("%x%x",function(hex) return string.char(tonumber(hex,16)) end)
      local tick,bpm,n,d=string.unpack(">I4dBB",data)
      requireThat(tick>last and tick<=100000000 and bpm>=20 and bpm<=400,"INVALID_TEMPO")
      requireThat((n==0 and d==0) or (n>=1 and n<=32 and d>=1 and d<=32 and d&(d-1)==0),"INVALID_METER")
      -- REAPER anchors an empty map at zero on the first later marker.
      -- Show this implicit change in the preview and verify it like any other.
      if j==1 and #points==0 and tick>0 then
        local origin={tick=0,tempo_bpm=initial.tempo_bpm,linear=false,
          numerator=initial.numerator,denominator=initial.denominator}
        expected[1]=origin
        edits[1]={after=origin,index=0}
      end
      last=tick
      while points[i] and points[i].tick<tick do keep() end
      local old=points[i] and points[i].tick==tick and points[i] or nil
      if old then i=i+1 end
      local meter=old or (tick==0 and initial or {})
      local p={tick=tick,tempo_bpm=bpm,linear=old and old.linear or false,
        numerator=n>0 and n or meter.numerator,denominator=d>0 and d or meter.denominator}
      -- A point inserted into a ramp would require solving a different time map.
      requireThat(old or not expected[#expected] or not expected[#expected].linear,"TEMPO_RAMP_INSERT")
      if not same(old,p) then edits[#edits+1]={before=old,after=p,index=#expected} end
      expected[#expected+1]=p
    end
    while points[i] do keep() end
    return {edits=edits,expected=expected,version=stamp,initial=initial}
  end
  local function snapshot(step)
    requireThat(r.GetPlayState()==0 and read()==step.version,"TEMPO_CHANGED")
    local master=r.GetMasterTrack(proj)
    local env=r.GetTrackEnvelopeByChunkName(master,"<TEMPOENVEX") or r.GetTrackEnvelopeByName(master,"Tempo map")
    requireThat(env,"TEMPO_UNAVAILABLE")
    local ok,s=r.GetEnvelopeStateChunk(env,"",false)
    requireThat(ok and #s<=4*1024*1024,"TEMPO_UNAVAILABLE")
    step.env,step.chunk=env,s
  end
  local function write(step)
    for i,edit in ipairs(step.edits) do
      local p=edit.after
      local pos=r.TimeMap2_QNToTime(proj,p.tick/960)
      requireThat(r.SetTempoTimeSigMarker(proj,edit.before and edit.index or -1,pos,-1,-1,
        p.tempo_bpm,p.numerator or 0,p.denominator or 0,p.linear),"TEMPO_WRITE_FAILED")
      step.done=i
    end
    r.UpdateTimeline()
    local version,points=read()
    requireThat(#points==#step.expected,"TEMPO_READBACK_FAILED")
    for i,p in ipairs(step.expected) do requireThat(same(points[i],p),"TEMPO_READBACK_FAILED") end
    return {op="tempo.write",tempo_version=version,updated=#step.edits,total=#points}
  end
  local function restore(step,setClock)
    -- Reverse in native order so REAPER rebuilds the time map and retimes
    -- beat-attached items. A chunk restore alone can leave stale QN positions.
    for i=step.done or 0,1,-1 do
      local edit=step.edits[i]
      local old=edit.before
      if old then
        local _,pos=r.GetTempoTimeSigMarker(proj,edit.index)
        if not r.SetTempoTimeSigMarker(proj,edit.index,pos,-1,-1,old.tempo_bpm,
            old.numerator or 0,old.denominator or 0,old.linear) then break end
      else
        if edit.after.tick==0 and not setClock(step.initial) then break end
        if not r.DeleteTempoTimeSigMarker(proj,edit.index) then break end
      end
    end
    r.UpdateTimeline()
    if read()==step.version then return true end
    -- REAPER keeps a separate project base tempo even after the first point is removed.
    if step.edits[1].after.tick==0 and not setClock(step.initial) then return false end
    if not r.SetEnvelopeStateChunk(step.env,step.chunk,false) then return false end
    r.UpdateTimeline()
    return read()==step.version
  end
  return {read=read,prepare=prepare,snapshot=snapshot,write=write,restore=restore}
end)()
-- Track and item GUIDs identify the object. A version protects its contents
-- between reading it and submitting an edit, independently of selection.
local function itemGuid(it)
  local ok,g=r.GetSetMediaItemInfo_String(it,"GUID","",false)
  requireThat(ok and #g>0,"ITEM_UNAVAILABLE")
  return (g:gsub("[{}%-]",""))
end
local function itemRef(it)
  return ref(r.GetMediaItemTrack(it)).."_i_"..itemGuid(it)
end
local function itemVersion(it)
  local ok,s=r.GetItemStateChunk(it,"",false)
  requireThat(ok and #s<=4*1024*1024,"ITEM_UNAVAILABLE")
  return string.format("%016x",fold(5381,(s:gsub("\n%s*SEL [^\n]*","")))),s
end
-- Used only by this Action's read/preflight. Never reuse a handle at commit.
local itemsByTrack={}
local function findItem(id,guard)
  local tr=id:match("^(t_%x+_%x+)_i_%x+$")
  requireThat(tr,"STALE_ITEM")
  local items=itemsByTrack[tr]
  if not items then
    items={}
    for i=0,count-1 do
      if guard and i%256==0 then guard() end
      local t=r.GetTrack(proj,i)
      if ref(t)==tr then
        for j=0,r.CountTrackMediaItems(t)-1 do
          if guard and j%256==0 then guard() end
          local it=r.GetTrackMediaItem(t,j)
          local key=tr.."_i_"..itemGuid(it)
          items[key]=items[key]==nil and it or false
        end
      end
    end
    itemsByTrack[tr]=items
  end
  requireThat(items[id]~=false,"AMBIGUOUS_ITEM")
  requireThat(items[id],"STALE_ITEM")
  return items[id]
end
local function itemInfo(it)
  local take=r.GetActiveTake(it)
  local function get(k) return r.GetMediaItemInfo_Value(it,k) end
  local start,len=get("D_POSITION"),get("D_LENGTH")
  local midi=take and r.TakeIsMIDI(take)
  local _,name
  if take then _,name=r.GetSetMediaItemTakeInfo_String(take,"P_NAME","",false) end
  local v=get("D_VOL")
  local version,chunk=itemVersion(it)
  local controls
  local row={item_ref=itemRef(it),item_version=version,track_ref=ref(r.GetMediaItemTrack(it)),
    start_ms=start*1000,length_ms=len*1000,name=label(name or ""),muted=get("B_MUTE")~=0,
    gain_db=db(v),silent_gain=v==0,locked=get("C_LOCK")&1~=0,looped=get("B_LOOPSRC")~=0,
    kind=midi and "midi" or take and "audio" or "empty"}
  if midi then
    local ok,n,c=r.MIDI_CountEvts(take)
    requireThat(ok,"MIDI_UNAVAILABLE")
    controls=c
    row.note_count=n
    row.transpose_semitones=r.GetMediaItemTakeInfo_Value(take,"D_PITCH")
    local a=r.TimeMap2_timeToQN(proj,start)
    row.start_tick=math.floor(a*960+.5)
    row.length_ticks=math.floor((r.TimeMap2_timeToQN(proj,start+len)-a)*960+.5)
  elseif take then
    local function prop(k) return r.GetMediaItemTakeInfo_Value(take,k) end
    row.source_offset_ms=prop("D_STARTOFFS")*1000
    row.play_rate=prop("D_PLAYRATE")
    row.preserve_pitch=prop("B_PPITCH")~=0
    row.fade_in_ms,row.fade_out_ms=get("D_FADEINLEN")*1000,get("D_FADEOUTLEN")*1000
    row.fade_in_shape,row.fade_out_shape=get("C_FADEINSHAPE"),get("C_FADEOUTSHAPE")
    row.fade_in_curve,row.fade_out_curve=get("D_FADEINDIR"),get("D_FADEOUTDIR")
    row.auto_fade_in_ms=math.max(0,get("D_FADEINLEN_AUTO")*1000)
    row.auto_fade_out_ms=math.max(0,get("D_FADEOUTLEN_AUTO")*1000)
    row.stretch_markers=r.GetTakeNumStretchMarkers(take)
    local source=r.GetMediaItemTake_Source(take)
    if source then
      local duration,qn=r.GetMediaSourceLength(source)
      if not qn and duration>0 then row.source_length_ms=duration*1000 end
    end
  end
  return row,#chunk,controls
end
-- Channel mode (120..127), pitch bend and aftertouch are not CC lanes.
local function eachCC(take,info,visit)
  local startQN=r.TimeMap2_timeToQN(proj,info.start_ms/1000)
  local ok,_,n=r.MIDI_CountEvts(take)
  requireThat(ok and n<=100000,"MIDI_UNAVAILABLE")
  for j=0,n-1 do
    local found,_,mute,ppq,typ,ch,cc,value=r.MIDI_GetCC(take,j)
    requireThat(found,"MIDI_UNAVAILABLE")
    if typ==176 and cc<120 then
      local original=(r.MIDI_GetProjQNFromPPQPos(take,ppq)-startQN)*960
      visit({tick=math.floor(original+.5),channel=ch+1,controller=cc,value=value,muted=mute or nil},j,original)
    end
  end
end
local noteIO=(function()
-- Source coordinates are never inferred from rounded 960-tick display values.
local check=requireThat
local function rawEvents(take)
  local ok,raw=r.MIDI_GetAllEvts(take,"")
  check(ok and type(raw)=="string","MIDI_UNAVAILABLE")
  return raw
end
local function fnv(hash,data)
  for i=1,#data do hash=(hash~data:byte(i))*0x100000001b3 end
  return hash
end
local function digest(hash,data)
  return string.format("%016x",fnv(hash,data))
end
local function capture(take,info,bend)
  local ok,guid=r.GetSetMediaItemTakeInfo_String(take,"GUID","",false)
  check(ok and guid~="","MIDI_UNAVAILABLE")
  local raw=rawEvents(take)
  local qn=r.TimeMap2_timeToQN(proj,info.start_ms/1000)
  local finish=r.TimeMap2_timeToQN(proj,(info.start_ms+info.length_ms)/1000)
  local origin,limit=r.MIDI_GetPPQPosFromProjQN(take,qn),r.MIDI_GetPPQPosFromProjQN(take,finish)
  local bound=string.pack("dddd",qn,finish,origin,limit)
  local hash=fold(fold(fold(fold(5381,info.item_ref),info.item_version),guid),bound)
  if bend then hash=fold(hash,result.project_ref) end
  return raw,"m"..digest(hash,raw),guid,origin,limit
end
-- Keep confirmation and both receipts bounded. The comparison code covers
-- every requested target and value, including changes between the examples.
local function describe(info,data)
  local id=info.item_ref or info.track_ref
  local unit=info.item_ref and "PPQ" or "tick"
  local first,last,example,count=nil,nil,nil,0
  return function(at,render)
    if not at then
      if not first then return end
      local span=first==last and "" or string.format("%s %d–%d · ",unit,first,last)
      local code=digest(fold(5381,id),data)
      local function brief()
        local line=count==1 and example(true) or string.format("%s%d–%d %d项",unit,first,last,count)
        -- The shortest E1 note line occupied 82 JSON bytes. Keep 27 for
        -- event_summary and 9 for the space and comparison code here.
        if #line>46 then line=string.format("%s%d… %d项",unit,first,count) end
        if #line<=37 then line=id:sub(-8).." "..line end
        return line.." "..code:sub(-8),code:sub(-8)
      end
      local target=info.item_ref and "片段 …" or "轨道 …"
      return target..id:sub(-8).." · "..span..example(false).." · "..code,op=="batch" and brief or nil
    end
    first=math.min(at,first or at)
    last=math.max(at,last or at)
    example,count=example or render,count+1
  end
end
local function noteLabel(on,off,short)
  local status,p,v=on.msg:byte(1,3)
  if short then
    return string.format("C%d PPQ%d P%d V%d%s%s",(status&15)+1,on.at,p,v,
      on.flags&2~=0 and "M" or "",on.flags&1~=0 and "S" or "")
  end
  return string.format("通道 %d PPQ %d–%d 音高 %d 力度 %d%s%s",(status&15)+1,on.at,off.at,p,v,
    on.flags&2~=0 and " 静音" or "",on.flags&1~=0 and " 选中" or "")
end
-- This is only a READ preview. Its ordered changes retain the item and
-- operation, and the request contains the full destination for each ref.
local function briefMove(on,off,a,b)
  local from=noteLabel(on,off,true).."→"
  local changes={}
  local function delta(tag,x,y)
    if x~=y then changes[#changes+1]=tag..y end
  end
  delta("C",(on.msg:byte(1)&15)+1,(a.msg:byte(1)&15)+1)
  delta("PPQ",on.at,a.at)
  delta("D",off.at-on.at,b.at-a.at)
  delta("P",on.msg:byte(2),a.msg:byte(2))
  delta("V",on.msg:byte(3),a.msg:byte(3))
  delta("M",(on.flags>>1)&1,(a.flags>>1)&1)
  delta("S",on.flags&1,a.flags&1)
  local line=from..table.concat(changes," ")
  if #changes==0 or #line>46 then return from.."见请求" end
  return line
end
local function identity(at,ch,p)
  return (at*256+ch)*256+p
end
local function note(msg)
  local status,p,v=msg:byte(1,3)
  if status and status>=128 and status<160 then
    check(#msg==3 and p<128 and v<128,"UNSUPPORTED_MIDI_SOURCE")
    return (status&15)*128+p,status>=144 and v>0
  end
end
-- Retain endpoints only for requested rows. Ambiguity lasts until *this*
-- channel/pitch is closed. A chord on another channel cannot obscure a note.
local function locate(raw,wanted)
  local depth,pending={},{}
  local pos,at=1,0
  while pos<=#raw do
    local d,f,msg,nextPos=string.unpack("i4Bs4",raw,pos)
    at=at+d
    local lane,on=note(msg)
    if lane then
      local active,prior=depth[lane] or 0,pending[lane]
      if on then
        local target=wanted[identity(at,lane//128,lane%128)]
        if prior then prior.ambiguous=true end
        if target then
          if active~=0 or target.on then target.ambiguous=true end
          target.on={pos=pos,at=at,flags=f,msg=msg}
        end
        depth[lane],pending[lane]=active+1,target
      elseif active>0 then
        if prior then
          prior.off={pos=pos,at=at,flags=f,msg=msg}
          if at<=prior.on.at then prior.ambiguous=true end
        end
        depth[lane],pending[lane]=active-1,nil
      end
    end
    pos=nextPos
  end
end
local function references(take,info,rows)
  local raw,snapshot=capture(take,info)
  info.note_snapshot=snapshot
  local wanted={}
  for _,row in ipairs(rows) do
    local key=identity(row.start_ppq,row.channel-1,row.pitch)
    wanted[key]={}
  end
  locate(raw,wanted)
  for _,row in ipairs(rows) do
    local key=identity(row.start_ppq,row.channel-1,row.pitch)
    local hit=wanted[key]
    if hit.on and hit.off and not hit.ambiguous and row.start_ppq>=0 and row.start_ppq<=0xffffffff
      and row.end_ppq==hit.off.at and row.velocity==hit.on.msg:byte(3)
      and row.selected==(hit.on.flags&1~=0) and row.muted==(hit.on.flags&2~=0) then
      row.note_ref="n"..snapshot:sub(2).."_"..string.format("%012x",key)
    else row.ambiguous=true end
  end
end
-- Splice by physical byte position. Leave contiguous unmodified runs intact,
-- including equal-time neighbors and any following CCBZ. Only new/moved
-- endpoints are sorted. Releases precede onsets at a shared boundary.
local function compose(raw,patch,added,chunkSize)
  table.sort(added,function(a,b)
    if a.at~=b.at then return a.at<b.at end
    if a.before~=b.before then return a.before end
    return a.order<b.order
  end)
  local out,depth,edited={},{},{}
  local base,prior,nextAdd=1,0,1
  local function flush(to)
    if to>base then out[#out+1]=raw:sub(base,to-1) end
    base=to
  end
  local function emit(at,flags,msg,changed,write)
    local lane,on=note(msg)
    if lane then
      local n=depth[lane] or 0
      if on then
        check(not edited[lane] and (not changed or n==0),"NOTE_OVERLAP")
        depth[lane],edited[lane]=n+1,changed
      elseif n>0 then
        check((not edited[lane])==(not changed),"NOTE_OVERLAP")
        depth[lane],edited[lane]=n-1,nil
      end
    end
    if write then out[#out+1]=string.pack("i4Bs4",at-prior,flags,msg) end
    prior=at
  end
  local at,pos,placed=0,1
  while pos<=#raw do
    local delta,flags,msg,nextPos=string.unpack("i4Bs4",raw,pos)
    at=at+delta
    if #added>0 then check(delta>=0,"UNSUPPORTED_MIDI_SOURCE") end
    if chunkSize then
      -- Insert after existing controllers and their CCBZ, before the
      -- first note endpoint. Never normalize a contrary order for them.
      local status=msg:byte(1) or 0
      check(placed~=at or status<160 or status>=240,"UNSUPPORTED_MIDI_SOURCE")
      if nextPos>#raw then
        check(msg==string.char(176,123,0),"UNSUPPORTED_MIDI_SOURCE")
        check(added[#added].at<at,"INVALID_BEND")
      end
    end
    local add=added[nextAdd]
    while add and (add.at<at or add.at==at and (add.before or chunkSize and note(msg))) do
      flush(pos)
      if chunkSize then
        placed=add.at
        -- REAPER stores E <delta> eN ll hh and optional ENV 1 0 0,
        -- each followed by LF. Account for the split successor below.
        chunkSize=chunkSize+12+#tostring(add.at-prior)+(add.flags==16 and 10 or 0)
      end
      emit(add.at,add.flags,add.msg,true,true)
      nextAdd=nextAdd+1
      add=added[nextAdd]
    end
    local event=patch[pos]
    local rewrite=event~=nil or delta~=at-prior
    if chunkSize and rewrite then chunkSize=chunkSize+#tostring(at-prior)-#tostring(delta) end
    if rewrite then flush(pos);base=nextPos end
    if event~=false then
      emit(at,event and event.flags or flags,event and event.msg or msg,event~=nil,rewrite)
    end
    pos=nextPos
  end
  if chunkSize then check(chunkSize<=4*1024*1024,"ITEM_UNAVAILABLE") end
  check(nextAdd>#added,chunkSize and "INVALID_BEND" or "INVALID_NOTE")
  flush(pos)
  return table.concat(out)
end
local function exact(take,qn)
  local value=r.MIDI_GetPPQPosFromProjQN(take,qn)
  local at=math.floor(value+.5)
  check(math.abs(value-at)<1e-5,"MIDI_RESOLUTION")
  return at
end
local function edits(take,info,raw,data)
  local list,wanted={},{}
  for i=1,#data,36 do
    local function value(k,n) return tonumber(data:sub(i+k,i+k+n-1),16) end
    local key,tick,duration=value(0,12),value(12,8),value(20,8)
    local pitch,vel,ch,flags=value(28,2),value(30,2),value(32,2),value(34,2)
    local insert,remove=flags&16~=0,flags&32~=0
    check(flags<64 and flags&3&~(flags>>2)==0 and
      (tick<100000000 or tick==0xffffffff) and (duration>0 and duration<=100000000 or duration==0xffffffff)
      and (pitch<128 or pitch==255) and (vel>0 and vel<128 or vel==255)
      and (ch>=1 and ch<=16 or ch==255),"INVALID_NOTE")
    local e={flags=flags,remove=remove}
    if tick~=0xffffffff then e.tick=tick end
    if duration~=0xffffffff then e.duration=duration end
    if pitch~=255 then e.pitch=pitch end
    if vel~=255 then e.vel=vel end
    if ch~=255 then e.ch=ch-1 end
    if insert then
      check(not remove and key==0 and e.tick and e.duration and e.pitch and e.vel,"INVALID_NOTE")
    else
      local change=e.tick or e.duration or e.pitch or e.vel or e.ch or flags&15~=0
      check((remove and not change or not remove and change) and key&0xffff<0x1000 and key&255<128,"INVALID_NOTE")
      check(not wanted[key],"DUPLICATE_NOTE")
      wanted[key]=e
    end
    list[#list+1]=e
  end
  if next(wanted) then locate(raw,wanted) end
  for _,e in pairs(wanted) do
    check(e.on,"STALE_NOTE")
    check(e.off and not e.ambiguous,"AMBIGUOUS_NOTE")
  end
  local start=r.TimeMap2_timeToQN(proj,info.start_ms/1000)
  local finish=r.TimeMap2_timeToQN(proj,(info.start_ms+info.length_ms)/1000)
  local endPPQ=r.MIDI_GetPPQPosFromProjQN(take,finish)
  local patch,added,switched={},{},{}
  local counts={notes_inserted=0,notes_updated=0,notes_removed=0}
  local summary=describe(info,data)
  for _,e in ipairs(list) do
    local on,off=e.on,e.off
    if e.remove then
      patch[on.pos],patch[off.pos]=false,false
      counts.notes_removed=counts.notes_removed+1
      summary(on.at,function(short) return "移除 "..noteLabel(on,off,short) end)
    else
      local a=e.tick and exact(take,start+e.tick/960) or on.at
      local length=e.duration and exact(take,start+e.duration/960)-exact(take,start) or off.at-on.at
      local b=a+length
      -- An existing release may have rounded up at the visible edge.
      -- Accept that physical endpoint only when timing is left intact.
      local tolerance=not e.tick and not e.duration and .50001 or 1e-5
      check(a>=0 and b>a and b<=endPPQ+tolerance,"INVALID_NOTE")
      local ch=e.ch or on and on.msg:byte(1)&15 or 0
      local pitch=e.pitch or on.msg:byte(2)
      local velocity=e.vel or on.msg:byte(3)
      local changed=false
      local function endpoint(old,at,status,v,before)
        local flags=((old and old.flags or 0)&~((e.flags>>2)&3))|(e.flags&3)
        local msg=string.char(status|ch,pitch,v)
        local new={at=at,msg=msg,flags=flags,order=#added,before=before}
        if old and old.at==at then
          patch[old.pos]=new
          if msg:sub(1,2)~=old.msg:sub(1,2) then
            local key=identity(at,ch,pitch)
            switched[key]=switched[key] or {}
            switched[key][before]=old.pos
          end
          if msg~=old.msg or flags~=old.flags then changed=true end
        else
          if old then patch[old.pos]=false end
          added[#added+1]=new;changed=true
        end
        return new
      end
      local startEvent=endpoint(on,a,0x90,velocity,false)
      local endEvent=endpoint(off,b,off and off.msg:byte(1)&0xf0 or 0x80,off and off.msg:byte(3) or 0,true)
      if changed then
        summary(on and on.at or a,function(short)
          if short and on then return briefMove(on,off,startEvent,endEvent) end
          if on and on.at==a and off.at==b and on.msg:sub(1,2)==startEvent.msg:sub(1,2)
            and on.flags==startEvent.flags and off.flags==endEvent.flags then
            return noteLabel(on,off).." → 力度 "..velocity
          end
          local from=on and noteLabel(on,off,short).." → " or "插入 "
          return from..noteLabel(startEvent,endEvent,short)
        end)
      end
      if not on then counts.notes_inserted=counts.notes_inserted+1
      elseif changed then counts.notes_updated=counts.notes_updated+1 end
    end
  end
  -- Revoicing can turn a legal same-time On,Off pair on distinct lanes
  -- into a hand-off on one lane. Move only the changed endpoint if needed.
  if next(switched) then
    local at,pos=0,1
    while pos<=#raw do
      local d,_,msg,nextPos=string.unpack("i4Bs4",raw,pos)
      at=at+d
      if patch[pos]~=false then
        local lane,on=note(patch[pos] and patch[pos].msg or msg)
        local ends=lane and switched[identity(at,lane//128,lane%128)]
        local other=ends and ends[on]
        if other and patch[other] and (on and other>pos or not on and other<pos) then
          local move=patch[other]
          move.order=#added
          added[#added+1],patch[other]=move,false
        end
      end
      pos=nextPos
    end
  end
  local brief
  counts.event_summary,brief=summary()
  return compose(raw,patch,added),counts,brief
end
-- Build the expected CC image from independently enumerated source slots.
-- A deletion owns the immediately attached Bezier record, never its neighbor.
local function controllers(take,start,raw,changes)
  local slots,added,patch,remaining={},{},{},0
  for _,e in ipairs(changes) do
    local at=exact(take,start+e.tick/960)
    local status=0xb0+e.channel-1
    if e.existing then
      slots[identity(at,status,e.controller)]=e
      remaining=remaining+1
    else
      added[#added+1]={at=at,flags=0,msg=string.char(status,e.controller,e.value),order=#added,before=false}
    end
  end
  local at,pos=0,1
  while pos<=#raw and remaining>0 do
    local d,f,msg,nextPos=string.unpack("i4Bs4",raw,pos)
    at=at+d
    local status,cc,v=msg:byte(1,3)
    if status and status>=176 and status<192 and cc then
      local key=identity(at,status,cc)
      local change=slots[key]
      if change then
        check(#msg==3 and v==change.old,"AMBIGUOUS_CC")
        if change.remove then
          patch[pos]=false
          if nextPos<=#raw then
            local delta,_,meta=string.unpack("i4Bs4",raw,nextPos)
            if delta==0 and meta:sub(1,7)=="\xff\x0fCCBZ " then patch[nextPos]=false end
          end
        else
          patch[pos]={flags=f,msg=string.char(status,cc,change.value)}
        end
        slots[key],remaining=nil,remaining-1
      end
    end
    pos=nextPos
  end
  check(remaining==0,"AMBIGUOUS_CC")
  return compose(raw,patch,added)
end
-- On a new clip REAPER sorts CC relative to same-time note endpoints.
-- Prove each new CC, then remove only those rows from the observation.
-- Every pre-existing event and its original order must still be present.
local function insertedCC(take,qn,before,changes)
  local raw=rawEvents(take)
  local wanted,drop={},{}
  for _,e in ipairs(changes) do
    wanted[identity(exact(take,qn+e.tick/960),0xb0+e.channel-1,e.controller)]=e.value
  end
  local at,pos=0,1
  while pos<=#raw do
    local d,f,msg,nextPos=string.unpack("i4Bs4",raw,pos)
    at=at+d
    local status,cc,v=msg:byte(1,3)
    if status and status>=176 and status<192 and cc then
      local key=identity(at,status,cc)
      if wanted[key] then
        check(f==0 and #msg==3 and wanted[key]==v,"CC_READBACK_FAILED")
        if nextPos<=#raw then
          local delta,_,meta=string.unpack("i4Bs4",raw,nextPos)
          check(delta~=0 or meta:sub(1,7)~="\xff\x0fCCBZ ","CC_READBACK_FAILED")
        end
        wanted[key],drop[pos]=nil,false
      end
    end
    pos=nextPos
  end
  check(not next(wanted) and compose(raw,drop,{})==before,"CC_READBACK_FAILED")
  return raw
end
-- A stable identity uses the exact source time, flags, channel, both value
-- bytes and the presence and original float bytes of an adjacent CCBZ.
-- No page position, display tick or occurrence number participates.
local function bendKey(at,flags,channel,value,curve)
  return string.pack(">i8BBB",at,flags,channel,curve and 1 or 0)..(curve or "\0\0\0\0")..string.pack(">I2",value)
end
local function bendPoints(data,len)
  local width=len and 16 or 24
  check(#data>0 and #data%width==0,"INVALID_BEND")
  check(#data//width<=4096,"CC_BATCH_TOO_LARGE")
  local rows,keys={},{}
  for i=1,#data,width do
    local j=i+width-8
    local at=tonumber(data:sub(i,j-1),16)
    local ch=tonumber(data:sub(j,j+1),16)
    local shape=tonumber(data:sub(j+2,j+3),16)
    local value=tonumber(data:sub(j+4,j+7),16)
    check(at>=0 and at<=9007199254740991 and (not len or at<len) and ch>=1 and ch<=16
      and shape<=1 and value<16384,"INVALID_BEND")
    local flags=shape<<4
    local key=bendKey(at,flags,ch,value)
    check(not keys[key],"DUPLICATE_BEND")
    keys[key]=true
    rows[#rows+1]={at=at,order=#rows,flags=flags,msg=string.char(223+ch,value&127,value>>7),key=key}
  end
  return rows
end
local function describeBends(summary,rows,unit)
  for _,point in ipairs(rows) do
    local status,lo,hi=point.msg:byte(1,3)
    local ch,value,shape=status-223,lo+128*hi,point.flags==16 and "线性" or "保持"
    summary(point.at,function(short)
      if short then return string.format("C%d %s%d +弯音%d %s",ch,unit,point.at,value,shape) end
      return string.format("插入通道 %d %s %d 弯音 %d %s",ch,unit,point.at,value,shape)
    end)
  end
end
-- Whole replacements remove every old note endpoint, including channels
-- omitted from the request. Show both sets even for a legacy channel-1 write.
local function wholeNotes(info,spec,notes,raw,bends)
  local function channels(used)
    local list={}
    for ch=0,15 do if used[ch] then list[#list+1]=ch+1 end end
    return #list>0 and table.concat(list,",") or "无"
  end
  local used={}
  for _,n in ipairs(notes) do used[n.ch]=true end
  local text=channels(used)
  if raw then
    local prior,pos={},1
    while pos<=#raw do
      local _,_,msg,nextPos=string.unpack("i4Bs4",raw,pos)
      local lane=note(msg)
      if lane then prior[lane//128]=true end
      pos=nextPos
    end
    text=channels(prior).." → "..text
  end
  text="音符通道 "..text
  if bends then
    local summary=describe(info,spec)
    describeBends(summary,bends,"tick")
    local detail,shortBends=summary()
    local function brief()
      local line,code=shortBends()
      return text.." · "..line,code
    end
    return text.." · "..detail,shortBends and brief or nil
  end
  local code=digest(fold(5381,info.item_ref or info.track_ref),spec)
  local function brief() return text.." "..code:sub(-8),code:sub(-8) end
  return text.." · "..code,op=="batch" and brief or nil
end
local function eachBend(raw,visit,include)
  local pos,at,count=1,0,0
  while pos<=#raw do
    local d,flags,msg,nextPos=string.unpack("i4Bs4",raw,pos)
    at=at+d
    local status,lo,hi=msg:byte(1,3)
    if status and status>>4==14 then
      count=count+1
      check(count<=100000 and at>=-9007199254740991 and at<=9007199254740991,"MIDI_UNAVAILABLE")
      check(#msg==3 and lo<128 and hi<128,"UNSUPPORTED_MIDI_SOURCE")
      local channel,value,curve,tension=status-223,lo+128*hi
      if raw:byte(nextPos+9)==0xff then
        local delta,f,meta=string.unpack("i4Bs4",raw,nextPos)
        if delta==0 and meta:sub(1,7)=="\xff\x0fCCBZ " then
          check(f==0 and #meta==12 and meta:byte(8)==0,"UNSUPPORTED_MIDI_SOURCE")
          curve=meta:sub(9)
          tension=string.unpack("f",curve)
          check(math.abs(tension)<math.huge,"UNSUPPORTED_MIDI_SOURCE")
        end
      end
      -- A duplicate has the same exact PPQ and channel. Keep keys across
      -- the page boundary, never for unrelated lanes or times.
      local show
      if include then show=include(at,channel) end
      if not include or show~=nil then
        local key=bendKey(at,flags,channel,value,curve)
        visit(key,at,flags,channel,value,tension,nextPos-2,show)
      end
    end
    pos=nextPos
  end
  return count
end
local function bends(take,info,out,include,tick)
  local raw,snapshot=capture(take,info,true)
  info.bend_snapshot=snapshot
  local seen={}
  eachBend(raw,function(key,ppq,flags,ch,value,tension,_,show)
    local previous=seen[key]
    local row
    if show then
      row={ppq=ppq,tick=tick(ppq),channel=ch,value14=value,flags=flags,shape=flags>>4,
           selected=flags&1~=0,muted=flags&2~=0,tension=tension}
      if previous then row.ambiguous=true
      else
        row.bend_ref="b"..snapshot:sub(2).."_"..key:gsub(".",function(c) return string.format("%02x",c:byte()) end)
      end
      out[#out+1]=row
    end
    if type(previous)=="table" then previous.ambiguous,previous.bend_ref=true,nil end
    seen[key]=row or true
  end,include)
end
local function editBends(info,raw,data,insert,origin,limit,chunkSize,controls)
  local wanted,final={},{}
  for i=1,#data,38 do
    local key=data:sub(i,i+33):gsub("%x%x",function(h) return string.char(tonumber(h,16)) end)
    local value=tonumber(data:sub(i+34,i+37),16)
    check(value<16384,"INVALID_BEND")
    check(not wanted[key],"DUPLICATE_BEND")
    wanted[key]={value=value}
  end
  local out,base,changed={},1,0
  local summary=describe(info,insert and data..",pb,"..insert or data)
  local include
  if insert and data=="" then
    -- planEdit checked the wire length. Index only PPQs here so source
    -- validation still precedes checking the new points for conflicts.
    local positions={}
    for i=1,#insert,24 do positions[tonumber(insert:sub(i,i+15),16)]=true end
    include=function(at) return positions[at] end
  end
  local count=eachBend(raw,function(key,at,flags,ch,value,tension,pos)
    local edit=wanted[key]
    if edit then
      check(not edit.destination,"AMBIGUOUS_BEND")
      if edit.value~=value then
        local v=edit.value
        key=key:sub(1,15)..string.pack(">I2",v)
        -- Only the two data bytes can change. Do not sort or rebuild events.
        out[#out+1]=raw:sub(base,pos-1)
        out[#out+1]=string.char(v&127,v>>7)
        base,changed=pos+2,changed+1
        local curve=tension and string.format(" 张力 %.9g",tension) or ""
        summary(at,function(short)
          if short then return string.format("C%d PPQ%d 弯音%d→%d",ch,at,value,v) end
          return string.format("通道 %d PPQ %d 标志 0x%02x%s 弯音 %d → %d",ch,at,flags,curve,value,v)
        end)
      end
      edit.destination=key
    end
    final[key]=(final[key] or 0)+1
  end,include)
  -- Evaluate simultaneous swaps in the final stream, never an edit prefix.
  for _,edit in pairs(wanted) do
    check(edit.destination,"STALE_BEND")
    check(final[edit.destination]==1,"AMBIGUOUS_BEND")
  end
  if changed==0 and not insert then return raw end
  if changed>0 then
    out[#out+1]=raw:sub(base)
    raw=table.concat(out)
  end
  local added
  if insert then
    local points=bendPoints(insert)
    added=#points
    -- The bend scan and REAPER's broader CC enumeration have separate
    -- ceilings. Preserve existing CC readability even for an empty page.
    check(count+added<=100000 and controls and (controls>100000 or controls+added<=100000),"MIDI_UNAVAILABLE")
    for _,point in ipairs(points) do
      check(point.at>=origin-1e-5 and point.at<limit-1e-5,"INVALID_BEND")
      check(not final[point.key],"AMBIGUOUS_BEND")
    end
    describeBends(summary,points,"PPQ")
    raw=compose(raw,{},points,chunkSize)
  end
  local text,brief=summary()
  return raw,{bends_updated=changed,bends_inserted=added,event_summary=text},brief
end
return {capture=capture,read=rawEvents,fnv=fnv,references=references,edits=edits,controllers=controllers,
        bendPoints=bendPoints,wholeNotes=wholeNotes,exact=exact,
        insertedCC=insertedCC,bends=bends,editBends=editBends}

end)()
if op=="timeline" and a[4]=="midi_digest" then
  local tag="i"..string.format("%016x",fold(5381,revision))
  requireThat(#a>=8 and #a<=7+128,"BAD_QUERY")
  requireThat(a[5]=="-" or a[5]==tag,"STALE_CURSOR")
  local lo,hi=tonumber(a[6]),tonumber(a[7])
  requireThat((a[6]=="-" and a[7]=="-") or
    (lo and hi and lo%1==0 and hi%1==0 and lo<hi and lo>=-9007199254740991 and hi<=9007199254740991),
    "INVALID_PPQ_WINDOW")
  local budget=4*1024*1024
  local function guard()
    requireThat(budget>=0 and r.time_precise()-result.sampled_at_host_seconds<.3,"MIDI_PAGE_BUDGET")
  end
  local function inspect(id)
    guard()
    local it=findItem(id,guard)
    local take=r.GetActiveTake(it)
    requireThat(take,"NO_ACTIVE_TAKE")
    requireThat(r.TakeIsMIDI(take),"NOT_MIDI")
    local ok,guid=r.GetSetMediaItemTakeInfo_String(take,"GUID","",false)
    requireThat(ok and guid~="" and #guid<=38,"MIDI_UNAVAILABLE")
    local raw=noteIO.read(take)
    budget=budget-#raw
    requireThat(#raw<=4*1024*1024,"MIDI_SOURCE_TOO_LARGE")
    guard()
    -- Absolute positions keep changes before a window out of its digest.
    -- Note ends, CCBZ, text, padding and source terminators are separate records.
    local hash,at,pos=0xcbf29ce484222325,0,1
    local n,notes,cc,bends=0,0,0,0
    local scanned=0
    while pos<=#raw do
      local delta,flags,msg,nextPos=string.unpack("<i4Bs4",raw,pos)
      pos,at=nextPos,at+delta
      scanned=scanned+1
      if scanned%1024==0 then guard() end
      if not lo or (at>=lo and at<hi) then
        hash=noteIO.fnv(hash,string.pack("<i8Bs4",at,flags,msg))
        n=n+1
        if #msg==3 then
          local status,x,y=msg:byte(1,3)
          if status>>4==9 and y>0 then notes=notes+1
          elseif status>>4==11 and x<120 then cc=cc+1
          elseif status>>4==14 then bends=bends+1 end
        end
      end
    end
    guard()
    local function get(k) return r.GetMediaItemInfo_Value(it,k) end
    return {item_ref=id,take_guid=guid,take_count=r.CountTakes(it),
      start_ms=get("D_POSITION")*1000,length_ms=get("D_LENGTH")*1000,
      muted=get("B_MUTE")~=0,looped=get("B_LOOPSRC")~=0,
      records=n,note_ons=notes,cc=cc,bends=bends,digest=string.format("%016x",hash)}
  end
  local out,seen=array(),{}
  for i=8,#a do
    local id=a[i]
    requireThat(not seen[id],"BAD_TARGETS")
    seen[id]=true
    local ok,row=pcall(inspect,id)
    out[#out+1]=ok and row or {item_ref=id,reason=type(row)=="table" and row.error or "MIDI_UNAVAILABLE"}
  end
  requireThat(r.EnumProjects(-1,"")==proj and "r"..r.GetProjectStateChangeCount(proj)==revision,"SNAPSHOT_CHANGED")
  result.tracks=nil
  result.page_version,result.midi_digest=tag,out
  result.scope={source="active_take",start_ppq=lo,end_ppq=hi,algorithm="fnv1a64-ppq-v1"}
  return result
end
if op=="timeline" then
  local view,id,offset,limit,token=a[4],a[5],tonumber(a[6]),tonumber(a[7]),a[8]
  requireThat(offset and offset>=0 and offset%1==0 and limit and limit%1==0 and limit>=1 and limit<=128
    and token and not a[12],"BAD_QUERY")
  local hash=fold(fold(5381,view),id)
  local filtered=a[9]~=nil
  local lo,hi,channel
  if filtered then
    requireThat((view=="notes" or view=="note_refs" or view=="pitch_bend") and a[11],"BAD_QUERY")
    local function integer(value,max)
      if value=="-" then return nil end
      local x=tonumber(value)
      requireThat(x and x%1==0 and math.abs(x)<=max,"BAD_QUERY")
      return x
    end
    lo,hi,channel=integer(a[9],9007199254740991),integer(a[10],9007199254740991),integer(a[11],16)
    requireThat((not channel or channel>=1) and (lo and hi and lo<hi or not lo and not hi and channel),"BAD_QUERY")
    hash=fold(hash,table.concat(a," ",9,11))
  end
  local out,total=array(),0
  result.tracks=nil
  result[view]=out
  if view=="items" then
    local match=id=="-"
    local paged=token~="-" or (id=="-" and r.CountMediaItems(proj)>limit)
    for i=0,count-1 do
      local t=r.GetTrack(proj,i)
      if id=="-" or ref(t)==id then
        match=true
        local n=r.CountTrackMediaItems(t)
        -- Only membership, order and bounds affect the item cursor. Read
        -- chunks, take metadata and note counts only for the requested rows.
        local stamp=paged or n>limit
        if stamp and n>0 then hash=fold(hash,ref(t)) end
        for j=0,n-1 do
          local it=r.GetTrackMediaItem(t,j)
          if stamp then
            hash=fold(fold(hash,itemGuid(it)),string.pack("dd",
              r.GetMediaItemInfo_Value(it,"D_POSITION"),r.GetMediaItemInfo_Value(it,"D_LENGTH")))
          end
          if total+j>=offset and #out<limit then out[#out+1]=itemInfo(it) end
        end
        total=total+n
      end
    end
    requireThat(match,"STALE_TARGET")
  elseif view=="cc" then
    local it=findItem(id)
    result.item=itemInfo(it)
    requireThat(result.item.kind=="midi","NOT_MIDI")
    eachCC(r.GetActiveTake(it),result.item,function(event)
      if total>=offset and #out<limit then out[#out+1]=event end
      total=total+1
    end)
  elseif view=="notes" or view=="note_refs" or view=="pitch_bend" then
    local it=findItem(id)
    local info=itemInfo(it)
    requireThat(info.kind=="midi","NOT_MIDI")
    result.item=info
    local take=r.GetActiveTake(it)
    local function tick(p) return math.floor(r.MIDI_GetProjQNFromPPQPos(take,p)*960+.5)-info.start_tick end
    if filtered or view=="pitch_bend" then
      local qn=r.TimeMap2_timeToQN(proj,info.start_ms/1000)
      local origin=r.MIDI_GetPPQPosFromProjQN(take,qn)
      info.start_qn,info.ppq_origin,info.ppq_per_qn=qn,origin,r.MIDI_GetPPQPosFromProjQN(take,qn+1)-origin
    end
    local function include(ppq,ch)
      if channel and channel~=ch or lo and (ppq<lo or ppq>=hi) then return nil end
      total=total+1
      return total>offset and total<=offset+limit
    end
    if view=="pitch_bend" then
      noteIO.bends(take,info,out,include,tick)
      hash=fold(hash,info.bend_snapshot)
    else
      local expand=view=="note_refs"
      local last=filtered and info.note_count or math.min(info.note_count,offset+limit)
      for j=filtered and 0 or offset,last-1 do
        local ok,selected,mute,s,e,ch,p,v=r.MIDI_GetNote(take,j)
        requireThat(ok,"MIDI_UNAVAILABLE")
        if not filtered or include(s,ch+1) then
          local row={tick=tick(s),duration=tick(e)-tick(s),pitch=p,velocity=v,
                     channel=ch~=0 and ch+1 or nil,muted=mute or nil}
          if expand then
            row.channel,row.muted,row.selected=ch+1,mute,selected
            row.start_ppq,row.end_ppq=s,e
          end
          out[#out+1]=row
        end
      end
      if not filtered then total=info.note_count end
      if expand then
        result.notes,result.note_refs=out,nil
        noteIO.references(take,info,out)
        hash=fold(hash,info.note_snapshot)
      elseif filtered and (total>limit or token~="-") then
        hash=fold(hash,select(2,noteIO.capture(take,info)))
      end
    end
  elseif view=="tempo" and id=="-" then
    local version,points,initial=tempoIO.read()
    hash=fold(hash,version)
    result.tempo_version,result.initial=version,initial
    total=#points
    for j=offset+1,math.min(total,offset+limit) do out[#out+1]=points[j] end
  elseif view=="markers" and id=="-" then
    local _,m,n=r.CountProjectMarkers(proj)
    total=m+n
    for j=0,total-1 do
      local ok,region,s,e,name,index=r.EnumProjectMarkers3(proj,j)
      requireThat(ok~=0,"MARKER_UNAVAILABLE")
      if total>limit or token~="-" then
        hash=fold(fold(hash,string.pack("jBdd",index,region and 1 or 0,s,region and e or 0)),name)
      end
      if j>=offset and #out<limit then
        out[#out+1]={number=index,name=label(name),kind=region and "region" or "marker",
                     start_ms=s*1000,end_ms=region and e*1000 or nil}
      end
    end
  else requireThat(false,"BAD_QUERY") end
  if result.item and (total>limit or token~="-") then
    hash=fold(fold(hash,result.item.item_version),tempoIO.read())
  end
  local tag="i"..string.format("%016x",hash)
  requireThat(token==tag or (offset==0 and token=="-"),"STALE_CURSOR")
  requireThat(offset<=total,"BAD_OFFSET")
  requireThat("r"..r.GetProjectStateChangeCount(proj)==revision,"SNAPSHOT_CHANGED")
  result.total=total
  if offset+#out<total then result.next_offset=offset+#out;result.page_version=tag end
  return result
end

-- One representation for queries, approval evidence and post-write checks.
-- Base envelopes only. Automation items and modulated parameters stay intact.
local envIO=(function()
  local shapes={[0]="linear","square","slow_start_end","fast_start","fast_end","bezier"}
  local function chunk(env)
    local ok,s=r.GetEnvelopeStateChunk(env,"",false)
    requireThat(ok and #s<=4*1024*1024,"ENVELOPE_UNAVAILABLE")
    return s
  end
  local function fxParameter(t,n,param)
    local k=tonumber(param:match("^k(%d+)_"))
    requireThat(k and k<r.TrackFX_GetNumParams(t,n.idx),"STALE_PARAM")
    local p=parameter(t,n,k)
    requireThat(p.param_ref==param,"STALE_PARAM")
    local blocked=(p.blocked_reason and p.blocked_reason~="PARAM_CONTROLLED") or p.discrete
      or not reader.fxParamSafe(t,n,k,true)
    return k,p,blocked
  end
  local function resolve(spec)
    local lane,id,param,start,finish=spec:match("^(%a+),([%w_]+),([%w_%-]+),(%d+),(%d+)$")
    start,finish=tonumber(start),tonumber(finish)
    requireThat(start and start<finish and finish<=86400000,"BAD_WINDOW")
    local tr=lane=="fx" and id:match("^(t_%x+_%x+)_fx_%x+$") or id
    local t
    for i=0,count-1 do
      local candidate=r.GetTrack(proj,i)
      if ref(candidate)==tr then requireThat(not t,"AMBIGUOUS_TRACK");t=candidate end
    end
    requireThat(t,"STALE_TARGET")
    local row={lane=lane,track_ref=tr,start_ms=start,end_ms=finish}
    local x={row=row,t=t,key=id..":"..param..":"..lane}
    if lane=="fx" then
      local n=fxAvailable(t,resolveFx(t,id))
      local k,p,blocked=fxParameter(t,n,param)
      if blocked then row.blocked_reason="PARAM_CONTROLLED" end
      x.idx,x.k,x.node,x.approved=n.idx,k,n,n
      x.env=r.GetFXEnvelope(t,x.idx,k,false)
      row.fx_ref,row.param_ref,row.name,row.parameter=id,param,label(n.name),p.name
      row.unit="fx_raw"
      x.base,row.min,row.max=r.TrackFX_GetParam(t,n.idx,k)
      x.format=function(value)
        local ok,s=r.TrackFX_FormatParamValue(t,x.idx,k,value)
        if ok and s~="" and #s<=256 then return label(s) end
      end
    else
      requireThat((lane=="volume" or lane=="pan") and param=="-","BAD_LANE")
      local volume=lane=="volume"
      row.unit,row.min,row.max=volume and "db" or "pan",volume and -150 or -1,volume and 12 or 1
      x.env=r.GetTrackEnvelopeByChunkName(t,volume and "<VOLENV2" or "<PANENV2")
      requireThat(x.env,"ENVELOPE_UNAVAILABLE")
      x.base=number(t,volume and "D_VOL" or "D_PAN")
    end
    x.state=x.env and chunk(x.env) or ""
    row.active=x.state:find("\nACT 1",1,true)~=nil
    row.automation_items=x.env and r.CountAutomationItems(x.env) or 0
    if row.automation_items>0 then row.blocked_reason="AUTOMATION_ITEMS_PRESENT" end
    x.mode=x.env and r.GetEnvelopeScalingMode(x.env) or 0
    return x
  end
  -- Compare native samples, including selection. Neither the printed chunk
  -- nor a display tolerance establishes who owns a point during compensation.
  local function sample(t,v,s,b,sel)
    return string.pack("ddBdb",t,v,s,b,sel and 1 or 0)
  end
  local function get(e,i)
    local ok,t,v,s,b,sel=r.GetEnvelopePoint(e,i)
    requireThat(ok and shapes[s],"ENVELOPE_UNAVAILABLE")
    return sample(t,v,s,b,sel),t,v,s,b
  end
  local function points(x,offset,limit)
    local e,row=x.env,x.row
    local out,n,inside,outside=array(),0,{},{}
    local total=e and r.CountEnvelopePoints(e) or 0
    requireThat(total>=0 and total<=65536,"ENVELOPE_TOO_LARGE")
    local lo,hi=row.start_ms/1000,row.end_ms/1000
    local indices={}
    for i=0,total-1 do
      local raw,t,v,s,b=get(e,i)
      if t>=lo and t<hi then
        if n>=offset and n<offset+limit then
          local value=r.ScaleFromEnvelopeMode(x.mode,v)
          if row.unit=="db" then value=value<=0 and -150 or 20*math.log(value,10) end
          -- Prefer the short millisecond form only if it denotes this
          -- exact sample. Close neighbours must survive a read/write cycle.
          local ms=t*1000
          local short=tonumber(tostring(ms))
          if short/1000==t and short>=row.start_ms and short<row.end_ms then ms=short end
          out[#out+1]={time_ms=ms,value=value,shape=shapes[s],tension=b,
                       display=x.format and x.format(value)}
        end
        n=n+1
        inside[n],indices[n]=raw,i
      elseif op~="envelope" then
        outside[#outside+1]=raw
      end
    end
    if not x.inside then x.inside=inside end
    return out,n,table.concat(outside),indices,total,inside
  end
  local function shapeId(name)
    for i=0,#shapes do if shapes[i]==name then return i end end
  end
  local function linear(x,p)
    if x.row.unit=="db" then return p.value<=-150 and 0 or 10^(p.value/20) end
    return p.value
  end
  local function native(x,p)
    return p.time_ms/1000,r.ScaleToEnvelopeMode(x.mode,linear(x,p)),shapeId(p.shape),p.tension
  end
  local function same(x,old,after)
    if #old~=#after then return false end
    for i,p in ipairs(after) do
      local a=old[i]
      local t,v,s,b=native(x,p)
      if sample(t,v,s,b,false):sub(1,-2)~=x.inside[i]:sub(1,-2)
          and not (p.time_ms==a.time_ms and p.value==a.value and p.shape==a.shape and p.tension==a.tension) then
        return false
      end
    end
    return true
  end
  -- Review only. Authorization still binds the complete operations and
  -- exact dependencies. Include timing, value, tension and outgoing shape.
  local function curve(pts)
    if #pts==0 then return {point_count=0} end
    local code,lo,hi=0xcbf29ce484222325,math.huge,-math.huge
    for _,p in ipairs(pts) do
      local bytes=string.pack(">dddB",p.time_ms,p.value,p.tension,shapeId(p.shape))
      for i=1,#bytes do code=(code~bytes:byte(i))*1099511628211 end
      lo=math.min(lo,p.value);hi=math.max(hi,p.value)
    end
    return {point_count=#pts,first=pts[1],last=pts[#pts],min_value=lo,max_value=hi,
            curve_id=string.format("%016x",code)}
  end
  local function parse(x,unit,data,unpackValue,decode)
    local pts,row=array(),x.row
    x.byDisplay=unit=="display"
    if unit=="clear" then requireThat(data=="-","BAD_POINTS");return pts end
    requireThat(unit==row.unit or (unit=="display" and row.lane=="fx"),"BAD_ENVELOPE_UNIT")
    local last,previous=-1,-1
    requireThat(not data:find("__") and data:sub(1,1)~="_" and data:sub(-1)~="_","BAD_POINTS")
    for bits in data:gmatch("[^_]+") do
      local ms=unpackValue(bits:sub(1,16))
      local shape=tonumber(bits:sub(17,17))
      local b=unpackValue(bits:sub(18,33))
      local t=ms/1000
      requireThat(ms>=row.start_ms and ms<row.end_ms and ms>last and #pts<x.limit and shapes[shape]
        and t>=row.start_ms/1000 and t<row.end_ms/1000 and t>previous
        and math.abs(b)<=1 and (shape==5 or b==0),"INVALID_POINT")
      local raw=bits:sub(34)
      local v=unit=="display" and resolveNumeric(decode(raw),x.format,row.min,row.max) or unpackValue(raw)
      requireThat(v>=row.min and v<=row.max,"ENVELOPE_VALUE_RANGE")
      pts[#pts+1]={time_ms=ms,value=v,shape=shapes[shape],tension=b,display=x.format and x.format(v)}
      last,previous=ms,t
    end
    requireThat(#pts>0,"BAD_POINTS")
    return pts
  end
  -- An ordinary FX lane can have mod.active set with every source off.
  local function plainLane(t,n,k)
    local key="param."..k.."."
    return n.parent.idx==-1 and reader.fxGet(t,n.idx,key.."mod.active")=="1"
      and reader.fxGet(t,n.idx,key.."plink.active")=="0"
      and reader.fxGet(t,n.idx,key.."lfo.active")=="0"
      and reader.fxGet(t,n.idx,key.."acs.active")=="0"
  end
  -- A nested lane is exposed through each parent. Bind the mapping numbers
  -- as well as the shared handle, never a computed container address.
  local function mappedDial(t,n,k,env)
    local path={}
    while n.parent.idx~=-1 do
      local parent=n.parent
      k=tonumber(reader.fxGet(t,parent.idx,"container_map.get."..n.idx.."."..k))
      if not k or r.GetFXEnvelope(t,parent.idx,k,false)~=env then return end
      path[#path+1]=k
      n=parent
    end
    return table.concat(path,","),n,k
  end
  local function rebind(step,before)
    local x=step.x
    local t,row=x.t,x.row
    if not x.node then
      local volume=row.lane=="volume"
      local e=r.GetTrackEnvelopeByChunkName(t,volume and "<VOLENV2" or "<PANENV2")
      requireThat(e==x.env and r.CountAutomationItems(e)==0 and r.GetEnvelopeScalingMode(e)==x.mode,"PLAN_CHANGED")
      if before then
        requireThat(number(t,volume and "D_VOL" or "D_PAN")==x.base and chunk(e)==x.state,"PLAN_CHANGED")
      end
      return true
    end
    -- Only address resolution depends on an append on this track. Identity
    -- and write ownership must still be checked after edits on other tracks.
    local n=currentFx(step.dst,x.approved)
    local k,p,blocked=fxParameter(t,n,row.param_ref)
    requireThat(p.name==row.parameter,"STALE_PARAM")
    local base,lo,hi=r.TrackFX_GetParam(t,n.idx,k)
    requireThat(lo==row.min and hi==row.max,"PLAN_CHANGED")
    local e=r.GetFXEnvelope(t,n.idx,k,false)
    -- After clearing the last point REAPER can hide a still-live lane from
    -- GetFXEnvelope. Only accept the original, empty handle on the same dial.
    local clearAll=#step.after==0 and #x.indices==x.total
    local hidden=not before and not e and x.observed and clearAll
    if hidden then
      requireThat(r.ValidatePtr2(proj,x.env,"TrackEnvelope*"),"PLAN_CHANGED")
      local track,fx,param=r.Envelope_GetParentTrack(x.env)
      requireThat(track==t and fx==n.idx and param==k and r.CountEnvelopePoints(x.env)==0,"PLAN_CHANGED")
      e=x.env
    end
    requireThat(e==x.env and (not e or (r.CountAutomationItems(e)==0 and
      r.GetEnvelopeScalingMode(e)==x.mode)),"PLAN_CHANGED")
    -- Never waive the pre-write guard. A new nested lane maps its parent,
    -- and a hidden lane can keep its original modulation flag.
    if x.maps then requireThat(mappedDial(t,n,k,e)==x.maps,"PLAN_CHANGED") end
    if blocked then
      requireThat(not before and not p.discrete and p.blocked_reason=="PARAM_CONTROLLED"
        and (x.maps or (hidden and x.plain and plainLane(t,n,k))),"PARAM_CONTROLLED")
    end
    if before then
      requireThat((row.active or base==x.base) and (not e or chunk(e)==x.state),"PLAN_CHANGED")
      if clearAll then x.plain=plainLane(t,n,k) end
    end
    x.node,x.idx=n,n.idx
    return true
  end
  local function matches(x,expected)
    local _,n,outside,_,_,inside=points(x,0,0)
    return n==#expected and outside==x.outside and table.concat(inside)==table.concat(expected)
  end
  local function guard(step)
    rebind(step,true)
    requireThat(matches(step.x,step.x.inside),"PLAN_CHANGED")
  end
  local function verify(step)
    local x=step.x
    local actual,n,outside,_,_,inside=points(x,0,x.limit)
    local state=chunk(x.env)
    requireThat(not x.observed or state==x.observed,"ENVELOPE_READBACK_FAILED")
    local active=state:find("\nACT 1",1,true)~=nil
    requireThat(n==#step.after and outside==x.outside and (#step.after==0 or active)
      and table.concat(inside)==table.concat(x.current),"ENVELOPE_READBACK_FAILED")
    for i,p in ipairs(step.after) do
      local q=actual[i]
      requireThat(math.abs(q.time_ms-p.time_ms)<1e-5 and math.abs(q.value-p.value)<1e-5
        and p.shape==q.shape and math.abs(p.tension-q.tension)<1e-5
        and (not x.byDisplay or p.display==q.display),"POINT_READBACK_FAILED")
    end
    -- A later operation can invalidate the first readback on any lane.
    if not x.observed then
      x.observed=state
      if x.blank and x.node.parent.idx~=-1 then x.maps=mappedDial(x.t,x.node,x.k,x.env) end
    end
    local row={op=step.action,target=x.row,active=active}
    if x.dense and #actual>256 then row.curve=curve(actual) else row.points=actual end
    return row
  end
  local function write(step)
    local x=step.x
    x.current={table.unpack(x.inside)}
    if not x.env then
      x.env=r.GetFXEnvelope(x.t,x.idx,x.k,true)
      requireThat(x.env,"ENVELOPE_CREATE_FAILED")
      x.mode=r.GetEnvelopeScalingMode(x.env)
      x.blank=chunk(x.env):gsub("\nPT [^\n]*",""):gsub("\nARM 1","\nARM 0")
    end
    local e=x.env
    if #step.after>0 and (x.blank or not x.row.active) then
      local s=(x.blank or x.state):gsub("\nACT 0","\nACT 1"):gsub("\nVIS 0","\nVIS 1")
      requireThat(r.SetEnvelopeStateChunk(e,s,false),"ENVELOPE_ACTIVATION_FAILED")
    end
    if x.same then return verify(step) end
    -- Recheck the next deletion against its original index AND full sample.
    -- One read per deletion also catches an intervening edit after success.
    local count=x.total
    for i=#x.indices,1,-1 do
      local index=x.indices[i]
      requireThat(r.CountEnvelopePoints(e)==count and get(e,index)==x.current[i],"PLAN_CHANGED")
      requireThat(r.DeleteEnvelopePointEx(e,-1,index),"POINT_DELETE_FAILED")
      count,x.current[i]=count-1,nil
    end
    requireThat(r.CountEnvelopePoints(e)==count,"ENVELOPE_READBACK_FAILED")
    for i,pt in ipairs(step.after) do
      local t,v,s,b=native(x,pt)
      requireThat(r.InsertEnvelopePoint(e,t,v,s,b,false,true),"POINT_INSERT_FAILED")
      x.current[i]=sample(t,v,s,b,false)
    end
    r.Envelope_SortPoints(e)
    if #step.after>0 and not chunk(e):find("\nACT 1",1,true) then
      -- An empty dormant lane ignores ACT until its first points exist.
      -- The host's printed PT rows round times, values and tension. While
      -- activating this new lane, retain the exact times and tensions.
      requireThat(x.total==0 and matches(x,x.current),"ENVELOPE_READBACK_FAILED")
      local enabled=chunk(e):gsub("\nACT 0","\nACT 1")
      local i=0
      enabled=enabled:gsub("\nPT %S+ (%S+) [^\n]*",function(saved)
        i=i+1
        local p=step.after[i]
        requireThat(p,"ENVELOPE_READBACK_FAILED")
        local t,_,s,b=native(x,p)
        local raw=linear(x,p)
        -- Keep the ordinary dB/display conversion stable over native undo
        -- when its stored value still gives the requested reading. Predict
        -- the exact sample *before* the setter, never adopt a later edit.
        if not x.dense and (x.byDisplay or x.row.unit=="db") then
          local printed=tonumber(saved)
          if printed and ((x.byDisplay and x.format(printed)==p.display)
              or (x.row.unit=="db" and printed>0 and math.abs(20*math.log(printed,10)-p.value)<1e-5)) then
            raw=printed
            x.current[i]=sample(t,r.ScaleToEnvelopeMode(x.mode,raw),s,b,false)
          end
        end
        return string.format("\nPT %.17g %.17g %d 1 0 0 %.17g",t,raw,s,b)
      end)
      requireThat(i==#step.after and r.SetEnvelopeStateChunk(e,enabled,false),"ENVELOPE_ACTIVATION_FAILED")
    end
    return verify(step)
  end
  local function restore(x)
    if not x.env then return true end
    -- Both restore paths replace the whole lane, including out-of-window points.
    if not x.current or not matches(x,x.current) then return false end
    local state=chunk(x.env)
    if x.observed then
      if state~=x.observed then return false end
    else
      -- A failed call with a visible effect is ambiguous, even when the
      -- effect is identical to the request. Only known successes are owned.
      if state==x.state and table.concat(x.current)==table.concat(x.inside) then return true end
      if x.node or state:gsub("\nPT [^\n]*","")~=x.state:gsub("\nPT [^\n]*","") then return false end
    end
    if x.blank then
      local t,n,k=x.t,x.node,x.k
      if x.maps then
        -- Only the newly exposed, unmodulated outer dial carries the latch.
        -- Its value may already follow this batch's lane at the edit cursor.
        local path,owner,param=mappedDial(t,n,k,x.env)
        if path~=x.maps or not plainLane(t,owner,param) then return false end
        n,k=owner,param
        local v,lo,hi=r.TrackFX_GetParam(t,n.idx,k)
        if lo~=x.row.min or hi~=x.row.max or v~=r.TrackFX_GetParam(t,x.idx,x.k) then return false end
        if v~=x.base then
          local ok,value=r.Envelope_Evaluate(x.env,r.GetCursorPositionEx(proj),0,1)
          if not ok or ok==0 or v~=r.ScaleFromEnvelopeMode(x.mode,value) then return false end
        end
      end
      local empty=x.blank:gsub("\nACT 1","\nACT 0"):gsub("\nVIS 1","\nVIS 0")
      if not r.SetEnvelopeStateChunk(x.env,empty,false) or r.GetFXEnvelope(x.t,x.idx,x.k,false) then return false end
      if x.maps and (mappedDial(t,x.node,x.k,nil)~=x.maps or not plainLane(t,n,k)) then return false end
      -- Creating the first envelope on a free dial can leave mod.active
      -- latched even after removing every point and the envelope itself.
      local key="param."..k..".mod.active"
      if reader.fxGet(t,n.idx,key)=="1" then
        r.TrackFX_SetNamedConfigParm(t,n.idx,key,"0")
      end
      if not reader.fxParamSafe(t,n,k) then return false end
      if r.TrackFX_GetParam(t,n.idx,k)~=x.base then
        r.TrackFX_SetParam(t,n.idx,k,x.base)
        if x.maps then r.TrackFX_EndParamEdit(t,n.idx,k) end
      end
      -- The mapping itself remains even when the original value is restored.
      return not x.maps and r.TrackFX_GetParam(t,n.idx,k)==x.base
    end
    return r.SetEnvelopeStateChunk(x.env,x.state,false) and chunk(x.env)==x.state and matches(x,x.inside)
  end
  local function active(env) return chunk(env):find("\nACT 1",1,true)~=nil end
  return {resolve=resolve,points=points,parse=parse,write=write,restore=restore,active=active,
          rebind=rebind,verify=verify,guard=guard,same=same,curve=curve}
end)()
if op=="envelope" then
  local offset,limit,version=tonumber(a[5]),tonumber(a[6]),a[7]
  requireThat(a[4] and offset and offset>=0 and offset%1==0 and limit and limit%1==0 and
    limit>=1 and limit<=256 and version and not a[8],"BAD_QUERY")
  local x=envIO.resolve(a[4])
  result.points,result.total=envIO.points(x,offset,limit)
  local token="i"..string.format("%016x",fold(fold(fold(5381,a[4]),x.state),table.concat(x.inside)))
  requireThat(version==token or (offset==0 and version=="-"),"STALE_CURSOR")
  result.tracks,result.target=nil,x.row
  if offset+#result.points<result.total then result.next_offset=offset+#result.points;result.page_version=token end
  return result
end

    if op=="preview" or op=="batch" or op=="prepare" or op=="verify" or op=="commit"
      or op=="begin" or op=="trial" or op=="choose" then
      -- Keep planner and transaction locals separate from the assembled read queries.
      return (function()
-- Inserted in the fixed host Action. Only the native confirmation handler
-- can supply the commit phase. Rebuild this plan from live facts each time.
local proposing=op=="trial" or op=="choose"
local checking=op=="verify" or op=="commit" or op=="begin" or proposing
local expected=checking and a[4]
local first=checking and 5 or 4
if op=="preview" then
  requireThat(a[4] and a[5] and a[6] and a[7] and not a[8],"BAD_QUERY")
  a[4]="s,"..a[4]..","..a[5]..","..a[6]..","..a[7]
  a[5],a[6],a[7]=nil,nil,nil
end
local values,scope,native={},nil,nil
if proposing then
  local packed=a[first] or ""
  for v in packed:gmatch("[^,]+") do values[#values+1]=v end
  requireThat(table.concat(values,",")==packed,"BAD_VALUES")
  first=first+1
end
if a[first] and a[first]:sub(1,2)=="q," then
  local rounds,seconds,write,start,length=a[first]:match("^q,(%d+),(%d+),([01]),(%d+),(%d+)$")
  rounds,seconds=tonumber(rounds),tonumber(seconds)
  requireThat(rounds and rounds>=0 and rounds<=20 and seconds>=5 and seconds<=600 and
    (op~="choose" or write=="1") and op~="commit","BAD_SCOPE")
  scope={max_rounds=rounds,duration_seconds=seconds,ranges=array(),
         delivery=write=="1" and "apply_selected" or "compare_only"}
  if length~="0" then
    scope.render=window(start,length)
    if a[first+1] and a[first+1]:sub(1,2)=="r," then
      first=first+1
      local pos,id,share=a[first]:match("^r,([%a_]+),([%w_%-]+),([01])$")
      if not pos then
        local lead
        pos,id,lead,share=a[first]:match("^r,([%a_]+),([%w_%-]+),(%d+),([01])$")
        if pos then
          lead=tonumber(lead)
          requireThat(lead>0 and lead<=4000 and lead<=scope.render.start_ms,"BAD_WINDOW")
          scope.render.pre_roll_ms=lead
        end
      end
      requireThat((pos=="master" and id=="-") or
        ((pos=="post_fx" or pos=="post_fader") and id~="-"),"BAD_RENDER_TARGET")
      native=scope.render
      native.position=pos
      native.track_ref=id~="-" and id or nil
      native.recipient=share=="1" and "mcp_client" or "local"
      pcm=nil
    end
    result.window=scope.render
  end
  result.scope=scope
  first=first+1
end
requireThat(scope or not (proposing or op=="begin"),"BAD_SCOPE")
local listenOnly=native and scope.max_rounds==0 and scope.delivery=="compare_only" and #a==first-1
requireThat(listenOnly or ((not scope or scope.max_rounds>0) and #a>=first and #a-first<80),"BAD_BATCH_SIZE")
if #a-first>=32 then
  for i=first,#a do requireThat(a[i]:sub(1,2)=="n,","BAD_BATCH_SIZE") end
end
-- Envelope steps may precede the event steps in the same request.
local eventBatch,envelopeBatch=false,false
local satisfiedEnvelopes={}
for i=first,#a do
  if a[i]:match("^[aA],") then envelopeBatch=true end
  local event=a[i]:match("^e,[%w_]+,%x+,(%a+),")
  if event=="notes" or event=="bend" or a[i]:match("^[ME],") then eventBatch=true end
end
local objects,byTrack,known={},{},{}
local graph={edges={},virtual={},main={}}
local writer=(function()
-- Small, synchronous primitives shared by the deck and reviewed batches.
-- The caller owns preflight, undo scope, journaling and failure recovery.
local r=reaper

-- The deck and a live batch run in separate Lua states on the main thread.
-- Either can close the gesture once, without holding an undo block over defer.
-- This session-only marker never goes into the project or an offline copy.
local function stripKey(proj) return "stripUndo:"..tostring(proj) end
local function stripPending(proj,mark)
  return not mark or r.GetExtState("MarinePocketStage",stripKey(proj))==mark
end

-- A send has no public GUID of its own. Even with no visible automation,
-- REAPER exposes its volume and pan envelopes read-only. Pointers alone
-- can be reused after a deletion, including at the original send index.
local envKeys={D_VOL="P_ENV:<VOLENV",D_PAN="P_ENV:<PANENV"}
local function sendEnvelope(proj,t,cat,i,field)
  if not r.GetSetEnvelopeInfo_String or not r.ValidatePtr2 then return end
  local env=r.GetTrackSendInfo_Value(t,cat,i,envKeys[field])
  if not env or env==0 or not r.ValidatePtr2(proj,env,"TrackEnvelope*") then return end
  local ok,id=r.GetSetEnvelopeInfo_String(env,"GUID","",false)
  if ok and type(id)=="string" and #id==38 and id:find("[1-9A-Fa-f]")
    and id:match("^{%x%x%x%x%x%x%x%x%-%x%x%x%x%-%x%x%x%x%-%x%x%x%x%-%x+}$") then return id,env end
end
local function sendState(proj,tr,i,field)
  local get=r.GetTrackSendInfo_Value
  if not envKeys[field] or not get or not r.GetTrackNumSends or not r.GetSetEnvelopeInfo_String or not r.GetTrackGUID
    or not r.ValidatePtr2 or not tr or not r.ValidatePtr2(proj,tr,"MediaTrack*") then return end
  local n=r.GetTrackNumSends(tr,0)
  if i<0 or i>=n then return end
  local dst=get(tr,0,i,"P_DESTTRACK")
  if not dst or not r.ValidatePtr2(proj,dst,"MediaTrack*") then return end
  local a,b=r.GetTrackGUID(tr),r.GetTrackGUID(dst)
  if not a or not b or a=="" or b=="" then return end
  local id,env=sendEnvelope(proj,tr,0,i,field)
  if not id then return end
  local from,to=get(tr,0,i,"I_SRCCHAN"),get(tr,0,i,"I_DSTCHAN")
  local midi,mode=get(tr,0,i,"I_MIDIFLAGS"),get(tr,0,i,"I_SENDMODE")
  if not from or not to or not midi or not mode then return end
  -- Only indistinguishable mappings need a second envelope lookup.
  if n>1 and r.GetTrackNumSends(dst,-1)>1 then
    for j=0,n-1 do
      if j~=i and get(tr,0,j,"P_DESTTRACK")==dst and get(tr,0,j,"I_SRCCHAN")==from
        and get(tr,0,j,"I_DSTCHAN")==to and get(tr,0,j,"I_SENDMODE")==mode and get(tr,0,j,"I_MIDIFLAGS")==midi then
        local peer=sendEnvelope(proj,tr,0,j,field)
        if not peer or peer==id then return end
      end
    end
  end
  local value=get(tr,0,i,field)
  if type(value)~="number" or not (math.abs(value)<math.huge) then return end
  return table.concat({tostring(tr),a,tostring(dst),b,n,from,to,midi,mode,
    get(tr,0,i,"I_SLOT_HINT") or "-",tostring(env),id},"/"),value
end

-- The live Action may start while the mouse is still down. Keep just the
-- last verified state in memory, separate from a pending main-strip wheel.
local function sendKey(proj) return "sendUndo:"..tostring(proj) end
-- Selecting another track advances the project counter without taking a
-- snapshot. Check the undo history alongside the send identity and value.
local function undoHistory(proj)
  if r.Undo_GetCurEntry and r.Undo_GetNumEntries and r.Undo_GetEntryTime and r.Undo_IsEntryAltTree then
    local pos,n=r.Undo_GetCurEntry(proj),r.Undo_GetNumEntries(proj)
    if pos and n and pos>=0 and pos<n then
      local time,branches=r.Undo_GetEntryTime(proj,pos),r.Undo_IsEntryAltTree(proj,pos)
      if time and time>0 and branches and branches>=0 then
        return string.format("u%d/%d/%.17g/%d",pos,n,time,branches)
      end
    end
  end
  return r.GetProjectStateChangeCount(proj)
end
local function sendMark(proj,tr,i,field,id,value)
  return string.format("%d:%d:%s:%s:%s:%.17g",r.GetMediaTrackInfo_Value(tr,"IP_TRACKNUMBER")-1,
    i,field,undoHistory(proj),id,value)
end
local function stageSendUndo(g)
  if g.value~=g.original then
    g.mark=sendMark(g.proj,g.tr,g.idx,g.key,g.id,g.value)
    r.SetExtState("MarinePocketStage",sendKey(g.proj),g.mark,false)
  elseif g.mark then
    r.DeleteExtState("MarinePocketStage",sendKey(g.proj),false)
    g.mark=nil
  end
end
local function sendPending(g)
  return not g.mark or r.GetExtState("MarinePocketStage",sendKey(g.proj))==g.mark
end
local function undoProject(proj,expected)
  if r.EnumProjects(-1,"")==proj then return true end
  -- Only finish our own gesture on another open tab. Never activate it.
  if not expected or not r.ValidatePtr2 or not r.ValidatePtr2(0,proj,"ReaProject*") then return false end
  local index,previous=0,nil
  while true do
    local tab=r.EnumProjects(index,"")
    if not tab or tab==previous then return false end
    if tab==proj then return true end
    index,previous=index+1,tab
  end
end
local function finishSendUndo(proj,expected)
  local key=sendKey(proj)
  local pending=r.GetExtState("MarinePocketStage",key)
  if not pending or pending=="" or expected and pending~=expected then return end
  r.DeleteExtState("MarinePocketStage",key,false)
  if not undoProject(proj,expected) then return end
  local t,i,field=pending:match("^(%d+):(%d+):(D_%u+):")
  if not t or not envKeys[field] or tonumber(t)>=r.CountTracks(proj) then return end
  local tr=r.GetTrack(proj,tonumber(t))
  i=tonumber(i)
  local id,value=sendState(proj,tr,i,field)
  if id and pending==sendMark(proj,tr,i,field,id,value) then
    r.Undo_OnStateChangeEx2(proj,field=="D_VOL" and "MARINE - Send volume" or "MARINE - Send pan",1,-1)
  end
end
-- The live action cannot see the deck's Lua gesture. Reconstruct the
-- complete marker on its side before recording an undo entry.
local function stripMark(num,field,tr,id,value,history)
  return string.format("%d:%s:%s:%s:%s:%.17g",num,field,history,tostring(tr),id,value)
end
local function stageStripUndo(g,changed)
  local key=stripKey(g.proj)
  if changed then
    g.mark=stripMark(g.num,g.key,g.tr,g.id,g.value,g.history)
    r.SetExtState("MarinePocketStage",key,g.mark,false)
  elseif g.mark and stripPending(g.proj,g.mark) then
    r.DeleteExtState("MarinePocketStage",key,false)
    g.mark=nil
  end
end
local function finishStripUndo(proj,expected)
  if not expected then finishSendUndo(proj) end
  local key=stripKey(proj)
  local pending=r.GetExtState("MarinePocketStage",key)
  if not pending or pending=="" or expected and pending~=expected then return end
  r.DeleteExtState("MarinePocketStage",key,false)
  if not undoProject(proj,expected) then return end
  local n,field=pending:match("^(%-?%d+):(D_%u+):")
  local label=field=="D_VOL" and "Track volume" or field=="D_PAN" and "Track pan"
  if not label then return end
  n=tonumber(n)
  local tr
  if n==-1 and r.GetMasterTrack then tr=r.GetMasterTrack(proj)
  elseif n>0 and n<=r.CountTracks(proj) then tr=r.GetTrack(proj,n-1) end
  if not tr or not r.ValidatePtr2(proj,tr,"MediaTrack*") then return end
  local id,value=r.GetTrackGUID(tr),r.GetMediaTrackInfo_Value(tr,field)
  if not id or id=="" or type(value)~="number" then return end
  if pending==stripMark(n,field,tr,id,value,undoHistory(proj)) then
    r.Undo_OnStateChangeEx2(proj,"MARINE - "..label,1,-1)
  end
end

local function append(proj)
  local n=r.CountTracks(proj)
  if r.InsertTrackInProject and (proj~=0 or not r.InsertTrackAtIndex) then r.InsertTrackInProject(proj,n,0)
  else r.InsertTrackAtIndex(n,false) end
  if r.CountTracks(proj)==n+1 then return r.GetTrack(proj,n) end
end

local function rename(t,name)
  if not r.GetSetMediaTrackInfo_String(t,"P_NAME",name,true) then return false end
  local ok,actual=r.GetSetMediaTrackInfo_String(t,"P_NAME","",false)
  return ok and actual==name
end

local function channels(t,n)
  return r.SetMediaTrackInfo_Value(t,"I_NCHAN",n) and r.GetMediaTrackInfo_Value(t,"I_NCHAN")==n
end

-- Send indices can move, even among sends to the same track. Keep the
-- original peer routes and the verified writes to our own send separately.
local fields={"I_SRCCHAN","I_DSTCHAN","I_SENDMODE","I_MIDIFLAGS","D_VOL","B_MUTE",
              "D_PAN","D_PANLAW","B_PHASE","B_MONO","I_AUTOMODE"}
local function sendValues(t,cat,i)
  local values={}
  for _,key in ipairs(fields) do
    local v=r.GetTrackSendInfo_Value(t,cat,i,key)
    if type(v)~="number" or not (math.abs(v)<math.huge) then return end
    values[key]=v
  end
  return values
end
local function signature(values)
  local parts={}
  for j,key in ipairs(fields) do
    parts[j]=string.pack("d",values[key])
  end
  return table.concat(parts)
end
-- The two indices are independent. Match the actual instance, then require
-- the receive to agree on all fields, even for dormant envelopes.
local function readSend(proj,src,dst,i)
  local get=r.GetTrackSendInfo_Value
  if get(src,0,i,"P_DESTTRACK")~=dst or get(src,0,i,"P_SRCTRACK")~=src then return end
  local vol,v=sendEnvelope(proj,src,0,i,"D_VOL")
  local pan,p=sendEnvelope(proj,src,0,i,"D_PAN")
  local values=sendValues(src,0,i)
  if not vol or not pan or vol==pan or not values then return end
  local found=false
  for j=0,r.GetTrackNumSends(dst,-1)-1 do
    if get(dst,-1,j,"P_SRCTRACK")==src then
      local other=sendEnvelope(proj,dst,-1,j,"D_VOL")
      local side=sendEnvelope(proj,dst,-1,j,"D_PAN")
      if other==vol or side==pan then
        if found or other~=vol or side~=pan or get(dst,-1,j,"P_DESTTRACK")~=dst then return end
        local receive=sendValues(dst,-1,j)
        if not receive or signature(receive)~=signature(values) then return end
        found=true
      end
    end
  end
  if not found then return end
  values.id,values.volume,values.pan=vol..pan,v,p
  return values
end
local function dormant(env)
  if r.CountEnvelopePoints(env)~=0 or r.CountAutomationItems(env)~=0 then return false end
  local ok,s=r.GetEnvelopeStateChunk(env,"",false)
  if not ok then return false end
  local arm=s:match("[\r\n]%s*ARM%s+(%S+)")
  return s:match("[\r\n]%s*ACT%s+(%S+)")=="0" and (not arm or arm=="0")
end
local function sendWritable(values,both)
  local override=r.GetGlobalAutomationOverride()
  local mode=override>=0 and override or values.I_AUTOMODE
  return mode~=2 and mode~=3 and mode~=4 and dormant(values.volume) and (not both or dormant(values.pan))
end
local function peerRoutes(src,dst,skip,proj)
  local routes={}
  for i=0,r.GetTrackNumSends(src,0)-1 do
    if i~=skip and r.GetTrackSendInfo_Value(src,0,i,"P_DESTTRACK")==dst then
      local values=sendValues(src,0,i)
      local id=not proj and "" or sendEnvelope(proj,src,0,i,"D_VOL")
      if not values or not id then return end
      routes[#routes+1]=id..signature(values)
    end
  end
  table.sort(routes)
  return table.concat(routes)
end
local function addSend(src,dst,proj,verify)
  -- Older panel hosts may only expose the route fields. A reviewed batch
  -- always supplies its project and requires native envelope identity.
  proj=proj or (r.GetSetEnvelopeInfo_String and r.EnumProjects(-1,""))
  local guard={count=r.GetTrackNumSends(src,0),before=peerRoutes(src,dst,nil,proj),
               dst=dst,proj=proj,verify=verify}
  if not guard.before then return end
  local idx=r.CreateTrackSend(src,dst)
  if type(idx)=="number" and math.tointeger(idx) and idx>=0 and idx<=guard.count
    and r.GetTrackNumSends(src,0)==guard.count+1
    and r.GetTrackSendInfo_Value(src,0,idx,"P_DESTTRACK")==dst then
    guard.acknowledged=true
    if verify and verify()==false then return nil,guard end
    if peerRoutes(src,dst,idx,proj)~=guard.before then return nil,guard end
    if proj then
      local values=readSend(proj,src,dst,idx)
      if not values or not sendWritable(values,true) then return nil,guard end
      guard.expected=values
    else guard.expected=sendValues(src,0,idx) end
    if not guard.expected then return nil,guard end
    return idx,guard
  end
  if r.GetTrackNumSends(src,0)~=guard.count then return nil,guard end
end
-- Re-resolve after every host call. Never carry a slot across a setter.
local function created(src,guard,configuring)
  local dst,proj,want=guard.dst,guard.proj,guard.expected
  if guard.verify and guard.verify(configuring)==false then return end
  if not want then return end
  local idx
  for j=0,r.GetTrackNumSends(src,0)-1 do
    if r.GetTrackSendInfo_Value(src,0,j,"P_DESTTRACK")==dst then
      local same
      if proj then
        same=sendEnvelope(proj,src,0,j,"D_VOL")==want.id:sub(1,38)
      else
        local values=sendValues(src,0,j)
        same=values and signature(values)==signature(want)
      end
      if same then
        if idx then return end
        idx=j
      end
    end
  end
  -- A neighbor may have disappeared and a second copy may now occupy the
  -- vacated slot. Even the right GUID is no longer a unique requested edge.
  -- Sorted peer signatures still permit pure reorderings.
  if idx and peerRoutes(src,dst,idx,proj)~=guard.before then return end
  if idx and proj then
    local actual=readSend(proj,src,dst,idx)
    if not actual or actual.id~=want.id or signature(actual)~=signature(want)
      or not sendWritable(actual,true) then return end
  end
  return idx
end
local function removeCreatedSend(src,dst,guard)
  if not guard.expected or r.GetTrackNumSends(src,0)~=guard.count+1 then return false end
  local idx=created(src,guard)
  return idx~=nil and r.RemoveTrackSend(src,0,idx)
    and r.GetTrackNumSends(src,0)==guard.count and peerRoutes(src,dst,nil,guard.proj)==guard.before
end
local function setSend(src,idx,guard,key,value)
  if guard.proj then idx=created(src,guard,true)
  elseif guard.verify and guard.verify(true)==false then return false end
  if not idx or not r.SetTrackSendInfo_Value(src,0,idx,key,value) then return false end
  local old=guard.expected[key]
  guard.expected[key]=value
  if guard.proj then
    if created(src,guard) then return true end
  elseif r.GetTrackSendInfo_Value(src,0,idx,key)==value then return true end
  guard.expected[key]=old
  return false
end

local function configure(src,idx,from,to,mode,audioOnly,unity,guard)
  local function set(key,value)
    return setSend(src,idx,guard,key,value)
  end
  if not set("I_SRCCHAN",from) or not set("I_DSTCHAN",to) then return "SEND MAPPING FAILED" end
  if not set("I_SENDMODE",mode) then return "SEND MODE FAILED" end
  if audioOnly and not set("I_MIDIFLAGS",31) then return "SEND MAPPING FAILED" end
  if unity and (not set("D_VOL",1) or not set("B_MUTE",0)) then return "SEND LEVEL FAILED" end
end

local function fxEnabled(t,idx,enabled)
  r.TrackFX_SetEnabled(t,idx,enabled)
  return r.TrackFX_GetEnabled(t,idx)==enabled
end

return {append=append,rename=rename,channels=channels,addSend=addSend,configure=configure,
        readSend=readSend,sendWritable=sendWritable,created=created,
        undoHistory=undoHistory,stageStripUndo=stageStripUndo,stripPending=stripPending,finishStripUndo=finishStripUndo,
        sendState=sendState,sendEnvelope=sendEnvelope,stageSendUndo=stageSendUndo,sendPending=sendPending,finishSendUndo=finishSendUndo,
        setSend=setSend,removeCreatedSend=removeCreatedSend,fxEnabled=fxEnabled}

end)()
local steps,notes,dependencies,seen={},{},{},{}
local satisfiedRoutes={}
local satisfiedFx={}
local changes,skipped=array(),array()
result.tracks=nil
result.changes,result.skipped,result.warnings=changes,skipped,array()
result.unchanged=array()
result.unchanged[1],result.unchanged[2]="main_outputs","fx_chain"
local function reject(code)
  result.changes=array()
  result.error=code
  result.state="rejected"
  result.writes_performed=0
  return result
end
local function check(ok,code) requireThat(ok,code) end
local function rawName(t)
  local ok,name=r.GetSetMediaTrackInfo_String(t,"P_NAME","",false)
  check(ok and type(name)=="string","READ_UNAVAILABLE")
  return name
end
local function decode(s)
  check(#s>0 and #s%2==0 and #s<=512 and s:match("^%x+$"),"BAD_NAME")
  local name=s:gsub("%x%x",function(x) return string.char(tonumber(x,16)) end)
  check(safe(name) and name:find("%S"),"BAD_NAME")
  return name
end
-- Native renders bind the complete project on both sides of the copy.
-- Charge the actual length-prefixed, hex-encoded facts as we collect them.
-- The host still checks the entire frame including review text and JSON.
local evidenceBytes=0
local function depend(value)
  local s=tostring(value)
  local fact=#s..":"..s
  -- The private wet reload check compares raw facts locally, with no frame.
  if native and not (renderCopy and renderCopy.recheck) then
    evidenceBytes=evidenceBytes+2*#fact
    if evidenceBytes>replyLimit then
      error({error="RESULT_TOO_LARGE",details={phase="render_preflight",
        resource="evidence_bytes",observed=evidenceBytes,limit=replyLimit}},0)
    end
  end
  dependencies[#dependencies+1]=fact
end
local function protect(t)
  local reason=reader.routeWriteBlocked(t,number)
  if reason then error({error=(reason:gsub(" ","_"))},0) end
end
protect(nil)
for i=0,count-1 do
  local t=r.GetTrack(proj,i)
  local id=ref(t)
  check(not known[id],"AMBIGUOUS_TRACK")
  known[id]=t
end
local function target(id)
  if objects[id] then return objects[id] end
  local t=known[id]
  check(t,"STALE_TARGET")
  protect(t)
  local name=rawName(t)
  check(safe(name),"UNSAFE_TRACK_NAME")
  local row=identity(t)
  local o={t=t,id=id,name=name,display=row.name,row=row}
  objects[id],byTrack[t]=o,o
  depend(id);depend(name);depend(row.parent_ref or "-")
  return o
end
local function capacity(o)
  if not o.n then
    local n=number(o.t,"I_NCHAN")
    check(n>=2 and n<=128 and n%2==0,"INVALID_CHANNEL_COUNT")
    o.n=n
    depend(o.id);depend(n);depend(number(o.t,"B_MAINSEND"))
  end
  return o.n
end
-- The planner quotes display labels only. Its local encode does not affect
-- the response encoder, values, or proof. NUL cannot occur in a JSON label
-- or other validated heading text. Never parse names out of finished lines.
local json,labels=encode,{}
local function shortQuote(quoted)
  return (quoted:gsub('\\u0022','\\"'):gsub('\\u005c','\\\\'))
end
local function heading(full,compact,abbreviated,reference)
  if abbreviated and #abbreviated>=#compact then abbreviated=nil end
  if reference and #reference>=#compact then reference=nil end
  if full==compact and not abbreviated and not reference then return full end
  if reference then labels.hasReference=true end
  labels[#labels+1]={full,compact,abbreviated,reference}
  return "\0"..#labels.."\0"
end
-- Existing take names can contain directional overrides. Escape them
-- after quoting, so literal backslashes remain distinguishable.
local function visibleTitle(quoted)
  return (quoted:gsub(utf8.charpattern,function(c)
    local ch=utf8.codepoint(c)
    if displayControl(ch) then return string.format("\\u%04x",ch) end
  end))
end
local function encode(name,item)
  local full=json(name)
  if not eventBatch and not envelopeBatch then return full end
  local abbreviated,reference
  if item and utf8.len(name) then
    local original=full
    full=visibleTitle(full)
    if full~=original or #name>256 then
      reference="（原名已省略，"..item.."）"
      local cut=#full>258 and utf8.offset(name,65)
      if cut and cut<=#name then
        abbreviated=shortQuote(visibleTitle(json(name:sub(1,cut-1).."…")))..reference
      end
      -- The full item_ref and original title remain in the ordered changes.
      -- For a small title use the same suffix as event_summary and its row.
      if #reference>=#original then
        local row="@"..(#changes+1)
        reference="…"..item:sub(-8)..row
        if #reference>#original then reference=row end
      end
    end
  end
  return heading(full,shortQuote(full),abbreviated,reference)
end
local function reviewText(compact,references)
  local template=table.concat(notes,"\n")
  if #labels==0 then return template end
  for i=1,3 do
    local text=template:gsub("%z(%d+)%z",function(index)
      local entry=labels[tonumber(index)]
      if references and entry[4] then return entry[4] end
      return entry[i] or entry[2]
    end)
    if not compact or #text<=64000 then return text end
    if i==3 then
      if not references and labels.hasReference then
        local shorter=reviewText(true,true)
        if #shorter<=64000 then return shorter end
      end
      return text
    end
  end
end
local function caption(o)
  local tag=o.new and o.id or string.format("#%d",o.row.number)
  return tag.." "..encode(o.display)
end
local needsRack=false
local function renderCurrent()
  check(r.EnumProjects(-1,"")==proj and "r"..r.GetProjectStateChangeCount(proj)==revision
    and r.CountTracks(proj)==count,"SNAPSHOT_CHANGED")
  protect(nil)
end
local function inspectRender(native)
  for _,point in ipairs(native.targets or {native}) do
    if point.track_ref then
      local source=target(point.track_ref)
      point.track_number=source.row.number
      point.name=source.row.name
      if native.targets then
        check(source.row.track_ref==point.track_ref and math.tointeger(point.track_number)
          and point.track_number>=1 and point.track_number<=count
          and r.GetTrack(proj,point.track_number-1)==source.t,"TRACK_CHANGED")
        depend(point.track_number)
      end
    end
  end
  -- Only actual control targets need indexed trees. These retain the same
  -- shared budget as non-render edits. Keep just the facts needed for
  -- one final availability check, never a second lookup tree.
  local indexed={}
  for i=first,#a do
    local id=a[i]:match("^[bpu],([%w_]+)_fx_%x+,")
    if id then indexed[id]=true end
  end
  local progress={phase="render_preflight",fx_checked=0,media_checked=0}
  local started,remaining=r.time_precise(),64
  local function checkpoint(force)
    remaining=remaining-1
    if not force and remaining>0 then return end
    remaining=64
    renderCurrent()
    local ms=(r.time_precise()-started)*1000
    if ms>=renderScanMs then
      progress.resource,progress.observed,progress.limit="scan_ms",math.floor(ms),renderScanMs
      error({error="RENDER_SCAN_TIMEOUT"},0)
    end
  end
  -- These switches can change the audio without changing the revision,
  -- an individual FX's enabled bit, or the shape of its container.
  local function switches(t)
    local chain,phase=number(t,"I_FXEN"),number(t,"B_PHASE")
    local main=number(t,"B_MAINSEND")
    check((chain==0 or chain==1) and (phase==0 or phase==1) and (main==0 or main==1),"READ_UNAVAILABLE")
    return math.tointeger(chain+2*phase+4*main)
  end
  -- Store dimensions and exceptions to one-to-one routing. The empty
  -- suffix denotes a verified stereo identity, never a missing read.
  local function pinMap(t,idx)
    local kind,ins,outs=r.TrackFX_GetIOSize(t,idx)
    check(kind and kind>=0 and math.tointeger(ins) and math.tointeger(outs)
      and ins>=0 and outs>=0 and ins<=0x1000000 and outs<=0x1000000,"FX_UNAVAILABLE")
    local changes
    for d=0,1 do
      for pin=0,(d==0 and ins or outs)-1 do
        -- REAPER exposes channels 65-128 via a second bank on each pin.
        for bank=0,1 do
          local key=pin+bank*0x1000000
          local lo,hi=r.TrackFX_GetPinMappings(t,idx,d,key)
          check(math.tointeger(lo) and math.tointeger(hi),"FX_UNAVAILABLE")
          lo,hi=lo&0xffffffff,hi&0xffffffff
          local channel=pin-bank*64
          if lo~=((1<<channel)&0xffffffff) or hi~=((1<<(channel-32))&0xffffffff) then
            changes=changes or {}
            changes[#changes+1]=string.pack("<I4I4I4",key+d*0x2000000,lo,hi)
          end
        end
        if pin%64==63 then checkpoint(true) end
      end
    end
    if not changes and ins==2 and outs==2 then return "" end
    return "/"..string.pack("<I4I4",ins,outs)..(changes and table.concat(changes) or "")
  end
  -- A Wet trial must not adopt a changed signal path as the reference
  -- for both sides of its reload. Keep the approved facts up to the
  -- pre-save pass. The existing reload comparison then covers the reopen.
  local route
  if renderCopy and proposing and next(indexed) then
    route=renderCopy.beforeWet
    if not renderCopy.recheck then route={} end
  end
  local cursor=0
  local function bind(value)
    depend(value)
    if not route then return end
    cursor=cursor+1
    if renderCopy.recheck then
      check(route[cursor]==value,"COPY_RELOAD_CHANGED")
    else
      route[cursor]=value
    end
  end
  -- A stem group and its optional master share the entire mix, including
  -- unselected tracks. Compare these facts with the loaded copy, using
  -- the same decimal precision as the worker's RPP mixer readback.
  local function mixValue(v)
    check(type(v)=="number" and math.abs(v)<math.huge,"READ_UNAVAILABLE")
    bind(string.format("%.10g",v))
  end
  local function mixTrack(t)
    local parent=r.GetParentTrack(t)
    bind(parent and reader.guid(parent) or "-")
    for _,k in ipairs({"D_VOL","D_PAN","D_WIDTH","D_DUALPANL","D_DUALPANR","D_PANLAW","I_PANMODE",
      "B_MUTE","I_SOLO","B_SOLO_DEFEAT","I_NCHAN","I_FOLDERDEPTH","C_MAINSEND_OFFS","C_MAINSEND_NCH"}) do
      mixValue(number(t,k))
    end
    local sends=math.tointeger(r.GetTrackNumSends(t,0))
    check(sends and sends>=0,"ROUTE_UNAVAILABLE")
    budget=budget-sends
    check(budget>=0,"RESULT_TOO_LARGE")
    bind(sends)
    for j=0,sends-1 do
      local function get(k) return r.GetTrackSendInfo_Value(t,0,j,k) end
      local dst=get("P_DESTTRACK")
      check(get("P_SRCTRACK")==t and dst and r.ValidatePtr2(proj,dst,"MediaTrack*")
        and known[ref(dst)]==dst,"ROUTE_UNAVAILABLE")
      bind(reader.guid(dst))
      for _,k in ipairs({"I_SENDMODE","I_SRCCHAN","I_DSTCHAN","I_MIDIFLAGS","D_VOL","B_MUTE",
        "D_PAN","D_PANLAW","B_PHASE","B_MONO","I_AUTOMODE"}) do mixValue(get(k)) end
      checkpoint()
    end
  end
  local function mixItem(it,take,src,rate,channels)
    for _,k in ipairs({"D_POSITION","D_LENGTH","D_VOL","B_MUTE","B_LOOPSRC"}) do
      mixValue(r.GetMediaItemInfo_Value(it,k))
    end
    bind(not take and "empty" or src and "audio" or "midi")
    if not take then return end
    for _,k in ipairs({"D_STARTOFFS","D_VOL","D_PAN","D_PLAYRATE","D_PITCH","I_CHANMODE"}) do
      mixValue(r.GetMediaItemTakeInfo_Value(take,k))
    end
    if src then
      mixValue(rate)
      mixValue(channels)
      -- Never forward a media path in the private evidence or in errors.
      local path=r.GetMediaSourceFileName(src,"")
      check(type(path)=="string","SOURCE_UNAVAILABLE")
      bind(fold(5381,path))
    end
  end
  local observed,tracks={},{}
  bind(count)
  local function inspectTrack(idx)
    progress.track_number=idx+1 -- 0 is the master
    local t=idx<0 and r.GetMasterTrack(proj) or r.GetTrack(proj,idx)
    local id=ref(t)
    check(idx<0 or known[id]==t,"SNAPSHOT_CHANGED")
    local total,top=r.TrackFX_GetCount(t),0
    local flags=switches(t)
    bind(reader.guid(t));bind(total..":"..flags)
    local function inspect(node,children)
      -- Each ancestor has its own identity check in both passes.
      local parent=node.parent
      while parent.idx~=-1 do
        fxOnline(t,parent)
        parent=parent.parent
      end
      fxAtSlot(t,node)
      if node.kind=="trim" then needsRack=true end
      local enabled=r.TrackFX_GetEnabled(t,node.idx)
      local parallel=math.tointeger(node.parallel)
      check(type(enabled)=="boolean" and parallel and parallel>=0,"FX_UNAVAILABLE")
      local pins=pinMap(t,node.idx)
      bind(node.ident);bind(node.id)
      bind(enabled and 1 or 0)
      if route and indexed[id] then node.enabledFact=cursor end
      -- A preorder alone cannot distinguish A[B[C]] from A[B,C]. Every
      -- parent precedes its children, so its ordinal identifies its exact
      -- GUID in this proof without copying the GUID into every child.
      node.renderOrder=#observed+1
      if node.parent.idx==-1 then
        top=top+1
        bind(parallel..pins) -- top-level slots are implicit in the ordered track
      else
        bind(parallel..":"..node.parent.renderOrder..":"..node.pos..pins)
      end
      observed[node.renderOrder]={idx=node.idx,id=node.id,ident=node.ident,enabled=enabled,parallel=parallel,
        pins=pins,parent=observed[node.parent.renderOrder],pos=node.pos,children=children}
      if renderCopy and renderCopy.recheck then
        depend(node.parent.id);depend(node.pos);depend(node.sampleTitle or node.name);depend(r.TrackFX_GetNumParams(t,node.idx))
      end
      progress.fx_checked=progress.fx_checked+1
      checkpoint()
    end
    if indexed[id] then
      fxTree(t,inspect)
    else
      reader.readFx({tr=t},nil,inspect)
    end
    check(top==total,"SNAPSHOT_CHANGED")
    tracks[#tracks+1]={tr=t,total=total,flags=flags,last=#observed}
    local items=r.CountTrackMediaItems(t)
    if native.targets then bind(items) end
    for j=0,items-1 do
      local it=r.GetTrackMediaItem(t,j)
      local take=r.GetActiveTake(it)
      local source,rate,channels
      if take and not r.TakeIsMIDI(take) then
        source=r.GetMediaItemTake_Source(take)
        rate=source and r.GetMediaSourceSampleRate(source)
        channels=rate and rate>0 and r.GetMediaSourceNumChannels(source)
        if not (channels and channels>0) then
          -- No path, source filename or item chunk. A stale item may not
          -- have a usable GUID, so keep the track and position regardless.
          local ok,id=pcall(itemRef,it)
          local _,name=r.GetSetMediaItemTakeInfo_String(take,"P_NAME","",false)
          local trackName=reader.name(t)
          error({error="SOURCE_UNAVAILABLE",operation_index=result.operation_index,
            track_ref=ref(t),track_number=idx+1,track_name=safe(trackName) and trackName or nil,
            item_ref=ok and id or nil,item_name=safe(name) and name or nil,
            start_ms=r.GetMediaItemInfo_Value(it,"D_POSITION")*1000},0)
        end
      end
      if native.targets then mixItem(it,take,source,rate,channels) end
      progress.media_checked=progress.media_checked+1
      checkpoint()
    end
    checkpoint(true)
  end
  -- An earlier sibling can outlive its parent's identity or placement.
  -- Follow the original slots from the root and check for new edges too.
  local function recheckPath(t,slot)
    if slot.parent then
      recheckPath(t,slot.parent)
      check(tonumber(reader.fxGet(t,slot.parent.idx,"container_item."..(slot.pos-1)))==slot.idx,"SNAPSHOT_CHANGED")
    end
    fxAtSlot(t,slot)
    local raw=reader.fxGet(t,slot.idx,"container_count")
    check((raw==nil and slot.children==nil) or (slot.children~=nil and tonumber(raw)==slot.children),"SNAPSHOT_CHANGED")
  end
  local function scan()
    if native.targets then
      bind(string.pack("d",r.GetProjectTimeOffset(proj,false)))
      bind(string.pack("iid",r.TimeMap_GetTimeSigAtTime(proj,0)))
    end
    for idx=-1,count-1 do inspectTrack(idx) end
    -- Do not rely solely on a revision bump for changes to earlier slots.
    -- Recheck them once under the original scan deadline.
    progress.fx_rechecked=0
    for i,track in ipairs(tracks) do
      local t=track.tr
      progress.track_number=i-1
      for j=progress.fx_rechecked+1,track.last do
        local slot=observed[j]
        recheckPath(t,slot)
        check(r.TrackFX_GetEnabled(t,slot.idx)==slot.enabled
          and tonumber(reader.fxGet(t,slot.idx,"parallel"))==slot.parallel
          and pinMap(t,slot.idx)==slot.pins,"SNAPSHOT_CHANGED")
        progress.fx_rechecked=j
        checkpoint()
      end
      check(r.TrackFX_GetCount(t)==track.total and switches(t)==track.flags,"SNAPSHOT_CHANGED")
      -- A late plug-in read can affect an earlier fader or send. Capture
      -- the mix once here, after the full FX traversal, under its deadline.
      if native.targets then mixTrack(t) end
      checkpoint(true)
    end
    if route then
      check(cursor==#route,"COPY_RELOAD_CHANGED")
      renderCopy.beforeWet=not renderCopy.recheck and route or nil
    end
  end
  local ok,err=pcall(scan)
  if not ok then
    if type(err)~="table" then err={error="READ_FAILED"} end
    if err.error=="RESULT_TOO_LARGE" and not err.details then
      progress.resource,progress.observed,progress.limit="routes_or_fx",512,512
    end
    err.details=err.details or progress
    error(err,0)
  end
end
if native then inspectRender(native) end
local function add(kind,item,detail,step)
  step.kind,step.operation=kind,result.operation_index
  steps[#steps+1]=step
  changes[#changes+1]=item
  notes[#notes+1]=detail
end
local function existingMatches(src,dst,idx,from,to,volume,mode,midi)
  local item,level=route(src,0,idx)
  return item.peer.track_ref==ref(dst) and item.source_first==from and item.destination_first==to
    and item.source_count==2 and item.destination_count==2 and not item.muted and item.mode_id==(mode or 0)
    and item.midi_enabled==(midi or false) and (not midi or r.GetTrackSendInfo_Value(src,0,idx,"I_MIDIFLAGS")==0) and math.abs(level-(volume or 1))<=1e-9,item
end
-- REAPER 7.86/x64: AUXRECV, VOLPAN and native Undo split the fraction into
-- 9 + 5 digits. The last 10 ticks above and 11 below a boundary merge.
local function storedGain(v)
  local whole=math.floor(v)
  local part=(v-whole)*1e9
  local high=math.floor(part)
  local low=math.floor((part-high)*1e5+.5)
  if low<=10 then low=0 elseif low>=99989 then low=100000 end
  return (whole*1e9+high)*1e5+low
end
local function gainDistinct(a,b)
  return math.abs(a-b)>2.3e-13 or storedGain(a)~=storedGain(b)
end
local function requiresGainHistory()
  return type(proj)=="userdata" or rawget(r,"Undo_GetCurEntry")~=nil
end
local function routeWarning(code)
  for _,v in ipairs(result.warnings) do if v==code then return end end
  result.warnings[#result.warnings+1]=code
end
-- A setter may round its result to a single. That is not evidence that
-- a live double already at that approximation cannot move independently.
local function levelMatches(level,target)
  return level==target or level==string.unpack("f",string.pack("f",target))
end
local function existingSend(src,dst,idx,from,to,edit)
  local values=writer.readSend(proj,src.t,dst.t,idx)
  check(values and values.I_SRCCHAN==from-1 and values.I_DSTCHAN==to-1 and values.D_VOL>=0,"STALE_SEND")
  if edit then check(writer.sendWritable(values),"SEND_CONTROLLED") end
  return values
end
local function planSendLevel(i,src,dst,from,to,idx,bits,dbValue)
  local values=existingSend(src,dst,idx,from,to,true)
  local level=values.D_VOL
  local step={src=src,dst=dst,from=from,to=to,id=values.id,before=level,after=10^(dbValue/20),
              operation=i,kind="sendlevel"}
  depend(values.id);depend(string.pack("d",level));depend(bits)
  -- Two live doubles can share a tick without being the restored target.
  -- Keep the single approximation only for callers without undo evidence.
  local exact=level==step.after and (level~=1 or dbValue==0)
  local restored=level~=1 and level==storedGain(step.after)/1e14
  local single=not requiresGainHistory() and level~=step.after and levelMatches(level,step.after)
  if exact or restored or single then
    if not exact then routeWarning(restored and "SEND_AT_STORED_PRECISION" or "SEND_SINGLE_PRECISION") end
    step.observed=level
    skipped[#skipped+1]=i
    satisfiedRoutes[#satisfiedRoutes+1]=step
    return
  end
  check(gainDistinct(level,step.after),"SEND_BELOW_RESOLUTION")
  if not renderCopy and type(proj)=="userdata" then check(r.Undo_GetCurEntry,"UNDO_UNAVAILABLE") end
  local function endpoint(o,start)
    local title=visibleTitle(json(o.display))
    if #title>384 then title=o.id end
    return string.format("#%d %s %s",o.row.number,title,reader.pairName(start-1))
  end
  local item={op="routing.set_send",source_ref=src.id,destination_ref=dst.id,source_first=from,
    destination_first=to,before_db=db(level),before_silent=level==0,gain_db=dbValue,muted=values.B_MUTE~=0}
  add("sendlevel",item,string.format("发送量 %s → %s，设为 %.17g dB%s",endpoint(src,from),endpoint(dst,to),
    dbValue,item.muted and "（保留静音）" or ""),step)
end
-- A stable FX reference binds the owning track and the exact plug-in GUID.
-- Numeric indices are only used inside this synchronous Action.
local function fxValue(step,readback)
  local t,n=step.dst.t,currentFx(step.dst,step.node)
  if step.kind=="bypass" then
    check(n.kind~="trim","PROTECTED_FX")
    local k=r.TrackFX_GetParamFromIdent(t,n.idx,":bypass")
    check(k>=0 and reader.fxParamSafe(t,n,k),"BYPASS_CONTROLLED")
    return not r.TrackFX_GetEnabled(t,n.idx),nil,n
  end
  check(step.k<r.TrackFX_GetNumParams(t,n.idx),"STALE_PARAM")
  local row=parameter(t,n,step.k,readback)
  check(not row.blocked_reason,row.blocked_reason)
  check(row.param_ref==step.param,"STALE_PARAM")
  return row.value_normalized,row,n
end
local function fxEqual(x,y)
  return x==y or (type(x)=="number" and type(y)=="number" and math.abs(x-y)<=1e-6)
end
-- Re-resolve the original targets on either side of a disposable copy reload.
-- This read-only pass ends here, before planning deltas or invoking the writer.
if renderCopy and renderCopy.recheck then
  check(native and op=="trial","BAD_JOB")
  for _,x in ipairs(renderCopy.controls) do
    local o=target(x.track)
    local value,row=fxValue({dst=o,node=resolveFx(o.t,x.id),kind=x.kind,param=x.param,k=x.k},true)
    if x.enum then
      check(row.writable_enum and row.display==x.enum,"COPY_PARAM_CHANGED")
    else
      check(fxEqual(value,x.value),"COPY_PARAM_CHANGED")
    end
    if x.display then
      local v,u=numericDisplay(row.display)
      local want,unit=numericDisplay(x.display)
      check(v==want and u==unit,"COPY_PARAM_CHANGED")
    end
  end
  renderCopy.recheck(depend,number,fold)
  check(r.EnumProjects(-1,"")==proj and "r"..r.GetProjectStateChangeCount(proj)==revision,"SNAPSHOT_CHANGED")
  return table.concat(dependencies)
end
-- Each slot belongs to the immutable plan. A proposal supplies only numbers.
local function unpackValue(bits)
  check(bits and #bits==16 and bits:match("^%x+$"),"BAD_VALUES")
  local raw=bits:gsub("%x%x",function(x) return string.char(tonumber(x,16)) end)
  local v=string.unpack(">d",raw)
  check(v==v and math.abs(v)<math.huge,"BAD_VALUES")
  return v
end
local function bounded(i,bits,unit,min,max)
  local lo,hi=bits:match("^(%x+),(%x+)$")
  if not lo then return unpackValue(bits) end
  check(scope,"SCOPE_REQUIRED")
  lo,hi=unpackValue(lo),unpackValue(hi)
  check(min<=lo and lo<hi and hi<=max,"INVALID_RANGE")
  local slot=#scope.ranges+1
  local range={slot=slot,operation_index=i,unit=unit,min=lo,max=hi}
  scope.ranges[slot]=range
  local value=proposing and unpackValue(values[slot]) or lo
  if value<lo or value>hi then error({error="SCOPE_EXCEEDED",allowed=range},0) end
  return value,range
end
local function describeRange(range)
  local function fmt(v)
    local short=string.format("%.12g",v)
    return tonumber(short)==v and short or string.format("%.17g",v)
  end
  return string.format("变量 %d  [%s, %s]",range.slot,fmt(range.min),fmt(range.max))
end
-- REAPER 7.86 writes small faders with 14 decimal places. At or below
-- this observed boundary the restored value is zero, even after native Undo.
local gainFloor=1.05e-13
local satisfiedGains={}
local function gainLevel(t)
  protect(t)
  for _,field in ipairs({"<VOLENV","<VOLENV2","<VOLENV3"}) do
    -- REAPER may return a dormant envelope handle even on an empty track.
    local env=r.GetTrackEnvelopeByChunkName(t,field)
    check(not env or (not envIO.active(env) and
      r.CountEnvelopePoints(env)==0 and r.CountAutomationItems(env)==0),"GAIN_AUTOMATED")
  end
  return number(t,"D_VOL")
end
local function gainDb(v) return 20*math.log(v,10) end
local function resolveGain(step,before,range)
  check(before>gainFloor and before<=4,"GAIN_UNAVAILABLE")
  local delta=step.delta
  if step.goal then
    delta=step.goal-gainDb(before)
    -- Subtraction of two log values can cross a nominal endpoint by a
    -- few ulps. Unity needs no log conversion. Explicit deltas and ranges
    -- are checked on the wire with no allowance either.
    local epsilon=before==1 and 0 or 1e-12
    check(delta>=-12-epsilon and delta<=6+epsilon,"INVALID_GAIN_CHANGE")
    delta=math.max(-12,math.min(6,delta))
    -- Match a restored target only at its exact stored value, within the
    -- original relative tolerance. Two live values sharing a tick differ.
    local wanted=step.wanted
    if (before~=1 or step.goal==0) and (before==wanted or
        (math.abs(before-wanted)<=wanted*1e-7 and before==storedGain(wanted)/1e14)) then
      delta=0
    end
  end
  local after=delta==0 and before or (step.wanted or before*10^(delta/20))
  check(after>gainFloor and after<=4,"GAIN_UNAVAILABLE")
  if range then
    local lo,hi=before*10^(range.min/20),before*10^(range.max/20)
    check(lo>gainFloor and hi<=4,"GAIN_UNAVAILABLE")
    -- Authorization covers a range. Test the chosen value separately.
    check(gainDistinct(before,lo) or gainDistinct(before,hi),"GAIN_BELOW_RESOLUTION")
  end
  if delta~=0 and (not range or proposing) and not gainDistinct(before,after) then
    -- The disposable render copy may already hold the serialized target.
    check(renderCopy and step.goal,"GAIN_BELOW_RESOLUTION")
    delta,after=0,before
  end
  step.before,step.after,step.delta=before,after,delta
end
local function planGain(i,id,goal,delta,range)
  local o=target(id)
  check(not o.gain and not o.volumeEnvelope,"DUPLICATE_OPERATION")
  local step={dst=o,operation=i,goal=goal,delta=delta,post=0}
  o.gain=step
  if goal then
    step.wanted=10^(goal/20)
    check(step.wanted>gainFloor and step.wanted<=4,"GAIN_UNAVAILABLE")
  else check(delta>=-12 and delta<=6,"INVALID_GAIN") end
  local item={op="track.set_gain",track_ref=id,target_db=goal}
  local detail=caption(o).." 推子 "
  if o.new then
    check(not range,"NEW_GAIN_RANGE")
    -- The review authorizes a bounded change, never a guessed default.
    local lo,hi=gainDb(gainFloor),gainDb(4)
    local min=goal and goal-6 or lo-delta
    local max=goal and goal+12 or hi-delta
    item.initial_min_db,item.initial_max_db=math.max(lo,min),math.min(hi,max)
    item.initial_min_exclusive=not goal or min<=lo
    item.delta_db=delta
    detail=detail..string.format("建轨后核实初值 %s%.17g, %.17g] dB，超界或变化无法独立撤销时中止并尝试恢复。%s",
      item.initial_min_exclusive and "(" or "[",item.initial_min_db,item.initial_max_db,
      goal and string.format("设为 %.17g dB（变化 −12 至 +6 dB）",goal)
        or string.format("相对实测值 %+.17g dB",delta))
    add("gain",item,detail,step)
    return
  end
  local t=o.t
  local before=gainLevel(t)
  resolveGain(step,before,range)
  local after=step.after
  -- RPP serialization rounds faders. Keep full precision in the live stamp.
  depend(string.format(native and "%.10g" or "%.17g",before))
  capacity(o)
  for cat=0,1 do
    local n=r.GetTrackNumSends(t,cat)
    depend(n)
    for j=0,n-1 do
      local function get(k) return r.GetTrackSendInfo_Value(t,cat,j,k) end
      local mode=get("I_SENDMODE")
      local src=get("I_SRCCHAN")
      depend(mode);depend(get("I_DSTCHAN"));depend(src)
      if cat==0 then depend(ref(get("P_DESTTRACK"))) end
      if mode==0 and src>=0 then step.post=step.post+1 end
    end
  end
  if scope and scope.render and not native then
    if op=="begin" or op=="trial" then stem(t,scope.render,before,after)
    else
      local reason=mediaReason(t,scope.render)
      check(not reason,reason)
    end
  end
  if step.delta==0 and (not range or proposing) then
    skipped[#skipped+1]=i
    satisfiedGains[#satisfiedGains+1]=step
    return
  end
  if not renderCopy and type(proj)=="userdata" then check(r.Undo_GetCurEntry,"UNDO_UNAVAILABLE") end
  item.before_db=goal and gainDb(before) or db(before)
  if range and not proposing then item.range=range
  else item.delta_db,item.after_db=step.delta,goal or db(after) end
  detail=detail..string.format("%.15g dB，",gainDb(before))..
    (range and describeRange(range).." dB（相对原值）" or
      string.format("设为 %.15g dB（%+.15g dB）",goal or gainDb(after),step.delta))
  add("gain",item,detail,step)
end
-- A sample edit preserves omitted endpoints. Do not plan another writer to
-- either endpoint in the same batch, including through the envelope editor.
local function keyWriter(id,param)
  check(not seen[id..":state"],"DUPLICATE_OPERATION")
  seen[id..":parameter"]=true
  if param and param:match("^k[34]_") then
    check(not seen[id..":sample"],"DUPLICATE_OPERATION")
    seen[id..":keys"]=true
  end
end
local function planState(spec)
  local id,dst,position,guard=spec:match("^copy,([%w_]+),([%w_]+),(%d+),([%w%-]+)$")
  if not id then id,position,guard=spec:match("^preset,([%w_]+),(%d+),([%w%-]+)$") end
  local trackID=id and id:match("^([%w_]+)_fx_%x+$")
  check(trackID and known[trackID],"STALE_TARGET")
  check(not seen[id..":parameter"] and not seen[id..":sample"] and
    (not seen[id..":state"] or (dst and seen[id..":state"]=="copy")),"DUPLICATE_OPERATION")
  seen[id..":state"]=dst and "copy" or "preset"
  local src=target(trackID)
  local n=resolveFx(src.t,id)
  check(safe(n.sampleTitle or n.name),"UNSAFE_FX_NAME")
  if n.sampleTitle then depend(n.sampleTitle) end
  local step,item=tones.plan(src,n,dst and target(dst),tonumber(position),guard,depend)
  local from=caption(src).." / "..n.pos.." "..encode(n.name).." ["..id:sub(-8).."]"
  if dst then
    result.unchanged[2]=nil
    add("copy",item,"复制 "..from.." 当前状态至 "..caption(step.dst).." 第 "..item.position..
      " 位，新增独立实例（未试听）",step)
  else
    if result.unchanged[2] then result.unchanged[2]="fx_structure" end
    add("preset",item,from.." 选择下拉索引 "..item.preset_index..
      "（从 0 计，可能改变参数布局，重选未必恢复手调）",step)
  end
end
local function planSample(i,spec)
  local id,fields=spec:match("^sample,([%w_]+),(.+)$")
  local trackID=id and id:match("^([%w_]+)_fx_%x+$")
  check(trackID and known[trackID],"STALE_TARGET")
  check(not seen[id..":sample"] and not seen[id..":keys"] and not seen[id..":state"],"DUPLICATE_OPERATION")
  seen[id..":sample"]=true
  local o=target(trackID)
  local n=resolveFx(o.t,id)
  fxAvailable(o.t,n)
  local meta=fxInfo(o.t,n)
  local path,p={},n
  while p and p.id~="" do
    check(safe(p.name),"UNSAFE_FX_NAME")
    table.insert(path,1,tostring(p.pos).." "..json(p.name))
    if p.sampleTitle then depend(p.sampleTitle) end
    depend(p.id);depend(p.ident);depend(p.name);depend(p.pos);depend(r.TrackFX_GetEnabled(o.t,p.idx))
    p=p.parent
  end
  depend(meta.chain_enabled)
  local s,summary,text,same=sampler.plan(o.t,n,nil,fields,decode,depend)
  local step={dst=o,node=n,sample=s,operation=i}
  if same then
    skipped[#skipped+1]=i
    satisfiedFx[#satisfiedFx+1]=step
  else
    if result.unchanged[2] then result.unchanged[2]="fx_structure" end
    add("sample",{op="fx.set_sample",fx_ref=id,track_ref=trackID,fx_name=meta.name,sample=summary},
        caption(o).." / "..table.concat(path," / ").." / "..text,step)
  end
end
local function planFx(i,id,param,value,range,display)
  local trackID=id:match("^([%w_]+)_fx_%x+$")
  check(trackID and known[trackID],"STALE_TARGET")
  local o=target(trackID)
  local t=o.t
  local n=resolveFx(t,id)
  fxAvailable(t,n)
  local key=id..":"..(param or "bypass")
  keyWriter(id,param)
  check(not seen[key],"DUPLICATE_OPERATION")
  seen[key]=true
  local kind=param and "param" or "bypass"
  local step={kind=kind,dst=o,node=n,param=param,after=value}
  if param then
    step.k=tonumber(param:match("^k(%d+)_"))
    check(step.k and (display or (value>=0 and value<=1)),"INVALID_PARAM")
  end
  local before,row=fxValue(step)
  step.before=before
  local same
  if row and row.writable_enum then
    local options=row.options
    local choice
    for j,s in ipairs(options) do
      if display and s:lower()==display:lower() then choice=j;break end
    end
    if not choice then
      error({error=display and "ENUM_VALUE_UNKNOWN" or "ENUM_DISPLAY_REQUIRED",
        operation_index=i,param_ref=param,options=options},0)
    end
    step.enumBefore,step.enumAfter=row.display,options[choice]
    same=step.enumBefore==step.enumAfter
    step.enumMap=table.concat(options,"\n")
    depend(step.enumMap)
    value=(choice-1)/(#options-1)
    step.after=value
  elseif display then
    value=resolveNumeric(display,function(x) return fxDisplay(t,n,step.k,x) end,0,1)
    local want,unit=numericDisplay(display)
    local now,u=numericDisplay(row.display)
    same=now==want and unit==u
    if same then value=before end
    step.after,step.display=value,display
  else
    same=fxEqual(before,value)
  end
  local meta=fxInfo(t,n)
  check(safe(meta.name) and safe(meta.plugin_name),"FX_UNAVAILABLE")
  local path,indices={},{}
  local p=n
  while p and p.id~="" do
    check(safe(p.sampleTitle or p.name),"UNSAFE_FX_NAME")
    table.insert(path,1,tostring(p.pos).." "..json(p.name))
    if eventBatch or envelopeBatch then table.insert(indices,1,p.pos) end
    if p.sampleTitle then depend(p.sampleTitle) end
    depend(p.id);depend(p.ident);depend(p.name);depend(p.pos);depend(r.TrackFX_GetEnabled(t,p.idx))
    p=p.parent
  end
  depend(meta.chain_enabled);depend(meta.plugin_name);depend(before)
  local item={fx_ref=id,track_ref=trackID,op=param and "fx.set_param" or "fx.set_bypass",
              before=before,after=value,plugin_name=meta.plugin_name,fx_name=meta.name}
  local title=table.concat(path," / ")
  if eventBatch or envelopeBatch then
    local short=#indices>1 and table.concat(indices,"/").." "..shortQuote(json(n.name)).."（省略上级容器名称）" or nil
    title=heading(title,shortQuote(title),short)
  end
  local summary=caption(o).." / "..title.." ("..meta.plugin_name..")"
  if param then
    check(safe(row.name),"UNSAFE_PARAM_NAME")
    local function fmt(v,display)
      local text=string.format("%.9g",v)
      return safe(display) and text.." ("..encode(display)..")" or text
    end
    item.param_ref=param
    item.name,item.unit=row.name,"normalized"
    item.display_before,item.display_after=row.display,step.enumAfter or fxDisplay(t,n,step.k,value)
    depend(row.name);depend(item.display_before or "")
    if not range then depend(item.display_after or "") end
    if range and not proposing then
      item.after,item.display_after,item.range=nil,nil,range
    end
    summary=summary.." / "..encode(row.name).." [0–1] "..fmt(before,item.display_before)
      .." → "..(range and describeRange(range) or fmt(value,item.display_after))
  else
    if n.kids then
      local total=0
      local function visit(node)
        for _,kid in ipairs(node.kids or {}) do
          total=total+1
          depend(kid.id);depend(kid.parent.id);depend(kid.ident)
          visit(kid)
        end
      end
      visit(n)
      item.descendants=total
      summary=summary..string.format("（容器内 %d 个 FX）",total)
    end
    summary=summary..(value and "  启用 → 旁通" or "  旁通 → 启用")
  end
  if renderCopy and proposing then
    local controls=renderCopy.controls
    controls[#controls+1]={track=trackID,id=id,kind=kind,param=param,k=step.k,value=value,
      enum=step.enumAfter,display=step.display}
    -- A fixed bypass operation may accompany a Wet proposal. Only its
    -- own enabled bit is expected to change before the pre-save pass.
    if not param then renderCopy.beforeWet[n.enabledFact]=value and 0 or 1 end
    if not same and param and step.k==r.TrackFX_GetParamFromIdent(t,n.idx,":wet") then renderCopy.wet=true end
  end
  if same and (not range or proposing) then
    skipped[#skipped+1]=i
    step.operation=i
    satisfiedFx[#satisfiedFx+1]=step
    return
  end
  if result.unchanged[2] then result.unchanged[2]="fx_structure" end
  add(kind,item,summary,step)
end
if envelopeBatch then
  trimEnvelopes=function(mode)
    local function summarize(row,field,key)
      local pts=row[field]
      if not pts or #pts<3 then return end
      local c=envIO.curve(pts)
      if #json(c)+#key<#json(pts)+#field then row[key],row[field]=c,nil end
    end
    for i,v in ipairs(result.verified or {}) do
      local c=changes[i]
      if mode=="items" and c and c.item_ref and v.item_ref==c.item_ref and c.op==v.op and c.before
          and c.before.item_ref==c.item_ref and v.track_ref==c.before.track_ref
          and v.name and v.name==c.before.name and v.kind==c.before.kind
          and v.locked==c.before.locked and v.looped==c.before.looped then
        -- Escaped take names may dominate a batch even for short names.
        -- Only share verified, identical fields when the full frame is too large.
        v.name,v.kind,v.locked,v.looped=nil,nil,nil,nil
        v.same_item_fields=true
      elseif c and (c.op=="envelope.write" or c.op=="envelope.clear") then
        if mode=="targets" and v.target==c.target then
          -- Keep exact addressing in both rows. Other target metadata is
          -- already present verbatim on the matching change.
          local t=v.target
          v.target={lane=t.lane,track_ref=t.track_ref,fx_ref=t.fx_ref,param_ref=t.param_ref,
                    start_ms=t.start_ms,end_ms=t.end_ms,unit=t.unit}
        elseif mode=="curves" then
          summarize(v,"points","curve")
        end
      end
    end
    if mode=="curves" then
      for _,c in ipairs(changes) do
        if c.op=="envelope.write" or c.op=="envelope.clear" then
          summarize(c,"before","before_curve")
          summarize(c,"after","after_curve")
        end
      end
    end
  end
end
local function planEnvelope(spec)
  local targetSpec,unit,data=spec:match("^[aA],(%a+,[%w_]+,[%w_%-]+,%d+,%d+),([%a_]+),([%w_%-]+)$")
  check(targetSpec and not scope,"BAD_ENVELOPE")
  local x=envIO.resolve(targetSpec)
  local row=x.row
  local o=target(row.track_ref)
  check(not row.blocked_reason,row.blocked_reason)
  local key=row.fx_ref and row.fx_ref..":"..row.param_ref or x.key
  if row.fx_ref then keyWriter(row.fx_ref,row.param_ref) end
  check(not seen[key] and not (row.lane=="volume" and o.gain),"DUPLICATE_OPERATION")
  seen[key]=true
  if row.lane=="volume" then o.volumeEnvelope=true end
  if row.lane=="fx" then
    check(safe(row.name) and safe(row.parameter),"UNSAFE_PARAM_NAME")
    depend(string.pack("dd",row.min,row.max))
    if result.unchanged[2] then result.unchanged[2]="fx_structure" end
  end
  local old,n
  x.dense=spec:sub(1,1)=="A"
  x.limit=x.dense and 4096 or 256
  old,n,x.outside,x.indices,x.total=envIO.points(x,0,x.limit)
  check(n<=x.limit,x.dense and "DENSE_RANGE_TOO_LARGE" or "ENVELOPE_RANGE_TOO_LARGE")
  local after=envIO.parse(x,unit,data,unpackValue,decode)
  check(x.total-n+#after<=65536,"ENVELOPE_TOO_LARGE")
  x.same=envIO.same(x,old,after)
  local action=unit=="clear" and "envelope.clear" or "envelope.write"
  -- Bind the affected interval, active/scaling state and target; keep edits
  -- elsewhere by taking the rollback snapshot anew at commit.
  depend(row.active);depend(x.mode);depend(row.name or "");depend(row.parameter or "")
  if not row.active then depend(string.pack("d",x.base)) end
  depend(x.state:match("\nEGUID ([^\n]+)") or "-")
  -- One length prefix per point. The old-point count separates the lists,
  -- then each fixed-size numeric prefix leaves exactly its own text suffix.
  if eventBatch then depend(n) end
  local function point(bytes,label)
    if eventBatch then depend(bytes..label) else depend(bytes);depend(label) end
  end
  for i,p in ipairs(old) do
    local raw=x and x.inside[i]
    point(raw or string.pack("ddd",p.time_ms,p.value,p.tension),raw and "" or p.shape)
  end
  for _,p in ipairs(after) do point(string.pack("d",p.value),p.display or "") end
  local name=row.lane=="fx" and (encode(row.name).." / "..encode(row.parameter)) or row.lane
  local step={dst=o,x=x,action=action,after=after}
  if x.node then
    local node,path=x.node,{}
    while node and node.id~="" do
      table.insert(path,1,node.pos)
      depend(node.id);depend(node.ident);depend(node.pos)
      node=node.parent
    end
    name="FX "..table.concat(path,"/").." "..name.." #"..x.k
  end
  if x.same and (row.active or #after==0) then
    skipped[#skipped+1]=result.operation_index
    step.operation=result.operation_index
    satisfiedEnvelopes[#satisfiedEnvelopes+1]=step
    return
  end
  local detail=string.format("%s · %s [%d, %d) ms · %s · %d → %d 点%s",
    caption(o),name,row.start_ms,row.end_ms,row.unit,n,#after,(row.active or #after==0) and "" or " · 启用包络")
  local item={op=action,target=row,before=old,after=after}
  local c=envIO.curve(#after>0 and after or old)
  local function timeText(ms)
    -- Keep ordinary labels short without rounding a point onto its neighbour or the excluded end.
    for digits=12,16 do
      local text=string.format("%."..digits.."g",ms)
      if tonumber(text)==ms then return text end
    end
    return string.format("%.17g",ms)
  end
  detail=detail..string.format(" [%.9g, %.9g] · %s ms=%.9g → %s ms=%.9g · %s",
    c.min_value,c.max_value,timeText(c.first.time_ms),c.first.value,timeText(c.last.time_ms),c.last.value,c.curve_id)
  if x.byDisplay then
    local a,b=x.format(c.min_value),x.format(c.max_value)
    check(safe(a) and safe(b),"DISPLAY_UNIT_UNAVAILABLE")
    detail=detail.." · "..encode(a).." 至 "..encode(b)
  end
  if x.dense then
    item.dense=true
    if n>256 then item.before,item.before_curve=nil,envIO.curve(old) end
    if #after>256 then item.after,item.after_curve=nil,c end
  end
  add("envelope",item,detail,step)
end
-- Work only on the bound tab. No tab changes, save dialogs or client paths.
local function projectStep(spec)
  check(not scope,"UNSUPPORTED_SCOPE_OPERATION")
  if spec:sub(1,2)=="t," then
    local version,data=spec:match("^t,(%x+),(%x+)$")
    check(version and #a==first,"TEMPO_REQUIRES_OWN_BATCH")
    check(r.GetPlayState()==0,"STOP_TRANSPORT")
    local step=tempoIO.prepare(version,data)
    depend(version)
    if #step.edits==0 then skipped[#skipped+1]=1;return end
    local detail={"修改速度图，后续素材将按工程时基跟随。960 tick / 四分音符"}
    for _,change in ipairs(step.edits) do
      local p=change.after
      local meter=p.numerator and (" · "..p.numerator.."/"..p.denominator) or ""
      detail[#detail+1]=string.format("%d tick · %.8g BPM%s",p.tick,p.tempo_bpm,meter)
    end
    add("tempo",{op="tempo.write",tempo_version=version,points=step.edits},table.concat(detail,"\n"),step)
  elseif spec:sub(1,2)=="j," then
    local bits,num,den=spec:match("^j,(%x+),(%d+),(%d+)$")
    local bpm=unpackValue(bits)
    num,den=tonumber(num),tonumber(den)
    check(bpm>=20 and bpm<=400 and num>=1 and num<=32 and den>=1 and den<=32 and den&(den-1)==0,"INVALID_METER")
    check(#a==first and count==0 and r.CountTempoTimeSigMarkers(proj)==0
      and r.CountProjectMarkers(proj)==0 and r.GetPlayState()==0 and r.GetProjectLength(proj)==0,
      "EMPTY_PROJECT_REQUIRED")
    local n,d,tempo=r.TimeMap_GetTimeSigAtTime(proj,0)
    depend(n);depend(d);depend(tempo)
    local row={op="project.initialize",tempo_bpm=bpm,numerator=num,denominator=den}
    add("init",row,string.format("初始化当前空工程 · %.6g BPM · %d/%d",bpm,num,den),
      {row=row,old={tempo_bpm=tempo,numerator=n,denominator=d}})
  else
    local start,finish,color,hex=spec:match("^z,(%d+),(%d+),([%x%-]+),(%x+)$")
    start,finish=tonumber(start),tonumber(finish)
    check(start and start<finish and finish<=86400000 and (color=="-" or
          (#color==6 and color:match("^%x+$"))),"BAD_REGION")
    local name=decode(hex)
    local rgb=tonumber(color,16)
    local row={op="region.add",start_ms=start,end_ms=finish,name=name,color_rgb=rgb and color}
    add("region",row,string.format("新增区域 %s · %d 至 %d ms",encode(name),start,finish),
        {row=row,color=rgb and r.ColorToNative(rgb>>16,(rgb>>8)&255,rgb&255)|0x1000000 or 0})
  end
end
local function setClock(v)
  local ok=r.SetTempoTimeSigMarker(proj,r.CountTempoTimeSigMarkers(proj)==0 and -1 or 0,
                                  0,-1,-1,v.tempo_bpm,v.numerator,v.denominator,false)
  local n,d,t=r.TimeMap_GetTimeSigAtTime(proj,0)
  return ok and v.numerator==n and v.denominator==d and math.abs(v.tempo_bpm-t)<1e-6
end
local function regionExists(step)
  local row=step.row
  for i=0,r.CountProjectMarkers(proj)-1 do
    local _,region,s,e,name,id=r.EnumProjectMarkers3(proj,i)
    if region and id==row.number then
      return name==row.name and math.abs(s*1000-row.start_ms)<1e-5 and math.abs(e*1000-row.end_ms)<1e-5
    end
  end
  return false
end
local function layers(raw)
  local list=array()
  for layer in raw:gmatch("[^,]+") do
    local wave,data=layer:match("^(%a+)_(%x+)$")
    check(({sine=true,saw=true,square=true,triangle=true,noise=true})[wave] and #data==112 and #list<8,
          "BAD_OSCILLATOR")
    local function field(i,lo,hi)
      local value=unpackValue(data:sub(i*16+1,i*16+16))
      check(value>=lo and value<=hi,"BAD_OSCILLATOR")
      return value
    end
    list[#list+1]={wave=wave,hz=field(0,20,16000),end_hz=field(1,20,16000),sweep_ms=field(2,1,4000),
      attack_ms=field(3,0,4000),decay_ms=field(4,1,4000),gain_db=field(5,-96,0),pan=field(6,-1,1)}
  end
  check(#list>0,"BAD_OSCILLATOR")
  return list
end
-- Standalone file plans have no project undo action. Actual publication is
-- exclusive, local and owned by the same reviewed host slot as offline A/B.
local exporting
local function outputPath(kind,stem)
  check(kind and stem:match("^[%w_%-]+$") and #stem<=64 and not (" CON PRN AUX NUL "):find(" "..stem:upper().." ",1,true)
    and not stem:upper():match("^COM%d$") and not stem:upper():match("^LPT%d$"),"INVALID_OUTPUT_NAME")
  local file=kind=="first" and stem.."/"..stem..".rpp" or kind=="save" and stem..".rpp" or "Media/"..stem..".wav"
  local key="output:"..file:lower()
  check(not seen[key],"DUPLICATE_OUTPUT")
  seen[key]=true
  if not renderCopy then
    local _,path=r.EnumProjects(-1,"")
    local root=path:match("^(.*[/\\])[^/\\]+$")
    if kind=="first" then
      check(path=="","PROJECT_ALREADY_SAVED")
      check(r.GetPlayState()==0,"STOP_TRANSPORT")
      path=r.GetProjectPathEx(proj)
      check(path and path:match("^%a:[/\\]"),"SAVE_LOCATION_UNAVAILABLE")
      root=path.."/"
    else check(root,"SAVE_PROJECT_FIRST") end
    -- During a multi-file delivery the host owns the published prefix and
    -- checks every remaining path exclusively. Still bind the saved project.
    if kind~="stems" or op~="commit" then check(not r.file_exists(root..file),"OUTPUT_EXISTS") end
    exporting=path
  end
  return file
end
local function renderLength(start,len,files)
  if len==0 then len=math.ceil(r.GetProjectLength(proj)*1000-1e-6)-start end
  check(start>=0 and start<=86400000 and len>=20 and len<=1800000//files and start+len<=86400000,"BAD_WINDOW")
  return len
end
local function stemPlan(spec)
  local start,len,rest=spec:match("^y,stems,(%d+),(%d+)(,.*)$")
  check(rest,"BAD_RENDER_TARGET")
  local targets,used,tracks,position=array(),{},0
  while rest~="" do
    local stem,mode,id,more=rest:match("^,([^,]*),([^,]*),([^,]*)(.*)$")
    check(id and #targets<9,"BAD_RENDER_TARGET")
    if mode=="master" then
      check(id=="-","BAD_RENDER_TARGET")
    else
      check((mode=="post_fx" or mode=="post_fader") and id:match("^[%w_]+$"),"BAD_RENDER_TARGET")
      check(not position or mode==position,"MIXED_RENDER_POSITIONS")
      position=mode
      tracks=tracks+1
      check(tracks<=8,"BAD_RENDER_TARGET")
    end
    check(not used[id:lower()],"DUPLICATE_RENDER_TARGET")
    used[id:lower()]=true
    targets[#targets+1]={position=mode,track_ref=id~="-" and id or nil,file=stem}
    rest=more
  end
  check(tracks>0,"BAD_RENDER_TARGET")
  check(not used["-"] or position~="post_fx","POST_FX_WITH_MASTER")
  start=tonumber(start)
  len=renderLength(start,tonumber(len),#targets)
  for _,point in ipairs(targets) do point.file=outputPath("stems",point.file) end
  native={targets=targets,start_ms=start,duration_ms=len,end_ms=start+len,
    sample_rate_hz=48000,channels=2,recipient="local",pre_roll_ms=0,tail_ms=0}
  depend(spec);depend(len)
  inspectRender(native)
  local lines={string.format("同一遍渲染 · %d 至 %d ms · 48 kHz 双声道 · 不预热，不追加尾音",start,start+len)}
  for _,point in ipairs(targets) do
    local name="完整主控（含未选中的可听轨及主控 FX）"
    if point.track_ref then
      name=caption(objects[point.track_ref])..(point.position=="post_fx" and " FX 后、推子前" or " 推子后")
    end
    lines[#lines+1]=name.." → "..point.file
  end
  lines[#lines+1]="仅本地新文件，不覆盖。中途停止时保留已交付的文件。"
  result.window=native
  local row={op="project.render"}
  for k,v in pairs(native) do row[k]=v end
  add("file",row,table.concat(lines,"\n"),{})
end
local function filePlan(spec)
  check(not scope and not proposing,"STANDALONE_OUTPUT_REQUIRED")
  if #a~=first then
    check(#a-first<8,"BAD_BATCH_SIZE")
    for j=first,#a do check(a[j]:match("^y,tone,"),"STANDALONE_OUTPUT_REQUIRED") end
  end
  if spec:sub(1,8)=="y,stems," then return stemPlan(spec) end
  local kind,stem,rest=spec:match("^y,(%a+),([%w_%-]+)(.*)$")
  local file=outputPath(kind,stem)
  local row={file=file}
  local detail
  if kind=="first" then
    check(rest=="" and not renderCopy,"BAD_QUERY")
    row.op,row.base="project.save_first","recording_directory"
    detail="首次保存当前工程到录音目录下的新文件夹 · 当前标签将使用新路径，不复制媒体"
    depend(renderStamp(true));depend(exporting)
  elseif kind=="save" then
    check(rest=="","BAD_QUERY")
    row.op="project.save_copy"
    detail="另存当前工程副本 · 不切换工程，不复制媒体"
    depend(renderStamp(true));depend(exporting)
  elseif kind=="tone" then
    local ms,raw=rest:match("^,(%d+),(.+)$")
    ms=tonumber(ms)
    check(ms and ms>=20 and ms<=4000,"BAD_WINDOW")
    row.op,row.duration_ms,row.layers="media.synthesize",ms,layers(raw)
    detail=string.format("合成音色 · %d 层 · %d ms",#row.layers,ms)
    depend(ms)
  elseif kind=="render" then
    local mode,id,start,len=rest:match("^,([%a_]+),([%w_%-]+),(%d+),(%d+)$")
    start,len=tonumber(start),tonumber(len)
    check((mode=="master" and id=="-") or ((mode=="post_fx" or mode=="post_fader") and id~="-"),
          "BAD_RENDER_TARGET")
    len=renderLength(start,len,1)
    row.op,row.position,row.track_ref="project.render",mode,id~="-" and id or nil
    row.start_ms,row.end_ms,row.duration_ms=start,start+len,len
    native=row
    inspectRender(row)
    depend(start);depend(len)
    detail=string.format("渲染 %s · %s · %d 至 %d ms",row.track_ref and caption(objects[id]) or "完整母带",mode,start,start+len)
  else check(false,"BAD_QUERY") end
  if kind~="save" and kind~="first" then
    row.sample_rate_hz,row.channels,row.recipient=48000,2,"local"
    if #a==first then result.window=row end
  end
  add("file",row,detail.." → "..file.." · 仅本地新文件，不覆盖",{})
end

-- Approved additions only. No arbitrary plug-in names, absolute paths or RPP chunks.
local stock={ReaEQ=true,ReaComp=true,ReaLimit=true,ReaDelay=true,
             ReaVerbate=true,ReaSynth=true,ReaGate=true}
local function clipSpace(o,start,finish,ignore,liveOnly)
  check(start>=0 and finish>start and finish<=86400,"INVALID_ITEM_BOUNDS")
  local function free(pos,len)
    check(pos+len<=start+1e-8 or pos>=finish-1e-8,"ITEM_OVERLAP")
  end
  if not o.new or liveOnly then
    for i=0,r.CountTrackMediaItems(o.t)-1 do
      local it=r.GetTrackMediaItem(o.t,i)
      if it~=ignore then free(r.GetMediaItemInfo_Value(it,"D_POSITION"),r.GetMediaItemInfo_Value(it,"D_LENGTH")) end
    end
  end
  if liveOnly then return end
  o.clips=o.clips or {}
  for _,bounds in ipairs(o.clips) do free(bounds[1],bounds[2]) end
  o.clips[#o.clips+1]={start,finish-start}
  depend(string.format("%.17g,%.17g",start,finish))
end
local audioEdit={satisfied={}}
function audioEdit.clipSource(step,src)
  check(r.GetMediaSourceType(src,"")=="WAVE" and not r.GetMediaSourceParent(src),"UNSUPPORTED_AUDIO_SOURCE")
  local path=r.GetMediaSourceFileName(src,"")
  check(type(path)=="string","SOURCE_CHANGED")
  local actual,reason=sampler.mediaSource(path,true)
  local file=step.media
  check(actual and actual.token==file.token and actual.public.sha256==file.public.sha256
    and actual.public.file:lower()==file.public.file:lower(),reason=="MEDIA_SCAN_LIMIT" and reason or "SOURCE_CHANGED")
  local len,qn=r.GetMediaSourceLength(src)
  local sr,n=r.GetMediaSourceSampleRate(src),r.GetMediaSourceNumChannels(src)
  check(not qn and len and len>0 and len<math.huge and sr and sr>0 and sr<math.huge and (n==1 or n==2),"INVALID_WAV")
  if step.length then
    check(len==step.length and sr==step.rate and n==step.channels,"SOURCE_CHANGED")
  else
    step.length,step.rate,step.channels=len,sr,n
  end
  return actual.public.file
end
local function inspectWav(step,name)
  local file,why=sampler.clipFile(name)
  if not file then
    local path=array()
    path[1],path[2],path[3]="operations",result.operation_index-1,"file"
    error({error=why=="SAMPLE_MISSING" and "SOURCE_UNAVAILABLE" or why,
      operation_index=result.operation_index,path=path},0)
  end
  step.media,step.name=file,file.public.file:match("[^/]+$")
  local src=r.PCM_Source_CreateFromFile(file.path)
  check(src,"SOURCE_UNAVAILABLE")
  local ok,err=pcall(audioEdit.clipSource,step,src)
  r.PCM_Source_Destroy(src)
  if not ok then error(err,0) end
  depend(file.public.file);depend(file.token);depend(file.public.sha256)
  depend(string.pack("ddd",step.length,step.rate,step.channels))
end
local noteCount=0
local function parseNotes(data,len)
  local extended=data:sub(1,3)=="nc,"
  local width=extended and 22 or 20
  if extended then data=data:sub(4) end
  check(data:match("^%x+$") and #data%width==0 and len>0 and len<=100000000,"INVALID_MIDI")
  noteCount=noteCount+#data//width
  check(noteCount<=8192,"MIDI_BATCH_TOO_LARGE")
  local notes,ends={},{}
  for j=1,#data,width do
    local function val(k,n) return tonumber(data:sub(j+k,j+k+n-1),16) end
    local pos,dur,pitch,vel=val(0,8),val(8,8),val(16,2),val(18,2)
    local ch=extended and val(20,2)-1 or 0
    check(pos+dur<=len and dur>0 and pitch<128 and vel>0 and vel<128 and ch>=0 and ch<16,"INVALID_NOTE")
    notes[#notes+1]={pos=pos,finish=pos+dur,pitch=pitch,vel=vel,ch=ch,order=j}
  end
  table.sort(notes,function(x,y) return x.pos<y.pos or x.pos==y.pos and x.order<y.order end)
  for _,n in ipairs(notes) do
    local lane=n.ch*128+n.pitch
    check(n.pos>=(ends[lane] or 0),"NOTE_OVERLAP")
    ends[lane]=n.finish
  end
  return notes
end

-- One scan per preflight, including inactive takes. Retain only pool IDs
-- and their owners, never event chunks or a cache across Actions.
local pools,owners
local function indexMidiPools()
  pools,owners={},{}
  for i=0,r.CountMediaItems(proj)-1 do
    local other=r.GetMediaItem(proj,i)
    for j=0,r.CountTakes(other)-1 do
      if r.TakeIsMIDI(r.GetTake(other,j)) then
        local ok,s=r.GetItemStateChunk(other,"",false)
        check(ok,"SHARED_MIDI_SOURCE")
        for guid in s:gmatch("\n%s*POOLEDEVTS%s+({[%x%-]+})") do
          local pool=guid:upper()
          pools[other]=pools[other]==nil and pool or false
          owners[pool]=owners[pool]==nil and other or false
        end
        break
      end
    end
  end
end
local function checkMidiSource(it,take)
  check(r.TakeIsMIDI(take) and r.GetMediaSourceFileName(r.GetMediaItemTake_Source(take),"")=="" and
    r.GetMediaItemTakeInfo_Value(take,"D_STARTOFFS")==0 and
    r.GetMediaItemTakeInfo_Value(take,"D_PLAYRATE")==1,"UNSUPPORTED_MIDI_SOURCE")
  if not pools then indexMidiPools() end
  local pool=pools[it]
  check(pool,"UNSUPPORTED_MIDI_SOURCE")
  check(owners[pool]==it,"SHARED_MIDI_SOURCE")
  return pool
end
local ccCount=0
local function midiOptions(body,step,item,len)
  local rest,pitch,raw=body:match("^(.*),cc,([%d%-]+),([%x%-]+)$")
  if not rest then return body,"" end
  local before=step.before
  check(not before or before.kind=="midi","NOT_MIDI")
  local detail=""
  if pitch~="-" then
    pitch=tonumber(pitch)
    check(pitch and pitch>=-127 and pitch<=127,"INVALID_TRANSPOSE")
    if not before or pitch~=before.transpose_semitones then
      step.pitch,item.transpose_semitones=pitch,pitch
      detail=string.format(" · 片段移调 %+d 半音",pitch)
    end
  end
  if raw=="-" then return rest,detail end
  check(raw:match("^%x+$") and #raw%14==0,"INVALID_CC")
  ccCount=ccCount+#raw//14
  check(ccCount<=4096,"CC_BATCH_TOO_LARGE")
  local events,byKey=array(),{}
  for i=1,#raw,14 do
    local tick,ch,cc,v=string.unpack(">I4BBB",(raw:sub(i,i+13):gsub("%x%x",function(h)
      return string.char(tonumber(h,16)) end)))
    check(tick<len and ch<16 and cc<120 and (v<128 or (before and v==255)),"INVALID_CC")
    local key=(tick*16+ch)*128+cc
    check(not byKey[key],"DUPLICATE_CC")
    local event={tick=tick,channel=ch+1,controller=cc}
    if v==255 then event.remove=true else event.value=v end
    byKey[key]=event;events[#events+1]=event
  end
  if before then
    check(not before.looped,"UNSUPPORTED_MIDI_SOURCE")
    checkMidiSource(step.it,step.take)
    depend(before.start_tick);depend(len)
    eachCC(step.take,before,function(e,j,original)
      local change=byKey[(e.tick*16+e.channel-1)*128+e.controller]
      if change then
        check(not change.existing and math.abs(original-e.tick)<1e-5,"AMBIGUOUS_CC")
        change.existing=j;change.old=e.value
      end
    end)
  end
  local changed=array()
  local removed,lanes=0,{}
  for _,e in ipairs(events) do
    if e.old~=e.value then
      if e.remove then removed=removed+1 end
      changed[#changed+1]=e
      lanes[e.controller]=true
    end
  end
  if #changed>0 then
    step.cc=changed;item.cc_changes=#changed;item.cc_removed=removed
    local controllers=array()
    for c=0,119 do if lanes[c] then controllers[#controllers+1]=c end end
    item.controllers=controllers
    local list=table.concat(controllers,",",1,math.min(#controllers,6))..(#controllers>6 and "…" or "")
    detail=detail..string.format(" · CC %s 写入 %d，删除 %d",list,#changed-removed,removed)
  end
  return rest,detail
end
-- Keep live values as well as the serialized version. A later setter must
-- not adopt a user's change to either a pending field or a retained one.
function audioEdit.facts(it,take)
  local facts={}
  for _,key in ipairs({"D_POSITION","D_LENGTH","D_VOL","B_MUTE","D_SNAPOFFSET","B_LOOPSRC",
      "D_FADEINLEN","D_FADEOUTLEN","D_FADEINLEN_AUTO","D_FADEOUTLEN_AUTO",
      "C_FADEINSHAPE","C_FADEOUTSHAPE","D_FADEINDIR","D_FADEOUTDIR"}) do
    facts[key]=r.GetMediaItemInfo_Value(it,key)
  end
  if not take then return facts end
  for _,key in ipairs({"D_STARTOFFS","D_PLAYRATE","B_PPITCH","D_PITCH","I_PITCHMODE","I_CHANMODE","D_PAN","D_VOL"}) do
    facts["take."..key]=r.GetMediaItemTakeInfo_Value(take,key)
  end
  local ok,name=r.GetSetMediaItemTakeInfo_String(take,"P_NAME","",false)
  check(ok,"ITEM_UNAVAILABLE")
  facts.name=name
  return facts
end
function audioEdit.source(step)
  local src=step.audio.source
  check(src,"SOURCE_UNAVAILABLE")
  check(r.GetMediaSourceType(src,"")=="WAVE","UNSUPPORTED_AUDIO_SOURCE")
  local path=r.GetMediaSourceFileName(src,"")
  local wav,why=sampler.mediaSource(path)
  check(wav,why)
  local info=wav.public
  local len,qn=r.GetMediaSourceLength(src)
  check(not qn and len*1000==step.before.source_length_ms and math.abs(len-info.frames/info.sample_rate_hz)<1e-10
    and r.GetMediaSourceSampleRate(src)==info.sample_rate_hz and r.GetMediaSourceNumChannels(src)==info.channels,
    "SOURCE_CHANGED")
  return wav.token..info.sha256
end
function audioEdit.plan(step,item,field,offset,rate,fadeIn,fadeOut)
  local before=step.before
  check(not before.looped and before.stretch_markers==0 and
    before.auto_fade_in_ms==0 and before.auto_fade_out_ms==0,"UNSUPPORTED_AUDIO_SOURCE")
  step.audio.proof=audioEdit.source(step)
  depend(step.audio.proof)
  depend(string.pack("dddd",before.source_offset_ms,before.play_rate,before.fade_in_ms,before.fade_out_ms))
  local function option(bits,key,host,label,unit,isTake)
    if bits=="-" then return before[key] end
    local value=unpackValue(bits)
    item[key]=value
    field(host,unit=="ms" and value/1000 or value,label..string.format("%.15g",value)..unit,isTake)
    return value
  end
  local length=item.length_ms or before.length_ms
  offset=option(offset,"source_offset_ms","D_STARTOFFS","源起点 ","ms",true)
  rate=option(rate,"play_rate","D_PLAYRATE",before.preserve_pitch and "保调速率 " or "不保调速率 ","×",true)
  fadeIn=option(fadeIn,"fade_in_ms","D_FADEINLEN","淡入 ","ms")
  fadeOut=option(fadeOut,"fade_out_ms","D_FADEOUTLEN","淡出 ","ms")
  check(offset>=0 and rate>=.01 and rate<=100 and offset+length*rate<=before.source_length_ms+1e-7,
    "INVALID_SOURCE_BOUNDS")
  check(fadeIn>=0 and fadeOut>=0 and fadeIn+fadeOut<=length+1e-7,"INVALID_FADE_BOUNDS")
end
local function planEdit(spec)
  local kind,id,version,data=spec:match("^([eE]),([%w_]+),(%x+),(.+)$")
  check(kind and not seen[id],"DUPLICATE_OPERATION")
  seen[id]=true
  local it=findItem(id)
  local before,chunkSize,controls=itemInfo(it)
  check(before.item_version==version,"ITEM_CHANGED")
  check(not before.locked and r.CountTakes(it)==1 and r.GetMediaItemInfo_Value(it,"I_GROUPID")==0,
        "PROTECTED_ITEM")
  local take=r.GetActiveTake(it)
  local o=target(before.track_ref)
  local step={dst=o,it=it,take=take,before=before,fields={}}
  local item={item_ref=id,before=before}
  depend(version)
  local track,title=caption(o),encode(before.name,id)
  -- A strong left-to-right unit separates both labels and anchors the
  -- timestamp even when both names read right-to-left and contain digits.
  local summary=eventBatch and track..string.format(" · ms=%.3f / ",before.start_ms)..title
    or track.." / "..title..string.format(" · %.3f ms",before.start_ms)
  local event,snapshot,edits=data:match("^(%a+),(m%x+),(%x+)$")
  local insert
  if not event then
    event,snapshot,insert,edits=data:match("^(bend),(m%x+),pb,(%x+),([%x%-]+)$")
    if edits=="-" then edits="" end
  end
  if kind=="e" and snapshot then
    if event=="bend" then
      check(#snapshot==17 and #edits%38==0 and not edits:find("-",1,true)
        and (not insert or #insert%24==0),"INVALID_BEND")
      ccCount=ccCount+#edits//38+(insert and #insert//24 or 0)
      check(ccCount<=4096,"CC_BATCH_TOO_LARGE")
      item.op="item.edit_pitch_bend"
    else
      check(event=="notes" and #snapshot==17 and #edits%36==0,"INVALID_NOTE")
      noteCount=noteCount+#edits//36
      check(noteCount<=8192,"MIDI_BATCH_TOO_LARGE")
      item.op="item.edit_notes"
    end
    check(before.kind=="midi" and not before.looped,"UNSUPPORTED_MIDI_SOURCE")
  elseif kind=="E" then
    check(before.kind=="midi" and not before.looped and before.note_count<=8192,
          "UNSUPPORTED_MIDI_SOURCE")
    step.qn=r.TimeMap2_timeToQN(proj,before.start_ms/1000)
    step.notes=parseNotes(data,before.length_ticks)
    depend(step.qn);depend(before.length_ticks)
    item.op,item.note_count="item.replace_midi",#step.notes
    summary=summary..string.format(" · 替换全部音符 %d → %d，保留 CC",before.note_count,#step.notes)
  else
    local options
    local basic,offset,rate,fadeIn,fadeOut=data:match("^(.-),audio,([%x%-]+),([%x%-]+),([%x%-]+),([%x%-]+)$")
    if basic then
      check(before.kind=="audio" and not basic:find(",cc,",1,true),"UNSUPPORTED_AUDIO_SOURCE")
      data=basic
    end
    data,options=midiOptions(data,step,item,before.length_ticks)
    summary=summary..options
    local pos,len,mute,level,name=data:match("^([%d%-]+),([%d%-]+),([01%-]),([%x%-]+),([%x%-]+)$")
    check(pos,"BAD_QUERY")
    local function field(key,value,label,isTake)
      local old=isTake and r.GetMediaItemTakeInfo_Value(take,key) or r.GetMediaItemInfo_Value(it,key)
      if math.abs(old-value)>1e-10 then
        step.fields[#step.fields+1]={key=key,old=old,value=value,isTake=isTake}
        summary=summary.." · "..label
      end
    end
    item.op="item.edit"
    if pos~="-" or len~="-" then
      check(not step.cc,"CC_REQUIRES_FIXED_BOUNDS")
      local start=pos=="-" and before.start_ms or tonumber(pos)
      local duration=len=="-" and before.length_ms or tonumber(len)
      check(start and start>=0 and duration and duration>0 and duration<=before.length_ms+1e-7,"INVALID_ITEM_BOUNDS")
      clipSpace(o,start/1000,(start+duration)/1000,it)
      field("D_POSITION",start/1000,"移动至 "..start.." ms")
      field("D_LENGTH",duration/1000,"裁短至 "..duration.." ms")
      item.start_ms,item.length_ms=start,duration
    end
    if mute~="-" then
      item.muted=mute=="1"
      field("B_MUTE",tonumber(mute),item.muted and "静音" or "解除静音")
    end
    if level~="-" then
      item.gain_db=unpackValue(level)
      check(item.gain_db>=-96 and item.gain_db<=12,"INVALID_GAIN")
      field("D_VOL",10^(item.gain_db/20),string.format("%.3f dB",item.gain_db))
    end
    if name~="-" then
      item.name=decode(name)
      check(safe(before.name) and before.name~="[hidden]","BAD_NAME")
      if item.name~=before.name then step.name=item.name;summary=summary.." · 改名 "..encode(item.name) end
    end
    if before.kind=="audio" then
      local ok,guid=r.GetSetMediaItemTakeInfo_String(take,"GUID","",false)
      check(ok and guid~="","ITEM_UNAVAILABLE")
      step.audio={guid=guid,source=r.GetMediaItemTake_Source(take),facts=audioEdit.facts(it,take)}
      depend(guid)
    end
    if basic then
      if not item.start_ms then
        clipSpace(o,before.start_ms/1000,(before.start_ms+before.length_ms)/1000,it)
      end
      step.audio.start=(item.start_ms or before.start_ms)/1000
      step.audio.finish=step.audio.start+(item.length_ms or before.length_ms)/1000
      audioEdit.plan(step,item,field,offset,rate,fadeIn,fadeOut)
      if #step.fields==0 and not step.name then
        step.post,step.operation=version,result.operation_index
        audioEdit.satisfied[#audioEdit.satisfied+1]=step
      end
    end
    if #step.fields==0 and not step.name and not step.cc and not step.pitch then skipped[#skipped+1]=result.operation_index;return end
  end
  if edits or step.notes or step.cc then
    step.pool=checkMidiSource(it,take)
    local raw,stamp,guid,origin,limit=noteIO.capture(take,before,event=="bend")
    depend(stamp)
    step.takeGuid=guid
    local expected
    if edits then
      if event=="bend" then
        check(stamp==snapshot,"STALE_BEND")
        expected,step.counts,step.briefEvent=noteIO.editBends(before,raw,edits,insert,origin,limit,chunkSize,controls)
      else
        check(stamp==snapshot,"STALE_NOTE")
        expected,step.counts,step.briefEvent=noteIO.edits(take,before,raw,edits)
      end
      if raw==expected then skipped[#skipped+1]=result.operation_index;return end
      for k,v in pairs(step.counts) do item[k]=v end
      if event=="bend" then
        summary=summary..string.format(" · 弯音修改 %d",item.bends_updated)
        if insert then summary=summary..string.format("，插入 %d",item.bends_inserted) end
      else
        item.note_count=before.note_count+item.notes_inserted-item.notes_removed
        step.noteCount=item.note_count
        summary=summary..string.format(" · 音符修改 %d，插入 %d，移除 %d",
          item.notes_updated,item.notes_inserted,item.notes_removed)
      end
      summary=summary.." · "..item.event_summary
    elseif step.notes then
      item.event_summary,step.briefEvent=noteIO.wholeNotes(item,spec,step.notes,raw)
      step.counts={event_summary=item.event_summary}
      summary=summary.." · "..item.event_summary
    elseif step.cc then
      local start=r.TimeMap2_timeToQN(proj,before.start_ms/1000)
      expected=noteIO.controllers(take,start,raw,step.cc)
    end
    -- No event buffers in a proposal, a receipt or a later request.
    if op=="commit" then step.raw,step.expected=raw,expected end
  elseif before.kind=="midi" then
    -- Take-local settings do not require permission to rewrite events.
    -- Keep their identity guard even when all supplied CCs were unchanged.
    local ok,guid=r.GetSetMediaItemTakeInfo_String(take,"GUID","",false)
    check(ok and guid~="","MIDI_UNAVAILABLE")
    step.takeGuid=guid
    depend(guid)
  end
  add("edit",item,summary,step)
end
local function planInsert(spec)
  local kind,id,body=spec:match("^([xwM]),([%w_]+),(.+)$")
  check(kind,"BAD_QUERY")
  local o=target(id)
  if kind=="x" then
    local token,spec=body:match("^(v_%x+),sample,(.+)$")
    body=token or body
    local entry
    if not stock[body] then
      check(body:match("^v_%x+$"),"UNSUPPORTED_FX")
      entry=installedFX().byRef[body]
      check(entry,"STALE_PLUGIN")
      check(not entry.row.ambiguous,"AMBIGUOUS_PLUGIN")
      check(safe(entry.row.name),"UNSAFE_PLUGIN_NAME")
      depend(entry.row.name);depend(entry.ident)
    end
    if not o.fxCount then
      o.fxCount=o.new and 0 or r.TrackFX_GetCount(o.t)
      depend(o.fxCount)
      for j=0,o.fxCount-1 do depend(r.TrackFX_GetFXGUID(o.t,j)) end
    end
    result.unchanged[2]=nil
    local name=entry and entry.row.name or body
    local item={op="fx.add",track_ref=id,plugin=name,plugin_ref=entry and body,position=o.fxCount+1}
    local step={dst=o,plugin=name,entry=entry,index=o.fxCount}
    local detail="追加 "..encode(name).." 至 "..caption(o)
    if spec then
      local text
      step.sample,item.sample,text=sampler.plan(nil,nil,entry,spec,decode,depend)
      detail=detail.." / "..text
    end
    add("append_fx",item,detail,step)
    o.fxCount=o.fxCount+1
    return
  end
  local step={dst=o}
  local item={track_ref=id}
  local detail
  if kind=="w" then
    local ms,hex=body:match("^(%d+),(%x+)$")
    check(ms,"BAD_QUERY")
    step.start=tonumber(ms)/1000
    inspectWav(step,decode(hex))
    item.op,item.file,item.sha256="item.insert_audio",step.media.public.file,step.media.public.sha256
    detail="插入 Media/"..item.file.." [SHA-256 "..item.sha256.."]"
  else
    local options
    body,options=midiOptions(body,step,item,tonumber(body:match("^%d+,(%d+),")) or 0)
    local tick,len,hex,data=body:match("^(%d+),(%d+),(%x+),(.+)$")
    local insert
    if not tick then tick,len,insert,hex,data=body:match("^(%d+),(%d+),pb,(%x+),(%x+),(.+)$") end
    tick,len=tonumber(tick),tonumber(len)
    check(tick and tick<=100000000 and len>0 and len<=100000000,"INVALID_MIDI")
    step.name=decode(hex)
    step.qn=tick/960
    step.lengthTicks=len
    step.start=r.TimeMap2_QNToTime(proj,step.qn)
    step.length=r.TimeMap2_QNToTime(proj,(tick+len)/960)-step.start
    step.notes=parseNotes(data,len)
    item.op,item.name,item.note_count="item.insert_midi",step.name,#step.notes
    detail=string.format("插入 MIDI %s · %d 音符",encode(step.name),#step.notes)..options
    if insert then
      step.bends=noteIO.bendPoints(insert,len)
      ccCount=ccCount+#step.bends
      check(ccCount<=4096,"CC_BATCH_TOO_LARGE")
      item.bends_inserted=#step.bends
      detail=detail..string.format(" · 插入弯音 %d",item.bends_inserted)
    end
    item.event_summary,step.briefEvent=noteIO.wholeNotes(item,spec,step.notes,nil,step.bends)
    step.counts={bends_inserted=item.bends_inserted,event_summary=item.event_summary}
    detail=detail.." · "..item.event_summary
  end
  clipSpace(o,step.start,step.start+step.length)
  item.start_seconds,item.length_seconds=step.start,step.length
  add("clip",item,string.format("%s · %.3f s + %.3f s → %s",detail,step.start,step.length,caption(o)),step)
end

-- Removal has the same review, proof and native undo boundary as creation.
-- A homogeneous batch avoids hidden cascades (e.g. a track and its own FX).
local function planRemoval(spec)
  check(not scope and not renderCopy and r.GetPlayState()==0,"STOP_REQUIRED")
  local kind,id,tail=spec:match("^d,(%a+),([%w_]+)(.*)$")
  check(kind,"BAD_QUERY")
  if not seen.removal then
    for j=first,#a do
      check(a[j]:match("^d,(%a+),")==kind,"SEPARATE_DELETE_BATCH")
    end
    seen.removal=true
    notes[#notes+1]="删除操作 · 共 "..(#a-first+1).." 项 · 可在 REAPER 中一次撤销，不删除磁盘文件。"
    result.unchanged=array()
  end
  local function unique(k)
    check(not seen[k],"DUPLICATE_OPERATION")
    seen[k]=true
  end
  local function stamp(o)
    if o.stamped then return end
    local ok,s=r.GetTrackStateChunk(o.t,"",false)
    check(ok and #s>0 and #s<=4*1024*1024,"SNAPSHOT_UNAVAILABLE")
    s=s:gsub("\n%s*SEL [^\n]*",""):gsub("\n%s*LASTSEL [^\n]*","")
    depend(string.format("%016x",fold(5381,s)))
    o.stamped=true
  end
  local o,row,detail,erase
  if kind=="region" then
    local num,ms=tonumber(id),unpackValue(tail:match("^,(%x+)$"))
    check(num and num>=0 and num%1==0,"BAD_QUERY")
    unique("region:"..num)
    local function locate()
      local found
      for j=0,r.CountProjectMarkers(proj)-1 do
        local ok,isRegion,s,e,name,index,color=r.EnumProjectMarkers3(proj,j)
        check(ok>0,"MARKER_UNAVAILABLE")
        if isRegion and index==num then
          check(not found,"AMBIGUOUS_REGION")
          check(safe(name) and math.abs(s*1000-ms)<.00001,"REGION_CHANGED")
          found={op="region.delete",number=num,start_ms=s*1000,end_ms=e*1000,name=name,color=color}
        end
      end
      return found
    end
    row=locate()
    check(row,"STALE_REGION")
    depend(row.name);depend(row.start_ms);depend(row.end_ms);depend(row.color)
    detail=string.format("区域 #%d %s · %.3f 至 %.3f 秒",num,encode(row.name),ms/1000,row.end_ms/1000)
    erase=function()
      local current=locate()
      check(current and current.name==row.name and current.end_ms==row.end_ms,"REGION_CHANGED")
      return r.DeleteProjectMarker(proj,num,true) and not locate() and row
    end
  elseif kind=="item" then
    unique(id)
    local it=findItem(id)
    row=itemInfo(it)
    check(row.item_version==tail:match("^,(%x+)$"),"ITEM_CHANGED")
    check(not row.locked and r.CountTakes(it)==1 and r.GetMediaItemInfo_Value(it,"I_GROUPID")==0,
          "PROTECTED_ITEM")
    check(safe(row.name),"UNSAFE_ITEM_NAME")
    o=target(row.track_ref)
    row.op="item.delete"
    depend(id);depend(row.item_version)
    detail=string.format("片段 %s · %.3f 秒 · %s",encode(row.name),row.start_ms/1000,caption(o))
    erase=function()
      check(r.ValidatePtr2(proj,it,"MediaItem*") and itemRef(it)==id and itemVersion(it)==row.item_version,
            "ITEM_CHANGED")
      return r.DeleteTrackMediaItem(o.t,it) and not r.ValidatePtr2(proj,it,"MediaItem*") and row
    end
  elseif kind=="fx" and tail=="" then
    unique(id)
    o=target(id:match("^(t_%x+_%x+)_fx_%x+$"))
    local n=resolveFx(o.t,id)
    check(n.parent.idx==-1 and not n.kids and n.kind=="fx" and safe(n.sampleTitle or n.name),"PROTECTED_FX")
    stamp(o)
    row={op="fx.delete",fx_ref=id,name=n.name,track_ref=o.id}
    detail="插件 "..encode(n.name).." 及其自动化 · "..caption(o)
    local function locate()
      for j=0,r.TrackFX_GetCount(o.t)-1 do
        if r.TrackFX_GetFXGUID(o.t,j)==n.id then return j end
      end
    end
    erase=function()
      local index=locate()
      return index and r.TrackFX_Delete(o.t,index) and not locate() and row
    end
  elseif kind=="track" and tail=="" then
    unique(id)
    o=target(id)
    local t=o.t
    check(not r.GetParentTrack(t) and number(t,"I_FOLDERDEPTH")==0,"FOLDER_TRACK_PROTECTED")
    stamp(o)
    row={op="track.delete",track_ref=id,name=o.display,items=r.CountTrackMediaItems(t),
         fx=r.TrackFX_GetCount(t),sends=r.GetTrackNumSends(t,0),receives=r.GetTrackNumSends(t,-1)}
    check(r.GetTrackNumSends(t,1)==0 and r.TrackFX_GetRecCount(t)==0 and number(t,"I_RECARM")==0,
          "PROTECTED_TRACK")
    for j=0,row.items-1 do
      local it=r.GetTrackMediaItem(t,j)
      check(r.GetMediaItemInfo_Value(it,"C_LOCK")&1==0 and r.GetMediaItemInfo_Value(it,"I_GROUPID")==0,
            "PROTECTED_ITEM")
    end
    -- REAPER stores outgoing sends in the receiving track's state.
    for j=0,row.sends-1 do
      local dest=r.GetTrackSendInfo_Value(t,0,j,"P_DESTTRACK")
      check(dest and r.ValidatePtr2(proj,dest,"MediaTrack*"),"ROUTE_UNAVAILABLE")
      stamp(target(ref(dest)))
    end
    detail=string.format("轨道 %s 及全部内容 · %d 片段 / %d FX / %d 发送 / %d 接收",
                         caption(o),row.items,row.fx,row.sends,row.receives)
    erase=function()
      local before=r.CountTracks(proj)
      r.DeleteTrack(t)
      o.removed=not r.ValidatePtr2(proj,t,"MediaTrack*")
      return o.removed and r.CountTracks(proj)==before-1 and row
    end
  elseif kind=="send" then
    local did,a,b=tail:match("^,([%w_]+),(%d+),(%d+)$")
    a,b=tonumber(a),tonumber(b)
    check(a and a<=127 and b<=127 and a%2==1 and b%2==1,"BAD_QUERY")
    unique(id..":"..did..":"..a..":"..b)
    o=target(id)
    local dst=target(did)
    stamp(dst)
    -- Re-resolve after every erase. Only the returned row counts against
    -- the reply budget, never the internal scans or read-back checks.
    local function locate()
      local index
      for j=0,r.GetTrackNumSends(o.t,0)-1 do
        local peer=r.GetTrackSendInfo_Value(o.t,0,j,"P_DESTTRACK")
        check(peer,"ROUTE_UNAVAILABLE")
        if peer==dst.t then
          local from,n,to,m=reader.channels(r.GetTrackSendInfo_Value(o.t,0,j,"I_SRCCHAN"),
                                            r.GetTrackSendInfo_Value(o.t,0,j,"I_DSTCHAN"))
          if from==a and to==b then
            check(not index and n==2 and m==2,"AMBIGUOUS_SEND")
            index=j
          end
        end
      end
      return index
    end
    local idx=locate()
    check(idx,"STALE_SEND")
    local send=route(o.t,0,idx)
    row={op="routing.remove_send",source_ref=id,destination_ref=did,send=send}
    detail=string.format("发送 %s %s → %s %s · %s%s",caption(o),reader.pairName(a-1),
      caption(dst),reader.pairName(b-1),send.mode,send.midi_enabled and " 含 MIDI" or "")
    erase=function()
      local index=locate()
      return index and r.RemoveTrackSend(o.t,0,index) and not locate() and row
    end
  else check(false,"BAD_QUERY") end
  add("remove",row,"删除"..detail,{dst=o,erase=erase})
end

local creates,gains=0,0
local newTracks,folders={},false
for k=first,#a do
  local i=k-first+1
  result.operation_index=i
  local spec=a[k]
  local cid,cname=spec:match("^c,(local_[%w_]+),(%x+)$")
  local rgb,parent
  if not cid then
    cid,cname,rgb,parent=spec:match("^c,(local_[%w_]+),(%x+),([%x%-]+),([%w_%-]+)$")
    if rgb=="-" then rgb=nil end
    if parent=="-" then parent=nil end
    check(not rgb or (#rgb==6 and rgb:match("^%x+$")),"BAD_COLOR")
  end
  local nid,nname=spec:match("^n,([%w_]+),(%x+)$")
  local sid,did,f,d,expand=spec:match("^s,([%w_]+),([%w_]+),(%d+),(%d+),([01])$")
  local editBits
  local sendDb,mode,midi=0,0,false
  if spec:sub(1,2)=="S," then
    check(not scope,"UNSUPPORTED_SCOPE_OPERATION")
    sid,did,f,d,editBits=spec:match("^S,([%w_]+),([%w_]+),(%d+),(%d+),(%x+)$")
    check(sid,"BAD_QUERY")
    sendDb=unpackValue(editBits)
    check(sendDb>=-60 and sendDb<=0,"INVALID_GAIN")
  elseif not sid and spec:sub(1,2)=="s," then
    local bits
    sid,did,f,d,expand,bits=spec:match("^s,([%w_]+),([%w_]+),(%d+),(%d+),([01]),(%x+)$")
    if not sid then
      sid,did,f,d,expand,bits,mode,midi=spec:match("^s,([%w_]+),([%w_]+),(%d+),(%d+),([01]),(%x+),([013]),([01])$")
      mode,midi=tonumber(mode),midi=="1"
    end
    check(sid,"BAD_QUERY")
    sendDb=unpackValue(bits)
    check(sendDb>=-60 and sendDb<=0,"INVALID_GAIN")
  end
  local bid,flag=spec:match("^b,([%w_]+),([01])$")
  local fid,param,bits=spec:match("^p,([%w_]+),([%w_]+),([%x,]+)$")
  local uid,up,ud=spec:match("^u,([%w_]+),([%w_]+),(%x+)$")
  local gid,gain=spec:match("^[gG],([%w_]+),([%x,]+)$")
  if native then check(gid or fid or uid or bid or nid,"UNSUPPORTED_RENDER_OPERATION")
  elseif scope and scope.render then check(nid or (gid and gains<4),"RENDER_REQUIRES_GAINS") end
  if spec:match("^d,") then
    planRemoval(spec)
  elseif spec:match("^y,") then
    filePlan(spec)
  elseif spec:match("^[jzt],") then
    projectStep(spec)
  elseif spec:match("^[aA],") then
    local ok,why=pcall(planEnvelope,spec)
    if not ok then
      if type(why)=="table" then why.operation_index=i end
      error(why,0)
    end
  elseif spec:match("^[eE],") then
    check(not scope,"UNSUPPORTED_SCOPE_OPERATION")
    local ok,why=pcall(planEdit,spec)
    if not ok then
      if type(why)=="table" then why.operation_index=i end
      error(why,0)
    end
  elseif spec:match("^copy,") or spec:match("^preset,") then
    check(not scope,"UNSUPPORTED_SCOPE_OPERATION")
    planState(spec)
  elseif spec:match("^sample,") then
    check(not scope,"UNSUPPORTED_SCOPE_OPERATION")
    planSample(i,spec)
  elseif spec:match("^[xwM],") then
    check(not scope,"UNSUPPORTED_SCOPE_OPERATION")
    planInsert(spec)
  elseif gid then
    if native and native.position=="post_fx" and native.track_ref==gid then
      return reject("POST_FX_EXCLUDES_FADER")
    end
    gains=gains+1
    if spec:sub(1,1)=="G" then planGain(i,gid,unpackValue(gain))
    else planGain(i,gid,nil,bounded(i,gain,"delta_db",-12,6)) end
  elseif bid then
    planFx(i,bid,nil,flag=="1")
  elseif uid then
    planFx(i,uid,up,nil,nil,decode(ud))
  elseif fid then
    planFx(i,fid,param,bounded(i,bits,"normalized",0,1))
  elseif cid then
    check(#cid<=46 and not objects[cid],"DUPLICATE_LOCAL_REF")
    if creates==0 then
      local depth=0
      for j=0,count-1 do depth=depth+number(r.GetTrack(proj,j),"I_FOLDERDEPTH") end
      check(depth==0,"OPEN_FOLDER_AT_END")
    end
    creates=creates+1
    local name=decode(cname)
    local o={id=cid,t={},name=name,display=name,n=2,new=true,
             row={track_ref=cid,name=name,number=count+creates}}
    objects[cid],byTrack[o.t],graph.virtual[o.t]=o,o,true
    o.rgb=rgb
    if parent then
      folders=true
      local ancestor=newTracks[creates-1]
      while ancestor and ancestor.id~=parent do ancestor=ancestor.folder end
      check(ancestor,"INVALID_FOLDER_PARENT")
      o.folder=ancestor
    end
    o.depth=o.folder and o.folder.depth+1 or 0
    newTracks[creates]=o
    add("create",{op="track.create",local_ref=cid,name=name,position="end",channels=2,
      color_rgb=rgb,parent_local_ref=parent},
      "在工程末尾新增双声道轨道 "..caption(o)..(parent and " → "..parent or "")..
      (rgb and "  #"..rgb or ""),{dst=o,name=name})
  elseif nid then
    local o=target(nid)
    check(not o.renamed,"DUPLICATE_RENAME")
    local name=decode(nname)
    o.renamed=true
    depend(o.name==name)
    if o.name==name then
      skipped[#skipped+1]=i
    else
      add("rename",{op="track.rename",target=nid,before=o.name,after=name},
        "改名 "..caption(o).." → "..encode(name),{dst=o,before=o.name,name=name})
      o.name,o.display=name,name
    end
  elseif spec:match("^h,") then
    check(not scope,"UNSUPPORTED_SCOPE_OPERATION")
    local id,on=spec:match("^h,([%w_]+),([01])$")
    check(id,"BAD_QUERY")
    local src=target(id)
    check(not src.mainEdit,"DUPLICATE_OPERATION")
    src.mainEdit=true
    local before=src.new and 1 or number(src.t,"B_MAINSEND")
    local after=tonumber(on)
    depend(before)
    local parent=not src.new and r.GetParentTrack(src.t)
    if parent and after==1 then
      check(not reader.feedbackPath(src.t,parent,number,graph),"FEEDBACK_BLOCKED")
    end
    if before==after then
      skipped[#skipped+1]=i
      satisfiedRoutes[#satisfiedRoutes+1]={kind="main",operation=i,dst=src,after=after}
    else
      -- Only subsequent steps see this change. A later disable cannot
      -- justify a feedback loop earlier in the same batch.
      graph.main[src.t]=after
      result.unchanged[1]="hardware_outputs"
      add("main",{op="routing.set_main_send",track_ref=id,parent_ref=src.row.parent_ref,
          before=before==1,enabled=after==1},
          caption(src)..(after==1 and " 开启" or " 关闭")..(parent and "直达父轨" or "直达 Master")..
          (after==0 and "（保留显式发送，可能静音）" or ""),{dst=src,before=before,after=after})
    end
  elseif sid then
    check(sid~=did,"SAME_TRACK")
    local src,dst=target(sid),target(did)
    check(not editBits or not (src.new or dst.new),"STALE_SEND")
    local from,to=tonumber(f),tonumber(d)
    check(from>=1 and from<=127 and from%2==1 and to>=1 and to<=127 and to%2==1,"BAD_QUERY")
    local mapping=table.concat({sid,did,from,to},",")
    check(not seen[mapping],"DUPLICATE_OPERATION")
    seen[mapping]=true
    local before=capacity(dst)
    local required=reader.requiredChannels(before,to-1)
    if #a==first then
      result.source,result.destination=src.row,dst.row
      result.destination_channels={current=before,required=required}
    end
    if to>1 and not editBits then routeWarning("DETECTOR_INPUT_NOT_VERIFIED") end
    if from+1>capacity(src) then return reject("SOURCE_CHANNELS_UNAVAILABLE") end
    local reason,detail,matches=reader.sendError(src.t,dst.t,
      {srcChan=from-1,dstChan=to-1,number=number,graph=graph,exactStereo=editBits~=nil})
    if reason=="FEEDBACK BLOCKED" then
      result.conflict_path=array()
      for j,tr in ipairs(detail) do
        result.conflict_path[j]=byTrack[tr] and byTrack[tr].row or identity(tr)
      end
      return reject("FEEDBACK_BLOCKED")
    end
    depend(matches or 0)
    if editBits then
      if not matches or required>before then return reject("STALE_SEND") end
      if matches~=1 then return reject("AMBIGUOUS_SEND") end
      planSendLevel(i,src,dst,from,to,detail,editBits,sendDb)
    elseif reason then
      if not matches then return reject((reason:gsub(" ","_"))) end
      result.match_count=matches
      if matches>1 then return reject("AMBIGUOUS_SEND") end
      local ok,item=existingMatches(src.t,dst.t,detail,from,to,10^(sendDb/20),mode,midi)
      result.existing=item
      if not ok or required>before then return reject("SEND_CONFLICT") end
      skipped[#skipped+1]=i
      if #a>first then
        local values=existingSend(src,dst,detail,from,to,false)
        depend(values.id);depend(string.pack("d",values.D_VOL))
        satisfiedRoutes[#satisfiedRoutes+1]={kind="send",operation=i,src=src,dst=dst,from=from,to=to,
          id=values.id,observed=values.D_VOL,mode=mode,midi=midi,volume=10^(sendDb/20)}
      end
    else
      if required>before then
        if expand~="1" then return reject("CHANNEL_EXPANSION_REQUIRED") end
        add("expand",{target=did,field="channel_count",before=before,after=required},
          string.format("目标轨从 %d 扩展到 %d 声道。%s",before,required,caption(dst)),
          {dst=dst,before=before,after=required})
        dst.n=required
      end
      local edges=graph.edges[src.t] or {}
      edges[#edges+1]=dst.t
      graph.edges[src.t]=edges
      local send={source_ref=sid,add_audio_send_to=did,from=array(),to=array(),
                  position=sendPositions[mode],gain_db=sendDb,send_midi=midi}
      send.from[1],send.from[2],send.to[1],send.to[2]=from,from+1,to,to+1
      add("send",send,string.format("发送 %s %s → %s %s，%s，%g dB，%s",
        caption(src),reader.pairName(from-1),caption(dst),reader.pairName(to-1),
        ({[0]="推子和声像后",[1]="FX 前",[3]="FX 后、推子前"})[mode],sendDb,midi and "音频及全部 MIDI" or "仅音频"),
        {src=src,dst=dst,from=from,to=to,volume=10^(sendDb/20),mode=mode,midi=midi})
    end
  else return reject("BAD_QUERY") end
end
if folders then check(creates==#a-first+1,"FOLDERS_REQUIRE_CREATE_BATCH") end
-- Only a new audio send adds an edge. Existing level edits, satisfied
-- requests and channel expansion must not count it a second time.
for _,step in ipairs(steps) do
  if step.kind=="send" and step.mode==0 and step.src.gain then
    step.src.gain.post=step.src.gain.post+1
  end
end
for i,step in ipairs(steps) do
  if step.kind=="gain" then
    changes[i].post_fader_sends=step.post
    notes[i]=notes[i]..string.format("，推子后发送 %d 路",step.post)
  end
end
result.operation_index=nil
check(r.EnumProjects(-1,"")==proj and "r"..r.GetProjectStateChangeCount(proj)==revision,"SNAPSHOT_CHANGED")
result.writes_performed=0
if scope then
  check(listenOnly or #scope.ranges>0,"EMPTY_SCOPE")
  check(not scope.render or native or gains>0,"RENDER_REQUIRES_GAINS")
  check(not proposing or #values==#scope.ranges,"BAD_VALUES")
  if listenOnly then
    table.insert(notes,1,string.format("单次试听，授权后有效 %d 秒。仅比较，禁止写回。",scope.duration_seconds))
  else
    table.insert(notes,1,string.format("一次授权，最多 %d 轮，%d 秒。%s",scope.max_rounds,scope.duration_seconds,
      scope.delivery=="apply_selected" and "允许客户端选中一轮后一次写入全部改动（含固定项）。" or "仅比较，禁止写回。"))
  end
  if native then
    local point=native.position=="master" and "完整母带（含总线及母带 FX）" or
      (caption(objects[native.track_ref])..(native.position=="post_fx" and "  FX 后、推子前" or "  推子后"))
    table.insert(notes,2,string.format("本机临时工程副本 · %s · %d 至 %d ms · 48 kHz 双声道。",point,native.start_ms,native.end_ms))
    if native.pre_roll_ms then
      notes[2]=notes[2]..string.format("本机提前渲染 %d ms 预热，预热段不计入指标、不试听、不发送。",native.pre_roll_ms)
    end
    table.insert(notes,3,native.recipient=="mcp_client" and
      (listenOnly and "允许向本次 MCP 客户端发送此片段的 WAV。客户端可能转发给远程模型。" or
       "允许向本次 MCP 客户端发送此片段的原始与候选 WAV 用于听评。客户端可能转发给远程模型。") or
      "只返回指标，音频仅在本机试听。")
  elseif scope.render then
    table.insert(notes,2,string.format("从 %d ms 起取 %d ms，轨道 FX 前素材乘推子求和。忽略 FX、声像、路由、静音及推子自动化。停止走带后可用系统默认输出试听 A/B。",scope.render.start_ms,scope.render.duration_ms))
  else table.insert(notes,2,"仅校验参数与变更，不渲染音频。") end
elseif #steps==0 and not (checking and (#satisfiedRoutes>0 or #satisfiedGains>0 or #satisfiedFx>0
    or #satisfiedEnvelopes>0 or #audioEdit.satisfied>0)) then
  result.state="already_satisfied";return result
end
-- Length-prefixed facts, not a whole-project revision. Keep this private.
local evidence=table.concat(dependencies)
if native and #evidence>=4096 then
  -- Same byte-for-byte proof without a Lua formatter call for every byte.
  local hex={}
  for byte=0,255 do hex[string.char(byte)]=string.format("%02x",byte) end
  evidence=evidence:gsub(".",hex)
else
  evidence=evidence:gsub(".",function(c) return string.format("%02x",c:byte()) end)
end
if evidence=="" then evidence="-" end
if native then
  if renderCopy then
    expected=expected:match("^([^_]+)_")
  else
    -- Only a bounded audition may carry a serialization clock in its private
    -- proof. Ordinary file exports and project saves keep the raw guard.
    local previous=scope and (expected and expected:match("^[^_]+_([^_]+)") or "")
    local tag=renderStamp(false,previous,renderCurrent)
    renderCurrent()
    if exporting then tag=string.format("%016x",fold(fold(5381,tag),exporting)) end
    -- Private dependency marker for the host, never a caller-provided path.
    if needsRack then tag=tag.."_rack" end
    if checking and expected:match("^([^_]+)_")==evidence and expected~=evidence.."_"..tag then
      return reject("SOURCE_CHANGED")
    end
    evidence=evidence.."_"..tag
  end
end
if steps[1] and steps[1].kind=="file" and changes[1].op=="media.synthesize" then
  if renderCopy then expected=expected:match("^([^_]+)_")
  else evidence=evidence.."_"..string.format("%016x",fold(5381,exporting)) end
end
if checking and evidence~=expected then return reject("PLAN_CHANGED") end
if op=="commit" and steps[1] and steps[1].kind=="file" then
  result.state="file_ready"
  return result
end
if op=="begin" or (op=="trial" and not renderCopy) then
  result.state=op=="begin" and "authorized" or "candidate"
  return result
end
if #steps==0 and not listenOnly then result.state="already_satisfied";return result end
if op~="commit" and op~="choose" and not renderCopy then
  result.state="previewed"
  if #skipped>0 then notes[#notes+1]=string.format("已满足 %d 项，跳过。",#skipped) end
  local hasEvents=false
  for _,step in ipairs(steps) do if step.counts then hasEvents=true;break end end
  result.confirmation_text=reviewText(hasEvents or envelopeBatch)
  if (hasEvents or envelopeBatch) and labels.hasReference then
    briefTitles=function() result.confirmation_text=reviewText(op~="batch",true) end
  end
  -- A read-only preview has no plan or review window. At the response
  -- limit keep every change and point, and abbreviate duplicate prose.
  if op=="batch" and hasEvents then
    briefRead=function()
      for i,entry in ipairs(steps) do
        if entry.briefEvent then
          notes[i],changes[i].event_summary=entry.briefEvent()
        elseif entry.kind=="envelope" then
          local lane=changes[i].target
          local c=envIO.curve(#entry.after>0 and entry.after or changes[i].before or {})
          notes[i]=string.format("#%d %s [%d,%d) ms %d→%d %s",entry.dst.row.number,lane.lane,
            lane.start_ms,lane.end_ms,#entry.x.indices,#entry.after,c.curve_id or changes[i].before_curve.curve_id)
        end
      end
      -- Compact escapes cost more once escaped again inside JSON.
      result.confirmation_text=reviewText(false)
    end
  end
  if op=="prepare" or op=="verify" then proof=evidence end
  return result
end
-- A fixed, short main-thread transaction. The journal only owns objects
-- positively identified as ours. No global undo and no defer inside the block.
local title="MARINE MCP - "..(#a-first+1).." operation(s)"
local journal,verified,mapping={},array(),{}
local uncertain=false
local undoEntry
-- One cursor for the block. It is required before the first fader or
-- existing-send movement, optional when describing a failed recovery.
local function captureUndoEntry(required)
  if not renderCopy and not undoEntry and requiresGainHistory() then
    local ok,pos=pcall(r.Undo_GetCurEntry,proj)
    if ok and type(pos)=="number" and pos>=0 and pos%1==0 then undoEntry=pos end
    check(undoEntry or not required,"UNDO_UNAVAILABLE")
  end
end
local function live(o)
  check(valid(o),"STALE_TARGET")
  check(rawName(o.t)==o.currentName,"PLAN_CHANGED")
  protect(o.t)
  return o.t
end
for id,o in pairs(objects) do
  if not o.new then o.actual,o.currentName=id,rawName(o.t) end
end
local function remember(step)
  journal[#journal+1]=step
end
local function setName(o,name)
  local ok=writer.rename(o.t,name)
  check(ok and valid(o) and rawName(o.t)==name,"TRACK_NAME_FAILED")
  o.currentName=name
end
local fxEdit={}
function fxEdit.display(step,row)
  if step.display then
    local v,u=numericDisplay(row.display)
    local want,unit=numericDisplay(step.display)
    check(want==v and unit==u,"DISPLAY_READBACK_FAILED")
  end
end
function fxEdit.guard(step,skipped)
  local before,row=fxValue(step)
  -- Precision tolerance belongs to the requested target, not ownership.
  check(before==step.before,"PLAN_CHANGED")
  if step.enumMap or (row and row.discrete) then
    check(step.enumMap and row.display==step.enumBefore and row.options and
      table.concat(row.options,"\n")==step.enumMap,"PLAN_CHANGED")
  end
  if skipped then fxEdit.display(step,row) end
end
function fxEdit.target(step,idx)
  local o=step.dst
  local n=currentFx(o,step.node or step.added)
  check(not idx or n.idx==idx,"STALE_FX")
  protect(o.t)
  return n
end
function fxEdit.write(step,restore)
  local t,n=step.dst.t,fxEdit.target(step)
  local function setFx(s,value)
    if s.kind=="bypass" then return writer.fxEnabled(t,n.idx,not value) end
    return setFxParam(s,n,s.k,value)
  end
  if restore then return setFx(step,step.before) end
  remember(step)
  local ok=setFx(step,step.after)
  check(ok,"FX_WRITE_FAILED")
end
function fxEdit.verify(step,acquire)
  local actual,row,n=fxValue(step,true)
  -- An ACK alone cannot turn somebody else's first readback into ours.
  if acquire and fxEqual(actual,step.after) then step.observed=actual end
  if not acquire and step.observed~=nil then check(actual==step.observed,"FX_READBACK_FAILED") end
  if step.enumAfter then
    check(row.writable_enum and row.display==step.enumAfter,"DISPLAY_READBACK_FAILED")
  else check(fxEqual(actual,step.after),"FX_READBACK_FAILED") end
  fxEdit.display(step,row)
  local meta=fxInfo(step.dst.t,n)
  return {op=step.param and "fx.set_param" or "fx.set_bypass",
          fx_ref=step.node.ref,track_ref=step.dst.actual,bypassed=meta.bypassed,
          effective_enabled=meta.effective_enabled,parameter=row}
end
-- EnumInstalledFX may return file<component while fx_ident also has
-- {classID. Plain VST entries often acquire a component ID only on load.
local function pluginIdentity(id)
  local normalized=id:lower():gsub("\\","/")
  local path,component,class=normalized:match("^([^<]+)<(%-?%d+)(.*)$")
  if not path then return normalized end
  return path,component,class
end
local function samePlugin(expected,actual)
  local path,component,class=pluginIdentity(expected)
  local file,loaded,uid=pluginIdentity(actual)
  return path~="" and file==path and (not component or
    (component==loaded and (class=="" or class==uid)))
end
local function appendFx(t,step)
  local k=step.index
  check(r.TrackFX_GetCount(t)==k,"PLAN_CHANGED")
  local plugin=step.entry and step.plugin or (step.plugin=="ReaSynth" and "VSTi: " or "VST: ")..step.plugin.." (Cockos)"
  uncertain=true
  local pos=r.TrackFX_AddByName(t,plugin,false,-1)
  if r.TrackFX_GetCount(t)==k then uncertain=false end
  check(pos==k and r.TrackFX_GetCount(t)==k+1,"FX_INSERT_FAILED")
  step.guid=r.TrackFX_GetFXGUID(t,k)
  check(step.guid and step.guid~="","FX_INSERT_FAILED")
  remember(step)
  uncertain=false
  local ident=reader.fxGet(t,k,"fx_ident") or ""
  local path=step.entry and step.entry.ident or r.GetExePath().."/Plugins/FX/"..step.plugin..".dll"
  check(samePlugin(path,ident)
    and not r.TrackFX_GetOffline(t,k),"UNEXPECTED_FX")
  step.dst.appended=(step.dst.appended or 0)+1
  return {op="fx.add",track_ref=step.dst.actual,plugin=step.plugin,
          plugin_ref=step.entry and step.entry.row.plugin_ref,
          fx_ref=step.dst.actual.."_fx_"..step.guid:gsub("[{}%-]","")}
end
local function fillMidi(take,step)
  local function ppq(tick) return r.MIDI_GetPPQPosFromProjQN(take,step.qn+tick/960) end
  -- One packed write, including the item's original end marker. Preserve
  -- controllers, text, sysex and their relative order when replacing notes.
  local raw=step.raw or noteIO.read(take)
  local span=step.lengthTicks or step.before.length_ticks
  if step.creating then
    -- A newly returned source must still contain only its own end marker.
    -- Never treat another writer's initial notes as replaceable input.
    check(#raw==12,"ITEM_CHANGED")
    local ticks,flags,msg=string.unpack("i4Bs4",raw)
    check(ticks>0 and flags==0 and msg==string.char(176,123,0),"ITEM_CHANGED")
    local endPos=ppq(span)
    if math.abs(ticks-endPos)>.50001 then
      -- REAPER can make a sixteenth-note source for a shorter visible
      -- item. Require both the measured source length and its own PPQ map.
      local length,qn=r.GetMediaSourceLength(r.GetMediaItemTake_Source(take))
      check(qn and ticks>endPos and length==.25 and
        math.abs(ticks-r.MIDI_GetPPQPosFromProjQN(take,step.qn+length))<1e-5,"ITEM_CHANGED")
    end
    step.expected=raw
  end
  local events,expectedNotes={},{}
  local function push(time,rank,flags,msg)
    events[#events+1]={time,rank,flags,msg,#events}
  end
  local at,pos,tail=0,1
  while pos<=#raw do
    local delta,flags,msg
    delta,flags,msg,pos=string.unpack("i4Bs4",raw,pos)
    at=at+delta
    if pos>#raw and msg==string.char(176,123,0) then tail=at end
    local typ=(msg:byte() or 0)>>4
    if typ~=8 and typ~=9 then push(at,1,flags,msg) end
  end
  if step.bends then
    -- The new take supplies the PPQ map. Build one complete, ordered
    -- image, so a successful return cannot hide coalesced or moved points.
    local function point(tick,rank,flags,msg)
      local pos=noteIO.exact(take,step.qn+tick/960)
      check(pos>=0 and tail and pos<tail,"MIDI_RESOLUTION")
      push(pos,rank,flags,msg)
    end
    for _,cc in ipairs(step.cc or {}) do
      point(cc.tick,-2,0,string.char(175+cc.channel,cc.controller,cc.value))
    end
    for _,bend in ipairs(step.bends) do point(bend.at,-1,bend.flags,bend.msg) end
  end
  for _,n in ipairs(step.notes) do
    local finish=ppq(n.finish)
    local a,b=math.floor(ppq(n.pos)+.5),math.floor(finish+.5)
    -- At a half-tick the two equivalent QN expressions can round in
    -- opposite directions. Use the source's own integer boundary.
    if tail and n.finish==span and math.abs(tail-finish)<=.50001 then b=tail end
    check(a>=0 and b>a and (not tail or b<=tail),"MIDI_RESOLUTION")
    push(a,2,0,string.char(0x90+n.ch,n.pitch,n.vel))
    push(b,0,0,string.char(0x80+n.ch,n.pitch,0))
    expectedNotes[table.concat({a,b,n.ch,n.pitch,n.vel},",")]=true
  end
  table.sort(events,function(x,y)
    if x[1]~=y[1] then return x[1]<y[1] end
    if x[2]~=y[2] then return x[2]<y[2] end
    return x[5]<y[5]
  end)
  at=0
  for i,event in ipairs(events) do
    events[i]=string.pack("i4Bs4",event[1]-at,event[3],event[4])
    at=event[1]
  end
  local packet=table.concat(events)
  step.rawWritten=r.MIDI_SetAllEvts(take,packet)
  check(step.rawWritten,"MIDI_INSERT_FAILED")
  step.expected=packet
  check(noteIO.read(take)==step.expected,"MIDI_READBACK_FAILED")
  local ok,count=r.MIDI_CountEvts(take)
  check(ok and count==#step.notes,"MIDI_READBACK_FAILED")
  for i=0,count-1 do
    local found,selected,mute,a,b,ch,p,v=r.MIDI_GetNote(take,i)
    check(found and not selected and not mute,"MIDI_READBACK_FAILED")
    local key=string.format("%d,%d,%d,%d,%d",a,b,ch,p,v)
    check(expectedNotes[key],"MIDI_READBACK_FAILED")
    expectedNotes[key]=nil
  end
end
local function setMidiOptions(take,step,verify)
  if step.pitch then
    step.pitched=r.SetMediaItemTakeInfo_Value(take,"D_PITCH",step.pitch)
    check(step.pitched,"TRANSPOSE_FAILED")
    if step.creating then step.playback=step.pitch end
    check(r.GetMediaItemTakeInfo_Value(take,"D_PITCH")==step.pitch,"TRANSPOSE_FAILED")
    if step.cc then
      -- The pitch setter can hand over the take, including to a new
      -- non-active pool peer. Invalidate the index only at this boundary.
      pools=nil
      verify(step)
    end
  end
  if not step.cc then return end
  local info=itemInfo(r.GetMediaItemTake_Item(take))
  if step.before then
    check(noteIO.read(take)==step.raw,"ITEM_CHANGED")
    step.rawWritten=r.MIDI_SetAllEvts(take,step.expected)
    check(step.rawWritten,"CC_WRITE_FAILED")
    check(noteIO.read(take)==step.expected,"CC_READBACK_FAILED")
  elseif not step.bends then
    -- All new controllers, including their square flags, belong to one
    -- write. REAPER still determines the order at shared note boundaries.
    local packet=noteIO.controllers(take,step.qn,step.expected,step.cc)
    r.MIDI_DisableSort(take)
    local ok,written=pcall(function()
      verify(step)
      return r.MIDI_SetAllEvts(take,packet)
    end)
    r.MIDI_Sort(take)
    if not ok then error(written,0) end
    check(written,"CC_WRITE_FAILED")
  end
  local found={}
  eachCC(take,info,function(e)
    local key=(e.tick*16+e.channel-1)*128+e.controller
    found[key]=found[key] and -1 or e.value
  end)
  for _,e in ipairs(step.cc) do
    check(found[(e.tick*16+e.channel-1)*128+e.controller]==e.value,"CC_READBACK_FAILED")
  end
end
-- Before a new clip has a final version, its original item/take settings
-- still belong to the host. Compare them throughout insertion, including
-- failure paths. The packed stream, pitch, loop and name are checked directly.
local function creationSettings(it)
  local version,s=itemVersion(it)
  local header,source=s:match("^(.-\n%s*POOLEDEVTS [^\n]+)(.*)$")
  check(header,"MIDI_UNAVAILABLE")
  if header:find("\n%s*<SOURCE MIDI%s") then
    -- A linear bend adds this row immediately after its three event
    -- bytes. Its exact shape and placement are verified in the raw stream.
    source=source:gsub("(\n[ \t]*E %d+ e%x %x%x %x%x)\n[ \t]*ENV 1 0 0%f[\r\n]","%1")
    header=header..source:gsub("\n[ \t]*E [^\n]*","")
  end
  return header:gsub("\n[ \t]*SEL [^\n]*",""):gsub("\n[ \t]*NAME [^\n]*","",1)
    :gsub("\n[ \t]*LOOP [^\n]*","",1):gsub("(\n[ \t]*PLAYRATE %S+ %S+ )%S+","%1",1),version
end
-- These live values can change independently of a serialized state chunk.
-- Capture the actual defaults, including the take's gain and pan.
local function creationValues(it,take)
  local function get(key) return r.GetMediaItemInfo_Value(it,key) end
  local volume,mute,snap=get("D_VOL"),get("B_MUTE"),get("D_SNAPOFFSET")
  local fadeIn,fadeOut=get("D_FADEINLEN"),get("D_FADEOUTLEN")
  local autoIn,autoOut=get("D_FADEINLEN_AUTO"),get("D_FADEOUTLEN_AUTO")
  local gain,pan=r.GetMediaItemTakeInfo_Value(take,"D_VOL"),r.GetMediaItemTakeInfo_Value(take,"D_PAN")
  local channel=r.GetMediaItemTakeInfo_Value(take,"I_CHANMODE")
  local values=string.pack("dddddddddddd",get("D_POSITION"),get("D_LENGTH"),
    volume,mute,snap,fadeIn,fadeOut,autoIn,autoOut,gain,pan,channel)
  -- Non-neutral first observations may be valid defaults or a handover
  -- before the create call returned. Keep them in either case on failure.
  return values,volume==1 and mute==0 and gain==1 and pan==0 and channel==0 and snap==0
    and fadeIn==0 and fadeOut==0 and autoIn<=0 and autoOut<=0
end
-- A pending field must still be the original value. Once written, even a
-- return to the old value can indicate a handover during a compound edit.
local function editSettings(step)
  for _,f in ipairs(step.fields) do
    local expected=f.written and f.value or f.old
    check(math.abs(r.GetMediaItemInfo_Value(step.it,f.key)-expected)<1e-8,"ITEM_READBACK_FAILED")
  end
  if step.name then
    local named,name=r.GetSetMediaItemTakeInfo_String(step.take,"P_NAME","",false)
    check(named and name==(step.named and step.name or step.before.name),"ITEM_READBACK_FAILED")
  end
  if step.pitch then
    local value=r.GetMediaItemTakeInfo_Value(step.take,"D_PITCH")
    check(value==(step.pitched and step.pitch or step.before.transpose_semitones),"TRANSPOSE_FAILED")
  end
end
local function midiOwner(step)
  local it,take=step.it or step.item,step.take
  check(r.ValidatePtr2(proj,it,"MediaItem*") and r.GetMediaItemTrack(it)==step.dst.t
    and itemRef(it)==step.itemId and r.CountTakes(it)==1 and r.GetActiveTake(it)==take
    and r.GetMediaItemInfo_Value(it,"C_LOCK")&1==0 and r.GetMediaItemInfo_Value(it,"I_GROUPID")==0
    and r.TakeIsMIDI(take),"ITEM_CHANGED")
  local ok,guid=r.GetSetMediaItemTakeInfo_String(take,"GUID","",false)
  check(ok and guid==step.takeGuid,"ITEM_CHANGED")
  if step.pool then
    local loop=step.creating and step.creating.loop or 0
    check(r.GetMediaItemInfo_Value(it,"B_LOOPSRC")==loop and checkMidiSource(it,take)==step.pool,"ITEM_CHANGED")
  end
  if step.post then check(itemVersion(it)==step.post,"ITEM_CHANGED") end
  if step.before then editSettings(step) end
end
-- Recheck the result of the previous setter before the next one, including
-- while unwinding a partially completed edit. Metadata alone has no pool.
local function checkEditStage(step,raw)
  if step.pool then pools=nil end
  midiOwner(step)
  if raw then check(noteIO.read(step.take)==raw,"CC_READBACK_FAILED") end
end
local function verifyMidi(step)
  midiOwner(step)
  check(r.GetMediaItemTakeInfo_Value(step.take,"D_PITCH")==step.playback,"TRANSPOSE_FAILED")
  if step.pool then
    check(noteIO.read(step.take)==step.expected,step.cc and "CC_READBACK_FAILED" or "MIDI_READBACK_FAILED")
  end
  if step.initialValues then
    local ok,name=r.GetSetMediaItemTakeInfo_String(step.take,"P_NAME","",false)
    check(ok and name==(step.creating and step.creating.name or step.name)
      and creationValues(step.item,step.take)==step.initialValues,"ITEM_READBACK_FAILED")
    if step.creating then
      local settings,version=creationSettings(step.item)
      check(settings==step.creating.settings,"ITEM_READBACK_FAILED")
      return version
    end
  end
end
-- A clip is created in stages. Its empty item, take and attached source can
-- each survive a failed setter. Only advance the journal after reading back
-- the one expected change and checking all the fields that were left alone.
function audioEdit.ownClip(step,field,value)
  local it,c=step.item,step.clip
  check(c and r.EnumProjects(-1,"")==proj,"PROJECT_CHANGED")
  protect(nil)
  local take=c.take
  check(r.ValidatePtr2(proj,it,"MediaItem*") and r.GetMediaItemTrack(it)==live(step.dst)
    and itemRef(it)==c.id and r.CountTakes(it)==(take and 1 or 0) and r.GetActiveTake(it)==take
    and r.GetMediaItemInfo_Value(it,"C_LOCK")&1==0 and r.GetMediaItemInfo_Value(it,"I_GROUPID")==0,
    "ITEM_CHANGED")
  if take then
    check(r.ValidatePtr2(proj,take,"MediaItem_Take*") and not r.TakeIsMIDI(take)
      and r.GetTakeNumStretchMarkers(take)==0,"ITEM_CHANGED")
    local ok,guid=r.GetSetMediaItemTakeInfo_String(take,"GUID","",false)
    check(ok and guid==c.guid,"ITEM_CHANGED")
    local source=r.GetMediaItemTake_Source(take)
    check(source and source==(c.source or c.empty),"ITEM_CHANGED")
    if not c.source then
      check(r.GetMediaSourceType(source,"")=="EMPTY" and r.GetMediaSourceFileName(source,"")==""
        and not r.GetMediaSourceParent(source),"ITEM_CHANGED")
    end
  end
  local file=c.source and audioEdit.clipSource(step,c.source)
  local now=audioEdit.facts(it,take)
  if field=="item" then
    check(now.D_POSITION==0 and now.D_LENGTH==0 and now.D_VOL==1 and now.B_MUTE==0 and now.D_SNAPOFFSET==0,
      "ITEM_CHANGED")
  elseif field=="take" then
    check(now.name=="" and now["take.D_STARTOFFS"]==0 and now["take.D_PLAYRATE"]==1 and now["take.D_PITCH"]==0
      and now["take.D_VOL"]==1 and now["take.D_PAN"]==0 and now["take.I_CHANMODE"]==0,"ITEM_CHANGED")
  elseif field=="source" then
    -- Some decoders supply a take name when the empty take acquires a source.
    if now.name==step.name then field,value="name",step.name end
  end
  for key,before in pairs(c.facts) do
    if key==field then
      check(now[key]==value or ((key=="D_POSITION" or key=="D_LENGTH") and
        math.abs(now[key]-value)<1e-7),"ITEM_READBACK_FAILED")
    else check(now[key]==before,"ITEM_CHANGED") end
  end
  local version,chunk=itemVersion(it)
  if c.empty then check(r.GetMediaItemTake_Source(take)==c.empty,"ITEM_CHANGED") end
  if field then
    if c.source then
      -- Retain settings not exposed by the live fields during compound writes.
      local settings=chunk:gsub("\n[ \t]*([A-Z]+) [^\n]*",function(key)
        if key=="SEL" or key=="POSITION" or key=="LENGTH" or key=="LOOP" or
           key=="FADEIN" or key=="FADEOUT" or key=="NAME" then return "" end
      end)
      check(not c.settings or c.settings==settings,"ITEM_CHANGED")
      c.settings=settings
    end
    c.version,c.facts=version,now
  else
    check(version==c.version,"ITEM_CHANGED")
  end
  return file
end
function audioEdit.insertClip(step)
  local it=step.item
  local c={id=itemRef(it),facts={}}
  step.clip=c
  audioEdit.ownClip(step,"item")
  local take=r.AddTakeToMediaItem(it)
  check(take and r.ValidatePtr2(proj,take,"MediaItem_Take*"),"TAKE_FAILED")
  local empty=r.GetMediaItemTake_Source(take)
  local ok,guid=r.GetSetMediaItemTakeInfo_String(take,"GUID","",false)
  check(ok and guid and guid~="","TAKE_FAILED")
  -- REAPER supplies a real EMPTY source. Pin this take's placeholder until
  -- attachment, including while unwinding a decoder or setter failure.
  c.take,c.guid,c.empty=take,guid,empty
  audioEdit.ownClip(step,"take")
  local src=r.PCM_Source_CreateFromFile(step.media.path)
  check(src,"SOURCE_UNAVAILABLE")
  local ready,err=pcall(function()
    audioEdit.clipSource(step,src)
    audioEdit.ownClip(step)
  end)
  if not ready then r.PCM_Source_Destroy(src);error(err,0) end
  if not r.SetMediaItemTake_Source(take,src) or r.GetMediaItemTake_Source(take)==c.empty then
    -- Only release a decoder that demonstrably never became the take source.
    if pcall(audioEdit.ownClip,step) then r.PCM_Source_Destroy(src) end
    check(false,"SOURCE_ATTACH_FAILED")
  end
  c.source,c.empty=src,nil
  audioEdit.ownClip(step,"source")
  local function set(key,value)
    if c.facts[key]==value then return end
    check(r.SetMediaItemInfo_Value(it,key,value),"ITEM_WRITE_FAILED")
    audioEdit.ownClip(step,key,value)
  end
  set("D_POSITION",step.start)
  set("D_LENGTH",step.length)
  set("D_FADEINLEN",0)
  set("D_FADEOUTLEN",0)
  set("B_LOOPSRC",0)
  if c.facts.name~=step.name then
    check(r.GetSetMediaItemTakeInfo_String(take,"P_NAME",step.name,true),"ITEM_WRITE_FAILED")
    audioEdit.ownClip(step,"name",step.name)
  end
  r.UpdateItemInProject(it)
  local file=audioEdit.ownClip(step)
  return {op="item.insert_audio",track_ref=step.dst.actual,item_ref=c.id,item_version=c.version,
    file=file,sha256=step.media.public.sha256,name=c.facts.name,start_seconds=c.facts.D_POSITION,
    length_seconds=c.facts.D_LENGTH}
end
local function insertClip(t,step)
  local count=r.CountTrackMediaItems(t)
  if step.notes then
    uncertain=true
    step.item=r.CreateNewMIDIItemInProj(t,step.start,step.start+step.length,false)
  else
    clipSpace(step.dst,step.start,step.start+step.length,nil,true)
    local existing={}
    for i=0,count-1 do existing[r.GetTrackMediaItem(t,i)]=true end
    uncertain=true
    step.item=r.AddMediaItemToTrack(t)
    check(not existing[step.item],"ITEM_INSERT_FAILED")
  end
  local it=step.item
  if r.CountTrackMediaItems(t)==count then uncertain=false end
  check(it and r.CountTrackMediaItems(t)==count+1 and r.GetMediaItemTrack(it)==t,"ITEM_INSERT_FAILED")
  remember(step)
  uncertain=false
  local take
  if step.notes then
    take=r.GetActiveTake(it)
    check(take and r.TakeIsMIDI(take),"MIDI_INSERT_FAILED")
    step.take,step.itemId=take,itemRef(it)
    local ok,guid=r.GetSetMediaItemTakeInfo_String(take,"GUID","",false)
    check(ok and guid~="","MIDI_UNAVAILABLE")
    step.takeGuid=guid
    step.playback=r.GetMediaItemTakeInfo_Value(take,"D_PITCH")
    pools=nil
    step.pool=checkMidiSource(it,take)
    local named,initial=r.GetSetMediaItemTakeInfo_String(take,"P_NAME","",false)
    check(named and initial=="" and math.abs(r.GetMediaItemInfo_Value(it,"D_POSITION")-step.start)<1e-7
      and math.abs(r.GetMediaItemInfo_Value(it,"D_LENGTH")-step.length)<1e-7,"ITEM_CHANGED")
    step.initialValues,step.neutral=creationValues(it,take)
    step.neutral=step.neutral and step.playback==0
    step.creating={settings=creationSettings(it),name=initial,loop=r.GetMediaItemInfo_Value(it,"B_LOOPSRC")}
    midiOwner(step)
    fillMidi(take,step)
    verifyMidi(step)
    if step.pitch or step.cc then
      setMidiOptions(take,step,verifyMidi)
      if step.cc and not step.bends then step.expected=noteIO.insertedCC(take,step.qn,step.expected,step.cc) end
      verifyMidi(step)
    end
  else return audioEdit.insertClip(step) end
  check(r.SetMediaItemInfo_Value(it,"B_LOOPSRC",0),"ITEM_WRITE_FAILED")
  if step.creating then
    step.creating.loop=0
    verifyMidi(step)
  end
  check(r.GetSetMediaItemTakeInfo_String(take,"P_NAME",step.name,true),"ITEM_WRITE_FAILED")
  if step.creating then step.creating.name=step.name end
  local ok,name=r.GetSetMediaItemTakeInfo_String(take,"P_NAME","",false)
  check(ok and name==step.name and math.abs(r.GetMediaItemInfo_Value(it,"D_POSITION")-step.start)<1e-7
    and math.abs(r.GetMediaItemInfo_Value(it,"D_LENGTH")-step.length)<1e-7,"ITEM_READBACK_FAILED")
  if step.notes then
    step.post=verifyMidi(step)
    step.creating=nil
  end
  r.UpdateItemInProject(it)
  if step.notes then verifyMidi(step) end
  return {op="item.insert_midi",track_ref=step.dst.actual,
          item_ref=itemRef(it),item_version=itemVersion(it),name=name,start_seconds=step.start,length_seconds=step.length,
          note_count=step.notes and #step.notes,transpose_semitones=step.pitch,cc_changes=step.cc and #step.cc,
          bends_inserted=step.bends and #step.bends,event_summary=step.counts and step.counts.event_summary}
end
function audioEdit.check(step,bounds)
  local it,take,audio=step.it,step.take,step.audio
  check(r.EnumProjects(-1,"")==proj,"PROJECT_CHANGED")
  protect(nil)
  check(r.ValidatePtr2(proj,it,"MediaItem*") and r.GetMediaItemTrack(it)==live(step.dst)
    and itemRef(it)==step.before.item_ref and r.CountTakes(it)==1 and r.GetActiveTake(it)==take
    and r.GetMediaItemInfo_Value(it,"C_LOCK")&1==0 and r.GetMediaItemInfo_Value(it,"I_GROUPID")==0
    and r.GetTakeNumStretchMarkers(take)==step.before.stretch_markers
    and not r.TakeIsMIDI(take) and r.GetMediaItemTake_Source(take)==audio.source,"ITEM_CHANGED")
  if audio.proof then
    check(audioEdit.source(step)==audio.proof,"SOURCE_CHANGED")
    if bounds then clipSpace(step.dst,audio.start,audio.finish,it,true) end
  end
  local ok,guid=r.GetSetMediaItemTakeInfo_String(take,"GUID","",false)
  check(ok and guid==audio.guid and (not step.post or step.post==itemVersion(it)),"ITEM_CHANGED")
  local actual=audioEdit.facts(it,take)
  for _,f in ipairs(step.fields) do
    if f.written then
      local key=f.isTake and "take."..f.key or f.key
      if not f.observed and actual[key]==f.old then
        -- A reported success with no effect owns no value to undo.
        f.written=false
        check(false,"ITEM_READBACK_FAILED")
      end
      check(math.abs(actual[key]-f.value)<1e-8 and (not f.observed or actual[key]==f.observed),"ITEM_READBACK_FAILED")
      f.observed=actual[key]
      actual[key]=nil
    end
  end
  if step.named then
    if not step.nameObserved and actual.name==audio.facts.name then
      step.named=false
      check(false,"ITEM_READBACK_FAILED")
    end
    check(actual.name==step.name,"ITEM_READBACK_FAILED")
    step.nameObserved=true
    actual.name=nil
  end
  for k,v in pairs(actual) do check(v==audio.facts[k],"ITEM_CHANGED") end
end
function audioEdit.writeField(step,f,value)
  if f.isTake then return r.SetMediaItemTakeInfo_Value(step.take,f.key,value) end
  return r.SetMediaItemInfo_Value(step.it,f.key,value)
end
local function editItem(step)
  local it,take=step.it,step.take
  if step.audio then audioEdit.check(step,true) end
  if step.takeGuid then
    step.itemId=step.before.item_ref
    step.playback=step.pitch or step.before.transpose_semitones
    midiOwner(step)
    check(not step.raw or noteIO.read(take)==step.raw,"ITEM_CHANGED")
  end
  check(itemVersion(it)==step.before.item_version,"ITEM_CHANGED")
  remember(step)
  if step.notes then
    fillMidi(take,step)
  elseif step.counts then
    step.rawWritten=r.MIDI_SetAllEvts(take,step.expected)
    check(step.rawWritten,"MIDI_WRITE_FAILED")
    check(noteIO.read(take)==step.expected,"MIDI_READBACK_FAILED")
  else
    setMidiOptions(take,step,midiOwner)
    for _,f in ipairs(step.fields) do
      if step.takeGuid then checkEditStage(step,step.expected) end
      f.written=audioEdit.writeField(step,f,f.value)
      check(f.written,"ITEM_WRITE_FAILED")
      if step.audio then audioEdit.check(step)
      else check(math.abs(r.GetMediaItemInfo_Value(it,f.key)-f.value)<1e-8,"ITEM_WRITE_FAILED") end
    end
    if step.name then
      if step.takeGuid then checkEditStage(step,step.expected) end
      step.named=r.GetSetMediaItemTakeInfo_String(take,"P_NAME",step.name,true)
      check(step.named,"ITEM_WRITE_FAILED")
      if step.audio then audioEdit.check(step) end
    end
  end
  -- A refresh may expose a later edit. Never adopt its result as our own
  -- version, including when a redundant CC was filtered out at planning.
  if step.takeGuid or step.audio then step.post=itemVersion(it) end
  r.UpdateItemInProject(it)
  local row=itemInfo(it)
  if step.audio then audioEdit.check(step) end
  check(not step.name or step.name==row.name,"ITEM_READBACK_FAILED")
  if step.takeGuid then
    verifyMidi(step)
    check(row.note_count==(step.noteCount or step.notes and #step.notes or step.before.note_count)
      and row.transpose_semitones==(step.pitch or step.before.transpose_semitones),"MIDI_READBACK_FAILED")
  end
  row.cc_changes=step.cc and #step.cc
  row.op=step.notes and "item.replace_midi" or step.counts and
    (step.counts.bends_updated and "item.edit_pitch_bend" or "item.edit_notes") or "item.edit"
  if step.counts then for k,v in pairs(step.counts) do row[k]=v end end
  return row
end
local function revertItem(step)
  local it,take=step.it,step.take
  if not r.ValidatePtr2(proj,it,"MediaItem*") or r.GetActiveTake(it)~=take then return false end
  if step.audio then
    audioEdit.check(step)
    local initial=step.audio.facts
    if step.audio.proof and (initial.D_POSITION~=step.audio.start or
        math.abs(initial.D_LENGTH-(step.audio.finish-step.audio.start))>1e-10) then
      clipSpace(step.dst,initial.D_POSITION,initial.D_POSITION+initial.D_LENGTH,it,true)
    end
    step.post=nil
  end
  if step.takeGuid then
    midiOwner(step)
    local current=step.raw and noteIO.read(take)
    -- Identical bytes alone do not establish who wrote them. A rejected
    -- or interrupted setter can only vouch for the original event stream.
    if current~=(step.rawWritten and step.expected or step.raw) then return false end
    -- The saved post-edit version only describes the first rollback stage.
    step.post=nil
    if current~=step.raw and not r.MIDI_SetAllEvts(take,step.raw) then return false end
  end
  if step.pitch and step.pitched then
    checkEditStage(step,step.raw)
    if not r.SetMediaItemTakeInfo_Value(take,"D_PITCH",step.before.transpose_semitones) then return false end
    step.pitched=false
  end
  if step.name and (not (step.takeGuid or step.audio) or step.named) then
    if step.takeGuid then checkEditStage(step,step.raw) end
    if not r.GetSetMediaItemTakeInfo_String(take,"P_NAME",step.before.name,true) then return false end
    step.named=false
    if step.audio then audioEdit.check(step) end
  end
  for i=#step.fields,1,-1 do
    local f=step.fields[i]
    if not (step.takeGuid or step.audio) or f.written then
      if step.takeGuid then checkEditStage(step,step.raw) end
      if not audioEdit.writeField(step,f,f.old) then return false end
      f.written=false
      if step.audio then audioEdit.check(step) end
    end
  end
  r.UpdateItemInProject(it)
  if step.audio then audioEdit.check(step) end
  if step.takeGuid then
    if step.pool then pools=nil end
    midiOwner(step)
  end
  return itemVersion(it)==step.before.item_version and (not step.raw or noteIO.read(take)==step.raw)
    and (not step.pitch or r.GetMediaItemTakeInfo_Value(take,"D_PITCH")==step.before.transpose_semitones)
end
local function sendEnds(step)
  local src,dst=live(step.src),live(step.dst)
  check(number(src,"I_NCHAN")>=step.from+1 and number(dst,"I_NCHAN")>=step.to+1,"PLAN_CHANGED")
  return src,dst
end
local function locateSend(step)
  local src,dst=sendEnds(step)
  local reason,idx,n=reader.sendError(src,dst,{srcChan=step.from-1,dstChan=step.to-1,
                                               number=number,exactStereo=step.kind=="sendlevel"})
  check(reason~="FEEDBACK BLOCKED","FEEDBACK_BLOCKED")
  check(n==1,"SEND_IDENTITY_CHANGED")
  local values=existingSend(step.src,step.dst,idx,step.from,step.to,step.kind=="sendlevel")
  check(values.id==step.id,"SEND_IDENTITY_CHANGED")
  return idx,values.D_VOL
end
local function verifySend(step)
  local idx,level=locateSend(step)
  check(level==step.observed,"SEND_READBACK_FAILED")
  if step.kind=="sendlevel" then
    local item,actual=route(step.src.t,0,idx)
    check(actual==level,"SEND_READBACK_FAILED")
    return item
  end
  local ok,item=existingMatches(step.src.t,step.dst.t,idx,step.from,step.to,step.volume,step.mode,step.midi)
  check(ok,"SEND_READBACK_FAILED")
  return item
end
local function mainPath(o,t,enabled)
  -- B_MAINSEND alone does not identify the output. Moving the child can
  -- retarget the same switch to another folder or to the master.
  local id,parent=o.row.parent_ref,r.GetParentTrack(t)
  check((not id and not parent) or (id and parent and known[id]==parent
    and r.ValidatePtr2(proj,parent,"MediaTrack*") and ref(parent)==id),"PLAN_CHANGED")
  return enabled~=1 or not parent or not reader.feedbackPath(t,parent,number)
end
local function verifyMain(step)
  local t=live(step.dst)
  check(number(t,"B_MAINSEND")==step.after,"MAIN_SEND_READBACK_FAILED")
  check(mainPath(step.dst,t,step.after),"FEEDBACK_BLOCKED")
end
-- These strip settings are never changed by a planned operation on a new
-- track. Gain, name, channels and routing have their own journal entries.
local stripFields={"D_PAN","D_WIDTH","I_PANMODE","B_MUTE","I_SOLO","B_PHASE","I_FXEN",
                   "I_RECARM","I_AUTOMODE","B_SHOWINTCP","B_SHOWINMIXER"}
local function sameStrip(t,step)
  for i,key in ipairs(stripFields) do
    if number(t,key)~=step.strip[i] then return false end
  end
  return true
end
local function confirmColor(t,step,want)
  local actual=r.GetTrackColor(t)
  if actual~=want then
    -- A refused write can leave the observed default intact. Any other
    -- color is unacknowledged and must not be adopted during cleanup.
    if actual~=step.color then step.dst.takenOver=true end
    check(false,"COLOR_READBACK_FAILED")
  end
end
local function mutate(step)
  local o=step.dst
  check(r.EnumProjects(-1,"")==proj,"PROJECT_CHANGED")
  protect(nil)
  if step.kind=="remove" then
    check(r.GetPlayState()==0,"STOP_REQUIRED")
    if o then live(o) end
    -- The host's undo point owns deleted objects. Never reconstruct them
    -- by editing chunks or blindly undoing another user's last action.
    uncertain=true
    local row=step.erase()
    check(row,"DELETE_READBACK_FAILED")
    remember(step)
    uncertain=false
    return row
  end
  if step.kind=="tempo" then
    tempoIO.snapshot(step)
    remember(step)
    return tempoIO.write(step)
  elseif step.kind=="init" then
    remember(step)
    check(setClock(step.row),"CLOCK_WRITE_FAILED")
    return step.row
  elseif step.kind=="region" then
    local row=step.row
    row.number=r.AddProjectMarker2(proj,true,row.start_ms/1000,row.end_ms/1000,row.name,-1,step.color)
    check(row.number>=0,"REGION_WRITE_FAILED")
    remember(step)
    check(regionExists(step),"REGION_READBACK_FAILED")
    return row
  elseif step.kind=="create" then
    step.oldCount=r.CountTracks(proj)
    uncertain=true
    local t=writer.append(proj)
    if not t and r.CountTracks(proj)==step.oldCount then uncertain=false end
    check(t and r.ValidatePtr2(proj,t,"MediaTrack*"),"TRACK_CREATE_FAILED")
    o.t,o.actual=t,ref(t)
    check(not known[o.actual],"AMBIGUOUS_TRACK")
    known[o.actual]=t
    remember(step)
    uncertain=false
    o.createIndex=result.failed_step
    step.color=r.GetTrackColor(t)
    check(type(step.color)=="number" and step.color>=0,"COLOR_READBACK_FAILED")
    o.currentName=rawName(t)
    step.volume,step.strip=number(t,"D_VOL"),{}
    for i,key in ipairs(stripFields) do step.strip[i]=number(t,key) end
    check(not r.GetParentTrack(t) and number(t,"I_NCHAN")==2 and number(t,"B_MAINSEND")==1
      and number(t,"I_FOLDERDEPTH")==0,"UNEXPECTED_TRACK_DEFAULTS")
    if o.gain then
      check(gainLevel(t)==step.volume,"PLAN_CHANGED")
      resolveGain(o.gain,step.volume)
    end
    setName(o,step.name)
    if o.rgb then
      local x=tonumber(o.rgb,16)
      local color=r.ColorToNative(x>>16,(x>>8)&255,x&255)|0x1000000
      confirmColor(t,step,step.color)
      local ok=r.SetTrackColor(t,color)
      confirmColor(t,step,color)
      check(ok~=false,"COLOR_READBACK_FAILED")
      step.color=color
    end
    mapping[o.id]=o.actual
    return {op="track.create",track_ref=o.actual,local_ref=o.id,name=rawName(t),channels=2,
            color_rgb=o.rgb,parent_ref=o.folder and o.folder.actual or nil}
  end
  local t=live(o)
  if step.kind=="envelope" then
    envIO.guard(step)
    remember(step)
    return envIO.write(step)
  end
  if step.kind=="edit" then return editItem(step) end
  if step.kind=="clip" then return insertClip(t,step) end
  if step.kind=="preset" or step.kind=="copy" then
    live(step.src)
    return tones.apply(step,remember)
  end
  if step.kind=="append_fx" then
    local out=appendFx(t,step)
    step.added={id=step.guid,idx=step.index,ident=reader.fxGet(t,step.index,"fx_ident"),
                parent={id="",idx=-1},ref=out.fx_ref}
    tones.insert(o,step.added)
    sampler.capture(step)
    if step.sample then out.sample=sampler.apply(step,fxEdit.target) end
    return out
  elseif step.kind=="sample" then
    return {op="fx.set_sample",track_ref=o.actual,fx_ref=step.node.ref,sample=sampler.apply(step,fxEdit.target,remember)}
  end
  if step.kind=="main" then
    check(number(t,"B_MAINSEND")==step.before,"PLAN_CHANGED")
    check(mainPath(o,t,step.after),"FEEDBACK_BLOCKED")
    remember(step)
    check(r.SetMediaTrackInfo_Value(t,"B_MAINSEND",step.after) and
          number(t,"B_MAINSEND")==step.after,"MAIN_SEND_WRITE_FAILED")
    step.confirmed=true
    check(mainPath(o,live(o),step.after),"FEEDBACK_BLOCKED")
    return {op="routing.set_main_send",track_ref=o.actual,enabled=step.after==1}
  end
  if step.kind=="gain" then
    check(gainLevel(t)==step.before,"PLAN_CHANGED")
    if step.before==step.after then
      -- A new track's real initial value was unknowable at preview time.
      step.observed,step.unchanged=step.before,true
      skipped[#skipped+1]=step.operation
      return {op="track.set_gain",track_ref=o.actual,gain_db=db(step.before),unchanged=true,
              before_db=gainDb(step.before),target_db=step.goal,delta_db=0}
    end
    captureUndoEntry(true)
    remember(step)
    check(r.SetMediaTrackInfo_Value(t,"D_VOL",step.after),"GAIN_WRITE_FAILED")
    local actual=number(live(o),"D_VOL")
    check(actual==step.after,"GAIN_READBACK_FAILED")
    step.observed=actual
    return {op="track.set_gain",track_ref=o.actual,gain_db=db(actual),
            before_db=gainDb(step.before),target_db=step.goal,delta_db=gainDb(actual)-gainDb(step.before)}
  elseif step.node then
    fxEdit.guard(step)
    fxEdit.write(step)
    return fxEdit.verify(step,true)
  elseif step.kind=="rename" then
    check(o.currentName==step.before,"PLAN_CHANGED")
    remember(step)
    setName(o,step.name)
    step.confirmed=true
    return {op="track.rename",track_ref=o.actual,name=rawName(t)}
  elseif step.kind=="expand" then
    check(number(t,"I_NCHAN")==step.before,"PLAN_CHANGED")
    step.receives=r.GetTrackNumSends(t,-1)
    remember(step)
    check(writer.channels(t,step.after),"CHANNEL_WRITE_FAILED")
    step.confirmed=true
    return {field="channel_count",track_ref=o.actual,value=number(t,"I_NCHAN")}
  elseif step.kind=="sendlevel" then
    local idx,level=locateSend(step)
    check(level==step.before,"PLAN_CHANGED")
    captureUndoEntry(true)
    remember(step)
    check(r.SetTrackSendInfo_Value(step.src.t,0,idx,"D_VOL",step.after),"SEND_LEVEL_FAILED")
    local _,actual=locateSend(step)
    check(actual~=level and levelMatches(actual,step.after),"SEND_READBACK_FAILED")
    if actual~=step.after then routeWarning("SEND_SINGLE_PRECISION") end
    step.observed=actual
    return {op="routing.set_send",source_ref=step.src.actual,destination_ref=o.actual,send=verifySend(step)}
  end
  local src=sendEnds(step)
  check(not reader.sendError(src,t,{srcChan=step.from-1,dstChan=step.to-1,number=number}),"PLAN_CHANGED")
  step.count=r.GetTrackNumSends(src,0)
  uncertain=true
  step.idx,step.guard=writer.addSend(src,t,proj,function(configuring)
    local from,to=sendEnds(step)
    -- A new return path stops configuration. It must not prevent cleanup
    -- of a positively identified send that still belongs to this batch.
    if configuring then check(not reader.feedbackPath(from,to,number),"FEEDBACK_BLOCKED") end
  end)
  if not step.idx and r.GetTrackNumSends(src,0)==step.count then uncertain=false end
  if not step.idx and step.guard and step.guard.acknowledged then
    -- A new slot exists but ownership was not proved. Report the residue
    -- without changing or erasing any candidate, even a matching one.
    remember(step)
    uncertain=false
    check(false,"SEND_IDENTITY_CHANGED")
  end
  check(step.idx,"SEND_FAILED")
  remember(step)
  uncertain=false
  local err=writer.configure(src,step.idx,step.from-1,step.to-1,step.mode,not step.midi,true,step.guard)
  if err then error({error=(err:gsub(" ","_"))},0) end
  if step.midi then check(writer.setSend(src,step.idx,step.guard,"I_MIDIFLAGS",0),"SEND_MAPPING_FAILED") end
  if step.volume~=1 then
    check(writer.setSend(src,step.idx,step.guard,"D_VOL",step.volume),"SEND_LEVEL_FAILED")
  end
  step.id,step.observed=step.guard.expected.id,step.guard.expected.D_VOL
  return {op="routing.add_send",source_ref=step.src.actual,destination_ref=o.actual,
    destination_channel_count=number(t,"I_NCHAN"),send=verifySend(step),detector_input="not_checked"}
end
local function reverse(step)
  if step.kind=="remove" then return false end
  if step.kind=="tempo" then return tempoIO.restore(step,setClock) end
  if step.kind=="init" then
    return setClock(step.old) and r.DeleteTempoTimeSigMarker(proj,0) and r.CountTempoTimeSigMarkers(proj)==0
  elseif step.kind=="region" then
    return regionExists(step) and r.DeleteProjectMarker(proj,step.row.number,true)
  end
  local o=step.dst
  if not valid(o) then return false end
  local t=o.t
  if step.kind=="envelope" then
    if step.x.node then protect(t) end
    envIO.rebind(step)
    return envIO.restore(step.x)
  end
  if step.kind=="edit" then return revertItem(step) end
  if step.kind=="folder" then
    return r.SetMediaTrackInfo_Value(t,"I_FOLDERDEPTH",0) and number(t,"I_FOLDERDEPTH")==0
  elseif step.kind=="preset" or step.kind=="copy" then
    protect(t)
    local ok,restored=pcall(tones.reverse,step)
    if not ok or not restored then o.takenOver=true;return false end
    return true
  elseif step.kind=="append_fx" then
    -- An unreadable later instance must still be counted when restoring
    -- earlier, independently owned additions on this track.
    local safe,removedIndex=pcall(function()
      local k,count=tones.appendPosition(step)
      if r.TrackFX_GetCount(t)~=count or r.TrackFX_GetFXGUID(t,k)~=step.guid
        or not sampler.owns(step,true) or r.TrackFX_GetCount(t)~=count then return end
      fxEdit.target(step,k)
      if step.sample and step.sample.extra then sampler.guard() end
      if r.TrackFX_Delete(t,k) and r.TrackFX_GetCount(t)==count-1 then return k end
    end)
    if safe and removedIndex then
      o.appended=o.appended-1
      tones.remove(o,removedIndex)
      return true
    end
    o.takenOver=true
    o.retained=(o.retained or 0)+1
    return false
  elseif step.kind=="sample" then
    return sampler.reverse(step,fxEdit.target)
  elseif step.kind=="clip" then
    if step.notes then
      if not step.neutral or not step.expected or not (step.post or step.creating) then return false end
      verifyMidi(step)
    else audioEdit.ownClip(step) end
    return r.ValidatePtr2(proj,step.item,"MediaItem*") and r.GetMediaItemTrack(step.item)==t
      and r.DeleteTrackMediaItem(t,step.item) and not r.ValidatePtr2(proj,step.item,"MediaItem*")
  elseif step.kind=="gain" then
    local now=number(t,"D_VOL")
    if step.observed and now~=step.observed then o.takenOver=true end
    if now==step.before then return true end
    if now~=step.observed or gainLevel(t)~=now then return false end
    return r.SetMediaTrackInfo_Value(t,"D_VOL",step.before) and valid(o) and number(t,"D_VOL")==step.before
  elseif step.node then
    local function restored(value,row)
      return value==step.before and (not step.enumBefore or row.writable_enum and row.display==step.enumBefore)
    end
    local now,row=fxValue(step,true)
    if restored(now,row) then return true end
    if now~=step.observed then return false end
    return fxEdit.write(step,true) and restored(fxValue(step,true))
  elseif step.kind=="main" then
    local now=number(t,"B_MAINSEND")
    if not mainPath(o,t,step.before) then return false end
    if now==step.before then return true end
    if not step.confirmed or now~=step.after or not r.SetMediaTrackInfo_Value(live(o),"B_MAINSEND",step.before)
      or number(live(o),"B_MAINSEND")~=step.before then return false end
    if mainPath(o,t,step.before) then return true end
    -- A return edge appeared inside the acknowledged re-enable. Withdraw
    -- only that switch, keep the other writer's edge and report the residue.
    check(r.SetMediaTrackInfo_Value(t,"B_MAINSEND",0) and number(live(o),"B_MAINSEND")==0,"MAIN_SEND_WRITE_FAILED")
    return false
  elseif step.kind=="sendlevel" then
    local idx,now=locateSend(step)
    if now==step.before then return true end
    if not step.observed or now~=step.observed then return false end
    if not r.SetTrackSendInfo_Value(step.src.t,0,idx,"D_VOL",step.before) then return false end
    local _,actual=locateSend(step)
    return actual==step.before
  elseif step.kind=="send" then
    return valid(step.src) and writer.removeCreatedSend(step.src.t,t,step.guard)
  elseif step.kind=="expand" then
    local now=number(t,"I_NCHAN")
    if r.GetTrackNumSends(t,-1)~=step.receives then return false end
    return now==step.before or (step.confirmed and now==step.after and reader.canShrink(t,step.before)
      and writer.channels(live(o),step.before))
  elseif step.kind=="rename" then
    local now=rawName(t)
    if step.confirmed and now~=step.name then o.takenOver=true end
    if now~=step.before and (not step.confirmed or now~=step.name or not writer.rename(t,step.before)
      or not valid(o) or rawName(t)~=step.before) then return false end
    o.currentName=step.before
    return true
  end
  if o.takenOver or r.CountTracks(proj)~=step.oldCount+1 or r.GetTrack(proj,step.oldCount)~=t
    or not step.strip or number(t,"D_VOL")~=step.volume or r.GetTrackColor(t)~=step.color
    or number(t,"B_MAINSEND")~=1 or number(t,"I_NCHAN")~=2 or r.GetParentTrack(t)
    or rawName(t)~=o.currentName or r.CountTrackMediaItems(t)>0 or r.TrackFX_GetCount(t)>0
    or r.TrackFX_GetRecCount(t)>0 or r.CountTrackEnvelopes(t)>0 or number(t,"I_FOLDERDEPTH")~=0
    or r.GetTrackNumSends(t,0)>0 or r.GetTrackNumSends(t,-1)>0 or r.GetTrackNumSends(t,1)>0 then return false end
  protect(t)
  if not sameStrip(t,step) or not valid(o) or r.GetTrackColor(t)~=step.color then return false end
  r.DeleteTrack(t)
  return r.CountTracks(proj)==step.oldCount and not r.ValidatePtr2(proj,t,"MediaTrack*")
end
local function run()
  for i,step in ipairs(steps) do
    result.failed_step=i
    -- An earlier setter can add a dormant pooled take elsewhere without
    -- changing the target's chunk or the project revision.
    if i>1 and step.pool then pools=nil end
    sampler.guard()
    verified[i]=mutate(step)
    sampler.guard()
  end
  if folders then
    for i,o in ipairs(newTracks) do
      local delta=(newTracks[i+1] and newTracks[i+1].depth or 0)-o.depth
      if delta~=0 then
        sampler.guard()
        remember({kind="folder",dst=o})
        check(r.SetMediaTrackInfo_Value(live(o),"I_FOLDERDEPTH",delta)
          and number(o.t,"I_FOLDERDEPTH")==delta,"FOLDER_WRITE_FAILED")
      end
    end
    r.TrackList_AdjustWindows(false)
    for _,o in ipairs(newTracks) do
      check(r.GetParentTrack(o.t)==(o.folder and o.folder.t or nil),"FOLDER_READBACK_FAILED")
    end
  end
  for _,o in pairs(objects) do
    if not o.removed then
      local t=live(o)
      if o.n then check(number(t,"I_NCHAN")==o.n,"CHANNEL_READBACK_FAILED") end
    end
  end
  -- REAPER may reorder earlier sends when another destination is added.
  -- Resolve by peer and mapping, then publish the final index and actual levels.
  pools=nil
  for i,step in ipairs(steps) do
    result.failed_step=i
    if step.clip then
      clipSpace(step.dst,step.start,step.start+step.length,step.item,true)
      audioEdit.ownClip(step)
    elseif step.audio then
      audioEdit.check(step,true)
    elseif step.takeGuid then
      verifyMidi(step)
    elseif step.kind=="main" then
      verifyMain(step)
    elseif step.kind=="gain" then
      check(gainLevel(live(step.dst))==step.observed,"GAIN_READBACK_FAILED")
    elseif step.kind=="envelope" then
      if envIO.rebind(step) then verified[i]=envIO.verify(step) end
    elseif step.kind=="preset" or step.kind=="copy" then
      verified[i]=tones.verify(step)
    elseif step.kind=="append_fx" then
      local t=live(step.dst)
      fxAvailable(t,step.added)
      if step.guardState then
        check(sampler.owns(step),"FX_STATE_CHANGED")
        fxAvailable(t,step.added)
      end
      if step.sample then verified[i].sample=sampler.verify(step) end
    elseif step.kind=="sample" then
      verified[i].sample=sampler.verify(step)
    elseif step.node then
      verified[i]=fxEdit.verify(step)
    elseif step.kind=="send" or step.kind=="sendlevel" then
      verified[i].send=verifySend(step)
    end
  end
  result.failed_step=nil
  for _,step in ipairs(audioEdit.satisfied) do
    result.operation_index=step.operation
    audioEdit.check(step,true)
  end
  for _,step in ipairs(satisfiedFx) do
    result.operation_index=step.operation
    live(step.dst)
    if step.sample then sampler.verify(step) else fxEdit.guard(step,true) end
  end
  for _,step in ipairs(satisfiedGains) do
    result.operation_index=step.operation
    check(gainLevel(live(step.dst))==step.before,"GAIN_READBACK_FAILED")
  end
  for _,step in ipairs(satisfiedRoutes) do
    result.operation_index=step.operation
    if step.kind=="main" then verifyMain(step)
    else verifySend(step) end
  end
  for _,step in ipairs(satisfiedEnvelopes) do
    result.operation_index=step.operation
    envIO.guard(step)
  end
  result.operation_index=nil
  -- A later setter or its readback may have changed a carrier track.
  for _,o in ipairs(newTracks) do
    result.failed_step=o.createIndex
    local t,step=live(o),steps[o.createIndex]
    check(sameStrip(t,step),"TRACK_CHANGED")
    confirmColor(t,step,step.color)
  end
  sampler.guard()
  result.failed_step=nil
end
check(r.Undo_BeginBlock2 and r.Undo_EndBlock2 and r.PreventUIRefresh,"UNDO_UNAVAILABLE")
sampler.guard()
if not renderCopy then writer.finishStripUndo(proj) end
r.Undo_BeginBlock2(proj)
local locked=pcall(r.PreventUIRefresh,1)
local ok,failure=false,nil
if locked then ok,failure=pcall(run) end
local restored,remaining=array(),array()
if not ok then
  pools=nil
  for i=#journal,1,-1 do
    if journal[i].pool then pools=nil end
    local safe,done=pcall(reverse,journal[i])
    local list=safe and done and restored or remaining
    list[#list+1]=i
    local step=journal[i]
    if list==remaining and (step.kind=="copy" or step.kind=="preset") then
      result.fx_remaining=result.fx_remaining or array()
      local n=step.kind=="preset" and step.node or step.added
      result.fx_remaining[#result.fx_remaining+1]={journal_step=i,operation_index=step.operation,
        track_ref=step.dst.actual,fx_ref=n and n.ref,source_fx_ref=step.kind=="copy" and step.node.ref or nil,
        state_unverified=true}
    end
    if list==remaining and step.sample then
      result.sample_remaining=result.sample_remaining or array()
      result.sample_remaining[#result.sample_remaining+1]=sampler.residue(step,i)
    end
  end
  if #remaining>0 then captureUndoEntry(false) end
end
local released=not locked or pcall(r.PreventUIRefresh,-1)
local ended=pcall(r.Undo_EndBlock2,proj,title,-1)
pcall(r.TrackList_AdjustWindows,false)
pcall(r.UpdateArrange)
-- A channel expansion belongs to its send. Folder balancing belongs to
-- track creation. Retain the physical journal for recovery diagnostics.
local touched,operations={},0
for _,step in ipairs(ok and steps or journal) do
  if step.operation and not step.unchanged and not touched[step.operation] then
    touched[step.operation]=true
    operations=operations+1
  end
end
result.operations_requested=#a-first+1
result.writes_performed=operations
result.write_steps=#journal
result.verified=verified
result.revision="r"..r.GetProjectStateChangeCount(proj)
if undoEntry then
  -- Adjacent batches can have identical titles. Never claim the previous
  -- entry, including when history is truncated or cannot be read back.
  local named,label=pcall(r.Undo_CanUndo2,proj)
  local read,pos=pcall(r.Undo_GetCurEntry,proj)
  if ended and named and label==title and read and pos==undoEntry+1 then
    result.undo_label=title
  elseif ok then
    uncertain=true
  end
-- Compensation before the first cursor read can leave the old title on top.
elseif ok and ended and #journal>0 and r.Undo_CanUndo2(proj)==title then
  result.undo_label=title
end
if ok then
  result.state="applied"
  result.local_refs=mapping
else
  if #verified>0 then result.verified_before_failure=true end
  if result.failed_step and (#satisfiedEnvelopes>0 or #satisfiedFx>0) then
    result.operation_index=steps[result.failed_step].operation
  end
  result.attempted=result.changes
  result.changes=nil
  result.state=#remaining>0 and "partial" or (#journal>0 and "rolled_back" or "rejected")
  result.restored_steps,result.remaining_steps=restored,remaining
  result.error=type(failure)=="table" and failure.error or "WRITE_FAILED"
end
if not released or not ended or uncertain then
  result.state="unknown"
  result.error=result.error or "COMPLETION_UNVERIFIED"
  result.writes_performed=nil
end
return result


      end)()
    end
    requireThat((op=="routes" or op=="fx" or op=="measure") and a[4],"BAD_QUERY")
    local wanted,targets={},{}
    local sourceName=op=="routes" and unpackName(a[6])
    local destName=op=="routes" and unpackName(a[7])
    local sources,dests=array(),array()
    if not sourceName then
      for id in a[4]:gmatch("[^,]+") do
        requireThat(not targets[id] and #wanted<((op=="fx" and not a[5]) and 80 or 32),"BAD_TARGETS")
        wanted[#wanted+1]=id;targets[id]=true
      end
      requireThat(#wanted>0,"BAD_TARGETS")
    end
    for i=0,count-1 do
      local tr=r.GetTrack(proj,i)
      local id=ref(tr)
      if sourceName or destName then
        local name=label(reader.name(tr)):lower()
        if name~="[hidden]" and name==sourceName then
          requireThat(#sources<32,"TOO_MANY_MATCHES")
          sources[#sources+1]=identity(tr)
          wanted[#wanted+1]=id;targets[id]=true
        end
        if name~="[hidden]" and name==destName then
          requireThat(#dests<32,"TOO_MANY_MATCHES")
          dests[#dests+1]=identity(tr)
        end
      end
      if targets[id] then
        requireThat(targets[id]==true,"AMBIGUOUS_TRACK")
        targets[id]=tr
      end
    end
    local function unique(name,items,role)
      if name and #items~=1 then
        error({error=#items==0 and "TRACK_NOT_FOUND" or "AMBIGUOUS_TRACK",
               connection="unknown",role=role,candidates=items,project_ref=result.project_ref,
               revision=revision},0)
      end
    end
    unique(sourceName,sources,"source")
    unique(destName,dests,"destination")


    -- Explicit paging is scoped to one track and one direction. Never use
    -- only a partial page to decide whether a destination is connected.
    local function pageRoutes(t,cat,field)
      local offset,limit=tonumber(a[9]),tonumber(a[10])
      requireThat(#wanted==1 and not destName and not sourceName and a[5]==field and
        offset and offset>=0 and limit and limit>=1 and limit<=512,"BAD_QUERY")
      local total=r.GetTrackNumSends(t,cat)
      local hash=fold(5381,ref(t)..field)
      for i=0,total-1 do
        local function get(k) return r.GetTrackSendInfo_Value(t,cat,i,k) end
        local peer=get(cat==0 and "P_DESTTRACK" or "P_SRCTRACK")
        requireThat(peer and r.ValidatePtr2(proj,peer,"MediaTrack*"),"TRACK_CHANGED")
        hash=fold(hash,ref(peer).."|"..get("I_SRCCHAN").."|"..get("I_DSTCHAN"))
      end
      local token="r"..string.format("%016x",hash)
      requireThat((offset==0 and a[11]=="-") or a[11]==token,"STALE_CURSOR")
      result.total=total
      if offset+limit<total then
        result.next_offset=offset+limit
        result.page_version=token
      end
      return offset,math.min(total,offset+limit)-1
    end

    if op=="measure" then
      requireThat(not a[8] and (a[5]=="pre_fx" or a[5]=="post_fx" or a[5]=="post_fader"),"BAD_QUERY")
      result.window=window(a[6],a[7])
      result.window.position=a[5]
    end
    local function describe(id)
      local t=targets[id]
      requireThat(t~=true,"STALE_TARGET")
      local row=identity(t)
      rows[#rows+1]=row
      if op=="measure" then
        stem(t,result.window,1,1)
      elseif op=="routes" then
        row.main_send=number(t,"B_MAINSEND")>0
        row.hardware_outputs=r.GetTrackNumSends(t,1)
        row.channels=number(t,"I_NCHAN")
        for cat,field in pairs({[0]="sends",[-1]="receives"}) do
          if a[5]=="both" or a[5]==field then
            row[field]=array()
            local first,last=0,r.GetTrackNumSends(t,cat)-1
            if a[9] then first,last=pageRoutes(t,cat,field) end
            for i=first,last do row[field][i-first+1]=route(t,cat,i) end
          end
        end
        if destName then
          local first=tonumber(a[8])
          requireThat(row.sends and first and first>=1 and first<128,"BAD_QUERY")
          row.connection="not_connected"
          row.destination=dests[1]
          row.destination_pair_first=first
          for _,s in ipairs(row.sends) do
            if s.peer.track_ref==dests[1].track_ref and s.destination_first<=first
                and s.destination_first+s.destination_count>first+1 then
              row.connection="connected"
            end
          end
        end
      else
        describeFx(row,t)
      end
    end
    for _,id in ipairs(wanted) do describe(id) end
  end
  requireThat(r.EnumProjects(-1,"")==proj and "r"..r.GetProjectStateChangeCount(proj)==revision,"SNAPSHOT_CHANGED")
  return result
end


  return read()
end

local function requireOK(value,code)
  if not value then error(code,0) end
  return value
end

-- inspectRender already binds track/FX identities, bypass and media availability.
-- Also compare mixer state, the actual item sources and the ordered send paths.
-- RPP fader precision is the same as in the planner's native gain guard.
local function mixFacts(depend,number,fold)
  depend(string.pack("iid",r.TimeMap_GetTimeSigAtTime(0,0)))
  local markers=r.CountTempoTimeSigMarkers(0)
  depend(markers)
  for i=0,markers-1 do
    local ok,time,_,_,tempo,num,den,ramp=r.GetTempoTimeSigMarker(0,i)
    requireOK(ok,"COPY_READBACK_FAILED")
    depend(string.pack("ddiiB",time,tempo,num,den,ramp and 1 or 0))
  end
  for i=-1,r.CountTracks(0)-1 do
    local t=i<0 and r.GetMasterTrack(0) or r.GetTrack(0,i)
    if i>=0 then
      local ok,name=r.GetSetMediaTrackInfo_String(t,"P_NAME","",false)
      requireOK(ok,"COPY_READBACK_FAILED")
      depend(name)
    end
    for _,field in ipairs({"D_VOL","D_PAN","D_WIDTH","I_PANMODE","B_PHASE","I_SOLO","I_FXEN",
      "B_MUTE","I_NCHAN","I_FOLDERDEPTH","B_MAINSEND","C_MAINSEND_OFFS","C_MAINSEND_NCH"}) do
      depend(string.format("%.10g",number(t,field)))
    end
    local sends=r.GetTrackNumSends(t,0)
    depend(sends)
    for j=0,sends-1 do
      local function get(key) return r.GetTrackSendInfo_Value(t,0,j,key) end
      depend(r.GetTrackGUID(requireOK(get("P_DESTTRACK"),"COPY_READBACK_FAILED")))
      for _,key in ipairs({"I_SENDMODE","I_SRCCHAN","I_DSTCHAN","I_MIDIFLAGS","D_VOL","D_PAN",
        "B_MUTE","B_PHASE","B_MONO"}) do
        depend(string.format("%.10g",get(key)))
      end
    end
    local items=r.CountTrackMediaItems(t)
    depend(items)
    for j=0,items-1 do
      local ok,chunk=r.GetItemStateChunk(r.GetTrackMediaItem(t,j),"",false)
      requireOK(ok and chunk~="","COPY_READBACK_FAILED")
      -- Match itemVersion's selection-independent fingerprint. Keep one item
      -- at a time, not a second copy of all MIDI events across project loads.
      chunk=chunk:gsub("\n%s*SEL [^\n]*","")
      depend(#chunk);depend(fold(5381,chunk))
    end
  end
end

-- The host may still be interpolating from the old wet mix after a successful
-- parameter readback. Load the edited state as the initial state for frame 0.
local function reloadMix(n,request,copy)
  copy.recheck=mixFacts
  local expected=evaluate(request,copy)
  requireOK(type(expected)=="string" and expected~="","COPY_READBACK_FAILED")
  local file=root.."candidate"..n..".rpp"
  local proj,path=r.EnumProjects(-1,"")
  requireOK(path:gsub("\\","/")==project and r.GetPlayState()==0,"COPY_NOT_READY")
  requireOK(not r.file_exists(file),"COPY_EXISTS")
  requireOK(pcall(r.Main_SaveProjectEx,proj,file,0),"COPY_SAVE_FAILED")
  local current,unchanged=r.EnumProjects(-1,"")
  requireOK(current==proj and unchanged==path and r.file_exists(file),"COPY_SAVE_FAILED")
  do
    local f <close> = requireOK(io.open(file,"rb"),"COPY_SAVE_FAILED")
    requireOK((f:seek("end") or 0)>0,"COPY_SAVE_FAILED")
  end
  requireOK(pcall(r.Main_openProject,"noprompt:"..file),"COPY_REOPEN_FAILED")
  local _,loaded=r.EnumProjects(-1,"")
  requireOK(loaded:gsub("\\","/")==file and r.GetPlayState()==0,"COPY_REOPEN_FAILED")
  requireOK(evaluate(request,copy)==expected,"COPY_RELOAD_CHANGED")
  return file
end

-- Scan exports in bounded blocks in the disposable process.
local function levels(read,bytes)
  local peak,sum=0,0
  for offset=0,bytes-1,65536 do
    local size=math.min(bytes-offset,65536)
    local block=read(size)
    requireOK(block and #block==size,"BAD_WAVE")
    for j=1,size,8 do
      local l,r=string.unpack("<ff",block,j)
      peak=math.max(peak,math.abs(l),math.abs(r))
      sum=sum+l*l+r*r
    end
  end
  requireOK(peak<=1e12 and sum<math.huge,"INVALID_SAMPLES")
  return peak,math.sqrt(sum/(bytes/4))
end

local function samples(file,length,export,skip)
  skip=skip or 0
  local f <close> = requireOK(io.open(file,"rb"),"NO_OUTPUT")
  local s=f:read(65536)
  requireOK(s and s:sub(1,4)=="RIFF" and s:sub(9,12)=="WAVE","BAD_WAVE")
  local offset,ok=13,false
  while offset+7<=#s do
    local tag,n,i=string.unpack("<c4I4",s,offset)
    if tag=="fmt " then
      local format,ch,sr,_,block,bits=string.unpack("<I2I2I4I4I2I2",s,i)
      ok=n>=16 and format==3 and ch==2 and sr==48000 and block==8 and bits==32
    elseif tag=="data" then
      requireOK(ok and n==(length+skip)*8 and i+n-1<=f:seek("end"),"BAD_WAVE_FORMAT")
      requireOK(f:seek("set",i-1+skip*8),"BAD_WAVE")
      if not export then return requireOK(f:read(length*8),"BAD_WAVE") end
      return "levels"..string.pack("<dd",levels(function(size) return f:read(size) end,n))
    end
    offset=i+n+(n%2)
  end
  error("BAD_WAVE",0)
end

-- Bind each handoff record to the bytes actually inspected, including chunks,
-- RIFF padding and the final partial word. This is a local change detector.
local function inspectStem(file,w)
  local f <close> = requireOK(io.open(file.path,"rb"),"NO_OUTPUT")
  local size=f:seek("end")
  local bytes=w.duration_ms*48*8
  requireOK(size and size>bytes and size<=bytes+65536 and f:seek("set",0),"BAD_WAVE")
  local pos,hash,tail=0,5381,""
  local function read(n)
    requireOK(n<=65536 and pos+n<=size,"BAD_WAVE")
    local raw=n>0 and f:read(n) or ""
    requireOK(raw and #raw==n,"BAD_WAVE")
    pos=pos+n
    local s=tail..raw
    for j=1,#s-7,8 do hash=hash*33 ~ string.unpack("<i8",s,j) end
    tail=s:sub(#s-#s%8+1)
    return raw
  end
  local riff,length,kind=string.unpack("<c4I4c4",read(12))
  requireOK(riff=="RIFF" and length+8==size and kind=="WAVE","BAD_WAVE")
  local format,start,frames,peak,rms
  while pos<size do
    local tag,n=string.unpack("<c4I4",read(8))
    if tag=="data" then
      requireOK(format and not frames and n>0 and n==bytes,"BAD_WAVE_FORMAT")
      frames=n//8
      peak,rms=levels(read,n)
    else
      local chunk=read(n)
      if tag=="fmt " then
        requireOK(not format and n>=16,"BAD_WAVE_FORMAT")
        local code,ch,rate,bps,block,bits=string.unpack("<I2I2I4I4I2I2",chunk)
        format=code==3 and ch==2 and rate==48000 and bps==384000 and block==8 and bits==32
        requireOK(format,"BAD_WAVE_FORMAT")
      elseif tag=="bext" then
        requireOK(not start and n>=602,"BAD_WAVE_TIME")
        start=string.unpack("<I8",chunk,339)
        requireOK(start==w.start_ms*48,"BAD_WAVE_TIME")
      end
    end
    if n%2==1 then read(1) end
  end
  requireOK(start,"BAD_WAVE_TIME")
  requireOK(frames and f:seek("end")==size,"BAD_WAVE")
  if #tail>0 then hash=hash*33 ~ string.unpack("<i8",tail..string.rep("\0",8-#tail)) end
  return string.pack("<I4I4I4ddI8",file.number,start,frames,peak,rms,hash)
end

-- Change only the selection in this disposable copy. The master is rendered
-- by settings bit 0 alongside stems, never by altering the signal paths.
local function selectStems(targets)
  local wanted,point,count={},nil,0
  for i,row in ipairs(targets) do
    if row.position=="master" then
      requireOK(not wanted[0] and not row.track_ref and not row.track_number,"BAD_RENDER_TARGET")
      wanted[0]=i
    else
      point=point or row.position
      local id=row.track_number
      requireOK(point==row.position and (point=="post_fader" or point=="post_fx")
        and id and id>0 and not wanted[id] and row.track_ref,"BAD_RENDER_TARGET")
      wanted[id]=i
      count=count+1
    end
  end
  -- 8193 reports the requested flags but actually renders post-fader stems.
  requireOK(count>0 and count<=8 and not (point=="post_fx" and wanted[0]),"BAD_RENDER_TARGET")
  for i=1,r.CountTracks(0) do r.SetTrackSelected(r.GetTrack(0,i-1),wanted[i]~=nil) end
  requireOK(r.CountSelectedTracks(0)==count,"TRACK_CHANGED")
  for id,i in pairs(wanted) do
    if id>0 then
      local t=r.GetTrack(0,id-1)
      requireOK(t and r.IsTrackSelected(t) and r.GetMediaTrackInfo_Value(t,"IP_TRACKNUMBER")==id
        and r.GetTrackGUID(t):gsub("[{}%-]","")==targets[i].track_ref:sub(-32),"TRACK_CHANGED")
    end
  end
  return wanted[0] and 1 or point=="post_fx" and 8195 or 3,wanted
end

local function checkDirectory(dir,expected)
  r.EnumerateFiles(dir,-1)
  r.EnumerateSubdirectories(dir,-1)
  requireOK(not r.EnumerateSubdirectories(dir,0),"UNEXPECTED_OUTPUT")
  local i=0
  while true do
    local name=r.EnumerateFiles(dir,i)
    if not name then break end
    requireOK(expected[name],"UNEXPECTED_OUTPUT")
    expected[name]=nil
    i=i+1
  end
  requireOK(not next(expected),"NO_OUTPUT")
end

local function stemFiles(dir,stem,wanted,paths)
  local files,expected={},{}
  checkDirectory(dir,{})
  for path in paths:gmatch("[^;]+") do
    local name=path:sub(#dir+1)
    local number=tonumber(name:match("^"..stem.."_(%d+)%.wav$"))
    local index=wanted[number]
    requireOK(path:sub(1,#dir)==dir and index,"RENDER_TARGET_MISMATCH")
    local output=root.."output"..index..".wav"
    requireOK(not r.file_exists(path) and not r.file_exists(output),"OUTPUT_EXISTS")
    files[index]={number=number,path=path,output=output}
    expected[name],wanted[number]=true,nil
  end
  requireOK(not next(wanted),"RENDER_TARGET_MISMATCH")
  return files,expected
end

-- Short source material is generated in the disposable worker. No samples,
-- file handles or floating-point arrays cross the host's control channel.
local function synth(w,index)
  local frames=w.duration_ms*48
  local file=requireOK(io.open(root.."output"..index..".wav","wb"),"NO_OUTPUT")
  local bytes=frames*8
  file:write(string.pack("<c4I4c4c4I4I2I2I4I4I2I2c4I4",
    "RIFF",bytes+36,"WAVE","fmt ",16,3,2,48000,384000,8,32,"data",bytes))
  local block,noise={},1337
  for _,v in ipairs(w.layers) do
    local amp=10^(v.gain_db/20)
    v.l,v.r=amp*math.sqrt(1-v.pan),amp*math.sqrt(1+v.pan)
    v.phase,v.memory=0,0
  end
  for i=0,frames-1 do
    local ms,l,r=i/48,0,0
    for _,v in ipairs(w.layers) do
      local hz=v.end_hz+(v.hz-v.end_hz)*math.exp(-ms/v.sweep_ms)
      local phase,dt=v.phase,hz/48000
      local z
      if v.wave=="sine" then z=math.sin(2*math.pi*phase)
      elseif v.wave=="triangle" then z=1-4*math.abs(phase-.5)
      elseif v.wave=="noise" then
        noise=(noise*1664525+1013904223)&0xffffffff
        v.memory=v.memory+(noise/2147483648-1-v.memory)*(1-math.exp(-2*math.pi*dt))
        z=v.memory
      else
        local function edge(p)
          return math.max(0,1-p/dt)^2-math.max(0,1-(1-p)/dt)^2
        end
        if v.wave=="saw" then z=2*phase-1+edge(phase)
        else z=(phase<.5 and 1 or -1)-edge(phase)+edge((phase+.5)%1) end
      end
      v.phase=(phase+dt)%1
      z=z*math.min(1,ms/math.max(v.attack_ms,.05),(frames-1-i)/240)*math.exp(-ms/v.decay_ms)
      l,r=l+z*v.l,r+z*v.r
    end
    local peak=math.max(1,math.abs(l),math.abs(r))
    block[#block+1]=string.pack("<ff",l/peak,r/peak)
    if #block==2048 or i==frames-1 then
      requireOK(file:write(table.concat(block)),"OUTPUT_FAILED")
      block={}
    end
  end
  requireOK(file:close(),"OUTPUT_FAILED")
end

local function run(n,request)
  if n>0 then r.Main_openProject("noprompt:"..project) end
  local _,path=r.EnumProjects(-1,"")
  requireOK(path:gsub("\\","/")==project and r.GetPlayState()==0,"COPY_NOT_READY")
  local phase=request:match("^%S+ %S+ (%S+) ")
  local output=n==0 and phase=="commit" and request:find(" y,",1,true)
  requireOK(output or phase==(n==0 and "begin" or "trial"),"BAD_JOB")
  local copy={controls={}}
  local data=evaluate(request,copy)
  requireOK(not data.error,data.error)
  requireOK((output and data.state=="file_ready") or data.state=="authorized" or data.state=="applied" or
    data.state=="already_satisfied","COPY_WRITE_FAILED")
  local staged=copy.wet and reloadMix(n,request,copy)
  -- Keep load-warning detection active through the last project open, never
  -- through the render dialog itself.
  requireOK(os.remove(root..n..".request"),"COPY_NOT_READY")
  local w=data.window
  if output and data.changes[1].op=="media.synthesize" then
    for index,row in ipairs(data.changes) do synth(row,index) end
    return "published"
  end
  local mode,wanted
  if w.targets then
    requireOK(output and data.state=="file_ready" and w.pre_roll_ms==0 and w.tail_ms==0,"BAD_JOB")
    mode,wanted=selectStems(w.targets)
  else
    mode=({master=0,post_fx=8195,post_fader=3})[w.position]
    requireOK(mode,"BAD_RENDER_TARGET")
    if w.track_ref then
      local t=r.GetTrack(0,w.track_number-1)
      requireOK(t and r.GetTrackGUID(t):gsub("[{}%-]","")==w.track_ref:sub(-32),"TRACK_CHANGED")
      r.SetOnlyTrackSelected(t)
      requireOK(r.CountSelectedTracks(0)==1 and r.GetSelectedTrack(0,0)==t,"TRACK_CHANGED")
    end
  end
  local function field(name,value)
    local key="RENDER_"..name
    r.GetSetProjectInfo(0,key,value,true)
    requireOK(math.abs(r.GetSetProjectInfo(0,key,0,false)-value)<1e-7,"RENDER_SETTINGS")
  end
  local function text(name,s)
    requireOK(r.GetSetProjectInfo_String(0,"RENDER_"..name,s,true),"RENDER_SETTINGS")
  end
  -- Match the offline engine clock to the WAV grid in this copy only.
  r.GetSetProjectInfo(0,"PROJECT_SRATE",48000,true)
  r.GetSetProjectInfo(0,"PROJECT_SRATE_USE",1,true)
  field("SETTINGS",mode)
  field("BOUNDSFLAG",0)
  local lead=w.pre_roll_ms or 0
  field("STARTPOS",(w.start_ms-lead)/1000)
  -- Keep a decimal millisecond boundary from truncating one sample short.
  field("ENDPOS",w.end_ms/1000+1e-9)
  field("SRATE",48000)
  field("CHANNELS",2)
  field("TAILFLAG",0)
  field("NORMALIZE",0)
  field("DITHER",16)
  field("ADDTOPROJ",0)
  local stem="round"..n
  local dir=wanted and root.."stems/" or root
  text("FILE",dir)
  text("EXTRAFILEDIR",dir)
  text("PATTERN",stem.."_$tracknumber")
  text("FORMAT","ZXZhdyAAAQ==") -- 32-bit floating point WAV
  text("FORMAT2","")
  local ok,target=r.GetSetProjectInfo_String(0,"RENDER_TARGETS","",false)
  requireOK(ok and target,"RENDER_TARGET_MISMATCH")
  target=target:gsub("\\","/")
  local files,expected
  if wanted then
    files,expected=stemFiles(dir,stem,wanted,target)
    requireOK(r.GetSetProjectInfo(0,"PROJECT_SRATE",0,false)==48000
      and r.GetSetProjectInfo(0,"PROJECT_SRATE_USE",0,false)==1
      and r.GetSetProjectInfo(0,"RENDER_SETTINGS",0,false)==mode,"RENDER_SETTINGS")
  else
    local suffix=target:sub(#root+1):match("^"..stem.."_(%d+)%.wav$")
    requireOK(target:sub(1,#root)==root and tonumber(suffix)==(w.track_number or 0),"RENDER_TARGET_MISMATCH")
    requireOK(not r.file_exists(target),"OUTPUT_EXISTS")
  end
  r.Main_OnCommand(42230,0)
  if files then
    requireOK(r.GetSetProjectInfo(0,"RENDER_SETTINGS",0,false)==mode,"RENDER_SETTINGS")
    checkDirectory(dir,expected)
    local records={"stems"}
    for i,file in ipairs(files) do records[i+1]=inspectStem(file,w) end
    for _,file in ipairs(files) do
      requireOK(not r.file_exists(file.output),"OUTPUT_EXISTS")
      requireOK(os.rename(file.path,file.output),"OUTPUT_FAILED")
    end
    checkDirectory(dir,{})
    return table.concat(records)
  end
  if output then
    local levels=samples(target,w.duration_ms*48,true)
    requireOK(os.rename(target,root.."output.wav"),"OUTPUT_FAILED")
    return levels
  end
  local pcm=samples(target,w.duration_ms*48,false,lead*48)
  if staged then requireOK(os.remove(staged),"COPY_CLEANUP_FAILED") end
  os.remove(target)
  return pcm
end

local round,last=0,0
local function poll()
  if r.time_precise()-last<.08 then r.defer(poll);return end
  last=r.time_precise()
  local file=root..round
  local f=io.open(file..".request","rb")
  if not f then r.defer(poll);return end
  local request=f:read("*a")
  f:close()
  local ok,res=pcall(run,round,request)
  if not ok then
    local code=type(res)=="table" and res.error or res
    res=type(code)=="string" and code:match("^[A-Z0-9_]+$") or "RENDER_FAILED"
  end
  local out=assert(io.open(file..".tmp","wb"))
  assert(out:write(res));out:close()
  assert(os.rename(file..".tmp",file..".ready"))
  round=round+1
  if ok then r.defer(poll) end
end
r.defer(poll)
