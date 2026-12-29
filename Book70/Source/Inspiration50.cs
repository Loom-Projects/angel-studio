// 灵感阁复用原灵感簿的 ID、附件和回链。对用户选择的目录只读列出候选，确认后才建立索引。
// 不解码或拷贝录音，不扫描云端占位文件，工程 RPP 留在工程收件箱；文字字段均可人工修正。
using System.IO;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Angel;
public sealed partial class Idea {
 public string Mood50 {get;set;}="";
 public string Instrument50 {get;set;}="";
 public string Rate50 {get;set;}="";
 public string Key50 {get;set;}="";
 [JsonIgnore] public string Terms50=>string.Join(" ",Mood50,Instrument50,Rate50==""?"":Rate50+" BPM",Key50,Project);
}
public partial class Study {
 sealed record IdeaHit50(string File,string Kind,string Rate,string Key);
 sealed record Discovery50(List<IdeaHit50> Entries,int Skipped,bool Partial);
 List<IdeaHit50> pendingIdeas50=[];
 string ideaSearch50="";
 bool ideasWatching50;
 static string IdeaKind50(string path)=>Path.GetExtension(path).ToLowerInvariant() switch{
  ".mid" or ".midi" or ".mxl" or ".musicxml"=>"MIDI 与乐谱",
  ".wav" or ".mp3" or ".aif" or ".aiff" or ".flac" or ".m4a" or ".aac" or ".ogg" or ".opus"=>"录音与参考",
  ".png" or ".jpg" or ".jpeg" or ".webp" or ".gif" or ".bmp"=>"画面",
  ".txt" or ".lrc" or ".md" or ".srt" or ".pdf" or ".docx"=>"词稿与资料",
  ".mp4" or ".mov" or ".mkv" or ".avi" or ".webm" or ".wmv"=>"视频",_=>""};
 static IdeaHit50 DescribeIdea50(string file){
  var label=Path.GetFileNameWithoutExtension(file);
  // 只解析带单位的速度和带调式的音名，避免把录音序号、日期或单个英文字母猜成音乐属性。
  var rate=Regex.Match(label,@"(?<!\d)([1-9]\d{1,2})\s*bpm",RegexOptions.IgnoreCase);
  var key=Regex.Match(label,@"(?<![a-zA-Z])([A-G][#b♯♭]?\s*(?:min(?:or)?|maj(?:or)?|m|大调|小调))(?![a-zA-Z])",RegexOptions.IgnoreCase);
  return new(file,IdeaKind50(file),rate.Groups[1].Value,key.Groups[1].Value);
 }
 static Discovery50 FindIdeas50(IEnumerable<string> input,IEnumerable<string> known,CancellationToken ct){
  var seen=known.ToHashSet(Paths30);var paths=new Queue<string>(input);
  var hits=new List<IdeaHit50>();int skipped=0,walk=0;
  const FileAttributes blocked=FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.System|FileAttributes.Hidden;
  while(paths.TryDequeue(out var file)){
   ct.ThrowIfCancellationRequested();
   if(++walk>40000||hits.Count>=2000)return new(hits,skipped,true);
   try{
    if(!LocalPath(file))continue;
    file=Path.GetFullPath(file);
    if(!seen.Add(file)||eq(file,appRoot45)||Within(appRoot45,file)||eq(file,Path.GetPathRoot(file)))continue;
    if(linked45!=""&&(eq(linked45,file)||Within(linked45,file)))continue;
    var attr=File.GetAttributes(file);if((attr&blocked)!=0)continue;
    if((attr&FileAttributes.Directory)!=0){
     foreach(var sub in Directory.EnumerateFileSystemEntries(file)){
      ct.ThrowIfCancellationRequested();
      if(paths.Count>=40000){skipped++;break;}paths.Enqueue(sub);
     }
    }else if(IdeaKind50(file)!=""&&new FileInfo(file).Length>0)hits.Add(DescribeIdea50(file));
   }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){skipped++;}
  }
  return new(hits,skipped,false);
 }
 static int CollectIdeas50(ShelfData book,IEnumerable<IdeaHit50> choices){
  var existing=book.Ideas.SelectMany(i=>i.Files).ToHashSet(Paths30);
  int added=0;
  foreach(var hit in choices){
   if(!existing.Add(hit.File)||!File.Exists(hit.File)||IdeaKind50(hit.File)=="")continue;
   book.Ideas.Add(new(){Title=Path.GetFileNameWithoutExtension(hit.File),Rate50=hit.Rate,Key50=hit.Key,Files=[hit.File]});added++;
  }
  return added;
 }
 // 自动检查只更新内存中的候选计数。旧书房迁入后清空关注目录，用户须明确重新选择。
 async Task WatchIdeas50(CancellationToken ct){
  if(data.IdeaRoots50.Count==0||ideasWatching50||data.Paused30)return;
  var owner=data;var roots=data.IdeaRoots50.ToArray();var known=data.Ideas.SelectMany(i=>i.Files).ToArray();
  try{
   ideasWatching50=true;
   var found=await Task.Run(()=>FindIdeas50(roots,known,ct),ct);
   if(owner==data&&roots.SequenceEqual(data.IdeaRoots50)&&!ct.IsCancellationRequested)pendingIdeas50=found.Entries;
  }finally{ideasWatching50=false;}
 }
 async Task DiscoverIdeas50(string[] files){
  var owner=data;var known=data.Ideas.SelectMany(i=>i.Files).ToArray();
  await Busy("在选定位置查找尚未收录的灵感",async ct=>{
   var result=await Task.Run(()=>FindIdeas50(files,known,ct),ct);
   return ()=>{if(data!=owner)return;
    if(result.Entries.Count==0){Dialog("灵感阁","没有找到新的支持文件。跳过 "+result.Skipped+" 个无法读取的位置。");return;}
    PreviewIdeas50(result);
   };
  });
 }
 void PreviewIdeas50(Discovery50 result){
  Panel45("灵感阁","仅登记选中的路径。速度和调性取自文件名，收录后可修改。");
  var owner=data;var choices=new HashSet<string>(Paths30);var list=result.Entries;
  var layout=Head40(SettingsRoot,"收录灵感",SButton30("返回",Inspiration50));
  var toolbar=new StackPanel();DockPanel.SetDock(toolbar,Dock.Top);layout.Children.Add(toolbar);
  var panel=new StackPanel();layout.Children.Add(Scroll40(panel));int page=0;
  var query=Input40("","按目录、文件名或类别筛选");query.Width=170;
  var count=SText30("");IdeaHit50[] Hits()=>list.Where(x=>(x.Kind+" "+x.File).Contains(query.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();
  void Status()=>count.Text=$"选中 {choices.Count} / {list.Count}   ·   跳过 {result.Skipped}"+(result.Partial?"   ·   仅展示本批，建议缩小目录":"");
  void Fill(){
   panel.Children.Clear();var hits=Hits();
   foreach(var hit in hits.Skip(page*35).Take(35)){
    var c=new CheckBox{Content=hit.Kind+"    ·    "+Path.GetFileName(hit.File),IsChecked=choices.Contains(hit.File),ToolTip=hit.File,Margin=new Thickness(5,7,5,6)};
    c.SetResourceReference(StyleProperty,"pickStyle");c.Click+=(_,_)=>{if(c.IsChecked==true)choices.Add(hit.File);else choices.Remove(hit.File);Status();};panel.Children.Add(c);
   }
   var pages=SBar30();if(page>0)pages.Children.Add(SButton30("上一页",()=>{page--;Fill();}));
   if((page+1)*35<hits.Length)pages.Children.Add(SButton30("下一页",()=>{page++;Fill();}));
   panel.Children.Add(pages);Status();
  }
  toolbar.Children.Add(SBar30(query,SButton30("选择筛选结果",()=>{choices.UnionWith(Hits().Select(x=>x.File));Fill();}),SButton30("清空",()=>{choices.Clear();Fill();}),SButton30("收录选中项",()=>{
   if(data!=owner||!Write()||choices.Count==0){Say("请先选择要收录的文件。");return;}
   var n=CollectIdeas50(data,list.Where(x=>choices.Contains(x.File)));
   pendingIdeas50.RemoveAll(x=>choices.Contains(x.File));if(n>0)Save();
   if(Write()){Inspiration50();Say($"新收录 {n} 条灵感。重复和离线文件已跳过。");}
  },true)));toolbar.Children.Add(count);query.TextChanged+=(_,_)=>{page=0;Fill();};Fill();
 }
 void SelectIdeaFolder50(bool watch){
  var dialog=new OpenFolderDialog{Title=watch?"选择灵感关注目录":"查找散落的灵感资料"};
  if(dialog.ShowDialog(this)!=true)return;string folder=dialog.FolderName;
  if(!LocalPath(folder)||eq(folder,Path.GetPathRoot(folder))||Within(appRoot45,folder)||eq(appRoot45,folder)){Say("请选择本机独立的资料子目录。");return;}
  if(watch&&!data.IdeaRoots50.Contains(folder,Paths30)){data.IdeaRoots50.Add(folder);Save();}
  _=DiscoverIdeas50([folder]);
 }
 static bool IdeaMatches50(Idea n,string words){
  string text=string.Join(" ",n.Title,n.Text,n.Terms50,string.Join(" ",n.Files),string.Join(" ",n.Files.Select(IdeaKind50)),n.Rate50+"bpm");
  return words.Split([' ','，',','],StringSplitOptions.RemoveEmptyEntries).All(w=>text.Contains(w,StringComparison.OrdinalIgnoreCase));
 }
 void Inspiration50(){
  Panel45("灵感阁","拖入录音、MIDI、截图、词稿或文件夹。只登记你确认的附件。");
  var layout=Head40(SettingsRoot,"灵感阁",SButton30("灵感簿",()=>IdeasPage(null,null)),SButton30("快录",VoiceDialog30),SButton30("记一笔",()=>{IdeasPage(null,null);AddIdea(null,null);},true));
  var grid=Split40(1.65,1);layout.Children.Add(grid);
  var dock=new DockPanel();Side40(grid,dock,0);
  var right=new StackPanel{Margin=new Thickness(13,0,0,0)};Side40(grid,Scroll40(right),1);
  var query=Input40(ideaSearch50,"速度、调性、情绪、乐器、关联作品");
  var search=PField("在灵感中查找     ·     例如   128bpm  钢琴",query);DockPanel.SetDock(search,Dock.Top);dock.Children.Add(search);
  var cards=new StackPanel();dock.Children.Add(Scroll40(cards));
  void Render(){
   ideaSearch50=query.Text;cards.Children.Clear();
   var found=data.Ideas.Where(n=>IdeaMatches50(n,ideaSearch50)).OrderByDescending(n=>n.Changed).ToList();int count=0;
   if(found.Count==0)SGroup30(cards,data.Ideas.Count>0?"没有匹配的灵感":"从一段声音开始","拖入一份 MIDI、手机录音或歌词，先预览，之后再命名。");
   void Part(){
    foreach(var n in found.Skip(count).Take(25)){
     var label=string.Join("  ·  ",n.Files.Select(IdeaKind50).Where(x=>x!="").Distinct().DefaultIfEmpty("手记"));
     var card=SGroup30(cards,n.Label,label+"    "+n.Changed.ToString("yyyy.MM.dd"));
     var meta=string.Join("    ",new[]{n.Mood50,n.Instrument50,n.Rate50==""?"":n.Rate50+" BPM",n.Key50,Path.GetFileNameWithoutExtension(n.Project)}.Where(s=>s!=""));
     if(meta!="")card.Children.Add(PText(meta,14,"gold"));
     if(n.Text!="")card.Children.Add(PText(n.Text.Length>82?n.Text[..82]+"…":n.Text,13,"sub"));
     card.Children.Add(SBar30(SButton30("翻阅",()=>JumpIdea30(n)),SButton30("编辑线索",()=>EditIdeaTags50(n))));
    }
    count+=25;if(count<found.Count){Button more=null;more=SButton30("更多灵感",()=>{cards.Children.Remove(more);Part();});cards.Children.Add(more);}
   }
   Part();
  }
  var add=SGroup30(right,"拾起散落的资料","文件名中明确标注的 BPM 和调性会自动填入。");
  add.Children.Add(SBar30(SButton30("选文件",()=>{var dlg=new OpenFileDialog{Multiselect=true,Title="选择灵感素材"};if(dlg.ShowDialog(this)==true)_=DiscoverIdeas50(dlg.FileNames);},true),SButton30("选目录",()=>SelectIdeaFolder50(false))));
  var focus=SGroup30(right,"关注目录",data.Paused30?"自动任务已暂停，仍可手动检查。":"后台仅查找候选，确认后才登记。");
  focus.Children.Add(SBar30(SButton30("添加关注",()=>SelectIdeaFolder50(true)),SButton30("参考曲库",ReferenceShelf50)));
  if(pendingIdeas50.Count>0)focus.Children.Add(SButton30("待收录   "+pendingIdeas50.Count,()=>PreviewIdeas50(new(pendingIdeas50.ToList(),0,false))));
  foreach(var folder in data.IdeaRoots50.ToArray()){
   focus.Children.Add(SText30(folder));focus.Children.Add(SBar30(SButton30("检查",()=>_=DiscoverIdeas50([folder])),SButton30("移除",()=>{data.IdeaRoots50.Remove(folder);pendingIdeas50.Clear();Save();Inspiration50();})));
  }
  var filter=SGroup30(right,"按类型");var bar=SBar30();
  foreach(var tag in new[]{"全部","录音","MIDI","画面","词稿","视频"})bar.Children.Add(SButton30(tag,()=>query.Text=tag=="全部"?"":tag));
  filter.Children.Add(bar);
  query.TextChanged+=(_,_)=>Render();Render();
 }
 void EditIdeaTags50(Idea n){
  Panel45("灵感阁","关联只存入本书房，可以同时按作品、情绪和音乐属性筛选。");
  var layout=Head40(SettingsRoot,"编辑线索",SButton30("取消",Inspiration50));
  var view=new StackPanel();layout.Children.Add(Scroll40(view));var area=SGroup30(view,n.Label);
  TextBox Input(string label,string initial){var field=Input40(initial,label,60);area.Children.Add(PField(label,field));return field;}
  var mood=Input("情绪",n.Mood50);var instrument=Input("乐器",n.Instrument50);
  var bpm=Input("速度 BPM",n.Rate50);var key=Input("调性",n.Key50);
  string selectedFile=n.Project;
  string LinkTitle()=>selectedFile==""?"关联工程  ▾":Path.GetFileNameWithoutExtension(selectedFile)+"  ▾";
  var link=SButton30(LinkTitle(),null);
  link.Click+=(_,_)=>{
   var items=data.Items.Select((x,i)=>(Name:(i+1)+"   "+x.CardTitle30,File:x.FileName)).ToDictionary(t=>t.Name,t=>t.File);
   Menu(link,items.Keys.Prepend("解除关联"),choice=>{selectedFile=items.GetValueOrDefault(choice,"");link.Content=LinkTitle();});
  };
  area.Children.Add(SBar30(link,SButton30("保存线索",()=>{
   string rate=bpm.Text.Trim();
   if(rate!=""&&(!double.TryParse(rate,out var v)||!double.IsFinite(v)||v<=0||v>999)){Say("请填写 0 到 999 之间的有效速度，或留空。");return;}
   n.Mood50=mood.Text.Trim();n.Instrument50=instrument.Text.Trim();n.Key50=key.Text.Trim();n.Rate50=rate;n.Project=selectedFile;n.Changed=DateTime.Now;
   Save();if(Write())Inspiration50();
  },true)));
 }
}
