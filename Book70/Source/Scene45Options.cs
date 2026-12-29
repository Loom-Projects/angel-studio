// 4.4 布置面板。实时预览只修改 SceneStyle45 副本，应用后再交给书房的统一保存入口。
// 自选图仅导入解码后的像素，导出不包含项目资料、原图路径、用户名或本机屏幕位置。
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
namespace Angel;

public partial class Study {
 sealed record DecorPack45(string Product,int Version,SceneStyle45 Style);
 const string ScenePackage45="BianStudy.Appearance";
 static byte[] NormalizePhoto45(string path){
  using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
  if(file.Length is <=0 or >67108864)throw new InvalidDataException("请选择小于 64 MiB 的本地图片。");
  var metadata=BitmapDecoder.Create(file,BitmapCreateOptions.DelayCreation|BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None).Frames[0];
  if(metadata.PixelWidth<2||metadata.PixelHeight<2||(long)metadata.PixelWidth*metadata.PixelHeight>100000000)
   throw new InvalidDataException("图片尺寸异常，请先另存为较小的图片。");
  file.Position=0;
  var image=new BitmapImage();image.BeginInit();image.StreamSource=file;image.CacheOption=BitmapCacheOption.OnLoad;
  if(metadata.PixelWidth>=metadata.PixelHeight)image.DecodePixelWidth=Math.Min(metadata.PixelWidth,1280);
  else image.DecodePixelHeight=Math.Min(metadata.PixelHeight,1280);
  image.EndInit();image.Freeze();
  // 先把透明像素合成到纸色背景，再取干净的 RGB 像素。避免旁带拍摄地点、作者和原图元数据。
  var visual=new DrawingVisual();int w=image.PixelWidth,h=image.PixelHeight;
  using(var context=visual.RenderOpen()){
   context.DrawRectangle(Ink45("#FBF6F3"),null,new Rect(0,0,w,h));context.DrawImage(image,new Rect(0,0,w,h));
  }
  var result=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);result.Render(visual);result.Freeze();
  foreach(int quality in new[]{82,69,53}){
   using var memory=new MemoryStream();
   var jpeg=new JpegBitmapEncoder{QualityLevel=quality};
   jpeg.Frames.Add(BitmapFrame.Create(result,null,null,null));jpeg.Save(memory);
   if(memory.Length<=1048576)return memory.ToArray();
  }
  throw new InvalidDataException("缩略图超过 1 MiB，请使用细节较少的图片。");
 }
 static BitmapSource DecodePaper45(byte[] bytes){
  if(bytes==null||bytes.Length is <4 or >1048576)throw new InvalidDataException("外观包壁纸大小不正确。");
  using var input=new MemoryStream(bytes,false);
  var frame=new JpegBitmapDecoder(input,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0];
  if(frame.PixelWidth is <=0 or >1280||frame.PixelHeight is <=0 or >1280)throw new InvalidDataException("外观包壁纸尺寸超限。");
  input.Position=0;
  var image=new BitmapImage();image.BeginInit();image.StreamSource=input;image.CacheOption=BitmapCacheOption.OnLoad;
  image.EndInit();image.Freeze();return image;
 }
 static byte[] PackAppearance45(SceneStyle45 current)=>JsonSerializer.SerializeToUtf8Bytes(new DecorPack45(ScenePackage45,1,Clean45(current)));
 static SceneStyle45 ReadAppearance45(Stream source){
  if(source.Length is <=0 or >2097152)throw new InvalidDataException("不是有效的书房外观文件。");
  var pack=JsonSerializer.Deserialize<DecorPack45>(source,new JsonSerializerOptions{MaxDepth=8});
  if(pack is not{Product:ScenePackage45,Version:1,Style:not null})throw new InvalidDataException("不支持的书房外观版本。");
  if(pack.Style.Wallpaper!=null)DecodePaper45(pack.Style.Wallpaper);
  return Clean45(pack.Style);
 }

 // 所有导出使用临时文件完整写入，再以不覆盖方式提交。即使用户误选工程或旧纪念册也不会丢失原件。
 static void WriteFresh45(string destination,byte[] payload){
  var path=Path.GetFullPath(destination);
  string temp=Path.Combine(Path.GetDirectoryName(path),".study-"+Guid.NewGuid().ToString("N")+".tmp");
  bool owns=false;
  try{
   using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    owns=true;output.Write(payload,0,payload.Length);output.Flush(true);
   }
   File.Move(temp,path,false);owns=false;
  }finally{if(owns)try{File.Delete(temp);}catch{/* 起止文件都保留，避免误删已有目标。 */}}
 }
 void PickWallpaper45(){
  var pick=new OpenFileDialog{Title="选择一张本地壁纸",Filter="图片|*.jpg;*.jpeg;*.png;*.bmp",Multiselect=false};
  if(pick.ShowDialog(this)!=true)return;
  try{editing45.Wallpaper=NormalizePhoto45(pick.FileName);PreviewAppearance45();}
  catch(Exception e){Say("壁纸未更改 · "+e.GetBaseException().Message);}
 }
 void ImportAppearance45(){
  var pick=new OpenFileDialog{Title="导入书房外观",Filter="书房外观|*.studylook|JSON|*.json"};
  if(pick.ShowDialog(this)!=true)return;
  try{
   using var input=File.OpenRead(pick.FileName);
   editing45=ReadAppearance45(input);PreviewAppearance45();Say("已载入外观预览，点击应用后生效。");
  }catch(Exception e){Say("未导入外观 · "+e.GetBaseException().Message);}
 }
 void ExportAppearance45(){
  var pick=new SaveFileDialog{Title="另存书房外观",FileName="彼岸书房 · 我的外观",Filter="书房外观|*.studylook",DefaultExt=".studylook",OverwritePrompt=false};
  if(pick.ShowDialog(this)!=true)return;
  try{WriteFresh45(pick.FileName,PackAppearance45(Look45));Say("已另存外观，包括当前自选壁纸的缩小版。");}
  catch(Exception e){Say("导出未完成，请选用新文件名 · "+e.GetBaseException().Message);}
 }

 void Appearance45(){
  if(activePage!=Landing)HomePage(null,null);
  CloseHomeSettings40();ClosePanels45();editing45=Clean45(data.Scene45);
  DrawAppearance45();Landing.ScrollToHome();
 }
 void PreviewAppearance45(){
  if(editing45==null)return;
  ApplyLook45();DrawAppearance45();
 }
 void ApplyAppearance45(){
  if(editing45==null)return;
  data.Scene45=Clean45(editing45);editing45=null;ClosePanels45();ApplyLook45();Save();
  Say("已保存书房外观。");
 }
 void DrawAppearance45(){
  var p=editing45;
  if(p==null)return;
  var panel=new StackPanel();var bar=new DockPanel{Margin=new Thickness(0,0,0,9)};
  void Right(Button button){button.Margin=new Thickness(7,0,0,0);DockPanel.SetDock(button,Dock.Right);bar.Children.Add(button);}
  Right(HomeButton40("应用",ApplyAppearance45,"primary"));Right(HomeButton40("取消",ClosePanels45));
  Right(HomeButton40("恢复默认",()=>{editing45=new();PreviewAppearance45();}));
  bar.Children.Add(new TextBlock{Text="场景与外观",FontSize=20,FontWeight=FontWeights.DemiBold});
  panel.Children.Add(bar);
  var fields=new UniformGrid{Columns=4,Margin=new Thickness(-4,0,-4,0)};
  void Option(string title,string text,IEnumerable<string> values,Action<string> set){
   Button button=null;
   button=HomeButton40(title+"　"+text+"  ▾",()=>{
    Menu(button,values,value=>{if(editing45!=p)return;set(value);PreviewAppearance45();});
   });
   button.Background=(Brush)Resources["panel2"];button.HorizontalContentAlignment=HorizontalAlignment.Left;
   button.Padding=new Thickness(11,8,8,8);button.Margin=new Thickness(4,3,4,3);
   fields.Children.Add(button);
  }
  Option("时段",p.Period,phases45,v=>p.Period=v);Option("季节",p.Season,seasons50,v=>p.Season=v);
  Option("环境",p.Weather,weather45,v=>p.Weather=v);Option("氛围",p.Light+"%",["25","45","65","80","90"],v=>p.Light=int.Parse(v));
  Option("安格尔",p.Actor,actors45,v=>p.Actor=v);Option("陈设",p.Desk,desks45,v=>p.Desk=v);
  Option("木材",p.Wood,woods45,v=>p.Wood=v);Option("书脊",p.Spine,spines45,v=>p.Spine=v);
  Option("收藏",p.Collect,placement45,v=>p.Collect=v);Option("主题色",p.Palette,palettes45,v=>p.Palette=v);
  Option("字体",p.Face,faces45,v=>p.Face=v);
  Option("字号",p.TypeSize.ToString(),["13","14","15","16"],v=>p.TypeSize=int.Parse(v));
  Option("布局",p.Density,densities45,v=>p.Density=v);
  Option("左栏",p.Folded?"收起":p.Navigation+" DIP",["收起","194","210","232","250","266"],v=>{p.Folded=v=="收起";if(!p.Folded)p.Navigation=int.Parse(v);});
  Option("右栏",p.Inspector+"%",["34","38","41","45","48"],v=>p.Inspector=int.Parse(v));
  Option("记住窗口",p.Remember?"开启":"关闭",["开启","关闭"],v=>p.Remember=v=="开启");
  panel.Children.Add(fields);
  var row=new DockPanel{Margin=new Thickness(0,10,0,0)};
  Button wallpaper=null;
  wallpaper=HomeButton40("壁纸　"+(p.Wallpaper==null?"原画":"自选")+"  ▾",()=>Menu(wallpaper,["原画","选择图片…"],v=>{
   if(p!=editing45)return;
   if(v=="原画"){p.Wallpaper=null;PreviewAppearance45();}else PickWallpaper45();
  }));
  wallpaper.Margin=new Thickness(0,0,12,0);wallpaper.SetResourceReference(BackgroundProperty,"panel2");row.Children.Add(wallpaper);
  var export=HomeButton40("导出外观",ExportAppearance45);DockPanel.SetDock(export,Dock.Right);row.Children.Add(export);
  var import=HomeButton40("导入外观",ImportAppearance45);DockPanel.SetDock(import,Dock.Right);row.Children.Add(import);
  var hint=new TextBlock{Text="实时预览。导出包含自选壁纸的缩小版，不含工程资料。",FontSize=12,TextWrapping=TextWrapping.Wrap};
  hint.SetResourceReference(TextBlock.ForegroundProperty,"sub");row.Children.Add(hint);
  panel.Children.Add(row);
  AppearancePanel45.Child=panel;AppearancePanel45.Visibility=Visibility.Visible;
 }
}
