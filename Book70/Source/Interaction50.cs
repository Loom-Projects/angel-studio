// 5.0 交互层。仅在窗口内注册快捷键、拖放预告和列表菜单，绝不安装系统钩子。
// 未明确指定目标时只打开预览。批量动作在用户确认后改书房资料，不触碰磁盘文件。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Angel;
public partial class Study {
 void SetupInteraction50(){
  Shelf.SelectionMode=SelectionMode.Extended;
  offerButton50=new Button{Content="撤销",Visibility=Visibility.Collapsed,Margin=new Thickness(9,-7,8,-7),Padding=new Thickness(9,2,9,2)};
  offerButton50.Click+=(_,_)=>StepHistory50(false);
  offerTimer50.Tick+=(_,_)=>{offerTimer50.Stop();offerButton50.Visibility=Visibility.Collapsed;};
  if(Notice.Parent is DockPanel footer){DockPanel.SetDock(offerButton50,Dock.Right);footer.Children.Insert(0,offerButton50);}
  Closed+=(_,_)=>offerTimer50.Stop();
  PreviewKeyDown+=(_,e)=>{
   if(e.Handled||e.IsRepeat||Sheet.IsVisible||Curtain40.IsVisible||Keyboard.Modifiers!=ModifierKeys.Control)return;
   if(Keyboard.FocusedElement is TextBoxBase or PasswordBox or ComboBox)return;
   if(wallDesk60?.Shortcut70(e.Key)==true){e.Handled=true;return;}
   if(e.Key is Key.Z or Key.Y){e.Handled=true;StepHistory50(e.Key==Key.Y);}
  };
  // 使用冒泡事件，采用自有右键行为的控件优先。通用列表仅复制展示文本，不回传私有模型字段。
  MouseRightButtonUp+=(_,e)=>{
   if(e.Handled||Sheet.IsVisible||Curtain40.IsVisible||e.OriginalSource is not DependencyObject node)return;
   var cell=Ancestor50<ListBoxItem>(node);if(cell==null||cell.ContextMenu!=null||Ancestor50<TextBoxBase>(node)!=null)return;
   if(ItemsControl.ItemsControlFromItemContainer(cell) is not ListBox list||list==Shelf||list.ContextMenu!=null)return;
   if(!cell.IsSelected)list.SelectedItem=cell.Content;
   var menu=new ContextMenu{PlacementTarget=cell,Placement=PlacementMode.MousePoint};
   void Option(string label,Action go){
    var item=new MenuItem{Header=label};item.Click+=(_,_)=>{try{go();}catch(Exception error){Say(error.Message);}};menu.Items.Add(item);
   }
   if(cell.Content is Idea ideaRow){Option("查看灵感",()=>JumpIdea30(ideaRow));Option("放到灵感墙",()=>PinIdea60(ideaRow));}
   if(cell.Content is TrackFile song){Option("作品总览",()=>Overview70(song));Option("作品时间线",()=>ShowTimeline50(song));Option("查看档案",()=>GoTo(song));}
   string labelText=string.Join("  ",VisibleTexts50(cell).Where(s=>!string.IsNullOrWhiteSpace(s)).Distinct().Take(16));
   if(labelText!="")Option("复制本行文字",()=>Clipboard.SetText(labelText));
   if(list.SelectionMode!=SelectionMode.Single)Option("选择全部",list.SelectAll);
   Option("取消选择",list.UnselectAll);
   e.Handled=true;menu.IsOpen=true;
  };
  // 覆盖提示不拦截鼠标，不截走各模块自己的拖放目标。
  var hint=SText30("","section");hint.Margin=new Thickness(20,10,20,10);
  var badge=PCard(hint,2);badge.HorizontalAlignment=HorizontalAlignment.Center;badge.VerticalAlignment=VerticalAlignment.Top;
  badge.Margin=new Thickness(0,44,0,0);badge.IsHitTestVisible=false;badge.Visibility=Visibility.Collapsed;
  if(Sheet.Parent is Grid container){Grid.SetColumnSpan(badge,2);Panel.SetZIndex(badge,450);container.Children.Add(badge);}
  PreviewDragOver+=(_,e)=>{
   if(Sheet.IsVisible||Curtain40.IsVisible||!e.Data.GetDataPresent(DataFormats.FileDrop))return;
   hint.Text=section45=="灵感墙"?"在这里放置卡片":section45=="工程用途"?"核对附件和工程归属":activePage==Ideas||section45=="灵感阁"?"松开以添加灵感资料":activePage==ListenRoot?"松开以加入试听":activePage==Vault?"松开以检查备份包":"松开以识别工程或试听文件";
   badge.Visibility=Visibility.Visible;
  };
  PreviewDragLeave+=(_,_)=>badge.Visibility=Visibility.Collapsed;
  PreviewDrop+=(_,e)=>{
   badge.Visibility=Visibility.Collapsed;
   if(activePage==SettingsRoot&&section45=="灵感阁"&&!Sheet.IsVisible&&!Curtain40.IsVisible&&e.Data.GetData(DataFormats.FileDrop) is string[] paths){
    e.Handled=true;_=DiscoverIdeas50(paths);
   }
  };
 }
 static T Ancestor50<T>(DependencyObject node) where T:DependencyObject{
  while(node!=null){if(node is T found)return found;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node);}
  return null;
 }
 static IEnumerable<string> VisibleTexts50(DependencyObject parent){
  if(parent is TextBlock t&&t.IsVisible){yield return t.Text;yield break;}
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
   foreach(var s in VisibleTexts50(VisualTreeHelper.GetChild(parent,i)))yield return s;
 }
 static readonly string[] settingsWords50=["关注 扫描 目录 盘符 缓存 索引 后台 重新命名 暂停","迁移 数据 导入 导出 旧版 换盘 回退 历史 恢复 搬家","自动备份 镜像 路径 校验 清理","启动 REAPER 携带版 工作台 版本 快捷方式 更新 会话","安全 维护 隐私 诊断 检查 更新 备份 过期"];
 static IEnumerable<int> SettingsHits50(string word)=>Enumerable.Range(0,settingsTabs30.Length)
  .Where(i=>word.Split(' ',StringSplitOptions.RemoveEmptyEntries).All(k=>(settingsTabs30[i]+" "+settingsWords50[i]).Contains(k,StringComparison.OrdinalIgnoreCase)));
 void SettingsHeader50(StackPanel head){
  var row=new DockPanel();head.Children.Add(row);
  var input=Input40("","搜索设置，例如 备份、启动、旧版",48);input.Width=172;
  var style=SButton30("自定义空间",Customize50);style.Margin=new Thickness(0,0,9,8);
  foreach(var view in new FrameworkElement[]{style,input}){DockPanel.SetDock(view,Dock.Right);row.Children.Add(view);}
  row.Children.Add(new TextBlock{Text="书房设置",FontSize=24,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,2,0,11)});
  var results=new WrapPanel();head.Children.Add(results);
  void Open(int i){section30=i;DrawSettings30();}
  input.TextChanged+=(_,_)=>{
   results.Children.Clear();if(input.Text.Trim()=="")return;
   foreach(int id in SettingsHits50(input.Text))results.Children.Add(SButton30("↗ "+settingsTabs30[id],()=>Open(id),true));
   if(results.Children.Count==0)results.Children.Add(SText30("未找到设置，试试「更新」或「备份」。"));
  };
  input.KeyDown+=(_,e)=>{if(e.Key==Key.Enter&&SettingsHits50(input.Text).FirstOrDefault(-1) is int i&&i>=0){e.Handled=true;Open(i);}};
 }
 readonly HashSet<string> batch50=new();
 void BatchFromShelf50(){
  batch50.Clear();foreach(var t in Shelf.SelectedItems.OfType<TrackFile>())batch50.Add(t.ProjectId);
  BatchPage50();
 }
 // 未填写的值保持原样；追加标签按完整词去重，避免“钢琴”被“电钢琴”吞掉。
 static int ApplyBatch50(ShelfData book,ISet<string> ids,string group,string tags,bool pin){
  var all=book.Items.Where(t=>ids.Contains(t.ProjectId)).ToArray();
  if(all.Length!=ids.Count)throw new IOException("工程集合有变化，请重新选择。");
  foreach(var t in all){
   if(group.Trim()!="")t.Group=group.Trim();
   if(tags.Trim()!="")t.Tags=string.Join(" ",(t.Tags+" "+tags).Split([' ', ',', '，','、',';','；'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Distinct(Paths30));
   if(pin)t.Pinned=true;
  }
  return all.Length;
 }
 void BatchPage50(){
  Panel45("批量整理","在工程库用 Ctrl 或 Shift 多选后右键，也能带着选区进入。");
  var owner=data;var ids=data.Items.Select(x=>x.ProjectId).ToHashSet();
  batch50.IntersectWith(ids);
  var layout=Head40(SettingsRoot,"批量整理",SButton30("操作历史",()=>HistoryPage45(false)),SButton30("返回工程库",()=>LibraryPage(null,null)));
  var tools=new StackPanel();DockPanel.SetDock(tools,Dock.Top);layout.Children.Add(tools);
  var view=new StackPanel();layout.Children.Add(Scroll40(view));
  var group=Input40("","替换分组，留空保留");var tags=Input40("","追加标签，空格分隔");var query=Input40("","筛选工程");query.Width=190;
  var pin=new CheckBox{Content="加入收藏",Margin=new Thickness(4,9,10,0)};pin.SetResourceReference(StyleProperty,"pickStyle");
  var number=SText30("");
  var grid=Split40();Side40(grid,PField("分组  ·  留空保留",group),0);Side40(grid,PField("追加标签",tags),1);
  tools.Children.Add(grid);
  TrackFile[] Matches()=>data.Items.Where(t=>query.Text.Trim()==""||t.MatchesText30(query.Text.Trim())).ToArray();
  void CountNow()=>number.Text="已选 "+batch50.Count+" / "+data.Items.Count+" 个工程";
  void Apply(){
   if(owner!=data||batch50.Count==0||group.Text.Trim()==""&&tags.Text.Trim()==""&&pin.IsChecked!=true){Say("请选择工程并填写要应用的改动。");return;}
   if(!Write())return;
   var picked=batch50.ToHashSet();string g=group.Text,t=tags.Text;bool fav=pin.IsChecked==true;
   Dialog("批量整理",$"将更新 {picked.Count} 个工程的书房资料。空白字段保持原样。",string.Join("\n",data.Items.Where(t=>picked.Contains(t.ProjectId)).Take(40).Select(t=>t.CardTitle30)),
    "应用",()=>{if(data!=owner)return;ApplyBatch50(data,picked,g,t,fav);Save();if(Write()){batch50.Clear();BatchPage50();Say("资料已更新，可整体撤销。");}});
  }
  void Show(){
   view.Children.Clear();var entries=Matches();int offset=0;
   void More(){
    foreach(var x in entries.Skip(offset).Take(60)){
     var pick=new CheckBox{Content=x.CardTitle30+"     ·     "+(x.Group==""?"未分组":x.Group)+"     "+x.Tags,IsChecked=batch50.Contains(x.ProjectId),ToolTip=x.FileName,Margin=new Thickness(4,7,0,6)};
     pick.SetResourceReference(StyleProperty,"pickStyle");pick.Click+=(_,_)=>{if(pick.IsChecked==true)batch50.Add(x.ProjectId);else batch50.Remove(x.ProjectId);CountNow();};view.Children.Add(pick);
    }
    offset+=60;if(offset<entries.Length){Button more=null;more=SButton30("下一批",()=>{view.Children.Remove(more);More();});view.Children.Add(more);}
   }
   More();CountNow();
  }
  tools.Children.Add(SBar30(query,SButton30("选中筛选结果",()=>{batch50.UnionWith(Matches().Select(t=>t.ProjectId));Show();}),SButton30("清空",()=>{batch50.Clear();Show();}),pin,SButton30("应用整理",Apply,true)));
  tools.Children.Add(number);query.TextChanged+=(_,_)=>Show();Show();
 }
}
