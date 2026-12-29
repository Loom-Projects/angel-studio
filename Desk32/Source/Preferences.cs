// 系统托盘和工作站共用此原生面板。打开设置不会为了渲染表单而启动网页进程。
namespace AngelDesk;

abstract class DeskDialog:Form
{
    protected static readonly Color Red=Color.FromArgb(177,27,55), Ink=Color.FromArgb(33,32,36),
        Gray=Color.FromArgb(106,105,111),Rule=Color.FromArgb(224,223,226);
    protected readonly float scale;
    protected int Px(int units)=>(int)Math.Round(units*scale);
    readonly List<Font> fonts=[];
    protected Font Face(int size,bool heading=false){
        var f=new Font(heading?"STZhongsong":"Microsoft YaHei UI",Px(size),FontStyle.Regular,GraphicsUnit.Pixel);
        fonts.Add(f);return f;
    }
    protected DeskDialog(int width,int height)
    {
        var screen=Screen.FromPoint(Cursor.Position).WorkingArea;
        scale=Math.Min(DeviceDpi/96f,Math.Min((screen.Width-32f)/width,(screen.Height-66f)/height));
        AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.Manual;
        FormBorderStyle=FormBorderStyle.FixedSingle;MinimizeBox=MaximizeBox=false;
        BackColor=Color.White;ForeColor=Ink;Font=Face(14);
        ClientSize=new Size(Px(width),Px(height));
        Location=new Point(screen.Left+(screen.Width-Width)/2,screen.Top+(screen.Height-Height)/2);
    }
    protected T At<T>(T c,int x,int y,int w,int h) where T:Control
    {
        c.SetBounds(Px(x),Px(y),Px(w),Px(h));Controls.Add(c);return c;
    }
    protected Label Caption(string text,int x,int y,int w,int h,int size=13,bool head=false)
        =>At(new Label{Text=text,TextAlign=ContentAlignment.MiddleLeft,Font=Face(size,head),
            ForeColor=head?Ink:Gray,UseMnemonic=false,AutoEllipsis=true},x,y,w,h);
    protected Button Btn(string text,int x,int y,int w,int h,Action act,bool primary=false)
    {
        var b=At(new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=primary?Red:Color.White,
            ForeColor=primary?Color.White:Ink,UseMnemonic=false,Cursor=Cursors.Hand},x,y,w,h);
        b.FlatAppearance.BorderColor=primary?Red:Rule;
        b.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(152,16,41):Color.WhiteSmoke;
        b.Click+=(_,_)=>act();return b;
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if(disposing){foreach(var f in fonts)f.Dispose();fonts.Clear();}
    }
}

sealed class Preferences:DeskDialog
{
    readonly Button capture,inboxCapture;
    readonly CheckBox enabled,inboxEnabled,auto,background,restore;
    readonly ComboBox wake,mode;
    readonly CheckedListBox apps;
    readonly TextBox name;
    readonly Label note;
    readonly Func<DesktopOptions,string> commit;
    Keys chord,inboxChord;
    string aliases;
    Button? recording;
    public Preferences(DesktopOptions p,string actual,Func<DesktopOptions,string> apply,string? inboxActual=null):base(540,688)
    {
        Text="彼岸工作站  ·  快捷键与创作性能";commit=apply;chord=p.Chord;
        inboxChord=p.InboxChord;aliases=p.Aliases;
        CheckBox Flag(string title,bool value,int x,int y,int w)
            =>At(new CheckBox{Text=title,Checked=value},x,y,w,29);
        ComboBox Choice(string[] items,int n,int x,int y,int w){
            var c=At(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,IntegralHeight=true},x,y,w,32);
            c.Items.AddRange(items);c.SelectedIndex=n;return c;
        }
        Caption("全局快捷键",24,14,218,36,21,true);
        Btn("指令别名",406,14,110,32,EditAliases);
        enabled=Flag("全局唤醒",p.Hotkey,24,59,110);
        capture=Btn(DesktopOptions.Display(chord),138,55,196,35,()=>Record(false));
        wake=Choice(["打开指令面板","展开工作站","打开静止小窗","轻量工作台"],p.Wake,348,59,168);
        inboxEnabled=Flag("记录灵感",p.InboxHotkey,24,105,110);
        inboxCapture=Btn(DesktopOptions.Display(inboxChord),138,101,196,35,()=>Record(true));
        Caption("快速记录到收件箱",350,104,166,30);
        Caption("点击组合键再按新键。两个快捷键可分别启用，保存后立即生效。",24,146,490,29);
        At(new Panel{BackColor=Rule},24,188,492,1);
        Caption("创作性能模式",24,209,176,34,21,true);
        auto=Flag("自动切换",p.Automatic,394,211,121);
        Caption("勾选软件运行时",24,257,136,28);
        mode=Choice(["收至托盘","切换到静止小窗"],p.UseMini?1:0,169,257,347);
        background=Flag("包含无主窗口的后台进程",p.Background,24,294,224);
        restore=Flag("全部退出后恢复自动收起的工作站",p.Restore,253,294,273);
        Caption("触发软件",24,335,126,30,16,true);
        Caption("按程序文件名匹配，取消勾选可暂停单项",165,335,350,30);
        apps=At(new CheckedListBox{CheckOnClick=true,IntegralHeight=false,BorderStyle=BorderStyle.FixedSingle,
            Font=Face(15),HorizontalScrollbar=true},24,372,492,131);
        foreach(string app in p.Programs)apps.Items.Add(app,!p.Disabled.Contains(app,StringComparer.OrdinalIgnoreCase));
        name=At(new TextBox{PlaceholderText="如 Blender.exe",AutoSize=false},24,516,203,31);
        Btn("添加",234,515,73,32,()=>Add(name.Text));
        Btn("选择 .exe",315,515,104,32,Browse);
        Btn("移除",427,515,89,32,()=>{
            if(apps.SelectedIndex>=0)apps.Items.RemoveAt(apps.SelectedIndex);
        });
        Caption("每约 4.5 秒检测一次。操作工作站时保持静止，切回创作软件后自动收起。",24,552,492,31,12);
        string conflict=actual=="快捷键冲突"?"全局唤醒":inboxActual=="快捷键冲突"?"记录灵感":"";
        note=Caption(conflict!=""?conflict+"的快捷键已被占用，请更改组合键。":"",24,586,492,37);
        note.ForeColor=Red;
        Btn("恢复默认键",24,631,123,36,()=>{chord=Keys.Control|Keys.Alt|Keys.K;inboxChord=Keys.Control|Keys.Alt|Keys.I;EndRecord();});
        CancelButton=Btn("取消",312,631,90,36,Close);
        Btn("保存",412,631,104,36,SaveOptions,true);
        name.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Add(name.Text);}};
        enabled.CheckedChanged+=(_,_)=>{EndRecord();UpdateFlags();};
        auto.CheckedChanged+=(_,_)=>UpdateFlags();
        inboxEnabled.CheckedChanged+=(_,_)=>{EndRecord();UpdateFlags();};
        capture.LostFocus+=(_,_)=>{if(recording==capture)EndRecord();};
        inboxCapture.LostFocus+=(_,_)=>{if(recording==inboxCapture)EndRecord();};
        UpdateFlags();
    }
    void UpdateFlags(){
        capture.Enabled=wake.Enabled=enabled.Checked;
        inboxCapture.Enabled=inboxEnabled.Checked;
        mode.Enabled=background.Enabled=restore.Enabled=auto.Checked;
    }
    void EditAliases(){
        using var editor=new CommandAliases(aliases){Icon=Icon};
        if(editor.ShowDialog(this)==DialogResult.OK)aliases=editor.Value;
    }
    void Record(bool inbox)
    {
        var button=inbox?inboxCapture:capture;
        if(recording==button){EndRecord();return;}
        recording=button;button.Text="按下新组合键…";button.ForeColor=Red;
        note.Text="Ctrl、Alt、Shift 搭配字母、数字、功能键或空格。Esc 取消。";
    }
    void EndRecord(){
        recording=null;capture.Text=DesktopOptions.Display(chord);inboxCapture.Text=DesktopOptions.Display(inboxChord);
        capture.ForeColor=inboxCapture.ForeColor=Ink;note.Text="";
    }
    // 已注册的热键由 Windows 通过 WM_HOTKEY 交付，互换按键时也须能作为录入值。
    public void RegisteredChord(Keys data){
        if(recording==null){Activate();return;}
        if(recording==inboxCapture)inboxChord=data;else chord=data;
        EndRecord();
    }
    // 仅截获本面板已聚焦的录入按钮。未保存的按键不会提交给系统。
    protected override bool ProcessCmdKey(ref Message msg,Keys data)
    {
        if(recording==null)return base.ProcessCmdKey(ref msg,data);
        var key=data&Keys.KeyCode;
        if(key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu)return true;
        if(key==Keys.Escape){EndRecord();return true;}
        if(!DesktopOptions.Valid(data)){note.Text="请加 Ctrl、Alt 或 Shift，并选择一个支持的按键。";return true;}
        RegisteredChord(data);return true;
    }
    void Browse(){
        using var file=new OpenFileDialog{Filter="应用程序 (*.exe)|*.exe",Multiselect=true,Title="选择创作软件的主程序"};
        if(file.ShowDialog(this)==DialogResult.OK)foreach(string path in file.FileNames)Add(path);
    }
    void Add(string input)
    {
        string file=Path.GetFileName(input.Trim().Trim('"'));
        if(file.Length==0||file.IndexOfAny(Path.GetInvalidFileNameChars())>=0||file.Length>251||file==".exe"){
            note.Text="请填写有效的程序文件名。";return;
        }
        if(!file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))file+=".exe";
        if(string.Equals(file,Path.GetFileName(Application.ExecutablePath),StringComparison.OrdinalIgnoreCase)){
            note.Text="不能将工作站自己设为触发软件。";return;
        }
        int n=apps.Items.Cast<string>().ToList().FindIndex(x=>string.Equals(x,file,StringComparison.OrdinalIgnoreCase));
        if(n<0)n=apps.Items.Add(file,true);
        else apps.SetItemChecked(n,true);
        apps.SelectedIndex=n;name.Clear();note.Text="";
    }
    void SaveOptions()
    {
        if(name.Text.Trim().Length>0){Add(name.Text);if(name.Text.Trim().Length>0)return;}
        var programs=apps.Items.Cast<string>().ToArray();
        var disabled=programs.Where((_,i)=>!apps.GetItemChecked(i)).ToArray();
        if(auto.Checked&&programs.Length==disabled.Length){note.Text="请至少勾选一款软件，或关闭自动切换。";return;}
        var next=new DesktopOptions{Hotkey=enabled.Checked,Chord=chord,Wake=wake.SelectedIndex,
            InboxHotkey=inboxEnabled.Checked,InboxChord=inboxChord,Aliases=aliases,
            Automatic=auto.Checked,UseMini=mode.SelectedIndex==1,Restore=restore.Checked,
            Background=background.Checked,Programs=programs,Disabled=disabled};
        note.Text=commit(next);
        if(note.Text==""){DialogResult=DialogResult.OK;Close();}
    }
}
