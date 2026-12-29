// 迁移向导的只读预检。检查结果独立于当前窗口的工程整理列表，也不持有待导入的 TrackFile。
// 本模块仅 ApplyGroups301 会修改调用者提供的目标对象，落盘、快照、撤回由向导统一负责。
using System.ComponentModel;
using System.IO;
using System.Text;

namespace Angel;
public partial class Study {
 sealed class Review301 : INotifyPropertyChanged {
  // Online 只表示可解析 RPP，仍可能有缺失素材。前三项按工程互斥统计，其余计数允许交叉。
  public int Online,Offline,Errors,MissingProjects,ExternalProjects,Affected,Count,Eligible,Selected;
  public List<ReviewLine301> Rows {get;}=new();
  public string Summary=>$"已选 {Selected} / {Eligible} 条建议    ·    共 {Count} 个工程";
  public bool CanSelect=>Selected<Eligible;
  public bool CanClear=>Selected>0;
  public event PropertyChangedEventHandler PropertyChanged;
  public void ShowTotal(){
   PropertyChanged?.Invoke(this,new(nameof(Summary)));
   PropertyChanged?.Invoke(this,new(nameof(CanSelect)));
   PropertyChanged?.Invoke(this,new(nameof(CanClear)));
  }
 }
 sealed class ReviewLine301 : INotifyPropertyChanged {
  public Review301 Owner;
  public string FileName {get;init;}
  public string Title=>Path.GetFileNameWithoutExtension(FileName);
  public string Group {get;init;}
  public string Suggestion {get;init;}
  public string Reason {get;init;}
  public string Detail {get;init;}
  public string Badge {get;init;}
  public bool Affected {get;init;}
  public bool External {get;init;}
  public bool CanPick=>Group==""&&Suggestion!="";
  public string GroupLabel=>Group!=""?"保留  "+Group:CanPick?"建议  "+Suggestion:"待判断";
  public string GroupHint=>Group!=""?"保留已有分组":Reason;
  public string Hint=>Title+"\n"+FileName+"\n"+GroupLabel+"  ·  "+GroupHint;
  public event PropertyChangedEventHandler PropertyChanged;
  bool picked;
  public bool Picked {get=>picked;set=>SetPicked(value,true);}
  // 输入只来自本地预览。可选状态同时在这里与写回处核对，禁止通过批量操作覆盖原分组。
  public void SetPicked(bool value,bool refresh){
   if(!CanPick||picked==value)return;
   picked=value;Owner.Selected+=picked?1:-1;
   PropertyChanged?.Invoke(this,new(nameof(Picked)));
   if(refresh)Owner.ShowTotal();
  }
 }
 void SelectGroups301(Review301 info,bool selected){
  foreach(var row in info.Rows)row.SetPicked(selected,false);
  // 一次批量操作只重算一次标题，防止大量建议导致数千次 WPF 布局。
  info.ShowTotal();
 }
 int ApplyGroups301(Review301 info,ShelfData target){
  var byPath=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var row in info.Rows)
   if(row.Picked&&row.CanPick)byPath.TryAdd(Norm(row.FileName),row.Suggestion);
  int n=0;
  foreach(var item in target.Items){
   // 导入时可能已解压了附件，也可能采用了另一个索引副本。不得以列表位置或同名工程匹配。
   if(string.IsNullOrEmpty(item.Group)&&byPath.Remove(Norm(item.FileName),out var suggestion)){
    item.Group=suggestion;n++;
   }
  }
  return n;
 }

 // 预检仅辨识本机文件。跳过未下载的云端占位、链接及网络盘，避免为读一次表单唤醒远端存储。
 static bool Readable301(string path,out string reason){
  reason="";
  if(!LocalPath(path)||new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network){
   reason="非本地位置，未读取";return false;
  }
  if(!File.Exists(path)){reason="文件离线或无访问权限";return false;}
  if((File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0){
   reason="文件是链接或尚未下载";return false;
  }
  return true;
 }
 // 保留问题清单，不长期保存每一条 ITEM、轨道名称和重复引用。单类超长报告仍给出准确总数。
 static string Detail301(Job job,string state){
  var r=job.Result;
  var text=new StringBuilder();
  text.AppendLine(state).AppendLine(job.FileName);
  void Section(string label,List<string> lines){
   if(lines.Count==0)return;
   const int limit=60;
   text.AppendLine().AppendLine(label+"  ·  "+lines.Count);
   foreach(var line in lines.Take(limit))text.AppendLine(line);
   if(lines.Count>limit)text.AppendLine($"其余 {lines.Count-limit} 项可在「工程整理」查看。");
  }
  if(r.Ok){
   text.AppendLine().AppendLine(r.Short);
   text.AppendLine($"本地引用 {r.Files.Count} 项，缺失 {r.Missing} 项，目录外 {r.External} 项。");
   if(r.Plugins>0)text.AppendLine($"工程记录了 {r.Plugins} 个插件实例，未加载或验证音色库。");
   Section("缺失素材",r.Lost);
   Section("需要核对的素材",r.Problems);
   Section("网络或未解析的路径，未读取",r.Other);
   Section("工程目录外的引用，换机时请一并收集",r.Outside);
  }else text.AppendLine().AppendLine(r.Error);
  Section("试听或封面路径需核对",job.Attachments);
  if(!r.Ok||r.Missing>0)text.AppendLine().AppendLine(!r.Ok?"请先核对盘符、工程位置和文件内容。":"需要恢复素材时，请进入「工程整理」核对候选并另存副本。");
  return text.ToString().TrimEnd();
 }
 // 单个项目访问失败不影响其他工程。取消要向上层传播，不能被计入异常或误报“全部检查完成”。
 async Task<Review301> Inspect301(ShelfData book,CancellationToken ct){
  return await Task.Run(async()=>{
   var info=new Review301();
   foreach(var item in book.Items){
    ct.ThrowIfCancellationRequested();
    // Refresh 会重写缓存时间和身份标识，故这里只复制分类需要的文本。profiles 启动后只读。
    var local=new TrackFile{FileName=item.FileName,Tags=item.Tags??"",Note=item.Note??"",
      Group=item.Group??"",Space=item.Space??"",Suggested=item.Suggested??""};
    var job=new Job{Item=local};
    bool offline=false;
    try{
     if(!Readable301(local.FileName,out var why)){
      offline=true;job.Result=new Report{Error=why};
     }else{
      job.Result=await Scan(local.FileName,ct).ConfigureAwait(false);
      // Scan 遇到中止时允许直接返回半份报告。这里必须再次核对令牌。
      ct.ThrowIfCancellationRequested();
     }
    }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){
     job.Result=new Report{Error=ex.GetBaseException().Message};
    }
    foreach(var (name,path) in new[]{("试听",item.Audio),("封面",item.Cover)}){
     if(string.IsNullOrEmpty(path)||path=="!")continue;
     try{
      if(!Readable301(path,out var reason))job.Attachments.Add($"{name} · {reason} · {path}");
     }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){
      job.Attachments.Add(name+" · 无法读取 · "+path);
     }
    }
    var r=job.Result;
    if(offline)info.Offline++;
    else if(!r.Ok)info.Errors++;
    else{
     info.Online++;
     if(r.Missing>0)info.MissingProjects++;
     if(r.External>0)info.ExternalProjects++;
    }
    // 文件残缺时仍可根据备注、名称等索引文本给出建议，不使用只解析了一半的工程内容。
    if(!r.Ok)job.Result=null;
    SuggestFor(job);
    job.Result=r;
    bool issue=!r.Ok||r.Missing+r.Remote+r.Problems.Count+job.Attachments.Count>0;
    string state=offline?"工程离线":!r.Ok?"读取异常":r.Missing>0?$"缺失 {r.Missing} 项":
     r.Problems.Count>0?"媒体异常":r.Remote>0?"路径未核实":job.Attachments.Count>0?"关联失效":
     r.External>0?$"外部 {r.External} 项":"引用正常";
    var line=new ReviewLine301{Owner=info,FileName=job.FileName,Group=local.Group,Suggestion=job.Suggest,
     Reason=job.Why,Detail=Detail301(job,state),Badge=state,Affected=issue,External=r.Ok&&r.External>0};
    if(issue)info.Affected++;
    if(line.CanPick)info.Eligible++;
    info.Rows.Add(line);info.Count++;
   }
   ct.ThrowIfCancellationRequested();
   return info;
  },ct).ConfigureAwait(false);
 }
}
