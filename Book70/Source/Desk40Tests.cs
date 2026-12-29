#if DEBUG
// 只在 Check.ps1 创建的 QA 内构造文本工程、无声 WAV 和测试归档。绝不使用用户索引、真实插件或网络。
// 采用真实 WPF 页面和相同的检查、复制、恢复入口，截取通用图集时不含旧库中的任何私人资料。
using System.IO;
using System.Text.Json;
using System.Windows;
using NAudio.Wave;
namespace Angel;
public partial class Study {
 async Task DeskChecks40(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-"))throw new IOException("不在隔离测试中。");
  await WaitUntil(()=>worker30==null,"等待前一组检查结束");
  var dir=Directory.CreateDirectory(Path.Combine(root,"四季 · 合成交付")).FullName;
  string Child(string name)=>Directory.CreateDirectory(Path.Combine(dir,name)).FullName;
  string material=Child("录音与工程"),outDir=Child("核对副本");
  bool Refused(Action task){try{task();return false;}catch{return true;}}
  async Task Pic(string title){
   await Task.Delay(280);UpdateLayout();Shot("40-"+title);
  }
  const string sound="静音母带.wav";
  string audio=Path.Combine(material,sound);
  using(var wav=new WaveFileWriter(audio,new WaveFormat(48000,24,2)))wav.Write(new byte[288000],0,288000);
  TrackFile Make(string title,string voice,string plugin="",bool useAudio=false){
   var source=useAudio?" <ITEM\n  POSITION 0\n  LENGTH 1\n  <SOURCE WAVE\n    FILE \""+sound+"\"\n  >\n >\n":"";
   var chain=plugin==""?"":" <FXCHAIN\n  <VST \""+plugin+"\" \"test\"\n  >\n >\n";
   var path=Path.Combine(material,title+".rpp");
   File.WriteAllText(path,$"<REAPER_PROJECT 0.1\n TEMPO 112 4 4\n <TRACK\n NAME \"{voice}\"\n{chain}{source} >\n>\n");
   var item=new TrackFile{FileName=path,Status="制作中",Audio=useAudio?audio:""};
   item.Refresh();return item;
  }
  delay.Stop();modified=false;
  var first=Make("潮汐微光 · DNB","鼓组","VSTi: Vital",true);
  var copy=Make("潮汐微光 · DNB v2","鼓组","VSTi: Vital",true);
  var project=Make("沿海列车","合成器","VSTi: Serum");
  var teaching=Make("雨落琴键 · 练习","钢琴");
  var orchestral=Make("小夜曲 · 弦乐","Strings");
  var social=Make("屋顶上的猫","主唱");
  var before=Fingerprint30(first.FileName,default);var wavHash=Fingerprint30(audio,default);
  data=new(){Items=[first,copy,project,teaching,orchestral,social],Theme="night",Motion="静止"};
  selected=first;night=true;Paint();UpdateMotion();SeedJournal40();ForgetAnalysis40();
  first.Dossier.Client="示例委托";first.DueDate=DateTime.Today.AddDays(3);
  var books=data.Items.ToArray();
  catalog40=await Analyze40(books,default);
  ok(catalog40.Count==6&&catalog40[0].Guess.Style=="DNB","多维分类识别名称风格");
  ok(catalog40[2].Guess.Domain=="电子"&&catalog40[2].Guess.Reason.Contains("合成器"),"只读辨识轨道效果器头");
  ok(catalog40[5].Guess.Domain=="流行／术曲"&&catalog40[3].Guess.Kind=="练习与教学","轨道与用途分别推断");
  var dup=Duplicates40(catalog40);
  ok(dup.Count==1&&dup[0].Count==2&&dup[0].All(x=>x.Digest==before),"重复内容按全文件摘要判定");
  Classes40();await Pic("智能分类");ShowDuplicates40(catalog40);await Pic("重复检测");
  SetClass40(first,catalog40[0].Guess);first.Kind40="委托";first.Client40="试验组";first.Group="保留此值";
  var basic=new FolderRule40{Folder=dir,Domain="管弦"};
  var sub=new FolderRule40{Folder=material,Domain="电子",Client="自定义委托"};
  data.Rules40.AddRange([basic,sub]);
  ok(Rule40(data.Rules40,first.FileName)==sub&&Rule40(data.Rules40,Path.Combine(dir+"2","t.rpp"))==null,"目录规则边界与最长前缀优先");
  ok(Infer40(project,null,data.Rules40).Client=="自定义委托"&&first.Group=="保留此值"&&first.MatchesText30("试验组"),"建议只读并可搜索五维元数据");
  EditClass40(first);await Pic("分类与归属");
  // 同日的多个动作各自记入日历，旧文件的 mtime 保留原时间，不生成推算的小时数。
  var date=DateTime.Today;
  first.Status="已完成";project.Status="待交付";Log40("试听",first);Log40("试听",first);Write();
  ok(data.Journal40.Count(e=>e.Kind=="试听")==1&&data.Journal40.Any(e=>e.Kind=="完成"),"试听连续事件去重，完成记录写入");
  for(int month=1;month<=12;month++)
   for(int i=0;i<month*7%17+1;i++)data.Journal40.Add(new(new DateTime(date.Year,month,1+(i*13)%27,17,18,0),"修改",books[i%6].ProjectId,books[i%6].Title,"演示事件"));
  data.Ideas.Add(new(){Title="晚风中的弦乐",Changed=DateTime.Now});
  Save();Write();
  ok(Events40().Any(v=>v.Kind=="灵感")&&Events40().Any(v=>v.Note=="文件修改时间"),"事件保留来源说明");
  var dates=ExportDates40([(first.FileName,audio),(project.FileName,"!")],default);
  ok(dates[0]==File.GetLastWriteTime(audio)&&dates[1]==default,"已关联试听日期与主动取消关联");
  int cursor=0;
  var large=Enumerable.Range(0,370).Select(i=>new TrackFile{FileName=i+".rpp"}).ToList();
  large.Add(first);large.Add(new TrackFile{Audio="!"});
  var round=AudioBatch40(large,false,ref cursor);var more=AudioBatch40(large,false,ref cursor);
  ok(round.Length==201&&more.Length==201&&round.Contains(first)&&more.Contains(first)&&round.Union(more).Count()==371,"大库轮转覆盖每个作品并持续跟踪已关联试听");
  ok(AudioBatch40(large,true,ref cursor).Length==371&&cursor==0,"手动核对跳过明确解除关联的项目");
  // 使用页面上的真实按钮验证跨页勾选，避免把第二页的确认范围缩小为当前 40 项。
  var temporary=large.Take(41).ToList();foreach(var t in temporary)t.FileName=Path.Combine(material,t.FileName);
  data.Items.AddRange(temporary);Classes40();
  System.Windows.Controls.Button FindClass(string label){
   IEnumerable<System.Windows.Controls.Button> Buttons(DependencyObject parent){
    for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);i++){
     var child=System.Windows.Media.VisualTreeHelper.GetChild(parent,i);
     if(child is System.Windows.Controls.Button button)yield return button;
     else foreach(var nested in Buttons(child))yield return nested;
    }
   }
   UpdateLayout();
   return Buttons(ClassRoot40).First(b=>b.IsVisible&&b.Content as string==label);
  }
  void ClickClass(string label)=>FindClass(label).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  ClickClass("全选本页");ClickClass("›");ClickClass("全选本页");
  ok(FindClass("采用建议  47").IsVisible,"跨页选择保留 47 个工程");
  data.Items.RemoveAll(t=>temporary.Contains(t));facetPage40=0;
  focusDate40=date;
  string[] names=["创作日历","时间线","年度回顾"];
  for(int i=0;i<names.Length;i++){calendarMode40=i;OpenCalendar40();await Pic(names[i]);ok(CalendarRoot40.IsVisible&&CalendarRoot40.ActualHeight>300,names[i]+" 实际布局");}
  var main=Requirement40("立体声母带");main.Source=audio;main.Expected=sound;main.Seconds=1;
  var exam=Examine40(main);
  ok(exam.Pass&&exam.Details.Contains("48000")&&exam.Details.Contains("24 bit"),"核对 48 kHz、24 bit、双声道与时长");
  main.Seconds=2;main.Rate=44100;main.Bits=16;main.Channels=1;main.Expected="另一个名字.wav";
  var fail=Examine40(main);
  ok(!fail.Pass&&new[]{"时长","采样率","位深","声道","文件名"}.All(s=>fail.Details.Contains(s)),"同时指出交付五项不符");
  ok(Refused(()=>Assemble40("冲突",[main],outDir,default))&&!Directory.EnumerateFileSystemEntries(outDir).Any(),"规格不符时不产生交付");
  main.Seconds=1;main.Rate=48000;main.Bits=24;main.Channels=2;main.Expected=sound;
  ok(Refused(()=>Assemble40("同名",[main,main],outDir,default)),"同名交付文件拒绝覆盖");
  var generated=Assemble40(first.Title,[main],outDir,default);
  ok(File.ReadAllText(Path.Combine(generated,"交付清单.txt")).Contains(wavHash)&&Fingerprint30(Path.Combine(generated,sound),default)==wavHash,"交付逐文件复核与摘要清单");
  var other=Assemble40(first.Title,[main],outDir,default);
  ok(other!=generated&&Directory.Exists(generated),"重复生成保留已有目录");
  first.Outputs40.Add(main);first.Outputs40.AddRange(DeliveryPreset40().Skip(1));
  DeliveryPage40(first);await ReviewDelivery40(first);await Pic("交付管理");
  ok(deliveryResult40.Count==6&&deliveryResult40.Values.Count(v=>v.Pass)==1,"交付列表区分通过与待准备");
  RequirementPage40(first,main);await Pic("交付规格");
  var plan=await PlanCopy(first,Full,default);
  var archive=Build(plan,outDir,default);
  var drill=await Practice40(archive,outDir,default);
  ok(drill.Complete&&Directory.Exists(drill.Folder)&&data.Items.Count==6,"媒体归档完整演练且不污染工程库");
  File.AppendAllText(archive.PathName,"damage");
  bool rejected=false;try{await Practice40(archive,outDir,default);}catch{rejected=true;}
  ok(rejected,"损坏的归档无法通过恢复演练");
  var cacheRoot=Child("临时缓存");var peaks=Directory.CreateDirectory(Path.Combine(cacheRoot,"Cache","Peaks")).FullName;
  var temp=Path.Combine(peaks,new string('B',64)+".bin");var keep=Path.Combine(peaks,"用户文件.bin");
  File.WriteAllText(temp,"wave");File.WriteAllText(keep,"do not remove");
  var candidates=CacheEntries40(cacheRoot);File.AppendAllText(temp,"new");
  ok(Purge40(cacheRoot,candidates)==0&&File.Exists(temp),"不清理预览后变化的缓存");
  ok(Purge40(cacheRoot,CacheEntries40(cacheRoot))==1&&File.Exists(keep),"清理仅作用于匹配的再生缓存");
  var disk=ReadDisk40(dir);ok(disk!=null&&!string.IsNullOrEmpty(disk.Key),"读取本机卷身份");
  data.Disks40.Add(disk);ok(SameDisk40(dir,material),"目录与磁盘标识匹配");
  var drive=Space40(dir,100000,out var low);ok(low&&drive.Contains("空间不足"),"低空间预警阈值");
  var feed=Child("离线版本测试");string filename="彼岸书房7.1-安装程序.exe";
  // 版本检查仅比较声明与摘要，夹具是纯文本，不能执行。
  var update=Path.Combine(feed,filename);File.WriteAllText(update,"not executable");
  File.WriteAllBytes(Path.Combine(feed,"书房版本.json"),JsonSerializer.SerializeToUtf8Bytes(new Release40("7.1.0",filename,Fingerprint30(update,default))));
  ok(CheckFeed40(feed,default).Contains("发现新版"),"可发现本地新版且不执行安装包");
  File.AppendAllText(update,"changed");ok(Refused(()=>CheckFeed40(feed,default)),"拒绝摘要不符的更新");
  Error40("演练",new IOException(first.FileName));
  var diagnosis=Diagnostics40();ok(!diagnosis.Contains(material)&&!diagnosis.Contains(first.Title)&&diagnosis.Contains("IOException"),"诊断报告不含测试路径与作品名称");
  section30=4;SettingsPage(null,null);await Pic("安全与维护");
  TogglePrivacy40();await Pic("隐私遮屏");ok(Curtain40.IsVisible&&!BookMain.IsHitTestVisible,"隐私模式遮蔽主界面");TogglePrivacy40();
  Save();Write();var again=ReadData30(library);
  ok(again.Schema30==8&&again.Items[0].Outputs40.Count==6&&again.Rules40.Count==2&&again.Journal40.Count>10,"重新读取 7.0 的分类、事件与交付");
  ok(before==Fingerprint30(first.FileName,default)&&wavHash==Fingerprint30(audio,default),"分类、交付和演练后原始工程及 WAV 不变");
 }
}
#endif
