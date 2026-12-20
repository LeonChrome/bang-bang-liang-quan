using System;

// 只比较用户框内可见的字形，不进行 OCR。由同一线程调用，临时像素区复用后清空。
internal sealed class TitleKey
{
    private struct Bounds { public int X0,X1,Y0,Y1,Ink; }
    private readonly int width, height;
    private readonly byte[] reference, current;
    private readonly int[] bins = new int[256];
    private Bounds original;
    private bool cleared;

    private TitleKey(int w,int h)
    {
        width=w; height=h;
        reference=new byte[w*h]; current=new byte[w*h];
    }

    public static TitleKey Make(byte[] bgra,int width,int height)
    {
        if(bgra==null || width<5 || height<7 || width>bgra.Length/4/height) return null;
        var key=new TitleKey(width,height);
        if(key.Normalize(bgra,key.reference,out key.original)) return key;
        key.Clear();
        return null;
    }

    private bool Normalize(byte[] pixels,byte[] gray,out Bounds b)
    {
        b=new Bounds { X0=width, Y0=height, X1=-1, Y1=-1 };
        // 边框亮度中位数作底色。用绝对反差统一浅色和深色主题。
        Array.Clear(bins,0,bins.Length);
        for(int i=0,j=0;i<gray.Length;i++,j+=4)
            gray[i]=(byte)((29*pixels[j]+150*pixels[j+1]+77*pixels[j+2]+128)>>8);
        for(int x=0;x<width;x++) { bins[gray[x]]++; bins[gray[gray.Length-width+x]]++; }
        for(int y=1;y<height-1;y++) { bins[gray[y*width]]++; bins[gray[y*width+width-1]]++; }
        int bg=0, left=width+height-2;
        while((left-=bins[bg])>0) bg++;
        Array.Clear(bins,0,bins.Length);
        for(int i=0;i<gray.Length;i++)
        {
            gray[i]=(byte)Math.Abs(gray[i]-bg);
            bins[gray[i]]++;
        }
        int peak=255;
        left=Math.Max(4,gray.Length/200);
        while((left-=bins[peak])>0) peak--;
        if(peak<36) return false;
        int floor=Math.Max(5,peak/24);
        for(int y=0,i=0;y<height;y++)
        for(int x=0;x<width;x++,i++)
        {
            int v=(gray[i]-floor)*255/(peak-floor);
            gray[i]=(byte)Math.Min(255,Math.Max(0,v));
            if(v<113) continue;
            if(x<b.X0) b.X0=x;
            if(x>b.X1) b.X1=x;
            if(y<b.Y0) b.Y0=y;
            if(y>b.Y1) b.Y1=y;
            b.Ink++;
        }
        // 触边可能是文字被截断，宁可不命中。
        return b.Ink>=9 && b.Ink<gray.Length*.70 && b.X1-b.X0>=2 && b.Y1-b.Y0>=4 &&
               b.X0>0 && b.Y0>0 && b.X1<width-1 && b.Y1<height-1;
    }

    private bool Aligned(int dx,int dy)
    {
        // 全局平均容易漏掉长群名中的一个字。对单像素、大反差笔画及邻近列分别检查。
        int local=0, total=0;
        int y0=Math.Max(0,-dy), y1=Math.Min(height,height-dy);
        int delta=dy*width+dx;
        for(int x=Math.Max(0,-dx);x<Math.Min(width,width-dx);x++)
        {
            int column=0;
            for(int i=y0*width+x;i<y1*width;i+=width)
            {
                int diff=Math.Abs(reference[i]-current[i+delta]);
                if(diff>=180) return false;
                if(diff>64) column+=diff-64;
            }
            local=(local*3)/4+column;
            if(local>240) return false;
            total+=column;
        }
        return total<=original.Ink*12;
    }

    public bool Matches(byte[] bgra,int width,int height)
    {
        if(cleared || bgra==null || width!=this.width || height!=this.height ||
           bgra.Length<reference.Length*4) return false;
        try
        {
            Bounds now;
            if(!Normalize(bgra,current,out now)) return false;
            int l=now.X0-original.X0, r=now.X1-original.X1;
            int t=now.Y0-original.Y0, b=now.Y1-original.Y1;
            if(Math.Abs(l-r)>1 || Math.Abs(t-b)>1) return false;
            // 允许整体偏移两像素、字形边界因抗锯齿产生一像素差异。
            for(int dy=Math.Max(-2,Math.Max(t,b)-1);dy<=Math.Min(2,Math.Min(t,b)+1);dy++)
            for(int dx=Math.Max(-2,Math.Max(l,r)-1);dx<=Math.Min(2,Math.Min(l,r)+1);dx++)
                if(Aligned(dx,dy)) return true;
            return false;
        }
        finally { Array.Clear(current,0,current.Length); }
    }

    public void Clear()
    {
        cleared=true;
        original=new Bounds();
        Array.Clear(reference,0,reference.Length);
        Array.Clear(current,0,current.Length);
        Array.Clear(bins,0,bins.Length);
    }
}
