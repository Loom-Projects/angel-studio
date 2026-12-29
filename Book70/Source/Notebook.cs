// 灵感簿原始索引与新工程创建逻辑。3.0 保留 Project / Files，兼容所有 2.x 数据。
// 跨灵感关联使用稳定 ID，引用变化只改书房索引，不为更新关系而写已有的工程。
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace Angel;
public sealed partial class Idea {
 // 旧数据反序列化时分配新的 ID，首次建立关联后会随索引保存。
 public string Id {get;set;}=Guid.NewGuid().ToString("N");
 public List<string> RelatedIds {get;set;}=new();
 public List<string> Links {get;set;}=new();
 public string Title {get;set;}="";
 public string Text {get;set;}="";
 public DateTime Changed {get;set;}=DateTime.Now;
 public List<string> Files {get;set;}=new();
 public string Project {get;set;}="";
 [JsonIgnore] public string Label=>string.IsNullOrWhiteSpace(Title)?"未命名的灵感":Title;
 [JsonIgnore] public string Date=>Changed.ToString("yyyy.MM.dd  HH:mm")+(Files.Count+Links.Count>0?"    "+(Files.Count+Links.Count)+" 附件":"");
}
public partial class Study {
 Idea idea;
 bool filling;
 void IdeasPage(object s,RoutedEventArgs e){
  SetupIdeas30();
  ShowPage(Ideas,Notes,"writing");ListIdeas(idea);
  Say("拖入音频生成灵感卡片，按住 Shift 拖入可附加到当前卡片。");
 }
 void FindIdea(object s,TextChangedEventArgs e){if(Pages!=null)ListIdeas(idea);}
 void ListIdeas(Idea wanted=null){
  var query=IdeaQuery.Text.Trim();
  SearchIdeaLabel.Visibility=query.Length==0?Visibility.Visible:Visibility.Collapsed;
  var list=data.Ideas.Where(n=>(n.Title+"\n"+n.Text+"\n"+n.Terms50+"\n"+string.Join("\n",n.Files.Concat(n.Links))).Contains(query,StringComparison.OrdinalIgnoreCase)).OrderByDescending(n=>n.Changed).ToList();
  Pages.ItemsSource=list;
  Pages.SelectedItem=list.Contains(wanted)?wanted:list.FirstOrDefault();
  // 对当前项重新筛选时 WPF 可能复用同一对象而不发 SelectionChanged。
  // 显式刷新编辑区，保证附件、关系和标题与左侧选中页一致。
  SelectIdea(null,null);
  if(Pages.SelectedItem!=null)Pages.ScrollIntoView(Pages.SelectedItem);
  Count.Text=list.Count+" 条灵感";
 }
 void SelectIdea(object s,SelectionChangedEventArgs e){
  idea=Pages.SelectedItem as Idea;
  Paper.Visibility=idea==null?Visibility.Collapsed:Visibility.Visible;
  BlankNote.Visibility=idea==null?Visibility.Visible:Visibility.Collapsed;
  IdeaHint.Text=data.Ideas.Count==0?"第一条灵感，从一句话开始":"没有找到匹配的灵感";
  if(idea==null)return;
  filling=true;IdeaTitle.Text=idea.Title;IdeaText.Text=idea.Text;filling=false;
  IdeaStamp.Text=idea.Date+"    ·    自动保存到书房";
  IdeaLink.Visibility=idea.Project==""&&!data.Items.Any(x=>x.SourceIdeaId==idea.Id)?Visibility.Collapsed:Visibility.Visible;
  Attachments.Children.Clear();
  RelatedRows30();
  foreach(string file in idea.Files){
   var row=new DockPanel();
   var remove=new Button{Content="×",Style=(Style)Resources["link"],ToolTip="移除关联"};
   remove.Click+=(_,_)=>{idea.Files.Remove(file);UpdateIdea();SelectIdea(null,null);};
   DockPanel.SetDock(remove,Dock.Right);row.Children.Add(remove);
   AttachPreview30(row,file);
   var link=new Button{Content=(File.Exists(file)?"↗   ":"离线   ")+Path.GetFileName(file),ToolTip="在文件夹中显示   ·   "+file,Style=(Style)Resources["link"],HorizontalContentAlignment=HorizontalAlignment.Left};
   link.Click+=(_,_)=>{
    try{if(File.Exists(file))Process.Start(new ProcessStartInfo("explorer.exe"){Arguments="/select,\""+file+"\""});else Say("附件已离线。");}
    catch(Exception ex){Say(ex.Message);}
   };
   row.Children.Add(link);Attachments.Children.Add(row);
  }
 }
 void AddIdea(object s,RoutedEventArgs e){
  IdeaQuery.Clear();var page=new Idea{Title="新灵感"};data.Ideas.Add(page);
  Save();ListIdeas(page);IdeaTitle.Focus();IdeaTitle.SelectAll();
 }
 void UpdateIdea(){
  idea.Changed=DateTime.Now;IdeaStamp.Text=idea.Date+"    ·    自动保存到书房";
  Pages.Items.Refresh();Save();
 }
 void WriteIdea(object s,TextChangedEventArgs e){
  if(filling||idea==null)return;
  idea.Title=IdeaTitle.Text;idea.Text=IdeaText.Text;UpdateIdea();
 }
 void DeleteIdea(object s,RoutedEventArgs e){
  if(idea==null||MessageBox.Show(this,"删除《"+idea.Label+"》？关联的工程和附件会保留。","灵感簿",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  RemoveIdea30(idea);ListIdeas();Save();
 }
 void Attach(object s,RoutedEventArgs e){
  var dlg=new OpenFileDialog{Title="关联附件",Multiselect=true};if(dlg.ShowDialog(this)==true)AddAttachments(dlg.FileNames);
 }
 void AddAttachments(string[] files){
  if(idea==null)AddIdea(null,null);
  foreach(string file in files.Where(File.Exists))
   if(!idea.Files.Any(f=>eq(f,file)))idea.Files.Add(file);
  UpdateIdea();SelectIdea(null,null);
 }
 void Linked(object s,RoutedEventArgs e){
  if(idea==null)return;
  ShowLinkedProjects30(idea);
 }
 void Materialize(object s,RoutedEventArgs e){
  if(idea==null)return;
  string name=string.Concat(idea.Label.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c));
  var dlg=new SaveFileDialog{Title="创建新工程，灵感正文将写入工程备注",Filter="REAPER 工程|*.rpp",FileName=name+".rpp",OverwritePrompt=false};
  if(dlg.ShowDialog(this)!=true)return;
  try{
   var x=NewFromIdea(idea,dlg.FileName);GoTo(x);
   Say("已新建空工程并写入工程备注，附件仍保留在灵感簿中。");
  }catch(Exception ex){Say("创建失败 · "+ex.Message);}
 }
 TrackFile NewFromIdea(Idea page,string path){
  if(!Allowed(path)||path.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new IOException("请在软件目录外选择新的本机 .RPP 路径。");
  if(data.Items.Any(x=>eq(x.FileName,path)))throw new IOException("工程已收录，请换一个新名称。");
  var lines=(page.Label+"\n"+page.Text).ReplaceLineEndings("\n").Replace("\0","").Split('\n');
  using(var fs=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
  using(var writer=new StreamWriter(fs,new UTF8Encoding(false))){
   writer.WriteLine("<REAPER_PROJECT 0.1 \"7.86/win64\" "+DateTimeOffset.UtcNow.ToUnixTimeSeconds());
   writer.WriteLine("  <NOTES 0 2");
   foreach(var line in lines)writer.WriteLine("    |"+line);
   writer.WriteLine("  >\n  TEMPO 120 4 4\n>");
  }
  var entry=AddFile(path,true);
  entry.Status="草稿";entry.Space=current.id;entry.Note=page.Text.ReplaceLineEndings(" ")[..Math.Min(2000,page.Text.ReplaceLineEndings(" ").Length)];
  // 同一灵感可以转成多种写法；旧工程通过 SourceIdeaId 仍可回到同一份笔记。
  entry.SourceIdeaId=page.Id;page.Project=entry.FileName;Save();return entry;
 }
}
