-- 安格尔 2.0 · 掌机任务页样式。颜色来自同一份主题，不保留旧版蓝黑覆盖层或固定分辨率图标。
-- 依赖实际 gfx 客户区及用户“阅读字号”设置，外部显示器切换后无需重建画布。
local r=reaper
local colors=dofile(r.GetResourcePath()..'/Scripts/AngelStage/assets/theme_tokens.lua')
local D={face='Microsoft YaHei UI'}
local function rgb(hex)
  local n=tonumber(hex:sub(2),16)
  return {((n>>16)&255)/255,((n>>8)&255)/255,(n&255)/255}
end
for key,t in pairs(colors) do
  if key=='day' or key=='night' then
    D[key]={bg=rgb(t.bg),sheet=rgb(t.panel),ink=rgb(t.ink),muted=rgb(t.sub),
     accent=rgb(t.coral),gold=rgb(t.gold),line=rgb(t.border),hover=rgb(t.hover)}
  end
end
function D.scale(g)
  local reading=math.min(19,math.max(13,tonumber(r.GetExtState('AngelWorkspace2','reading')) or 15))
  local scale=math.min(2,math.max(1,tonumber(g.ext_retina) or 1))*reading/15
  -- 窄停靠栏先启用多行布局，再按照高度压缩留白。上限不随超宽屏继续放大。
  return math.max(.82,math.min(scale,g.w/332,g.h/206))
end
function D.font(size,h,scale)
  return math.max(11,math.floor(math.min(h*.88,size*scale)+.5))
end
return D
