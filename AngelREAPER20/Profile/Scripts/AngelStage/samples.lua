local S,R={},reaper
local ns='Angel.SpiderLily.Stage'
local roots,files,queue,seen={}, {}, {}, {}
local audio={wav=true,flac=true,ogg=true,mp3=true,aif=true,aiff=true,opus=true,wv=true}
local head,playing,filtered,needle,truncated
local B=dofile(debug.getinfo(1,'S').source:match('^@(.*[/\\])')..'browser.lua')
S.browser=B
-- 工作台、掌机与 MCP 以工程内 18 个固定槽为准，列表和撤销使用同一套键。
S.slots=dofile(debug.getinfo(1,'S').source:match('^@(.*[/\\])')..'McpSlots.lua')(B)
local cached,finished=false,false
local pending
local PP = dofile(debug.getinfo(1,'S').source:match('^@(.*[/\\])') .. 'play_plan.lua')
local function restart()
  pending=nil
  cached,finished=false,false
  files,queue,seen,head,filtered,needle,truncated={},{},{},1,{},nil,false
  for _,root in ipairs(roots) do queue[#queue+1]={path=root,n=0,sub=0,depth=0} end
end
for i=1,8 do
  local root=R.GetExtState(ns,'root'..i)
  if root~='' then roots[#roots+1]=root end
end
restart()
if #roots>0 then
  local previous=B.restore(roots)
  if previous and #previous>0 then pending=previous end
end
function S.library()
  local menu={'添加目录','重新扫描'}
  for _,p in ipairs(roots) do menu[#menu+1]='移除：'..p:gsub('|',' ') end
  gfx.x,gfx.y=gfx.mouse_x,gfx.mouse_y
  local n=gfx.showmenu(table.concat(menu,'|'))
  if n==0 then return false end
  if n==1 then
    if #roots>=8 then return nil,'已达到 8 个目录上限' end
    local ok,path=R.GetUserInputs('采样库',1,'目录完整路径,extrawidth=240','')
    if not ok then return false end
    path=path:gsub('^%s*"?', ''):gsub('"?%s*$', ''):gsub('\\','/'):gsub('/+$','')
    if not path:match('^%a:/[^/]') then return nil,'请选择盘符下的具体目录' end
    for _,old in ipairs(roots) do if old:lower()==path:lower() then return nil,'目录已添加' end end
    if not R.EnumerateFiles(path,0) and not R.EnumerateSubdirectories(path,0) then return nil,'目录为空或无法读取' end
    roots[#roots+1]=path
  elseif n>=3 then table.remove(roots,n-2) end
  for i=1,8 do R.SetExtState(ns,'root'..i,roots[i] or '',true) end
  -- 目录变更后先提交空索引。即使全删或扫描中断，旧目录也不会继续出现在 MCP 搜索中。
  B.save(roots,{})
  restart()
  return true
end
local function match(row)
  if needle:find(":",1,true) then return B.matches(row,needle) end
  for s in needle:gmatch('%S+') do if not row.lower:find(s,1,true) then return false end end
  return true
end
function S.tick()
  if finished then return end
  if pending then
    local start=R.time_precise()
    for i=#files+1,math.min(#files+400,#pending) do
      local row=B.row(pending[i])
      files[i]=row
      seen[row.lower]=true
      if needle and match(row) then filtered[#filtered+1]=row end
      if R.time_precise()-start>.0025 then break end
    end
    if #files==#pending then
      pending=nil cached=true finished=true queue={} head=1
    end
    return
  end
  if truncated or not queue[head] then
    finished=true
    if not truncated and #roots>0 then B.save(roots,files) end
    return
  end
  local start=R.time_precise()
  for _=1,120 do
    local d=queue[head]
    if not d or R.time_precise()-start>.0025 then break end
    if #files>=100000 or #queue>=12000 then truncated=true break end
    local name=d.n>=0 and R.EnumerateFiles(d.path,d.n)
    if name then
      d.n=d.n+1
      local path=d.path..'/'..name
      local key=path:lower()
      if audio[key:match('%.(%w+)$')] and not seen[key] then
        seen[key]=true
        local row=B.row(path)
        files[#files+1]=row
        if needle and match(row) then filtered[#filtered+1]=row end
      end
    else
      d.n=-1
      local sub=d.depth<10 and R.EnumerateSubdirectories(d.path,d.sub)
      if sub then
        d.sub=d.sub+1
        if sub:sub(1,1)~='.' then queue[#queue+1]={path=d.path..'/'..sub,n=0,sub=0,depth=d.depth+1} end
      else head=head+1 end
    end
  end
end
function S.status()
  if #roots==0 then return '请用「库管理」添加采样目录' end
  if pending then return ('加载索引  %d / %d'):format(#files,#pending) end
  if finished and #files==0 then return '未找到采样，请在「库管理」检查目录并重新扫描' end
  return (cached and '缓存 · 变更后请重新扫描' or truncated and '已达扫描上限' or queue[head] and '扫描中' or '已索引')..'  '..#files..'    /    候选 '..#S.basket()..' / 18'
end
function S.rows(q)
  if q=='' then return files end
  q=q:lower()
  if q~=needle then
    needle=q:lower() filtered={}
    for _,row in ipairs(files) do if match(row) then filtered[#filtered+1]=row end end
  end
  return filtered
end
function S.basket()
  S.slots.refresh()
  return S.slots.items
end
S.collect=S.slots.collect
S.collectMedia = R.GetExtState(ns,'sample_collect')=='1'
function S.setCollect(on)
  S.collectMedia=on and true or false
  R.SetExtState(ns,'sample_collect',S.collectMedia and '1' or '0',true)
  return S.collectMedia
end
local function sameFile(a,b)
  local fa=io.open(a,'rb') local fb=io.open(b,'rb')
  if not fa or not fb then if fa then fa:close() end if fb then fb:close() end return false end
  local sa=fa:seek('end') local sb=fb:seek('end')
  fa:seek('set',0) fb:seek('set',0)
  local same=(sa==sb)
  while same do
    local ca=fa:read(65536) local cb=fb:read(65536)
    if not ca and not cb then break end
    if ca~=cb then same=false break end
  end
  fa:close() fb:close() return same
end
function S.mediaTarget(path)
  local _,fn=R.EnumProjects(-1,'')
  if not fn or fn=='' then return nil,'工程尚未保存：请先保存工程再收录素材' end
  local dir=fn:match('^(.*)[/\\][^/\\]+$')
  if not dir or dir=='' then return nil,'无法确定工程目录' end
  local name=path:match('[^/\\]+$')
  local media=dir..'/Media'
  return media..'/'..name, media, name, dir
end
function S.stageToMedia(path)
  local dst,media,name,dir=S.mediaTarget(path)
  if not dst then return nil,media end
  if not R.file_exists(path) then return nil,'原文件离线：'..tostring(path) end
  if R.file_exists(dst) then
    if sameFile(path,dst) then return dst,'exists' end
    return nil,'同名文件已存在且内容不同，未覆盖：'..dst
  end
  R.RecursiveCreateDirectory(media,0)
  local fi=io.open(path,'rb')
  if not fi then return nil,'无法读取原文件' end
  local expected=fi:seek('end')
  if not expected or not fi:seek('set',0) then fi:close() return nil,'无法读取原文件长度' end
  local fo,err=io.open(dst,'wb')
  if not fo then fi:close() return nil,'无法写入：'..tostring(err) end
  local size=0
  while true do
    local chunk=fi:read(262144)
    if not chunk then break end
    local w,werr=fo:write(chunk)
    if not w then fi:close() fo:close() os.remove(dst) return nil,'写入失败：'..tostring(werr) end
    size=size+#chunk
  end
  fi:close() local closed=fo:close()
  local chk=io.open(dst,'rb') local got=chk and chk:seek('end') or -1 if chk then chk:close() end
  if not closed or got~=expected or got~=size then os.remove(dst) return nil,'复制校验失败' end
  return dst,'copied'
end
function S.relink(dir)
  if #roots>0 and (not finished or truncated) then return nil,'索引不完整，请等扫描结束或使用手动候选' end
  dir=dir or ''
  if dir=='' then return nil,'请提供重定位目录' end
  if not R.EnumerateFiles(dir,0) and not R.EnumerateSubdirectories(dir,0) then return nil,'目录为空或无法读取：'..dir end
  local index={}
  for _,row in ipairs(files) do
    local n=tostring(row.name or ''):lower()
    if n~='' then
      index[n]=index[n] or {}
      index[n][#index[n]+1]=row.path
    end
  end
  local here={}
  local i=0
  while true do
    local nm=R.EnumerateFiles(dir,i)
    if not nm then break end
    local low=nm:lower()
    here[low]=here[low] or {}
    here[low][#here[low]+1]=dir..'/'..nm
    i=i+1
    if i>100000 then break end
  end
  local proj=R.EnumProjects(-1,'')
  local plan,offline,ambiguous={},0,0
  for ti=0,R.CountTracks(proj)-1 do
    local tr=R.GetTrack(proj,ti)
    for ii=0,R.CountTrackMediaItems(tr)-1 do
      local it=R.GetTrackMediaItem(tr,ii)
      for tk=0,R.CountTakes(it)-1 do
        local take=R.GetTake(it,tk)
        local src=R.GetMediaItemTake_Source(take)
        local path=src and R.GetMediaSourceFileName(src,'') or ''
        if path~='' and not R.file_exists(path) then
          offline=offline+1
          local base=path:match('[^/\\]+$')
          local cands,seenC={},{}
          for _,p0 in ipairs((index[tostring(base or ''):lower()] or {})) do if R.file_exists(p0) and not seenC[p0] then seenC[p0]=true cands[#cands+1]=p0 end end
          for _,p0 in ipairs((here[tostring(base or ''):lower()] or {})) do if R.file_exists(p0) and not seenC[p0] then seenC[p0]=true cands[#cands+1]=p0 end end
          if #cands==1 then
            plan[#plan+1]={take=take,item=it,old=path,new=cands[1],name=base}
          elseif #cands>1 then
            ambiguous=ambiguous+1
          end
        end
      end
    end
  end
  if offline==0 then return true,{plan=0,offline=0,ambiguous=0,msg='工程里没有离线素材'} end
  if #plan==0 then return nil,('离线 %d 项，其中歧义/多候选 %d 项，没有唯一匹配，未改动'):format(offline,ambiguous) end
  local lines={('重定位离线素材：找到唯一匹配 %d 项（离线共 %d 项，歧义 %d 项）'):format(#plan,offline,ambiguous)}
  for k,v in ipairs(plan) do
    if k<=6 then lines[#lines+1]=(v.name or '')..'  →  '..v.new end
  end
  if #plan>6 then lines[#lines+1]=('…… 其余 %d 项'):format(#plan-6) end
  if R.MB(table.concat(lines,'\n'),'安格尔：重定位素材',4)~=6 then return nil,'已取消重定位' end
  local done,skipped=0,0
  R.Undo_BeginBlock2(proj)
  for _,v in ipairs(plan) do
    if R.ValidatePtr2(proj,v.item,'MediaItem*') and R.ValidatePtr2(proj,v.take,'MediaItem_Take*') and R.file_exists(v.new) then
      local newsrc=R.PCM_Source_CreateFromFile(v.new)
      if newsrc then
        R.SetMediaItemTake_Source(v.take,newsrc)
        local got=R.GetMediaSourceFileName(R.GetMediaItemTake_Source(v.take),'')
        if got==v.new then done=done+1 else skipped=skipped+1 end
      else skipped=skipped+1 end
    else skipped=skipped+1 end
  end
  R.Undo_EndBlock2(proj,'安格尔：重定位离线素材',-1)
  R.SetExtState(ns,'relink_last',('dir=%s;done=%d;skip=%d'):format(dir,done,skipped),true)
  return true,{done=done,skipped=skipped,offline=offline,ambiguous=ambiguous,
    msg=('已重定位 %d 项，跳过 %d 项（离线 %d，歧义 %d）'):format(done,skipped,offline,ambiguous)}
end
function S.stop()
  if playing then
    pcall(R.CF_Preview_Stop,playing)
    playing=nil
  end
  S.playingPath=nil S.paused=false
  return true
end
-- Right-click a sample: play from the start, or pause if it is playing.
-- There is no resume; right-clicking again starts over.
function S.previewToggle(row)
  if playing and S.playingPath==row.path then
    S.stop()
    return true,'试听已暂停'
  end
  S.offsetFrac=0
  return S.preview(row)
end
function S.reset() S.stop() B.clear() S.slots.revision=nil end
S.sync = R.GetExtState(ns,'sample_sync')=='1'
S.offsetFrac = 0
S.rate = tonumber(R.GetExtState(ns,'sample_rate')) or 1
if S.rate~=0.5 and S.rate~=1 and S.rate~=2 then S.rate=1 end
function S.setRate(r)
  S.rate = (r==0.5 or r==2) and r or 1
  R.SetExtState(ns,'sample_rate',tostring(S.rate),true)
  return true
end
S.syncNote = nil
function S.setSync(on)
  S.sync = on and true or false
  R.SetExtState(ns,'sample_sync',S.sync and '1' or '0',true)
  return true
end
function S.preview(row)
  if B.prioritize then pcall(B.prioritize,row) end
  S.syncNote=nil
  if not (R.CF_CreatePreview and R.CF_Preview_Play and R.CF_Preview_Stop) then return nil,'试听需要 SWS 扩展，未插入素材' end
  if R.GetPlayState()&4~=0 then return nil,'录音中不能试听' end
  S.stop()
  if not R.file_exists(row.path) then return nil,'文件离线' end
  local src=R.PCM_Source_CreateFromFile(row.path)
  if not src then return nil,'音频无法打开' end
  local len=R.GetMediaSourceLength(src)
  local ok,preview=pcall(R.CF_CreatePreview,src)
  R.PCM_Source_Destroy(src)
  if not ok or not preview then return nil,'试听不可用' end
  playing=preview
  if R.CF_Preview_SetValue then R.CF_Preview_SetValue(preview,'D_VOLUME',PP.previewGain(S.volDb)) end
  if S.offsetFrac and S.offsetFrac>0 and len and len>0 then
    R.CF_Preview_SetValue(preview,'D_POSITION',S.offsetFrac*len)
  end
  local plan=PP.plan({len=len or 0,bpm=row.bpm,manual=S.rate,sync=S.sync,pos=R.GetCursorPosition()})
  local rate=plan.rate
  S.lastPlan=plan
  if rate~=1 then
    local okr=R.CF_Preview_SetValue(preview,'D_PLAYRATE',rate)
    if okr~=false then
      R.CF_Preview_SetValue(preview,'B_PPITCH',1)
      R.CF_Preview_SetValue(preview,'B_LOOP',1)
      if len and len>0 then
        S.syncNote=(plan.synced and ('同步 ×%.4f · %.2f s（工程 %.1f / 采样 %d BPM，保调）'):format(rate,plan.length,plan.dstBpm,row.bpm)
          or ('速率 ×%.2f · %.2f s（保调）'):format(rate,plan.length))
      end
    end
  elseif S.sync and not row.bpm then
    S.syncNote='文件名无 BPM，按原速试听'
  end
  if not R.CF_Preview_Play(preview) then S.stop() return nil,'无法播放试听' end
  S.playingPath=row.path S.paused=false
  return true
end
function S.insert(row,guid)
  local proj=R.EnumProjects(-1,'')
  local t
  for i=0,R.CountTracks(proj)-1 do
    local tr=R.GetTrack(proj,i)
    if R.GetTrackGUID(tr)==guid then t=tr break end
  end
  if not t then return nil,'请先选择轨道' end
  S.stop()
  if not R.file_exists(row.path) then return nil,'文件离线' end
  local _,name=R.GetTrackName(t,'')
  local pos=S.insertPos or R.GetCursorPosition()
  local usePath=row.path
  if S.collectMedia then
    local dst,why=S.mediaTarget(row.path)
    if not dst then return nil,why end
    usePath=dst
  end
  local src=R.PCM_Source_CreateFromFile(row.path)
  if not src then return nil,'不能打开音频' end
  local len,beats=R.GetMediaSourceLength(src)
  local function abort(msg) R.PCM_Source_Destroy(src) return nil,msg end
  if not len or len<=0 or beats then return abort('不支持此音频') end
  local plan=PP.plan({len=len,bpm=row.bpm,manual=S.rate,sync=S.sync,pos=pos})
  local hd=S.handles and S.handles(row.path) or {start=0,finish=1,gainDb=0}
  local trimStart=hd.start*len
  local flen=plan.length*(hd.finish-hd.start)
  local confirm=('插入：%s\n目标：%d · %s\n位置：%.3f 秒，时长 %.3f 秒（×%.4f%s）'):format(usePath,R.CSurf_TrackToID(t,false),name,pos,flen,plan.rate,
    plan.synced and (('，同步 %d→%.1f BPM'):format(row.bpm,plan.dstBpm)) or '，原速/手动倍率')
  if S.collectMedia then confirm=confirm..'\n确认后收录到工程 Media，同名不同内容将跳过。' end
  if R.MB(confirm,'确认插入',4)~=6 then return abort('已取消') end
  if proj~=R.EnumProjects(-1,'') or not R.ValidatePtr2(proj,t,'MediaTrack*') or R.GetTrackGUID(t)~=guid or not R.file_exists(row.path) then return abort('目标已变化') end
  if R.GetPlayState()&4~=0 or R.GetGlobalAutomationOverride()>=2 or R.GetMediaTrackInfo_Value(t,'I_AUTOMODE')>=2 or R.GetMediaTrackInfo_Value(t,'I_FREEMODE')~=0 then return abort('录音、自动化写入或特殊泳道下禁止插入') end
  for i=0,R.CountTrackMediaItems(t)-1 do
    local item=R.GetTrackMediaItem(t,i)
    local a=R.GetMediaItemInfo_Value(item,'D_POSITION')
    if a<pos+flen and a+R.GetMediaItemInfo_Value(item,'D_LENGTH')>pos then return abort('目标范围已有片段') end
  end
  if S.collectMedia then
    if S.mediaTarget(row.path)~=usePath then return abort('工程路径已变化') end
    local ok,dst,why=pcall(S.stageToMedia,row.path)
    if not ok or not dst then return abort(why or dst or '收录失败') end
    local copy=R.PCM_Source_CreateFromFile(dst)
    if not copy then return abort('无法打开收录后的音频') end
    R.PCM_Source_Destroy(src)
    src=copy
  end
  R.Undo_BeginBlock2(proj)
  local item
  local ok,err=pcall(function()
    item=assert(R.AddMediaItemToTrack(t))
    local take=assert(R.AddTakeToMediaItem(item))
    assert(R.SetMediaItemTake_Source(take,src))
    src=nil
    assert(R.SetMediaItemInfo_Value(item,'D_POSITION',pos))
    if math.abs(plan.rate-1)>1e-9 then
      assert(R.SetMediaItemTakeInfo_Value(take,'D_PLAYRATE',plan.rate))
      R.SetMediaItemTakeInfo_Value(take,'B_PPITCH',1)
    end
    if trimStart>0 then R.SetMediaItemTakeInfo_Value(take,'D_STARTOFFS',trimStart) end
    if hd.gainDb and hd.gainDb~=0 then R.SetMediaItemInfo_Value(item,'D_VOL',10^(hd.gainDb/20)) end
    assert(R.SetMediaItemInfo_Value(item,'D_LENGTH',flen))
    assert(math.abs(R.GetMediaItemInfo_Value(item,'D_LENGTH')-flen)<1e-4)
    assert(math.abs(R.GetMediaItemInfo_Value(item,'D_POSITION')-pos)<1e-6)
    R.GetSetMediaItemTakeInfo_String(take,'P_NAME',row.name,true)
  end)
  if not ok and item then pcall(R.DeleteTrackMediaItem,t,item) end
  R.Undo_EndBlock2(proj,'安格尔：插入采样',-1)
  if src then R.PCM_Source_Destroy(src) end
  R.UpdateArrange()
  return ok,err
end

-- 1.0 E01/E04/C02 additions
local X=dofile(debug.getinfo(1,'S').source:match('^@(.*[/\\])')..'final.lua')
S.handles=X.handles
S.setHandles=X.setHandles
function S.insertAt(row,guid,mode)
  local pos=R.GetCursorPosition()
  if mode=='snap' and R.SnapToGrid then pos=R.SnapToGrid(0,pos)
  elseif mode=='bar' then
    local _,bar=R.TimeMap2_timeToBeats(0,pos)
    if not bar or bar<0 then return nil,'无法定位小节' end
    pos=R.TimeMap_GetMeasureInfo(0,bar)
  end
  S.insertPos=pos
  local ran,ok,why=pcall(S.insert,row,guid)
  S.insertPos=nil
  if not ran then return nil,ok end
  return ok,why
end
function S.indexStats()
  return {roots=#roots,files=#files,queued=#queue-head+1,finished=finished,truncated=truncated or false,cached=cached}
end
-- Incremental: adding a root queues only that root; existing index is kept.
function S.addRootIncremental(path)
  if pending then return nil,'请等待索引加载完成' end
  if not R.EnumerateFiles(path,0) and not R.EnumerateSubdirectories(path,0) then return nil,'目录为空或无法读取' end
  path=tostring(path or ''):gsub('\\','/'):gsub('/+$','')
  if not path:match('^%a:/[^/]') and not path:match('^/[^/]') then return nil,'目录路径无效' end
  for _,old in ipairs(roots) do if old:lower()==path:lower() then return nil,'目录已添加' end end
  if #roots>=8 then return nil,'已达到 8 个目录上限' end
  roots[#roots+1]=path
  for i=1,8 do R.SetExtState(ns,'root'..i,roots[i] or '',true) end
  queue[#queue+1]={path=path,n=0,sub=0,depth=0}
  finished=false cached=false
  return true,('已增量加入目录，现索引 %d 个文件，继续扫描中'):format(#files)
end
local function offlineTakes()
  local proj=R.EnumProjects(-1,'')
  local out={}
  for ti=0,R.CountTracks(proj)-1 do
    local tr=R.GetTrack(proj,ti)
    for ii=0,R.CountTrackMediaItems(tr)-1 do
      local it=R.GetTrackMediaItem(tr,ii)
      for tk=0,R.CountTakes(it)-1 do
        local take=R.GetTake(it,tk)
        local src=R.GetMediaItemTake_Source(take)
        local path=src and R.GetMediaSourceFileName(src,'') or ''
        if path~='' and not R.file_exists(path) then
          out[#out+1]={track=ti,item=ii,take=tk,old=path,name=path:match('[^/\\]+$')}
        end
      end
    end
  end
  return out
end
function S.relinkCandidates(dir)
  local byName={}
  for _,row in ipairs(files) do
    local n=tostring(row.name or ''):lower()
    byName[n]=byName[n] or {} byName[n][#byName[n]+1]=row.path
  end
  if dir and dir~='' then
    local i=0
    while true do
      local nm=R.EnumerateFiles(dir,i) if not nm then break end
      local low=nm:lower() byName[low]=byName[low] or {}
      byName[low][#byName[low]+1]=dir..'/'..nm i=i+1 if i>100000 then break end
    end
  end
  local out={}
  for _,o in ipairs(offlineTakes()) do
    o.candidates=byName[tostring(o.name or ''):lower()] or {}
    out[#out+1]=o
  end
  return out
end
function S.relinkOne(entry,candidate)
  if not entry or not candidate or not R.file_exists(candidate) then return nil,'候选文件不存在' end
  local proj=R.EnumProjects(-1,'')
  local tr=R.GetTrack(proj,entry.track)
  local it=tr and R.GetTrackMediaItem(tr,entry.item)
  local take=it and R.GetTake(it,entry.take)
  if not take then return nil,'目标片段已变化，请重新扫描' end
  local cur=R.GetMediaSourceFileName(R.GetMediaItemTake_Source(take),'')
  if cur~=entry.old then return nil,'目标源已变化，未改动' end
  local sess=X.session{label='安格尔：重定位单个素材'}
  return sess:run{
    confirm=('把离线素材\n%s\n替换为\n%s ？'):format(entry.old,candidate),
    write=function()
      local src=R.PCM_Source_CreateFromFile(candidate)
      if not src then return nil,'候选文件无法打开' end
      R.SetMediaItemTake_Source(take,src)
      return candidate
    end,
    verify=function() return R.GetMediaSourceFileName(R.GetMediaItemTake_Source(take),'')==candidate end,
  }
end
-- Folder tree + tags (2026-12-28)
local scriptDir=debug.getinfo(1,'S').source:match('^@(.*[/\\])')
S.expanded={}
local treeRev=0
local treeCache,treeCacheKey,treeBuiltAt= nil,nil,0
function S.toggleDir(dir)
  S.expanded[dir]=not S.expanded[dir]
  treeRev=treeRev+1
end
function S.tree()
  local key=#files..':'..(finished and 1 or 0)..':'..treeRev..':'..#roots
  if treeCache and treeCacheKey==key then return treeCache end
  -- While scanning/loading, rebuilding the tree every frame stalls the UI
  -- (play cursor freezes); rebuild at most twice a second until finished.
  if treeCache and not finished and R.time_precise()-treeBuiltAt<0.5 then return treeCache end
  treeBuiltAt=R.time_precise()
  local rootNodes={}
  for _,root in ipairs(roots) do
    if S.expanded[root]==nil then S.expanded[root]=true end
    rootNodes[#rootNodes+1]={name=root:match('[^/]+$') or root,dir=root,dirs={},files={},count=0}
  end
  local function findRoot(path)
    for _,rn in ipairs(rootNodes) do
      if path:sub(1,#rn.dir+1)==rn.dir..'/' then return rn end
    end
  end
  for _,row in ipairs(files) do
    local rn=findRoot(row.path)
    if rn then
      local rel=row.path:sub(#rn.dir+2)
      local node=rn
      node.count=node.count+1
      local dirPart=rel:match('^(.*)/[^/]+$')
      if dirPart then
        local cur=rn.dir
        for part in dirPart:gmatch('[^/]+') do
          cur=cur..'/'..part
          if not node.dirs[part] then node.dirs[part]={name=part,dir=cur,dirs={},files={},count=0} end
          node=node.dirs[part]
          node.count=node.count+1
        end
      end
      node.files[#node.files+1]=row
    end
  end
  local out={}
  local function emit(node,depth)
    out[#out+1]={isFolder=true,dir=node.dir,name=node.name,depth=depth,count=node.count,label=node.name}
    if not S.expanded[node.dir] then return end
    local names={}
    for n in pairs(node.dirs) do names[#names+1]=n end
    table.sort(names,function(a,b) return a:lower()<b:lower() end)
    for _,n in ipairs(names) do emit(node.dirs[n],depth+1) end
    local fs={table.unpack(node.files)}
    table.sort(fs,function(a,b) return a.name:lower()<b.name:lower() end)
    for _,row in ipairs(fs) do row.depth=depth+1 out[#out+1]=row end
  end
  for _,rn in ipairs(rootNodes) do emit(rn,0) end
  treeCache,treeCacheKey=out,key
  return out
end

local tagFile=scriptDir..'sample_tags.txt'
local tagList,tagMap,tagsLoaded={}, {}, false
local function cleanTagName(n) return tostring(n or ''):gsub('[\t\r\n|]',''):match('^%s*(.-)%s*$') end
local function loadTags()
  if tagsLoaded then return end
  tagsLoaded=true
  local f=io.open(tagFile,'r')
  if not f then return end
  for rawLine in f:lines() do
    local line=rawLine:gsub('\r$','')
    local kind,a,b=line:match('^([^\t]+)\t([^\t]*)\t(.*)$')
    if kind=='TAG' and a~='' then
      tagList[#tagList+1]={name=a,color=tonumber(b,16) or 0xC81E3A}
    elseif kind=='MAP' and a~='' and b~='' then
      tagMap[a]=tagMap[a] or {}
      tagMap[a][b]=true
    end
  end
  f:close()
end
local function saveTags()
  local f=io.open(tagFile..'.part','w')
  if not f then return false end
  for _,tg in ipairs(tagList) do f:write(('TAG\t%s\t%06X\n'):format(tg.name,tg.color)) end
  for path,set in pairs(tagMap) do
    for name in pairs(set) do f:write(('MAP\t%s\t%s\n'):format(path,name)) end
  end
  if not f:close() then return false end
  os.remove(tagFile)
  return os.rename(tagFile..'.part',tagFile)
end
function S.tagList() loadTags() return tagList end
function S.tagsOf(path)
  loadTags()
  local out={}
  local set=tagMap[path]
  if set then
    for _,tg in ipairs(tagList) do if set[tg.name] then out[#out+1]=tg end end
  end
  return out
end
function S.hasTag(path,name) loadTags() return tagMap[path] and tagMap[path][name] or false end
function S.tagCount(name)
  loadTags()
  local n=0
  for _,set in pairs(tagMap) do if set[name] then n=n+1 end end
  return n
end
function S.addTag(name,color)
  loadTags()
  name=cleanTagName(name)
  if name=='' then return nil,'标签名不能为空' end
  for _,tg in ipairs(tagList) do if tg.name==name then return nil,'标签已存在' end end
  tagList[#tagList+1]={name=name,color=color or 0xC81E3A}
  saveTags()
  return true
end
function S.renameTag(old,new)
  loadTags()
  new=cleanTagName(new)
  if new=='' then return nil,'标签名不能为空' end
  for _,tg in ipairs(tagList) do if tg.name==new and new~=old then return nil,'标签已存在' end end
  for _,tg in ipairs(tagList) do if tg.name==old then tg.name=new end end
  for _,set in pairs(tagMap) do if set[old] then set[old]=nil set[new]=true end end
  saveTags()
  return true
end
function S.setTagColor(name,color)
  loadTags()
  for _,tg in ipairs(tagList) do if tg.name==name then tg.color=color end end
  saveTags()
  return true
end
function S.deleteTag(name)
  loadTags()
  for i,tg in ipairs(tagList) do if tg.name==name then table.remove(tagList,i) break end end
  for _,set in pairs(tagMap) do set[name]=nil end
  saveTags()
  return true
end
function S.toggleTag(path,name)
  loadTags()
  tagMap[path]=tagMap[path] or {}
  if tagMap[path][name] then tagMap[path][name]=nil tagRowsCache=nil saveTags() return false end
  tagMap[path][name]=true
  tagRowsCache=nil
  saveTags()
  return true
end
local tagRowsCache,tagRowsKey
function S.rowsByTag(name)
  loadTags()
  local key=name..':'..#files..':'..(finished and 1 or 0)
  if tagRowsCache and tagRowsKey==key then return tagRowsCache end
  if tagRowsCache and not finished and R.time_precise()-treeBuiltAt<0.5 then return tagRowsCache end
  local out={}
  for _,row in ipairs(files) do
    if tagMap[row.path] and tagMap[row.path][name] then out[#out+1]=row end
  end
  tagRowsCache,tagRowsKey=out,key
  return out
end

return S
