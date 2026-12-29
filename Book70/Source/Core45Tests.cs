#if DEBUG
// Book70 的独立验收入口，使用新的 StudyQA23-* 沙盒。只创建本地虚构工程、空白 WAV 及桥接槽。
// 不访问真实注册表、工作台或用户 RPP。使用发行版同一读写器，核对 SQLite 与 JSON 的独立性。
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using NAudio.Wave;

namespace Angel;
public partial class Study {
 async Task TestCore45(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-"))throw new IOException("仅允许在隔离目录运行。");
  await WaitUntil(()=>worker30==null,"等待上一轮扫描");
  var room=Directory.CreateDirectory(Path.Combine(root,"工作室测试")).FullName;
  string FolderTest(string name)=>Directory.CreateDirectory(Path.Combine(room,name)).FullName;
  string path=FolderTest("夏日游戏原声"),another=FolderTest("另一份同名工程"),other=FolderTest("Temp");
  string shared=Path.Combine(other,"夜风.wav");
  using(var wave=new WaveFileWriter(shared,new WaveFormat(48000,16,1)))wave.Write(new byte[96000],0,96000);
  TrackFile Project(string name,string folder,string genre){
   var target=Path.Combine(folder,name+".rpp");
   File.WriteAllText(target,"<REAPER_PROJECT 0.1\n TEMPO 172 4 4\n <TRACK\n NAME \"合成器\"\n <FXCHAIN\n  <VST \"VSTi: Vital\" \"test\"\n  >\n >\n <ITEM\n POSITION 0\n LENGTH 1\n <SOURCE WAVE\n FILE \""+shared+"\"\n >\n >\n >\n>\n");
   var t=new TrackFile{FileName=target,Domain40=genre,Status="制作中",Year40=DateTime.Now.Year};t.Refresh();return t;
  }
  var song=Project("玻璃海岸",path,"电子");var same=Project("玻璃海岸",another,"管弦");
  var nightSong=Project("晚风中的列车",path,"电子");
  var original=Fingerprint30(song.FileName,default);var earlier=Fingerprint30(shared,default);
  delay.Stop();modified=false;data=new(){Items=[song,same,nightSong],Theme="night",Motion="静止",Paused30=true};
  selected=song;SeedJournal40();ForgetAnalysis40();night=true;Paint();ShowTarget();UpdateMotion();ResetRoute45();
  var prompt=new Idea{Title="玻璃碎片",Text="把主题放在第二段",Changed=DateTime.Now};
  song.Dossier.Alias="潮汐";song.Dossier.Client="示例委托";song.Dossier.Key="F# minor";data.Ideas.Add(prompt);
  Save();ok(Write(),"新书房可保存兼容 JSON");
  BeginDb45();ok(db45!=null&&db45.Query("PRAGMA integrity_check")[0][0]=="ok","SQLite 完整性检查通过");
  int Count(string table)=>db45.Query(table=="catalog"?"SELECT * FROM catalog":"SELECT id FROM actions").Count;
  ok(Count("catalog")==3&&Count("actions")==0,"初建数据库不会把迁入工程记为修改");
  try{db45.Transaction(()=>{db45.Query("DELETE FROM catalog");throw new IOException("模拟中断");});}catch(IOException){}
  ok(Count("catalog")==3,"SQLite 写入中断后事务回滚");
  song.Group="夏日企划";nightSong.Group="夏日企划";Save();Write();
  var batch=db45.Query("SELECT id,changes FROM actions ORDER BY id DESC")[0];var changes=JsonSerializer.Deserialize<List<Edit45>>(batch[1]);
  song.Note="第二段再留一拍";Save();Write();
  ok(changes.Count==2&&Count("actions")==2,"一批分类与一次备注产生两条独立操作");
  var undo=Revert45(data,changes);
  ok(undo.Items[0].Group==""&&undo.Items[0].Note==song.Note&&undo.Items[2].Group=="","跨字段撤销保留后续备注");
  var conflict=CopyData30(data);conflict.Items[2].Group="后来改过";
  bool stopped=false;try{Revert45(conflict,changes);}catch(IOException){stopped=true;}
  ok(stopped&&conflict.Items[0].Group=="夏日企划","同字段冲突时整批拒绝回写");
  data.Items.Remove(same);data.Hidden.Add(same.FileName);Save();Write();
  var removed=db45.Query("SELECT id,changes FROM actions WHERE removed=1").Single();
  ok(Count("catalog")==2&&File.Exists(same.FileName),"移出工程库不删除原件");
  undo=Revert45(data,JsonSerializer.Deserialize<List<Edit45>>(removed[1]));
  ok(undo.Items.Any(x=>x.ProjectId==same.ProjectId)&&!undo.Hidden.Contains(same.FileName),"回收站恢复元数据与原作品身份");
  async Task Capture(string caption){await Task.Delay(245);UpdateLayout();Shot("45-"+caption);}
  Manage45();await Capture("书房管理");HistoryPage45(false);await Capture("操作历史");HistoryPage45(true);await Capture("回收站");
  ApplyUndo45(removed[0]);await WaitUntil(()=>worker30==null,"等待恢复");await Task.Delay(100);
  ok(data.Items.Count==3&&db45.Query("SELECT undone FROM actions WHERE id=?",removed[0])[0][0]=="1","从回收站实际恢复后禁止重复撤销");
  song=data.Items.Single(t=>t.Dir==path&&t.Title=="玻璃海岸");same=data.Items.First(t=>t.Dir==another);
  var recoveredId=song.ProjectId;
  ok(ReadData30(library).Items.Count==3,"重读索引包含恢复工程");
  db45.Query("INSERT INTO actions (created,label,removed,changes) VALUES(?,?,?,?)",DateTime.UtcNow.AddDays(-31).ToString("O"),"过期","1","[]");
  BeginDb45();ok(Count("actions")==3,"重启保留近 30 天操作并清理过期元数据");
  await RefreshMap45(DiskPage45);await Capture("存储地图");
  ok(mapRows45.Count==3&&Links45().Count==1&&Links45()[0].List.Count==3,"共用素材三份工程只记一份文件");
  ok(Links45()[0].Asset.External&&Links45()[0].Asset.Temporary,"外部及临时目录风险标记");
  mapRows45.Clear();RestoreMap45();ok(mapRows45.Count==3&&Cached45(song).Tempo=="172","重载 SQL 中的插件、速度与媒体清单");
  DependencyPage45();await Capture("素材依赖");SafetyPage45();await Capture("备份体检");
  ok(Safety45(song).Score<50,"缺少备份及归档时风险评分降低");
  ok(SearchEntries45("今年写的、还没完成的、160 BPM 以上的电子工程").Count(x=>x.Type=="工程")==2,"中文自然条件组合筛选");
  ok(SearchEntries45("Vital").Any(t=>t.Type=="插件")&&SearchEntries45("F# minor").Any()&&SearchEntries45("潮汐").Any()&&SearchEntries45("示例委托").Any(),"搜索插件、调性、别名与客户");
  ok(SearchEntries45("玻璃").Count>=3&&SearchEntries45("第二段").Any(t=>t.Type=="灵感")&&SearchEntries45("缺失素材").Any(t=>t.Type=="命令"),"跨工程、灵感和命令检索");
  SearchPage45("玻璃");await Capture("全局搜索");Manage45();TravelTo45(true);ok(section45=="全局搜索","侧键返回搜索");TravelTo45(false);ok(section45=="管理","侧键前进管理");
  // 确保新分库只携带外观，不复制原书房记录、密钥、个人偏好和外部启动关联。
  var id=NewRoom45("学校课题",data);
  var otherBook=ReadData30(Path.Combine(RoomRoot45(id),"Library","projects.json"));
  ok(otherBook.Items.Count==0&&otherBook.Ideas.Count==0&&otherBook.Paused30&&otherBook.Theme==data.Theme,"新分库只继承外观，内容与外部关联独立");
  bool denied=false;try{RoomRoot45(@"..\");}catch(IOException){denied=true;}ok(denied,"分库参数限定为已生成的 GUID");
  Rooms45();await Capture("多书房");
  // 记录音频版本和工作台数据的两个独立时间轴。伪槽固定 97.5 秒，待听批注按 10+2.25 秒发布。
  var local=new ListenNote{PathName=shared,Text="晚风 | 100%",Time=10,Start=2.25,Stamp=PrintStamp(shared)};
  song.ListenNotes.Add(local);ok(!song.ShareReview&&!PublishStudy(song),"没有关联时默认不向工作台发布");
  data.Workspace30=room;linked45=room;
  var prefix=FlowPath(Identity(song.FileName));Directory.CreateDirectory(Path.GetDirectoryName(prefix));
  ok(Path.GetFileName(FlowPath(Identity("e:/项目/ab 100%/甲.rpp")))=="a3965c4a","路径身份与制作端 Lua 一致");
  string Slot(TrackFile t,int serial,string pos,string next,string extra="")=>$"ANGEL22|{Esc(Identity(t.FileName))}|{serial}\nstate|patterns|{pos}|{Esc(next)}\nprint|{Esc(shared)}|2.25|mix\n{extra}end|{serial}\n";
  File.WriteAllText(prefix+".a",Slot(song,7,"97.5","处理过门 | 25%"));
  File.WriteAllText(prefix+".b",Slot(song,8,"17","新槽")[..^6]);
  ok(FlowFor(song).Position==97.5&&Continuity45(song).Contains("已固定")&&Continuity45(song).Contains("25%"),"较新槽被截断时恢复旧槽的固定页签与位置");
  File.WriteAllText(prefix+".b",Slot(same,12,"90","另一份"));
  ok(FlowFor(song).Position==97.5&&FlowFor(same).Next=="","同名不同目录不能跨用快照");
  ok(Exports45(song).Single().Start==2.25&&HomeAudio(song)==shared,"未手选时识别已登记整曲与起点");
  song.Audio="!";ok(HomeAudio(song)==""&&AudioPath(song)=="","显式关闭试听优先于工作台导出");song.Audio="";
  var start=new ProcessStartInfo("dummy"){UseShellExecute=false};start.Environment["ANGEL2_CONTINUE"]=same.FileName;
  ContinueEnv45(start,false,song);ok(!start.Environment.ContainsKey("ANGEL2_CONTINUE"),"普通打开清除父进程遗留的续写参数");
  ContinueEnv45(start,true,song);ok(start.Environment["ANGEL2_CONTINUE"]==song.FileName,"续写仅传递目标完整 RPP 路径");
  song.ShareReview=true;ok(PublishStudy(song),"向独立工作台发布已确认批注");
  var study=ReadFlow(prefix+".study",Identity(song.FileName));
  var published=study.Rows.Single(r=>r[0]=="note");
  ok(published.Length==7&&published[3]=="12.2500"&&published[4]==local.Text&&published[6]=="夜风.wav"&&study.Rows.Any(r=>r[0]=="share"&&r[1]=="1"),"note 七列兼容，工程时间合成与附件路径最小化");
  song.ShareReview=false;PublishStudy(song);ok(File.ReadAllText(prefix+".study").Contains("share|0"),"即时撤回单作品共享");
  var token=local.Token;
  File.WriteAllText(prefix+".b",Slot(song,9,"2.5","",$"done|{local.Id}|{token}|1\n"));
  ok(FlowFor(song).Position==2.5&&local.Done&&!Continuity45(song).Contains("已固定"),"解除固定后读取自动进度及新回执");
  SetStage45(local,"待处理");FlowFor(song);ok(!local.Done&&local.Token!=token,"重开后忽略迟到的旧回执");
  local.Stamp="历史版本";PublishStudy(song);ok(!File.ReadAllText(prefix+".study").Contains("note|"),"失效版本批注不发布给新版本");
  data.Workspace30="";linked45="";song.ListenNotes.Clear();
  var draft=PrepareDraft(new Idea{Title="开题",Text="> 仍是注释"},new Seed("electronic","测试骨架",["鼓组","低音"]),"128","4/4");
  var at=DateTime.Now;var originalName=UniqueDraft45(path,at);WriteDraft(originalName,draft);
  var nextName=UniqueDraft45(path,at);WriteDraft(nextName,draft);
  ok(nextName!=originalName&&(await Scan(nextName,default)).Tracks==2,"最近骨架给出无冲突的暂名和两条可解析轨道");
  var saved=Fingerprint30(originalName,default);stopped=false;try{WriteDraft(originalName,draft);}catch(IOException){stopped=true;}
  ok(stopped&&Fingerprint30(originalName,default)==saved,"禁止覆盖原草稿");
  ok(Fingerprint30(shared,default)==earlier&&Fingerprint30(song.FileName,default)==original&&song.ProjectId==recoveredId,"交接、恢复及素材检查保留原件字节");
  db45.Dispose();db45=null;baseline45=null;
 }
}
#endif
