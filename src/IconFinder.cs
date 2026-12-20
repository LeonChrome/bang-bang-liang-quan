using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// 只分析点击处附近的像素。外框的留白比单个像素的颜色更可靠，
// 即使用户刚好点到头像中白色的文字，也可由外部轮廓确定头像。
internal static class IconFinder
{
    internal static Rectangle Find(Bitmap source,Point click,int dpi,int expected=0)
    {
        if(source==null || source.Width<10 || source.Height<10 ||
            !new Rectangle(Point.Empty,source.Size).Contains(click))return Rectangle.Empty;
        int typical=Math.Max(24,Math.Min(180,Math.Max(72,Math.Min(dpi,480))*40/96));
        if(expected<10 || expected>512)expected=0;
        int radius=(expected>0?Math.Min(520,expected*3/2+8):Math.Min(320,Math.Max(144,typical*3)))+4;
        Rectangle local=Rectangle.Intersect(new Rectangle(Point.Empty,source.Size),
            new Rectangle(click.X-radius,click.Y-radius,2*radius+1,2*radius+1));
        var patch=new Patch(local,click,expected,typical);
        try
        {
            patch.Read(source);
            Rectangle hit=patch.Search();
            if(!hit.IsEmpty)
            {
                hit=patch.Align(hit);
                hit.Offset(local.Location);
                return hit;
            }
            // 单独打开的方形头像可能四边满铺，找不到外圈底色。
            int side=Math.Min(source.Width,source.Height);
            if(Math.Abs(source.Width-source.Height)<=2 &&
               (expected==0 || Math.Abs(side-expected)<=expected/4) && patch.FullBleed())
                return new Rectangle((source.Width-side)/2,(source.Height-side)/2,side,side);
            return Rectangle.Empty;
        }
        finally{patch.Clear();}
    }

    private sealed class Patch
    {
        private readonly Rectangle region;
        private readonly Point p;
        private readonly int w,h,usual,expected;
        private readonly int[] pixels,queue;
        private readonly byte[] marks;
        private readonly int[] hist=new int[4096];
        private readonly int[] colors=new int[4096];
        private readonly int[] offsets;
        private int background,threshold;
        private int bestColor;
        internal Patch(Rectangle rect,Point click,int expected,int typical)
        {
            region=rect;w=rect.Width;h=rect.Height;
            p=new Point(click.X-rect.X,click.Y-rect.Y);
            this.expected=expected;usual=expected>0?expected:typical;
            pixels=new int[w*h];queue=new int[pixels.Length];
            // 一像素哨兵边缘，连通域不会从行尾绕到下一行。
            marks=new byte[(w+2)*(h+2)];
            offsets=new[]{-1,1,-w-2,w+2,-w-3,-w-1,w+1,w+3};
        }
        internal void Read(Bitmap image)
        {
            var format=image.PixelFormat==PixelFormat.Format32bppRgb?PixelFormat.Format32bppRgb:PixelFormat.Format32bppArgb;
            var bits=image.LockBits(region,ImageLockMode.ReadOnly,format);
            try
            {
                for(int y=0;y<h;y++)
                    Marshal.Copy(IntPtr.Add(bits.Scan0,y*bits.Stride),pixels,y*w,w);
            }
            finally{image.UnlockBits(bits);}
            if(format==PixelFormat.Format32bppArgb)
            {
                // 与导入预览的白色底一致。
                for(int i=0;i<pixels.Length;i++)
                {
                    int c=pixels[i],a=(int)((uint)c>>24);
                    if(a==255)continue;
                    int baseValue=255-a;
                    pixels[i]=baseValue+(c&255)*a/255 |
                        (baseValue+((c>>8)&255)*a/255)<<8 | (baseValue+((c>>16)&255)*a/255)<<16;
                }
            }
        }
        internal void Clear()
        {
            Array.Clear(pixels,0,pixels.Length);Array.Clear(colors,0,colors.Length);
            Array.Clear(marks,0,marks.Length);Array.Clear(queue,0,queue.Length);
        }
        private static int Difference(int a,int b)
        {
            return Math.Max(Math.Abs((a&255)-(b&255)),
                Math.Max(Math.Abs(((a>>8)&255)-((b>>8)&255)),Math.Abs(((a>>16)&255)-((b>>16)&255))));
        }
        internal bool FullBleed()
        {
            // 一侧有分栏的正方形截图也可能有两种底色。不要把点击处的
            // 大片纯底色解释成方形原图，保留让用户重新点选的机会。
            int clickColor=pixels[p.Y*w+p.X],moved=0,count=0;
            int radius=Math.Max(5,Math.Min(30,Math.Min(w,h)/6));
            for(int y=Math.Max(0,p.Y-radius);y<=Math.Min(h-1,p.Y+radius);y++)
            for(int x=Math.Max(0,p.X-radius);x<=Math.Min(w-1,p.X+radius);x++)
            {
                if(Difference(pixels[y*w+x],clickColor)>9)moved++;
                count++;
            }
            if(moved<count/16)return false;
            int seed=pixels[0],different=0,total=0;
            for(int y=0;y<h;y+=Math.Max(1,h/48))
            for(int x=0;x<w;x+=Math.Max(1,w/48))
            {
                if(x>w/10 && x<w-w/10 && y>h/10 && y<h-h/10)continue;
                ++total;
                if(Difference(pixels[y*w+x],seed)>18)++different;
            }
            return different>total/3;
        }
        internal Rectangle Search()
        {
            // 给周边常出现的颜色投票，不预设白底。小范围内的背景票权更高，
            // 便于处理不同颜色的会话侧栏和消息区连在一起的情况。
            int step=Math.Max(1,Math.Min(w,h)/180);
            for(int y=0;y<h;y+=step)
            for(int x=0;x<w;x+=step)
            {
                int c=pixels[y*w+x],key=((c>>12)&3840)|((c>>8)&240)|((c>>4)&15);
                int distance=Math.Max(Math.Abs(x-p.X),Math.Abs(y-p.Y));
                hist[key]+=distance<=usual?5:distance<2*usual?2:1;
                colors[key]=c;
            }
            double best=0;
            Rectangle chosen=Rectangle.Empty;
            int[] palette=new int[5];
            int count=0;
            for(int pass=0;pass<10 && count<palette.Length;pass++)
            {
                int pick=0;
                for(int j=1;j<hist.Length;j++)if(hist[j]>hist[pick])pick=j;
                if(hist[pick]<Math.Max(8,w*h/(step*step*45)))break;
                hist[pick]=0;
                int color=colors[pick];
                bool near=false;
                for(int j=0;j<count;j++)if(Difference(palette[j],color)<6)near=true;
                if(!near)palette[count++]=color;
            }
            for(int round=0;round<2;round++)
            {
                threshold=round==0?7:24;
                for(int j=0;j<count;j++)
                {
                    background=palette[j];
                    Mask();
                    // 从点击处向四周扩展候选。完整轮廓应包住点击处。
                    int radius=expected>0?expected/2+3:Math.Max(usual,w/5);
                    int top=Math.Max(0,p.Y-radius),bottom=Math.Min(h-1,p.Y+radius);
                    int first=Math.Max(0,p.X-radius),last=Math.Min(w-1,p.X+radius);
                    for(int y=top;y<=bottom;y++)
                    for(int x=first;x<=last;x++)
                    {
                        int i=(y+1)*(w+2)+x+1;
                        if(marks[i]!=1)continue;
                        Rectangle r=Component(i);
                        if(r.IsEmpty)continue;
                        double score=Quality(r);
                        if(score>best){best=score;chosen=r;bestColor=background;}
                    }
                    if(best>=.91)return chosen;
                }
                if(best>=.72)break;
            }
            return chosen;
        }
        // GDI+ 的平滑填充可能把同一条边各分半个像素到相邻两列。
        // 四边均满足半透明混色才消除额外一行一列，照片的实色直边保持原尺寸。
        internal Rectangle Align(Rectangle r)
        {
            if(r.Width<=10 || r.Width==expected)return r;
            int first=r.Y*w+r.X,last=(r.Bottom-1)*w+r.Right-1;
            if(Half(first,1,w,r.Width) && Half(last,-1,-w,r.Width) &&
               Half(first,w,1,r.Width) && Half(last,-w,-1,r.Width))
                return new Rectangle(r.X,r.Y,r.Width-1,r.Height-1);
            return r;
        }
        private bool Half(int start,int step,int inward,int size)
        {
            int hits=0,total=0;
            for(int k=size/4;k<size-size/4;k++)
            {
                int i=start+step*k;
                int border=Difference(pixels[i],bestColor),inner=Difference(pixels[i+inward],bestColor);
                if(inner<25)continue;
                if(Math.Abs(2*border-inner)<=inner*.26 && Difference(pixels[i],pixels[i+inward])<inner*.72)hits++;
                total++;
            }
            return total>size/5 && hits*3>total*2;
        }
        private void Mask()
        {
            for(int y=0,i=0;y<h;y++)
            {
                int k=(y+1)*(w+2)+1;
                for(int x=0;x<w;x++,i++)marks[k+x]=(byte)(Difference(pixels[i],background)>=threshold?1:0);
            }
        }
        private Rectangle Component(int seed)
        {
            int left=w,right=-1,top=h,bottom=-1;
            int n=1;
            marks[seed]=2;queue[0]=seed;
            for(int cursor=0;cursor<n;cursor++)
            {
                int index=queue[cursor],y=index/(w+2),x=index-y*(w+2)-1;
                --y;
                if(x<left)left=x;if(x>right)right=x;
                if(y<top)top=y;if(y>bottom)bottom=y;
                for(int k=0;k<offsets.Length;k++)
                {
                    int next=index+offsets[k];
                    if(marks[next]==1){marks[next]=2;queue[n++]=next;}
                }
            }
            int width=right-left+1,height=bottom-top+1;
            if(p.X<left || p.X>right || p.Y<top || p.Y>bottom ||
               Math.Min(width,height)<(expected==0?13:Math.Max(9,expected*2/3)) ||
               Math.Abs(width-height)>Math.Max(3,Math.Max(width,height)/7) ||
               n<width*height*.26 || (expected>0 && Math.Max(width,height)>expected*4/3+2))
                return Rectangle.Empty;
            // JPEG 轻微毛刺和边缘取整只在有足够多其他像素支持时裁去。
            int trim=Math.Max(1,width/12);
            while(trim-->0 && Column(left,top,bottom)<.10)left++;
            trim=Math.Max(1,width/12);
            while(trim-->0 && Column(right,top,bottom)<.10)right--;
            trim=Math.Max(1,height/12);
            while(trim-->0 && Row(top,left,right)<.10)top++;
            trim=Math.Max(1,height/12);
            while(trim-->0 && Row(bottom,left,right)<.10)bottom--;
            width=right-left+1;height=bottom-top+1;
            if(Math.Abs(width-height)>Math.Max(2,Math.Max(width,height)/14))return Rectangle.Empty;
            int size=Math.Max(width,height);
            if(size<10 || size>w || size>h)return Rectangle.Empty;
            int x0=Math.Max(0,Math.Min(w-size,left-(size-width)/2));
            int y0=Math.Max(0,Math.Min(h-size,top-(size-height)/2));
            return new Rectangle(x0,y0,size,size);
        }
        private double Column(int x,int top,int bottom)
        {
            int active=0;
            for(int y=top;y<=bottom;y++)if(marks[(y+1)*(w+2)+x+1]!=0)active++;
            return (double)active/(bottom-top+1);
        }
        private double Row(int y,int left,int right)
        {
            int active=0,k=(y+1)*(w+2)+1;
            for(int x=left;x<=right;x++)if(marks[k+x]!=0)active++;
            return (double)active/(right-left+1);
        }
        private double Quality(Rectangle r)
        {
            if(!r.Contains(p))return 0;
            int l=r.Left,t=r.Top,b=r.Bottom-1,a=r.Right-1,s=r.Width;
            int gap=Math.Max(1,s/10),sides=0;
            double leak=0;
            if(l>0){leak+=Column(l-1,t,b);sides++;}
            if(a<w-1){leak+=Column(a+1,t,b);sides++;}
            if(t>0){leak+=Row(t-1,l,a);sides++;}
            if(b<h-1){leak+=Row(b+1,l,a);sides++;}
            if(sides<2 || leak/sides>.23)return 0;
            double inside=(Column(l+gap,t,b)+Column(a-gap,t,b)+Row(t+gap,l,a)+Row(b-gap,l,a))/4;
            double edge=(Column(l,t,b)+Column(a,t,b)+Row(t,l,a)+Row(b,l,a))/4;
            if(inside<.42 || edge<.13 || (inside<.62 && edge<.25))return 0;
            double prior=Math.Min((double)s/usual,(double)usual/s);
            return .38*inside+.25*edge+.27*(1-leak/sides)+.10*prior;
        }
    }
}
