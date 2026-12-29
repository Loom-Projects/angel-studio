using System.IO;
using System.Text.Json;
namespace Angel;
public partial class Study {
 sealed record PreviousSearch(DateTime When,string Scope,Dictionary<string,string[]> Hits);
 static string memoryFile=>Path.Combine(root,"Library","media-search.json");
 static string SearchKey(Loss l)=>l.Item.FileName+"|"+l.Old;
 static void RememberSearch(IEnumerable<Loss> losses,string location){
  var matches=losses.GroupBy(SearchKey,StringComparer.OrdinalIgnoreCase)
   .ToDictionary(g=>g.Key,g=>g.SelectMany(l=>l.Options).Where(c=>c.Allow).Select(c=>c.FileName).Distinct(StringComparer.OrdinalIgnoreCase).Take(200).ToArray());
  if(matches.Count==0||matches.Any(k=>k.Value.Length==0))return;
  string temp=memoryFile+"."+Guid.NewGuid().ToString("N")+".new";
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(memoryFile));
   File.WriteAllText(temp,JsonSerializer.Serialize(new PreviousSearch(DateTime.Now,location,matches),jsonOptions));
   File.Move(temp,memoryFile,true);
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 static (PreviousSearch Record,List<FoundMedia> Hits) RecallSearch(Loss[] pending,CancellationToken ct){
  try{
   if(!File.Exists(memoryFile)||new FileInfo(memoryFile).Length>4*1024*1024)return default;
   var previous=JsonSerializer.Deserialize<PreviousSearch>(File.ReadAllText(memoryFile));
   if(previous==null||previous.When<DateTime.Now.AddDays(-7)||previous.Hits==null)return default;
   var found=new List<FoundMedia>();
   foreach(var l in pending){
    if(!previous.Hits.TryGetValue(SearchKey(l),out var items)||items==null||items.Length==0)return default;
    foreach(var path in items){
     ct.ThrowIfCancellationRequested();
     if(string.IsNullOrEmpty(path)||!LocalPath(path)||!MediaExtension(path)||!eq(Stem(Path.GetFileName(path)),Stem(l.Name)))return default;
     var match=InspectMatch(l,path);
     if(!match.Allow)return default;
     found.Add(new(l,match));
    }
   }
   return(previous,found);
  }catch(OperationCanceledException){throw;}catch{return default;}
 }
}
