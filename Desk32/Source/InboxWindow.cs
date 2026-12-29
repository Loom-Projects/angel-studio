// 速记窗为一次性 WinForms 实例，使用与全局面板相同的缩放、字体与配色。
// 手工选定或清除关联后，之前发出的异步识别结果不得覆盖用户选择。
namespace AngelDesk;
sealed partial class Desk
{
    sealed class InboxWindow : DeskDialog
    {
        internal readonly TextBox body,reference;
        internal readonly ComboBox project;
        readonly Label evidence,feedback;
        readonly Button[] kinds=new Button[InboxKinds.Length];
        readonly Func<string,CreativeLink> selectPath;
        readonly Action<InboxEntry> save;
        readonly InboxEntry original;
        readonly string[] projectIds;
        readonly TextBox source;
        readonly ToolTip fullPath=new();
        CreativeLink link;
        string kind;
        bool setting,manual,pending,saveRequested;
        public bool Saved {get;private set;}
        public bool Waiting=>pending;
        public InboxWindow(InboxEntry item,bool editing,IReadOnlyDictionary<string,string> titles,
            Func<string,CreativeLink> selectPath,Action<InboxEntry> save) : base(584,447)
        {
            original=item;link=item.Link;kind=item.Kind;this.selectPath=selectPath;this.save=save;
            Text=editing?"彼岸工作站  ·  编辑记录":"彼岸工作站  ·  记录灵感";
            ShowInTaskbar=false;TopMost=true;KeyPreview=true;
            Caption(editing?"编辑记录":"随手记",22,12,150,38,23,true);
            Caption("创作收件箱    /    INBOX",390,14,175,30,12);
            for(int i=0;i<kinds.Length;i++){
                var tag=InboxKinds[i];
                kinds[i]=Btn(tag,24+136*i,59,127,31,()=>{SelectKind(tag);FocusInput();});
            }
            body=At(new TextBox{Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.Vertical,Font=Face(16),
                MaxLength=8000,PlaceholderText="记下此刻的想法…",BorderStyle=BorderStyle.FixedSingle,Text=item.Text},
                24,102,536,102);
            // 输入法选词时 Windows 自行消费按键。正文允许 Shift+Enter 换行，普通回车保存。
            body.KeyDown+=(_,e)=>{
                if(e.KeyCode==Keys.Enter&&!e.Shift&&!e.Alt){e.SuppressKeyPress=true;Commit();}
            };
            Caption("关联工程",24,215,72,31);
            source=At(new TextBox{ReadOnly=true,BorderStyle=BorderStyle.FixedSingle,BackColor=Color.White,
                AutoSize=false,PlaceholderText="未关联工程"},101,215,305,31);
            Btn("更改",415,214,67,32,()=>Pick(true));
            Btn("清除",490,214,70,32,ClearLink);
            Caption("所属企划",24,258,72,31);
            project=At(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},101,258,208,32);
            projectIds=["",..titles.Keys];
            project.Items.Add("暂不归类");
            foreach(var pair in titles)project.Items.Add(pair.Key is "zero" or "scores" or "artwork" or "gallery"
                ?"创作合集 / "+pair.Value:pair.Value);
            evidence=Caption("",319,255,241,34,12);
            project.SelectedIndexChanged+=(_,_)=>{
                if(setting||project.SelectedIndex<0)return;
                MarkManual();
                ShowLink(link with{Project=projectIds[project.SelectedIndex],Evidence="手动指定企划"});
            };
            Caption("参考资料",24,300,72,31);
            reference=At(new TextBox{Text=item.Reference,MaxLength=4000,BorderStyle=BorderStyle.FixedSingle,AutoSize=false,
                PlaceholderText="粘贴链接或文件路径，仅保存引用"},101,300,381,31);
            Btn("选文件",490,299,70,32,()=>Pick(false));
            feedback=Caption("",24,335,536,29,12);
            At(new Panel{BackColor=Rule},24,370,536,1);
            Caption("Enter 保存    ·    Shift + Enter 换行",24,383,272,38,12);
            Btn(editing?"取消":"放弃",343,383,91,38,()=>{Saved=true;Close();});
            Btn("保存",444,383,116,38,Commit,true);
            SelectKind(kind);ShowLink(item.Link);
            Shown+=(_,_)=>FocusInput();
        }
        internal void SelectKind(string selected){
            kind=selected;
            for(int i=0;i<kinds.Length;i++){
                var active=InboxKinds[i]==kind;var b=kinds[i];
                b.ForeColor=active?Red:Gray;b.BackColor=active?Color.FromArgb(249,237,239):Color.White;
                b.FlatAppearance.BorderColor=active?Red:Rule;
            }
            feedback.ForeColor=Gray;
            feedback.Text=original.Converted?"已生成独立待办，编辑本条不会改写原待办。":
                kind=="待办"?"保存时同时加入今日待办。":"先记下来，稍后可在收件箱里统一整理。";
        }
        public void FocusInput(){
            Activate();body.Focus();body.SelectionStart=body.TextLength;body.SelectionLength=0;
        }
        void MarkManual(){manual=true;pending=false;saveRequested=false;}
        internal void SetManual(CreativeLink value){MarkManual();ShowLink(value);}
        internal void ClearLink()=>SetManual(new("","","","已清除关联"));
        void ShowLink(CreativeLink value){
            setting=true;link=value;
            // 速记时优先显示可辨认的文件名。悬停可核对完整路径，实际关联始终保留绝对路径。
            source.Text=Path.GetFileName(value.Path);
            fullPath.SetToolTip(source,value.Path);source.AccessibleDescription=value.Path;
            project.SelectedIndex=Math.Max(0,Array.IndexOf(projectIds,value.Project));
            evidence.Text=string.IsNullOrEmpty(value.Evidence)?"可稍后在收件箱整理":value.Evidence;
            setting=false;
        }
        void Pick(bool projectFile){
            // 文件选择对话框自带消息泵。识别结果可能此时返回，不得在用户选完之前自动提交。
            saveRequested=false;
            using var picker=new OpenFileDialog{Title=projectFile?"选择关联工程":"选择参考文件",CheckFileExists=true,
                Filter="所有文件 (*.*)|*.*",RestoreDirectory=true};
            try{
                if(picker.ShowDialog(this)!=DialogResult.OK)return;
                if(projectFile)SetManual(selectPath(picker.FileName) with{Evidence="手动选择工程"});
                else reference.Text=picker.FileName;
            }catch(Exception ex){Error("选择失败。"+ex.Message);}
        }
        public async void Resolve(Task<CreativeLink> request){
            pending=true;evidence.Text="正在识别当前工程…";
            CreativeLink result;
            try{result=await request;}
            catch{result=new("","","","暂未识别，可手动选择");}
            if(IsDisposed||Disposing||manual)return;
            pending=false;ShowLink(result);
            if(saveRequested)Commit();
        }
        public InboxEntry Snapshot()=>original with{Kind=kind,Text=body.Text,Link=link,Reference=reference.Text};
        void Error(string reason){feedback.ForeColor=Red;feedback.Text=reason;}
        internal void Commit(){
            if(Saved||IsDisposed)return;
            if(string.IsNullOrWhiteSpace(body.Text)){Error("请先输入内容。");body.Focus();return;}
            if(pending){saveRequested=true;feedback.Text="等待识别完成后保存，点清除可取消关联。";return;}
            saveRequested=false;
            try{
                save(Snapshot() with{Text=body.Text.Trim(),Reference=reference.Text.Trim()});
                Saved=true;Close();
            }catch(Exception ex){Error("保存失败，输入仍在。"+ex.Message);}
        }
        protected override void Dispose(bool disposing){
            if(disposing)fullPath.Dispose();
            base.Dispose(disposing);
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key){
            if(key==Keys.Escape){
                if(project.DroppedDown){project.DroppedDown=false;return true;}
                Close();return true;
            }
            return base.ProcessCmdKey(ref msg,key);
        }
    }
}
