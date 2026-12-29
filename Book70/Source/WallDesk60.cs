// 灵感墙 WPF 交互。画布、缩放和选中对象只属于当前窗口，索引只保存卡片资料与逻辑坐标。
// 移动在松开时合并保存，双击编辑、单击选中。各附件保留引用，预览只显示安全的本地缩略图。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace Angel;
public partial class Study {
 sealed partial class WallDesk60(Study host,Board60 board){
  readonly ShelfData owner=host.data;
  readonly Canvas paper=new(){Width=3840,Height=2380,Background=Brushes.Transparent,ClipToBounds=true};
  readonly Canvas threads=new(){IsHitTestVisible=false};
  readonly StackPanel editor=new();
  readonly ScrollViewer view=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden};
  readonly ScrollViewer inspector=Scroll40(new StackPanel());
  readonly ScaleTransform zoom=new(1,1);
  readonly Dictionary<Token60,Border> tiles=new();
  static readonly string[] tones=["#DF827E","#83B7AE","#DCAF63","#BA97CA","#799FC3","#C57799"];
  readonly Button size=PButton("100%",null);
  Token60 active,origin;
  bool Alive=>owner==host.data&&host.wallDesk60==this&&host.activePage==host.SettingsRoot&&host.section45=="灵感墙";
  Button Btn(string label,Action action,bool accent=false)=>host.SButton30(label,action,accent);
  void Commit(){
   if(!Alive)return;
   if(!owner.Walls60.Contains(board))owner.Walls60.Add(board);
   Remember70();host.Save();
  }
  public void Mount(){
   StartHistory70();
   var menu=Btn(board.Name+"  ▾",null);menu.MaxWidth=158;menu.ToolTip=board.Name;
   menu.Click+=(_,_)=>{
    var all=owner.Walls60.Select((b,i)=>(b,name:$"{i+1}    {b.Name}")).ToDictionary(t=>t.name,t=>t.b);
    host.Menu(menu,all.Keys.Concat(["新建灵感墙","重命名","移除此墙"]),key=>{
     if(all.TryGetValue(key,out var target)){host.wallKey60=target.Id;host.Wall60();return;}
     if(key=="移除此墙"){
      host.Dialog(key,"只移除墙内的卡片与连线，保留原文件和灵感簿。",board.Name,"确认移除",()=>{
       owner.Walls60.Remove(board);host.Save();host.wallKey60="";host.Wall60();
      });return;
     }
     host.Dialog(key,"请输入名称。","","保存",()=>{
      var name=host.SheetInput.Text.Trim();if(name=="")return;
      var chosen=key=="新建灵感墙"?new Board60():board;chosen.Name=name;
      if(!owner.Walls60.Contains(chosen))owner.Walls60.Add(chosen);
      host.wallKey60=chosen.Id;host.Save();host.Wall60();
     },true);
     if(key=="重命名")host.SheetInput.Text=board.Name;
    });
   };
   var add=Btn("＋  卡片  ▾",null,true);
   add.Click+=(_,_)=>host.Menu(add,["便签","配色","网页","本地文件","工程","灵感","回访旧灵感"],k=>{
    if(k=="工程")host.ChooseWallItem60(add,owner.Items,x=>x.CardTitle30,x=>Add(new(){Title=x.CardTitle30,Source=x.ProjectId,Type="工程"}));
    else if(k=="灵感")host.ChooseWallItem60(add,owner.Ideas,x=>x.Label,x=>Add(new(){Title=x.Label,Source=x.Id,Type="灵感"}));
    else if(k=="回访旧灵感")host.RediscoverPage60();
    else if(k=="本地文件"){
     var files=new OpenFileDialog{Multiselect=true,Title="选择灵感资料"};
     if(files.ShowDialog(host)==true)Files(files.FileNames,null);
    }else Edit(new(){Type=k,Body=k=="配色"?"#E98D88 #D9AD70 #455369":""},true);
   });
   var root=host.Head40(host.SettingsRoot,"灵感墙",menu,add,Btn("－",()=>Zoom(-.1)),size,Btn("＋",()=>Zoom(.1)));
   size.Click+=(_,_)=>Zoom(1-zoom.ScaleX);
   var tools=host.SBar30(Btn("便签",()=>Edit(new(),true)),Btn("连线",()=>{
    if(origin!=null){origin=null;host.Say("已退出连线。");return;}
    origin=active;if(origin==null){host.Say("请先点选一张来源卡片。");return;}
    host.Say("再点一张目标卡。连接同一对卡片可撤销这条连线。");
   }),Btn("编辑",()=>{if(active!=null)Edit(active,false);else host.Say("请先选择一张卡片。");}),
    Btn("全景",Fit));
   AddStudioTools70(tools);
   DockPanel.SetDock(tools,Dock.Top);root.Children.Add(tools);
   inspector.Width=240;inspector.Margin=new Thickness(10,8,0,0);inspector.Content=editor;inspector.Visibility=Visibility.Collapsed;
   DockPanel.SetDock(inspector,Dock.Right);root.Children.Add(inspector);
   var back=new Border{CornerRadius=new CornerRadius(12),ClipToBounds=true,Padding=new Thickness(2),Margin=new Thickness(0,9,0,0)};
   back.SetResourceReference(Border.BackgroundProperty,"panel");root.Children.Add(back);
   var g=new DrawingGroup();g.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromArgb(62,194,146,142)),null,new EllipseGeometry(new Point(11,11),1.3,1.3)));
   paper.Background=new DrawingBrush(g){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,24,24),ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,24,24)};
   paper.LayoutTransform=zoom;view.Content=paper;AttachBoard70(back);
   Render();
  }
  public void Add(Token60 n,bool batch=false){
   if(!Alive)return;
   if(n.X==0&&n.Y==0){
    // 按可视区域优先填空，在较窄的窗口里不会把新便签直接放在屏幕之外。
    int columns=Math.Max(1,(int)(Math.Max(234,view.ViewportWidth)/zoom.ScaleX/235));
    for(int i=0;i<240;i++){
     n.X=view.HorizontalOffset/zoom.ScaleX-originX70+22+i%columns*236;
     n.Y=view.VerticalOffset/zoom.ScaleX-originY70+22+i/columns*165;ClampCard60(n);
     if(!board.Cards.Any(c=>Math.Abs(c.X-n.X)<219&&Math.Abs(c.Y-n.Y)<146))break;
    }
   }
   ClampCard60(n);n.Tint=board.Cards.Count%tones.Length;board.Cards.Add(n);active=n;chosen70.Clear();chosen70.Add(n);
   if(!batch){Commit();Render();tiles[n].BringIntoView();}
  }
  public void Files(string[] paths,Point? pos){
   int count=0;
   foreach(var path in paths.Take(100)){
    if(!LocalPath(path)||!Readable301(path,out _))continue;
    var t=owner.Items.FirstOrDefault(x=>eq(x.FileName,path));
    var type=t==null?IdeaKind50(path):"工程";if(type=="")continue;
    var n=new Token60{Title=t?.CardTitle30??Path.GetFileName(path),Type=type,Source=t?.ProjectId??"",File=t==null?path:""};
    if(pos is Point p){n.X=p.X+count%3*232;n.Y=p.Y+count/3*160;}
    Add(n,true);count++;
   }
   if(count>0){Commit();Render();}
   host.Say($"放上 {count} 张卡片，跳过 {paths.Length-count} 项。一次处理前 100 项，工程须先收录。");
  }
  public void Receive(string[] paths,DragEventArgs e){
   Files(paths,World70(e.GetPosition(paper)));
  }
  void Edit(Token60 n,bool fresh){
   editor.Children.Clear();inspector.Visibility=Visibility.Visible;origin=null;
   var group=host.SGroup30(editor,n.Type,"编辑后点击保存。");
   var title=Input40(n.Title,"卡片标题",128);var content=Input40(n.Body,"记录构思",6000);
   content.TextWrapping=TextWrapping.Wrap;content.AcceptsReturn=true;content.Height=122;content.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
   var band=Input40(n.Band,"编组名称",50);
   group.Children.Add(host.Labeled40("标题",title));
   group.Children.Add(host.Labeled40(n.Type=="配色"?"#RRGGBB，用空格分隔":n.Type=="网页"?"网页地址":"内容",content));
   group.Children.Add(host.Labeled40("同名分组可一起拖动",band));
   var tc=VideoField70(n,group);
   void Close(){inspector.Visibility=Visibility.Collapsed;}
   group.Children.Add(host.SBar30(Btn("保存",()=>{
    var text=content.Text.Trim();
    if(n.Type=="网页"&&!TryIdeaUrl30(text,out _)){host.Say("请输入不含用户信息的 HTTP(S) 链接。");return;}
    if(n.Type=="配色"&&(Colors(text).Length==0||Colors(text).Length!=Swatches(text).Length)){host.Say("请填写有效的六位颜色。");return;}
    if(tc!=null&&!ApplyMoment70(n,tc.Text)){host.Say("时间点请填非负秒数或 分:秒，最多 24 小时。");return;}
    n.Title=title.Text.Trim()==""?n.Type:title.Text.Trim();n.Body=text;n.Band=band.Text.Trim();
    Close();if(fresh)Add(n);else{Commit();Render();}
   },true),Btn("取消",Close)));
   if(fresh){title.Focus();return;}
   var options=host.SBar30(Btn("换颜色",()=>{n.Tint=(n.Tint+1)%tones.Length;Commit();Render();}),Btn("移除",()=>{
    host.Dialog("从墙上移除","只移除卡片和连线。",n.Title,"移除",()=>{RemoveCard60(board,n);active=null;Close();Commit();Render();});
   }));
   group.Children.Add(options);
   if(n.Type=="网页"&&TryIdeaUrl30(n.Body,out var uri))group.Children.Add(Btn("复制网址",()=>Clipboard.SetText(uri.AbsoluteUri)));
   if(n.File!=""){
    if(IsArt(n.File))PickColor70(n,group);
    group.Children.Add(host.SText30(n.File));group.Children.Add(Btn("定位附件",()=>host.Locate(n.File)));
    if(Readable301(n.File,out _)&&(IsArt(n.File)||IsAudio(n.File)||FileRole60(n.File)=="视频")){
     var bar=new DockPanel();host.AttachPreview30(bar,n.File);group.Children.Add(bar);
    }
   }
   if(n.Type=="工程"&&owner.Items.FirstOrDefault(x=>x.ProjectId==n.Source) is {} t)
    group.Children.Add(host.SBar30(Btn("创作关系",()=>host.Story60(t)),Btn("档案",()=>host.GoTo(t))));
   if(n.Type=="灵感"&&owner.Ideas.FirstOrDefault(i=>i.Id==n.Source) is {} i)
    group.Children.Add(Btn("打开原灵感",()=>host.JumpIdea30(i)));
  }
  static string[] Swatches(string text)=>text.Split([' ','\n','\r','，',',','\t'],StringSplitOptions.RemoveEmptyEntries);
  static string[] Colors(string text)=>Swatches(text).Where(c=>c.Length==7&&c[0]=='#'&&c.Skip(1).All(char.IsAsciiHexDigit)).ToArray();
  static Brush Ink(string hex)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
  void Select(Token60 n){
   chosen70.Clear();if(n!=null)chosen70.Add(n);active=n;Selection70();
  }
  void Render(){
   RefreshPreviews70();paper.Children.Clear();tiles.Clear();paper.Children.Add(threads);
   paper.Children.Add(paint70);
   if(board.Cards.Count==0&&board.Ink70.Count==0){
    var note=PText("从一张便签开始  /  双击这里，或拖入本地资料",16,"sub");note.IsHitTestVisible=false;
    Canvas.SetLeft(note,38);Canvas.SetTop(note,52);paper.Children.Add(note);
   }
   foreach(var n in board.Cards){
    var body=new StackPanel();var hint=tones[n.Tint];
    var line=new DockPanel();body.Children.Add(line);
    line.Children.Add(new Border{Width=8,Height=8,CornerRadius=new CornerRadius(4),Background=Ink(hint),Margin=new Thickness(0,0,8,0)});
    var type=PText((n.Locked70?"◆  ":"")+n.Type+(n.Band==""?"":"   /   "+n.Band),12,"gold");type.MaxHeight=20;line.Children.Add(type);
    var title=PText(n.Title,15,"ink",true);title.TextTrimming=TextTrimming.CharacterEllipsis;title.MaxHeight=23;title.Margin=new Thickness(0,6,0,5);body.Children.Add(title);
    var tile=new Border{Child=body,Width=214,Height=142,CornerRadius=new CornerRadius(10),Padding=new Thickness(13,11,13,8),BorderThickness=new Thickness(1.5),Cursor=Cursors.Hand,ToolTip=n.Title+" · 双击编辑"};
    tile.SetResourceReference(Border.BackgroundProperty,"selected");
    if(n.Type=="配色"){
     var palette=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Height=54};
     foreach(var hex in Colors(n.Body).Take(8))palette.Children.Add(new Border{Background=Ink(hex),ToolTip=hex,CornerRadius=new CornerRadius(4),Margin=new Thickness(1)});
     body.Children.Add(palette);
    }else if(n.File!=""&&IsArt(n.File)){
     var image=new Image{Height=64,Stretch=Stretch.Uniform,ClipToBounds=true};body.Children.Add(image);_=Thumbnail(n.File,image);
    }else if(!Media70(body,n)){
     string desc=n.Body;
     if(desc=="")desc=n.Type switch{
      "工程"=>owner.Items.FirstOrDefault(t=>t.ProjectId==n.Source)?.Caption??"作品已移出",
      "灵感"=>owner.Ideas.FirstOrDefault(i=>i.Id==n.Source)?.Text??"灵感已移出",
      _=>n.File==""?"双击继续写":Path.GetFileName(n.File)+"\n双击查看附件"};
     var text=PText(desc,13,"sub");text.TextWrapping=TextWrapping.Wrap;text.MaxHeight=63;text.TextTrimming=TextTrimming.CharacterEllipsis;body.Children.Add(text);
    }
    tiles[n]=tile;paper.Children.Add(tile);Bind(tile,n);
   }
   chosen70.RemoveWhere(x=>!tiles.ContainsKey(x));if(active!=null&&!tiles.ContainsKey(active))active=null;
   Draw();Selection70();
  }
  static readonly SemaphoreSlim thumbs=new(3);
  async Task Thumbnail(string file,Image img){
   var ct=previews70.Token;await thumbs.WaitAsync();
   try{
    if(!Alive||ct.IsCancellationRequested)return;
    var pic=await Task.Run(()=>{LocalOnly50(file);return TrackFile.LoadArt(file,300);});
    if(Alive&&!ct.IsCancellationRequested)img.Source=pic;
   }catch(Exception){img.ToolTip="暂时无法读取预览，原引用已保留。";}
   finally{thumbs.Release();}
  }
  void Draw(){
   Size70();
   threads.Children.Clear();
   foreach(var (n,tile) in tiles){Canvas.SetLeft(tile,n.X+originX70);Canvas.SetTop(tile,n.Y+originY70);}
   Canvas.SetLeft(threads,originX70);Canvas.SetTop(threads,originY70);
   Canvas.SetLeft(paint70,originX70);Canvas.SetTop(paint70,originY70);
   DrawAreas70();DrawPen70();DrawMap70();
   var index=board.Cards.ToDictionary(n=>n.Id);
   foreach(var edge in board.Lines){
    if(!index.TryGetValue(edge.A,out var a)||!index.TryGetValue(edge.B,out var b))continue;
    var p=new Point(a.X+107,a.Y+71);var q=new Point(b.X+107,b.Y+71);var delta=q-p;
    if(delta.Length<5)continue;
    var mid=p+delta*.5;delta.Normalize();var cross=new Vector(-delta.Y,delta.X)*5;
    var fill=Ink(tones[a.Tint]);
    threads.Children.Add(new System.Windows.Shapes.Line{X1=p.X,Y1=p.Y,X2=q.X,Y2=q.Y,StrokeThickness=2,Stroke=fill});
    threads.Children.Add(new System.Windows.Shapes.Polygon{Points=[mid+delta*7,mid-delta*4+cross,mid-delta*4-cross],Fill=fill});
   }
  }
 }
}
