using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// 固定样本与真实窗口走同一条匹配、滚动校验、着色、排版和绘制路径。
// 只变换输入行，位置不传给舞台。每个场景都能在断网、未绑定窗口时预览。
internal sealed class SceneDemo82
{
    private const int Side=53;
    private readonly int kind,w,h;
    private readonly byte[] original,frame,left,right,blank;
    private readonly List<Avatar> members=new List<Avatar>();
    internal readonly FrameFilter Filter=new FrameFilter();
    internal readonly ScrollHistory History=new ScrollHistory();
    private readonly Continuation trail=new Continuation();
    internal readonly CanvasPixels Canvas;
    internal readonly CowStage Stage=new CowStage();
    private bool started;
    internal SceneDemo82(int scene)
    {
        kind=scene;
        using(var sample=Scenes82.Create(kind))
        {
            w=sample.Width;h=sample.Height;
            Canvas=new CanvasPixels(w,h);
            original=new byte[w*h*4];frame=new byte[original.Length];
            left=new byte[4*Side*h];right=new byte[left.Length];blank=new byte[w*4];
            Strip.Read(sample,new Rectangle(0,0,w,h),original);
            for(int i=0;i<w;i++)Buffer.BlockCopy(original,0,blank,i*4,4);
            var avatar=new Avatar{X=7,W=36,H=36,Pixels=new byte[4*36*36]};
            Strip.Read(sample,new Rectangle(7,11,36,36),avatar.Pixels);members.Add(avatar);
        }
    }
    internal void Reset()
    {
        Stage.Reset();History.Clear();trail.Clear();Filter.Clear();started=false;members[0].Celebrated=false;
    }
    internal int Auto(int ms)
    {
        int shift=PressDemo.Offset(ms);
        if(kind==0)return (int)Math.Round(.57*shift+26*(1-Math.Cos(Math.Min(1,Math.Max(0,ms)/3750.0)*Math.PI*2)));
        return -Math.Max(0,(int)Math.Round(.34*shift+22*(1-Math.Cos(Math.Min(1,Math.Max(0,ms)/9800.0)*Math.PI*2))));
    }
    internal Bitmap Render(int ms,Mood mode,int displacement)
    {
        if(!started && ms>=PressDemo.Lead && displacement!=0)
            using(var temp=Render(PressDemo.Lead,mode,0)){}
        for(int j=0;j<h;j++)
        {
            int y=j+displacement,at=4*j*w;
            if(y<0 || y>=h)Buffer.BlockCopy(blank,0,frame,at,4*w);
            else Buffer.BlockCopy(original,4*y*w,frame,at,4*w);
            if(kind==0 && displacement!=0)
            {
                // 滚动条的运动方向与内容相反。
                Buffer.BlockCopy(blank,4*(w-11),frame,at+4*(w-11),44);
                int rail=111+displacement/3;
                if(j>=rail && j<rail+48)Buffer.BlockCopy(original,4*((111+j-rail)*w+w-11),frame,at+4*(w-11),44);
            }
            Buffer.BlockCopy(frame,at,left,4*Side*j,4*Side);
            Buffer.BlockCopy(frame,at+4*(w-Side),right,4*Side*j,4*Side);
        }
        var area=new Rectangle(0,0,w,h);
        var direct=Filter.Filter(left,right,Side,h,members);
        var bands=trail.Protect(frame,w,area,Side,direct,Filter.Rows,Filter.Hits);
        History.Align(frame,w,area,Side,bands,Filter.Rows,Filter.Hits);
        if(ms>=PressDemo.Lead)
        {
            Stage.Feed(ms,mode,area.Size,Filter.Color,History.Visible,members,members,false,History);
            if(!started)
            {
                started=true;
                int loops=kind==0?1:Stage.Hits.Count;
                for(int n=0;n<loops;n++)Stage.Replay(PressDemo.Lead);
            }
            Stage.Advance(ms,false);
        }
        else bands.Clear();
        Canvas.Compose(frame,w,0,0,bands,Filter.Color,Stage);
        var result=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
        var data=result.LockBits(area,ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
        try{Marshal.Copy(Canvas.Pixels,0,data.Scan0,w*h);}finally{result.UnlockBits(data);}
        using(var g=Graphics.FromImage(result))CowArt.Paint(g,Stage,Canvas.Layout);
        return result;
    }
}
