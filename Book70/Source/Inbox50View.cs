// 4.6 待整理收件箱。复用看板容器、统一对话框与可取消任务入口。选择集和待确认候选
// 仅在页面存活期间保留；后台索引刷新只显示提示，不会抢走用户正在核对的候选。
using System.IO;
using System.Windows;
using System.Windows.Controls;
namespace Angel;
public partial class Study {
 // 大库可能同时存在数万份素材。每秒最多派发约八条进度，并核对任务令牌，
 // 防止上次扫描的延迟回调覆盖下一次的确认框或用户主动取消后的反馈。
 Action<string> ProgressLine50(CancellationToken ct){
  long sent=0;
  return message=>{
   long now=Environment.TickCount64;
   if(sent!=0&&now-sent<125)return;
   sent=now;
   Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{
    if(copyJob?.Token==ct&&!ct.IsCancellationRequested)SheetSummary.Text=message;
   }));
  };
 }
 Action ReturnInbox50()=>BoardRoot.Children.OfType<DockPanel>().FirstOrDefault()?.Tag switch{
  Tray50 tray=>tray.Back(),MoveDesk50=>MovePage50,_=>null
 };
 void InvalidateInbox50(){
  if(BoardRoot.Children.OfType<DockPanel>().FirstOrDefault()?.Tag is Tray50 tray)tray.Stale();
 }
 void Inbox50(){
  NormalizeVersions30();NormalizeInbox50(data);EndBoardWork30();DismissMenu();
  Go30(BoardRoot,InboxNav50,"只检查工程及附近的导出文件夹。每条建议都需要确认。");
  var tray=new Tray50(this);tray.Show();_=tray.Rescan();
 }
 sealed partial class Tray50(Study host){
  readonly ShelfData book=host.data;
  readonly StackPanel left=new(),right=new();
  readonly ScrollViewer cards=Scroll40(new StackPanel()),info=Scroll40(new StackPanel());
  readonly TextBox query=Input40("","搜索工程、位置、分类或建议内容");
  readonly TextBlock summary=PText("",13,"sub");
  readonly TextBlock pager=PText("",12,"sub");
  readonly Button kind=PButton("全部  ▾",null),adopt=PButton("",null,"primary"),discard=PButton("",null);
  readonly Button prev=PButton("‹",null),next=PButton("›",null);
  const int Size=18;
  int page;
  Review50 review=new();Suggestion50 focus;
  string mode="全部";
  bool outdated;
  bool Alive=>host.data==book&&host.BoardRoot.Children.OfType<DockPanel>().FirstOrDefault()?.Tag==this;
  public Action Back()=>()=>{if(host.data!=book){host.Inbox50();return;}host.Go30(host.BoardRoot,host.InboxNav50,"返回上次待确认建议。");Show();};
  public void Stale(){outdated=true;Summary();}
  void Summary(){
   int n=review.Rows.Count(r=>r.Marked);
   summary.Text=outdated?"库有更新，请重新扫描":$"{review.Read} 份工程　·　{review.Rows.Count} 条待整理　·　{review.Problems.Count} 处不可读";
   adopt.Content=$"采用选中 {n}";discard.Content="忽略选中";adopt.IsEnabled=discard.IsEnabled=n>0;
  }
  Button Action(string title,System.Action run,bool marked=false)=>host.SButton30(title,run,marked);
  string priority60="全级别";
  void Filter(string value){mode=value;kind.Content=value+"  ▾";page=0;Render();}
  public void Show(){
   // 复用先前会话时重建容器。持久控件在原容器中仍有逻辑父级，必须先从旧布局中摘下。
   if(query.Parent!=null){
    var copy=new Tray50(host){folded70=new(folded70),open70=new(open70),savedOffset70=cards.VerticalOffset,review=review,mode=mode,priority60=priority60,page=page,focus=focus,outdated=outdated};
    copy.query.Text=query.Text;copy.Show();return;
   }
   var root=host.Head40(host.BoardRoot,"待整理收件箱",Action("规则与忽略",Rules),Action("搬家助手",host.MovePage50),
    Action("重新扫描",()=>_=Rescan(),true));
   host.MarkPanel50("收件箱");
   root.Tag=this;
   var top=new DockPanel{Margin=new Thickness(0,0,0,9)};DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
   PRight(top,discard);PRight(top,adopt);
   PRight(top,PButton("清空选择",()=>{foreach(var r in review.Rows)r.Marked=false;Render();}));
   PRight(top,PButton("全选筛选结果",()=>{foreach(var r in Visible())r.Marked=r.Kind!="风险";Render();}));
   top.Children.Add(summary);summary.VerticalAlignment=VerticalAlignment.Center;
   adopt.Click+=(_,_)=>Ask(review.Rows.Where(r=>r.Marked).ToArray(),false);
   discard.Click+=(_,_)=>Ask(review.Rows.Where(r=>r.Marked).ToArray(),true);
   // 级别筛选保留原勾选。高可信按钮单独列清单，不暗中提交隐藏的勾选项。
   tiers=Action(priority60+"  ▾",null);
   tiers.Click+=(_,_)=>host.Menu(tiers,new[]{"全级别"}.Concat(Tiers60),tier=>{
    priority60=tier;tiers.Content=tier+"  ▾";page=0;Render();
   });
   var trusted=Action("复核高可信项",()=>{
    var group=Visible().Where(t=>t.Confidence>=90&&t.Kind!="风险").ToArray();
    if(group.Length==0){host.Say("当前结果没有高可信建议。");return;}Ask(group,false);
   });
   var sub=host.SBar30(tiers,Action("同类汇总",Families60),trusted,Action("工程用途",host.Context60),Action("资料监视",host.WatchDesk70));
   DockPanel.SetDock(sub,Dock.Top);root.Children.Add(sub);
   var split=Split40(1,1.25);root.Children.Add(split);
   var list=new DockPanel();Side40(split,list,0);
   var search=new DockPanel();DockPanel.SetDock(search,Dock.Top);list.Children.Add(search);
   kind.Content=mode+"  ▾";kind.Margin=new Thickness(0,0,8,9);kind.Click+=(_,_)=>host.Menu(kind,InboxKinds50,Filter);search.Children.Add(kind);
   var find=new Grid();var hint=PText("搜索工程、分类或路径",12,"sub");hint.Margin=new Thickness(11,0,10,8);
   hint.VerticalAlignment=VerticalAlignment.Center;hint.IsHitTestVisible=false;hint.Visibility=Vis(query.Text=="");
   query.Margin=new Thickness(0,0,0,9);query.TextChanged+=(_,_)=>{hint.Visibility=Vis(query.Text=="");page=0;Render();};
   find.Children.Add(query);find.Children.Add(hint);search.Children.Add(find);
   var pages=new DockPanel{Margin=new Thickness(0,8,0,0)};DockPanel.SetDock(pages,Dock.Bottom);list.Children.Add(pages);
   prev.Click+=(_,_)=>{page--;Render();};next.Click+=(_,_)=>{page++;Render();};
   PRight(pages,next);pages.Children.Add(prev);pager.HorizontalAlignment=HorizontalAlignment.Center;pages.Children.Add(pager);
   cards.Content=left;info.Content=right;list.Children.Add(cards);Side40(split,info,1);
   Render();
  }
  public async Task Rescan(){
   if(!Alive)return;
   // 只复制与扫描有关的字段，防止大型封面和长历史被重复序列化。后台线程不碰任何 UI 控件。
   var snap=new ShelfData{WatchFolders70=book.WatchFolders70.ToList(),Aliases70=book.Aliases70.ToList(),InboxRules50=book.InboxRules50.ToList(),InboxSkips50=book.InboxSkips50.ToList(),HoldList60=book.HoldList60.ToList(),SavedCopies=book.SavedCopies.ToList()};
   foreach(var x in book.Items)snap.Items.Add(new(){FileName=x.FileName,ProjectId=x.ProjectId,Anchor45=x.Anchor45,Group=x.Group,ParentVersionId=x.ParentVersionId,
    Purpose60=x.Purpose60,Cover=x.Cover,Linked60=x.Linked60.ToList(),ApprovedStamp=x.ApprovedStamp,ApprovedFingerprint50=x.ApprovedFingerprint50,
    Family=x.Family,Tags=x.Tags,Note=x.Note,Space=x.Space,Suggested=x.Suggested,Audio=x.Audio,Approved=x.Approved,
    Prints=x.Prints.ToList(),Stems50=x.Stems50.ToList(),References50=x.References50.ToList()});
   await host.Busy("正在检查工程、版本与导出",async ct=>{
    var progress=host.ProgressLine50(ct);
    var found=await Task.Run(()=>host.Discover50(snap,ct,progress),ct);
    return ()=>{if(Alive){review=found;page=0;focus=null;outdated=false;Render();}};
   });
  }
  IEnumerable<Suggestion50> Visible(){
   string term=query.Text.Trim();
   return review.Rows.Where(r=>(priority60=="全级别"||priority60==r.Tier)&&(mode=="全部"||mode==r.Kind)&&(term==""||
    string.Join(" ",r.Track.FileName,r.Kind,r.Label,r.Value,r.Reason).Contains(term,StringComparison.OrdinalIgnoreCase)));
  }
  void Render(){
   Summary();left.Children.Clear();var rows=Visible().ToArray();
   var sections=rows.GroupBy(x=>WorkKey45(x.Track)).ToDictionary(x=>x.Key,x=>x.ToArray());
   var total=rows.Length;
   rows=sections.Values.SelectMany(x=>Expanded70(x)?x:x.Take(1)).ToArray();
   page=Math.Clamp(page,0,Math.Max(0,(rows.Length-1)/Size));
   pager.Text=$"{total} 项    ·    {page+1} / {Math.Max(1,(rows.Length+Size-1)/Size)}";
   prev.IsEnabled=page>0;next.IsEnabled=(page+1)*Size<rows.Length;
   var subset=rows.Skip(page*Size).Take(Size).ToArray();if(!subset.Contains(focus))focus=subset.FirstOrDefault();
   if(focus!=null&&!Expanded70(sections[WorkKey45(focus.Track)])&&subset.FirstOrDefault(x=>Expanded70(sections[WorkKey45(x.Track)])) is {} shown)focus=shown;
   var labels=new Dictionary<Suggestion50,Button>();
   foreach(var row in subset){
    var pack=sections[WorkKey45(row.Track)];
    if(ReferenceEquals(row,subset.First(s=>WorkKey45(s.Track)==WorkKey45(row.Track))))Header70(pack);
    if(!Expanded70(pack))continue;
    var strip=new DockPanel();
    var mark=new CheckBox{IsEnabled=row.Kind!="风险",IsChecked=row.Marked,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0),ToolTip="加入本次选择"};
    mark.SetResourceReference(FrameworkElement.StyleProperty,"pickStyle");
    mark.Click+=(_,_)=>{row.Marked=mark.IsChecked==true;Summary();};strip.Children.Add(mark);
    var lines=new StackPanel();lines.Children.Add(PText(pack.Length==1?row.Track.Title:row.Label,14,"ink",true));
    lines.Children.Add(PText(row.Kind+"   ·   "+ShortLabel70(row,pack),12,row.Kind=="风险"?"coral":"sub"));
    var btn=PButton("",()=>{focus=row;foreach(var kv in labels)kv.Value.SetResourceReference(Control.BackgroundProperty,kv.Key==row?"selected":"panel");Details();});
    btn.Content=lines;btn.ToolTip=AudioKind50(row.Kind)?row.Value:row.Track.FileName;btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    btn.Padding=new Thickness(12,11,9,11);btn.Margin=new Thickness(0,0,6,6);
    btn.SetResourceReference(Control.BackgroundProperty,focus==row?"selected":"panel");
    labels.Add(row,btn);strip.Children.Add(btn);left.Children.Add(strip);
   }
   cards.ScrollToVerticalOffset(savedOffset70);savedOffset70=0;Details();
  }
  void Details(){
   right.Children.Clear();info.ScrollToHome();var row=focus;
   if(row!=null){
    var group=host.SGroup30(right,row.Kind+"   ·   "+row.Track.Title,row.Track.FileName);
    group.Children.Add(PText(row.Label,16,"coral",true));
    group.Children.Add(PText(row.Tier+"    /    "+(row.Confidence==100?"检查发现":"规则可信度 "+row.Confidence+" / 100"),13,"gold"));
    group.Children.Add(host.SText30(row.Reason));
    if(AudioKind50(row.Kind)){
     group.Children.Add(host.SText30(row.Value));
     CompareNames70(row,group);
     group.Children.Add(host.SText30(row.Kind switch{"参考"=>"仅登记为参考曲，同时加入本书房参考库。","分轨"=>"仅登记为分轨，排除整曲自动选择。",_=>"只加入试听版本。不会更改当前定稿。"}));
    }
    if(row.Parent!=null)group.Children.Add(host.SText30("上游版本　"+row.Parent.FileName+"\n采用后只设置父版本，保留作品分组与主版本。"));
    var tools=host.SBar30(Action("采用这条",()=>Ask([row],false),true),Action("忽略",()=>Ask([row],true)));
    if(row.Kind=="风险"){
     tools=host.SBar30(Action("核对问题",()=>{
      var t=book.Items.FirstOrDefault(x=>x.ProjectId==row.Track.ProjectId);if(t==null)return;
      if(row.Value.Contains("定稿"))host.OpenReview45(t);
      else if(row.Value.Contains("备份"))host.EnterVault(t.FileName);else host.EnterJobs(t);
     },true));
    }
    if(row.Kind=="用途"){
     var change=Action("修正用途 ▾",null);
     change.Click+=(_,_)=>host.Menu(change,Purposes60,s=>Change(row,row with{Value=s,Reason="本次手动指定",Confidence=100}));
     tools.Children.Add(change);
    }
    if(FileKinds60.Contains(row.Kind)){
     group.Children.Add(host.SText30(row.Value));tools.Children.Add(Action("定位",()=>host.Locate(row.Value)));
    }
    if(AudioKind50(row.Kind)){
     var role=Action("更改类别 ▾",null);
     role.Click+=(_,_)=>host.Menu(role,InboxKinds50.Skip(3).Take(7),v=>Change(row,row with{Kind=v,Reason="本次手动调整"}));
     tools.Children.Add(role);
     // 同一目录里存在多份工程时允许修正归属，避免把参考或分轨强制关联到最新版本。
     var peers=book.Items.Where(t=>eq(t.Dir,row.Track.Dir)&&t.ProjectId!=row.Track.ProjectId&&!Known50(t,row.Value))
      .OrderBy(t=>t.Title).ToArray();
     if(peers.Length!=0){
      var bind=Action("改归属 ▾",null);bind.Click+=(_,_)=>host.Menu(bind,peers.Select(t=>t.Title),label=>{
       var item=peers.First(t=>t.Title==label);
       var chosen=new TrackFile{FileName=item.FileName,ProjectId=item.ProjectId};
       Change(row,row with{Track=chosen,Reason="手动改选了同目录工程。采用前将重新核对。"});
      });
      tools.Children.Add(bind);
     }
     tools.Children.Add(Action("定位",()=>host.Locate(row.Value)));
    }else if(row.Kind=="分组"){
     tools.Children.Add(Action("调整与学习",()=>Teach(row)));
    }
    group.Children.Add(tools);
    var hold=Action("稍后处理  ▾",null);
    hold.Click+=(_,_)=>host.Menu(hold,["仅跳过本次","明天再看","一周后","一直忽略"],v=>{
     if(!Alive)return;
     if(v!="仅跳过本次"){
      var until=v=="一直忽略"?DateTime.MaxValue:DateTime.Today.AddDays(v=="明天再看"?1:7).ToUniversalTime();
      book.HoldList60.Add(new(row.Track.ProjectId,row.Kind,row.Value,until));host.Save();
     }
     review.Rows.Remove(row);Render();
    });
    group.Children.Add(hold);
    if(row.Details!="")host.SGroup30(right,row.Kind=="风险"?"检查依据":"版本差异",row.Details);
    else if(row.Kind=="分组")host.SGroup30(right,"让建议贴合你的习惯","可将这次选择保存为名称关键词或同一目录的规则。新建议仍然等你确认。");
   }else{
    var empty=host.SGroup30(right,"当前没有待确认项","选择其他分类、清空搜索或重新扫描。已有的手动分组、版本关系和音频关联都会保留。");
    if(query.Text!=""||mode!="全部"||priority60!="全级别")empty.Children.Add(Action("查看全部",()=>{query.Clear();priority60="全级别";tiers.Content="全级别  ▾";Filter("全部");}));
   }
   if(review.Problems.Count>0){
    var errors=host.SGroup30(right,$"{review.Problems.Count} 个位置未读取","离线和异常工程不会自动移除。");
    errors.Children.Add(Action("查看原因",()=>host.Dialog("未读取的位置","可在工程整理中核对后重新扫描。",string.Join("\n",review.Problems))));
   }
  }
  void Change(Suggestion50 old,Suggestion50 current){
   int index=review.Rows.IndexOf(old);
   if(index<0)return;
   review.Rows[index]=focus=current;
   mode="全部";kind.Content=mode+"  ▾";query.Clear();page=index/Size;focus=current;Render();
  }
  void Ask(Suggestion50[] rows,bool ignore){
   if(rows.Length==0)return;
   string detail=string.Join("\n",rows.Select(r=>r.Track.Title+"　·　"+r.Kind+"　→　"+r.Label));
   host.Dialog(ignore?"忽略这些建议？":"核对本次整理",$"共 {rows.Length} 条。"+(ignore?"可在规则与忽略中恢复。":"只写入当前书房。离线、已变化或冲突的记录会跳过。"),
    detail,ignore?"确认忽略":"确认采用",async()=>{
     if(!Alive)return;
     if(ignore){
      book.InboxSkips50.AddRange(rows.Select(r=>r.Skip));var remove=rows.ToHashSet();
      review.Rows.RemoveAll(r=>remove.Contains(r));host.Save();Render();return;
     }
     await host.Busy("复核建议的原始依据",async ct=>{
      var valid=await Task.Run(()=>rows.Where(r=>StillValid50(r,ct)).ToArray(),ct);
      return ()=>{
       if(!Alive)return;
       int used=host.Accept50(book,valid);if(used>0)host.Save();
       var done=rows.ToHashSet();review.Rows.RemoveAll(r=>done.Contains(r));
       if(used<rows.Length)outdated=true;
       Render();host.Say($"采用 {used} 条，跳过 {rows.Length-used} 条。可重新扫描获取最新建议。");
      };
     });
    });
  }
  void Teach(Suggestion50 row){
   right.Children.Clear();var box=host.SGroup30(right,"调整分组建议","只调整本条不会创建规则。学习后从下次扫描开始为未分组工程提供建议。");
   var value=Input40(row.Value,"分组名称",50);var word=Input40("","例：星夜、镜头、木管",48);
   box.Children.Add(host.Labeled40("分组名称",value));box.Children.Add(host.Labeled40("名称关键词",word));
   void Apply(int remember){
    if(value.Text.Trim()=="")throw new IOException("请填写分组名称。");
    if(remember!=0){Learn50(book,remember==1?row.Track.Dir:"",remember==1?"":word.Text,value.Text);host.Save();}
    Change(row,row with{Value=value.Text.Trim(),Reason=remember==0?"本次手动调整":"已学习，可在规则与忽略中管理"});
   }
   box.Children.Add(host.SBar30(Action("只调本条",()=>Apply(0)),Action("学习同目录",()=>Apply(1)),Action("学习关键词",()=>Apply(2),true),Action("取消",Details)));
  }
  void Families60(){
   right.Children.Clear();info.ScrollToTop();
   host.SGroup30(right,"同类汇总","以当前筛选范围计算。点击核对后可预览整组，也可返回逐项选择。").Children.Add(Action("返回",Details));
   foreach(var g in Visible().GroupBy(r=>(r.Kind,Value:r.Kind is "分组" or "用途" or "风险"?r.Value:""))){
    var list=g.ToArray();var box=host.SGroup30(right,g.Key.Kind+"   "+g.Key.Value+"   ·   "+list.Length+" 项",
     string.Join("、",list.Select(x=>x.Track.Title).Distinct().Take(5)));
    if(g.Key.Kind!="风险")box.Children.Add(Action("核对这组",()=>Ask(list,false)));
   }
  }
  void Rules(){
   right.Children.Clear();info.ScrollToHome();
   var top=host.SGroup30(right,"本地规则与忽略","同一条只采用最靠前的启用规则。修改从下次扫描生效。");
   top.Children.Add(host.SBar30(Action("返回",Details),Action("重新扫描",()=>_=Rescan(),true)));
   var word=Input40("","文件名关键词",48);var group=Input40("","建议组名",50);
   top.Children.Add(PColumns(PField("文件名含有",word),PField("建议分组",group)));
   top.Children.Add(Action("保存关键词规则",()=>{Learn50(book,"",word.Text,group.Text);host.Save();Rules();}));
   foreach(var offer in RuleOffers50(book).OrderByDescending(t=>t.Count).Take(10)){
    var card=host.SGroup30(right,"建议学习　"+offer.Group,$"{offer.Count} 部不同作品使用同一分组。\n{offer.Dir}");
    card.Children.Add(Action("学习此目录",()=>{Learn50(book,offer.Dir,"",offer.Group);host.Save();Rules();}));
   }
   foreach(var rule in book.InboxRules50){
    var card=host.SGroup30(right,rule.Group,(rule.Folder!=""?"目录　"+rule.Folder:"名称含有　"+rule.Keyword)+"\n已采用 "+rule.Uses+" 次");
    card.Children.Add(host.SBar30(Action(rule.Active?"停用":"启用",()=>{rule.Active=!rule.Active;host.Save();Rules();}),
     Action("忘记规则",()=>{book.InboxRules50.Remove(rule);host.Save();Rules();})));
   }
   foreach(var h in book.HoldList60.Where(h=>h.Until>DateTime.UtcNow).ToArray()){
    var item=book.Items.FirstOrDefault(x=>x.ProjectId==h.Project);
    var card=host.SGroup30(right,h.Kind+"　"+(item?.Title??"已移出"),(h.Until==DateTime.MaxValue?"一直忽略":h.Until.ToLocalTime().ToString("yyyy.MM.dd")+" 再看")+"　"+h.Value);
    card.Children.Add(Action("恢复提示",()=>{book.HoldList60.Remove(h);host.Save();Rules();}));
   }
   var hidden=host.SGroup30(right,"已忽略　"+book.InboxSkips50.Count,"恢复后请重新扫描。文件更新时可重新出现。");
   if(book.InboxSkips50.Count>0)hidden.Children.Add(Action("全部恢复",()=>{book.InboxSkips50.Clear();host.Save();Rules();}));
   var names=book.Items.ToDictionary(t=>t.ProjectId);
   var rows=new StackPanel();right.Children.Add(rows);int offset=0;
   void DrawIgnored(){
    rows.Children.Clear();int total=book.InboxSkips50.Count;
    offset=Math.Min(offset,Math.Max(0,(total-1)/15*15));
    if(total>15)rows.Children.Add(host.SBar30(Action("上一页",()=>{offset=Math.Max(0,offset-15);DrawIgnored();}),
     Action("下一页",()=>{offset+=15;DrawIgnored();}),host.SText30($"第 {offset/15+1} 页")));
    for(int i=total-1-offset;i>=Math.Max(0,total-offset-15);i--){
     var s=book.InboxSkips50[i];
     var card=host.SGroup30(rows,names.GetValueOrDefault(s.ProjectId)?.Title??"已移出工程库",s.Kind+"　"+(s.Kind=="版本树"?names.GetValueOrDefault(s.Value)?.Title:s.Value));
     card.Children.Add(Action("恢复",()=>{book.InboxSkips50.Remove(s);host.Save();Rules();}));
    }
   }
   DrawIgnored();
  }
 }
}
