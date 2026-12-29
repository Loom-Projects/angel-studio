// 31 · 所有修改先写入当前对话框草稿，允许连续编辑、互换键位或取消全部更改。
// 原生选择器接收完整路径，列表用稳定编号保存选择，文字仅用于搜索和显示。
namespace AngelDesk;

sealed class DirectEditor:DeskDialog
{
    readonly Func<DirectConfig,string> apply;
    readonly Dictionary<string,DirectRule> rows=new();
    readonly HashSet<Keys> registered;
    readonly Label heading,note,tip;
    readonly TextBox search,path,program;
    readonly ListBox list;
    readonly ComboBox actions;
    readonly Button capture,clear,pick,reset;
    readonly CheckBox configured;
    string id="";
    bool loading,recording;
    DirectRule Current=>rows[id];
    static readonly (string Key,string Name)[] modes=[
        ("inherit","跟随全局设置"),("auto","常规 · 阅读文件或打开工程目录"),
        ("open","直接打开 · RPP 需在书房内继续"),
        ("locate","定位目录"),("copy","复制路径"),("details","查看详情"),
        ("choose","每次选择软件"),("editor","使用指定软件")];
    static bool IsConfigured(DirectRule r)=>r.Standalone||r.Chord!=Keys.None||r.Action!="inherit";
    public DirectEditor(DirectConfig config,IEnumerable<DirectRule> all,DirectRule? target,HashSet<Keys> live,Func<DirectConfig,string> save)
        :base(848,558){
        apply=save;registered=live;Text="彼岸工作站  ·  直达快捷键与打开方式";
        SuspendLayout();
        rows.Add("",config.Global);
        foreach(var row in config.Rules)rows.Add(row.Id,row);
        foreach(var row in all.Prepend(target).OfType<DirectRule>()){
            if(rows.TryGetValue(row.Id,out var old)){
                // 当前资源的路径、名称可能已更新，保留用户专属动作和键位。
                if(row.Kind==old.Kind)rows[row.Id]=row with{Chord=old.Chord,Action=old.Action,Editor=old.Editor};
            }else rows.Add(row.Id,row);
        }
        Caption("直达快捷键与打开方式",22,13,356,36,21,true);
        Caption("每个入口可单独设置，保存后立即生效。",390,16,436,30);
        search=At(new TextBox{PlaceholderText="搜索名称、路径或快捷键",AutoSize=false},22,65,224,32);
        configured=At(new CheckBox{Text="已配置"},256,65,95,32);
        list=At(new ListBox{IntegralHeight=false,HorizontalScrollbar=true,BorderStyle=BorderStyle.FixedSingle,
            ItemHeight=Px(27),DrawMode=DrawMode.OwnerDrawFixed},22,106,319,334);
        list.DrawItem+=PaintRow;
        Btn("＋ 文件",22,451,101,34,()=>AddLocal("file"));
        Btn("＋ 文件夹",130,451,101,34,()=>AddLocal("folder"));
        Btn("＋ 软件",238,451,103,34,()=>AddLocal("app"));
        At(new Panel{BackColor=Rule},361,65,1,420);
        heading=Caption("",385,59,441,36,18,true);
        path=At(new TextBox{ReadOnly=true,BorderStyle=BorderStyle.None,Multiline=true,ScrollBars=ScrollBars.Vertical,
            BackColor=Color.White,ForeColor=Gray,TabStop=false},386,102,440,59);
        Caption("全局快捷键",385,170,100,32);
        capture=Btn("",491,168,241,35,()=>{recording=!recording;UpdateKey();});
        clear=Btn("清除",742,168,84,35,()=>{recording=false;Change(Current with{Chord=Keys.None});UpdateKey();});
        Caption("默认方式",385,222,100,32);
        actions=At(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},491,224,335,34);
        program=At(new TextBox{ReadOnly=true,AutoSize=false},385,268,330,32);
        pick=Btn("选择软件",723,267,103,34,()=>AddLocal("editor"));
        tip=Caption("",385,309,441,82,13);
        reset=Btn("",385,397,152,36,ResetRule);
        Caption("索引工程也可在详情里直接配置。",547,399,280,32);
        note=Caption("",22,495,550,48);note.ForeColor=Red;
        CancelButton=Btn("取消",602,501,98,37,Close);
        Btn("保存全部",710,501,116,37,Save,true);
        list.SelectedIndexChanged+=(_,_)=>{if(!loading&&list.SelectedItem is string key)SelectRule(key);};
        search.TextChanged+=(_,_)=>Filter(id);
        configured.CheckedChanged+=(_,_)=>Filter(id);
        actions.SelectedIndexChanged+=(_,_)=>{
            if(loading||actions.SelectedItem is not string choice||Current.BrowseOnly)return;
            string mode=modes.Single(a=>a.Name==choice).Key;
            Change(Current with{Action=mode});Explain();
        };
        Filter(target?.Id??"");ResumeLayout(false);
    }
    void Filter(string focus){
        loading=true;list.BeginUpdate();list.Items.Clear();
        string query=search.Text.Trim();
        foreach(var r in rows.Values){
            if(r.Id!=""&&(configured.Checked&&!IsConfigured(r)||query!=""&&
               !(r+" "+r.Path+" "+r.Id).Contains(query,StringComparison.OrdinalIgnoreCase)))continue;
            list.Items.Add(r.Id);
        }
        list.SelectedIndex=Math.Max(0,list.Items.IndexOf(focus));
        list.EndUpdate();loading=false;SelectRule((string)list.SelectedItem!);
    }
    void PaintRow(object? sender,DrawItemEventArgs e){
        if(e.Index<0||e.Index>=list.Items.Count||!rows.TryGetValue((string)list.Items[e.Index],out var r))return;
        bool active=e.State.HasFlag(DrawItemState.Selected);
        using var brush=new SolidBrush(active?Color.FromArgb(249,237,239):Color.White);
        e.Graphics.FillRectangle(brush,e.Bounds);
        var rect=e.Bounds;rect.X+=Px(7);rect.Width-=Px(12);
        const TextFormatFlags style=TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
        if(r.Chord!=Keys.None){
            var right=rect;right.Width=Px(176);right.X=rect.Right-right.Width;rect.Width-=right.Width;
            TextRenderer.DrawText(e.Graphics,DesktopOptions.Display(r.Chord).Replace(" ",""),Font,right,Red,style|TextFormatFlags.Right);
        }
        TextRenderer.DrawText(e.Graphics,r.Label,Font,rect,active?Red:Ink,style);
    }
    void SelectRule(string key){
        recording=false;loading=true;id=key;
        var r=Current;
        heading.Text=r.Label;
        path.Text=key==""?"应用于指令面板、轻量工作台和详情中的默认打开操作。独立添加的本地路径和软件仅供快捷键使用。":
            r.Path==""?"目标编号　"+key:r.Path+(r.Standalone?"":"\r\n入口　"+key);
        reset.Text=r.Standalone?"移除直达入口":"恢复默认设置";
        capture.Enabled=clear.Enabled=key!="";
        actions.Items.Clear();actions.Enabled=!r.BrowseOnly;
        foreach(var m in modes){
            if(m.Key=="inherit"&&(r.Standalone||key=="")||m.Key=="details"&&r.Standalone||
                (m.Key=="choose"||m.Key=="editor")&&r.Kind is "folder" or "app")continue;
            actions.Items.Add(m.Name);
        }
        if(r.BrowseOnly){actions.Items.Clear();actions.Items.Add("进入工作站功能");actions.SelectedIndex=0;}
        else actions.SelectedItem=modes.Single(a=>a.Key==r.Action).Name;
        program.Text=r.Editor;
        UpdateKey();Explain();loading=false;
    }
    void Explain(){
        var r=Current;
        pick.Enabled=program.Enabled=r.Action=="editor";
        tip.Text=r.BrowseOnly?"工作流和创作现场会先进入选择预览。按下快捷键后仍可决定恢复哪些项目。":
            r.Kind=="app"?"仅启动你明确选择的本地软件，不附加命令行参数。":
            r.Kind=="folder"?"定位和打开均进入该文件夹。全局的指定软件仅应用于文件。":
            r.Action is "choose" or "editor"?"请选择可信软件。此方式直接把支持的文件传给它，包括 RPP。如需书房联动，请改选「直接打开」。":
            "常规方式只打开可阅读文件或所在目录。直接打开会启动对应软件。指令面板中 Ctrl + Enter 定位，Alt + Enter 临时选择软件。";
    }
    void UpdateKey(){
        var key=Current.Chord;
        capture.Text=recording?"按下新组合键…":key==Keys.None?capture.Enabled?"点击录入组合键":"不适用":DesktopOptions.Display(key);
        capture.ForeColor=recording?Red:Ink;
        note.Text=recording?"Ctrl、Alt 或 Shift 搭配字母、数字、功能键或空格。Esc 取消。":
            key!=Keys.None&&!registered.Contains(key)?"此组合当前未注册，保存时将尝试注册。":"";
    }
    void Change(DirectRule r){rows[id]=r;list.Invalidate();}
    public void RegisteredChord(Keys key){
        if(!recording){Activate();return;}
        recording=false;Change(Current with{Chord=key});UpdateKey();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(!recording)return base.ProcessCmdKey(ref msg,key);
        if((key&Keys.KeyCode) is Keys.ControlKey or Keys.ShiftKey or Keys.Menu)return true;
        if(key==Keys.Escape){recording=false;UpdateKey();return true;}
        if(DesktopOptions.Valid(key))RegisteredChord(key);
        else note.Text="请加修饰键，并选择支持的按键。";
        return true;
    }
    void AddLocal(string kind){
        recording=false;UpdateKey();
        string f;
        if(kind=="folder"){
            using var folder=new FolderBrowserDialog{ShowNewFolderButton=false};
            if(folder.ShowDialog(this)!=DialogResult.OK)return;
            f=folder.SelectedPath;
        }else{
            using var file=new OpenFileDialog{CheckFileExists=true,Filter=kind=="file"?"文件 (*.*)|*.*":"应用程序 (*.exe)|*.exe"};
            if(file.ShowDialog(this)!=DialogResult.OK)return;
            f=file.FileName;
        }
        if((kind is "editor" or "app")&&!Desk.DirectSoftware(f)){note.Text="请选择可信的本地软件主程序。";return;}
        if(kind=="editor"){Change(Current with{Editor=f});program.Text=f;return;}
        string key="@local/"+Guid.NewGuid().ToString("N");
        string label=Path.GetFileName(f);if(label=="")label=f;
        rows.Add(key,new(key,label,f,kind,Action:kind=="file"?"auto":"open"));
        search.Clear();configured.Checked=false;Filter(key);
    }
    void ResetRule(){
        if(id=="")rows[id]=DirectRule.Default;
        else if(Current.Standalone)rows.Remove(id);
        else Change(Current with{Action="inherit",Editor="",Chord=Keys.None});
        Filter(id);
    }
    void Save(){
        recording=false;UpdateKey();
        foreach(var r in rows.Values){
            if(r.Standalone&&r.Chord==Keys.None){note.Text=r.Label+" · 请录入快捷键或移除。";return;}
            if(r.Action=="editor"&&!Desk.DirectSoftware(r.Editor)){note.Text=r.Label+" · 请先选择软件。";return;}
        }
        DirectRule Clean(DirectRule d)=>d.Action=="editor"?d:d with{Editor=""};
        var rules=rows.Values.Where(r=>r.Id!=""&&IsConfigured(r)).Select(Clean).ToArray();
        note.Text=apply(new(Clean(rows[""]),rules));
        if(note.Text==""){DialogResult=DialogResult.OK;Close();}
    }
}
