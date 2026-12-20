using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;

internal sealed partial class Quiet
{
    private Label count;
    // ShowDialog can temporarily hide its own window while the parent is still
    // in the modal message loop. Never start a second picker or a nested editor.
    private bool inControlDialog;
    private bool CommandsReady
    {
        get{return !exiting && !RestRequired && !IsDisposed && Enabled && !inControlDialog && !selecting && !busy && !requestingBorder && !rememberSync;}
    }
    internal static bool CanPause(List<Room> lists,bool alreadyPaused)
    {
        return alreadyPaused || lists.Exists(r=>r.Owner!=IntPtr.Zero && r.Members.Count!=0);
    }
    private bool CanToggle {get{return CanPause(rooms,paused);}}
    private const int OptionsTop=399,OptionHeight=40,OptionsBottom=OptionsTop+22+6*OptionHeight;
    private const int PanelHeight=OptionsBottom+50;
    private static readonly string[] MoodNames={"静默遮挡","出击 · 灰显","出击 · 遮挡"};
    private readonly QButton[] moodButtons=new QButton[MoodNames.Length];
    private QButton cowPreview,soundButton;
    private Label moodHint;
    private int U(int n){return Geometry.Round(n*factor/96.0);}
    private Rectangle R(int x,int y,int w,int h){return new Rectangle(U(x),U(y),U(w),U(h));}
    private readonly List<Action> placement=new List<Action>();
    private readonly List<Font> typefaces=new List<Font>();
    private T Place<T>(T c,int x,int y,int w,int h,int px,bool bold) where T:Control
    {
        placement.Add(delegate {
            var font=Theme.Font(U(px),bold);typefaces.Add(font);
            c.Font=font;c.Bounds=R(x,y,w,h);
        });
        Controls.Add(c);return c;
    }
    private Label Caption(string text,int x,int y,int w,int h,int px,Color color,bool bold=false)
    {
        return Place(new Label{Text=text,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,
            ForeColor=color,BackColor=Color.Transparent,UseMnemonic=false},x,y,w,h,px,bold);
    }
    private Button Act(string label,string symbol,int x,int y,int w,int h,EventHandler action,bool banner=false,bool primary=false)
    {
        var b=Place(new QButton{Text=label,Symbol=symbol,Outside=banner?Theme.Ink:Theme.Paper,
            BackColor=primary?Theme.Gold:banner?Color.FromArgb(67,68,79):Color.White,
            ForeColor=primary?Theme.Ink:banner?Color.White:Theme.Ink},x,y,w,h,14,true);
        b.Click+=action;return b;
    }
    private CheckBox Option(string title,string help,int row,out Label description)
    {
        int y=OptionsTop+11+row*OptionHeight;
        var label=Caption(title,80,y,142,OptionHeight-1,14,Theme.Ink,true);
        var body=Caption(help,226,y,343,OptionHeight-1,13,Theme.Sub);
        var control=Place(new SwitchButton{AccessibleName=title,Text=title},580,y+(OptionHeight-27)/2,46,27,13,false);
        label.Cursor=body.Cursor=Cursors.Hand;
        EventHandler toggle=delegate{if(control.Enabled)control.Checked=!control.Checked;};
        label.Click+=toggle;body.Click+=toggle;
        description=body;return control;
    }
    private void BuildMoodControls()
    {
        Caption("群聊发布会",114,306,94,34,15,Theme.Ink,true);
        for(int i=0;i<moodButtons.Length;i++)
        {
            Mood mode=(Mood)i;
            var button=Place(new QButton{Text=MoodNames[i],Outside=Color.White},209+106*i,306,98,34,14,true);
            button.Click+=delegate{SetMood(mode);};
            moodButtons[i]=button;
        }
        cowPreview=Place(new QButton{Text="预览",Symbol="play",Outside=Color.White,BackColor=Theme.Wash,
            ForeColor=Theme.Red,AccessibleName="预览群聊发布会动画"},527,306,99,34,14,true);
        cowPreview.Click+=delegate{PreviewCow();};
        moodHint=Caption("",116,345,405,29,13,Theme.Sub);
        soundButton=Place(new QButton{Outside=Color.White},527,345,99,29,13,true);
        soundButton.Click+=delegate{ToggleSound();};
        UpdateSound();
    }
    private void ToggleSound()
    {
        ShowSound=!ShowSound;
        if(!ShowSound)PressSound.Stop();
        UpdateSound();
    }
    private void UpdateSound()
    {
        // 只对本次运行生效，登录后静默启动时不会自动播放音效。
        soundButton.Text=ShowSound?"音效开":"音效关";
        soundButton.Symbol=ShowSound?"sound":"mute";
        soundButton.AccessibleName=ShowSound?"关闭动画音效":"开启动画音效";
        soundButton.BackColor=ShowSound?Theme.Wash:Color.White;
        soundButton.ForeColor=ShowSound?Theme.Red:Theme.Sub;
        if(traySound!=null)traySound.Checked=ShowSound;
    }
    private void UpdateMoodControls()
    {
        bool available=mirror.Checked;
        for(int i=0;i<moodButtons.Length;i++)
        {
            bool selected=effect==(Mood)i;
            var button=moodButtons[i];
            button.Enabled=available;
            button.BackColor=selected?Theme.Red:Color.White;
            button.ForeColor=selected?Color.White:Theme.Ink;
            button.AccessibleName=MoodNames[i]+(selected?"，已选中":"");
        }
        cowPreview.Enabled=available;
        bool conflict=hotkeysStarted && effect!=Mood.Quiet && !keys[4];
        moodHint.ForeColor=conflict?Theme.Red:Theme.Sub;
        moodHint.Text=!available?"开启「同帧显示」后可预览和使用出击动画。":
            conflict?"Ctrl + Alt + F10 已被占用，可从托盘重播。":
            effect==Mood.Quiet?"选择出击模式，奶牛会跟随消息移动。灰显时仍可阅读。":
            (effect==Mood.Dim?"灰显保留原文":"遮挡隐藏原文")+"，按 Ctrl + Alt + F10 重播动画。";
    }
    private void RefreshCounts()
    {
        if(count==null)return;
        int n=0;foreach(var r in rooms)n+=r.Members.Count;
        string text=HasPasses?rooms.Count+" 份 · "+n+" 个头像 · 放行 "+(passes+passedGroups)+" 项":rooms.Count+" 份名单   ·   "+n+" 个头像";
        if(count.Text!=text)count.Text=text;
    }
    private void PracticeRoom()
    {
        if(demo==null || demo.IsDisposed)demo=new Practice{Icon=Icon};
        if(!demo.Visible)demo.Show();
        if(demo.WindowState==FormWindowState.Minimized)demo.WindowState=FormWindowState.Normal;
        demo.Activate();
    }
    private void BuildPanel()
    {
        Icon=Theme.AppIcon;Text="爱与和平";DoubleBuffered=true;BackColor=Theme.Paper;
        AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;AutoScroll=true;
        using(var g=Graphics.FromHwnd(IntPtr.Zero))factor=(int)g.DpiX;
        Caption("爱与和平",80,14,126,42,26,Theme.Ink,true).AutoEllipsis=false;
        var ver=Caption("8.6",204,25,41,22,12,Theme.Ink,true);ver.TextAlign=ContentAlignment.MiddleCenter;
        Act("运行状态","pulse",276,19,108,36,delegate{OpenHealth();});
        Act("模拟群聊","play",394,19,109,36,delegate{PracticeRoom();});
        Act("隐藏到托盘","tray",513,19,131,36,delegate{HideInTray();});
        state=Caption("",49,87,403,36,21,Color.White,true);
        note=Caption("",50,124,412,26,13,Color.FromArgb(229,228,233));
        start=Act("设置群聊","scope",50,166,138,40,delegate{Arm(false);},true,true);
        manage=Act("管理名单","people",199,166,134,40,delegate{ManageRooms();},true);
        count=Caption("",25,242,216,41,14,Theme.Sub,true);
        add=Act("添加头像","user",246,244,116,36,delegate{AddOrBind();});
        pause=Act("暂停遮挡","pause",372,244,110,36,delegate{Toggle();});
        pauseMore=Act("▾",null,484,244,35,36,delegate{PauseMenu();});
        pauseMore.AccessibleName="设置暂停时长";
        stop=Act("清空名单","delete",529,244,115,36,delegate{Reset();});stop.ForeColor=Theme.Red;
        BuildMoodControls();
        Label caption;
        mirror=Option("同帧显示","先处理再显示，减少滚动时短暂露出原文。",0,out caption);
        mirror.Checked=true;
        UpdateMoodControls();
        Label followText;
        follow=Option("后台保持遮挡","切换到其他应用后，仍遮挡已绑定窗口。",1,out followText);
        follow.Checked=true;
        follow.CheckedChanged+=delegate {
            if(!follow.Checked)Detach();
            PersistDisplay();
            followText.Text=follow.Checked?"切换到其他应用后，仍遮挡已绑定窗口。":"仅在已绑定窗口位于前台时遮挡。";
        };
        border=Option("隐藏黄色边框","",2,out borderHint);
        remember=Option("记住名单","仅本次使用，退出后清空。",3,out rememberHint);
        saveDisplay=Option("记住显示偏好",DisplayHint,4,out displayHint);
        saveDisplay.CheckedChanged+=delegate{PersistDisplay(true);};
        startup=Option("静默自启动","登录 Windows 后在托盘运行。",5,out startupHint);
        border.CheckedChanged+=ChangeBorder;
        mirror.CheckedChanged+=delegate{
            Detach();BorderControls();follow.Enabled=mirror.Checked;
            SetMood(effect);
            followText.Text=!mirror.Checked?"兼容模式仅在前台工作。":follow.Checked?"切换到其他应用后，仍遮挡已绑定窗口。":"仅在已绑定窗口位于前台时遮挡。";
            caption.Text=mirror.Checked?"先处理再显示，减少滚动时短暂露出原文。":"兼容模式只看头像列，快速滚动可能露出原文。";
            if(!readingDisplay)State(mirror.Checked?"同帧显示":"兼容模式",Hint);
            PersistDisplay();
        };
        remember.CheckedChanged+=ChangeRemember;startup.CheckedChanged+=ChangeStartup;
        configureKey=Act("快捷键设置","tune",25,OptionsBottom+5,125,31,delegate{ConfigureShortcut();});
        shortcuts=Caption("",162,OptionsBottom+4,269,32,12,Theme.Sub);ShortcutLabel();
        var captionTray=Caption("关闭后留在托盘，右键退出",435,OptionsBottom+4,209,32,12,Theme.Sub);
        captionTray.TextAlign=ContentAlignment.MiddleRight;
        BorderControls();State("设置第一个群聊",Hint);
        Arrange(factor);
    }
    private void Arrange(int scale)
    {
        SuspendLayout();
        var old=typefaces.ToArray();typefaces.Clear();
        factor=scale;
        var screen=Screen.FromControl(this).WorkingArea;
        int height=Math.Min(screen.Height-U(54),U(PanelHeight));
        bool compact=height<U(PanelHeight-3);
        ClientSize=new Size(Math.Min(screen.Width-U(20),U(668)+(compact?SystemInformation.VerticalScrollBarWidth:0)),
            height);
        AutoScrollPosition=Point.Empty;AutoScrollMinSize=new Size(U(666),U(PanelHeight-3));
        foreach(var place in placement)place();
        foreach(var font in old)font.Dispose();
        ResumeLayout(true);Invalidate();
    }
    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);Arrange(e.DeviceDpiNew);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing && pauseMore!=null && pauseMore.ContextMenuStrip!=null)pauseMore.ContextMenuStrip.Dispose();
        base.Dispose(disposing);
        if(disposing){foreach(var f in typefaces)f.Dispose();typefaces.Clear();}
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        var g=e.Graphics;var saved=g.Save();g.TranslateTransform(AutoScrollPosition.X,AutoScrollPosition.Y);
        Brand.Mark(g,R(19,8,57,56));
        StripeLabel(g);
        Theme.Box(g,R(24,72,620,157),U(12),Theme.Ink,Color.Transparent);
        Poster(g);
        Theme.Box(g,R(24,296,620,88),U(12),Color.White,Theme.Line);
        var badge=R(37,307,66,66);
        if(g.IsVisible(badge))
        {
            Theme.Box(g,badge,U(36),Theme.Gold,Color.Transparent);
            CowArt.Badge(g,badge);
        }
        Theme.Box(g,R(24,OptionsTop,620,OptionsBottom-OptionsTop),U(12),Color.White,Theme.Line);
        string[] icons={"box","layers","scope","shield","tune","power"};
        for(int i=0;i<icons.Length;i++)
        {
            int y=OptionsTop+11+(OptionHeight-32)/2+OptionHeight*i;
            Theme.Box(g,R(42,y,32,32),U(7),Theme.Wash,Color.Transparent);
            Theme.Glyph(g,icons[i],R(48,y+6,20,20),Theme.Red);
            if(i<icons.Length-1)using(var pen=new Pen(Theme.Fog))g.DrawLine(pen,U(82),U(y+(OptionHeight+32)/2),U(623),U(y+(OptionHeight+32)/2));
        }
        g.Restore(saved);
    }

    private static void Patch(Graphics g,Color c,params int[] xy)
    {
        Point[] pts=new Point[xy.Length/2];
        for(int i=0;i<pts.Length;i++)pts[i]=new Point(xy[2*i],xy[2*i+1]);
        using(var fill=new SolidBrush(c))g.FillPolygon(fill,pts);
    }
    private void StripeLabel(Graphics g)
    {
        var s=g.Save();g.ScaleTransform(factor/96f,factor/96f);g.SmoothingMode=SmoothingMode.AntiAlias;
        Patch(g,Theme.Gold,207,25,248,25,242,47,201,47);
        Patch(g,Theme.Red,251,25,256,25,250,47,245,47);
        Patch(g,Theme.Ink,259,25,262,25,256,47,253,47);
        g.Restore(s);
    }
    // 海报尺寸由主面板的布局坐标决定，文字和命中区不跟插画一起变形。
    private void Poster(Graphics g)
    {
        if(!g.IsVisible(R(344,72,300,157)))return;
        var saved=g.Save();
        g.ScaleTransform(factor/96f,factor/96f);g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var clip=Theme.Round(new Rectangle(24,72,619,156),12))g.SetClip(clip,CombineMode.Intersect);
        var shadow=Color.FromArgb(53,54,66);
        var rust=Color.FromArgb(162,20,37);
        var red=Color.FromArgb(240,45,42);
        var paper=Color.FromArgb(255,251,223);
        Patch(g,shadow,370,235,535,55,641,65,648,228);
        Patch(g,rust,393,232,562,60,660,60,660,231);
        Patch(g,red,441,229,575,70,660,70,660,231);
        using(var pen=new SolidBrush(Color.FromArgb(66,10,13,26)))
        {
            for(int row=0;row<28;row++)
            for(int col=0;col<47;col++)
            {
                int x=365+6*col+row%2*3,y=73+6*row;
                float r=Math.Min(2.4f,Math.Max(0,(x-359)*.016f));
                if(x+y<540 || x<458 && y<164)continue;
                g.FillEllipse(pen,x-r,y-r,2*r,2*r);
            }
        }
        Patch(g,Theme.Ink,364,200,551,118,409,200);
        Patch(g,red,349,185,524,133,464,157);
        Patch(g,Theme.Gold,349,215,540,139,433,190);
        Patch(g,paper,370,218,511,160,485,174);
        Patch(g,Theme.Ink,402,230,553,159,514,199);
        Patch(g,paper,454,96,524,95,516,99);
        Patch(g,Theme.Gold,400,113,487,101,467,108);
        Patch(g,red,376,101,494,89,470,95);
        Patch(g,Theme.Gold,421,226,571,159,475,210);
        // 三色爆点，放在拳峰后方。
        Patch(g,Theme.Ink,501,121,476,105,521,110,493,52,545,94,550,58,566,95,
            636,52,602,101,670,90,610,130,660,144,605,157,641,212,576,176,
            567,235,546,184,493,226,506,182,436,177,501,147,453,132);
        Patch(g,Theme.Gold,502,119,493,112,530,118,505,67,548,103,551,79,564,104,
            623,65,591,108,660,96,598,131,645,143,594,153,627,200,572,168,
            566,213,547,173,501,212,511,176,458,174,509,147,468,135);
        Patch(g,paper,523,113,522,96,552,115,595,88,580,120,629,110,585,134,
            614,141,580,146,599,174,569,157,561,188,548,158,509,190,523,155,497,145);
        Patch(g,Theme.Ink,599,184,645,210,644,217);
        Patch(g,Theme.Gold,581,186,621,229,607,225);
        Patch(g,paper,607,91,638,68,626,72);
        Patch(g,Theme.Ink,471,78,505,85,499,79);
        Brand.Hero(g,new Rectangle(436,83,140,140));
        g.Restore(saved);
    }
}
