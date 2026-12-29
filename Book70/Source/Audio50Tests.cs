#if DEBUG
// 5.0 音频专项。只操作当前独立 QA 根中的白噪声，不打开麦克风、播放设备或实际工程。
// FFmpeg 仅在测试机把自建 WAV 转成 FLAC 作为跨容器夹具。发行程序不依赖它。
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using NAudio.Wave;
namespace Angel;
public partial class Study {
 async Task TestListen50(Action<bool,string> ok){
  if(!root.Contains(@"Book70\QA\StudyQA23-",StringComparison.OrdinalIgnoreCase))throw new IOException("需要 5.0 隔离审听目录。");
  string dir=Path.Combine(root,"ListenFixtures50");Directory.CreateDirectory(dir);
  string A(string name)=>Path.Combine(dir,name);
  string a=A("潮间  ·  初混.wav"),b=A("潮间  ·  修订.wav"),copy=A("潮间  ·  复制.wav"),flac=A("潮间  ·  无损.flac");
  void Noise(string path,bool changed,int bits=16){
   using var writer=new WaveFileWriter(path,new WaveFormat(44100,bits,2));
   var random=new Random(507);var block=new float[88200];
   for(int sec=0;sec<7;sec++){
    for(int i=0;i<44100;i++){
     var t=sec+i/44100d;
     float sample=(float)((random.NextDouble()-.5)*.24);
     if(changed&&t>=2.4&&t<3.2)sample*=.28f;
     block[2*i]=sample;block[2*i+1]=sample*.8f;
    }
    writer.WriteSamples(block,0,block.Length);
   }
  }
  async Task ConvertFlac(string wav,string dest){
   var info=new ProcessStartInfo("ffmpeg"){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=dir,RedirectStandardError=true};
   foreach(var arg in new[]{"-nostdin","-hide_banner","-loglevel","error","-y","-i",wav,"-c:a","flac",dest})info.ArgumentList.Add(arg);
   using var p=Process.Start(info);
   var log=p.StandardError.ReadToEndAsync();await p.WaitForExitAsync();
   if(p.ExitCode!=0)throw new IOException("测试 FLAC 转换失败。"+await log);
  }
  var old=data;var chosen=selected;bool previousNight=night;double oldW=Width,oldH=Height;
  try{
   data=new ShelfData{Volume=0};night=true;Paint();
   await Task.Run(()=>{Noise(a,false);Noise(b,true);File.Copy(a,copy,true);});
   await ConvertFlac(a,flac);
   var proof=await Task.Run(()=>InspectFile50(a,default));
   var other=await Task.Run(()=>InspectFile50(b,default));
   var clone=await Task.Run(()=>InspectFile50(copy,default));
   var lossless=await Task.Run(()=>InspectFile50(flac,default));
   ok(proof.Sha==clone.Sha&&proof.Pcm==clone.Pcm&&proof.Sha!=other.Sha&&proof.Pcm!=other.Pcm,"字节重复与局部变化区分");
   ok(lossless.Sha!=proof.Sha&&lossless.Pcm!=""&&lossless.Pcm==proof.Pcm,"16 位 WAV 与 FLAC 解码 PCM 一致，容器摘要不同");
   string a24=A("24位.wav"),f24=A("24位.flac");Noise(a24,false,24);await ConvertFlac(a24,f24);
   var pcm24=await Task.Run(()=>PcmHash50(a24));var flac24=await Task.Run(()=>PcmHash50(f24));
   ok(pcm24==flac24,"24 位 WAV 与 FLAC 解码 PCM 一致");
   bool cancelled=false;
   try{AudioHash50(a,new CancellationToken(true));}catch(OperationCanceledException){cancelled=true;}
   ok(cancelled,"全文件哈希接受取消");
   var changes=await Task.Run(()=>FindChanges50(a,b,0,7,default));
   ok(changes.Count==1&&Math.Abs(changes[0].From-2.4)<.02&&Math.Abs(changes[0].To-3.2)<.02,"局部变化精确落到 2.4 至 3.2 秒");
   ok((await Task.Run(()=>FindChanges50(a,copy,0,7,default))).Count==0,"相同文件不产生伪变化");
   TrackFile New(string title,string wav,int order){
    string path=A(title+".rpp");File.WriteAllText(path,"<REAPER_PROJECT 0.1\n>\n");
    var item=new TrackFile{FileName=path,Group="钢琴与弦乐",Prints=[wav],Album40="沿海手记",Status="待修改"};
    item.Production=new(){Position=order};item.Refresh();data.Items.Add(item);return item;
   }
   var first=New("潮间",a,2);var second=New("灯塔",b,1);var archive=New("旧路",copy,3);
   NormalizeReview45(data);NormalizeListen50(data);
   var stamp=PrintStamp(copy);var changedAt=File.GetLastWriteTimeUtc(copy);
   var oldNote=new ListenNote{PathName=copy,Stamp=stamp,Fingerprint50=clone.Sha,Text="旧版记录",Time=1.2};
   archive.ListenNotes.Add(oldNote);
   Calibrate45(archive,copy,stamp,2.5);
   ok(Approve45(archive,copy,stamp)&&FinalState45(archive)=="current"&&CurrentNote45(oldNote),"定稿与批注使用强校验");
   Noise(copy,true);File.SetLastWriteTimeUtc(copy,changedAt);
   ok(Revision50(copy)!=clone.Rev&&HasChangedOrigin45(archive,copy)&&!CurrentNote45(oldNote),
    "原尺寸与原 UTC 时间覆盖后，在主动重算摘要之前即停止复用旧起点和旧批注");
   var after=await Task.Run(()=>AudioHash50(copy));
   ok(PrintStamp(copy)==stamp&&after!=clone.Sha&&FinalState45(archive)=="changed"&&!CurrentNote45(oldNote)&&
    !Receipt45(archive,oldNote.Id,oldNote.Token,true),"同名同尺寸同 UTC 写入时间覆盖，旧定稿与批注回执失效");
   File.Copy(a,copy,true);string moved=A("旧路迁移.wav");File.Move(copy,moved,true);
   var located=await Task.Run(()=>InspectFile50(moved,default));
   ok(!Rebind50(data,copy,clone.Sha,other,true)&&!Rebind50(data,copy,clone.Sha,located,false)&&!Rebind50(data,copy,clone.Sha,lossless,true),
    "移动恢复拒绝未确认、字节不符和仅 PCM 相同的候选");
   ok(Rebind50(data,copy,clone.Sha,located,true)&&FinalState45(archive)=="current"&&oldNote.PathName==moved&&CurrentNote45(oldNote),
    "确认后仅重建匹配摘要的定稿和批注路径");
   ok(PrintStart45(archive,moved)==2.5,"强核验后的移动版本保留人工起点");
   RegisterReference50(flac,"管弦空气感");RegisterReference50(b,"人声层次");RegisterReference50(b,"人声层次");
   ok(data.AudioShelf50.Count==2&&ListenAssets50(data).Contains(flac),"参考曲按路径去重并进入迁移资产清单");
   var saved=Source50(data,b);saved.Gain=-6;
   bool denied=false;
   try{CacheCopy50(b,false,default);}catch(IOException){denied=true;}
   ok(denied,"未经用户同意不创建离线副本");
   var offline=await Task.Run(()=>CacheCopy50(b,true,default));
   saved.Sha=offline.Sha;saved.Cached=true;
   ok(File.Exists(offline.File)&&offline.Sha==other.Sha&&!ListenAssets50(data).Contains(offline.File),"授权复制完整字节，移动清单排除缓存副本");
   var restored=JsonSerializer.Deserialize<ShelfData>(JsonSerializer.Serialize(data));
   NormalizeListen50(restored);MapListen50(restored,p=>p==b?copy:p);
   ok(Source50(restored,copy).Gain==-6&&Source50(restored,copy).Sha==other.Sha,"手动衰减与指纹 JSON 往返及路径映射");
   first.ListenNotes.Add(new(){PathName=a,Time=2.8,Stamp=PrintStamp(a),Fingerprint50=proof.Sha,Text="这个过门再听一遍。",Stage45="待复核"});
   second.ListenNotes.Add(new(){PathName=b,Time=3.2,Stamp=PrintStamp(b),Fingerprint50=other.Sha,Text="确认尾音和低频层次。",Stage45="已修改"});
   OpenListen40(first,false);
   for(int i=0;i<300&&!room30.Ready;i++)await Task.Delay(20);
   ok(room30.Ready&&room30.A.Audio==a,"指定初混静默打开");
   var oldFormat=new ListenNote{PathName=a,Time=1.3,Stamp=PrintStamp(a),Text="旧版首段复听"};
   first.ListenNotes.Add(oldFormat);string oldToken=oldFormat.Token;
   ok(CurrentNote45(oldFormat)&&room30.BindLegacy50(first,oldFormat)&&oldFormat.Fingerprint50==proof.Sha&&
    oldFormat.Token!=oldToken&&!Receipt45(first,oldFormat.Id,oldToken,true),"兼容旧 stamp 批注，用户确认后补签并拒绝旧回执");
   await room30.CheckListening50(first,second,changes,[proof,other,lossless],ok);
   LeaveListen30();
   ok(RemoveOffline50(b,offline.Sha,default)&&!File.Exists(offline.File)&&AudioHash50(b)==other.Sha,"清除离线副本不会删除原件");
   ok(AudioHash50(a)==proof.Sha&&AudioHash50(flac)==lossless.Sha,"测试完成原始夹具摘要保持一致");
  }finally{
   LeaveListen30();data=old;selected=chosen;Width=oldW;Height=oldH;night=previousNight;Paint();HomePage(null,null);Save();
  }
 }
 sealed partial class ListeningRoom30{
  public async Task CheckListening50(TrackFile a,TrackFile b,List<Change50> delta,List<Proof50> files,Action<bool,string> ok){
   var first=A;var second=all.First(t=>t.Item==b);
   Album50="沿海手记";Filter();
   var queue=AlbumQueue50().ToArray();
   ok(queue.Length==3&&queue[0]==second&&queue[1]==first&&Adjacent(queue,second,1,0,true)==first,"专辑顺序及自动下一首按作品曲序");
   Album50=null;Filter();
   await Load(second,null,false,2.7);
   ok(owner.data.LastVersion50==first.Audio&&owner.data.LastFocus50==second.Audio&&ManualDb50(Audible)==-6,"当前与上次曲目、记忆衰减独立");
   // 仅在内存里拉取样本，核对作用于输出管线的真实衰减及自动匹配旁路，不接音频设备。
   using(var dry=new PairReader30(second.Audio,null,1)){
    reader=new PairReader30(second.Audio,null,1);
    try{
     RefreshGain50();var expected=new float[1024];var actual=new float[1024];
     dry.Read(expected,0,1024);reader.Read(actual,0,1024);
     ok(expected.Zip(actual,(x,y)=>Math.Abs(x*Math.Pow(10,-6/20d)-y)).Max()<1e-6,"手动衰减作用于实际解码样本");
     matched=true;RefreshGain50();ok(reader.GainA==1,"自动匹配期间旁路手动衰减");
    }finally{matched=false;reader.Dispose();reader=null;}
   }
   SetLoop40(1.6,3.4);ok(AddPart50("第一段  ·  过门")&&!AddPart50("重复")&&Source50(owner.data,second.Audio).Parts.Count==1,"分段记忆与重复保护");
   ShowTools50(9);await Task.Delay(255);owner.Shot("50-段落与增益");
   StopLoop40();CompareLast50();
   for(int i=0;i<300&&!ready;i++)await Task.Delay(20);
   ok(ready&&B==first&&A==second&&!Playing,"当前与上次建立同轴对照，不自动发声");
   changes50=delta;changesKey50=ChangeId50;ShowTools50(8);
   await Task.Delay(255);owner.Shot("50-定位变化");
   await Compare(null);
   ShowTools50(6);await Task.Delay(255);owner.Shot("50-参考曲库");
   ShowTools50(7);await Task.Delay(255);owner.Shot("50-集中复核");
   checked50=files;ShowTools50(10);await Task.Delay(255);owner.Shot("50-音频指纹");
   owner.Width=940;owner.Height=640;owner.night=false;owner.Paint();
   ShowTools50(11);await Task.Delay(255);owner.Shot("50-离线副本");
   SetFocus50(true);ok(focus50&&body50.Children.Cast<System.Windows.UIElement>().Last().Visibility==System.Windows.Visibility.Collapsed,"专注模式折叠工具");
   await Task.Delay(255);owner.Shot("50-无干扰试听");SetFocus50(false);
   ok(!focus50&&panel==11,"退出无干扰模式保留原来工具页");
  }
 }
}
#endif
