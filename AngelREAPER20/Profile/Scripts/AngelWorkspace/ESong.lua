-- 灵感、构思及声音设计。主入口 EStudio；UI 与 MCP 使用相同的参数检查。
-- 所有新增乐句在独立空轨上构建。节奏网格只写用户实际点选的格子，不预填音符或替换原曲。
local M,C=...
local r=reaper
local S={}
local roles={melody='旋律',chord='和声',bass='低音',drum='鼓组',sample='采样',texture='氛围',vocal='人声'}
local order={'melody','chord','bass','drum','sample','texture','vocal'}
local packs={sound={'输入素材','起音','主体','低频','空间尾音','重采样'},band={'鼓组','低音','和声','主奏','氛围','过门'},beat={'底鼓','军鼓','踩镲','打击乐'}}
local kinds={idea='灵感',sound='音色',todo='待办'}
local midi={melody=true,chord=true,bass=true,drum=true}
local function position(p,a)
 if a.position~=nil then return a.position end
 return r.GetCursorPositionEx(p)
end
-- 小节长度从宿主拍号图计算；在非小节起点开写时保留相对的拍内偏移。
local function duration(p,t,n)
 local q=r.TimeMap2_timeToQN(p,t)
 local first=r.TimeMap_QNToMeasures(p,q)
 local start=r.TimeMap_GetMeasureInfo(p,first)
 local finish=r.TimeMap_GetMeasureInfo(p,first+n)
 return r.TimeMap2_QNToTime(p,q+r.TimeMap2_timeToQN(p,finish)-r.TimeMap2_timeToQN(p,start))
end
function S.read(p)
 local a={}
 for _,role in ipairs(order) do a[#a+1]={role=role,name=roles[role]} end
 return {notes=C.notes(p,'ideas'),roles=a,selected=C.selected(p),cursor=r.GetCursorPositionEx(p),
  -- 该 API 只读当前标签，调用方已校验 p 即当前工程。
  tempo=r.TimeMap_GetDividedBpmAtTime(r.GetCursorPositionEx(p)),tracks=r.CountTracks(p)}
end
local function tailFree(p)
 local n=r.CountTracks(p)
 if n==0 then return true end
 local last=r.GetTrack(p,n-1)
 return r.GetTrackDepth(last)+r.GetMediaTrackInfo_Value(last,'I_FOLDERDEPTH')==0
end
local function validRow(a)
 return C.int(a.pitch,0,127) and C.int(a.velocity or 94,1,127) and type(a.steps)=='string'
  and #a.steps==16 and not a.steps:find('[^012]') and a.steps:find('[12]')
end
function S.plan(p,op,a)
 if not C.active(p) then return nil,'录音中或工程已切换' end
 a=a or {}
 local x={position=position(p,a)}
 if not C.number(x.position,0,8640000) then return nil,'位置超出范围' end
 if op=='song_note' then
  x.kind=a.kind or 'idea';x.text=C.clean(a.text,256)
  if not kinds[x.kind] or not x.text then return nil,'请输入 1–256 字的手记' end
  local room,why=C.room(p,'ideas',x.position,x.kind,x.text)
  if not room then return nil,why end
  x.summary='记录'..kinds[x.kind]..' · '..C.clock(x.position)
 else
  if r.GetPlayStateEx(p)~=0 then return nil,'请先停止走带' end
  if op=='song_snapshot' then
   if r.CountSelectedTracks(p)~=1 or M.studio.source(p)=='' then return nil,'先保存工程并选择一条音色轨' end
   local _,title=r.GetTrackName(r.GetSelectedTrack(p,0))
   x.name=a.name~=nil and C.clean(a.name,48) or nil
   if a.name~=nil and not x.name then return nil,'快照名称需为 1–48 字' end
   x.guid=r.GetTrackGUID(r.GetSelectedTrack(p,0))
   x.summary='保存本机轨道快照 · '..(x.name or title)
  elseif not tailFree(p) then return nil,'末轨仍在文件夹内，请先闭合文件夹'
  elseif op=='song_sketch' then
   x.role=a.role;x.bars=a.bars or 8
   if not roles[x.role] or not C.int(x.bars,1,32) then return nil,'请选择声部和 1–32 小节长度' end
   x.finish=duration(p,x.position,x.bars)
   x.summary='新建'..roles[x.role]..(midi[x.role] and (' · '..x.bars..' 小节空 MIDI') or ' · 空音频轨')
  elseif op=='song_layers' then
   if not packs[a.kind] then return nil,'未知的分层方案' end
   x.kind=a.kind;x.summary='新建 '..#packs[a.kind]..' 条空轨 · '..table.concat(packs[a.kind],' / ')
  elseif op=='song_groove' then
   if not validRow(a) then return nil,'需要 16 个格子，至少点亮一格，指定鼓键与力度' end
   x.steps=a.steps;x.pitch=a.pitch;x.velocity=a.velocity or 94
   x.finish=duration(p,x.position,1)
   x.summary='新建单小节鼓轨 · 键号 '..x.pitch..' · '..x.steps
  else return nil,'没有此创作操作' end
 end
 x.signature=C.stamp(p,op,x.summary,x.position,x.finish or '',x.text or '',x.guid or '',x.velocity or '')
 return x
end
local function newTrack(p,title)
 local n=r.CountTracks(p)
 r.InsertTrackAtIndex(n,false)
 local tr=assert(r.GetTrack(p,n),'无法新增轨道')
 assert(r.GetSetMediaTrackInfo_String(tr,'P_NAME',title,true),'无法设置轨名')
 return tr
end
local function item(tr,x)
 local it=assert(r.CreateNewMIDIItemInProj(tr,x.position,x.finish,false),'未能创建 MIDI')
 -- 已有轨道只增加空 MIDI 时，显式通知宿主刷新媒体状态，保证撤销点记录新片段。
 r.MarkTrackItemsDirty(tr,it)
 r.UpdateItemInProject(it)
 return it,assert(r.GetActiveTake(it),'缺少 MIDI take')
end
-- 每格按实际小节的四分音符数均分，跨速度标记仍落在音乐网格上。多行只排序一次。
local function percussion(p,x,rows)
 local it,take=item(newTrack(p,'鼓组 · 步进'),x)
 local lo=r.TimeMap2_timeToQN(p,x.position)
 local step=(r.TimeMap2_timeToQN(p,x.finish)-lo)/16
 for _,row in ipairs(rows) do
  assert(validRow(row),'鼓组行无效')
  for i=0,15 do
   local hit=tonumber(row.steps:sub(i+1,i+1))
   if hit>0 then
    local a=r.MIDI_GetPPQPosFromProjQN(take,lo+i*step)
    local b=r.MIDI_GetPPQPosFromProjQN(take,lo+(i+.48)*step)
    assert(r.MIDI_InsertNote(take,false,false,a,b,9,row.pitch,math.min(127,row.velocity+(hit-1)*22),true),'写入鼓点失败')
   end
  end
 end
 r.MIDI_Sort(take)
 return it
end
function S.apply(p,op,a)
 local x,why=S.plan(p,op,a)
 if not x then return false,why end
 if op=='song_snapshot' then return M.versions.capture(p,M.lookup(p,x.guid),x.name) end
 local made
 local ok,info=C.write(p,x.summary,function()
  if op=='song_note' then C.append(p,'ideas',x.position,x.kind,x.text)
  elseif op=='song_layers' then for _,title in ipairs(packs[x.kind]) do newTrack(p,title) end
  elseif op=='song_sketch' then
   local tr=newTrack(p,roles[x.role]..' · 草稿')
   if midi[x.role] then made=item(tr,x) end
  elseif op=='song_groove' then made=percussion(p,x,{x}) end
 end,op=='song_note')
 return ok,info,made
end

-- 仅本地按钮可以改变选择或启动编辑器。远程新建不夺走制作人正在编辑的焦点。
local function edit(p,it)
 if it then
  r.SelectAllMediaItems(p,false);r.SetMediaItemSelected(it,true)
  r.SetOnlyTrackSelected(r.GetMediaItem_Track(it));r.UpdateArrange()
  r.Main_OnCommand(40153,0)
 end
end
local function sketch(ui,p,s)
 local ok,m,it=S.apply(p,'song_sketch',{role=s.role,bars=s.bars})
 ui.msg(m)
 if ok then
  if it then edit(p,it) else r.SetOnlyTrackSelected(r.GetTrack(p,r.CountTracks(p)-1)) end
 end
end
-- 已有音源时可直接沿用选中轨。选区优先；无选区时取光标后的指定小节。
-- 不删除、不合并、不切分任意媒体。固定分层轨的具体落点不明确，交由人手处理。
function S.inPlace(p,bars)
 if not C.active(p) or r.GetPlayStateEx(p)~=0 or r.CountSelectedTracks(p)~=1 or not C.int(bars,1,32) then
  return false,'请先停播并选中一条乐器轨'
 end
 local tr=r.GetSelectedTrack(p,0)
 if r.GetMediaTrackInfo_Value(tr,'C_LOCK')~=0 or r.GetMediaTrackInfo_Value(tr,'I_FREEMODE')~=0 then
  return false,'请使用未锁定的普通轨道'
 end
 local a,b=r.GetSet_LoopTimeRange2(p,false,false,0,0,false)
 if b<=a then a=r.GetCursorPositionEx(p);b=duration(p,a,bars) end
 if a<0 or b-a<.001 then return false,'请检查选区范围' end
 for i=0,r.CountTrackMediaItems(tr)-1 do
  local old=r.GetTrackMediaItem(tr,i)
  local start=r.GetMediaItemInfo_Value(old,'D_POSITION')
  if start<b-1e-7 and start+r.GetMediaItemInfo_Value(old,'D_LENGTH')>a+1e-7 then
   return false,'该范围已有片段，请双击编辑或另选空白处'
  end
 end
 local it
 local yes,why=C.write(p,'在当前轨开写',function() it=item(tr,{position=a,finish=b}) end)
 return yes,why,it
end
local function pad(ui,p,s)
 local I,c=ui.I,ui.c
 local w=I.GetContentRegionAvail(c)
 local h=I.GetTextLineHeight(c)
 local cols=w>16*(h+5) and 16 or 8
 ui.text('鼓组步进 · 十六等分，MIDI 通道 10',ui.pal.gold)
 I.TextWrapped(c,'点按切换空拍、普通、重音。右键清除。写入只添加新的 MIDI 片段，音源由你选择。')
 local width=ui.unit(cols)
 for row,d in ipairs(s.drums) do
  I.PushID(c,row)
  local _,pitch=ui.skin.integer('pitch',d.pitch,0,127,d.name..' %d',math.min(w*.45,9*h))
  if d.pitch~=pitch then d.pitch=pitch;s.saveSong=true end;ui.same()
  local _,velocity=ui.skin.integer('velocity',d.velocity,1,127,'力度 %d',math.min(w*.49,10*h))
  if d.velocity~=velocity then d.velocity=velocity;s.saveSong=true end
  for step=1,16 do
   if (step-1)%cols~=0 then ui.same() end
   local hit=tonumber(d.steps:sub(step,step))
   local label=hit==0 and ((step-1)%4==0 and tostring((step-1)//4+1) or '·') or ''
   local mode=false
   if hit>0 then mode=hit==2 and 'go' or true end
   local press=ui.btn(label..'##pad'..step,mode,width,h+13,hit==1 and 'hit' or hit==2 and 'accent' or nil,d.name..' · 第 '..step..' 格 · '..({'空拍','普通','重音'})[hit+1])
   if press or I.IsItemClicked(c,1) then
    s.saveSong=true
    d.steps=d.steps:sub(1,step-1)..(press and (hit+1)%3 or 0)..d.steps:sub(step+1)
   end
  end
  I.PopID(c)
 end
 if ui.flow('写入鼓组','go','在光标处新增一小节，保留步进草稿') then
  local active,used={},{}
  for _,d in ipairs(s.drums) do
   if validRow(d) then
    if used[d.pitch] then return ui.msg('有两行使用同一鼓键，请先修改键号') end
    used[d.pitch]=true;active[#active+1]=d
   end
  end
  if #active==0 then return ui.msg('先点亮鼓点') end
  local x,err=S.plan(p,'song_groove',active[1])
  if not x then return ui.msg(err) end
  local it
  local ok,info=C.write(p,'写入鼓组',function()it=percussion(p,x,active)end)
  ui.msg(info)
  if ok then r.SelectAllMediaItems(p,false);r.SetMediaItemSelected(it,true);r.SetOnlyTrackSelected(r.GetMediaItem_Track(it)) end
 end
 if ui.flow(s.cleared and '恢复上次网格' or '清空网格') then
  s.saveSong=true
  if s.cleared then s.drums=s.cleared;s.cleared=nil
  else s.cleared=s.drums;s.drums=nil end
 end
end
local function notePage(ui,p,s,kind)
 local I,c=ui.I,ui.c
 local key='note_'..kind
 if ui.capture(ui,p,s,key,key..'_time',kind,ui.markNow) then s.saveSong=true end
 if ui.flow('导出手记') then local _,m=C.export(p,'ideas');ui.msg(m) end
 s.ideasView=s.ideasView or {}
 ui.records(ui,p,s.ideasView,'ideas')
end
-- 仅摘取用户编辑过的数据。声音快照、确认框、鼠标按住等瞬态不参与恢复。
local function readSong(p,s)
 if not M.drafts then return end
 local prior=M.drafts.get(p,'song')
 if type(prior)~='table' or prior.version~=1 then return end
 if not s.role and roles[prior.role] then s.role=prior.role end
 if C.int(prior.bars,1,32) and prior.bars&(prior.bars-1)==0 then s.bars=prior.bars end
 for _,key in ipairs({'note_idea','note_sound'}) do
  if type(prior[key])=='string' then
   s[key]=prior[key]
   local time=prior[key..'_time']
   if C.number(time,0,8640000) then s[key..'_time']=time end
  end
 end
 if type(prior.drums)~='table' or #prior.drums~=4 then return end
 for i,d in ipairs(prior.drums) do
  if type(d)~='table' or not C.int(d.pitch,0,127) or not C.int(d.velocity,1,127) or
     type(d.steps)~='string' or #d.steps~=16 or d.steps:find('[^012]') then return end
  d.name=({'底鼓','军鼓','闭镲','开镲'})[i]
 end
 s.drums=prior.drums
end
local function draw(ui,p,page)
 local I,c=ui.I,ui.c
 local s=ui.state
 s.role=s.role or 'melody';s.bars=s.bars or 8
 if page=='idea' then
  -- 书房候选与「下次继续」只展示在灵感入口，不在构思和音色子页重复嵌入播放器。
  if M.bookLink then M.bookLink.draw(ui,p) end
  -- 从彼岸书房新建的工程把灵感存为原生 NOTES。只按需展开正文，不复制或覆写附件与手记。
  if ui.btn(s.showBook and '收起原始灵感' or '书房灵感与工程备注',s.showBook,-1) then s.showBook=not s.showBook end
  if s.showBook then
   local raw=r.GetSetProjectNotes(p,false,'')
   if type(raw)=='string' and raw~='' then I.TextWrapped(c,raw) else I.TextWrapped(c,'工程暂无原始备注，可以直接在下方写第一句。') end
  end
  ui.text('随手记 · 保存工程后可继续定位',ui.pal.gold)
  if ui.flow('回看采样缓冲',false,'已捕捉的内容可从顶部拖入工程，不自动启用监听') then ui.sampler() end
  if ui.flow('打开采样库') then ui.deck('samples') end
  if ui.flow('播放 / 停止') and r.GetPlayStateEx(p)&4==0 then r.Main_OnCommand(40044,0) end
  if ui.flow('录制已预备轨',false,'使用当前录音输入和录音模式，不改监听') then
   local armed=false
   for i=0,r.CountTracks(p)-1 do if r.GetMediaTrackInfo_Value(r.GetTrack(p,i),'I_RECARM')==1 then armed=true;break end end
   if r.GetPlayStateEx(p)~=0 or not armed then ui.msg('请先停播，检查输入并预备录音轨') else r.Main_OnCommand(1013,0) end
  end
  if r.GetPlayStateEx(p)&4==4 and ui.flow('停止录音','go') then r.Main_OnCommand(1016,0) end
  I.Separator(c)
  notePage(ui,p,s,'idea')
 elseif page=='write' then
  ui.text('以什么开始',ui.pal.gold)
  for _,k in ipairs(order) do if ui.flow(roles[k],s.role==k) then s.role=k end end
  I.Separator(c)
  if midi[s.role] then
   for _,n in ipairs({1,2,4,8,16,32}) do if ui.flow(n..' 小节',n==s.bars) then s.bars=n end end
  end
  I.Separator(c)
  if ui.flow(midi[s.role] and '新建并写 MIDI' or '建空音频轨','go','在光标处创建草稿，不覆盖其他片段') then sketch(ui,p,s) end
  if midi[s.role] and ui.flow('在当前轨开写',false,'沿用所选轨的乐器，使用时间选区或光标后指定小节，已有片段不会被覆盖') then
   local ok,why,it=S.inPlace(p,s.bars)
   ui.msg(why)
   if ok then edit(p,it) end
  end
  if ui.flow('编辑选中片段') then
   local it=r.GetSelectedMediaItem(p,0)
   if r.CountSelectedMediaItems(p)==1 and r.GetActiveTake(it) and r.TakeIsMIDI(r.GetActiveTake(it)) then edit(p,it)
   else ui.msg('请选择一个 MIDI 片段') end
  end
  if ui.flow('编曲分层') then local _,m=S.apply(p,'song_layers',{kind='band'});ui.msg(m) end
  if ui.flow('鼓组分层') then local _,m=S.apply(p,'song_layers',{kind='beat'});ui.msg(m) end
  if ui.flow('选择乐器') then ui.deck('library') end
  if s.role=='drum' then
   I.Separator(c)
   if not s.drums then
    s.drums={}
    for i,n in ipairs({'底鼓','军鼓','闭镲','开镲'}) do s.drums[i]={name=n,pitch=({36,38,42,46})[i],steps=('0'):rep(16),velocity=94} end
   end
   pad(ui,p,s)
  elseif s.role=='chord' then I.TextWrapped(c,'在钢琴窗选中根音，打开「变换」中的和弦印章。已有和弦可直接尝试琶音、扫弦和力度塑形。')
  else I.TextWrapped(c,'选中片段并框出循环范围，切到「乐段」收录第一组。无时间选区时按所选片段的总范围收录。') end
 else
  ui.text('声音分层',ui.pal.gold)
  if ui.flow('建立六层',false,'输入素材、起音、主体、低频、空间尾音、重采样') then
   local _,m=S.apply(p,'song_layers',{kind='sound'});ui.msg(m)
  end
  for _,pair in ipairs({{'找采样','samples'},{'听候选','basket'},{'机架','fx'},{'混音与宏','mix'},{'自动化','env'}}) do
   if ui.flow(pair[1]) then ui.deck(pair[2]) end
  end
  I.Separator(c)
  if ui.flow('存音色快照','go','保存当前所选单轨及处理链到本机版本库') then
   local _,m=S.apply(p,'song_snapshot',{});ui.msg(m)
  end
  if ui.flow('比较版本') then ui.tool('版本') end
  if ui.flow('选区重采样',false,'由宿主打印推子后立体声分轨，原轨将静音') then
   local a,b=r.GetSet_LoopTimeRange2(p,false,false,0,0,false)
   if not C.active(p) or r.GetPlayStateEx(p)~=0 or a>=b or r.CountSelectedTracks(p)==0 or M.studio.source(p)=='' then
    ui.msg('请先保存工程、停止走带，选中轨道并框出时间范围')
   elseif r.MB('将所选轨的时间选区渲染成新的立体声分轨，原轨将静音。请确认已为尾音预留时间。','安格尔 · 重采样',4)==6 and C.active(p) then
    r.Main_OnCommand(41716,0)
   end
  end
  I.Separator(c)
  notePage(ui,p,s,'sound')
 end
end
function S.draw(ui,p,page)
 local s=ui.state
 if not s.songLoaded then readSong(p,s);s.songLoaded=true end
 local role,bars=s.role,s.bars
 draw(ui,p,page)
 if M.drafts and (s.saveSong or s.role~=role or s.bars~=bars) then
  local ok,why=M.drafts.put(p,'song',{version=1,role=s.role,bars=s.bars,drums=s.drums,
    note_idea=s.note_idea,note_sound=s.note_sound,note_idea_time=s.note_idea_time,note_sound_time=s.note_sound_time})
  s.saveSong=nil
  if not ok then ui.msg(why) end
 end
end
return S
