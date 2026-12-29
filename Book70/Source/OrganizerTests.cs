#if DEBUG
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
namespace Angel;
public partial class Study {
 static async Task WaitUntil(Func<bool> check,string msg){
  for(int i=0;i<180&&!check();i++)await Task.Delay(50);
  if(!check())throw new Exception("Timeout "+msg);
 }
 async Task OrganizeTests(Action<bool,string> verify){
  var parent=Path.Combine(root,"新整理",Guid.NewGuid().ToString("N")[..7]);
  var input=Directory.CreateDirectory(Path.Combine(parent,"工程集")).FullName;
  var vault=Directory.CreateDirectory(Path.Combine(parent,"备份")).FullName;
  var recovery=Directory.CreateDirectory(Path.Combine(parent,"恢复")).FullName;
  var media=Directory.CreateDirectory(Path.Combine(input,"音频 01")).FullName;
  var ext=Directory.CreateDirectory(Path.Combine(parent,"外部")).FullName;
  var a=Path.Combine(media,"现场 声.wav");var b=Path.Combine(ext,"现场 声.wav");
  File.Copy(Path.Combine(root,"preview.wav"),a);File.Copy(a,b);
  var binary=File.ReadAllBytes(b);binary[^1]^=1;File.WriteAllBytes(b,binary);
  data=new ShelfData{Motion="静止",Theme="night",ReaperTarget="workspace",BackupFolder=vault};
  night=true;Paint();UpdateMotion();ViewMode();
  TrackFile Make(string title,string body=""){
   var path=Path.Combine(input,title+".rpp");
   File.WriteAllText(path,"<REAPER_PROJECT 0.1 \"7.86/win64\" 1798442377 0\n  TEMPO 120 4 4\n  <TRACK\n    NAME \"Piano\"\n"+body+"  >\n>\n");
   return AddFile(path,true);
  }
  string Clip(string name)=>"    <ITEM\n      POSITION 0\n      LENGTH 4\n      <SOURCE WAVE\n        FILE \""+name+"\" 1\n      >\n    >\n";
  var key=Make("云上来信 · 弦乐",Clip(@"音频 01\现场 声.wav")+Clip(b)+Clip(b));
  var initial=File.ReadAllBytes(key.FileName);
  key.Note="弦乐试听";key.Tags="冬季 配器";key.Audio=Path.Combine(root,"preview.mp3");key.Cover=Path.Combine(art,"anim","writing","frame_0001.png");
  // Use copies of attachments beyond the protected Profile folder.
  string cover=Path.Combine(input,"封面.png");File.Copy(key.Cover,cover);key.Cover=cover;
  key.Pinned=true;
  var miss=Make("玻璃岛 · 脚步声",Clip("lost.wav"));
  var pop=Make("向日葵 · 人声合成");pop.Group="三月委托";
  var day=Make("夜行 DNB");var unknown=Make("白昼");var extra=Make("雨季 · 电影配乐");
  var offline=Make("远处的车站");File.Move(offline.FileName,offline.FileName+".hidden");offline.Refresh();
  var remote=Make("镜头 09",Clip(@"\\not-local\clip.wav"));
  var ambiguous=Make("小节");ambiguous.Space="video";
  var auto=Path.Combine(input,key.Title+".rpp-bak");File.Copy(key.FileName,auto);
  var autoDir=Directory.CreateDirectory(Path.Combine(input,"Backups")).FullName;
  File.Copy(pop.FileName,Path.Combine(autoDir,pop.Title+"-2026-12-28_202200.rpp-bak"));
  EnterJobs(key);await WaitUntil(()=>checkJob==null,"read catalog");
  verify(jobs.Count==9&&chosen.Item==key,"organizer focus and scan");
  verify(chosen.Result.Files.Count==2&&chosen.Result.External==1&&chosen.Result.References.Count==3,"deduplicate and resolve relative and external sources");
  verify(chosen.Suggest=="管弦"&&jobs.First(j=>j.Item==day).Suggest=="电子"&&jobs.First(j=>j.Item==miss).Suggest=="游戏音效"&&jobs.First(j=>j.Item==unknown).Suggest==""&&jobs.First(j=>j.Item==ambiguous).Suggest=="视频配乐","rules and manual workspace priority");
  verify(jobs.Count(j=>j.Fault)==3&&jobs.First(j=>j.Item==remote).Result.Remote==1,"missing media, remote and offline distinguished");
  verify(Condition.Text.Contains("2 项媒体")&&FullReport.Visibility==Visibility.Visible,"health details updated after scan");
  Shot("organize");ShowProblems(null,null);Shot("health");DismissSheet(null,null);
  FindJobs.Text="冬季";verify(visibleJobs.Count==1,"tag search");FindJobs.Clear();SelectJobs(null,null);
  verify(PickedJobs().Count==9,"select filtered batch");
  Batch(PickedJobs(),"采用建议");verify(pop.Group=="三月委托"&&key.Group=="管弦"&&unknown.Group=="","suggestions preserve manual group");
  day.Group="新手动分组";UndoBatch(null,null);verify(key.Group==""&&day.Group=="新手动分组","conditional undo");
  Batch([chosen],"标签","配器 副歌");verify(key.Tags=="冬季 配器 副歌","unique tag append");
  segment=2;DrawJobs();verify(visibleJobs.Count==3,"health collection");Jobs.SelectedItem=visibleJobs.First(j=>j.Item==miss);verify(RepairPack.Visibility==Visibility.Visible,"select replacement from missing health row");Shot("issues");ResetJobs(null,null);DrawJobs(key);
  ChangeTheme(null,null);Shot("organize-day");ChangeTheme(null,null);
  Width=940;Height=640;Shot("organize-small");Width=1240;Height=803;
  bool blocked=false;
  try{await PlanCopy(miss,Full,default);}catch(IOException){blocked=true;}
  verify(blocked,"missing source blocks full archive");
  var missingPath=Path.Combine(input,"lost.wav");
  var substitutePlan=await PlanCopy(miss,Full,default,new Dictionary<string,string>{{missingPath,a}});
  var replacement=Build(substitutePlan,vault,default);
  var replacementFile=await Recover(replacement,recovery,default);
  var substituteResult=await Scan(replacementFile.PathName,default);
  verify(substituteResult.Missing==0&&substituteResult.Files.Count==1&&substituteResult.External==0,"replacement archived using a portable path");
  verify((await Scan(miss.FileName,default)).Missing==1&&File.ReadAllText(miss.FileName).Contains("lost.wav"),"substitution leaves original reference untouched");
  var broken=Make("损坏");File.WriteAllText(broken.FileName,"<REAPER_PROJECT 0.1\n <TRACK\n");
  verify(!(await Scan(broken.FileName,default)).Ok,"truncated RPP detected");
  var badPlan=await PlanCopy(miss,Snapshot,default);
  verify(badPlan.Size>0&&badPlan.Media.Count==0,"snapshot still possible when media missing");
  var plan=await PlanCopy(key,Full,default);
  verify(plan.Media.Count==4&&plan.Media.Values.Distinct().Count()==4,"same name media and optional attachments included");
  using var stop=new CancellationTokenSource();
  try{Build(plan,vault,stop.Token,n=>stop.Cancel());}catch(OperationCanceledException){}
  verify(Directory.EnumerateFileSystemEntries(vault).SequenceEqual([replacement.PathName]),"cancelled write cleaned up");
  var snap=Build(await PlanCopy(key,Snapshot,default),vault,default);RememberCopy(snap);
  using(var zip=ZipFile.OpenRead(snap.PathName)){
   using var stream=zip.GetEntry(key.Title+".rpp").Open();using var ms=new MemoryStream();stream.CopyTo(ms);
   verify(ms.ToArray().SequenceEqual(initial),"snapshot exact original");
  }
  PackClick(null,null);await WaitUntil(()=>copyJob==null,"pack preflight");
  verify(SheetText.Text.Contains("现场 声.wav")&&SheetTitle.Text.Contains("媒体归档"),"preflight details");Shot("confirm");
  ConfirmSheet(null,null);await WaitUntil(()=>copyJob==null,"ZIP creation");
  verify(data.SavedCopies.Count==2,"UI archive creation "+SheetText.Text);
  HideSheet();await WaitUntil(()=>nativeCopies.Count==2,"automatic backup discovery");
  var copy=data.SavedCopies.Last();verify(copy.Media==2&&copy.Checked!=default&&copy.Digest.Length==64,"media archive integrity");
  Copies.SelectedItem=copy;Shot("vault");ShowManifest(null,null);Shot("manifest");HideSheet();
  VerifyClick(null,null);await WaitUntil(()=>copyJob==null,"verify package");verify(currentCopy.Status=="已校验","verification action");
  var restored=await Recover(snap,recovery,default);
  var rs=await Scan(restored.PathName,default);verify(rs.Missing==0&&rs.Files.Contains(a)&&File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(restored.PathName),"Original.rpp-bak")).SequenceEqual(initial),"backup restores relative paths and preserves original");
  var native=await Recover(nativeCopies.First(n=>n.Origin==key.FileName),recovery,default);
  verify((await Scan(native.PathName,default)).Missing==0,"native backup recovery");
  File.Move(a,a+".hidden");File.Move(b,b+".hidden");
  var result=await Recover(copy,recovery,default);
  var r2=await Scan(result.PathName,default);
  verify(r2.Ok&&r2.External==0&&r2.Missing==0&&r2.Files.Count==2&&r2.Files.All(File.Exists),"portable media after both originals disconnected");
  verify(r2.Files.Select(f=>File.ReadAllBytes(f)[^1]).Distinct().Count()==2&&File.ReadAllText(result.PathName).Contains(".wav\" 1"),"no collision and FILE suffix preserved");
  verify(result.Details.Tags.Contains("副歌")&&File.Exists(Path.Combine(Path.GetDirectoryName(result.PathName),result.Details.Preview))&&File.Exists(Path.Combine(Path.GetDirectoryName(result.PathName),result.Details.Cover)),"restore metadata and extras");
  var twice=await Recover(copy,recovery,default);verify(twice.PathName!=result.PathName&&File.Exists(result.PathName),"repeat restore uses new folder");
  File.WriteAllText(Path.Combine(root,"portable.txt"),result.PathName);
  var altered=Path.Combine(vault,"damaged.zip");File.Copy(copy.PathName,altered);
  using(var zip=ZipFile.Open(altered,ZipArchiveMode.Update)){
   var f=zip.Entries.First(z=>z.FullName.StartsWith("Media/"));using var stream=f.Open();stream.WriteByte(0);
  }
  bool mismatch=false;try{Validate(altered,null,default);}catch(IOException){mismatch=true;}
  verify(mismatch,"damaged media rejected by per-file validation");
  int before=Directory.GetDirectories(recovery).Length;bool failed=false;
  try{await Recover(new BookCopy{PathName=altered,Title="损坏",Digest=copy.Digest},recovery,default);}catch(IOException){failed=true;}
  verify(failed&&Directory.GetDirectories(recovery).Length==before,"reject tampered archive and clean restore directory");
  verify(File.ReadAllBytes(key.FileName).SequenceEqual(initial)&&File.ReadAllBytes(auto).SequenceEqual(initial),"original RPP and native backup unmodified");
  verify(Write()&&JsonSerializer.Deserialize<ShelfData>(File.ReadAllText(library)).SavedCopies.Count==2,"copy history persisted");
  EnterJobs(key);await WaitUntil(()=>checkJob==null,"reload");verify(chosen.Protected,"backup current");
  File.SetLastWriteTimeUtc(key.FileName,DateTime.UtcNow.AddMinutes(3));await CheckJobs([chosen]);verify(!chosen.Protected,"newer RPP marked for backup");
  var readOnly=Path.Combine(root,"catalog-fixture.json");
  if(File.Exists(readOnly)){
   data=JsonSerializer.Deserialize<ShelfData>(File.ReadAllText(readOnly));
   EnterJobs(null);await WaitUntil(()=>checkJob==null,"read-only catalog");
   var totals=new[]{jobs.Count,jobs.Count(x=>x.Result?.Ok==true),jobs.Count(x=>x.Suggest!=""),jobs.Count(x=>x.Fault),jobs.Count(x=>x.Result?.Missing>0),jobs.Count(x=>x.Result?.External>0),jobs.Sum(x=>x.Result?.Missing??0),jobs.Count(x=>x.Offline)};
   File.WriteAllText(Path.Combine(root,"catalog-stats.txt"),"total readable classified flag missing outside paths offline\n"+string.Join(" ",totals)+"\n"+string.Join("\n",jobs.GroupBy(j=>j.ClassName).Select(g=>g.Key+" "+g.Count())));
   verify(jobs.All(x=>x.Result!=null),"catalog check completed");
  }
 }
}
#endif
