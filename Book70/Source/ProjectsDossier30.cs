// 作品档案在看板的内容区域内编辑，复用书房本地索引的自动保存和修复机制。
// 输入只回写本次捕获的对象，不借用工程库列表的 selected，避免两页切换时改错工程。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
namespace Angel;

public partial class Study {
 // 用与主题一致的折叠按钮取代系统 Expander。打开或关闭段落时不销毁输入框。
 static Border FoldSection30(string title,UIElement contents,bool expanded){
  var stack=new StackPanel();
  var toggle=PButton("",null,"link");toggle.Padding=new Thickness(0,4,0,5);
  toggle.HorizontalContentAlignment=HorizontalAlignment.Left;toggle.FontWeight=FontWeights.DemiBold;toggle.FontSize=16;
  void Draw(){toggle.Content=(expanded?"⌄   ":"›    ")+title;contents.Visibility=Vis(expanded);}
  toggle.Click+=(_,_)=>{expanded=!expanded;Draw();};Draw();
  stack.Children.Add(toggle);stack.Children.Add(contents);
  var card=PCard(stack,16);card.Margin=new Thickness(0,0,0,11);return card;
 }

 // 日历只保存本地日期，跨时区使用不会把截止时间解释成 UTC 的前一天。
 Button DateChoice30(DateTime? initial,Action<DateTime?> apply){
  DateTime? value=initial?.Date;
  var button=PButton("",null);
  void Render()=>button.Content=(value?.ToString("yyyy.MM.dd")??"未设置")+"  ▾";
  void Choose(DateTime? date){value=date?.Date;apply(value);Save();Render();}
  button.Click+=(_,_)=>Menu(button,["选择日期…","今天","明天","一周后","清除日期"],answer=>{
   if(answer=="清除日期"){Choose(null);return;}
   if(answer!="选择日期…"){Choose(DateTime.Today.AddDays(answer=="今天"?0:answer=="明天"?1:7));return;}
   // 日期选择器用局部弹层，不接管系统区域或工作台的按键。
   var calendar=new Calendar{SelectedDate=value,DisplayDate=value??DateTime.Today,Foreground=Brushes.Black,Background=Brushes.White};
   var box=new StackPanel();box.Children.Add(calendar);var popup=openMenu=new Popup{
    PlacementTarget=button,Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true,Child=PCard(box,9)};
   var commit=PButton("确定",()=>{if(calendar.SelectedDate.HasValue)Choose(calendar.SelectedDate);popup.IsOpen=false;},"primary");
   box.Children.Add(commit);popup.Closed+=(_,_)=>{if(openMenu==popup)openMenu=null;popup.Child=null;};
   popup.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape)popup.IsOpen=false;};
   popup.IsOpen=true;
  });
  Render();return button;
 }

 // 各类视图的入口都可以直接定位到档案。原有「档案与试听」仍负责波形、工程结构比较和组关联。
 void OpenDossier(TrackFile item){
  if(item==null||!data.Items.Contains(item)){Say("工程已移出书房，请重新选择。");return;}
  EndBoardWork30();DismissMenu();
  Go30(BoardRoot,BoardNav,"作品档案");BoardRoot.Children.Clear();
  NormalizeVersions30();dossierItem30=item;
  var info=item.Dossier;
  var page=new DockPanel();BoardRoot.Children.Add(page);
  var top=new DockPanel{Margin=new Thickness(0,9,0,14)};DockPanel.SetDock(top,Dock.Top);page.Children.Add(top);
  var back=PButton("‹  看板",()=>BoardPage(null,null),"link");back.Margin=new Thickness(0,0,9,0);top.Children.Add(back);
  PRight(top,PButton("留声室",()=>ListenFrom(item),"primary"));
  PRight(top,PButton("档案与试听",()=>GoTo(item)));
  var more40=PButton("更多 ▾",null);more40.Click+=(_,_)=>MoreMenu40(item,more40);PRight(top,more40);
  if(HasSourceIdea(item))PRight(top,PButton("来源灵感",()=>OpenSourceIdea(item)));
  var heading=PText(item.Title,22,"ink",true);heading.ToolTip=item.FileName;top.Children.Add(heading);
  var halves=new Grid();
  halves.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.45,GridUnitType.Star)});
  halves.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star),MinWidth=290});
  var left=new StackPanel{Margin=new Thickness(0,0,6,0)};
  var right=new StackPanel{Margin=new Thickness(6,0,0,0)};
  halves.Children.Add(left);halves.Children.Add(right);Grid.SetColumn(right,1);
  page.Children.Add(new ScrollViewer{Content=halves,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  // 左列以进度/待办优先，未展开的团队和交付字段也直接保存在作品下，不影响原文件。
  var summary=PText("",12,"sub");summary.Margin=new Thickness(4,9,0,11);summary.ToolTip=item.FileName;
  void StatusSummary()=>summary.Text=item.Modified==default?"工程离线，仍可编辑档案":item.CardGroup30+"    "+item.DateLabel;
  StatusSummary();
  left.Children.Add(FoldSection30("进度与待办",ProjectTasksPane30(item,StatusSummary),true));
  var creative=new StackPanel();
  TextBox EditField(string current,Action<string> update,bool multiline=false){
   var box=PEditor(current,multiline?8000:160,multiline);
   box.TextChanged+=(_,_)=>{update(box.Text);Save();};return box;
  }
  creative.Children.Add(PColumns(PField("作品名",EditField(info.Title,v=>info.Title=v)),PField("别名",EditField(info.Alias,v=>info.Alias=v))));
  var bpm=EditField(info.Tempo,v=>info.Tempo=v);var meter=EditField(info.Meter,v=>info.Meter=v);
  creative.Children.Add(PColumns(PField("速度  BPM",bpm),PField("拍号",meter),PField("调性",EditField(info.Key,v=>info.Key=v))));
  var read=PButton("从工程补全速度与拍号",null,"link");read.HorizontalAlignment=HorizontalAlignment.Left;read.Margin=new Thickness(0,4,0,0);
  read.Click+=async(_,_)=>{
   // 允许脱机编辑，读失败时保留手填值。慢速硬盘返回时可能已经看了另一份档案。
   read.IsEnabled=false;var r=await Scan(item.FileName,default);read.IsEnabled=true;
   if(dossierItem30!=item||!read.IsVisible)return;
   if(!r.Ok){Say("读取失败，手填内容已保留。"+r.Error);return;}
   bool changed=false;
   if(string.IsNullOrWhiteSpace(bpm.Text)&&r.Tempo!="—"){bpm.Text=r.Tempo;changed=true;}
   if(string.IsNullOrWhiteSpace(meter.Text)&&r.Meter!="—"){meter.Text=r.Meter;changed=true;}
   Say(changed?"已补全空白字段，保留手填内容。":"没有可补全的空白字段。");
  };
  creative.Children.Add(read);
  creative.Children.Add(PColumns(PField("创作日期",DateChoice30(info.Created,d=>info.Created=d)),PField("曲风",EditField(info.Genre,v=>info.Genre=v)),PField("情绪",EditField(info.Mood,v=>info.Mood=v))));
  creative.Children.Add(PField("用途",EditField(info.Use,v=>info.Use=v)));
  left.Children.Add(FoldSection30("作品信息",creative,true));
  var team=new StackPanel();
  team.Children.Add(PColumns(PField("作曲",EditField(info.Music,v=>info.Music=v)),PField("编曲",EditField(info.Arrangement,v=>info.Arrangement=v)),PField("混音",EditField(info.Mix,v=>info.Mix=v))));
  team.Children.Add(PField("委托方",EditField(info.Client,v=>info.Client=v)));
  team.Children.Add(PField("参考曲与资料说明",EditField(info.Reference,v=>info.Reference=v,true)));
  team.Children.Add(PField("最终交付文件与要求",EditField(info.Delivery,v=>info.Delivery=v,true)));
  team.Children.Add(PField("创作备注",EditField(info.Note,v=>info.Note=v,true)));
  left.Children.Add(FoldSection30("人员与交付",team,false));

  var banner=new Border{Background=item.Jacket,Height=106,CornerRadius=new CornerRadius(10),ClipToBounds=true};
  right.Children.Add(banner);
  right.Children.Add(summary);
  var version=new StackPanel();
  void DrawHistory(){
   version.Children.Clear();
   var peers=Versions(item);
   var byId=peers.ToDictionary(x=>x.ProjectId);
   var top=PColumns(PButton(item.IsMainVersion?"★  主版本":"设为主版本",()=>{MainVersion30(item);DrawHistory();}),
    PButton(item.DeliveryLocked?"已锁定交付":"标记交付锁",()=>{
     item.DeliveryLocked=!item.DeliveryLocked;Save();DrawHistory();
     Say("交付锁仅用于识别最终版本，不更改磁盘文件或权限。");
    }));
   top.Margin=new Thickness(0,6,0,0);version.Children.Add(top);
   if(item.IsMainVersion)((Button)top.Children[0]).SetResourceReference(ForegroundProperty,"coral");
   if(item.DeliveryLocked)((Button)top.Children[1]).SetResourceReference(ForegroundProperty,"coral");
   var parent=byId.GetValueOrDefault(item.ParentVersionId??"");
   var relation=PButton("源自　"+(parent?.Title??"未指定")+"  ▾",null);
   relation.HorizontalContentAlignment=HorizontalAlignment.Left;relation.Margin=new Thickness(0,9,0,5);
   relation.ToolTip=parent?.FileName??"请选择此工程基于哪份版本修改";
   relation.Click+=(_,_)=>{
    // 同名项目也要能逐项选择。用序号标记本次菜单内的版本，并带上所在目录名。
    var valid=peers.Where(x=>x!=item&&CanParent30(item,x,byId)).ToList();
    string[] labels=valid.Select((x,i)=>$"{i+1:00}    {x.Title}　{Path.GetFileName(x.Dir)}").Prepend("不指定父版本").ToArray();
    Menu(relation,labels,label=>{
     int index=Array.IndexOf(labels,label)-1;
     if(SetParent30(item,index<0?null:valid[index]))DrawHistory();else Say("不能创建循环或跨作品的版本关联。");
    });
   };
   version.Children.Add(relation);
   var tip=PText(peers.Count==1?"去「档案与试听」关联其他版本。":"先指定父版本，再查看分支关系。",12,"sub");
   tip.Margin=new Thickness(0,4,0,7);version.Children.Add(tip);
   var tree=new StackPanel();version.Children.Add(new ScrollViewer{Content=tree,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=200});
   foreach(var (branch,depth) in Branches30(peers)){
    var row=PButton("",()=>{if(branch!=item)OpenDossier(branch);},"link");row.Padding=new Thickness(7,7,7,7);
    row.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    var line=new DockPanel();
    if(branch.IsMainVersion||branch.DeliveryLocked)PRight(line,PText((branch.IsMainVersion?"★ ":"")+(branch.DeliveryLocked?"交付":""),12,"gold",true));
    var cap=PText((depth==0?"":"└  ")+branch.Title,13,item==branch?"coral":"ink",item==branch);
    cap.Margin=new Thickness(Math.Min(6,depth)*10,0,0,0);line.Children.Add(cap);row.Content=line;
    row.ToolTip=branch.FileName+(branch.RevisionNote==""?"":"\n"+branch.RevisionNote);
    if(branch==item)row.SetResourceReference(BackgroundProperty,"selected");
    tree.Children.Add(row);
   }
  }
  DrawHistory();
  var revision=EditField(item.RevisionNote,v=>item.RevisionNote=v,true);
  var infoPane=new StackPanel();infoPane.Children.Add(version);infoPane.Children.Add(PField("本版修改说明",revision));
  right.Children.Add(FoldSection30("版本关系",infoPane,true));
  Say("档案、任务和版本说明自动保存在书房。原工程保持不变。");
 }

 // 完成进度随勾选实时更新。删除任务需显式点击或确认，不把 Enter 当成移除操作。
 StackPanel ProjectTasksPane30(TrackFile item,Action updateStatus){
  var stack=new StackPanel();var tasks=item.ProjectTasks;
  var status=PButton(item.Status+"  ▾",null);var priority=PButton(Priorities30[item.Priority]+"  ▾",null);
  status.Click+=(_,_)=>Menu(status,stages,v=>{ChangeStage30(item,v);status.Content=item.Status+"  ▾";updateStatus();});
  priority.Click+=(_,_)=>Menu(priority,Priorities30,v=>{item.Priority=Array.IndexOf(Priorities30,v);priority.Content=v+"  ▾";Save();});
  stack.Children.Add(PColumns(PField("进度",status),PField("截止日期",DateChoice30(item.DueDate,d=>item.DueDate=d)),PField("优先级",priority)));
  var progress=PText("",12,"sub");progress.Margin=new Thickness(0,13,0,4);stack.Children.Add(progress);
  var rows=new StackPanel();stack.Children.Add(rows);
  void Summary()=>progress.Text=tasks.Count==0?"还没有任务":$"已完成 {item.TaskCount30} / {tasks.Count} 项";
  void Draw(){
   rows.Children.Clear();Summary();
   foreach(var task in tasks){
    var row=new DockPanel{Margin=new Thickness(0,2,0,2)};
    var tick=new CheckBox{IsChecked=task.Done,Style=(Style)Resources["pickStyle"],Margin=new Thickness(0,0,9,0),VerticalAlignment=VerticalAlignment.Center,ToolTip="切换任务完成状态"};
    var remove=PButton("×",()=>Dialog("移除任务","确认从此工程的待办列表移除这项任务？",task.Name,"移除",()=>{tasks.Remove(task);Draw();Save();}),"link");
    remove.ToolTip="移除任务";PRight(row,remove);row.Children.Add(tick);
    var label=PEditor(task.Name,220);label.Background=Brushes.Transparent;label.BorderThickness=new Thickness(0);label.Padding=new Thickness(2);label.MinHeight=28;
    void Style(){label.Opacity=task.Done?.6:1;label.TextDecorations=task.Done?TextDecorations.Strikethrough:null;}
    tick.Click+=(_,_)=>{task.Done=tick.IsChecked==true;Style();Summary();Save();};
    label.TextChanged+=(_,_)=>{if(!string.IsNullOrWhiteSpace(label.Text)){task.Name=label.Text.Trim();Save();}};
    label.LostKeyboardFocus+=(_,_)=>label.Text=task.Name;
    Style();row.Children.Add(label);rows.Children.Add(row);
   }
  }
  Draw();
  var addRow=new DockPanel{Margin=new Thickness(0,7,0,0)};var name=PEditor("",220);
  name.ToolTip="输入任务，回车添加";
  void Add(){
   string text=name.Text.Trim();
   if(text==""){name.Focus();return;}
   tasks.Add(new ProjectTask30{Name=text});name.Clear();Draw();Save();name.Focus();
  }
  name.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;Add();}};
  PRight(addRow,PButton("＋ 添加任务",Add));addRow.Children.Add(name);stack.Children.Add(addRow);return stack;
 }
}
