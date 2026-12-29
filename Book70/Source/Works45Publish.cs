// 管理页的交付回查、插件报告和离线作品展示。长耗时检查共用书房 Busy，取消只结束当前检查。
// 作品集必须先预览全部选中条目并确认。预览中不含工程路径、客户、联系方式与内部批注。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace Angel;
public partial class Study {
 sealed partial class WorksDesk45 {
  void Deliveries(){
   var all=groups[WorkKey45(x)].SelectMany(t=>(t.Production?.Deliveries??[]).Select(h=>(project:t,receipt:h)))
    .OrderByDescending(v=>v.receipt.Created).ToArray();
   var intro=Group("交付历史",$"同作各版本共 {all.Length} 批。仅记录启用此功能后实际生成的文件，生成时间不代表已发送或客户签收。");
   intro.Children.Add(ActionButton("准备新交付",()=>host.DeliveryPage40(x),true));
   if(all.Length==0)intro.Children.Add(Hint("在交付管理核对规格并生成交付目录，书房会记录当时的版本、文件和 SHA-256。"));
   Paged(all,(area,entry,index)=>{
    var h=entry.receipt;
    var card=Group(area,h.Version,$"{h.Created:yyyy.MM.dd HH:mm}   ·   {entry.project.Title}   ·   {h.Files.Count} 个文件\n{h.Folder}");
    card.Children.Add(Bar(ActionButton("文件与摘要",()=>host.Dialog("交付清单",h.Version,ShipmentReport45(h))),
     ActionButton("复核当前文件",()=>_=Recheck(h)),ActionButton("查看目录",()=>{
      if(!Directory.Exists(h.Folder)){Say("交付目录已离线。");return;}
      try{host.FolderView30(h.Folder);}catch(Exception e){Say(e.GetBaseException().Message);}
     })));
   });
  }
  async Task Recheck(Shipment45 receipt){
   await host.Busy("重新核对交付文件",async ct=>{
    string report=await Task.Run(()=>VerifyShipment45(receipt,ct),ct);
    return ()=>host.Dialog("交付复核",receipt.Version+"　原交付记录保持不变。",report);
   });
  }
  void Dependencies(){
   var top=Group("工程插件清单","读取当前 RPP 的插件条目，按类型、名称和模块统计。不会加载插件或读取授权信息。");
   top.Children.Add(ActionButton("扫描当前工程",()=>_=Plugins(),true));
  }
  async Task Plugins(){
   var target=x;string path=x.FileName;
   await host.Busy("读取插件依赖",async ct=>{
    var read=await Task.Run(()=>ReadStructure45(path,ct),ct);
    return ()=>{
     if(!Active||x!=target||!eq(target.FileName,path))return;
     body.Children.Clear();Dependencies();
     var card=Group("结果",read.Plugins.Count==0?"没有识别到受支持的插件条目。":"扫描后如修改工程，请重新读取。");
     var text=PluginReport45(target,read);
     var report=PEditor(text,Math.Max(text.Length,200),true);report.IsReadOnly=true;report.MaxHeight=390;report.MinHeight=155;
     card.Children.Add(report);
     card.Children.Add(ActionButton("导出插件清单",()=>TextExport("插件清单",text)));
    };
   });
  }
  void Folio(){
   var information=p.Public;
   var intro=Group("离线作品集","生成单个 HTML 文件。公开页只显示单独填写的公开文字和逐项选择的封面。不会包含音频、工程路径、私人署名、客户联系信息或批注。");
   var tools=Bar(ActionButton("预览与导出",PreviewFolio,true),ActionButton("浏览已选",()=>{filter="已公开";query.Clear();page=0;Refresh();}));
   intro.Children.Add(tools);
   var publicCard=Group("公开资料","初始不选中任何工程。请先确认文字与图片可公开，尤其要核对已印在封面上的内容。");
   publicCard.Children.Add(Bar(host.SCheck30("收录此版本",information.Include,v=>information.Include=v),
    host.SCheck30("同时公开封面",information.Cover,v=>information.Cover=v)));
   publicCard.Children.Add(PField("公开标题",Entry(information.Title,v=>information.Title=v)));
   publicCard.Children.Add(PField("公开署名",Entry(information.Credit,v=>information.Credit=v)));
   publicCard.Children.Add(PField("作品介绍",Entry(information.Description,v=>information.Description=v,true)));
   if(!string.IsNullOrEmpty(x.Cover)){
    var image=new Border{Width=135,Height=135,CornerRadius=new CornerRadius(7),Background=x.Jacket,HorizontalAlignment=HorizontalAlignment.Left,
     Margin=new Thickness(0,12,0,0),ToolTip="勾选「同时公开封面」才会导出这张图片。"};
    publicCard.Children.Add(image);
   }
  }
  void PreviewFolio(){
   try{
    var all=PublicPages45(book);
    string body=string.Join("\n\n",all.Select((e,i)=>$"{i+1:D2}  {e.Title}   {(e.Image==""?"文字":"含封面")}\n{e.Credit}\n{e.Text}"));
    host.Dialog("核对将公开的资料",$"共 {all.Length} 个版本，其中 {all.Count(v=>v.Image!="")} 个含封面。确认后选择本地保存位置。",body,"保存 HTML",async()=>{
     var file=new SaveFileDialog{Title="保存公开作品集",Filter="离线网页|*.html",DefaultExt=".html",FileName="作品选集-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".html"};
     if(file.ShowDialog(host)!=true)return;
     string path=file.FileName;
     await host.Busy("生成离线作品集",async ct=>{
      await Task.Run(()=>BuildPortfolio45(all,path,ct),ct);
      return ()=>host.Dialog("作品集已保存","可离线查看。分享前请在浏览器复核文字和封面。",path,"查看位置",()=>host.Locate(path));
     });
    });
   }catch(Exception e){host.Dialog("需要先核对公开资料",e.GetBaseException().Message);}
  }
 }
}
