// 6.2 画布交互。入口是 Wall60 创建的 WallDesk60，每次打开独立持有选择集、视口和撤销历史。
// 只在 Commit 时修改书房；笔划尚未完成时离开页面会结束当前笔划，媒体生命周期见 WallPreviewStudio70。
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using Path=System.IO.Path;
namespace Angel;
public partial class Study{
 sealed partial class WallDesk60{
  readonly Canvas paint70=new(){IsHitTestVisible=false};
  readonly Canvas map70=new(){Width=136,Height=82,ClipToBounds=true,Cursor=Cursors.Cross,ToolTip="点按定位，双击还原全景"};
  readonly HashSet<Token60> chosen70=[];
  readonly TextBlock count70=PText("",12,"sub");
  readonly List<byte[]> memory70=[];
  Button back70,next70,pen70;
  int index70=-1,penTone70=-1;
  double originX70,originY70;
  Rect range70;
  Border mapBox70;
  bool mapOn70=true;
  // 以压缩前的字节数限制可撤销的本页记录。序列化对象是单墙纯资料，不携带控件、图像或附件字节。
  void StartHistory70(){memory70.Clear();index70=-1;Remember70();}
  // 历史保存墙面数据快照，排除临时选区、解码器和视口。相同状态不截断重做链。
  // 41 个状态包含当前页。超出内存预算时总要留下当前状态，以便下一次编辑仍有锚点。
  void Remember70(){
   byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(board);
   if(index70>=0&&memory70[index70].AsSpan().SequenceEqual(bytes))return;
   memory70.RemoveRange(index70+1,memory70.Count-index70-1);
   memory70.Add(bytes);
   long total=memory70.Sum(b=>(long)b.Length);
   while(memory70.Count>1&&(memory70.Count>41||total>8*1024*1024)){total-=memory70[0].Length;memory70.RemoveAt(0);}
   index70=memory70.Count-1;HistoryButtons70();
  }
  void HistoryButtons70(){
   if(back70==null)return;
   back70.IsEnabled=index70>0;next70.IsEnabled=index70<memory70.Count-1;
  }
  public void Step70(int n){
   if(!Alive||paper.IsMouseCaptureWithin||index70+n<0||index70+n>=memory70.Count)return;
   // 不替换 Board 本身，避免旧编辑器或外部查找失去稳定的 ID。工程创建等跨实体行为不随墙面撤销。
   var previous=JsonSerializer.Deserialize<Board60>(memory70[index70+n]);
   index70+=n;board.Cards=previous.Cards;board.Lines=previous.Lines;board.Ink70=previous.Ink70;
   inspector.Visibility=Visibility.Collapsed;origin=active=null;chosen70.Clear();
   host.Save();HistoryButtons70();Render();
  }
  public bool Shortcut70(Key key){
   if(!Alive||key is not (Key.Z or Key.Y or Key.A or Key.D))return false;
   if(paper.IsMouseCaptureWithin)return true;
   if(key==Key.Z||key==Key.Y)Step70(key==Key.Z?-1:1);
   else if(key==Key.A){chosen70.UnionWith(board.Cards);active??=chosen70.FirstOrDefault();Selection70();}
   else Clone70();
   return true;
  }
  public bool SelectById70(string id){
   var item=board.Cards.FirstOrDefault(c=>c.Id==id);
   if(item==null)return false;
   Select(item);tiles[item].BringIntoView();return true;
  }
  void AddStudioTools70(WrapPanel bar){
   var arrange=Btn("排列  ▾",null);
   arrange.Click+=(_,_)=>{
    var locks=chosen70.Any(x=>x.Locked70)?"解锁位置":"锁定位置";
    host.Menu(arrange,["全选卡片","复制所选","编组 / 区域","解除编组",locks,"左边对齐","顶部对齐","等距排开","从墙移除"],name=>{
     if(name=="全选卡片"){Shortcut70(Key.A);return;}
     if(chosen70.Count==0){host.Say("请先选中卡片。按 Shift 在空白处拖出选框。");return;}
     if(name=="复制所选"){Clone70();return;}
     if(name=="编组 / 区域"){
      host.Dialog("设置区域","同一区域显示同色底板，按住 Shift 拖动整组。","","保存",()=>{
       var label=host.SheetInput.Text.Trim();if(label!="")Group70(label);
      },true);host.SheetInput.MaxLength=50;host.SheetInput.Text=active?.Band??"";return;
     }
     if(name=="从墙移除"){
      host.Dialog("移除所选卡片","只解除与当前墙的联系，附件与原始工程不变。",chosen70.Count+" 张卡片","移除",()=>{
       foreach(var c in chosen70)RemoveCard60(board,c);
       Select(null);Commit();Render();
      });return;
     }
     if(name=="解除编组")Group70("");
     else if(name==locks){foreach(var c in chosen70)c.Locked70=locks=="锁定位置";Commit();Render();}
     else Align70(name);
    });
   };
   pen70=Btn("画笔  ▾",null);
   string[] inks=["朱红","青蓝","琥珀","淡紫","靛青","玫红"];
   pen70.Click+=(_,_)=>host.Menu(pen70,["返回移动",..inks,"撤下最后一笔","清空笔迹"],name=>{
    if(name=="撤下最后一笔"&&board.Ink70.Count>0){board.Ink70.RemoveAt(board.Ink70.Count-1);Commit();Draw();}
    if(name=="清空笔迹"&&board.Ink70.Count>0)host.Dialog(name,"当前墙的笔迹将被移除，保留所有卡片。","","清空",()=>{board.Ink70.Clear();Commit();Draw();});
    penTone70=Array.IndexOf(inks,name);paper.Cursor=penTone70>=0?Cursors.Pen:Cursors.Arrow;
    pen70.Content=penTone70>=0?inks[penTone70]+"  ▾":"画笔  ▾";
    if(penTone70>=0)host.Say("在墙上自由书写。右键结束画笔，也可从画笔菜单返回移动。");
   });
   var more=Btn("更多  ▾",null);
   more.Click+=(_,_)=>host.Menu(more,[mapOn70?"隐藏小地图":"显示小地图","回访旧灵感","使用说明"],name=>{
    if(name=="回访旧灵感")host.RediscoverPage60();
    else if(name=="使用说明")host.Dialog("灵感墙 2.0","选中卡片后可复制、编组和对齐。","Shift 拖空白框选，Ctrl 点选增减，Shift 拖卡片移动整组。\nCtrl+A 全选，Ctrl+D 复制，Ctrl+Z / Y 撤销和重做。\n双击图片卡片取色，双击视频卡片编辑预览时间。通过「开题」可创建全新草稿。\n离开此墙后，墙面专属的撤销记录结束。");
    else{mapOn70=!mapOn70;mapBox70.Visibility=mapOn70?Visibility.Visible:Visibility.Collapsed;}
   });
   back70=Btn("撤销",()=>Step70(-1));next70=Btn("重做",()=>Step70(1));HistoryButtons70();
   count70.VerticalAlignment=VerticalAlignment.Center;count70.Margin=new Thickness(3,0,2,0);
   foreach(var item in new UIElement[]{arrange,pen70,back70,next70,Btn("开题",NewProject70),more,count70})bar.Children.Add(item);
   foreach(var btn in bar.Children.OfType<Button>()){btn.Padding=new Thickness(11,6,11,6);btn.Margin=new Thickness(0,2,6,2);}
  }
  void Selection70(){
   if(active!=null&&!chosen70.Contains(active))active=chosen70.LastOrDefault();
   count70.Text=chosen70.Count>0?$"{chosen70.Count} / {board.Cards.Count}":$"{board.Cards.Count} 张";
   foreach(var (item,tile) in tiles){
    bool on=chosen70.Contains(item);tile.BorderBrush=on?Ink(tones[item.Tint]):Brushes.Transparent;
    Panel.SetZIndex(tile,item==active?3:on?2:1);
   }
   DrawMap70();
  }
  public void Group70(string name){
   foreach(var c in chosen70)c.Band=name;
   Commit();Render();
  }
  public void Align70(string rule){
   if(chosen70.Count<2||chosen70.Any(c=>c.Locked70)){host.Say("请至少选两张卡片，且均已解锁。");return;}
   double x=chosen70.Min(c=>c.X),y=chosen70.Min(c=>c.Y);
   var cards=chosen70.OrderBy(c=>c.X).ThenBy(c=>c.Y).ToArray();
   if(rule=="等距排开"&&x+236D*(cards.Length-1)>WallLimit70){host.Say("右侧空间不足，请先移动选择。");return;}
   for(int i=0;i<cards.Length;i++){
    if(rule=="顶部对齐")cards[i].Y=y;
    if(rule=="左边对齐")cards[i].X=x;
    if(rule=="等距排开"){cards[i].X=x+i*236;cards[i].Y=y;}
   }
   Commit();Draw();
  }
  public void Clone70(){
   if(chosen70.Count==0){host.Say("请先选择要复制的卡片。");return;}
   var map=new Dictionary<string,Token60>();
   foreach(var old in chosen70){
    var n=JsonSerializer.Deserialize<Token60>(JsonSerializer.SerializeToUtf8Bytes(old));
    n.Id=Guid.NewGuid().ToString("N");n.X+=30;n.Y+=38;n.Locked70=false;ClampCard60(n);map[old.Id]=n;
   }
   // 所选集合内部的连线完整克隆，和外部旧卡的连线不复制，避免生成虚假的工程谱系。
   var edges=board.Lines.Where(e=>map.ContainsKey(e.A)&&map.ContainsKey(e.B)).Select(e=>new Edge60(map[e.A].Id,map[e.B].Id)).ToArray();
   board.Cards.AddRange(map.Values);board.Lines.AddRange(edges);
   chosen70.Clear();chosen70.UnionWith(map.Values);active=chosen70.Last();Commit();Render();
  }
  public bool MoveSelection70(Token60 n,Vector v,bool group){
   var block=group&&n.Band!=""?board.Cards.Where(c=>c.Band==n.Band).ToArray():chosen70.ToArray();
   if(block.Length==0||block.Any(c=>c.Locked70))return false;
   double dx=Math.Clamp(v.X,-WallLimit70-block.Min(c=>c.X),WallLimit70-block.Max(c=>c.X));
   double dy=Math.Clamp(v.Y,-WallLimit70-block.Min(c=>c.Y),WallLimit70-block.Max(c=>c.Y));
   foreach(var c in block){c.X+=dx;c.Y+=dy;}
   return dx!=0||dy!=0;
  }
  void Bind(Border tile,Token60 n){
   Point last=default;bool moved=false;
   tile.MouseLeftButtonDown+=(_,e)=>{
    if(e.OriginalSource is DependencyObject obj&&Ancestor50<Button>(obj)!=null)return;
    e.Handled=true;
    if(origin!=null){
     if(Wire60(board,origin,n)){Commit();Draw();}
     origin=null;Select(n);host.Say("再连接同一方向的两张卡片即可取消连线。");return;
    }
    if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)){
     if(!chosen70.Remove(n))chosen70.Add(n);active=chosen70.LastOrDefault();Selection70();return;
    }
    if(!chosen70.Contains(n))Select(n);else{active=n;Selection70();}
    if(e.ClickCount==2){Edit(n,false);return;}
    last=e.GetPosition(paper);moved=false;tile.CaptureMouse();
   };
   tile.MouseMove+=(_,e)=>{
    if(!tile.IsMouseCaptured||e.LeftButton!=MouseButtonState.Pressed)return;
    var pt=e.GetPosition(paper);var v=pt-last;if(v.Length<1)return;
    if(MoveSelection70(n,v,Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))){moved=true;Draw();}
    else host.Say("选择中有锁定的卡片或已到达边界，请检查「排列」。");
    last=pt;
   };
   tile.MouseLeftButtonUp+=(_,_)=>tile.ReleaseMouseCapture();
   tile.LostMouseCapture+=(_,_)=>{if(moved){Commit();Size70();Draw();moved=false;}};
   tile.MouseRightButtonUp+=(_,e)=>{e.Handled=true;Select(n);Edit(n,false);};
  }
  // 只把用户选中的非工程卡片标题和简要便签转为新灵感。绝不写回既有工程、附件或隐式携带网页凭据。
  // 工程卡可能已链接原工程，从选区开题时跳过。先生成可核对的文本，再显示保存对话框。
  // 现有文件保护由 NewFromIdea 的创建逻辑负责，不能因为关闭覆盖提示而允许覆盖。
  void NewProject70(){
   var picks=board.Cards.Where(n=>chosen70.Contains(n)&&n.Type!="工程").ToList();
   if(picks.Count==0){host.Say("先选择一张或多张灵感卡片，作为新工程的来源。");return;}
   var page=Draft70(board,picks);
   host.Dialog("从墙上开题","预览将写入新工程的备注。附件只保留在灵感簿，取消不会创建文件。",page.Text,"选择新文件",()=>{
    if(!Alive)return;
    string name=new(page.Title.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c).Take(70).ToArray());
    var dlg=new SaveFileDialog{Title="新的工程文件，保留所有现有文件",FileName=name+".rpp",Filter="REAPER 工程|*.rpp",OverwritePrompt=false};
    if(dlg.ShowDialog(host)!=true)return;
    try{
     var created=host.NewFromIdea(page,dlg.FileName);
     owner.Ideas.Add(page);var card=new Token60{Type="工程",Source=created.ProjectId,Title=created.CardTitle30};
     Add(card,true);foreach(var n in picks)Wire60(board,n,card);
     Commit();Render();host.GoTo(created);
    }catch(Exception e){host.Say("开题未完成 · "+e.GetBaseException().Message);}
   });
  }
  public static Idea Draft70(Board60 board,IReadOnlyList<Token60> picks){
   string title=picks.Count==1?picks[0].Title:board.Name;
   var text=string.Join("\n",picks.Select(c=>c.Title+(c.Type=="便签"&&c.Body!=""?"  ·  "+c.Body:"")));
   return new Idea{Title=title,Text=text,Files=picks.Select(c=>c.File).Where(f=>f!="").Distinct(Paths30).ToList()};
  }
 }
}
