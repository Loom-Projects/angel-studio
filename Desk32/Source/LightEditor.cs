// 29 · 原生布局编辑器只处理受支持的模块/操作 ID。中文名称和位置可更改，不影响旧偏好。
namespace AngelDesk;
sealed class LightEditor:DeskDialog
{
    internal readonly CheckedListBox cards,tools;
    internal readonly ComboBox startup,columns;
    internal readonly NumericUpDown rows;
    readonly Label status;
    readonly Func<LightPlan,bool> save;
    sealed record Choice(string Id,string Name){public override string ToString()=>Name;}
    internal LightEditor(LightPlan plan,Func<LightPlan,bool> commit):base(638,516){
        save=commit;Text="彼岸工作站  ·  自定义轻量工作台";
        Caption("自定义轻量工作台",24,15,330,36,21,true);
        Caption("勾选要显示的项目，选中后可调整顺序。模块从左到右排列。",24,56,586,25);
        CheckedListBox List(int x,string title){
            Caption(title,x,93,265,26,15,true);
            var box=At(new CheckedListBox{CheckOnClick=true,IntegralHeight=false,BorderStyle=BorderStyle.FixedSingle,
                Font=Face(15)},x,125,282,145);
            Btn("上移",x,280,84,31,()=>MoveOne(box,-1));
            Btn("下移",x+92,280,84,31,()=>MoveOne(box,1));
            return box;
        }
        cards=List(24,"内容模块");tools=List(332,"常用操作   /   最多 6 项");
        Caption("布局",24,328,54,30);
        columns=At(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},78,329,95,31);
        columns.Items.AddRange(["单列","双列"]);
        Caption("每栏行数",187,328,76,30);
        rows=At(new NumericUpDown{Minimum=2,Maximum=8},264,329,62,31);
        Caption("默认启动",350,328,84,30);
        startup=At(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},436,329,178,31);
        startup.Items.AddRange(["完整工作站","轻量工作台","静止小窗","仅托盘"]);
        Caption("资源按默认方式打开。按住 Shift 点击可查看详情。恢复现场时可逐项选择。",24,367,596,28);
        status=Caption("仅托盘启动时，单击托盘图标打开完整工作站。",24,396,590,28);
        Btn("恢复默认",24,451,110,39,()=>Read(new()));
        CancelButton=Btn("取消",394,451,95,39,Close);
        Btn("保存布局",500,451,114,39,Commit,true);
        Read(plan);
    }
    void Read(LightPlan plan){
        void Fill(CheckedListBox box,Dictionary<string,string> choices,string[] selected){
            box.Items.Clear();
            foreach(string key in selected.Concat(choices.Keys.Except(selected)))
                box.Items.Add(new Choice(key,choices[key]),selected.Contains(key));
        }
        Fill(cards,LightPlan.Cards,plan.Modules);Fill(tools,LightPlan.Tools,plan.Actions);
        startup.SelectedIndex=plan.Startup;columns.SelectedIndex=plan.Columns-1;rows.Value=plan.Rows;
    }
    internal static void MoveOne(CheckedListBox box,int d){
        int i=box.SelectedIndex,j=i+d;
        if(i<0||j<0||j>=box.Items.Count)return;
        object item=box.Items[i];
        bool enabled=box.GetItemChecked(i);
        box.Items.RemoveAt(i);box.Items.Insert(j,item);box.SetItemChecked(j,enabled);box.SelectedIndex=j;box.Focus();
    }
    internal void Commit(){
        string[] Ids(CheckedListBox list)=>list.CheckedItems.Cast<Choice>().Select(v=>v.Id).ToArray();
        var next=new LightPlan{Modules=Ids(cards),Actions=Ids(tools),Columns=columns.SelectedIndex+1,
            Rows=(int)rows.Value,Startup=startup.SelectedIndex};
        status.ForeColor=Red;
        if(next.Modules.Length==0){status.Text="请至少选择一个内容模块。";return;}
        if(next.Actions.Length>6){status.Text="常用操作最多六项，请取消部分勾选。";return;}
        if(!save(next)){status.Text="布局未保存。请检查本机记录目录是否可写。";return;}
        DialogResult=DialogResult.OK;Close();
    }
}
