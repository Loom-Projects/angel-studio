#if DEBUG
// 每轮检查只写当前调试副本。没有私人 RPP、外部素材、网络访问或系统设置变更。
// QA 下构造两个普通文件夹模拟主盘和镜像，无法替代 USB 断开和硬件故障实测。
using System.IO;
using System.Text.Json;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace Angel;
public partial class Study{
 async Task DataChecks30(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-"))throw new IOException("需要独立 4.5 夹具。");
  delay.Stop();modified=false;
  var test=Path.Combine(root,"数据验证");
  string Make(string sub){var path=Path.Combine(test,sub);Directory.CreateDirectory(path);return path;}
  string originals=Make("收件箱"),destination=Make("新硬盘"),a=Make("主备份"),b=Make("异地备份");
  string track=Path.Combine(originals,"短片 & 风景.rpp"),wav=Path.Combine(originals,"试听.wav"),cover=Path.Combine(originals,"封面.png");
  const string text="<REAPER_PROJECT 0.1\n  TEMPO 123 4 4\n  <TRACK\n    NAME \"测试\"\n  >\n>\n";
  File.WriteAllText(track,text);
  using(var stream=new NAudio.Wave.WaveFileWriter(wav,new NAudio.Wave.WaveFormat(44100,16,1)))stream.Write(new byte[22050],0,22050);
  File.Copy(Path.Combine(art,"anim","writing","frame_0001.png"),cover);
  byte[] Read(string s)=>File.ReadAllBytes(s);
  var cancel=new CancellationToken(true);
  bool Throws(Action f){try{f();return false;}catch(Exception){return true;}}
  var old=Parse30(JsonSerializer.SerializeToUtf8Bytes(new{Items=new[]{new{FileName=track,Note="旧书房备注"}},Theme="day"}));
  ok(old.Items[0].Note=="旧书房备注"&&old.Items[0].Dossier!=null&&old.SmartFolders.Count==0,"2.4 旧版最小索引兼容");
  ok(Throws(()=>Parse30("{}"u8.ToArray()))&&Throws(()=>Parse30("{\"Items\":[],\"Schema30\":99}"u8.ToArray())),"拒绝残缺和未知新版索引");
  ok(Throws(()=>Parse30("{\"Items\":[],\"SmartFolders\":[null]}"u8.ToArray())),"空收藏夹记录在界面加载前进入恢复流程");
  data=old;data.Theme="night";data.Watch30.Add(originals);
  var x=data.Items.Single();x.Cover=cover;x.Audio=wav;x.Dossier.Music="纸鸢";x.ProjectTasks.Add(new(){Name="再听一次"});
  data.Ideas.Add(new(){Title="附件回链",Project=track,Files=[wav,cover]});
  IndexRow30[] Rows()=>data.Items.Select(i=>new IndexRow30(i.FileName,i.Modified,i.CachedSize30,i.Identity30)).ToArray();
  var first=Diff30(Rows(),[originals],[],default);ApplyDiff30(first);
  ok(first.Reads==1&&x.Modified!=default,"首次读取关注目录");
  ok(Diff30(Rows(),[originals],[],default).Reads==0,"二次扫描不重复读取工程内容");
  File.SetLastWriteTimeUtc(track,DateTime.UtcNow.AddMinutes(-30));x.Refresh();
  var stale=Diff30(Rows(),[originals],[],default);
  ok(stale.Reads==1,"在查看档案后也复核等长更新");ApplyDiff30(stale);
  ok(Throws(()=>Diff30(Rows(),[originals],[],cancel)),"可取消目录扫描");
  string renamed=Path.Combine(originals,"海边的信.rpp");
  File.Move(track,renamed);
  var move=Diff30(Rows(),[originals],[],default);ApplyDiff30(move);
  ok(move.Moves.Count==1&&move.Moves[track]==renamed&&data.Items.Count==1&&x.FileName==track,"改名待确认，不重复收录");
  var ambiguity=Path.Combine(originals,"复制品.rpp");File.Copy(renamed,ambiguity);
  ok(Diff30(Rows(),[originals],[],default).Moves.Count==0,"两份同内容文件不猜测改名");
  File.Delete(ambiguity);
  RedirectProject30(data,track,renamed);
  ok(x.FileName==renamed&&data.Ideas[0].Project==renamed&&x.Note=="旧书房备注","改名保留说明和双向关联");
  foreach(var f in Directory.GetFiles(originals))File.Move(f,Path.Combine(destination,Path.GetFileName(f)));
  var plan=PlanMove30(CopyData30(data),originals,destination,default);
  var moved=Path.Combine(destination,Path.GetFileName(renamed));
  ok(plan.Projects==1&&plan.Links==2&&x.FileName==renamed&&plan.Book.Items.Single().FileName==moved,"盘符模拟与离线预览不改源库");
  var taken=CopyData30(data);taken.Items.Add(new TrackFile{FileName=moved});
  ok(PlanMove30(taken,originals,destination,default).Projects==0,"已收录同路径不合并");
  File.WriteAllText(moved,text.Replace("123","456"));
  ok(PlanMove30(CopyData30(data),originals,destination,default).Projects==0,"同名同大小不同内容禁止自动关联");
  File.WriteAllText(moved,text);
  data=plan.Book;x=data.Items.Single();x.Refresh();
  ok(data.Ideas[0].Project==moved&&File.Exists(x.Audio)&&File.Exists(x.Cover)&&data.Ideas[0].Files.All(File.Exists),"关联迁移工程、试听、封面和灵感附件");
  string archive=Path.Combine(test,"私人资料.zip");
  var bundled=BundleWrite30(CopyData30(data),archive,default);
  var preflight=ReadBundle30(archive,false,default);
  ok(bundled.copied==2&&bundled.skipped==0&&preflight.count==2,"迁移包去重与只读预览");
  ok(Throws(()=>ReadBundle30(archive,true,default,"changed")),"导入核验预览与清单一致性");
  var unpack=ReadBundle30(archive,true,default,preflight.digest).book;
  var restored=unpack.Items.Single();
  ok(restored.Audio!=x.Audio&&Read(restored.Audio).SequenceEqual(Read(x.Audio))&&Read(restored.Cover).SequenceEqual(Read(x.Cover))
    &&unpack.Ideas[0].Files.Contains(restored.Audio)&&unpack.Paused30&&restored.ProjectTasks.Count==1,"迁移包完整恢复，自动写盘保持关闭");
  ok(Throws(()=>BundleWrite30(CopyData30(data),archive,default)),"迁移包拒绝同名覆盖");
  var portable=CopyData30(data);portable.Base30=Path.Combine(test,"旧程序");
  portable.Items[0].Audio=Path.Combine(portable.Base30,"片段.wav");File.Copy(x.Audio,Path.Combine(test,"片段.wav"));
  portable.Daily30=true;portable.Program30="old";
  ok(Rebase30(portable,test)&&File.Exists(portable.Items[0].Audio)&&portable.Paused30&&!portable.Daily30&&portable.Program30=="","移动后先修复相对位置并关闭旧目标");
  delay.Stop();modified=false;
  for(int i=0;i<14;i++){x.Note="快照 "+i;Persist30(data);}
  ok(HistoryFiles30().Count()==10&&Best30().Book.Items[0].Note=="快照 12","十次轮换与最新有效快照");
  File.WriteAllText(HistoryFiles30().First(),"{");
  ok(Best30().Book.Items[0].Note=="快照 11","跳过无法解析的最新快照");
  var bytes=Read(library);
  File.WriteAllText(library,"broken json");
  ok(Throws(()=>Persist30(data))&&File.ReadAllText(library)=="broken json","拒绝覆盖进程外变更");
  File.WriteAllBytes(library,bytes);lastIndex30=Stamp30(library);
  data.BackupFolder=a;data.Mirror30=b;data.Daily30=true;data.Milestone30=true;
  var log=new List<string>();await AutoBackup30(log,default);
  ok(data.SavedCopies.Count==2&&data.SavedCopies.All(c=>File.Exists(c.PathName)&&c.Checked!=default),"双位置自动备份并校验");
  await AutoBackup30(log,default);ok(data.SavedCopies.Count==2,"无改动不重复打包");
  File.SetLastWriteTimeUtc(moved,DateTime.UtcNow.AddDays(-10));x.Refresh();
  foreach(var c in data.SavedCopies)c.Created=DateTime.UtcNow.AddDays(-2);
  await AutoBackup30(log,default);
  ok(data.SavedCopies.Count==4,"恢复旧时间戳版本后下次备份仍记录");
  File.AppendAllText(moved,"\n");x.Refresh();x.Status="待交付";
  await AutoBackup30(log,default);
  ok(data.SavedCopies.Count==6&&x.Milestone30=="待交付","同一天进入待交付时额外备份");
  await VerifyArchives30(log,default);
  ok(data.SavedCopies.All(s=>s.Failure==""),"定期核验全部成功");
  data.Keep30=2;var excess=Retention30();
  ok(excess.Count==2&&excess.All(c=>File.Exists(c.PathName)),"保留策略仅先预览");
  await Retire30(excess,default);
  ok(data.SavedCopies.Count==4&&File.Exists(Path.Combine(a,"待清理",Path.GetFileName(excess.First(c=>Path.GetDirectoryName(c.PathName)==a).PathName))),"确认后移到待清理，旧备份可找回");
  File.WriteAllText(data.SavedCopies.First().PathName,"damaged");
  await VerifyArchives30(log,default);
  ok(data.SavedCopies.Count(c=>c.Failure!="")==1,"损坏的备份被单独标出");
  ok(File.ReadAllText(moved)==text+"\n","所有归档操作保留工程内容");
  // 一次构造五千个独立的小型工程，记录真实磁盘时间和界面时间，不把缓存命中伪作全量扫描。
  var stress=Make("容量");
  var clock=Stopwatch.StartNew();
  await Task.Run(()=>{for(int i=0;i<5000;i++)File.WriteAllText(Path.Combine(stress,$"演示-{i:D4}.rpp"),text.Replace("测试","测试"+i));});
  long fixtures=clock.ElapsedMilliseconds;clock.Restart();
  var batch=await Task.Run(()=>Diff30([],[stress],[],default));long cold=clock.ElapsedMilliseconds;
  clock.Restart();
  var unchanged=await Task.Run(()=>Diff30(batch.Rows.ToArray(),[stress],[],default));long repeat=clock.ElapsedMilliseconds;
  ok(batch.Reads==5000&&unchanged.Reads==0,"5000 个实际文件增量扫描");
  delay.Stop();modified=false;data=new(){Motion="静止"};clock.Restart();
  MergeNew30(batch.Rows.Select(q=>new TrackFile{FileName=q.File,Modified=q.Date,Identity30=q.Hash,CachedSize30=q.Length}),true);
  ResetView();UpdateLayout();var display=clock.ElapsedMilliseconds;
  clock.Restart();Query.Text="演示-4012";UpdateLayout();
  ok(Shelf.Items.Count==1&&selected.Title=="演示-4012","5000 项即时检索");
  long search=clock.ElapsedMilliseconds;Query.Clear();SwitchView(null,null);UpdateLayout();
  ok(Shelf.Items.Count==48&&CardPages30.Visibility==Visibility.Visible,"大库封面按页创建");
  // 搜索清空会沿用选中的工程，切换视图应落到它所在的页。检查相对移动与首尾边界。
  int startPage=cardPage30;
  ok(Shelf.Items.Cast<TrackFile>().Any(v=>v.Title=="演示-4012"),"保留搜索命中的封面所在页");
  if(startPage+1<cardPages30){NextCards30(null,null);ok(cardPage30==startPage+1,"前进一页");PrevCards30(null,null);}
  ok(cardPage30==startPage&&Shelf.Items.Count==48,"封面返回原页");
  cardPage30=cardPages30-1;RefreshList();NextCards30(null,null);
  ok(cardPage30==104&&Shelf.Items.Count==8,"最后一页只显示剩余八项");
  cardPage30=0;RefreshList();PrevCards30(null,null);
  ok(cardPage30==0&&Shelf.Items.Count==48,"第一页不可越界");
  clock.Restart();ok(Write(),"持久化大库");var save=clock.ElapsedMilliseconds;
  ok(ReadData30(library).Items.Count==5000,"重读五千项");
  File.WriteAllText(Path.Combine(root,"performance30.log"),$"5000 RPP\nfixture ms = {fixtures}\ninitial index ms = {cold}\nunchanged ms = {repeat}\nlist layout ms = {display}\nsearch layout ms = {search}\nsave ms = {save}\n");
  // 结束时不运行任何外部程序。fixture 与索引全部限制在单独 QA 目录。
 }
}
#endif
