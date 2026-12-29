#if DEBUG
// 由 Check.ps1 在全新 QA 根内运行。覆盖迁移时的文件并发、可选副本、预览取消、恢复及日夜布局。
// 合成工程与录音路径只用于验证数据结构。真实旧库使用另一个只读快照流程，不进入这些夹具。
using System.IO;
using System.Text.Json;
namespace Angel;
public partial class Study {
 async Task TestMigration301(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-"))throw new IOException("缺少迁移隔离目录");
  var source=Directory.CreateDirectory(Path.Combine(root,"旧库模拟")).FullName;
  string filename=Path.Combine(source,"projects.json"),history=filename+".bak",cache=Path.Combine(source,"media-search.json");
  string Make(string name,string fields=""){
   var path=Path.Combine(source,name+".rpp");
   File.WriteAllText(path,"<REAPER_PROJECT 0.1\n TEMPO 116 4 4\n <TRACK\n   NAME \"钢琴\"\n"+fields+" >\n>\n");
   return path;
  }
  var lost=Path.Combine(source,"丢失.wav");
  var first=Make("练习 · 和弦"," <ITEM\n POSITION 0\n LENGTH 1\n <SOURCE WAVE\n FILE \"丢失.wav\"\n >\n >\n");
  var grouped=Make("管弦配乐");var another=Make("电子 · 合成器");
  string audio=Path.Combine(source,"丢失.mp3");
  var old=new ShelfData{Motion="静止",Program30="无效旧目标",Daily30=true,Theme="night",Items=[
   new(){FileName=first},new(){FileName=grouped,Group="自定分组"},new(){FileName=another},
   new(){FileName=Path.Combine(source,"离线.rpp")}]};
  var raw=JsonSerializer.SerializeToUtf8Bytes(old,Compact30);
  File.WriteAllBytes(filename,raw);File.WriteAllBytes(history,raw);
  byte[] Cache(DateTime when)=>JsonSerializer.SerializeToUtf8Bytes(new PreviousSearch(when,"QA",new(){{first+"|"+lost,[audio]}}));
  var valid=Cache(DateTime.Now);File.WriteAllBytes(cache,valid);
  bool Fails(Action f){try{f();return false;}catch{return true;}}
  // 保留一份已有个人数据的目标库，验证不只是空库可回退。
  delay.Stop();modified=false;
  data=new ShelfData{Motion="静止",Theme="night",Items=[new(){FileName=another,Note="回退点之前的手记"}]};
  Persist30(data);File.WriteAllBytes(library+".bak",JsonSerializer.SerializeToUtf8Bytes(data,Compact30));
  File.WriteAllText(memoryFile,"原有记录");
  var previous=File.ReadAllBytes(library);var oldBak=File.ReadAllBytes(library+".bak");
  var plan=await StartWizard301(filename);
  ok(plan!=null&&plan.History.Selected&&plan.Cache.Selected,"迁移识别同目录历史和有效素材候选");
  ok(plan.Review.Count==4&&plan.Review.Offline==1&&plan.Review.MissingProjects==1,"区分工程离线和工程内素材缺失");
  ok(plan.Review.Eligible>=1&&plan.Review.Selected==0,"智能分组默认不选，保留已有分组");
  async Task Layout(string name){
   await Task.Delay(270);UpdateLayout();Shot("30-"+name);
   ok(SettingsRoot.IsVisible&&!Sheet.IsVisible,"向导显示 "+name);
  }
  await Layout("迁移检查");
  Wizard301(plan,1);SelectGroups301(plan.Review,true);await Layout("分组预览");
  var clone=CopyData30(plan.Preview);
  var chosen=ApplyGroups301(plan.Review,clone);
  ok(chosen>0&&chosen==plan.Review.Eligible&&clone.Items[1].Group=="自定分组"&&plan.Preview.Items[0].Group=="","只在新副本采用用户勾选的建议");
  SelectGroups301(plan.Review,false);ok(plan.Review.Selected==0,"可清空批量选择");
  Wizard301(plan,2);await Layout("确认迁移");
  ExitWizard301();ok(File.ReadAllBytes(library).SequenceEqual(previous)&&File.ReadAllText(memoryFile)=="原有记录","取消预览不改变当前库");
  File.AppendAllText(filename," ");
  ok(Fails(()=>Prepare301(plan,default)),"拒绝预览后被更改的源索引");File.WriteAllBytes(filename,raw);
  File.WriteAllBytes(cache,Cache(DateTime.Now.AddDays(-9)));
  ok(Fails(()=>Prepare301(plan,default))&&!Preflight301(filename,default).Cache.Available,"候选在预览后发生变化，过期记录不继承");
  File.WriteAllBytes(cache,valid);File.WriteAllText(history,"{}");
  ok(!Preflight301(filename,default).History.Available,"坏历史可跳过，保留健康主索引");File.WriteAllBytes(history,raw);
  plan.Cache.Selected=false;plan.History.Selected=false;
  var omitted=Prepare301(plan,default);
  ok(omitted.History==null&&omitted.Cache==null&&omitted.Book.Paused30&&!omitted.Book.Daily30&&omitted.Book.Program30=="","可不带附属文件，自动操作默认关闭");
  // 模拟只完成第一份附属文件替换后中断。主索引未变，重新加载须恢复原有附属数据。
  var rollback=Capture301(data);
  File.WriteAllBytes(Journal301,JsonSerializer.SerializeToUtf8Bytes(new Pending301(rollback.Key,Guid.NewGuid().ToString("N"))));
  File.WriteAllBytes(library+".bak",raw);
  RecoverTransfer301();
  ok(!File.Exists(Journal301)&&File.ReadAllBytes(library+".bak").SequenceEqual(oldBak),"意外中断后回退附属文件");
  plan.Cache.Selected=plan.History.Selected=true;
  SelectGroups301(plan.Review,true);
  await FinishWizard301(plan);await WaitUntil(()=>worker30==null,"迁移后后台检查");
  ok(CanUndo301()&&data.Items.Count==4&&data.Items[1].Group=="自定分组"&&plan.Applied==chosen,"正式提交所选分组和独立回退点");
  ok(File.ReadAllBytes(memoryFile).SequenceEqual(valid)&&File.ReadAllBytes(library+".bak").SequenceEqual(raw),"历史与搜索记录逐字节保留");
  await Layout("迁移报告");
  var width=Width;var height=Height;Width=940;Height=640;night=false;Paint();
  await Layout("迁移报告小窗");Width=width;Height=height;night=true;Paint();
  var token=data.MigrationKey301;Write();
  for(int i=0;i<12;i++){data.Items[0].Note="迁移后笔记"+i;Persist30(data);}
  var current=ReadData30(library);
  ok(current.MigrationKey301==token&&ReadCheckpoint301(token).Book.Items.Single().Note=="回退点之前的手记","十二次保存与索引重读后仍可找回迁移前数据");
  AskUndo301();DismissSheet(null,null);ok(data.Items.Count==4&&CanUndo301(),"取消回退保持迁移结果");
  AskUndo301();ConfirmSheet(null,null);await WaitUntil(()=>worker30==null,"回退完成");
  ok(!CanUndo301()&&data.Items.Single().Note=="回退点之前的手记"&&File.ReadAllText(memoryFile)=="原有记录"&&
   File.ReadAllBytes(library+".bak").SequenceEqual(oldBak),"确认回退同时还原三份资料");
  ok(File.ReadAllBytes(filename).SequenceEqual(raw)&&File.ReadAllBytes(history).SequenceEqual(raw)&&File.ReadAllBytes(cache).SequenceEqual(valid),"验证结束，源数据字节一致");
 }
}
#endif
