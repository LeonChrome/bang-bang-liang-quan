using System;
using System.Drawing;
using System.Collections.Generic;

// 只搜索登记时的标题高度附近。坐标均为当前窗口客户区物理像素。
internal sealed class TitleTracking : IDisposable
{
    private sealed class Pattern
    {
        internal int W,H,Y;
        internal byte[] Ink;
        internal Point[] Marks;
    }
    private readonly List<Pattern> patterns=new List<Pattern>();
    private readonly int radius, bottom;
    private Rectangle last;
    private static int Round(double v) { return (int)Math.Round(v,MidpointRounding.AwayFromZero); }
    private static int Luma(byte[] p,int i)
    {
        return (p[i+2]*77+p[i+1]*150+p[i]*29+128)>>8;
    }
    public TitleTracking(Room room,int dpi)
    {
        if(room==null || room.Dpi<=0 || dpi<=0) throw new ArgumentException("无效的群配置或窗口缩放。");
        double k=(double)dpi/room.Dpi;
        Rectangle h=room.Header;
        radius=(int)Math.Ceiling(8.0*dpi/96);
        bottom=room.Area.Top>0?Round(room.Area.Top*k):Round(h.Bottom*k)+radius;
        last=new Rectangle(Round(h.X*k),Round(h.Y*k),Round(h.Width*k),Round(h.Height*k));
        Add(room.TitlePixels,h.Size,last,0);
        // 跨屏时兼容等比缩放的两种像素取整方式及双线性插值。
        if(k!=1) { Add(room.TitlePixels,h.Size,last,1); Add(room.TitlePixels,h.Size,last,2); }
    }
    private void Add(byte[] src,Size source,Rectangle box,int mode)
    {
        int w=box.Width,h=box.Height,sw=source.Width,sh=source.Height;
        if(w<5 || h<7 || src==null || src.Length<4L*sw*sh) return;
        int bg=(Luma(src,0)+Luma(src,4*(sw-1))+Luma(src,4*(sh-1)*sw)+Luma(src,4*(sw*sh-1)))/4;
        var ink=new byte[checked(w*h)];
        int peak=0;
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            double fx=mode==1?(double)x*sw/w:Math.Max(0,(x+.5)*sw/w-.5);
            double fy=mode==1?(double)y*sh/h:Math.Max(0,(y+.5)*sh/h-.5);
            int u=Math.Min(sw-1,mode==0?Round(fx):(int)fx);
            int v=Math.Min(sh-1,mode==0?Round(fy):(int)fy);
            int i=4*(v*sw+u),val=Luma(src,i);
            if(mode==2 && u+1<sw && v+1<sh)
            {
                double dx=fx-u,dy=fy-v;
                int j=i+4*sw;
                val=Round((1-dy)*((1-dx)*val+dx*Luma(src,i+4))+
                          dy*((1-dx)*Luma(src,j)+dx*Luma(src,j+4)));
            }
            int t=Math.Abs(val-bg);
            peak=Math.Max(peak,t);
            ink[y*w+x]=(byte)t;
        }
        if(peak<36) { Array.Clear(ink,0,ink.Length); return; }
        // 从多处笔画取样，绝大多数空白位置只需要比较两个亮度值。
        var marks=new List<Point>();
        for(int x=0;x<w;x++)
        for(int y=0;y<h;y++)
        {
            int i=y*w+x;
            ink[i]=(byte)(ink[i]*255/peak);
            if(ink[i]>=235 && (marks.Count==0 || x-marks[marks.Count-1].X>=Math.Max(1,w/10)))
                marks.Add(new Point(x,y));
        }
        patterns.Add(new Pattern { W=w,H=h,Y=box.Top,Ink=ink,Marks=marks.ToArray() });
    }

    private static int Evaluate(Pattern t,byte[] pixels,int stride,int pos)
    {
        int bg=Luma(pixels,pos);
        Point first=t.Marks[0];
        int peak=Math.Abs(Luma(pixels,pos+first.Y*stride+4*first.X)-bg);
        if(peak<32) return -1;
        if(Math.Abs(Luma(pixels,pos+4*(t.W-1))-bg)>24 ||
           Math.Abs(Luma(pixels,pos+stride*(t.H-1))-bg)>24) return -1;
        for(int i=t.Marks.Length-1;i>0;i--)
        {
            Point m=t.Marks[i];
            int value=Math.Abs(Luma(pixels,pos+m.Y*stride+4*m.X)-bg);
            if(value<peak*.55) return -1;
            if(value>peak) peak=value;
        }
        int err=0,local=0;
        for(int x=0;x<t.W;x++)
        {
            int column=0;
            for(int y=0,k=x,j=pos+4*x;y<t.H;y++,k+=t.W,j+=stride)
            {
                int contrast=Math.Abs(Luma(pixels,j)-bg);
                int value=Math.Min(255,contrast*255/peak);
                int d=Math.Abs(value-t.Ink[k]);
                // 即使群名很长也不能用平均误差掩盖单个字的改变。
                if(d>=178) return -1;
                if(d>64) column+=d-64;
                err+=d;
            }
            local=local*3/4+column;
            if(local>240) return -1;
        }
        return err<=t.W*t.H*24?err:-1;
    }

    public Rectangle Find(byte[] bgra,int width,int height,Point origin)
    {
        if(bgra==null || width<=0 || height<=0 || width>bgra.Length/4/height) return Rectangle.Empty;
        int stride=4*width;
        Rectangle best=Rectangle.Empty;
        int min=int.MaxValue;
        foreach(Pattern p in patterns)
        {
            int x0=Math.Max(0,origin.X), x1=origin.X+width-p.W;
            int y0=Math.Max(Math.Max(origin.Y,0),p.Y-radius);
            int y1=Math.Min(Math.Min(origin.Y+height,bottom)-p.H,p.Y+radius);
            if(x1<x0 || y1<y0) continue;
            // 先试上次位置，再验证整条标题区中是否存在第二个同名命中。
            int count=(x1-x0+1)*(y1-y0+1);
            bool prior=last.X>=x0 && last.X<=x1 && last.Y>=y0 && last.Y<=y1;
            for(int n=prior?-1:0;n<count;n++)
            {
                int x=n<0?last.X:x0+n%(x1-x0+1),y=n<0?last.Y:y0+n/(x1-x0+1);
                if(n>=0 && x==last.X && y==last.Y) continue;
                int score=Evaluate(p,bgra,stride,(y-origin.Y)*stride+(x-origin.X)*4);
                if(score<0) continue;
                if(!best.IsEmpty && (Math.Abs(best.X-x)>2 || Math.Abs(best.Y-y)>2))
                    return Rectangle.Empty;
                if(score<min) { best=new Rectangle(x,y,p.W,p.H); min=score; }
            }
        }
        if(!best.IsEmpty) last=best;
        return best;
    }
    public void Dispose()
    {
        foreach(var t in patterns)
        {
            Array.Clear(t.Ink,0,t.Ink.Length);
            Array.Clear(t.Marks,0,t.Marks.Length);
        }
        patterns.Clear();
        last=Rectangle.Empty;
    }
}
