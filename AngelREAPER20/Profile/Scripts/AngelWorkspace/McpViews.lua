-- 安格尔工作台 · 工程只读视图。由 hub.lua 在工作台绑定时加载，使用正在运行的模块。
-- 使用 p 而非 0 查轨道，防止计算途中用户换标签导致跨工程读取。任何计数不代表听感验收。
-- 不传递地址、脚本参数、绝对媒体路径或未提交文本。检查器只在明确请求时执行。
return function(M,W,H,F,G)
  local r=reaper
  local modules={}
  local function get(name)
    -- 名称完全由下方固定分支给出。管弦和健康检查器的局部缓存随工作台结束回收。
    -- 管弦扫描复用工作台的同一个缓存实例，调用无需点亮管弦 UI。
    if name=='ArtDesk' and M.modules then return assert(M.modules.get('orch')) end
    if not modules[name] then
      modules[name]=assert(loadfile(M.dir..name..'.lua'))(M)
    end
    return modules[name]
  end
  local function short(s)
    -- 保留 UTF-8 边界。避免异常长的轨名/备注挤占整次工具返回预算。
    if type(s)~='string' or #s<=1024 then return s end
    return s:sub(1,(utf8.offset(s,0,1025) or 1)-1)..'…'
  end
  local function subset(src,keys)
    -- 只投射经过审核的标量字段。未来新增的指针或详细路径不会自动进入工具返回。
    local dst={}
    for k in keys:gmatch('%S+') do
      local v=src[k]
      if type(v)=='boolean' or type(v)=='string' or type(v)=='number' then dst[k]=short(v) end
    end
    return dst
  end
  local space={electronic=true,pop=true,orchestra=true,film=true,video=true,game=true}
  local function view(p,q,offset,limit)
    local kind=q[6]
    local out={workspace=W.id or M.current(p),saved_workspace=M.get(p,'profile'),revision=q[3]}
    if kind=='overview' then
      out.focus=W.focused==true; out.deck=W.deckActive==true; out.mixer=W.mixing==true
      out.recording=r.GetPlayStateEx(p)&4~=0; out.dirty=r.IsProjectDirty(p)~=0
      out.sampler={visible=G.visible==true,enabled=G.enabled==true,multiple=G.multi==true}
      out.monitoring_chain=G.fx and G.fx.monitor==true or false
    elseif kind=='sheet' then
      local key=q[9]~='' and q[9] or out.workspace
      if not space[key] then return {error='WORKSPACE_REQUIRED'} end
      -- 仅取工程已提交值。工作台的 16000 字节上限不等于中文字符数。
      out.space=key;out.text=M.dec(M.get(p,'page_'..key))
    elseif kind=='todos' then
      local total=r.CountTracks(p)
      out.tracks={}
      for i=offset,math.min(total,offset+limit)-1 do
        local tr=r.GetTrack(p,i)
        local guid=r.GetTrackGUID(tr)
        if M.get(p,'todo'..guid)=='1' then
          local note,source=M.note(p,tr)
          out.tracks[#out.tracks+1]={guid=guid:gsub('[{}%-]',''),index=i+1,
            name=short(select(2,r.GetTrackName(tr))),note=short(note),source=source}
        end
      end
      -- 分页起点按工程轨道编号计算，空页也可能还有下一页。
      if offset+limit<total then out.next_offset=offset+limit end
    elseif kind=='compare' then
      -- 版本标识只能命中本机本工程的已存快照。原始 TRACK 块和插件二进制状态绝不离开工作台。
      -- 独立 MCP 查询可能早于打开版本页，按需装配注册 J.versions 的实例。
      if M.modules then M.modules.get('versions') end
      if not (M.studio and M.studio.versions and M.versions and M.versions.compare) then
        return {error='WORKSPACE_NOT_READY'}
      end
      local match
      for _,row in ipairs(M.studio.versions(p)) do
        if row.id==q[9] then match=row;break end
      end
      if not match then return {error='VERSION_UNAVAILABLE'} end
      if r.GetPlayStateEx(p)~=0 then return {error='STOP_FIRST'} end
      local compare,reason=M.versions.compare(p,match)
      if not compare then return {error='COMPARE_UNAVAILABLE',reason=reason} end
      out.version_id=match.id;out.summary=compare.summary;out.fx_changes={}
      -- 公开有界的混音差异，绝不返回插件块、本地文件位置或原始 MIDI。
      out.mix_changes={}
      for i,s in ipairs(compare.params or {}) do out.mix_changes[i]=short(s) end
      local changes=compare.diffs or {}
      out.total=#changes
      for i=offset+1,math.min(#changes,offset+limit) do
        out.fx_changes[#out.fx_changes+1]=subset(changes[i],'name available left')
      end
      if offset+limit<#changes then out.next_offset=offset+limit end
    elseif kind=='tasks' or kind=='versions' then
      local getter=M.studio and M.studio[kind=='versions' and 'versions' or 'list']
      if not getter then return {error='WORKSPACE_NOT_READY'} end
      local rows=getter(p) or {}
      out.rows={};out.total=#rows
      for i=offset+1,math.min(#rows,offset+limit) do
        out.rows[#out.rows+1]=subset(rows[i],'id title time guid kind done item space unit pos')
      end
      if offset+limit<#rows then out.next_offset=offset+limit end
    else return {error='UNKNOWN_VIEW'} end
    return out
  end

  local function run(p,target,q)
    local act,offset,limit=q[5],tonumber(q[8]),tonumber(q[10])
    if not offset or offset%1~=0 or offset<0 or offset>100000 or not limit or
       limit%1~=0 or limit<1 or limit>100 then return {error='BAD_PAGE'} end
    if act=='studio.view' then return view(p,q,offset,limit) end
    -- 避免采样录制时触发重型全工程扫描。播放可查单轨，结果限量分页。
    if r.GetPlayStateEx(p)&4~=0 then return {error='RECORDING'} end
    if act=='studio.health' then
      local data=get('Health').scan(p,limit)
      local out=subset(data,'tracks items regions truncated error')
      out.counts=subset(data.counts or {},'error warn info')
      out.issues={}
      for _,row in ipairs(data.issues or {}) do
        out.issues[#out.issues+1]=subset(row,'kind level message track time guid')
      end
      return out
    elseif act=='studio.sync' then
      local ms=tonumber(q[9]);local scope=q[6]
      if not ms or not (ms>=-600000 and ms<=600000) or (scope~='selected' and scope~='source') then
        return {error='INVALID_SYNC'}
      end
      local data=get('SyncBatch').plan(p,ms,scope,limit)
      local out=subset(data,'eligible skipped scope ms truncated error')
      out.rows={};out.preview_only=true;out.writes_performed=0
      for _,row in ipairs(data.rows or {}) do
        local v=subset(row,'guid track time from to rate skip')
        if type(row.source)=='string' then v.source=short(M.file(row.source)) end
        out.rows[#out.rows+1]=v
      end
      return out
    elseif act=='studio.orchestra' then
      local orch=get('ArtDesk')
      local count=r.CountTracks(p)
      local out={tracks={},audible_verified=false,track_count=count}
      local audit=q[6]=='audit'
      if q[9]=='programs' and not target then return {error='TRACK_REQUIRED'} end
      -- 最多八轨、每页最多 160 条明细。保留实际截断标志，禁止把静音检查当作发声证据。
      local first=target and 0 or offset
      local last=target and 0 or math.min(offset+7,count-1)
      local maxIssues=math.min(limit,math.floor(160/math.max(1,last-first+1)))
      for i=first,last do
        local tr=target or r.GetTrack(p,i)
        local item=subset(orch.inspect(p,tr),'name role bank plugin pluginState blocked ready readiness warning delayMs offsetFlags source delaySamples checked required low high checkedAt invalidOutputs totalPrograms checkedPrograms protectedPrograms version')
        if target and q[9]=='programs' then
          -- 输出同一套候选键和风险；只读查询既不能试听，也不能把未经核听的条目标为通过。
          local ctx=orch.context(p,tr)
          item.programs={}
          item.role_bound=ctx and ctx.manual==true or false
          if ctx and ctx.role then
            local rows=orch.probes(ctx.role,ctx.checks,true)
            for _,entry in ipairs(rows) do
              item.programs[#item.programs+1]=subset(entry,'pc key title problem confirmed')
            end
          end
        end
        item.guid=r.GetTrackGUID(tr):gsub('[{}%-]','')
        item.index=math.floor(r.GetMediaTrackInfo_Value(tr,'IP_TRACKNUMBER'))
        if audit then
          local result=orch.audit(p,tr,maxIssues)
          item.issues={};item.truncated=result.truncated==true
          item.counts=result.counts
          for _,row in ipairs(result.issues or {}) do
            item.issues[#item.issues+1]=subset(row,'kind message time channel key velocity pc')
          end
        end
        out.tracks[#out.tracks+1]=item
      end
      if not target and last+1<count then out.next_offset=last+1 end
      return out
    end
    return {error='UNKNOWN_VIEW'}
  end
  return function(p,target,q)
    local result=run(p,target,q)
    if r.EnumProjects(-1,'')~=p or 'r'..r.GetProjectStateChangeCount(p)~=q[3] then
      return {error='PROJECT_CHANGED'}
    end
    result.revision=q[3]
    return result
  end
end
