-- Data-only JSON for workspace descriptors. No load() or shell commands.
return function(s)
 local i=1
 local function skip() i=s:find('%S',i) or #s+1;return s:sub(i,i) end
 local escapes={['"']='"',['\\']='\\',['/']='/',n='\n',r='\r',t='\t',f='\f',b='\b'}
 local function str()
  assert(skip()=='"','需要字符串');i=i+1
  local a={}
  while i<=#s do
   local j=s:find('["\\%c]',i);assert(j,'字符串未闭合')
   a[#a+1]=s:sub(i,j-1);local c=s:sub(j,j);i=j+1
   if c=='"' then return table.concat(a) end
   assert(c=='\\','控制字符');c=s:sub(i,i);i=i+1
   if c=='u' then
    local n=assert(tonumber(s:sub(i,i+3),16));i=i+4
    if n>=0xd800 and n<=0xdbff and s:sub(i,i+1)=='\\u' then
     local l=assert(tonumber(s:sub(i+2,i+5),16));assert(l>=0xdc00 and l<=0xdfff)
     n=65536+(n-0xd800)*1024+l-0xdc00;i=i+6
    end
    assert(n<0xd800 or n>0xdfff);a[#a+1]=utf8.char(n)
   else a[#a+1]=assert(escapes[c],'转义错误') end
  end
  error('字符串未闭合')
 end
 local function val(depth)
  assert(depth<20,'嵌套过深')
  local c=skip()
  if c=='"' then return str() end
  if c=='{' or c=='[' then
   local obj=c=='{';local endc=obj and '}' or ']';i=i+1;local a={}
   if skip()~=endc then
    repeat
     local key=#a+1
     if obj then key=str();assert(a[key]==nil,'重复键');assert(skip()==':');i=i+1 end
     a[key]=val(depth+1)
     if skip()==endc then break end
     assert(skip()==',','缺少逗号');i=i+1
    until false
   end
   i=i+1;return a
  end
  local v=s:match('^[%w.%-]+',i);assert(v,'空值');i=i+#v
  if v=='true' then return true elseif v=='false' then return false end
  return assert(tonumber(v),'数值错误')
 end
 local data=val(1);assert(skip()=='','尾部无效');return data
end
