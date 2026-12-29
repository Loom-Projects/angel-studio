// 工程看板与智能收藏夹。视图只在当前分类求值，列表使用容器回收；
// 拖放传递库内 ProjectId，不访问资源管理器、不移动工程或复制任何素材。
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
namespace Angel;

public partial class Study {
 // 视图助手只在此组页面使用，文字和面板颜色保留 DynamicResource，允许随时切换夜间模式。
 static TextBlock PText(string text,double size=14,string color="ink",bool emphasis=false){
  var label=new TextBlock{Text=text,FontSize=size,FontWeight=emphasis?FontWeights.DemiBold:FontWeights.Normal};
  label.SetResourceReference(TextBlock.ForegroundProperty,color);
  return label;
 }
 static Button PButton(string title,Action callback,string style=null){
  var button=new Button{Content=title,Padding=new Thickness(11,8,11,8),FontSize=13};
  if(style!=null)button.SetResourceReference(StyleProperty,style);
  if(callback!=null)button.Click+=(_,_)=>callback();
  return button;
 }
 static Border PCard(UIElement body,int pad=14,string color="panel"){
  var surface=new Border{Child=body,Padding=new Thickness(pad),CornerRadius=new CornerRadius(11)};
  surface.SetResourceReference(Border.BackgroundProperty,color);
  return surface;
 }
 static void PRight(DockPanel row,FrameworkElement item){
  DockPanel.SetDock(item,Dock.Right);item.Margin=new Thickness(7,0,0,0);row.Children.Add(item);
 }
 static TextBox PEditor(string value,int limit=140,bool paragraphs=false){
  return new TextBox{Text=value??"",MaxLength=limit,AcceptsReturn=paragraphs,MinHeight=paragraphs?68:35,
   VerticalContentAlignment=paragraphs?VerticalAlignment.Top:VerticalAlignment.Center,
   TextWrapping=paragraphs?TextWrapping.Wrap:TextWrapping.NoWrap,FontSize=13,
   MaxHeight=paragraphs?175:44,VerticalScrollBarVisibility=paragraphs?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled};
 }
 // 按列等分可用宽度；子元素用最小边距，窄窗口下日期和短按钮仍可用。
 static Grid PColumns(params FrameworkElement[] fields){
  var grid=new Grid();
  for(int i=0;i<fields.Length;i++){
   var x=fields[i];grid.ColumnDefinitions.Add(new ColumnDefinition());
   x.Margin=new Thickness(i==0?0:5,0,i==fields.Length-1?0:5,0);
   Grid.SetColumn(x,i);grid.Children.Add(x);
  }
  return grid;
 }
 static StackPanel PField(string name,FrameworkElement control){
  var box=new StackPanel();var label=PText(name,12,"sub");
  label.Margin=new Thickness(0,9,0,5);box.Children.Add(label);box.Children.Add(control);
  System.Windows.Automation.AutomationProperties.SetName(control,name);
  return box;
 }

 // 五列是视觉分组，未分类、归档两个精确状态仍保存在对象上，可以从快捷菜单选择。
 static readonly string[] LaneTitles30={"草稿","制作中","待修改","待交付","已完成"};
 static int Lane30(TrackFile x)=>x.Status switch{"制作中"=>1,"待修改"=>2,"待交付"=>3,"已完成" or "归档"=>4,_=>0};
 const string DragProject30="Angel.Study.ProjectId.3";
 SmartFolder30 boardRule30=new(){Name="全部工程"};
 string boardSearch30="";
 TextBox boardQuery30;
 TextBlock boardHint30;
 ListBox[] boardLists30;
 TextBlock[] laneCounts30;
 TextBlock[] emptyLanes30;
 HashSet<string> boardDiskHits30;
 TrackFile moving30;
 CancellationTokenSource boardCts30;
 DataTemplate boardCard30;
 Grid lanes30;
 TrackFile dossierItem30;
 string boardPresetHint30=>Presets30.FirstOrDefault(p=>p.Key==boardRule30.Preset).Hint??"已保存的收藏规则";

 void EndBoardWork30(){
  boardCts30?.Cancel();boardCts30=null;dossierItem30=null;moving30=null;
 }
 void BoardPage(object s,RoutedEventArgs e){
  Go30(BoardRoot,BoardNav,"工程看板");
  EndBoardWork30();
  NormalizeVersions30();
  // 回到看板时保留本会话搜索；新索引如未包含上次的自定义条件，避免继续使用旧数据。
  if(!data.SmartFolders.Contains(boardRule30)&&!Presets30.Any(p=>p.Title==boardRule30.Name))
   boardRule30=new(){Name="全部工程"};
  BoardRoot.Children.Clear();
  if(boardCard30==null){
   var dictionary=new ResourceDictionary{Source=new Uri("pack://application:,,,/Projects30.xaml")};
   boardCard30=(DataTemplate)dictionary["ProjectCard30"];
   BoardRoot.IsVisibleChanged+=(_,_)=>{if(!BoardRoot.IsVisible)EndBoardWork30();};
  }
  var page=new DockPanel();BoardRoot.Children.Add(page);
  var tools=new DockPanel{Margin=new Thickness(0,10,0,0)};DockPanel.SetDock(tools,Dock.Top);page.Children.Add(tools);
  var title=PText("工程看板",23,"ink",true);title.Margin=new Thickness(0,0,20,0);tools.Children.Add(title);
  var picker=PButton(boardRule30.Name+"  ▾",null);
  picker.MaxWidth=165;picker.ToolTip="选择智能收藏夹";
  picker.SetResourceReference(BackgroundProperty,"selected");picker.SetResourceReference(ForegroundProperty,"coral");
  picker.Click+=(_,_)=>Menu(picker,Presets30.Select(f=>f.Title).Concat(data.SmartFolders.Select(f=>f.Name)),name=>{
   boardRule30=data.SmartFolders.FirstOrDefault(f=>eq(f.Name,name))??new SmartFolder30{Name=name,Preset=Presets30.First(f=>f.Title==name).Key};
   boardSearch30="";BoardPage(null,null);
  });
  tools.Children.Add(picker);
  var create=PButton("＋ 智能收藏夹",()=>FolderEditor30(null),"link");tools.Children.Add(create);
  if(data.SmartFolders.Contains(boardRule30))tools.Children.Add(PButton("编辑",()=>FolderEditor30(boardRule30),"link"));
  var refresh=PButton("刷新",()=>BoardPage(null,null),"link");PRight(tools,refresh);
  var query=new Grid{Margin=new Thickness(10,0,0,0),MaxWidth=275,HorizontalAlignment=HorizontalAlignment.Stretch};
  boardQuery30=PEditor(boardSearch30);query.Children.Add(boardQuery30);
  var place=PText("搜索作品、委托人或任务",12,"sub");place.Margin=new Thickness(10,0,4,0);place.IsHitTestVisible=false;
  place.Visibility=Vis(boardSearch30.Length==0);query.Children.Add(place);tools.Children.Add(query);

  var summary=new DockPanel{Margin=new Thickness(0,11,0,14)};DockPanel.SetDock(summary,Dock.Top);page.Children.Add(summary);
  var note=PText("单击编辑  /  拖动更改进度",12,"sub");PRight(summary,note);
  boardHint30=PText(boardPresetHint30,13,"sub");summary.Children.Add(boardHint30);
  boardLists30=new ListBox[5];laneCounts30=new TextBlock[5];emptyLanes30=new TextBlock[5];lanes30=new Grid();
  var scroller=new ScrollViewer{Content=lanes30,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
  // 外层仅处理非常窄的窗口，垂直滚动归各自列管，不能给虚拟化列表无限高。
  void Layout(){
   if(scroller.Content!=lanes30)return;
   lanes30.Width=Math.Max(620,Math.Floor(scroller.ViewportWidth));
   foreach(var lane in boardLists30)lane.Tag=lanes30.Width<850;
  }
  scroller.SizeChanged+=(_,_)=>Layout();scroller.Loaded+=(_,_)=>Layout();
  page.Children.Add(scroller);
  for(int i=0;i<5;i++){
   int lane=i;
   lanes30.ColumnDefinitions.Add(new ColumnDefinition());
   var head=new DockPanel{Margin=new Thickness(8,10,8,9)};
   var count=laneCounts30[i]=PText("0",13,"sub");PRight(head,count);
   var dot=PText("●",10,i switch{0=>"sub",1=>"coral",2=>"gold",3=>"accent",_=>"ink"});
   dot.Margin=new Thickness(0,0,7,0);head.Children.Add(dot);head.Children.Add(PText(LaneTitles30[i],15,"ink",true));
   var list=boardLists30[i]=new ListBox{BorderThickness=new Thickness(0),Background=Brushes.Transparent,ItemTemplate=boardCard30,
    HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(0,0,0,6)};
   ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
   ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Auto);
   VirtualizingPanel.SetIsVirtualizing(list,true);VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
   var body=new DockPanel();DockPanel.SetDock(head,Dock.Top);body.Children.Add(head);
   var surface=PCard(body,3,"panel2");surface.Margin=new Thickness(i==0?0:4,0,i==4?0:4,0);
   Grid.SetColumn(surface,i);lanes30.Children.Add(surface);
   var empty=PText("暂无作品",12,"sub");empty.HorizontalAlignment=HorizontalAlignment.Center;empty.VerticalAlignment=VerticalAlignment.Top;empty.Margin=new Thickness(0,29,0,0);
   empty.IsHitTestVisible=false;body.Children.Add(new Grid{Children={empty,list}});
   emptyLanes30[i]=empty;
   BoardGesture30(list,surface,lane);
  }
  boardQuery30.TextChanged+=(_,_)=>{boardSearch30=boardQuery30.Text;place.Visibility=Vis(boardSearch30.Length==0);FilterBoard30();};
  boardDiskHits30=null;FilterBoard30();_=ReadBoard30();
  Say(data.Items.Count==0?"先在工程库添加工程，或把工程拖进书房。":"「草稿」含未分类，「已完成」含归档。点卡片菜单可选择全部进度。");
 }

 async Task ReadBoard30(){
  using var run=boardCts30=new CancellationTokenSource();
  var ct=run.Token;
  var entries=data.Items.ToArray();var paths=entries.Select(x=>x.FileName).ToArray();
  try{
   var stamps=await Task.Run(()=>{
    var values=new DateTime[paths.Length];
    for(int n=0;n<paths.Length;n++){
     ct.ThrowIfCancellationRequested();
     try{if(System.IO.File.Exists(paths[n]))values[n]=System.IO.File.GetLastWriteTime(paths[n]);}catch(System.IO.IOException){}catch(UnauthorizedAccessException){}
    }
    return values;
   },ct);
   if(ct.IsCancellationRequested)return;
   for(int n=0;n<entries.Length;n++)if(eq(entries[n].FileName,paths[n]))entries[n].Modified=stamps[n];
   if(boardRule30.Preset is "fault" or "backup" or "ready" or "oldmix"){
    var hits=await BoardDiskMatches30(boardRule30.Preset,entries.Where(x=>Meets30(x,boardRule30,DateTime.Now)),data.SavedCopies,ct);
    if(ct.IsCancellationRequested)return;
    boardDiskHits30=hits;
   }
   FilterBoard30();
  }catch(OperationCanceledException){}
  catch(Exception ex){if(!ct.IsCancellationRequested)boardHint30.Text="检查未完成，可刷新重试。"+ex.Message;}
  finally{if(boardCts30==run)boardCts30=null;}
 }
 void FilterBoard30(){
  var time=DateTime.Now;
  bool pending=(boardRule30.Preset is "fault" or "backup" or "ready" or "oldmix")&&boardDiskHits30==null;
  var items=data.Items.Where(x=>!pending&&(boardDiskHits30==null||boardDiskHits30.Contains(x.FileName))&&
    Meets30(x,boardRule30,time)&&x.MatchesText30(boardSearch30.Trim()))
    .OrderByDescending(x=>x.Priority).ThenBy(x=>x.DueDate??DateTime.MaxValue)
    .ThenByDescending(x=>x.Pinned).ThenByDescending(x=>x.Modified).ThenBy(x=>x.Title).ToLookup(Lane30);
  int total=0;
  for(int i=0;i<5;i++){
   var list=boardLists30[i];var matching=items[i].ToArray();
   total+=matching.Length;laneCounts30[i].Text=matching.Length.ToString();
   list.ItemsSource=matching;
   emptyLanes30[i].Visibility=Vis(matching.Length==0&&!pending);
  }
  Count.Text=pending?"检查中…":$"{total} / {data.Items.Count} 个工程";
  boardHint30.Text=pending?"正在核对文件，离开本页即可取消…":(data.SmartFolders.Contains(boardRule30)?"智能收藏夹　":"")+boardPresetHint30;
 }
 static T BoardParent30<T>(DependencyObject node) where T:DependencyObject{
  while(node!=null){
   if(node is T target)return target;
   node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node);
  }
  return null;
 }
 // 一次拖放只允许操作当前视图通过鼠标选中的内部对象；外部拖进的 RPP 继续由书房的通用收录逻辑处理。
 void BoardGesture30(ListBox list,Border laneBorder,int lane){
  TrackFile pressed=null;Point origin=default;
  list.PreviewMouseLeftButtonDown+=(_,e)=>{
   var from=e.OriginalSource as DependencyObject;
   pressed=BoardParent30<Button>(from)==null?BoardParent30<ListBoxItem>(from)?.Content as TrackFile:null;
   origin=e.GetPosition(list);
   // 默认 ListBox 会把拖动解释成连续选中。只接管卡片正文，保留滚动条、菜单与 Tab 导航。
   if(pressed!=null){
    e.Handled=true;
    list.SelectedItem=pressed;list.Focus();
    Mouse.Capture(list,CaptureMode.SubTree);
   }
  };
  list.PreviewMouseMove+=(_,e)=>{
   if(e.LeftButton!=MouseButtonState.Pressed){
    if(pressed!=null&&Mouse.Captured==list)list.ReleaseMouseCapture();
    pressed=null;return;
   }
   var delta=e.GetPosition(list)-origin;
   if(pressed==null||Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
   moving30=pressed;pressed=null;if(Mouse.Captured==list)list.ReleaseMouseCapture();
   try{DragDrop.DoDragDrop(list,new DataObject(DragProject30,moving30.ProjectId),DragDropEffects.Move);}
   finally{moving30=null;}
  };
  list.PreviewMouseLeftButtonUp+=(_,e)=>{
   var item=pressed;pressed=null;
   if(item!=null&&Mouse.Captured==list)list.ReleaseMouseCapture();
   if(item!=null&&BoardParent30<ListBoxItem>(e.OriginalSource as DependencyObject)?.Content==item){e.Handled=true;OpenDossier(item);}
  };
  list.PreviewKeyDown+=(_,e)=>{
   if(e.Key==Key.Enter&&list.SelectedItem is TrackFile x&&BoardParent30<Button>(e.OriginalSource as DependencyObject)==null){e.Handled=true;OpenDossier(x);}
  };
  list.AddHandler(Button.ClickEvent,new RoutedEventHandler((_,e)=>{
   if(e.OriginalSource is not Button{Tag:"ProjectActions30",DataContext:TrackFile item} source)return;
   Menu(source,new[]{"作品档案","档案与试听","留声室"}.Concat(stages.Select(v=>"移到　"+v)),choice=>{
    if(choice=="作品档案")OpenDossier(item);
    else if(choice=="档案与试听")GoTo(item);
    else if(choice=="留声室")ListenFrom(item);
    else if(ChangeStage30(item,choice[3..]))FilterBoard30();
   });
  }));
  laneBorder.AllowDrop=true;
  laneBorder.DragOver+=(_,e)=>{
   if(moving30==null||!e.Data.GetDataPresent(DragProject30))return;
   laneBorder.SetResourceReference(Border.BackgroundProperty,"selected");e.Effects=DragDropEffects.Move;e.Handled=true;
  };
  laneBorder.DragLeave+=(_,_)=>laneBorder.SetResourceReference(Border.BackgroundProperty,"panel2");
  laneBorder.Drop+=(_,e)=>{
   laneBorder.SetResourceReference(Border.BackgroundProperty,"panel2");
   if(AcceptProject30(e.Data,lane))e.Handled=true;
  };
 }
 // 与 WPF 的 Drop 事件共用这条处理路径。先验证格式和 ID，再移动数据，
 // 同列放下保持原状态，未分类不会意外被改为草稿，归档也不会改成已完成。
 bool AcceptProject30(IDataObject transfer,int lane){
  if(moving30==null||lane<0||lane>=LaneTitles30.Length||!transfer.GetDataPresent(DragProject30,false)||
     transfer.GetData(DragProject30,false) as string!=moving30.ProjectId)return false;
  if(Lane30(moving30)!=lane&&ChangeStage30(moving30,LaneTitles30[lane]))FilterBoard30();
  return true;
 }
 bool ChangeStage30(TrackFile item,string status){
  if(!stages.Contains(status)||!data.Items.Contains(item)||item.Status==status)return false;
  item.Status=status;Save();Say("《"+item.Title+"》已移到「"+status+"」。");return true;
 }

 // 规则编辑只操作独立草稿，只有显式保存才替换原条件；删除也绝不会移出任何工程。
 void FolderEditor30(SmartFolder30 source){
  EndBoardWork30();BoardRoot.Children.Clear();
  var entry=source??new SmartFolder30{Preset=boardRule30.Preset,Keyword=boardSearch30};
  var page=new DockPanel();BoardRoot.Children.Add(page);
  var head=new DockPanel{Margin=new Thickness(0,10,0,18)};DockPanel.SetDock(head,Dock.Top);page.Children.Add(head);
  var name=PEditor(entry.Name,25);var keyword=PEditor(entry.Keyword);var group=PEditor(entry.Group,42);var tag=PEditor(entry.Tag,42);
  string basis=entry.Preset,status=entry.Status;
  int priority=entry.Priority,changed=entry.ModifiedDays;int? due=entry.DueDays;
  bool pinned=entry.OnlyPinned;
  var error=PText("",13,"coral");error.Margin=new Thickness(0,10,0,5);error.TextWrapping=TextWrapping.Wrap;
  void Commit(){
   string title=name.Text.Trim();
   if(title==""||Presets30.Any(x=>eq(x.Title,title))||data.SmartFolders.Any(x=>x!=source&&eq(x.Name,title))){
    error.Text=title==""?"请填写收藏夹名称。":"该名称已被使用，请换一个。";name.Focus();return;
   }
   if(!data.SmartFolders.Contains(entry))data.SmartFolders.Add(entry);
   entry.Name=title;entry.Keyword=keyword.Text.Trim();entry.Group=group.Text.Trim();entry.Tag=tag.Text.Trim().TrimStart('#');
   entry.Status=status;entry.Preset=basis;entry.Priority=priority;entry.ModifiedDays=changed;entry.DueDays=due;entry.OnlyPinned=pinned;
   Save();boardRule30=entry;boardSearch30="";BoardPage(null,null);
  }
  PRight(head,PButton("保存并查看",Commit,"primary"));
  PRight(head,PButton("取消",()=>BoardPage(null,null)));
  if(source!=null)PRight(head,PButton("删除收藏夹",()=>Dialog("删除智能收藏夹","只删除规则。工程和素材仍保留。",entry.Name,"删除",()=>{
   data.SmartFolders.Remove(source);Save();boardRule30=new(){Name="全部工程"};BoardPage(null,null);
  }),"link"));
  head.Children.Add(PText(source==null?"新建智能收藏夹":"编辑智能收藏夹",23,"ink",true));
  var form=new StackPanel();page.Children.Add(new ScrollViewer{Content=PCard(form,22),VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  form.Children.Add(PText("同时满足下列条件的工程会自动收录，文件位置保持不变。",14,"sub"));
  Button Select(string current,string[] labels,Action<int> change){
   var b=PButton(current+"  ▾",null);b.HorizontalContentAlignment=HorizontalAlignment.Left;
   b.Click+=(_,_)=>Menu(b,labels,v=>{change(Array.IndexOf(labels,v));b.Content=v+"  ▾";});return b;
  }
  var preset=Select(Presets30.FirstOrDefault(p=>p.Key==basis).Title??"全部工程",Presets30.Select(p=>p.Title).ToArray(),i=>basis=Presets30[i].Key);
  var stage=Select(status==""?"全部":status,new[]{"全部"}.Concat(stages).ToArray(),i=>status=i==0?"":stages[i-1]);
  var prio=Select(new[]{"不限","重要及以上","仅紧急"}[Math.Clamp(priority,0,2)],["不限","重要及以上","仅紧急"],i=>priority=i);
  int[] dates=[0,1,3,7,14,30,90,180,365];
  var days=Select(changed==0?"不限":changed+" 天内",dates.Select(i=>i==0?"不限":i+" 天内").ToArray(),i=>changed=dates[i]);
  var deadline=Select(due==null?"不限":due==0?"今天":due+" 天内",new[]{"不限"}.Concat(dates.Select(i=>i==0?"今天":i+" 天内")).ToArray(),i=>due=i==0?null:dates[i-1]);
  var stars=Select(pinned?"仅收藏":"不限",["不限","仅收藏"],i=>pinned=i>0);
  form.Children.Add(PColumns(PField("收藏夹名称",name),PField("基础条件",preset)));
  form.Children.Add(PField("关键词　作品名、委托人、曲风、任务、备注等",keyword));
  form.Children.Add(PColumns(PField("分组　精确匹配",group),PField("标签　单个标签",tag),PField("进度",stage)));
  form.Children.Add(PColumns(PField("最近修改",days),PField("即将到期　含今天",deadline),PField("优先级",prio),PField("收藏",stars)));
  form.Children.Add(error);name.Focus();name.SelectAll();
  Count.Text="";Say("规则只保存到书房。日期按打开或刷新看板时的当天计算。");
 }
}
