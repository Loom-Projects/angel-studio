#if DEBUG
// 5.0.1 / 5.1 / 5.2 联合验收。仅在 Book70 下本轮新建的 WPF 调试副本执行。
// 不读实库，不发音。使用自建空轨、无音符 MIDI、文字附件和随软件发布的插画，验证附件仅引用。
using System.IO;
using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
namespace Angel;
public partial class Study{
 async Task TestDesk60(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-",StringComparison.OrdinalIgnoreCase))throw new IOException("需要全新 7.0 夹具目录。");
  await WaitUntil(()=>worker30==null&&copyJob==null,"完成前轮任务");delay.Stop();
  db45?.Dispose();db45=null;baseline45=null;ResetRoute45();
  string area=Directory.CreateDirectory(Path.Combine(root,"场记-"+Guid.NewGuid().ToString("N"))).FullName;
  library=Path.Combine(area,"Library","projects.json");lastIndex30=default;
  selected=null;modified=false;Width=1260;Height=816;data=new(){Paused30=true,Guided45=true,Motion="静止",Theme="night"};
  night=true;Paint();UpdateMotion();SetOwner45();
  async Task Capture(string name){await Task.Delay(270);UpdateLayout();Shot("60-"+name);}
  TrackFile Project(string title,int tracks,bool broken=false){
   var dir=Directory.CreateDirectory(Path.Combine(area,title)).FullName;
   var file=Path.Combine(dir,title+".rpp");
   File.WriteAllText(file,"<REAPER_PROJECT 0.1\n"+string.Concat(Enumerable.Repeat(" <TRACK\n  NAME \"木管\"\n >\n",tracks))+
    (broken?" <TRACK\n  <ITEM\n   LENGTH 1\n   <SOURCE WAVE\n    FILE \"遗失.wav\" 0\n   >\n  >\n >\n":"")+">\n");
   var t=new TrackFile{FileName=file};t.Refresh();data.Items.Add(t);return t;
  }
  var main=Project("薄暮灯塔 · 管弦模板",26);var other=Project("教学示范",1,true);
  var test=Project("回声 JSFX",43);var lab=Project("未命名",66);var empty=Project("Default",0);
  var orphan=Project("空轨",2);Project("声音实验",12);
  var original=data.Items.ToDictionary(x=>x.FileName,x=>Fingerprint30(x.FileName,default));
  string folder=Directory.CreateDirectory(Path.Combine(main.Dir,"Artwork")).FullName;
  string picture=Path.Combine(folder,main.Title+" 封面.png");File.Copy(Path.Combine(art,"angel_char.png"),picture);
  string text=Path.Combine(main.Dir,"歌词.txt");File.WriteAllText(text,"场景资料");
  string midi=Path.Combine(main.Dir,main.Title+".mid");File.WriteAllBytes(midi,[77,84,104,100,0,0,0,6,0,0,0,1,0,96,77,84,114,107,0,0,0,4,0,255,47,0]);
  File.WriteAllText(Path.Combine(main.Dir,"不相关.txt"),"不应命中");
  var idea=new Idea{Title="冬夜的灯塔",Text="先听风声，留一段很长的停顿。",Mood50="克制",Changed=DateTime.Now.AddDays(-96),Project=main.FileName};
  data.Ideas.Add(idea);main.SourceIdeaId=idea.Id;selected=main;
  NormalizeVersions30();Save();ok(Write()&&ReadData30(library).Schema30==8,"写入 7.0 结构 8");BeginDb45();
  var result=await Discover50(CopyData30(data),default);
  bool Purpose(TrackFile t,string name)=>result.Rows.Any(r=>r.Track.ProjectId==t.ProjectId&&r.Kind=="用途"&&r.Value==name);
  ok(Purpose(main,"制作模板")&&Purpose(other,"教学资料")&&Purpose(test,"开发与测试"),"身份独立于音乐风格和完成进度");
  ok(Purpose(lab,"制作模板")&&!Purpose(lab,"空白工程")&&Purpose(empty,"空白工程")&&!Purpose(orphan,"空白工程"),"66 条空轨不能当空工程");
  ok(result.Rows.Any(r=>r.Kind=="风险"&&r.Tier=="需要注意"&&!StillValid50(r,default)),"缺件告警只允许去复核");
  ok(result.Rows.Count(r=>FileKinds60.Contains(r.Kind))==3,"只匹配同名前缀与资料子目录，排除不相关附件");
  var artRow=result.Rows.First(r=>r.Kind=="插图");
  var hold=new Hold60(main.ProjectId,artRow.Kind,artRow.Value,DateTime.UtcNow.AddHours(2));
  ok(Held60(artRow,[hold],DateTime.UtcNow)&&!Held60(artRow,[hold],DateTime.UtcNow.AddDays(1)),"暂缓过期自动返回");
  data.HoldList60.Add(hold with{Until=DateTime.MaxValue});var muted=await Discover50(CopyData30(data),default);
  ok(!muted.Rows.Any(r=>r.Value==picture),"永久忽略跨重扫保留");data.HoldList60.Clear();
  Inbox50();await WaitUntil(()=>copyJob==null,"收件箱预览");await Capture("分级收件箱");
  var old=FrameFor45(data);var rows=result.Rows.Where(r=>r.Kind=="用途"||FileKinds60.Contains(r.Kind)).ToArray();
  ok(rows.All(r=>StillValid50(r,default))&&Accept50(data,rows)==rows.Length&&Accept50(data,rows)==0,"新候选复核、一次采用和去重");
  ok(main.Linked60.Count==3&&main.Cover==""&&main.Purpose60=="制作模板","关联插图不指定封面");
  ok(!Revert45(data,Differences45(old,FrameFor45(data))).Items.Any(t=>t.Linked60.Count>0||t.Purpose60!=""),"用途与附件同批撤销");
  File.AppendAllText(text,"新的版本");
  ok(!StillValid50(rows.Single(r=>r.Value==text),default),"采用前识别文稿变化");
  Save();Write();purposeId60=main.ProjectId;Context60();await Capture("工程用途");
  ok(SearchEntries45("制作模板").Any()&&SearchEntries45("歌词.txt").Any(),"全局查找工程用途和资料");
  ok(Rediscover60(data,DateTime.Now).Single()==idea&&!Rediscover60(data,idea.Changed.AddDays(2)).Any(),"灵感回访只显示有依据的旧内容");
  RouteCard60(idea,Notes);var wall=data.Walls60.Single();wall.Name="灯塔  /  冬夜的留白";
  ok(wall.Cards.Single().Source==idea.Id,"从灵感簿拖到墙上保留原始编号");
  var src=wall.Cards[0];src.Band="构思";src.X=32;src.Y=42;
  Wall60();
  var palette=new Token60{Type="配色",Body="#222335 #736882 #B35765 #FFA45A",Title="雾中的火光",X=318,Y=65,Band="构思"};
  var plan=new Token60{Type="便签",Title="场景 02   /   远景",Body="留白两秒，再让弦乐进入。灯塔照向远海。",X=606,Y=45};
  wallDesk60.Add(palette);wallDesk60.Add(plan);wallDesk60.Files([picture,midi],new Point(105,265));
  var end=new Token60{Type="工程",Source=main.ProjectId,Title="灯塔 · 配器底稿",X=625,Y=280};
  wallDesk60.Add(end);
  ok(Wire60(wall,src,palette)&&Wire60(wall,palette,plan)&&Wire60(wall,plan,end)&&Wire60(wall,wall.Cards[3],end)&&!Wire60(wall,src,src),"有向关联拒绝自连接");
  ok(Wire60(wall,end,plan)&&Wire60(wall,end,plan)&&wall.Lines.Count==4,"同方向再次连接可解除");
  Nudge60(wall,src,-10000,0,true);ok(src.X==6&&palette.X-src.X==286,"多卡拖动受边界限制且不挤乱分组");
  Nudge60(wall,src,26,0,true);Save();Write();Wall60();await Capture("灵感墙");
  var copy=ReadData30(library);var w=copy.Walls60.Single();
  ok(w.Cards.Count==6&&w.Lines.Count==4&&w.Cards[0].X==32,"重读卡片、路径、坐标及关联");
  RemoveCard60(w,w.Cards[3]);ok(w.Lines.Count==3&&File.Exists(picture),"移除卡片仅解除关联");
  ok(SearchEntries45("雾中的火光").Any(hit=>hit.Type=="灵感墙"),"全局搜索命中墙上卡片");
  var pack=Path.Combine(area,"灵感资料.zip");
  var send=CopyData30(data);send.CleanOnExit60=true;send.VaultAlert60="旧卷";
  var output=BundleWrite30(send,pack,default);var peek=ReadBundle30(pack,false,default,null);
  var unpack=ReadBundle30(pack,true,default,peek.Item3).Item1;
  ok(!unpack.CleanOnExit60&&unpack.VaultAlert60=="","新库不继承退出清理和旧盘告警");
  ok(output.copied==3&&unpack.Walls60[0].Cards[3].File==unpack.Items[0].Linked60.Single(x=>x.Role=="插图").File&&
   File.Exists(unpack.Walls60[0].Cards[3].File),"灵感墙与工程资料共享一个迁移附件");
  Story60(main);await Capture("创作关系");TravelTo45(true);ok(section45=="灵感墙","历史导航回到灵感墙");
  for(int i=0;i<140;i++)Log60("检查 "+i);
  ok(activity60.Count==100&&activity60.First().text=="检查 40","通知历史有上限");
  activity60.Clear();Log60("工程归集完成    ·    3 份资料已登记");Log60("本地灵感墙已保存");Activity60();await Capture("任务与通知");
  ClearFlow60();ok(activity60.Count==0&&wallDesk60==null,"切库释放旧通知和画布引用");
  ok(original.All(p=>Fingerprint30(p.Key,default)==p.Value),"收件箱、回访和画布从未写回工程");
  // 故意让原图、备份等使用合法的缓存散列名，确保白名单同时约束文件名和目录。
  var cacheHome=Path.Combine(area,"清理范围");var digest=new string('a',64);
  string SeedCache(string sub,string file){
   var slot=Directory.CreateDirectory(Path.Combine(cacheHome,sub));
   var path=Path.Combine(slot.FullName,file);File.WriteAllText(path,"保留");return path;
  }
  var purgeMe=SeedCache("Cache/Jackets",digest+".png");var changedCache=SeedCache("Cache/Peaks",digest+".bin");
  string[] keepFiles=[SeedCache("Covers",digest+".png"),SeedCache("Backup",digest+".bin"),SeedCache("Offline50","原声.wav"),SeedCache("Cache/Jackets","原图.png")];
  var cleanPlan=CacheEntries40(cacheHome);File.AppendAllText(changedCache,"更新");
  ok(cleanPlan.Count==2&&Purge40(cacheHome,cleanPlan)==1&&!File.Exists(purgeMe)&&File.Exists(changedCache)&&keepFiles.All(File.Exists),"缓存清理排除已变更波形、原图、备份和离线试听");
  // 以一万条缓存记录确认 ListBox 只创建可视容器，不生成或读取一万个真实文件。
  delay.Stop();modified=false;data=new(){Motion="静止",Paused30=true};selected=null;
  for(int i=0;i<10000;i++)data.Items.Add(new TrackFile{FileName=Path.Combine(area,"缓存条目-"+i+".rpp")});
  ViewMode();Query.Clear();filter="全部工程";
  var watch=Stopwatch.StartNew();LibraryPage(null,null);RefreshList();UpdateLayout();watch.Stop();
  ok(Shelf.Items.Count==10000&&Shelf.ItemContainerGenerator.ContainerFromIndex(9000)==null&&Shelf.ItemContainerGenerator.ContainerFromIndex(0)!=null,"万条缓存工程只实例化可见行");
  var first=watch.ElapsedMilliseconds;watch.Restart();Query.Text="缓存条目-938";UpdateLayout();watch.Stop();
  ok(Shelf.Items.Count==11,"万条检索与窗口布局");
  File.WriteAllText(Path.Combine(root,"performance60.log"),$"10000 cached rows\nlist and layout {first} ms\nsearch and layout {watch.ElapsedMilliseconds} ms\n");
  delay.Stop();modified=false;db45?.Dispose();db45=null;baseline45=null;
 }
}
#endif
