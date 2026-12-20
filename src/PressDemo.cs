using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

// 移动的是模拟输入画面。位移、目标位置和时间从不写入跟踪器，
// 与桌面会话相同，只有匹配、连续性检查和行指纹决定可见的角色。
internal sealed class PressDemo
{
    internal const int W=640,H=390,Header=58,Body=H-Header,Lead=400,AvatarTop=106;
    private const int Side=80,Pad=246,Roll=344;
    private static readonly Rectangle Area=new Rectangle(0,Header,W,Body);
    private readonly byte[] source=new byte[4*W*(H+Pad+Roll)],frame=new byte[4*W*H];
    private readonly byte[] left=new byte[4*Side*Body],right=new byte[4*Side*Body];
    private readonly List<Avatar> members=new List<Avatar>();
    private readonly FrameFilter filter=new FrameFilter();
    private readonly ScrollHistory history=new ScrollHistory();
    private readonly Continuation trail=new Continuation();
    private readonly CanvasPixels canvas=new CanvasPixels(W,Body);
    internal readonly CowStage Stage=new CowStage();
    private bool started;
    internal PressDemo()
    {
        int pos=Header+Pad+AvatarTop;
        using(var image=new Bitmap(W,H+Pad+Roll,PixelFormat.Format32bppRgb))
        {
            using(var g=Graphics.FromImage(image))
            {
                g.Clear(Color.FromArgb(242,245,244));g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                g.FillRectangle(Brushes.White,0,0,W,Header);
                DemoScene.Text(g,"周末骑行群 (23)",22,29,300,19,true,Theme.Ink.ToArgb(),false);
                DemoScene.Poly(g,Theme.Gold.ToArgb(),531,15,621,15,613,43,523,43);
                DemoScene.Poly(g,Theme.Red.ToArgb(),521,15,527,15,519,43,513,43);
                DemoScene.Poly(g,Theme.Ink.ToArgb(),513,15,517,15,509,43,505,43);
                DemoScene.Text(g,"模拟群聊",546,29,66,13,true,Theme.Ink.ToArgb(),false);
                Message(g,pos-270,0,"小橘子","看过路线啦，全程五公里。",false);
                Message(g,pos-180,2,"山雀","骑车记得戴头盔。",false);
                Message(g,pos-90,0,"小橘子","明天集合在哪儿？",false);
                DemoScene.Avatar(g,24,pos,1);
                DemoScene.Text(g,"阿响",87,pos+8,80,14,true,0x536b64,false);
                DemoScene.Rect(g,86,pos+23,268,101,13,0xffffff);
                DemoScene.Poly(g,0xffffff,88,pos+32,78,pos+39,88,pos+46);
                DemoScene.Text(g,"路线图上我画了三个圈！",100,pos+45,246,17,false,0x20322e,false);
                DemoScene.Text(g,"北门！北门！北门！",100,pos+73,246,17,false,0x20322e,false);
                DemoScene.Text(g,"还有谁没看懂我的地图？",100,pos+101,246,17,false,0x20322e,false);
                Message(g,pos+152,2,"山雀","你圈的是停车场。",false);
                Message(g,pos+242,2,"我","我去挪个圈。",true);
                Message(g,pos+332,0,"小橘子","收到，咱们在北门碰头。",false);
                Message(g,pos+422,2,"山雀","天气很好，明天见！",false);
            }
            Strip.Read(image,new Rectangle(0,0,image.Width,image.Height),source);
            var avatar=new Avatar{X=24,W=46,H=46,Pixels=new byte[4*46*46]};
            Strip.Read(image,new Rectangle(24,pos,46,46),avatar.Pixels);members.Add(avatar);
        }
        Buffer.BlockCopy(source,0,frame,0,Header*4*W);
    }
    private static void Message(Graphics g,int y,int kind,string name,string line,bool mine)
    {
        DemoScene.Avatar(g,mine?570:24,y,kind);
        DemoScene.Text(g,name,mine?472:86,y+8,82,14,true,0x536b64,mine);
        int w=line.Length*17+32,x=mine?554-w:86;
        DemoScene.Bubble(g,x,y+22,w,mine);
        DemoScene.Text(g,line,x+16,y+44,w-29,17,false,0x20322e,false);
    }
    internal void Reset()
    {
        Stage.Reset();history.Clear();trail.Clear();filter.Clear();started=false;members[0].Celebrated=false;
    }
    internal static int Offset(int t)
    {
        int[] time={0,1350,2350,3170,4250,5460,6100,6970,7430,8130,8900,9800};
        int[] value={0,0,66,42,42,-57,-57,81,81,36,28,0};
        for(int j=1;j<time.Length;j++)if(t<time[j])
        {
            double u=Math.Max(0,(double)(t-time[j-1])/(time[j]-time[j-1]));
            return (int)Math.Round(value[j-1]+(value[j]-value[j-1])*.5*(1-Math.Cos(Math.PI*u)));
        }
        return 0;
    }
    internal Bitmap Render(int ms,Mood mode,int shift)
    {
        shift=Math.Max(-Pad,Math.Min(Roll,shift));
        if(!started && ms>=Lead && shift!=0)
            using(var initial=Render(Lead,mode,0)){}
        Buffer.BlockCopy(source,4*W*(Header+Pad+shift),frame,4*W*Header,4*W*Body);
        for(int j=0;j<Body;j++)
        {
            int start=4*W*(Header+j);
            Buffer.BlockCopy(frame,start,left,4*Side*j,4*Side);
            Buffer.BlockCopy(frame,start+4*(W-Side),right,4*Side*j,4*Side);
        }
        var bands=filter.Filter(left,right,Side,Body,members);
        bands=trail.Protect(frame,W,Area,Side,bands,filter.Rows,filter.Hits);
        history.Align(frame,W,Area,Side,bands,filter.Rows,filter.Hits);
        if(ms>=Lead)
        {
            Stage.Feed(ms,mode,Area.Size,filter.Color,history.Visible,members,members,false,history);
            if(!started){Stage.Replay(Lead);started=true;}
            Stage.Advance(ms,true);
        }
        else bands.Clear();
        canvas.Compose(frame,W,0,Header,bands,filter.Color,Stage);
        var result=new Bitmap(W,H,PixelFormat.Format32bppPArgb);
        var data=result.LockBits(new Rectangle(0,0,W,H),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
        try
        {
            Marshal.Copy(frame,0,data.Scan0,4*W*Header);
            Marshal.Copy(canvas.Pixels,0,IntPtr.Add(data.Scan0,4*W*Header),canvas.Pixels.Length);
        }
        finally{result.UnlockBits(data);}
        using(var g=Graphics.FromImage(result))
        {
            g.SetClip(Area);
            g.TranslateTransform(0,Header);
            CowArt.Paint(g,Stage,canvas.Layout);
        }
        return result;
    }
}
