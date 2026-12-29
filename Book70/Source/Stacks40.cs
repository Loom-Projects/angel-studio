// 藏书室数据契约。专辑、系列和自定义架各自独立，不改工程文件，也不借用旧版的版本组 Family。
// 书架只引用稳定的工程 ID。索引迁移、硬盘改名或换封面后，仍是原来的那一本。
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Angel;
public sealed class StackShelf40 {
 public string Id {get;set;}=Guid.NewGuid().ToString("N");
 public string Name {get;set;}="";
 public List<string> Projects {get;set;}=new();
}
public sealed class JacketDraft40 {
 public int Template {get;set;}
 public string Palette {get;set;}="";
 public string Title {get;set;}="";
 public string Subtitle {get;set;}="";
 public string Artist {get;set;}="";
 public string Date {get;set;}="";
 public string Picture {get;set;}="";
 public bool Imprint {get;set;}=true;
 public double Zoom {get;set;}=1;
 public double X {get;set;}=.5;
 public double Y {get;set;}=.5;
 public double TypeScale {get;set;}=1;
 // 全部属性均为值类型或不可变字符串。编辑器操作副本，取消时无需回滚实时索引。
 public JacketDraft40 Copy()=> (JacketDraft40)MemberwiseClone();
}
public sealed partial class ShelfData {
 public List<StackShelf40> Stacks40 {get;set;}=new();
}
public sealed partial class TrackFile {
 public string Album40 {get;set;}="";
 public string Series40 {get;set;}="";
 public int SeriesNo40 {get;set;}
 public string Spine40 {get;set;}="";
 public JacketDraft40 Jacket40 {get;set;}
 // Cover 已由通用附件迁移处理；Picture 是未叠字的自选底图，可在新电脑上继续裁切。
 public void MapJacket40(Func<string,string> map){
  if(!string.IsNullOrWhiteSpace(Jacket40?.Picture))Jacket40.Picture=map(Jacket40.Picture);
 }
}

public partial class Study {
 // 同一色系既用于皮革书脊也用于出版物封面。保存的是名称，未来增减选项不会改变旧作品颜色。
 sealed record Binding40(string Name,string Edge,string Cloth,string Shine,string Foil);
 static readonly Binding40[] Leathers40=[
  new("胭脂","#491921","#983D4B","#D86B6A","#FEE4B2"),
  new("孔雀","#123439","#286767","#5AA69A","#F1E7B7"),
  new("栗金","#52291D","#A35935","#DB9564","#FFE3AF"),
  new("暮蓝","#17273A","#375A81","#74A4BC","#E3E3C7"),
  new("紫藤","#37223B","#764773","#AD79A0","#FFE3C6"),
  new("松石","#203526","#476343","#8DA069","#F4E2A6"),
  new("乌墨","#1D1C26","#404052","#807C89","#F8DFAF"),
  new("绛红","#431020","#962242","#EA5160","#FFE3BD")
 ];
 static int Seed40(string text){
  // 跨进程保持书脊厚度和纹理不变。不能用每轮启动都会重新加盐的 string.GetHashCode。
  uint value=2166136261;foreach(var c in text??"")value=unchecked((value^c)*16777619);
  return (int)(value&0x7fffffff);
 }
 static string First40(params string[] list)=>list.FirstOrDefault(s=>!string.IsNullOrWhiteSpace(s))?.Trim()??"";
 static string StyleOf40(TrackFile x)=>First40(x.Style40,x.Dossier?.Genre);
 static int YearOf40(TrackFile x)=>x.Year40 is >=1 and <=9999?x.Year40:x.Dossier?.Created?.Year??(x.Modified==default?0:x.Modified.Year);
 static string ClientOf40(TrackFile x)=>First40(x.Client40,x.Dossier?.Client);
 static string DomainOf40(TrackFile x)=>First40(x.Domain40,x.Kind40,x.Group,x.Space,StyleOf40(x));
 static string VolumeLabel40(TrackFile x)=>x.SeriesNo40>0?x.SeriesNo40.ToString("D2",CultureInfo.InvariantCulture):"";
 static Binding40 Leather40(TrackFile item){
  var explicitColor=Leathers40.FirstOrDefault(p=>p.Name==item.Spine40);
  if(explicitColor!=null)return explicitColor;
  // 显式配色优先。同系列默认保持一致；未编系列时按作品领域区分，不因切换筛选方式而改变。
  string category=First40(item.Series40,DomainOf40(item),item.Album40,item.Title);
  int ix=category switch{
   "电子" or "electronic"=>1,"管弦" or "orchestra"=>0,"流行" or "流行／术曲" or "pop"=>7,
   "影视配乐" or "film"=>3,"视频配乐" or "video"=>2,"游戏音效" or "game"=>5,
   _=>Seed40(category)%Leathers40.Length
  };
  return Leathers40[ix];
 }
 static string CollectionKey40(TrackFile x,string by)=>by switch{
  "用途"=>First40(x.Purpose60,"用途待确认"),"年份"=>YearOf40(x)>0?YearOf40(x)+" 年":"未填写年份",
  "风格"=>First40(StyleOf40(x),"未填风格"),"专辑"=>First40(x.Album40,"未编专辑"),
  "系列"=>First40(x.Series40,"未编系列"),"合作方"=>First40(ClientOf40(x),"未填合作方"),
  "类型"=>First40(x.Kind40,"未填类型"),_=>First40(DomainOf40(x),"未填领域")
 };
 static bool Collaboration40(TrackFile x)=>ClientOf40(x)!=""||First40(x.Dossier?.Arrangement,x.Dossier?.Mix)!=""||
  new[]{x.Group,x.Tags,x.Kind40}.Any(s=>s?.Contains("合作")==true||s?.Contains("委托")==true);

 // 修复旧索引空集、无效关联及重复项。不会把相同标题的作品合并，也不扫描真实磁盘。
 void PrepareStacks40(){
  NormalizeVersions30();
  data.Stacks40??=[];
  var ids=data.Items.Select(x=>x.ProjectId).ToHashSet();
  var shelves=new HashSet<string>();
  data.Stacks40.RemoveAll(s=>s==null||string.IsNullOrWhiteSpace(s.Name));
  foreach(var s in data.Stacks40){
   if(string.IsNullOrWhiteSpace(s.Id)||!shelves.Add(s.Id)){s.Id=Guid.NewGuid().ToString("N");shelves.Add(s.Id);}
   s.Projects=(s.Projects??[]).Where(ids.Contains).Distinct().ToList();
  }
 }
 static bool SetShelf40(ShelfData book,StackShelf40 shelf,TrackFile x,bool add){
  if(shelf==null||x==null||!book.Stacks40.Contains(shelf)||!book.Items.Contains(x)||string.IsNullOrEmpty(x.ProjectId))return false;
  if(!add)return shelf.Projects.Remove(x.ProjectId);
  if(shelf.Projects.Contains(x.ProjectId))return false;
  shelf.Projects.Add(x.ProjectId);return true;
 }
 static readonly string[] StackTabs40=["全部作品","收藏","未完成","已完成","合作"];
 static readonly string[] GroupTabs40=["年份","风格","专辑","系列","领域","类型","合作方","用途"];
 static IEnumerable<TrackFile> ShelfQuery40(ShelfData book,string mode,string value,string search){
  IEnumerable<TrackFile> items=book.Items;
  if(mode=="书架"){
   var ids=book.Stacks40.FirstOrDefault(s=>s.Id==value)?.Projects.ToHashSet()??new();
   items=items.Where(x=>ids.Contains(x.ProjectId));
  }else if(GroupTabs40.Contains(mode))items=items.Where(x=>eq(CollectionKey40(x,mode),value));
  else items=mode switch{
   "收藏"=>items.Where(x=>x.Pinned),"合作"=>items.Where(Collaboration40),
   "未完成"=>items.Where(x=>!x.Finished30),"已完成"=>items.Where(x=>x.Finished30),_=>items
  };
  if(!string.IsNullOrWhiteSpace(search)){
   var key=search.Trim();
   items=items.Where(x=>new[]{x.Title,x.CardTitle30,x.Album40,x.Series40,x.Tags,x.Group,StyleOf40(x),
    x.Dossier?.Music,x.Jacket40?.Artist,ClientOf40(x)}.Any(v=>v?.Contains(key,StringComparison.OrdinalIgnoreCase)==true));
  }
  // 书册编号为零代表尚未编排。系列内始终先列有编号的分册，之后按修改时间补齐。
  return items.OrderBy(x=>string.IsNullOrEmpty(x.Series40)).ThenBy(x=>x.Series40,StringComparer.CurrentCultureIgnoreCase)
   .ThenBy(x=>x.SeriesNo40>0?x.SeriesNo40:int.MaxValue).ThenByDescending(x=>x.Modified).ThenBy(x=>x.Title);
 }

 // 这里只保留导航状态；更换索引后不能继续引用上一个书房的自定义书架或选中工程。
 sealed class StackPlace40 {
  public string Mode="全部作品",Value="",Query="",Selected="";
  public int Page;
 }
 StackPlace40 place40=new();
 ShelfData stackOwner40;
 StackDesk40 stacks40;
 void OpenStacks40(){
  PrepareStacks40();
  if(stackOwner40!=data){stackOwner40=data;place40=new();}
  if(place40.Mode=="书架"&&!data.Stacks40.Any(s=>s.Id==place40.Value))place40=new();
  Go30(StacksRoot40,StacksNav40,"单击抽出作品，双击打开档案。将书脊拖至左侧的自定义书架即可收录。");
  stacks40?.StopPreview();StacksRoot40.Children.Clear();
  stacks40=new StackDesk40(this,place40);
  StacksRoot40.Children.Add(stacks40.View);
 }
}
