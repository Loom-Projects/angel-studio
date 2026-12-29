// 29 · 每个模块只有一个自绘列表和一个原生标题按钮。焦点、鼠标、数据变更时重绘，
// 不解码大图，不启动计时器。键盘可用 Tab 切区、方向键选行、Enter 执行。
using System.Drawing.Drawing2D;
using System.Text.Json.Nodes;
namespace AngelDesk;

sealed partial class Desk
{
    sealed class LightBoard:DeskDialog
    {
        internal bool Passive;
        protected override bool ShowWithoutActivation=>Passive;
        readonly Desk desk;
        readonly LightPlan plan;
        internal readonly TextBox Entry=new(){BorderStyle=BorderStyle.None,MaxLength=100};
        internal readonly Dictionary<string,RowsView> lists=new();
        readonly Label notice;
        string lastDay="";
        internal LightBoard(Desk owner,LightPlan layout):base(820,565){
            desk=owner;plan=layout;
            SuspendLayout();DoubleBuffered=true;
            Text="彼岸工作站  ·  轻量工作台";
            MinimizeBox=true;
            Caption("彼岸工作站",89,11,186,34,23,true);
            Caption("轻量工作台     /     LIGHT",91,42,220,18,11).ForeColor=Red;
            Btn("搜索指令    Ctrl + K",397,18,166,36,desk.ShowSearch,true);
            Btn("自定义",573,18,90,36,desk.EditLight);
            Btn("完整工作站  ↗",673,18,119,36,()=>desk.Switch(Mode.Desk));
            int start=76;
            if(plan.Actions.Length!=0){
                int n=0,step=772/plan.Actions.Length;
                foreach(string key in plan.Actions){
                    var b=Btn(LightPlan.Tools[key],28+step*n++,start,step-8,33,()=>desk.LightAction(key));
                    b.FlatAppearance.BorderSize=0;
                    b.BackColor=Color.FromArgb(249,247,247);
                    b.FlatAppearance.MouseOverBackColor=Color.FromArgb(249,234,236);
                }
                start+=48;
            }
            var files=desk.LightFiles(plan);
            int count=plan.Modules.Length,cols=plan.Columns,h=44+plan.Rows*34;
            bool overflow=((count+cols-1)/cols)*h>492-start;
            int width=(764-(overflow?24:0)-(cols-1)*32)/cols;
            var content=At(new Panel{AutoScroll=true,TabStop=false},28,start,764,492-start);
            var small=Face(12);
            for(int i=0;i<count;i++){
                string key=plan.Modules[i];
                int x=Px(i%cols*(width+32)),y=Px(i/cols*h);
                string route=key switch{"spaces"=>"rooms","today"=>"tasks","flows"=>"flows","quick"=>"jumps",_=>"files"};
                var title=new Button{FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
                    Text=$"{i+1:00}    {LightPlan.Cards[key]}    ↗",TextAlign=ContentAlignment.MiddleLeft,
                    ForeColor=Red,Left=x,Top=y,Width=Px(width),Height=Px(34),Font=Font};
                title.FlatAppearance.BorderSize=0;
                title.FlatAppearance.MouseOverBackColor=Color.FromArgb(255,246,247);
                title.Click+=(_,_)=>desk.LightAction(route);
                content.Controls.Add(title);
                var list=new RowsView(Px(34),small,Color.FromArgb(244,237,238),key=="today"?"今天没有待办":
                    key=="fav"?"在资源库中收藏常用工程":key=="flows"?"尚未保存现场或工作流":"暂无访问记录"){
                    AccessibleName=LightPlan.Cards[key],Font=Font,Left=x,Top=y+Px(34),Width=Px(width),Height=Px(34)*plan.Rows
                };
                lists.Add(key,list);
                content.Controls.Add(list);
                list.SetLines(desk.LightLines(key,files).Take(plan.Rows).ToArray());
            }
            string scope=desk.state["pocketFocus"]?["name"]?.ToString()??"";
            notice=Caption(scope==""?"今日待办":scope,28,506,136,37,14,true);
            notice.ForeColor=Red;
            Entry.PlaceholderText=scope==""?"写一条待办，按回车添加":"添加至「"+scope+"」的今日待办";
            Entry.Text=desk.lightDraft;Entry.Font=Font;
            At(Entry,175,516,497,28);
            Entry.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;AddTask();}};
            Btn("添加待办",693,507,99,36,AddTask,true);
            Activated+=(_,_)=>{if(lastDay!=DateTime.Today.ToString("yyyy-MM-dd"))RefreshToday();};
            lastDay=DateTime.Today.ToString("yyyy-MM-dd");
            ResumeLayout(true);
        }
        internal void AddTask(){
            if(string.IsNullOrWhiteSpace(Entry.Text)){Entry.Focus();return;}
            try{
                // 单项聚焦和小窗一致，不因后台其他软件的窗口标题改变任务归属。
                desk.AddLinkedTask(Entry.Text,new CreativeLink("",desk.state["projectFocus"]?.ToString()??"","",""));
                desk.PublishStatus();
                Entry.Clear();Entry.Focus();
                notice.Text="已添加到今日";
            }catch(IOException ex){desk.Warn(ex.Message);}
        }
        internal void RefreshToday(){
            lastDay=DateTime.Today.ToString("yyyy-MM-dd");
            if(lists.TryGetValue("today",out var list))list.SetLines(desk.LightLines("today",[]).Take(plan.Rows).ToArray());
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key){
            if(key==(Keys.Control|Keys.K)){desk.ShowSearch();return true;}
            if(key==Keys.Escape){desk.Switch(Mode.Tray);return true;}
            return base.ProcessCmdKey(ref msg,key);
        }
        // 安格尔的环、翼和中心星用少量直线与椭圆构成，随 DPI 缩放，不持有位图缓存。
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            var g=e.Graphics;
            g.ScaleTransform(scale,scale);g.SmoothingMode=SmoothingMode.AntiAlias;
            using var line=new Pen(Rule,1);using var accent=new Pen(Red,1);
            g.DrawLine(line,28,495,792,495);g.DrawLine(line,172,541,675,541);
            g.DrawEllipse(accent,40,16,32,32);
            g.DrawLine(accent,56,8,56,62);
            g.DrawLines(accent,[new Point(23,23),new(50,34),new(56,23),new(62,34),new(89,23)]);
            g.DrawLines(accent,[new Point(27,31),new(48,42),new(56,55),new(64,42),new(85,31)]);
            using var brush=new SolidBrush(Red);
            g.FillPolygon(brush,[new Point(56,26),new(61,37),new(56,47),new(51,37)]);
        }
    }

    sealed class RowsView:Control
    {
        readonly Font small;
        readonly Color tint;
        readonly string empty;
        internal LightLine[] Lines=[];
        int hover=-1,current;
        readonly int RowHeight;
        public RowsView(int rowHeight,Font caption,Color shade,string placeholder){
            RowHeight=rowHeight;small=caption;tint=shade;empty=placeholder;
            SetStyle(ControlStyles.Selectable|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
            TabStop=true;
        }
        internal void SetLines(LightLine[] rows){
            Lines=rows;current=0;hover=-1;TabStop=rows.Length>0;Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            using var rule=new Pen(Color.FromArgb(231,228,228));
            using var background=new SolidBrush(tint);
            int step=RowHeight,margin=step/4,tag=step*3;
            const TextFormatFlags align=TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
            var muted=Color.FromArgb(112,105,108);
            if(Lines.Length==0)TextRenderer.DrawText(g,empty,Font,new Rectangle(margin,0,Width-2*margin,step),muted,align);
            for(int i=0;i<Lines.Length;i++){
                int y=step*i;
                var row=Lines[i];
                var bounds=new Rectangle(0,y,Width,step);
                if(!e.ClipRectangle.IntersectsWith(bounds))continue;
                if(i==hover||Focused&&current==i)g.FillRectangle(background,bounds);
                TextRenderer.DrawText(g,row.Name,Font,new Rectangle(margin,y,Width-tag-margin,step),row.Done?muted:ForeColor,align);
                TextRenderer.DrawText(g,row.Hint,small,new Rectangle(Width-tag,y,tag-margin,step),
                    row.Hint=="逾期"?Color.FromArgb(177,27,55):muted,align|TextFormatFlags.Right);
                g.DrawLine(rule,0,y,Width,y);
            }
        }
        protected override bool IsInputKey(Keys keyData)=>keyData is Keys.Up or Keys.Down or Keys.Enter or Keys.Space||base.IsInputKey(keyData);
        protected override void OnKeyDown(KeyEventArgs e){
            if(Lines.Length==0)return;
            if(e.KeyCode is Keys.Up or Keys.Down){
                current=Math.Clamp(current+(e.KeyCode==Keys.Up?-1:1),0,Lines.Length-1);Invalidate();e.Handled=true;
            }else if(e.KeyCode is Keys.Enter or Keys.Space){e.Handled=true;Lines[current].Run();}
            else base.OnKeyDown(e);
        }
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
        protected override void OnMouseMove(MouseEventArgs e){
            int index=e.Y/RowHeight;if(index>=Lines.Length)index=-1;
            if(index==hover)return;
            hover=index;Cursor=index<0?Cursors.Default:Cursors.Hand;Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();}
        protected override void OnMouseClick(MouseEventArgs e){
            int i=e.Y/RowHeight;
            if(e.Button==MouseButtons.Left&&i>=0&&i<Lines.Length){current=i;Invalidate();Lines[i].Run();}
        }
    }
}
