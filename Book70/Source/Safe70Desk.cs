// 数据保护入口 SafeDesk70 和同步向导 SyncDesk70。依赖 Safe70Audit、Safe70Sync，文件操作通过 Busy 排队。
// 口令控件在指令触发时立刻清空。关闭页面即释放本次选择的同步路径和预览，不写入偏好或上传设备数据。
using System.IO;
using System.Windows;
using System.Windows.Controls;
namespace Angel;
public partial class Study {
 (StackPanel left,StackPanel right) SafePanels70(string title,string caption,params UIElement[] tools){
  Panel45(title,caption);var root=Head40(SettingsRoot,title,tools);
  var panel=Split40(.89,1.11);root.Children.Add(panel);
  var left=new StackPanel();var right=new StackPanel();
  Side40(panel,Scroll40(left),0);Side40(panel,Scroll40(right),1);
  return (left,right);
 }
 static void Metric70(StackPanel card,string title,string label,string accent="gold"){
  var line=new DockPanel{Margin=new Thickness(0,4,0,8)};
  var value=PText(label,16,accent,true);DockPanel.SetDock(value,Dock.Right);line.Children.Add(value);
  var field=PText(title,14,"ink");field.VerticalAlignment=VerticalAlignment.Center;line.Children.Add(field);
  card.Children.Add(line);
 }
 void SafeDesk70()=>DrawSafe70(null);
 // proof 只代表一次检查的结果。演练或迁出之前仍需核对仓的位置与代次，不能仅凭页面上次显示的状态执行。
 void DrawSafe70(Audit70 proof){
  var (left,right)=SafePanels70("备份演练","轮换抽样与全量核验分别计时。恢复演练只写入新目录。",
   SButton30("增量与救援",Rescue60),SButton30("离线同步",SyncDesk70),SButton30("便携更新",UpdateDesk70));
  var owner=data;var store=owner.VaultPath60;
  var card=SGroup30(left,"工程增量仓",string.IsNullOrWhiteSpace(store)?"请先在「增量与救援」中指定已备份的仓。":store);
  var input=VaultPassword60("未加密时留空");
  card.Children.Add(Labeled40("本次口令   /   加密仓每次操作前输入",input));
  string Secret(){
   RequireVault60(owner==data&&eq(store,data.VaultPath60)&&!string.IsNullOrWhiteSpace(store)&&
    eq(Path.GetFileName(store),Pool60),"请先在增量与救援中选定增量仓。");
   RequireVault60(backgroundVault60==null,"请等待本轮自动验证结束。");
   string value=input.Password;input.Clear();return value;
  }
  card.Children.Add(SBar30(SButton30("抽样回读",()=>_=Inspect(Secret(),false),true),SButton30("核验全部",()=>_=Inspect(Secret(),true))));
  var weekly=ChoiceVault60("每周轮换抽样",owner.AutoSample70);
  weekly.Click+=(_,_)=>{
   if(weekly.IsChecked==true){
    try{
     RequireVault60(!string.IsNullOrWhiteSpace(store));using var seal=Unlock60(store,"");
     if(owner.VerifyVault60){weekly.IsChecked=false;Say("已有每周全量核验。请先在增量与救援中取消全量任务。");return;}
    }catch{weekly.IsChecked=false;Say("自动抽样仅支持已创建的未加密仓。");return;}
   }
   owner.AutoSample70=weekly.IsChecked==true;nextCheck60=default;Save();
   if(!owner.AutoSample70)backgroundVault60?.Cancel();
   else if(Write())_=AutoCheckPool60();
  };
  card.Children.Add(weekly);
  card.Children.Add(SText30(owner.Paused30?"后台任务暂停中。仍可手动核验。":owner.VerifyVault60?"每周全量核验已开启。":"仅在书房运行且未暂停时执行。"));
  var history=SGroup30(left,"上次核对");
  static string Time(DateTime t)=>t==default?"暂无记录":t.ToString("yyyy.MM.dd   HH:mm");
  Metric70(history,"轮换抽样",Time(owner.LastSample70));Metric70(history,"全量回读",Time(owner.CheckedVault60));Metric70(history,"恢复演练",Time(owner.LastVersionDrill60));
  if(proof==null){
   SGroup30(right,"01    回读真实备份","每次核验全部清单。抽样会回读最新便携工程及本周轮到的一组内容，存量稳定时每八周轮完一轮。重要交付前请核验全部。");
   SGroup30(right,"02    独立恢复","选择一处空闲位置，用最新一代生成隔离副本并复核工程的每一处媒体引用。请另行核对音源、脚本、授权及插件私有采样。");
   SGroup30(right,"03    迁出旧代","查看增量增长、物理盘与旧代独占空间。要释放原盘容量，请把旧代转移到另一块磁盘。");
   return;
  }
  var summary=SGroup30(right,"核验结果",proof.Summary);
  Metric70(summary,"存档 / 旧代",$"{proof.Pool.Count-proof.Retired}  /  {proof.Retired}  代");
  Metric70(summary,"唯一内容",Bytes(proof.Unique));
  var drill=SGroup30(right,"最新一代",proof.Latest.Summary+"\n"+WhenDrill60(owner,proof.Latest));
  drill.Children.Add(SButton30("隔离恢复演练",()=>{
   var folder=PickFolder("选择演练位置，书房自动创建全新目录","");if(folder==null)return;
   var pass=Secret();
   Dialog("恢复演练","将生成独立的明文工程及媒体副本。演练后保留副本供试听；不启动工作台。",folder,"开始演练",()=>_=Drill(pass,folder));
  },true));
  var space=SGroup30(right,"容量趋势",proof.Devices);
  Metric70(space,"当前可用空间",Bytes(proof.Free));space.Children.Add(SText30(proof.Forecast+"  按记录期新增内容估算，不含系统占用变化。"));
  var old=SGroup30(right,"旧代管理","共享对象会继续留在本仓，新仓也会带上恢复所需的副本。");
  Metric70(old,"旧代独占",Bytes(proof.Exclusive));Metric70(old,"迁出需复制",Bytes(proof.MoveBytes));
  if(proof.Retired>0)old.Children.Add(SButton30("预览迁出旧代",()=>{
   var folder=PickFolder("选择目标磁盘上的新仓位置","");if(folder==null)return;
   var pass=Secret();var copies=proof.Pool.Where(p=>p.Retired).Select(p=>p.Index.Summary);
   Dialog("迁出旧代",$"迁出 {proof.Retired} 代。需复制 {Bytes(proof.MoveBytes)}，另需清单和文件系统空间。\n"+
    "会全量核验两个仓。完成后，将从源仓撤下旧代清单与独占内容。原口令不变。换到同一卷不会腾出空间。",
    folder+"\n\n"+string.Join("\n",copies.Take(100)),"确认迁出",()=>_=Move(pass,folder));
  }));
  async Task Inspect(string pass,bool full)=>await Busy("回读备份",async ct=>{
   var report=ProgressLine50(ct);var result=await Task.Run(()=>AuditStore70(store,pass,full,ct,report),ct);
   return ()=>{
    if(owner!=data||store!=owner.VaultPath60)return;
    if(full)owner.CheckedVault60=DateTime.Now;else owner.LastSample70=DateTime.Now;
    checkOwner60=owner;owner.VaultAlert60=checkResult60=result.Summary;Save();DrawSafe70(result);Say(result.Summary);
   };
  });
  async Task Drill(string pass,string parent)=>await Busy("恢复到新目录并复核引用",async ct=>{
   var report=ProgressLine50(ct);var folder=await Task.Run(()=>DrillLatest70(store,pass,proof,parent,ct,report),ct);
   return ()=>{
    if(owner==data&&store==owner.VaultPath60){owner.LastDrillKey60=proof.Latest.Id;owner.LastVersionDrill60=DateTime.Now;checkOwner60=owner;owner.VaultAlert60=checkResult60="已演练    "+proof.Latest.Summary;Save();DrawSafe70(proof);}
    Dialog("演练通过","已回读落盘文件并复核可移植工程内的媒体引用。",folder,"打开目录",()=>FolderView30(folder));
   };
  });
  async Task Move(string pass,string parent)=>await Busy("验证、复制及独立回读旧代",async ct=>{
   var report=ProgressLine50(ct);var target=await Task.Run(()=>MoveRetired70(proof,store,pass,parent,ct,report),ct);
   return ()=>{SafeDesk70();Dialog("旧代已移入独立仓","保留当前仓与迁出的仓。需要恢复旧代时，从「增量与救援」选择新仓。",target,"打开新仓",()=>FolderView30(target));};
  });
 }
 // 复用 6.0 的恢复与路径核验。额外读回落盘副本，排除写入后文件已变化或媒体不完整的情况。
 static async Task<string> DrillLatest70(string store,string pass,Audit70 proof,string parent,CancellationToken ct,Action<string> report=null){
  // 在另一实例中新增的一代可能使“最新”预览失效。不要把旧预览标为本轮已演练。
  using var holder=InputVault60(Path.Combine(store,StoreMark60));
  using var key=Unlock60(store,pass);
  var fresh=Generations60(store,key,ct);
  RequireVault60(Anchor70(store,fresh,ct)==proof.Anchor,"仓已变化，请先重新抽样或全量核验。");
  var path=await RestoreGeneration60(store,pass,proof.Latest,parent,ct,report).ConfigureAwait(false);
  foreach(var f in proof.Latest.Files){
   ct.ThrowIfCancellationRequested();using var input=InputVault60(Path.Combine(path,f.Relative));
   RequireVault60(input.Length==f.Size&&FileDigest(input,ct)==f.Hash,"落盘验证未通过，请保留备份并检查 "+path);
  }
  return path;
 }
 void SyncDesk70()=>DrawSync70("","",null);
 // 计划对应一对固定目录，任何一端重选都应清空预览。缺失项只向另一端补齐，
 // 同相对路径但内容不同的文件另存，不能根据时间推断删除或覆盖方向。
 void DrawSync70(string a,string b,SyncPlan70 plan){
  var (left,right)=SafePanels70("离线同步","按相对路径和内容核对两端。确认后只新增文件，原文件保留在原位。",
   SButton30("迁移检查",Portability60),SButton30("备份演练",SafeDesk70),SButton30("便携更新",UpdateDesk70));
  var location=SGroup30(left,"选择两端","连接移动盘后，选择两个独立的工作资料文件夹。同步书房数据时请先导出整库救援包。");
  void Endpoint(string caption,string current,bool first){
   location.Children.Add(SButton30(caption,()=>{
    var selected=PickFolder("选择工作资料目录",current);
    if(selected!=null)DrawSync70(first?selected:a,first?b:selected,null);
   }));
   location.Children.Add(SText30(current==""?"尚未指定":current));
  }
  Endpoint("左端   ·   工作室",a,true);Endpoint("右端   ·   移动盘",b,false);
  location.Children.Add(SButton30("比对两端",()=>{RequireVault60(a!=""&&b!="","请先选定两个目录。");_=Preview();},true));
  if(plan==null){
   SGroup30(right,"可传输资料","工程、媒体、常用创作附件与 .angelroom 救援包。运行目录、Library、缓存、链接和未下载的文件不会传输。需要携带外部媒体时请先用搬家助手整理。");
   SGroup30(right,"只补充，不覆盖","相同相对路径按内容复核。分歧副本单独放入「彼岸待合并」，请核对后自行整理。删除不会传播到另一端，重新同步有可能补回缺失的文件。");
   return;
  }
  var summary=SGroup30(left,"传输选择",plan.Brief);
  var forward=ChoiceVault60("左 → 右",true);var backward=ChoiceVault60("右 → 左",true);var versions=ChoiceVault60("另存有分歧的副本",true);
  summary.Children.Add(SBar30(forward,backward));summary.Children.Add(versions);
  summary.Children.Add(SButton30("复核传输清单",()=>{
   bool f=forward.IsChecked==true,r=backward.IsChecked==true,c=versions.IsChecked==true;
   var chosen=plan.Writes.Where(w=>(eq(w.Origin,a)?f:r)&&(!w.Conflict||c)).ToList();
   if(chosen.Count==0){Say("当前选择没有需要复制的文件。");return;}
   Dialog("复核离线同步",$"将新建 {chosen.Count} 份文件    ·    {Bytes(chosen.Sum(i=>i.Source.Length))}\n"+
    "目录中缺少的文件会补回。分歧另存到待合并区，不会覆盖已有文件。若取消，已验证并完成的副本保留。",
    "左    "+a+"\n右    "+b+"\n\n"+string.Join("\n",chosen.Take(200).Select(w=>(eq(w.Root,a)?"→ 左    ":"→ 右    ")+w.Target))+
    (chosen.Count>200?"\n只列出前 200 项。完整内容请在预览页查看。":""),"确认复制",()=>_=Execute(f,r,c));
  },true));
  var bar=SBar30();right.Children.Add(bar);
  var list=new StackPanel();right.Children.Add(list);
  var differences=plan.Rows.Where(p=>p.State!="一致").OrderByDescending(p=>p.Left!=null&&p.Right!=null).ToList();
  bar.Children.Add(SButton30("差异    "+differences.Count,()=>Draw(differences)));
  bar.Children.Add(SButton30("全部    "+plan.Rows.Count,()=>Draw(plan.Rows)));
  void Draw(List<SyncRow70> rows){
   list.Children.Clear();int first=0;
   if(rows.Count==0)SGroup30(list,"没有差异","已核对可传输文件的完整内容摘要。");
   static string Detail(SyncFile70 p)=>p==null?"暂无文件":p.Modified.ToLocalTime().ToString("yyyy.MM.dd  HH:mm")+"    "+Bytes(p.Length)+"    "+p.Sha[..8];
   void More(){
    foreach(var row in rows.Skip(first).Take(30)){
     var box=SGroup30(list,row.Relative,"左    "+Detail(row.Left)+"\n右    "+Detail(row.Right));
     var note=PText(row.State,14,row.State.Contains("分歧")?"coral":"gold",true);box.Children.Add(note);
     if(row.Left!=null&&row.Right!=null&&row.State!="一致")box.Children.Add(SText30("双方原文件保留，副本分开放在「彼岸待合并」下。"));
    }
    first+=30;if(first<rows.Count){var more=SButton30("更多文件",null);more.Click+=(_,_)=>{list.Children.Remove(more);More();};list.Children.Add(more);}
   }
   More();
  }
  Draw(differences);
  async Task Preview()=>await Busy("比对工作文件夹",async ct=>{
   var progress=ProgressLine50(ct);var result=await Task.Run(()=>PlanSync70(a,b,ct,progress),ct);
   return ()=>DrawSync70(a,b,result);
  });
  async Task Execute(bool f,bool r,bool c)=>await Busy("复核并补充文件",async ct=>{
   var progress=ProgressLine50(ct);int count=await Task.Run(()=>ApplySync70(plan,f,r,c,ct,progress),ct);
   return ()=>{DrawSync70(a,b,null);Dialog("同步完成",$"已新增 {count} 份文件并逐项回读。可再次比对两端，已有副本会跳过。",a+"\n"+b);};
  });
 }
}
