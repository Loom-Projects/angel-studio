// 7.0 安格尔助手。入口 Assistant70 只读取当前书房的内存记录及用户已扫描的依赖索引。
// 自然语言不是可执行命令。任何建议都只能打开已有页面，不能保存、改路径、回退或启动制作软件。
using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace Angel;
public partial class Study {
 sealed record Finding70(TrackFile Track,string Title,string Reason,string Tag="作品");
 sealed record Answer70(string Explanation,List<Finding70> Rows);
 static readonly string[] examples70=["去年写过的还没有完成的管弦作品","超过三个月没有备份","本周客户提出的修改意见","和当前作品用过相同的插件","已经完成但还没有交付","最近两个月的作品","沉睡的草稿","有哪些内容完全相同的工程"];
 // 月份口径与历史查询共享。测试通过 AskLocal70 的 now 固定“今天”，跨年测试不要另取系统时间。
 static int SpanMonths70(string s){
  var m=Regex.Match(s,@"(\d{1,3}|一|两|二|三|四|五|六|七|八|九|十|十二)\s*个?月");
  if(!m.Success)return 3;
  return int.TryParse(m.Groups[1].Value,out var n)?Math.Clamp(n,1,120):m.Groups[1].Value switch{
   "一"=>1,"二" or "两"=>2,"三"=>3,"四"=>4,"五"=>5,"六"=>6,"七"=>7,"八"=>8,"九"=>9,"十"=>10,"十二"=>12,_=>3};
 }
 // 时间依据优先级与 Ctrl+K 保持一致。无年份的旧批注与无校验记录的备份均标明边界。
 Answer70 AskLocal70(string question,DateTime now){
  List<Finding70> result=[];var q=question.Trim();
  Answer70 Done(string why)=>new(why,result);
  if(data.AssistantOff70)return Done("已关闭助手。");
  if(q==""||q.Length>500)return Done("请用 1 至 500 字描述想找的内容。");
  // 匹配表达式只由程序给出，用户问句始终作为输入。动作类动词只返回提示，不会解析成命令。
  bool Has(string pattern)=>Regex.IsMatch(q,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  if(Has("删除|清空|覆盖|改名|移动文件|执行脚本|发给|重命名|格式化|替换文件|卸载|自动提交|上传"))return Done("助手只负责查询。文件操作请在相应页面逐项确认。");
  var quoted=Regex.Match(q,"《([^》]+)》");var items=data.Items.AsEnumerable();
  if(quoted.Success&&!Has("相同|类似|相似"))items=items.Where(t=>eq(t.Title,quoted.Groups[1].Value)||eq(t.CardTitle30,quoted.Groups[1].Value));
  var day=now.Date;var monday=day.AddDays(-(((int)day.DayOfWeek+6)%7));
  var style=Regex.Match(q,"电子|管弦|术曲|流行|影视|游戏|视频").Value;
  if(style!=""){
   var c=new Constraint45(0,0,0,"",style,[]);
   items=items.Where(t=>ProjectHits45(t,c,null)||t.Title.Contains(style)||t.Tags.Contains(style));
  }
  if(Has("未完成|没完成|没有完成|未完工|没写完|草稿|未完成的"))items=items.Where(t=>!t.Finished30);
  else if(Has("已完成|已经完成|写完|已完工|完成但"))items=items.Where(t=>t.Finished30);
  bool feedback=Has("修改意见|客户.*修改|反馈|批注");
  int year=ParseSearch45(q).Year;
  static int Year(TrackFile t)=>t.Year40>0?t.Year40:t.Dossier.Created?.Year??t.Modified.Year;
  if(!feedback&&year>0)items=items.Where(t=>Year(t)==year);
  if(feedback){
   var from=Has("这周|本周|这个星期")?monday:Has("上周")?monday.AddDays(-7):Has("本月")?new DateTime(day.Year,day.Month,1):
    Has("今天")?day:year>0?new DateTime(year,1,1):DateTime.MinValue;
   var until=Has("上周")?monday:year>0&&from.Year==year&&from.Month==1&&from.Day==1?from.AddYears(1):now.AddTicks(1);
   int missing=0;
   foreach(var t in items)foreach(var n in t.ListenNotes.Where(n=>!string.IsNullOrEmpty(n.SourceReply60))){
    if(n.Received70==default&&from!=default){missing++;continue;}
    if(n.Received70<from||n.Received70>=until||n.Received70>now||n.Done&&Has("未处理|待处理"))continue;
    result.Add(new(t,t.CardTitle30+"    /    "+TimeSpan.FromSeconds(Math.Clamp(double.IsFinite(n.Time)?n.Time:0,0,31536000)).ToString(@"hh\:mm\:ss"),
     (n.Received70==default?"接收时间未知":n.Received70.ToString("g"))+"    "+n.Stage45+"\n"+n.Text,"反馈"));
   }
   return Done("按本机导入时间筛选客户批注。"+(missing==0?"":missing+" 条旧反馈缺少接收时间，未计入。"));
  }
  if(Has("备份|备过份|归档情况")){
   int months=SpanMonths70(q);var threshold=day.AddMonths(-months);
   var byProject=data.SavedCopies.Where(f=>string.IsNullOrEmpty(f.Failure)&&f.Created>DateTime.MinValue&&f.Created<=now).ToLookup(x=>x.Origin,Paths30);
   foreach(var t in items){
    var time=byProject[t.FileName].Select(c=>c.Created).DefaultIfEmpty().Max();
    if(time==default||time<threshold)result.Add(new(t,t.CardTitle30,time==default?"没有可用的常规备份记录":"最近的常规备份    "+time.ToString("yyyy.MM.dd"),"备份"));
   }
   return Done($"常规备份记录早于 {threshold:yyyy.MM.dd} 或缺失。未打开外置盘，增量仓需在备份演练中另核对。");
  }
  if(Has("相同|类似|相似|重复")&&Has("插件|乐器|音色|编制|配器")){
   RestoreMap45();
   var refs=quoted.Success?data.Items.Where(t=>eq(t.Title,quoted.Groups[1].Value)||eq(t.CardTitle30,quoted.Groups[1].Value)).ToArray():
    Active70() is {} active?new[]{active}:[];
   if(refs.Length!=1)return Done("请先在作品总览选定一份参考工程。同名时不会替你选择。");
   var reference=refs[0];var plugins=Cached45(reference)?.Plugins??[];
   if(plugins.Length==0||!Latest45(reference))return Done("参考工程缺少有效的插件记录。点「更新结构索引」后再查。");
   foreach(var t in items.Where(t=>t!=reference&&Latest45(t))){
    var same=plugins.Intersect(Cached45(t).Plugins,Paths30).ToArray();
    if(same.Length>0)result.Add(new(t,t.CardTitle30,"共用 "+same.Length+" 种插件    "+string.Join("、",same.Take(8)),"结构"));
   }
   return Done("与《"+reference.CardTitle30+"》的已索引插件名比较。相同插件不代表相同音色、乐器或演奏技法。");
  }
  if(Has("相同|重复|重名|改名|移动过")){
   var rows=items.ToArray();
   var digest=rows.Where(t=>!string.IsNullOrWhiteSpace(t.Identity30)).ToLookup(x=>x.Identity30,StringComparer.OrdinalIgnoreCase);
   var names=rows.ToLookup(t=>t.Title,Paths30);
   foreach(var t in rows){
    var exact=digest[t.Identity30??""].Where(p=>p!=t).ToArray();
    var other=names[t.Title].Where(p=>p!=t).ToArray();
    if(exact.Length>0)result.Add(new(t,t.CardTitle30,(t.Modified==default?"原位置离线，可能改名或迁移":"上次索引的文件摘要相同")+"\n"+t.FileName+"\n对照    "+exact[0].FileName,"身份"));
    else if(other.Length>0&&!Has("内容完全相同"))result.Add(new(t,t.Title,"仅同名，不能判定为副本\n"+t.FileName,"身份"));
   }
   return Done("使用已有的文件指纹与名称。核对时请重新扫描，绝不自动合并或删除。");
  }
  bool delivery=Has("交付|发给客户|提交成品"),sleep=Has("沉睡|搁置|很久没"),recent=Has("最近|近期|这周|本周|今天|本月");
  if(delivery){
   bool waiting=Has("没有交付|没有正式交付|没交付|未交付|待交付|没发|没提交");
   var done=data.Items.Where(t=>t.Production?.Deliveries.Count>0).Select(WorkKey45).ToHashSet();
   items=items.Where(t=>done.Contains(WorkKey45(t))!=waiting);
  }
  if(sleep)items=items.Where(t=>Dormant45(t,data.SleepDays45,day));
  if(recent){
   var from=Has("今天")?day:Has("本周|这周")?monday:Has("本月")?new DateTime(day.Year,day.Month,1):Has("月")?day.AddMonths(-SpanMonths70(q)):day.AddDays(-30);
   items=items.Where(t=>LastWork45(t)>=from&&LastWork45(t)<=now);
  }
  if(!recent&&!sleep&&!delivery&&style==""&&year==0&&!quoted.Success&&!Has("完成|草稿|全部工程|写完|完工")){
   var words=Regex.Replace(q,@"^(请|帮我|找一下|查找|搜索|找出|看看|所有|一下|给我|有关)+","").Trim();
   if(words=="")return Done("试试下方示例，或输入工程名称。");
   items=items.Where(t=>t.MatchesText30(words)||ExtraMatch70(t,words));
  }
  foreach(var t in items.OrderByDescending(LastWork45)){
   var why=string.Join("    ·    ",new[]{t.Status,Prefer40(t.Domain40,t.Group),Year(t)>1?Year(t)+" 年":"年份未知",
    delivery?((t.Production?.Deliveries.Count??0)==0?"本分支没有交付记录":"有交付记录"):"",t.Production?.Next}.Where(x=>!string.IsNullOrWhiteSpace(x)));
   result.Add(new(t,t.CardTitle30,why+"\n"+t.FileName));
  }
  return Done("按书房记录筛选。年份优先取手填年份和创作日期，缺失时取文件修改年份。"+(delivery?"交付按整部作品的登记记录判断。":""));
 }

 // 可选模型只做问句归类。端点、模型名、返回值均不写入资料库。默认没有端点、后台请求或上传。
 // 限制回复为白名单编号，拒绝从模型取用路径、代码、命令或自由文本。不转发应用资料或授权信息。
 const string ModelGuide70="只按用户问句选择最接近的检索模板。只返回从 1 开始的十进制编号。无法匹配返回 0。\n";
 // 对话模板在请求中从 1 开始编号，界面列表从 0 开始。-1 表示无法匹配，禁止默认选中第一项。
 static int PickIntent70(string s)=>int.TryParse(s.Trim(),out var n)&&n>0&&n<=examples70.Length?n-1:-1;
 static bool AllowEndpoint70(Uri uri)=>uri!=null&&uri.IsAbsoluteUri&&uri.UserInfo==""&&uri.Fragment==""&&uri.Query==""&&
  (uri.Scheme=="https"||uri.Scheme=="http"&&uri.IsLoopback);
 // 传输对象只用于注入可控测试响应，由本次请求负责释放。正式连接禁用跳转与 Cookie，
 // 只提交预览过的问句和模板，任何检索都留在本机。
 static async Task<int> ModelIntent70(Uri url,string model,string q,CancellationToken ct,HttpMessageHandler transport=null){
  if(!AllowEndpoint70(url)||string.IsNullOrWhiteSpace(q)||q.Length>500||string.IsNullOrWhiteSpace(model)||model.Length>100)
   throw new InvalidOperationException("请使用本机回环 HTTP 或 HTTPS 完整接口地址，并填写模型名和简短问题。");
  using var http=new HttpClient(transport??new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseProxy=false}){Timeout=TimeSpan.FromSeconds(25),MaxResponseContentBufferSize=32768};
  string rules=ModelGuide70+string.Join("\n",examples70.Select((t,i)=>(i+1)+" "+t));
  using var reply=await http.PostAsJsonAsync(url,new{model,messages=new[]{new{role="system",content=rules},new{role="user",content=q}},max_tokens=16},ct);
  reply.EnsureSuccessStatusCode();using var json=JsonDocument.Parse(await reply.Content.ReadAsByteArrayAsync(ct));
  return PickIntent70(json.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()??"");
 }
 void Assistant70(){
  Panel45("安格尔助手","本地问答只读。作品位置、反馈和查询结果都留在这间书房。");
  here50="home";HighlightSpaces50();
  var frame70=Head40(SettingsRoot,"安格尔助手",SButton30("更新结构索引",()=>_=RefreshMap45(Assistant70)),
   SButton30(data.AssistantOff70?"启用本地查询":"关闭助手",()=>{data.AssistantOff70=!data.AssistantOff70;askText70="";Save();Assistant70();}));
  if(data.AssistantOff70){frame70.Children.Add(SText30("已关闭助手。普通检索、作品与收件箱仍可使用。"));return;}
  var split=Split40(1.6,1);frame70.Children.Add(split);
  var dock=new DockPanel{Margin=new Thickness(0,0,14,0)};Side40(split,dock,0);var hints=new StackPanel();Side40(split,Scroll40(hints),1);
  var results=new StackPanel();var input=Input40(askText70,"搜索当前书房");input.MaxLength=500;input.VerticalContentAlignment=VerticalAlignment.Center;
  var line=new DockPanel{Margin=new Thickness(0,0,0,14)};DockPanel.SetDock(line,Dock.Top);dock.Children.Add(line);
  var run=SButton30("查询",()=>Draw(input.Text),true);DockPanel.SetDock(run,Dock.Right);line.Children.Add(run);line.Children.Add(input);dock.Children.Add(Scroll40(results));
  input.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;Draw(input.Text);}};
  void Draw(string q){
   askText70=q;input.Text=q;results.Children.Clear();var answer=AskLocal70(q,DateTime.Now);
   var block=SGroup30(results,answer.Rows.Count+" 项结果",answer.Explanation);
   var found=answer.Rows;int offset=0;
   void Page(){
    foreach(var item in found.Skip(offset).Take(20)){
     var card=SGroup30(results,item.Title,item.Reason);
     var bar=SBar30(SButton30("作品总览",()=>Overview70(item.Track)),SButton30("时间线",()=>ShowTimeline50(item.Track)));
     if(item.Tag=="备份")bar.Children.Add(SButton30("检查备份",()=>EnterVault(item.Track.FileName)));
     if(item.Tag=="反馈")bar.Children.Add(SButton30("核对批注",ReviewDesk50));
     if(item.Tag=="身份")bar.Children.Add(SButton30("核对改名",ReviewRenames30));
     card.Children.Add(bar);
    }
    offset+=20;
    if(offset<found.Count){var more=SButton30("更多结果",null);more.Click+=(_,_)=>{results.Children.Remove(more);Page();};results.Children.Add(more);}
   }
   Page();
  }
  void Intro(){
   var intro=SGroup30(results,"想从哪一部作品开始？","可以输入工程名、年份、领域，或用右边的问句查看备份和交付。默认完全离线。");
   var current=Active70();if(current!=null)intro.Children.Add(SButton30("当前参考    ·    "+current.CardTitle30,()=>Overview70(current)));
  }
  var help=SGroup30(hints,"试着问我","点选即可用当前书房的数据查询。");
  foreach(var q in examples70)help.Children.Add(SButton30(q,()=>Draw(q)));
  // 临时表单局限在当前页面。重画或离开不会悄悄存下端点，下次连接依然需要预览。
  var custom=SGroup30(hints,"可选模型","仅帮助匹配上面的查询模板。每次都先核对要发送的文字。");
  custom.Children.Add(SButton30("临时连接…",()=>{
   custom.Children.Clear();custom.Children.Add(SText30("兼容 Chat Completions 的完整地址。仅支持免密本地端点或你授权的 HTTPS 服务。不在这里填密钥。"));
   var endpoint=Input40("","完整接口 URL");var model=Input40("","模型名称");custom.Children.Add(SText30("接口地址"));custom.Children.Add(endpoint);custom.Children.Add(SText30("模型名"));custom.Children.Add(model);
   custom.Children.Add(SButton30("预览发送内容",()=>{
    string question=input.Text.Trim(),name=model.Text.Trim();
    if(!Uri.TryCreate(endpoint.Text.Trim(),UriKind.Absolute,out var url)||!AllowEndpoint70(url)||name==""||question==""){Say("请核对地址、模型名和查询内容。");return;}
    Dialog("允许本次模型归类？","仅发送下方问题、模型名和内置模板给指定接口。请检查问题中是否含私人信息。",url+"\n"+name+"\n\n"+question+"\n\n"+ModelGuide70+string.Join("\n",examples70),"仅发送这次",()=>_=Busy("匹配查询模板",async ct=>{
     var index=await ModelIntent70(url,name,question,ct);
     return ()=>{if(index<0){Say("没有找到匹配的模板。");return;}
      input.Text=examples70[index];Say("已填入建议的模板，请核对后点击查询。");};
    }));
   }));
  }));
  if(askText70=="")Intro();else Draw(askText70);
 }
}
