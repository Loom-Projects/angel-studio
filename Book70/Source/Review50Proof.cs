// 5.0 文件重定位与重复识别。仅允许用户挑选候选，先预览再确认。不会搬移、删除或重命名任何素材。
// 同名覆盖后从前次已保存的指纹查找旧版。PCM 相同只能说明可供复听，不能继承旧版签署关系。
using Microsoft.Win32;
using System.IO;
using System.Windows.Controls;
namespace Angel;
public partial class Study {
 sealed record Proof50(string PathName,string Sha,string Pcm,string Rev);
 static Proof50 InspectFile50(string path,CancellationToken ct){
  string rev=Revision50(path);
  string sha=AudioHash50(path,ct),pcm="";
  if(eq(Path.GetExtension(path),".wav")||eq(Path.GetExtension(path),".flac")){
   try{pcm=PcmHash50(path,ct);}
   catch(Exception ex)when(ex is IOException or InvalidDataException or NotSupportedException or System.Runtime.InteropServices.COMException){}
  }
  if(rev==""||Revision50(path)!=rev)throw new IOException("核对期间文件已变化。");
  return new(path,sha,pcm,rev);
 }
 // 只有旧文件离线、候选完整摘要相同且用户确认后才重建路径。保持旧工程起点、批注 ID、草稿内容。
 // 目标有独立的工程起点时不覆盖。恢复旧时刻需先在目标版本上人工核对。
 static bool Rebind50(ShelfData book,string oldPath,string sha,Proof50 target,bool confirmed){
  if(!confirmed||string.IsNullOrEmpty(sha)||sha!=target.Sha||Online45(oldPath)||IsOfflinePath50(target.PathName)||
     !Online45(target.PathName)||target.Rev!=Revision50(target.PathName)||CachedHash50(target.PathName,target.Rev)!=sha)return false;
  string stamp=PrintStamp(target.PathName);
  bool touched=false;
  foreach(var item in book.Items){
   bool approved=eq(item.Approved,oldPath)&&item.ApprovedFingerprint50==sha;
   var versions=item.ReviewVersions45.Where(v=>eq(v.PathName,oldPath)&&v.Fingerprint50==sha).ToArray();
   var notes=item.ListenNotes.Where(n=>eq(n.PathName,oldPath)&&n.Fingerprint50==sha).ToArray();
    // 审听批次的原始文件可能从未是工程首选或定稿。只改匹配摘要的登记，不因此增加试听记录。
    foreach(var clip in item.ReviewPacks60.SelectMany(p=>p.Clips).Where(c=>eq(c.PathName,oldPath)&&c.Original==sha)){
     clip.PathName=target.PathName;touched=true;
    }
   if(!approved&&notes.Length==0&&versions.Length==0)continue;
   if(approved){item.Approved=target.PathName;item.ApprovedStamp=stamp;}
   foreach(var n in notes){n.PathName=target.PathName;n.Stamp=stamp;}
   foreach(var v in versions){v.PathName=target.PathName;v.Stamp=stamp;}
   if(eq(item.Audio,oldPath))item.Audio=target.PathName;
   item.Prints.RemoveAll(p=>eq(p,oldPath));
   if(!item.Prints.Any(p=>eq(p,target.PathName)))item.Prints.Add(target.PathName);
   var old=item.Origins.FirstOrDefault(p=>eq(p.Key,oldPath));
   if(old.Key!=null&&!item.Origins.Keys.Any(k=>eq(k,target.PathName))){
    item.Origins[target.PathName]=old.Value;item.OriginStamps45[target.PathName]=stamp;item.OriginRevisions50[target.PathName]=target.Rev;
   }
   touched=true;
  }
  var source=Source50(book,oldPath);
  if(source?.Sha==sha&&Source50(book,target.PathName)==null){
   source.PathName=target.PathName;touched=true;
  }
  if(touched){
   if(eq(book.LastVersion50,oldPath))book.LastVersion50=target.PathName;
   if(eq(book.LastFocus50,oldPath))book.LastFocus50=target.PathName;
  }
  return touched;
 }
 sealed partial class ListeningRoom30{
  List<Proof50> checked50=[];
  void InspectChoice50(string[] paths){
   _=ToolRun50(ct=>paths.Where(Online45).Distinct(StringComparer.OrdinalIgnoreCase).Select(s=>InspectFile50(s,ct)).ToList(),rows=>{
    checked50=rows;
    foreach(var proof in rows.Where(v=>!IsOfflinePath50(v.PathName))){
     var saved=Source50(owner.data,proof.PathName,true);
     if(saved.Sha==""||saved.Sha==proof.Sha){saved.Sha=proof.Sha;saved.Pcm=proof.Pcm;}
     if(Audible?.Local==false&&eq(Audible.Audio,proof.PathName)){
      var v=RememberVersion45(Audible.Item,proof.PathName,PrintStamp(proof.PathName));
      if(v.Fingerprint50==""||v.Fingerprint50==proof.Sha){v.Fingerprint50=proof.Sha;v.Pcm50=proof.Pcm;}
     }
    }
    owner.Save();
    if(rows.Count>0)owner.Say("内容核验完成。相同 PCM 只作音频内容相似提示。");
   });
  }
  void DrawIdentity50(){
   AddControl(Text30("核对指纹与移动",16,true),13);
   Hint("选中移位后的文件，或一次选多份比对。相同字节可以确认重新定位，PCM 相同仅提示重复。");
   var now=Small("核对当前",()=>InspectChoice50([Audible.Audio]));now.IsEnabled=ready;
   var choose=Small("选文件比对",()=>{
    var picker=new OpenFileDialog{Title="核对本机音频与书房记录",Filter="音频|*.wav;*.flac;*.mp3",Multiselect=true};
    if(picker.ShowDialog(owner)==true)InspectChoice50(picker.FileNames);
   });
   AddControl(Columns40(now,choose));
   if(ready&&!Audible.Local)Hint(FinalTitle45(Audible.Item)+"   ·   "+Path.GetFileName(Audible.Audio),"gold");
   var records=owner.data.Items.SelectMany(i=>i.ReviewVersions45.Select(v=>(Path:v.PathName,Sha:v.Fingerprint50,Pcm:v.Pcm50))
     .Append((i.Approved,i.ApprovedFingerprint50,"")).Concat(i.ListenNotes.Select(n=>(n.PathName,n.Fingerprint50,""))))
    .Concat(owner.data.AudioShelf50.Select(r=>(r.PathName,r.Sha,r.Pcm)))
    .Concat(owner.data.Items.SelectMany(x=>x.ReviewPacks60).SelectMany(p=>p.Clips).Select(c=>(c.PathName,c.Original,"")))
    .Concat(checked50.Select(r=>(r.PathName,r.Sha,r.Pcm))).Where(v=>!string.IsNullOrEmpty(v.Item2))
    .Distinct().ToArray();
   foreach(var row in checked50.Take(80)){
    var label=Text30(Path.GetFileName(row.PathName),14,true);label.ToolTip=row.PathName;AddControl(label,14);
    var signature=Text30("SHA-256    "+row.Sha[..16]+"…",12,false,"sub");signature.ToolTip=row.Sha;AddControl(signature,4);
    if(row.Pcm!=""){var pcm=Text30("PCM    "+row.Pcm[..16]+"…",12,false,"sub");pcm.ToolTip=row.Pcm;AddControl(pcm,4);}
    var matches=records.Where(v=>!eq(v.Item1,row.PathName)&&(v.Item2==row.Sha||row.Pcm!=""&&v.Item3==row.Pcm)).ToArray();
    if(records.Any(v=>eq(v.Item1,row.PathName)&&v.Item2!=row.Sha))Hint("同一路径有其他内容版本，先核对历史。","gold");
    if(matches.Length==0)Hint("未发现其他已核验的同源文件。");
    foreach(var match in matches.DistinctBy(v=>v.Item1).Take(20)){
     bool exact=match.Item2==row.Sha;
     var pair=Text30((exact?"字节相同":"PCM 相同")+"    "+Path.GetFileName(match.Item1),12,false,exact?"gold":"sub");
     pair.ToolTip=match.Item1;AddControl(pair,4);
     if(!exact||Online45(match.Item1)||IsOfflinePath50(row.PathName))continue;
     AddControl(Small("确认重新定位…",()=>owner.Dialog("重建已核验的音频路径",
      "原文件离线，候选文件的完整字节指纹相同。","原路径\n"+match.Item1+"\n\n新路径\n"+row.PathName+
       "\n\n将更新符合指纹的书房记录。未核验的旧批注、历史草稿与原工程保持不变。","确认路径",()=>{
       if(dead)return;
       if(Rebind50(owner.data,match.Item1,row.Sha,row,true)){
        owner.Save();owner.Say("已更新匹配的音频记录。重新进入留声室即可刷新队列。");RefreshPanel40();
       }else owner.Say("文件已变化或没有可重建的记录，未修改。");
      })));
    }
   }
  }
 }
}
