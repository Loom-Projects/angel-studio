#if DEBUG
// 6.0 核心回归。由 Tests.cs 在独立 WPF 宿主执行。只读取自建空轨、文本和控制器夹具，
// 归档、演练、数据库与 UI 状态均留在本轮 QA 目录。只有目录导入夹具另建唯一的 Temp 子目录。
using System.IO;
using System.Text.Json;
using System.Windows;
namespace Angel;
public partial class Study {
 async Task TestCore50(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-"))throw new IOException("请在独立沙盒中执行。");
  await WaitUntil(()=>worker30==null,"检查前轮索引任务");delay.Stop();
  var temp=Directory.CreateDirectory(Path.Combine(root,"创作记忆回归")).FullName;
  var file=Path.Combine(temp,"雨幕下的回信.rpp");var prior=Path.Combine(temp,"回信 · 初稿.rpp");
  string Track(string guid,string label)=>"<TRACK {"+guid+"}\nNAME \""+label+"\"\n>\n";
  void Project(string name,string body)=>File.WriteAllText(name,"<REAPER_PROJECT 0.1\n"+body+">\n");
  Project(file,Track("A","钢琴"));Project(prior,Track("D","初稿"));
  TrackFile Fixture(string path){var item=new TrackFile{FileName=path,Status="制作中",Production=new()};item.Refresh();return item;}
  TrackFile work=Fixture(file),a=Fixture(prior);
  work.Anchor45=a.Anchor45=work.ProjectId;work.Production.Step="编曲";
  work.Production.Next="整理第二段的弦乐织体";work.Album40="窗外来信";
  data=new(){Items=[work,a],Clients45=[new(){Name="冬日剧场"}],Albums45=[new(){Name=work.Album40}],Paused30=true,Guided45=true};
  work.ListenNotes.Add(new(){PathName=Path.Combine(temp,"版本.wav"),Text="尾奏需要多留两拍",Time=14});
  string token=work.ListenNotes[0].Token;
  selected=work;ResetRoute45();night=true;data.Motion="静止";Paint();SeedJournal40();
  Save();ok(Write()&&ReadData30(library).Schema30==8,"7.0 写入结构版本 8");
  BeginDb45();db45.Query("DELETE FROM actions");db45.Query("DELETE FROM redo50");
  var f=FrameFor45(data);
  a.Production=null;work.Production.Deliveries.Add(new());
  ok(Differences45(f,FrameFor45(data)).Count==0,"打开空表单、单独追加交付均不产生撤销项目");
  work.Production.Cues.Add(new(){Code="M01",Scene="站台"});work.Production.Sounds.Add(new(){Kind="SFX",Name="开门"});
  data.Clients45[0].Memo="修改上限三次";data.Albums45[0].Artist="林野";
  data.Pipelines45.Add(new(){Type="小样",Steps=["录音","回听"]});work.ListenNotes.Clear();
  Save();ok(Write(),"委托、游戏、流程、专辑和删除批注已保存");
  var patches=Differences45(f,FrameFor45(data));var undone=Revert45(data,patches);
  ok(undone.Items[0].Production.Cues.Count==0&&undone.Items[0].Production.Sounds.Count==0&&undone.Clients45[0].Memo==""&&undone.Albums45[0].Artist==""&&undone.Pipelines45.Count==0,"专业资料可合并撤销");
  ok(undone.Items[0].Production.Deliveries.Count==1,"撤销制作表单保留真实交付记录");
  ok(undone.Items[0].ListenNotes.Single().Token!=token,"找回误删批注时原回执令牌失效");
  var id=db45.Query("SELECT id FROM actions").Single()[0];
  PerformHistory50(id,false);await WaitUntil(()=>worker30==null,"等待撤销后的刷新");
  ok(data.Items[0].ListenNotes.Count==1&&db45.Query("SELECT * FROM redo50").Count==1,"实际落盘的撤销已记录重做栈");
  async Task Capture(string name){await Task.Delay(310);UpdateLayout();Shot("50-"+name);}
  HistoryPage45(false);await Capture("撤销与重做");BeginDb45();
  StepHistory50(true);await WaitUntil(()=>worker30==null,"等待重做后的刷新");
  ok(data.Items[0].ListenNotes.Count==0&&data.Items[0].Production.Cues.Count==1&&db45.Query("SELECT * FROM redo50").Count==0,"重载 SQLite 后仍可重做批注删除和专业表单编辑");
  StepHistory50(false);await WaitUntil(()=>worker30==null,"再次撤销");work=data.Items[0];a=data.Items[1];
  var both=new HashSet<string>{work.ProjectId,a.ProjectId};
  ApplyBatch50(data,both,"影视小样","钢琴、雨景 钢琴",true);Save();Write();
  ok(data.Items.All(x=>x.Tags=="钢琴 雨景"&&x.Pinned&&x.Group=="影视小样")&&db45.Query("SELECT * FROM redo50").Count==0,"批量标签去重且编辑分叉后丢弃重做");
  batch50.UnionWith(both);BatchPage50();await Capture("批量整理");
  ok(SettingsHits50("携带版").Single()==3&&SettingsHits50("迁移").Single()==1,"设置查找支持携带版和迁移别名");
  var tick=DateTime.Now.AddMinutes(-4);
  var watching=new Live50{Item=work,Session=new(){Began=tick,Project=work.ProjectId}};
  var initial=ObserveActivity50(file,null,default);
  ok(!ApplySample50(watching,initial,tick),"初始读取不补造保存记录");
  Project(file,Track("A","钢琴 · 弱音")+Track("B","弦乐"));
  var written=ObserveActivity50(file,initial,default);
  ok(ApplySample50(watching,written,tick.AddSeconds(5))&&watching.Session.Edited==1&&watching.Session.Added==1,"读已落盘 RPP 的轨道新增及修改");
  var activity=written with{State="arrange",Page="编曲",Next="核对弦乐"};
  ApplySample50(watching,activity,tick.AddSeconds(22));ApplySample50(watching,activity with{Prints=["交付样本"]},tick.AddMinutes(3));
  ok(watching.Session.Seconds==17&&watching.Session.Exports==1,"排除首帧、挂机与长间隔，只计连续信号");
  data.Sessions50.Add(watching.Session);
  work.Refresh();work.ExportStamp40=work.Modified.AddHours(-2);
  data.Journal40.Add(new(tick.AddDays(-2),"收录",work.ProjectId,work.Title));
  ok(ResumeText50(work).Contains("弦乐")&&ResumeText50(work).Contains("晚于"),"上次进度含真实下一步及过期提醒");
  ok(Moments50(Members45(data,work)).Any(m=>m.Kind=="创作会话")&&Moments50([work]).All(m=>m.Kind!="回听批注"),"版本族时间线无虚构旧批注日期");
  BeginSession50(work);await WaitUntil(()=>live50!=null&&!live50.Busy,"采样基线");
  ok(live50.Last!=null&&live50.Last.Tracks.Count==2,"启动授权会话，保存后可结束");EndSession50();
  Save();Write();ShowTimeline50(work);await Capture("作品时间线");

  // 6.0 正常跳过应用目录。真实查找测试仅在同一用户 Temp 生成独立的、无私有信息的目录。
  var outside=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"Book70-Inbox-"+Guid.NewGuid().ToString("N"))).FullName;
  var music=Path.Combine(outside,"雨景 128bpm Dmin.mid");
  File.WriteAllBytes(music,[77,84,104,100,0,0,0,6,0,0,0,1,0,96,77,84,114,107,0,0,0,4,0,255,47,0]);
  File.WriteAllText(Path.Combine(outside,"窗边的场景.txt"),"深夜的站台");
  File.WriteAllText(Path.Combine(outside,"不收录.tmp"),"跳过");
  var found=FindIdeas50([outside,music],[],default);
  ok(found.Entries.Count==2&&found.Entries.Single(x=>x.File==music).Key=="Dmin","灵感预览按类型、路径排重，识别调性");
  PreviewIdeas50(found);await Capture("灵感收录");
  ok(CollectIdeas50(data,found.Entries)==2&&CollectIdeas50(data,found.Entries)==0,"重复确认不会复制卡片");
  var card=data.Ideas.Single(n=>n.Files.Contains(music));card.Project=file;card.Instrument50="钢琴";card.Mood50="安宁";
  ok(IdeaMatches50(card,"安宁 钢琴 128bpm Dmin 回信")&&SearchEntries45("安宁").Any(h=>h.Type=="灵感"),"按关联作品、情绪、乐器、速度和调性联合查找");
  data.IdeaRoots50.Add(outside);data.SessionAfterOpen50=true;Save();Write();Inspiration50();await Capture("灵感阁");
  var migrated=ReadData30(library);Unbind30(migrated);
  ok(!migrated.SessionAfterOpen50&&migrated.IdeaRoots50.Count==0&&migrated.Sessions50.Count==1&&migrated.Ideas.Count==2,"保留创作历史和灵感，迁移时重置授权");
  var sha=Fingerprint30(file,default);
  string folder=Directory.CreateDirectory(Path.Combine(temp,"隔离归档")).FullName;
  var plan=await PlanCopy(work,Full,default);var copy=await Task.Run(()=>Build(plan,folder,default));
  ok(copy.SourceHash50==sha&&Intact50(copy),"新归档保留重写前源摘要及校验版本");
  data.SavedCopies.Add(copy);var practice=await Practice40(copy,Directory.CreateDirectory(Path.Combine(temp,"演练")).FullName,default);
  ok(practice.Complete,"独立目录恢复演练通过");
  work.LastPractice45=DateTime.Now;work.PracticeDigest50=copy.Digest;
  await RefreshMap45(SafetyPage45);
  ok(Safety45(work).Text.Contains("当前版演练有效")&&Safety45(work).Text.Contains("源摘要一致"),"备份体检核对当前版和演练版本");
  await Capture("备份证据");
  ok(!Separate50([1,2],[2,3])&&!Separate50([], [1])&&Separate50([0],[1]),"物理盘集合仅在完全确认且无交集时计分");
  ok(!CurrentDrill50(work,[copy],DateTime.Now.AddDays(91))&&!CurrentDrill50(work,[],DateTime.Now),"过期和过往副本的演练不计入当前分数");
  File.SetLastWriteTimeUtc(file,DateTime.UtcNow.AddMinutes(-5));work.Refresh();
  ok(!Safety45(work).Text.Contains("当前版演练有效")&&Fingerprint30(file,default)==sha,"源版本变化使旧演练降级，原始字节未变");
  db45.Dispose();db45=null;baseline45=null;
 }
}
#endif
