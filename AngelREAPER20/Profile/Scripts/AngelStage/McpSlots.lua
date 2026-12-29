-- 安格尔 2.0 · 掌机与 MCP 共用的收藏、候选槽。入口 samples.lua。
-- 只在用户主动更改时写入当前工程的 ProjExtState；不把 1.0 或旧全局收藏自动带入新工程。
-- 空槽不压缩。A1 删除后 B1 仍然是第 7 槽，MCP 的字段级撤销才不会误伤其它候选。
return function(browser)
  local r=reaper
  local ns='Angel.Pocket.Library'
  local s={items={},slots={},favorites={}}
  local function get(p,k)
    local _,v=r.GetProjExtState(p,ns,k)
    return v or ''
  end

  -- 工程切换、菜单写入、撤销和 Codex 提交均会改变修订号。正常空闲帧只读取一个计数。
  function s.refresh()
    local p=r.EnumProjects(-1,'')
    local rev=r.GetProjectStateChangeCount(p)
    if p==s.project and rev==s.revision then return false end
    s.project,s.revision=p,rev
    local rows,used,favorites,signature={},{},{},{}
    for n=1,18 do
      local value=get(p,'basket.'..n)
      signature[#signature+1]=value
      if value~='' then
        local row=browser.row((value:gsub('\\','/')))
        local bank=string.char(65+(n-1)//6)..((n-1)%6+1)
        row.label=bank..'  ·  '..row.label
        row.slot=n
        rows[#rows+1]=row
        used[n]=true
      end
    end
    for n=1,5 do
      local guid=get(p,'fav.'..n)
      signature[#signature+1]=guid
      if guid~='' then favorites[guid]=true end
    end
    local now=table.concat(signature,'\0')
    if s.signature==now then return false end
    s.signature=now
    s.items,s.slots,s.favorites=rows,used,favorites
    return true
  end

  -- 拿到的工程指针可能是弹出菜单前的对象，先比对当前标签，避免菜单确认期间写错工程。
  local function apply(p,k,v,wave)
    if p~=r.EnumProjects(-1,'') or r.GetPlayStateEx(p)&4~=0 then return nil,'录音中或工程已切换' end
    local old=get(p,k)
    if old==v then return true end
    local oldWave=wave and get(p,wave)
    r.Undo_BeginBlock2(p)
    r.SetProjExtState(p,ns,k,v)
    if wave then r.SetProjExtState(p,ns,wave,'') end
    local ok=get(p,k)==v and (not wave or get(p,wave)=='')
    if not ok then
      r.SetProjExtState(p,ns,k,old)
      if wave then r.SetProjExtState(p,ns,wave,oldWave) end
    else r.MarkProjectDirty(p) end
    r.Undo_EndBlock2(p,'安格尔 · '..(wave and '采样候选' or '轨道收藏槽'),-1)
    s.revision=nil
    s.refresh()
    if ok then return true end
    return nil,'收藏槽写入未完成，请检查工程'
  end
  function s.slot(n)
    return get(r.EnumProjects(-1,''),'fav.'..n)
  end
  function s.pin(p,n,guid)
    if not guid or n<1 or n>5 then return nil,'选择轨道及收藏槽' end
    return apply(p,'fav.'..n,guid)
  end
  function s.collect(row)
    if not row or not row.path then return nil,'请选择采样' end
    s.refresh()
    for _,v in ipairs(s.items) do
      -- 工程中两个槽允许指向同源。点击候选只清理对应槽，库中切换则选择第一个同源槽。
      if (not row.slot or row.slot==v.slot) and v.lower==row.path:gsub('\\','/'):lower() then
        return apply(s.project,'basket.'..v.slot,'','basket.wave.'..v.slot)
      end
    end
    if row.slot then return nil,'候选已变更，请刷新后重试' end
    for i=1,18 do
      if not s.slots[i] then return apply(s.project,'basket.'..i,row.path,'basket.wave.'..i) end
    end
    return nil,'18 个候选槽已满，请先移除一项'
  end
  return s
end
