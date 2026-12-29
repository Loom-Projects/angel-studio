// 专业制作栏目。客户、发行资料分别按明确的客户名和专辑名在本书房共享；其余记录按所选工程保存。
// 交期复用原看板字段，Cue 和游戏声效的交付状态需用户确认，不能由本地文件生成成功推定已交给客户。
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
namespace Angel;
public partial class Study {
 static string CueSheet45(TrackFile item)=>string.Join("\n",new[]{item.CardTitle30+"  ·  影视 Cue 表","编号\t场次\t时长（秒）\t版本\t交付状态"}
  .Concat(item.Production.Cues.Select(c=>$"{c.Code}\t{c.Scene}\t{c.Seconds:0.###}\t{c.Version}\t{c.State}")));
 static string SoundSheet45(TrackFile item)=>string.Join("\n",new[]{item.CardTitle30+"  ·  游戏声音清单","分类\t事件名\t场景\t循环及变体\t交付状态"}
  .Concat(item.Production.Sounds.Select(c=>$"{c.Kind}\t{c.Name}\t{c.Scene}\t{c.Note}\t{c.State}")));
 static TrackFile[] AlbumTracks45(ShelfData d,string name)=>WorkHeads45(d).Where(t=>eq(t.Album40?.Trim(),name.Trim()))
  .OrderBy(t=>t.Production?.Position>0?t.Production.Position:int.MaxValue).ThenBy(t=>t.CardTitle30).ToArray();
 static void OrderTrack45(TrackFile[] members,int from,int to){
  if(from<0||to<0||from>=members.Length||to>=members.Length||from==to)return;
  var list=members.ToList();var item=list[from];list.RemoveAt(from);list.Insert(to,item);
  // 明确排序动作后才写入所有曲序。相同或空曲序不会导致某首曲目消失。
  for(int i=0;i<list.Count;i++)(list[i].Production??=new()).Position=i+1;
 }
 sealed partial class WorksDesk45 {
  // 长表只呈现当前片段，避免大量展开编辑框占用内存。所有行始终从索引对象本身读写。
  void Paged<T>(IEnumerable<T> rows,Action<StackPanel,T,int> render,int size=12){
   T[] all=rows.ToArray();int start=0;
   var list=new StackPanel();body.Children.Add(list);
   void Fill(){
    list.Children.Clear();
    if(all.Length>size)list.Children.Add(Bar(ActionButton("上一页",()=>{start=Math.Max(0,start-size);Fill();}),
     ActionButton("下一页",()=>{if(start+size<all.Length)start+=size;Fill();}),Hint($"第 {start/size+1} 页    ·    共 {all.Length} 条")));
    for(int i=start;i<Math.Min(start+size,all.Length);i++)render(list,all[i],i);
   }
   Fill();
  }
  void AskName(string title,string hint,string initial,Action<string> apply){
   host.Dialog(title,hint,"","保存",()=>{
    var value=host.SheetInput.Text.Trim();
    if(value!=""&&host.data==book){apply(value);Save();Render();}
   },input:true);
   host.SheetInput.MaxLength=80;host.SheetInput.Text=initial??"";host.SheetInput.SelectAll();
  }
  TextBox Numeric(string value,Func<string,bool> accept,string error){
   var field=PEditor(value,18);
   void Commit(){
    string text=field.Text.Trim();
    if(text==value)return;
    if(accept(text)){value=text;Save();}
    else{field.Text=value;Say(error);}
   }
   field.LostKeyboardFocus+=(_,_)=>Commit();
   field.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){Commit();e.Handled=true;}};
   return field;
  }
  static string CleanStage(string state)=>First40(state,"待写");
  void Client(){
   string key=ClientOf40(x);
   var card=Group("委托与客户",key==""?"还未指定客户。选择已有记录或新建客户，可复用联络信息。":"当前客户　"+key+"    ·    同名客户共享联系方式与说明。");
   void SetClient(string name){
    x.Client40=name;
    if(!book.Clients45.Any(t=>eq(t.Name,name)))book.Clients45.Add(new(){Name=name});
   }
   var choices=book.Clients45.Select(t=>t.Name).Concat(book.Items.Select(ClientOf40)).Where(s=>s!="").Distinct(Paths30).Order().ToArray();
   var tools=Bar(ActionButton("指定客户",()=>AskName("指定客户","可以输入新客户，或使用同名的已有客户。",key,SetClient),true));
   if(choices.Length>0)tools.Children.Add(Choice("选已有客户",choices,name=>{SetClient(name);Render();}));
   if(key!="")tools.Children.Add(ActionButton("相关工程",()=>SelectProject("客户 · "+key,book.Items.Where(t=>eq(ClientOf40(t),key)),t=>{
    filter=modes[0];x=t;if(query.Text!="")query.Clear();Refresh(true);
   })));
   card.Children.Add(tools);
   if(key!=""){
    var profile=book.Clients45.FirstOrDefault(c=>eq(c.Name,key))??new ClientCard45{Name=key};
    void Remember(){if(!book.Clients45.Contains(profile))book.Clients45.Add(profile);}
    card.Children.Add(PColumns(PField("联系方式 · 仅本地",Entry(profile.Contact,v=>{Remember();profile.Contact=v;})),
     PField("客户备注",Entry(profile.Memo,v=>{Remember();profile.Memo=v;}))));
   }
   var due=Numeric(x.DueDate?.ToString("yyyy-MM-dd")??"",s=>{
    if(s==""){x.DueDate=null;return true;}
    if(!DateTime.TryParseExact(s,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var dt))return false;
    x.DueDate=dt;return true;
   },"交期无效，请使用 yyyy-MM-dd。");
   card.Children.Add(PColumns(PField("委托名称 / 编号",Entry(p.Commission,v=>p.Commission=v)),PField("截止日期   yyyy-MM-dd",due)));
   card.Children.Add(PField("需求与交付范围",Entry(p.Brief,v=>p.Brief=v,true)));
   card.Children.Add(PField("使用范围与授权备注",Entry(p.License,v=>p.License=v)));
   var rounds=Group("修改轮次",$"已记 {p.Revisions.Count} 轮。约定次数为 0 时不设上限。"+(p.RevisionLimit>0&&p.Revisions.Count>p.RevisionLimit?" 已超出约定次数。":""));
   rounds.Children.Add(PField("约定次数",Numeric(p.RevisionLimit.ToString(),s=>{
    if(!int.TryParse(s,out int limit)||limit<0||limit>9999)return false;p.RevisionLimit=limit;return true;
   },"次数需为 0 至 9999。")));
   rounds.Children.Add(ActionButton("记录一轮修改",()=>AskName("记录本轮修改","写下收到的反馈或本轮改动。","",text=>{
    p.Revisions.Add(new(DateTime.Now,text));host.Log40("修改轮次",x,"第 "+p.Revisions.Count+" 轮");
   })));
   foreach(var rev in p.Revisions.AsEnumerable().Reverse().Take(5))rounds.Children.Add(Hint($"{rev.Date:yyyy.MM.dd  HH:mm}    {rev.Memo}"));
   if(p.Revisions.Count>5)rounds.Children.Add(ActionButton("全部轮次",()=>host.Dialog("修改记录",x.CardTitle30,
    string.Join("\n\n",p.Revisions.Select((r,i)=>$"第 {i+1} 轮　{r.Date:yyyy-MM-dd HH:mm}\n{r.Memo}")))));
   var team=Group("合作署名","按参与角色登记人员与发行署名。公开作品集只采用另行填写的公开文字。");
   team.Children.Add(ActionButton("＋ 添加参与者",()=>{p.Credits.Insert(0,new());Save();Render();scroll.ScrollToEnd();}));
   foreach(var credit in p.Credits){
    var holder=PColumns(PField("姓名",Entry(credit.Name,v=>credit.Name=v)),PField("分工",Entry(credit.Role,v=>credit.Role=v)),
     PField("署名",Entry(credit.Signature,v=>credit.Signature=v)));
    team.Children.Add(holder);
    team.Children.Add(Bar(ActionButton("合作作品",()=>{
     if(string.IsNullOrWhiteSpace(credit.Name)){Say("请先填写姓名。");return;}
     SelectProject("合作 · "+credit.Name,book.Items.Where(t=>t.Production?.Credits.Any(c=>eq(c.Name,credit.Name))==true),
      t=>host.StartWorks45(t,2));
    }),ActionButton("移除署名",()=>Confirm("移除这条署名",credit.Name+" · "+credit.Role,()=>{p.Credits.Remove(credit);Save();Render();}))));
   }
  }
  void Cues(){
   var pending=p.Cues.Count(c=>c.State!="已交付");
   var top=Group("影视 Cue 表",$"共 {p.Cues.Count} 段   ·   合计 {p.Cues.Sum(c=>c.Seconds):0.###} 秒   ·   待交付 {pending} 段");
   top.Children.Add(Bar(ActionButton("＋ 添加 Cue",()=>{p.Cues.Insert(0,new(){Code="M"+(p.Cues.Count+1).ToString("D2")});Save();Render();},true),
    ActionButton("从工程区域导入",()=>_=ImportRegions()),ActionButton("更新合计",Render),ActionButton("导出清单",()=>TextExport("影视 Cue 表",CueSheet45(x)))));
   Paged(p.Cues,(area,c,index)=>{
    var row=Group(area,"Cue  "+(index+1).ToString("D2"));
    var seconds=Numeric(c.Seconds.ToString("0.###"),s=>{
     if(!double.TryParse(s,NumberStyles.Float,CultureInfo.CurrentCulture,out var v)||!double.IsFinite(v)||v<0||v>864000)return false;
     c.Seconds=v;return true;
    },"时长需为非负秒数。");
    row.Children.Add(PColumns(PField("编号",Entry(c.Code,v=>c.Code=v)),PField("场次",Entry(c.Scene,v=>c.Scene=v)),PField("时长（秒）",seconds)));
    row.Children.Add(PColumns(PField("版本",Entry(c.Version,v=>c.Version=v)),PField("交付状态",Choice(CleanStage(c.State),StageList45,v=>c.State=v)),
     PField("操作",PButton("移除",()=>Confirm("移除 Cue",c.Code+"  "+c.Scene,()=>{p.Cues.Remove(c);Save();Render();}),"link"))));
   });
  }
  async Task ImportRegions(){
   string source=x.FileName;
   await host.Busy("读取工程区域",async ct=>{
    var scan=await Task.Run(()=>ReadStructure45(source,ct),ct);
    var existing=p.Cues.Select(c=>c.Code).ToHashSet(Paths30);
    var newRows=scan.Regions.Where(r=>existing.Add(r.Code)).ToArray();
    return ()=>{
     if(!Active||!eq(x.FileName,source))return;
     if(newRows.Length==0){host.Dialog("未发现新区域","只导入已配对并且编号未占用的区域。");return;}
     host.Dialog("核对工程区域","只追加未占用的编号，保留手填版本及进度。",string.Join("\n",newRows.Select(r=>$"{r.Code}    {r.Scene}    {r.Seconds:0.###} s")),"确认导入",()=>{
      p.Cues.AddRange(newRows);Save();Render();
     });
    };
   });
  }
  void Game(){
   var top=Group("游戏声音事件",string.Join("    ",SoundKinds45.Select(s=>s+" "+p.Sounds.Count(t=>t.Kind==s))));
   var controls=Bar();
   foreach(var kind in SoundKinds45)controls.Children.Add(ActionButton("＋ "+kind,()=>{p.Sounds.Insert(0,new(){Kind=kind});Save();Render();}));
   controls.Children.Add(ActionButton("导出清单",()=>TextExport("游戏声音事件",SoundSheet45(x))));
   top.Children.Add(controls);
   Paged(p.Sounds,(area,s,index)=>{
    var row=Group(area,"声音事件  "+(index+1).ToString("D2"));
    row.Children.Add(PColumns(PField("分类",Choice(s.Kind,SoundKinds45,v=>s.Kind=v)),PField("事件名",Entry(s.Name,v=>s.Name=v)),
     PField("场景",Entry(s.Scene,v=>s.Scene=v))));
    row.Children.Add(PField("循环点、变体与触发条件",Entry(s.Note,v=>s.Note=v)));
    row.Children.Add(Bar(Choice(s.State,StageList45,v=>s.State=v),ActionButton("移除",()=>Confirm("移除此事件",s.Kind+"  "+s.Name,()=>{
     p.Sounds.Remove(s);Save();Render();
    }))));
   });
  }
  void Album(){
   string name=x.Album40?.Trim()??"";
   var top=Group("专辑与发行",name==""?"指定专辑后，可以编排曲序和选择封面。":"当前专辑　"+name);
   var names=book.Items.Select(i=>i.Album40?.Trim()).Where(n=>!string.IsNullOrWhiteSpace(n)).Distinct(Paths30).Order().ToArray();
   void Select(string value){x.Album40=value;p.Position=0;}
   var controls=Bar(ActionButton("指定专辑",()=>AskName("指定专辑","同名专辑共用发行信息与曲序。",name,Select),true));
   if(names.Length!=0)controls.Children.Add(Choice("选已有专辑",names,n=>{Select(n);Render();}));
   if(name!="")controls.Children.Add(ActionButton("退出专辑",()=>Confirm("退出该专辑","只移除当前工程的专辑关联。",()=>{Select("");Save();Render();})));
   if(name!="")controls.Children.Add(ActionButton("按曲序试听",()=>host.PlayAlbum50(name)));
   top.Children.Add(controls);
   if(name=="")return;
   var album=book.Albums45.FirstOrDefault(a=>eq(a.Name,name))??new AlbumCard45{Name=name};
   void Keep(){if(!book.Albums45.Contains(album))book.Albums45.Add(album);}
   var tracks=AlbumTracks45(book,name);
   var art=tracks.FirstOrDefault(t=>t.ProjectId==album.CoverId)??tracks.FirstOrDefault();
   var meta=new StackPanel();
   meta.Children.Add(PText($"完成 {tracks.Count(t=>t.Finished30)} / {tracks.Length} 首",16,"coral",true));
   meta.Children.Add(Hint("每部作品仅按主工程计入曲序。主工程封面和状态随档案更新。"));
   meta.Children.Add(PColumns(PField("艺术家",Entry(album.Artist,v=>{album.Artist=v;Keep();})),PField("发行日期",Entry(album.Release,v=>{album.Release=v;Keep();}))));
   meta.Children.Add(PColumns(PField("厂牌",Entry(album.Label,v=>{album.Label=v;Keep();})),PField("发行编号",Entry(album.Catalog,v=>{album.Catalog=v;Keep();}))));
   if(art!=null){
    var row=new DockPanel{Margin=new Thickness(0,10,0,0)};
    row.Children.Add(new Border{Width=142,Height=142,CornerRadius=new CornerRadius(8),Margin=new Thickness(0,0,15,0),Background=art.Jacket,ToolTip="封面来自 "+art.CardTitle30});
    row.Children.Add(meta);top.Children.Add(row);
    top.Children.Add(ActionButton("编辑封面来源作品",()=>host.EditCover40(art)));
   }else top.Children.Add(meta);
   if(!tracks.Contains(x))top.Children.Add(Hint("当前为分支，如需列入本专辑，请为对应主工程指定专辑或设为主工程。"));
   Paged(tracks,(area,t,index)=>{
    var row=Group(area,$"{index+1:D2}    {t.CardTitle30}",t.Status+(t==art?"    ·    专辑封面":""));
    void Move(int to){OrderTrack45(tracks,index,to);Save();Render();}
    row.Children.Add(Bar(ActionButton("上移",()=>Move(index-1)),ActionButton("下移",()=>Move(index+1)),
     ActionButton("用作封面",()=>{Keep();album.CoverId=t.ProjectId;Save();Render();}),ActionButton("作品档案",()=>host.OpenDossier(t))));
   });
  }
 }
}
