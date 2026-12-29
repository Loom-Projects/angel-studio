-- Display aliases only. Source labels, order, groups and output data stay in Reaticulate.
local words={}
local function names(kind,symbol,items)
 for en,zh in pairs(items) do words[en]={zh,kind,symbol} end
end
names(2,'hold',{sustain='长音',sustains='长音',long='长音',longs='长音',
 ['sustain x-fade']='长音交叉淡化',['non vibrato']='无颤音色',tenuto='保持音',
 ['senza vibrato']='无颤音色',['sustain non vibrato']='无颤音色长音'})
names(2,'wave',{['accent vibrato']='重音颤音色',['sus.vibrato']='长音颤音色',
 ['sustain vibrato']='长音颤音色',['sustain vib']='长音颤音色',vibrato='颤音色',
 ['lyrical vibrato']='抒情颤音色',flautando='笛音奏法'})
names(2,'slur',{legato='连奏',['true legato']='连奏',portamento='滑奏',slur='连奏',['legato sustain']='连奏长音'})
names(2,'grow',{['dyn.ex.long']='动态长音',['dynamic expr.']='力度表情',crescendo='渐强',swell='渐强渐弱'})
names(2,'fade',{decrescendo='渐弱',diminuendo='渐弱'})
names(3,'short',{short='短音',shorts='短音',staccato='断奏',staccatissimo='极短断奏',['dyn.ex.short']='动态短音',stabs='短促强音'})
names(3,'dot',{spiccato='跳弓',ricochet='抛弓',sautille='弹跳弓'})
names(3,'pluck',{pizzicato='拨弦',['pizzicato loose']='松拨弦',['snap pizzicato']='弹拨',pizz='拨弦',['pizz.']='拨弦'})
names(3,'accent',{accent='重音',marcato='重音奏法',sforzando='突强',['sharp attack']='强起音'})
names(3,'repeat',{['repetition on bow']='贴弦反复',repetition='反复音',['repetition 16th']='十六分反复'})
names(4,'trill',{['trill major']='大二度颤音',['trill minor']='小二度颤音',trill='颤音',triller='颤音',trills='颤音'})
names(4,'trem',{tremolo='震音',trem='震音',['flutter tongue']='花舌',flutter='花舌', ['sul ponticello']='近桥奏法',ponticello='近桥奏法'})
names(4,'fx',{['cluster cloud']='音簇',effects='效果音',fx='效果音',harmonics='泛音',flageolet='泛音',
 ['col legno']='弓杆奏法',['sul tasto']='指板奏法',overblow='超吹',mute='弱音',grace='装饰音'})
names(4,'up',{['run up']='上行跑动',rip='急速上行',glissando='滑奏',doit='上滑音'})
names(4,'down',{['run down']='下行跑动',fall='下滑音'})
names(4,'key',{['hk play last note']='重触末音',['hk trill major']='大二度颤音',['hk trill minor']='小二度颤音',
 ['hk play trill major']='大二度颤音',['hk play trill minor']='小二度颤音',['hk tremolo']='震音',
 ['hk vibrato up']='增强颤音色',['hk vibrato down']='减弱颤音色',['hk play fall']='下滑音',['hk play rip']='急速上行'})
names(2,'hold',{bowed='拉奏',['long muted']='弱音长音',['long cs']='弱音长音',
 ['long octave']='八度长音',['long (octave)']='八度长音',['flautando cs long']='弱音笛音长音',
 ['super tasto long']='极近指板长音',['long overblown']='超吹长音',['tense long']='紧张长音',
 ['sul g']='G 弦奏法',['sul c']='C 弦奏法',['super sul tasto']='极近指板奏法'})
names(2,'grow',{['mini cresc']='短渐强'})
names(2,'slur',{['legato on']='开启连奏',['legato off']='关闭连奏',['con sord (port)']='弱音滑奏'})
names(3,'pluck',{['bartok pizz']='巴托克拨弦',['bartók pizz']='巴托克拨弦'})
names(3,'accent',{sfz='突强',['marcato+spic']='重音跳弓'})
names(3,'short',{['short con sord']='弱音短音',['staccato con sord']='弱音断奏',
 ['staccato muted']='弱音断奏',['very short']='极短音',['short harmonics']='短泛音',
 ['short octave']='八度短音',['short (octave)']='八度短音',['short 0.5']='短音 0.5',['short 1.0']='短音 1.0',
 ['flautando cs short']='弱音笛音短音',['super tasto short']='极近指板短音'})
names(3,'repeat',{multitongued='复吐',['spiccato ostinatum']='固定音型跳弓'})
names(4,'fx',{['sul pont']='近桥奏法',['con sord']='加弱音器',['cs sul pont']='弱音近桥奏法',
 ['senza sordino']='去弱音器',cuivre='金属音色',stopped='阻塞音',overblown='超吹',
 ['col leg tratto']='弓杆拉奏',multiphonics='多音奏法',air='气声',runs='跑动音型',
 ['fx slide']='滑音效果',['fx run']='跑动效果',['fx glissandi']='滑奏效果',fx1='效果音 1',fx2='效果音 2',fx3='效果音 3'})
names(4,'trem',{['trem sul pont']='近桥震音',['trem cs']='弱音震音',['harmonic trems']='泛音震音'})
names(4,'trill',{['finger trills']='指颤音'})
local intervals={M2='大二度',m2='小二度',M3='大三度',m3='小三度',P4='纯四度',P5='纯五度'}
-- Additional display names. Preserve the bank author's abbreviations for variants.
names(2,'hold',{
 ['shaku sustain']='尺八长音',['shaku sustain k&x']='尺八长音 K&X',['shaku sustain x-m']='尺八长音 X-M',
 ['sustain auto x-fade']='自动交叉淡化长音',['sustain key & x-fade']='触键与交叉淡化长音',
 ['dirty 2 long']='粗粝长音 2',['dirty 3 long']='粗粝长音 3',['beast long']='野性长音',
 ['bells up long']='喇叭口朝上长音',['brass/string choir long']='铜管与弦乐合奏长音',
 ['choir long']='合唱长音',['chorus long']='合唱长音',['con sord octave']='弱音八度',
 ['con sordino']='加弱音器',['cs blend']='弱音混合',['dbl stop 5ths long']='五度双音长音',
 ['frozen long']='冰冻长音',['giant epic long']='宏大长音',['gypsy long']='吉卜赛长音',
 ['long (half)']='长音（半组）',['long a & b']='长音 A 与 B',['long alt']='长音变体',
 ['long arranged']='编配长音',['long cs (octave)']='弱音八度长音',['long flautando']='笛音长音',
 ['long harmonics']='泛音长音',['long mariachi']='墨西哥风格长音',['long nasty']='粗犷长音',
 ['long nasty (octave)']='粗犷八度长音',['low 8ves long']='低声部八度长音',
 ['no rosin long']='无松香长音',['orchestrator long']='配器长音',['power long']='强力长音',
 ['silken cs long']='丝滑弱音长音',['slow choir long']='慢起合唱长音',['slow chorus long']='慢起合唱长音',
 ['super choir long']='强力合唱长音',['tenuto muted']='弱音保持音',
 ['woods/string 1 long']='木管弦乐长音 1',['woods/string 2 long']='木管弦乐长音 2',
 ['sul iv']='第四弦奏法',['tuning slide taken out']='拔出调音管',arco='弓奏',
 ['cool strings']='冷调弦乐',['super cool strings']='极冷弦乐',['slow strings']='缓起弦乐',
 ['super slow strings']='极慢弦乐',['super slow choir']='极慢合唱',['slow orchestrator']='缓起配器'})
names(2,'slur',{
 ['legato (fingered)']='指连奏',['legato (fast)']='快速连奏',['legato (flaut port)']='笛音滑奏',
 ['legato (half)']='连奏（半组）',['legato a']='连奏 A',['legato b']='连奏 B',
 ['legato adv']='进阶连奏',['legato con sord']='弱音连奏',['legato detache']='分弓连奏',
 ['legato full strings (8ves)']='全弦乐八度连奏',['legato harmonics']='泛音连奏',
 ['legato high brass (8ves)']='高音铜管八度连奏',['legato high strings (8ves)']='高音弦乐八度连奏',
 ['legato high woods']='高音木管连奏',['legato low brass (8ves)']='低音铜管八度连奏',
 ['legato low strings (8ves)']='低音弦乐八度连奏',['legato low woods']='低音木管连奏',
 ['legato marcato']='重音连奏',['legato marcato+spic']='重音连奏与跳弓',
 ['legato mid brass']='中音铜管连奏',['legato mid strings']='中音弦乐连奏',
 ['legato octave']='八度连奏',['legato std']='标准连奏',['legato tremolo']='震音连奏',
 ['portamento a']='滑奏 A',['portamento b']='滑奏 B'})
names(2,'grow',{['crescendo l']='渐强 L',['pulsing semi cresc']='脉动渐强（半程）',arc='弧形力度',['mid arc']='中段弧形力度'})
names(3,'short',{
 ['beast short']='野性短音',['bells up crotchet']='喇叭口朝上四分音符',['bells up quaver']='喇叭口朝上八分音符',
 ['bells up staccatissimo']='喇叭口朝上极短断奏',['bells up staccato']='喇叭口朝上断奏',
 ['brass/string choir short']='铜管弦乐合奏短音',['choir short']='合唱短音',['chorus short']='合唱短音',
 ['dbl stop 5ths short']='五度双音短音',['dirty 2 short']='粗粝短音 2',['frozen short']='冰冻短音',
 ['giant epic short']='宏大短音',['gypsy short']='吉卜赛短音',['light short']='轻短音',
 ['low 8ves short']='低声部八度短音',['orchestrator shorts']='配器短音',
 ['short a & b']='短音 A 与 B',['short alt']='短音变体',['short arranged']='编配短音',
 ['short cs']='弱音短音',['short cs (longer)']='弱音短音（较长）',['short cs (quiet)']='弱音短音（轻）',
 ['short extra']='附加短音',['short muted']='弱音短音',['short nasty']='粗犷短音',
 ['short overblown']='超吹短音',['short stopped']='阻塞短音',['silken cs short']='丝滑弱音短音',
 ['staccato (octave)']='八度断奏',['staccato dig']='重压断奏',['super choir short']='强力合唱短音',
 ['v short']='极短音',['woods/string 1 short']='木管弦乐短音 1',['woods/string 2 short']='木管弦乐短音 2'})
names(3,'accent',{
 ['dirty attack']='粗粝起音',['wet attack']='湿润起音',punch='冲击音',slap='拍舌',
 ['low brass string stab']='低铜管弦乐突奏',['low wood string stab']='低木管弦乐突奏',
 ['marcato muted']='弱音重音',['marcato(long)']='重音长奏',['marcato(short)']='重音短奏',
 ['marcato+stac']='重音与断奏',bursts='爆发音群',fanfare='号角音型'})
names(3,'pluck',{
 ['1/2 pizz']='半拨弦',['brushed pizz cs']='弱音轻扫拨弦',['mondo plucks']='强力拨奏',
 ['pizz harmonic bass']='低音提琴泛音拨弦',['pizz harmonic cello']='大提琴泛音拨弦',
 ['pizz sp/legno mix']='拨弦与弓杆混合',['pizz sul pont']='近桥拨弦'})
names(3,'dot',{['spic/stac']='跳弓与断奏',['spiccato con sord']='弱音跳弓',['spiccato feathered']='轻盈跳弓'})
names(3,'repeat',{['short ostinatum']='短音固定音型',['brush ostinatum']='轻扫固定音型',
 ['on bow 1/2']='贴弦二分音符',['on bow 1/4']='贴弦四分音符',['on bow whole']='贴弦全音符'})
names(4,'up',{['runup 12']='上行跑动 12',['runup 12 fast']='快速上行 12',['doit long']='长上滑音',['up bow']='上弓'})
names(4,'down',{['rundown 12']='下行跑动 12',['fall 1 value']='下滑音 1 参数',['fall 2 value']='下滑音 2 参数',
 ['disco fall']='迪斯科下滑音',['down bow']='下弓'})
names(4,'key',{['hk doit']='上滑音',['hk play doit long']='长上滑音',['hk play pickup 3']='弱起 3',['hk play tr.pr.major']='大二度短颤音'})
names(4,'trem',{['flutter muted']='弱音花舌',fluttered='颤动奏法',['granular flutter a']='颗粒颤动 A',
 ['granular flutter b']='颗粒颤动 B',['gypsy harm trem']='吉卜赛泛音震音',['measured trem']='定量震音',
 ['travelling trems']='移动震音',['trem 150 cs']='弱音震音 150',['trem con sord']='弱音震音',
 ['trem cs sul pont']='弱音近桥震音'})
names(4,'trill',{['shake fast']='快速摇音',['trill (major)']='大二度颤音',['trill (minor)']='小二度颤音',
 ['trill/run']='颤音与跑动',['triller prall']='短颤音'})
names(4,'fx',{['shaku style']='尺八风格',['shaku phrases']='尺八乐句',sing='边吹边唱',
 ['air and ice']='气息与冰晶',['air ice and tratto']='气息、冰晶与弓杆拉奏',['aleatoric overblown']='偶然超吹',
 ['bow change']='换弓',rebow='重新起弓',brushed='轻扫弓',['brushed con sord']='弱音轻扫弓',
 ['brushed sul pont cs']='弱音近桥轻扫弓',chords='和弦',czardas='查尔达什',
 ['doodle tonguing']='嘟噜吐音',['doodle tonguing mute']='弱音嘟噜吐音',emotive='表情演奏',
 ['fx cluster']='音簇效果',['fx misc']='其他效果',fx4='效果音 4',['gypsy harmonics']='吉卜赛泛音',
 hollow='空洞音色',improv='即兴演奏',['ligeti strings']='利盖蒂式弦乐',
 ['light loose col leg']='轻弓杆奏法',['live mode off']='关闭现场模式',['live mode on']='开启现场模式',
 nutcracker='胡桃夹子',overblowing='超吹',['overblown fff']='超吹 fff',performer='演奏者',
 ['pulsing con sord']='弱音脉动',['pulsing cs sul pont']='弱音近桥脉动',rach='Rach 装饰音',
 ['slight bend']='轻微弯音',stifled='闷音',['sul pont dist']='近桥音色 Dist',['super air']='强气声'})
local function scaleAlias(s)
 local scale,dir,n,rest=s:match('^(%a+) (%a+) (%d) oct(.*)$')
 local mode={maj='大调',min='小调',chrm='半音阶'}
 local direction={asc='上行',desc='下行'}
 if scale and mode[scale] and direction[dir] and (rest=='' or rest==' flurry') then
  return {mode[scale]..direction[dir]..n..'个八度'..(rest=='' and '' or '快奏'),4,dir=='asc' and 'up' or 'down'}
 end
 dir,n=s:match('^chrm (%a+) flurry (%d)$')
 if dir and direction[dir] then return {'半音阶'..direction[dir]..'快奏 '..n,4,dir=='asc' and 'up' or 'down'} end
end

local terms={
 {3,'pluck','pizz','拨弦'},{3,'dot','spicc','跳弓'},{3,'short','stacc','short','短音','断奏'},
 {3,'accent','marcato','sforz','accent','重音'},{4,'trill','trill','颤音'},{4,'trem','trem','震音'},
 {4,'fx','harmonic','effects','sul pont','mute','泛音'},{2,'slur','legato','连奏'},
 {2,'hold','sustain','long','长音'},{2,'wave','vibrato','vib.','揉弦'}}
return function(art,bank)
 local name=art.name or art.shortname or ''
 local original=art.shortname or name
 local en=name:lower():match('^%s*(.-)%s*$')
 local base,num=en:match('^(.-)%s+(%d+)$')
 local hit=words[en] or words[base] or words[original:lower()] or scaleAlias(en)
 local interval=intervals[original:match('^[Tt]rill%s+([mMP]%d)$') or name:match('^[Tt]rill%s+([mMP]%d)$')]
 local zh,kind,icon
 if interval then
  zh,kind,icon=interval..'颤音',4,'trill'
 elseif hit then
  zh,kind,icon=table.unpack(hit)
  if (bank.name or ''):match('^SSS%s') or (bank.name or ''):match('^SCS%s') or (bank.name or ''):lower():find('string',1,true) or (bank.shortname or ''):lower():find('string',1,true) then
   zh=zh:gsub('颤音色','揉弦')
  else zh=zh:gsub('颤音色','颤音') end
  if num and words[base]==hit then zh=zh..' '..num end
 elseif en:match('^hk ') then
  kind,icon=4,'key'
 else
  for _,row in ipairs(terms) do
   for n=3,#row do
    if en:find(row[n],1,true) then kind,icon=row[1],row[2];break end
   end
   if kind then break end
  end
  local tag=tostring(art.color or ''):lower()
  kind=kind or (tag=='short' and 3 or tag=='long' and 2 or 4)
  icon=icon or 'plain'
 end
 if zh and en:match('^hk ') then zh='热键 · '..zh end
 local key=(bank.guid or bank.name or '')..'/'..(art.group or 1)..'/'..art.program
 return {name=original,zh=zh,kind=kind,icon=icon,key=key,
   text=(name..' '..original..' '..(zh or '')..' '..tostring(art.program)):lower()}
end
