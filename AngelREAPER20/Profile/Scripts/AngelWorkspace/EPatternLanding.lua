-- 安格尔 2.3 · 乐段落点。EPatterns 首次打开组合页时载入，供送往编曲和拖放列头共用。
-- 这里只生成预览意图。所有媒体写入、选区和原生撤销仍由 P.send 二次规划、核验和执行。
local P,A=...
local R=reaper
local destinations={
 {'编辑光标','按当前位置预览，确认后才写入'},
 {'选区起点','从时间选区起点写入完整组合，不截短尾音'},
 {'工程尾','追加到全部媒体之后，保留一个小节给尾音'},
 {'正式曲尾','接到正式曲尾的小节线，不计排练副本；有冲突时停止'}
}
local function location(p,k)
 if k==1 then return R.GetCursorPositionEx(p) end
 if k==2 then
  local a,b=R.GetSet_LoopTimeRange2(p,false,false,0,0,false)
  if b>a then return a end
 elseif k==4 then
  -- 标记变更时工程全长可能不变。仅点击和确认强制重读，普通绘制走修订缓存。
  return A.songTail(p,P.span(p,true).song_end)
 end
 -- 工程尾由 A.prepare 自行计算；不在这里重复一套拍号图和尾音计算。
end

-- 光标和时间选区变化不一定使 REAPER 修订号递增。保留操作当时的落点与选项，确认时逐项比对。
local function preview(ui,p,u,k,hint,confirm,report)
 local stay=u.stay
 local args={scene=u.drop and u.drop.scene or nil,position=location(p,k),repeats=u.repeats,region=u.region}
 confirm(function()
  if k==2 and not args.position then return nil,'请先在编排区框选时间' end
  if location(p,k)~=args.position then return nil,'落点已变化，请重新预览' end
  local v,why=P.plan(p,'pattern_print',args)
  if v then v.summary=hint..' · '..destinations[k][1]..'\n'..v.summary..
   (stay and '。保留选择并留在乐段。' or '。选择新片段、轨道及时间范围并转到编曲。') end
  return v,why
 end,function(sig)
  if not report(P.send,p,sig,args,stay) then return end
  if not stay and ui.gotoPage then ui.gotoPage('arrange') end
  -- 多次重复不能悄悄影响下一次拖放。只有成功落地才重置，取消或冲突则保留供修改。
  u.options=nil;u.send=nil;u.region=false;u.stay=nil;u.repeats=1
 end)
end

-- 拖放中 ImGui 的活动 ID 仍在列标题。用实际绘制的矩形做命中，不能依赖上帧 DPI 或滚动量。
local function dropped(ui)
 local I,c=ui.I,ui.c
 if not I.IsItemVisible(c) then return false end
 local x,y=I.GetMousePos(c)
 local l,t=I.GetItemRectMin(c)
 local right,bottom=I.GetItemRectMax(c)
 if x<l or x>=right or y<t or y>=bottom then return false end
 I.DrawList_AddLine(I.GetWindowDrawList(c),l,bottom-1,right,bottom-1,ui.pal.accent,2)
 return I.IsMouseReleased(c,0)
end

return function(ui,p,u,s,confirm,report)
 local I,c,drop=ui.I,ui.c,u.drop
 if drop and (drop.signature~=s.signature or not I.IsWindowFocused(c,I.FocusedFlags_RootAndChildWindows())) then
  u.drop=nil;return false
 end
 local hint=(drop and ('第 '..drop.scene..' 列') or '当前混搭')..' · '..u.repeats..' 次 · '..
  (u.region and '逐段建区域' or '仅片段')..' · '..(u.stay and '留在乐段' or '转到编曲')
 local span=P.span(p)
 local count=span.rehearsals>0 and 4 or 3
 if count==4 then hint=hint..(' · 排练 %d / %d 未静音'):format(span.active,span.rehearsals) end
 I.TextWrapped(c,hint)
 local perLine=math.max(1,math.min(count,math.floor(I.GetContentRegionAvail(c)/(I.GetTextLineHeight(c)*5.5))))
 if count==4 and perLine==3 then perLine=2 end
 local w=ui.unit(perLine)
 for k=1,count do
  if (k-1)%perLine~=0 then ui.same() end
  local choice=destinations[k]
  local hit=ui.btn(choice[1]..'##send'..k,false,w,nil,nil,choice[2])
  if drop then hit=dropped(ui) end
  if hit then preview(ui,p,u,k,hint,confirm,report) end
 end
 if not I.IsMouseDown(c,0) then u.drop=nil end
 -- 轻量路径默认转到编曲；原「写入」页的重复、建区、不跳页按需展开。
 if u.send and not drop then
  if ui.flow('写入选项',u.options,'调整重复次数、是否建区和写入后的去向') then u.options=not u.options end
  if u.options then
   if ui.flow('每段建立区域',u.region) then u.region=not u.region end
   if ui.flow('留在乐段',u.stay,'只写入片段与可选区域，不更改选择或跳转到编曲') then u.stay=not u.stay end
   local changed,v=ui.skin.integer('patternRepeat',u.repeats,1,16,'重复 %d 次')
   if changed then u.repeats=v end
  end
 end
 return true
end
