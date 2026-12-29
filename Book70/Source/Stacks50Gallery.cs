// 4.9 沉浸书架。只借用藏书室的分类、封面与已保存信息。按页绘制，避免全库读取媒体和封面。
// 退出时还原左栏及普通藏书室，切换到其他页面时仅释放当前画面。书架翻页不写入工程。
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace Angel;
public partial class Study{
 bool immersed50;
 const int PageBooks50=10;
 int cursorBooks50;
 string formFilter50="全部藏品";
 TrackFile[] galleryItems50=[];
 static readonly string[] forms50=["全部藏品","未装订手稿","展开的乐谱","黑胶唱片","精装书","唱片盒","积灰旧书"];
 static DateTime LastTouched50(TrackFile item)=>item.Recent>item.Modified?item.Recent:item.Modified;
 // 使用索引中的明确状态。未访问过的离线文件没有日期，不会被误判为旧书。
 // 唱片外观只说明有关联记录；播放器仍会在点按试听后校验磁盘上的实际文件。
 static int Form50(TrackFile x,DateTime now){
  var touched=LastTouched50(x);
  if(touched!=default&&(now.Date-touched.Date).Days>=180)return 6;
  bool linked=!string.IsNullOrWhiteSpace(x.Audio)&&x.Audio!="!";
  if(linked&&(!string.IsNullOrWhiteSpace(x.Album40)||x.Finished30))return 5;
  if(linked)return 3;
  if(x.Finished30)return 4;
  return x.Status is "草稿" or "未分类"?1:2;
 }
 void Immersive50(){
  if(activePage!=StacksRoot40||stackOwner40!=data)OpenStacks40();
  stacks40?.StopPreview();stacks40=null;
  immersed50=true;LeftNav.Visibility=Visibility.Collapsed;NavWidth45.Width=new GridLength(0);
  FoldNav45.Visibility=Visibility.Collapsed;RetireMoment40();Animate();
  formFilter50="全部藏品";RefreshGallery50(place40.Selected);
 }
 void RefreshGallery50(string anchor){
  var today=DateTime.Today;
  galleryItems50=ShelfQuery40(data,place40.Mode,place40.Value,place40.Query)
    .Where(x=>formFilter50=="全部藏品"||forms50[Form50(x,today)]==formFilter50).ToArray();
  cursorBooks50=Math.Max(0,Array.FindIndex(galleryItems50,x=>x.ProjectId==anchor));
  DrawGallery50();
 }
 void ExitImmersive50(bool restore=true){
  if(!immersed50)return;
  immersed50=false;
  if(galleryItems50.ElementAtOrDefault(cursorBooks50) is {} current)place40.Selected=current.ProjectId;
  galleryItems50=[];Frame30.Focus();
  StacksRoot40.Children.Clear();LeftNav.Visibility=Visibility.Visible;FoldNav45.Visibility=Visibility.Visible;
  NavLayout45();Animate();
  if(restore)OpenStacks40();
 }
 void BrowseBooks50(int delta){
  if(!immersed50||galleryItems50.Length==0)return;
  int index=cursorBooks50;
  // 翻页以页首为准，方向键按单本移动。末页不足十本时也可从任意位置准确回到上一页。
  if(Math.Abs(delta)==2)index=(cursorBooks50/PageBooks50+Math.Sign(delta))*PageBooks50;
  else index+=delta;
  if(index<0||index>=galleryItems50.Length)return;
  cursorBooks50=index;DrawGallery50();
 }
 void DrawGallery50(){
  if(!immersed50)return;
  int count=galleryItems50.Length,page=cursorBooks50/PageBooks50,pages=Math.Max(1,(count+PageBooks50-1)/PageBooks50);
  var frame=new DockPanel{Margin=new Thickness(0,1,0,8)};
  StacksRoot40.Children.Clear();StacksRoot40.Children.Add(frame);
  var top=new DockPanel{Margin=new Thickness(0,0,0,12)};DockPanel.SetDock(top,Dock.Top);frame.Children.Add(top);
  var exit=PButton("‹   藏书室",()=>ExitImmersive50(),"link");exit.ToolTip="退出沉浸模式  ·  Esc";top.Children.Add(exit);
  var form=PButton(formFilter50+"   ▾",null);form.Click+=(_,_)=>Menu(form,forms50,chosen=>{formFilter50=chosen;RefreshGallery50("");});
  PRight(top,form);
  var next=PButton("下一页  ›",()=>BrowseBooks50(2));next.IsEnabled=page+1<pages;PRight(top,next);
  PRight(top,PText($"   {page+1}  /  {pages}   ",13,"sub"));var prev=PButton("‹  上一页",()=>BrowseBooks50(-2));prev.IsEnabled=page>0;PRight(top,prev);
  var caption=PText("沉浸书架",21,"ink",true);caption.Margin=new Thickness(9,0,17,0);top.Children.Add(caption);
  string mode=place40.Mode=="书架"?data.Stacks40.FirstOrDefault(s=>s.Id==place40.Value)?.Name:First40(place40.Value,place40.Mode);
  top.Children.Add(PText(mode+"    ·    "+count+" 部",13,"sub"));
  if(count==0){
   var prompt=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
   prompt.Children.Add(PText("这一层还没有符合条件的作品。",17,"ink",true));
   var clear=PButton("查看所有藏品",()=>{place40=new();formFilter50="全部藏品";RefreshGallery50("");});
   clear.Margin=new Thickness(0,12,0,0);prompt.Children.Add(clear);
   if(data.Items.Count==0){clear.Content="从工程库收录";clear.Click+=(_,_)=>LibraryPage(null,null);}
   frame.Children.Add(prompt);return;
  }
  var selectedBook=galleryItems50[cursorBooks50];
  var foot=new DockPanel{Margin=new Thickness(0,14,0,0)};DockPanel.SetDock(foot,Dock.Bottom);frame.Children.Add(foot);
  PRight(foot,PButton("作品档案   →",()=>OpenDossier(selectedBook),"primary"));
  PRight(foot,PButton("留声室",()=>Hear40(selectedBook)));
  PRight(foot,PButton("设计封面",()=>{ExitImmersive50();EditCover40(selectedBook);}));
  var description=new StackPanel();var name=PText(selectedBook.CardTitle30,18,"ink",true);name.ToolTip=name.Text;
  description.Children.Add(name);
  var touched=LastTouched50(selectedBook);
  var note=forms50[Form50(selectedBook,DateTime.Today)]+"   ·   "+selectedBook.Status;
  if(touched!=default)note+="   ·   最近记录 "+touched.ToString("yyyy.MM.dd");
  if(selectedBook.Modified==default)note+="   ·   离线";
  description.Children.Add(PText(note,12,"sub"));foot.Children.Add(description);
  var shelf=new UniformGrid{Rows=2,Columns=1};
  shelf.PreviewMouseWheel+=(_,e)=>{e.Handled=true;BrowseBooks50(e.Delta<0?2:-2);};
  var outer=PCard(shelf,6,"border2");frame.Children.Add(outer);
  int begin=page*PageBooks50,visible=Math.Min(PageBooks50,count-begin);
  // 末页平铺到两层，避免人为复制作品。数量很少时留出自然空位。
  int topCount=(visible+1)/2;
  for(int band=0;band<2;band++){
   var strip=new UniformGrid{Rows=1,Columns=5,Margin=new Thickness(22,12,22,18)};
   var back=new Border{Background=new ImageBrush(Plank40(night,1050,255,2*page+band)){Stretch=Stretch.Fill},Child=strip};
   shelf.Children.Add(back);
   for(int i=band==0?0:topCount;i<(band==0?topCount:visible);i++){
    int at=i+begin;var item=galleryItems50[at];int kind=Form50(item,DateTime.Today);bool picked=at==cursorBooks50;
    var card=new DockPanel();
    var plate=new Border{CornerRadius=new CornerRadius(4),Padding=new Thickness(7,3,7,3),Margin=new Thickness(3,1,3,0),
     Background=Dye40(picked?"#FFE2A7":"#43252E",picked?.98:.84),MaxWidth=166};
    var label=new TextBlock{Text=item.CardTitle30,FontSize=13,FontWeight=FontWeights.DemiBold,TextAlignment=TextAlignment.Center,
     TextTrimming=TextTrimming.CharacterEllipsis,Foreground=Dye40(picked?"#532C36":"#FFEDD4")};
    plate.Child=label;DockPanel.SetDock(plate,Dock.Bottom);card.Children.Add(plate);
    var lift=new TranslateTransform(0,picked?-7:0);
    var figure=new Image{Source=Exhibit50(item,kind),Stretch=Stretch.Uniform,RenderTransform=lift,Margin=new Thickness(0,7,0,3)};
    card.Children.Add(figure);
    var b=new Button{Background=Brushes.Transparent,BorderThickness=default,Padding=default,Content=card,
     HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch,
     ToolTip=item.CardTitle30+"    ·    "+forms50[kind]+"\n选择后查看详情，再点一次打开档案"};
    AutomationProperties.SetName(b,item.CardTitle30+"  "+forms50[kind]);
    void Lift(bool over){
     double target=picked?-7:over?-4:0;
     if(!full||away45){lift.Y=target;return;}
     lift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(target,TimeSpan.FromMilliseconds(175)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
    }
    b.MouseEnter+=(_,_)=>Lift(true);b.MouseLeave+=(_,_)=>Lift(false);
    b.Click+=(_,_)=>{if(picked)OpenDossier(item);else{cursorBooks50=at;DrawGallery50();}};
    strip.Children.Add(b);
   }
  }
  Say("←  →  选择作品　　滚轮 / PgUp / PgDn  翻页　　Esc  回到藏书室");
 }
}
