using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// 本地模拟消息。窗口只响应自己的点击和滚轮，不向其他窗口发送输入。
internal sealed class Practice : Form
{
    private static readonly string[] Titles = { "周末出游群", "周末读书群" };
    private static readonly string[] Names = { "蓝莓", "橙子", "我", "小紫", "晴天", "松果", "山茶", "安安" };
    private static readonly Color[] Tones = {
        Color.FromArgb(49,120,192), Color.FromArgb(232,108,27),
        Color.FromArgb(25,139,107), Color.FromArgb(129,90,190),
        Color.FromArgb(189,71,116), Color.FromArgb(121,133,47),
        Color.FromArgb(37,137,151), Color.FromArgb(112,100,93)
    };
    // 两个群共享同一批头像，方便检查按群分别选择的效果。
    private static readonly int[][] Authors = {
        new[] { 0,1,2,3,1,0,3,1,2,0 },
        new[] { 1,0,2,3,0,1,3,0,2,1 },
        new[] { 4,5,6,7,5,7,6,4,5,6 }
    };
    private static readonly string[][] Lines = {
        new[] {
            "周六一起去公园吧，天气正好。", "我带橙汁，大家想喝几瓶？",
            "两瓶就够啦，我带野餐垫。", "那我准备三明治和水果。", "记得带上相机！",
            "十点在南门集合，怎么样？", "好，南门见。", "我会早点到，先找一块草地。",
            "好呀，到时见！", "先说好，迟到的人负责拍照。"
        },
        new[] {
            "这周读哪几章？", "读到第五章，刚好是个转折。",
            "我想聊聊第四章那封信。", "好！我也标了那一页。", "周日下午两点，老地方见。",
            "我订了靠窗的长桌。", "这次可以带朋友吗？", "可以，还有两个空位。",
            "那我把上次的笔记带过去。", "谢谢，周日见！"
        },
        new[] {
            "周末的照片整理好啦。", "我来挑几张做封面吧。",
            "那张夕阳下的合影很不错。", "我也喜欢那张！", "我再加一行日期。",
            "需要我发原图吗？", "好呀，我想留一份。", "我发到群相册了。",
            "看到了，谢谢！", "下次再一起拍吧。"
        }
    };
    private readonly Rectangle[] bubbles = new Rectangle[Lines[0].Length];
    private readonly double[] positions = new double[2];
    private readonly Timer motion = new Timer { Interval = 15 };
    private int dpi = 96, clicks, group;
    private bool alternate, sidebar, demo;
    private double offset, destination, demoOrigin;
    private readonly System.Diagnostics.Stopwatch demoClock = new System.Diagnostics.Stopwatch();
    private const int DemoPeriod=1200, DemoCycles=6;
    private const int Header = 64, ListEnd = 508, Pitch = 84;
    private int U(int n) { return (int)Math.Round(n * dpi / 96.0); }
    private int Page { get { return alternate ? 2 : group; } }
    private int LeftInset { get { return sidebar ? U(64) : 0; } }
    private Rectangle Area { get { return Rectangle.FromLTRB(LeftInset,U(Header),ClientSize.Width,U(ListEnd)); } }
    private Rectangle ChangeGroup { get { return new Rectangle(ClientSize.Width-U(318),U(5),U(151),U(28)); } }
    private Rectangle ChangePage { get { return new Rectangle(ClientSize.Width-U(159),U(5),U(139),U(28)); } }
    private Rectangle ChangeSidebar { get { return new Rectangle(U(16),U(520),U(96),U(32)); } }
    private Rectangle ChangeDemo { get { return new Rectangle(U(120),U(520),U(108),U(32)); } }
    private int Limit { get { return Math.Max(0,Lines[Page].Length*Pitch-(ListEnd-Header)); } }

    public Practice()
    {
        Text = "模拟群聊 · 练习窗口";
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        BackColor = Color.White;
        DoubleBuffered = true;
        ResizeRedraw = true;
        ClientSize = new Size(560,564);
        motion.Tick += Advance;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) motion.Dispose();
        base.Dispose(disposing);
    }
    private void ScalePractice(int value)
    {
        dpi = value > 0 ? value : 96;
        MinimumSize=MaximumSize=Size.Empty;
        ClientSize = new Size(U(560),U(564));
        // 固定消息区高度，允许通过边框拖宽或收窄。离线测试不创建窗口句柄。
        if(IsHandleCreated)
        {
            MinimumSize=new Size(Width-U(52),Height);
            MaximumSize=new Size(0,Height);
        }
        Invalidate();
    }
    protected override void OnLoad(EventArgs e)
    {
        ScalePractice(DeviceDpi);
        if (StartPosition==FormStartPosition.CenterScreen) CenterToScreen();
        base.OnLoad(e);
    }
    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ScalePractice(e.DeviceDpiNew);
    }
    private static void RoundBox(Graphics g, Rectangle rect, Color color, int radius)
    {
        int d = radius * 2;
        using (var p = new GraphicsPath())
        using (var b = new SolidBrush(color))
        {
            p.AddArc(rect.X,rect.Y,d,d,180,90);
            p.AddArc(rect.Right-d,rect.Y,d,d,270,90);
            p.AddArc(rect.Right-d,rect.Bottom-d,d,d,0,90);
            p.AddArc(rect.X,rect.Bottom-d,d,d,90,90);
            p.CloseFigure();
            g.FillPath(b,p);
        }
    }
    private void LabelAt(Graphics g, string text, Rectangle bounds, Color color, int size, bool bold, bool center)
    {
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
            TextFormatFlags.VerticalCenter | TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.EndEllipsis;
        if (center) flags |= TextFormatFlags.HorizontalCenter;
        using (var font = new Font("Microsoft YaHei UI",U(size),bold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel))
            TextRenderer.DrawText(g,text,font,bounds,color,flags);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color ink = Color.FromArgb(30,49,49), note = Color.FromArgb(88,108,106);
        Color accent = Theme.Red, tint = Theme.Wash;
        // 左栏出现时群名与左侧头像同时平移，右侧消息仍靠窗口右边。
        if(sidebar)
        {
            using(var bar=new SolidBrush(Theme.Ink))
                g.FillRectangle(bar,0,0,LeftInset,Area.Bottom);
            LabelAt(g,"会话",new Rectangle(0,U(10),LeftInset,U(28)),Color.White,14,true,true);
            for(int i=0;i<2;i++)
            {
                var badge=new Rectangle(U(12),U(64+i*56),U(40),U(40));
                RoundBox(g,badge,i==group?Theme.Gold:Theme.Sub,U(10));
                LabelAt(g,i==0?"游":"书",badge,i==group?Theme.Ink:Color.White,18,true,true);
            }
        }
        LabelAt(g,Titles[group],new Rectangle(LeftInset+U(20),U(5),ChangeGroup.Left-LeftInset-U(22),U(28)),Theme.Ink,18,true,false);
        RoundBox(g,ChangeGroup,tint,U(7));
        LabelAt(g,"切换到"+Titles[1-group],ChangeGroup,accent,13,true,true);
        RoundBox(g,ChangePage,alternate ? accent : Theme.Fog,U(7));
        LabelAt(g,alternate ? "返回原对话" : "切到无目标页",ChangePage,alternate ? Color.White : Theme.Ink,13,true,true);
        LabelAt(g,"Ctrl + Alt + F8",new Rectangle(LeftInset+U(20),U(34),U(119),U(25)),accent,13,true,false);
        LabelAt(g,"点上方群名，再点左侧头像。",new Rectangle(LeftInset+U(139),U(34),Area.Width-U(145),U(25)),Theme.Sub,13,false,false);
        using (var background = new SolidBrush(Color.FromArgb(242,245,244))) g.FillRectangle(background,Area);
        using (var line = new Pen(Theme.Line))
        {
            g.DrawLine(line,Area.Left,Area.Top-1,ClientSize.Width,Area.Top-1);
            g.DrawLine(line,Area.Left,Area.Bottom,ClientSize.Width,Area.Bottom);
        }
        var state = g.Save();
        g.SetClip(Area,CombineMode.Intersect);
        string[] lines = Lines[Page];
        int dy=(int)Math.Round(offset*dpi/96.0);
        for (int i=0; i<lines.Length; ++i)
        {
            int id=Authors[Page][i], y=U(84+i*Pitch)-dy;
            bool mine=id==2;
            int av=U(44), x=mine ? ClientSize.Width-U(20)-av : LeftInset+U(20);
            int bw=lines[i].Length*U(15)+U(30);
            int bx=mine ? x-U(12)-bw : x+av+U(12);
            var bubble = new Rectangle(bx,y+U(21),bw,U(36));
            bubbles[i]=bubble;
            if (bubble.Bottom <= Area.Top || y>=Area.Bottom) continue;
            var avatar = new Rectangle(x,y,av,av);
            RoundBox(g,avatar,Tones[id],U(8));
            LabelAt(g,id==3?"紫":Names[id].Substring(0,1),avatar,Color.White,21,true,true);
            LabelAt(g,Names[id],new Rectangle(mine ? x-U(27) : bx,y,U(70),U(17)),note,12,false,false);
            RoundBox(g,bubble,mine ? Color.FromArgb(177,239,195) : Color.White,U(8));
            LabelAt(g,lines[i],bubble,ink,15,false,true);
        }
        g.Restore(state);
        RoundBox(g,ChangeSidebar,sidebar?accent:tint,U(8));
        LabelAt(g,sidebar?"收起侧栏":"展开侧栏",ChangeSidebar,sidebar?Color.White:accent,13,true,true);
        RoundBox(g,ChangeDemo,demo?accent:tint,U(8));
        LabelAt(g,demo?"停止滚动":"快速滚动",ChangeDemo,demo?Color.White:accent,13,true,true);
        string hint=alternate?"本页无原头像":(group==0?"试选橙子":"试选蓝莓")+"，点气泡";
        var counter = new Rectangle(ClientSize.Width-U(154),U(520),U(134),U(32));
        LabelAt(g,hint,new Rectangle(U(230),U(518),counter.X-U(232),U(35)),Theme.Sub,12,false,true);
        RoundBox(g,counter,tint,U(8));
        LabelAt(g,"气泡点击  "+clicks+" 次",counter,accent,14,true,true);
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if(demo) ToggleDemo();
        destination = Math.Max(0,Math.Min(Limit,destination-e.Delta*Pitch/120.0));
        if (destination!=offset) motion.Start();
    }
    private void ToggleDemo()
    {
        demo=!demo;
        destination=offset;
        if(demo)
        {
            demoOrigin=offset;
            demoClock.Restart();
            motion.Start();
        }
        else { demoClock.Stop(); motion.Stop(); }
        Invalidate(ChangeDemo);
    }
    private void Advance(object sender, EventArgs e)
    {
        if(demo)
        {
            double elapsed=demoClock.Elapsed.TotalMilliseconds;
            if(elapsed>=DemoPeriod*DemoCycles || Limit==0)
            {
                offset=demoOrigin;
                ToggleDemo();
            }
            else
            {
                double phase=Math.Acos(Math.Max(-1,Math.Min(1,1-2*demoOrigin/Limit)));
                offset=Limit*.5*(1-Math.Cos(phase+2*Math.PI*elapsed/DemoPeriod));
            }
            Invalidate(Area);
            return;
        }
        double delta=destination-offset;
        if (Math.Abs(delta)<=0.45) { offset=destination; motion.Stop(); }
        else offset+=delta*0.30;
        Invalidate(Area);
    }
    private void Switch(bool changeGroup)
    {
        if(demo) ToggleDemo();
        motion.Stop();
        if (!alternate) positions[group]=offset;
        if (changeGroup) { group=1-group; alternate=false; }
        else alternate=!alternate;
        destination=offset=alternate ? 0 : positions[group];
        Array.Clear(bubbles,0,bubbles.Length);
        Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = ChangeGroup.Contains(e.Location) || ChangePage.Contains(e.Location) ||
                 ChangeSidebar.Contains(e.Location) || ChangeDemo.Contains(e.Location) ?
            Cursors.Hand : Cursors.Default;
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button!=MouseButtons.Left) return;
        if (ChangeGroup.Contains(e.Location)) { Switch(true); return; }
        if (ChangePage.Contains(e.Location)) { Switch(false); return; }
        if (ChangeSidebar.Contains(e.Location))
        {
            sidebar=!sidebar;
            Array.Clear(bubbles,0,bubbles.Length);
            Invalidate();
            return;
        }
        if (ChangeDemo.Contains(e.Location)) { ToggleDemo(); return; }
        if (!Area.Contains(e.Location)) return;
        foreach (var bubble in bubbles)
            if (bubble.Contains(e.Location)) { ++clicks; Invalidate(); break; }
    }
}
