// 空间编辑器。整页使用草稿；改变顺序、显示项、恢复默认都不会立即写入书房。
// 每次绘制保留滚动位置，保存只使用当前书房引用，避免迁移、切换分库后误提交旧草稿。
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
namespace Angel;
public partial class Study{
 sealed class SpaceDraft50{
  public List<string> Order=[];
  public HashSet<string> Hidden=[],Off=[];
  public string Selected="home";
  public void Shift(int from,int delta){
   int to=from+delta;
   if(from<0||to<0||from>=Order.Count||to>=Order.Count)return;
   (Order[from],Order[to])=(Order[to],Order[from]);
  }
 }
 SpaceDraft50 DraftSpaces50()=>new(){
  Order=Ordered50(data.SpaceOrder50).Select(s=>s.Key).ToList(),
  Hidden=new(data.HideSpaces50??[]),Off=new(data.HideTools50??[])};
 void ApplySpaces50(SpaceDraft50 draft){
  data.SpaceOrder50=Ordered50(draft.Order).Select(x=>x.Key).ToList();
  data.HideSpaces50=data.SpaceOrder50.Where(x=>x!="home"&&draft.Hidden.Contains(x)).ToList();
  data.HideTools50=spaces50.SelectMany(s=>s.Tools).Select(t=>t.Key).Where(draft.Off.Contains).Distinct().ToList();
  DrawSpaces50();Save();
 }
 public void Customize50(){
  var owner=data;var draft=DraftSpaces50();
  var rooms=new StackPanel();var tools=new StackPanel();
  Panel45("自定义空间","更改左侧空间的顺序和常用功能。设置与搜索始终可用。");
  MarkPanel50("自定义空间");
  void Leave(){if(back45.Count>0)TravelTo45(true);else HomePage(null,null);}
  void Commit(){
   if(owner!=data){Say("书房已切换，请重新选择空间。");return;}
   ApplySpaces50(draft);Leave();Say("已保存空间布局。");
  }
  void Reset(){draft=new(){Order=spaces50.Select(x=>x.Key).ToList()};Draw();}
  var page=Head40(SettingsRoot,"自定义空间",SButton30("恢复默认",Reset),SButton30("取消",Leave),SButton30("保存布局",Commit,true));
  var grid=Split40(44,56);page.Children.Add(grid);
  Side40(grid,Scroll40(rooms),0);Side40(grid,Scroll40(tools),1);
  void Draw(){
   rooms.Children.Clear();tools.Children.Clear();
   var left=SGroup30(rooms,"一级空间","点击名称选择功能。用箭头排序，隐藏后可在这里恢复。");
   foreach(var space in Ordered50(draft.Order)){
    int ix=draft.Order.IndexOf(space.Key);
    var row=new DockPanel{Margin=new Thickness(0,4,0,4)};
    bool hidden=draft.Hidden.Contains(space.Key),active=draft.Selected==space.Key;
    var toggle=HomeButton40(space.Key=="home"?"常驻":hidden?"隐藏":"显示",()=>{
     if(space.Key=="home")return;
     if(!draft.Hidden.Add(space.Key))draft.Hidden.Remove(space.Key);Draw();
    });
    toggle.IsEnabled=space.Key!="home";toggle.ToolTip="切换空间是否显示";
    void Arrow(int n){
     var arrow=HomeButton40(n>0?"↓":"↑",()=>{draft.Selected=space.Key;draft.Shift(ix,n);Draw();});
     arrow.IsEnabled=ix+n>=0&&ix+n<draft.Order.Count;arrow.ToolTip=n>0?"下移":"上移";PRight(row,arrow);
    }
    Arrow(1);Arrow(-1);PRight(row,toggle);
    var title=HomeButton40(space.Name,()=>{draft.Selected=space.Key;Draw();});
    title.HorizontalContentAlignment=HorizontalAlignment.Left;title.Padding=new Thickness(10,9,8,9);
    title.SetResourceReference(BackgroundProperty,active?"selected":"panel");
    title.SetResourceReference(ForegroundProperty,active?"coral":hidden?"sub":"ink");
    row.Children.Add(title);left.Children.Add(row);
   }
   var room=spaces50.First(s=>s.Key==draft.Selected);
   var right=SGroup30(tools,room.Name+"  /  快捷入口","在空间右侧按 ▾ 展开。侧栏收起时，右键图标或按 ↓。");
   var controls=new UniformGrid{Columns=2};
   foreach(var dest in room.Tools){
    var check=new CheckBox{Content=dest.Name,IsChecked=!draft.Off.Contains(dest.Key),Margin=new Thickness(0,8,5,11),Padding=new Thickness(7,0,0,0),FontSize=13};
    check.SetResourceReference(StyleProperty,"pickStyle");
    check.Click+=(_,_)=>{if(check.IsChecked==true)draft.Off.Remove(dest.Key);else draft.Off.Add(dest.Key);};
    controls.Children.Add(check);
   }
   right.Children.Add(controls);
   var tip=SGroup30(tools,"使用提示","Alt + 1 至 6 按显示顺序打开空间。Alt + ← / → 前后移动。隐藏入口不删除任何作品，仍可通过搜索访问。");
   if(room.Key=="works")tip.Children.Add(SText30("取消「游戏音效」会一同隐藏作品页的对应入口。"));
  }
  Draw();
 }
}
