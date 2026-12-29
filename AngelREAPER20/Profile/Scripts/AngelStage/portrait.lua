-- Angel's deck. IDs 1..309 belong to the rest of Main.lua. The three
-- 30-frame banks below bound the decoded image cost even after a long session.
local spec={
  {'ready',    '花瓣呼吸'},
  {'playing',  '聆听律动'},
  {'rec',      '噤声探头'},
  {'pause',    '捧杯停驻'},
  {'render',   '菱形汇聚'},
  {'reading',  '读书翻页'},
  {'writing',  '写谱记笔记'},
  {'petal',    '指尖触瓣'},
  {'loop',     '花瓣菱形轨道'},
  {'surprise', '受惊捂耳'},
  {'yawn',     '困倦打哈欠'},
  {'hairpin',  '扶彼岸花发饰'},
}
local idle={1,5,6,7,8,9,10,11,12}
local Portrait={count=#spec,firstSlot=310}
Portrait.__index=Portrait
function Portrait.new(dir,random)
  local self=setmetatable({root=dir..'assets/anim/',choice=0,bag={},rand=random or math.random},Portrait)
  self:resetImages()
  return self
end
function Portrait:resetImages()
  self.slots={}
  self.bank=310
  self.lastId=nil
  self.fadeId=nil
  self.warm=1
end
function Portrait:label(i)
  return i==0 and '自动 · 待机随机' or spec[i][2]
end
function Portrait:select(i)
  if i<0 or i>#spec or i==self.choice then return end
  self.choice=i
  self.mode=nil
end
function Portrait:drawIdle()
  local bag=self.bag
  if #bag==0 then
    for i,v in ipairs(idle) do bag[i]=v end
    for i=#bag,2,-1 do
      local j=self.rand(i)
      bag[i],bag[j]=bag[j],bag[i]
    end
    -- Draw from the end. Avoid repeating the last loop at a shuffle boundary.
    if bag[#bag]==self.lastIdle then
      local j=self.rand(#bag-1)
      bag[j],bag[#bag]=bag[#bag],bag[j]
    end
  end
  self.lastIdle=table.remove(bag)
  return self.lastIdle
end
function Portrait:step(now,play,moving)
  local target=self.choice
  if target==0 then
    target=play&4~=0 and 3 or play&2~=0 and 4 or play&1~=0 and 2 or not moving and 1 or 0
  end
  local mode=target==0 and 'idle' or target
  if mode~=self.mode or self.moving~=moving or now<self.start then
    self.mode,self.moving,self.start=mode,moving,now
    if target==0 then target=self:drawIdle() end
  elseif target==0 then
    target=self.active
    -- Idle loops rotate about every five minutes (300s = 150 two-second cycles).
    if now-self.start>=300 then
      self.start=self.start+math.floor((now-self.start)/300)*300
      target=self:drawIdle()
    end
  end
  if self.active~=target then
    self.fadeId=(moving and play==0 and self.lastPlay==0) and self.lastId or nil
    self.fadeAt=self.start
    self.active=target
    if target~=3 then self.bank=self.bank==310 and 340 or 310 end
  elseif not moving or play~=0 then
    self.fadeId=nil
  end
  self.lastPlay=play
  local index=moving and math.floor((now-self.start)*15+1e-7)%30+1 or 1
  return target,index
end
function Portrait:frame(g,seq,index)
  local id=(seq==3 and 370 or self.bank)+index-1
  if self.slots[id]~=seq then
    if self.slots[id]==-seq then return end
    local path=('%s%s/frame_%04d.png'):format(self.root,spec[seq][1],index)
    if g.loadimg(id,path)<0 then self.slots[id]=-seq return end
    self.slots[id]=seq
  end
  return id
end
local function blit(g,id,x,y,w,h,alpha)
  local iw,ih=g.getimgdim(id)
  if iw<=0 or ih<=0 then return false end
  local scale=math.min(w/iw,h/ih)
  g.x=math.floor(x+(w-iw*scale)/2)
  g.y=math.floor(y+(h-ih*scale)/2)
  g.a=alpha
  g.blit(id,scale,0)
  return true
end
function Portrait:draw(g,now,play,moving,x,y,w,h)
  local seq,index=self:step(now,play,moving)
  local id=self:frame(g,seq,index)
  if not id and index~=1 then id=self:frame(g,seq,1) end
  if not id and seq~=1 then id=self:frame(g,1,1) end
  if not id then return false end
  -- Warm the dedicated REC bank in small increments during idle only.
  if moving and play==0 and self.warm<=30 then
    self:frame(g,3,self.warm)
    self.warm=self.warm+1
  end
  local alpha=1
  if self.fadeId then
    local u=math.min(1,math.max(0,(now-self.fadeAt)/0.32))
    if u>=1 then self.fadeId=nil
    elseif blit(g,self.fadeId,x,y,w,h,1) then alpha=u*u*(3-2*u) end
  end
  local ok=blit(g,id,x,y,w,h,alpha)
  g.a=1
  self.lastId=id
  return ok
end
return Portrait
