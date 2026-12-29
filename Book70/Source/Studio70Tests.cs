#if DEBUG
// 只在本轮全新 Book70 调试沙盒运行。生成空轨、静音量噪声、孤立打击乐事件和可选的无声测试色视频。
// 不访问旧书房、摄像头、麦克风、网络或用户工程。BOOK70_STUDIO_VIDEO=1 额外要求系统 FFmpeg 和 H.264 解码器。
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Angel;
public partial class Study{
 async Task TestStudio70(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-",StringComparison.OrdinalIgnoreCase))throw new IOException("请使用独立 Book70 调试版。");
  await WaitUntil(()=>worker30==null&&copyJob==null,"等待上轮任务完成");
  string folder=Directory.CreateDirectory(Path.Combine(root,"Studio70-"+Guid.NewGuid().ToString("N"))).FullName;
  var old=data;var previous=library;var oldStamp=lastIndex30;var oldSelection=selected;var dirty=modified;var dim=night;
  var oldWidth=Width;var oldHeight=Height;var pending=delay.IsEnabled;
  delay.Stop();db45?.Dispose();db45=null;baseline45=null;ResetRoute45();
  async Task Capture(string name){delay.Stop();await Task.Delay(260);UpdateLayout();Shot("70-"+name);}
  const string template="<REAPER_PROJECT 0.1\n  TEMPO 108 4 4\n  <TRACK\n   NAME \"Violet\"\n  >\n>\n";
  try{
   library=Path.Combine(folder,"Library","projects.json");lastIndex30=default;
   selected=null;modified=false;Width=1296;Height=847;night=true;
   data=new(){Guided45=true,Motion="静止",Volume=0,Paused30=true,Theme="night"};SetOwner45();Paint();UpdateMotion();
   var titles=new[]{"雪线以北","半岛来信","回声之书","归鸟","潮间","小夜灯","旧琴房","夏日书简","日记残页","咖啡时间","静水","琥珀","花与雪","候鸟","白塔","南风","航行","蓝花楹","彼岸","壁炉旁"};
   int number=0;
   foreach(string name in titles){
    var f=Path.Combine(folder,name+".rpp");File.WriteAllText(f,template);File.SetLastWriteTime(f,DateTime.Now.AddDays(-number-1));
    var work=new TrackFile{FileName=f,Pinned=number%4==0,Album40=number<6?"琉璃海":"温室",Status=number%2==0?"已完成":"制作中",
     Spine40=Leathers40[number%Leathers40.Length].Name};
    work.Refresh();data.Items.Add(work);number++;
   }
   var first=data.Items[0];data.Journal40.Add(new(DateTime.Now.AddMinutes(-12),"完成",first.ProjectId,first.Title));
   data.Ideas.Add(new(){Title="黄昏的玻璃海",Text="测试中的私密正文"});
   HomePage(null,null);await homeWork301;delay.Stop();UpdateLayout();
   Room60();UpdateLayout();ok(roomTargets60.Count==10&&IsRoom60,"五间房共用原书房入口");
   var keys=data.Items.Select(t=>t.ProjectId).ToArray();
   for(int i=0;i<Studios70.Length;i++){
    string name=Studios70[i];night=i!=2;data.Scene45.Season=i switch{1=>"夏",2=>"秋",3=>"冬",_=>"春"};Paint();
    data.Labels60=i==0;data.RoomHints70=false;SetRoom70(name);ApplyDisplay70(Display70 with{Object=Keepsakes70[i%Keepsakes70.Length]});
    ok(Display70.Room==name&&roomTargets60.All(b=>b.IsVisible)&&boardRoom60!=null&&air60.Children.Count==0,"切换与静止档 · "+name);
    if(i==0){offsetRoom70=18;DrawRoom60();ok(GatherRoom60(first,DateTime.Now).Books.Length==2,"书柜能翻到尾页");offsetRoom70=0;DrawRoom60();}
    await Capture(name);
   }
   ok(ActivityName50()!="跟随工作"||restPose=="listening","录音室使用听歌原画但不启动播放器");
   ok(keys.SequenceEqual(data.Items.Select(t=>t.ProjectId)),"陈列书架不改变工程标识和顺序");
   SetRoom70(Studios70[0]);ok(Display70.Object==Keepsakes70[0]&&data.Galleries70.Count==5,"房间陈列偏好相互独立");
   ApplyDisplay70(Display70 with{Shelf="专辑",Album="琉璃海",CoverId=first.ProjectId,Object="水晶雪景"});
   ok(GatherRoom60(first,DateTime.Now).Books.Length==6&&FilterBooks70(data,new(){Shelf="我的收藏"}).Count()==5&&
    FilterBooks70(data,new(){Shelf="已完成"}).Count()==10,"专辑、完稿与收藏的可选陈列");
   Width=940;Height=640;await Capture("藏品与封面");Width=1296;Height=847;
   FocusScene45(true);data.Motion="完整";UpdateMotion();
   ok(MovingRoom60&&frontStudio70.Children.Count>0&&air60.Children.Count>0,"前后景独立的灯影、天气和帘边动效");
   FocusScene45(false);ok(air60.Children.Count==0&&frontStudio70.Children.Count==0,"失焦同时释放两个动效层");
   data.RoomWeather70=false;FocusScene45(true);ok(air60.Children.Count+frontStudio70.Children.Count==0,"手动关闭氛围时无装饰循环");
   data.Motion="静止";UpdateMotion();data.RoomWeather70=true;
   // 生成独立的非音乐测试文件，检查本地只读预览和设备归还。测试文件不会进入正式安装包。
   string wav=Path.Combine(folder,"海风  ·  现场录音.wav"),midi=Path.Combine(folder,"节奏标记.mid"),pic=Path.Combine(folder,"美术设定.png");
   using(var stream=new NAudio.Wave.WaveFileWriter(wav,new NAudio.Wave.WaveFormat(24000,16,1))){
    var random=new Random(70);for(int i=0;i<96000;i++)stream.WriteSample((float)((random.NextDouble()-.5)*(.3+.6*(i%12800)/12800d)));
   }
   File.WriteAllBytes(midi,[77,84,104,100,0,0,0,6,0,0,0,1,0,96,77,84,114,107,0,0,0,12,0,153,36,80,96,137,36,0,0,255,47,0]);
   File.Copy(Path.Combine(art,"card_home_night_1200x800.png"),pic);
   var hashes=new[]{wav,midi,pic}.ToDictionary(f=>f,f=>Fingerprint30(f,default));
   var palette=WallDesk60.Palette70(TrackFile.LoadArt(pic,196));ok(palette.Length>=3&&palette.All(c=>c[0]=='#'&&c.Length==7),"从图片提取去重调色板");
   var testRoll=WallDesk60.MidiPreview70(midi,default);
   ok(testRoll.Item1.IsFrozen&&testRoll.Item2.Contains("1 事件"),"标准 MIDI 原始 tick 生成可冻结卷帘图");
   bool rejected=false;try{WallDesk60.MidiPreview70(first.FileName,default);}catch(IOException){rejected=true;}
   ok(rejected,"跳过非 MIDI 内容");
   var videoCard=new Token60();ok(WallDesk60.ApplyMoment70(videoCard,"02:03.45")&&videoCard.Moment70==123.45&&
    !WallDesk60.ApplyMoment70(videoCard,"02:98")&&!WallDesk60.ApplyMoment70(videoCard,"NaN"),"视频时间点接受小数与分秒，拒绝非法值");
   var wall=new Board60{Name="琉璃海  /  第一幕"};data.Walls60.Add(wall);wallKey60=wall.Id;Wall60();UpdateLayout();var desk=wallDesk60;
   var seed=new Token60{Type="便签",Title="01   晚潮",Body="沿岸光线渐暗。\n让潮汐的声音进入画面。",Band="场景设计",X=47,Y=57};
   var colors=new Token60{Type="配色",Title="蓝黑色的海",Body=string.Join(" ",palette),X=307,Y=57,Band="场景设计"};
   var linked=new Token60{Type="工程",Title=first.Title,Source=first.ProjectId,X=575,Y=57};
   desk.Add(seed,true);desk.Add(colors,true);desk.Add(linked,true);
   Wire60(wall,seed,colors);Wire60(wall,colors,linked);
   desk.Files([pic,wav,midi],new Point(47,277));
   var a=wall.Cards[3];var b=wall.Cards[4];var c=wall.Cards[5];
   b.X=307;c.X=575;
   Wire60(wall,a,colors);Wire60(wall,b,c);Wire60(wall,c,linked);
   // 手绘折线不是 MIDI 或音频数据，仅展示两段关系之间的手写箭头。
   wall.Ink70.Add(new(2,[new(127,206),new(116,227),new(125,245),new(151,257),new(163,258),new(154,247),new(163,258),new(149,263)]));
   Wall60();UpdateLayout();desk=wallDesk60;
   await WaitUntil(()=>desk.PreviewCount70==2,"本地波形和钢琴卷帘图");
   ok(desk.PreviewCount70==2&&desk.SelectById70(seed.Id),"音频与 MIDI 卡片在当前墙内直接可见");
   ok(ActivityName50()!="跟随工作"||restPose=="writing","灵感墙进入书写状态");
   await Capture("灵感墙2.0");
   if(Environment.GetEnvironmentVariable("ANGEL_LISTEN_DEVICE_QA")=="1")
    ok(data.Volume==0&&desk.ExercisePlayer70(wav),"零增益直放卡片并释放输出与解码流");
   ok(desk.MoveSelection70(seed,new(-500,20),true)&&seed.X<0&&colors.X-seed.X==260,"向左扩展绘图边界，编组保持相对位置");
   seed.Locked70=true;ok(!desk.MoveSelection70(seed,new(10,0),true),"锁定组中任一卡片都不会挤乱原有布局");
   seed.Locked70=false;desk.MoveSelection70(seed,new(500,-20),true);
   desk.Shortcut70(Key.A);desk.Shortcut70(Key.D);
   ok(wall.Cards.Count==12&&wall.Lines.Count==10&&wall.Cards.Select(n=>n.Id).Distinct().Count()==12,"复制所选与内部连线产生独立编号");
   desk.Shortcut70(Key.Z);ok(wall.Cards.Count==6&&wall.Lines.Count==5,"撤销保留原始连线");
   desk.Shortcut70(Key.Y);ok(wall.Cards.Count==12,"重做复制");
   desk.Shortcut70(Key.Z);desk.Shortcut70(Key.A);desk.Group70("视觉参考");desk.Align70("等距排开");desk.Fit();UpdateLayout();
   ok(wall.Cards.All(n=>n.Band=="视觉参考")&&wall.Cards.Select(n=>n.Y).Distinct().Count()==1,"编组、等距、全景");
   var concept=WallDesk60.Draft70(wall,wall.Cards.Where(n=>n.Type!="工程").ToArray());
   ok(concept.Files.Count==3&&concept.Text.Contains("晚潮")&&!concept.Text.Contains(folder),"从选择建立全新开题草稿，备注不含原路径");
   var state=JsonSerializer.Deserialize<ShelfData>(JsonSerializer.SerializeToUtf8Bytes(data));NormalizeWalls60(state);
   ok(state.Walls60.Single().Ink70.Count==1&&state.Galleries70.Count==5&&state.Walls60.Single().Cards.Count==6,"墙面笔迹、编组与场景可持久化");
   // 视频测试只在明确指定的 QA 环境运行，不让发布版或无编解码器的机器依赖 FFmpeg。
   if(Environment.GetEnvironmentVariable("BOOK70_STUDIO_VIDEO")=="1"){
    string video=Path.Combine(folder,"镜头 01.mp4");
    var config=new ProcessStartInfo("ffmpeg"){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=folder};
    foreach(var arg in new[]{"-nostdin","-loglevel","error","-f","lavfi","-i","color=c=0x844451:s=320x180:d=2","-an","-vcodec","libx264","-pix_fmt","yuv420p",video})config.ArgumentList.Add(arg);
    using var process=Process.Start(config);await process.WaitForExitAsync();
    ok(process.ExitCode==0&&File.Exists(video),"无声视频测试夹具");
    // 视频夹具另外建墙，避免手工布局测试留下横向长排，保证截图不依赖原缩放。
    var movie=new Board60{Name="风景测试   /   分镜"};data.Walls60.Add(movie);wallKey60=movie.Id;
    movie.Cards.Add(new(){Title="01    天色渐暗",Body="远景，试片取样。",Band="过场",X=41,Y=66,Tint=2});
    movie.Cards.Add(new(){Type="视频",File=video,Title="01    镜头样色",Moment70=.5,Band="过场",X=331,Y=66,Tint=4});
    movie.Cards.Add(new(){Type="录音与参考",File=wav,Title="02    氛围声",X=626,Y=66,Tint=1});
    Wire60(movie,movie.Cards[0],movie.Cards[1]);Wire60(movie,movie.Cards[1],movie.Cards[2]);
    Wall60();UpdateLayout();desk=wallDesk60;
    await WaitUntil(()=>desk.VideoCount70==1,"静音取出视频时间点");
    ok(desk.VideoCount70==1,"WPF 读取本地视频帧");await Capture("视频时间点");
   }
   var stale=desk;HomePage(null,null);await homeWork301;ok(!stale.Shortcut70(Key.D),"离开墙后不截获全局快捷键");
   ok(hashes.All(h=>Fingerprint30(h.Key,default)==h.Value)&&data.Items.All(t=>File.ReadAllText(t.FileName)==template),"浏览、取色、编组和复核不更改原工程与素材");
  }finally{
   delay.Stop();DismissMenu();db45?.Dispose();db45=null;baseline45=null;data=old;selected=oldSelection;library=previous;lastIndex30=oldStamp;
   modified=dirty;Width=oldWidth;Height=oldHeight;night=dim;ResetRoute45();SetOwner45();Paint();UpdateMotion();HomePage(null,null);FocusScene45(IsActive);if(pending)delay.Start();
  }
 }
}
#endif
