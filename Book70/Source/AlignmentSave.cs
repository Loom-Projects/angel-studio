using System.IO;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Angel;
public partial class Study {
 static string TimeField(double seconds)=>seconds.ToString("G17",CultureInfo.InvariantCulture);
 static string[] ApplyTiming(string[] linked,Alignment model){
  var edits=model.Rows.Where(t=>t.Clip.Replace&&t.Valid&&t.Changed).ToDictionary(t=>t.Clip.Begin);
  var result=new List<string>();
  int id=linked.Select(line=>line.Trim()).Where(l=>l.StartsWith("IID ")).Select(r=>int.TryParse(r[4..],out int n)?n:0).DefaultIfEmpty(0).Max();
  void Set(string[] lines,string key,string value){
   var keys=Enumerable.Range(0,lines.Length).Where(k=>lines[k].TrimStart().StartsWith(key+" ")).ToArray();
   if(keys.Length!=1)throw new IOException("片段结构特殊，无法安全改写 "+key);
   int row=keys.Single();string old=lines[row];
   lines[row]=old[..(old.Length-old.TrimStart().Length)]+key+" "+value;
  }
  int done=0;
  for(int i=0;i<linked.Length;i++){
   if(!edits.TryGetValue(i,out var t)){result.Add(linked[i]);continue;}
   var c=t.Clip;
   if(c.End>=linked.Length||linked[i].Trim()!="<ITEM"||linked[c.End].Trim()!=">")throw new IOException("片段结构发生变化。");
   string[] part=linked[i..(c.End+1)];
   Set(part,"SOFFS",TimeField(t.First));
   if(t.Split){
    if(part.Any(l=>Regex.IsMatch(l.TrimStart(),@"^(GROUP|TAKEFX|POOLEDEVTS|FIXEDLANE|FREEMODE|STRETCHMARKER|RECPASS|TAKEMARKER|P_EXT:|VOLENV)\b")))throw new IOException("该片段包含特殊分组或标记，不能安全拆分。");
    var right=(string[])part.Clone();
    Set(part,"LENGTH",TimeField(t.Cut));
    Set(part,"FADEOUT","1 0.004 0 1 0 0 0");
    result.AddRange(part);
    Set(right,"POSITION",TimeField(c.Position+t.Cut));
    Set(right,"LENGTH",TimeField(c.Length-t.Cut));
    Set(right,"SOFFS",TimeField(t.Next+t.Cut*c.Rate));
    Set(right,"FADEIN","1 0.004 0 1 0 0 0");
    Set(right,"IGUID",Guid.NewGuid().ToString("B").ToUpperInvariant());
    Set(right,"GUID",Guid.NewGuid().ToString("B").ToUpperInvariant());
    Set(right,"IID",checked(++id).ToString(CultureInfo.InvariantCulture));
    result.AddRange(right);
   }else result.AddRange(part);
   done++;i=c.End;
  }
  if(done!=edits.Count)throw new IOException("未能应用全部校准。");
  return result.ToArray();
 }
 static async Task<string> WriteAligned(Alignment model,string output,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  if(!model.Ready)throw new IOException("只有通过检测的错位片段才能校准。");
  var choice=model.Choice;var loss=choice.Loss;
  string folder=Path.GetDirectoryName(output);
  SafeDestination(folder);
  if(!Allowed(output)||File.Exists(output)||Directory.Exists(output)||loss.Scan.Files.Contains(output)||eq(output,loss.Item.FileName))throw new IOException("请为副本选择未使用的新文件名。");
  using var project=File.OpenRead(loss.Item.FileName);
  using var media=File.OpenRead(choice.Pick.FileName);
  void Validate(){
   if(FileDigest(project,ct)!=model.ProjectHash||FileDigest(media,ct)!=choice.Digest)throw new IOException("工程或候选文件已变化，请重新检测。");
   foreach(var k in model.Digests)if(Fingerprint(k.Key,ct)!=k.Value)throw new IOException("历史导出已变化，请重新检测。");
  }
  Validate();
  string tmp=Path.Combine(folder,".angel-timing-"+Guid.NewGuid().ToString("N"));
  string copy=tmp+".rpp",pending=tmp+".partial";
  bool intermediate=false,writing=false;
  try{
   await LinkCopy([choice],copy,ct).ConfigureAwait(false);intermediate=true;
   var modified=ApplyTiming(File.ReadAllLines(copy,new UTF8Encoding(false,true)),model);
   using(var file=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    writing=true;
    using var text=new StreamWriter(file,new UTF8Encoding(false));
    foreach(var row in modified){ct.ThrowIfCancellationRequested();text.WriteLine(row);}
   }
   var report=await Scan(pending,ct).ConfigureAwait(false);
   int added=model.Rows.Count(t=>t.Changed&&t.Valid&&t.Clip.Replace&&t.Split);
   var source=loss.Scan;
   if(!report.Ok||report.Items!=source.Items+added||report.Markers!=source.Markers||report.Tracks!=source.Tracks||report.Plugins!=source.Plugins||
      report.Missing!=source.Missing-1||report.References.Count!=source.References.Count+added||report.Remote!=source.Remote||Math.Abs(report.End-source.End)>.000001)
     throw new IOException("校准后结构或片段范围复核失败。");
   var expected=new List<(string path,double start,double end,string type)>();
   foreach(var r in source.References){
    if(!eq(r.Actual,loss.Old)){expected.Add((r.Actual,r.Start,r.Until,r.Format));continue;}
    var t=model.Rows.Single(k=>k.Clip.Ref.Line==r.Line);
    var c=t.Clip;
    expected.Add((choice.Pick.FileName,t.First,t.First+(t.Split?t.Cut:c.Length)*c.Rate,NewType(choice.Pick.Kind)));
    if(t.Split)expected.Add((choice.Pick.FileName,t.Next+t.Cut*c.Rate,t.Next+c.Length*c.Rate,NewType(choice.Pick.Kind)));
   }
   for(int i=0;i<expected.Count;i++){
    var e=expected[i];var r=report.References[i];
    if(!eq(e.path,r.Actual)||e.type!=r.Format||Math.Abs(e.start-r.Start)>1e-6||Math.Abs(e.end-r.Until)>1e-6)throw new IOException("副本中来源路径或素材偏移不符。");
   }
   Validate();ct.ThrowIfCancellationRequested();
   File.Move(pending,output,false);writing=false;
   return output;
  }finally{
   if(intermediate)try{File.Delete(copy);}catch(IOException){}
   if(writing)try{File.Delete(pending);}catch(IOException){}
  }
 }
}
