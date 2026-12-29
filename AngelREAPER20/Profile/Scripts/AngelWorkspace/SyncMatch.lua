-- 安格尔 · 对齐证据层，由 fine.lua 在用户点选本地历史导出后加载。
-- 借用书房 AlignmentEngine 的独立锚点和候选差距规则，但此处只读 REAPER 峰值包络。
-- 不读取静音段推算位移，不改素材/工程，不自动拆分；“分段”提示交给书房的副本校准复核。
local R=reaper
local A={}
-- 两声道峰值按时间折叠，保留左右声道较大者。GetPeaks 低二十位是实际点数，
-- 第二块的最小值偏移按申请的点数计算。未建好峰值不以零补齐后参与相关性判断。
function A.peaks(src,start,step,n)
 if not src or n<1 or n>20000 or start<0 or step<=0 then return end
 local channels=math.min(2,R.GetMediaSourceNumChannels(src))
 if channels<1 then return end
 local buf=R.new_array(n*channels*2)
 local got=R.PCM_Source_GetPeaks(src,1/step,start,channels,n,0,buf)&0xfffff
 if got<n then return end
 local data,values=buf.table(),{}
 for i=1,n do
  local v=0
  for c=1,channels do
   local j=(i-1)*channels+c
   v=math.max(v,math.abs(data[j]),math.abs(data[n*channels+j]))
  end
  values[i]=v
 end
 return values
end

-- 返回匹配起点（零基）、最高归一化相关、与次峰的差距。常量包络、稀疏瞬态和
-- 相距 90 ms 以外仍有几乎同样好的候选都不宜自动采用。输入仅为峰值序列。
function A.correlate(ref,search,guard)
 local n=#ref
 if n<20 or #search<n then return end
 local sum,sq,max=0,0,0
 for i,v in ipairs(ref) do sum=sum+v;sq=sq+v*v;max=math.max(max,v) end
 local energy=sq-sum*sum/n
 if max<1e-5 or energy<max*max*.001 then return end
 local hits=0
 for _,v in ipairs(ref) do if v>max*.06 then hits=hits+1 end end
 if hits<math.max(5,n*.08) then return end
 local scores,best,where={},-2,nil
 local a,b=0,0
 for i=1,n do a=a+search[i];b=b+search[i]^2 end
 for k=0,#search-n do
  local xx=b-a*a/n
  if xx>1e-12 then
   local xy=0
   for j=1,n do xy=xy+ref[j]*search[k+j] end
   local score=(xy-a*sum/n)/math.sqrt(xx*energy)
   scores[k]=score
   if score>best then best=score;where=k end
  end
  if k+n<#search then
   local before,after=search[k+1],search[k+n+1]
   a=a-before+after;b=b-before*before+after*after
  end
 end
 if where==nil then return end
 local runner=-1
 for k,v in pairs(scores) do if math.abs(k-where)>guard then runner=math.max(runner,v) end end
 return where,best,best-runner
end

-- 各锚点都以片段在工程中的本地时间为横轴。即使有播放率，返回值仍为工程毫秒，
-- 写入时由 SyncBatch.propose 统一转回源秒，避免二次乘播放率。
local function locate(src,ref,row,base,t,span,step,center,radius)
 local bins=math.floor(span/step)
 local origin=row.from/row.rate+base+t
 local left=math.max(math.ceil(-origin/step),math.floor((center-radius)/step))
 local right=math.min(math.floor((row.duration/row.rate-origin)/step)-bins,math.ceil((center+radius)/step))
 if right<=left then return nil,'源可比范围不足' end
 local refEnv=A.peaks(ref,t,step,bins)
 local srcEnv=A.peaks(src,math.max(0,(origin+left*step)*row.rate),step*row.rate,bins+right-left)
 if not refEnv or not srcEnv then return nil,'峰值未就绪，可在书房做完整波形校准' end
 local index,quality,margin=A.correlate(refEnv,srcEnv,math.floor(.09/step))
 if not index then return nil,'静音或有效声音不足' end
 if margin<.04 then return nil,'存在多个相似段落' end
 return {ms=(left+index)*step*1000,score=quality}
end
local function compare(src,ref,row,base,length)
 local duration,qn=R.GetMediaSourceLength(ref)
 if qn or not duration or math.abs(duration-length)>.16 then return nil,'参考音频时长与范围不符，请核对时间选区' end
 length=math.min(length,duration)
 if length<1.5 then return nil,'三点检测需要至少 1.5 秒' end
 local span=math.min(length/3,1.8)
 local result={points={},score=1}
 for i,t in ipairs({0,(length-span)/2,length-span}) do
  local rough,why=locate(src,ref,row,base,t,span,.010,0,8)
  local label=({'头','中','尾'})[i]
  if not rough or rough.score<.64 then return nil,label..' · '..(why or '声音差异过大') end
  local fine=locate(src,ref,row,base,t,span,.002,rough.ms*.001,.018)
  -- 保调变速素材的细粒度峰值不一定相关，粗定位不够可靠时禁止生成应用建议。
  local chosen=fine and fine.score>=.72 and fine or rough
  if chosen.score<.72 then return nil,label..' · 相关性不足' end
  result.points[i]=chosen.ms
  result.score=math.min(result.score,chosen.score)
 end
 local first,mid,last=table.unpack(result.points)
 local spread=math.max(first,mid,last)-math.min(first,mid,last)
 if spread<=12 then
  result.ms=first+mid+last-math.max(first,mid,last)-math.min(first,mid,last)
  result.kind='整体位移'
 elseif math.abs(mid-(first+last)/2)<=math.max(6,spread*.12) then
  result.kind='疑似渐变漂移，请核对速率'
 else
  result.kind='疑似分段剪辑，请用书房副本校准'
 end
 return result
end

-- 参考文件来自显式选择，不自动遍历用户磁盘。传入的 src 归工程所有，不能销毁。
-- 文件外层参考源仅在此调用期间持有，异常和提前退出都释放。
function A.match(src,row,file,first,last)
 local base,length=0,row.length
 if first and last and last>first then
  if first<row.time-.00001 or last>row.time+row.length+.00001 then return nil,'时间选区需完整位于当前片段内' end
  base=math.max(0,first-row.time);length=last-first
 end
 local ref=R.PCM_Source_CreateFromFile(file)
 if not ref then return nil,'无法解码参考音频' end
 local ok,result,reason=pcall(compare,src,ref,row,base,length)
 R.PCM_Source_Destroy(ref)
 if not ok then return nil,'无法读取参考峰值 · '..tostring(result) end
 return result,reason
end

-- 当前目录批查。由用户指定目录中的一个文件，仅读其同级常见音频，不递归、不开工程。
-- 每次推进至多打开一个候选，跨帧仅保留文件名及分数。达到上限后不选“部分最佳”。
-- 同名和编号可能已改，必须依据时长与独立音频证据排序。近似并列时交给人工判断。
local formats={wav=true,mp3=true,flac=true,aif=true,aiff=true,ogg=true,wv=true,m4a=true,opus=true}
function A.search(job,src,row)
 local i=job.cursor or 0
 local name=R.EnumerateFiles(job.folder,i)
 if not name then
  if not job.best then return true,nil,'无可靠候选，请核对参考范围或在书房做完整校准' end
  if job.nextScore and job.best.score-job.nextScore<.05 then return true,nil,'多个候选相近，请单独选择参考音频' end
  return true,job.best
 end
 if i>=256 then return true,nil,'当前目录超过 256 项，请缩小参考目录' end
 job.cursor=i+1
 local ext=name:match('%.([%w]+)$')
 if not ext or not formats[ext:lower()] then return false end
 local file=job.folder..name
 if file:gsub('\\','/'):lower()==row.source:gsub('\\','/'):lower() then return false end
 local result=A.match(src,row,file,job.first,job.last)
 if result then
  result.file=name
  if not job.best or result.score>job.best.score then
   job.nextScore=job.best and job.best.score or nil
   job.best=result
  else
   job.nextScore=math.max(job.nextScore or -1,result.score)
  end
 end
 return false
end
return A
