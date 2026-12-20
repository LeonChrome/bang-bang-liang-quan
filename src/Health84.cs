using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

// Explicit report schema — no titles, paths, user text, exception messages or screenshots.
internal sealed class Health84
{
    internal string Title,Help,Uptime,Mode,Lists,Storage,Keys,Frames,Work,Recovery,Error;
    internal bool CanRetry,Warn;
    internal static string Span(long ms)
    {
        long s=Math.Max(0,ms)/1000;
        return (s/3600).ToString("00")+":"+((s/60)%60).ToString("00")+":"+(s%60).ToString("00");
    }
    internal string Plain()
    {
        return String.Join(Environment.NewLine,new[]{
            "爱与和平 8.6   |   本机运行摘要", "运行时长  "+Uptime,"当前状态  "+Title,
            "工作模式  "+Mode,"名单计数  "+Lists,"保存状态  "+Storage,"快捷键  "+Keys,
            "已处理画面  "+Frames,"近期平均处理  "+Work,"恢复次数 / 异常次数  "+Recovery,"最近异常  "+Error});
    }
}

internal sealed class HealthView84 : Form
{
    private readonly Func<Health84> snapshot;
    private readonly Timer tick=new Timer{Interval=1000};
    private readonly List<Font> fonts=new List<Font>();
    private readonly Label title,help,age,foot;
    private readonly Label[] data=new Label[3],items=new Label[5];
    private readonly QButton retry;
    private readonly float scale;
    private int notice;
    private const string Notice="仅复制文字摘要，不含群名、头像、聊天内容和文件路径。";
    private int U(int n){return (int)Math.Round(scale*n);}
    private Rectangle R(int x,int y,int w,int h){return new Rectangle(U(x),U(y),U(w),U(h));}
    private Font Face(int n,bool bold)
    {
        Font f=Theme.Font(U(n),bold);fonts.Add(f);return f;
    }
    private Label LabelAt(string text,int x,int y,int w,int h,int size,bool bold,Color color,Color bg)
    {
        var l=new Label{Text=text,Bounds=R(x,y,w,h),AutoEllipsis=true,UseMnemonic=false,
          TextAlign=ContentAlignment.MiddleLeft,BackColor=bg,ForeColor=color,Font=Face(size,bold)};
        Controls.Add(l);return l;
    }
    private QButton Command(string text,int x,int w,Color bg,Color fg,EventHandler clicked)
    {
        var b=new QButton{Text=text,BackColor=bg,ForeColor=fg,Font=Face(14,true),Bounds=R(x,523,w,38)};
        b.Click+=clicked;Controls.Add(b);return b;
    }
    internal HealthView84(Func<Health84> source,Action reconnect,int dpi)
    {
        snapshot=source;
        Icon=Theme.AppIcon;Text="爱与和平  ·  运行状态";DoubleBuffered=true;
        AutoScaleMode=AutoScaleMode.None;BackColor=Theme.Paper;FormBorderStyle=FormBorderStyle.FixedSingle;
        StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;
        var screen=Screen.FromControl(this).WorkingArea;
        scale=Math.Min(dpi/96f,Math.Min((screen.Width-36)/590f,(screen.Height-72)/585f));
        ClientSize=new Size(U(590),U(585));
        LabelAt("运行状态",66,10,190,42,20,true,Theme.Ink,Theme.Paper);
        age=LabelAt("",282,10,286,42,13,false,Theme.Sub,Theme.Paper);
        age.TextAlign=ContentAlignment.MiddleRight;
        title=LabelAt("",46,76,495,34,21,true,Color.White,Theme.Ink);
        help=LabelAt("",46,111,497,28,13,false,Theme.Fog,Theme.Ink);
        var cols=new[]{"已处理画面","近期平均处理","恢复 / 异常"};
        for(int i=0;i<3;i++)
        {
            int x=24+i*184;
            LabelAt(cols[i],x+13,180,146,23,13,false,Theme.Sub,Color.White);
            data[i]=LabelAt("",x+13,202,146,34,19,true,Theme.Ink,Color.White);
        }
        string[] labels={"工作模式","群聊名单","本地保存","快捷键","最近异常"};
        for(int i=0;i<5;i++)
        {
            LabelAt(labels[i],42,273+40*i,96,33,14,true,Theme.Ink,Color.White);
            items[i]=LabelAt("",144,273+40*i,407,33,13,false,Theme.Sub,Color.White);
        }
        foot=LabelAt(Notice,24,484,544,26,13,false,Theme.Sub,Theme.Paper);
        retry=Command("重试异常窗口",24,146,Color.White,Theme.Ink,delegate{reconnect();RefreshData();});
        Command("复制诊断摘要",309,144,Theme.Ink,Color.White,delegate{
            try{Clipboard.SetText(snapshot().Plain());foot.Text="已复制到剪贴板。摘要只含当前状态和统计数字。";}
            catch(Exception){foot.Text="剪贴板正忙，请稍后再试。";}
            notice=4;
        });
        var close=Command("关闭",463,103,Theme.Gold,Theme.Ink,delegate{Close();});
        CancelButton=close;
        RefreshData();
        tick.Tick+=delegate{if(WindowState!=FormWindowState.Minimized)RefreshData();};
        Shown+=delegate{tick.Start();};
    }
    private void RefreshData()
    {
        var s=snapshot();
        age.Text="已运行   "+s.Uptime;
        title.Text=s.Title;title.ForeColor=s.Warn?Theme.Gold:Color.White;help.Text=s.Help;
        data[0].Text=s.Frames;data[1].Text=s.Work;data[2].Text=s.Recovery;
        items[0].Text=s.Mode;items[1].Text=s.Lists;items[2].Text=s.Storage;
        items[3].Text=s.Keys;items[4].Text=s.Error;
        items[4].ForeColor=s.CanRetry?Theme.Red:Theme.Sub;
        retry.Enabled=s.CanRetry;
        if(notice>0 && --notice==0)foot.Text=Notice;
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        var g=e.Graphics;
        Brand.Mark(g,R(20,11,40,40));
        Theme.Box(g,R(24,61,542,92),U(12),Theme.Ink,Color.Transparent);
        using(var b=new SolidBrush(Theme.Gold))g.FillRectangle(b,R(24,82,5,50));
        for(int i=0;i<3;i++)Theme.Box(g,R(24+i*184,168,174,81),U(10),Color.White,Theme.Line);
        Theme.Box(g,R(24,263,542,214),U(10),Color.White,Theme.Line);
        using(var p=new Pen(Theme.Fog))
            for(int i=1;i<5;i++)g.DrawLine(p,U(41),U(269+40*i),U(546),U(269+40*i));
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing)tick.Dispose();
        base.Dispose(disposing);
        if(disposing){foreach(var f in fonts)f.Dispose();fonts.Clear();}
    }
}
