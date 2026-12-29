// 安格尔房间的前景装帧。只绘制本次进入房间时的索引快照，绝不加载原工程、试听附件或插件。
// 所有装饰以 1200 × 800 的原画坐标为准。先冻结为一幅 DrawingImage，再与按钮同置于等比缩放容器中。
using System.Windows;
using System.Windows.Media;
namespace Angel;
public partial class Study{
 sealed record DisplayBook70(string Title,string Cloth,string Edge,bool Star,bool Dust,string Id,bool Completed);
 static readonly string[] Studios70=["彼岸书房","雨夜琴房","黄昏画室","冬日藏书阁","深夜录音室"];
 static readonly string[] Keepsakes70=["黄铜沙漏","水晶雪景","红宝石","不陈列"];
 static readonly string[] ShelfModes70=["最近创作","我的收藏","已完成"];
 // 用户可为每一间房指定一张封面、一个小收藏及一册书目。只存工程标识，不复制图像和封面路径。
 string SceneName70=>Studios70.Contains(data.RoomName70)?data.RoomName70:Studios70[0];
 int StudioIndex70=>Array.IndexOf(Studios70,SceneName70);
 DisplayStudio70 Display70=>(data.Galleries70??[]).FirstOrDefault(s=>s!=null&&s.Room==SceneName70)??new(){Room=SceneName70};
 int offsetRoom70;
 static IEnumerable<TrackFile> FilterBooks70(ShelfData shelf,DisplayStudio70 view){
  return view.Shelf switch{
   "我的收藏"=>shelf.Items.Where(t=>t.Pinned),
   "已完成"=>shelf.Items.Where(t=>t.Finished30),
   "专辑"=>shelf.Items.Where(t=>t.Album40!=""&&t.Album40==view.Album),
   _=>shelf.Items
  };
 }
 sealed record RoomView60(string Current,string Done,string Heard,string Idea,DisplayBook70[] Books,DateTime Date,string Season,string Holiday);
 // 只用仍在书房里的已知记录。缺乏完成事件时不靠时间戳推断完稿日，未知日期的工程也不显示积灰。
 RoomView60 GatherRoom60(TrackFile current,DateTime now){
  var index=data.Items.GroupBy(t=>t.ProjectId).ToDictionary(g=>g.Key,g=>g.First());
  var fresh=data.Journal40.Where(e=>e!=null&&e.Kind=="完成"&&e.When!=default&&e.When<=now&&e.Id!=null
     &&index.TryGetValue(e.Id,out var t)&&t.Finished30).MaxBy(e=>e.When);
  var rows=FilterBooks70(data,Display70).OrderByDescending(t=>t.Pinned).ThenByDescending(LastTouched50).ToList();
  if(offsetRoom70>=rows.Count)offsetRoom70=0;
  var books=rows.Skip(offsetRoom70).Take(18).Select(t=>{
   var c=Cloth60(t);
   var seen=LastTouched50(t);
   return new DisplayBook70(SafeTitle45(t.CardTitle30),c.Cloth,c.Edge,t.Pinned,seen!=default&&seen.Date<=now.Date.AddDays(-180),t.ProjectId,t.Finished30);
  }).ToArray();
  string heard=RecentListen40();
  var idea=data.Ideas.OrderByDescending(i=>i.Changed).FirstOrDefault();
  return new(current==null?"":SafeTitle45(current.CardTitle30),fresh==null?"":SafeTitle45(index[fresh.Id].CardTitle30),
   heard==""?"":SafeTitle45(heard),idea==null?"":SafeTitle45(idea.Title),books,now,Season50(now),Festival60(now,data.Festive60));
 }
 // 配色依附于书目本身，翻到沉浸书架时可用书脊色寻找刚才在房间里看到的收藏。
 static (string Cloth,string Edge) Cloth60(TrackFile t){
  var c=Leather40(t);
  return(c.Cloth,c.Edge);
 }
 static string Festival60(DateTime now,bool show)=>!show?"":(now.Month,now.Day) switch{
  (1,1)=>"新年",(2,14)=>"情人节",(6,21)=>"音乐日",(10,31)=>"万圣夜",(12,24 or 25)=>"圣诞",(12,31)=>"岁末",_=>""
 };
 // 装帧实现分离至 Studio70RoomArt。窗口只持有每次进入时的一张冻结矢量快照。
 static DrawingImage Furnish60(RoomView60 room,bool dark,int studio,string objectName,string shelf,Brush cover,int first)=>
  Artwork40(dc=>new RoomArtist70(dc,room,dark,studio,objectName,shelf,cover,first).Draw());
}
public sealed record DisplayStudio70{
 public string Room{get;init;}="";
 public string CoverId{get;init;}="";
 public string Object{get;init;}="黄铜沙漏";
 public string Shelf{get;init;}="最近创作";
 public string Album{get;init;}="";
}
public sealed partial class ShelfData{
 public string RoomName70{get;set;}="彼岸书房";
 public List<DisplayStudio70> Galleries70{get;set;}=[];
 public bool RoomWeather70{get;set;}=true;
 public bool RoomHints70{get;set;}=true;
}
