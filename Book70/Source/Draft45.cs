// 灵感转工程。入口 QuickStart45；只输出用户明确选择的新文件。
// 读取工作台的轨道骨架和两个内置管弦模板，不执行 Lua，不复制附件或替用户加载音源。
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace Angel;
public partial class Study {
 sealed record Seed(string Space,string Name,string[] Tracks,string Rpp="");
 sealed record Draft(Seed Template,string Notes,string Bpm,string Beats,string Unit);
 static readonly UTF8Encoding StrictUtf8=new(false,true);

 // 只认 manager.lua 的纯字符串字面量表。工作台改为动态模板时隐藏未识别的项；
 // 不能执行 Lua 或把配置内的模板名当成任意磁盘路径。
 static Dictionary<string,string[]> TrackSkeletons(string profileRoot){
  var result=new Dictionary<string,string[]>(StringComparer.Ordinal);
  string file=Path.Combine(profileRoot,"Scripts","AngelWorkspace","manager.lua");
  if(!File.Exists(file))return result;
  bool reading=false;
  foreach(var line in File.ReadLines(file,StrictUtf8)){
   if(!reading){reading=line.Trim()=="local templates={";continue;}
   if(line.Trim()=="}")break;
   var row=Regex.Match(line,@"^\s*\['([^']+)'\]\s*=\s*\{\s*('([^']+)'(?:\s*,\s*'[^']+')*)\s*\},?\s*$");
   if(!row.Success)continue;
   var names=Regex.Matches(row.Groups[2].Value,@"'([^']+)'").Select(m=>m.Groups[1].Value).ToArray();
   if(names.Length is >=1 and <=128&&names.All(n=>n.Length<=120&&n.IndexOfAny(['"','\\','\0'])<0))result[row.Groups[1].Value]=names;
  }
  return result;
 }
 Dictionary<string,Seed> DraftChoices(){
  var seeds=new Dictionary<string,Seed>{
   [$"空白工程  ·  {current.name}"]=new(current.id,"空工程",[])
  };
  var skeletons=TrackSkeletons(ActiveProfile45());
  foreach(var profile in profiles)foreach(string name in profile.templates){
   string label=profile.name+"  ·  "+name;
   if(skeletons.TryGetValue(name,out var tracks))seeds[label]=new(profile.id,name,tracks);
   else if(name is "室内乐" or "管弦编制"){
    string path=Path.Combine(ActiveProfile45(),"ProjectTemplates",name+".rpp");
    if(File.Exists(path))seeds[label]=new(profile.id,name,[],path);
   }
  }
  return seeds;
 }

 // 允许写灵感时暂留半个拍号。仅在明确创建前验证，空值沿用模板，调性只写备注。
 static Draft PrepareDraft(Idea page,Seed seed,string bpm="",string meter="",string key=""){
  bpm=bpm.Trim().Replace(',','.');meter=meter.Trim();key=key.Trim();
  if(bpm.Length>0){
   if(!decimal.TryParse(bpm,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var n)||n is <20 or >480)
    throw new ArgumentException("BPM 请填 20–480，或留空沿用模板。");
   bpm=n.ToString(CultureInfo.InvariantCulture);
  }
  string a="",b="";
  if(meter.Length>0){
   var parts=meter.Split('/');
   if(parts.Length!=2||!int.TryParse(parts[0],out int beats)||beats is <1 or >64||
     !int.TryParse(parts[1],out int unit)||unit is not (1 or 2 or 4 or 8 or 16 or 32 or 64))
    throw new ArgumentException("拍号请填写 4/4、6/8 等格式，或留空沿用模板。");
   a=beats.ToString(CultureInfo.InvariantCulture);b=unit.ToString(CultureInfo.InvariantCulture);
  }
  var metadata=string.Join("   ·   ",new[]{bpm==""?"":bpm+" BPM",a==""?"":a+"/"+b,key}.Where(v=>v.Length>0));
  // 每行都带 RPP 注释前缀，包含尖括号或特殊符号的歌词不会变成新的工程块。
  string text=page.Label+"\n"+(metadata==""?"":metadata+"\n")+page.Text;
  var notes=string.Join("\r\n",text.ReplaceLineEndings("\n").Replace("\0","").Split('\n').Select(line=>"    |"+line))+"\r\n";
  return new(seed,notes,bpm,a,b);
 }
 static void EmptyOrTracks(Stream output,Draft draft){
  using var writer=new StreamWriter(output,StrictUtf8,4096,true);
  writer.WriteLine("<REAPER_PROJECT 0.1 \"7.86/win64\" "+DateTimeOffset.UtcNow.ToUnixTimeSeconds());
  writer.WriteLine("  <NOTES 0 2");writer.Write(draft.Notes);writer.WriteLine("  >");
  writer.WriteLine($"  TEMPO {(draft.Bpm==""?"120":draft.Bpm)} {(draft.Beats==""?"4 4":draft.Beats+" "+draft.Unit)}");
  // 与工作台按两轨一组的 Windows COLORREF 调色对应。GUID 交给宿主在首次加载时生成。
  int[] colors=[0x16653cf,0x15499cc,0x19a994d,0x1b07d5d];
  int i=0;
  foreach(string name in draft.Template.Tracks){
   writer.WriteLine("  <TRACK");
   writer.WriteLine($"    NAME \"{name}\"");
   writer.WriteLine($"    PEAKCOL {colors[(i++/2)%colors.Length]}");
   writer.WriteLine("  >");
  }
  writer.WriteLine(">");
 }
 static void OrchestralCopy(Stream output,Draft draft){
  // 两个内置模板的工程备注及节拍位于首轨之前。只改写这段头部，其余数十 MB 的轨道、
  // 发送与插件块逐字节复制，避免编码或换行转换改变设备状态。布局变化时拒绝猜写。
  using var original=File.OpenRead(draft.Template.Rpp);
  byte[] bytes=new byte[Math.Min(original.Length,512*1024)];
  original.ReadExactly(bytes);
  int boundary=bytes.AsSpan().IndexOf("\n  <TRACK "u8);
  if(boundary<0)throw new InvalidDataException("管弦模板头部未知，请选择空白工程。");
  string header=StrictUtf8.GetString(bytes,0,++boundary);
  var note=Regex.Match(header,@"(?m)^  <NOTES [^\n]*\n");
  var tempo=Regex.Match(header,@"(?m)^  TEMPO (\S+) (\d+) (\d+)");
  if(!header.StartsWith("<REAPER_PROJECT ")||!note.Success||!tempo.Success||note.Index>tempo.Index)
   throw new InvalidDataException("管弦模板缺少工程备注或拍号，请检查原模板。");
  if(draft.Bpm!=""||draft.Beats!=""){
   string bpm=draft.Bpm==""?tempo.Groups[1].Value:draft.Bpm;
   string meter=draft.Beats==""?tempo.Groups[2].Value+" "+tempo.Groups[3].Value:draft.Beats+" "+draft.Unit;
   header=header.Remove(tempo.Index,tempo.Length).Insert(tempo.Index,"  TEMPO "+bpm+" "+meter);
  }
  header=header.Insert(note.Index+note.Length,draft.Notes+"    |\r\n");
  output.Write(StrictUtf8.GetBytes(header));
  original.Position=boundary;original.CopyTo(output);
 }
 static void WriteDraft(string path,Draft draft){
  // 与目标同目录的唯一临时文件，最后一步不覆盖。保存对话框后如果目标又出现，
  // File.Move 会失败，原文件保留，作品库也不会收录一份未写完的草稿。
  string temporary=Path.Combine(Path.GetDirectoryName(path),".angel-"+Guid.NewGuid().ToString("N")+".tmp");
  if(File.Exists(path))throw new IOException("文件已存在，请换一个新名称。");
  bool created=false;
  try{
   using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    created=true;
    if(draft.Template.Rpp=="")EmptyOrTracks(output,draft);
    else OrchestralCopy(output,draft);
    output.Flush(true);
   }
   File.Move(temporary,path);created=false;
  }finally{if(created&&File.Exists(temporary))File.Delete(temporary);}
 }
}
