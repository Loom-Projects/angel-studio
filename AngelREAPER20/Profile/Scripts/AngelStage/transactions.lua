-- 安格尔 MCP 3 · 宿主侧事务。
-- 只由 hub.lua 的事件所有者加载，不给客户端传函数、地址或原始撤销命令。
-- 单项与多项共用一个预览。写入前逐字段比较，失败逆序恢复，历史只保留在本次 REAPER 内存。
-- 测试入口为 Studio25/McpQA/test_mcp.py；协议字段与 Scripts/MarineMCP/workflow.py 同步。
return function(ctx)
  local r,ns,lib=reaper,'Angel.Studio','Angel.Pocket.Library'
  local T,plans,history={}, {}, {}
  local name,scoped,pg,put=ctx.name,ctx.scoped,ctx.pg,ctx.put
  local function id() return r.genGuid():gsub('[{}%-]',''):lower() end
  local function required(ok,why) if not ok then error(why,0) end end
  local function same(p) return r.EnumProjects(-1,'')==p end

  -- 快照以 GUID 而非轨号定位；轨道被删除、重建或移动到其他工程后必须重新获取。
  local function track(p,guid)
    if guid=='' then return nil end
    for i=0,r.CountTracks(p)-1 do
      local t=r.GetTrack(p,i)
      if scoped(t):upper()==guid:upper() then return t end
    end
    error('TRACK_CHANGED',0)
  end
  local function text(s,limit)
    s=tostring(s):gsub('%c',' ')
    if #s<=limit then return s end
    return s:sub(1,(utf8.offset(s,0,limit) or 1)-1)..'…'
  end

  -- 一个单元持有 read/write 两个封闭操作。只有宿主拥有旧值，REAPER 以外的调用者不能指定恢复值。
  -- 数值用原始宿主单位保存；显示时才转为十六进制颜色、开关或轨名。
  local function cell(p,op,guid,n,value)
    local tr=track(p,guid)
    local title,read,write,want,fmt,key,preflight
    local function target()
      required(tr and r.ValidatePtr2(p,tr,'MediaTrack*') and scoped(tr):upper()==guid:upper(),'TRACK_CHANGED')
      return tr
    end
    local function field(label,space,k,new)
      title,key,want=label,space..'/'..k,new
      read=function()return pg(p,space,k)end
      write=function(v)put(p,space,k,v)end
    end
    -- 2.0 工程工作空间只改持久默认值。切换窗口会影响未提交的编辑焦点，需用户主动操作。
    if op=='task_done' then
      local M=ctx.workbench()
      local id,state=value:match('^(%x+)|(%a+)$')
      required(M and M.studio and not tr and id and #id<=64 and (state=='on' or state=='off'),'INVALID_TASK')
      local J=M.studio
      -- 任务正文是本地工程内容，不允许 MCP 重建坐标或修改标题。只切换第 6 列的完成标志。
      local function indexed()
        for token in M.get(p,'cue_index'):gmatch('%x+') do if token==id then return true end end
      end
      local k='cue_'..id
      local row=J.split(pg(p,M.ns,k))
      required(indexed() and #row==8,'TASK_MISSING')
      preflight=function() required(indexed(),'TASK_MISSING') end
      row[6]=state=='on' and '1' or '0'
      field('任务 · '..text(row[5],100),M.ns,k,J.join(row))
      fmt=function(v)return J.split(v)[6]=='1' and '已完成' or '待处理' end
    elseif op=='workspace_default' or op=='sheet_append' then
      local M=ctx.workbench()
      required(M and not tr,'WORKSPACE_NOT_READY')
      local spaces={electronic='电子',pop='流行与术曲',orchestra='管弦',film='影视配乐',video='视频配乐',game='游戏音效'}
      if op=='workspace_default' then
        required(spaces[value],'INVALID_WORKSPACE')
        field('工程默认工作空间',M.ns,'profile',value)
        fmt=function(v)return spaces[v] or '未设置' end
      else
        -- 语法「film|内容」明确写入目标，不能根据前台窗口推断，以免跨标签误写。
        local space,content=value:match('^(%a+)|(.+)$')
        required(spaces[space] and content:match('%S'),'INVALID_SHEET')
        local k='page_'..space
        local s=M.dec(pg(p,M.ns,k))
        local new=s=='' and content or s..'\n'..content
        required(#new<=16000,'NOTE_LIMIT')
        field(spaces[space]..' · 手记',M.ns,k,M.enc(new))
        fmt=M.dec
      end
    elseif op=='project_note' or op=='memory' or op=='memory_clear' then
      local k=op=='project_note' and 'notes' or 'memory'
      required(op=='memory_clear' or value:match('%S'),'EMPTY_NOTE')
      local prev=pg(p,ns,k)
      field(k=='notes' and '工程笔记' or '制作记忆',ns,k,op=='memory_clear' and '' or prev=='' and value or prev..'\n'..value)
    elseif op=='basket' or op=='basket_clear' then
      required(n>=1 and n<=18,'INVALID_SLOT')
      local k='basket.'..n
      title='候选 '..string.char(65+(n-1)//6)..((n-1)%6+1)
      -- 路径和缩略波形属于同一次操作，撤销也必须成对恢复。
      key=lib..'/'..k
      read=function()return pg(p,lib,k)..'\0'..pg(p,lib,'basket.wave.'..n)end
      write=function(v)
        local path,wave=v:match('^(.-)%z(.*)$')
        put(p,lib,k,path);put(p,lib,'basket.wave.'..n,wave)
      end
      if op=='basket' then required(ctx.get('shareSamples')=='1' and r.file_exists(value),'SAMPLE_NOT_AVAILABLE') end
      want=(op=='basket' and value or '')..'\0'
      fmt=function(v)return v:match('^([^%z]*)'):match('[^/\\]+$') or '空' end
    else
      required(tr,'TRACK_REQUIRED')
      key=scoped(tr)..'/'..op
      if op=='role' then
        required(#value<=64 and not value:find('%c'),'INVALID_ROLE')
        field('制作角色',ns,'role.'..scoped(tr),value)
      elseif op=='favorite' then
        required(n>=1 and n<=5,'INVALID_SLOT')
        field('收藏 '..n,lib,'fav.'..n,r.GetTrackGUID(tr))
      elseif op=='track_todo' then
        local M=ctx.workbench()
        required(M and (value=='on' or value=='off'),'INVALID_SWITCH')
        field('轨道待办',M.ns,'todo'..r.GetTrackGUID(tr),value=='on' and '1' or '0')
        fmt=function(v)return v=='1' and '待处理' or '完成' end
      elseif op=='offset_ms' then
        -- 延迟只适用于当前已启用、以秒为单位的轨道。保持旁通/样本制设置，拒绝猜测单位。
        -- 不发 MIDI，操作在停止后才可确认；重新检查轨锁和单位以覆盖确认期间状态变化。
        local ms=tonumber(value)
        required(ms and ms>=-500 and ms<=500,'INVALID_DELAY')
        preflight=function()
          required(r.GetPlayStateEx(p)==0,'STOP_FIRST')
          local flag=r.GetMediaTrackInfo_Value(target(),'I_PLAY_OFFSET_FLAG')
          required(flag and (math.floor(flag)&3)==0,'SECONDS_MODE_REQUIRED')
          required(r.GetMediaTrackInfo_Value(target(),'C_LOCK')==0,'TRACK_LOCKED')
        end
        preflight()
        title='轨道回放偏移'
        read=function()return r.GetMediaTrackInfo_Value(target(),'D_PLAY_OFFSET') end
        write=function(v)required(r.SetMediaTrackInfo_Value(target(),'D_PLAY_OFFSET',v),'OFFSET_WRITE_FAILED') end
        fmt=function(v)return ('%+.3f ms'):format(v*1000) end
        want=ms*.001
      elseif op=='track_note' then
        -- 复用工作台当前所选的本地或 SWS 源。SWS 缺失时不创建相互覆盖的副本。
        local M=ctx.workbench()
        required(M and value:match('%S'),'TRACK_NOTES_UNAVAILABLE')
        local original,src=M.note(p,target())
        required(src=='sws' or src=='local','TRACK_NOTES_UNAVAILABLE')
        title='轨道笔记'
        read=function()
          local s,where=M.note(p,target())
          required(src==where,'NOTE_SOURCE_CHANGED')
          return s
        end
        write=function(v)
          if src=='sws' then r.NF_SetSWSTrackNotes(target(),v)
          else required(r.GetSetMediaTrackInfo_String(target(),'P_EXT:AngelNotesText',v,true),'NOTE_WRITE_FAILED') end
          r.MarkProjectDirty(p)
        end
        want=original=='' and value or original..'\n'..value
        required(#want<=16000,'NOTE_LIMIT')
      elseif op=='color' then
        required(value:match('^%x%x%x%x%x%x$'),'INVALID_COLOR')
        title='轨道颜色'
        read=function()return r.GetTrackColor(target())end
        write=function(v) r.SetTrackColor(target(),v) end
        want=r.ColorToNative(tonumber(value:sub(1,2),16),tonumber(value:sub(3,4),16),tonumber(value:sub(5,6),16))|0x1000000
        fmt=function(v)return v==0 and '默认' or ('#%02X%02X%02X'):format(r.ColorFromNative(v&0xffffff))end
      elseif op=='mute' or op=='solo' or op=='send_mute' then
        required(value=='on' or value=='off','INVALID_SWITCH')
        want=value=='on' and (op=='solo' and 2 or 1) or 0
        fmt=function(v)return v>0 and '开' or '关' end
        if op=='send_mute' then
          -- 发送槽从 1 起算。先检查目标、通道对和发送模式，避免改到重排后的路由。
          local function send(k)
            required(n>=1 and n<=r.GetTrackNumSends(target(),0),'SEND_NOT_FOUND')
            return r.GetTrackSendInfo_Value(tr,0,n-1,k)
          end
          local function route()
            return table.concat({scoped(send('P_DESTTRACK')),send('I_SRCCHAN'),send('I_DSTCHAN'),send('I_SENDMODE')},'/')
          end
          local dest=route()
          key=key..'/'..n;title='发送 '..n..' 静音 → '..name(send('P_DESTTRACK'))
          read=function()required(dest==route(),'ROUTE_CHANGED');return send('B_MUTE')end
          write=function(v) required(dest==route(),'ROUTE_CHANGED');r.SetTrackSendInfo_Value(tr,0,n-1,'B_MUTE',v) end
        else
          title=op=='solo' and '独奏' or '静音'
          local k=op=='solo' and 'I_SOLO' or 'B_MUTE'
          read=function()return r.GetMediaTrackInfo_Value(target(),k)end
          write=function(v)r.SetMediaTrackInfo_Value(target(),k,v)end
        end
      elseif op=='automation' then
        required(value=='trim' or value=='read','INVALID_AUTOMATION')
        title='轨道自动化'
        want=value=='read' and 1 or 0
        read=function()return r.GetTrackAutomationMode(target())end
        write=function(v)r.SetTrackAutomationMode(target(),v)end
        fmt=function(v)return ({'Trim','Read','Touch','Write','Latch','Preview'})[v+1] or tostring(v)end
      elseif op=='volume_visible' or op=='pan_visible' then
        required(value=='show' or value=='hide','INVALID_VISIBILITY')
        local k=op=='volume_visible' and '<VOLENV2' or '<PANENV2'
        local env=r.GetTrackEnvelopeByChunkName(target(),k)
        required(env and r.BR_EnvAlloc,'EXISTING_ENVELOPE_REQUIRED')
        local function access(v)
          required(r.GetTrackEnvelopeByChunkName(target(),k)==env,'ENVELOPE_CHANGED')
          local e=r.BR_EnvAlloc(env,false)
          local a,b,c,d,h,sh,_,_,_,_,scale=r.BR_EnvGetProperties(e)
          -- v=false 表示显式隐藏，nil 才是读取。保护原先的车道高度和推子缩放。
          if v~=nil then r.BR_EnvSetProperties(e,a,v,c,d,h,sh,scale) end
          r.BR_EnvFree(e,v~=nil)
          return b
        end
        title=op=='volume_visible' and '音量包络' or '声像包络'
        read,write,want=access,access,value=='show'
        fmt=function(v)return v and '显示' or '隐藏'end
      else error('INVALID_EDIT',0) end
    end
    if op~='sheet_append' and type(want)=='string' then required(#want<=24576,'NOTE_LIMIT') end
    if tr then title=name(tr)..' · '..title end
    return {key=key,read=read,write=write,old=read(),new=want,title=title,fmt=fmt or tostring,op=op,
      verify=function()
        if tr then target() end
        if preflight then preflight() end
        if op=='basket' then required(ctx.get('shareSamples')=='1' and r.file_exists(value),'SAMPLE_NOT_AVAILABLE') end
      end}
  end

  -- 严格限制为单个工程、同一权限、同一修订。撤销另作新预览，允许无关的手动修改保留。
  local function check(plan,p,mode)
    required(same(p) and plan.project==p and plan.path==select(2,r.EnumProjects(-1,'')),'PROJECT_CHANGED')
    required(mode==ctx.mode() and mode==plan.mode and (mode=='ask' or mode=='auto'),'READ_ONLY')
    required(r.GetProjectStateChangeCount(p)==plan.rev and os.time()<=plan.untilTime,'STALE_PREVIEW')
    required((r.GetPlayStateEx(p)&4)==0,'RECORDING')
    for _,c in ipairs(plan.rows) do c.verify();required(c.read()==c.old,'EDIT_CHANGED') end
  end
  local function summary(plan)
    local lines={}
    for _,c in ipairs(plan.rows) do
      local function show(v) local s=c.fmt(v);return s=='' and '空' or text(s,110) end
      local view=show(c.new)
      if c.op=='track_note' or c.op=='memory' or c.op=='project_note' or c.op=='sheet_append' then
        -- 追加长笔记时着重呈现变化的尾部。原文不会写进磁盘请求日志。
        if #c.new>#c.old then view='追加 '..text(c.fmt(c.new:sub(#c.old+1)),220) end
      end
      lines[#lines+1]={label=c.title,before=show(c.old),after=view,changed=c.old~=c.new}
    end
    return lines
  end
  local function make(p,mode,rows,parent)
    local stamp=id()
    local plan={project=p,path=select(2,r.EnumProjects(-1,'')),mode=mode,rev=r.GetProjectStateChangeCount(p),
      rows=rows,untilTime=os.time()+180,parent=parent,stamp=stamp}
    -- 宿主侧只保留短期闭包，客户端只拿一次性标识，失效预览不会无限堆积。
    local n=0
    for k,v in pairs(plans) do if os.time()>v.untilTime then plans[k]=nil else n=n+1 end end
    required(n<128,'TOO_MANY_PREVIEWS')
    local lines,changes={},summary(plan)
    for _,e in ipairs(changes) do lines[#lines+1]=e.label..'    '..e.before..'  →  '..e.after end
    plan.prompt=table.concat(lines,'\n');plans[stamp]=plan
    return {preview_only=true,confirmation_text=plan.prompt,fingerprint=stamp,changes=changes}
  end
  local function apply(p,mode,plan,tm)
    required(plan,'STALE_PREVIEW');check(plan,p,mode)
    local title=plan.parent and '安格尔 · 精准撤销' or #plan.rows==1 and '安格尔 · 单项确认' or '安格尔 · 批量确认'
    if r.MB(r.GetProjectName(p)..'\n\n'..plan.prompt..'\n\n确认写入当前工程？',title,4)~=6 then
      return {state='cancelled',writes_performed=0}
    end
    -- 弹窗期间可能切页、录音、超时；再次检查所有字段后才打开一个原生撤销块。
    required(os.time()-tm<=105,'EXPIRED')
    check(plan,p,mode)
    local done={}
    r.Undo_BeginBlock2(p);r.PreventUIRefresh(1)
    local ok=pcall(function()
      for _,c in ipairs(plan.rows) do
        if c.old~=c.new then
          done[#done+1]=c
          c.write(c.new)
          required(c.read()==c.new,'VERIFY_FAILED')
        end
      end
    end)
    local restored=true
    if not ok then
      for i=#done,1,-1 do
        local c=done[i]
        local success=pcall(function()c.write(c.old);required(c.read()==c.old,'RECOVERY_FAILED')end)
        if not success then restored=false end
      end
    end
    r.PreventUIRefresh(-1)
    r.Undo_EndBlock2(p,title..' · '..plan.stamp:sub(1,8),-1)
    r.TrackList_AdjustWindows(false);r.UpdateArrange()
    r.SetExtState(ns,'refresh',tostring(r.time_precise()),false)
    if not ok then return {error=restored and 'ROLLED_BACK' or 'PARTIAL_WRITE_CHECK_PROJECT',writes_performed=restored and 0 or #done} end
    if plan.parent then plan.parent.reverted=true end
    if #done>0 then
      plan.rows=done;plan.time=os.time()
      table.insert(history,1,plan)
      if #history>48 then table.remove(history) end
    end
    return {state='applied',writes_performed=#done,save_required=#done>0,action_id=#done>0 and plan.stamp or nil,changes=summary(plan)}
  end
  function T.list(p)
    local list={}
    for _,v in ipairs(history) do
      if p==v.project and v.path==select(2,r.EnumProjects(-1,'')) then
        list[#list+1]={action_id=v.stamp,time=v.time,reverted=v.reverted or false,label=v.rows[1].title,
          count=#v.rows,changes=summary(v),undo_of=v.parent and v.parent.stamp}
      end
    end
    return list
  end
  local function undo(p,mode,key)
    for _,v in ipairs(history) do
      if v.stamp==key and v.project==p and not v.reverted and v.path==select(2,r.EnumProjects(-1,'')) then
        local rows={}
        for i=#v.rows,1,-1 do
          local c=v.rows[i]
          -- 比对的是操作完成后的属性。用户后来改过同一字段时，整批拒绝，绝不覆盖。
          required(c.read()==c.new,'UNDO_CONFLICT')
          rows[#rows+1]={title='撤销 '..c.title,old=c.new,new=c.old,read=c.read,write=c.write,
            verify=c.verify,fmt=c.fmt,key=c.key,op=c.op}
        end
        return make(p,mode,rows,v)
      end
    end
    error('ACTION_UNAVAILABLE',0)
  end

  -- 一个批次最多 16 项，重复属性拒绝。字段均由 Python 按 UTF-8 十六进制编码，避免换行歧义。
  local function dispatch(q,p,mode)
    if q[5]=='history' then return {actions=T.list(p)} end
    if q[5]=='commit' then
      local plan=plans[q[10]];plans[q[10]]=nil
      return apply(p,mode,plan,tonumber(q[1]))
    end
    if q[6]=='undo' then return undo(p,mode,q[9]) end
    local rows,seen={},{}
    if q[6]=='bundle' then
      for row in q[9]:gmatch('[^\n]+') do
        local op,g,n,hex=row:match('^([a-z_]+)|(%x*)|(%d+)|(%x*)$')
        required(op and #hex%2==0,'INVALID_EDIT')
        local v=hex:gsub('%x%x',function(x)return string.char(tonumber(x,16))end)
        local c=cell(p,op,g,tonumber(n),v)
        required(not seen[c.key],'DUPLICATE_FIELD');seen[c.key]=true
        rows[#rows+1]=c
      end
    else rows[1]=cell(p,q[6],q[7],tonumber(q[8]),q[9]) end
    required(#rows>0 and #rows<=16,'BATCH_LIMIT')
    return make(p,mode,rows)
  end
  local function answer(ok,value)
    if ok then return value end
    return {error=tostring(value):match('^[A-Z_]+$') or 'EDIT_FAILED',writes_performed=0}
  end
  function T.run(...) return answer(pcall(dispatch,...)) end
  function T.manual(p,mode,key)
    return answer(pcall(function()
      local preview=undo(p,mode,key)
      return dispatch({[1]=os.time(),[5]='commit',[10]=preview.fingerprint},p,mode)
    end))
  end
  return T
end
