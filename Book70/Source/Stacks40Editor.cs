// 藏书室编目与封面编辑器。所有输入先存在独立草稿，确认前切到其他页面也不会修改书房或原图。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Angel;
public partial class Study {
 static UniformGrid Colors40(string value,bool automatic,Action<string> changed){
  var line=new UniformGrid{Columns=automatic?9:8,Rows=1};
  var all=automatic?new[]{new Binding40("","#000000","#000000","#000000","#000000")}.Concat(Leathers40):Leathers40.AsEnumerable();
  foreach(var swatch in all){
   var b=PButton("",null,"link");b.Tag=swatch.Name;
   b.ToolTip=swatch.Name==""?"根据系列或领域配色":swatch.Name;
   System.Windows.Automation.AutomationProperties.SetName(b,b.ToolTip.ToString());
   b.Padding=new Thickness(2);b.Margin=new Thickness(1);
   var tile=new Border{Height=25,CornerRadius=new CornerRadius(5)};
   if(swatch.Name==""){
    var auto=PText("自动",11);auto.HorizontalAlignment=HorizontalAlignment.Center;tile.Child=auto;
    tile.SetResourceReference(Border.BackgroundProperty,"panel2");
   }else tile.Background=Wash40(swatch.Cloth,swatch.Shine,36);
   b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Content=tile;line.Children.Add(b);
   b.Click+=(_,_)=>{value=swatch.Name;Mark();changed(value);};
  }
  void Mark(){
   foreach(Button b in line.Children)b.SetResourceReference(Control.BackgroundProperty,(string)b.Tag==value?"ink":"panel");
  }
  Mark();return line;
 }
 static DockPanel BindingPage40(string name,string subtitle,params Button[] buttons){
  var panel=new DockPanel();
  var header=new DockPanel{Margin=new Thickness(0,9,0,14)};
  DockPanel.SetDock(header,Dock.Top);panel.Children.Add(header);
  foreach(var b in buttons.Reverse())PRight(header,b);
  var label=new StackPanel();label.Children.Add(PText(name,22,"ink",true));
  var hint=PText(subtitle,12,"sub");hint.ToolTip=subtitle;label.Children.Add(hint);header.Children.Add(label);
  return panel;
 }
 void Catalog40(TrackFile x){
  if(!data.Items.Contains(x))return;
  stacks40?.StopPreview();StacksRoot40.Children.Clear();
  var series=PEditor(x.Series40,70);var album=PEditor(x.Album40,70);
  var number=PEditor(x.SeriesNo40>0?x.SeriesNo40.ToString():"",4);
  var year=PEditor(x.Year40>0?x.Year40.ToString():"",4);
  var style=PEditor(x.Style40,70);var client=PEditor(x.Client40,70);
  string tone=x.Spine40??"";
  var book=new Image{Stretch=Stretch.Uniform,Margin=new Thickness(10,10,10,4),Height=265};
  void Preview(){
   int.TryParse(number.Text,out int n);
   var sample=new TrackFile{FileName=x.FileName,ProjectId=x.ProjectId,Dossier=x.Dossier,Pinned=x.Pinned,Group=x.Group,
    Status=x.Status,Kind40=x.Kind40,Space=x.Space,Domain40=x.Domain40,Style40=style.Text,Album40=album.Text,
    Spine40=tone,Series40=series.Text,SeriesNo40=n};
   book.Source=BookFace40(sample,1,BookWidth40(sample),196);
  }
  void Apply(){
   int y=0,n=0;
   if(year.Text.Trim()!=""&&(!int.TryParse(year.Text,out y)||y<1||y>9999)){
    year.Focus();Say("请填写有效年份，或留空使用档案日期。");return;
   }
   if(number.Text.Trim()!=""&&(!int.TryParse(number.Text,out n)||n<1||n>9999||series.Text.Trim()=="")){
    number.Focus();Say("请先填写系列名称，分册号为 1 至 9999。");return;
   }
   if(!data.Items.Contains(x))return;
   x.Series40=series.Text.Trim();x.Album40=album.Text.Trim();x.SeriesNo40=n;x.Year40=y;
   x.Client40=client.Text.Trim();x.Style40=style.Text.Trim();x.Spine40=tone;
   // 作品可能已离开原有分组。返回全部作品后按项目 ID 定位本书，避免误改相邻条目。
   place40=new StackPlace40{Selected=x.ProjectId};Save();OpenStacks40();Say("已更新编目和书脊。");
  }
  var panel=BindingPage40("作品编目",x.CardTitle30,PButton("取消",OpenStacks40),PButton("保存编目",Apply,"primary"));
  StacksRoot40.Children.Add(panel);
  var form=new StackPanel();
  form.Children.Add(PColumns(PField("专辑",album),PField("创作年份",year)));
  form.Children.Add(PColumns(PField("系列名称",series),PField("分册号",number)));
  form.Children.Add(PColumns(PField("风格",style),PField("合作方",client)));
  form.Children.Add(PField("书脊配色",Colors40(tone,true,v=>{tone=v;Preview();})));
  var text=PText("同名系列按分册号排列。年份、风格或合作方留空时，优先使用作品档案。",13,"sub");
  text.Margin=new Thickness(0,17,0,0);text.TextWrapping=TextWrapping.Wrap;form.Children.Add(text);
  foreach(var field in new[]{series,album,style,number})field.TextChanged+=(_,_)=>Preview();
  Preview();
  var sides=PColumns(PCard(book,15,"lcd"),PCard(new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=form},20));
  sides.ColumnDefinitions[0].Width=new GridLength(236);panel.Children.Add(sides);
 }

 // 每张模板都保留标题、副题、作者、日期、墨色和字号；自选图片增加裁切参数。
 // 从档案进入时返回同一份档案，从书架进入时保留原架与页码。
 void EditCover40(TrackFile x){
  if(x==null||!data.Items.Contains(x)){Say("请选择库中的作品。");return;}
  bool fromArchive=activePage==BoardRoot;
  void Return(){if(fromArchive)OpenDossier(x);else OpenStacks40();}
  stacks40?.StopPreview();Go30(StacksRoot40,StacksNav40,"保存封面会在书房内生成新 PNG，另存 PNG 只导出图片。");
  StacksRoot40.Children.Clear();
  var draft=x.Jacket40?.Copy()??new JacketDraft40{
   Title=x.CardTitle30,Artist=x.Dossier?.Music??"",Subtitle=First40(x.Album40,x.Series40,StyleOf40(x)),
   Date=YearOf40(x)>0?YearOf40(x).ToString():"",Palette=Leather40(x).Name
  };
  draft.Template=Math.Clamp(draft.Template,0,Prints40.Length-1);
  if(!Leathers40.Any(c=>c.Name==draft.Palette))draft.Palette=Leather40(x).Name;
  bool fresh=false;
  BitmapSource picture=null;
  try{if(!string.IsNullOrEmpty(draft.Picture))picture=ReadPhoto40(draft.Picture);}
  catch(Exception ex){Say("底图暂时不可用，可重新选择。"+ex.GetBaseException().Message);}
  var image=new Image{Stretch=Stretch.Uniform,Margin=new Thickness(7),MaxHeight=535};
  RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
  var previewLabel=PText("",13,"sub");previewLabel.HorizontalAlignment=HorizontalAlignment.Center;
  var crop=new StackPanel();
  var templates=new UniformGrid{Columns=4,Rows=2};
  var apply=PButton("保存封面",()=>Publish(false),"primary");apply.Name="SaveJacket40";
  var export=PButton("另存 PNG",()=>Publish(true));export.Name="ExportJacket40";
  // 只刷新预览；切模板不会把当前表单副本写回索引。
  void Redraw(){
   image.Source=Design40(draft,picture);
   bool needs=draft.Template==7&&picture==null;
   previewLabel.Text=needs?"请选择本地图片":$"{Prints40[draft.Template]}    /    {PrintSize40} × {PrintSize40} PNG";
   apply.IsEnabled=export.IsEnabled=!needs;
   crop.Visibility=Vis(draft.Template==7);
   foreach(Button b in templates.Children)b.SetResourceReference(Control.BackgroundProperty,(int)b.Tag==draft.Template?"selected":"panel");
  }
  var panel=BindingPage40("封面工坊",x.CardTitle30,PButton("取消",Return),export,apply);
  StacksRoot40.Children.Add(panel);
  var preview=new DockPanel();
  DockPanel.SetDock(previewLabel,Dock.Bottom);previewLabel.Margin=new Thickness(0,6,0,6);
  preview.Children.Add(previewLabel);preview.Children.Add(image);
  var form=new StackPanel();var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=form};
  var halves=PColumns(PCard(preview,14,"lcd"),PCard(scroll,12));
  halves.ColumnDefinitions[1].MinWidth=397;panel.Children.Add(halves);
  void FillTiles(){
   templates.Children.Clear();
   for(int i=0;i<Prints40.Length;i++){
    int slot=i;
    var button=PButton("",()=>{draft.Template=slot;Redraw();if(slot==7&&picture==null)ChoosePhoto();});
    button.Padding=new Thickness(2,5,2,4);button.Margin=new Thickness(1);
    button.Tag=i;button.Name="JacketTemplate40_"+slot;button.ToolTip=Prints40[i];
    var tile=new StackPanel();
    var mini=draft.Copy();mini.Template=i;
    var hero=new Image{Source=Design40(mini,picture,true),Height=43,Width=43};
    tile.Children.Add(hero);
    var title=PText(Prints40[i],12);title.HorizontalAlignment=HorizontalAlignment.Center;title.Margin=new Thickness(0,4,0,0);
    tile.Children.Add(title);button.Content=tile;templates.Children.Add(button);
    System.Windows.Automation.AutomationProperties.SetName(button,Prints40[i]);
   }
  }
  void ChoosePhoto(){
   var picker=new OpenFileDialog{Title="选择封面图片",Filter="封面图片|*.png;*.jpg;*.jpeg;*.bmp;*.tiff;*.tif;*.gif"};
   if(picker.ShowDialog(this)!=true)return;
   try{
    picture=ReadPhoto40(picker.FileName);fresh=true;draft.Picture="";
    FillTiles();Redraw();Say("已载入底图。保存封面后会将底图副本存入书房。");
   }catch(Exception e){Dialog("无法打开图片",e.GetBaseException().Message);}
  }
  TextBox Field(string text,int limit,Action<string> change){
   var entry=PEditor(text,limit);
   entry.TextChanged+=(_,_)=>{change(entry.Text);Redraw();};return entry;
  }
  DockPanel SliderRow(string name,double value,double low,double high,Action<double> change){
   var row=new DockPanel{Margin=new Thickness(0,9,0,2)};
   var label=PText(name,12,"sub");label.Width=65;row.Children.Add(label);
   var slider=new Slider{Minimum=low,Maximum=high,Value=Math.Clamp(value,low,high),IsMoveToPointEnabled=true,SmallChange=(high-low)/20};
   System.Windows.Automation.AutomationProperties.SetName(slider,name);
   slider.ValueChanged+=(_,_)=>{change(slider.Value);Redraw();};row.Children.Add(slider);return row;
  }
  form.Children.Add(templates);
  form.Children.Add(Colors40(draft.Palette,false,v=>{draft.Palette=v;FillTiles();Redraw();}));
  crop.Children.Add(PButton("选择或更换图片…",ChoosePhoto));
  crop.Children.Add(SliderRow("缩放",draft.Zoom,1,3,v=>draft.Zoom=v));
  crop.Children.Add(SliderRow("水平裁切",draft.X,0,1,v=>draft.X=v));
  crop.Children.Add(SliderRow("垂直裁切",draft.Y,0,1,v=>draft.Y=v));
  form.Children.Add(crop);
  form.Children.Add(PField("曲名",Field(draft.Title,90,v=>draft.Title=v)));
  form.Children.Add(PField("副题",Field(draft.Subtitle,115,v=>draft.Subtitle=v)));
  form.Children.Add(PColumns(PField("作者",Field(draft.Artist,70,v=>draft.Artist=v)),PField("日期",Field(draft.Date,30,v=>draft.Date=v))));
  form.Children.Add(SliderRow("标题字号",draft.TypeScale,.7,1.15,v=>draft.TypeScale=v));
  var seal=new CheckBox{IsChecked=draft.Imprint,Content="显示书房字样与花印",FontSize=13,Padding=new Thickness(8,0,0,0),Margin=new Thickness(0,9,0,3)};
  seal.SetResourceReference(StyleProperty,"pickStyle");
  seal.Click+=(_,_)=>{draft.Imprint=seal.IsChecked==true;Redraw();};
  form.Children.Add(seal);
  if(!string.IsNullOrEmpty(x.Cover))form.Children.Add(PButton("恢复默认封面",()=>Dialog("恢复默认封面","旧图片保留在原位置。书房将取消这部作品的图片关联。","","恢复默认",()=>{
   if(CommitCover40(x,null,""))Return();
  }),"link"));
  FillTiles();Redraw();

  async void Publish(bool exportOnly){
   string target="";
   try{
    if(exportOnly){
     var prompt=new SaveFileDialog{Title="另存方形封面",Filter="PNG 图片|*.png",DefaultExt=".png",FileName="封面-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".png"};
     if(prompt.ShowDialog(this)!=true)return;
     target=prompt.FileName;SafeDestination(Path.GetDirectoryName(target));
     if(File.Exists(target))throw new IOException("请另取一个新文件名。");
    }
    var finalDraft=draft.Copy();
    var plate=Plate40(finalDraft,picture);
    await Busy(exportOnly?"正在导出 PNG":"正在制作封面",async ct=>{
     // RenderTargetBitmap 已在 UI 线程冻结。压缩图片和同步文件流在工作线程完成。
     string file=await Task.Run(()=>{
      if(!exportOnly)return StoreCover40(finalDraft,picture,plate,fresh,ct);
      EncodeJacket40(plate,target,ct);return target;
     },ct);
     return ()=>{
      if(exportOnly){Say("已另存 PNG  ·  "+file);return;}
      if(CommitCover40(x,finalDraft,file)){Return();Say("已保存封面  ·  "+file);}
     };
    });
   }catch(Exception e){Dialog("无法生成封面",e.GetBaseException().Message);}
  }
 }
}
