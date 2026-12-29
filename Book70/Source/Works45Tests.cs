#if DEBUG
// 作品管理独立回归。只在 Book70/QA/StudyQA23-* 的全新子目录使用合成工程、无音高控制器与静音 WAV。
// 暂时重定向索引文件并在 finally 恢复。全程不读取个人目录、不调用插件、不启动 REAPER。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Text.Json;
using NAudio.Wave;
namespace Angel;
public partial class Study {
 async Task TestWorks45(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-",StringComparison.OrdinalIgnoreCase))throw new IOException("请在隔离作品管理 QA 目录运行。");
  var area=Directory.CreateDirectory(Path.Combine(root,"WorksTests",Guid.NewGuid().ToString("N"))).FullName;
  var before=data;var focus=selected;var path=library;var stamp=lastIndex30;
  double width=Width,height=Height;bool dark=night,dirty=modified,pending=delay.IsEnabled;
  async Task Snapshot(string name){await Task.Delay(280);UpdateLayout();Shot("45-"+name);}
  static IEnumerable<Button> Buttons(DependencyObject root){
   for(int n=0;n<VisualTreeHelper.GetChildrenCount(root);n++){
    var child=VisualTreeHelper.GetChild(root,n);if(child is Button b)yield return b;
    foreach(var item in Buttons(child))yield return item;
   }
  }
  void Click(string key){
   UpdateLayout();
   var control=Buttons(BoardRoot).First(b=>b.IsVisible&&(b.Name==key||b.Content as string==key));
   control.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  }
  async Task Finish(){
   for(int n=0;n<220&&copyJob!=null;n++)await Task.Delay(40);
   if(copyJob!=null||Sheet.IsVisible)throw new Exception("后台操作未完成，"+SheetTitle.Text+" "+SheetSummary.Text);
  }
  try{
   delay.Stop();modified=false;selected=null;data=new ShelfData{Motion="静止",Theme="night"};
   library=Path.Combine(area,"Library","projects.json");lastIndex30=default;
   Width=1240;Height=803;night=true;Paint();UpdateMotion();
   string wave=Path.Combine(area,"studio-private.wav");
   using(var writer=new WaveFileWriter(wave,new WaveFormat(48000,16,2)))writer.Write(new byte[192000],0,192000);
   string Track(int n)=>$"  <TRACK\n   NAME \"Strings {n}\"\n   <FXCHAIN\n    <VST \"VSTi: Test Strings\" strings.dll 0 \"\"\n    >\n   >\n  >\n";
   string skeleton=string.Concat(Enumerable.Range(1,14).Select(Track));
   string content=" MARKER 1 2 \"开场\" 1 0\n MARKER 1 14.25 \"\" 1 0\n <TRACK\n  NAME \"分镜\"\n  <ITEM\n   POSITION 3\n   LENGTH 1\n   <SOURCE WAVE\n    FILE \"studio-private.wav\"\n   >\n  >\n  <ITEM\n   POSITION 0\n   LENGTH 2\n   <SOURCE MIDI\n    E 0 b0 01 32\n   >\n  >\n >\n";
   TrackFile Make(string title,string body,int age=2){
    string f=Path.Combine(area,title+".rpp");File.WriteAllText(f,"<REAPER_PROJECT 0.1\n TEMPO 120 4 4\n"+body+">\n");
    File.SetLastWriteTime(f,DateTime.Now.AddDays(-age));
    var t=new TrackFile{FileName=f,ProjectId=Guid.NewGuid().ToString("N"),Production=new(),Status="制作中"};
    t.Refresh();data.Items.Add(t);return t;
   }
   var main=Make("夜光列车 v1",skeleton+content);main.Domain40="影视配乐";main.Pinned=true;
   var second=Make("夜光列车 v2",skeleton+content+"\n");
   var duplicate=Make("工作副本",skeleton+content);
   const string setup=" <TRACK\n  <ITEM\n   LENGTH 1\n   <SOURCE MIDI\n    E 0 b0 01 36\n    E 1 B0 7B 00\n   >\n  >\n >\n";
   var empty=Make("乐队空模板",skeleton+setup);var another=Make("乐队空模板 v2",skeleton+setup);
   var old=Make("秋水",content,135);old.Status="草稿";
   var backup=File.ReadAllBytes(main.FileName);
   NormalizeWorks45(data);
   var ref1=ReadStructure45(main.FileName,default);
   var copy=ReadStructure45(second.FileName,default);
   var hint=Compare45(second,ref1,copy);
   ok(hint.Percent>90&&Axes45.All(a=>hint.Evidence.Contains(a)),"结构比较提供七项线索");
   ok(Compare45(duplicate,ref1,ReadStructure45(duplicate.FileName,default)).Percent==100,"结构比较识别同内容副本");
   var initialized=ReadStructure45(empty.FileName,default);
   ok(initialized.Events==1&&!initialized.HasContent,"仅初始化控制器的模板不计作有起音");
   ok(Compare45(another,initialized,ReadStructure45(another.FileName,default)).Percent<=25,"管弦空模板降权");
   ok(ref1.Plugins.Single().Value==14&&PluginReport45(main,ref1).Contains("strings.dll"),"插件依赖去重统计与清单");
   ok(ref1.Regions.Single().Seconds==12.25&&ref1.Regions[0].Scene=="开场","解析成对区域与时长");
   bool canceled=false;
   try{ReadStructure45(main.FileName,new CancellationToken(true));}catch(OperationCanceledException){canceled=true;}
   ok(canceled,"结构预检取消");
   File.AppendAllText(second.FileName,"\n");bool blocked=false;
   try{CheckPair45(ref1,main,hint,default);}catch(IOException){blocked=true;}
   ok(blocked,"比较后内容变化拒绝按旧证据归集");
   data.IgnoredPairs45.Add(new(main.ProjectId,second.ProjectId));
   ok(Ignored45(data,second,main),"忽略配对双向生效");data.IgnoredPairs45.Clear();
   ok(Combine45(data,main,second)&&Members45(data,main).Length==2&&WorkHeads45(data).Count()==5,"两项目显式归集");
   second.Production.Branch="木管分支";Promote45(data,second);
   ok(WorkHeads45(data).Contains(second)&&!WorkHeads45(data).Contains(main),"切换主工程");
   Detach45(data,second);ok(WorkHeads45(data).Count()==6&&second.Production.Branch=="木管分支","拆分主工程保留分支资料");
   Combine45(data,main,second);main.Production.Branch="导演版";main.Production.Next="重录木管叠层";
   SavePipeline45(data,"动画短片","分镜\n样稿\n返修\n交付");
   ok(Steps45(data,"动画短片").SequenceEqual(["分镜","样稿","返修","交付"]),"自定义制作流程");
   blocked=false;try{SavePipeline45(data,"动画短片","写作，写作");}catch(InvalidDataException){blocked=true;}
   ok(blocked&&Steps45(data,"动画短片").Length==4,"拒绝重复阶段并保留原流程");
   ok(Dormant45(old,90,DateTime.Today)&&!Dormant45(main,90,DateTime.Today),"按活动日期识别沉睡草稿");
   SetLife45(old,"搁置");ok(!Dormant45(old,90,DateTime.Today),"主动搁置不再计入沉睡");
   SetLife45(old,"灵感");SetLife45(old,"灵感");
   ok(data.Ideas.Count==1&&data.Ideas[0].Project==old.FileName,"归灵感与重复操作保护");
   SetLife45(old,"封存");ok(old.Status=="归档"&&File.Exists(old.FileName),"封存只改书房状态");
   old.Production.Step=Steps45(data,PipelineType45(old))[^1];
   SetLife45(old,"拾起");ok(old.Status=="制作中"&&!Dormant45(old,90,DateTime.Today)&&old.Production.Step==Steps45(data,PipelineType45(old))[^2],"重新拾起更新活动状态并恢复制作阶段");
   main.Client40="白桦影业";main.DueDate=DateTime.Today.AddDays(7);
   data.Clients45.Add(new(){Name="白桦影业",Contact="PRIVATE-CONTACT",Memo="PRIVATE-MEMO"});
   var p=main.Production;p.License="电影节与院线版本";p.Brief="第一幕需要在车门合拢时收束，保留尾声的环境声。";
   p.Commission="列车与月光 · 第一幕";p.RevisionLimit=3;p.Revisions.Add(new(DateTime.Now,"减薄片尾配器"));
   p.Credits.Add(new(){Name="公开名以外的内部署名",Role="配器",Signature="李老师"});
   p.Cues.AddRange(ref1.Regions);p.Cues[0].Version="v2";
   p.Cues.Add(new(){Code="M02",Scene="站台告别",Version="v1",Seconds=82.5,State="待反馈"});
   foreach(var kind in SoundKinds45)p.Sounds.Add(new(){Kind=kind,Name="train-"+kind,Scene="车厢",State="制作中"});
   ok(SoundKinds45.All(k=>SoundSheet45(main).Contains(k))&&CueSheet45(main).Contains("站台告别")&&main.MatchesText30("内部署名"),"游戏五种分类、Cue 表和署名检索");
   main.Album40=old.Album40=duplicate.Album40="夏末往返";duplicate.Status="已完成";
   data.Albums45.Add(new(){Name="夏末往返",Artist="安格尔",Catalog="SL-05",Label="星光工作室",Release="2026.12",CoverId=main.ProjectId});
   var tracks=AlbumTracks45(data,"夏末往返");var end=tracks[^1];OrderTrack45(tracks,2,0);
   ok(AlbumTracks45(data,"夏末往返")[0]==end&&tracks.Count(t=>t.Finished30)==1,"专辑曲序与完成统计");
   var draft=new JacketDraft40{Template=2,Palette="暮蓝",Title="夜光列车",Artist="安格尔"};
   main.Cover=StoreCover40(draft,null,Plate40(draft,null),false,default);
   p.Files.Add(new(){Path=wave,Label="资料"});main.Prints=[wave];
   var spec=new Output40{Source=wave,Format="WAV",Label="立体声母带",Rate=48000,Bits=16,Channels=2,Seconds=1};main.Outputs40.Add(spec);
   var ticket=ShipmentTicket45(main);Assemble40(main.Title,[spec],area,default,ticket);p.Deliveries.Add(ticket);
   ok(VerifyShipment45(ticket,default).StartsWith("一致")&&ticket.Files[0].Sha256==Fingerprint30(wave,default),"交付批次版本与摘要可复核");
   File.AppendAllText(Path.Combine(ticket.Folder,ticket.Files[0].File),"changed");
   ok(VerifyShipment45(ticket,default).StartsWith("已变化")&&ticket.Files[0].Bytes==new FileInfo(wave).Length,"交付文件变化不改写历史");
   bool rejected=false;try{PublicPages45(data);}catch(InvalidDataException){rejected=true;}
   ok(rejected,"作品集默认不公开任何工程");
   p.Public=new(){Include=true,Title="星光列车",Cover=true,Credit="安格尔",Description="夜与风声 <script> & 云"};
   string site=Path.Combine(area,"public.html");
   await Task.Run(()=>BuildPortfolio45(PublicPages45(data),site,default));
   string html=File.ReadAllText(site);
   ok(html.Contains("data:image/png;base64,")&&html.Contains("星光列车")&&!html.Contains("<script>")&&html.Contains("&lt;script&gt;"),"单文件离线作品集，图片内嵌和文字转义");
   ok(new[]{area,main.Title,"PRIVATE-CONTACT","PRIVATE-MEMO","白桦影业","studio-private.wav","李老师","<audio"}.All(s=>!html.Contains(s)),"公开页无工程路径、客户、音频和内部署名");
   rejected=false;try{PublicText45(main.FileName);}catch(InvalidDataException){rejected=true;}
   ok(rejected,"拒绝手填公开路径");
   // 成品路径被占用或中途取消时，既不覆盖既有页面，也不留下半张可供误分享的作品集。
   rejected=false;try{BuildPortfolio45(PublicPages45(data),site,default);}catch(IOException){rejected=true;}
   ok(rejected&&File.ReadAllText(site)==html,"作品集同名保护");
   var canceledSite=Path.Combine(area,"canceled.html");canceled=false;
   try{BuildPortfolio45(PublicPages45(data),canceledSite,new CancellationToken(true));}catch(OperationCanceledException){canceled=true;}
   ok(canceled&&!File.Exists(canceledSite)&&!Directory.EnumerateFiles(area,".folio-*.partial").Any(),"作品集取消清理临时文件");
   var moved=CopyData30(data);MapWorks45(moved,name=>Path.Combine(area,"moved",Path.GetFileName(name)));
   ok(WorkAssets45(moved).Single().Contains("moved")&&moved.Items[0].Production.Deliveries[0].Folder.Contains("moved"),"附件与交付目录随迁移重定位");
   Save();ok(Write()&&ReadData30(library).Items[0].Production.Cues.Count==2,"制作数据实际写入与重新读取");
   OpenWorks45(main);await Snapshot("作品归集");
   ok(Buttons(BoardRoot).Any(b=>b.Content as string=="审听并核对"),"作品版本可进入技术审听");
   Click("比较结构");await Finish();await Snapshot("结构相似度");
   Click("WorkTab45_1");await Snapshot("制作流程");Click("WorkTab45_2");await Snapshot("委托人员");
   Click("WorkTab45_3");await Snapshot("影视Cue");Click("WorkTab45_4");await Snapshot("游戏声音");
   Click("WorkTab45_5");await Snapshot("专辑");Click("WorkTab45_6");await Snapshot("交付历史");
   Click("WorkTab45_7");Click("扫描当前工程");await Finish();await Snapshot("插件依赖");
   Click("WorkTab45_8");await Snapshot("离线作品集");
   var back=ReturnWorks45();BoardPage(null,null);back();await Task.Delay(150);
   ok(Buttons(BoardRoot).Any(b=>b.Content as string=="预览与导出"),"返回恢复选定作品与管理标签");
   night=false;Paint();Width=940;Height=640;Click("WorkTab45_3");await Snapshot("作品管理小窗");
   // 故意提供不同于默认试听的交付版本，复核入口必须打开点中的那一份。全程不开始播放。
   var alternate=Path.Combine(area,"版本复核.wav");File.Copy(wave,alternate);main.Audio=wave;
   main.Outputs40[0].Source=alternate;main.Outputs40.Add(new(){Label="分轨归档",Source=Path.Combine(area,"archive.zip"),Format="ZIP"});
   DeliveryPage40(main);UpdateLayout();
   var mix=Buttons(DeliveryRoot40).Single(b=>b.Content as string=="审听并核对");
   mix.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   for(int n=0;n<300&&room30?.Ready!=true;n++)await Task.Delay(20);
   ok(room30?.Ready==true&&room30.A?.Audio==alternate,"交付版本审听定位精确文件并排除 ZIP");
   LeaveListen30();
   ok(backup.SequenceEqual(File.ReadAllBytes(main.FileName))&&new FileInfo(wave).Length==ticket.Files[0].Bytes,"作品管理全流程未改写原 RPP 和 WAV");
  }finally{
   delay.Stop();data=before;selected=focus;library=path;lastIndex30=stamp;modified=dirty;
   Width=width;Height=height;night=dark;Paint();UpdateMotion();HomePage(null,null);if(pending)delay.Start();
  }
 }
}
#endif
