// 书房内的细粒度撤销与 30 天回收站。按字段和作品 ID 进行三方检查，拒绝覆盖更新的同一字段。
// 导入包、改盘、恢复备份与物理文件操作有各自的确认和回退流程，不进入这份操作历史。
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
namespace Angel;
public partial class Study {
 // 仅允许修改 Editable45 声明的元数据。SQL 记录中的字段名不可反射到其他属性。
 static ShelfData Revert45(ShelfData current,List<Edit45> patches){
  var next=CopyData30(current);
  if(patches.Count==0)throw new IOException("没有可还原的记录。");
  static void Check(string actual,string expected){
   if(!JsonNode.DeepEquals(JsonNode.Parse(actual),JsonNode.Parse(expected)))
    throw new IOException("同一字段已再次编辑，请先撤销较新的修改。其他内容保持不变。");
  }
  foreach(var group in patches.GroupBy(e=>e.Id)){
   if(group.Key==""){
    foreach(var p in group)switch(p.Key){
     case "Stacks40":Check(JsonSerializer.Serialize(next.Stacks40),p.After);next.Stacks40=JsonSerializer.Deserialize<List<StackShelf40>>(p.Before);break;
     case "Rules40":Check(JsonSerializer.Serialize(next.Rules40),p.After);next.Rules40=JsonSerializer.Deserialize<List<FolderRule40>>(p.Before);break;
     case "Ideas":Check(JsonSerializer.Serialize(next.Ideas),p.After);next.Ideas=JsonSerializer.Deserialize<List<Idea>>(p.Before);break;
     default:RestoreShared50(next,p);break;
    }
    continue;
   }
   int index=next.Items.FindIndex(t=>t.ProjectId==group.Key);
   if(group.Count()==1&&group.First().Key=="RemoveAgain50"){
    // 重做移出仅影响索引。资料新增过批注或家庭关系后拒绝移出。
    if(index<0)throw new IOException("此工程已移出。");
    var entry=next.Items[index];Check(RemovalState50(entry),group.First().After);
    next.Items.RemoveAt(index);if(!next.Hidden.Contains(entry.FileName,Paths30))next.Hidden.Add(entry.FileName);continue;
   }
   if(group.Count()==1&&group.First().Key=="Removed"){
    var t=JsonSerializer.Deserialize<TrackFile>(group.First().Before);
    if(index>=0||t.ProjectId!=group.Key||next.Items.Any(x=>eq(x.FileName,t.FileName)))throw new IOException("此工程已重新收录，请保留新记录。");
    t.ShareReview=false;foreach(var note in t.ListenNotes)note.Token=Guid.NewGuid().ToString("N");t.Refresh();next.Items.Add(t);next.Hidden.RemoveAll(f=>eq(t.FileName,f));continue;
   }
   if(index<0)throw new IOException("请先在回收站恢复该作品。");
   var row=next.Items[index];var allowed=JsonNode.Parse(Editable45(row)).AsObject();
   var clone=JsonSerializer.SerializeToNode(row).AsObject();
   foreach(var p in group){
    if(!allowed.ContainsKey(p.Key))throw new IOException("操作不在可还原范围内。");
    Check(allowed[p.Key]?.ToJsonString()??"null",p.After);clone[p.Key]=JsonNode.Parse(p.Before);
   }
   var restored=clone.Deserialize<TrackFile>();
   if(group.Any(e=>e.Key=="Production")){
    var receipts=row.Production?.Deliveries??[];
    if(receipts.Count>0||restored.Production!=null)(restored.Production??=new()).Deliveries=receipts;
   }
   if(group.Any(e=>e.Key=="ListenNotes"))foreach(var note in restored.ListenNotes)note.Token=Guid.NewGuid().ToString("N");
   next.Items[index]=restored;
  }
  return CopyData30(next);
 }
 void ApplyUndo45(string id)=>PerformHistory50(id,false);
 void HistoryPage45(bool trash){
  if(!Write())return;
  Panel45(trash?"回收站":"操作历史","只还原书房元数据，不操作磁盘上的工程和素材。");
  var box=Head40(SettingsRoot,trash?"回收站":"操作历史",SButton30(trash?"全部操作":"回收站",()=>HistoryPage45(!trash)),SButton30("返回管理",Manage45));
  var panel=new StackPanel();box.Children.Add(Scroll40(panel));
  panel.Children.Add(SBar30(SButton30("撤销上次   Ctrl+Z",()=>StepHistory50(false)),SButton30("重做   Ctrl+Y",()=>StepHistory50(true))));
  panel.Children.Add(SText30("同次保存的修改合并为一条记录。仅保留近 30 天，已迁移的旧库从本次导入后开始记录。"));
  if(db45==null){panel.Children.Add(SText30(databaseNote45));return;}
  try{
   var redoIds=db45.Query("SELECT action FROM redo50").Select(r=>r[0]).ToHashSet();
   var rows=db45.Query("SELECT id,created,label,removed,undone FROM actions WHERE (?='0' OR (removed=1 AND undone=0)) AND created>=? ORDER BY id DESC",
    trash?"1":"0",DateTime.UtcNow.AddDays(-30).ToString("O"));
   int offset=0;
   var more=SButton30("显示更多",null);
   void AddPage(){
    panel.Children.Remove(more);
    foreach(var rec in rows.Skip(offset).Take(40)){
     var row=new DockPanel{Margin=new Thickness(0,9,5,0)};
     bool redo=rec[4]=="1"&&redoIds.Contains(rec[0]);
     var button=SButton30(redo?"重做":rec[4]=="1"?"已还原":rec[3]=="1"?"找回":"撤销",()=>{
      if(redo){PerformHistory50(rec[0],true);return;}
      var entry=db45.Query("SELECT changes FROM actions WHERE id=?",rec[0]);
      if(entry.Count!=1)return;
      var changes=JsonSerializer.Deserialize<List<Edit45>>(entry[0][0]);
      var books=changes.Select(e=>e.Key=="Removed"?JsonSerializer.Deserialize<TrackFile>(e.Before)?.Title:data.Items.FirstOrDefault(t=>t.ProjectId==e.Id)?.CardTitle30)
       .Where(t=>!string.IsNullOrEmpty(t)).Distinct().Take(16);
      Dialog("确认还原",rec[2]+"。如果这些字段后来又改过，将保留现在的内容。",string.Join("\n",books),"还原",()=>ApplyUndo45(rec[0]));
     },rec[3]=="1");
     button.IsEnabled=rec[4]=="0"||redo;DockPanel.SetDock(button,Dock.Right);row.Children.Add(button);
     var text=new StackPanel();text.Children.Add(PText(rec[2],15,"ink",true));text.Children.Add(SText30(DateTime.Parse(rec[1]).ToLocalTime().ToString("yyyy.MM.dd   HH:mm:ss")));row.Children.Add(text);
     panel.Children.Add(PCard(row,12));
    }
    offset+=40;if(offset<rows.Count)panel.Children.Add(more);
   }
   more.Click+=(_,_)=>AddPage();AddPage();
   if(rows.Count==0)panel.Children.Add(SGroupInfo45(trash?"回收站是空的":"还没有近期修改",trash?"从工程库移出的记录会出现在这里。":"分类、书架、封面、收藏和资料变动会出现在这里。"));
  }catch(Exception e){Dialog("暂时无法读取操作历史",e.Message);}
 }
 FrameworkElement SGroupInfo45(string title,string line){
  var panel=new StackPanel{Margin=new Thickness(0,14,0,0)};SGroup30(panel,title,line);return panel;
 }
}
