#if DEBUG
// 在独立 Book70/QA/StudyQA23-* 里运行。真实 WPF 命令仅访问本轮生成的空轨、全零 WAV 与临时书房。
// 测试卷标识为内存夹具，不模拟真实拔插，不调用生产工作台、系统弹出或真实工程。
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NAudio.Wave;
namespace Angel;
public partial class Study {
 async Task TestVault60(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("救援回归仅限隔离 QA。");
  await WaitUntil(()=>worker30==null&&copyJob==null,"等待后台任务");
  var previous=data;var previousMap=mapRows45;var prevDisk=disks50;var oldDb=db45;var baseline=baseline45;
  var usingFile=library;bool saved=modified,timed=delay.IsEnabled,dim=night;double w=Width,h=Height;
  var previousLast=lastIndex30;var prior=selected;var dbStatus=databaseNote45;
  string current=portabilityItem60;string source=Path.Combine(root,"保护夹具",Guid.NewGuid().ToString("N"));
  string Folder(string label)=>Directory.CreateDirectory(Path.Combine(source,label)).FullName;
  string projects=Folder("工程");string target=Folder("独立磁盘");
  string media=Folder("共享声音");string wrapper=Folder("恢复体验");string store=Path.Combine(target,Pool60);
  const string pass="书房专用验收 91358！";
  async Task<bool> Rejected(Func<Task> check){
   try{await check();return false;}
   catch(Exception error)when(error is IOException or InvalidDataException or OperationCanceledException or UnauthorizedAccessException){return true;}
  }
  bool RejectedSync(Action check){try{check();return false;}catch(Exception e)when(e is IOException or InvalidDataException or OperationCanceledException){return true;}}
  static IEnumerable<Button> Actions(DependencyObject view){
   for(int i=0;i<VisualTreeHelper.GetChildrenCount(view);i++){
    var item=VisualTreeHelper.GetChild(view,i);if(item is Button b)yield return b;
    foreach(var child in Actions(item))yield return child;
   }
  }
  async Task Click(string text,bool dialog=false){
   UpdateLayout();var button=Actions(SettingsRoot).First(b=>b.IsVisible&&b.Content as string==text);
   button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   await WaitUntil(()=>copyJob==null,"等待 "+text);
   if(Sheet.IsVisible!=dialog)throw new InvalidDataException(text+"   "+SheetTitle.Text+"   "+SheetSummary.Text);
  }
  async Task Capture(string label){await Task.Delay(340);UpdateLayout();Shot("60-"+label);}
  TrackFile Dummy(string label,string wav){
   var path=Path.Combine(projects,label+".rpp");
   string rpp="<REAPER_PROJECT 0.1\n <TRACK\n  NAME \"夜雨\"\n  <FXCHAIN\n   <VST \"VST: Room Mock v3.1\" mock.dll 0\n   >\n  >\n"+
    "  <ITEM\n   POSITION 0\n   LENGTH 1\n   <SOURCE WAVE\n    FILE \""+wav+"\"\n   >\n  >\n"+
    "  <ITEM\n   POSITION 2\n   LENGTH 1\n   <SOURCE MIDI\n   >\n  >\n >\n>\n";
   File.WriteAllText(path,rpp,new UTF8Encoding(true));var track=new TrackFile{FileName=path,Status="制作中"};track.Refresh();return track;
  }
  try{
   delay.Stop();modified=false;lastIndex30=default;mapRows45=new();disks50=new(Paths30);
   db45=null;baseline45=null;
   var dir=Folder("测试书房");var lib=Folder(@"测试书房\Library");library=Path.Combine(lib,"projects.json");
   var wave=Path.Combine(media,"雨打窗台.wav");
   using(var output=new WaveFileWriter(wave,new WaveFormat(48000,16,2)))output.Write(new byte[800000],0,800000);
   var first=Dummy("茶室",wave);var second=Dummy("长廊",wave);
   selected=first;first.Note="晚上听最后一段";first.ShareReview=true;
   data=new ShelfData{Items=[first,second],VaultPath60=store,Paused30=true,Motion="静止",Theme="night",SessionAfterOpen50=true,Program30="qa.exe"};
   data.Ideas.Add(new(){Title="清晨",Text="素材仅在本机"});
   Width=1260;Height=835;night=true;Paint();UpdateMotion();portabilityItem60=first.ProjectId;
   var script=await ReadPortability60(first,default);
   ok(script.External==1&&script.Inline==1&&script.Detail.Contains("Room Mock")&&script.Missing==0,"迁移检查读取外部引用、MIDI 及插件标记");
   var fake=Dummy("缺失示例",Path.Combine(media,"未录制.wav"));
   ok((await ReadPortability60(fake,default)).Issues==1,"缺失媒体进入迁移提示");
   var savedDisk=new ShelfDrive60(@"Q:\",new string('A',64),"录音盘","♪");
   var same=new Disk40(@"Q:\",savedDisk.Key,"测试卷");var changed=same with{Root=@"R:\"};
   ok(StatusDrive60(savedDisk,[] )=="离线"&&StatusDrive60(savedDisk,[same])=="已连接","卷在线与离线状态");
   ok(StatusDrive60(savedDisk,[changed]).Contains("新位置")&&StatusDrive60(savedDisk,[changed,same]).Contains("多个"),"换盘提示与重复卷标识降级");
   ok(StatusDrive60(savedDisk,[same with{Key="X"}]).Contains("占用"),"盘符复用不会误认同一卷");
   var snapshots=new[]{first.FileName,second.FileName,wave}.ToDictionary(x=>x,x=>Fingerprint30(x,default));
   var proposal=await Propose60([first,second],store,pass,false,default);
   ok(!Directory.Exists(store)&&proposal.Route.Unique.Count==1&&proposal.Generation.Files.Count==5,"预览无写入，两个工程共用一份媒体");
   await Task.Run(()=>CommitVersion60(proposal,pass,1,default));
   ok(Directory.Exists(store)&&File.Exists(Path.Combine(store,StoreMark60)),"确认后创建加密增量仓");
   ok(await Rejected(()=>Task.Run(()=>CheckPool60(store,"不匹配的测试口令",default))),"错误口令不允许访问增量仓");
   using(var key=Unlock60(store,pass)){
    ok(Generations60(store,key,default).Count==1,"首代清单可重读");
    var file=ObjectFile60(store,key,proposal.Generation.Files[0].Hash);
    ok(!Path.GetFileName(file).StartsWith(proposal.Generation.Files[0].Hash)&&!File.ReadAllBytes(file).AsSpan().SequenceEqual(File.ReadAllBytes(wave)),"加密仓不直接使用摘要命名或保存原字节");
   }
   var next=await Propose60([first,second],store,pass,false,default);
   ok(next.Bytes<proposal.Bytes&&next.Reused>0&&next.Diff.Contains("新增 0"),"第二代只需写入清单，空间估计扣除复用对象");
   string changedWave=Path.Combine(media,"另一处.wav");File.Copy(wave,changedWave);var other=Dummy("风铃",changedWave);
   var stale=await Propose60([other],store,pass,false,default);File.AppendAllText(changedWave,"新内容");
   ok(RejectedSync(()=>CommitVersion60(stale,pass,1,default)),"预览后媒体发生变化阻止提交");
   ok(RejectedSync(()=>CommitVersion60(next,pass,1,new CancellationToken(true))),"取消不会生成多余的代次");
   await Task.Run(()=>CommitVersion60(next,pass,1,default));
   using(var key=Unlock60(store,pass)){
    var generations=Generations60(store,key,default);
    ok(generations.Count==2&&generations.Count(p=>p.Retired)==1,"保留策略把较早清单移入可恢复旧代区");
   }
   var restored=await RestoreGeneration60(store,pass,proposal.Generation,wrapper,default);
   ok(Directory.GetFiles(Path.Combine(restored,"Media")).Length==1&&Directory.GetFiles(Path.Combine(restored,"Projects")).Length==2,"旧代演练生成两个工程和一个去重媒体");
   ok(proposal.Generation.Files.Where(x=>x.Relative.StartsWith("Originals")).All(x=>Fingerprint30(Path.Combine(restored,x.Relative),default)==snapshots[x.Source]),"原始 RPP 逐字节保留");
   ok((await Scan(Directory.GetFiles(Path.Combine(restored,"Projects"))[0],default)).Files.All(p=>Under30(restored,p)),"便携 RPP 的全部媒体引用指向新副本");
   var forged=next.Generation with{Files=[next.Generation.Files[0] with{Relative=@"Media\..\outside.wav"}]};
   ok(RejectedSync(()=>CheckGeneration60(forged)),"拒绝越界的增量清单");
   var plain=Path.Combine(Folder("明文备份"),Pool60);
   var sample=await Propose60([first],plain,"",false,default);CommitVersion60(sample,"",5,default);
   ok(CheckPool60(plain,"",default).Contains("已核验"),"明文仓支持直接验证");
   ok(CheckPool60(plain,"",default,null,sample.Generation.Id,DateTime.Now.AddDays(-29)).Contains("已演练")&&
    CheckPool60(plain,"",default,null,sample.Generation.Id,DateTime.Now.AddDays(-31)).Contains("建议"),"恢复演练按时间与代次共同复核");
   data.VaultPath60=plain;data.Volumes60.Add(savedDisk);
   demoVolumes60=[new(@"D:\",new string('B',64),"素材盘"),new(@"F:\",new string('C',64),"归档盘")];
   Portability60();await Click("检查此工程");await Capture("工程迁移检查");
   Rescue60();await Click("查看代次");await Capture("增量与整库救援");
   await Click("预览增量",true);ok(SheetTitle.Text.Contains("确认增量"),"正式增量按钮只打开预览");await Capture("增量差异");
   DismissSheet(null,null);
   ok(Directory.GetFiles(Path.Combine(plain,"存档")).Length==1,"取消预览不改变已有代次");
   await Click("预览增量",true);ConfirmSheet(null,null);await WaitUntil(()=>copyJob==null,"等待第二代");
   ok(!Sheet.IsVisible&&Directory.GetFiles(Path.Combine(plain,"存档")).Length==2,"通过 WPF 确认完成第二代及回读");
   using(var k=Unlock60(plain,"")){
    var part=ObjectFile60(plain,k,sample.Generation.Files[0].Hash);
    using var fs=File.OpenWrite(part);fs.SetLength(9);
   }
   ok(RejectedSync(()=>CheckPool60(plain,"",default)),"备份被截断触发完整性告警");
   var voice=Folder(@"测试书房\Library\Voice");var memo=Path.Combine(voice,"手记.wav");File.Copy(wave,memo);
   first.Audio=memo;data.Ideas[0].Files.Add(memo);data.Theme="day";
   data.Base30=dir+Path.DirectorySeparatorChar;
   File.WriteAllBytes(library,JsonSerializer.SerializeToUtf8Bytes(data,Compact30));
   using var database=new Database45(Path.Combine(lib,"index45.sqlite"));
   foreach(var t in data.Items)database.Query("INSERT INTO catalog VALUES(?,?,?)",t.ProjectId,t.Title,t.Title);
   string patches=JsonSerializer.Serialize(new[]{new Edit45(first.ProjectId,"Audio",JsonSerializer.Serialize(memo),"null")});
   database.Query("INSERT INTO actions VALUES(?,?,?,?,?,?)","1",DateTime.UtcNow.ToString("O"),"恢复批注","0",patches,"1");
   database.Query("INSERT INTO redo50 VALUES(?,?,?)","1","1",patches);
   var seed=SnapshotRoom60(lib,database);
   var plan=await PlanRoom60(seed,default);
   ok(plan.List.Actions==1&&plan.List.Files.Any(f=>f.Name.EndsWith("手记.wav")),"一致性事务捕获操作历史及语音附件");
   string rescue=Path.Combine(target,"恢复资料.angelroom");SaveRoom60(plan,rescue,pass,default);
   ok(!Encoding.UTF8.GetString(File.ReadAllBytes(rescue)).Contains("晚上听最后一段"),"加密整库包不明文保存备注");
   ok(RejectedSync(()=>ReadRoomInfo60(rescue,"错误的测试口令")),"整库包口令错误不进入恢复预览");
   var view=ReadRoomInfo60(rescue,pass);
   ok(view.Notes==1&&view.Tracks==2&&view.Size>800000,"整库预览包含资料数量和容量");
   var restoredBook=RestoreRoom60(rescue,pass,view,wrapper,false,default);
   string copied=Path.Combine(restoredBook,"Library");var back=ReadData30(Path.Combine(copied,"projects.json"));
   ok(back.Ideas.Count==1&&back.Items.Count==2&&back.Items[0].Note==first.Note&&back.Theme=="day","恢复后的工程、灵感、个人备注与主题一致");
   ok(back.Paused30&&!back.SessionAfterOpen50&&back.Program30==""&&!back.Items[0].ShareReview,"恢复始终暂停任务并撤回原机授权");
   ok(Under30(copied,back.Items[0].Audio)&&back.Ideas[0].Files.Single()==back.Items[0].Audio&&Fingerprint30(back.Items[0].Audio,default)==snapshots[wave],"恢复附件字节一致且内部引用已重定向");
   using(var restoredDb=new Database45(Path.Combine(copied,"index45.sqlite"))){
    var edits=JsonSerializer.Deserialize<List<Edit45>>(restoredDb.Query("SELECT payload FROM redo50").Single()[0]);
    ok(restoredDb.Query("SELECT id FROM actions").Count==1&&JsonSerializer.Deserialize<string>(edits[0].Before)==back.Items[0].Audio,"重建 SQL 操作与重做，历史附件指向恢复目录");
   }
   var copy=Path.Combine(target,"另一书房.angelroom");SaveRoom60(plan,copy,"",default);
   var room=RestoreRoom60(copy,"",ReadRoomInfo60(copy,""),"",true,default);
   ok(File.Exists(Path.Combine(room,"room.txt"))&&Under30(RoomsPath45,room),"明文包恢复为独立分库，不替换当前书房");
   using(var file=File.Open(copy,FileMode.Append,FileAccess.Write))file.WriteByte(0);
   ok(RejectedSync(()=>RestoreRoom60(copy,"",view,wrapper,false,default)),"拒绝尾部附加数据的整库包");
   ok(!RoomNameOk60(@"Imported\..\outside.wav")&&!RoomNameOk60(@"Voice\CON.wav")&&!RoomNameOk60(@"Voice\启动.exe")&&!RoomNameOk60(@"History\1.json:fork"),"整库恢复检查路径层次、保留名、类型和数据流");
   File.AppendAllText(library,"  ");
   ok(RejectedSync(()=>SaveRoom60(plan,Path.Combine(target,"变化.angelroom"),"",default))&&!File.Exists(Path.Combine(target,"变化.angelroom")),"预览后个人索引变化阻止导出");
   ok(snapshots.All(f=>Fingerprint30(f.Key,default)==f.Value),"本轮合成原件和共享媒体摘要未改变");
  }finally{
   demoVolumes60=null;checkOwner60=null;checkResult60="";nextCheck60=default;
   delay.Stop();library=usingFile;lastIndex30=previousLast;modified=saved;db45=oldDb;baseline45=baseline;databaseNote45=dbStatus;
   data=previous;selected=prior;mapRows45=previousMap;disks50=prevDisk;portabilityItem60=current;
   Width=w;Height=h;night=dim;Paint();UpdateMotion();HomePage(null,null);if(timed)delay.Start();
  }
 }
}
#endif
