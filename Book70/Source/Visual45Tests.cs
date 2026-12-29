#if DEBUG
// 状态、导入、导出与 DPI 组合。入口由独立 WPF 的 TestVisual45 调用，所有输出必须在当前 QA 根。
// DPI 由离屏 DrawingVisual 渲染，不改变系统语言、屏幕缩放、位置或其他进程的 DPI 感知。
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Angel;
public partial class Study{
 bool ImageDpi45(int w,int h,int percent){
  // 使用真实视觉树作画刷，在一棵独立的设备无关树上设置根 DPI。物理跨屏需要另一项硬件验收。
  var ratio=percent/100d;
  var detached=new DrawingVisual();
  VisualTreeHelper.SetRootDpi(detached,new DpiScale(ratio,ratio));
  using(var context=detached.RenderOpen()){
   context.DrawRectangle(new VisualBrush(Frame30){Stretch=Stretch.Fill},null,new Rect(0,0,w,h));
  }
  int px=(int)Math.Ceiling(w*ratio),py=(int)Math.Ceiling(h*ratio);
  var output=new RenderTargetBitmap(px,py,96*ratio,96*ratio,PixelFormats.Pbgra32);
  output.Render(detached);
  byte[] sample=new byte[4];output.CopyPixels(new Int32Rect(px/2,py/4,1,1),sample,4,0);
  bool good=sample[3]!=0&&output.PixelWidth==px&&output.PixelHeight==py&&Math.Abs(output.DpiX-96*ratio)<.1;
  output.Clear();return good;
 }
 async Task TestVisual45(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-",StringComparison.OrdinalIgnoreCase))throw new IOException("视觉检查只允许独立 QA 根目录。");
  var folder=Directory.CreateDirectory(Path.Combine(root,"外观-"+Guid.NewGuid().ToString("N"))).FullName;
  var original=data;bool oldMode=night,dirty=modified,pending=delay.IsEnabled;
  double oldWidth=Width,oldHeight=Height;
  async Task Home(){
   delay.Stop();HomePage(null,null);await homeWork301;await Task.Delay(75);UpdateLayout();
  }
  async Task Photo(string label){
   delay.Stop();await Task.Delay(270);UpdateLayout();Shot("45-"+label);
  }
  void Theme(bool dark){night=dark;Paint();UpdateVisual30();UpdateLayout();}
  bool Visible(FrameworkElement part){
   Point start=part.TranslatePoint(new(0,0),this),end=part.TranslatePoint(new(part.ActualWidth,part.ActualHeight),this);
   return part.IsVisible&&part.ActualWidth>0&&part.ActualHeight>0&&start.X>=-1&&start.Y>=-1&&end.X<=ActualWidth+2&&end.Y<=ActualHeight+2;
  }
  try{
   delay.Stop();modified=false;data=new ShelfData{Motion="静止"};night=true;Paint();UpdateMotion();
   Width=1240;Height=803;await Home();
   ok(Intro45.IsVisible&&Intro45.Parent==WelcomePanel45&&!HandoffPanel45.IsVisible&&!data.Guided45&&data.Items.Count==0,"4.5 初次引导不自动收录或关联");
   await Photo("首次使用");
   DismissGuide45();await Home();
   ok(!Intro45.IsVisible&&HandoffPanel45.IsVisible&&data.Guided45,"关闭引导后再次打开不打扰");
   Guide45();ok(Intro45.IsVisible,"手动重新查看引导");DismissGuide45();delay.Stop();
   var q=DateTime.Today;int i=0;
   foreach(string title in new[]{"风过海岸","青石路","夏意渐深","星夜","月台","小小的房间","空山","夜读","风铃","归心","群青","雨巷","归雁","暮色","风起时","望川","梦里花"}){
    var path=Path.Combine(folder,title+".rpp");
    File.WriteAllText(path,"<REAPER_PROJECT 0.1\n TEMPO 112 4 4\n <TRACK\n NAME \"Piano\"\n <ITEM\n POSITION 0\n LENGTH 176.5\n >\n >\n>\n");
    var entry=new TrackFile{FileName=path,Status=i<3?"制作中":"已完成",Pinned=i is 2 or 4 or 6,Recent=q.AddDays(-i)};
    File.SetLastWriteTime(path,entry.Recent);entry.Refresh();data.Items.Add(entry);
    data.Journal40.Add(new Event40(q.AddDays(-i*5),i%2==0?"修改":"收录",entry.ProjectId,title,"不外发的原始备注 "+path));i++;
   }
   var main=data.Items[0];
   main.Note="副歌留白两拍，弦乐从弱起进入。";
   main.ProjectTasks=[new(){Name="铺和声",Done=true},new(){Name="检查尾奏"}];data.HomePin40=main.ProjectId;
   await Home();
   ok(last==main&&!main.Pinned&&OpenPlain45.IsVisible&&Continue.Content.ToString().Contains("继续创作"),"主卡固定独立于收藏，续写和普通打开分离");
   main.Modified=default;await Home();
   ok(last==main&&!OpenPlain45.IsVisible&&Continue.Content.ToString().Contains("重新定位"),"固定主作品离线仍保留入口，不以同名文件替换");
   main.Refresh();await Home();
   ok(DecorLayer45.Children.OfType<Button>().Count()==3,"桌面只陈列已收藏的三部作品");
   Guide45();UpdateLayout();
   ok(Intro45.IsVisible&&Intro45.Parent==GuideSpot45&&Continue.IsVisible&&last==main,"老书房查看指南时保留主作品");
   DismissGuide45();delay.Stop();
   await Photo("继续创作");
   var output=new List<string>{"WPF 离屏 DPI；未模拟硬件显示器切换，未改变系统设置。"};
   foreach((int w,int h) in new[]{(940,640),(1240,803)}){
    Width=w;Height=h;await Task.Delay(95);
    foreach(bool dark in new[]{false,true}){
     Theme(dark);await Task.Delay(75);UpdateLayout();
     foreach(int scale in new[]{100,125,150,175,200}){
      var key=$"{w}×{h} DIP  {scale}%  "+(dark?"夜间":"日间");
      bool controls=Visible(SearchNav45)&&Visible(WorksNav45)&&Visible(ManageNav45)&&Visible(SettingsNav)&&Visible(Continue)
       &&Visible(OpenPlain45)&&Visible(PreviewHome40)&&Visible(LatestFile)&&Visible(QuickNew45)&&Visible(FoldNav45);
      ok(controls&&ImageDpi45(w,h,scale),"视觉组合 "+key);
      output.Add($"{key}  →  {Math.Ceiling(w*scale/100d)}×{Math.Ceiling(h*scale/100d)} px  ·  主操作与侧栏边界通过");
      await Task.Yield();
     }
    }
   }
   File.WriteAllLines(Path.Combine(root,"dpi45.log"),output);
   ok(output.Count==21,"两种尺寸、五级 DPI、日夜共二十种组合");
   Width=940;Height=640;Theme(false);
   FoldNavClick45(null,null);delay.Stop();await Photo("收起侧栏");
   ok(data.Scene45.Folded&&NavWidth45.ActualWidth<70&&Visible(SearchNav45)&&Visible(ManageNav45)&&Visible(WorksNav45),
    "折叠后保留搜索与作品管理入口");
   FoldNavClick45(null,null);delay.Stop();
   foreach(var density in densities45){
    Look45.Density=density;Look45.Navigation=266;Look45.Inspector=48;Look45.TypeSize=16;ApplyLook45();await Task.Delay(60);UpdateLayout();
    ok(Visible(Continue)&&Visible(SettingsNav)&&Visible(QuickNew45)&&Visible(FoldNav45)&&Companion40.ActualHeight>48,
      density+"布局在最大侧栏和字号仍可操作");
   }
   var restored=ClampWindow45(new("secondary",1500,1100,1.5,-2,false),new(){L=-1280,T=0,R=0,B=720},2);
   ok(restored.L>=-1280&&restored.R<=0&&restored.T>=0&&restored.B<=720,"负坐标和 DPI 变化后窗口回到可用工作区");
   ok(new[]{6,14,17,21,2}.Select(Phase45).SequenceEqual(phases45.Skip(1)),"清晨、午后、黄昏、夜晚与深夜分时");
   data.Scene45=new();ApplyLook45();Width=1240;Height=803;Theme(true);
   data.Motion="完整";UpdateMotion();FocusScene45(true);
   Appearance45();
   editing45.Period="黄昏";editing45.Wood="樱桃木";editing45.Spine="赤红皮面";
   editing45.Weather="细雨";editing45.Actor="读谱";editing45.Desk="咖啡杯";editing45.Palette="琥珀";
   PreviewAppearance45();await Photo("场景与外观");
   ok(Petals.Children.Count==31&&AppearancePanel45.IsVisible&&lastPeriod45=="黄昏"&&restPose=="reading","细雨场景与读谱动作实时预览");
   ClosePanels45();ok(data.Scene45.Weather=="花瓣"&&data.Scene45.Wood=="胡桃木"&&Petals.Children.Count==10&&restPose=="ready","取消后撤回外观预览");
   Appearance45();editing45.Weather="灯火";editing45.Desk="黑胶";editing45.Period="深夜";editing45.Collect="居中";editing45.Spine="藏青布纹";
   ApplyAppearance45();delay.Stop();await Photo("灯火书房");
   ok(Petals.Children.Count==16&&lastPeriod45=="深夜"&&Look45.Desk=="黑胶","灯火与陈设选项实际生效");
   FocusScene45(false);ok(!animator.IsEnabled&&Petals.Children.Count==0&&!Lantern30.HasAnimatedProperties,"失焦时暂停角色帧、粒子与灯光");
   FocusScene45(true);ok(animator.IsEnabled&&Petals.Children.Count==16,"恢复前台后继续当前场景");
   Appearance45();
   editing45.Actor="隐藏";editing45.Weather="晴空";editing45.Collect="隐藏";editing45.Desk="留白";editing45.Spine="素笺";
   PreviewAppearance45();UpdateLayout();
   ok(!Companion40.IsVisible&&!animator.IsEnabled&&Petals.Children.Count==0&&DecorLayer45.Children.Count==0,"关闭角色、天气和陈设后不播放隐藏动画");
   ClosePanels45();UpdateLayout();
   ok(Companion40.IsVisible&&animator.IsEnabled&&Petals.Children.Count==16,"撤销后恢复角色与灯火");
   var skin=Look45.Copy();
   skin.Wallpaper=NormalizePhoto45(Path.Combine(art,"card_home_day_1200x800.png"));
   var body=PackAppearance45(skin);
   using(var input=new MemoryStream(body)){
    var imported=ReadAppearance45(input);
    ok(imported.Wallpaper.SequenceEqual(skin.Wallpaper)&&imported.Weather==skin.Weather&&!Encoding.UTF8.GetString(body).Contains(main.Title),
       "外观包可独立往返，不带工程记录");
    editing45=imported;ApplyLook45();
    ok(cachedPaper45 is { PixelWidth: <=1280, PixelHeight: <=1280 }&&Backdrop.Background is ImageBrush active&&active.ImageSource==cachedPaper45,"导入壁纸使用独立的缩放图片");
    ClosePanels45();
   }
   bool refused=false;
   try{using var input=new MemoryStream(Encoding.UTF8.GetBytes("{}"));ReadAppearance45(input);}catch(InvalidDataException){refused=true;}
   ok(refused,"未知外观包拒绝导入");
   var stale=Look45.Copy();stale.Wallpaper=[1,2,3];editing45=stale;
   PaintScene45();
   ok(cachedPaper45==null&&Backdrop.Background is ImageBrush&&stale.Wallpaper.Length==3,"损坏的壁纸索引回落到随附原画且不改原始记录");
   editing45=null;
   data.Motion="静止";UpdateMotion();MemoryBook70();
   ok(album45.Count>1&&openLeaf45==0&&hideTitles45,"创作纪念册依日历分页且默认匿名");
   Flip45(1);ok(openLeaf45==1,"纪念册翻到下一页");Flip45(-1);Flip45(-1);ok(openLeaf45==0,"纪念册翻页不越界");
   hideTitles45=false;DrawAlbum45(0);await Photo("创作纪念册");
   var anonymous=MemoryHtml45(album45,true);
   var named=MemoryHtml45(album45,false);
   ok(named.Contains(main.Title)&&!named.Contains(folder)&&!named.Contains("不外发")&&!anonymous.Contains(main.Title),"纪念册不导出路径与备注，匿名模式隐藏作品名");
   string unusual=MemoryHtml45([new(q,[new(q,"完成","<音符>&题名","作品 01")])],false);
   ok(unusual.Contains("&lt;音符&gt;&amp;题名")&&SafeTitle45(@"E:\个人项目\落叶")=="落叶","纪念册导出编码特殊字符并剥离路径前缀");
   var target=Path.Combine(folder,"纪念册.html");
   WriteFresh45(target,Encoding.UTF8.GetBytes(named));bool protected45=false;
   try{WriteFresh45(target,[1,2,3]);}catch(IOException){protected45=true;}
   ok(protected45&&File.ReadAllText(target)==named,"离线 HTML 逐字节保存且拒绝覆盖现有文件");
  }finally{
   delay.Stop();ClosePanels45();data=original;modified=dirty;night=oldMode;
   Width=oldWidth;Height=oldHeight;SetOwner45();Paint();UpdateMotion();
   FocusScene45(IsActive);HomePage(null,null);if(pending)delay.Start();
  }
 }
}
#endif
