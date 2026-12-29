// Ctrl+K 联合检索。读取 SQLite 的作品词条和上次用户发起的本地结构分析，不在每次键入时扫描硬盘。
// 组合条件解析只消费确定的年、状态、BPM 与领域词。其余输入按普通文字处理，不执行任何脚本。
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
namespace Angel;
public partial class Study {
 sealed record SearchHit45(string Type,string Name,string Detail,Action Open);
 sealed record Constraint45(int Year,int Finished,double Rate,string Op,string Domain,string[] Words){
  public bool Structured=>Year!=0||Finished!=0||Rate!=0||Domain!="";
 }
 static Constraint45 ParseSearch45(string input){
  var text=input.ToLowerInvariant().Trim();
  int year=0,finished=0;double bpm=0;string op="",domain="";
  string Consume(string regex){
   var match=Regex.Match(text,regex);if(!match.Success)return "";
   text=text.Remove(match.Index,match.Length).Insert(match.Index," ");return match.Value;
  }
  string when=Consume(@"今年|去年|前年|(?:19|20)\d\d年");
  if(when!="")year=when.Length==5?int.Parse(when[..4]):DateTime.Now.Year-(when=="去年"?1:when=="前年"?2:0);
  string state=Consume("还没完成|尚未完成|没有完成|未完成|已完成|已完工");
  if(state!="")finished=state.StartsWith("已")?1:-1;
  var tempo=Regex.Match(text,@"(?:(高于|超过|大于|低于|小于|至少|至多|>=|<=|>|<|=)\s*)?(\d{1,3}(?:\.\d+)?)\s*bpm\s*(以上|以下)?");
  if(tempo.Success){
   bpm=double.Parse(tempo.Groups[2].Value,CultureInfo.InvariantCulture);
   op=tempo.Groups[1].Value+tempo.Groups[3].Value;
   text=text.Remove(tempo.Index,tempo.Length);
  }
  string style=Consume("(?:电子|管弦|术曲|流行|影视|游戏|视频)(?=类?的?(?:音乐|工程|作品))");
  if(style!="")domain=style;
  if(year>0||finished!=0||bpm>0||domain!="")text=Regex.Replace(text,"(?:写|创作|制作)的|的?(?:工程|作品)|类?音乐|(?:^|[ 、，,])的(?=[ 、，,]|$)"," ");
  return new(year,finished,bpm,op,domain,Regex.Split(text,@"[\s、，,]+").Where(s=>s!=""&&s!="的").ToArray());
 }
 bool ProjectHits45(TrackFile t,Constraint45 c,ISet<string> ids){
  if(c.Finished!=0&&t.Finished30!=(c.Finished==1))return false;
  if(c.Year>0&&(t.Year40>0?t.Year40:t.Dossier.Created?.Year??t.Modified.Year)!=c.Year)return false;
  var info=Cached45(t);
  if(c.Rate>0){
   string raw=Prefer40(t.Dossier.Tempo,info?.Tempo);
   var found=Regex.Match(raw??"",@"\d+(?:\.\d+)?");
   if(!double.TryParse(found.Value,NumberStyles.Number,CultureInfo.InvariantCulture,out double value))return false;
   if(!(c.Op switch{">" or "大于" or "高于" or "超过"=>value>c.Rate,"<" or "小于" or "低于"=>value<c.Rate,">=" or "至少" or "以上"=>value>=c.Rate,
    "<=" or "至多" or "以下"=>value<=c.Rate,_=>Math.Abs(value-c.Rate)<.01}))return false;
  }
  if(c.Domain!=""){
   var hint=Prefer40(t.Domain40,t.Group,profiles.FirstOrDefault(p=>p.id==t.Space)?.name,Infer40(t,null,data.Rules40).Domain);
   if(!hint.Contains(c.Domain))return false;
  }
  if(c.Words.Length==0||ids?.Contains(t.ProjectId)==true)return true;
  return c.Words.All(w=>t.MatchesText30(w)||t.MatchesWorks45(w)||info?.Plugins.Any(p=>p.Contains(w,StringComparison.OrdinalIgnoreCase))==true||Terms45(t).Contains(w));
 }
 List<SearchHit45> SearchEntries45(string query){
  var c=ParseSearch45(query);var hits=new List<SearchHit45>();RestoreMap45();
  bool Contains(string v)=>c.Words.All(w=>v?.Contains(w,StringComparison.OrdinalIgnoreCase)==true);
  void Command45(string label,string help,Action action){
   if(!c.Structured&&Contains(label+" "+help))hits.Add(new("命令",label,help,action));
  }
  Command45("安格尔助手","本地问答、自然语言找作品",Assistant70);
  Command45("常用操作","自定义常用功能",QuickDesk70);
  Command45("作品总览","主工程、分支、试听和交付",Desk70);
  Command45("收工与回访","创作记录及沉睡作品",Recap70);
  Command45("资料监视","关注导出、插画、视频、反馈",WatchDesk70);
  Command45("运行偏好","清理缓存策略、界面密度和启动诊断",Runtime70);
  Command45("多版精听","时间映射、频谱",CompareSound70);
  Command45("反馈轮次","客户修改进度",FeedbackSound70);
  Command45("交付预检","交付预设",DeliverySound70);
  Command45("备份演练","恢复验证与容量",SafeDesk70);
  Command45("离线同步","跨设备与冲突",SyncDesk70);
  Command45("便携更新","应用离线升级",UpdateDesk70);
  Command45("待整理收件箱","自动分组、版本树和导出发现",Inbox50);
  Command45("工程搬家","共用素材与迁移预演",MovePage50);
  Command45("批量整理","多选、分组和标签",BatchPage50);
  Command45("作品时间线","会话、创作记忆与上次进度",Timeline50);
  Command45("清理缓存","检查本地占用与可再生的缩略图、波形",()=>_=SpacePreview40());
  Command45("沉浸书房","交互场景与安格尔",Room60);
  Command45("首页布局","尺寸、极简与布局预设",Layout60);
  Command45("灵感墙","画布、配色和连线",Wall60);Command45("灵感回访","重温旧构思",RediscoverPage60);
  Command45("创作关系","溯源与交付",StoryPage60);Command45("工程用途","模板、练习、作品、资料",Context60);
  Command45("任务与通知","运行记录与提醒",Activity60);
  Command45("审听报告","分析试听音频",SoundLab60);Command45("客户审听","本地反馈包",ClientReview60);
  Command45("可移植性","磁盘与工程依赖",Portability60);Command45("灾难恢复","增量、整库备份与恢复",Rescue60);
  Command45("纪念册 2.0","创作回顾",Album60);
  Command45("灵感阁","散落素材、情绪、速度与调性",Inspiration50);
  Command45("参考曲库","留声室参考音乐",ReferenceShelf50);
  Command45("自定义空间","导航显示和顺序",Customize50);
  Command45("安格尔日常","时段、场景与季节",Daily50);
  Command45("快速开题","新建电子工程、管弦等骨架",QuickStart45);
  Command45("检查缺失素材","工程整理与健康检查",()=>EnterJobs(null));
  Command45("作品管理","委托、配乐、Cue 与游戏音效",()=>OpenWorks45(selected));
  Command45("留声室","音频矩阵、盲听、响度分析",()=>ListenFrom(null));
  Command45("智能分类","规则和重复检测",Classes40);
  Command45("存储地图","素材依赖与插件扫描",DiskPage45);
  Command45("操作历史","撤销与回收站",()=>HistoryPage45(false));
  Command45("多书房","管理个人与委托分库",Rooms45);
  Command45("书房设置","迁移、启动目标与备份",()=>SettingsPage(null,null));
  Command45("创作纪念册","回顾与导出",()=>{HomePage(null,null);MemoryBook70();});
  if(query.Trim()=="")return hits;
  HashSet<string> candidates=null;
  if(db45!=null&&c.Words.Length>0){
   try{
    foreach(var word in c.Words){
     var ids=db45.Query("SELECT id FROM catalog WHERE instr(words,?)>0",word).Select(r=>r[0]);
     if(candidates==null)candidates=ids.ToHashSet();else candidates.IntersectWith(ids);
    }
   }catch(Exception ex){DbFailure45(ex);}
  }
  foreach(var item in data.Items){
   var t=item;
   if(ProjectHits45(t,c,candidates))hits.Add(new("工程",t.CardTitle30,string.Join("   ·   ",new[]{t.Domain40,t.Status,t.Dossier.Key,Prefer40(t.Dossier.Tempo,Cached45(t)?.Tempo)}.Where(s=>!string.IsNullOrWhiteSpace(s))),()=>GoTo(t)));
   if(c.Structured)continue;
   foreach(var note in t.ListenNotes.Where(n=>Contains(n.Text)))hits.Add(new("批注",note.Text,t.CardTitle30+"   ·   "+TimeText(note.Time+note.Start),()=>LocateReview45(t,note)));
   foreach(var file in t.Prints.Concat([t.Audio,t.Approved]).Where(f=>!string.IsNullOrWhiteSpace(f)&&f!="!"&&Contains(f)).Distinct(Paths30))
    hits.Add(new("试听",Path.GetFileName(file),t.CardTitle30,()=>OpenReview45(t)));
   foreach(var name in (Cached45(t)?.Plugins??[]).Where(Contains))hits.Add(new("插件",name,t.CardTitle30,()=>OpenWorks45(t)));
  }
  if(!c.Structured){
   foreach(var card in data.Ideas.Where(i=>Contains(i.Title+" "+i.Text+" "+i.Terms50+" "+string.Join(" ",i.Files))))
    hits.Add(new("灵感",card.Label,card.Text,()=>{IdeasPage(null,null);IdeaQuery.Clear();ListIdeas(card);}));
   foreach(var w in data.Walls60.Where(w=>Contains(w.Name)||w.Cards.Any(n=>Contains(n.Title+" "+n.Body+" "+n.Band))))
    hits.Add(new("灵感墙",w.Name,w.Cards.Count+" 张卡片",()=>{wallKey60=w.Id;Wall60();}));
   foreach(var track in data.Listening40.Files.Where(f=>Contains(f.Path)))
    hits.Add(new("音频",Path.GetFileName(track.Path),"留声室 · 独立音频",()=>ListenFrom(null)));
   foreach(var note in data.Listening40.Notes.Where(n=>Contains(n.Text))){
    var item=data.Items.FirstOrDefault(t=>"p:"+t.ProjectId==note.Key);
    hits.Add(new("批注",note.Text,TimeText(note.At),()=>ListenFrom(item)));
   }
   foreach(var person in data.Clients45.Where(v=>Contains(v.Name)))hits.Add(new("客户",person.Name,"作品与委托",()=>OpenWorks45(null)));
  }
  return hits;
 }
 void SearchPage45(string query){
  if(!Write())return;
  Panel45("全局搜索","Ctrl + K　搜索当前书房。插件与工程 BPM 来自上次结构扫描。");
  var main=Head40(SettingsRoot,"全局搜索",SButton30("更新结构索引",()=>_=RefreshMap45(()=>SearchPage45(query45))),SButton30("书房管理",Manage45));
  var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);main.Children.Add(top);
  var field=Input40(query,"工程、批注、灵感、音频、插件及命令",200);field.FontSize=17;
  var count=SText30("");var list=new StackPanel();var scroll=Scroll40(list);
  top.Children.Add(field);top.Children.Add(count);main.Children.Add(scroll);
  var pending=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(185)};
  List<SearchHit45> found=[];int offset=0;
  var more=SButton30("更多结果",null);
  void Next(){
   list.Children.Remove(more);
   foreach(var result in found.Skip(offset).Take(36)){
    var line=new DockPanel{Margin=new Thickness(0,3,0,3)};
    var type=PText(result.Type,13,"coral",true);type.Width=68;type.VerticalAlignment=VerticalAlignment.Center;line.Children.Add(type);
    var detail=PText(result.Detail?.ReplaceLineEndings(" ")??"",12,"sub");detail.TextTrimming=TextTrimming.CharacterEllipsis;
    var title=PText(result.Name.ReplaceLineEndings(" "),15,"ink",true);title.TextTrimming=TextTrimming.CharacterEllipsis;
    var stack=new StackPanel();stack.Children.Add(title);stack.Children.Add(detail);line.Children.Add(stack);
    var button=SButton30("",result.Open);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Content=line;list.Children.Add(button);
   }
   offset+=36;if(found.Count>offset)list.Children.Add(more);
  }
  void Draw(){
   pending.Stop();if(activePage!=SettingsRoot||section45!="全局搜索")return;
   query45=field.Text;found=SearchEntries45(query45);offset=0;list.Children.Clear();scroll.ScrollToTop();
   count.Text=(query45==""?"试试「今年写的、还没完成的、160 BPM 以上的电子工程」":"找到 "+found.Count+" 项")+"　 ·　回车打开首项";Next();
  }
  pending.Tick+=(_,_)=>Draw();more.Click+=(_,_)=>Next();field.TextChanged+=(_,_)=>{pending.Stop();pending.Start();};
  field.Unloaded+=(_,_)=>pending.Stop();field.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter){Draw();found.FirstOrDefault()?.Open();e.Handled=true;}};
  Draw();field.Focus();field.SelectAll();
 }
}
