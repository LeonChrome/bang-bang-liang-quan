using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// 只读取调用者交来的静止帧。标题和消息区均返回这张图内的物理像素坐标。
internal sealed class PointLayout : IDisposable
{
    private readonly int w,h,dpi;
    private byte[] lum;
    private int U(int n){return Math.Max(1,(n*dpi+48)/96);}
    internal PointLayout(Bitmap client,int dpi)
    {
        if(client==null)throw new ArgumentNullException("client");
        this.dpi=Math.Max(72,Math.Min(768,dpi));
        w=client.Width;h=client.Height;
        lum=new byte[checked(w*h)];
        var row=new byte[checked(w*4)];
        BitmapData data=client.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try
        {
            for(int y=0;y<h;y++)
            {
                Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),row,0,row.Length);
                for(int x=0,j=0;x<w;x++,j+=4)
                    lum[y*w+x]=(byte)((row[j]*29+row[j+1]*150+row[j+2]*77+128)>>8);
            }
        }
        finally{client.UnlockBits(data);Array.Clear(row,0,row.Length);}
    }
    public void Dispose(){if(lum!=null){Array.Clear(lum,0,lum.Length);lum=null;}}
    private int Paper(Point p)
    {
        int[] bins=new int[256];
        int mode=0;
        for(int y=Math.Max(0,p.Y-U(16));y<Math.Min(h,p.Y+U(17));y++)
        for(int x=Math.Max(0,p.X-U(17));x<Math.Min(w,p.X+U(18));x++)
        {
            int tone=lum[y*w+x];
            if(++bins[tone]>bins[mode])mode=tone;
        }
        return mode;
    }
    // 从点击处寻找最近的一段非空投影。最多跨过 gap 个空白像素。
    private static bool Extent(bool[] ink,int near,int radius,int gap,out int lo,out int hi)
    {
        lo=hi=-1;
        for(int n=0;n<=radius;n++)
        {
            if(near>=n && ink[near-n]){lo=near-n;break;}
            if(near+n<ink.Length && ink[near+n]){lo=near+n;break;}
        }
        if(lo<0)return false;
        hi=lo;
        for(int x=lo-1;x>=0 && lo-x<=gap+1;x--)if(ink[x])lo=x;
        for(int x=hi+1;x<ink.Length && x-hi<=gap+1;x++)if(ink[x])hi=x;
        hi++;return true;
    }
    private bool Bracket(Rectangle run,bool opening,int bg,int threshold)
    {
        if(run.Width<2 || run.Width>run.Height*.52)return false;
        int t=0,m=0,b=0,nt=0,nm=0,nb=0;
        for(int y=run.Top;y<run.Bottom;y++)
        for(int x=run.Left;x<run.Right;x++)
        {
            if(Math.Abs(lum[y*w+x]-bg)<threshold)continue;
            int band=(y-run.Top)*5/run.Height;
            if(band==0){nt++;t+=x-run.Left;}
            if(band==2){nm++;m+=x-run.Left;}
            if(band==4){nb++;b+=x-run.Left;}
        }
        if(nt==0 || nm==0 || nb==0)return false;
        double center=(double)m/nm,sign=opening?1:-1;
        return sign*((double)t/nt-center)>.45 && sign*((double)b/nb-center)>.45;
    }
    // 只在末尾出现成对括弧、内部宽度符合短人数后缀时去掉这一段。
    private int WithoutCount(bool[] cols,int left,int right,int top,int bottom,int bg,int threshold)
    {
        int ht=bottom-top;
        var runs=new List<Rectangle>();
        for(int x=left;x<right;x++)
        {
            if(!cols[x])continue;
            int start=x,min=bottom,max=top;
            do
            {
                for(int y=top;y<bottom;y++)if(Math.Abs(lum[y*w+x]-bg)>=threshold)
                {min=Math.Min(min,y);max=Math.Max(max,y);}
                x++;
            }while(x<right && cols[x]);
            runs.Add(Rectangle.FromLTRB(start,min,x,max+1));
        }
        int last=runs.Count-1;
        if(last<2)return right;
        var close=runs[last];
        if(close.Height<ht*.54)return right;
        for(int i=last-1;i>0 && i>=last-7;i--)
        {
            var open=runs[i];
            bool merged=open.Width>ht*.87;
            if(merged)
            {
                int width=Math.Max(2,(int)Math.Round(ht*.30));
                open=new Rectangle(open.Right-width,open.Top,width,open.Height);
            }
            if(right-open.Right>ht*4.8)break;
            if(open.Height<ht*.58 || !Bracket(open,true,bg,threshold))continue;
            // 字号较小时，数字末位和右括号的列投影会粘连。按左括号宽度还原。
            int closeWidth=Math.Min(open.Width,close.Width);
            int a=right-closeWidth;
            if(a-open.Right<ht*.27 || !Bracket(new Rectangle(a,open.Top,closeWidth,open.Height),false,bg,threshold))continue;
            bool numeric=true;
            for(int j=i+1;j<last;j++)
                if(runs[j].Height<ht*.42)numeric=false;
            // 无空格时左括号可能与群名接触，保留固定的左括号以免切掉末字。
            if(numeric)return merged?open.Right:runs[i-1].Right;
        }
        return right;
    }
    internal Rectangle Title(Point click)
    {
        if(lum==null || click.X<0 || click.Y<0 || click.X>=w || click.Y>=h)return Rectangle.Empty;
        int bg=Paper(click),peak=0;
        int l=Math.Max(0,click.X-U(12)),r=Math.Min(w,click.X+U(13));
        int t=Math.Max(0,click.Y-U(32)),b=Math.Min(h,click.Y+U(33));
        for(int y=Math.Max(0,click.Y-U(8));y<Math.Min(h,click.Y+U(9));y++)
        for(int x=l;x<r;x++)peak=Math.Max(peak,Math.Abs(lum[y*w+x]-bg));
        if(peak<40)return Rectangle.Empty;
        int threshold=Math.Max(32,peak*36/100);
        bool[] rows=new bool[h],cols=new bool[w];
        for(int x=l;x<r;x++)
        {
            int total=0;
            for(int y=t;y<b;y++)if(Math.Abs(lum[y*w+x]-bg)>=threshold)total++;
            if(total>(b-t)*.76)continue;
            for(int y=t;y<b;y++)if(Math.Abs(lum[y*w+x]-bg)>=threshold)rows[y]=true;
        }
        int top,bottom,left,right;
        if(!Extent(rows,click.Y,U(8),U(2),out top,out bottom) ||
            bottom-top<U(5) || bottom-top>U(39))return Rectangle.Empty;
        int span=bottom-top;
        for(int x=0;x<w;x++)
        {
            int before=Math.Max(0,top-U(3)),after=Math.Min(h-1,bottom+U(2));
            if(Math.Abs(bg-lum[before*w+x])>=threshold && Math.Abs(bg-lum[after*w+x])>=threshold)continue;
            for(int y=top;y<bottom;y++)if(Math.Abs(lum[y*w+x]-bg)>=threshold){cols[x]=true;break;}
        }
        int gap=Math.Max(U(5),span*43/100);
        if(!Extent(cols,click.X,U(12),gap,out left,out right))return Rectangle.Empty;
        right=WithoutCount(cols,left,right,top,bottom,bg,threshold);
        if(right-left<U(4) || right-left>U(1100))return Rectangle.Empty;
        // 重新统计整行的上下限。英文小写、数字与汉字点击处的高度可能不同。
        int upper=Math.Max(0,top-U(7)),lower=Math.Min(h,bottom+U(7));
        for(int y=upper;y<lower;y++)
        {
            rows[y]=false;
            for(int x=left;x<right;x++)
                if(Math.Abs(lum[y*w+x]-bg)>=threshold){rows[y]=true;break;}
        }
        if(!Extent(rows,(top+bottom)/2,span,U(2),out top,out bottom))return Rectangle.Empty;
        int x1=left,x2=right,y1=top,y2=bottom;
        while(x1>0 && x1>left-U(5) && !cols[x1-1])x1--;
        while(x2<w && x2<right+U(6) && !cols[x2])x2++;
        while(y1>0 && y1>top-U(4) && !rows[y1-1])y1--;
        while(y2<h && y2<bottom+U(4) && !rows[y2])y2++;
        Rectangle box=Rectangle.FromLTRB(x1,y1,x2,y2);
        if(box.Width<6 || box.Height<7 || box.Height>U(60))return Rectangle.Empty;
        byte[] pixels=new byte[checked(box.Width*box.Height*4)];
        try
        {
            for(int y=y1,i=0;y<y2;y++)for(int x=x1;x<x2;x++,i+=4)
                pixels[i]=pixels[i+1]=pixels[i+2]=lum[y*w+x];
            var key=TitleKey.Make(pixels,box.Width,box.Height);
            if(key==null)return Rectangle.Empty;
            key.Clear();return box;
        }
        finally{Array.Clear(pixels,0,pixels.Length);}
    }

    // 寻找贯穿内容区的连续垂直色阶，避免把零散头像、气泡边沿认成侧栏边界。
    private int Vertical(int x,int start,int end)
    {
        int up=0,down=0,n=0,sum=0,step=Math.Max(1,(end-start)/116);
        for(int y=start;y<end;y+=step)
        {
            int i=y*w+x,d=lum[i]-lum[i-1];
            if(d>=2)up++;else if(d<=-2)down++;
            sum+=d;n++;
        }
        return Math.Max(up,down)*100>=n*75?sum/n:0;
    }
    // 估计横向边界的覆盖度，要求分隔线或色阶同时延伸到两侧。
    private int Horizontal(int y,int left,int right)
    {
        int width=right-left,step=Math.Max(1,width/288),n=0;
        int first=right,last=left,up=0,down=0,peak=0;
        for(int x=left;x<right;x+=step)
        {
            int i=y*w+x,d=lum[i]-lum[i-w];
            n++;
            if(Math.Abs(d)<2)continue;
            if(d>0)up++;else down++;
            first=Math.Min(first,x);last=x;
            if(Math.Abs(d)>=7)peak++;
        }
        int cover=Math.Max(up,down);
        if(cover*100<n*63 || first>left+width/5 || last<right-width/5)return 0;
        return (cover*100+peak*5)/n;
    }
    private int Separator(int left,int right,int start,int end,bool upper)
    {
        int best=0,edge=-1;
        for(int y=Math.Max(start,1);y<Math.Min(h,end);y++)
        {
            int score=Horizontal(y,left,right);
            if(score==0)continue;
            int first=y;
            while(y+1<end && y+1<h && y-first<U(4))
            {
                int next=Horizontal(y+1,left,right);
                if(next==0)break;
                y++;score=Math.Max(score,next);
            }
            if(y>first)score+=8;
            if(score>best || (!upper && score==best)){best=score;edge=upper?Math.Min(y,first+1):first;}
        }
        return edge;
    }
    // 侧栏和聊天栏同色、无竖线时，检查上下两条水平边线是否给出相同的左右边界。
    private Rectangle SharedSpan(Rectangle title,int left,int right)
    {
        int mid=title.Left+title.Width/2;
        for(int y=title.Bottom;y<Math.Min(h-125,title.Bottom+U(105));y++)
        {
            int i=y*w+mid;
            int change=lum[i]-lum[i-w];
            if(Math.Abs(change)<2)continue;
            int x1=mid,x2=mid+1;
            while(x1>left && Math.Abs(lum[y*w+x1-1]-lum[(y-1)*w+x1-1]-change)<=1)x1--;
            while(x2<right && Math.Abs(lum[y*w+x2]-lum[(y-1)*w+x2]-change)<=1)x2++;
            if(x2-x1<230 || x1>title.Left || x2<title.Right)continue;
            int top=Separator(x1,x2,y,Math.Min(h-125,y+U(5)),true);
            if(top<0)continue;
            int bottom=Separator(x1,x2,Math.Max(top+125,top+(h-top)/3),h-U(28),false);
            if(bottom<0)continue;
            int j=bottom*w+mid;
            int lower=lum[j]-lum[j-w];
            if(Math.Abs(lower)<2)continue;
            int a=mid,b=mid+1;
            while(a>left && Math.Abs(lum[bottom*w+a-1]-lum[(bottom-1)*w+a-1]-lower)<=1)a--;
            while(b<right && Math.Abs(lum[bottom*w+b]-lum[(bottom-1)*w+b]-lower)<=1)b++;
            if(Math.Abs(a-x1)<=U(8) && Math.Abs(b-x2)<=U(8))
                return Rectangle.FromLTRB(x1,top,x2,bottom);
        }
        return Rectangle.Empty;
    }
    internal Rectangle Messages(Rectangle header)
    {
        if(lum==null || header.Width<5 || header.Height<7 || !new Rectangle(0,0,w,h).Contains(header) ||
            h-header.Bottom<125 || w<230)return Rectangle.Empty;
        int left=0,right=w,start=header.Top,end=h-(h-header.Bottom)/4;
        for(int x=header.Left;x>1;x--)
        {
            int v=Vertical(x,start,end);
            if(v==0)continue;
            int prev=Vertical(x-1,start,end);
            left=v*prev>0 && Math.Abs(prev)>Math.Abs(v)?x-1:x;
            break;
        }
        for(int x=Math.Max(header.Right,left+230);x<w;x++)
            if(Vertical(x,start,end)!=0){right=x;break;}
        if(right-left<230)return Rectangle.Empty;
        if(header.Left-left>U(85) || right==w)
        {
            Rectangle shared=SharedSpan(header,left,right);
            if(!shared.IsEmpty && (header.Left-left>U(85) || right-shared.Right>U(45)))return shared;
        }
        int top=Separator(left,right,header.Bottom,Math.Min(h-125,header.Bottom+U(105)),true);
        if(top<0)return Rectangle.Empty;
        int bottom=Separator(left,right,Math.Max(top+125,top+(h-top)/3),h-U(28),false);
        if(bottom-top<125)return Rectangle.Empty;
        return Rectangle.FromLTRB(left,top,right,bottom);
    }
}
