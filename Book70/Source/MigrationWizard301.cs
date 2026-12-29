// 3.0.1 设置页内的迁移向导。预检、分组与确认三步共享临时对象，退出即放弃，不调用 Save。
// 只有最后的确认按钮会触发 Install301。结果页与设置页复用同一个回退入口。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Angel;
public partial class Study {
 bool CanUndo301()=>Guid.TryParseExact(data.MigrationKey301,"N",out _)&&
  File.Exists(Path.Combine(Name301(data.MigrationKey301),"manifest.json"));
 void ExitWizard301(){
  section30=1;SettingsPage(null,null);
 }
 // 文件对话框和自动化测试走同一个后续流程。只在 Busy 正常完成后显示下一步，取消不保存预览。
 async Task<Migration301> StartWizard301(string source){
  if(worker30!=null||scanning||copyJob!=null){Say("当前检查尚未结束，请稍后再试。");return null;}
  Migration301 plan=null;
  await Busy("正在检查书房与工程",async ct=>{
   SheetSummary.Text="核对索引和附属文件，逐个读取本机工程。不会打开音乐工作站或写入素材。";
   var pending=await Task.Run(()=>Preflight301(source,ct),ct);
   pending.Review=await Inspect301(pending.Preview,ct);
   ct.ThrowIfCancellationRequested();
   return ()=>{plan=pending;Wizard301(plan,0);};
  });
  return plan;
 }
 // 设置页的状态栏复用 SText30。不要使用 SCheck30，它会保存当前库，而迁移前的勾选只能留在内存中。
 FrameworkElement ExtraPick301(Extra301 extra){
  var row=new DockPanel{Margin=new Thickness(0,3,0,4)};
  var pick=new CheckBox{Content=extra.Name,IsEnabled=extra.Available,IsChecked=extra.Selected,
   Padding=new Thickness(8,0,0,0),Width=157,VerticalAlignment=VerticalAlignment.Center,ToolTip=extra.PathName};
  pick.SetResourceReference(StyleProperty,"pickStyle");
  pick.Click+=(_,_)=>extra.Selected=pick.IsChecked==true;
  DockPanel.SetDock(pick,Dock.Left);row.Children.Add(pick);
  var info=SText30(extra.Info);info.Margin=new Thickness(0,3,0,3);row.Children.Add(info);
  return row;
 }
 // 首尾固定，内容区独立滚动。小窗口仍能点到确认、取消和上一步。
 void Wizard301(Migration301 plan,int step){
  if(step<0||step>3)throw new ArgumentOutOfRangeException(nameof(step));
  var stats=plan.Review;
  Go30(SettingsRoot,SettingsNav,step==3?"检查仅覆盖工程中可识别的路径，未加载插件。":"尚未更改当前书房。离开此页会放弃本次预览。");
  SettingsRoot.Children.Clear();status30=null;serviceButton30=null;
  var outer=new DockPanel();SettingsRoot.Children.Add(outer);
  var head=new StackPanel{Margin=new Thickness(0,2,0,10)};
  DockPanel.SetDock(head,Dock.Top);outer.Children.Add(head);
  var title=new DockPanel();
  var heading=new TextBlock{Text=step==3?"迁移健康报告":"书房迁移",FontWeight=FontWeights.SemiBold,FontSize=24,VerticalAlignment=VerticalAlignment.Center};
  DockPanel.SetDock(heading,Dock.Left);title.Children.Add(heading);
  var steps=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
  string[] labels={"检查数据","智能分组","确认导入","健康报告"};
  for(int i=0;i<labels.Length;i++){
   var label=new TextBlock{Text=$"0{i+1}   {labels[i]}",Margin=new Thickness(17,9,0,4),FontSize=13,FontWeight=i==step?FontWeights.SemiBold:FontWeights.Normal};
   label.SetResourceReference(ForegroundProperty,i==step?"coral":i<step?"ink":"sub");steps.Children.Add(label);
  }
  title.Children.Add(steps);head.Children.Add(title);
  var note=SText30(step switch{
   0=>"请核对来源和随索引带入的资料。工程、音频和原有备份包保留在原位置。",
   1=>"只为未分组的工程提供建议。可以逐条勾选、批量采用，或不选任何项继续。",
   2=>"请在替换当前书房前核对以下内容。导入后可从「设置 → 迁移与恢复」回退。",
   _=>plan.Source==null?"已按当前工程路径重新检查。":$"迁移已完成，已应用 {plan.Applied} 条分组建议。自动任务暂停，启动目标需重新选择。"
  });
  note.Margin=new Thickness(0,9,0,0);head.Children.Add(note);
  var actions=new DockPanel{Margin=new Thickness(0,10,0,3)};
  DockPanel.SetDock(actions,Dock.Bottom);outer.Children.Add(actions);
  Button Action(string name,string text,Action click,bool primary=false){
   var b=SButton30(text,click,primary);b.Name=name;return b;
  }
  var cancel=Action("EndMigration301",step==3?"返回设置":"取消",ExitWizard301);
  DockPanel.SetDock(cancel,Dock.Left);actions.Children.Add(cancel);
  var right=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};actions.Children.Add(right);
  if(step==3){
   if(CanUndo301())right.Children.Add(Action("UndoMigration301","回到迁移前",AskUndo301));
   right.Children.Add(Action("ToLibrary301","打开工程库",()=>LibraryPage(SettingsNav,null)));
   right.Children.Add(Action("ToOrganizer301","查看工程整理",()=>OrganizerPage(null,null),true));
   outer.Children.Add(Health301(stats));return;
  }
  if(step>0)right.Children.Add(Action("PreviousMigration301","上一步",()=>Wizard301(plan,step-1)));
  if(step==2)right.Children.Add(Action("ApplyMigration301","确认导入",()=>_=FinishWizard301(plan),true));
  else right.Children.Add(Action("NextMigration301",step==0?"下一步 · 智能分组":"下一步 · 核对",()=>Wizard301(plan,step+1),true));
  if(step==1){outer.Children.Add(Classification301(stats));return;}
  var panel=new StackPanel{Margin=new Thickness(0,1,9,0)};
  outer.Children.Add(new ScrollViewer{Content=panel,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  var countBox=SGroup30(panel,step==0?"数据来源":"导入明细",plan.Source);
  var chips=new System.Windows.Controls.Primitives.UniformGrid{Columns=4,Margin=new Thickness(0,3,0,3)};
  foreach(var pair in new[]{("工程记录",stats.Count),("可读取",stats.Online),("缺少素材",stats.MissingProjects),("离线或异常",stats.Offline+stats.Errors)}){
   var col=new StackPanel();col.Children.Add(SText30(pair.Item1));
   var num=SText30(pair.Item2.ToString(),"section");num.FontSize=22;
   if(pair.Item2>0&&(pair.Item1=="缺少素材"||pair.Item1=="离线或异常"))num.SetResourceReference(ForegroundProperty,"gold");
   col.Children.Add(num);chips.Children.Add(col);
  }
  countBox.Children.Add(chips);
  countBox.Children.Add(SText30($"{plan.Preview.Ideas.Count} 条灵感     /     {plan.Assets} 个随包附件     /     {stats.Eligible} 条分组建议"));
  if(step==0){
   var side=SGroup30(panel,"附属数据",plan.History==null?
    "只有选择旧书房的 projects.json 时才会检查同目录中的历史索引与搜索记录。":"只从索引所在目录读取。缺失或不可用的附属文件可以跳过。");
   if(plan.History!=null){
    side.Children.Add(ExtraPick301(plan.History));side.Children.Add(ExtraPick301(plan.Cache));
   }
   if(stats.Affected>0)panel.Children.Add(SText30("导入会保留离线和缺少素材的记录。完成后可查看每份工程的检查结果。"));
  }else{
   var extra=new[]{plan.History,plan.Cache}.Where(x=>x?.Selected==true).Select(x=>x.Name).ToArray();
   var details=SGroup30(panel,"将要更改的内容");
   details.Children.Add(SText30($"工程 {data.Items.Count} → {stats.Count}    ·    灵感 {data.Ideas.Count} → {plan.Preview.Ideas.Count}    ·    新增分组标记 {stats.Selected} 项"));
   details.Children.Add(SText30("附属数据　"+(extra.Length==0?"无":string.Join("、",extra))));
   details.Children.Add(SText30("本次替换当前索引，不合并两套资料。原索引、旧版备份和搜索记录会一起存入本机回退点。导入后暂停目录关注和自动备份，断开外部启动目标。"));
   var sample=SGroup30(panel,"工程路径",stats.Count>30?"显示前 30 条。全部工程可在上一步核对。":"");
   foreach(var item in plan.Preview.Items.Take(30))sample.Children.Add(SText30(item.FileName));
  }
 }
 async Task FinishWizard301(Migration301 plan){
  if(worker30!=null||scanning||copyJob!=null){Say("请等待当前任务结束再确认。");return;}
  await Busy("正在复核迁移数据",async ct=>{
   var incoming=await Task.Run(()=>Prepare301(plan,ct),ct);
   // ZIP 预览时附件还没展开；落盘后应按新路径检查。保留首次预览的选择用于实际分组。
   var checkedReport=await Inspect301(incoming.Book,ct);
   ct.ThrowIfCancellationRequested();
   return ()=>{
    try{
     plan.Applied=ApplyGroups301(plan.Review,incoming.Book);
     if(plan.Applied!=plan.Review.Selected)throw new IOException("工程分组已变动，请重新预览。");
     Install301(incoming,false);plan.Review=checkedReport;Wizard301(plan,3);
    }catch(Exception ex){Dialog("未能完成导入",ex.GetBaseException().Message);}
   };
  });
 }
 async Task CurrentReport301(){
  if(worker30!=null){Say("请稍候，正在核对工程。");return;}
  var book=CopyData30(data);
  await Busy("重新检查工程",async ct=>{
   var report=await Inspect301(book,ct);
   return ()=>Wizard301(new(){Preview=book,Review=report},3);
  });
 }
 void AskUndo301(){
  if(worker30!=null||copyJob!=null||scanning){Say("请等待检查结束再回退。");return;}
  var prior=ReadCheckpoint301(data.MigrationKey301);
  Dialog("回到迁移前",$"将恢复 {prior.Book.Items.Count} 个工程、{prior.Book.Ideas.Count} 条灵感及迁移前的附属数据。",
   "当前书房也会先留存副本。不会移动工程、素材或后来创建的附件。回退后自动任务仍暂停，外部启动目标需重新选择。","确认回退",()=>{
    try{Install301(prior,true);ExitWizard301();Say("已恢复迁移前的书房。");}
    catch(Exception ex){Dialog("未能回退",ex.GetBaseException().Message);}
   });
 }
}
