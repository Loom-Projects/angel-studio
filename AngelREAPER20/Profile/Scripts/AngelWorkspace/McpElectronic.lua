-- 安格尔 2.3 · 电子制作 MCP 边界。仅由 AngelStage/hub.lua 的工作台事件泵按需创建。
-- 工作台模型、UI 和本模块共享同一个 M.electronic 实例，不启动额外播放器或另一份场景历史。
-- 读、规划和执行分离。单项动作交回业务模块，跨页短手记走 ECore 统一撤销块。
return function(M,mode)
  local R=reaper
  local decode=dofile(M.dir..'json.lua')
  local pending,actions,owner,grant={},{},nil,nil
  local binding
  local T={}
  local function fail(code,why)
    -- 仅把业务层的简短原因交给客户端。保护性捕获的 Lua 堆栈可能带安装路径或工程文件名。
    if type(why)~='string' or #why>1200 or why:find('%.lua:%d+') or why:find('%a:[/\\]') then why=nil end
    return {error=code,reason=why}
  end

  -- 暂存的执行参数只在本次 Lua VM 内有效。切换前台工程或更改授权会使所有预览失效，
  -- 即使用户随后切回同一标签也必须重新看计划。无请求时不读配置、不枚举片段。
  function T.guard(p,current)
    if owner~=p or grant~=current then
      -- 仅用于使差量视图失效。绑定标识不对客户端公开，也不能作为执行凭证。
      owner,grant,pending,binding=p,current,{},nil
    end
  end
  local function loadSpec()
    if next(actions) then return end
    local spec=decode(assert(M.read(M.root..'/Scripts/MarineMCP/electronic.json')))
    assert(spec.schema==1)
    local fresh={}
    for section,group in pairs(spec.sections) do
      for name,op in pairs(group.operations) do
        local fields={}
        for _,list in ipairs({op.required or {},op.optional or {}}) do
          for _,key in ipairs(list) do
            local rule={}
            for k,v in pairs(assert(spec.fields[key])) do rule[k]=v end
            for k,v in pairs((op.rules or {})[key] or {}) do rule[k]=v end
            fields[key]=rule
          end
        end
        assert(not fresh[name])
        fresh[name]={section=section,fields=fields,required=op.required or {},title=group.title,help=op.help}
      end
    end
    actions=fresh
  end

  -- Python 及宿主分别核验输入。使用显式枚举和类型检查，不执行客户端提供的表达式或路径。
  -- 数组禁止稀疏表与混入的字符串键。批量手记只接受声明的两种记录结构。
  local function valid(rule,v,key)
    if rule.anyOf then
      local match=false
      for _,option in ipairs(rule.anyOf) do if valid(option,v,key) then match=true end end
      if not match or not rule.type then return match end
    end
    if rule.type=='integer' or rule.type=='number' then
      if type(v)~='number' or math.abs(v)>=math.huge or v~=v then return false end
      if rule.type=='integer' and math.tointeger(v)==nil then return false end
      return (not rule.minimum or v>=rule.minimum) and (not rule.maximum or v<=rule.maximum)
    elseif rule.type=='boolean' then return type(v)=='boolean'
    elseif rule.type=='object' then
      if type(v)~='table' then return false end
      for _,k in ipairs(rule.required or {}) do if v[k]==nil then return false end end
      for k,x in pairs(v) do
        if not rule.properties[k] or not valid(rule.properties[k],x,k) then return false end
      end
      return true
    elseif rule.type=='array' then
      if type(v)~='table' or #v<rule.minItems or #v>rule.maxItems then return false end
      for i in pairs(v) do if type(i)~='number' or i%1~=0 or i<1 or i>#v then return false end end
      for i=1,#v do if not valid(rule.items,v[i],key) then return false end end
      return true
    elseif rule.type~='string' or type(v)~='string' then return false end
    local n=utf8.len(v)
    if not n or n<(rule.minLength or 1) or n>(rule.maxLength or 80) or v:find('%c') or not v:find('%S') then return false end
    if rule.enum then
      for _,s in ipairs(rule.enum) do if s==v then return true end end
      return false
    end
    if key=='track_guid' or key=='kick' or key=='bass' then
      return v:match('^%{%x%x%x%x%x%x%x%x%-%x%x%x%x%-%x%x%x%x%-%x%x%x%x%-%x%x%x%x%x%x%x%x%x%x%x%x%}$')~=nil
    end
    if key=='steps' then return v:match('^[012]+$')~=nil end
    if key=='layers' then return v:match('^[01]+$')~=nil end
    if key=='swaps' then
      local id=v:match('^[1-9]%d?:[1-9]%d?:(%d+)$')
      return id and #id<=10
    end
    return true
  end
  local function arguments(action,payload)
    if #payload>8192 or payload:sub(1,1)~='{' then return nil end
    local ok,args=pcall(decode,payload)
    if not ok or type(args)~='table' then return nil end
    for _,k in ipairs(action.required) do if args[k]==nil then return nil end end
    for k,v in pairs(args) do if not action.fields[k] or not valid(action.fields[k],v,k) then return nil end end
    if (args.layers or args.swaps or args.automation=='volume') and args.fill~=true then return nil end
    if args.kick and args.kick:lower()==args.bass:lower() then return nil end
    return args
  end

  -- 仅复制可显示的标量。工程里出现同名的 path、chunk、插件状态、签名或不可序列化对象
  -- 也不会进入响应。场景里的 cells 与模板是一段不可拆开的上下文，不在子表内二次分页。
  local function clip(s,n)
    if not utf8.len(s) then return '文本编码异常' end
    if #s<=n then return s end
    return s:sub(1,(utf8.offset(s,0,n+1) or 1)-1)..'…'
  end
  local function fields(row,keys)
    local out={}
    for k in keys:gmatch('%S+') do
      local v=row[k]
      if type(v)=='string' then out[k]=clip(v,1024)
      elseif type(v)=='boolean' or type(v)=='number' then out[k]=v end
    end
    return out
  end
  local function pick(list,keys)
    local rows={}
    for i,v in ipairs(list or {}) do rows[i]=fields(v,keys) end
    return rows
  end
  local function read(p,q)
    local section,offset,limit=q[6],tonumber(q[8]),tonumber(q[10])
    if not ({song=true,patterns=true,arrange=true,finish=true})[section] then return fail('UNKNOWN_SECTION') end
    if not offset or offset%1~=0 or offset<0 or offset>100000 or not limit or limit%1~=0 or limit<1 or limit>64 then
      return fail('BAD_PAGE')
    end
    local view=q[9]~='' and q[9] or 'state'
    if view~='state' and view~='modules' and view~='context' then return fail('UNKNOWN_VIEW') end
    binding=binding or R.genGuid()
    local out={section=section,revision=q[3],offset=offset,limit=limit,view=view,_view_binding=binding}
    -- 查询焦点、模块健康时不唤醒乐段、音频分析或编曲模块。未提交的输入、路径与堆栈一律不出宿主。
    if view~='state' then
      local status=M.electronic.status and M.electronic.status(p) or {}
      out.page=status.page;out.visible=status.visible==true
      if view=='modules' then
        -- 返回当前 Lua VM 已载入的协议代次。只读磁盘版本会漏掉更新后尚未重载的旧工作台。
        out.workspace_api='2.3'
        loadSpec()
        out.modules=pick(status.modules,'id loaded active last_ms peak_ms')
        out.commands_available={}
        for name,action in pairs(actions) do
          if action.section==section then out.commands_available[#out.commands_available+1]=name end
        end
        table.sort(out.commands_available)
        out.failures={}
        for _,id in ipairs(status.failures or {}) do
          if id=='song' or id=='patterns' or id=='arrange' or id=='finish' then out.failures[#out.failures+1]=id end
        end
      else
        -- 书房自行决定是否允许发送文字。这里只给当前工程的摘要和本页，绝不暴露附件路径。
        if M.bookLink then out.handoff=M.bookLink.context(p,offset,limit) end
        out.cursor=R.GetCursorPositionEx(p)
        out.selection_start,out.selection_end=R.GetSet_LoopTimeRange2(p,false,false,0,0,false)
        out.selected_items=R.CountSelectedMediaItems(p)
        out.selected_count=R.CountSelectedTracks(p)
        out.transport=R.GetPlayStateEx(p)
        out.selected_tracks={}
        for i=offset,math.min(offset+limit,out.selected_count)-1 do
          local tr=R.GetSelectedTrack(p,i)
          local _,name=R.GetTrackName(tr)
          out.selected_tracks[#out.selected_tracks+1]={guid=R.GetTrackGUID(tr),name=clip(name or '',256)}
        end
        if offset+limit<out.selected_count then out.next_offset=offset+limit end
      end
      return out
    end
    local source,why=M.electronic.read(p,section)
    if not source or source.error then return fail('ELECTRONIC_UNAVAILABLE',why or (source and source.error)) end
    out.selected_items=R.CountSelectedMediaItems(p)
    local function page(key,keys,cells)
      local list=source[key] or {}
      local rows={}
      for i=offset+1,math.min(offset+limit,#list) do
        local row=fields(list[i],keys)
        if cells then row.cells=pick(list[i].cells,'track_guid count available issue') end
        rows[#rows+1]=row
      end
      out[key]=rows
      out[key..'_count']=#list
      if offset+limit<#list then out.next_offset=offset+limit end
    end
    local function include(keys)
      for k,v in pairs(fields(source,keys)) do out[k]=v end
    end
    -- 区分作品边界和含排练副本的宿主长度。沿用各页模型的只读摘要，不在桥接层再次扫描。
    -- 老模块没有这些字段时保持缺省；零和 false 是有效值，不能用默认值伪造宿主状态。
    if section~='song' then include('song_end host_end rehearsals active_rehearsals') end
    if section=='patterns' then
      include('ok performing rehearsal_count performance_count trial_active trial_saved rehearsal_tracked')
      page('scenes','scene name length_qn',true)
      page('rows','track_guid name scene locked available issue')
    elseif section=='arrange' then
      include('total truncated cursor selection_start selection_end selected_count selection_source auditioning audition_section')
      page('regions','id name start finish energy source missing_source duplicate')
      out.plans=pick(source.plans,'slot active count order swaps automation fill missing members')
      -- 本地数组只复制有限个非负整数，避免把其他模块持有的表引用交给编码器。
      local function ints(values)
        local safe={}
        for i,v in ipairs(values or {}) do
          if i>128 then break end
          if type(v)=='number' and v%1==0 and v>=0 then safe[#safe+1]=v end
        end
        return safe
      end
      for i,plan in ipairs(source.plans or {}) do out.plans[i].lengths=ints(plan.lengths) end
      out.selected_regions=ints(source.selected_regions)
      if source.plan_diff then
        out.plan_diff=fields(source.plan_diff,'count settings')
        out.plan_diff.positions=ints(source.plan_diff.positions)
      end
      -- layers 的每一位绑定整组选中轨道，不能因区域翻页而改变其顺序。
      out.selected_tracks=pick(source.selected_tracks,'index name')
      out.templates={}
      for _,key in ipairs({'dance','song','short'}) do
        out.templates[key]=pick((source.templates or {})[key],'name bars energy variation_of')
      end
    elseif section=='song' then
      include('cursor tracks tempo')
      page('notes','id kind text position done')
      page('selected','guid name')
      out.roles={}
      for _,v in ipairs(source.roles or {}) do
        if type(v)=='string' then out.roles[#out.roles+1]=clip(v,80)
        elseif type(v)=='table' then out.roles[#out.roles+1]=fields(v,'id title name role label') end
      end
    else
      include('length regions offline_fx muted master_peak_db stale_references')
      if M.bookLink then out.handoff=M.bookLink.context(p,offset,limit) end
      out.pair=fields(source.pair or {},'kick bass')
      page('notes','id text position done')
      page('selected','guid name')
      if type(source.analysis)=='table' then
        local numbers={}
        for k,v in pairs(source.analysis) do
          if type(k)=='string' and k:match('^[%w_]+$') and #k<48 and
             (type(v)=='number' or type(v)=='boolean') then numbers[k]=v end
        end
        if next(numbers) then out.analysis=numbers end
      end
    end
    return out
  end

  -- 原生修订计数未必随选区、光标、轨道焦点而改变。二次检查这些输入，拒绝把之前批准的
  -- “当前选区”写入用户刚刚改选的内容。单次请求对超大选区直接拒绝，不逐帧扫描。
  local function context(p)
    local nt,ni=R.CountSelectedTracks(p),R.CountSelectedMediaItems(p)
    if nt>512 or ni>4096 then return nil end
    local a,b=R.GetSet_LoopTimeRange2(p,false,false,0,0,false)
    local data={('%.17g/%.17g/%.17g/%d/%d'):format(R.GetCursorPositionEx(p),a,b,nt,ni)}
    for i=0,nt-1 do data[#data+1]=R.GetTrackGUID(R.GetSelectedTrack(p,i)) end
    for i=0,ni-1 do
      local item=R.GetSelectedMediaItem(p,i)
      local ok,guid=R.GetSetMediaItemInfo_String(item,'GUID','',false)
      if not ok or guid=='' then return nil end
      data[#data+1]=guid
    end
    return table.concat(data,'|')
  end
  local function current(p,path,rev,level)
    local active,file=R.EnumProjects(-1,'')
    return p==active and path==file and level==mode() and rev=='r'..R.GetProjectStateChangeCount(p)
  end
  -- 限定为两页手记的专用批次。只复用 ECore 的数据编解码和原生撤销，不把快照、音频、
  -- 归档或任意带外部副作用的命令拼成“事务”。仅在首次预览此动作时装入纯数据层。
  local core
  local function journal(p,args)
    core=core or assert(loadfile(M.dir..'ECore.lua'))(M)
    local C=core
    if not C.pack then return nil,'请更新工作台记录模块' end
    local sets,keys,seen,review={},{},{},{}
    local labels={idea='灵感',sound='音色',todo='待办',review='回听'}
    for _,v in ipairs(args.entries) do
      local key=v.kind=='review' and 'review' or 'ideas'
      if not sets[key] then
        local rows,why=C.notes(p,key)
        if why then return nil,why end
        sets[key]={rows=rows,before=C.raw(p,key),n=#rows}
        keys[#keys+1]=key
      end
      local page=sets[key]
      if v.id then
        -- 编号对应预览前的原页。本批新增记录不能成为后续行的修改目标。
        local id=key..v.id
        local old=page.rows[v.id]
        if v.id>page.n or not old or old.kind~=v.kind or seen[id] or old.done==v.done then
          return nil,'请核对条目类型、编号及状态，不能重复处理同一条'
        end
        seen[id]=true;old.done=v.done
        review[#review+1]=('%s%s #%d · %s · %s'):format(v.done and '完成' or '重开',labels[v.kind],v.id,
          C.clock(old.position),clip(old.text,72))
      else
        local text=C.clean(v.text,80)
        local pos=v.position or C.head(p)
        if not text or not C.number(pos,0,8640000) then return nil,'请检查短手记内容和位置' end
        page.rows[#page.rows+1]={kind=v.kind,text=text,position=pos,done=false}
        review[#review+1]=('新增%s · %s · %s'):format(labels[v.kind],C.clock(pos),text)
      end
    end
    -- 整批先过容量限制。写前原文只留在本地短期签名中，确认结束后还会重新取数比对。
    local stamp={}
    for _,key in ipairs(keys) do
      local page=sets[key]
      local packed,why=C.pack(page.rows)
      if not packed then return nil,why end
      page.after=packed
      stamp[#stamp+1]=key..#page.before..':'..page.before
    end
    local title=('批量更新手记 · %d 条'):format(#review)
    local plan={summary=title,count=#review,details=review,signature=table.concat(stamp)}
    -- C.write 仅处理恰好属于本操作的撤销块。原文在回调内逆序补偿，确保部分写入不会混入下一次操作。
    function plan.submit()
      local ok,msg=C.write(p,title,function()
        for i,key in ipairs(keys) do
          local written=pcall(C.raw,p,key,sets[key].after)
          if not written then
            for j=i,1,-1 do local k=keys[j];pcall(C.raw,p,k,sets[k].before) end
            error('手记写入失败',0)
          end
        end
      end)
      if not ok then
        for _,key in ipairs(keys) do
          if C.raw(p,key)~=sets[key].before then error('请人工检查手记') end
        end
        return false,'手记未写入，原内容已复核'
      end
      return true,msg
    end
    return plan
  end
  local function planFor(p,section,op,args)
    if op=='journal_batch' then return journal(p,args) end
    return M.electronic.plan(p,section,op,args)
  end
  local function check(p,task)
    if not task or task.project~=p or os.time()>task.deadline or
       not current(p,task.path,task.rev,task.level) or task.selection~=context(p) then return false end
    local plan=planFor(p,task.section,task.op,decode(task.params))
    if plan and task.summary==plan.summary and task.signature==plan.signature then return plan end
  end
  local function preview(p,q,path,level)
    loadSpec()
    local op=q[6]
    local action=actions[op]
    if not action then return fail('UNKNOWN_ELECTRONIC_OPERATION') end
    local args=arguments(action,q[9])
    if not args then return fail('BAD_ELECTRONIC_ARGUMENTS') end
    local selection=context(p)
    if not selection then return fail('CHECK_SELECTION','请缩小选区并检查轨道和片段身份') end
    local plan,why=planFor(p,action.section,op,args)
    if not plan then return fail('PLAN_REJECTED',why) end
    if type(plan.summary)~='string' or plan.summary=='' or not plan.signature then return fail('INCOMPLETE_PLAN') end
    -- 正文和节奏只作为待确认数据逐字展示，禁止截断后隐去超出部分。计划内部的媒体对象不会回传。
    local lines={action.title..' · '..action.help,plan.summary}
    if args.text then lines[#lines+1]='正文「'..args.text..'」' end
    if args.steps then lines[#lines+1]='请核对节奏格 '..args.steps..' · MIDI '..args.pitch..' · 力度 '..(args.velocity or 94) end
    if args.layers then
      -- 长的 32 轨分配表分行展示，避免超宽文字越过系统对话框的显示范围。
      local perLine=math.max(1,math.floor(72/(#args.layers[1]+3)))
      for i=1,#args.layers,perLine do
        lines[#lines+1]='第 '..i..' 段起 '..table.concat(args.layers,' / ',i,math.min(i+perLine-1,#args.layers))
      end
    end
    -- 每组分行展示实际将使用的参数，避免只告诉作者“已修改若干格”。复杂编曲仍由操作者决定。
    local function show(label,values,width)
      if not values then return end
      for i=1,#values,width do
        lines[#lines+1]=label..' '..table.concat(values,' / ',i,math.min(#values,i+width-1))
      end
    end
    show('区域顺序',args.order,6)
    show('声部选择',args.choices,12)
    show('段长（0 保持）',args.lengths,10)
    show('替换（段:轨:源）',args.swaps,4)
    if args.fill then lines[#lines+1]=args.automation=='volume' and '复制音量包络' or '沿用目标自动化' end
    if op=='journal_batch' then for _,line in ipairs(plan.details) do lines[#lines+1]=line end end
    if op=='song_sketch' and plan.position and plan.finish then
      lines[#lines+1]=('起止 %.3f–%.3f 秒'):format(plan.position,plan.finish)
    end
    if op=='song_snapshot' then lines[#lines+1]='只写本机版本库，不由工程撤销栈管理。' end
    local prompt=table.concat(lines,'\n')
    local reply={preview_only=true,operation=op,section=action.section,confirmation_text=prompt,
                 read_only=level=='read',revision=q[3],writes_performed=0}
    -- 给作者审查段落范围和片段数量。严禁直接序列化规划器对象，内部可能带宿主指针与原始媒体块。
    for key,value in pairs(fields(plan,'position finish count regions copies changed swaps points automation')) do reply[key]=value end
    if plan.sections then reply.sections=pick(plan.sections,'name start finish energy') end
    if level=='read' or plan.changed==false then return reply end
    local count=0
    for k,t in pairs(pending) do if os.time()>t.deadline then pending[k]=nil else count=count+1 end end
    if count>=64 then return fail('TOO_MANY_PREVIEWS') end
    local key=R.genGuid()
    pending[key]={op=op,section=action.section,params=q[9],selection=selection,project=p,path=path,
      rev=q[3],level=level,deadline=os.time()+180,summary=plan.summary,signature=plan.signature,prompt=prompt}
    reply.fingerprint=key
    return reply
  end
  local function commit(p,q,level)
    local task=pending[q[10]]
    pending[q[10]]=nil
    if level~='ask' and level~='auto' then return fail('READ_ONLY') end
    if not check(p,task) then return fail('STALE_PREVIEW') end
    if R.MB(R.GetProjectName(p)..'\n\n'..task.prompt..'\n\n确认这次修改？','安格尔 · 电子制作确认',4)~=6 then
      return {state='cancelled',writes_performed=0}
    end
    -- 即使授予自动权限也须逐项确认。保留十秒回包余量；对话期间换标签、走带或改选均需重做预览。
    if os.time()-tonumber(q[1])>105 then return fail('EXPIRED') end
    if R.GetPlayStateEx(p)~=0 then return fail('STOPPED_REQUIRED') end
    local fresh=check(p,task)
    if not fresh then return fail('STALE_PREVIEW') end
    local ok,changed,message
    if task.op=='journal_batch' then
      ok,changed,message=pcall(fresh.submit)
    else
      ok,changed,message=pcall(M.electronic.apply,p,task.section,task.op,decode(task.params),task.signature)
    end
    if not ok then return fail('CHECK_ELECTRONIC_STATE','操作未正常返回，请先人工检查工程，切勿自动重试') end
    if not changed then return fail('EDIT_REJECTED',message) end
    return {state='applied',section=task.section,operation=task.op,summary=message or task.summary,
      undo=task.op=='song_snapshot' and 'local_versions' or 'reaper',
      writes_performed=1,entries_applied=task.op=='journal_batch' and fresh.count or nil,
      revision='r'..R.GetProjectStateChangeCount(p)}
  end
  function T.run(p,q,path,level)
    T.guard(p,level)
    if not M.electronic then return fail('WORKSPACE_NOT_READY') end
    if R.GetPlayStateEx(p)&4~=0 then return fail('RECORDING') end
    local result
    if q[5]=='studio.electronic.view' then result=read(p,q)
    elseif R.GetPlayStateEx(p)~=0 then return fail('STOPPED_REQUIRED','请保留当前播放状态，停止后再试')
    elseif q[5]=='studio.electronic.preview' then result=preview(p,q,path,level)
    elseif q[5]=='studio.electronic.commit' then return commit(p,q,level)
    else return fail('UNKNOWN_VIEW') end
    if not current(p,path,q[3],level) then return fail('PROJECT_CHANGED') end
    return result
  end
  return T
end
