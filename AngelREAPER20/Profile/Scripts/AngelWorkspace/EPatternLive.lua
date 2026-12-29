-- 安格尔 · 人手排练与演奏记录，仅由工作台本地操作发起。草稿服务可选，只保留定位引用与演奏顺序。
-- 排练区是用户确认创建的真实独立片段，退出后可继续编辑，不创建临时隐藏轨或临时插件。
-- 演奏只改变走带位置与循环范围，不改原轨静音、音量或录音预备，不向 MIDI 设备发送消息。
local S,A,drafts,refs=...
local R=reaper
local L={}
local memories,live={}
local function check(pass,msg) if not pass then error(msg,0) end end
local function near(a,b) return a and b and math.abs(a-b)<1e-5 end
local function time(p,q) return R.TimeMap2_QNToTime(p,q) end
local function qn(p,t) return R.TimeMap2_timeToQN(p,t) end
local function current(p) return R.EnumProjects(-1,'')==p end
local function revision(p) return R.GetProjectStateChangeCount and R.GetProjectStateChangeCount(p) or 0 end
local function bounds(p,loop) return R.GetSet_LoopTimeRange2(p,false,loop,0,0,false) end
local function snap(p,loop,a,b) R.GetSet_LoopTimeRange2(p,true,loop,a,b,false) end
function L.playing(p) return live~=nil and live.p==p end
function L.busy() return live~=nil end
-- 草稿只在结构改变或记下一次切换时更新，绝不逐帧写入。任何本机存储失败都不能中断走带。
local function persist(p,mem)
 if not drafts then return end
 local ok,done,why
 if #mem.blocks==0 then ok,done,why=pcall(drafts.clear,p,'pattern')
 else
  ok,done,why=pcall(drafts.put,p,'pattern',{schema=1,blocks=mem.blocks,order=mem.order})
 end
 mem.warning=(not ok or done==false) and ('排练草稿未保存 · '..tostring(why or done)) or nil
end
-- 只恢复数据，不恢复播放、待切换、选区或撤销栈所有权。借用乐段库校验嵌套 GUID、片段边界与容量。
local function restore(p,mem)
 local d=drafts.get(p,'pattern')
 if not d or not next(d) then return end
 check(d.schema==1 and #d.blocks>0 and #d.blocks<=S.maxScenes and #d.order<=64,'草稿格式异常')
 local bank={schema=1,rows={},locked={},choices={},scenes=d.blocks}
 for _,v in ipairs(d.blocks) do
  check(v.a>=0 and v.b>v.a and near(v.b-v.a,v.length_qn),'段落范围异常')
  for guid,cell in pairs(v.cells) do
   if bank.choices[guid]==nil then
    bank.rows[#bank.rows+1]=guid;bank.choices[guid]=0;bank.locked[guid]=false
   end
   for _,ref in ipairs(cell) do check(near(ref.at,v.a+ref.off),'片段定位异常') end
  end
 end
 S.prepare(bank)
 for _,entry in ipairs(d.order) do
  check(d.blocks[entry.index] and entry.span>0 and entry.span<=d.blocks[entry.index].length_qn+1e-6,'演奏顺序异常')
 end
 mem.blocks,mem.order=d.blocks,d.order
 mem.notice='已恢复本机排练草稿，播放或回印前会重新检查排练副本'
end
function L.state(p)
 if not memories[p] then
  local mem={blocks={},order={},choice=1}
  if drafts and not pcall(restore,p,mem) then mem.warning='上次排练草稿无效，未自动恢复' end
  -- 排练与未采用 B 各自保存，任一份故障不影响另一份。没有已存工程时由 Drafts 暂存内存。
  if drafts then
   local ok,v=pcall(drafts.get,p,'patternTrial')
   if ok and type(v)=='table' and next(v) then mem.saved=v end
  end
  if refs then refs.restore(p,mem) end
  memories[p]=mem
 end
 return memories[p],L.playing(p) and live or nil
end
-- 只有乐段试验页能提交本机 B。只读 MCP 可看到是否有留稿，看不到内容或新的写入入口。
function L.saveTrial(p,data)
 local mem=L.state(p)
 if drafts then
  local ok,done,why=pcall(drafts.put,p,'patternTrial',data or {})
  if not ok or not done then return false,'B 草稿写入失败 · '..tostring(why or done) end
 end
 mem.saved=data
 return true
end
-- 由工作台在人手关闭标签时回收。失效工程不能再读 API，也不再尝试切换走带。
function L.forget(p)
 if L.playing(p) then live=nil end
 memories[p]=nil
end
function L.discard(p,all)
 local mem=L.state(p)
 check(current(p) and not live and R.GetPlayStateEx(p)==0,'请先停止排练')
 mem.order={};mem.notice='已清空演奏顺序'
 if all then mem.blocks={};mem.label=nil;mem.ab=nil;mem.notice='已解除排练关联，保留时间线片段' end
 persist(p,mem)
 return true,mem.notice
end
-- 仅在一次手动确认后生成。如果没有显式确认，不为试听写入媒体。
-- 单组合适合快速 A/B。整组排练先应用每个锁定行，避免换段时鼓和 Bass 意外一起改变。
local function build(p,kind)
 check(current(p) and not live and R.GetPlayStateEx(p)==0,'请先停止播放或录音')
 local mem=L.state(p)
 check(#mem.order==0,'尚有演奏记录，请先印到编排或明确清空')
 local b,raw=S.read(p)
 local parts={}
 if kind=='ab' then
  check(mem.trial and raw==mem.trial.old,'组合已改变，请重新开启试验')
  parts={{scene=S.mixed(b,nil,'A · 原组合')},{scene=S.mixed(mem.trial.bank,nil,'B · 试验')}}
 elseif kind=='single' then parts[1]={scene=S.mixed(b)}
 elseif kind=='all' then
  for i=1,#b.scenes do parts[i]={scene=S.mixed(b,i)} end
 else error('未知排练类型',0) end
 check(#parts>0,'先登记一个乐段')
 local batch=A.prepare(p,b,parts,nil,false)
 batch.rehearsal=true
 -- 排练副本继承源静音。预览时就定位到此问题，避免创建无法试听的一批副本。
 for _,piece in ipairs(batch.pieces) do
  check(R.GetMediaItemInfo_Value(piece.source,'B_MUTE')==0,'组合含静音片段，请先核对或将该行设为休止')
 end
 for _,v in ipairs(batch.blocks) do
  check(time(p,v.b)-time(p,v.a)>=.25,'排练段过短，请扩大时间选区至至少 250 毫秒')
 end
 local sig=S.mark(raw..kind..(kind=='ab' and S.prepare(mem.trial.bank) or '')..revision(p)..'/'..batch.from..'/'..batch.to)
 return batch,sig
end
function L.plan(p,kind)
 local batch,sig=build(p,kind)
 local nextStep=kind=='ab' and '写入后可按住 A 或 B。' or '写入后点击段名试听。'
 local prior=#L.state(p).blocks>0 and '上轮副本将留在时间线上，建议先停用。' or ''
 return {signature=sig,summary=('排练副本 · %d 段 %d 个片段，工程尾 %.2f–%.2f 秒。保留在原轨。'):format(
  #batch.blocks,#batch.pieces,batch.from,batch.to)..nextStep..prior}
end
function L.create(p,kind,signature)
 local batch,sig=build(p,kind)
 check(sig==signature,'工程或组合有变化，请重新检查排练区')
 local mem=L.state(p)
 local label='安格尔 · 创建排练区 '..sig
 mem.blocks=A.commit(p,batch,label)
 mem.choice=1;mem.order={};mem.label=label
 mem.ab=kind=='ab' and mem.trial or nil
 mem.pairStamp=mem.ab and S.mark(S.prepare(mem.ab.bank)) or nil
 mem.pairRev=revision(p)
 mem.notice='已在工程尾创建排练区，整首导出前请排除排练副本'
 persist(p,mem)
 if refs then refs.update(p,mem,false) end
 return true,mem.notice
end
-- 只允许撤回尚处于原生撤销栈顶的本次排练；用户后续的混音、剪辑和编曲不会被批量撤销。
function L.withdraw(p)
 local mem=L.state(p)
 check(current(p) and R.GetPlayStateEx(p)==0 and not live and #mem.order==0,'先结束排练并处理演奏记录')
 check(mem.label and R.Undo_CanUndo2(p)==mem.label,'已有后续编辑，请在原生撤销历史中检查排练区')
 check(R.Undo_DoUndo2(p)~=0,'宿主未能撤回排练区')
 if refs then refs.update(p,mem,true) end
 mem.blocks={};mem.label=nil;mem.ab=nil;mem.notice='已撤回排练副本'
 persist(p,mem)
 return true,mem.notice
end
local function shape(mem)
 local b={rows={}}
 local seen={}
 for _,v in ipairs(mem.blocks) do
  for guid in pairs(v.cells) do
   if not seen[guid] then seen[guid]=true;b.rows[#b.rows+1]=guid end
  end
 end
 return b
end
local function verify(p,mem)
 local index=A.index(p,shape(mem))
 for _,block in ipairs(mem.blocks) do
  for guid,cell in pairs(block.cells) do
   local why=A.issue(p,index[guid],cell)
   if why then error('排练副本有变化 · '..why,0) end
   for _,ref in ipairs(cell) do
    local it=index[guid].items[ref.id]
    local _,flag=R.GetSetMediaItemInfo_String(it,'P_EXT:AngelPatternRehearsal1','',false)
    check(flag=='1','原排练标签缺失，请检查时间线')
    check(R.GetMediaItemInfo_Value(it,'B_MUTE')==0,'排练副本已静音，请核对后恢复或重新排练')
   end
  end
 end
end
-- 撤销栈顶已有其它操作时，不回滚后续编辑，只允许明确确认后停用仍存在、身份未变化的本轮副本。
function L.retire(p,signature)
 local mem=L.state(p)
 check(current(p) and R.GetPlayStateEx(p)==0 and not live and #mem.order==0,'请先停止并处理演奏记录')
 local index=A.index(p,shape(mem))
 local n=A.retire(p,mem.blocks,index,false)
 local sig=S.mark(S.encode(mem.blocks)..'/'..R.GetProjectStateChangeCount(p)..'/'..n)
 if not signature then return {signature=sig,summary=('静音本轮 %d 个排练副本。保留媒体、原始片段和后续编辑。'):format(n)} end
 check(sig==signature,'排练副本已变化，请重新预览')
 A.retire(p,mem.blocks,index,true)
 L.discard(p,true)
 return true,('本轮 %d 个副本已静音，Ctrl+Z 可恢复声音'):format(n)
end
-- 批量收回后停止复用原回放块；若用户还有待印演奏或未采用的临时试验，不能打断这两条路径。
function L.collect(p,signature)
 check(refs,'当前排练服务未启用跨轮登记')
 local mem=L.state(p)
 check(current(p) and R.GetPlayStateEx(p)==0 and not live and not mem.trial and #mem.order==0,
   '请先停止排练、结束试验并处理演奏记录')
 local done,msg=refs.retire(p,mem,signature)
 if signature and done then L.discard(p,true) end
 return done,msg
end
local function owned(a)
 local x,y=bounds(a.p,true)
 return near(x,a.pos) and near(y,a.right) and R.GetSetRepeatEx(a.p,-1)==1
end
-- 只对本轮设过的编辑光标拥有恢复权。开始播放后的播放头可以自由前进，但作者
-- 手动移动编辑光标或另行框选时，不能让下一次量化跳转把刚刚的手势覆盖掉。
local function steering(a)
 local x,y=bounds(a.p,false)
 return near(R.GetCursorPositionEx(a.p),a.anchor) and near(x,a.selX) and near(y,a.selY)
end

-- 演奏单仅存段号与本次实际选择的量化时长，不录制任何外部音频。停止时按完整末段收尾。
local function log(a,span)
 local list=a.mem.order
 if a.record and #list<64 then
  list[#list+1]={index=a.index,span=span}
  persist(a.p,a.mem)
 end
end
local function finish(reason,stop,complete)
 local a=live;live=nil
 if not a then return end
 local p=a.p
 if not R.ValidatePtr(p,'ReaProject*') then return end
 if complete and a.record then log(a,a.mem.blocks[a.index].length_qn) end
 a.mem.notice=reason
 if R.GetPlayStateEx(p)&4~=0 then return end
 -- 自己设置的循环点和光标可能递增宿主修订；只有恢复前仍是独占状态，才允许下次复用 A/B 副本。
 local mine=owned(a)
 local manual=not mine or not steering(a)
 local retain=a.pair and a.rev==revision(p) and not manual
 local state=R.GetPlayStateEx(p)
 if stop and state==1 and not manual then R.OnStopButtonEx(p) end
 -- 人手改过的循环点、编辑光标或时间选区保持不动。宿主将时间选择与循环点关联时，先恢复选择再恢复循环。
 if owned(a) then
  local x,y=bounds(p,false)
  if near(x,a.selX) and near(y,a.selY) then snap(p,false,a.s0,a.s1) end
  snap(p,true,a.x,a.y)
  R.GetSetRepeatEx(p,a.repeatOn)
 end
 if not manual and near(R.GetCursorPositionEx(p),a.anchor) then R.SetEditCurPos2(p,a.cursor,false,false) end
 if retain then a.pair.pairRev=revision(p) end
end
local function startBlock(a,i,seek,offset)
 local v,p=a.mem.blocks[i],a.p
 a.index=i;a.mem.choice=i;a.pending=nil;a.edge=nil;a.prev=v.a
 a.pos=time(p,v.a);a.right=time(p,v.b)
 snap(p,true,a.pos,a.right)
 a.selX,a.selY=bounds(p,false)
 R.GetSetRepeatEx(p,1)
 check(owned(a),'宿主没有接受循环点，请检查走带')
 -- 滑动 A/B 时锚点可位于段中，与整段循环的左界分开记录。不要用播放头作为恢复判据。
 a.anchor=offset and time(p,v.a+offset) or a.pos
 R.SetEditCurPos2(p,a.anchor,false,seek)
 if not seek then R.OnPlayButtonEx(p) end
 a.rev=revision(p)
 -- seek 后声卡缓冲中会短暂保留上一段的位置，等待播放头实际进入新段，避免重复计数。
 a.wait=R.time_precise()+1.5
end
function L.launch(p,i,whole,record)
 check(current(p),'工程已切换')
 local mem=L.state(p)
 check(not mem.trial,'请先采用或放弃试验')
 check(mem.blocks[i],'请先生成排练副本')
 if not live then
  check(R.GetPlayStateEx(p)==0,'请先停止其他播放或录音')
  check(not record or #mem.order==0,'已有记录，请先写入或清空')
  verify(p,mem)
  A.exclusive(p,mem.blocks)
  local x,y=bounds(p,true)
  local s0,s1=bounds(p,false)
  live={p=p,mem=mem,x=x,y=y,s0=s0,s1=s1,cursor=R.GetCursorPositionEx(p),
      repeatOn=R.GetSetRepeatEx(p,-1),record=record,whole=whole}
  local ok,why=pcall(startBlock,live,i,false)
  if not ok then finish('启动排练失败',false,false);error(why,0) end
  mem.notice=record and '记录中，停止时补齐末段' or '排练中，点击另一段排队'
  return true,mem.notice
 end
 local a=live
 check(a.p==p and R.GetPlayStateEx(p)==1 and owned(a) and steering(a) and a.rev==revision(p),
  '播放状态已变化，请重新开始')
 if a.pending==i then a.pending=nil;a.edge=nil;return true,'已取消切换' end
 local v=a.mem.blocks[a.index]
 local pos=math.max(a.prev,v.a)
 local _,_,endQN=R.TimeMap_QNToMeasures(p,pos+1e-5)
 -- 按工程拍号图寻找下一条小节线。短段或选择「整段」时只在当前段末切换。
 a.pending=i;a.edge=a.whole and v.b or math.min(endQN,v.b)
 return true,'已排队，再点一次取消'
end
function L.close() finish('已停止排练',true,true) end
-- 按下、滑过另一侧时共用一条来源检查。准备好的 A/B 副本只在矩阵不变、
-- 音乐工程也未被编辑时有效；我们自己的循环与光标变化计入本次试听的修订。
local function audition(p,side,session)
 local mem=L.state(p)
 local trial=mem.trial
 check(trial and (side==1 or side==2),'请先开启试验')
 local b,raw=S.read(p)
 check(raw==trial.old,'组合已改变，请重新开启试验')
 local source=side==1 and b or trial.bank
 local scene=S.mixed(source)
 local block,pair
 if mem.ab==trial and mem.pairStamp==S.mark(S.prepare(trial.bank)) then
  -- 有些脚本的原生编辑在帧末或撤销块结束后才递增修订。即便修订相同，也重新按 GUID 和范围核对来源。
  local sources=A.index(p,source)
  for guid,cell in pairs(scene.cells) do
   local why=A.issue(p,sources[guid],cell)
   check(not why,why)
  end
  local expected=session and session.pair==mem and session.rev or mem.pairRev
  check(expected==revision(p),'工程有后续编辑，旧 A/B 副本已失效，请重新准备')
  verify(p,mem)
  pair=mem
  block=A.origin(p,b,mem.blocks[side])
 else block=A.origin(p,b,scene) end
 check(time(p,block.b)-time(p,block.a)>=.25,'至少选择 250 毫秒的片段')
 return block,pair
end
-- 按住试听与现场排练复用同一份走带所有权。只允许从停播发起，不打断用户已有播放。
function L.hold(p,side)
 check(current(p) and not live and R.GetPlayStateEx(p)==0,'请先停止播放或录音')
 local block,pair=audition(p,side)
 local x,y=bounds(p,true)
 local s0,s1=bounds(p,false)
 live={p=p,mem={blocks={block}},x=x,y=y,s0=s0,s1=s1,cursor=R.GetCursorPositionEx(p),
   repeatOn=R.GetSetRepeatEx(p,-1),held=side}
 local ok,why=pcall(startBlock,live,1,false)
 if not ok then finish('试听启动失败',true,false);error(why,0) end
 live.pair=pair;live.touched=R.time_precise()
 return true
end
-- 已按住时滑到另一按钮，按四分音符偏移对齐拍点。没有对应拍点就保持原侧，
-- 禁止截断、取余或自动创建副本。快速往返时，首个缓冲区可能仍属于上个位置。
function L.slide(p,side)
 local a=live
 check(a and a.held and a.p==p and current(p) and R.GetPlayStateEx(p)==1 and owned(a) and steering(a)
   and revision(p)==a.rev,'试听已结束或走带已接管，请松开后重试')
 if a.held==side then return true end
 local block,pair=audition(p,side,a)
 local origin=a.mem.blocks[1]
 local offset=qn(p,R.GetPlayPositionEx(p))-origin.a
 check(offset>=0 and offset<origin.length_qn,'播放头尚未进入本段，请稍后再切换')
 check(offset<block.length_qn,'当前拍点超过另一侧长度，保留原侧试听')
 a.mem.blocks[1]=block
 local ok,why=pcall(startBlock,a,1,true,offset)
 if not ok then finish('切换失败，已退出试听',true,false);error(why,0) end
 a.pair=pair;a.held=side;a.touched=R.time_precise()
 return true
end
-- 面板被完全裁切、焦点转移或工作台暂时未绘制时，不允许“按住”变成无休止播放。
function L.touch()
 if live and live.held then live.touched=R.time_precise() end
end
function L.release()
 if live and live.held then finish('试听结束',true,false) end
end
local function step(p)
 local a=live
 if not a then return end
 if not R.ValidatePtr(a.p,'ReaProject*') or p~=a.p or not current(a.p) then
  return finish('已离开原工程',true,true)
 end
 local state=R.GetPlayStateEx(p)
 if state~=1 then return finish('排练已停止',false,true) end
 if not owned(a) or not steering(a) then return finish('走带已由手动接管',false,true) end
 if revision(p)~=a.rev or a.held and R.time_precise()-a.touched>.75 then
  return finish('工程已变或已离开试听',true,false)
 end
 local block=a.mem.blocks[a.index]
 local pos=qn(p,R.GetPlayPositionEx(p))
 if pos<block.a-1e-4 or pos>block.b+1e-4 then
  if a.wait and R.time_precise()<a.wait then return end
  return finish('播放头已离开排练区',false,true)
 end
 a.wait=nil
 local wrap=pos+1e-4<a.prev
 -- 实际监听受 defer 周期和声卡缓冲影响。记录和回印使用精确拍点，不把这帧的延迟带回编排。
 if a.pending and (wrap or pos>=a.edge-1e-6) then
  log(a,a.edge-block.a)
  startBlock(a,a.pending,true)
 elseif wrap then log(a,block.length_qn);a.prev=pos
 else a.prev=pos end
 if a.record and #a.mem.order>=64 then finish('已记录 64 段，停止排练',true,false) end
end
function L.tick(p)
 local ok=pcall(step,p)
 if not ok then pcall(finish,'排练已中断，请检查循环点',true,false) end
end
local function performance(p)
 check(current(p) and not live and R.GetPlayStateEx(p)==0,'请先停止排练')
 local mem=L.state(p)
 check(#mem.order>0,'没有已记录的段落')
 verify(p,mem)
 local parts={}
 for i,entry in ipairs(mem.order) do
  parts[i]={scene=mem.blocks[entry.index],span=entry.span}
 end
 local batch=A.prepare(p,shape(mem),parts,nil,true)
 local sig=S.mark(S.encode(mem.order)..'/'..R.GetProjectStateChangeCount(p)..'/'..batch.from..'/'..batch.to)
 return mem,batch,sig
end
function L.take(p,signature)
 local mem,batch,sig=performance(p)
 if not signature then
  return {signature=sig,summary=('印演奏 · %d 段 %.2f–%.2f 秒。新增区域，%d 个副本将在切换点收尾。原排练区保留。'):format(
   #mem.order,batch.from,batch.to,batch.cuts)}
 end
 check(sig==signature,'演奏记录或工程已有变化')
 A.commit(p,batch,'安格尔 · 演奏转编排')
 mem.order={};mem.notice='演奏已写入工程尾'
 persist(p,mem)
 return true,mem.notice
end
return L
