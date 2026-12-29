// 原生小窗仅在输入、任务变更、窗口重绘时工作，不创建网页、动效循环或后台时钟。
using System.Text.Json.Nodes;

namespace AngelDesk;
sealed partial class Desk
{
    void MakePocket(bool passive=false)
    {
        mini=new Pocket(state,labels,Store,GoQuick,()=>Switch(Mode.Desk),
            ()=>Switch(Mode.Tray),()=>Switch(Mode.Desk,"tasks/today"));
        Wire(mini);
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        mini.Passive=automaticHold||passive;mini.TopMost=pinned;mini.InputText=pocketDraft;
        mini.Location=miniLocation is Point old&&Screen.AllScreens.Any(s=>s.WorkingArea.Contains(old))
            ?old:new Point(area.Right-mini.Width-24,area.Bottom-mini.Height-24);
        if(check){mini.Location=new Point(-8000,-8000);mini.ShowInTaskbar=false;}
        mini.Show();
    }
}

sealed class Pocket:Form
{
    // 自动切小窗时让编曲宿主继续接收键盘输入。
    internal bool Passive;
    protected override bool ShowWithoutActivation=>Passive;
    readonly JsonArray tasks;
    readonly string focus;
    readonly HashSet<string> inScope;
    readonly Action commit;
    readonly TextBox input=new();
    readonly Label counter=new();
    readonly Color red,ink,muted,line,paper;
    readonly Button[] rows=new Button[4];
    readonly Font regular=new("Microsoft YaHei UI",9.5f),small=new("Microsoft YaHei UI",8.5f),
        headline=new("STZhongsong",14),strike=new("Microsoft YaHei UI",9.5f,FontStyle.Strikeout);
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal string InputText {get=>input.Text;set=>input.Text=value;}

    public Pocket(JsonObject state,string[] labels,Action save,Action<int> quick,Action open,Action hide,Action list)
    {
        tasks=state["tasks"]!.AsArray();commit=save;
        // 小窗沿用收起时已计算好的编号。无需为显示四条任务打开目录索引或启动浏览器。
        focus=state["projectFocus"]?.ToString()??"";
        inScope=state["pocketFocus"]?["ids"]?.AsArray().Select(t=>t!.ToString()).ToHashSet()??[];
        bool dark=state["dark"]?.GetValue<bool>()??false;
        Color C(string light,string night)=>ColorTranslator.FromHtml(dark?night:light);
        paper=C("#ffffff","#19191c");ink=C("#202023","#f4f4f4");
        muted=C("#68686c","#b0b0b7");line=C("#e1e0e2","#39393e");red=C("#b6203a","#ff8395");
        Text="彼岸工作站  ·  小窗";BackColor=paper;ForeColor=ink;
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        StartPosition=FormStartPosition.Manual;
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        SuspendLayout();
        ClientSize=new Size(360,400);
        LabelAt(focus==""?"彼岸工作站":state["pocketFocus"]?["name"]?.ToString()??"聚焦企划",18,12,154,33,headline,ink);
        var pin=MakeButton("置顶",173,13,54,31,()=>TopMost=!TopMost);
        void UpdatePin(){pin.Text=TopMost?"已置顶":"置顶";pin.ForeColor=TopMost?red:muted;}
        pin.Click+=(_,_)=>UpdatePin();Shown+=(_,_)=>UpdatePin();
        MakeButton("展开",230,13,54,31,open);
        MakeButton("托盘",287,13,54,31,hide);
        for(int n=0;n<4;n++){
            int id=n;
            var b=MakeButton(labels[n],18+n%2*166,58+n/2*44,158,37,()=>quick(id));
            b.FlatAppearance.BorderSize=1;b.AutoEllipsis=true;
            b.Font=regular;b.AccessibleName="打开"+labels[n];
        }
        LabelAt("今日待办",18,154,94,31,regular,ink);
        counter.SetBounds(112,154,120,31);
        counter.Font=small;counter.ForeColor=muted;counter.TextAlign=ContentAlignment.MiddleLeft;
        Controls.Add(counter);
        MakeButton("全部  →",266,154,76,31,list).ForeColor=red;
        for(int i=0;i<4;i++){
            int n=i;
            rows[n]=MakeButton("",18,189+36*n,324,35,()=>Toggle(n));
            rows[n].TextAlign=ContentAlignment.MiddleLeft;rows[n].AutoEllipsis=true;
        }
        // 原生文本框保留中文输入法的组词过程，以回车或明确点击提交。
        var frame=new Panel{Left=18,Top=346,Width=254,Height=36,BackColor=line};
        var inner=new Panel{Left=1,Top=1,Width=252,Height=34,BackColor=paper};
        input.BorderStyle=BorderStyle.None;input.Font=regular;input.MaxLength=100;
        input.BackColor=paper;input.ForeColor=ink;input.PlaceholderText="记一条今天的待办";
        input.SetBounds(9,7,233,24);
        inner.Controls.Add(input);frame.Controls.Add(inner);Controls.Add(frame);
        var add=MakeButton("添加",279,346,63,36,Add);
        add.BackColor=Color.FromArgb(182,32,58);add.ForeColor=Color.White;
        add.FlatAppearance.MouseOverBackColor=Color.FromArgb(149,21,45);
        AcceptButton=add;
        Activated+=(_,_)=>RefreshRows();
        RefreshRows();ResumeLayout(true);
    }
    void LabelAt(string text,int x,int y,int w,int h,Font font,Color color)
    {
        Controls.Add(new Label{Text=text,Left=x,Top=y,Width=w,Height=h,Font=font,
            ForeColor=color,TextAlign=ContentAlignment.MiddleLeft});
    }
    Button MakeButton(string title,int x,int y,int w,int h,Action act)
    {
        var b=new Button{Text=title,Left=x,Top=y,Width=w,Height=h,Font=small,UseMnemonic=false,
            ForeColor=ink,BackColor=paper,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0;b.FlatAppearance.BorderColor=line;
        b.FlatAppearance.MouseOverBackColor=line;
        b.Click+=(_,_)=>act();Controls.Add(b);return b;
    }

    // 与网页版相同：带入未完成的过期任务，隐藏昨日完成项。按钮绑定对象，重排后不会错勾。
    internal void RefreshRows()
    {
        string date=DateTime.Today.ToString("yyyy-MM-dd");
        var today=tasks.OfType<JsonObject>().Where(t=>{
            if(focus!=""&&t["link"]?.ToString()!="@"+focus&&!inScope.Contains(t["id"]!.ToString()))return false;
            var due=t["due"]?.ToString();
            return due==date||(!string.IsNullOrEmpty(due)&&string.CompareOrdinal(due,date)<0&&!Done(t));
        }).OrderBy(Done).ToList();
        counter.Text=today.Count==0?"暂时没有待办":$"{today.Count(t=>!Done(t))} 项未完成";
        for(int n=0;n<4;n++){
            var t=today.ElementAtOrDefault(n);
            Button b=rows[n];b.Visible=t!=null;b.Tag=t;
            if(t==null)continue;
            b.Text=(Done(t)?"●   ":"○   ")+t["title"];
            b.Font=Done(t)?strike:regular;b.ForeColor=Done(t)?muted:ink;
        }
    }
    static bool Done(JsonObject t)=>t["done"]?.GetValue<bool>()==true;
    internal void Toggle(int n)
    {
        if(rows[n].Tag is JsonObject t){t["done"]=!Done(t);commit();RefreshRows();}
    }
    internal void Add()
    {
        string title=input.Text.Trim();if(title.Length==0)return;
        tasks.Insert(0,new JsonObject{["id"]="n"+Guid.NewGuid().ToString("N"),["title"]=title,
            ["due"]=DateTime.Today.ToString("yyyy-MM-dd"),["link"]=focus==""?"":"@"+focus,["done"]=false});
        input.Clear();commit();RefreshRows();input.Focus();
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if(disposing){regular.Dispose();small.Dispose();headline.Dispose();strike.Dispose();}
    }
}
