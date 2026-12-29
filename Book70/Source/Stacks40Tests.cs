#if DEBUG
// 只在隔离的 QA 目录运行。构造空白 RPP、自绘画面、静音片段，不读取测试者的藏书与音乐。
// 临时切换索引路径，让封面保存和索引重读使用真实生产代码，避免污染其他套件保存的快照。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NAudio.Wave;
namespace Angel;
public partial class Study {
 async Task TestStacks40(Action<bool,string> ok){
  if(!root.Contains("QA",StringComparison.OrdinalIgnoreCase))throw new IOException("藏书室测试需要隔离 QA 目录。");
  string area=Directory.CreateDirectory(Path.Combine(root,"StacksFixture",Guid.NewGuid().ToString("N"))).FullName;
  var old=data;var previous=selected;var path=library;var stamp=lastIndex30;
  var previousPlace=place40;var previousOwner=stackOwner40;
  bool dark=night,dirty=modified,pending=delay.IsEnabled;double width=Width,height=Height;
  static IEnumerable<T> Controls<T>(DependencyObject parent) where T:DependencyObject{
   for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
    var child=VisualTreeHelper.GetChild(parent,i);
    if(child is T control)yield return control;
    foreach(var next in Controls<T>(child))yield return next;
   }
  }
  async Task Capture(string name){await Task.Delay(320);UpdateLayout();Shot("40-"+name);}
  Button Find(string text)=>Controls<Button>(StacksRoot40).First(b=>b.IsVisible&&(b.Content as string==text||b.Name==text));
  void Click(string text)=>Find(text).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  try{
   delay.Stop();modified=false;selected=null;
   data=new ShelfData{Volume=0,Motion="静止",Theme="night"};night=true;
   library=Path.Combine(area,"Library","projects.json");lastIndex30=default;
   Width=1240;Height=803;Paint();UpdateMotion();
   string[] names=["夜航书简","月色邮局","秋日序曲","潮音","极光","岛屿风声","回廊","旧梦","玻璃花园","白昼","南方之歌","弦乐小品","花火","雨季","夏日终章","静默山林","Between Seas","行星轨迹","昨日晴空","夜雨","三月","海岸线","手稿","落花","晚钟","片尾曲","枝头的云","湖心"];
   var genres=new[]{"室内乐","氛围电子","配乐","轻音乐","流行"};
   for(int i=0;i<names.Length;i++){
    string file=Path.Combine(area,names[i]+".rpp");File.WriteAllText(file,"<REAPER_PROJECT 0.1\n  TEMPO 120 4 4\n>\n");
    var x=new TrackFile{FileName=file,ProjectId="qa-stack-"+i,Status=i%3==1?"制作中":"已完成",Year40=2026-i%4,
      Style40=genres[i%5],Client40=i%4==1?"剧场":"" ,Album40=i<7?"月下书简":"旷野录音",
      Series40=i<3?"夜航组曲":"",SeriesNo40=i<3?i+1:0,Pinned=i%5==0,Spine40=i<3?"胭脂":Leathers40[(i+2)%8].Name};
    x.Refresh();x.Modified=x.Modified.AddMinutes(-i);x.Dossier.Music="安格尔";data.Items.Add(x);
   }
   var first=data.Items[0];var original=File.ReadAllBytes(first.FileName);
   StackShelf40 s1=new StackShelf40{Name="春季音乐会"},s2=new StackShelf40{Name="待配器"};
   data.Stacks40.AddRange([s1,s2]);PrepareStacks40();
   ok(SetShelf40(data,s1,first,true)&&SetShelf40(data,s2,first,true)&&!SetShelf40(data,s1,first,true),"藏书室 · 多架收录与去重");
   ok(SetShelf40(data,s2,first,false)&&!s2.Projects.Contains(first.ProjectId)&&s1.Projects.Contains(first.ProjectId),"下架不影响其他书架");
   foreach(var x in data.Items.Skip(1).Take(6))SetShelf40(data,s2,x,true);
   ok(ShelfQuery40(data,"年份","2026 年","").Count()==7&&ShelfQuery40(data,"风格","室内乐","").Count()==6,"年份与风格");
   ok(ShelfQuery40(data,"专辑","月下书简","").Count()==7&&ShelfQuery40(data,"系列","夜航组曲","").Select(x=>x.SeriesNo40).SequenceEqual([1,2,3]),"专辑与分册排序");
   ok(ShelfQuery40(data,"收藏","","").Count()==6&&ShelfQuery40(data,"未完成","","").Count()==9&&ShelfQuery40(data,"合作","","").Count()==7,"收藏、未完成、合作分类");
   ok(ShelfQuery40(data,"书架",s1.Id,"夜航").Single()==first,"自定义架内搜索");
   ok(DropItems40(data,new DataObject(DragVolume40,first.ProjectId)).Single()==first&&
    DropItems40(data,new DataObject(DataFormats.FileDrop,new[]{first.FileName,Path.Combine(area,"未收录.rpp")})).Single()==first&&
    DropItems40(data,new DataObject(DataFormats.Text,first.Title)).Length==0,"书脊与外部路径拖放只匹配库内记录");

   // 生成八张不同的实物 PNG。自选底图也是当前工程自绘的全新画面。
   var originalArt=Path.Combine(area,"纸张.png");
   // 特意选用非正方形海报，验证自选裁切。画面在测试中直接生成，避免依赖外部图片或字体文件。
   var backdrop=new DrawingVisual();
   using(var pen=backdrop.RenderOpen()){
    pen.DrawRectangle(Wash40("#607DA8","#F8C29B"),null,new Rect(0,0,1920,1024));
    pen.DrawEllipse(Dye40("#FFF3AC"),null,new Point(1090,364),172,172);
    pen.DrawGeometry(Dye40("#816090"),null,Geometry.Parse("M0,645 L670,487 L880,607 L1290,480 L1650,602 L1920,452 L1920,1050 L0,1050 Z"));
    pen.DrawRectangle(Wash40("#EFB59C","#574064"),null,new Rect(0,632,1920,420));
    for(int k=0;k<30;k++)pen.DrawRectangle(Dye40("#FFE9B2",.57),null,new Rect(1040+Math.Sin(k)*65,636+9*k,124-k,3));
    for(int k=0;k<8;k++){
     double x=570+k*31;pen.DrawGeometry(null,new Pen(Dye40("#42364B"),4),Geometry.Parse(FormattableString.Invariant($"M{x},{224+k*18} q 10,-6 16,3 q 7,-8 14,-4")));
    }
   }
   var sheet=new RenderTargetBitmap(1920,1024,96,96,PixelFormats.Pbgra32);sheet.Render(backdrop);sheet.Freeze();
   EncodeJacket40(sheet,originalArt,default);
   var before=File.ReadAllBytes(originalArt);var photo=ReadPhoto40(originalArt);
   var poster=new DrawingVisual();var hashes=new HashSet<string>();
   using(var contact=poster.RenderOpen()){
    contact.DrawRectangle(Dye40("#281E28"),null,new Rect(0,0,1620,844));
    for(int k=0;k<8;k++){
     var design=new JacketDraft40{Template=k,Title=names[k],Artist="安格尔",Date="2026",Imprint=k!=7,Subtitle="月下书简   /   第 "+(k+1)+" 章",Palette=Leathers40[new[]{0,2,1,4,7,3,1,6}[k]].Name};
     var final=Plate40(design,k==7?photo:null);
     var output=await Task.Run(()=>StoreCover40(design,photo,final,k==7,default));
     var saved=ReadPhoto40(output);
     ok(saved.PixelWidth==1600&&saved.PixelHeight==1600&&hashes.Add(Fingerprint30(output,default)),"1600 像素 PNG · "+Prints40[k]);
     if(k==7)ok(File.Exists(design.Picture)&&design.Picture!=originalArt&&Under30(LibraryDir30,design.Picture),"自选底图在书房另存副本");
     data.Items[k].Jacket40=design;data.Items[k].Cover=output;
     contact.DrawImage(saved,new Rect(20+k%4*400,20+k/4*406,380,380));
    }
   }
   var proof=new RenderTargetBitmap(1620,844,96,96,PixelFormats.Pbgra32);proof.Render(poster);proof.Freeze();
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(proof));
   using(var f=File.Create(Path.Combine(root,"40-八款封面.png")))png.Save(f);
   bool denied=false;
   try{EncodeJacket40(photo,originalArt,default);}catch(IOException){denied=true;}
   ok(denied&&before.SequenceEqual(File.ReadAllBytes(originalArt)),"导出拒绝覆盖原图");
   string cancel=Path.Combine(area,"cancel.png");denied=false;
   try{EncodeJacket40(photo,cancel,new CancellationToken(true));}catch(OperationCanceledException){denied=true;}
   ok(denied&&!File.Exists(cancel),"取消输出不留成品");
   string wav=Path.Combine(area,"silent.wav");using(var writer=new WaveFileWriter(wav,new WaveFormat(44100,16,1)))writer.Write(new byte[44100*2*5],0,44100*2*5);
   first.Audio=wav;
   OpenStacks40();await Capture("藏书室");
   ok(Controls<Border>(StacksRoot40).Any(n=>n.ToolTip?.ToString()?.Contains("夜航书简")==true),"书脊渲染与悬浮提示");
   Click("▶  试听");await Task.Delay(130);
   ok(Find("■  停止").IsEnabled,"藏书室静音试听与停止入口");Click("■  停止");
   Click("编目");await Capture("作品编目");Click("保存编目");await Task.Delay(140);
   var prev=first.Cover;EditCover40(first);await Task.Delay(200);Click("JacketTemplate40_4");
   await Capture("封面工坊");Click("取消");await Task.Delay(150);
   ok(prev==first.Cover&&first.Jacket40.Template==0,"取消编辑不改变封面");
   EditCover40(first);await Task.Delay(100);Click("JacketTemplate40_4");Click("SaveJacket40");
   for(int i=0;i<180&&copyJob!=null;i++)await Task.Delay(55);
   ok(first.Cover!=prev&&File.Exists(first.Cover)&&File.Exists(prev)&&first.Jacket40.Template==4,"保存新封面并保留历史图片");
   var back=ReadData30(library);
   ok(back.Stacks40.Count==2&&back.Stacks40[0].Projects.Contains(first.ProjectId)&&back.Items[0].Jacket40.Template==4&&back.Items[1].SeriesNo40==2,"书架、编目与编辑状态重启可读");
   night=false;Paint();Width=940;Height=640;OpenStacks40();await Capture("藏书室小窗");
   ok(original.SequenceEqual(File.ReadAllBytes(first.FileName))&&before.SequenceEqual(File.ReadAllBytes(originalArt)),"工程与用户图片逐字节保持不变");
  }finally{
   stacks40?.StopPreview();stacks40=null;StacksRoot40.Children.Clear();delay.Stop();
   data=old;selected=previous;library=path;lastIndex30=stamp;modified=dirty;stackOwner40=previousOwner;place40=previousPlace;
   Width=width;Height=height;night=dark;Paint();UpdateMotion();HomePage(null,null);if(pending)delay.Start();
  }
 }
}
#endif
