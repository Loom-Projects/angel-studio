// 彼岸书房 4.0 外壳。四个独立页面共用左栏、状态行和当前书房；只打开内部页面，不隐式启动外部应用。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace Angel;
public partial class Study {
 static void Normalize40(ShelfData d){
  d.Rules40??=[];d.Journal40??=[];d.Disks40??=[];
  d.Rules40.RemoveAll(x=>x==null||string.IsNullOrWhiteSpace(x.Folder)||!LocalPath(x.Folder));
  d.Journal40.RemoveAll(x=>x==null||x.When==default||string.IsNullOrWhiteSpace(x.Kind));
  d.Disks40.RemoveAll(x=>x==null||string.IsNullOrWhiteSpace(x.Root));
  foreach(var x in d.Items){
   x.Domain40??="";x.Kind40??="";x.Client40??="";x.Style40??="";
   x.Outputs40??=[];x.Outputs40.RemoveAll(o=>o==null);
   foreach(var o in x.Outputs40){o.Source??="";o.Label??="";o.Expected??="";o.Format??="";}
  }
  NormalizeListen40(d);
 }
 void Init40(){
  New.Content="＋ 新建";AddLocal.Content="＋ 收录";
  SeedJournal40();
  // 右键定位鼠标下的作品。右键空白处不改变当前选择，也不误开上一项的菜单。
  Shelf.PreviewMouseRightButtonUp+=(_,e)=>{
   if(ItemsControl.ContainerFromElement(Shelf,e.OriginalSource as DependencyObject) is not ListBoxItem cell||cell.Content is not TrackFile x)return;
   if(!Shelf.SelectedItems.Contains(x))Shelf.SelectedItem=x;e.Handled=true;
   if(Shelf.SelectedItems.Count>1){BatchFromShelf50();return;}MoreMenu40(x,Pin);
  };
  Loaded+=(_,_)=>StartMaintenance40();
 }
 void ShowStacks40(object s,RoutedEventArgs e)=>OpenStacks40();
 void ShowCalendar40(object s,RoutedEventArgs e)=>OpenCalendar40();
 void ShowDelivery40(object s,RoutedEventArgs e)=>DeliveryPage40(selected);
 void ShowClasses40(object s,RoutedEventArgs e)=>Classes40();
 void More40(object s,RoutedEventArgs e){if(selected!=null)MoreMenu40(selected,(Button)s);}
 void MoreMenu40(TrackFile x,Button anchor){
  Menu(anchor,["上次写到哪里…","工程用途…","创作关系…","放到灵感墙","批量整理…","首页推荐…","作品管理…","分类与归属…","制作封面…","检查交付…","试听与批注…","工作台共享…","试听作品","作品资料"],option=>{
   switch(option){
    case "工程用途…":purposeFilter60="全部用途";purposeSearch60="";purposeId60=x.ProjectId;Context60();break;
    case "创作关系…":Story60(x);break;
    case "放到灵感墙":PinWork60(x);break;
    case "上次写到哪里…":ShowTimeline50(x);break;
    case "批量整理…":BatchFromShelf50();break;
    case "首页推荐…":Recommendation40(x,anchor);break;
    case "分类与归属…":EditClass40(x);break;
    case "制作封面…":EditCover40(x);break;
    case "检查交付…":DeliveryPage40(x);break;
    case "作品管理…":OpenWorks45(x);break;
    case "试听与批注…":OpenReview45(x);break;
    case "工作台共享…":SharePage45(x);break;
    case "试听作品":Hear40(x);break;
    default:OpenDossier(x);break;
   }
  });
 }
 void PrivacyClick40(object s,RoutedEventArgs e)=>TogglePrivacy40();
 // 遮屏仅用于演示与临时离席，不能替代系统锁屏。屏蔽底层 Tab、热键、拖放和独立弹出菜单。
 void TogglePrivacy40(){
  bool hide=!Curtain40.IsVisible;
  DismissMenu();Curtain40.Visibility=Vis(hide);BookMain.IsHitTestVisible=LeftNav.IsHitTestVisible=!hide;
  Sheet.IsHitTestVisible=!hide;
  if(hide){Keyboard.ClearFocus();Reveal40.Focus();}else Focus();
 }
 // 每页只允许中间内容滚动，标题与跨页动作保持可见。多数页面还会在极窄窗口换行。
 DockPanel Head40(Grid host,string title,params UIElement[] buttons){
  host.Children.Clear();
  var outer=new DockPanel();host.Children.Add(outer);
  var head=new DockPanel{Margin=new Thickness(0,0,0,14)};
  DockPanel.SetDock(head,Dock.Top);outer.Children.Add(head);
  var caption=PText(title,23,"ink",true);caption.VerticalAlignment=VerticalAlignment.Center;
  caption.Margin=new Thickness(0,0,13,0);DockPanel.SetDock(caption,Dock.Left);head.Children.Add(caption);
  var tools=SBar30(buttons);tools.HorizontalAlignment=HorizontalAlignment.Right;head.Children.Add(tools);
  return outer;
 }
 static Grid Split40(double left=1,double right=1){
  var layout=new Grid();
  foreach(var v in new[]{left,right})layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(v,GridUnitType.Star)});
  return layout;
 }
 static void Side40(Grid panel,FrameworkElement item,int column){
  item.Margin=column==0?new Thickness(0,0,8,0):new Thickness(8,0,0,0);
  Grid.SetColumn(item,column);panel.Children.Add(item);
 }
 static ScrollViewer Scroll40(FrameworkElement content)=>new(){Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
 static TextBox Input40(string value,string tooltip,int max=120)=>new(){Text=value??"",ToolTip=tooltip,MaxLength=max,Padding=new Thickness(9,7,9,7),Margin=new Thickness(0,0,8,9)};
 FrameworkElement Labeled40(string label,FrameworkElement input){
  var box=new StackPanel();box.Children.Add(SText30(label));box.Children.Add(input);return box;
 }
}
