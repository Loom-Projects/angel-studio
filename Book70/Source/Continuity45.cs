// 4.5 创作交接与快速开题。由首页、全局搜索和作品菜单调用，只在选定目的地新建草稿。
// 不启动猜测的 REAPER，不编辑模板或旧工程。与制作端的唯一可写交接面是已连接的 .study。
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace Angel;
public sealed partial class ShelfData {
 public string LastSeed45 {get;set;}="";
 public string DraftFolder45 {get;set;}="";
}
public partial class Study {
 static void NormalizeFlow45(ShelfData book){
  book.LastSeed45??="";book.DraftFolder45??="";
  foreach(var x in book.Items){
   x.ListenNotes??=[];x.References??=[];x.Prints??=[];x.Origins??=new();x.Approved??="";x.ApprovedStamp??="";x.Bundle??=[];
   if(x.ListenNotes.Any(n=>n==null||string.IsNullOrWhiteSpace(n.Id)||string.IsNullOrWhiteSpace(n.Token))||x.Bundle.Any(b=>b==null))
    throw new InvalidDataException("试听批注或附件记录不完整。");
   foreach(var n in x.ListenNotes){n.Text??="";n.Stamp??="";n.PathName??="";if(n.Done)n.Stage45="已完成";}
   x.References.RemoveAll(string.IsNullOrWhiteSpace);x.Prints.RemoveAll(string.IsNullOrWhiteSpace);
  }
 }
 // 路径变化不为音频重新盖章。旧定稿、起点和批注只有经文件版本复核才可继续使用。
 static void MapFlow45(ShelfData book,Func<string,string> map){
  foreach(var x in book.Items){
   foreach(var n in x.ListenNotes)n.PathName=map(n.PathName);
   x.Approved=map(x.Approved);x.References=x.References.Select(map).ToList();x.Prints=x.Prints.Select(map).ToList();
   x.Bundle=x.Bundle.Select(p=>p with {File=map(p.File)}).ToList();
   var moved=new Dictionary<string,double>(Paths30);
   foreach(var pair in x.Origins)if(!moved.TryAdd(map(pair.Key),pair.Value))throw new IOException("两个不同的音频起点将合并到同一位置。请先复核路径。");
   x.Origins=moved;
  }
 }
 // ANGEL2_CONTINUE 只用于卡片明确发起的续写。清除继承变量，避免普通打开或新建时意外跳转。
 static void ContinueEnv45(ProcessStartInfo start,bool explicitResume,TrackFile x){
  start.Environment.Remove("ANGEL2_CONTINUE");
  if(explicitResume&&x!=null&&Allowed(x.FileName))start.Environment["ANGEL2_CONTINUE"]=Norm(x.FileName);
 }
 void Continue45(TrackFile x){
  if(x==null)return;
  if(!File.Exists(x.FileName)){x.Refresh();GoTo(x);return;}
  Start(x,null,false,true);
 }
 string Continuity45(TrackFile x){
  if(x==null)return "";
  var flow=FlowFor(x);var words=new List<string>();
  if(flow.Page!=""||flow.Next!=""||flow.Position>0){
   var time=TimeSpan.FromSeconds(flow.Position);
   words.Add((flow.Next!=""?"已固定":"上次")+" "+flow.Page+" "+(long)time.TotalMinutes+":"+time.ToString(@"ss\.f"));
  }
  if(flow.Next!="")words.Add("下一步 "+flow.Next);
  if(flow.OpenCount>0)words.Add("待听 "+flow.OpenCount);
  return string.Join("  ·  ",words);
 }
 void SharePage45(TrackFile x){
  var flow=FlowFor(x);
  Dialog(x.ShareReview?"撤回此作品共享":"授权此作品共享",
   "此开关控制本机 MCP 对该作品的正文和下一步访问。工作台仍能读取本地有效批注，不会上传文件。",
   "作品　"+x.Title+"\n"+(linked45==""?"需先在设置里连接已有的安格尔工作台。":Continuity45(x)),
   linked45==""?"选择工作台":x.ShareReview?"撤回共享":"确认授权",()=>{
    if(linked45==""){PickTarget30("连接");return;}
    bool before=x.ShareReview;x.ShareReview=!before;
    if(!PublishStudy(x)){x.ShareReview=before;return;}
    Save();Say(x.ShareReview?"已授权当前作品。":"已撤回当前作品的 MCP 访问。");
   });
 }
 // 用户可为首次开题选择工作台骨架或内置的纯轨道骨架。缺少原模板时不伪造同名骨架。
 Dictionary<string,Seed> Seeds45(){
  var choices=DraftChoices();
  choices.TryAdd("电子  ·  速写",new("electronic","速写",["鼓组","低音","和声","主奏","氛围","过门"]));
  choices.TryAdd("管弦  ·  分组草稿",new("orchestra","分组草稿",["木管","铜管","打击乐","弦乐"]));
  choices.TryAdd("流行／术曲  ·  人声草稿",new("pop","人声草稿",["主唱","和声","鼓组","贝斯","键盘"]));
  return choices;
 }
 static string UniqueDraft45(string folder,DateTime time){
  string label="未命名 "+time.ToString("yyyyMMdd-HHmm");
  for(int n=1;n<=9999;n++){
   string path=Path.Combine(folder,label+(n==1?"":"-"+n)+".rpp");
   if(!File.Exists(path)&&!Directory.Exists(path))return path;
  }
  throw new IOException("同名工程太多，请另选文件夹。");
 }
 void QuickStart45(){
  try{
   if(data.DraftFolder45!=""&&Directory.Exists(data.DraftFolder45)&&Seeds45().TryGetValue(data.LastSeed45,out var previous)){
    CreateSketch45(data.LastSeed45,previous,data.DraftFolder45);return;
   }
   ChooseSeed45();
  }catch(Exception ex){Dialog("暂时不能开题",ex.Message);}
 }
 void ChooseSeed45(){
  var seeds=Seeds45();
  Menu(New,seeds.Keys,label=>{
   var dlg=new OpenFolderDialog{Title="选择新草稿目录 · 记住骨架并创建第一份工程"};
   if(dlg.ShowDialog(this)==true)CreateSketch45(label,seeds[label],dlg.FolderName);
  });
 }
 void CreateSketch45(string label,Seed seed,string directory){
  try{
   var dest=UniqueDraft45(directory,DateTime.Now);
   if(!Allowed(dest)||!LocalPath(dest)||Within(appRoot45,dest)||(linked45!=""&&Within(linked45,dest)))throw new IOException("请选择软件和工作台目录以外的本机文件夹。");
   WriteDraft(dest,PrepareDraft(new Idea{Title=Path.GetFileNameWithoutExtension(dest)},seed));
   var item=AddFile(dest,true);item.Space=seed.Space;item.Status="草稿";data.LastSeed45=label;data.DraftFolder45=directory;
   Save();if(!Write())return;
   if(launchRoot!=""||data.Program30!="")Start(item,null,false);
   else{GoTo(item);Say("已在所选目录新建草稿。下次将沿用此骨架。");}
  }catch(Exception ex){Dialog("开题未完成",ex.Message);}
 }
}
