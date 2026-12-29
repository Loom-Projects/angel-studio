// 本机窗口记忆。坐标相对上次显示器的可用区保存，找不到该屏时在当前显示器内恢复。
// SourceInitialized 只移动本窗口；不调用系统缩放设置，不影响其他应用和用户工程。
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Angel;
public partial class Study{
 // 分离设备像素与 DIP。显示器负坐标、任务栏占用、分辨率改变时，不能直接恢复旧屏幕的 Left/Top。
 sealed record Location45(string Display,double Width,double Height,double X,double Y,bool Maximized);
 [StructLayout(LayoutKind.Sequential)]
 struct Rect45{internal int L,T,R,B;}
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Screen45 {
  internal int Size;
  internal Rect45 Screen,Work;
  internal uint Flags;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] internal string Name;
 }
 static class Win45{
  internal delegate bool Visit(nint screen,nint dc,nint rect,nint param);
  [DllImport("user32.dll")] internal static extern nint MonitorFromWindow(nint window,int flags);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern bool GetMonitorInfo(nint handle,ref Screen45 info);
  [DllImport("user32.dll")] internal static extern bool EnumDisplayMonitors(nint dc,nint rect,Visit proc,nint param);
  [DllImport("user32.dll")] internal static extern bool GetWindowRect(nint window,out Rect45 bounds);
  [DllImport("user32.dll")] internal static extern bool SetWindowPos(nint window,nint order,int x,int y,int w,int h,uint flags);
  [DllImport("shcore.dll")]internal static extern int GetDpiForMonitor(nint screen,int kind,out uint x,out uint y);
 }
 Location45 savedWindow45;
 bool wasMaximized45;
 static bool ScreenInfo45(nint handle,out Screen45 info){
  info=new(){Size=Marshal.SizeOf<Screen45>()};
  return handle!=0&&Win45.GetMonitorInfo(handle,ref info)&&info.Work.R>info.Work.L&&info.Work.B>info.Work.T;
 }
 static Rect45 ClampWindow45(Location45 saved,Rect45 area,double dpi){
  int w=area.R-area.L,h=area.B-area.T;
  int sx=Math.Max(1,Math.Min(w-12,(int)Math.Round(saved.Width*dpi)));
  int sy=Math.Max(1,Math.Min(h-12,(int)Math.Round(saved.Height*dpi)));
  int x=area.L+(int)Math.Round((w-sx)*Math.Clamp(saved.X,0,1));
  int y=area.T+(int)Math.Round((h-sy)*Math.Clamp(saved.Y,0,1));
  return new Rect45{L=x,T=y,R=x+sx,B=y+sy};
 }
 // 窗口跨过 DPI 边界时 WPF 已处理 WM_DPICHANGED。仅在工作区比窗口更小时收紧下限，
 // 不改变用户停靠的普通窗口位置，避免拖动到两屏接缝时反复跳回原屏。
 void FitToScreen45(){
  if(!IsLoaded||WindowState==WindowState.Minimized)return;
  var handle=new WindowInteropHelper(this).Handle;
  if(handle==0||!ScreenInfo45(Win45.MonitorFromWindow(handle,2),out var info))return;
  var dpi=VisualTreeHelper.GetDpi(this);
  var area=info.Work;
  double w=Math.Max(1,(area.R-area.L-12)/dpi.DpiScaleX);
  double h=Math.Max(1,(area.B-area.T-12)/dpi.DpiScaleY);
  MinWidth=Math.Min(940,w);MinHeight=Math.Min(640,h);
  if(WindowState!=WindowState.Normal)return;
  if(ActualWidth>w)Width=w;
  if(ActualHeight>h)Height=h;
 }
 void CaptureLocation45(){
  if(WindowState==WindowState.Minimized||!IsLoaded)return;
  wasMaximized45=WindowState==WindowState.Maximized;
  if(wasMaximized45)return;
  var handle=new WindowInteropHelper(this).Handle;
  if(handle==0||!Win45.GetWindowRect(handle,out var r)||!ScreenInfo45(Win45.MonitorFromWindow(handle,2),out var info))return;
  var area=info.Work;double k=VisualTreeHelper.GetDpi(this).DpiScaleX;
  int w=r.R-r.L,h=r.B-r.T;
  if(w<100||h<100||k<=0)return;
  double Fraction(double value,double extent)=>extent<=0?.5:Math.Clamp(value/extent,0,1);
  savedWindow45=new(info.Name,w/k,h/k,Fraction(r.L-area.L,area.R-area.L-w),Fraction(r.T-area.T,area.B-area.T-h),false);
 }
 void RestoreLocation45(Location45 saved){
  var handle=new WindowInteropHelper(this).Handle;
  nint monitor=Win45.MonitorFromWindow(handle,2);
  Win45.EnumDisplayMonitors(0,0,(display,dc,r,p)=>{
   if(!ScreenInfo45(display,out var found)||found.Name!=saved.Display)return true;
   monitor=display;return false;
  },0);
  if(!ScreenInfo45(monitor,out var info))return;
  double k=VisualTreeHelper.GetDpi(this).DpiScaleX;
  try{if(Win45.GetDpiForMonitor(monitor,0,out uint x,out _)==0&&x>0)k=x/96d;}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
  var region=info.Work;
  MinWidth=Math.Max(1,Math.Min(940,(region.R-region.L-12)/k));
  MinHeight=Math.Max(1,Math.Min(640,(region.B-region.T-12)/k));
  var target=ClampWindow45(saved with{Width=Math.Max(MinWidth,saved.Width),Height=Math.Max(MinHeight,saved.Height)},region,k);
  // SWP_NOZORDER | SWP_NOACTIVATE 避免恢复位置时抢其它程序的输入焦点。
  Win45.SetWindowPos(handle,0,target.L,target.T,target.R-target.L,target.B-target.T,0x14);
  if(saved.Maximized)WindowState=WindowState.Maximized;
 }
 // 本机位置和迁移数据分开。只读设备、损坏的 JSON 和被替换成目录链接的 Local 都静默回落到居中。
 static string PositionPath45(bool create){
  var folder=AppContext.BaseDirectory;
  foreach(var part in new[]{"Library","Local"}){
   folder=Path.Combine(folder,part);
   if(create)Directory.CreateDirectory(folder);
   if(!Directory.Exists(folder)||File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint))return null;
  }
  string file=Path.Combine(folder,"window45.json");
  if(File.Exists(file)&&File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint))return null;
  return file;
 }
 void InitWindow45(){
  if(Look45.Remember)try{
   string file=PositionPath45(false);
   if(file!=null&&File.Exists(file)&&new FileInfo(file).Length<=4096){
    var last=JsonSerializer.Deserialize<Location45>(File.ReadAllBytes(file));
    if(last!=null&&last.Width is >100 and <20000&&last.Height is >100 and <20000){
     savedWindow45=last;WindowStartupLocation=WindowStartupLocation.Manual;
     SourceInitialized+=(_,_)=>RestoreLocation45(last);
    }
   }
  }catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException){}
  LocationChanged+=(_,_)=>CaptureLocation45();SizeChanged+=(_,_)=>CaptureLocation45();
  Loaded+=(_,_)=>CaptureLocation45();StateChanged+=(_,_)=>CaptureLocation45();
  // 关闭被取消时不记住临时测试位置，只有真正退出才单独提交本机文件。
  Closed+=(_,_)=>{
   if(data.Scene45?.Remember!=true||savedWindow45==null)return;
   string pending=null;
   try{
    string target=PositionPath45(true);if(target==null)return;
    pending=target+"."+Guid.NewGuid().ToString("N")+".tmp";
    using(var f=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None))
     JsonSerializer.Serialize(f,savedWindow45 with{Maximized=wasMaximized45});
    File.Move(pending,target,true);
   }catch(Exception e)when(e is IOException or UnauthorizedAccessException){/* 位置存储不是工程数据保存的前置条件。 */}
   finally{if(pending!=null)try{File.Delete(pending);}catch{}}
  };
 }
}
