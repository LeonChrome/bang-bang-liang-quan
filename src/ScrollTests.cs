using System;
using System.Collections.Generic;
using System.Drawing;

// 真实过滤、续遮及画布代码，所有输入均为内存生成的 BGRA 像素。
internal static class ScrollTests
{
    private const int Side=47, Icon=32, Margin=12, Target=3;
    private static readonly int[] Tops={20,98,175,246,586,658,736};
    private static void Check(bool ok,string test,int offset)
    {
        if(!ok) throw new InvalidOperationException("Scroll test failed: "+test+", offset="+offset);
    }
    private static byte[] Picture(int id)
    {
        var result=new byte[4*Icon*Icon];
        for(int y=0;y<Icon;y++)
        for(int x=0;x<Icon;x++)
        {
            int k=4*(y*Icon+x);
            result[k]=(byte)(id==Target?33:196);
            result[k+1]=(byte)(30+(y*73+x*41+id*67)%151);
            result[k+2]=(byte)(id==Target?211:61);
        }
        return result;
    }
    private static byte[] Render(Rectangle area,int stride,int offset)
    {
        var data=new byte[4*stride*(area.Bottom+15)];
        for(int i=0;i<data.Length;i+=4)
        {
            data[i]=238; data[i+1]=241; data[i+2]=244;
            data[i+3]=(byte)((i/4%stride)%127);
        }
        for(int id=0;id<Tops.Length;id++)
        {
            int top=Tops[id]-offset;
            int last=id==Target?Tops[id+1]-offset-18:top+48;
            if(top>=area.Height || last<=0)continue;
            int ax=(id==2 || id==4)?area.Width-Margin-Icon:Margin;
            byte[] picture=Picture(id);
            for(int y=Math.Max(0,top);y<Math.Min(area.Height,top+Icon);y++)
                Buffer.BlockCopy(picture,4*(y-top)*Icon,data,4*((area.Y+y)*stride+area.X+ax),4*Icon);
            for(int y=Math.Max(0,top+14);y<Math.Min(last,area.Height);y++)
            for(int x=Side+6;x<area.Width-Side-12;x++)
            {
                int k=4*((area.Y+y)*stride+area.X+x);
                int line=y+offset;
                data[k]=(byte)((149*line+x*x)%223);
                data[k+1]=(byte)((97*line+77*x+13*id)%221);
                data[k+2]=(byte)(x%4<2?22:216);
            }
        }
        return data;
    }
    private static bool Hidden(List<Band> bands,int y)
    {
        foreach(Band b in bands)if(y>=b.Start && y<b.End)return true;
        return false;
    }
    private static void Sequence(Rectangle area)
    {
        var avatar=new Avatar {X=Margin,Y=0,W=Icon,H=Icon,Pixels=Picture(Target)};
        var members=new List<Avatar>{avatar};
        var filter=new FrameFilter();
        var continuation=new Continuation();
        var history=new ScrollHistory();
        var canvas=new CanvasPixels(area.Width,area.Height);
        var left=new byte[4*Side*area.Height];
        var right=new byte[left.Length];
        // 偏移 274 时，32px 头像在顶部恰好剩 4px，正文仍需连续遮挡。
        int[] offsets={0,28,62,117,192,227,260,274,287,320,350,380,420,450,500,548,564,
                       622,591,265,223,186,96,62,0,0,99,201,278,314,314,364,456,518,608,0};
        for(int n=0;n<offsets.Length;n++)
        {
            int dy=offsets[n],stride=area.Right+17+((n%3)*29);
            byte[] frame=Render(area,stride,dy);
            for(int y=0;y<area.Height;y++)
            {
                int pos=4*((y+area.Y)*stride+area.X);
                Buffer.BlockCopy(frame,pos,left,4*y*Side,4*Side);
                Buffer.BlockCopy(frame,pos+4*(area.Width-Side),right,4*y*Side,4*Side);
            }
            List<Band> direct=filter.Filter(left,right,Side,area.Height,members);
            List<int> rows=filter.Rows;
            var masks=continuation.Protect(frame,stride,area,Side,direct,rows,filter.Hits);
            history.Align(frame,stride,area,Side,masks,rows,filter.Hits);
            canvas.Compose(frame,stride,area.X,area.Y,masks,filter.Color);
            if(dy==320 || dy==350)
                Check(!filter.Changed && direct.Count==0 && masks.Count==1,"body-only movement",dy);
            if(dy==0 || dy>=586)Check(masks.Count==0,"no stale masks",dy);
            for(int y=0;y<area.Height;y++)
            {
                bool hidden=Hidden(masks,y);
                int line=y+dy;
                if(line>=Tops[Target] && line<Tops[Target+1]-18)
                    Check(hidden,"visible target row "+line,dy);
                for(int id=0;id<Tops.Length;id++)
                    if(id!=Target && line>=Tops[id] && line<Tops[id]+48)
                        Check(!hidden,"covered ordinary row "+line,dy);
                int start=4*((area.Y+y)*stride+area.X);
                for(int x=0;x<area.Width;x++)
                {
                    int i=start+4*x;
                    int rgb=frame[i]|(frame[i+1]<<8)|(frame[i+2]<<16);
                    int expected=(hidden?filter.Color:rgb)|unchecked((int)0xff000000);
                    int value=canvas.Pixels[y*area.Width+x];
                    if(value!=expected || (value>>24)!=-1)
                        throw new InvalidOperationException("Scroll pixel mismatch "+dy+" at "+x+","+y);
                }
            }
        }
        continuation.Clear();
        filter.Clear();
    }
    public static void Run()
    {
        Sequence(new Rectangle(13,18,266,200));
        Sequence(new Rectangle(47,6,397,200));
    }
}
