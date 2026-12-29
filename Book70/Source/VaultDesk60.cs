// 增量与救援界面。入口 Rescue60。资料先预览再确认，密码只存在当前输入框与本次任务闭包。
// 扫描、加密、回读、恢复都通过 Busy 显示进度并接受取消。没有覆盖现有工程、导入当前库或自动删档的入口。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace Angel;
public sealed partial class ShelfData {
 public DateTime LastVersionDrill60{get;set;}
 public string LastDrillKey60{get;set;}="";
}
public partial class Study {
 static PasswordBox VaultPassword60(string hint){
  var p=new PasswordBox{ToolTip=hint,MaxLength=240,Padding=new Thickness(9,7,9,7),Margin=new Thickness(0,0,10,8),MinHeight=34};
  p.SetResourceReference(Control.ForegroundProperty,"ink");p.SetResourceReference(Control.BackgroundProperty,"panel");return p;
 }
 static CheckBox ChoiceVault60(string label,bool value){
  var c=new CheckBox{Content=label,IsChecked=value,Margin=new Thickness(0,5,9,8),Padding=new Thickness(7,0,0,0),FontSize=14};
  c.SetResourceReference(StyleProperty,"pickStyle");return c;
 }
 static string GetSecret60(PasswordBox input,PasswordBox confirm,bool creating){
  string s=input.Password,verify=confirm.Password;
  input.Clear();confirm.Clear();
  RequireVault60(s==""||s.Trim().Length>=10,"请输入至少 10 位非空口令。");
  if(creating)RequireVault60(s==verify,"两次输入的口令不一致。");
  return s;
 }
 static string WhenDrill60(ShelfData book,Generation60 gen){
  bool valid=gen.Id==book.LastDrillKey60&&book.LastVersionDrill60<=DateTime.Now&&book.LastVersionDrill60>DateTime.Now.AddDays(-30);
  return valid?"已演练  "+book.LastVersionDrill60.ToString("MM.dd HH:mm"):"建议恢复演练";
 }
 void Rescue60(){
  Panel45("增量与救援","每次操作单独输入口令。恢复只在新目录或新分库完成，不覆盖书房和原工程。");
  var header=Head40(SettingsRoot,"增量与救援",SButton30("迁移检查",Portability60),SButton30("常规备份",()=>VaultPage(null,null)),SButton30("多书房",Rooms45));
  var grid=Split40(1.08,1);header.Children.Add(grid);
  var scrollLeft=new StackPanel();var right=new StackPanel();
  Side40(grid,Scroll40(scrollLeft),0);Side40(grid,Scroll40(right),1);
  var owner=data;var track=ChosenBackup60();
  var card=SGroup30(scrollLeft,"工程增量仓","跨代按内容复用媒体。保留原始工程和相对路径的可移植副本。缺失媒体与嵌套工程须先处理。");
  string store=owner.VaultPath60??"";
  var location=SText30(store==""?"尚未选择文件夹":store);
  card.Children.Add(location);
  var keep=SButton30(Math.Clamp(owner.VaultKeep60,1,120)+" 代  ▾",null);
  keep.ToolTip="新提交时保留最近若干代，旧代移到旧代区，不会被删除。";
  keep.Click+=(_,_)=>Menu(keep,["1","3","5","10","20","50","120"],v=>{owner.VaultKeep60=int.Parse(v);keep.Content=v+" 代  ▾";Save();});
  card.Children.Add(SBar30(SButton30("选择增量仓",()=>{
   var folder=PickFolder("选择现有彼岸增量仓，或选择存放它的上一级目录",store);
   if(folder==null)return;
   store=eq(Path.GetFileName(folder),Pool60)?folder:Path.Combine(folder,Pool60);
   // 换仓后连同上次演练标记一起清空，避免对新仓显示前一个位置的通过时间。
   owner.LastVersionDrill60=default;owner.LastDrillKey60="";
   owner.VaultPath60=store;owner.VerifyVault60=owner.AutoSample70=false;owner.CheckedVault60=owner.LastSample70=default;owner.VaultAlert60=checkResult60="";Save();Rescue60();
  }),keep,SButton30("打开目录",()=>{
   if(!Directory.Exists(store)){Say("提交首个备份后即可打开目录。");return;}
   SafeDestination(store);FolderView30(store);
  })));
  var weekly=ChoiceVault60("每周回读全部代次并提示演练",owner.VerifyVault60);
  weekly.ToolTip="仅适用于未加密仓。启动书房时及每隔 30 分钟检查是否到期。暂停后台任务时不运行。";
  weekly.Click+=(_,_)=>{
   if(weekly.IsChecked==true){
    try{
     RequireVault60(!string.IsNullOrEmpty(store),"请先选择增量仓并完成一次备份。");
     using var key=Unlock60(store,"");
    }catch{weekly.IsChecked=false;Say("请先选择已创建的未加密仓。加密仓请手动输入口令核验。");return;}
   }
   owner.VerifyVault60=weekly.IsChecked==true;if(owner.VerifyVault60)owner.AutoSample70=false;nextCheck60=default;Save();
   if(owner.VerifyVault60){if(Write())_=AutoCheckPool60();}else backgroundVault60?.Cancel();
  };
  card.Children.Add(weekly);
  var warning=checkOwner60==owner&&checkResult60!=""?checkResult60:owner.VaultAlert60;
  if(!string.IsNullOrEmpty(warning))card.Children.Add(SText30(warning));
  if(owner.Paused30)card.Children.Add(SText30("后台任务已暂停，仍可手动核验。"));
  card.Children.Add(SBar30(SButton30("备份演练",SafeDesk70),SButton30("离线同步",SyncDesk70),SButton30("便携更新",UpdateDesk70)));
  var scope=SGroup30(scrollLeft,track?.CardTitle30??"尚未收录工程",track?.FileName??"可先恢复已有的代次或书房。");
  bool batch=false;
  var all=ChoiceVault60("全部工程",false);all.Click+=(_,_)=>batch=all.IsChecked==true;
  var include=ChoiceVault60("另含试听与附件",false);
  scope.Children.Add(SBar30(ProjectSelector60(Rescue60),all,include));
  var buttonRow=SBar30();scope.Children.Add(buttonRow);
  var secret=SGroup30(right,"本次口令","两栏留空使用明文。启用加密请使用至少 10 位口令。遗忘后无法找回。已有仓、核验或恢复只填第一栏。");
  var password=VaultPassword60("本次口令，留空使用明文");var confirm=VaultPassword60("首次建立加密仓或导出加密救援包时重复输入");
  secret.Children.Add(Labeled40("口令    /    可选",password));secret.Children.Add(Labeled40("新建时再次输入",confirm));
  var restoreDestination=ChoiceVault60("恢复到新的独立分库",true);
  var backup=SGroup30(right,"整库救援包",$"当前书房    {owner.Items.Count} 份工程记录   ·   {owner.Ideas.Count} 条灵感\n保存个人设置、历史与重做、书架、封面、录音和库内附件。外部工程与媒体另做增量备份。");
  backup.Children.Add(restoreDestination);
  backup.Children.Add(SBar30(SButton30("导出整库",()=>{
   if(worker30!=null||copyJob!=null||scanning||live50!=null){Say("请先结束会话并等待当前任务完成。");return;}
   var file=new SaveFileDialog{Title="导出当前书房的救援包",Filter="书房救援包|*.angelroom",FileName="书房救援-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".angelroom"};
   if(file.ShowDialog(this)!=true)return;
   RequireVault60(eq(Path.GetExtension(file.FileName),".angelroom")&&!File.Exists(file.FileName),"请使用新的 .angelroom 文件名。");
   SafeDestination(Path.GetDirectoryName(file.FileName));
   string pass=GetSecret60(password,confirm,true);
   if(!File.Exists(library))Save();
   RequireVault60(Write(),"当前书房未保存，请先核对索引。");
   var captured=SnapshotRoom60(LibraryDir30,db45);_=PlanPackage(captured,file.FileName,pass);
  },true),SButton30("恢复到新书房",()=>{
   var dialog=new OpenFileDialog{Title="选择可信的本机救援包",Filter="书房救援包|*.angelroom"};
   if(dialog.ShowDialog(this)==true)_=SelectRoom(dialog.FileName,GetSecret60(password,confirm,false));
  })));
  backup.Children.Add(SText30("恢复到新目录可独立留存，也可直接创建一个独立分库。恢复后停用原机启动路径、自动任务与共享。"));
  var history=new StackPanel();scrollLeft.Children.Add(history);
  history.Children.Add(SText30("加载代次后可以查看差异、恢复到新文件夹，或进行恢复演练。超过保留数量的版本进入旧代区，不自动删除。"));
  void NeedStore(){
   RequireVault60(!string.IsNullOrWhiteSpace(store)&&LocalPath(store)&&eq(Path.GetFileName(store),Pool60),"请先选择增量仓。");
   RequireVault60(backgroundVault60==null,"后台回读尚未结束，请稍后再试。");
  }
  buttonRow.Children.Add(SButton30("预览增量",()=>{
   NeedStore();var tracks=batch?owner.Items.ToArray():track==null?Array.Empty<TrackFile>():[track];
   RequireVault60(tracks.Length>0,"请先收录工程。");
   string pass=GetSecret60(password,confirm,!Directory.Exists(store));var saveExtras=include.IsChecked==true;
   _=Propose(tracks,pass,saveExtras);
  },true));
  buttonRow.Children.Add(SButton30("查看代次",()=>{NeedStore();_=ListGenerations(GetSecret60(password,confirm,false));}));
  buttonRow.Children.Add(SButton30("核验全部",()=>{NeedStore();_=InspectPool(GetSecret60(password,confirm,false));}));
  async Task PlanPackage(RoomSeed60 seed,string target,string pass){
   await Busy("清点书房资料",async ct=>{
    var p=await PlanRoom60(seed,ct,ProgressLine50(ct));
    return ()=>Dialog("导出救援包",$"{p.List.Files.Count} 份逻辑文件    ·    {Bytes(p.List.Size)}    ·    {p.List.Actions} 条操作历史\n"+
     (pass==""?"未加密，含个人路径与备注。":"加密保存，口令不会随包保存。")+"\n仅当前书房，不含其他分库、可再生缓存、程序或库外文件。",
     target+"\n\n"+string.Join("\n",p.List.Files.Take(150).Select(r=>r.Name)),"确认导出",()=>_=SavePackage(p,target,pass));
   });
  }
  async Task SavePackage(RoomPlan60 p,string target,string pass){
   await Busy("写入并回读救援包",async ct=>{
    var notify=ProgressLine50(ct);await Task.Run(()=>SaveRoom60(p,target,pass,ct,notify),ct);
    return ()=>Dialog("救援包保存成功","已逐文件回读核验。请另存一份到独立磁盘。",target);
   });
  }
  async Task SelectRoom(string source,string pass){
   await Busy("读取救援清单",async ct=>{
    var info=await Task.Run(()=>ReadRoomInfo60(source,pass),ct);ct.ThrowIfCancellationRequested();
    return ()=>Dialog("救援包预览",$"{info.Created.ToLocalTime():yyyy.MM.dd HH:mm}   ·   {info.Tracks} 份工程记录    {info.Notes} 条灵感    {info.Actions} 条操作历史\n"+
     $"{info.Files.Count} 份逻辑文件    {Bytes(info.Size)}。仅恢复自己信任的备份。恢复结果为明文副本，当前书房保持不变。",
     source+"\n\n"+string.Join("\n",info.Files.Take(150).Select(p=>p.Name)),restoreDestination.IsChecked==true?"恢复到新分库":"选择外部目录",()=>{
      // 预览确认后只采用界面明确指定的模式，恢复不会替换当前库。
      if(restoreDestination.IsChecked==true){_=ExtractPackage(source,pass,info,null,true);return;}
      var folder=PickFolder("在此处生成新的恢复目录","");if(folder!=null)_=ExtractPackage(source,pass,info,folder,false);
     });
   });
  }
  async Task ExtractPackage(string source,string pass,RoomList60 plan,string folder,bool asRoom){
   await Busy("恢复资料并验证操作历史",async ct=>{
    var notify=ProgressLine50(ct);
    var path=await Task.Run(()=>RestoreRoom60(source,pass,plan,folder,asRoom,ct,notify),ct);
    return ()=>Dialog("已恢复到新书房",asRoom?"可从多书房列表进入恢复的分库。":"保留此目录中的 Library，可在空白便携版目录中随程序使用。",path,asRoom?"查看分库":"打开目录",()=>{if(asRoom)Rooms45();else FolderView30(path);});
   });
  }
  async Task Propose(TrackFile[] items,string pass,bool extra){
   await Busy("计算增量及空间",async ct=>{
    var notify=ProgressLine50(ct);
    var proposal=await Task.Run(()=>Propose60(items,store,pass,extra,ct,notify),ct);
    string summary=$"{proposal.Generation.Summary}\n复用对象 {proposal.Reused} 个    含余量预计新增 {Bytes(proposal.Bytes)}    可用 {Bytes(proposal.Route.Free)}\n"+
     (pass==""?"明文仓，含本机文件路径。":"加密仓，口令不会保存。")+$"保留最新 {Math.Clamp(owner.VaultKeep60,1,120)} 代，较早版本转入旧代区。";
    return ()=>Dialog("确认增量备份",summary,store+"\n\n"+proposal.Diff+"\n\n"+MoveDetails50(proposal.Route),"确认写入",()=>_=SaveVersion(proposal,pass));
   });
  }
  async Task SaveVersion(Proposal60 plan,string pass){
   await Busy("写入增量并复核内容",async ct=>{
    var notify=ProgressLine50(ct);
    await Task.Run(()=>CommitVersion60(plan,pass,Math.Clamp(owner.VaultKeep60,1,120),ct,notify),ct);
    return ()=>{checkOwner60=owner;owner.VaultAlert60=checkResult60="新代已保存，建议恢复演练。";Save();Rescue60();Say("新增一代，已逐项核对备份内容。");};
   });
  }
  async Task InspectPool(string pass){
   await Busy("验证所有代次，包括旧代",async ct=>{
    var notify=ProgressLine50(ct);var result=await Task.Run(()=>CheckPool60(store,pass,ct,notify,owner.LastDrillKey60,owner.LastVersionDrill60),ct);
    return ()=>{owner.VaultAlert60=checkResult60=result;checkOwner60=owner;owner.CheckedVault60=DateTime.Now;Save();Rescue60();Say(result);};
   });
  }
  async Task ListGenerations(string pass){
   await Busy("读取增量清单",async ct=>{
    var items=await Task.Run(()=>{using var seal=Unlock60(store,pass);return Generations60(store,seal,ct);},ct);
    return ()=>ShowGenerations(items);
   });
  }
  void ShowGenerations(List<PoolItem60> items){
   history.Children.Clear();int index=0;
   if(items.Count==0){history.Children.Add(SText30("尚无完整的代次。"));return;}
   var active=items.Count(i=>!i.Retired);
   history.Children.Add(SText30($"存档 {active} 代    旧代 {items.Count-active} 代。恢复加密仓时请在右侧重新输入口令。"));
   void Add(){
    foreach(var current in items.Skip(index).Take(10)){
     var g=current.Index;
     var row=SGroup30(history,(current.Retired?"旧代   ":"")+Path.GetFileNameWithoutExtension(g.Files.First(x=>x.Links!=null).Source),
      g.Summary+"\n"+WhenDrill60(owner,g));
     row.Children.Add(SBar30(SButton30("查看差异",()=>Dialog("备份差异",g.Summary,Delta60(g,Previous60(items,g))+"\n\n"+
      string.Join("\n",g.Files.Take(100).Select(p=>p.Relative+"    "+Bytes(p.Size))))),
      SButton30("恢复与演练",()=>{
       var folder=PickFolder("选择新副本的上一级目录","");
       if(folder==null)return;
       var pass=GetSecret60(password,confirm,false);
       Dialog("确认恢复",g.Summary,"将建立全新的明文目录。Projects 内为重新关联的便携版，Originals 是保留原路径的原始 RPP。\n恢复后检查媒体闭合，不启动工作台。请自行核实插件和音色库。\n\n"+folder,
        "生成副本并演练",()=>_=ExtractVersion(g,pass,folder));
      },true)));
    }
    index+=10;if(index<items.Count){var more=SButton30("更多代次",null);more.Click+=(_,_)=>{history.Children.Remove(more);Add();};history.Children.Add(more);}
   }
   Add();history.BringIntoView();
  }
  async Task ExtractVersion(Generation60 g,string pass,string parent){
   await Busy("生成新目录并核对媒体引用",async ct=>{
    var notify=ProgressLine50(ct);
    var path=await Task.Run(()=>RestoreGeneration60(store,pass,g,parent,ct,notify),ct);
    return ()=>{
     owner.LastDrillKey60=g.Id;owner.LastVersionDrill60=DateTime.Now;owner.VaultAlert60=checkResult60="已演练    "+g.Summary;checkOwner60=owner;Save();Rescue60();
     Dialog("恢复演练通过","文件摘要和便携工程的引用均已核验。请在目标机使用 Projects 目录中的工程。",path,"打开目录",()=>FolderView30(path));
    };
   });
  }
 }
}
