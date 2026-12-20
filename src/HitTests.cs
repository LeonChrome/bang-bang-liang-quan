using System;
using System.Collections.Generic;

// 仅由内存中的合成头像构造。单独验证遮挡带合并前的坐标和目标身份。
internal static class HitTests
{
    private const int W=58,H=210,X=12,N=36;
    private static void Check(bool ok,string name)
    {
        if(!ok)throw new InvalidOperationException("Avatar hit: "+name);
    }
    private static Avatar Icon(int seed,int bias)
    {
        var random=new Random(seed);
        var data=new byte[N*N*4];
        for(int i=0;i<data.Length;i++)data[i]=(byte)(random.Next(20,190)+bias);
        return new Avatar{Pixels=data,X=X,W=N,H=N};
    }
    private static byte[] Empty()
    {
        var result=new byte[W*H*4];
        for(int i=0;i<result.Length;i++)result[i]=247;
        return result;
    }
    private static void Draw(byte[] strip,Avatar icon,int y,int dx)
    {
        for(int row=Math.Max(0,-y);row<N && row+y<H;row++)
            Buffer.BlockCopy(icon.Pixels,row*N*4,strip,4*((row+y)*W+X+dx),4*N);
    }
    private static void Expect(AvatarHit hit,Avatar who,int y,int dx,int end)
    {
        Check(hit.Target==who && hit.X==X+dx && hit.Y==y && hit.Width==N &&
            hit.Height==N && hit.End==end,"incorrect identity or geometry at "+y);
    }
    internal static void Run()
    {
        var first=Icon(43,0);var second=Icon(54,0);var other=Icon(89,0);
        var members=new List<Avatar>{Icon(43,11),second,first,Icon(43,0)};
        var l=Empty();var r=Empty();
        Draw(l,first,-20,-4);
        Draw(l,second,35,3);
        Draw(l,first,84,-1);
        Draw(l,other,135,0);
        Draw(l,second,192,4);
        var f=new FrameFilter();
        var bands=f.Filter(l,r,W,H,members);
        var old=f.Hits;
        Check(bands.Count==2 && old.Count==4,"adjacent and duplicate samples");
        Expect(old[0],first,-20,-4,30);
        Expect(old[1],second,35,3,79);
        Expect(old[2],first,84,-1,130);
        Expect(old[3],second,192,4,H);
        var legacy=Matcher.Find(l,r,W,H,members,false);
        Check(legacy.Count==bands.Count,"legacy mask count");
        for(int i=0;i<bands.Count;i++)Check(legacy[i].Start==bands[i].Start &&
            legacy[i].End==bands[i].End,"legacy mask boundaries");
        f.Filter(l,r,W,H,members);
        Check(!f.Changed && old==f.Hits,"idle hit list reuse");
        var later=Empty();
        Draw(later,second,36,-2);
        f.Filter(later,r,W,H,members);
        Check(f.Changed && f.Hits!=old && f.Hits.Count==1,"moving avatar");
        var next=f.Hits;
        Expect(next[0],second,36,-2,H);
        members.Remove(second);
        f.Filter(later,r,W,H,members);
        Check(f.Changed && f.Hits.Count==0,"member removal while idle");
        f.Filter(l,r,W,H,members);
        Check(f.Hits.Count==2,"remaining repeated sender");
        f.Clear();
        Check(f.Hits.Count==0 && old.Count==4 && next.Count==1,"published lists retained");
        Expect(old[2],first,84,-1,130);
        Expect(next[0],second,36,-2,H);
        var blank=Empty();
        f.Filter(blank,l,W,H,members);
        Check(f.Hits.Count==0,"right column should not trigger");
        f.Clear();
        Console.WriteLine("PASS avatar positions, clipped rows, merged bands, tie-breaking, idle cache, reuse and clear");
    }
}
