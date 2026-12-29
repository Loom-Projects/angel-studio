// 3.0 灵感簿扩展。文字与链接只进入书房索引，外部图像、视频、音频默认仍指向源文件。
// 自录的哼唱在用户点击“保存为灵感”后才落盘。删除卡片或解除关联均保留附件本体。
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using NAudio.Wave;
namespace Angel;

public sealed partial class TrackFile {
 public string SourceIdeaId {get;set;}="";
}

public partial class Study {
 bool ideasReady30;
 static Button IdeaButton30(string caption,Action execute,string tip=null){
  var b=new Button{Content=caption,ToolTip=tip??caption,Padding=new Thickness(9,6,9,6),FontSize=13,Margin=new Thickness(0,0,5,0)};
  b.Click+=(_,e)=>{e.Handled=true;execute();};return b;
 }
 void SetupIdeas30(){
  if(ideasReady30)return;ideasReady30=true;
  // WPF 文本框会优先接收拖放。仅截获文件，普通的歌词拖拽和粘贴仍交给编辑器。
  Ideas.PreviewDragOver+=(_,e)=>{
   if(e.Data.GetDataPresent(DataFormats.FileDrop)){e.Effects=DragDropEffects.Copy;e.Handled=true;}
  };
  Ideas.PreviewDrop+=(_,e)=>{
   if(!Sheet.IsVisible&&e.Data.GetData(DataFormats.FileDrop) is string[] paths){
    e.Handled=true;DropIdea30(paths);
   }
  };
  // 默认右侧“记一笔”保持首选，补充动作不挤占左侧的标题。
  void Head(string caption,Action invoke,string tip){
   var button=IdeaButton30(caption,invoke,tip);
   DockPanel.SetDock(button,Dock.Right);button.Margin=new Thickness(0,1,9,1);
   IdeaHeader30.Children.Insert(1,button);
  }
  Head("哼唱快录",VoiceDialog30,"打开录音窗口，确认后才使用系统麦克风");
  Head("随机翻一页",RandomIdea30,"从所有灵感里随机翻一页");
  IdeaLinks30.Children.Add(IdeaButton30("＋ 参考链接",IdeaUrl30));
  var related=IdeaButton30("关联灵感",()=>{});
  related.Click+=(_,_)=>RelateMenu30(related);
  IdeaLinks30.Children.Add(related);
  IdeaLinks30.Children.Add(IdeaButton30("从音频新建",PickSound30,"也可直接把音频文件拖到灵感簿"));
 }
 void RandomIdea30(){
  var pool=data.Ideas.Where(x=>x!=idea).ToArray();
  if(pool.Length==0){
   if(data.Ideas.Count==0)Say("先写下一条灵感，或拖入录音吧。");
   else{JumpIdea30(data.Ideas[0]);Say("目前只有这一页。");}
   return;
  }
  JumpIdea30(pool[Random.Shared.Next(pool.Length)]);
 }
 void JumpIdea30(Idea target){
  if(activePage!=Ideas)IdeasPage(null,null);
  IdeaQuery.Clear();ListIdeas(target);
 }
 // 已有 2.x 工程按原路径兜底。新增工程使用 ID，即使迁移盘符也能找回来源。
 Idea SourceIdea30(TrackFile item)=>item==null?null:
  data.Ideas.FirstOrDefault(n=>item.SourceIdeaId!=""&&n.Id==item.SourceIdeaId)
  ??data.Ideas.FirstOrDefault(n=>n.Project!=""&&eq(n.Project,item.FileName));
 bool HasSourceIdea(TrackFile item)=>SourceIdea30(item)!=null;
 void OpenSourceIdea(TrackFile item){
  if(SourceIdea30(item) is Idea origin)JumpIdea30(origin);
  else Say("这份工程没有关联的灵感。");
 }
 void ShowLinkedProjects30(Idea page){
  var entries=data.Items.Where(t=>t.SourceIdeaId==page.Id||eq(t.FileName,page.Project)).ToList();
  if(entries.Count==0&&File.Exists(page.Project)&&AddFile(page.Project,true) is TrackFile imported){
   imported.SourceIdeaId=page.Id;entries.Add(imported);Save();
  }
  if(entries.Count==0){Say("该工程已离线，请在工程库重新定位。");return;}
  if(entries.Count==1){GoTo(entries[0]);return;}
  var names=entries.Select((x,i)=>$"{i+1}.  {x.Title}").ToArray();
  Menu(IdeaLink,names,choice=>GoTo(entries[Array.IndexOf(names,choice)]));
 }
 void RemoveIdea30(Idea page){
  foreach(var other in data.Ideas)other.RelatedIds.RemoveAll(id=>id==page.Id);
  foreach(var x in data.Items.Where(t=>t.SourceIdeaId==page.Id))x.SourceIdeaId="";
  data.Ideas.Remove(page);
 }
 void PickSound30(){
  var d=new Microsoft.Win32.OpenFileDialog{Title="用音频新建灵感",Multiselect=true,Filter="音频|*.wav;*.mp3;*.flac"};
  if(d.ShowDialog(this)==true)FromSounds30(d.FileNames);
 }
 // 拖入 N 份录音创建 N 页，以最后一份为当前页；混合附件保持原有添加到当前页的行为。
 void DropIdea30(string[] paths){
  if(paths.Length>0&&paths.All(IsAudio)&&!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))FromSounds30(paths);
  else AddAttachments(paths);
 }
 void FromSounds30(IEnumerable<string> files){
  Idea lastPage=null;int count=0;
  foreach(var file in files.Distinct(StringComparer.OrdinalIgnoreCase).Where(p=>File.Exists(p)&&IsAudio(p))){
   lastPage=new Idea{Title=Path.GetFileNameWithoutExtension(file),Files=[file]};
   data.Ideas.Add(lastPage);count++;
  }
  if(lastPage==null){Say("没有可用的本地音频。");return;}
  Save();JumpIdea30(lastPage);Say($"已新建 {count} 条灵感，点击附件旁的「试听」播放。");
 }
 void AttachPreview30(DockPanel row,string file){
  if(!File.Exists(file))return;
  bool audio=IsAudio(file);
  string[] movie={".mp4",".mov",".m4v",".mkv",".avi",".webm"};
  bool video=movie.Contains(Path.GetExtension(file),StringComparer.OrdinalIgnoreCase);
  if(!audio&&!video&&!IsArt(file))return;
  var launch=IdeaButton30(audio?"试听":video?"查看视频":"查看图片",()=>{
   if(!File.Exists(file)){Say("文件已离线。");return;}
   if(audio){ListenFrom(null);room30.FromAttachment(file);return;}
   // 只允许白名单内的本地图片/视频交给系统查看，其他类型保留“定位文件”入口。
   try{Process.Start(new ProcessStartInfo(file){UseShellExecute=true});}catch(Exception ex){Say(ex.Message);}
  });
  DockPanel.SetDock(launch,Dock.Right);row.Children.Add(launch);
 }
 // 书房不自动访问网页。只保存用户确认的 http(s) 地址，拒绝协议处理器、文件路径和含凭据的 URL。
 static bool TryIdeaUrl30(string text,out Uri url){
  return Uri.TryCreate(text.Trim(),UriKind.Absolute,out url)&&
   (url.Scheme==Uri.UriSchemeHttps||url.Scheme==Uri.UriSchemeHttp)&&url.Host.Length>0&&url.UserInfo=="";
 }
 void IdeaUrl30(){
  var page=idea;if(page==null)return;
  Dialog("关联参考链接","粘贴以 https:// 或 http:// 开头的网页地址。书房仅保存地址，不下载网页。","","添加",()=>{
   if(!TryIdeaUrl30(SheetInput.Text,out var url)){Say("请输入有效的网页地址。");return;}
   if(!page.Links.Contains(url.AbsoluteUri))page.Links.Add(url.AbsoluteUri);
   UpdateIdea();SelectIdea(null,null);
  },true);
  SheetInput.MaxLength=4096;
 }
 static void SetRelated30(Idea a,Idea b,bool add){
  if(a==b||a.Id==b.Id)return;
  a.RelatedIds.RemoveAll(x=>x==b.Id);b.RelatedIds.RemoveAll(x=>x==a.Id);
  if(add){a.RelatedIds.Add(b.Id);b.RelatedIds.Add(a.Id);}
 }
 void RelateMenu30(Button trigger){
  if(idea==null)return;
  var page=idea;
  var peers=data.Ideas.Where(x=>x!=page&&!page.RelatedIds.Contains(x.Id)).OrderByDescending(x=>x.Changed).ToList();
  if(peers.Count==0){Say("没有可关联的其他灵感。");return;}
  var labels=peers.Select((x,i)=>$"{i+1}.   {x.Label}").ToArray();
  Menu(trigger,labels,label=>{
   SetRelated30(page,peers[Array.IndexOf(labels,label)],true);
   UpdateIdea();SelectIdea(null,null);
  });
 }
 void RelatedRows30(){
  void Row(string caption,string detail,Action go,Action detach){
   var line=new DockPanel();
   var del=IdeaButton30("×",()=>{detach();UpdateIdea();SelectIdea(null,null);},"解除关联");
   del.SetResourceReference(StyleProperty,"link");DockPanel.SetDock(del,Dock.Right);line.Children.Add(del);
   var open=IdeaButton30(caption,go,detail);open.SetResourceReference(StyleProperty,"link");
   open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   open.Content=new TextBlock{Text=caption,TextTrimming=TextTrimming.CharacterEllipsis};
   line.Children.Add(open);Attachments.Children.Add(line);
  }
  var page=idea;
  foreach(var peer in data.Ideas.Where(x=>x!=page&&page.RelatedIds.Contains(x.Id)))
   Row("关联灵感    "+peer.Label,peer.Label,()=>JumpIdea30(peer),()=>SetRelated30(page,peer,false));
  foreach(string link in page.Links){
   bool valid=TryIdeaUrl30(link,out var uri);
   Row(valid?"↗    "+uri.Host+"   "+uri.PathAndQuery:"无效网址",link,()=>{
    if(!valid){Say("链接无效，请移除后重新添加。");return;}
    try{Process.Start(new ProcessStartInfo(uri.AbsoluteUri){UseShellExecute=true});}catch(Exception e){Say(e.Message);}
   },()=>page.Links.Remove(link));
  }
 }

 // 快录只在独立窗口内运行。录制阶段用内存缓冲，满三分钟自动停下，离开不会后台录音。
 // 格式固定为 44.1 kHz 单声道 16 位 PCM，让测试可直接传入静音字节，不访问真实麦克风。
 static readonly WaveFormat voiceFormat30=new(44100,16,1);
 static string StoreVoice30(byte[] pcm){
  if(pcm.Length==0||pcm.Length%voiceFormat30.BlockAlign!=0||pcm.Length>180L*voiceFormat30.AverageBytesPerSecond)
   throw new IOException("录音长度无效，请重新录制。");
  string folder=Path.Combine(root,"Library","Voice");
  Directory.CreateDirectory(folder);
  string path=Path.Combine(folder,"哼唱 "+DateTime.Now.ToString("yyyyMMdd HHmmss")+"-"+Guid.NewGuid().ToString("N")[..6]+".wav");
  using(var stream=File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
  using(var wav=new WaveFileWriter(stream,voiceFormat30))wav.Write(pcm,0,pcm.Length);
  return path;
 }
 void VoiceDialog30(){
  var viewer=new Window{Title="彼岸书房　哼唱快录",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,
   SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,Width=Math.Min(455,ActualWidth-20),
   ShowInTaskbar=false,Background=(Brush)Resources["panel"],Foreground=(Brush)Resources["ink"],FontFamily=FontFamily};
  var stacked=new StackPanel{Margin=new Thickness(24)};viewer.Content=stacked;
  var state=new TextBlock{Text="点击开始录音才会使用系统默认麦克风。最多录制 3 分钟，可随时停止。",TextWrapping=TextWrapping.Wrap,FontSize=14,LineHeight=23};
  var clock=new TextBlock{Text="00:00",FontFamily=new FontFamily("Consolas"),FontSize=40,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,16,0,16)};
  var bar=new ProgressBar{Maximum=1,Height=5,Foreground=(Brush)Resources["coral"],Background=(Brush)Resources["panel2"],BorderThickness=new Thickness(0)};
  var buttons=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,22,0,0)};
  foreach(var control in new FrameworkElement[]{state,clock,bar,buttons})stacked.Children.Add(control);
  using var raw=new MemoryStream();
  WaveInEvent mic=null;
  bool requested=false,saved=false,closed=false;
  const int limitSeconds=180;
  int maxBytes=voiceFormat30.AverageBytesPerSecond*limitSeconds;
  int Size(){lock(raw)return (int)raw.Length;}
  Button rec=null,store=null;
  void Refresh(){
   var size=Size();
   clock.Text=TimeSpan.FromSeconds(size/(double)voiceFormat30.AverageBytesPerSecond).ToString(@"mm\:ss");
   bar.Value=size/(double)maxBytes;
   store.IsEnabled=mic==null&&size>0;
   rec.IsEnabled=!requested;
   rec.Content=mic!=null?"停止录音":size==0?"开始录音":"重新录制";
  }
  void Stop(){
   if(requested||mic==null)return;
   requested=true;Refresh();
   try{mic.StopRecording();}
   catch(Exception ex){requested=false;Refresh();state.Text=ex.Message;}
  }
  void Start(){
   if(mic!=null){Stop();return;}
   if(Size()>0&&MessageBox.Show(viewer,"丢弃尚未保存的录音并重新录制？","哼唱快录",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   try{
    // WAVE_MAPPER (-1) 跟随 Windows 首选输入，避免硬编码设备列表中的第一块声卡。
    var input=mic=new WaveInEvent{DeviceNumber=-1,WaveFormat=voiceFormat30,BufferMilliseconds=90};
    lock(raw){raw.SetLength(0);raw.Position=0;}
    input.DataAvailable+=(_,e)=>{
     // 驱动回调在工作线程。写入临界区只处理字节，窗口生命周期由 Dispatcher 管理。
     lock(raw){
      if(closed||input!=mic)return;
      int n=Math.Min(e.BytesRecorded,maxBytes-(int)raw.Length);
      if(n>0)raw.Write(e.Buffer,0,n);
     }
     Dispatcher.InvokeAsync(()=>{if(!closed&&mic==input){Refresh();if(Size()>=maxBytes)Stop();}});
    };
    input.RecordingStopped+=(_,e)=>Dispatcher.InvokeAsync(()=>{
     if(closed||mic!=input)return;
     mic=null;requested=false;input.Dispose();Refresh();
    Pose("pause");
    state.Text=e.Exception==null?"录制已停止。保存后可在新灵感的附件中试听。":"录制中断  "+e.Exception.Message;
    });
    state.Text="录音中，点击停止后可保存为灵感。";input.StartRecording();Refresh();Pose("rec");
   }catch(Exception e){mic?.Dispose();mic=null;requested=false;Refresh();state.Text="无法启动录音，请检查麦克风和系统权限。\n"+e.Message;}
  }
  rec=IdeaButton30("开始录音",Start);
  store=IdeaButton30("保存为灵感",()=>{
   try{
    byte[] pcm;lock(raw)pcm=raw.ToArray();
    var file=StoreVoice30(pcm);
    FromSounds30([file]);saved=true;viewer.Close();
   }catch(Exception ex){state.Text="保存失败  "+ex.Message;}
  });
  var cancel=IdeaButton30("取消",()=>viewer.Close());
  foreach(var b in new[]{cancel,rec,store}){
   b.Style=(Style)Resources[b==store?"primary":typeof(Button)];
   b.Background=(Brush)Resources[b==store?"accent_d":"panel2"];b.Foreground=b==store?Brushes.White:(Brush)Resources["ink"];
   buttons.Children.Add(b);
  }
  viewer.Closing+=(_,e)=>{
   if(!saved&&(mic!=null||Size()>0)&&MessageBox.Show(viewer,"退出快录并丢弃未保存的录音？","哼唱快录",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)e.Cancel=true;
  };
  try{Refresh();viewer.ShowDialog();}
  finally{
   lock(raw)closed=true;
   try{mic?.Dispose();}catch(NAudio.MmException){}
   Pose(restPose);
  }
 }
}
