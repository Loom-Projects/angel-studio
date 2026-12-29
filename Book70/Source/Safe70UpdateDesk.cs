// 设置页的差量预览。目标是另一个已关闭的便携书房，当前正在运行的程序须用独立更新器处理。
// 用户明确选择本机差量包，读取同名 SHA-256 回执后还要确认来源；不会运行包内程序。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace Angel;
public partial class Study {
 void UpdateDesk70()=>DrawUpdate70("","",false,null);
 // review 绑定目录、包和所选更新方式。更改输入就抛弃预览，执行时还需独立校验文件。
 // 默认并存以隔离新旧程序。程序资源和个人 Library 始终分开处理，不能直接整目录解包。
 void DrawUpdate70(string folder,string package,bool inplace,PortableSafe70.Review review){
  var (left,right)=SafePanels70("便携更新","只更新可核验的便携程序。安装版使用安装器。更新当前运行副本时请先关闭书房，再运行独立更新器。",
   SButton30("备份演练",SafeDesk70),SButton30("离线同步",SyncDesk70));
  var source=SGroup30(left,"01   选择便携程序","请选择另一份完整便携版的文件夹，内含彼岸书房.exe。");
  source.Children.Add(SButton30("选择程序目录",()=>{
   var dir=PickFolder("选择未运行的便携版目录",folder);if(dir!=null)DrawUpdate70(dir,package,inplace,null);
  }));
  if(folder!="")source.Children.Add(SText30(folder));
  var selected=SGroup30(left,"02   离线差量包","请将 .angelpatch 文件和同名 .sha256 摘要放在一起。");
  selected.Children.Add(SButton30("选择更新包",()=>{
   var pick=new OpenFileDialog{Title="选择可信来源的便携更新包",Filter="书房更新包|*.angelpatch"};
   if(pick.ShowDialog(this)==true)DrawUpdate70(folder,pick.FileName,inplace,null);
  }));
  if(package!="")selected.Children.Add(SText30(package));
  var settings=SGroup30(left,"03   版本安排");
  var swap=ChoiceVault60("保留旧版后原地升级",inplace);
  swap.Click+=(_,_)=>DrawUpdate70(folder,package,swap.IsChecked==true,null);
  settings.Children.Add(swap);
  settings.Children.Add(SText30(inplace?"重建新版及 Library。原版连同资料保留在同级目录，切换失败会尝试复原。":"默认并存。新版放在同级新目录，首次启动为空库，旧版资料保持原样。"));
  settings.Children.Add(SButton30("检查更新包",()=>{
   RequireVault60(folder!=""&&package!="","请先选择目录及差量包。");_=Preview();
  },true));
  if(review==null){
   SGroup30(right,"版本核对","预览会读取程序目录并逐文件检查基线，不启动应用。个人修改过的程序组件无法直接应用差量包，请另取干净的便携版。");
   SGroup30(right,"请先核对发布来源","同名摘要可发现传输错误，不能证明身份。请将预览中的完整 SHA-256 与可信渠道提供的摘要比对。");
   SGroup30(right,"回到旧版","保留旧版及其 Library。在确认新版本可用之前不要删除。不要用旧软件写入新版索引。");
   return;
  }
  var summary=SGroup30(right,"更新预览    "+review.Before+"  →  "+review.After);
  Metric70(summary,"组件差异",review.Changed+" 项");
  Metric70(summary,"个人资料",review.Personal.Count+" 份");
  Metric70(summary,"重建空间",Bytes(review.Required));
  summary.Children.Add(SText30("SHA-256    "+review.Hash));
  var trust=ChoiceVault60("已核对来源及完整摘要",false);summary.Children.Add(trust);
  summary.Children.Add(SButton30(inplace?"复核原地更新":"复核并存版",()=>{
   RequireVault60(trust.IsChecked==true,"请先与可信渠道核对发布者和摘要。");
   Dialog("确认便携更新",inplace?"当前选择的目录会切换到新版。旧版和原资料保留在同级新目录。":"将在同级目录新建空白便携版，原来的资料保持原样。",
    folder+"\n\n"+package+"\n\n"+review.Hash,"确认重建",()=>_=Apply(review));
  },true));
  var changed=SGroup30(right,"变动清单");
  var changes=review.Files.Where(e=>e.Old!=e.New).ToList();
  int first=0;
  void More(){
   foreach(var file in changes.Skip(first).Take(30))
    changed.Children.Add(SText30((file.New=="-"?"移除":file.Old=="-"?"新增":"更新")+"    "+file.Name));
   first+=30;if(first<changes.Count){var more=SButton30("更多",null);more.Click+=(_,_)=>{changed.Children.Remove(more);More();};changed.Children.Add(more);}
  }
  More();
  async Task Preview()=>await Busy("检验基线及差量包",async ct=>{
   var report=ProgressLine50(ct);
   var plan=await Task.Run(()=>PortableSafe70.Inspect(folder,package,inplace,ct,report),ct);
   return ()=>DrawUpdate70(folder,package,inplace,plan);
  });
  async Task Apply(PortableSafe70.Review plan)=>await Busy("重建及复核便携版",async ct=>{
   var report=ProgressLine50(ct);var ready=await Task.Run(()=>PortableSafe70.Publish(plan,ct,report),ct);
   return ()=>{UpdateDesk70();Dialog("便携版已就绪",$"已复核 {ready.Count} 份程序文件与 {ready.Personal} 份个人资料。",
    "新版    "+ready.Current+"\n原版    "+ready.Previous,"查看目录",()=>FolderView30(ready.Current));};
  });
 }
}
