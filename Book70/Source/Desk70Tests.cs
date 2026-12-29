#if DEBUG
// 本轮 WPF 联合测试。所有文件都由本测试创建在独立 QA 目录，不触发 REAPER、外网或真实模型。
// 以消息处理器截获模型请求，验证只有问句和模板，构造异常返回不能触发动作。
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
namespace Angel;
public partial class Study{
 sealed class MockModel70:HttpMessageHandler{
  public string Payload;
  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){
   Payload=await req.Content.ReadAsStringAsync(ct);
   return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("{\"choices\":[{\"message\":{\"content\":\"2\"}}]}",Encoding.UTF8,"application/json")};
  }
 }
 async Task TestDesk70(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-",StringComparison.OrdinalIgnoreCase))throw new IOException("需要独立 7.0 回归目录。");
  await WaitUntil(()=>worker30==null&&copyJob==null,"完成前轮任务");
  // 本测试独立于正在运行的主库。分库的身份选择必须和一次性场景选择解耦。
  string[] otherRoom=["--room",Guid.NewGuid().ToString("N")];
  ok(!OpenImmersive70(20,false,otherRoom)&&OpenImmersive70(20,true,otherRoom),"指定分库仍遵循该库首页偏好");
  ok(OpenImmersive70(20,false,["--immersive"])&&OpenImmersive70(20,false,[..otherRoom,"--immersive"])
   &&!OpenImmersive70(0,true,["--immersive"]),"单次沉浸入口兼容主库和分库，空库保留引导");
  delay.Stop();db45?.Dispose();db45=null;baseline45=null;ResetRoute45();
  string area=Directory.CreateDirectory(Path.Combine(root,"日记-"+Guid.NewGuid().ToString("N"))).FullName;
  library=Path.Combine(area,"Library","projects.json");lastIndex30=default;
  data=new(){Paused30=true,Guided45=true,Motion="静止",Theme="night"};
  ClearDesk70();selected=null;modified=false;Width=1280;Height=828;night=true;Paint();UpdateMotion();SetOwner45();
  async Task Capture(string name){await Task.Delay(175);UpdateLayout();Shot("70-"+name);}
  var now=DateTime.Now;
  TrackFile Add(string name,string status,int yr){
   var folder=Directory.CreateDirectory(Path.Combine(area,name)).FullName;
   var path=Path.Combine(folder,name+".rpp");
   File.WriteAllText(path,"<REAPER_PROJECT 0.1\n  TEMPO 96 4 4\n  <TRACK\n   NAME 弦乐\n  >\n>\n");
   var t=new TrackFile{FileName=path,Status=status,Domain40="管弦",Year40=yr};t.Refresh();t.Identity30=Fingerprint30(path,default);data.Items.Add(t);return t;
  }
  var sea=Add("雾港 · 组曲","制作中",now.Year-1);var alt=Add("雾港 · 钢琴版","草稿",now.Year);
  var fall=Add("枫叶航线","已完成",now.Year-1);var old=Add("雪原来信","草稿",now.Year-2);
  var previous=Fingerprint30(sea.FileName,default);old.Modified=now.AddDays(-190);old.Note="冬日的第一场雪。";
  sea.Production=new();sea.Production.Next="副歌再留两小节，复听弦乐的尾音。";
  sea.ProjectTasks.Add(new(){Name="检查木管组的平衡"});sea.Recent=now;
  data.Sessions50.Add(new(){Project=sea.ProjectId,Began=now,Seen=now,Seconds=1434,Saves=4,Exports=2});
  data.Ideas.Add(new(){Project=sea.FileName,Title="海鸥与灯塔",Text="让配器从单簧管逐渐过渡到弦乐。"});
  Directory.CreateDirectory(LibraryDir30);NormalizeVersions30();
  ok(Combine45(data,sea,alt)&&Members45(data,sea).Length==2,"作品总览只按已确认的主从编号聚合");
  currentWork70=sea.ProjectId;Save();ok(Write()&&ReadData30(library).Schema30==8,"7.0 结构版本 8 写入并重读");BeginDb45();
  ok(AskLocal70(examples70[0],now).Rows.Single().Track==sea,"本地中文查询组合年份、领域和未完成条件");
  ok(AskLocal70(examples70[4],now).Rows.Single().Track==fall,"识别已完成未交付作品");
  fall.Production=new();fall.Production.Deliveries.Add(new(){Created=now,Version="最终版"});
  ok(!AskLocal70(examples70[4],now).Rows.Any(),"登记交付后立即排除");
  data.SavedCopies.Add(new(){Created=now,Origin=sea.FileName,PathName=Path.Combine(area,"仅作记录.zip")});
  ok(AskLocal70(examples70[1],now).Rows.Count==3&&SpanMonths70("过去两个月")==2,"按日历月筛选备份记录");
  sea.ListenNotes.Add(new(){Text="主旋律留白",Received70=now,SourceReply60="mock"});
  sea.ListenNotes.Add(new(){Text="旧反馈",Received70=now.AddDays(-9),SourceReply60="earlier"});
  ok(AskLocal70(examples70[2],now).Rows.Single().Reason.EndsWith("主旋律留白"),"本周修改意见按真实接收时刻归属");
  ok(AskLocal70(examples70[7],now).Rows.Count==4,"内容指纹相同仅提供线索，不自动合并");
  ok(AskLocal70("删除全部工程",now).Rows.Count==0,"助手拒绝写操作");
  data.AssistantOff70=true;ok(AskLocal70("管弦",now).Rows.Count==0,"助手可关闭");data.AssistantOff70=false;
  ok(!AllowEndpoint70(new("http://example.org"))&&!AllowEndpoint70(new("file:///C:/x"))&&AllowEndpoint70(new("http://localhost:8080/api")),"模型只接受显式配置的回环 HTTP 或 HTTPS");
  var mock=new MockModel70();
  ok(await ModelIntent70(new("https://example.invalid/intent"),"test","寻找没有备份的作品",default,mock)==1&&
   !mock.Payload.Contains("rpp")&&!mock.Payload.Contains("mock")&&PickIntent70("2; open")==-1,"模拟模型仅发送问题与模板，只接受白名单编号");
  ok(Active70()==sea&&Recall70(data,now.Date).Contains(old),"回访筛选长期未动笔的旧作");
  data.ReturnAfter70[old.ProjectId]=now.Date.AddDays(7);
  ok(!Recall70(data,now.Date).Contains(old)&&Recall70(data,now.Date.AddDays(7)).Contains(old),"回访间隔到期后重新出现");
  data.ReturnAfter70.Clear();
  string watch=Directory.CreateDirectory(Path.Combine(area,"导出目录")).FullName;
  data.WatchFolders70.Add(watch);data.Aliases70.Add(new(sea.ProjectId,"FOG_"));
  string artName=Path.Combine(watch,"FOG_插图.png");File.Copy(Path.Combine(art,"angel_char.png"),artName);
  File.WriteAllText(Path.Combine(watch,"客户反馈.json"),"{}");
  ok(Owner70(data,artName).item==sea,"资料监视应用显式前缀");
  data.Aliases70.Add(new(alt.ProjectId,"FOG_"));ok(Owner70(data,artName).item==null,"同一前缀多个工程不自动绑定");data.Aliases70.RemoveAt(1);
  await ProbeWatch70(data,default);var letter=Path.Combine(watch,"FOG_台本.txt");File.WriteAllText(letter,"晨雾");
  await ProbeWatch70(data,default);
  ok(watched70.Count==3&&activity60.Any(e=>e.text.Contains("资料监视发现 1")),"目录第二次检查只提示新资料");
  var found=await Discover50(CopyData30(data),default);
  ok(found.Rows.Count(r=>r.Value==artName||r.Value==letter)==2&&!found.Rows.Any(r=>r.Value.EndsWith(".json")),"候选进入复核，反馈 JSON 不作普通附件");
  var reset=CopyData30(data);reset.Cleanup70="容量上限";Unbind30(reset);
  ok(reset.WatchFolders70.Count==0&&reset.Cleanup70=="手动"&&!reset.CleanOnExit60,"迁入不会继承自动清理或原设备的监视权");
  // 用确定时间构造热度顺序，避免依赖操作系统更新访问时间的策略。
  var cold=new Cache40(Path.Combine(area,"cold"),150,now.ToUniversalTime().AddDays(-80));
  var hot=new Cache40(Path.Combine(area,"hot"),200,now.ToUniversalTime());
  ok(PlanCache70([hot,cold],"容量上限",300,DateTime.UtcNow).Single()==cold,"超限只回收足够数量的旧缓存");
  ok(PlanCache70([hot,cold],"闲置 30 天",0,DateTime.UtcNow).Single()==cold&&PlanCache70([cold],"手动",1,DateTime.UtcNow).Count==0,"按闲置时间或手动策略清理");
  var protectedItem=Path.Combine(LibraryDir30,"Covers",new string('f',64)+".png");Directory.CreateDirectory(Path.GetDirectoryName(protectedItem));File.Copy(artName,protectedItem);
  SetCache70("容量上限");await MaintainCache70();ok(File.Exists(protectedItem),"自动维护不触碰原图");
  data.Density70=0;ApplyDensity70();ok((double)Resources["rowHeight70"]==51,"紧凑密度");data.Density70=1;ApplyDensity70();
  Overview70(sea);await Capture("作品总览");
  Overview70(sea,"工程");await Capture("工程分支");
  foreach(var tab in new[]{"音频","资料与灵感","交付","历史"}){Overview70(sea,tab);UpdateLayout();ok(workTab70==tab,"总览页签 "+tab);}
  // 旧版未曾填写制作信息的工程没有 Production 对象。预览和查询不能补写空档案。
  Overview70(old);UpdateLayout();ok(old.Production==null,"空制作档案可读且保持空引用");currentWork70=sea.ProjectId;
  Runtime70();await Capture("运行偏好");WatchDesk70();await Capture("资料监视");
  QuickDesk70();await Capture("常用操作");Recap70();await Capture("收工与回访");
  Finish70(sea,"补充间奏和声。","复听结尾。",now);
  ok(Write()&&ReadData30(library).DayNotes70.Single().Next=="复听结尾。"&&sea.Production.Next=="复听结尾。","本次手记和下一步同时落盘");
  askText70=examples70[0];Assistant70();await Capture("安格尔助手");
  ok(SearchEntries45("常用操作").Any(h=>h.Type=="命令")&&SearchEntries45("资料监视").Any(h=>h.Type=="命令"),"Ctrl+K 直达新增入口");
  ok(Fingerprint30(sea.FileName,default)==previous,"所有入口保持原工程逐字节一致");
  delay.Stop();modified=false;db45?.Dispose();db45=null;baseline45=null;ClearDesk70();
 }
}
#endif
