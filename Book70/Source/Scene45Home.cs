// 首次引导、首页续写与外观入口。所有打开、重定位、跳转沿用宿主已实现的安全入口。
// 不按照同名文件猜测主作品，不推断最近播放时间，不保存角色对话中的称呼或内容。
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Angel;
public partial class Study {
 void ConfigureHandoff45(TrackFile x){
  bool offline=x!=null&&x.Modified==default;
  OpenPlain45.Visibility=x==null||offline?Visibility.Collapsed:Visibility.Visible;
  ContinuityLine45.Visibility=AudioLine45.Visibility=Visibility.Collapsed;
  PreviewHome40.IsEnabled=!offline;
  if(x==null)return;
  string next=offline?"主作品离线 · 请选择原工程的新位置":ResumeText50(x);
  string audio=offline?"":HomeListen45(x);
  if(audio=="尚无试听    ·    0 条待听")audio="";
  void Line(TextBlock line,string value){
   line.Text=(value??"").Replace("\r","").Replace("\n","　·　");
   line.ToolTip=string.IsNullOrWhiteSpace(value)?null:value;
   line.Visibility=string.IsNullOrWhiteSpace(value)?Visibility.Collapsed:Visibility.Visible;
  }
  Line(ContinuityLine45,next);Line(AudioLine45,string.IsNullOrWhiteSpace(audio)?"":"留声室　"+audio);
  Continue.Content=offline?"重新定位  →":"继续创作  →";
  Continue.ToolTip=offline?"在工程库中重新定位，保留当前固定的主作品":"回到工作台记录的位置；普通打开不会移动编辑光标";
  if(offline)LastInfo.Text="离线  ·  已保留主作品及其进度";
 }
 void OpenPlainClick45(object sender,RoutedEventArgs e){
  if(last==null)return;
  if(last.Modified==default){GoTo(last);return;}
  Start(last,null,false);
 }
 void QuickNewClick45(object s,RoutedEventArgs e)=>QuickStart45();

 // 首次体验仅在空书房出现。选择旧库等动作仍需要明确确认，关闭引导不会触发任何文件扫描。
 void Guide45(){
  if(activePage!=Landing)HomePage(null,null);
  ClosePanels45();CloseHomeSettings40();DrawGuide45();Landing.ScrollToHome();
 }
 void DismissGuide45(){
  HideGuide45();
  if(!data.Guided45){data.Guided45=true;Save();}
 }
 // 初次进入空书房时，把引导放进插画区，避免出现上下两张重复的“添加文件夹”卡片。
 // 用户若已收录作品，或把继续创作移出首行，则将引导置于首行，保留用户的栏目排序。
 void HideGuide45(){
  Intro45.Visibility=Visibility.Collapsed;
  HandoffPanel45.Visibility=Visibility.Visible;
  if(Intro45.Parent!=WelcomePanel45)return;
  WelcomePanel45.Children.Remove(Intro45);GuideSpot45.Children.Add(Intro45);
  Intro45.ClearValue(Border.BackgroundProperty);Intro45.ClearValue(Border.BorderThicknessProperty);
  Intro45.Padding=new Thickness(22,16,22,16);Intro45.Margin=new Thickness(0,0,0,15);
 }
 void DrawGuide45(){
  HideGuide45();
  if(data.Items.Count==0&&ShownHome40()[0]=="resume"){
   GuideSpot45.Children.Remove(Intro45);WelcomePanel45.Children.Add(Intro45);
   HandoffPanel45.Visibility=Visibility.Collapsed;
   Intro45.Background=Brushes.Transparent;Intro45.BorderThickness=default;
   Intro45.Padding=Intro45.Margin=default;
  }
  var panel=new StackPanel();var row=new DockPanel();
  var skip=HomeButton40("稍后再说  ×",DismissGuide45);
  DockPanel.SetDock(skip,Dock.Right);row.Children.Add(skip);
  var title=new TextBlock{Text="从哪里开始？",FontSize=24,FontWeight=FontWeights.DemiBold};
  row.Children.Add(title);panel.Children.Add(row);
  var intro=new TextBlock{Text="拖入工程或文件夹即可收录，也可稍后再连接工作台。",FontSize=14,Margin=new Thickness(0,4,0,12),TextWrapping=TextWrapping.Wrap};
  intro.SetResourceReference(TextBlock.ForegroundProperty,"sub");panel.Children.Add(intro);
  var buttons=new WrapPanel();
  void Choice(string label,Action action,bool primary=false){
   var button=HomeButton40(label,()=>{DismissGuide45();action();},primary?"primary":"link");
   button.Margin=new Thickness(0,0,7,3);button.Padding=new Thickness(9,8,9,8);
   buttons.Children.Add(button);
  }
  Choice("添加文件夹",()=>Folder(null,null),true);
  Choice("迁移书房",ImportLibrary30);
  Choice("关联工作台",()=>{section30=3;SettingsPage(null,null);});
  Choice("先去试听",()=>ListenFrom(null));
  Choice("选择外观",Appearance45);
  panel.Children.Add(buttons);Intro45.Child=panel;Intro45.Visibility=Visibility.Visible;
 }
 // 页面切换关闭临时面板并撤回未应用的样式，不替换书房索引或任务状态。
 void ClosePanels45(){
  HideGuide45();
  AppearancePanel45.Visibility=AlbumPanel45.Visibility=Visibility.Collapsed;
  AppearancePanel45.Child=AlbumPanel45.Child=Intro45.Child=null;
  album45.Clear();openLeaf45=0;hideTitles45=true;
  if(editing45!=null){editing45=null;ApplyLook45();}
 }
}
