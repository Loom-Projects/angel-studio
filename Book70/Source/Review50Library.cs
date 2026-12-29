// 参考曲、跨作品集中复核与用户明确授权的本地缓存。参考曲不会自动改为工程默认试听。
// 所有文件操作均使用独立缓冲或路径重定向，页面只记录索引，原音频和工程均保持只读。
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
namespace Angel;
public partial class Study {
 sealed partial class ListeningRoom30 {
  string referenceGroup50="",reviewStage50="未完成";
  int deskPage50,referencePage50;
  const int PageSize50=24;
  void Pages50(int page,int count,Action<int> jump){
   if(page==0&&count<=PageSize50)return;
   var prev=Small("上一页",()=>jump(page-1));var next=Small("下一页",()=>jump(page+1));
   prev.IsEnabled=page>0;next.IsEnabled=(page+1)*PageSize50<count;
   AddControl(Columns40(prev,Text30("第 "+(page+1)+" 页",12,false,"sub"),next));
  }
  void DrawReferences50(){
   AddControl(Text30("参考曲库",16,true),14);
   AddControl(Columns40(Small("审听报告",owner.SoundLab60),Small("客户审听",owner.ClientReview60)));
   var groups=owner.data.AudioShelf50.Where(s=>s.Group!="").Select(s=>s.Group).Distinct().OrderBy(g=>g).ToArray();
   if(!groups.Contains(referenceGroup50))referenceGroup50="";
   var group=Small((referenceGroup50==""?"全部分组":referenceGroup50)+"   ▾",()=>{});
   group.Click+=(_,_)=>owner.Menu(group,groups.Prepend("全部分组"),s=>{
    referenceGroup50=s=="全部分组"?"":s;referencePage50=0;RefreshPanel40();
   });
   AddControl(Columns40(group,Small("＋ 参考曲",()=>{
    var picker=new OpenFileDialog{Multiselect=true,Title="加入本地参考曲",Filter="音频|*.wav;*.flac;*.mp3"};
    if(picker.ShowDialog(owner)!=true)return;
    foreach(var p in picker.FileNames)owner.RegisterReference50(p,referenceGroup50);
    referencePage50=0;RefreshPanel40();
   })));
   if(ready&&!IsOfflinePath50(Audible.Audio))AddControl(Small("收藏正在试听的版本",()=>{
    owner.RegisterReference50(Audible.Audio,referenceGroup50);RefreshPanel40();
   }));
   var rows=owner.data.AudioShelf50.Where(r=>r.Group!=""&&(referenceGroup50==""||r.Group==referenceGroup50)).Reverse().ToList();
   Hint(rows.Count==0?"加入一份本地参考曲作对照。这里只记路径，需要携带时另选离线副本。":rows.Count+" 份参考曲    ·    点标题载入，按 B 同步对照");
   Pages50(referencePage50,rows.Count,page=>{referencePage50=page;RefreshPanel40();});
   foreach(var entry in rows.Skip(referencePage50*PageSize50).Take(PageSize50)){
    string path=entry.PathName;bool online=Online45(path);
    var line=new DockPanel();
    var extra=Small("•••",()=>{});
    extra.Click+=(_,_)=>owner.Menu(extra,["送到报告 A","送到报告 B","变更分组","移出参考曲","保存离线副本"],s=>{
     if(s.StartsWith("送到报告")){owner.AnalyseFromListen60(path,s.EndsWith("A")?0:1);return;}
     if(s=="变更分组"){
      owner.Dialog("参考曲分组",Path.GetFileName(path),"","应用",()=>{
       var text=owner.SheetInput.Text.Trim();
       if(text!=""&&text!="全部分组"){entry.Group=text;owner.Save();referenceGroup50="";RefreshPanel40();}
      },true);owner.SheetInput.Text=entry.Group;
     }else if(s=="移出参考曲"){entry.Group="";owner.Save();RefreshPanel40();}
     else AskCache50(path);
    });
    DockAdd(line,extra,Dock.Right);
    var compare=Small("B",()=>_=Compare(TrackByPath50(path)),"设为 B 版");
    compare.IsEnabled=ready&&online&&!eq(A.Audio,path);DockAdd(line,compare,Dock.Right);
    var pick=Small("",()=>_=Load(TrackByPath50(path),null,false,0),path);
    // 跨页面拖拽使用此刻的参考记录，不要将同名标题反推成音频路径。
    pick.Tag=entry;
    pick.Content=Ellipsis(Path.GetFileNameWithoutExtension(path));pick.IsEnabled=online;
    pick.HorizontalContentAlignment=HorizontalAlignment.Stretch;line.Children.Add(pick);AddControl(line,12);
    Hint(entry.Group+"    ·    "+(online?entry.Gain.ToString("0.#")+" dB":"源文件离线")+(entry.Cached?"    ·    已缓存":""));
    // 未校验版本不沿用旧修正。后台另有音频读取限流，长列表不会逐项阻塞窗口。
    if(online&&IsProof60(entry.Sha)&&HashState50(path,entry.Sha)=="current"&&LabelFor60(owner.data,entry.Sha) is {} saved){
     var values=new[]{string.IsNullOrWhiteSpace(saved.Tempo)?"":saved.Tempo+" BPM",saved.Key};
     if(values.Any(s=>!string.IsNullOrWhiteSpace(s)))Hint(string.Join("    ·    ",values.Where(s=>!string.IsNullOrWhiteSpace(s))),"gold");
    }
    if(!online&&entry.Cached)AddControl(Small("试听离线副本",()=>PlayCache50(entry)));
   }
  }
  void DrawDesk50(){
   AddControl(Text30("批注集中复核",16,true),14);
   var filter=Small(reviewStage50+"   ▾",()=>{});
   filter.Click+=(_,_)=>owner.Menu(filter,["未完成","待处理","已修改","待复核","已完成","全部批注"],v=>{
    reviewStage50=v;deskPage50=0;RefreshPanel40();
   });
   var rows=owner.data.Items.SelectMany(x=>x.ListenNotes.Select(n=>(Item:x,Note:n)))
    .Where(v=>reviewStage50=="全部批注"||(reviewStage50=="未完成"?!v.Note.Done:v.Note.Stage45==reviewStage50))
    .OrderByDescending(v=>v.Item.Recent).ThenBy(v=>v.Item.Title).ThenBy(v=>v.Note.Time+v.Note.Start).ToArray();
   AddControl(Columns40(filter,Small(rows.Length+" 条    刷新",RefreshPanel40)));
   if(rows.Length==0)Hint("没有符合筛选条件的工程批注。");
   deskPage50=Math.Min(deskPage50,Math.Max(0,(rows.Length-1)/PageSize50));
   Pages50(deskPage50,rows.Length,page=>{deskPage50=page;RefreshPanel40();});
   foreach(var row in rows.Skip(deskPage50*PageSize50).Take(PageSize50)){
    var item=row.Item;var n=row.Note;bool current=CurrentNote45(n);
    var header=Text30(item.Title+"    ·    "+Precise(n.Start+n.Time),13,true,current?"ink":"gold");
    header.ToolTip=Path.GetFileName(n.PathName);AddControl(header,14);
    var words=Text30(n.Text,13);words.TextWrapping=TextWrapping.Wrap;words.MaxHeight=70;words.ToolTip=n.Text;AddControl(words,3);
    if(!current){
     AddControl(Small("版本待核对    ·    查看历史",()=>owner.LocateReview45(item,n)));continue;
    }
    var status=Small(n.Stage45+"   ▾",()=>{});
    status.Click+=(_,_)=>owner.Menu(status,["待处理","已修改","待复核","已完成"],s=>{
     if(CurrentNote45(n))Edit45(item,n,n.Text,s);else owner.Say("版本已变动，请先核对。");
    });
    var jump=Small("定位",()=>{
     if(!CurrentNote45(n)){RefreshPanel40();return;}
     _=Load(Version45(item,n.PathName),null,false,n.Time);
    },"按所属版本定位，不自动播放");
    AddControl(Columns40(jump,status,Small("详情",()=>owner.LocateReview45(item,n))),5);
   }
  }
  void AskCache50(string path){
   if(!Online45(path)||IsOfflinePath50(path)){owner.Say("请先连接原文件。");return;}
   var existing=Source50(owner.data,path);
   if(existing?.Cached==true&&Online45(OfflineCopy50(existing))){
    owner.Say("当前文件已有一份离线副本。更新前请先核对并移除旧副本。");return;
   }
   long bytes;
   try{bytes=new FileInfo(path).Length;}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){owner.Say("无法确认文件大小。");return;}
   owner.Dialog("将完整音频存到此设备？",Path.GetFileName(path)+"    ·    "+(bytes/1048576d).ToString("0.0")+" MiB",
    "请确认你有权在本机保存这份音频。书房将复制并核验完整文件，副本保存在 Library/Offline50。可在听音工具中单独清除。","同意并缓存",()=>{
     if(dead)return;
     ShowTools50(11);
     _=ToolRun50(ct=>CacheCopy50(path,true,ct),result=>{
      var src=Source50(owner.data,path,true);src.Sha=result.Sha;src.Cached=true;owner.Save();owner.Say("离线副本已通过字节核验。");
     });
    });
  }
  void PlayCache50(ListenSource50 entry){
   string file=OfflineCopy50(entry);
   _=ToolRun50(t=>AudioHash50(file,t),digest=>{
    if(digest!=entry.Sha){owner.Say("副本变化，未播放。");return;}
    // 临时本机音频不替换工程首选或定稿，缓存路径不写入历史或迁移清单。
    _=Load(LocalTrack(file),null,false,0);
   });
  }
  void DrawOffline50(){
   var stored=owner.data.AudioShelf50.Where(r=>r.Cached).ToArray();
   AddControl(Text30("本机离线副本    "+stored.Length,16,true),14);
   Hint("仅保存在这台设备。点曲名先核验再载入，移除副本不会改动原文件。");
   if(ready&&!IsOfflinePath50(Audible.Audio))AddControl(Button30("缓存当前版本…",()=>AskCache50(Audible.Audio),"primary"));
   foreach(var cached in stored){
    var bar=new DockPanel();
    var rm=Small("移除",()=>owner.Dialog("移除本机离线副本",Path.GetFileName(cached.PathName),"共用相同副本的参考条目也会解除缓存。","移除",()=>{
     if(dead)return;
     string copy=OfflineCopy50(cached);
     if(eq(copy,A?.Audio)||eq(copy,B?.Audio)){owner.Say("请先切换到其他音频。");return;}
     _=ToolRun50(token=>RemoveOffline50(cached.PathName,cached.Sha,token),removed=>{
      if(!removed){owner.Say("副本内容发生变化，已保留文件。");return;}
      foreach(var src in stored.Where(v=>eq(copy,OfflineCopy50(v))))src.Cached=false;
      owner.Save();
     });
    }));
    DockAdd(bar,rm,Dock.Right);
    var title=Small("",()=>PlayCache50(cached),cached.PathName);
    title.Content=Ellipsis(Path.GetFileName(cached.PathName));bar.Children.Add(title);AddControl(bar,12);
    Hint(Online45(OfflineCopy50(cached))?"副本在本机":"未找到本机副本");
   }
  }
 }
}
