// 收件箱不会挂到 desk.json 的整页快照上。小窗和网页都从独立存储按需查询、更新。
// 打开速记窗之前先截取工程识别请求，避免工作站本身成为当前前台程序。
using System.Text.Json.Nodes;
namespace AngelDesk;

sealed partial class Desk
{
    InboxStore inbox=null!;
    InboxWindow? inboxWindow;
    readonly Stack<InboxEntry> inboxDrafts=new();
    bool InboxVisible=>inboxWindow is {IsDisposed:false};
    void InitInbox()=>inbox=new InboxStore(dir);
    void CloseInbox()=>inboxWindow?.Close();
    void OpenInbox(string seed="")=>ShowInboxNote(null,seed);
    void ShowInboxNote(InboxEntry? edit,string seed=""){
        if(stopping)return;
        if(InboxVisible){inboxWindow!.FocusInput();return;}
        try{
            // 新的指令输入和之前 Esc 暂存的草稿互相独立。保存新指令仍保留上回的草稿。
            bool resume=edit==null&&seed==""&&inboxDrafts.Count>0;
            var item=edit??(resume?inboxDrafts.Peek():new InboxEntry(Guid.NewGuid().ToString("N"),DateTimeOffset.Now.ToUnixTimeMilliseconds(),
                "灵感",seed,new("","","",""),""));
            Task<CreativeLink>? link=null;
            if(edit==null&&!resume){
                try{link=CurrentLinkAsync();}
                catch{link=Task.FromResult(new CreativeLink("","","","暂未识别，可手动选择"));}
            }
            var panel=new InboxWindow(item,edit!=null,new ProjectMatcher(state).Titles,LinkForPath,
                note=>SaveInboxNote(note,edit!=null)){Icon=emblem};
            inboxWindow=panel;
            panel.FormClosed+=(_,_)=>{
                if(resume)inboxDrafts.Pop();
                if(!panel.Saved&&edit==null&&!stopping){
                    var unsaved=panel.Snapshot();
                    if(!string.IsNullOrWhiteSpace(unsaved.Text)||unsaved.Reference!="")inboxDrafts.Push(unsaved);
                }
                if(inboxWindow==panel)inboxWindow=null;
            };
            if(check){panel.Location=new Point(-8000,-8000);panel.TopMost=false;}
            panel.Show();panel.FocusInput();
            if(link!=null)panel.Resolve(link);
        }catch(Exception ex){Warn("无法打开收件箱。"+ex.Message);}
    }
    void InboxChanged(string message,bool created=false)=>PostFlow(new{type="inboxChanged",message,created});
    void SaveInboxNote(InboxEntry note,bool edit){
        inbox.Save(note,edit);
        string message=edit?"记录已更新":"已收进创作收件箱";
        if(note.Kind=="待办"&&!note.Converted){
            try{if(inbox.ConvertTask(note.Id,AddLinkedTask))message="已收进收件箱和今日待办";}
            catch(Exception ex){
                // 笔记已单独落盘，即使待办存储暂不可用也不提示用户重复提交正文。
                message="记录已保存，待办未写入。可在收件箱重试。"+ex.Message;
                if(!ready)Warn(message);
            }
        }
        InboxChanged(message,!edit);
    }
    async void InboxCommand(JsonObject msg){
        string token=msg["token"]?.ToString()??"";
        try{
            var id=msg["id"]?.ToString()??"";
            switch(msg["command"]?.ToString()){
                case "list":{
                    string search=msg["query"]?.ToString()?.Trim()??"",kind=msg["kind"]?.ToString()??"",project=msg["project"]?.ToString()??"";
                    int page=msg["page"]?.GetValue<int>()??1;
                    bool archived=msg["archived"]?.GetValue<bool>()==true;
                    // 对长文本的过滤放到后台线程。新页面只接受当前令牌的结果。
                    var scope=ProjectIds(project);
                    var pageData=await Task.Run(()=>inbox.List(search,kind,project,archived,page,scope));
                    if(!stopping)PostFlow(new{type="inboxPage",token,pageData});
                    return;
                }
                case "new":dispatcher.BeginInvoke(()=>OpenInbox());return;
                case "edit":{
                    var item=inbox.Get(id);
                    dispatcher.BeginInvoke(()=>ShowInboxNote(item));return;
                }
                case "copy":{
                    var item=inbox.Get(id);
                    var text=msg["field"]?.ToString() switch{"path"=>item.Link.Path,"reference"=>item.Reference,_=>item.Text};
                    if(!string.IsNullOrEmpty(text)){Clipboard.SetText(text);Warn("已复制");}
                    return;
                }
                case "locate":{
                    // 只展示本地父目录。链接、附件和用户输入从不交给 shell 执行。
                    var item=inbox.Get(id);
                    var path=msg["field"]?.ToString()=="reference"?item.Reference:item.Link.Path;
                    if(!Local(path)||Path.GetDirectoryName(path) is not string folder){Warn("请先核对文件路径。");return;}
                    if(!check)OpenPath(new Uri(folder).AbsoluteUri);
                    return;
                }
                case "archive":inbox.Change(id,true);InboxChanged("已归档");return;
                case "restore":inbox.Change(id,false);InboxChanged("已恢复");return;
                case "delete":inbox.Change(id,null);InboxChanged("记录已移除");return;
                case "task":InboxChanged(inbox.ConvertTask(id,AddLinkedTask)?"已加入今日待办":"已生成过待办");return;
            }
        }catch(Exception ex){PostFlow(new{type="inboxError",token,message="收件箱未完成操作。"+ex.Message});}
    }
}
