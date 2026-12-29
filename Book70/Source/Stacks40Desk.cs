// 藏书室主视图。左列固定入口与自定义架，中间按窗口宽度分页，右列保持当前作品可操作。
// 操作均以 ProjectId 为准。下架只断开关联，不改动工程本体、收藏标记或别的书架。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
namespace Angel;
public partial class Study {
 const string DragVolume40="Angel.Study.Stacks40.ProjectId";
 sealed class StackDesk40 {
  readonly Study host;
  readonly ShelfData book;
  readonly StackPlace40 place;
  readonly StackPanel nav=new(),detail=new();
  readonly Grid shelves=new(){Background=Brushes.Transparent,ClipToBounds=true};
  readonly TextBlock section=PText("",15,"ink",true),counter=PText("",12,"sub");
  readonly Button previous,next;
  readonly TextBox query;
  readonly Dictionary<TrackFile,Border> selected=new();
  TrackFile[] items=[];
  TrackFile focus;
  int slots=8;
  bool dragging;
  WaveOutEvent player;
  WaveStream stream;
  Button audition;
  public DockPanel View {get;}=new();
  StackShelf40 custom=>place.Mode=="书架"?book.Stacks40.FirstOrDefault(x=>x.Id==place.Value):null;
  public StackDesk40(Study study,StackPlace40 here){
   host=study;book=host.data;place=here;
   var top=new DockPanel{Margin=new Thickness(0,6,0,13)};
   DockPanel.SetDock(top,Dock.Top);View.Children.Add(top);
   var heading=PText("藏书室",24,"ink",true);heading.Margin=new Thickness(0,0,23,0);top.Children.Add(heading);
   query=PEditor(place.Query);query.Width=159;query.ToolTip="搜索作品、作者、专辑、系列或合作方";
   System.Windows.Automation.AutomationProperties.SetName(query,"搜索藏书");
   PRight(top,PButton("清空",()=>query.Clear(),"link"));PRight(top,query);PRight(top,PText("搜索",12,"sub"));
   var filters=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};top.Children.Add(filters);
   foreach(var by in new[]{"年份","风格","专辑","系列","更多"}){
    var b=PButton(by+"  ▾",null);b.Margin=new Thickness(0,1,6,1);filters.Children.Add(b);
    b.Click+=(_,_)=>{
     if(by=="更多")host.Menu(b,GroupTabs40.Skip(4),v=>FilterMenu(b,v));
     else FilterMenu(b,by);
    };
   }
   query.TextChanged+=(_,_)=>{place.Query=query.Text;place.Page=0;Reload();};
   // 使用固定宽侧栏与剩余宽度的书柜，窗口变小时只减少每层书数，不缩小文字。
   var layout=new Grid();
   layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(145)});
   layout.ColumnDefinitions.Add(new ColumnDefinition());
   layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(219)});
   View.Children.Add(layout);
   var left=PCard(new ScrollViewer{Content=nav,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},7);
   layout.Children.Add(left);
   var right=PCard(new ScrollViewer{Content=detail,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},12);
   Grid.SetColumn(right,2);layout.Children.Add(right);
   var middle=new DockPanel{Margin=new Thickness(13,0,13,0)};
   Grid.SetColumn(middle,1);layout.Children.Add(middle);
   var strip=new DockPanel{Margin=new Thickness(1,0,1,9)};DockPanel.SetDock(strip,Dock.Top);middle.Children.Add(strip);
   next=PButton("›",()=>Turn(1));previous=PButton("‹",()=>Turn(-1));
   next.ToolTip="下一页";previous.ToolTip="上一页";
   PRight(strip,next);PRight(strip,counter);PRight(strip,previous);strip.Children.Add(section);
   if(host.Shows50("immersive")){
    var enter=PButton("沉浸书架",host.Immersive50,"link");enter.ToolTip="整屏浏览作品与唱片，Esc 返回";
    DockPanel.SetDock(enter,Dock.Right);strip.Children.Insert(strip.Children.Count-1,enter);
   }
   var note=PText("双击书脊进入档案    ·    拖到左侧收录    ·    滚轮翻页",12,"sub");
   note.Margin=new Thickness(3,8,0,0);DockPanel.SetDock(note,Dock.Bottom);middle.Children.Add(note);
   var cabinet=PCard(shelves,4,"border");cabinet.ClipToBounds=true;middle.Children.Add(cabinet);
   shelves.SizeChanged+=(_,_)=>Render();
   shelves.PreviewMouseWheel+=(_,e)=>{e.Handled=true;Turn(e.Delta>0?-1:1);};
   // 隐藏与移出可视树都要释放输出设备，避免切去留声室后两个播放器同时出声。
   View.IsVisibleChanged+=(_,_)=>{if(!View.IsVisible)StopPreview();};
   View.Unloaded+=(_,_)=>StopPreview();
   Reload();
  }
  void FilterMenu(Button b,string by){
   var groups=book.Items.GroupBy(x=>CollectionKey40(x,by),StringComparer.OrdinalIgnoreCase);
   var list=by=="年份"?groups.OrderByDescending(g=>g.Key).ToArray():groups.OrderBy(g=>g.Key).ToArray();
   if(list.Length==0){host.Say("请先从工程库添加作品。");return;}
   var names=list.Select(g=>g.Key+"   ·   "+g.Count()).ToArray();
   host.Menu(b,names,text=>Switch(by,list[Array.IndexOf(names,text)].Key));
  }
  void Switch(string mode,string value=""){
   place.Mode=mode;place.Value=value;place.Page=0;place.Selected="";
   if(query.Text!="")query.Clear();else Reload();
  }
  void Reload(){
   items=ShelfQuery40(book,place.Mode,place.Value,place.Query).ToArray();
   DrawNav();
   string title=custom?.Name??(place.Value==""?place.Mode:place.Mode+"  /  "+place.Value);
   section.Text=title+"   ·   "+items.Length;section.ToolTip=title;
   Render();
  }
  void Turn(int delta){
   if(place.Page+delta<0||(place.Page+delta)*slots>=items.Length)return;
   place.Page+=delta;place.Selected="";Render();
  }
  void DrawNav(){
   nav.Children.Clear();
   void Heading(string text){
    var h=PText(text,12,"sub",true);h.Margin=new Thickness(10,10,0,8);nav.Children.Add(h);
   }
   Heading("馆藏");
   Button Tab(string name,int count,bool active,Action select){
    var b=PButton("",select);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    b.Padding=new Thickness(9,9,8,9);b.Margin=new Thickness(0,0,0,3);
    b.ToolTip=name;b.SetResourceReference(Control.BackgroundProperty,active?"selected":"panel");
    var line=new DockPanel();PRight(line,PText(count.ToString(),11,active?"coral":"sub"));
    line.Children.Add(PText(name,13,active?"coral":"ink",active));b.Content=line;
    System.Windows.Automation.AutomationProperties.SetName(b,name);nav.Children.Add(b);return b;
   }
   foreach(var tab in StackTabs40){
    int count=tab switch{
     "收藏"=>book.Items.Count(x=>x.Pinned),"合作"=>book.Items.Count(Collaboration40),
     "已完成"=>book.Items.Count(x=>x.Finished30),"未完成"=>book.Items.Count(x=>!x.Finished30),_=>book.Items.Count
    };
    Tab(tab,count,place.Mode==tab,()=>Switch(tab));
   }
   Heading("我的书架");
   var newShelf=PButton("＋ 新建书架",()=>NameShelf(null));newShelf.Margin=new Thickness(0,0,0,6);nav.Children.Add(newShelf);
   EnableDrop(newShelf,null);
   foreach(var s in book.Stacks40){
    var b=Tab(s.Name,s.Projects.Count,custom==s,()=>Switch("书架",s.Id));
    b.ToolTip=s.Name+"\n拖入收录。右键可重命名或撤下书架。";
    b.PreviewMouseRightButtonDown+=(_,e)=>{e.Handled=true;Manage(b,s);};
    EnableDrop(b,s);
   }
   if(custom is StackShelf40 current){
    var manage=PButton("管理此架",null,"link");manage.Click+=(_,_)=>Manage(manage,current);
    nav.Children.Add(manage);
   }
  }
  void Manage(Button anchor,StackShelf40 s){
   host.Menu(anchor,["重命名","撤下书架"],v=>{
    if(v=="重命名")NameShelf(s);
    else host.Dialog("撤下「"+s.Name+"」","只移除这一个书架。工程库、其他书架和磁盘文件都保留。","","撤下书架",()=>{
     book.Stacks40.Remove(s);host.Save();
     if(place.Mode=="书架"&&place.Value==s.Id)Switch("全部作品");else DrawNav();
    });
   });
  }
  void NameShelf(StackShelf40 s,TrackFile[] initial=null){
   host.Dialog(s==null?"新建书架":"重命名书架",initial==null?"同一部作品可以同时放在多个书架。":"创建后同时收录 "+initial.Length+" 部作品。","","确定",()=>{
    var name=host.SheetInput.Text.Trim();
    if(name==""||book.Stacks40.Any(o=>o!=s&&eq(o.Name,name))){host.Say("书架名称为空或已经存在。");return;}
    if(s==null)book.Stacks40.Add(s=new());
    s.Name=name;
    foreach(var x in initial??[])SetShelf40(book,s,x,true);
    host.Save();Reload();host.Say("已保存书架「"+s.Name+"」。");
   },input:true);
   host.SheetInput.MaxLength=36;host.SheetInput.Text=s?.Name??"";host.SheetInput.SelectAll();
  }
  void EnableDrop(Button button,StackShelf40 shelf){
   button.AllowDrop=true;
   void Reset()=>button.SetResourceReference(Control.BackgroundProperty,shelf==null?"panel2":custom==shelf?"selected":"panel");
   button.PreviewDragOver+=(_,e)=>{
    e.Handled=true;
    e.Effects=e.Data.GetDataPresent(DragVolume40,false)||e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
    if(e.Effects!=DragDropEffects.None)button.SetResourceReference(Control.BackgroundProperty,"selected");
   };
   button.DragLeave+=(_,_)=>Reset();
   button.PreviewDrop+=(_,e)=>{
    e.Handled=true;Reset();
    var incoming=DropItems40(book,e.Data);
    if(incoming.Length==0){host.Say("只接收已在工程库中的作品。");return;}
    if(shelf==null){NameShelf(null,incoming);return;}
    int added=incoming.Count(x=>SetShelf40(book,shelf,x,true));
    if(added>0){host.Save();Reload();}
    host.Say(added==0?"该架已有这些作品。":$"已收录 {added} 部作品到「{shelf.Name}」。");
   };
  }
  void Render(){
   double w=shelves.ActualWidth,h=shelves.ActualHeight;
   if(w<150||h<180)return;
   int bands=Math.Clamp((int)(h/194),1,4);
   int columns=Math.Max(2,(int)((w-27)/46));
   int nextSlots=bands*columns;
   if(place.Selected!=""&&(nextSlots!=slots||focus==null)){
    // 编辑后排序可能已改变，或用户刚刚调整过窗口宽度。先恢复选中工程再计算所在页。
    int index=Array.FindIndex(items,x=>x.ProjectId==place.Selected);
    if(index>=0)place.Page=index/nextSlots;
   }
   slots=nextSlots;
   int pages=Math.Max(1,(items.Length+slots-1)/slots);
   place.Page=Math.Clamp(place.Page,0,pages-1);
   previous.IsEnabled=place.Page>0;next.IsEnabled=place.Page+1<pages;
   counter.Text=$"{place.Page+1} / {pages}";
   var visible=items.Skip(place.Page*slots).Take(slots).ToArray();
   var active=visible.FirstOrDefault(x=>x.ProjectId==place.Selected)??visible.FirstOrDefault();
   selected.Clear();shelves.Children.Clear();
   if(visible.Length==0){
    var prompt=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(15)};
    var label=PText(place.Query!=""?"未找到相关作品":"这一层还没有作品",17,"ink",true);
    label.HorizontalAlignment=HorizontalAlignment.Center;prompt.Children.Add(label);
    var action=book.Items.Count==0?PButton("从工程库添加",()=>host.ResetView()):PButton("浏览全部作品",()=>Switch("全部作品"));
    action.HorizontalAlignment=HorizontalAlignment.Center;action.Margin=new Thickness(0,16,0,0);prompt.Children.Add(action);
    shelves.Children.Add(PCard(prompt));Pick(null);return;
   }
   // 末页平均分到各层，避免只剩一本时出现一整列假装饰。高度随面板改变而按层计算。
   int per=(visible.Length+bands-1)/bands;
   var cell=h/bands;
   int indexOnPage=0;
   for(int band=0;band<bands;band++){
    var canvas=new Canvas{Height=cell,ClipToBounds=true,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,band*cell,0,0)};
    canvas.Background=new ImageBrush(Plank40(host.night,w,cell,place.Page*bands+band)){Stretch=Stretch.Fill};
    shelves.Children.Add(canvas);
    var lane=visible.Skip(band*per).Take(per).ToArray();
    double width=lane.Sum(x=>BookWidth40(x)+2);
    double left=Math.Max(10,Math.Min(39,(w-width)/2));
    foreach(var x in lane){
     int vol=place.Page*slots+(++indexOnPage);
     double bh=Math.Clamp(cell-48-(Seed40(x.Series40==""?x.ProjectId:x.Series40)%19),101,224);
     double bw=BookWidth40(x);
     var spine=Spine(x,vol,bw,bh);
     Canvas.SetLeft(spine,left);Canvas.SetTop(spine,cell-24-bh);canvas.Children.Add(spine);
     left+=bw+2;
    }
   }
   Pick(active);
  }
  Border Spine(TrackFile x,int vol,double w,double h){
   var bookCover=new Image{Source=BookFace40(x,vol,w,h),Stretch=Stretch.Fill};
   var shift=new TranslateTransform();
   var frame=new Border{Width=w,Height=h,Child=bookCover,RenderTransform=shift,Cursor=Cursors.Hand,Focusable=true,
     BorderThickness=new Thickness(0,0,0,2),Background=Brushes.Transparent,CornerRadius=new CornerRadius(3)};
   selected[x]=frame;
   string label=x.CardTitle30+"\n"+string.Join("   ·   ",new[]{x.Status,x.Pinned?"收藏":"",x.Album40,x.Series40,VolumeLabel40(x),StyleOf40(x)}.Where(v=>!string.IsNullOrWhiteSpace(v)))+"\n"+x.FileName;
   frame.ToolTip=label;ToolTipService.SetInitialShowDelay(frame,360);
   System.Windows.Automation.AutomationProperties.SetName(frame,label);
   void Animate(){
    bool over=frame.IsMouseOver||frame.IsKeyboardFocused;
    bool picked=focus==x;
    double value=over?-13:picked?-7:0;
    double current=shift.Y;
    shift.BeginAnimation(TranslateTransform.YProperty,null);shift.Y=value;
    if(host.data.Motion!="静止"&&Math.Abs(current-value)>.01)
     shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(current,value,TimeSpan.FromMilliseconds(host.full?190:85)){
      EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
   }
   frame.Tag=(Action)Animate;
   frame.MouseEnter+=(_,_)=>Animate();frame.MouseLeave+=(_,_)=>Animate();
   frame.GotKeyboardFocus+=(_,_)=>Animate();frame.LostKeyboardFocus+=(_,_)=>Animate();
   Point down=new();bool pressed=false;
   frame.MouseLeftButtonDown+=(_,e)=>{
    e.Handled=true;frame.Focus();Pick(x);
    if(e.ClickCount>=2){OpenVolume(x);return;}
    // 用不参与抽书动画的父容器测距，避免按住鼠标时因书本自身移动误判为拖动。
    down=e.GetPosition(shelves);pressed=true;frame.CaptureMouse();
   };
   frame.LostMouseCapture+=(_,_)=>pressed=false;
   frame.MouseLeftButtonUp+=(_,e)=>{pressed=false;frame.ReleaseMouseCapture();e.Handled=true;};
   frame.MouseMove+=(_,e)=>{
    if(!pressed||dragging||e.LeftButton!=MouseButtonState.Pressed||(e.GetPosition(shelves)-down).Length<9)return;
    pressed=false;frame.ReleaseMouseCapture();dragging=true;
    try{DragDrop.DoDragDrop(frame,new DataObject(DragVolume40,x.ProjectId),DragDropEffects.Copy);}
    finally{dragging=false;}
   };
   frame.KeyDown+=(_,e)=>{
    if(e.Key==Key.Space){Pick(x);e.Handled=true;}
    else if(e.Key==Key.Enter){OpenVolume(x);e.Handled=true;}
   };
   return frame;
  }
  void Pick(TrackFile x){
   if(focus!=x)StopPreview();
   focus=x;place.Selected=x?.ProjectId??"";
   foreach(var (entry,frame) in selected){
    frame.BorderBrush=entry==x?Dye40("#FFD89C"):Brushes.Transparent;
    ((Action)frame.Tag)();
   }
   DrawDetail();
  }
  void OpenVolume(TrackFile x){
   StopPreview();host.OpenDossier(x);
   if(host.full&&host.BoardRoot.Children.OfType<FrameworkElement>().FirstOrDefault() is FrameworkElement page){
    // 作用在档案页内容层，避免覆盖全局切页动画和窗口缩放。
    var fold=new ScaleTransform(1,1);page.RenderTransformOrigin=new Point(0,.5);page.RenderTransform=fold;
    fold.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(.88,1,TimeSpan.FromMilliseconds(270)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
   }
  }
  void DrawDetail(){
   detail.Children.Clear();var x=focus;
   if(x==null){
    var empty=PText("在全部作品中选一本，拖到自定义书架，或在这里选择「上架」。",13,"sub");
    empty.TextWrapping=TextWrapping.Wrap;detail.Children.Add(empty);return;
   }
   var art=new Border{Background=x.Jacket,CornerRadius=new CornerRadius(6),Width=184,Height=184,HorizontalAlignment=HorizontalAlignment.Center,Cursor=Cursors.Hand,ToolTip="设计封面"};
   art.MouseLeftButtonUp+=(_,_)=>host.EditCover40(x);detail.Children.Add(art);
   var title=PText(x.CardTitle30,17,"ink",true);title.Margin=new Thickness(0,12,0,5);title.ToolTip=x.FileName;detail.Children.Add(title);
   var mark=string.Join("   ·   ",new[]{YearOf40(x)>0?YearOf40(x).ToString():"",StyleOf40(x),x.Status}.Where(v=>v!=""));
   var sub=PText(mark,12,"sub");sub.ToolTip=mark;detail.Children.Add(sub);
   var line=First40(x.Album40,DomainOf40(x),"未编专辑");
   var sequence=First40(x.Series40,"未编系列")+"   "+VolumeLabel40(x);
   var meta=PText(line+"\n"+sequence,13,"ink");meta.Margin=new Thickness(0,9,0,9);meta.ToolTip=meta.Text;detail.Children.Add(meta);
   void Row(Button a,Button b){var g=PColumns(a,b);g.Margin=new Thickness(0,5,0,2);detail.Children.Add(g);}
   audition=PButton(player==null?"▶  试听":"■  停止",()=>Preview(x),"primary");
   Row(audition,PButton("作品档案",()=>OpenVolume(x)));
   Row(PButton("编目",()=>host.Catalog40(x)),PButton("封面",()=>host.EditCover40(x)));
   var pick=PButton("上架…",null);pick.Click+=(_,_)=>ChooseShelf(pick,x);
   Row(PButton(x.Pinned?"★ 收藏":"☆ 收藏",()=>{x.Pinned=!x.Pinned;host.Save();Reload();}),pick);
   Row(PButton("留声室",()=>host.ListenFrom(x)),PButton("工程库",()=>{host.ResetView();host.RefreshList(x);}));
   if(custom is StackShelf40 current){
    var remove=PButton("从此书架移出",()=>{if(SetShelf40(book,current,x,false)){host.Save();Reload();}},"link");
    detail.Children.Add(remove);
   }
  }
  void ChooseShelf(Button b,TrackFile x){
   var names=book.Stacks40.Select(s=>(s.Projects.Contains(x.ProjectId)?"✓  ":"＋  ")+s.Name).ToList();
   names.Insert(0,"新建书架…");
   host.Menu(b,names,v=>{
    int ix=names.IndexOf(v)-1;
    if(ix<0){NameShelf(null,[x]);return;}
    var s=book.Stacks40[ix];bool add=!s.Projects.Contains(x.ProjectId);
    if(SetShelf40(book,s,x,add)){host.Save();Reload();host.Say((add?"已收录到":"已移出")+s.Name);}
   });
  }
  // 仅在按下试听后读取音频，沿用书房的音量与本地解码器。停止时先解除对象引用，
  // 这样上一首延迟到达的 PlaybackStopped 不会关闭下一次试听。
  void Preview(TrackFile x){
   if(player!=null){StopPreview();return;}
   try{
    string path=AudioPath(x);
    if(string.IsNullOrEmpty(path)||!LocalPath(path)||!IsAudio(path)||!File.Exists(path)){
     host.Say("没有本地试听。请在作品档案的「档案与试听」中关联导出。");return;
    }
    stream=Decode(path);
    var mix=new VolumeSampleProvider(stream.ToSampleProvider()){Volume=(float)book.Volume};
    var current=player=new WaveOutEvent{DesiredLatency=120};current.Init(new SampleToWaveProvider16(mix));
    current.PlaybackStopped+=(_,e)=>host.Dispatcher.BeginInvoke(new Action(()=>{
     if(player!=current)return;
     StopPreview();if(e.Exception!=null)host.Say("试听中断 · "+e.Exception.Message);
    }));
    current.Play();host.Pose("playing");audition.Content="■  停止";host.Say("正在试听  "+Path.GetFileName(path));
   }catch(Exception ex){StopPreview();host.Say("无法试听 · "+ex.GetBaseException().Message);}
  }
  public void StopPreview(){
   var old=player;player=null;
   if(old!=null&&host.activePage==host.StacksRoot40&&host.pose=="playing")host.Pose(host.restPose);
   try{old?.Dispose();}catch{/* 拔出声卡时仍然释放底层文件句柄。 */}
   stream?.Dispose();stream=null;
   if(audition!=null)audition.Content="▶  试听";
  }
 }
 static TrackFile[] DropItems40(ShelfData library,IDataObject payload){
  // 文件拖入仅匹配库中绝对路径，不隐式添加外部工程；不会按照同名文件或剪贴板文字猜测。
  if(payload.GetData(DragVolume40,false) is string id)return library.Items.Where(x=>x.ProjectId==id).Take(1).ToArray();
  if(payload.GetData(DataFormats.FileDrop) is not string[] paths)return [];
  var lookup=paths.Where(p=>!string.IsNullOrEmpty(p)).ToHashSet(StringComparer.OrdinalIgnoreCase);
  return library.Items.Where(x=>lookup.Contains(x.FileName)).ToArray();
 }
}
