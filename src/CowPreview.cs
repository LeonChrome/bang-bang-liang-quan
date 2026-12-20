using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed partial class Quiet
{
    private void PreviewCow()
    {
        if(!CommandsReady)return;
        inControlDialog=true;
        try
        {
            using(var preview=new CowPreview(effect==Mood.Hide?Mood.Hide:Mood.Dim,factor,ShowSound))
                if(preview.ShowDialog(this)==DialogResult.OK)SetMood(preview.Choice);
        }
        finally{inControlDialog=false;}
    }
}

// 预览只使用合成图。预览和正式图层使用相同的计时、遮挡器、舞台与绘制函数。
internal sealed class DemoShot
{
    internal const int W=640,H=390,Lead=640;
    private readonly byte[] pixels=new byte[W*H*4];
    private readonly CanvasPixels canvas=new CanvasPixels(W,H);
    private readonly List<Avatar> members=new List<Avatar>();
    private readonly FrameFilter filter=new FrameFilter();
    private readonly List<Band> bands;
    internal DemoShot()
    {
        const int side=80;
        var left=new byte[side*H*4];var right=new byte[side*H*4];
        var member=new Avatar{X=24,Y=191,W=46,H=46,Pixels=new byte[46*46*4]};
        using(var bmp=DemoScene.Create())
        {
            Strip.Read(bmp,new Rectangle(0,0,W,H),pixels);
            Strip.Read(bmp,new Rectangle(0,0,side,H),left);
            Strip.Read(bmp,new Rectangle(W-side,0,side,H),right);
            Strip.Read(bmp,new Rectangle(member.X,member.Y,member.W,member.H),member.Pixels);
        }
        members.Add(member);
        bands=filter.Filter(left,right,side,H,members);
    }
    internal Bitmap Render(int ms,Mood mode)
    {
        Bitmap shot=new Bitmap(W,H,PixelFormat.Format32bppPArgb);
        var stage=new CowStage();
        if(ms>=Lead)
        {
            stage.Feed(0,mode,new Size(W,H),filter.Color,filter.Hits,members,members,false);
            stage.Replay(0);
            stage.Advance(ms-Lead,true);
        }
        canvas.Compose(pixels,W,0,0,ms<Lead?new List<Band>():bands,filter.Color,stage);
        var data=shot.LockBits(new Rectangle(0,0,W,H),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
        try{Marshal.Copy(canvas.Pixels,0,data.Scan0,canvas.Pixels.Length);}finally{shot.UnlockBits(data);}
        using(var g=Graphics.FromImage(shot))CowArt.Paint(g,stage,canvas.Layout);
        return shot;
    }
}


// Manual wheel steps and automatic motion share one bounded coordinate.
// In particular, resuming near an edge must not leave the thumb outside
// the reachable range or cause the next wheel step to jump backwards.
internal sealed class PreviewScroll
{
    private int offset,remainder;
    internal int Position {get;private set;}
    internal bool Automatic {get;private set;}
    internal PreviewScroll(){Automatic=true;}
    internal void Rewind(){offset=remainder=Position=0;}
    internal bool AutoActive(bool playing){return playing && Automatic;}
    internal void Toggle(bool playing,int shift)
    {
        Automatic=!AutoActive(playing);
        if(Automatic)offset=Position-shift;
        remainder=0;
    }
    private void Move(int value,bool compact)
    {
        Position=compact?Math.Min(178,Math.Max(-178,value)):Math.Min(316,Math.Max(-240,value));
    }
    internal void Step(int delta,bool compact)
    {
        if(delta==0)return;
        Automatic=false;
        int amount=delta*3+remainder;
        remainder=amount%8;
        Move(Position-amount/8,compact);
    }
    internal void Follow(int shift,bool compact){if(Automatic)Move(offset+shift,compact);}
}

internal sealed class CowPreview : Form
{
    private readonly Timer ticker=new Timer{Interval=16};
    private readonly Stopwatch elapsed=new Stopwatch();
    private readonly PressDemo demo=new PressDemo();
    private readonly QButton[] cases=new QButton[5];
    private int current;
    private SceneDemo82 scene;
    private readonly PreviewScroll scroll=new PreviewScroll();
    private readonly QButton dim,hide,roll,apply;
    private readonly Font buttonFont,headerFont,helpFont;
    private readonly float scale;
    private int serial;
    private readonly bool sound;
    internal Mood Choice {get;private set;}
    private int U(int x){return (int)Math.Round(x*scale);}
    private QButton Add(string text,int x,int w,EventHandler go)
    {
        var b=new QButton{Text=text,Bounds=new Rectangle(U(x),U(570),U(w),U(38)),Font=buttonFont,
            BackColor=Color.White,ForeColor=Theme.Ink};
        b.Click+=go;Controls.Add(b);return b;
    }
    internal CowPreview(Mood initial,int dpi,bool withSound=false)
    {
        var screen=Screen.FromControl(this).WorkingArea;
        scale=Math.Min(dpi/96f,Math.Min((screen.Width-40)/688f,(screen.Height-80)/630f));
        Icon=Theme.AppIcon;Text="爱与和平  ·  群聊发布会";FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=MinimizeBox=false;AutoScaleMode=AutoScaleMode.None;BackColor=Theme.Paper;
        StartPosition=FormStartPosition.CenterParent;ClientSize=new Size(U(688),U(630));DoubleBuffered=true;
        buttonFont=Theme.Font(U(14),true);headerFont=Theme.Font(U(20),true);helpFont=Theme.Font(U(13));
        sound=withSound;
        string[] labels={"滚动对话","图文连发","多人长句","深色文件","窄窗引用"};
        for(int i=0;i<cases.Length;i++)
        {
            int index=i;
            var tab=new QButton{Text=labels[i],Bounds=new Rectangle(U(24+i*130),U(64),U(120),U(34)),Font=buttonFont};
            tab.Click+=delegate{SwitchScene(index);};Controls.Add(tab);cases[i]=tab;
        }
        MarkScene();
        dim=Add("灰显正文",24,101,delegate{Play(Mood.Dim);});
        hide=Add("遮挡正文",133,101,delegate{Play(Mood.Hide);});
        roll=Add("自动滚动",242,108,delegate{
            scroll.Toggle(ticker.Enabled,ticker.Enabled?AutoShift((int)elapsed.ElapsedMilliseconds-PressDemo.Lead):0);
            if(!ticker.Enabled){Play(Choice);return;}
            RollStyle();Invalidate();
        });
        Add("重播",358,110,delegate{Play(Choice);}).Symbol="play";
        apply=Add("使用这个模式",476,188,delegate{DialogResult=DialogResult.OK;});
        apply.BackColor=Theme.Ink;apply.ForeColor=Color.White;
        KeyPreview=true;
        KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Escape)DialogResult=DialogResult.Cancel;};
        ticker.Tick+=delegate{
            if(elapsed.ElapsedMilliseconds>=PressDemo.Lead+CowStage.Duration){ticker.Stop();RollStyle();}
            Invalidate();
        };
        Choice=initial;Shown+=delegate{Play(initial);};
        Deactivate+=delegate{PressSound.Stop(this);};
        FormClosed+=delegate{ticker.Stop();PressSound.Stop(this);};
    }
    private int AutoShift(int ms){return scene==null?PressDemo.Offset(ms):scene.Auto(ms);}
    private void MarkScene()
    {
        for(int i=0;i<cases.Length;i++)
        {
            cases[i].BackColor=i==current?Theme.Gold:Color.White;
            cases[i].ForeColor=Theme.Ink;
            cases[i].AccessibleName=cases[i].Text+(i==current?"，已选中":"");
        }
    }
    private void SwitchScene(int index)
    {
        current=index;MarkScene();
        scene=index==0?null:new SceneDemo82(index-1);
        Play(Choice);
    }
    private void RollStyle()
    {
        bool moving=scroll.AutoActive(ticker.Enabled);
        roll.Text=moving?"停止滚动":"自动滚动";
        roll.ForeColor=Theme.Ink;roll.BackColor=moving?Theme.Wash:Color.White;
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        scroll.Step(e.Delta,scene!=null);RollStyle();
        Invalidate();base.OnMouseWheel(e);
    }
    private void Play(Mood mode)
    {
        Choice=mode;
        dim.ForeColor=mode==Mood.Dim?Color.White:Theme.Ink;
        dim.BackColor=mode==Mood.Dim?Theme.Red:Color.White;
        hide.ForeColor=mode==Mood.Hide?Color.White:Theme.Ink;
        hide.BackColor=mode==Mood.Hide?Theme.Red:Color.White;
        PressSound.Stop(this);serial++;demo.Reset();if(scene!=null)scene.Reset();scroll.Rewind();
        elapsed.Restart();ticker.Start();RollStyle();Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        int w=scene==null?640:current==4?360:594,h=scene==null?390:440;
        var pos=new Rectangle(U((688-w)/2),U(114+(440-h)/2),U(w),U(h));
        Brand.Mark(g,new Rectangle(U(22),U(13),U(38),U(38)));
        TextRenderer.DrawText(g,"群聊发布会",headerFont,new Rectangle(U(65),U(11),U(140),U(42)),Theme.Ink,
            TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
        TextRenderer.DrawText(g,"滚动鼠标滚轮，看看动画如何跟随消息",helpFont,new Rectangle(U(180),0,U(484),U(66)),Theme.Sub,
            TextFormatFlags.Right|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
        int ms=(int)Math.Min(PressDemo.Lead+CowStage.Duration,elapsed.ElapsedMilliseconds);
        scroll.Follow(AutoShift(ms-PressDemo.Lead),scene!=null);
        int displacement=scroll.Position;
        using(var image=scene==null?demo.Render(ms,Choice,displacement):scene.Render(ms,Choice,displacement))
        {
            var state=g.Save();
            using(var clip=Theme.Round(pos,U(13)))g.SetClip(clip,System.Drawing.Drawing2D.CombineMode.Intersect);
            g.DrawImage(image,pos);g.Restore(state);
        }
        PressSound.Sync(this,serial,ms-PressDemo.Lead,sound && (scene==null?demo.Stage:scene.Stage).Playing && ContainsFocus);
        Theme.Box(g,pos,U(13),Color.Transparent,Theme.Line);
        base.OnPaint(e);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){PressSound.Stop(this);ticker.Dispose();buttonFont.Dispose();headerFont.Dispose();helpFont.Dispose();}
        base.Dispose(disposing);
    }
}
