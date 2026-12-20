using System;
using System.Collections.Generic;

// 只构造两条 BGRA 窄带。刻意使通用色块扫描漏掉浅底头像，验证名单命中
// 仍能独立划分连续消息，并使边沿滚动时两段遮挡不会分离。
internal static class DenseTests
{
    private const int N=36,X=7,S=53,H=440;
    private static void Check(bool ok,string what)
    {
        if(!ok)throw new InvalidOperationException("Dense: "+what);
    }
    private static byte[] Fill(int size,int tone)
    {
        var pixels=new byte[size];
        for(int i=0;i<size;i++)pixels[i]=(byte)tone;
        return pixels;
    }
    private static Avatar Make(int seed,int bg,bool pale)
    {
        var a=new Avatar{X=X,W=N,H=N,Pixels=Fill(4*N*N,bg)};
        var random=new Random(seed);
        for(int y=0;y<N;y++)
        for(int x=0;x<N;x++)
        {
            if(pale && x>=6 && x<N-6)continue;
            for(int c=0;c<3;c++)a.Pixels[4*(y*N+x)+c]=(byte)random.Next(20,224);
        }
        return a;
    }
    private static void Stamp(byte[] image,Avatar a,int y,bool right=false)
    {
        for(int k=Math.Max(0,-y);k<N && y+k<H;k++)
            Buffer.BlockCopy(a.Pixels,4*k*N,image,4*((y+k)*S+(right?S-X-N:X)),4*N);
    }
    private static void Chain(int bg)
    {
        var a=Make(28,bg,true);var b=Make(913,bg,false);
        var members=new List<Avatar>{a,b,Make(28,bg,true)};
        int[] starts={11,67,123,236,292,348};
        var filter=new FrameFilter();
        foreach(int dy in new[]{0,-23,-39,14,61,78,0})
        {
            var left=Fill(4*S*H,bg);var right=(byte[])left.Clone();
            for(int k=0;k<starts.Length;k++)Stamp(left,k==3?b:a,starts[k]+dy);
            // 模拟 8 像素宽的圆角滚动条，始终与某条消息的开头错开。
            for(int y=114;y<160;y++)
            for(int x=S-10;x<S-2;x++)
            for(int c=0;c<3;c++)right[4*(y*S+x)+c]=154;
            var masks=filter.Filter(left,right,S,H,members);
            Check(filter.Hits.Count==starts.Length && filter.Rows.Count==starts.Length,"six rows at "+dy);
            for(int i=0;i<starts.Length;i++)
            {
                int top=starts[i]+dy;
                int end=i==starts.Length-1?H:starts[i+1]+dy-5;
                var hit=filter.Hits[i];
                Check(hit.Y==top && hit.End==end && filter.Rows[i]==Math.Max(0,top),"independent end at "+top);
                Check(hit.Target==(i==3?b:a),"member order");
            }
            Check(masks.Count==1 && masks[0].End==H,"no scrollbar split");
        }
    }
    private static void Packed()
    {
        var member=Make(213,245,false);
        var members=new List<Avatar>{member};
        var other=new Avatar{X=X,W=N,H=N,Pixels=Fill(4*N*N,239)};
        foreach(int gap in new[]{1,2,3,4,9})
        foreach(bool right in new[]{true,false})
        {
            var l=Fill(4*S*H,245);var r=(byte[])l.Clone();
            int first=11,mid=first+N+gap,last=mid+N+gap;
            Stamp(l,member,first);Stamp(right?r:l,other,mid,right);Stamp(l,member,last);
            var filter=new FrameFilter();
            var masks=filter.Filter(l,r,S,H,members);
            Check(masks.Count==2 && filter.Rows.Count==3,"pale ordinary row, gap "+gap);
            Check(masks[0].End>=first+N && masks[0].End<=mid &&
                masks[1].Start>=mid+N && masks[1].Start<=last,"packed clipping");
        }
        for(int visible=5;visible<=14;visible++)
        {
            var l=Fill(4*S*H,245);var r=(byte[])l.Clone();
            Stamp(l,member,H-visible-56);Stamp(l,member,H-visible);
            var filter=new FrameFilter();
            var masks=filter.Filter(l,r,S,H,members);
            Check(masks.Count==1 && masks[0].End==H && filter.Hits.Count==2,"entry join at "+visible);
        }
    }
    private static void RemoveOne(int bg)
    {
        var a=Make(913,bg,false);var b=Make(28,bg,true);
        var members=new List<Avatar>{a,b};
        var l=Fill(4*S*H,bg);var r=(byte[])l.Clone();
        Stamp(l,a,11);Stamp(l,b,67);Stamp(l,a,123);
        var filter=new FrameFilter();
        var bands=filter.Filter(l,r,S,H,members);
        Check(filter.Hits.Count==3 && bands.Count==1,"A B A initially covered");
        members.Remove(b);
        bands=filter.Filter(l,r,S,H,members);
        Check(filter.Hits.Count==2 && bands.Count==2 && bands[0].End<=67 && bands[1].Start>=103,
            "B removed but covered by A, tone "+bg+", first mask ends "+bands[0].End);
        members.Add(b);
        Check(filter.Filter(l,r,S,H,members).Count==1 && filter.Hits.Count==3,"add B back");
        members.Remove(a);
        bands=filter.Filter(l,r,S,H,members);
        Check(filter.Hits.Count==1 && bands.Count==1 && bands[0].Start>=47 && bands[0].End<=123,"only B");
        members.Clear();
        Check(filter.Filter(l,r,S,H,members).Count==0 && filter.Hits.Count==0,"last member removed");
    }
    internal static void Run()
    {
        Chain(245);Chain(24);Packed();RemoveOne(245);RemoveOne(24);
        Console.WriteLine("PASS dense repeated avatars, independent boundaries, pale neighbours, scrollbar and clipped joins");
    }
}
