// 作品管理入口。复用工程看板容器及其主题，选作品、选版本和切标签互不替代。
// 只有当前页绘制控件。输入框实时更新索引草稿，避开右栏重绘时丢失刚输入的文字。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;
namespace Angel;
public partial class Study {
 // BoardRoot 与原看板及档案共用。仅当前根节点确属本页且书房未切换时捕获返回状态。
 Action ReturnWorks45(){
  if(BoardRoot.Children.OfType<DockPanel>().FirstOrDefault()?.Tag is WorksDesk45 desk)return desk.ReturnToPage();
  return null;
 }
 sealed partial class WorksDesk45 {
  readonly Study host;
  readonly ShelfData book;
  TrackFile x;
  Production45 p=>x.Production??=new();
  int tab,page;
  string filter="全部作品";
  const int PerPage=14;
  readonly string[] tabs=["作品归集","制作流程","委托与人员","影视 Cue","游戏","专辑","交付历史","插件依赖","作品集"];
  readonly string[] modes=["全部作品","沉睡","搁置","灵感","封存","未完成","已完成","委托","已交付","已公开"];
  readonly StackPanel side=new(),body=new();
  readonly ScrollViewer scroll=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  readonly TextBox query=PEditor("",110);
  readonly TextBlock pageInfo=PText("",12,"sub");
  readonly Button filterButton=PButton("",null),prev=PButton("‹",null),next=PButton("›",null);
  readonly UniformGrid strip=new(){Rows=1};
  readonly DockPanel version=new(){Margin=new Thickness(0,0,0,9)};
  readonly Dictionary<string,TrackFile[]> groups=new();
  TrackFile[] shown=[];
  public WorksDesk45(Study owner,TrackFile initial,int initialTab){
   host=owner;book=owner.data;tab=initialTab;
   x=initial!=null&&book.Items.Contains(initial)?initial:null;
  }
  bool Active=>host.data==book&&host.activePage==host.BoardRoot&&body.IsVisible;
  void Save()=>host.Save();
  void Say(string text)=>host.Say(text);
  static Button ActionButton(string label,Action action,bool marked=false){
   var b=PButton(label,action,marked?"primary":null);
   b.Margin=new Thickness(0,3,6,3);return b;
  }
  StackPanel Group(string name,string hint="")=>host.SGroup30(body,name,hint);
  StackPanel Group(StackPanel area,string name,string hint="")=>host.SGroup30(area,name,hint);
  WrapPanel Bar(params UIElement[] fields)=>host.SBar30(fields);
  TextBlock Hint(string text)=>host.SText30(text);
  TextBox Entry(string value,Action<string> edit,bool multiline=false,int max=140){
   var box=PEditor(value??"",multiline?Math.Max(max,4000):max,multiline);
   box.TextChanged+=(_,_)=>{edit(box.Text);Save();};return box;
  }
  Button Choice(string current,IEnumerable<string> options,Action<string> set){
   var b=PButton(First40(current,"选择")+"  ▾",null);
   b.Click+=(_,_)=>host.Menu(b,options,v=>{set(v);b.Content=v+"  ▾";Save();});
   return b;
  }
  void Confirm(string title,string reason,Action run,string button="确认"){
   host.Dialog(title,reason,"",button,()=>{if(host.data==book&&host.activePage==host.BoardRoot)run();});
  }
  void TextExport(string title,string text){
   try{
    var dialog=new SaveFileDialog{Title="导出"+title,Filter="文本清单|*.txt",FileName=title+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt"};
    if(dialog.ShowDialog(host)!=true)return;
    ExportText45(text,dialog.FileName);Say("已保存清单  "+dialog.FileName);
   }catch(Exception e){host.Dialog("清单未导出",e.GetBaseException().Message);}
  }
  public Action ReturnToPage(){
   var selected=x;var mode=filter;var section=tab;var term=query.Text;var position=scroll.VerticalOffset;
   return ()=>{
    if(host.data!=book){host.OpenWorks45();return;}
    host.StartWorks45(selected,section);
    if(host.BoardRoot.Children.OfType<DockPanel>().FirstOrDefault()?.Tag is not WorksDesk45 next)return;
    next.filter=mode;next.query.Text=term;next.x=selected;next.Refresh(true);
    host.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>next.scroll.ScrollToVerticalOffset(position)));
   };
  }
  public void Show(){
   var pageRoot=new DockPanel{Tag=this};host.BoardRoot.Children.Add(pageRoot);
   var top=new DockPanel{Margin=new Thickness(0,4,0,12)};
   DockPanel.SetDock(top,Dock.Top);pageRoot.Children.Add(top);
   PRight(top,PButton("工程看板",()=>host.BoardPage(null,null)));
   if(book.Items.Count!=0){
    PRight(top,PButton("交付管理",()=>{if(x!=null)host.DeliveryPage40(x);}));
    PRight(top,PButton("作品档案",()=>{if(x!=null)host.OpenDossier(x);}));
    PRight(top,PButton("试听",()=>{if(x!=null)host.Hear40(x);},"primary"));
   }
   top.Children.Add(PText("作品管理",23,"ink",true));
   if(book.Items.Count==0){
    var nothing=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
    nothing.Children.Add(Hint("先收录一个工程，就能整理分支、委托和交付记录。"));
    nothing.Children.Add(PButton("打开工程库",host.ResetView));pageRoot.Children.Add(nothing);return;
   }
   DockPanel.SetDock(strip,Dock.Top);strip.Margin=new Thickness(0,0,0,13);pageRoot.Children.Add(strip);
   for(int i=0;i<tabs.Length;i++){
    if(i==4&&!host.Shows50("game")){
     if(tab==4)tab=0;
     continue;
    }
    int index=i;var btn=PButton(tabs[i],()=>{tab=index;Render();});btn.Name="WorkTab45_"+i;
    btn.Tag=index;
    btn.Margin=new Thickness(0,0,i==tabs.Length-1?0:4,0);btn.Padding=new Thickness(4,10,4,10);strip.Children.Add(btn);
   }
   var left=new DockPanel{Width=189,Margin=new Thickness(0,0,13,0)};
   DockPanel.SetDock(left,Dock.Left);pageRoot.Children.Add(left);
   var tools=new StackPanel{Margin=new Thickness(0,0,0,8)};
   DockPanel.SetDock(tools,Dock.Top);left.Children.Add(tools);
   filterButton.Click+=(_,_)=>host.Menu(filterButton,modes,v=>{filter=v;page=0;Refresh();});
   tools.Children.Add(filterButton);query.Margin=new Thickness(0,7,0,0);
   query.ToolTip="搜索工程、分支、委托、Cue 或署名";
   var searchLabel=PText("搜索作品与资料",12,"sub");searchLabel.Margin=new Thickness(2,8,0,0);
   tools.Children.Add(searchLabel);tools.Children.Add(query);
   query.TextChanged+=(_,_)=>{page=0;Refresh();};
   var paging=new DockPanel{Margin=new Thickness(0,8,0,0)};
   DockPanel.SetDock(paging,Dock.Bottom);left.Children.Add(paging);
   prev.Click+=(_,_)=>{page--;PickPage();};next.Click+=(_,_)=>{page++;PickPage();};
   PRight(paging,next);paging.Children.Add(prev);pageInfo.HorizontalAlignment=HorizontalAlignment.Center;paging.Children.Add(pageInfo);
   left.Children.Add(new ScrollViewer{Content=side,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
   var panel=new DockPanel();pageRoot.Children.Add(panel);
   DockPanel.SetDock(version,Dock.Top);panel.Children.Add(version);
   scroll.Content=body;panel.Children.Add(scroll);
   Refresh(true);
  }
  bool Match(TrackFile t){
   bool accepted=filter switch{
    "沉睡"=>Dormant45(t,book.SleepDays45,DateTime.Today),"封存"=>t.Status=="归档",
    "搁置" or "灵感"=>t.Production?.State==filter,
    "未完成"=>!t.Finished30,"已完成"=>t.Finished30,
    "委托"=>ClientOf40(t)!=""||!string.IsNullOrWhiteSpace(t.Production?.Brief),
    "已交付"=>t.Production?.Deliveries.Count>0,
    "已公开"=>t.Production?.Public.Include==true,_=>true
   };
   return accepted&&t.MatchesText30(query.Text.Trim());
  }
  // 搜索命中的是成员版本时直接选中该版本。列表每组只出现一次，避免统计放大。
  void Refresh(bool locate=false){
   groups.Clear();var choices=new List<TrackFile>();
   foreach(var group in book.Items.GroupBy(WorkKey45)){
    var members=group.OrderByDescending(t=>t.ProjectId==group.Key).ThenByDescending(t=>t.IsMainVersion).ThenByDescending(t=>t.Modified).ToArray();
    groups[group.Key]=members;
    if(members.FirstOrDefault(Match) is TrackFile match)choices.Add(match);
   }
   shown=choices.OrderByDescending(t=>t.Pinned).ThenByDescending(LastWork45).ToArray();
   int index=x==null?-1:Array.FindIndex(shown,t=>WorkKey45(t)==WorkKey45(x));
   if(locate&&index>=0)page=index/PerPage;
   page=Math.Clamp(page,0,Math.Max(0,(shown.Length-1)/PerPage));
   if(index<0||index/PerPage!=page||!Match(x))x=shown.ElementAtOrDefault(page*PerPage);
   filterButton.Content=filter+"   "+shown.Length+"   ▾";DrawLeft();Render();
  }
  void PickPage(){
   page=Math.Clamp(page,0,Math.Max(0,(shown.Length-1)/PerPage));x=shown.ElementAtOrDefault(page*PerPage);
   DrawLeft();Render();
   if(side.Parent is ScrollViewer view)view.ScrollToHome();
  }
  void DrawLeft(){
   side.Children.Clear();
   foreach(var item in shown.Skip(page*PerPage).Take(PerPage)){
    var relatives=groups[WorkKey45(item)];
    bool chosen=x!=null&&WorkKey45(item)==WorkKey45(x);
    var view=chosen?x:item;
    var button=PButton("",()=>{x=item;DrawLeft();Render();});button.ToolTip=view.FileName;
    button.Padding=new Thickness(8,9,8,9);button.Margin=new Thickness(0,0,3,5);
    button.SetResourceReference(Control.BackgroundProperty,chosen?"selected":"panel");button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    var line=new DockPanel();var spine=new Border{Width=5,CornerRadius=new CornerRadius(2),Background=Dye40(Leather40(view).Shine),Margin=new Thickness(0,1,9,1)};
    line.Children.Add(spine);var details=new StackPanel();
    details.Children.Add(PText(view.CardTitle30,14,chosen?"coral":"ink",true));
    string state=Dormant45(view,book.SleepDays45,DateTime.Today)?"沉睡":First40(view.Production?.State,view.Status);
    var secondary=PText($"{relatives.Length} 份工程  ·  {state}",11.5,"sub");secondary.Margin=new Thickness(0,4,0,0);
    details.Children.Add(secondary);line.Children.Add(details);button.Content=line;side.Children.Add(button);
   }
   prev.IsEnabled=page>0;next.IsEnabled=(page+1)*PerPage<shown.Length;
   pageInfo.Text=(page+1)+" / "+Math.Max(1,(shown.Length+PerPage-1)/PerPage);
  }
  void Render(){
   foreach(Button b in strip.Children){
    int j=(int)b.Tag;b.SetResourceReference(Control.BackgroundProperty,j==tab?"selected":"panel");
    b.SetResourceReference(Control.ForegroundProperty,j==tab?"coral":"ink");
    b.FontWeight=j==tab?FontWeights.DemiBold:FontWeights.Normal;
   }
   body.Children.Clear();version.Children.Clear();scroll.ScrollToTop();
   if(x==null){
    var none=Group("没有符合条件的作品","可切换左侧范围或清空搜索。");
    none.Children.Add(ActionButton("显示全部",()=>{filter=modes[0];query.Clear();page=0;Refresh();}));
    if(filter=="沉睡")SleepOptions(none);
    return;
   }
   var members=groups[WorkKey45(x)];
   var switcher=PButton("切换工程  ·  "+members.Length+"  ▾",null);
   switcher.IsEnabled=members.Length>1;
   switcher.Click+=(_,_)=>SelectProject("切换作品内的工程",members,t=>{x=t;DrawLeft();Render();});
   PRight(version,switcher);
   var title=PText(x.CardTitle30,18,"ink",true);title.ToolTip=x.FileName;version.Children.Add(title);
   switch(tab){
    case 0:Overview();break;
    case 1:Flow();break;
    case 2:Client();break;
    case 3:Cues();break;
    case 4:Game();break;
    case 5:Album();break;
    case 6:Deliveries();break;
    case 7:Dependencies();break;
    default:Folio();break;
   }
  }
  // 增量搜索限制同时生成的选项数，避免大量工程下展开超长菜单。路径同时显示，区分同名版本。
  void SelectProject(string title,IEnumerable<TrackFile> options,Action<TrackFile> pick){
   var candidates=options.ToArray();
   body.Children.Clear();scroll.ScrollToTop();
   var header=Group(title);header.Children.Add(ActionButton("返回",Render));
   var search=PEditor("");header.Children.Add(PField("按工程名或目录查找",search));
   var list=new StackPanel();body.Children.Add(list);
   int offset=0;
   void Fill(){
    list.Children.Clear();var matches=candidates.Where(t=>t.MatchesText30(search.Text.Trim())).ToArray();
    list.Children.Add(Bar(ActionButton("上一页",()=>{offset=Math.Max(0,offset-10);Fill();}),
     ActionButton("下一页",()=>{if(offset+10<matches.Length)offset+=10;Fill();}),Hint($"共 {matches.Length} 个工程   ·   第 {1+offset/10} 页")));
    foreach(var target in matches.Skip(offset).Take(10)){
     var card=Group(list,target.CardTitle30,target.FileName);
     card.Children.Add(ActionButton("选择此工程",()=>pick(target),true));
    }
   }
   search.TextChanged+=(_,_)=>{offset=0;Fill();};Fill();search.Focus();
  }
 }
}
