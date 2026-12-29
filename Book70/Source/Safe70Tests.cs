#if DEBUG
// Book70 专项。只在一次性调试输出中生成空轨、全零 WAV 和不可执行的程序替身，绝不启动替身。
// 模拟基线、设备与用户资料均由本测试创建。正式签发另用 Packaging/PublishPatch70.ps1 验证两个真实空包。
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NAudio.Wave;
namespace Angel;
public partial class Study {
 async Task TestSafe70(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("需要独立的书房 QA 目录。");
  await WaitUntil(()=>worker30==null&&copyJob==null,"等待资料任务");
  var previous=data;var oldDb=db45;var baseline=baseline45;var oldIndex=lastIndex30;
  var oldLibrary=library;var oldSelected=selected;bool wasDirty=modified,timed=delay.IsEnabled,dim=night;double w=Width,h=Height;
  var source=Path.Combine(root,"数据保护70-"+Guid.NewGuid().ToString("N"));
  string Folder(string label)=>Directory.CreateDirectory(Path.Combine(source,label)).FullName;
  static bool Rejected(Action job){
   try{job();return false;}catch(Exception ex)when(ex is InvalidDataException or IOException or OperationCanceledException or UnauthorizedAccessException){return true;}
  }
  static IEnumerable<Button> Actions(DependencyObject view){
   for(int i=0;i<VisualTreeHelper.GetChildrenCount(view);i++){
    var child=VisualTreeHelper.GetChild(view,i);
    if(child is Button b)yield return b;
    foreach(var nested in Actions(child))yield return nested;
   }
  }
  async Task Click(string name){
   UpdateLayout();var button=Actions(SettingsRoot).First(p=>p.IsVisible&&p.Content as string==name);
   button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await WaitUntil(()=>copyJob==null,"等待 "+name);
   UpdateLayout();
  }
  async Task Capture(string title){
   await Task.Delay(280);UpdateLayout();Shot("70-"+title);
  }
  try{
   delay.Stop();modified=false;db45=null;baseline45=null;lastIndex30=default;selected=null;
   library=Path.Combine(Folder(@"临时书房\Library"),"projects.json");
   string a=Folder("书桌"),b=Folder("移动盘"),vault=Path.Combine(Folder("增量"),Pool60);
   string works=Folder("工程"),assets=Folder("素材");var media=Path.Combine(assets,"雨声.wav");
   using(var wave=new WaveFileWriter(media,new WaveFormat(48000,16,2)))wave.Write(new byte[192000],0,192000);
   var rpp=Path.Combine(works,"夜航.rpp");
   File.WriteAllText(rpp,"<REAPER_PROJECT 0.1\n <TRACK\n  NAME \"夜航\"\n  <ITEM\n   POSITION 0\n   LENGTH 1\n   <SOURCE WAVE\n    FILE \""+media+"\"\n   >\n  >\n >\n>\n",new UTF8Encoding(true));
   var song=new TrackFile{FileName=rpp,Status="制作中"};song.Refresh();
   data=new(){Paused30=true,Motion="静止",Theme="night",Items=[song],VaultPath60=vault};
   Width=1260;Height=850;night=true;Paint();UpdateMotion();
   var before=await Propose60([song],vault,"",false,default);
   // 明确把测试首代提前一周，避免依赖真实的一周等待，同时覆盖增长率分母。
   before=before with{Generation=before.Generation with{UTC=DateTime.UtcNow.AddDays(-7)}};
   CommitVersion60(before,"",1,default);
   var old=AuditStore70(vault,"",false,default);
   ok(old.Pool.Count==1&&old.Weekly==0&&old.Forecast.Contains("至少"),"历史不足一天时不外推容量");
   ok(old.Devices.Contains("同卷"),"按实际路径报告备份与源文件同卷");
   var choices=Enumerable.Range(0,29).Select(n=>new Part60("", "",n.ToString("X64"),1,0)).ToArray();
   var eight=Enumerable.Range(0,8).SelectMany(i=>SelectSample70(choices,old.Latest,DateTime.UtcNow.AddDays(7*i),false)).ToHashSet();
   ok(choices.All(x=>eight.Contains(x.Hash)),"稳定存量按周轮换八次覆盖全部样本");
   File.WriteAllText(rpp,File.ReadAllText(rpp).Replace("夜航","海岸"),new UTF8Encoding(true));
   var now=await Propose60([song],vault,"",false,default);
   CommitVersion60(now,"",1,default);
   var snapshots=new[]{media,rpp}.ToDictionary(f=>f,f=>Fingerprint30(f,default));
   var result=AuditStore70(vault,"",false,default);
   var full=AuditStore70(vault,"",true,default);
   ok(result.Sampled>0&&result.Sampled<=result.Total&&result.Retired==1&&result.Exclusive>0&&result.MoveBytes>result.Exclusive,"抽样区分旧代独占与共享的对象");
   ok(full.Sampled==full.Total&&full.Total==5,"全量回读跨代共用的媒体只读一次");
   ok(result.Weekly>0&&result.Forecast.Contains("周"),"容量预测排除首代大小，按跨代新增对象估算");
   var destination=Folder("演练副本");
   var restored=await DrillLatest70(vault,"",result,destination,default);
   ok(Directory.GetFiles(Path.Combine(restored,"Projects")).Length==1&&Directory.GetFiles(Path.Combine(restored,"Media")).Length==1,"独立演练回读落盘媒体与工程");
   var archive=Folder("外部存储");
   ok(Rejected(()=>MoveRetired70(old,vault,"",archive,default))&&!Directory.EnumerateFileSystemEntries(archive).Any(),"过期预览不能迁出旧代");
   ok(Rejected(()=>MoveRetired70(full,vault,"",vault,default)),"不允许在源仓内形成嵌套仓");
   ok(Rejected(()=>MoveRetired70(full,vault,"",archive,new CancellationToken(true))),"取消迁出不移除源仓");
   using(var stop=new CancellationTokenSource()){
    void Hold(string text){if(text.StartsWith("迁出并复核"))stop.Cancel();}
    ok(Rejected(()=>MoveRetired70(full,vault,"",archive,stop.Token,Hold))&&!Directory.EnumerateFileSystemEntries(archive).Any(),"中途取消迁出时回收已验证暂存物，保留全部原代");
   }
   SafeDesk70();await Click("抽样回读");
   ok(data.LastSample70!=default&&data.CheckedVault60==default,"WPF 抽样不会影响全量回读时间");
   await Capture("备份演练");
   var moved=MoveRetired70(full,vault,"",archive,default);
   var exported=AuditStore70(moved,"",true,default);var kept=AuditStore70(vault,"",true,default);
   ok(exported.Pool.Count==1&&exported.Latest.Id==before.Generation.Id&&kept.Pool.Count==1&&kept.Latest.Id==now.Generation.Id,"迁出后新旧仓均可独立回读");
   var earlier=await DrillLatest70(moved,"",exported,destination,default);
   ok(File.Exists(Path.Combine(earlier,exported.Latest.Files.First(p=>p.Links!=null).Relative))&&snapshots.All(t=>Fingerprint30(t.Key,default)==t.Value),"迁出的旧代仍可恢复，原工程与媒体摘要不变");
   using(var key=Unlock60(vault,"")){
    string damaged=ObjectFile60(vault,key,kept.Latest.Files.Single(p=>p.Links!=null).Hash);
    using var broken=File.OpenWrite(damaged);broken.SetLength(3);
   }
   ok(Rejected(()=>AuditStore70(vault,"",false,default)),"轮换抽查始终覆盖最新便携工程");
   // 用单独合成仓覆盖带口令的迁出路径。仓标识与内容按原字节复制，未在目标生成解密文件。
   string secured=Path.Combine(Folder("私密增量"),Pool60);const string pass="专项口令 6729018";
   var p1=await Propose60([song],secured,pass,false,default);CommitVersion60(p1,pass,1,default);
   var p2=await Propose60([song],secured,pass,false,default);CommitVersion60(p2,pass,1,default);
   var examine=AuditStore70(secured,pass,false,default);
   var legacy=MoveRetired70(examine,secured,pass,archive,default);
   ok(Rejected(()=>AuditStore70(legacy,"",false,default))&&AuditStore70(legacy,pass,true,default).Latest.Id==p1.Generation.Id,
    "旧代独立迁出仍要求原口令，全部共用的对象持续可恢复");
   ok(AuditStore70(secured,pass,true,default).Latest.Id==p2.Generation.Id,"迁出后加密主仓仍完整");
   // 一份分歧、两份单边文件、一份同内容文件，以及不可传播的索引和临时文件。
   var l=Path.Combine(a,"创作进度.txt");var r=Path.Combine(b,"创作进度.txt");
   File.WriteAllText(l,"第一段");File.WriteAllText(r,"第三段");File.SetLastWriteTimeUtc(r,File.GetLastWriteTimeUtc(l));
   var island=Path.Combine(a,"夜航.rpp");File.Copy(rpp,island);
   File.WriteAllText(Path.Combine(b,"录音清单.md"),"录音清单");
   foreach(string dir in new[]{a,b})File.Copy(media,Path.Combine(dir,"雨声.wav"));
   File.WriteAllText(Path.Combine(Folder(@"书桌\Library"),"私人.txt"),"不可传输");
   File.WriteAllText(Path.Combine(a,"临时.tmp"),"不可传输");
   var leftHash=Fingerprint30(l,default);var rightHash=Fingerprint30(r,default);
   var plan=PlanSync70(a,b,default);
   ok(plan.Conflicts==1&&plan.Writes.Count==4&&plan.Matches==1&&plan.Excluded==2,"相同大小和修改时间的不同内容仍判分歧");
   ok(!File.Exists(Path.Combine(b,"夜航.rpp"))&&!Directory.Exists(Path.Combine(a,ReviewFolder70)),"双向同步预览不写盘");
   ok(Rejected(()=>PlanSync70(a,a,default))&&Rejected(()=>PlanSync70(a,Folder(@"书桌\子目录"),default)),"拒绝相同和嵌套目录");
   DrawSync70(a,b,null);await Click("比对两端");await Capture("离线同步");await Click("复核传输清单");
   ok(Sheet.IsVisible&&SheetTitle.Text=="复核离线同步"&&!File.Exists(Path.Combine(b,"夜航.rpp")),"离线同步点击确认前不复制");
   DismissSheet(null,null);
   File.WriteAllText(r,"第二段");
   ok(Rejected(()=>ApplySync70(plan,true,true,true,default))&&!File.Exists(Path.Combine(b,"夜航.rpp")),"预览后改动阻止整批复制");
   File.WriteAllText(r,"第三段");var fresh=PlanSync70(a,b,default);
   ok(Rejected(()=>ApplySync70(fresh,true,true,true,new CancellationToken(true))),"取消时不发布未核验文件");
   ok(ApplySync70(fresh,true,false,false,default)==1&&File.Exists(Path.Combine(b,"夜航.rpp"))&&!File.Exists(Path.Combine(a,"录音清单.md")),"允许按方向传输并暂缓分歧");
   var rest=PlanSync70(a,b,default);
   ok(ApplySync70(rest,true,true,true,default)==3&&!Directory.Exists(Path.Combine(b,"Library"))&&!File.Exists(Path.Combine(b,"临时.tmp")),"双向补齐只传输剩余文件，跳过数据库与缓存");
   ok(Fingerprint30(l,default)==leftHash&&Fingerprint30(r,default)==rightHash&&
    Fingerprint30(Path.Combine(a,ReviewFolder70,rightHash[..16],"创作进度.txt"),default)==rightHash&&
    Fingerprint30(Path.Combine(b,ReviewFolder70,leftHash[..16],"创作进度.txt"),default)==leftHash,"分歧双方原件与交叉副本均保持完整");
   ok(PlanSync70(a,b,default).Writes.Count==0,"同一对目录重复同步不产生重复分歧副本");
   // 假程序文件本质上是 UTF-8 文本，只有独立发布回归会使用真正的可执行文件。
   var portable=Folder("旧版书房");var target=Path.Combine(portable,"彼岸书房.dll");
   var personal=Path.Combine(Folder(@"旧版书房\Library"),"projects.json");
   File.WriteAllText(personal,"{}");
   var payload=Encoding.UTF8.GetBytes("测试组件 7.0");var hash=Digest30(payload);
   string catalog="ANGEL-STUDY-PATCH-1\t6.0\t7.0\n";
   foreach(var name in new[]{"彼岸书房.exe","彼岸书房.dll","书房使用说明.md","coreclr.dll"}){
    string child=Path.Combine(portable,name);File.WriteAllText(child,"测试组件 6.0");
    var prior=Fingerprint30(child,default);bool change=child==target;
    catalog+=name+"\t"+prior+"\t"+(change?hash:prior)+"\t"+(change?payload.Length:new FileInfo(child).Length)+"\n";
   }
   string Package(string title,string manifest,byte[] bytes){
    var file=Path.Combine(source,title+".angelpatch");
    using(var zip=ZipFile.Open(file,ZipArchiveMode.Create)){
     using(var writer=zip.CreateEntry("patch.tsv").Open())writer.Write(Encoding.UTF8.GetBytes(manifest));
     using(var writer=zip.CreateEntry(hash).Open())writer.Write(bytes);
    }
    File.WriteAllText(file+".sha256",Fingerprint30(file,default));return file;
   }
   var patch=Package("版本更新",catalog,payload);
   var stampFile=Path.Combine(portable,".book3-owned.tsv");
   File.WriteAllText(stampFile,"独立测试标记");
   ok(Rejected(()=>PortableSafe70.Inspect(portable,patch,true)),"拒绝在已安装的程序上使用便携更新");
   File.Delete(stampFile);
   var parallel=PortableSafe70.Inspect(portable,patch,false);
   ok(parallel.Changed==1&&parallel.Personal.Count==0,"并存更新只预览有效程序组件");
   var clean=PortableSafe70.Publish(parallel);
   ok(!Directory.Exists(Path.Combine(clean.Current,"Library"))&&File.ReadAllText(target)=="测试组件 6.0"&&
    Fingerprint30(Path.Combine(clean.Current,"彼岸书房.dll"),default)==hash,"并存版独立程序目录，不携带原书房资料");
   var upgrade=PortableSafe70.Inspect(portable,patch,true);
   DrawUpdate70(portable,patch,true,null);await Click("检查更新包");await Capture("便携更新");
   ok(Rejected(()=>PortableSafe70.Publish(upgrade,simulateFault:true))&&File.ReadAllText(target)=="测试组件 6.0"&&File.ReadAllText(personal)=="{}","模拟第二次改名失败，旧程序和资料回到原位置");
   var wrong=Package("坏包",catalog,new byte[payload.Length]);
   ok(Rejected(()=>PortableSafe70.Publish(PortableSafe70.Inspect(portable,wrong,true)))&&File.ReadAllText(target)=="测试组件 6.0","更新载荷不符保持旧版原样");
   var nested=Package("异常清单",catalog.Replace("彼岸书房.dll","Library/彼岸书房.dll"),payload);
   ok(Rejected(()=>PortableSafe70.Inspect(portable,nested,true)),"更新清单不能把旧库当作程序位置");
   File.WriteAllText(personal,"{\"Items\":[]}");
   ok(Rejected(()=>PortableSafe70.Publish(upgrade)),"确认后个人资料变化拒绝更新");
   var published=PortableSafe70.Publish(PortableSafe70.Inspect(portable,patch,true));
   ok(File.ReadAllText(personal)==File.ReadAllText(Path.Combine(published.Previous,"Library","projects.json"))&&
    File.ReadAllText(Path.Combine(published.Previous,"彼岸书房.dll"))=="测试组件 6.0"&&Fingerprint30(target,default)==hash,"原地升级自动保留完整旧版与更新前索引");
   ok(Rejected(()=>PortableSafe70.Inspect(portable,patch,true)),"拒绝向已更新程序重复应用不匹配的差量包");
  }finally{
   delay.Stop();modified=wasDirty;library=oldLibrary;db45=oldDb;baseline45=baseline;lastIndex30=oldIndex;
   checkOwner60=null;checkResult60="";nextCheck60=default;
   data=previous;selected=oldSelected;Width=w;Height=h;night=dim;Paint();UpdateMotion();HomePage(null,null);if(timed)delay.Start();
  }
 }
}
#endif
