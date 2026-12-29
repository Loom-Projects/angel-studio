// 留声室右栏在队列、时间批注和对照工具间切换。小窗时只滚动右栏内容，播放按钮与波形始终可用。
// 色彩全部跟随书房日夜资源，盲听时同时遮住封面、文件名、悬停说明和队列。
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
namespace Angel;
public partial class Study {
 sealed partial class ListeningRoom30 {
  Grid tracks40;
  readonly StackPanel inspector=new();
  readonly ScrollViewer scroll40=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  readonly TextBlock listHint=Text30("",13,false,"sub");
  readonly Canvas marks=new(){IsHitTestVisible=false};
  Button loopButton,addNote,listButton,manageList,blindButton;
  readonly Button[] tabs=new Button[4];
  readonly TextBox noteText=new(){MaxLength=420,Padding=new Thickness(8),MinHeight=58,MaxHeight=104,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  readonly TextBox offsetText=new(){MaxLength=14,Padding=new Thickness(7,6,7,6)};
  readonly TextBox memoText=new(){MaxLength=960,Padding=new Thickness(8),MinHeight=70,MaxHeight=135,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  (ListenTrack30 song,double seconds)? noteAnchor;
  int panel;
  bool settingMemo;
  static string Precise(double seconds)=>Stamp(seconds)+"."+Math.Floor(seconds*1000%1000).ToString("000");
  static void Accent(Button b,bool on){
   b.SetResourceReference(Control.ForegroundProperty,on?"coral":"ink");
   b.SetResourceReference(Control.BackgroundProperty,on?"selected":"panel2");
   b.FontWeight=on?FontWeights.DemiBold:FontWeights.Normal;
  }
  static Grid Columns40(params FrameworkElement[] children){
   var row=new Grid();
   for(int i=0;i<children.Length;i++){
    row.ColumnDefinitions.Add(new ColumnDefinition());
    Place(row,children[i],0,i,new Thickness(i==0?0:3,0,i==children.Length-1?0:3,0));
   }
   return row;
  }
  void Header40(DockPanel heading){
   loopButton=Button30("区间  ▾",LoopMenu,"","按住 Shift 拖动波形，或选择当前播放位置设置起止点");
   addNote=Button30("＋  批注",()=>BeginNote(start),"","在当前播放时间写一条批注");
   foreach(var b in new[]{loopButton,addNote}){
    b.Margin=new Thickness(0,0,8,0);DockAdd(heading,b,Dock.Right);
   }
  }
  Grid Side40(Grid body){
   var side=Rows(0,1);Place(body,Card(side,new Thickness(13,13,13,12)),0,2);
   string[] labels=["队列","批注","A / B","审听"];
   for(int i=0;i<tabs.Length;i++){
    int id=i;tabs[i]=Button30(labels[i],()=>ShowPanel(id));
    tabs[i].Padding=new Thickness(3,8,3,8);
   }
   Place(side,Columns40(tabs),0,0,new Thickness(0,0,0,9));
   tracks40=Rows(0,0,1,0);Place(side,tracks40,1);
   var top=new DockPanel();
   var plus=Button30("＋",()=>ListEditor(null,null),"link","新建播放列表");
   manageList=Button30("•••",ListMore,"link","列表操作");
   foreach(var b in new[]{manageList,plus}){b.Padding=new Thickness(8,6,8,6);DockAdd(top,b,Dock.Right);}
   listButton=Button30("全部试听   ▾",PickList,"link","切换播放列表");
   listButton.FontSize=15;listButton.Padding=new Thickness(3,6,3,6);listButton.FontWeight=FontWeights.DemiBold;
   listButton.HorizontalContentAlignment=HorizontalAlignment.Left;
   top.Children.Add(listButton);Place(tracks40,top);
   listHint.IsHitTestVisible=false;listHint.VerticalAlignment=VerticalAlignment.Center;listHint.TextAlignment=TextAlignment.Center;
   scroll40.Content=inspector;scroll40.Visibility=Visibility.Collapsed;Place(side,scroll40,1);
   noteText.TextChanged+=(_,_)=>DraftTyped45();
   noteText.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;SaveNote();}};
   offsetText.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;ReadOffset();}};
   memoText.TextChanged+=(_,_)=>{if(!settingMemo&&B!=null&&ready&&!blind)SaveChoice(pair?.Preferred??"",memoText.Text);};
   Accent(tabs[0],true);
   return tracks40;
  }
  void Controls40(){
   if(loopButton==null)return;
   addNote.IsEnabled=ready&&!Masked45;loopButton.IsEnabled=ready;
   loopButton.Content=Looping?"循环中  ▾":"区间  ▾";
   Accent(loopButton,Looping);
   tabs[0].IsEnabled=tabs[1].IsEnabled=!Masked45;tabs[2].IsEnabled=!blindMatrix45;tabs[3].IsEnabled=!blind;
   if(Masked45){
    name.Text="盲听中";name.ToolTip=null;subtitle.Text="版本名称与封面已隐藏";subtitle.ToolTip=null;
    subtitle.SetResourceReference(TextBlock.ForegroundProperty,"sub");
    art.SetResourceReference(Border.BackgroundProperty,"panel2");
    var letter=Text30(blindMatrix45?MatrixLabel45(A):ShownB?"B":"A",57,true,"coral");
    letter.VerticalAlignment=VerticalAlignment.Center;letter.HorizontalAlignment=HorizontalAlignment.Center;art.Child=letter;
    star.Visibility=removeB.Visibility=Visibility.Collapsed;
    pickA.Content="A    试听";pickB.Content="B    试听";
    pickA.ToolTip="盲听 A";pickB.ToolTip="盲听 B";
    if(blindMatrix45){pickA.Content=MatrixLabel45(A);pickB.Content="从右侧切换";pickA.IsEnabled=pickB.IsEnabled=false;}
   }else if(A!=null){
    name.Text=A.Name;name.ToolTip=A.Audio;art.Child=null;art.Background=A.Item.Jacket;
    star.Visibility=Visibility.Visible;
   }
  }
  void ShowPanel(int id){
   if(blind&&id!=2||blindMatrix45&&id!=5)return;
   if(id!=panel)CancelTools50();
   if(id!=4)CancelMeter45();
   if(id!=5&&panel==5)CloseMatrix45();
   bool redrawChanges=panel==8||id==8;
   panel=id;if(redrawChanges)RenderMarks();
   for(int i=0;i<tabs.Length;i++)Accent(tabs[i],i==Math.Min(id,3));
   tracks40.Visibility=id==0?Visibility.Visible:Visibility.Collapsed;
   scroll40.Visibility=id==0?Visibility.Collapsed:Visibility.Visible;
   if(id==0){inspector.Children.Clear();Filter();}
   else{RefreshPanel40();scroll40.ScrollToTop();}
  }
  void RefreshPanel40(){
   if(panel==0)return;
   // 可复用的文本框必须先从旧容器解除父子关系，再将它们放入新的 WPF 可视树。
   foreach(var t in new[]{noteText,offsetText,memoText})if(t.Parent is Panel p)p.Children.Remove(t);
   inspector.Children.Clear();
   if(panel>=6&&!Masked45){DrawTools50();return;}
   // 盲听随机切换时也会短暂经过加载页。此处不可显示缺失音频页中的原始项目名和历史批注。
   if(!ready){if(Masked45)Hint("正在切换试听版本…");else if(panel>=3&&missing45!=null)NoExport45();else Hint("请先在播放列表选择一份可用的导出。");return;}
   if(panel==1)DrawNotes();else if(panel==2)DrawComparison();else DrawReview45();
  }
  void AddControl(FrameworkElement e,int top=9){
   e.Margin=new Thickness(0,top,2,0);inspector.Children.Add(e);
  }
  void Hint(string text,string color="sub"){
   var note=Text30(text,12,false,color);note.TextWrapping=TextWrapping.Wrap;note.LineHeight=19;AddControl(note,5);
  }
  static Button Small(string title,Action task,string tip=null){
   var b=Button30(title,task,"",tip);b.Padding=new Thickness(6,7,6,7);return b;
  }
  void PickList(){
   var choices=presets40.Concat(State.Lists.Select(l=>l.Name));
   owner.Menu(listButton,choices,label=>SwitchList(State.Lists.FirstOrDefault(l=>l.Name==label)?.Id??label));
  }
  void AddMenu40(Button anchor,ListenTrack30 song){
   string create="＋  新建列表并加入";
   var choices=State.Lists.Where(l=>!l.Keys.Contains(song.Key)).ToArray();
   owner.Menu(anchor,choices.Select(l=>l.Name).Append(create),key=>{
    if(key==create){ListEditor(null,song);return;}
    var list=choices.First(l=>l.Name==key);AddToList(list,song);
    owner.Say("已将「"+song.Name+"」加入「"+list.Name+"」。");Filter();
   });
  }
  void ListMore(){
   var titles=new List<string>();
   if(A!=null)titles.Add("将当前作品加入…");
   titles.Add("把当前结果另存为列表");
   if(ActiveList!=null)titles.AddRange(["重命名列表","删除列表…"]);
   owner.Menu(manageList,titles,label=>{
    var list=ActiveList;
    if(label.StartsWith("将"))AddMenu40(manageList,A);
    else if(label.StartsWith("把"))ListEditor(null,null,true);
    else if(label.StartsWith("重"))ListEditor(list,null);
    else if(list!=null)owner.Dialog("删除播放列表","移除「"+list.Name+"」及其排序。","工程、导出、批注和其他播放列表仍会保留。","确认删除",()=>DeleteList(list));
   });
  }
  void ListEditor(ListenList40 existing,ListenTrack30 add,bool copy=false){
   var snapshot=copy?queue.Items.Cast<ListenTrack30>().ToArray():[];
   var text=new TextBox{Text=existing?.Name??"",MaxLength=32,Padding=new Thickness(8)};
   var heading=Text30(existing==null?"新建播放列表":"重命名播放列表",16,true);
   var error=Text30("名称不超过 32 字。",12,false,"sub");
   tracks40.Visibility=Visibility.Collapsed;scroll40.Visibility=Visibility.Visible;
   inspector.Children.Clear();AddControl(heading);AddControl(text);AddControl(error);
   if(copy)Hint("保存当前 "+snapshot.Length+" 首的顺序。");
   if(add!=null)Hint("加入  "+add.Name);
   void Commit(){
    var value=text.Text.Trim();
    if(value==""||value.StartsWith("＋")||presets40.Contains(value)||State.Lists.Any(l=>l!=existing&&eq(value,l.Name))){
     error.Text="请填写一个未用过的名称。";return;
    }
    var list=existing??NewList(value,add);list.Name=value;
    foreach(var song in snapshot)AddToList(list,song);
    owner.Save();SwitchList(list.Id);ShowPanel(0);
   }
   AddControl(Columns40(Small("取消",()=>ShowPanel(0)),Button30("保存",Commit,"primary")));
   text.KeyDown+=(_,e)=>{if(e.Key==Key.Enter)Commit();else if(e.Key==Key.Escape)ShowPanel(0);else return;e.Handled=true;};
   text.Focus();text.SelectAll();
  }

  void ReadOffset(){
   if(!double.TryParse(offsetText.Text.Trim(),NumberStyles.Float,CultureInfo.CurrentCulture,out double ms)&&
      !double.TryParse(offsetText.Text.Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out ms)){
    owner.Say("请输入毫秒数，例如 120 或 -80。");return;
   }
   ApplyShift(ms/1000);
  }
  void DrawComparison(){
   if(!Masked45)AddControl(Columns40(Small("与上次对照",CompareLast50),Small("变化定位",()=>ShowTools50(8))),3);
   if(B==null){
    AddControl(Text30("选择 B 版",16,true));
    Hint("在队列点另一份导出右侧的 B，或从本机选择文件。");
    AddControl(Button30("从本机选对照",()=>PickFiles(true),"primary"));
    var history=State.Pairs.Where(p=>p.A==A.Key||p.B==A.Key).Reverse();
    foreach(var entry in history){
     var other=all.FirstOrDefault(t=>t.Key==(entry.A==A.Key?entry.B:entry.A));
     if(other==null)continue;
     var b=Small("继续对照    "+other.Name,()=>_=Compare(other));b.Content=Ellipsis("继续对照    "+other.Name);AddControl(b,17);
     if(entry.Memo!="")Hint(entry.Memo);
    }
    return;
   }
   string caption=matching!=null?"取消测量":matched?"音量已匹配":"匹配音量";
   var level=Small(caption,()=>_=Match40(),"比较共同区间的 RMS，只衰减更响的一版。");
   blindButton=Small(blind?"揭晓版本":"盲听",()=>SetBlind(!blind));
   Accent(level,matched);Accent(blindButton,blind);
   AddControl(Columns40(level,blindButton),3);
   if(!blind)Hint("电平匹配使用共同区间 RMS。多版本 LUFS 对比请打开审听矩阵。");
   if(!blind){
    if(matched)Hint($"增益    A   {20*Math.Log10(gainA):0.0;−0.0;0.0} dB      B   {20*Math.Log10(gainB):0.0;−0.0;0.0} dB");
    AddControl(Text30("B 起始偏移   /   毫秒",13,true),14);
    var edit=new DockPanel();
    offsetText.Text=(shift*1000).ToString("0.###");
    var apply=Small("应用",ReadOffset);apply.Margin=new Thickness(6,0,0,0);DockAdd(edit,apply,Dock.Right);
    edit.Children.Add(offsetText);AddControl(edit,6);
    Hint("正数跳过 B 开头，负数跳过 A 开头。");
   }else Hint("每次随机分配 A 和 B。用键盘切换，选定偏好后揭晓。");
   AddControl(Text30("更喜欢哪一版",13,true),14);
   Button Prefer(bool visibleB){
    string key=(visibleB^flip)?B.Key:A.Key;
    var b=Small(visibleB?"偏好 B":"偏好 A",()=>{
     SaveChoice(pair?.Preferred==key&&(!blind||blindVoted)?"":key,pair?.Memo??"");
     blindVoted=blind;RefreshPanel40();
    },"再次点击可取消偏好");
    Accent(b,pair?.Preferred==key&&(!blind||blindVoted));return b;
   }
   AddControl(Columns40(Prefer(false),Prefer(true)),6);
   if(!blind){
    AddControl(Text30("对照备注    ·    自动保存",13,true),15);
    settingMemo=true;memoText.Text=pair?.Memo??"";settingMemo=false;AddControl(memoText,6);
   }
  }
  bool blindVoted;
 }
}
