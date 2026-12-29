#if DEBUG
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Angel;
public partial class Study {
 void Shot(string title){
  UpdateLayout();
  var bmp=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);
  bmp.Render(this);
  var pn=new PngBitmapEncoder();pn.Frames.Add(BitmapFrame.Create(bmp));
  using var f=File.Create(Path.Combine(root,title+".png"));pn.Save(f);
 }
 async void Tests(){
 try{
  if(!root.Contains("StudyQA23"))throw new Exception("Missing sandbox");
  string file=Path.Combine(root,"tests.log");
  File.WriteAllText(file,"Started WPF outside of REAPER\n");
  void Verify(bool ok,string what){if(!ok)throw new Exception(what);File.AppendAllText(file,"OK "+what+"\n");}
  if(Environment.GetEnvironmentVariable("BOOK70_TEST")=="1"){
   await TestDesk70(Verify);File.AppendAllText(file,"PASS\n");return;
  }
  if(Environment.GetEnvironmentVariable("BOOK60_DESK")=="1"){
   await TestDesk60(Verify);File.AppendAllText(file,"PASS\n");return;
  }
  if(Environment.GetEnvironmentVariable("BOOK50_MEMORY")=="1"){
   await TestCore50(Verify);File.AppendAllText(file,"PASS\n");return;
  }
  // 可单独复核 SQLite、工作台和存储检查；仅 DEBUG 程序内有效。
  if(Environment.GetEnvironmentVariable("BOOK45_CORE")=="1"){
   await TestWorks45(Verify);
   await TestListen45(Verify);
   await TestCore45(Verify);File.AppendAllText(file,"PASS\n");return;
  }
  // 3.0 集成回归不需要任何私人模板、音频或旧版目标。每轮都使用全新 QA 根目录。
  if(Environment.GetEnvironmentVariable("BOOK30_SUITE")=="1"){
   await TestVisual30();Verify(true,"首页与书架");
   await TestVisual45(Verify);
   await TestProjects30();Verify(true,"工程看板与档案");
   await TestListen30();Verify(true,"留声室与灵感簿");
   await TestSettings30(Verify);
   await TestStacks40(Verify);
   await DeskChecks40(Verify);
   await TestWorks45(Verify);
   await TestListen45(Verify);
   await TestSpaces50(Verify);
   await TestWorld60(Verify);
   await TestInbox50(Verify);
   await TestListen50(Verify);
   await TestListen60(Verify);
   await TestSound70(Verify);
   await TestCore45(Verify);
   await TestCore50(Verify);
   await TestVault60(Verify);
   await TestDesk60(Verify);
   await TestDesk70(Verify);
   await TestSafe70(Verify);
   await TestStudio70(Verify);
   File.AppendAllText(file,"PASS\n");return;
  }
  var dir=Path.Combine(root,"测试 A");Directory.CreateDirectory(dir);
  var p=Path.Combine(dir,"夜航 · 弦乐草稿.rpp");
  File.Copy(Path.Combine(root,"fixture.rpp"),p,true);
  var original=File.ReadAllBytes(p);
  data=new ShelfData{ReaperTarget="workspace",Motion="静止"};ShowTarget();UpdateMotion();ViewMode();night=true;Paint();ResetView();
  Shot("empty");
  await Collect([p,p]);
  Verify(selected!=null&&data.Items.Count==1&&Discover([dir,p]).Count(x=>eq(x,p))==1,"Deduplicate folder and file");
  Category.Text="十二月";Memo.Text="先确认和声";TogglePin(null,null);
  Verify(selected.Group=="十二月"&&selected.Note=="先确认和声"&&selected.Pinned,"edit group pin note");
  var key=selected;
  Query.Text="和声";Verify(Shelf.Items.Count==1,"search note");
  Query.Text="无匹配";Verify(Shelf.Items.Count==0,"filter");
  Query.Text="";
  Verify(Write()&&JsonRead(),"persist catalog");
  Verify(File.ReadAllBytes(p).SequenceEqual(original),"source RPP unchanged");
  var fixture=new[]{"暮色 · 混音修订","镜头 03 · 弦乐","脚步声 · 石阶","夏日来信","雨夜 · 人声合成"};
  for(int i=0;i<fixture.Length;i++){
   var copy=Path.Combine(dir,fixture[i]+".rpp");
   File.Copy(p,copy,true);
   var x=AddFile(copy,true);x.Group=i==2?"游戏音效":i==1?"影视":"十二月";x.Status=stages[1+i];
  }
  key.Status="制作中";key.Space="pop";key.Bookmark="第 33 小节 · 主唱";key.LastNote="复听尾字";
  ResetView();RefreshList(key);Say("交互测试 · 示例工程");
  RefreshList(key);Shot("library");SwitchView(null,null);Shot("covers");
  key.Recent=DateTime.Now;
  HomePage(null,null);await Task.Delay(180);Shot("home");ChangeTheme(null,null);Shot("sun");
  ChangeTheme(null,null);data.Motion="完整";UpdateMotion();await Task.Delay(330);
  Verify(frame>1&&Petals.Children.Count>0,"animation frames + petals");Shot("studio");
  data.Motion="轻量";UpdateMotion();Verify(!animator.IsEnabled&&Petals.Children.Count==0,"reduced motion");
  data.Motion="静止";UpdateMotion();
  var report=await Scan(p,default);Verify(report.Ok&&report.Tracks==1&&report.Tempo=="120","read real RPP");
  var pair=Path.Combine(dir,"夏日来信 v2.rpp");
  File.WriteAllText(pair,"<REAPER_PROJECT 0.1\n TEMPO 134 3 4\n <TRACK\n  <ITEM\n   POSITION 1.5\n   LENGTH 100\n   <SOURCE WAVE\n    FILE \"lost.wav\"\n   >\n  >\n >\n>\n");
  var v=AddFile(pair,true);var ver=await Scan(pair,default);
  Verify(ver.Ok&&ver.End==101.5&&ver.Missing==1&&ver.Meter=="3/4"&&Versions(v).Count==2,"version family and missing path");
  GoTo(v);await Task.Delay(160);
  Verify(Branches.Children.Count==2,"version view");
  var cmp=Branches.Children.OfType<System.Windows.Controls.DockPanel>().SelectMany(l=>l.Children.OfType<System.Windows.Controls.Button>()).First(b=>b.Content.ToString()=="对比");
  cmp.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));await Task.Delay(200);
  Verify(Diff.Text.Contains("120 → 134"),"compare changes");
  data.Volume=0;Volume.Value=0;
  foreach(string ext in new[]{"wav","mp3","flac"}){
   var f=Path.Combine(root,"preview."+ext);var wave=await Task.Run(()=>Waveform(f,default));
   Verify(wave.Item1>3.9&&wave.Item2.Max()>0,"waveform "+ext);
   SetAudio(f);
   for(int i=0;i<60&&duration<3.9;i++)await Task.Delay(45);
   Verify(duration>3.9,"decode "+ext);
   PlayPause(null,null);await WaitUntil(()=>position>0,"playback");
   Verify(device?.PlaybackState==NAudio.Wave.PlaybackState.Playing&&position>0,"muted playback "+ext);
   PlayPause(null,null);JumpAudio(.75);PlayPause(null,null);await Task.Delay(200);
   Verify(position>=.75,"resume seek "+ext);StopAudio();
  }
  SetAudio(Path.Combine(root,"preview.wav"));await WaitUntil(()=>duration>3.9,"linked audio");
  Verify(duration>3.9,"linked audio");
  PlayPause(null,null);await WaitUntil(()=>position>0,"linked audio playback");
  Verify(position>0&&device?.PlaybackState==NAudio.Wave.PlaybackState.Playing,"muted playback "+Notice.Text);
  PlayPause(null,null);JumpAudio(2);Verify(device.PlaybackState==NAudio.Wave.PlaybackState.Paused&&position==2,"pause and seek");
  Shot("details");
  ApplyCover(Path.Combine(art,"anim","writing","frame_0001.png"));Verify(selected.Jacket is ImageBrush,"custom image");ApplyCover("");
  IdeasPage(null,null);Verify(device==null,"release preview");
  AddIdea(null,null);IdeaTitle.Text="夏日来信 · 尾声";IdeaText.Text="最后一遍留出呼吸。\n\n试试把弦乐的长音交给木管。";AddAttachments([p,p]);
  Verify(idea.Files.Count==1&&idea.Text.Contains("木管"),"idea and attachment");
  Shot("ideas");
  var scratch=Path.Combine(Directory.GetParent(root.TrimEnd('\\')).FullName,"StudyTestProjects");Directory.CreateDirectory(scratch);
  var outPath=Path.Combine(scratch,"idea-test-"+Guid.NewGuid()+".rpp");
  var note=NewFromIdea(idea,outPath);Verify((await Scan(outPath,default)).Ok&&File.ReadAllText(outPath).Contains("木管"),"create from idea");File.WriteAllText(Path.Combine(root,"created.txt"),outPath);
  bool rejected=false;try{NewFromIdea(idea,p);}catch(IOException){rejected=true;}
  Verify(rejected&&File.ReadAllBytes(p).SequenceEqual(original),"overwrite blocked");
  Verify(Write()&&System.Text.Json.JsonSerializer.Deserialize<ShelfData>(File.ReadAllText(library)).Ideas[0].Files.Count==1,"reload persisted ideas");
  Width=940;Height=640;GoTo(key);LibraryPage(null,null);SwitchView(null,null);Shot("small");HomePage(null,null);Shot("smallHome");Width=1240;Height=803;GoTo(key);LibraryPage(null,null);
  StageClick(null,null);
  await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
  var pop=System.Windows.PresentationSource.CurrentSources.OfType<System.Windows.PresentationSource>().Select(s=>s.RootVisual).Where(v=>v!=null&&v!=this).ToList();
  Verify(pop.Count>0,"stage menu");DismissMenu();await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
  SelectEntry(null,null);
  CreatePage(null,null);current=profiles.First(x=>x.id=="pop");DrawProfiles(true);
  Shot("new");
  ChangeTheme(null,null);Shot("day");
  Verify(profiles.Count==6,"6 workspaces");
  Verify(!Process.GetProcessesByName("reaper").Any(x=>x.MainModule?.FileName==host),"zero DAW launches while organizing");
  template=current.templates[1];
  foreach(string name in new[]{"new","existing","direct"}){
   var start=name=="new"?Command(null,current,false):name=="existing"?Command(key,null,true):Command(null,null,false);
   File.WriteAllText(Path.Combine(root,name+".json"),System.Text.Json.JsonSerializer.Serialize(new{args=start.ArgumentList,env=start.Environment.Where(x=>x.Key.StartsWith("ANGEL2_")).ToDictionary()}));
  }
  await OrganizeTests(Verify);
  // 分享版不含依赖本地真实工程的查找测试。
  File.AppendAllText(file,"PASS\n");
 }catch(Exception ex){File.WriteAllText(Path.Combine(root,"error.log"),ex.ToString());}finally{File.WriteAllText(Path.Combine(root,"exit.log"),"Closing\n");Close();File.AppendAllText(Path.Combine(root,"exit.log"),"Closed\n");}
 }
 bool JsonRead()=>System.Text.Json.JsonSerializer.Deserialize<ShelfData>(File.ReadAllText(library)).Items[0].Note=="先确认和声";
}
#endif
