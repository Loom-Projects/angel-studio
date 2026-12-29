// 彼岸书房留声室。播放管线、队列与主界面。持久层和对照操作分别在 Listen40*.cs。
// 一次进页创建一个会话。离页同时撤销扫描、峰值解码和播放，旧回调不能改写新会话。
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using ShapePath=System.Windows.Shapes.Path;
namespace Angel;

public partial class Study {
 ListeningRoom30 room30;
 void ListenPage(object sender,RoutedEventArgs e)=>ListenFrom(null);
 void ListenFrom(TrackFile item)=>OpenListen40(item,false);
 void LeaveListen30(){
  room30?.Dispose();room30=null;
 }

 // 每次拉取音频时同时推进两份解码器，仅输出所选轨，绝不混音。
 // 共用 44.1 kHz 立体声时钟。用户设定偏移后只读共同区间，不补静音，不猜测延迟。
 // 循环在解码器内按帧拼接，避免 UI 刷新定时器造成几十毫秒误差或重开设备造成间隙。
 sealed class PairReader30:ISampleProvider,IDisposable {
  const int Rate=44100;
  public WaveFormat WaveFormat {get;}=WaveFormat.CreateIeeeFloatWaveFormat(Rate,2);
  readonly WaveStream primary,reference;
  ISampleProvider a,b;
  volatile bool alternate;
  public bool Alternate {get=>alternate;set=>alternate=value&&b!=null;}
  float[] other=[];
  long frames;
  readonly double baseA,baseB;
  readonly long inFrame,outFrame;
  public volatile float GainA=1,GainB=1;
  public volatile bool Mono;
  public double Position=>Interlocked.Read(ref frames)/(double)Rate;
  static ISampleProvider Prepare(WaveStream source,double start){
   if(start>0||source.Position>0)source.CurrentTime=TimeSpan.FromSeconds(start);
   ISampleProvider lane=source.ToSampleProvider();
   if(lane.WaveFormat.Channels==1)lane=new MonoToStereoSampleProvider(lane);
   if(lane.WaveFormat.Channels!=2)throw new IOException("请选择单声道或立体声导出。");
   if(lane.WaveFormat.SampleRate!=Rate)lane=new WdlResamplingSampleProvider(lane,Rate);
   return lane;
  }
  public PairReader30(string first,string second,double seconds,double shift=0,double begin=0,double end=0){
   try{
    baseA=second==null?0:Math.Max(0,-shift);baseB=Math.Max(0,shift);
    inFrame=(long)Math.Round(Rate*Math.Max(0,begin));
    outFrame=end-begin>=.1?(long)Math.Round(Rate*end):0;
    primary=Decode(first);
    if(second!=null)reference=Decode(second);
    Reset((long)Math.Round(Math.Max(0,seconds)*Rate));
   }catch{Dispose();throw;}
  }
  void Reset(long at){
   Interlocked.Exchange(ref frames,at);
   a=Prepare(primary,baseA+at/(double)Rate);
   if(reference!=null)b=Prepare(reference,baseB+at/(double)Rate);
  }
  // 某些压缩格式每次只返回部分请求。补满当前块后再比较长度，避免两个解码器逐渐漂移。
  static int Fill(ISampleProvider lane,float[] buffer,int offset,int count){
   int sum=0;
   while(sum<count){
    int n=lane.Read(buffer,offset+sum,count-sum);
    if(n<=0)break;
    sum+=n;
   }
   return sum;
  }
  public int Read(float[] buffer,int offset,int count){
   count-=count%2;
   int written=0;
   while(written<count){
    if(outFrame>0&&frames>=outFrame)Reset(inFrame);
    int request=outFrame>0?(int)Math.Min(count-written,(outFrame-frames)*2):count-written;
    int n=Fill(a,buffer,offset,request);
    bool useB=alternate;
    if(b!=null&&n>0){
     if(other.Length<n)other=new float[n];
     n=Math.Min(n,Fill(b,other,0,n));
     if(useB)Array.Copy(other,0,buffer,offset,n);
    }
    if(n==0)break;
    if(Mono)for(int i=0;i+1<n;i+=2)buffer[offset+i]=buffer[offset+i+1]=(buffer[offset+i]+buffer[offset+i+1])*.5f;
    float gain=useB?GainB:GainA;
    if(gain!=1)for(int i=0;i<n;i++)buffer[offset+i]*=gain;
    Interlocked.Add(ref frames,n/2);
    offset+=n;written+=n;
    if(n<request)break;
   }
   return written;
  }
  public void Dispose(){primary?.Dispose();reference?.Dispose();}
 }

 // 同一录音可以出现在两个工程中，因此队列按工程而非音频文件去重。
 // 仅拖入的文件临时展示，参加持久操作后才登记到文件表。收藏始终绑定工程库里的作品。
 sealed record ListenTrack30(TrackFile Item,string Audio,bool Local=false,string VersionId=""){
  public string Key=>(Local?"f:":"p:")+Item.ProjectId+(VersionId==""?"":"@"+VersionId);
  public string Name=>Item.Title;
  public bool Stale=>!Local&&ExportStale30(Item,Audio);
 }
 // 虚拟化队列只实例化当前可见的行，数千首试听文件也不会同时解码数千张封面。
 sealed class SongList30:ListBox {
  public Func<ListenTrack30,FrameworkElement> MakeRow;
  protected override void PrepareContainerForItemOverride(DependencyObject element,object item){
   base.PrepareContainerForItemOverride(element,item);
   if(element is ListBoxItem row&&item is ListenTrack30 track){
    row.Content=MakeRow(track);
    System.Windows.Automation.AutomationProperties.SetName(row,track.Name);
   }
  }
  protected override void ClearContainerForItemOverride(DependencyObject element,object item){
   if(element is ListBoxItem row)row.ClearValue(ContentControl.ContentProperty);
   base.ClearContainerForItemOverride(element,item);
  }
 }

 sealed partial class ListeningRoom30:IDisposable {
  readonly Study owner;
  readonly Grid rootView;
  readonly CancellationTokenSource lifetime=new();
  CancellationTokenSource loading;
  readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(85)};
  readonly List<ListenTrack30> all=new();
  readonly SongList30 queue=new();
  readonly TextBox query=new(){Padding=new Thickness(10,6,10,6)};
  readonly Border art=new(){CornerRadius=new CornerRadius(12),MinHeight=78,MaxHeight=355,ClipToBounds=true};
  readonly TextBlock name=Text30("选择一份导出",21,true), subtitle=Text30("工程库中可试听的作品会显示在右侧",12,false,"sub");
  readonly TextBlock clock=Text30("0:00",12,false,"sub"), total=Text30("0:00",12,false,"sub");
  readonly TextBlock count=Text30("正在查找导出…",13,false,"sub"), msg=Text30("",12,false,"sub");
  readonly ShapePath mutedPath=new(){Stretch=Stretch.Fill,Opacity=.33,IsHitTestVisible=false};
  readonly ShapePath progressPath=new(){Stretch=Stretch.Fill,IsHitTestVisible=false};
  readonly Grid envelope=new(){Height=45,Background=Brushes.Transparent,Cursor=Cursors.Hand,ClipToBounds=true};
  Button pause,previous,next,mode,star,pickA,pickB,removeB,open,create;
  bool switchB,ready,refreshing,dead;
  int playMode;
  static readonly string[] modeLabels={"顺序播放","随机播放","单曲循环","列表循环"};
  public ListenTrack30 A {get;private set;}
  public ListenTrack30 B {get;private set;}
  public bool Ready=>ready;
  public int QueueSize=>all.Count;
  public bool IsB=>switchB;
#if DEBUG
  // 仅暴露只读观测值。自动化测试通过正式的 Toggle/SelectLane 入口驱动。
  public bool DevicePlaying30=>Playing;
  public double Time30=>start;
  public void TestPinAndSearch30(string text){Pin();SwitchList("收藏");query.Text=text;}
  public int VisibleSongs30=>queue.Items.Count;
  public void TestSelectRow30(int index)=>queue.SelectedIndex=index;
  public void TestQueueAction30(int index,string action)=>QueueAction(all[index],action);
  public ListenTrack30 TestTrack30(int index)=>all[index];
#endif
  double start,span,aLength,bLength;
  double[] aPeaks,bPeaks;
  WaveOutEvent output;
  PairReader30 reader;
  VolumeSampleProvider volume;
  bool Playing=>output?.PlaybackState==PlaybackState.Playing;
  public ListeningRoom30(Study app){
   owner=app;rootView=app.ListenRoot;listId=State.Current;
   Build();
   timer.Tick+=Tick;
   owner.PreviewKeyDown+=OnKeys;
   owner.Closed+=OnClose;
   rootView.PreviewDrop+=Drop;
   rootView.PreviewDragOver+=Drag;
  }
  static TextBlock Text30(string caption,int size,bool bold=false,string color="ink"){
   var t=new TextBlock{Text=caption,FontSize=size,FontWeight=bold?FontWeights.DemiBold:FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis};
   t.SetResourceReference(TextBlock.ForegroundProperty,color);return t;
  }
  static Button Button30(string caption,Action action,string style="",string tip=null){
   var b=new Button{Content=caption,ToolTip=tip??caption,Padding=new Thickness(11,8,11,8),FontSize=13};
   if(style!="")b.SetResourceReference(FrameworkElement.StyleProperty,style);
   b.Click+=(_,e)=>{e.Handled=true;action();};
   return b;
  }
  static Button Glyph30(string glyph,string name,Action act,bool primary=false){
   var b=Button30(glyph,act,primary?"primary":"link",name);
   b.FontFamily=new FontFamily("Segoe MDL2 Assets");b.FontSize=primary?19:16;
   System.Windows.Automation.AutomationProperties.SetName(b,name);
   return b;
  }
  static void Place(Panel parent,FrameworkElement child,int row=0,int col=0,Thickness? inset=null){
   Grid.SetRow(child,row);Grid.SetColumn(child,col);if(inset.HasValue)child.Margin=inset.Value;parent.Children.Add(child);
  }
  static Border Card(UIElement child,Thickness pad){
   var panel=new Border{Child=child,Padding=pad};panel.SetResourceReference(FrameworkElement.StyleProperty,"panelCard");return panel;
  }
  static Grid Rows(params double[] weights){
   var g=new Grid();
   foreach(var w in weights)g.RowDefinitions.Add(new RowDefinition{Height=w==0?GridLength.Auto:new GridLength(w,GridUnitType.Star)});
   return g;
  }
  static void DockAdd(DockPanel panel,UIElement child,Dock side){
   DockPanel.SetDock(child,side);panel.Children.Add(child);
  }
  void Build(){
   rootView.Children.Clear();
   var shell=Rows(0,1);Place(rootView,shell);
   var heading=new DockPanel{Margin=new Thickness(0,0,0,14)};
   var file=Button30("＋ 音频",()=>PickFiles(false),"","从本地追加试听文件，不导入工程库");
   DockAdd(heading,file,Dock.Right);
   Header40(heading);
   var mini=Button30("迷你",OpenMini45,"link","独立迷你播放器");mini.Margin=new Thickness(0,0,6,0);DockAdd(heading,mini,Dock.Right);
   var h=Text30("留声室",25,true);h.Margin=new Thickness(0,0,19,0);
   DockAdd(heading,h,Dock.Left);
   heading.Children.Add(count);Place(shell,heading);
   var body=new Grid();Place(shell,body,1);
   body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(58,GridUnitType.Star),MinWidth=365});
   body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(16)});
   body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(42,GridUnitType.Star),MinWidth=240});

   var record=Rows(1,0,0,0,0,0,0,0);
   Place(body,Card(record,new Thickness(20,18,20,15)));
   // 封面是左栏唯一弹性区，紧凑窗口也保留完整进度条、A/B 和传输操作。
   art.SetResourceReference(Border.BackgroundProperty,"panel2");Place(record,art);
   var title=new DockPanel();
   star=Glyph30("\uE734","收藏当前工程",Pin);DockAdd(title,star,Dock.Right);
   title.Children.Add(name);Place(record,title,1,0,new Thickness(0,10,0,0));
   Place(record,subtitle,2,0,new Thickness(0,0,0,8));
   var versions=new Grid();
   versions.ColumnDefinitions.Add(new ColumnDefinition());versions.ColumnDefinitions.Add(new ColumnDefinition());
   versions.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
   pickA=Button30("A    当前导出",()=>SelectVisible(false));pickB=Button30("B    选择对照",()=>{if(B==null)PickFiles(true);else SelectVisible(true);});
   removeB=Button30("×",()=>{_=Compare(null);},"link","结束对照，恢复完整 A 轨");
   Place(versions,pickA,0,0,new Thickness(0,0,4,0));Place(versions,pickB,0,1,new Thickness(4,0,0,0));Place(versions,removeB,0,2);
   Place(record,versions,3);
   mutedPath.SetResourceReference(ShapePath.FillProperty,"sub");progressPath.SetResourceReference(ShapePath.FillProperty,"coral");
   envelope.Children.Add(mutedPath);envelope.Children.Add(progressPath);
   BindWave40();
   Place(record,envelope,4,0,new Thickness(0,13,0,0));
   var time=new DockPanel();DockAdd(time,clock,Dock.Left);DockAdd(time,total,Dock.Right);
   msg.HorizontalAlignment=HorizontalAlignment.Center;msg.Margin=new Thickness(4,0,4,0);time.Children.Add(msg);Place(record,time,5,0,new Thickness(0,4,0,5));

   var transport=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
   previous=Glyph30("\uE892","上一首",()=>Step(-1));pause=Glyph30("\uE768","播放 / 暂停",Toggle,true);next=Glyph30("\uE893","下一首",()=>Step(1));
   pause.Width=53;pause.Height=41;pause.Margin=new Thickness(17,0,17,0);
   foreach(var b in new[]{previous,pause,next})transport.Children.Add(b);
   Place(record,transport,6);
   var footer=new DockPanel();mode=Button30(modeLabels[0]+" ▾",Modes,"link");
   DockAdd(footer,mode,Dock.Left);
   var loud=new Slider{Minimum=0,Maximum=1,Width=86,Value=Math.Clamp(owner.data.Volume,0,1),VerticalAlignment=VerticalAlignment.Center,ToolTip="试听音量"};
   loud.ValueChanged+=(_,_)=>{
    owner.data.Volume=loud.Value;owner.Volume.Value=loud.Value;
    if(volume!=null)volume.Volume=(float)loud.Value;owner.Save();
   };
   DockAdd(footer,loud,Dock.Right);
   var speaker=Text30("\uE767",14,false,"sub");speaker.FontFamily=new FontFamily("Segoe MDL2 Assets");speaker.HorizontalAlignment=HorizontalAlignment.Right;speaker.Margin=new Thickness(0,0,9,0);
   footer.Children.Add(speaker);Place(record,footer,7,0,new Thickness(0,8,0,0));

   var side=Side40(body);
   Wire50(heading,body);
   var search=new Grid();
   var hint=Text30("搜索作品或导出文件",13,false,"sub");hint.Margin=new Thickness(11,0,0,0);hint.IsHitTestVisible=false;
   query.TextChanged+=(_,_)=>{hint.Visibility=query.Text.Length==0?Visibility.Visible:Visibility.Collapsed;Filter();};
   search.Children.Add(query);search.Children.Add(hint);Place(side,search,1,0,new Thickness(0,4,0,9));
   queue.MakeRow=Row;queue.BorderThickness=new Thickness(0);queue.Background=Brushes.Transparent;
   queue.SetResourceReference(Control.ForegroundProperty,"ink");
   ScrollViewer.SetHorizontalScrollBarVisibility(queue,ScrollBarVisibility.Disabled);
   VirtualizingStackPanel.SetIsVirtualizing(queue,true);VirtualizingStackPanel.SetVirtualizationMode(queue,VirtualizationMode.Recycling);
   queue.SelectionChanged+=(_,_)=>{
    if(!refreshing&&queue.SelectedItem is ListenTrack30 row&&row!=A)_=Load(row,null,Playing,0);
   };
   queue.MouseDoubleClick+=(_,e)=>{
    if(e.OriginalSource is DependencyObject hit&&ItemsControl.ContainerFromElement(queue,hit) is ListBoxItem&&queue.SelectedItem is ListenTrack30 row){
     if(row==A&&ready){if(!Playing)Toggle();}else _=Load(row,null,true,0);
    }
   };
   Place(side,queue,2);Place(side,listHint,2);
   var links=new Grid();
   links.ColumnDefinitions.Add(new ColumnDefinition());links.ColumnDefinitions.Add(new ColumnDefinition());
   open=Button30("查看档案",()=>{if(A?.Local==false)owner.GoTo(A.Item);});
   create=Button30("继续创作",()=>{if(A?.Local==false)owner.Start(A.Item,null,false);},"primary");
   Place(links,open,0,0,new Thickness(0,0,4,0));Place(links,create,0,1,new Thickness(4,0,0,0));
   Place(side,links,3,0,new Thickness(0,12,0,0));UpdateControls();
  }

  FrameworkElement Row(ListenTrack30 song){
   var row=new DockPanel{Margin=new Thickness(6,10,4,10),ToolTip=song.Audio};
   var compare=Button30(song==B?"● B":"B",()=>{_=Compare(song);},"link","以同一播放时间与当前作品对照");
   compare.IsEnabled=song!=A&&A!=null;compare.Padding=new Thickness(8,6,8,6);compare.FontWeight=FontWeights.DemiBold;
   compare.SetResourceReference(Control.ForegroundProperty,song==B?"coral":"sub");
   // 预览事件避免右键只想整理队列时，列表先改变选择并打断正在播放的音频。
   row.PreviewMouseRightButtonDown+=(_,e)=>{
    e.Handled=true;
    string remove=ActiveList==null?"移出队列":"从列表移出";
    string[] options=song==A?["重新试听","加入播放列表…",remove]:["下一首播放","设为 B 轨","加入播放列表…","移到队首",remove];
    owner.Menu(compare,options,key=>{if(key=="加入播放列表…")AddMenu40(compare,song);else QueueAction(song,key);});
   };
   DockAdd(row,compare,Dock.Right);
   var cover=new Border{Width=41,Height=41,CornerRadius=new CornerRadius(5),Background=song.Item.Jacket,Margin=new Thickness(0,0,11,0)};
   DockAdd(row,cover,Dock.Left);
   var caption=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   var text=Text30((song.Item.Pinned?"★  ":"")+song.Name,14,true,song==A?"coral":"ink");
   caption.Children.Add(text);
   string suffix=Path.GetExtension(song.Audio).TrimStart('.').ToUpperInvariant();
   var meta=Text30(suffix+"   /   "+(song.Local?"本地试听":song.Item.Group!=""?song.Item.Group:song.Item.Status),12,false,"sub");
   meta.Margin=new Thickness(0,4,0,0);caption.Children.Add(meta);row.Children.Add(caption);
   return row;
  }

  // 工程库查找导出在后台进行，不加载效果器。手动添加的文件在扫描结束后仍保留。
  public async void Populate(TrackFile focus,bool play,string recent,double seconds,string desiredPath,ListenNote note){
   missing45=focus;
   locate45=note;
   var snapshot=owner.data.Items.OrderByDescending(x=>x.Recent).ThenByDescending(x=>x.Modified).ToArray();
   var local=State.Files.ToArray();
   var ct=lifetime.Token;
   owner.Say("双击播放    ·    右键整理队列    ·    选 B 对照，A / B 切换    ·    空格暂停");
   try{
    var available=await Task.Run(()=>{
     List<ListenTrack30> tracks=new();
     // 从全局检索跳转时，冷启动还没有强摘要。先在后台核对目标，不能短暂把首选音频当成批注所在版本。
     if(note!=null&&!string.IsNullOrEmpty(note.Fingerprint50)&&Online45(note.PathName)&&
        CachedHash50(note.PathName,Revision50(note.PathName))==""){
      try{AudioHash50(note.PathName,ct);}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){}
     }
     foreach(var item in snapshot){
      ct.ThrowIfCancellationRequested();
      try{
       string audio=AudioPath(item);
       if(File.Exists(audio)&&IsAudio(audio))tracks.Add(new(item,audio));
      }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException){}
     }
     foreach(var file in local){
      ct.ThrowIfCancellationRequested();
      try{
       if(Path.IsPathFullyQualified(file.Path)&&!file.Path.StartsWith(@"\\")&&IsAudio(file.Path)&&File.Exists(file.Path))
        tracks.Add(LocalTrack(file.Path,file.Id));
      }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException){}
     }
     return tracks;
    },ct);
    if(dead||ct.IsCancellationRequested)return;
    var seen=all.Select(t=>t.Key).ToHashSet();all.AddRange(available.Where(t=>seen.Add(t.Key)));
    bool targeted=focus!=null||recent!=null;
    if(targeted)listId="";
    Filter();
    if(recent?.Contains('@')==true){
     var token=recent.Split('@');var item=snapshot.FirstOrDefault(x=>"p:"+x.ProjectId==token[0]);
     var saved=item?.ReviewVersions45.FirstOrDefault(v=>v.Id==token[1]);
     if(saved!=null&&saved.Stamp==PrintStamp(saved.PathName))all.Add(new(item,saved.PathName,false,saved.Id));
    }
    var first=targeted?all.FirstOrDefault(t=>t.Item==focus||t.Key==recent):Tracks40().FirstOrDefault();
    if(!string.IsNullOrWhiteSpace(desiredPath)&&focus!=null)first=Online45(desiredPath)?Version45(focus,desiredPath):null;
    if(locate45!=null&&focus!=null&&CurrentNote45(locate45)){
     if(panel==3)ShowPanel(1);
     first=Version45(focus,locate45.PathName);seconds=locate45.Time;
    }
    if(!string.IsNullOrEmpty(Album50)){
     first=AlbumQueue50().FirstOrDefault();play=true;
     if(first==null)owner.Say("这张专辑暂时没有在线整曲。");
    }
    if(first!=null&&A==null)await Load(first,null,play,seconds);
    if(dead)return;
    if(A==null){
     EmptyRoom();
     if(targeted){
      name.Text=focus?.Title??"上次试听的音频不在线";
      subtitle.Text="没有可用的试听文件，请在档案关联导出。";
      owner.Say(subtitle.Text);
     }else if(all.Count>0)owner.Say("这份播放列表暂无在线音频。可以切回全部试听。");
     if(targeted&&focus!=null)ShowPanel(3);
    }
    UpdateControls();
   }catch(OperationCanceledException){}catch(Exception ex){if(!dead)owner.Say("查找试听文件失败  "+ex.Message);}
  }
  void EmptyRoom(){
   name.Text="把作品带到留声室";
   subtitle.Text="拖入 WAV、FLAC 或 MP3，也可以在工程档案关联导出。";
   var invitation=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
   var icon=Text30("\uE8D6",34,false,"coral");icon.FontFamily=new FontFamily("Segoe MDL2 Assets");icon.HorizontalAlignment=HorizontalAlignment.Center;
   invitation.Children.Add(icon);
   var title=Text30("从本地选择音频",14,true);title.Margin=new Thickness(0,9,0,0);invitation.Children.Add(title);
   art.SetResourceReference(Border.BackgroundProperty,"panel2");
   art.Child=invitation;art.Cursor=Cursors.Hand;invitation.MouseLeftButtonUp+=(_,_)=>PickFiles(false);
  }
  // 自建播放列表持久保存顺序。动态列表不会因为整理临时队列而修改工程资料。
  void QueueAction(ListenTrack30 song,string action){
   int index=all.IndexOf(song);
   if(index<0||dead)return;
   if(action=="重新试听"){_=Load(song,null,true,0);return;}
   if(action=="设为 B 轨"){_=Compare(song);return;}
   if(action=="从列表移出"){RemoveFromList(song);return;}
   if(ActiveList!=null){OrderList(song,action=="下一首播放");return;}
   all.RemoveAt(index);
   if(action=="下一首播放"){
    all.Insert(all.IndexOf(A)+1,song);
    // 该指令承诺下一曲，不能让用户误以为随机或单曲循环时还会照常排序。
    if(playMode is 1 or 2){playMode=0;mode.Content=modeLabels[0]+" ▾";}
   }else if(action=="移到队首")all.Insert(0,song);
   else if(song==A){
    if(all.Count>0){_=Load(all[Math.Min(index,all.Count-1)],null,Playing,0);return;}
    loading?.Cancel();Release();A=B=null;ready=false;start=span=0;msg.Text="";
    mutedPath.Data=progressPath.Data=null;Clock();EmptyRoom();
   }else if(song==B){_=Compare(null);return;}
   Filter();UpdateControls();
  }
  static ListenTrack30 LocalTrack(string path,string id=null)=>new(new TrackFile{FileName=path,Audio=path,Status="本地试听",ProjectId=id??Guid.NewGuid().ToString("N")},path,true);
  void Drag(object s,DragEventArgs e){
   if(e.Data.GetDataPresent(DataFormats.FileDrop)){e.Handled=true;e.Effects=DragDropEffects.Copy;}
  }
  void Drop(object s,DragEventArgs e){
   if(e.Data.GetData(DataFormats.FileDrop) is not string[] paths)return;
   e.Handled=true;AddFiles(paths,false);
  }
  void PickFiles(bool asReference){
   if(Masked45){owner.Say("请先揭晓版本。");return;}
   var choose=new OpenFileDialog{Title=asReference?"选择 B 轨对照音频":"添加到本次播放队列",Multiselect=!asReference,Filter="本地音频|*.wav;*.flac;*.mp3"};
   if(choose.ShowDialog(owner)==true)AddFiles(choose.FileNames,asReference);
  }
  void AddFiles(string[] paths,bool asReference){
   if(Masked45){owner.Say("盲听期间不会加入新文件，请先揭晓版本。");return;}
   ListenTrack30 first=null;
   foreach(var path in paths.Where(p=>IsAudio(p)&&File.Exists(p))){
    var entry=all.FirstOrDefault(t=>eq(t.Audio,path));
    if(entry==null){entry=LocalTrack(path,State.Files.FirstOrDefault(f=>eq(f.Path,path))?.Id);all.Add(entry);}
    if(!asReference&&ActiveList!=null)AddToList(ActiveList,entry);
    first??=entry;
   }
   if(first==null){owner.Say("仅支持本机 WAV、FLAC 或 MP3。");return;}
   if(!asReference&&ActiveList==null)listId="";
   query.Clear();Filter();
   if(asReference&&A!=null)_=Compare(first);
   else _=Load(first,null,false,0);
  }
  public void FromAttachment(string path)=>AddFiles([path],false);
  void Filter(){
   refreshing=true;
   try{
    var result=Tracks40();
    queue.ItemsSource=result;
    queue.SelectedItem=A;
    listButton.Content=Ellipsis((Album50??CurrentName)+"    ▾");listButton.ToolTip=Album50??CurrentName;
    listHint.Visibility=result.Count==0?Visibility.Visible:Visibility.Collapsed;
    listHint.Text=query.Text!=""?"没有符合条件的作品":ActiveList==null?"暂无可试听作品":"右键作品加入本列表\n也可以直接拖入音频";
    count.Text=result.Count==all.Count?all.Count+" 份试听":result.Count+" / "+all.Count+" 份试听";
   }finally{refreshing=false;}
  }
  // 搜索只影响浏览与下一首的候选；当前音频在输入时继续。B 轨不被混入单文件播放序列。
  public static ListenTrack30 Adjacent(ListenTrack30[] items,ListenTrack30 current,int direction,int mode,bool automatic){
   if(items.Length==0)return null;
   int i=Array.IndexOf(items,current);
   if(automatic&&mode==2&&i>=0)return current;
   if(mode==1&&items.Length>1){
    int n=Random.Shared.Next(items.Length-(i>=0?1:0));
    return items[i>=0&&n>=i?n+1:n];
   }
   if(automatic&&mode==0&&i==items.Length-1)return null;
   return items[i<0?0:(i+direction+items.Length)%items.Length];
  }
  void Step(int direction,bool automatic=false){
   // 盲听到末尾时不能自动切入队列中未入选的作品，否则投票对象与实际所听会不一致。
   if(Masked45){if(automatic&&playMode==2)Toggle();else owner.Say("盲听结束，可切换版本或揭晓。");return;}
   var choice=Adjacent(queue.Items.Cast<ListenTrack30>().ToArray(),A,direction,playMode,automatic);
   if(choice==null){owner.Say(automatic?"本次试听结束。":"当前筛选没有可播放的文件。");return;}
   _=Load(choice,null,true,0);
  }
  void Modes()=>owner.Menu(mode,modeLabels,v=>{playMode=Array.IndexOf(modeLabels,v);mode.Content=v+" ▾";});
  void Pin(){
   if(A==null||A.Local)return;
   A.Item.Pinned=!A.Item.Pinned;owner.Save();Filter();UpdateControls();
  }
  static object Ellipsis(string label)=>new TextBlock{Text=label,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
  void UpdateControls(){
   bool track=A!=null,project=track&&!A.Local;
   previous.IsEnabled=next.IsEnabled=all.Count>0&&!Masked45;pause.IsEnabled=ready;
   pause.Content=Playing?"\uE769":"\uE768";
   star.IsEnabled=project;star.Content=project&&A.Item.Pinned?"\uE735":"\uE734";
   star.SetResourceReference(Control.ForegroundProperty,project&&A.Item.Pinned?"gold":"sub");
   open.IsEnabled=project;create.IsEnabled=project&&File.Exists(A.Item.FileName);
   pickA.IsEnabled=ready;pickB.IsEnabled=ready;removeB.Visibility=B==null?Visibility.Collapsed:Visibility.Visible;
   pickA.Content=Ellipsis(A==null?"A    主试听":"A    "+Path.GetFileName(A.Audio));pickA.ToolTip=A?.Audio;
   pickB.Content=Ellipsis(B==null?"B    选择对照":"B    "+Path.GetFileName(B.Audio));pickB.ToolTip=B?.Audio??"载入另一份导出，在相同时间点切换试听";
   foreach(var b in new[]{pickA,pickB}){
    bool live=track&&(b==pickB)==ShownB;
    b.SetResourceReference(Control.BackgroundProperty,live?"selected":"panel2");
    b.SetResourceReference(Control.ForegroundProperty,live?"coral":"ink");
    b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   }
   Controls40();
   UpdateMini45();
  }
  // 加载或替换 B 时，保留绝对时间与播放状态。B 无效不能让本来可用的 A 丢失。
  public Task Compare(ListenTrack30 second){
   if(A==null)return Task.CompletedTask;
   if(second!=null&&eq(A.Audio,second.Audio)){owner.Say("A 和 B 指向同一份音频，请选择另一份导出。");return Task.CompletedTask;}
   return Load(A,second,Playing,start+BaseA);
  }
  public async Task Load(ListenTrack30 first,ListenTrack30 second,bool autoplay,double seconds){
   if(dead)return;
   CancelTools50();
   RememberPosition();ResetEditor45();ClearPair40();CancelMeter45();
   loading?.Cancel();loading?.Dispose();loading=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
   var ct=loading.Token;
   Release();
   A=first;B=second;switchB=second!=null;ready=false;start=span=0;
   mutedPath.Data=progressPath.Data=null;msg.Text="正在读取波形…";
   name.Text=A.Name;name.ToolTip=A.Audio;subtitle.Text=Path.GetFileName(A.Audio);
   art.Child=null;art.Cursor=Cursors.Arrow;art.Background=A.Item.Jacket;
   Filter();if(queue.SelectedItem!=null)queue.ScrollIntoView(queue.SelectedItem);
   UpdateControls();Clock();RefreshPanel40();
   try{
    var serial=++requestId45;
    var ah=await Task.Run(()=>ReadHead45(first.Audio,ct),ct);
    ct.ThrowIfCancellationRequested();aLength=ah.seconds;stampA45=ah.stamp;revisionA50=ah.revision;
    originA45=first.Local?0:PrintStart45(first.Item,first.Audio);
    if(second!=null){
     var bh=await Task.Run(()=>ReadHead45(second.Audio,ct),ct);
     ct.ThrowIfCancellationRequested();bLength=bh.seconds;stampB45=bh.stamp;revisionB50=bh.revision;
     originB45=second.Local?0:PrintStart45(second.Item,second.Audio);
    }else{originB45=0;stampB45="";revisionB50="";}
    if(!ValidSources45())throw new IOException("版本已变化，请重新载入。");
    // 波形在另一个请求里分段发布。试听可以直接从目标秒数开始，不需要等完整文件扫描。
    aPeaks=bPeaks=[0];bool covered=LoadPair40(seconds);
    ready=true;TrackSelection50(first,second);SelectLane(switchB);
    if(!covered){msg.Text="该工程时间不在版本内";owner.Say("目标工程时间未被此版覆盖，已暂停试听。");}
    else{
     if(!Masked45)owner.Say("点击波形定位    ·    M 记录复听点    ·    按住 Shift 拖动设置循环");
     if(autoplay)Toggle();
    }
    _=ReadWaves45(first,second,serial,ct);
    _=WarmVersion50(first,second,serial,ct);
   }catch(OperationCanceledException){}
   catch(Exception ex){
    if(ct.IsCancellationRequested)return;
    if(blindMatrix45){
     // 文件在抽签后离线时，恢复上一层操作并中止本轮，不能卡在不可点击的盲听页。
     blindMatrix45=false;CloseMatrix45();ShowPanel(0);UpdateControls();
     owner.Say("盲听已中止，请重新选择在线版本。");return;
    }
    if(second!=null)await Load(first,null,false,seconds);
    else msg.Text="无法读取此文件";
    if(!dead)owner.Say("无法试听  "+ex.Message);
   }
  }
  public void SelectLane(bool chooseB){
   if(!ready||chooseB&&B==null)return;
   bool changed=switchB!=chooseB;switchB=chooseB;if(changed)CancelMeter45();
   if(changed)ResetEditor45();
   if(reader!=null)reader.Alternate=switchB;
   var lane=switchB?B:A;
   PaintTrace45();
   ShowLane45(lane);
  }
  void PaintTrace45(){
   var peaks=Masked45?aPeaks:switchB?bPeaks:aPeaks;
   double laneLength=Masked45?aLength:switchB?bLength:aLength;
   int from=Math.Clamp((int)(peaks.Length*(Masked45?BaseA:LaneBase)/laneLength),0,peaks.Length-1);
   int bars=Math.Clamp((int)Math.Ceiling(peaks.Length*span/laneLength),1,peaks.Length-from);
   double peak=Math.Max(.001,peaks.Skip(from).Take(bars).Max());
   var shape=new StreamGeometry();
   using(var path=shape.Open()){
    for(int i=0;i<bars;i++){
     double h=Math.Max(.85,22*Math.Sqrt(peaks[from+i]/peak));
     path.BeginFigure(new Point(i*4,23-h),true,true);
     path.LineTo(new Point(i*4+2.6,23-h),false,false);path.LineTo(new Point(i*4+2.6,23+h),false,false);path.LineTo(new Point(i*4,23+h),false,false);
    }
   }
   shape.Freeze();mutedPath.Data=progressPath.Data=shape;
  }
  void ShowLane45(ListenTrack30 lane){
   bool stale=lane.Stale;
   subtitle.Text=(stale?"导出可能已过期    ":"")+(lane.Local?"本地音频  /  ":lane.Item.GroupLabel+"  /  ")+Path.GetFileName(lane.Audio);
   subtitle.ToolTip=(stale?"工程在该导出之后有更新。\n":"")+lane.Audio;
   subtitle.SetResourceReference(TextBlock.ForegroundProperty,stale?"gold":"sub");
   msg.Text=B==null?"点击波形定位":(ShownB?"B":"A")+"   /   "+(blind?"盲听":matched?"已匹配音量":"同步试听 · 共同区间");
   msg.ToolTip=B==null?"点击队列里的 B 进行同时段对照":"两份导出只播放共同区间，可在对照页调整 B 的偏移。";
   if(Playing)RememberPlayback();
   Clock();UpdateControls();RenderMarks();RefreshPanel40();
  }
  static string Stamp(double seconds){
   var t=TimeSpan.FromSeconds(Math.Clamp(seconds,0,TimeSpan.MaxValue.TotalSeconds*.99));
   return t.TotalHours>=1?$"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}":$"{t.Minutes}:{t.Seconds:00}";
  }
  void Clock(){
   UpdateTime45();clock.Text=Stamp(start);total.Text=Stamp(span);
   progressPath.Clip=new RectangleGeometry(new Rect(0,0,Math.Clamp(start/Math.Max(.001,span),0,1)*envelope.ActualWidth,envelope.ActualHeight));
  }
  void Tick(object sender,EventArgs e){
   if(!Playing||reader==null)return;
   start=Math.Clamp(reader.Position,0,span);Clock();
  }
  public void SeekTo(double seconds){
   if(!ready)return;
   bool resume=Playing;
   if(Looping&&(seconds<loopFrom||seconds>=loopTo))ClearLoop40();
   // 重新定位必须清掉 WaveOut 的在途缓冲和两路重采样状态，避免播放上一位置的片段。
   Release();start=Math.Clamp(seconds,0,Math.Max(0,span-.01));Clock();RememberPosition();
   if(resume)Toggle();else UpdateControls();
  }
  public void Toggle(){
   if(!ready||dead)return;
   if(!ValidSources45()){Release();UpdateControls();owner.Say("音频已离线或被替换，请重新选择版本。");return;}
   try{
    if(output==null){
     reader=new PairReader30(A.Audio,B?.Audio,start,shift,loopFrom,loopTo){Alternate=switchB,Mono=mono45};
     RefreshGain50();
     volume=new VolumeSampleProvider(reader){Volume=(float)owner.data.Volume};
     var player=output=new WaveOutEvent{DesiredLatency=90,NumberOfBuffers=3};
     player.Init(new SampleToWaveProvider16(volume));
     player.PlaybackStopped+=(_,args)=>owner.Dispatcher.InvokeAsync(()=>{
      // 手动跳转、换曲或离页后也可能收到旧设备的回调。只接受同一代的自然结束。
      if(dead||output!=player)return;
      Release();start=0;Clock();UpdateControls();
      if(args.Exception!=null){owner.Say("试听中断  "+args.Exception.Message);return;}
      if(IsOfflinePath50(A?.Audio)){
       // 用户只授权了当前离线文件。播完不能续到无关的普通队列或下一个工程版本。
       if(playMode==2)Toggle();else owner.Say("离线副本试听结束。");return;
      }
      if(B!=null){
       if(playMode==2)Toggle();else owner.Say("对照试听已结束。");
      }else Step(1,true);
     });
    }
    if(Playing){output.Pause();timer.Stop();owner.Pose("pause");RememberPosition();}
    else{output.Play();timer.Start();owner.Pose("playing");RememberPlayback();}
   }catch(Exception ex){Release();owner.Say("无法播放  "+ex.Message);}
   UpdateControls();
  }
  void OnKeys(object s,KeyEventArgs e){
   if(dead||e.Handled||owner.Sheet.IsVisible||Keyboard.Modifiers!=ModifierKeys.None||Keyboard.FocusedElement is TextBox)return;
   if(e.Key==Key.Escape&&focus50)SetFocus50(false);
   else if(e.Key==Key.M&&!Masked45)MarkNow45();
   else if(e.Key==Key.Space)Toggle();
   else if(e.Key==Key.A)SelectVisible(false);
   else if(e.Key==Key.B)SelectVisible(true);
   else return;
   e.Handled=true;
  }
  void Release(){
   timer.Stop();var player=output;output=null;
   try{player?.Dispose();}catch(NAudio.MmException){}
   reader?.Dispose();reader=null;volume=null;
   if(!dead&&owner.pose=="playing")owner.Pose(owner.restPose);
  }
  void OnClose(object sender,EventArgs e)=>Dispose();
  public void Dispose(){
   if(dead)return;
   if(focus50)owner.ListenFocus50(false);
   RememberPosition();dead=true;lifetime.Cancel();loading?.Cancel();matching?.Cancel();
   CloseMini45();CancelTools50();CancelMeter45();CancelMatrix45();Release();loading?.Dispose();lifetime.Dispose();
   timer.Tick-=Tick;owner.PreviewKeyDown-=OnKeys;owner.Closed-=OnClose;
   rootView.PreviewDrop-=Drop;rootView.PreviewDragOver-=Drag;
   rootView.Children.Clear();
  }
 }
}
