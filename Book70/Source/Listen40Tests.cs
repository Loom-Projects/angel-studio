#if DEBUG
// 4.0 专项在既有留声室沙盒中运行。只使用测试生成的直流偏置噪声和临时工程。
// 设备测试沿用外层的显式开关和零音量检查，算法测试无需硬件。
using System.IO;
using System.Text.Json;
using System.Windows;
namespace Angel;
public partial class Study {
 sealed partial class ListeningRoom30 {
  public async Task TestFeatures40(Action<bool,string> check){
   var first=A;var second=B;
   using(var loop=new PairReader30(first.Audio,second.Audio,.99,.13,.5,1)){
    var chunk=new float[4410];
    int got=loop.Read(chunk,0,chunk.Length);
    check(got==4410&&Math.Abs(loop.Position-.54)<.00003&&chunk.Average()>0,"同一缓冲跨循环边界，帧位置连续");
    loop.Alternate=true;loop.GainB=.5f;
    check(loop.Read(chunk,0,chunk.Length)==4410&&chunk.Average()<0,"循环内切换 B 和独立增益");
   }
   var ratio=Levels(.8,.2);
   check(Math.Abs(ratio.a-.25)<1e-6&&ratio.b==1,"均方根匹配只衰减较响版本");
   bool silent=false;try{Levels(0,.1);}catch(InvalidDataException){silent=true;}
   check(silent,"静音不能作为匹配分母");
   check(!ApplyShift(99)&&shift==0&&ApplyShift(-.2)&&Math.Abs(BaseA-.2)<.001,"超界偏移拒绝，负值跳过 A 开头");
   check(ApplyShift(.12)&&Math.Abs(span-(bLength-.12))<.001&&Math.Abs(BaseB-.12)<.001,"正偏移缩短共同区间");
   ShowPanel(2);await Match40();
   check(matched&&gainA<=1&&gainB<=1&&Math.Abs(gainA-gainB)>1e-6,"共同区间实际解码音量匹配");
   SelectLane(true);SeekTo(2.33);BeginNote(start);noteText.Text="这一拍的底鼓可以再轻一些。";SaveNote();
   var note=State.Notes.Single();
   check(note.Key==second.Key&&Math.Abs(note.At-2.45)<.001,"B 轨批注使用文件时间并保留偏移");
   SeekTo(0);JumpNote(note);
   check(Math.Abs(start-2.33)<.001,"按当前偏移反算批注跳转");
   check(ToTask(note)&&!ToTask(note)&&second.Item.ProjectTasks.Count==1&&first.Item.ProjectTasks.Count==0,"批注转正确版本的待办且去重");
   AddNote40(second,4.84,"留住弦乐的尾音，下一句晚半拍进。");
   AddNote40(second,6.91,"对照上一稿的空间感。");
   check(!SetLoop40(1,1.01)&&SetLoop40(5.6,1.55)&&Looping&&Math.Abs(start-1.55)<.001,"反向选择循环并限制最短长度");
   ShowPanel(1);await Task.Delay(285);owner.Shot("40-时间批注");
   EraseNote(note);check(State.Notes.Count==2&&second.Item.ProjectTasks.Count==1,"删批注不撤销已建待办");
   ShowPanel(2);memoText.Text="B 的人声更近。保留 A 的空间和结尾。";
   SaveChoice(second.Key,memoText.Text);RefreshPanel40();await Task.Delay(290);owner.Shot("40-对照试听");
   var oldWidth=owner.Width;var oldHeight=owner.Height;bool oldNight=owner.night;
   try{
    owner.Width=940;owner.Height=640;owner.night=false;owner.Paint();
    SetBlind(true);SelectVisible(true);
    check(ShownB&&blind&&name.ToolTip==null&&subtitle.ToolTip==null&&tracks40.Visibility==Visibility.Collapsed&&
     !pickB.Content.ToString().Contains(second.Name)&&!tabs[0].IsEnabled,"盲听隐藏队列、标题、封面及悬停提示");
    await Task.Delay(290);owner.Shot("40-盲听小窗");
    var heard=Audible;SaveChoice(heard.Key,pair.Memo);SetBlind(false);
    check(Audible==heard&&pair.Preferred==heard.Key&&pair.Memo.Contains("人声"),"盲听按真实 ID 保存偏好和对照备注");
   }finally{owner.Width=oldWidth;owner.Height=oldHeight;owner.night=oldNight;owner.Paint();}
   SeekTo(6.3);check(!Looping,"区间外跳转解除循环");
   await Load(second,first,false,0);check(Math.Abs(shift+.12)<.001,"调换 A 与 B 后偏移自动反号");
   await Load(first,second,false,2);ShowPanel(0);
   var list=NewList("本周复听",first);AddToList(list,second);AddToList(list,second);
   SwitchList(list.Id);check(queue.Items.Count==2,"自建列表成员去重");
   OrderList(second,false);check((ListenTrack30)queue.Items[0]==second,"自建列表调整排序");
   RemoveFromList(second);check(queue.Items.Count==1&&File.Exists(second.Audio),"从自建列表移出保留原始文件");
   AddToList(list,second);
   var local=LocalTrack(first.Audio);AddToList(list,local);
   check(State.Files.Single().Path==first.Audio,"独立音频按稳定编号登记路径");
   RemoveFromList(local);
   var round=JsonSerializer.Deserialize<ShelfData>(JsonSerializer.Serialize(owner.data));
   NormalizeListen40(round);
   check(round.Listening40.Current==list.Id&&round.Listening40.Lists.Single().Keys.SequenceEqual(list.Keys)&&
    round.Listening40.Notes.Count==2&&round.Listening40.Pairs.Single().Memo.Contains("空间"),"列表、批注及版本偏好可重载");
   var third=all[2];var status=third.Item.Status;
   foreach(var label in new[]{"草稿","待修改","待交付"}){
    third.Item.Status=label;SwitchList(label);check(queue.Items.Count==1&&(ListenTrack30)queue.Items[0]==third,label+"动态播放列表");
   }
   third.Item.Status=status;SwitchList("收藏");check(queue.Items.Count==2,"收藏列表联动工程库");
   SelectLane(false);RememberPlayback();SwitchList("近期试听");
   check((ListenTrack30)queue.Items[0]==first&&owner.RecentListen40()==first.Name&&Math.Abs(State.LastSecond-2)<.001,"近期顺序和首页续听位置");
   SwitchList(list.Id);DeleteList(list);check(State.Lists.Count==0&&queue.Items.Count==all.Count,"删除自建列表恢复全部试听");
   ApplyShift(0);
  }
 }
}
#endif
