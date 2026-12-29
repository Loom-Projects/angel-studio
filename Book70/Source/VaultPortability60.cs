// 可移植性和本机卷。设备事件只提示，不接管弹出，不扫描陌生文件夹，不自动更换盘符。
// 工程扫描只读本地 RPP 及明确登记的依赖，插件及脚本名称仅作移机清单，绝不加载或执行。
// 本机设备偏好在 Unbind30 清空。扫描缓存按工程 ID 与路径核对，切换书房后不使用上一库的数据。
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Angel;
public sealed record ShelfDrive60(string Root,string Key,string Nick,string Icon);
public sealed partial class ShelfData {
 public List<ShelfDrive60> Volumes60{get;set;}=[];
 public string VaultPath60{get;set;}="";
 public int VaultKeep60{get;set;}=5;
 public bool VerifyVault60{get;set;}
 public DateTime CheckedVault60{get;set;}
 public string VaultAlert60{get;set;}="";
 public Dictionary<string,string> PluginNotes60{get;set;}=new();
}
public partial class Study {
 static readonly string[] IconsDrive60=["▣","◆","♪","✦","◉","⌂"];
 static IEnumerable<ShelfDrive60> VolumesFor60(ShelfData d)=>(d.Volumes60??[]).Where(r=>r?.Root is {Length:3}&&LocalPath(r.Root)&&HashOk60(r.Key));
 // 使用窗口设备通知而不是轮询磁盘。Windows 可在设备就绪前先广播，因此合并短时间内的多次事件。
 DispatcherTimer renewDisk60;
 HwndSource sourceDisk60;
 bool notifiedBusy60;
 ShelfData checkOwner60;
 DateTime nextCheck60;
 string checkResult60="";
 CancellationTokenSource backgroundVault60;
 void InitPortability60(){
  SourceInitialized+=(_,_)=>{
   sourceDisk60=PresentationSource.FromVisual(this) as HwndSource;
   sourceDisk60?.AddHook(DeviceNotice60);
  };
  renewDisk60=new(){Interval=TimeSpan.FromMilliseconds(1250)};
  renewDisk60.Tick+=(_,_)=>{renewDisk60.Stop();_=RenewDrives60();};
  // 每半小时最多触发一次检查，且只核对本人开启过自动验证的本机仓。
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(30)};
  timer.Tick+=(_,_)=>_=AutoCheckPool60();
  Loaded+=(_,_)=>{timer.Start();_=AutoCheckPool60();};
  Closed+=(_,_)=>{timer.Stop();renewDisk60.Stop();sourceDisk60?.RemoveHook(DeviceNotice60);backgroundVault60?.Cancel();};
 }
 bool WritingNow60()=>copyJob!=null||worker30!=null||scanning||modified||backgroundVault60!=null;
 IntPtr DeviceNotice60(IntPtr h,int msg,IntPtr code,IntPtr payload,ref bool handled){
  const int WM_DEVICECHANGE=0x219,ARRIVAL=0x8000,QUERYREMOVE=0x8001,REMOVED=0x8004;
  if(msg!=WM_DEVICECHANGE)return IntPtr.Zero;
  if(code==QUERYREMOVE&&WritingNow60()){
   notifiedBusy60=true;
   Dispatcher.BeginInvoke(()=>Say("任务尚未结束，请先暂停并等待保存完成，再安全弹出设备。"));
  }
  if(code==ARRIVAL||code==REMOVED){renewDisk60.Stop();renewDisk60.Start();}
  return IntPtr.Zero;
 }
#if DEBUG
 // 通用截图仅展示测试卷，防止真实设备卷标、昵称或剩余空间进入发布证据。
 List<Disk40> demoVolumes60;
#endif
 static List<Disk40> Attached60()=>DriveInfo.GetDrives()
  .Where(x=>x.DriveType is DriveType.Fixed or DriveType.Removable).Select(x=>ReadDisk40(x.Name)).Where(x=>x!=null).ToList();
 static string StatusDrive60(ShelfDrive60 saved,IList<Disk40> found){
  var matches=found.Where(x=>x.Key==saved.Key).ToList();
  if(matches.Count>1)return "多个卷标识相同，请手动核对";
  if(matches.Count==1)return eq(matches[0].Root,saved.Root)?"已连接":"新位置  "+matches[0].Root;
  return found.Any(x=>eq(x.Root,saved.Root))?"原盘符已由另一卷占用":"离线";
 }
 async Task RenewDrives60(){
  var owner=data;
  try{
   if(!VolumesFor60(owner).Any()&&!notifiedBusy60)return;
   var found=await Task.Run(Attached60);
   if(owner!=data||!IsVisible||Curtain40.IsVisible)return;
   var tips=VolumesFor60(data).Select(x=>x.Icon+" "+x.Nick+"  "+StatusDrive60(x,found)).Take(4);
   Say((notifiedBusy60?"仍有未完成的任务。":"磁盘连接有变化，可在「迁移检查」核对。")+"  "+string.Join("　",tips));notifiedBusy60=false;
  }catch(Exception e){Error40("设备更新",e);}
 }
 // 定期回读永不记住密钥。加密仓仍需本人定期输入口令核对。变更设置或切库后丢弃异步结果。
 async Task AutoCheckPool60(){
  var owner=data;string store=owner.VaultPath60;
  bool sample=owner.AutoSample70&&!owner.VerifyVault60;
  if((!owner.VerifyVault60&&!sample)||string.IsNullOrWhiteSpace(store)||!LocalPath(store)||!eq(Path.GetFileName(store),Pool60)
   ||WritingNow60()||Sheet.IsVisible||owner.Paused30||owner==checkOwner60&&nextCheck60>DateTime.Now)return;
  var lastCheck=sample?owner.LastSample70:owner.CheckedVault60;
  if(lastCheck>DateTime.Now.AddDays(-7)&&lastCheck<=DateTime.Now)return;
  nextCheck60=DateTime.Now.AddDays(7);checkOwner60=owner;
  using var task=new CancellationTokenSource();backgroundVault60=task;
  string result;
  bool valid=false;
  try{
   // 抽样与全量的时间戳严格分开。抽样成功不能推迟下一次全量核验。
   result=await Task.Run(()=>sample?AuditStore70(store,"",false,task.Token).Summary:
    CheckPool60(store,"",task.Token,null,owner.LastDrillKey60,owner.LastVersionDrill60));valid=true;
  }
  catch(Exception e){result="需要检查备份    "+e.GetBaseException().Message;nextCheck60=DateTime.Now.AddHours(4);}
  finally{backgroundVault60=null;}
  if(owner!=data||data.VaultPath60!=store||task.IsCancellationRequested||(sample?!owner.AutoSample70:!owner.VerifyVault60))return;
  checkResult60=DateTime.Now.ToString("MM.dd HH:mm")+"    "+result;
  if(valid){if(sample)owner.LastSample70=DateTime.Now;else owner.CheckedVault60=DateTime.Now;}
  owner.VaultAlert60=checkResult60;Save();
  if(!Curtain40.IsVisible)Say(checkResult60);
 }
 static string CheckPool60(string store,string secret,CancellationToken token,Action<string> progress=null,string lastDrill="",DateTime stamp=default){
  using var key=Unlock60(store,secret);var list=Generations60(store,key,token);
  RequireVault60(list.Count>0,"尚无提交成功的存档。");
  VerifyAll60(store,key,list,token,progress);
  var due=list.First().Index.Id!=lastDrill||stamp>DateTime.Now||stamp<DateTime.Now.AddDays(-30);
  return $"已核验 {list.Count} 代、{list.SelectMany(i=>i.Index.Files).DistinctBy(p=>p.Hash).Count()} 个唯一对象。"+
   (due?"建议对最新一代做恢复演练。":"最近 30 天已演练最新一代。");
 }
 void RecordDrive60(Disk40 drive,string nick,string icon){
  string name=nick.Trim();
  RequireVault60(name.Length is >0 and <=32&&IconsDrive60.Contains(icon),"请输入磁盘昵称。");
  // 同一卷换盘符时保留原位置，只有确认路径更新后才改变盘符，防止提前遗忘旧盘的引用。
  var origin=VolumesFor60(data).FirstOrDefault(d=>d.Key==drive.Key)?.Root??drive.Root;
  data.Volumes60=VolumesFor60(data).Where(x=>x.Key!=drive.Key).Append(new(origin,drive.Key,name,icon)).ToList();
  data.Disks40??=[];data.Disks40.RemoveAll(d=>d.Key==drive.Key);data.Disks40.Add(drive with{Root=origin});
  Save();Portability60();
 }
 // 使用旧版迁移预览，只映射离线路径。确认时再检查目标卷、项目内容和当前库，避免预览决定覆盖近期编辑。
 async Task SuggestDrive60(ShelfDrive60 known,Disk40 current){
  if(worker30!=null||scanning||!Write()){Say("请先结束目录任务并保存。");return;}
  var owner=data;var baseline=Stamp30(library);
  var clone=CopyData30(owner);
  await Busy("核对换盘后的路径",async ct=>{
   var plan=await Task.Run(()=>PlanMove30(clone,known.Root,current.Root,ct),ct);
   return ()=>Dialog("换盘预览   /   "+known.Nick,$"{known.Root}  →  {current.Root}    ·    {plan.Projects} 个工程，{plan.Links} 处其它位置。\n只更新书房中的离线路径；RPP 内的绝对引用不会自动改变。",
    string.Join("\n",plan.Lines),plan.Projects+plan.Links==0?"":"重新核对并更新书房",()=>_=ConfirmDrive60(owner,baseline,known,current,plan.Lines));
  });
 }
 async Task ConfirmDrive60(ShelfData owner,(long,long) baseline,ShelfDrive60 known,Disk40 current,List<string> lines){
  if(owner!=data||modified||Stamp30(library)!=baseline){Say("书房资料已更新，请重新预览。");return;}
  var clone=CopyData30(owner);
  await Busy("再次核对离线资料",async ct=>{
   var plan=await Task.Run(()=>PlanMove30(clone,known.Root,current.Root,ct),ct);
   RequireVault60(plan.Lines.SequenceEqual(lines)&&ReadDisk40(current.Root)?.Key==current.Key,"文件或设备发生变化，请重新预览。");
   return ()=>{
    if(owner!=data||modified||Stamp30(library)!=baseline){Say("资料已变化，请重新预览。");return;}
    plan.Book.Volumes60=VolumesFor60(owner).Select(x=>x.Key==known.Key?x with{Root=current.Root}:x).ToList();
    plan.Book.Disks40=plan.Book.Disks40.Select(x=>x.Key==known.Key?current:x).ToList();
    CommitLibrary30(plan.Book,"已更新书房的离线路径，原工程未变。可从历史索引恢复。");
   };
  });
 }
 sealed record TravelInfo60(string Label,string Detail,List<string> Modules,int Missing,int External,int Inline,int Issues);
 static async Task<TravelInfo60> ReadPortability60(TrackFile track,CancellationToken ct){
  var path=track.FileName;using var file=InputVault60(path);
  var scan=await Scan(path,ct).ConfigureAwait(false);ct.ThrowIfCancellationRequested();
  RequireVault60(scan.Ok,scan.Error);
  var structure=ReadStructure45(path,ct);
  var modules=structure.Plugins.Keys.OrderBy(p=>p).ToList();
  var cues=new HashSet<string>(Paths30);
  // 只收集直接写在文本字段中的脚本提示。二进制块和扩展的内部配置不会被猜测或执行。
  file.Position=0;using(var reader=new StreamReader(file,Encoding.UTF8,true,65536,true)){
   while(reader.ReadLine() is string raw){
    ct.ThrowIfCancellationRequested();var line=raw.TrimStart();
    if(line.Length>2048||!(line.StartsWith("SCRIPT ")||line.StartsWith("RS_SCRIPT ")||line.StartsWith("<JS ")))continue;
    if(cues.Count<100)cues.Add(line[..Math.Min(180,line.Length)]);
   }
  }
  int outside=scan.Files.Count(f=>eq(Path.GetExtension(f),".mid")||eq(Path.GetExtension(f),".midi"));
  var stuff=Extras50(track).Concat(track.Jacket40?.Picture is string img&&img!=""?[img]:Array.Empty<string>())
   .Concat(track.Outputs40.Select(x=>x.Source)).Where(x=>!string.IsNullOrWhiteSpace(x)&&x!="!").Distinct(Paths30).ToArray();
  var missing=stuff.Where(x=>!LocalPath(x)||!File.Exists(x)).ToArray();
  var issues=scan.Missing+scan.Remote+scan.Problems.Count+missing.Length;
  string status=issues>0?$"{issues} 项需处理":scan.External>0?"请收集目录外媒体":modules.Count+cues.Count>0?"请核对插件及脚本":"已解析的工程和媒体在线";
  var lines=new List<string>{path,$"{scan.Tracks} 条轨道    {scan.Items} 个片段    {scan.References.Count} 处文件引用",
   $"MIDI 源 {scan.Midi}    ·    外部 MIDI 文件 {outside}    ·    目录外媒体 {scan.External}",
   $"附件及试听 {stuff.Length} 项    ·    其中离线 {missing.Length} 项    ·    已登记定稿 {(string.IsNullOrEmpty(track.Approved)?"无":"有")}",
   $"依赖线索    {modules.Count} 种插件    {cues.Count} 条脚本或 JSFX 声明",
   "插件名称、模块和显示版本来自工程头。实际版本、许可证、音源库及工作台脚本请在目标机人工验证。"};
  void Group(string title,IEnumerable<string> values){
   if(!values.Any())return;lines.Add("\n"+title);lines.AddRange(values);
  }
  Group("缺失媒体",scan.Lost);Group("无法自动收集",scan.Problems.Concat(scan.Other));
  Group("目录外媒体",scan.Outside);Group("附件与试听",stuff.Select(f=>(missing.Contains(f)?"未找到   ":"在线   ")+f));
  Group("插件 / 音源",modules);Group("脚本与 JSFX 线索",cues);
  return new(status,string.Join("\n",lines),modules,scan.Missing,scan.External,scan.Midi,issues);
 }
 string portabilityItem60="";
 TrackFile ChosenBackup60()=>data.Items.FirstOrDefault(x=>x.ProjectId==portabilityItem60)??Current50();
 // 使用 RPP 的路径消歧；仅绘制匹配的前 30 项，可用搜索定位上万条记录。
 void SelectBackup60(Button anchor,Action next){
  var query=Input40("","按名称或路径缩小范围",200);query.Width=320;
  var choices=new StackPanel();
  var scroll=Scroll40(choices);scroll.MaxHeight=318;
  var content=new StackPanel();content.Children.Add(query);content.Children.Add(scroll);
  var popup=new System.Windows.Controls.Primitives.Popup{PlacementTarget=anchor,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,StaysOpen=false,Child=PCard(content)};
  void Update(){
   choices.Children.Clear();
   foreach(var item in data.Items.Where(x=>x.FileName.Contains(query.Text.Trim(),StringComparison.OrdinalIgnoreCase)||x.CardTitle30.Contains(query.Text.Trim(),StringComparison.OrdinalIgnoreCase)).Take(30)){
    var button=SButton30(item.CardTitle30+"   /   "+Path.GetFileName(item.Dir),()=>{popup.IsOpen=false;portabilityItem60=item.ProjectId;next();});
    button.MaxWidth=355;button.ToolTip=item.FileName;choices.Children.Add(button);
   }
  }
  query.TextChanged+=(_,_)=>Update();Update();popup.IsOpen=true;query.Focus();
 }
 Button ProjectSelector60(Action back){
  var button=SButton30("切换工程  ▾",null);button.IsEnabled=data.Items.Count>0;
  button.Click+=(_,_)=>SelectBackup60(button,back);return button;
 }
 void Portability60(){
  Panel45("迁移检查","仅记住卷标识及昵称。插拔设备不会自动改写索引、工程或原始媒体。");
  var rootPanel=Head40(SettingsRoot,"迁移检查",SButton30("刷新设备",Portability60),SButton30("增量与救援",Rescue60,true));
  var grid=Split40(1.22,1);rootPanel.Children.Add(grid);var left=new StackPanel();var right=new StackPanel();
  Side40(grid,Scroll40(left),0);Side40(grid,Scroll40(right),1);
  var selected=ChosenBackup60();var owner=data;
  RestoreMap45();
  var info=selected==null?null:Cached45(selected);
  var track=SGroup30(left,selected?.CardTitle30??"请先收录工程",selected==null?"选择工程后可核对 MIDI、媒体、插件与附件。":
   info==null?"尚未生成依赖清单，换机前请先检查。":$"上次清单    {info.Time:yyyy.MM.dd HH:mm}    ·    {info.Files.Count} 个文件");
  track.Children.Add(SBar30(ProjectSelector60(Portability60),SButton30("更新全库依赖",()=>_=RefreshMap45(Portability60))));
  var details=new StackPanel();left.Children.Add(details);
  if(selected!=null){
   var grade=Safety45(selected);
   track.Children.Add(SText30($"常规备份    {grade.Score} / 100\n"+grade.Text));
   track.Children.Add(SBar30(SButton30("检查此工程",()=>_=Inspect(),true),SButton30("常规备份",()=>EnterVault(selected.FileName)),SButton30("搬家助手",MovePage50)));
   async Task Inspect(){
    await Busy("核对工程、媒体及插件声明",async ct=>{
     var report=await Task.Run(()=>ReadPortability60(selected,ct),ct);
     return ()=>{
      if(data!=owner||section45!="迁移检查")return;
      details.Children.Clear();
      var summary=SGroup30(details,report.Label,string.Join("\n",report.Detail.Split('\n').Skip(1).Take(5)));
      summary.Children.Add(SBar30(SButton30("查看清单",()=>Dialog(selected.CardTitle30,report.Label,report.Detail)),SButton30("工程整理",()=>EnterJobs(selected))));
      if(report.Modules.Any()){
       var modules=SGroup30(details,"插件与音源版本","手动补入已核实的版本、采样库或授权状态，仅保存在书房。");
       void Draw(int at){
        foreach(var module in report.Modules.Skip(at).Take(10)){
         var text=Input40(data.PluginNotes60?.GetValueOrDefault(module),"版本、授权、目标电脑缺少的资源",160);
         modules.Children.Add(SText30(module));
         modules.Children.Add(text);
         text.TextChanged+=(_,_)=>{if(owner!=data)return;data.PluginNotes60??=new();
          if(text.Text.Trim()=="")data.PluginNotes60.Remove(module);else data.PluginNotes60[module]=text.Text.Trim();Save();};
        }
        if(report.Modules.Count>at+10){var more=SButton30("显示更多",null);more.Click+=(_,_)=>{modules.Children.Remove(more);Draw(at+10);};modules.Children.Add(more);}
       }
       Draw(0);
      }
     };
    });
   }
  }
  var alias=SGroup30(right,"我的磁盘","按卷标识提示变更。离线依赖来自上次扫描，不代表当前磁盘可用。");
  alias.Children.Add(SBar30(SButton30("全部引用",DependencyPage45),SButton30("拔盘前检查",()=>{
   if(!Write()||WritingNow60()){Dialog("仍有任务","请等候工程检查、保存和备份任务完成后再弹出。");return;}
   Dialog("未见书房写入任务","还请确认其他程序已结束使用，并通过系统安全弹出。运行便携书房的磁盘须先关闭书房。");
  })));
  var links=Links45();var known=VolumesFor60(owner).ToArray();List<Disk40> connected;
#if DEBUG
  connected=demoVolumes60??Attached60();
#else
  connected=Attached60();
#endif
  var shown=new HashSet<string>(Paths30);
  foreach(var saved in known){
   shown.Add(saved.Key);
   var available=connected.Where(x=>x.Key==saved.Key).ToArray();
   var match=available.Length==1?available[0]:null;
   var affects=links.Where(x=>eq(Volume45(x.Asset.File),saved.Root)).ToArray();
   var projects=affects.SelectMany(x=>x.List).Concat(data.Items.Where(t=>eq(Volume45(t.FileName),saved.Root))).Distinct().ToArray();
   var entry=SGroup30(right,saved.Icon+"   "+saved.Nick+"   /   "+saved.Root,StatusDrive60(saved,connected)+
    $"    ·    {projects.Length} 份工程   ·   {affects.Length} 份媒体");
   var controls=SBar30(SButton30("受影响工程",()=>Dialog(saved.Nick,"按旧盘符及上次清单匹配",string.Join("\n",projects.Select(t=>t.FileName)))),
    SButton30("忘记",()=>Dialog("忘记磁盘",saved.Nick,"不会移除作品或改写文件。","确认忘记",()=>{
     owner.Volumes60=VolumesFor60(owner).Where(x=>x.Key!=saved.Key).ToList();owner.Disks40.RemoveAll(d=>d.Key==saved.Key);Save();Portability60();
    })));
   entry.Children.Add(controls);
   if(match!=null){
    if(!eq(match.Root,saved.Root))controls.Children.Add(SButton30("预览换盘",()=>_=SuggestDrive60(saved,match),true));
    Edit(entry,match,saved);
   }
  }
  foreach(var disk in connected.Where(d=>!shown.Contains(d.Key))){
   string capacity;
#if DEBUG
   if(demoVolumes60!=null)capacity="测试卷    ·    仅供演示";
   else
#endif
    capacity=Space40(disk.Root,owner.SpaceLimit40,out _);
   var card=SGroup30(right,disk.Root+"   "+disk.Label,capacity);
   Edit(card,disk,null);
  }
  void Edit(StackPanel card,Disk40 disk,ShelfDrive60 saved){
   var text=Input40(saved?.Nick??disk.Label,"给此盘一个名称",32);text.Width=124;text.Margin=new Thickness(0,3,8,3);
   var icon=SButton30(saved?.Icon??IconsDrive60[0],null);
   icon.Click+=(_,_)=>Menu(icon,IconsDrive60,value=>icon.Content=value);
   card.Children.Add(SBar30(icon,text,SButton30(saved==null?"记住":"保存",()=>RecordDrive60(disk,text.Text,icon.Content.ToString()))));
  }
 }
}
