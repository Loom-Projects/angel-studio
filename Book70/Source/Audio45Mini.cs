// 播放器的小窗是当前会话的控制面，不重新解码或新建播放设备。离开留声室、遮屏或退出时销毁。
// 窗口不依附主窗最小化，可在另一应用上方暂停、标记或切曲。仅改变应用内部的播放状态。
using Path=System.IO.Path;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
namespace Angel;
public partial class Study {
 sealed partial class ListeningRoom30 {
  static readonly string[] skins45=["唱片机","极简横条","透明封面"];
  Window mini45;
  TextBlock miniTrack45,miniTime45;
  Border miniArt45,miniProgress45;
  Button miniPlay45,miniPrev45,miniNext45,miniMark45;
  RotateTransform spin45;
  void OpenMini45(){
   if(mini45!=null){mini45.Activate();return;}
   var w=mini45=new Window{Title="彼岸书房  ·  迷你播放",AllowsTransparency=true,WindowStyle=WindowStyle.None,
    ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,Background=Brushes.Transparent,Topmost=true,
    FontFamily=owner.FontFamily,WindowStartupLocation=WindowStartupLocation.Manual};
   w.Resources.MergedDictionaries.Add(owner.Resources);
   owner.Curtain40.IsVisibleChanged+=MiniPrivacy45;
   w.Closed+=(_,_)=>{owner.Curtain40.IsVisibleChanged-=MiniPrivacy45;mini45=null;miniArt45=null;};
   w.MouseLeftButtonDown+=(_,e)=>{if(e.LeftButton==MouseButtonState.Pressed)w.DragMove();};
   w.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape)w.Close();else OnKeys(w,e);};
   BuildMini45(State.Skin45);w.Show();
  }
  void MiniPrivacy45(object s,DependencyPropertyChangedEventArgs e){if((bool)e.NewValue)CloseMini45();}
  void CloseMini45(){mini45?.Close();}
  void BuildMini45(int index){
   int skin=Math.Clamp(index,0,2);
   State.Skin45=skin;owner.Save();
   var w=mini45;
   bool bar=skin==1,glass=skin==2;
   w.Width=bar?468:glass?294:316;w.Height=bar?119:glass?330:369;
   var area=SystemParameters.WorkArea;
   if(!w.IsVisible){w.Left=area.Right-w.Width-25;w.Top=area.Bottom-w.Height-25;}
   else{w.Left=Math.Clamp(w.Left,area.Left,Math.Max(area.Left,area.Right-w.Width));w.Top=Math.Clamp(w.Top,area.Top,Math.Max(area.Top,area.Bottom-w.Height));}
#if DEBUG
   // 截图使用离屏渲染。专用 QA 路径内的小窗不应抢焦点或短暂遮住用户窗口。
   if(Study.root.Contains(@"Book70\QA\StudyQA23-",StringComparison.OrdinalIgnoreCase)){
    w.Topmost=false;w.ShowActivated=false;w.Left=SystemParameters.VirtualScreenLeft-w.Width-300;
   }
#endif
   var root=Rows(0,1,0,0,0);
   var outer=new Border{CornerRadius=new CornerRadius(16),Padding=new Thickness(13,9,13,12),Child=root,BorderThickness=new Thickness(1)};
   outer.SetResourceReference(Border.BorderBrushProperty,"border2");outer.SetResourceReference(Border.BackgroundProperty,"panel");
   w.Content=outer;w.Title="彼岸书房  ·  "+skins45[skin];
   miniArt45=new Border();spin45=null;
   if(glass){
    w.Content=null;
    var canvas=new Grid();
    miniArt45.CornerRadius=new CornerRadius(16);miniArt45.Opacity=.84;
    canvas.Children.Add(miniArt45);canvas.Children.Add(outer);outer.Background=Brushes.Transparent;w.Content=canvas;
   }
   var tools=new DockPanel();
   var close=Glyph30("\uE711","关闭小窗",w.Close);
   var home=Glyph30("\uE8A7","回到书房",()=>{if(owner.WindowState==WindowState.Minimized)owner.WindowState=WindowState.Normal;owner.Activate();w.Close();});
   foreach(var tool in new[]{close,home}){tool.Padding=new Thickness(7,4,7,4);DockAdd(tools,tool,Dock.Right);}
   var styles=Small(skins45[skin]+"  ▾",()=>{});
   styles.Click+=(_,_)=>owner.Menu(styles,skins45,title=>BuildMini45(Array.IndexOf(skins45,title)));
   styles.Padding=new Thickness(9,4,9,4);DockAdd(tools,styles,Dock.Left);
   miniTrack45=Text30("留声室",bar?14:16,true);
   if(bar){miniTrack45.Margin=new Thickness(10,0,0,0);tools.Children.Add(miniTrack45);}
   var toolBorder=new Border{Child=tools,CornerRadius=new CornerRadius(7),Padding=new Thickness(2)};
   if(glass)toolBorder.SetResourceReference(Border.BackgroundProperty,"panel");Place(root,toolBorder);
   if(skin==0){
    var record=new Grid{Width=190,Height=190};
    record.Children.Add(new Ellipse{Fill=new SolidColorBrush(Color.FromRgb(35,27,37))});
    for(int i=0;i<7;i++){
     double d=182-i*8;
     record.Children.Add(new Ellipse{Width=d,Height=d,Stroke=Brushes.White,Opacity=.11,StrokeThickness=.9});
    }
    miniArt45.Width=miniArt45.Height=119;miniArt45.CornerRadius=new CornerRadius(60);
    miniArt45.RenderTransformOrigin=new Point(.5,.5);miniArt45.RenderTransform=spin45=new RotateTransform();record.Children.Add(miniArt45);
    record.Children.Add(new Ellipse{Width=11,Height=11,Fill=Brushes.White});Place(root,record,1);
   }
   var footer=Rows(0,0,0);
   if(!bar){miniTrack45.HorizontalAlignment=HorizontalAlignment.Center;Place(footer,miniTrack45);}
   var bottom=new DockPanel();
   miniTime45=Text30("",12,false,"sub");miniTime45.Margin=new Thickness(8,0,0,0);DockAdd(bottom,miniTime45,Dock.Right);
   miniProgress45=new Border{Height=4,HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new CornerRadius(2)};
   miniProgress45.SetResourceReference(Border.BackgroundProperty,"coral");
   var seek=new Border{Height=15,Background=Brushes.Transparent,Child=miniProgress45,Cursor=Cursors.Hand};
   seek.MouseLeftButtonDown+=(_,e)=>{e.Handled=true;SeekTo(e.GetPosition(seek).X/Math.Max(1,seek.ActualWidth)*span);};
   seek.SizeChanged+=(_,_)=>UpdateMini45();bottom.Children.Add(seek);
   Place(footer,bottom,1,0,new Thickness(2,6,2,6));
   var controls=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
   miniPrev45=Glyph30("\uE892","上一首",()=>Step(-1));miniPlay45=Glyph30("\uE768","播放或暂停",Toggle,true);
   miniNext45=Glyph30("\uE893","下一首",()=>Step(1));miniMark45=Small("记一处",MarkNow45);
   foreach(var b in new[]{miniPrev45,miniPlay45,miniNext45,miniMark45}){
    b.Padding=new Thickness(12,6,12,6);b.Margin=new Thickness(3,0,3,0);controls.Children.Add(b);
   }
   Place(footer,controls,2);
   var lower=new Border{Child=footer,CornerRadius=new CornerRadius(9),Padding=new Thickness(glass?9:0)};
   if(glass)lower.SetResourceReference(Border.BackgroundProperty,"panel");
   Place(root,lower,4);UpdateMini45();
  }
  void UpdateMini45(){
   if(mini45==null||miniTrack45==null||miniArt45==null)return;
   miniTrack45.Text=Masked45?"盲听中":Audible==null?"留声室":Path.GetFileNameWithoutExtension(Audible.Audio);
   miniTime45.Text=Stamp(start)+"  /  "+Stamp(span);
   if(miniProgress45.Parent is Border region)miniProgress45.Width=Math.Max(0,region.ActualWidth*Math.Clamp(start/Math.Max(.001,span),0,1));
   if(!Masked45&&Audible!=null)miniArt45.Background=Audible.Item.Jacket;
   else miniArt45.SetResourceReference(Border.BackgroundProperty,"panel2");
   if(spin45!=null)spin45.Angle=start*18%360;
   miniPlay45.Content=Playing?"\uE769":"\uE768";miniPlay45.IsEnabled=ready;
   miniPrev45.IsEnabled=miniNext45.IsEnabled=miniMark45.IsEnabled=ready&&!Masked45;
  }
 }
}
