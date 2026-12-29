-- 右栏扁平绘制层。布局使用 ReaImGui 的逻辑单位；宿主负责各窗口的物理 DPI。
-- 只用当前字体的真实字宽、行高，避免系统 DPI 与脚本再做一次叠乘。
local I,c,root=...
local outline=dofile(root..'/Scripts/AngelStage/Outline.lua')
local skin={}
local keys={['新轨']='insert',['保存']='save',['混音']='waveform',['掌机']='dock',['收起']='collapse',
 ['创作']='note',['结构']='routing',['暂存 B']='save',['继续 B']='loop',
 ['集中收回']='collapse',['导入选段']='insert',['导入整曲']='tracks',
 ['框选本段']='mark',['读取当前段']='home',['编辑光标']='note',['工程尾']='mark',
 ['电子制作']='tracks',['灵感']='fav',['构思']='note',['乐段']='loop',['音色']='rack',
 ['编曲']='routing',['细化']='phase',['成品']='mark',['写段落']='note',['做音色']='rack',
 ['记录此刻']='mark',['找采样']='search',['音色快照']='save',['试听']='play',['关闭']='collapse',
 ['展开']='expand',['工具']='settings',['锁定']='lock',['提交']='save',['播放']='play',['停止']='stop',
 ['定位']='home',['对齐']='phase',['搜索']='search',['效果']='send',['体检']='waveform',['草稿']='note',
 ['试验 A/B']='loop',['按住听 A']='play',['按住听 B']='play',['归档']='save',
 ['送往编曲']='routing',['未完成']='note',['记录此刻 · M']='mark',['停止对照']='stop',
 ['维护']='settings',['记一下 · M']='note',['其他分类']='expand',['下次继续']='mark',
 ['按住独听']='play',['演奏']='waveform',['演奏反馈']='waveform',['曲尾']='mark',
 ['诊断']='vu',['制作']='tracks',['版本']='rack'}
function skin.theme(day,pal)skin.pal=pal;skin.day=day end
local function shape(dl,name,x,y,size,col)
 return outline(name,x,y,size,function(a,b,d,e,w)I.DrawList_AddLine(dl,a,b,d,e,col,w)end)
end
function skin.note()
 local x,y=I.GetCursorScreenPos(c)
 local h=I.GetTextLineHeight(c)
 shape(I.GetWindowDrawList(c),'note',x,y,h,skin.pal.accent)
 I.Dummy(c,h,h)
end
-- 二分到 UTF-8 字符边界，组合符/表情不截成非法字节。只在控件挤不下时计算。
function skin.fit(label,w)
 if I.CalcTextSize(c,label)<=w then return label end
 if w<I.CalcTextSize(c,'…') then return '' end
 local n=utf8.len(label)
 if not n then return '…' end
 local left,right=0,n
 while left<right do
  local mid=(left+right+1)//2
  local s=label:sub(1,utf8.offset(label,mid+1)-1)..'…'
  if I.CalcTextSize(c,s)<=w then left=mid else right=mid-1 end
 end
 return label:sub(1,utf8.offset(label,left+1)-1)..'…'
end
function skin.btn(s,mode,w,h,action,tip)
 local label=(s:match('^(.-)##') or s):gsub('[\r\n\t]',' ')
 local pal=skin.pal
 local icon=action or keys[label]
 -- 步进格由几何图形表达轻重，避免不同机器的字体回退把圆点和菱形画成方框。
 local pad=action=='hit' or action=='accent'
 if pad then icon=nil end
 local selector=action=='selector'
 if selector then icon=nil end
 local tw,th=I.CalcTextSize(c,label)
 local line=I.GetTextLineHeight(c)
 local size=math.floor(math.max(13,line))
 local gap=label=='' and 0 or 4
 local width=w or 0
 local avail=I.GetContentRegionAvail(c)
 if width<=0 then width=width<0 and avail+width or math.max(28,tw+16+(icon and size+gap or 0)) end
 width=math.max(8,math.min(width,avail))
 local height=math.max(h or 26,line+9)
 for _,k in ipairs({'Button','ButtonHovered','ButtonActive','Text'}) do I.PushStyleColor(c,I['Col_'..k](),0) end
 local ok=I.Button(c,'##angel_'..s,width,height)
 I.PopStyleColor(c,4)
 -- ImGui 已为裁切区外的按钮预留布局。此时不绘制矢量覆盖层，避免刚打开子窗口时误用旧矩形。
 if not I.IsItemVisible(c) then return ok end
 local x,y=I.GetItemRectMin(c)
 local right,bottom=I.GetItemRectMax(c)
 local hot,down=I.IsItemHovered(c),I.IsItemActive(c)
 local dl=I.GetWindowDrawList(c)
 local tab=mode=='tab' or mode=='offtab'
 local on=mode and mode~='offtab'
 local go=mode=='go'
 -- 夜间的基础亮红适合线条，叠在梅紫选中底上作小字会偏暗，文字与控件分开取色。
 local ink=go and 0xffffffff or on and pal.accent_text or (tab and not hot and pal.muted or pal.ink)
 local bg=go and (down and pal.primary_down or hot and pal.primary_hover or pal.btn) or down and pal.selected or hot and pal.hover or on and pal.header_sel or tab and pal.bg or pal.panel2
 I.DrawList_AddRectFilled(dl,x,y,right,bottom,bg,tab and 0 or 3)
 if tab or on and not go then I.DrawList_AddRectFilled(dl,x,bottom-(on and 2 or 1),right,bottom,on and pal.accent or pal.border) end
 local room=width-8-(selector and 13 or 0)
 if icon and tw+size+gap>room and tw>0 then icon=nil end
 local caption=skin.fit(label,room-(icon and size+gap or 0))
 local needed=I.CalcTextSize(c,caption)+(icon and size+gap or 0)
 local left=math.floor(x+4+math.max(0,(room-needed)*.5))
 local mid=(y+bottom)*.5
 I.DrawList_PushClipRect(dl,x+1,y,right-1,bottom,true)
 if icon and shape(dl,icon,left,mid-size*.5,size,ink) then left=left+size+gap end
 if pad then
  local scale=math.max(1,math.min(width,height,line)*.23)
  local center=(x+right)*.5
  if action=='hit' then I.DrawList_AddCircleFilled(dl,center,mid,scale,ink,20)
  else
   I.DrawList_AddQuadFilled(dl,center,mid-scale*1.35,center+scale*1.1,mid,center,mid+scale*1.35,center-scale*1.1,mid,ink)
  end
 elseif caption~='' then I.DrawList_AddText(dl,left,math.floor(mid-th*.5),ink,caption) end
 if selector then shape(dl,'collapse',right-17,mid-6,12,pal.muted)end
 I.DrawList_PopClipRect(dl)
 if hot and reaper.ImGui_SetMouseCursor then I.SetMouseCursor(c,I.MouseCursor_Hand()) end
 if hot and (tip or label~=caption) then I.SetTooltip(c,tip or label) end
 return ok
end
function skin.unit(count)return math.max(10,math.floor((I.GetContentRegionAvail(c)-(count-1)*5)/count))end
-- 宽度只取 ReaImGui 客户区和当前字体。自动折行的按钮不靠硬编码像素判断每行数量。
function skin.bind(ui)
 local I,c=ui.I,ui.c
 local lastY,lastRight
 ui.flow=function(caption,on,tip)
  local x,y=I.GetCursorScreenPos(c)
  local width=I.CalcTextSize(c,(caption:gsub('##.*','')))+I.GetTextLineHeight(c)+23
  if lastY and math.abs(y-lastY)<1.1 and lastRight+width+6<=x+I.GetContentRegionAvail(c) then ui.same() end
  local hit=ui.btn(caption,on,width,nil,nil,tip)
  lastRight=I.GetItemRectMax(c)
  local _,ny=I.GetCursorScreenPos(c)
  lastY=ny
  return hit
 end
end
-- 公共文字输入与状态说明。文本宽度按字体实测，长说明自动换行，调用端只维护数据模型。
function skin.input(key,hint,value)
 I.SetNextItemWidth(c,-1)
 return I.InputTextWithHint(c,'##'..key,hint,value or '')
end
-- 继续使用宿主的整数编辑器以保留 Ctrl 直接键入和键盘编辑。窄列降级到数值，悬停仍可见全称。
function skin.integer(id,value,lo,hi,format,width,tip)
 local avail=I.GetContentRegionAvail(c)
 width=width and math.min(width,avail) or avail
 I.SetNextItemWidth(c,math.max(1,width))
 local narrow=I.CalcTextSize(c,format:format(hi))+22>width
 local changed,v=I.SliderInt(c,'##'..id,value,lo,hi,narrow and '%d' or format)
 if I.IsItemHovered(c) then
  I.SetTooltip(c,format:format(v)..' · '..(tip or '拖动调整，Ctrl 点按可输入'))
  if not I.IsItemActive(c) then I.SetMouseCursor(c,I.MouseCursor_ResizeEW()) end
 end
 return changed,math.max(lo,math.min(hi,v))
end
-- 细条高度随字高调整，低速更新由调用页负责。不可交互的图形不占用按键和焦点。
function skin.progress(ratio)
 local w,h=math.max(1,I.GetContentRegionAvail(c)),math.max(3,math.floor(I.GetTextLineHeight(c)*.3))
 local x,y=I.GetCursorScreenPos(c)
 local dl=I.GetWindowDrawList(c)
 I.DrawList_AddRectFilled(dl,x,y,x+w,y+h,skin.pal.border,h*.5)
 if ratio>0 then I.DrawList_AddRectFilled(dl,x,y,x+math.min(1,ratio)*w,y+h,skin.pal.accent,h*.5) end
 I.Dummy(c,w,h+1)
end
function skin.caption(text,color)
 I.PushStyleColor(c,I.Col_Text(),color or skin.pal.sub)
 I.TextWrapped(c,tostring(text))
 I.PopStyleColor(c)
end
return skin
