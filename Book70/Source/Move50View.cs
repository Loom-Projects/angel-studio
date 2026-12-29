// 搬家向导：仅勾选后的预览与确认会进入复制。目标变动、勾选变动、附件策略变动均使旧预览失效。
// 本页无删除源工程/替换原位置的入口；撤回只对清单完全一致的新副本做同卷目录改名。
using System.IO;
using System.Windows;
using System.Windows.Controls;
namespace Angel;
public partial class Study {
 void MovePage50(){
  NormalizeVersions30();NormalizeInbox50(data);EndBoardWork30();DismissMenu();
  Go30(BoardRoot,Tidy,"仅在目标盘新建副本。原工程、素材和书房里的原路径全部保留。");
  MarkPanel50("工程搬家");
  new MoveDesk50(this).Show();
 }
 sealed class MoveDesk50(Study host) {
  readonly ShelfData book=host.data;
  readonly HashSet<TrackFile> chosen=[];
  readonly TextBox query=Input40("","按工程名、路径或标签筛选");
  readonly StackPanel list=new(),details=new();
  readonly ScrollViewer scroll=Scroll40(new StackPanel());
  readonly TextBlock count=PText("",13,"coral",true);
  string target="";
  int page;
  bool extras;
  Route50 plan;
  bool Alive=>host.data==book&&host.BoardRoot.Children.OfType<DockPanel>().FirstOrDefault()?.Tag==this;
  Button Act(string name,Action action,bool primary=false)=>host.SButton30(name,action,primary);
  public void Show(){
   var root=host.Head40(host.BoardRoot,"工程搬家助手",Act("待整理收件箱",host.Inbox50),Act("搬家记录",History));
   root.Tag=this;
   var grid=Split40(1,1.42);root.Children.Add(grid);
   var side=new DockPanel();Side40(grid,side,0);scroll.Content=details;Side40(grid,scroll,1);
   var controls=new StackPanel();DockPanel.SetDock(controls,Dock.Top);side.Children.Add(controls);
   controls.Children.Add(count);controls.Children.Add(host.Labeled40("按工程名、路径或标签查找",query));
   controls.Children.Add(host.SBar30(Act("选中结果",()=>{chosen.UnionWith(Filtered());Draw();Reset();}),
    Act("清空",()=>{chosen.Clear();Draw();Reset();})));
   side.Children.Add(Scroll40(list));query.TextChanged+=(_,_)=>{page=0;Draw();};
   Draw();Reset();
  }
  IEnumerable<TrackFile> Filtered()=>book.Items.Where(t=>t.MatchesText30(query.Text.Trim()));
  void Draw(){
   list.Children.Clear();var rows=Filtered().ToArray();const int size=24;
   page=Math.Clamp(page,0,Math.Max(0,(rows.Length-1)/size));
   if(rows.Length>size)list.Children.Add(host.SBar30(Act("‹",()=>{page--;Draw();}),Act("›",()=>{page++;Draw();}),host.SText30($"{page+1} / {(rows.Length+size-1)/size}")));
   foreach(var t in rows.Skip(page*size).Take(size)){
    var value=new StackPanel();value.Children.Add(PText(t.Title,14,"ink",true));value.Children.Add(PText(t.Dir,11,"sub"));
    var box=new CheckBox{Content=value,ToolTip=t.FileName,IsChecked=chosen.Contains(t),Margin=new Thickness(0,12,8,4),Padding=new Thickness(9,0,0,0),
     VerticalContentAlignment=VerticalAlignment.Center};
    box.SetResourceReference(FrameworkElement.StyleProperty,"pickStyle");
    box.Click+=(_,_)=>{if(box.IsChecked==true)chosen.Add(t);else chosen.Remove(t);Reset();};
    list.Children.Add(box);
   }
  }
  void Reset(){
   plan=null;Destination();
  }
  void Destination(){
   count.Text=$"已选 {chosen.Count} / {book.Items.Count} 份工程";details.Children.Clear();scroll.ScrollToHome();
   var card=host.SGroup30(details,"01    选择目标位置",target==""?"请选择现有工程目录以外的本地文件夹。书房将在其中创建新的独立目录。":target);
   var include=new CheckBox{Content="一并复制关联导出、分轨、参考、资料及封面",IsChecked=extras,Margin=new Thickness(0,4,0,12),Padding=new Thickness(9,0,0,0)};
   include.SetResourceReference(FrameworkElement.StyleProperty,"pickStyle");
   include.Click+=(_,_)=>{extras=include.IsChecked==true;Reset();};card.Children.Add(include);
   var preview=Act("预览与估算",()=>_=Preview(),true);preview.IsEnabled=chosen.Count>0&&target!="";
   card.Children.Add(host.SBar30(Act("选择目录",()=>{
    var choice=host.PickFolder("选择新副本的上级目录",target);
    if(choice!=null){target=choice;Reset();}
   }),preview));
   if(plan==null){
    host.SGroup30(details,"02    核对文件与容量","逐份检查工程，按内容摘要与后缀复用共用素材。遇到缺失、网络路径、子工程或异常引用时停止。");
    host.SGroup30(details,"03    确认复制","副本使用相对路径。只收集工程的 FILE 媒体及明确勾选的附件。请在新设备单独准备插件、音源库与授权。");
    return;
   }
   var p=plan;
   var facts=host.SGroup30(details,"02    文件清单",MoveSummary50(p));
   facts.Children.Add(Act("展开来源与去向",()=>host.Dialog("核对逐文件清单","同内容、同后缀文件只复制一份。",MoveDetails50(p))));
   string final=MoveFolder50(target,p.Id);
   var action=host.SGroup30(details,"03    确认复制",final);
   var copy=Act("核对并创建副本",()=>host.Dialog("确认新建搬家副本",MoveSummary50(p)+"\n只重写副本中的媒体路径。插件与音源库需另行准备。",final,"开始复制",()=>_=Create(p)),true);
   copy.IsEnabled=p.Required<=p.Free;action.Children.Add(copy);
   if(!copy.IsEnabled)action.Children.Add(host.SText30("空间不足。请减少勾选或改选目标盘。"));
  }
  // 预检使用本次所选记录的不可变路径快照。服务在后台刷新时不会改变本次目标。
  public async Task Preview(){
   var files=chosen.Select(x=>new TrackFile{
    FileName=x.FileName,Audio=x.Audio,Approved=x.Approved,Cover=x.Cover,Prints=x.Prints.ToList(),
    Stems50=x.Stems50.ToList(),References50=x.References50.ToList(),
    Production=new(){Files=x.Production?.Files.Select(f=>new WorkFile45{Path=f.Path}).ToList()??[]}
   }).ToArray();
   string folder=target;bool include=extras;
   await host.Busy("检查引用并计算去重后容量",async ct=>{
    var progress=host.ProgressLine50(ct);
    var p=await Task.Run(()=>PlanMove50(files,folder,include,ct,progress),ct);
    return ()=>{if(Alive){plan=p;Destination();}};
   });
  }
  async Task Create(Route50 p){
   if(!Alive||plan!=p)return;
   await host.Busy("逐项复制并核对文件，正在验证副本引用",async ct=>{
    var progress=host.ProgressLine50(ct);
    var result=await Task.Run(()=>CopyMove50(p,ct,progress),ct);
    return ()=>{
     string path=MoveFolder50(result.Parent,result.Id);
     if(host.data!=book){host.Dialog("副本已生成","已切换书房，未登记到其他索引。",path);return;}
     book.Moves50.Insert(0,result);host.Save();bool saved=host.Write();plan=null;History();
     host.Dialog("副本与媒体引用已核对",saved?"原工程和原索引路径保留。可从搬家记录复核或撤回。":"索引暂未保存，请保留新目录与清单。",path,"查看目录",()=>host.FolderView30(path));
    };
   });
  }
  public void History(){
   details.Children.Clear();scroll.ScrollToHome();
   var top=host.SGroup30(details,"搬家记录","撤回会将未改动的副本改名为保留目录，可再次恢复。任何文件有变化都会停止操作，不会清除文件。");
   top.Children.Add(Act("返回预览",Destination));
   if(book.Moves50.Count==0)top.Children.Add(host.SText30("成功生成并核验的副本会显示在这里。"));
   foreach(var record in book.Moves50){
    var path=MoveFolder50(record.Parent,record.Id,record.Parked);
    string verb=record.Parked?"恢复副本":"撤回副本";
    var entry=host.SGroup30(details,$"{record.Created:yyyy.MM.dd HH:mm}　·　"+(record.Parked?"已撤回":"已复制"),
     $"{record.Projects} 份工程　{record.Files} 个文件\n{path}");
    entry.Children.Add(host.SBar30(Act("重新核对",()=>_=Check(record,false),true),Act("定位清单",()=>{
      if(!LocalPath(path))throw new IOException("只支持本地清单。");host.Locate(Path.Combine(path,Manifest50));
     }),Act(verb,()=>host.Dialog(verb,"将完整核对后改名，已打开此副本时请先关闭相关窗口。原始工程不受影响。",
      path+"\n→ "+MoveFolder50(record.Parent,record.Id,!record.Parked),verb,()=>_=Check(record,true)))));
   }
  }
  async Task Check(MoveRecord50 record,bool change){
   if(!Alive||!book.Moves50.Contains(record))return;
   await host.Busy("核对搬家清单及全部媒体",async ct=>{
    var progress=host.ProgressLine50(ct);
    await Task.Run(()=>CheckMove50(record,change,ct,progress),ct);
    return ()=>{
     if(change){
      record.Parked=!record.Parked;host.Save();History();
      if(!host.Write()){
       host.Dialog("副本改名完成，记录尚未保存","请保留新位置，核对书房索引状态。",MoveFolder50(record.Parent,record.Id,record.Parked));
       return;
      }
     }
     host.Say("副本内容与清单一致。"+(change?(record.Parked?"已移入撤回保留目录。":"已恢复副本。"):""));
    };
   });
  }
#if DEBUG
  // 仅供自动化测试填充隔离工程和目标目录，不绕过预检或调用生产复制按钮。
  public void SelectFixture(TrackFile[] items,string folder){chosen.UnionWith(items);target=folder;Draw();Reset();}
#endif
 }
}
