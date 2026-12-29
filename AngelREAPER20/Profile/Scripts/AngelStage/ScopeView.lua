-- 安格尔分析页，供经典掌机和 2.0 的 Main.lua 共享。纯绘制，不打开音频设备或修改工程。
-- 每次只读取已采集的双声道快照。字体缩放、裁切、日夜配色均调用本版宿主的 text / box / tone。
local min,max,abs,log=math.min,math.max,math.abs,math.log
local function db(x) return x>1e-8 and ('%.1f dBFS'):format(20*log(x,10)) or '−∞ dBFS' end
return function(data,mode,source,w,top,bottom,box,text,tone,dark)
  local g=gfx
  -- 夜间用更亮的主题色描细线，避免瞬态在梅色底上难以分辨。
  local red=dark and 'accent_l' or 'accent'
  local header=min(38,max(24,(bottom-top)*.14))
  local title=({wave='示波器',fft='频谱',vec='立体声'})[mode]
  local src=source=='out' and '输出 1/2' or '轨道 · FX 前'
  box(14,top,w-28,bottom-top,'panel')
  box(14,top,w-28,header,'panel2')
  box(14,top,3,header,'accent')
  text(26,top,118,header,'ANGEL   '..title,'ink',14)
  if w>=490 then text(150,top,120,header,src,'sub',13) end
  if not data or not data.L or #data.L<2 then
    local msg=source=='out' and (reaper.Angel_ReadOutput and '等待主输出信号' or '请在重启后检查音频输出扩展') or '选择轨道并播放以查看效果前信号'
    text(18,top+header,w-36,bottom-top-header,msg,'sub',15,1)
    return
  end
  local L,R=data.L,data.R
  local x0,x1,y0,y1=62,w-34,top+header+12,bottom-29
  local width,height=x1-x0,y1-y0
  if height<34 or width<120 then return end
  local function line(x,y,xx,yy) g.line(x,y,xx,yy,1) end
  local function readout(s)
    local start=w>=490 and 275 or 145
    text(start,top,w-start-22,header,s,'sub',13,2)
  end
  if mode=='wave' then
    for i=0,10 do box(x0+width*i/10,y0,1,height,'border') end
    local peak=0
    for ch=1,2 do
      local values=ch==1 and L or R
      local color=ch==1 and red or 'gold'
      local mid=y0+(ch-.5)*height/2
      box(x0,mid,width,1,'border2')
      text(20,mid-12,36,24,ch==1 and 'L' or 'R',color,14,1)
      tone(color)
      -- 不隔点抽样。极短瞬态即使只在右声道或某个偶数采样出现，也参与读数和绘图。
      local px,py
      for i,v in ipairs(values) do
        local x=x0+(i-1)*width/(#values-1)
        local y=mid-min(1,max(-1,v))*(height/4-3)
        peak=max(peak,abs(v))
        if px then line(px,py,x,y) end
        px,py=x,y
      end
    end
    readout(('峰值  %s    ·    %g kHz'):format(db(peak),data.sr/1000))
    for i=0,4 do
      local ms=1000*(#L-1)*i/4/data.sr
      if width>=400 or i%2==0 then
        text(x0+width*i/4-(i==4 and 74 or 32),y1+2,74,24,('%.1f ms'):format(ms),'sub',12,i==4 and 2 or 1)
      end
    end
  elseif mode=='fft' then
    -- 频谱按通道独立计算。先混成单声道会让反相素材的两个频谱相互抵消。
    local high=min(data.sr/2,20000)
    local function xpos(f) return x0+width*log(f/20)/log(high/20) end
    for _,hz in ipairs{20,50,100,200,500,1000,2000,5000,10000,20000} do
      if hz<=high then
        local x=xpos(hz)
        box(x,y0,1,height,'border')
        if width>=640 or hz==20 or hz==100 or hz==500 or hz==2000 or hz==10000 then
          text(x-24,y1+2,48,24,hz>=1000 and (hz//1000)..'k' or hz,'sub',12,1)
        end
      end
    end
    for i=0,4 do
      local y=y0+height*i/4
      box(x0,y,width,1,'border')
      if height>96 or i%2==0 then text(14,y-10,40,20,-20*i,'sub',12,2) end
    end
    local peak,freq=0,0
    for ch=2,1,-1 do
      tone(ch==1 and red or 'gold')
      local px,py
      for i,v in ipairs(data.mags[ch]) do
        local f=(i-1)*data.sr/#L
        if f>=20 and f<=high then
          if v>peak then peak,freq=v,f end
          local x,y=xpos(f),y0+height*min(1,max(0,-log(max(1e-8,v),10)/4))
          if px then line(px,py,x,y) end
          px,py=x,y
        end
      end
    end
    -- 图例独立于频率读数。紧凑窗口优先保留主峰，避免标签挤压数值。
    if w>=552 then
      for i,ink in ipairs{red,'gold'} do
        local x=276+(i-1)*42
        box(x,top+header/2,14,2,ink)
        text(x+19,top,20,header,i==1 and 'L' or 'R',ink,13)
      end
    end
    readout(peak>1e-8 and ('主峰 %.0f Hz'):format(freq) or '等待信号')
  else
    local cx,cy,rad=(x0+x1)/2,(y0+y1)/2,min(width*.38,height*.46)
    tone('border2')
    for _,d in ipairs{-1,1} do
      line(cx+d*rad,cy,cx,cy-rad) line(cx+d*rad,cy,cx,cy+rad)
    end
    line(cx-rad,cy,cx+rad,cy) line(cx,cy-rad,cx,cy+rad)
    text(cx-rad-25,cy-12,24,24,'L',red,13,1)
    text(cx+rad+1,cy-12,24,24,'R','gold',13,1)
    -- 与扩展窗口一致，中心竖线代表同相；横向越宽说明侧向信号越强。
    tone(red)
    for i,left in ipairs(L) do
      local side,mid=(R[i]-left)/2,(R[i]+left)/2
      local k=rad/max(1,abs(side)+abs(mid))
      g.circle(cx+side*k,cy-mid*k,.85,1,1)
    end
    local corr=data.corr
    readout('相关度  '..(corr and ('%+.2f'):format(corr) or '—'))
    box(x0,y1+10,width,4,'border')
    if corr then box(cx+min(0,corr)*width/2,y1+10,abs(corr)*width/2,4,corr<0 and 'accent' or 'gold') end
    box(cx,y1+6,1,12,'sub')
  end
end
