// 书房的独立设置。各页复用现有颜色、确认对话框和任务取消机制；不会从网络下载更新。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Diagnostics;
using Microsoft.Win32;
namespace Angel;

public partial class Study {
 int section30;
 TextBlock status30;
 Button serviceButton30;
 string pendingSource30="",pendingDestination30="";
 static readonly string[] settingsTabs30=["目录与索引","迁移与恢复","自动备份","启动与版本","安全与维护"];
 void SettingsPage(object s,RoutedEventArgs e){
  Go30(SettingsRoot,SettingsNav,"设置只保存在当前书房。外部工程、音频及软件配置保持原样。");
  DrawSettings30();
 }
 // 下列控件只使用动态资源，切换日夜时不需要销毁正在编辑的文本框。
 TextBlock SText30(string text,string style="hint"){
  var t=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,7),LineHeight=style=="section"?26:20};
  t.SetResourceReference(StyleProperty,style);return t;
 }
 Button SButton30(string label,Action click,bool marked=false){
  var b=new Button{Content=label,Padding=new Thickness(14,8,14,8),Margin=new Thickness(0,3,9,3),MinHeight=34};
  b.SetResourceReference(Control.PaddingProperty,"padding70");
  if(marked)b.SetResourceReference(StyleProperty,"primary");
  // 需要引用自身或成对按钮的分页器会在组件装配完成后再绑定 Click。
  if(click!=null)b.Click+=(_,_)=>{try{click();}catch(Exception ex){Dialog("操作未完成",ex.GetBaseException().Message);}};
  return b;
 }
 WrapPanel SBar30(params UIElement[] controls){
  var bar=new WrapPanel();foreach(var c in controls)bar.Children.Add(c);return bar;
 }
 StackPanel SGroup30(StackPanel panel,string title,string desc=""){
  var layout=new StackPanel();var box=new Border{Child=layout,Margin=new Thickness(0,0,0,13)};
  box.SetResourceReference(StyleProperty,"panelCard");panel.Children.Add(box);
  layout.Children.Add(SText30(title,"section"));if(desc!="")layout.Children.Add(SText30(desc));return layout;
 }
 CheckBox SCheck30(string caption,bool state,Action<bool> set){
  var c=new CheckBox{Content=caption,IsChecked=state,Margin=new Thickness(0,4,20,8),Padding=new Thickness(8,0,0,0),FontSize=14};
  c.SetResourceReference(StyleProperty,"pickStyle");
  c.Click+=(_,_)=>{set(c.IsChecked==true);Save();};return c;
 }
 void DrawSettings30(){
  SettingsRoot.Children.Clear();status30=null;serviceButton30=null;
  var layout=new DockPanel();SettingsRoot.Children.Add(layout);
  var heading=new StackPanel{Margin=new Thickness(0,0,0,12)};
  DockPanel.SetDock(heading,Dock.Top);layout.Children.Add(heading);
  SettingsHeader50(heading);
  var tabs=new WrapPanel();heading.Children.Add(tabs);
  for(int i=0;i<settingsTabs30.Length;i++){
   int ix=i;var b=SButton30(settingsTabs30[ix],()=>{section30=ix;DrawSettings30();},ix==section30);
   tabs.Children.Add(b);
  }
  var content=new StackPanel{Margin=new Thickness(0,0,9,0)};
  layout.Children.Add(new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  switch(section30){
   case 0:DirectorySettings30(content);break;
   case 1:TransferSettings30(content);break;
   case 2:BackupSettings30(content);break;
   case 4:Maintenance40(content);break;
   default:StartSettings30(content);break;
  }
 }
 void ServiceLabel30(){
  if(status30==null||activePage!=SettingsRoot)return;
  status30.Text=serviceInfo30;serviceButton30.Content=worker30!=null?"停止本次任务":"立即检查";
 }
 void ServiceActions30(StackPanel panel){
  var area=SGroup30(panel,data.Paused30?"后台任务已暂停":"后台任务");
  status30=SText30(serviceInfo30);area.Children.Add(status30);
  serviceButton30=SButton30("立即检查",()=>{if(worker30!=null)worker30.Cancel();else _=RunServices30(true,false);},true);
  area.Children.Add(SBar30(serviceButton30,SButton30(data.Paused30?"恢复自动检查":"暂停自动检查",()=>{
   data.Paused30=!data.Paused30;Save();if(data.Paused30)worker30?.Cancel();else _=RunServices30(false,false);DrawSettings30();
  }),SButton30("本次记录",()=>Dialog("本次后台任务",serviceInfo30,string.Join("\n",serviceLog30))),
  SButton30("核对改名",ReviewRenames30)));
  ServiceLabel30();
 }
 void DirectorySettings30(StackPanel panel){
  var list=SGroup30(panel,"关注目录","书房打开时每两分钟检查一次。只读取新工程和变化的内容。离线工程保留在库内，移除关注不会移出作品。");
  foreach(string folder in data.Watch30){
   var row=new DockPanel();
   var remove=SButton30("停止关注",()=>{data.Watch30.Remove(folder);Save();DrawSettings30();});
   DockPanel.SetDock(remove,Dock.Right);row.Children.Add(remove);
   var text=SText30((Directory.Exists(folder)?"已关注　":"离线　")+folder);text.VerticalAlignment=VerticalAlignment.Center;
   row.Children.Add(text);list.Children.Add(row);
  }
  list.Children.Add(SBar30(SButton30("＋  添加目录",()=>{
   var dlg=new OpenFolderDialog{Title="选择长期关注的工程目录"};
   if(dlg.ShowDialog(this)!=true)return;
   string path=dlg.FolderName;SafeDestination(path);
   if(eq(Norm(path),Norm(root))||Under30(root,path))throw new IOException("请选择书房安装目录之外的工程文件夹。");
   if(!data.Watch30.Contains(path,Paths30)){data.Watch30.Add(path);Save();}
   DrawSettings30();if(worker30==null&&!data.Paused30)_=RunServices30(false,false);
  },true),SButton30("工程整理",()=>OrganizerPage(null,null))));
  ServiceActions30(panel);
  var cache=SGroup30(panel,"本机储存","工程库、索引快照与录音在 Library。封面缩略图和波形缓存可重新生成。");
  cache.Children.Add(SBar30(SButton30("打开个人数据目录",()=>FolderView30(LibraryDir30)),
   SButton30("导出个人数据",ExportLibrary30)));
 }
 void ReviewRenames30(){
  if(worker30!=null){Say("待当前检查完成后再核对。");return;}
  var pending=renames30.ToArray();
  if(pending.Length==0){Dialog("没有待核对的改名","更名后请检查原目录与新目录都在关注范围。若需要整盘迁移，请打开「迁移与恢复」。");return;}
  Dialog("核对改名与移动","仅处理内容一致且唯一匹配的条目。应用前会重新核对内容，不改动文件。",string.Join("\n\n",pending.Select(x=>x.Key+"\n→  "+x.Value)),"确认更新索引",async()=>{
   var next=CopyData30(data);
   await Busy("复核内容",async ct=>{
    await Task.Run(()=>{
     foreach(var pair in pending){
      var old=next.Items.Single(i=>eq(i.FileName,pair.Key));
      if(File.Exists(pair.Key)||!File.Exists(pair.Value)||old.Identity30!=Fingerprint30(pair.Value,ct))
        throw new IOException("文件已经变化，请重新检查。");
      RedirectProject30(next,pair.Key,pair.Value);
     }
    },ct);
    return ()=>{renames30.Clear();CommitLibrary30(next,"已更新 "+pending.Length+" 项工程路径。");};
   });
  });
 }
 void TransferSettings30(StackPanel panel){
  var transfer=SGroup30(panel,"个人数据搬家","导出索引、任务、封面、试听和灵感附件。工程与引用的原始素材请另外建立媒体归档。旧版可选择 Library 下的 projects.json。");
  transfer.Children.Add(SBar30(SButton30("迁移向导 · 导入数据",ImportLibrary30,true),SButton30("导出迁移包",ExportLibrary30),
   SButton30("查看索引快照",ShowHistory30)));
  if(CanUndo301()){
   var previous=SGroup30(panel,"上次迁移","回退点独立于日常十次快照。回退会恢复迁移前的书房索引、历史索引和搜索记录，自动任务保持暂停。");
   previous.Children.Add(SBar30(SButton30("查看健康报告",()=>_=CurrentReport301()),SButton30("回到迁移前",AskUndo301)));
  }
  var paths=SGroup30(panel,"批量重新定位","输入原来离线的目录或盘符，再选新位置。只更新相对位置相同、通过核对的书房记录。所有改动需预览确认。");
  var missing=data.Items.Where(x=>x.Modified==default).Select(x=>Path.GetPathRoot(x.FileName)).Distinct(Paths30).ToArray();
  var old=new TextBox{Text=pendingSource30!=""?pendingSource30:missing.FirstOrDefault()??"",Padding=new Thickness(9,7,9,7),MinWidth=226};
  var target=new TextBox{Text=pendingDestination30,Padding=new Thickness(9,7,9,7),MinWidth=226};
  foreach(var x in new[]{old,target}){
   var line=new DockPanel{Margin=new Thickness(0,0,0,6)};
   var btn=SButton30("选择…",()=>{var pick=new OpenFolderDialog();if(pick.ShowDialog(this)==true)x.Text=pick.FolderName;});
   DockPanel.SetDock(btn,Dock.Right);line.Children.Add(btn);
   line.Children.Add(new TextBlock{Text=x==old?"原位置":"新位置",Width=66,VerticalAlignment=VerticalAlignment.Center});
   x.Margin=new Thickness(0,0,10,0);x.VerticalAlignment=VerticalAlignment.Center;line.Children.Add(x);paths.Children.Add(line);
  }
  paths.Children.Add(SBar30(SButton30("预览路径变化",()=>{pendingSource30=old.Text.Trim();pendingDestination30=target.Text.Trim();PreviewMove30();},true),
   SButton30("查找可能的盘符",()=>FindDrive30(old,target))));
  var protect=SGroup30(panel,"恢复前先留一份","每次成功保存索引前都会保留原版本，最多十次。手动恢复会把当前索引留作快照。快照不包含原始工程文件。");
  protect.Children.Add(SBar30(SButton30("查看历史十版",ShowHistory30),SButton30("打开备份管理",()=>VaultPage(null,null))));
 }
 async void FindDrive30(TextBox old,TextBox target){
  var from=old.Text.Trim();if(!LocalPath(from)){Say("先输入原来离线的根目录，例如 D:\\作品。");return;}
  var files=data.Items.Where(x=>x.Modified==default&&Under30(from,x.FileName)).Select(x=>x.FileName).ToArray();
  await Busy("比对本机盘符",async ct=>{
   var result=await Task.Run(()=>{
    var list=new List<(string path,int n,bool match)>();
    foreach(var disk in DriveInfo.GetDrives().Where(d=>d.DriveType is DriveType.Fixed or DriveType.Removable&&d.IsReady)){
     string dir=Path.Combine(disk.Name,from.Substring(3));
     if(!Directory.Exists(dir)||eq(Norm(dir),Norm(from)))continue;
     int n=0;foreach(var f in files){ct.ThrowIfCancellationRequested();if(File.Exists(Path.Combine(dir,Path.GetRelativePath(from,f))))n++;}
     if(n>0)list.Add((dir,n,SameDisk40(from,disk.Name)));
    }
    return list.OrderByDescending(t=>t.match).ThenByDescending(t=>t.n).ToList();
   },ct);
   return ()=>{if(result.Count==0){Dialog("未发现匹配盘符","请手动选择新的工程根目录。");return;}
    target.Text=result.First().path;Dialog("找到可能的位置","优先匹配已记住的卷，再比较相对路径。请核对后预览。",string.Join("\n",result.Select(t=>t.path+"　"+t.n+" 项"+(t.match?"　卷标识匹配":""))));};
  });
 }
 async void PreviewMove30(){
  if(worker30!=null){Say("请等本次目录检查结束或先停止任务。");return;}
  var next=CopyData30(data);
  await Busy("正在核对可用路径",async ct=>{
   var plan=await Task.Run(()=>PlanMove30(next,pendingSource30,pendingDestination30,ct),ct);
   return ()=>Dialog("迁移预览",$"{plan.Projects} 个工程，{plan.Links} 个其他路径。原项目文件不变。",string.Join("\n",plan.Lines),
    plan.Projects+plan.Links==0?"":"确认更新索引",()=>CommitLibrary30(plan.Book,"已更新确认的路径，可从快照返回。"));
  });
 }
 void ShowHistory30(){
  if(worker30!=null){Say("请先停止当前后台任务。");return;}
  var versions=HistoryFiles30().Select(f=>new{path=f,label=File.GetLastWriteTime(f).ToString("yyyy.MM.dd    HH:mm:ss")+"     "+Bytes(new FileInfo(f).Length)}).ToList();
  if(versions.Count==0){Dialog("索引历史","尚无可恢复的历史版本。");return;}
  var names=versions.Select((x,i)=>(i+1).ToString("00")+"    "+x.label).ToArray();
  Menu(SettingsNav,names,v=>{
   try{
    var book=ReadData30(versions[Array.IndexOf(names,v)].path);
    Unbind30(book);
    Dialog("恢复历史索引",$"将恢复 {book.Items.Count} 个工程和 {book.Ideas.Count} 条灵感。恢复后暂停自动备份和目录关注，需重新关联启动目标。",
     string.Join("\n",book.Items.Take(60).Select(x=>x.Title)),"确认恢复",()=>CommitLibrary30(book,"已恢复历史索引。"));
   }catch(Exception e){Dialog("快照不可用",e.Message);}
  });
 }
 void ExportLibrary30(){
  var d=new SaveFileDialog{Title="导出书房个人数据",Filter="书房迁移包|*.zip",FileName="彼岸书房-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip"};
  if(d.ShowDialog(this)!=true)return;
  if(File.Exists(d.FileName)){Say("为保留原文件，请另取一个新名称。");return;}
  var copy=CopyData30(data);
  var files=Extras30(copy).ToArray();
  Dialog("确认导出个人数据",$"{copy.Items.Count} 个工程记录，{copy.Ideas.Count} 条灵感，{files.Length} 个附件路径。包中含私人备注和原路径，请妥善保管。",string.Join("\n",files),"开始导出",async()=>{
   await Busy("导出书房迁移包",async ct=>{
    var done=await Task.Run(()=>BundleWrite30(copy,d.FileName,ct),ct);
    return ()=>Dialog("迁移包已保存",$"已收集 {done.copied} 个附件，{done.skipped} 个离线、不支持或超过 4 GiB 的附件仅保留路径。",d.FileName);
   });
  });
 }
 void ImportLibrary30(){
  if(worker30!=null||scanning){Say("请等待或停止本次目录检查，再导入。");return;}
  var d=new OpenFileDialog{Filter="书房数据或索引|*.zip;*.json;*.bak",Title="导入可信的书房迁移包或旧索引"};
  if(d.ShowDialog(this)!=true)return;
  _=StartWizard301(d.FileName);
 }
 void BackupSettings30(StackPanel panel){
  var controls=SGroup30(panel,"自动备份","仅在书房打开时运行。自动备份保存工程文件与书房备注，不收集素材。需要独立的完整副本时请使用媒体归档。");
  controls.Children.Add(SBar30(SCheck30("每天备份已修改工程",data.Daily30,v=>data.Daily30=v),
   SCheck30("进入待交付时备份",data.Milestone30,v=>data.Milestone30=v),SCheck30("每周校验备份",data.Verify30,v=>data.Verify30=v)));
  void Location(bool mirror){
   var dir=mirror?data.Mirror30:data.BackupFolder;
   var row=new DockPanel{Margin=new Thickness(0,4,0,2)};
   if(mirror&&dir!=""){
    var off=SButton30("移除",()=>{data.Mirror30="";Save();DrawSettings30();});
    DockPanel.SetDock(off,Dock.Right);row.Children.Add(off);
   }
   var choose=SButton30("选择…",()=>{
    var path=PickFolder(mirror?"选择另一块磁盘作为镜像位置":"设置自动备份位置",dir);
    if(path==null)return;
    string other=mirror?data.BackupFolder:data.Mirror30;
    if(other!=""&&eq(Norm(path),Norm(other)))throw new IOException("两份副本需要不同位置。");
    if(mirror)data.Mirror30=path;else data.BackupFolder=path;
    Save();DrawSettings30();
   });
   DockPanel.SetDock(choose,Dock.Right);row.Children.Add(choose);
   var caption=SText30((mirror?"镜像目录　":"备份目录　")+(dir==""?"未设置":dir));
   caption.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(caption);controls.Children.Add(row);
  }
  Location(false);Location(true);
  if(data.Mirror30!=""&&data.BackupFolder!=""&&eq(Path.GetPathRoot(data.Mirror30),Path.GetPathRoot(data.BackupFolder)))
   controls.Children.Add(SText30("两个位置在同一卷。建议将镜像设在另一块硬盘上。"));
  ServiceActions30(panel);
  var retention=SGroup30(panel,"版本保留与检查","每个工程按备份目录分别计数。超出数量时需手动确认，只移到同目录下的「待清理」，不会自动删除。");
  var amount=SButton30("保留 "+data.Keep30+" 份  ▾",()=>{});
  amount.Click+=(_,_)=>Menu(amount,["3","5","10","20","50"],val=>{data.Keep30=int.Parse(val);Save();DrawSettings30();});
  retention.Children.Add(SBar30(amount,SButton30("复核超出份数的备份",ReviewOld30),SButton30("立即校验全部",()=>_=RunServices30(true,true)),
    SButton30("查看备份",()=>VaultPage(null,null))));
 }
 void ReviewOld30(){
  if(worker30!=null){Say("请先停止后台任务。");return;}
  var list=Retention30();
  if(list.Count==0){Dialog("版本保留","暂时没有超出保留数量的工程备份。");return;}
  Dialog("核对待移出备份","以下副本将从书房记录移出并转移到「待清理」。可从该目录重新导入。",string.Join("\n",list.Select(c=>c.PathName)),"移到待清理",async()=>{
   await Busy("正在复核并移动",async ct=>{await Retire30(list,ct);return ()=>Say("已将指定旧副本移到待清理目录。");});
  });
 }
 void FolderView30(string folder){
  if(!Directory.Exists(folder))throw new DirectoryNotFoundException("目录不可用。");
  Process.Start(new ProcessStartInfo("explorer.exe"){ArgumentList={folder}});
 }
 void StartSettings30(StackPanel panel){
  var homeOptions=SGroup30(panel,"首页与安格尔","调整首页布局、角色互动和动效。隐私遮屏可使用 Ctrl + Shift + H。");
  Button modes=null;modes=SButton30("角色互动",()=>AngelMode40(modes));
  homeOptions.Children.Add(SBar30(SButton30("自定义首页",HomeSettings40,true),modes,SButton30("隐私遮屏",TogglePrivacy40)));
  var launch=SGroup30(panel,"启动目标","书房本身可独立使用。选择普通 REAPER 后可打开已有工程或新建空工程。要使用工作空间模板，请连接已有工作台。");
  launch.Children.Add(SText30(targetLabel+"　"+(launchRoot==""?data.Program30:launchRoot)));
  launch.Children.Add(SBar30(SButton30("选择 REAPER…",()=>PickTarget30("选择")),SButton30("连接已有工作台…",()=>PickTarget30("连接")),
    SButton30("断开关联",()=>PickTarget30("断开"))));
  launch.Children.Add(SCheck30("从书房打开工程后记录本地创作会话（仅统计已观察的活跃间隔）",data.SessionAfterOpen50,v=>{data.SessionAfterOpen50=v;if(!v)EndSession50();}));
  if(launchRoot!="")launch.Children.Add(SCheck30("启动时只读导入工作台近期记录",data.ImportRecent30,v=>{data.ImportRecent30=v;if(v){LoadHistory();RefreshList();}}));
  var artPanel=SGroup30(panel,"日夜与动效","轻量模式使用静态角色和简短过渡，静止模式关闭转场。");
  artPanel.Children.Add(SBar30(SButton30(night?"切到日间":"切到夜间",()=>{ChangeTheme(null,null);DrawSettings30();}),
   SButton30("完整",()=>SetMotion30("完整"),full),SButton30("轻量",()=>SetMotion30("轻量"),data.Motion=="轻量"),
   SButton30("省电",()=>SetMotion30("省电"),data.Motion=="省电"),SButton30("静止",()=>SetMotion30("静止"),data.Motion=="静止")));
  var info=SGroup30(panel,"彼岸书房   6.0",File.Exists(Path.Combine(appRoot45,"卸载彼岸书房.exe"))?
   "安装版。退出书房后运行同一版本的安装程序可修复，运行新版可更新。操作前请先导出个人数据。":
   "独立目录。迁移前请导出个人数据。更新携带版请把新版解压到新目录，再导入迁移包。");
  info.Children.Add(SBar30(SButton30("打开书房目录",()=>FolderView30(root)),SButton30("使用说明",()=>{
   var path=Path.Combine(appRoot45,"书房使用说明.md");Dialog("书房使用说明","彼岸书房 7.0",File.Exists(path)?File.ReadAllText(path):"请保留完整的发布目录。");
  }),SButton30("导出个人数据",ExportLibrary30)));
 }
 void SetMotion30(string mode){data.Motion=mode;UpdateMotion();UpdateVisual30();Save();DrawSettings30();}
}
