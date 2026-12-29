// 可调整的首页栏目。布局只负责组合已存在的 WPF 节点，订阅、书架翻页、键盘操作和模板不会重复创建。
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
namespace Angel;
public partial class Study{
 // 持久化稳定键，文案以后可以独立修改。遇到旧索引、未知键或重复项时补齐新栏目，从不清空个人库。
 static readonly string[] order40=["resume","recent","shelf","reminder","old","ideas","listen","stats"];
 static readonly string[] labels40=["继续创作","最近的作品","作品书架","书房提醒","翻开旧作","灵感簿","最近试听","创作统计"];
 static string LabelHome40(string key)=>labels40[Array.IndexOf(order40,key)];
 static List<string> NormalizeHomeOrder40(IEnumerable<string> saved)=>
  (saved??[]).Where(x=>order40.Contains(x)).Concat(order40).Distinct().ToList();
 List<string> ShownHome40(){
  var list=NormalizeHomeOrder40(data.HomeOrderKeys40).Where(k=>data.HomeHidden40?.Contains(k)!=true).ToList();
  return list.Count==0?["resume"]:list;
 }
 FrameworkElement Block40(string key)=>key switch{
  "resume"=>Scene,"recent"=>RecentBlock40,"shelf"=>BooksBlock40,"reminder"=>ReminderBlock40,
  "old"=>OldBlock40,"ideas"=>IdeaBlock40,"listen"=>ListenBlock40,_=>StatsBlock40
 };
 string composition40;
 void LayoutHome40(){
  var keys=ShownHome40();var composition=string.Join(",",keys);
  composition+=HomeDimensions60();if(composition==composition40)return;
  composition40=composition;
  foreach(var k in order40){
   var part=Block40(k);
   if(part.Parent is Panel container)container.Children.Remove(part);
   part.Margin=default;part.Height=part==Scene?Scene.Height:double.NaN;Grid.SetColumn(part,0);
  }
  Sections40.Children.Clear();
  // 主栏目独占一行。书架最多与紧随其后的两张小卡并排，其他连续的小卡每行最多三张。
  // 始终按从上到下、从左到右的顺序装入。窄窗由 Frame30 保持基础排版宽度。
  bool Small(int i)=>i<keys.Count&&keys[i] is not("resume" or "recent" or "shelf")&&!WideHome60(keys[i]);
  int cursor=0;
  while(cursor<keys.Count){
   FrameworkElement row;
   string key=keys[cursor];
   if(key=="shelf"&&!WideHome60(key)&&Small(cursor+1)){
    var pair=new Grid();
    pair.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(59,GridUnitType.Star)});
    pair.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(14)});
    pair.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(41,GridUnitType.Star)});
    RegisterHomeRail45(pair);
    pair.Children.Add(BooksBlock40);cursor++;
    var rail=new UniformGrid{Columns=1};Grid.SetColumn(rail,2);pair.Children.Add(rail);
    while(rail.Children.Count<2&&Small(cursor)){
     var card=Block40(keys[cursor++]);card.Margin=new Thickness(0,rail.Children.Count==0?0:6,0,rail.Children.Count==0?6:0);
     rail.Children.Add(card);
    }
    if(rail.Children.Count==1)((FrameworkElement)rail.Children[0]).Margin=default;
    row=pair;
   }else if(Small(cursor)){
    var strip=new UniformGrid{Rows=1,MinHeight=90};
    while(strip.Children.Count<3&&Small(cursor)){
     var card=Block40(keys[cursor++]);card.Margin=new Thickness(6,0,6,0);strip.Children.Add(card);
    }
    row=strip;
   }else row=Block40(keys[cursor++]);
   double bleed=row is UniformGrid?-6:0;
   row.Margin=new Thickness(bleed,Sections40.Children.Count==0?0:13,bleed,0);
   Sections40.Children.Add(row);
  }
  ApplyDimensions60();
  // 隐藏首页插画时也停掉落花和灯光。恢复栏目时以当前动效偏好重新启动。
  Animate();
 }

 static Button HomeButton40(string text,Action invoke,string style="link"){
  var b=new Button{Content=text,Padding=new Thickness(9,5,9,5),FontSize=13};
  b.SetResourceReference(StyleProperty,style);
  b.Click+=(_,e)=>{e.Handled=true;invoke();};return b;
 }
 static void MiniCard40(Border block,string header,string label,string tip,Action action){
  var panel=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
  var head=new TextBlock{Text=header+"  ›",FontSize=16,FontWeight=FontWeights.DemiBold};
  panel.Children.Add(head);
  var line=new TextBlock{Text=label,Margin=new Thickness(0,6,0,0),FontSize=13,TextTrimming=TextTrimming.CharacterEllipsis};
  line.SetResourceReference(TextBlock.ForegroundProperty,"sub");panel.Children.Add(line);
  var button=HomeButton40(header,action);
  button.Padding=new Thickness(0);button.Content=panel;button.ToolTip=tip;
  button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  System.Windows.Automation.AutomationProperties.SetName(button,header+"，"+label);block.Child=button;
 }
 void FillSections40(){
  // 这里只看最后一次保存的状态。首页从不偷偷启动播放器、扫描插件或读取声音文件。
  var page=data.Ideas.OrderByDescending(n=>n.Changed).FirstOrDefault();
  MiniCard40(IdeaBlock40,"灵感簿",page==null?"记下第一个念头":page.Label,
   page==null?"打开灵感簿":page.Label+"\n"+page.Date,()=>{
    IdeasPage(null,null);IdeaQuery.Clear();if(page!=null&&data.Ideas.Contains(page))ListIdeas(page);
   });
  string recent=RecentListen40();
  MiniCard40(ListenBlock40,"最近试听",string.IsNullOrWhiteSpace(recent)?"去留声室挑一首":recent,
   string.IsNullOrWhiteSpace(recent)?"打开留声室":recent,()=>{
    if(string.IsNullOrWhiteSpace(recent))ListenPage(null,null);else ResumeListen40();
   });
  int done=data.Items.Count(x=>x.Finished30);
  int tasks=data.Items.Where(x=>!x.Finished30).Sum(x=>x.ProjectTasks?.Count(t=>t!=null&&!t.Done)??0);
  string stats=$"{done} 部完成　·　{tasks} 项待办";
  MiniCard40(StatsBlock40,"创作统计",stats,"查看创作日历\n"+stats,OpenCalendar40);
  int due=data.Items.Count(x=>x.Urgent30);
  if(due>0)Reminder.Text=$"{due} 个工程即将到期或逾期";
  Reminder.ToolTip=due>0?"查看创作日历中的交付日期":Reminder.Text;
 }

 // 自定义面板的排序和隐藏先编辑副本，只有“应用”修改布局。单项推荐设置是独立动作，立即保存。
 List<string> editOrder40;
 HashSet<string> editHidden40;
 void Customize40(object sender,RoutedEventArgs e){
  if(CustomHome40.IsVisible){CloseHomeSettings40();return;}
  HomeSettings40();
 }
 void HomeSettings40(){
  if(activePage!=Landing)HomePage(null,null);
  BeginLayout60();
  editOrder40=NormalizeHomeOrder40(data.HomeOrderKeys40);
  editHidden40=order40.Where(x=>data.HomeHidden40?.Contains(x)==true).ToHashSet();
  if(editHidden40.Count==order40.Length)editHidden40.Remove("resume");
  CustomHome40.Visibility=Visibility.Visible;DrawHomeSettings40();Landing.ScrollToHome();
 }
 void CloseHomeSettings40(){CustomHome40.Visibility=Visibility.Collapsed;CustomHome40.Child=null;}
 void ApplySections40(){
  if(editOrder40==null||editOrder40.All(editHidden40.Contains))return;
  data.HomeOrderKeys40=editOrder40.ToList();data.HomeHidden40=editOrder40.Where(editHidden40.Contains).ToList();
  SaveLayout60();CloseHomeSettings40();LayoutHome40();Save();Landing.ScrollToHome();
 }
 void ChangeHomeOrder40(int i,int step){
  int j=i+step;if(i<0||j<0||i>=editOrder40.Count||j>=editOrder40.Count)return;
  (editOrder40[i],editOrder40[j])=(editOrder40[j],editOrder40[i]);DrawHomeSettings40();
 }
 void DrawHomeSettings40(){
  var panel=new StackPanel();
  var heading=new DockPanel();
  void Right(Button b){DockPanel.SetDock(b,Dock.Right);b.Margin=new Thickness(6,0,0,0);heading.Children.Add(b);}
  Right(HomeButton40("应用",ApplySections40,"primary"));
  Right(HomeButton40("取消",CloseHomeSettings40));
  Right(HomeButton40("默认布局",()=>{editOrder40=order40.ToList();editHidden40.Clear();editWide60.Clear();DrawHomeSettings40();}));
  heading.Children.Add(new TextBlock{Text="首页栏目",FontSize=18,FontWeight=FontWeights.DemiBold});
  panel.Children.Add(heading);
  var hint=new TextBlock{Text="拖动栏目或用箭头排序。加宽小卡可独占一行，放大插画和近期作品可看清细节。",Margin=new Thickness(0,6,0,10),FontSize=13};
  hint.SetResourceReference(TextBlock.ForegroundProperty,"sub");panel.Children.Add(hint);
  LayoutTools60(panel);
  var rows=new UniformGrid{Columns=2,Margin=new Thickness(-5,0,-5,0)};
  for(int index=0;index<editOrder40.Count;index++){
   int i=index;string key=editOrder40[i];bool off=editHidden40.Contains(key);
   var line=new DockPanel{Margin=new Thickness(4,3,4,3)};
   void AddControl(string text,Action action,bool enabled,string accessible){
    var b=HomeButton40(text,action);b.IsEnabled=enabled;
    b.SetResourceReference(ForegroundProperty,off?"sub":"coral");
    System.Windows.Automation.AutomationProperties.SetName(b,accessible+" "+LabelHome40(key));
    DockPanel.SetDock(b,Dock.Right);line.Children.Add(b);
   }
   AddControl("↓",()=>ChangeHomeOrder40(i,1),i+1<editOrder40.Count,"下移");
   AddControl("↑",()=>ChangeHomeOrder40(i,-1),i>0,"上移");
   AddControl(off?"已隐藏":"显示中",()=>{
    if(!editHidden40.Remove(key))editHidden40.Add(key);DrawHomeSettings40();
   },off||editHidden40.Count<order40.Length-1,off?"显示":"隐藏");
   AddControl(editWide60.Contains(key)?"还原":key is "resume" or "recent"?"放大":"加宽",()=>{if(!editWide60.Remove(key))editWide60.Add(key);DrawHomeSettings40();},!off,"改变大小");
   line.Children.Add(new TextBlock{Text=$"{i+1:00}    "+LabelHome40(key),Margin=new Thickness(9,0,0,0),Opacity=off?.58:1});
   var tile=new Border{CornerRadius=new CornerRadius(8),Child=line,Margin=new Thickness(5,3,5,3)};
   DragTile60(tile,key);tile.SetResourceReference(Border.BackgroundProperty,"panel2");rows.Children.Add(tile);
  }
  panel.Children.Add(rows);
  var exceptions=data.Items.Where(x=>IsHomePin40(x)||Excluded40(x)).ToList();
  var actions=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,9,0,0)};
  Button modes=null;
  modes=HomeButton40("角色互动  ▾",()=>AngelMode40(modes));actions.Children.Add(modes);
  actions.Children.Add(HomeButton40("场景与外观",Appearance45));
  actions.Children.Add(HomeButton40("创作纪念册",MemoryBook70));
  actions.Children.Add(HomeButton40("首次引导",Guide45));
  if(exceptions.Count>0){
   // HomeButton40 会标记路由事件为已处理。菜单必须是首次点击回调，不能再附加第二个普通 Click 处理器。
   Button button=null;
   button=HomeButton40("管理推荐偏好  ·  "+exceptions.Count+"  ▾",()=>{
    var table=exceptions.Select((x,i)=>(item:x,key:$"{i+1}  "+(IsHomePin40(x)?"取消固定":x.NeverHome40?"恢复推荐":"取消暂停")+"  ·  "+x.CardTitle30))
     .ToDictionary(p=>p.key,p=>p.item);
    Menu(button,table.Keys,key=>ChooseRecommendation40(table[key],ResetAction40));
   });
   actions.Children.Add(button);
  }
  panel.Children.Add(actions);CustomHome40.Child=panel;
 }
}
