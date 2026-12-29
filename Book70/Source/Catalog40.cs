// 4.0 作品分类。分组仍是 2.x 的自由文本，五个维度独立保存，旧分组不会被规则覆盖。
// 推断只依赖索引、工程结构、轨道及效果器显示名；不启动音源，不上传工程，不根据姓名猜测客户。
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
namespace Angel;
public sealed partial class TrackFile {
 public string Domain40 {get;set;}="";
 public string Kind40 {get;set;}="";
 public string Style40 {get;set;}="";
 public string Client40 {get;set;}="";
 public int Year40 {get;set;}
}
public sealed class FolderRule40 {
 public string Folder {get;set;}="";
 public string Domain {get;set;}="";
 public string Kind {get;set;}="";
 public string Style {get;set;}="";
 public string Client {get;set;}="";
}
public sealed partial class ShelfData {
 public List<FolderRule40> Rules40 {get;set;}=[];
}
public partial class Study {
 sealed record Guess40(string Domain,string Kind,string Style,string Client,int Year,string Reason,string Weight);
 sealed record Read40(TrackFile Item,Guess40 Guess,string Digest,long Bytes,string Path,DateTime Stamp);
 List<Read40> catalog40=[];
 string filter40="";
 int facetPage40;
 void ForgetAnalysis40(){catalog40.Clear();filter40="";facetPage40=0;dispatchItem40=null;deliveryResult40.Clear();}
 static string Prefer40(params string[] choices)=>choices.FirstOrDefault(s=>!string.IsNullOrWhiteSpace(s))??"";
 // 盘符边界需按完整目录匹配；按最长前缀选择，允许同一客户的某个子目录有专属偏好。
 static FolderRule40 Rule40(IEnumerable<FolderRule40> rules,string file)=>rules.Where(r=>Under30(r.Folder,file)).OrderByDescending(r=>r.Folder.Length).FirstOrDefault();
 Guess40 Infer40(TrackFile x,Report r,IEnumerable<FolderRule40> rules40){
  var chosen=Rule40(rules40,x.FileName);
  var name=x.Title+" "+x.Tags;
  var track=string.Join(" ",r?.TracksNamed??[]);
  var synth=string.Join(" ",r?.Instruments40??[]);
  var plugin=synth+" "+track;
  var facts=new List<string>();string domain="",kind="",style="",client="";
  int strength=0;
  bool Has(string value,string pattern)=>Regex.IsMatch(value,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  void Clue(string value,string text,int rank){if(value==""||rank<strength)return;domain=value;strength=rank;facts.Add(text);}
  if(r?.Ok==true){
   if(r.Files.Any(f=>Has(f,@"\.(mp4|mov|avi|mkv|webm|mxf)$")))Clue("视频配乐","引用视频文件",4);
   if(Has(plugin,@"serum|vital|phase plant|massive|sylenth|synthesizer"))Clue("电子","有电子合成器声部",3);
   if(Has(track,@"主唱|人声|和声录音|vocal|synthesizer v"))Clue("流行／术曲","人声或歌声合成轨道",3);
   if(Has(track,@"violin|cello|oboe|strings|弦乐|小提琴|长笛|铜管")&&(r.Midi>0||r.Tracks>=8))
    Clue("管弦",Has(synth,"kontakt|spitfire")?"管弦声部与采样器":"管弦声部与轨道结构",3);
   if(r.Items==0&&r.Tracks>4){kind="模板";facts.Add($"{r.Tracks} 轨，尚无片段");}
   if(r.Items==0&&r.Tracks==0){kind="空白工程";facts.Add("无轨道和片段");}
   if(r.Items is >0 and <4&&r.Plugins>=3&&r.Tracks<=3&&kind==""){kind="测试";facts.Add("少量片段与多个效果器，待确认");}
  }
  foreach(var entry in rules.Take(6)){
   var match=Regex.Match(name,entry.Regex,RegexOptions.IgnoreCase);
   if(match.Success){Clue(entry.Label,"名称或标签含「"+match.Value+"」",4);break;}
  }
  var manual=profiles.FirstOrDefault(p=>p.id==x.Space||p.id==r?.ProfileId);
  if(manual!=null)Clue(manual.name,"来自工程工作空间",5);
  var styles=new(string Pattern,string Value)[]{(@"(?<![a-z])d[n&]b|drum.?and.?bass","DNB"),("artcore","Artcore"),("ambient|氛围","Ambient"),("house","House"),("garage","Garage"),("techno","Techno"),("古典|classical","古典"),("爵士|jazz","爵士"),("dubstep","Dubstep")};
  foreach(var st in styles)if(Has(name,st.Pattern)){style=st.Value;facts.Add("风格关键词 "+style);break;}
  if(Has(name,"模板|template"))kind="模板";
  else if(Has(name,"jsfx|测试|test project")){kind="插件测试";facts.Add("名称指向效果器测试");}
  else if(Has(name,"音色设计|sound design"))kind="音色设计";
  else if(Has(name,"练习|作业|教材|lesson|study"))kind="练习与教学";
  else if(Has(name,"委托|commission"))kind="委托";
  else if(Has(name,"demo|草稿"))kind="草稿";
  else if(kind==""&&x.Finished30)kind="正式作品";
  // 客户仅使用接收方确认的规则和通用合作标记。
  if(Has(name,"合作|collab"))client="合作项目";
  if(chosen!=null){
   domain=Prefer40(chosen.Domain,domain);kind=Prefer40(chosen.Kind,kind);style=Prefer40(chosen.Style,style);client=Prefer40(chosen.Client,client);
   facts.Insert(0,"已确认的目录规则");strength=6;
  }
  // 无创作年份时仅作候选，不把修改时间冒充创作时间。
  int year=x.Dossier.Created?.Year??(x.Modified==default?0:x.Modified.Year);
  var stamp=Regex.Match(x.Title,@"(?<!\d)((?:19|20)\d{2})(?:[01]\d[0-3]\d)?(?!\d)");
  if(stamp.Success&&x.Dossier.Created==null)year=int.Parse(stamp.Groups[1].Value);
  string sourceYear=x.Dossier.Created!=null?"作品档案":stamp.Success?"文件名":"最后修改";
  if(year>0)facts.Add("年份参考"+sourceYear);
  return new(domain,kind,Prefer40(x.Dossier.Genre,style),Prefer40(x.Dossier.Client,client),year,
   facts.Count==0?"没有足够线索":string.Join("  ·  ",facts),strength>=5?"明确":strength>=3?"有依据":"待核对");
 }
 static Guess40 Display40(TrackFile x,Guess40 g)=>new(Prefer40(x.Domain40,g.Domain),Prefer40(x.Kind40,g.Kind),Prefer40(x.Style40,g.Style),Prefer40(x.Client40,g.Client),x.Year40>0?x.Year40:g.Year,g.Reason,g.Weight);
 static string Text40(Guess40 g)=>string.Join("   /   ",new[]{g.Domain,g.Kind,g.Style,g.Client,g.Year>0?g.Year.ToString():""}.Where(v=>!string.IsNullOrWhiteSpace(v)));
 static void SetClass40(TrackFile x,Guess40 g){
  x.Domain40=g.Domain;x.Kind40=g.Kind;x.Style40=g.Style;x.Client40=g.Client;x.Year40=g.Year;
 }
 async Task<List<Read40>> Analyze40(TrackFile[] list,CancellationToken ct){
  var result=new List<Read40>();var rules40=data.Rules40.ToArray();
  foreach(var x in list){
   ct.ThrowIfCancellationRequested();
   var path=x.FileName;
   Report r=null;string digest="";
   try{
    if(Readable301(path,out _)){
     r=await Scan(path,ct);
     if(r.Ok){
      // 仅使用同一稳定版本的完整文件摘要。相同名称、时间戳、大小都不能证明内容相同。
      digest=await Task.Run(()=>Fingerprint30(path,ct),ct);
      var now=new FileInfo(path);
      if(!now.Exists||now.Length!=r.ProjectSize||now.LastWriteTimeUtc!=r.Stamp)digest="";
     }
    }
   }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException){digest="";}
   result.Add(new(x,Infer40(x,r,rules40),digest,r?.ProjectSize??0,path,r?.Stamp??default));
  }
  return result;
 }
 static List<List<Read40>> Duplicates40(IEnumerable<Read40> input)=>input.Where(p=>p.Bytes>0&&p.Digest!="")
  .GroupBy(p=>p.Digest).Where(g=>g.Count()>1).Select(g=>g.ToList()).ToList();
 async Task RefreshClasses40(){
  var owner=data;var projects=owner.Items.ToArray();
  await Busy("只读分析工程结构和重复内容",async ct=>{
   var result=await Analyze40(projects,ct);
   ct.ThrowIfCancellationRequested();
   return ()=>{if(owner==data){catalog40=result;Classes40();}};
  });
 }
 List<Read40> ShowCatalog40(){
  var available=catalog40.Where(p=>eq(p.Path,p.Item.FileName)).ToDictionary(p=>p.Item);
  return data.Items.Select(x=>available.GetValueOrDefault(x)??new(x,Infer40(x,null,data.Rules40),x.Identity30,x.CachedSize30,x.FileName,x.Modified.ToUniversalTime())).ToList();
 }
 void Classes40(){
  Go30(ClassRoot40,ClassNav40,"新建议只在确认后写入书房。重复检测不删除、不移动文件。");
  var display=ShowCatalog40();
  var duplicate=Duplicates40(display);
  var box=Head40(ClassRoot40,"智能分类",SButton30("目录规则  "+data.Rules40.Count,RulesPage40),SButton30("重复检测",()=>ShowDuplicates40(display)),SButton30("分析工程结构",()=>_=RefreshClasses40(),true));
  var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);box.Children.Add(top);
  var search=Input40(filter40,"搜索领域、性质、风格、年份、项目归属、标题");search.Margin=new Thickness(0,4,9,8);
  var tools=new DockPanel();
  // 翻页仅重绘可见行，保留勾选项。切换检索条件才清空选择，防止误确认已隐藏的结果。
  var prev=SButton30("‹",null);var next=SButton30("›",null);
  var counter=PText("",13,"sub");counter.VerticalAlignment=VerticalAlignment.Center;
  var pager=SBar30(prev,next);DockPanel.SetDock(pager,Dock.Right);tools.Children.Add(pager);
  DockPanel.SetDock(counter,Dock.Right);tools.Children.Add(counter);tools.Children.Add(search);top.Children.Add(tools);
  var hint=SText30(catalog40.Count==0?"按文件名与索引预览。点击「分析工程结构」加入轨道、插件、MIDI、视频及重复文件检查。":$"已分析 {catalog40.Count} 份工程，发现 {duplicate.Count} 组重复内容。选择作品可编辑各项，原有分组不变。");
  top.Children.Add(hint);
  var body=new StackPanel();var scroll=Scroll40(body);
  var displayed=display.Select(p=>(p.Item,g:Display40(p.Item,p.Guess))).ToList();
  var selectedRows=new HashSet<TrackFile>();
  var picked=SButton30("采用勾选建议",()=>{
   var list=display.Where(p=>selectedRows.Contains(p.Item)&&data.Items.Contains(p.Item)).ToList();
   if(list.Count==0){Say("请先勾选工程。");return;}
   Dialog("应用分类建议",$"为 {list.Count} 个工程补全空白字段，保留已有值与工程分组。",
    string.Join("\n",list.Take(30).Select(p=>p.Item.Title+"　"+Text40(Display40(p.Item,p.Guess)))),"确认应用",()=>{
     foreach(var p in list)SetClass40(p.Item,Display40(p.Item,p.Guess));Save();Classes40();
    });
  },true);
  var controls=SBar30(picked);DockPanel.SetDock(controls,Dock.Bottom);box.Children.Add(controls);box.Children.Add(scroll);
  void Draw(){
   var rows=displayed.Where(row=>string.IsNullOrWhiteSpace(filter40)||row.Item.MatchesText30(filter40)||Text40(row.g).Contains(filter40,StringComparison.OrdinalIgnoreCase)).ToList();
   int pages=Math.Max(1,(rows.Count+39)/40);facetPage40=Math.Clamp(facetPage40,0,pages-1);
   prev.IsEnabled=facetPage40>0;next.IsEnabled=facetPage40<pages-1;counter.Text=$"{rows.Count} 部    {facetPage40+1} / {pages}    ";
   body.Children.Clear();scroll.ScrollToTop();
   foreach(var (x,g) in rows.Skip(40*facetPage40).Take(40)){
    var line=new DockPanel();
    var check=new CheckBox{VerticalAlignment=VerticalAlignment.Center,IsChecked=selectedRows.Contains(x),Margin=new Thickness(1,0,14,0)};
    check.SetResourceReference(StyleProperty,"pickStyle");
    check.Click+=(_,_)=>{if(check.IsChecked==true)selectedRows.Add(x);else selectedRows.Remove(x);picked.Content="采用建议  "+selectedRows.Count;};
    DockPanel.SetDock(check,Dock.Left);line.Children.Add(check);
    var edit=SButton30("编辑",()=>EditClass40(x));DockPanel.SetDock(edit,Dock.Right);line.Children.Add(edit);
    var main=new StackPanel();
    var title=PText(x.CardTitle30,15,"ink",true);title.TextTrimming=TextTrimming.CharacterEllipsis;title.ToolTip=x.FileName;main.Children.Add(title);
    var text=PText(Prefer40(Text40(g),"待判断"),13,"coral");text.TextWrapping=TextWrapping.Wrap;text.Margin=new Thickness(0,5,5,4);main.Children.Add(text);
    main.Children.Add(SText30(g.Weight+"    "+g.Reason));line.Children.Add(main);
    var card=PCard(line,12);card.Margin=new Thickness(0,0,6,8);body.Children.Add(card);
   }
   if(rows.Count==0)body.Children.Add(SText30("暂无匹配作品。请在工程库收录工程，或修改搜索条件。"));
   controls.Children.Clear();controls.Children.Add(picked);
   controls.Children.Add(SButton30("全选本页",()=>{foreach(var r in rows.Skip(40*facetPage40).Take(40))selectedRows.Add(r.Item);Draw();}));
   controls.Children.Add(SButton30("清空选择",()=>{selectedRows.Clear();Draw();}));
   picked.Content="采用建议  "+selectedRows.Count;
  }
  prev.Click+=(_,_)=>{facetPage40--;Draw();};next.Click+=(_,_)=>{facetPage40++;Draw();};
  search.TextChanged+=(_,_)=>{filter40=search.Text.Trim();selectedRows.Clear();facetPage40=0;Draw();};Draw();
 }
 void ShowDuplicates40(List<Read40> list){
  var same=Duplicates40(list);
  // 只有两份可验证且不同的内容才算多个版本，未挂载的磁盘会产生空摘要。
  var versions=list.Where(x=>x.Digest!="").GroupBy(x=>FamilyKey(x.Item),Paths30).Where(g=>g.Select(i=>i.Digest).Distinct().Count()>1).ToList();
  var box=Head40(ClassRoot40,"重复检测",SButton30("‹ 返回分类",Classes40),SButton30("重新分析",()=>_=RefreshClasses40(),true));
  var body=new StackPanel();box.Children.Add(Scroll40(body));
  var stamp=SGroup30(body,$"{same.Count} 组内容一致    ·    {versions.Count} 组不同版本","以最近扫描的完整文件 SHA-256 为准。仅比较工程本身，外部素材不在摘要范围。打开档案后可手动管理版本。");
  stamp.Children.Add(SText30($"已校验 {list.Count(x=>x.Digest!="")} / {list.Count} 份。未核实的离线项不会据此判重。"));
  void Group(IEnumerable<Read40> rows,string label){
   var group=SGroup30(body,label);
   foreach(var r in rows){
    var row=PButton(r.Path,()=>OpenDossier(r.Item),"link");row.ToolTip=r.Path;
    row.HorizontalContentAlignment=HorizontalAlignment.Left;group.Children.Add(row);
   }
  }
  foreach(var g in same)Group(g,"工程内容一致   ·   "+Bytes(g[0].Bytes));
  foreach(var g in versions)Group(g,"同一系列的不同内容");
 }
 void EditClass40(TrackFile x){
  Go30(ClassRoot40,ClassNav40,"对单项进行独立编辑，也可以把偏好记为本地目录规则。");
  var match=catalog40.FirstOrDefault(r=>r.Item==x);
  var g=Display40(x,match?.Guess??Infer40(x,null,data.Rules40));
  var box=Head40(ClassRoot40,"分类与归属",SButton30("‹ 智能分类",Classes40));
  var body=new StackPanel();box.Children.Add(Scroll40(body));
  var panel=SGroup30(body,x.CardTitle30,g.Weight+"    "+g.Reason);
  var fields=new[]{Input40(g.Domain,"管弦、电子、流行／术曲…"),Input40(g.Kind,"模板、练习、测试、正式作品…"),Input40(g.Style,"DNB、Ambient、古典…"),Input40(g.Client,"个人、合作项目或客户"),Input40(g.Year==0?"":g.Year.ToString(),"四位年份",4)};
  string[] labels=["创作领域","工程性质","音乐风格","项目归属","创作年份"];
  var grid=new UniformGrid{Columns=2};
  for(int i=0;i<fields.Length;i++)grid.Children.Add(Labeled40(labels[i],fields[i]));
  panel.Children.Add(grid);
  bool recurring=data.Items.Count(t=>t!=x&&eq(t.Dir,x.Dir)&&(!string.IsNullOrEmpty(t.Kind40)||!string.IsNullOrEmpty(t.Client40)))>0;
  var remember=new CheckBox{Content=recurring?"再次整理这个目录，记住以上分类用于后续建议":"将前四项记为目录及子目录的建议规则",Padding=new Thickness(7,0,0,0),Margin=new Thickness(0,9,0,8)};
  remember.SetResourceReference(StyleProperty,"pickStyle");panel.Children.Add(remember);panel.Children.Add(SText30(x.Dir));
  panel.Children.Add(SBar30(SButton30("保存分类",()=>{
   var values=fields.Select(t=>t.Text.Trim()).ToArray();int y=0;
   if(values[4]!=""&&(!int.TryParse(values[4],out y)||y<1000||y>9999)){Say("请填四位年份或留空。");return;}
   SetClass40(x,new(values[0],values[1],values[2],values[3],y,"",""));
   if(remember.IsChecked==true){
    data.Rules40.RemoveAll(r=>eq(Norm(r.Folder),Norm(x.Dir)));
    if(values.Take(4).Any(v=>v!=""))data.Rules40.Add(new(){Folder=x.Dir,Domain=x.Domain40,Kind=x.Kind40,Style=x.Style40,Client=x.Client40});
    catalog40.Clear();
   }
   Save();Classes40();
  },true),SButton30("返回档案",()=>OpenDossier(x))));
 }
 void RulesPage40(){
  var box=Head40(ClassRoot40,"目录规则",SButton30("‹ 返回分类",Classes40));
  var body=new StackPanel();box.Children.Add(Scroll40(body));
  body.Children.Add(SText30("更具体的子目录优先。删除规则不会撤销已经确认的作品分类。"));
  if(data.Rules40.Count==0)body.Children.Add(SText30("编辑作品分类时勾选「记住」即可建立规则。"));
  foreach(var r in data.Rules40){
   var card=SGroup30(body,r.Folder,string.Join("   /   ",new[]{r.Domain,r.Kind,r.Style,r.Client}.Where(t=>!string.IsNullOrEmpty(t))));
   card.Children.Add(SBar30(SButton30("移除规则",()=>{data.Rules40.Remove(r);catalog40.Clear();Save();RulesPage40();})));
  }
 }
}
