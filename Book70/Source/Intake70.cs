// 6.1 资料监视。目录由用户显式选择，定时器只查看一层本地文件的元数据。
// 绑定动作仍由收件箱统一复核。刷新、撤销与换库均不移动源文件，JSON 反馈必须走客户审听的校验入口。
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace Angel;
public sealed record Alias70(string Project,string Prefix);
public sealed partial class ShelfData{
 public List<string> WatchFolders70{get;set;}=[];
 public List<Alias70> Aliases70{get;set;}=[];
 public Dictionary<string,DateTime> ReturnAfter70{get;set;}=new();
 public bool AssistantOff70{get;set;}
}
public partial class Study{
 // 这里处理旧 JSON 的空集合和越界值，不探测目录是否存在，避免在窗口初始化时唤醒离线盘。
 // 迁移后的目录许可和自动任务由导入路径另行撤销，不能仅依靠此处的路径过滤。
 static void NormalizeDesk70(ShelfData book){
  book.Quick70=(book.Quick70??[]).Where(n=>!string.IsNullOrWhiteSpace(n)).Distinct().Take(8).ToList();
  book.WatchFolders70=(book.WatchFolders70??[]).Where(x=>!string.IsNullOrWhiteSpace(x)&&LocalPath(x)).Distinct(Paths30).Take(20).ToList();
  book.Aliases70=(book.Aliases70??[]).Where(x=>x!=null&&!string.IsNullOrEmpty(x.Project)&&!string.IsNullOrWhiteSpace(x.Prefix)).ToList();
  book.DayNotes70??=[];book.DayNotes70.RemoveAll(n=>n==null||string.IsNullOrWhiteSpace(n.Project));
  book.RecallDays70=Math.Clamp(book.RecallDays70,1,365);
  book.ReturnAfter70??=new();book.CacheLimit70=Math.Clamp(book.CacheLimit70,64,65536);
  if(book.Cleanup70 is not ("容量上限" or "闲置 30 天"))book.Cleanup70="手动";
 }
 sealed record Incoming70(string PathName,string Kind,long Bytes,DateTime Changed);
 // 每个根只看第一层，父级也要检查重定向。8000 是所有目录共用的候选上限，
 // 达到上限将返回不完整列表并报告原因，不可用本次缺席推断用户删除了文件。
 static Incoming70[] IntakeFiles70(string[] roots,CancellationToken ct,List<string> issues){
  var rows=new List<Incoming70>();
  var opt=new EnumerationOptions{RecurseSubdirectories=false,AttributesToSkip=FileAttributes.Hidden|FileAttributes.System|FileAttributes.Offline|FileAttributes.ReparsePoint};
  foreach(var root70 in roots.Distinct(Paths30)){
   ct.ThrowIfCancellationRequested();
   try{
    if(!LocalPath(root70))continue;
    var dir=new DirectoryInfo(root70);
    for(var p=dir;p!=null;p=p.Parent)if((p.Attributes&(FileAttributes.Offline|FileAttributes.ReparsePoint))!=0)throw new IOException("目录离线或含重定向。");
    foreach(var f in dir.EnumerateFiles("*",opt)){
     ct.ThrowIfCancellationRequested();
     var kind=IsAudio(f.Name)?ClassAudio50(f.FullName):eq(f.Extension,".json")?"待核反馈":FileRole60(f.Name);
     if(kind==""||f.Length==0)continue;
     rows.Add(new(f.FullName,kind,f.Length,f.LastWriteTimeUtc));
     if(rows.Count>=8000){issues.Add("达到本次监视上限 8000 项，请缩小目录范围。");return rows.ToArray();}
    }
   }catch(Exception ex)when(ex is not OperationCanceledException){issues.Add(root70+"    "+ex.Message);}
  }
  return rows.OrderByDescending(x=>x.Changed).ToArray();
 }
 // 使用最长的明确前缀。两个工程同名时拒绝猜测；手填别名仍只给出建议，不会越过最后的确认。
 static (TrackFile item,string reason) Owner70(ShelfData d,string path){
  var name=Path.GetFileNameWithoutExtension(path);
  foreach(var useAlias in new[]{true,false}){
   var candidates=useAlias?d.Aliases70.Select(a=>(a.Project,a.Prefix)):d.Items.Select(t=>(t.ProjectId,t.Title));
   var matches=candidates.Where(p=>p.Item2.Length>0&&name.StartsWith(p.Item2,StringComparison.OrdinalIgnoreCase)).OrderByDescending(p=>p.Item2.Length).ToArray();
   if(matches.Length==0)continue;
   var best=matches.Where(v=>v.Item2.Length==matches[0].Item2.Length).Select(v=>v.Item1).Distinct().ToArray();
   if(best.Length==1&&d.Items.FirstOrDefault(t=>t.ProjectId==best[0]) is {} found)return(found,(useAlias?"本地命名规则":"文件名前缀")+"  ·  "+matches[0].Item2);
   return(null,"有多个同名工程，需手动区分");
  }
  return(null,"未匹配到唯一作品");
 }
 // 与工程扫描共享候选去重集合。收到 JSON 只能提醒，反馈批次须走客户审听页校验。
 // 长度和时间用于识别候选是否变化，不能代替提交时的正式核对。
 static void SuggestWatched70(ShelfData d,Review50 review,CancellationToken ct,Action<Suggestion50> add,HashSet<string> sources){
  if(d.WatchFolders70.Count==0)return;
  var seen=review.Rows.Select(v=>v.Value).ToHashSet(Paths30);
  foreach(var f in IntakeFiles70(d.WatchFolders70.ToArray(),ct,review.Problems)){
   if(f.Kind=="待核反馈"||sources.Contains(f.PathName)||!seen.Add(f.PathName))continue;
   var (t,why)=Owner70(d,f.PathName);
   if(t==null||Known50(t,f.PathName)||t.Linked60.Any(a=>eq(a.File,f.PathName)))continue;
   add(new(t,f.Kind,f.PathName,why+"，由资料监视发现，需核对。",f.Bytes+"|"+f.Changed.Ticks){Confidence=67});
  }
 }
 Dictionary<string,(long,DateTime)> watched70;
 // 第一轮仅建立基线。异步返回时同时核对库对象和目录顺序，防止切库或撤回监视后发出旧通知。
 async Task ProbeWatch70(ShelfData book,CancellationToken token){
  var paths=book.WatchFolders70.ToArray();
  var list=await Task.Run(()=>IntakeFiles70(paths,token,[]),token);
  if(data!=book||token.IsCancellationRequested||!book.WatchFolders70.SequenceEqual(paths))return;
  var next=list.GroupBy(x=>x.PathName,Paths30).ToDictionary(g=>g.Key,g=>(g.First().Bytes,g.First().Changed),Paths30);
  if(watched70!=null){
   int n=next.Count(p=>!watched70.TryGetValue(p.Key,out var old)||old!=p.Value);
   if(n>0){InvalidateInbox50();Say("资料监视发现 "+n+" 个新文件或新版本，前往收件箱核对。");}
  }
  watched70=next;
 }
 void WatchDesk70(){
  Panel45("资料监视","仅监视所选文件夹的第一层。新增文件只提醒，绝不自动导入。");
  var root70=Head40(SettingsRoot,"资料监视",SButton30("待整理收件箱",Inbox50),SButton30("客户反馈",ClientReview60),SButton30("添加目录",()=>{
   var path=PickFolder("选择导出、文稿、插画或反馈文件夹",null);if(path==null)return;
   if(!LocalPath(path)||data.WatchFolders70.Count>=20){Say("最多关注 20 个本地目录。");return;}
   if(!data.WatchFolders70.Contains(path,Paths30)){data.WatchFolders70.Add(path);watched70=null;Save();}WatchDesk70();
  },true));
  var grid=Split40(.92,1.2);root70.Children.Add(grid);
  var a=new StackPanel();var b=new StackPanel();Side40(grid,Scroll40(a),0);Side40(grid,Scroll40(b),1);
  SGroup30(a,"关注位置",data.Paused30?"后台已暂停。此页仍可手动预览。":"服务开启时定期检查，初次建立基线后提示变化。");
  foreach(var dir in data.WatchFolders70){
   var row=SGroup30(a,Path.GetFileName(dir),dir);
   row.Children.Add(SButton30("停止关注",()=>{data.WatchFolders70.Remove(dir);watched70=null;Save();WatchDesk70();}));
  }
  var rules=SGroup30(a,"文件名前缀","将常用缩写或客户编号关联到工程。相同长度的前缀有歧义时暂不推荐。");
  var input=Input40("","例如 HIRU_");rules.Children.Add(input);
  var assign=SButton30("关联工程  ▾",null);
  assign.Click+=(_,_)=>{
   var key=input.Text.Trim();
   if(key.Length is <1 or >80||data.Items.Count==0){Say("请填写 1 至 80 字的前缀，并先收录工程。");return;}
   var dict=data.Items.Select((t,i)=>(t,k:$"{i+1}   {t.CardTitle30}")).ToDictionary(x=>x.k,x=>x.t);
   Menu(assign,dict.Keys,label=>{data.Aliases70.RemoveAll(x=>eq(x.Prefix,key));data.Aliases70.Add(new(dict[label].ProjectId,key));Save();WatchDesk70();});
  };
  rules.Children.Add(assign);
  foreach(var p in data.Aliases70){
   var title=data.Items.FirstOrDefault(t=>t.ProjectId==p.Project)?.Title??"已移出";
   rules.Children.Add(SButton30("解除   "+p.Prefix+" → "+title,()=>{data.Aliases70.Remove(p);Save();WatchDesk70();}));
  }
  var owner=data;var roots=owner.WatchFolders70.ToArray();
  async Task Load(){
   var errors=new List<string>();
   var files=await Task.Run(()=>IntakeFiles70(roots,default,errors));
   if(owner!=data||!SettingsRoot.Children.Contains(root70))return;
   SGroup30(b,"最近的资料",files.Length+" 项，展示最近 40 项。JSON 只作候选，在客户审听核对批次。");
   foreach(var error in errors)b.Children.Add(SText30(error));
   foreach(var f in files.Take(40)){
    var match=Owner70(data,f.PathName);
    var panel=SGroup30(b,Path.GetFileName(f.PathName),f.Kind+"     "+Bytes(f.Bytes)+"     "+f.Changed.ToLocalTime().ToString("g")+"\n"+(f.Kind=="待核反馈"?"待检查批次":match.item?.CardTitle30??match.reason));
    panel.Children.Add(SBar30(SButton30("定位",()=>Locate(f.PathName)),f.Kind=="待核反馈"?SButton30("核对反馈",ClientReview60):IsAudio(f.PathName)?SButton30("试听",()=>Hear70(f.PathName)):SButton30("核对归属",Inbox50)));
   }
  }
  _=Load();
 }
 void Hear70(string file){
  if(!IsAudio(file)||!Readable301(file,out _)){Say("音频暂时不可用，请重新定位。");return;}
  ListenFrom(null);room30.FromAttachment(file);
 }
 sealed partial class Tray50{
  Button tiers;double savedOffset70;
  HashSet<string> folded70=[],open70=[];
  // 自动折叠只影响显示，不能改变勾选或提交范围。风险组默认展开，手动选择在本次收件箱内优先。
  bool Expanded70(Suggestion50[] group){
   string key=WorkKey45(group[0].Track);
   return group.Length==1||open70.Contains(key)||(!folded70.Contains(key)&&(group.Length<=3||group.Any(x=>x.Kind=="风险")));
  }
  static string ShortLabel70(Suggestion50 row,Suggestion50[] group){
   if(group.Length==1)return row.Label;
   if(AudioKind50(row.Kind)||FileKinds60.Contains(row.Kind)){
    var parent=Path.GetDirectoryName(row.Value)??"";
    return (eq(row.Track.Dir,parent)?"工程目录":Path.GetFileName(parent))+"    "+StampText70(row.Signature);
   }
   return row.Track.Title;
  }
  static string StampText70(string text){
   var parts=text.Split('|');
   if(parts.Length!=2||!long.TryParse(parts[0],out var bytes)||!long.TryParse(parts[1],out var utc)||utc<0||utc>DateTime.MaxValue.Ticks)return "";
   return Bytes(bytes)+"  "+new DateTime(utc,DateTimeKind.Utc).ToLocalTime().ToString("MM/dd HH:mm");
  }
  void Header70(Suggestion50[] pack){
   if(pack.Length<2)return;
   var top=pack[0];var key=WorkKey45(top.Track);var expanded=Expanded70(pack);
   var header=new DockPanel{Margin=new Thickness(0,2,0,6)};
   int numbered=pack.Count(x=>AudioKind50(x.Kind)&&Regex.IsMatch(Path.GetFileNameWithoutExtension(x.Value),@"\d+$"));
   if(pack.Any(x=>x.Kind!="风险"))PRight(header,Action("整组复核",()=>Ask(pack.Where(x=>x.Kind!="风险").ToArray(),false)));
   var title=(expanded?"▾   ":"▸   ")+(book.Items.FirstOrDefault(x=>x.ProjectId==key)?.CardTitle30??top.Track.Title)+"    ·    "+pack.Length+" 项"+(numbered>=3?"   编号音频":"");
   header.Children.Add(Action(title,()=>{
    savedOffset70=cards.VerticalOffset;
    if(expanded){folded70.Add(key);open70.Remove(key);}else{folded70.Remove(key);open70.Add(key);}
    focus=top;Render();
   }));
   left.Children.Add(header);
  }
  // 同名也可能来自不同版本。比对按钮只读相关文件，逐一核对扫描戳，不按内容相同自动移除。
  void CompareNames70(Suggestion50 row,Panel panel){
   var group=review.Rows.Where(x=>AudioKind50(x.Kind)&&eq(x.Label,row.Label)).DistinctBy(x=>x.Value,Paths30).ToArray();
   panel.Children.Add(host.SText30(StampText70(row.Signature)));
   panel.Children.Add(host.SBar30(Action("试听",()=>host.Hear70(row.Value)),Action(group.Length>1?"比对同名文件":"查看音频信息",()=>_=host.Busy("核对音频",async ct=>{
    var result=await Task.Run(()=>{
     var lines=new List<string>();var hashes=new HashSet<string>();
     foreach(var item in group){
      ct.ThrowIfCancellationRequested();
      if(!StillValid50(item,ct))throw new IOException("文件已变化，请重新扫描。");
      string duration="时长不可读";
      try{using var stream=Decode(item.Value);duration=stream.TotalTime.ToString(@"hh\:mm\:ss\.fff");}catch(Exception e)when(e is not OperationCanceledException){}
      string hash=Fingerprint30(item.Value,ct);hashes.Add(hash);
      if(!StillValid50(item,ct))throw new IOException("核对时文件发生变化。");
      lines.Add(item.Value+"\n"+duration+"    "+StampText70(item.Signature)+"    "+hash[..12]);
     }
     return(hashes.Count,lines);
    },ct);
    return ()=>host.Dialog("文件内容核对",group.Length+" 份文件    ·    "+result.Count+" 种字节内容，未修改关联。",string.Join("\n\n",result.lines));
   }))));
  }
 }
}
