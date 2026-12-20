using System;
using System.Drawing;
using System.Collections.Generic;

// 人工合成头像、正文与边界，不依赖窗口或录屏。
internal static class EdgeScrollTests
{
    private const int W=279,H=200,S=47,N=32,X=12;
    private static readonly Rectangle Area=new Rectangle(0,0,W,H);
    private static void Check(bool ok,string label,int offset)
    {
        if(!ok)throw new InvalidOperationException("Edge scroll: "+label+" at "+offset);
    }
    private static byte[] Empty()
    {
        var p=new byte[4*W*H];
        for(int i=0;i<p.Length;i++)p[i]=244;
        return p;
    }
    private static void Ink(byte[] p,int y,int seed)
    {
        for(int x=58;x<177;x++)
        {
            int i=4*(y*W+x);
            p[i]=(byte)((x*x+seed*31)%251);
            p[i+1]=(byte)(x%4<2?20:219);
            p[i+2]=(byte)(x*78+seed*77);
        }
    }
    private static Avatar Icon()
    {
        var a=new Avatar{X=X,W=N,H=N,Pixels=new byte[4*N*N]};
        for(int i=0;i<N*N;i++)
        {
            a.Pixels[4*i]=36;
            a.Pixels[4*i+1]=(byte)(i>=N*21?40:(11*i)%147+49);
            a.Pixels[4*i+2]=198;
        }
        return a;
    }
    private static void Draw(byte[] p,int at,Avatar avatar,int width,bool right)
    {
        int left=right?W-X-N:X;
        for(int y=Math.Max(0,at);y<Math.Min(H,at+N);y++)
        for(int x=(N-width)/2;x<(N+width)/2;x++)
        {
            int i=4*(y*W+left+x);
            if(avatar!=null)Buffer.BlockCopy(avatar.Pixels,4*((y-at)*N+x),p,i,4);
            else {p[i]=173;p[i+1]=92;p[i+2]=66;}
        }
    }
    private static void Sequence(int ordinary,int width,bool right,int from,int to)
    {
        var a=Icon();
        var members=new List<Avatar>{a};
        var f=new FrameFilter();var c=new Continuation();var history=new ScrollHistory();
        var pixels=new CanvasPixels(W,H);var stage=new CowStage();
        var left=new byte[4*H*S];var other=new byte[left.Length];
        int prior=-1;
        for(int step=0;step<=2*(to-from);step++)
        {
            int dy=to-Math.Abs(to-from-step),next=ordinary-dy;
            var p=Empty();
            Draw(p,-dy,a,N,false);Draw(p,next,null,width,right);
            for(int y=0;y<H;y++)
            {
                int z=y+dy;
                if(z>=14 && z<ordinary-14 || z>=ordinary+12 && z<ordinary+56)Ink(p,y,z);
                Buffer.BlockCopy(p,4*W*y,left,4*y*S,S*4);
                Buffer.BlockCopy(p,4*(W*y+W-S),other,4*y*S,S*4);
            }
            var direct=f.Filter(left,other,S,H,members);
            var masks=c.Protect(p,W,Area,S,direct,f.Rows,f.Hits);
            history.Align(p,W,Area,S,masks,f.Rows,f.Hits);
            int end=next>=H?H:next-Math.Min(5,H-next);
            Check(masks.Count==1 && masks[0].End==end,"wrong mask end, next="+next,dy);
            Check(prior<0 || Math.Abs(prior-end)<=2,"jump on one-pixel move",dy);
            prior=end;
            if(dy>=22)Check(f.Hits.Count==0,"ambiguous fragment triggered an effect",dy);
            foreach(Mood mode in new[]{Mood.Quiet,Mood.Dim,Mood.Hide})
            {
                stage.Feed(step*16,mode,Area.Size,f.Color,history.Visible,members,members,false);
                pixels.Compose(p,W,0,0,masks,f.Color,stage);
                for(int y=Math.Max(0,end-1);y<H;y++)
                {
                    int pos=y*W+63;
                    int original=BitConverter.ToInt32(p,pos*4)|unchecked((int)0xff000000);
                    int expected=y>=end?original:mode==Mood.Dim?CowStage.Shade(original,f.Color):CowStage.Ground(f.Color,mode);
                    Check(pixels.Pixels[pos]==expected,"stale or exposed row "+y,dy);
                }
            }
        }
        f.Clear();c.Clear();history.Clear();
    }
    private static void TargetEntry()
    {
        var target=Icon();
        var members=new List<Avatar>{target};
        var left=new byte[4*H*S];var right=new byte[left.Length];
        for(int i=0;i<right.Length;i++)right[i]=244;
        for(int visible=1;visible<=N+1;visible++)
        {
            int y=H-visible;
            Buffer.BlockCopy(right,0,left,0,right.Length);
            for(int j=0;j<Math.Min(N,visible);j++)
                Buffer.BlockCopy(target.Pixels,j*N*4,left,4*(S*(y+j)+X),N*4);
            var direct=Matcher.Find(left,right,S,H,members,false);
            if(visible<5)Check(direct.Count==0,"premature identification",visible);
            else Check(direct.Count==1 && direct[0].Start==y-Math.Min(10,visible-5) &&
                direct[0].End==H,"target entry or padding",visible);
        }
    }
    private static void RejectUnrelated()
    {
        var c=new Continuation();
        var prior=Empty();var now=Empty();
        for(int y=15;y<H;y++)Ink(prior,y,y);
        for(int y=0;y<80;y++)Ink(now,y,y<5?y+195:y+601);
        c.Protect(prior,W,Area,S,new List<Band>{new Band{Start=0,End=H}},new List<int>{0});
        Check(c.Protect(now,W,Area,S,null,new List<int>{91}).Count==0,"five shared rows extrapolated",195);
        var a=Icon();
        var hits=new List<AvatarHit>{new AvatarHit{Target=a,X=X,Y=-21,Width=N,Height=N,End=89}};
        for(int y=0;y<H;y++)Ink(prior,y,y+21);
        for(int y=0;y<H;y++)Ink(now,y,y+22);
        Draw(prior,-21,a,N,false);
        Draw(now,-22,null,N,false);
        c.Protect(prior,W,Area,S,new List<Band>{new Band{Start=0,End=89}},new List<int>{0,94},hits);
        var rows=new List<int>{0,93};
        Check(c.Protect(now,W,Area,S,null,rows,new List<AvatarHit>()).Count==0,"different top avatar",22);
        Draw(now,-22,a,N,false);
        Check(c.Protect(now,W,Area,S,null,rows,new List<AvatarHit>()).Count==0,"reappeared without evidence",22);
        c.Clear();
    }
    internal static void Run()
    {
        Sequence(115,7,false,13,48); // 左侧只有细窄图案，顶部只剩纯色边缘
        Sequence(190,32,true,-14,5); // 直接命中，下一头像从右下方露出 1 至 5 像素
        Sequence(219,7,true,13,53); // 两个边缘同时过渡，正反逐像素滚动
        Sequence(229,32,false,13,65); // 正文续遮期间从下方进入与离开
        TargetEntry();
        RejectUnrelated();
        Console.WriteLine("PASS one-pixel scroll, weak avatars, clipped continuation, reversal and immediate release in all modes");
    }
}
