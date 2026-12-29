// 作品归集与制作流程。相似度只提供可解释的候选，不自动下结论。
// 所有合并、拆分、归入灵感与封存动作均保留原始工程，且与磁盘上的归档和删除分开。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
namespace Angel;
public partial class Study {
 sealed partial class WorksDesk45 {
  void Overview(){
   var versions=groups[WorkKey45(x)];var leader=Head45(versions);
   var intro=Group("作品与分支",versions.Length==1?"独立工程。可手动加入同一作品的其他版本，也可先比较结构。":
    $"本作有 {versions.Length} 份工程。主工程是《{leader.CardTitle30}》。下方资料与进度随所选分支切换。");
   var preview=new DockPanel{Margin=new Thickness(0,0,0,6)};
   var cover=new Border{Width=100,Height=100,CornerRadius=new CornerRadius(7),Background=x.Jacket,Margin=new Thickness(0,0,16,0)};
   preview.Children.Add(cover);
   var right=new StackPanel();preview.Children.Add(right);intro.Children.Add(preview);
   var status=FinalState45(x) switch{"current"=>"定稿有效","offline"=>"定稿离线","changed"=>"定稿变更待核对","unverified"=>"定稿未核实",_=>"未定稿"};
   var summary=string.Join("   ·   ",new[]{x.Status,First40(x.Kind40,x.Domain40,x.Group),status}.Where(s=>!string.IsNullOrWhiteSpace(s)));
   right.Children.Add(PText(summary,14,"coral",true));
   right.Children.Add(Hint(x.FileName));
   right.Children.Add(Bar(ActionButton("比较结构",()=>_=FindSimilar(),true),ActionButton("手动归集",ManualGroup),
    ActionButton("已忽略",ReviewIgnored)));
   intro.Children.Add(PColumns(PField("作品名",Entry(x.Dossier.Title,v=>x.Dossier.Title=v)),
    PField("分支 / 版本标识",Entry(p.Branch,v=>p.Branch=v))));
   intro.Children.Add(PColumns(PField("系列",Entry(x.Series40,v=>x.Series40=v, false,70)),
    PField("专辑",Entry(x.Album40,v=>x.Album40=v,false,70))));
   if(versions.Length>1){
    var controls=Group("同一作品的工程","版本树保留原来的说明、主版和父子关系。归集主工程用于本页作品导航。");
    foreach(var member in versions.Take(12)){
     var row=new DockPanel{Margin=new Thickness(0,2,0,4)};
     var b=ActionButton(member==x?"当前":"切换",()=>{x=member;DrawLeft();Render();},member==x);
     DockPanel.SetDock(b,Dock.Right);row.Children.Add(b);
     if(member!=x){
      var compare=ActionButton("比较此版",()=>_=DiffWith(member));
      DockPanel.SetDock(compare,Dock.Right);row.Children.Add(compare);
     }
     var label=PText((member==leader?"主  ·  ":"")+member.Title+"   "+member.Production?.Branch,13);
     label.ToolTip=member.FileName;row.Children.Add(label);controls.Children.Add(row);
    }
    if(versions.Length>12)controls.Children.Add(Hint("可用顶部「切换工程」查找其余版本。"));
    var links=Bar(ActionButton("查看版本树",()=>host.OpenDossier(x)));
    if(x!=leader)links.Children.Add(ActionButton("设为主工程",()=>Confirm("切换归集主工程","仅改变该组在作品列表中的默认入口。",()=>{
     Promote45(book,x);Save();Refresh(true);
    })));
    links.Children.Add(ActionButton("拆为独立作品",()=>Confirm("拆出当前工程",x.FileName+"\n原工程、档案、音频、交付与署名记录均保留。",()=>{
     Detach45(book,x);Save();Refresh(true);
    })));
    controls.Children.Add(links);
   }
   var media=Group("音频与资料","整曲与正式导出由回听页核对。附件只记录本地路径，移除关联不会删除文件。");
   media.Children.Add(Bar(ActionButton("版本与定稿",()=>host.OpenReview45(x)),ActionButton("关联音频",()=>AddFiles(true)),
    ActionButton("关联资料",()=>AddFiles(false))));
   var audio=x.Prints.Concat(new[]{x.Approved,x.Audio}).Where(f=>!string.IsNullOrWhiteSpace(f)&&f!="!").Distinct(Paths30).ToArray();
   foreach(string path in audio.Take(8)){
    var line=new DockPanel();
    // 保持行内操作与所见路径一致，避免审听时误选了默认整曲或另一条定稿。
    if(IsAudio(path)){
     var verify=ActionButton("审听并核对",()=>host.VerifyMix45(x,path));
     DockPanel.SetDock(verify,Dock.Right);line.Children.Add(verify);
    }
    line.Children.Add(Hint((eq(path,x.Approved)?"定稿记录":x.ExportTypes50.GetValueOrDefault(path,"音频"))+"　"+path));media.Children.Add(line);
   }
   foreach(var pair in new[]{("分轨",x.Stems50),("参考",x.References50)}){
    foreach(var path in pair.Item2){
     var row=new DockPanel();var remove=ActionButton("解除关联",()=>Confirm("解除当前工程的关联","只解除本工程的"+pair.Item1+"记录。原始音频及独立参考库保留。",()=>{
      pair.Item2.Remove(path);Save();Render();
     }));
     DockPanel.SetDock(remove,Dock.Right);row.Children.Add(remove);
     var show=ActionButton("定位",()=>host.Locate(path));DockPanel.SetDock(show,Dock.Right);row.Children.Add(show);
     row.Children.Add(Hint(pair.Item1+"　"+path));media.Children.Add(row);
    }
   }
   if(audio.Length>8)media.Children.Add(Hint($"其他 {audio.Length-8} 条请到版本与定稿中查看。"));
   foreach(var file in p.Files){
    var line=new DockPanel();
    var remove=ActionButton("解除关联",()=>{p.Files.Remove(file);Save();Render();});DockPanel.SetDock(remove,Dock.Right);line.Children.Add(remove);
    var folder=ActionButton("定位",()=>host.Locate(file.Path));DockPanel.SetDock(folder,Dock.Right);line.Children.Add(folder);
    line.Children.Add(Hint(file.Path));media.Children.Add(line);
   }
  }
  void AddFiles(bool audio){
   var pick=new OpenFileDialog{Title=audio?"关联本地整曲导出":"关联参考资料",Multiselect=true,
    Filter=audio?"音频|*.wav;*.flac;*.mp3":"参考资料|*.txt;*.md;*.pdf;*.docx;*.png;*.jpg;*.jpeg;*.bmp;*.mid;*.midi;*.musicxml;*.mxl;*.mp4;*.mov;*.mkv;*.srt;*.lrc"};
   if(pick.ShowDialog(host)!=true)return;
   int count=0;
   foreach(string path in pick.FileNames){
    if(!Readable301(path,out _)||!TransferKind30(path))continue;
    if(audio){
     if(!IsAudio(path)||x.Prints.Contains(path,Paths30))continue;
     x.Prints.Add(path);
    }else{
     if(p.Files.Any(f=>eq(f.Path,path)))continue;
     p.Files.Add(new(){Path=path,Label=Path.GetFileName(path)});
    }
    count++;
   }
   if(count>0)Save();Render();Say($"新增 {count} 条关联，已跳过重复或不可用的文件。");
  }
  void ManualGroup()=>SelectProject("将其他工程归入当前作品",book.Items.Where(t=>WorkKey45(t)!=WorkKey45(x)),other=>AskCombine(other,null,null));
  void AskCombine(TrackFile other,Structure45 source,Match45 match){
   var anchor=x;
   string message=$"将《{other.CardTitle30}》所在的 {Members45(book,other).Length} 份工程归入当前作品。保留所有文件和各版本的资料，可单独拆分。";
   host.Dialog("确认作品归集",message,anchor.FileName+"\n"+other.FileName,"确认归集",async()=>{
    if(host.data!=book||x!=anchor)return;
    void Apply(){
     if(Combine45(book,anchor,other)){
      host.Log40("归集",anchor,other.CardTitle30);Save();Refresh(true);Say("已归入同一作品。");
     }
    }
    if(source==null){Apply();return;}
    await host.Busy("复核参与比较的工程",async ct=>{
     await Task.Run(()=>CheckPair45(source,anchor,match,ct),ct);return Apply;
    });
   });
  }
  // 关联后的分支仍可随时复核。展示顺序始终为所点版本到当前版本，重新读取以免显示上轮快照。
  async Task DiffWith(TrackFile previous){
   var target=x;string lhs=previous.FileName,rhs=target.FileName;
   await host.Busy("逐项比较两份工程",async ct=>{
    var report=await Task.Run(()=>{
     var a=ReadStructure45(lhs,ct,true);var b=ReadStructure45(rhs,ct,true);
     return DiffDetail50(a,b);
    },ct);
    return ()=>{if(Active&&target==x)host.Dialog("结构差异",previous.Title+"   →   "+target.Title,report);};
   });
  }
  async Task FindSimilar(){
   var anchor=x;
   var peers=book.Items.Where(t=>WorkKey45(t)!=WorkKey45(anchor)&&!Ignored45(book,anchor,t)).ToArray();
   await host.Busy($"正在比较 {peers.Length} 份工程",async ct=>{
    var result=await Task.Run(()=>Similar45(anchor,peers,ct),ct);
    return ()=>{
     if(!Active||x!=anchor)return;
     int offset=0;
     void Results(){
      body.Children.Clear();scroll.ScrollToTop();
      var matches=result.matches.Where(m=>!Ignored45(book,anchor,m.Item)).ToArray();
      offset=Math.Min(offset,Math.Max(0,(matches.Length-1)/10*10));
      var head=Group("工程结构相似度",$"共 {matches.Length} 项可比较，跳过 {result.failures} 项离线或异常工程。百分比是结构相似程度，不代表同一作品的概率。模板公用声部与插件降低权重。");
      head.Children.Add(Bar(ActionButton("返回",Render),ActionButton("上一页",()=>{offset=Math.Max(0,offset-10);Results();}),
       ActionButton("下一页",()=>{offset+=10;Results();}),Hint("第 "+(offset/10+1)+" 页")));
      foreach(var m in matches.Skip(offset).Take(10)){
       var match=Group($"{m.Percent}%    {m.Item.CardTitle30}",m.File);
       match.Children.Add(Hint(m.Evidence));match.Children.Add(Hint(m.Note));
       match.Children.Add(Bar(ActionButton("归集…",()=>AskCombine(m.Item,result.source,m),true),ActionButton("详细差异",()=>_=DiffWith(m.Item)),ActionButton("忽略这对",()=>{
        book.IgnoredPairs45.Add(new(anchor.ProjectId,m.Item.ProjectId));Save();Results();
       })));
      }
     }
     Results();
    };
   });
  }
  void ReviewIgnored(){
   body.Children.Clear();scroll.ScrollToTop();var top=Group("已忽略的配对","恢复后重新运行「比较结构」即可再看到这些工程。");
   top.Children.Add(ActionButton("返回",Render));
   foreach(var pair in book.IgnoredPairs45.Where(t=>t.A==x.ProjectId||t.B==x.ProjectId)){
    var item=book.Items.FirstOrDefault(t=>t.ProjectId==(pair.A==x.ProjectId?pair.B:pair.A));
    var row=Group(item?.Title??"已移出工程库",item?.FileName??"");
    row.Children.Add(ActionButton("恢复比较",()=>{book.IgnoredPairs45.Remove(pair);Save();ReviewIgnored();}));
   }
  }
  void SleepOptions(StackPanel panel){
   panel.Children.Add(Bar(Hint("沉睡阈值"),Choice(book.SleepDays45+" 天",new[]{30,60,90,180,365}.Select(n=>n+" 天"),s=>{
    book.SleepDays45=int.Parse(s.Split(' ')[0]);Save();Refresh(true);
   }),ActionButton("查看全部沉睡作品",()=>{filter="沉睡";query.Clear();page=0;Refresh();})));
  }
  void Flow(){
   string type=PipelineType45(x);var steps=Steps45(book,type);
   string step=First40(p.Step,x.Finished30?steps[^1]:steps[0]);int here=Array.IndexOf(steps,step);
   var card=Group("制作流程","按类型维护阶段，切换流程保留原工程看板的进度。选择最后一阶段时才同步为已完成。");
   var types=DefaultPipelines45.Keys.Concat(book.Pipelines45.Select(t=>t.Type)).Append(type).Distinct(Paths30);
   card.Children.Add(Bar(Choice(type,types,v=>{p.Pipeline=v;p.Step="";Save();Render();}),
    ActionButton("自定义流程",()=>EditFlow(type,steps))));
   if(here<0)card.Children.Add(Hint("原阶段「"+step+"」已不在当前流程中，请重新选择。"));
   var bar=Bar();
   for(int j=0;j<steps.Length;j++){
    string stage=steps[j];int index=j;
    bar.Children.Add(ActionButton((j<here?"✓  ":$"{j+1}  ")+stage,()=>{
     p.Step=stage;p.Pipeline=type;p.Touched=DateTime.Now;p.State="";
     if(index==steps.Length-1)x.Status="已完成";
     else if(x.Finished30||x.Status=="未分类")x.Status="制作中";
     host.Log40("流程",x,stage);Save();Refresh(true);
    },here==j));
   }
   card.Children.Add(bar);card.Children.Add(PField("下一步制作计划",Entry(p.Next,v=>p.Next=v,true)));
   var last=LastWork45(x);
   var state=First40(p.State,Dormant45(x,book.SleepDays45,DateTime.Today)?"沉睡":x.Status);
   var rest=Group("作品状态   ·   "+state,last==default?"尚无可靠的活动日期，不计入沉睡。":
    $"上次记录 {last:yyyy.MM.dd}。按最近修改、打开、档案创作日期与流程活动取较晚日期。完成、封存、已归入灵感和主动搁置的作品不计入沉睡。");
   void Move(string mode){
    host.SetLife45(x,mode);Refresh(true);Say("已更新作品状态 · "+mode);
   }
   rest.Children.Add(Bar(ActionButton("重新拾起",()=>Move("拾起"),true),ActionButton("试听",()=>host.Hear40(x)),
    ActionButton("归入灵感",()=>Confirm("归入灵感","会在灵感簿记录标题、下一步和工程回链。继续保留原工程。",()=>Move("灵感"))),
    ActionButton("搁置",()=>Move("搁置")),ActionButton("封存",()=>Confirm("封存工程","将看板进度设为归档，保留所有文件。需要备份素材时请另做媒体归档。",()=>Move("封存")))));
   SleepOptions(rest);
  }
  void EditFlow(string type,string[] steps){
   body.Children.Clear();var top=Group("编辑制作流程","同类型的作品共用阶段定义。更改类型名称即可新建流程。每行一个阶段，按顺序排列。");
   var name=PEditor(type,40);var stages=PEditor(string.Join("\n",steps),750,true);stages.MinHeight=151;
   top.Children.Add(PField("类型",name));top.Children.Add(PField("制作阶段",stages));
   top.Children.Add(Bar(ActionButton("取消",Render),ActionButton("保存并采用",()=>{
    try{
     SavePipeline45(book,name.Text,stages.Text);p.Pipeline=name.Text.Trim();Save();Render();
    }catch(InvalidDataException e){host.Dialog("无法保存流程",e.Message);}
   },true)));
  }
 }
}
