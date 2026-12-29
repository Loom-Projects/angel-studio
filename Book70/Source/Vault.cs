using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Angel;
public partial class Study {
 Action sheetAction;
 CancellationTokenSource copyJob;
 string destination="";
 void Dialog(string title,string summary,string body="",string accept="",Action action=null,bool input=false,bool folder=false){
  DismissMenu();sheetAction=action;
  BookMain.IsEnabled=LeftNav.IsEnabled=false;Sheet.Visibility=Visibility.Visible;
  SheetTitle.Text=title;SheetSummary.Text=summary;SheetText.Text=body;SheetText.Visibility=Vis(body!="");SheetText.ScrollToHome();
  Accept.Content=accept;Accept.Visibility=Vis(accept!="");Dismiss.Content=accept==""?"关闭":"取消";Dismiss.IsEnabled=true;
  SheetInput.MaxLength=160;SheetInput.Text="";SheetInput.Visibility=Vis(input);SheetLocation.Visibility=Vis(folder);
  SheetPath.Text=destination;SheetPath.ToolTip=destination;SheetBar.Visibility=Visibility.Collapsed;
  if(input)SheetInput.Focus();else Dismiss.Focus();
  Transition(Sheet);
 }
 void HideSheet(){
  Sheet.Visibility=Visibility.Collapsed;BookMain.IsEnabled=LeftNav.IsEnabled=true;sheetAction=null;
 }
 void DismissSheet(object s,RoutedEventArgs e){
  if(copyJob!=null){copyJob.Cancel();Dismiss.Content="正在停止…";Dismiss.IsEnabled=false;return;}
  HideSheet();
 }
 void ConfirmSheet(object s,RoutedEventArgs e){
  if(SheetInput.IsVisible&&string.IsNullOrWhiteSpace(SheetInput.Text)){SheetInput.Focus();return;}
  var action=sheetAction;HideSheet();action?.Invoke();
 }
 async Task Busy(string title,Func<CancellationToken,Task<Action>> task){
  if(copyJob!=null)return;
  copyJob=new();var ct=copyJob.Token;
  jobTitle60=title;var result60="完成检查";Log60("开始   ·   "+title);
  Dialog(title,"正在准备…");Dismiss.Content="取消";SheetBar.Visibility=Visibility.Visible;SheetBar.IsIndeterminate=true;
  Action finish=null;
  try{finish=await task(ct);}
  catch(OperationCanceledException){result60="已取消";finish=()=>Dialog("已取消","已经完成的副本会保留。原工程未被替换。");}
  catch(Exception ex){result60="未完成";Error40("后台操作",ex);finish=()=>Dialog("操作未完成",ex.GetBaseException().Message);}
  finally{copyJob.Dispose();copyJob=null;HideSheet();Log60(result60+"   ·   "+title);RefreshBell60();}
  finish?.Invoke();
 }
 string PickFolder(string title,string preferred){
  var d=new OpenFolderDialog{Title=title};
  if(Directory.Exists(preferred))d.InitialDirectory=preferred;
  if(d.ShowDialog(this)!=true)return null;
  try{SafeDestination(d.FolderName);return d.FolderName;}catch(Exception ex){MessageBox.Show(this,ex.Message,"彼岸书房");return null;}
 }
 void SetDestination(object s,RoutedEventArgs e){
  string folder=PickFolder("选择副本保存位置",destination);
  if(folder!=null){destination=folder;SheetPath.Text=destination;SheetPath.ToolTip=destination;}
 }
 void SnapshotClick(object s,RoutedEventArgs e)=>Prepare(Snapshot);
 void PackClick(object s,RoutedEventArgs e)=>Prepare(Full);
 void ReplaceLost(object s,RoutedEventArgs e){
  if(chosen is not Job j||j.Result?.Missing is not >0)return;
  var lost=j.Result.Lost.ToArray();
  Dialog("补选缺失素材","将为《"+j.Title+"》逐项选择同格式的本地文件。请先核对版本、长度和内容。只改新归档中的引用，原工程和原路径保持不变。",string.Join("\n",lost),"选择素材",()=>{
   var choices=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   foreach(var missing in lost){
    var ext=Path.GetExtension(missing);
    if(!MediaExtension(missing)){Say("暂不支持此媒体格式 · "+missing);return;}
    var dlg=new OpenFileDialog{Title=$"{choices.Count+1} / {lost.Length}   替代 {Path.GetFileName(missing)}",FileName=Path.GetFileName(missing),Filter="同格式媒体|*"+ext,InitialDirectory=j.Item.Dir};
    if(dlg.ShowDialog(this)!=true)return;
    choices[missing]=dlg.FileName;
   }
   Prepare(Full,j.Item,choices);
  });
 }
 async void Prepare(string kind,TrackFile only=null,IReadOnlyDictionary<string,string> substitutes=null){
  var entries=only==null?PickedJobs().Select(j=>j.Item).ToArray():new[]{only};if(entries.Length==0)return;
  destination=data.BackupFolder;
  if(!Directory.Exists(destination))destination=PickFolder("选择"+kind+"的保存位置",destination);
  if(destination==null)return;
  await Busy("检查"+kind+"内容",async ct=>{
   var plans=new List<Plan>();var skipped=new List<string>();
   for(int i=0;i<entries.Length;i++){
    ct.ThrowIfCancellationRequested();
    var x=entries[i];SheetSummary.Text=$"{i+1} / {entries.Length}   ·   {x.Title}";
    try{plans.Add(await PlanCopy(x,kind,ct,substitutes));}
    catch(Exception ex)when(ex is not OperationCanceledException){skipped.Add("跳过《"+x.Title+"》  "+ex.Message);}
   }
   ct.ThrowIfCancellationRequested();
   var lines=new List<string>(skipped);
   foreach(var p in plans){
    lines.Add($"\n◆ {p.Item.Title}   ·   {Bytes(p.Size)}");
    lines.Add(p.Item.FileName);
    if(substitutes!=null)foreach(var missing in p.Report.Lost)lines.Add("归档替代    "+missing+"\n      →  "+substitutes[missing]);
    foreach(var f in p.Media.Keys)lines.Add("    +  "+f);
   }
   var total=plans.Sum(p=>p.Size);
   bool complete=kind==Full;
   string summary=$"可创建 {plans.Count} 份，跳过 {skipped.Count} 份。预计读取 {Bytes(total)}。每份单独打包并校验。\n"+
    (complete?"收集所列媒体及可用的试听和封面。插件和内部音色库需另外保存。":"保存原始 RPP 和书房信息。媒体仍依赖原位置。")+
    " 原工程保留。";
   return ()=>Dialog("确认"+kind,summary,string.Join("\n",lines),plans.Count==0?"":"创建 "+plans.Count+" 份",()=>CreateCopies(plans),false,plans.Count>0);
  });
 }
 void RememberCopy(BookCopy copy){
  data.SavedCopies.RemoveAll(c=>eq(c.PathName,copy.PathName));data.SavedCopies.Add(copy);Save();
  Moment40(copy.Kind==Full?"archive":"backup",copy.Title);
 }
 async void CreateCopies(List<Plan> plans){
  string folder=destination;
  await Busy("正在创建副本",async ct=>{
   SafeDestination(folder);FreeSpace(folder,plans.Sum(p=>p.Size));
   data.BackupFolder=folder;Save();
   var results=new List<string>();int success=0;
   SheetBar.IsIndeterminate=false;
   long total=plans.Sum(p=>p.Size),done=0;
   for(int i=0;i<plans.Count;i++){
    ct.ThrowIfCancellationRequested();
    var p=plans[i];SheetSummary.Text=$"{i+1} / {plans.Count}   ·   {p.Item.Title}　正在复制并校验";
    long next=0;
    var progress=new Progress<long>(value=>{if(copyJob?.Token==ct)SheetBar.Value=Math.Min(99,value*100d/Math.Max(1,total));});
    try{
     var record=await Task.Run(()=>Build(p,folder,ct,n=>{
      done+=n;if(done>=next){next=done+4*1024*1024;((IProgress<long>)progress).Report(done);}
     }));
     RememberCopy(record);success++;results.Add("已校验　"+record.PathName);
     if(!Write())results.Add("副本已创建，书房索引保存失败。可稍后扫描目录重新收录。");
    }catch(Exception ex)when(ex is not OperationCanceledException){results.Add("未创建　"+p.Item.Title+"　"+ex.Message);}
   }
   return ()=>{SetProtection();if(success>0)EnterVault(null);else DrawJobs();Dialog("副本创建完成",$"{success} / {plans.Count} 份通过校验。",string.Join("\n",results));};
  });
 }
 List<BookCopy> nativeCopies=new();
 string scope="",kindFilter="";
 BookCopy currentCopy=>Copies.SelectedItem as BookCopy;
 int vaultSerial;
 static List<BookCopy> FindNative(string[] paths){
  var found=new Dictionary<string,BookCopy>(StringComparer.OrdinalIgnoreCase);
  foreach(var g in paths.GroupBy(Path.GetDirectoryName,StringComparer.OrdinalIgnoreCase)){
   string dir=g.Key;if(string.IsNullOrWhiteSpace(dir)||!LocalPath(dir))continue;
   var projects=g.ToDictionary(Path.GetFileNameWithoutExtension,s=>s,StringComparer.OrdinalIgnoreCase);
   foreach(string search in new[]{dir,Path.Combine(dir,"Backups"),Path.Combine(dir,"Backup"),Path.Combine(dir,"备份")}){
    try{
     if(!Directory.Exists(search)||File.GetAttributes(search).HasFlag(FileAttributes.ReparsePoint))continue;
     foreach(string f in Directory.EnumerateFiles(search,"*.rpp-bak",new EnumerationOptions{IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint|FileAttributes.Hidden|FileAttributes.System})){
      var fi=new FileInfo(f);string stem=Path.GetFileNameWithoutExtension(f);
      if(!projects.TryGetValue(stem,out string origin)){
       stem=Regex.Replace(stem,@"(?i)[ ._-]+\[?\d{4}[-_.]?\d\d[-_.]?\d\d[ _.-]+\d\d[-_.]?\d\d[-_.]?\d\d\]?$","");
       if(!projects.TryGetValue(stem,out origin))continue;
      }
      found[f]=new BookCopy{Kind="REAPER",Origin=origin,Title=Path.GetFileNameWithoutExtension(origin),PathName=f,Created=fi.LastWriteTimeUtc,SourceUtc=fi.LastWriteTimeUtc,Size=fi.Length,Online=true};
     }
    }catch(IOException){}catch(UnauthorizedAccessException){}
   }
  }
  return found.Values.ToList();
 }
 void VaultPage(object s,RoutedEventArgs e)=>EnterVault(null);
 void EnterVault(string origin){
  ShowPage(Vault,Storage,"render");scope=origin??"";kindFilter="";FindCopies.Clear();nativeCopies.Clear();
  Say("可拖入书房 ZIP   ·   自动查找工程目录与 Backup、Backups、备份中的 .rpp-bak");
  RefreshCopies(null,null);
 }
 async void RefreshCopies(object s,RoutedEventArgs e){
  int serial=++vaultSerial;
  foreach(var c in data.SavedCopies)c.Online=File.Exists(c.PathName);
  DrawVault();
  var paths=data.Items.Select(x=>x.FileName).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  try{
   var native=await Task.Run(()=>FindNative(paths));
   if(serial!=vaultSerial||activePage!=Vault)return;
   nativeCopies=native;DrawVault();
  }catch(Exception ex){Say("自动备份扫描不完整 · "+ex.Message);}
 }
 void DrawVault(){
  if(activePage!=Vault)return;
  var keep=currentCopy?.PathName;
  var all=data.SavedCopies.Concat(nativeCopies).OrderByDescending(c=>c.Created).ToList();
  var q=FindCopies.Text.Trim();
  var rows=all.Where(c=>(scope==""||eq(c.Origin,scope))&&(kindFilter==""||kindFilter==c.Kind)&&(c.Origin+" "+c.PathName).Contains(q,StringComparison.OrdinalIgnoreCase)).ToList();
  ScopeBtn.Visibility=Vis(scope!="");ScopeBtn.ToolTip=scope;
  KindBtn.Content=(kindFilter==""?"全部类型":kindFilter)+"  ▾";
  CopyHint.Visibility=Vis(q=="");Copies.ItemsSource=rows;Copies.SelectedItem=rows.FirstOrDefault(c=>eq(c.PathName,keep))??rows.FirstOrDefault();
  VaultMetrics.Text=$"{data.SavedCopies.Count} 份书房副本    ·    {nativeCopies.Count} 份 REAPER 备份    ·    在线 {Bytes(all.Where(c=>c.Online).Sum(c=>c.Size))}";
  Depot.Text=data.BackupFolder==""?"首次创建副本时选择保存目录":"默认目录    "+data.BackupFolder;Depot.ToolTip=Depot.Text;
  Count.Text=rows.Count+" / "+all.Count+" 份副本";NoCopies.Visibility=Vis(rows.Count==0);
  CopyChanged(null,null);
 }
 void CopyChanged(object s,SelectionChangedEventArgs e){
  var c=currentCopy;AboutCopies.Visibility=Vis(c==null);CopyPaper.Visibility=Vis(c!=null);if(c==null)return;
  CopyHeading.Text=c.Title;CopyFacts.Text=c.Kind+"   ·   "+c.Volume+"   ·   "+c.Status;
  CopyGuidance.Text=c.Kind==Full?$"已收集 {c.Media} 项媒体。恢复时校验内容并展开到新目录，插件和音色库仍需另备。":"只包含工程数据。恢复时将相对媒体路径指回原工程位置，请保留原素材。";
  OriginalPath.Text=c.Origin;StoredPath.Text=c.PathName;
  CopyCheck.Text=c.Failure!=""?c.Failure:c.Checked==default?"尚未校验":(c.Native?"结构与读取检查":"SHA-256 校验通过")+"   ·   "+c.Checked.ToString("yyyy.MM.dd HH:mm");
  CopyCheck.ToolTip=c.Digest;
  RestoreCopy.IsEnabled=c.Online&&c.Failure=="";
  VerifyCopy.IsEnabled=c.Online;Forget.Visibility=Vis(!c.Native);
 }
 void AllCopies(object s,RoutedEventArgs e){scope="";DrawVault();}
 void SearchCopies(object s,TextChangedEventArgs e)=>DrawVault();
 void KindMenu(object s,RoutedEventArgs e)=>Menu(KindBtn,["全部类型",Full,Snapshot,"REAPER"],v=>{kindFilter=v=="全部类型"?"":v;DrawVault();});
 void DepotPick(object s,RoutedEventArgs e){
  var path=PickFolder("选择默认归档与备份目录",data.BackupFolder);
  if(path==null)return;data.BackupFolder=path;Save();DrawVault();
 }
 void DepotScan(object s,RoutedEventArgs e){
  if(!Directory.Exists(data.BackupFolder)){DepotPick(null,null);if(!Directory.Exists(data.BackupFolder))return;}
  try{AddPackages(Directory.GetFiles(data.BackupFolder,"*.angel.zip"));}
  catch(Exception ex){Dialog("扫描失败",ex.Message);}
 }
 void ImportPack(object s,RoutedEventArgs e){
  var dlg=new OpenFileDialog{Title="选择书房生成的 ZIP",Filter="书房副本|*.zip",Multiselect=true};
  if(dlg.ShowDialog(this)==true)AddPackages(dlg.FileNames);
 }
 async void AddPackages(string[] paths){
  await Busy("校验并收录副本",async ct=>{
   var errors=new List<string>();int count=0;
   foreach(string f in paths.Distinct(StringComparer.OrdinalIgnoreCase)){
    ct.ThrowIfCancellationRequested();SheetSummary.Text=Path.GetFileName(f);
    try{
     var known=data.SavedCopies.FirstOrDefault(c=>eq(f,c.PathName));
     var c=await Task.Run(()=>Validate(f,known?.Digest,ct));
     RememberCopy(c);count++;
    }catch(Exception ex)when(ex is not OperationCanceledException){errors.Add(Path.GetFileName(f)+"　"+ex.Message);}
   }
   return ()=>{scope=kindFilter="";FindCopies.Clear();DrawVault();Dialog("扫描完成",$"已校验并收录 {count} 份，跳过 {errors.Count} 份。",string.Join("\n",errors));};
  });
 }
 async void VerifyClick(object s,RoutedEventArgs e){
  var c=currentCopy;if(c==null)return;
  await Busy("校验副本",async ct=>{
   SheetSummary.Text=c.PathName;
   try{
    if(c.Native){
     var r=await Scan(c.PathName,ct,Path.GetDirectoryName(c.Origin));ct.ThrowIfCancellationRequested();
     if(!r.Ok)throw new IOException(r.Error);
     c.Digest=await Task.Run(()=>{using var f=File.OpenRead(c.PathName);return FileDigest(f,ct);});c.Checked=DateTime.Now;c.Failure="";
    }else{
     var verified=await Task.Run(()=>Validate(c.PathName,c.Digest,ct));RememberCopy(verified);
    }
   }catch(Exception ex)when(ex is not OperationCanceledException){c.Failure=ex.Message;if(!c.Native)Save();}
   return ()=>{DrawVault();Say(c.Failure==""?"校验完成。":"校验失败 · "+c.Failure);};
  });
 }
 async void RestoreClick(object s,RoutedEventArgs e){
  var c=currentCopy;if(c==null)return;
  string folder=PickFolder("选择恢复位置，将在此处新建独立目录",null);if(folder==null)return;
  await Busy("正在恢复副本",async ct=>{
   SheetSummary.Text="正在检查文件并写入独立目录，保留原工程。";
   var recovered=await Task.Run(()=>Recover(c,folder,ct));
   return ()=>{
    var file=AddFile(recovered.PathName,true);var m=recovered.Details;
    if(file==null){Dialog("已恢复到磁盘",recovered.PathName);return;}
    file.Group=m.Group??"";file.Tags=m.Tags??"";file.Note=m.Note??"";file.Status="草稿";
    file.Space=profiles.FirstOrDefault(p=>p.id==m.Space)?.id??"";
    if(!string.IsNullOrEmpty(m.Cover))file.Cover=Path.Combine(file.Dir,m.Cover);
    if(!string.IsNullOrEmpty(m.Preview))file.Audio=Path.Combine(file.Dir,m.Preview);
    Save();Dialog("已恢复为独立工程","新副本已收录为草稿。"+(c.Kind==Full?"":"请核对原媒体是否仍然在线。"),file.FileName,"查看工程",()=>GoTo(file));
   };
  });
 }
 void LocateCopy(object s,RoutedEventArgs e){if(currentCopy!=null)Locate(currentCopy.PathName);}
 async void ShowManifest(object s,RoutedEventArgs e){
  var c=currentCopy;if(c==null)return;
  try{
   if(c.Native){var r=await Scan(c.PathName,default,Path.GetDirectoryName(c.Origin));Dialog("备份内容",r.Ok?r.Short:r.Error,string.Join("\n",r.Files));}
   else{
    using var z=ZipFile.OpenRead(c.PathName);var m=ReadManifest(z);
    Dialog("归档清单",$"{m.Files.Count} 个文件　·　展开后 {Bytes(m.Files.Sum(f=>f.Length))}",string.Join("\n",m.Files.Select(p=>p.Name+"    "+Bytes(p.Length)))+"\n\nSHA-256\n"+c.Digest);
   }
  }catch(Exception ex){Dialog("无法读取清单",ex.Message);}
 }
 void ForgetClick(object s,RoutedEventArgs e){
  var c=currentCopy;if(c==null||c.Native)return;
  Dialog("移出副本记录","只移除书房中的记录。磁盘上的 ZIP 将保留，之后可重新导入。",c.PathName,"移出记录",()=>{data.SavedCopies.Remove(c);Save();DrawVault();});
 }
}
