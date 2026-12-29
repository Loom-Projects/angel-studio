// 预览和检查报告只消费 Inspect301 的内存结果。翻页、筛选和切换主题都不重新读取磁盘。
// 两个视图均由向导提供可用高度；工具栏固定，文件列表与路径详情分别拥有滚动区域。
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace Angel;
public partial class Study {
 ResourceDictionary reviewTemplates301;
 ListBox ReviewList301(string template,string caption){
  // 明确资源所属程序集，确保独立运行和从集成测试宿主加载正式 DLL 时都读取同一份模板。
  reviewTemplates301??=new ResourceDictionary{Source=new Uri("/彼岸书房;component/MigrationReview301.xaml",UriKind.Relative)};
  var view=new ListBox{ItemTemplate=(DataTemplate)reviewTemplates301[template],Background=Brushes.Transparent,
   BorderThickness=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(0)};
  System.Windows.Automation.AutomationProperties.SetName(view,caption);
  // 按像素滚动但仍使用虚拟化面板。千项以上的库只为当前窗口附近的工程创建 WPF 元素。
  ScrollViewer.SetCanContentScroll(view,true);
  ScrollViewer.SetHorizontalScrollBarVisibility(view,ScrollBarVisibility.Disabled);
  ScrollViewer.SetVerticalScrollBarVisibility(view,ScrollBarVisibility.Auto);
  VirtualizingPanel.SetScrollUnit(view,ScrollUnit.Pixel);
  VirtualizingPanel.SetIsVirtualizing(view,true);
  VirtualizingPanel.SetVirtualizationMode(view,VirtualizationMode.Recycling);
  return view;
 }
 static Grid ReviewGrid301(FrameworkElement header,FrameworkElement content){
  var root=new Grid();
  root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  root.RowDefinitions.Add(new RowDefinition());
  header.Margin=new Thickness(0,0,0,9);
  Grid.SetRow(content,1);
  root.Children.Add(header);root.Children.Add(content);
  return root;
 }
 static FrameworkElement ReviewBody301(ListBox list,string emptyText){
  var layout=new Grid();
  layout.Children.Add(list);
  var empty=PText(emptyText,13,"sub");
  empty.TextWrapping=TextWrapping.Wrap;
  empty.Margin=new Thickness(18);
  empty.HorizontalAlignment=HorizontalAlignment.Center;
  empty.VerticalAlignment=VerticalAlignment.Center;
  empty.IsHitTestVisible=false;
  // 绑定 HasItems 的变化，切换筛选条件时无须销毁列表及滚动状态。
  var style=new Style(typeof(TextBlock));
  var hide=new DataTrigger{Binding=new Binding("HasItems"){Source=list},Value=true};
  hide.Setters.Add(new Setter(VisibilityProperty,Visibility.Collapsed));
  style.Triggers.Add(hide);empty.Style=style;
  layout.Children.Add(empty);
  return PCard(layout,5,"lcd");
 }
 FrameworkElement Classification301(Review301 info){
  var heading=new DockPanel{LastChildFill=true};
  var select=PButton("全选建议",()=>SelectGroups301(info,true));
  var clear=PButton("全部取消",()=>SelectGroups301(info,false));
  var only=new CheckBox{Content="只看可选",FontSize=13,Margin=new Thickness(12,0,8,0),
   Padding=new Thickness(7,0,0,0),VerticalAlignment=VerticalAlignment.Center};
  only.SetResourceReference(StyleProperty,"pickStyle");
  select.SetBinding(IsEnabledProperty,new Binding("CanSelect"){Source=info});
  clear.SetBinding(IsEnabledProperty,new Binding("CanClear"){Source=info});
  PRight(heading,clear);PRight(heading,select);PRight(heading,only);
  var brief=PText("",14,"ink",true);
  brief.VerticalAlignment=VerticalAlignment.Center;brief.TextWrapping=TextWrapping.Wrap;
  brief.SetBinding(TextBlock.TextProperty,new Binding("Summary"){Source=info});
  heading.Children.Add(brief);
  var list=ReviewList301("GroupRow301","分组建议");
  // 排在最前的是可以采用的建议。保留原有组名的工程也展示，便于核对是否遗漏。
  var ordered=info.Rows.OrderByDescending(x=>x.CanPick).ThenBy(x=>x.Group!="").ToArray();
  var eligible=ordered.Where(x=>x.CanPick).ToArray();
  void Show(){
   list.ItemsSource=only.IsChecked==true?eligible:ordered;
   if(list.Items.Count!=0)list.ScrollIntoView(list.Items[0]);
  }
  only.Click+=(_,_)=>Show();Show();
  // 允许点整行。直接点复选框时保留控件自身的切换逻辑，防止冒泡事件使状态来回切换。
  list.PreviewMouseLeftButtonDown+=(_,e)=>{
   if(e.OriginalSource is not DependencyObject source)return;
   var row=ItemsControl.ContainerFromElement(list,source) as ListBoxItem;
   if(row?.Content is not ReviewLine301 {CanPick:true} line)return;
   for(var v=source;v is Visual&&v!=row;v=VisualTreeHelper.GetParent(v))
    if(v is CheckBox)return;
   list.SelectedItem=line;row.Focus();line.Picked=!line.Picked;e.Handled=true;
  };
  list.PreviewKeyDown+=(_,e)=>{
   if(e.Key==Key.Space&&Keyboard.FocusedElement is not CheckBox&&list.SelectedItem is ReviewLine301 {CanPick:true} line){
    e.Handled=true;line.Picked=!line.Picked;
   }
  };
  return ReviewGrid301(heading,ReviewBody301(list,info.Count==0?"本次没有工程需要分组。":"没有可选建议。已有分组会原样保留。"));
 }

 FrameworkElement Health301(Review301 info){
  var heading=new WrapPanel{Orientation=Orientation.Horizontal};
  var tabs=new List<Button>();
  var list=ReviewList301("HealthRow301","工程检查结果");
  var details=new TextBox{IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,FontSize=13,
   VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
   VerticalContentAlignment=VerticalAlignment.Top,Padding=new Thickness(13,11,11,11),BorderThickness=new Thickness(0)};
  details.SetResourceReference(BackgroundProperty,"panel");
  System.Windows.Automation.AutomationProperties.SetName(details,"所选工程的媒体路径和检查详情");
  list.SelectionChanged+=(_,_)=>{
   details.Text=(list.SelectedItem as ReviewLine301)?.Detail??"";
   details.Select(0,0);details.ScrollToHome();
  };
  var all=info.Rows.OrderByDescending(x=>x.Affected).ThenByDescending(x=>x.External).ToArray();
  // 目录外的媒体可以完全在线，因此独立于“需核对”筛选；缺失的外部素材会同时出现在两组。
  void Filter(int index){
   for(int i=0;i<tabs.Count;i++)
    tabs[i].SetResourceReference(BackgroundProperty,i==index?"selected":"panel");
   list.ItemsSource=index switch{
    0=>all.Where(x=>x.Affected).ToArray(),
    1=>all.Where(x=>x.External).ToArray(),
    _=>all
   };
   if(list.Items.Count>0){list.SelectedIndex=0;list.ScrollIntoView(list.Items[0]);}
   else details.Text="没有检测到相关问题。可在「工程整理」重新检查媒体引用。";
  }
  foreach(var title in new[]{$"需核对  {info.Affected}",$"外部素材  {info.ExternalProjects}",$"全部  {info.Count}"}){
   int index=tabs.Count;
   var button=PButton(title,()=>Filter(index));button.Margin=new Thickness(0,0,7,0);
   tabs.Add(button);heading.Children.Add(button);
  }
  var stats=PText($"可读 {info.Online}    缺素材 {info.MissingProjects}    离线 {info.Offline}    读取异常 {info.Errors}",12,"sub");
  stats.Margin=new Thickness(9,6,0,5);stats.VerticalAlignment=VerticalAlignment.Center;
  stats.ToolTip="“缺素材”是可读工程中缺少本地文件的工程数。外部素材可能仍在线。";
  heading.Children.Add(stats);
  Filter(info.Affected>0?0:info.ExternalProjects>0?1:2);
  var left=ReviewBody301(list,info.Count==0?"本次没有工程。":"没有符合条件的工程。");
  var body=PColumns(left,details);
  body.ColumnDefinitions[0].Width=new GridLength(42,GridUnitType.Star);
  body.ColumnDefinitions[1].Width=new GridLength(58,GridUnitType.Star);
  return ReviewGrid301(heading,body);
 }
}
