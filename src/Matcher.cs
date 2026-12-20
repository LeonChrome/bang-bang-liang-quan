using System;
using System.Collections.Generic;

public sealed class Avatar
{
    public int X, Y, W, H;
    public byte[] Pixels;
    public string Note;
    public bool Imported;
    internal Matcher.Grid Geometry;
    internal long PassUntil;
    internal bool Celebrated; // 仅本次运行，不随名单保存。
}

public sealed class Band
{
    public int Start, End;
}

// 原始头像框和本条消息的底边，均为消息区坐标。顶部残片允许 Y < 0。
// 只在当前帧内筛重，发布后不再修改。Target 引用本次匹配使用的样本。
internal sealed class AvatarHit
{
    internal Avatar Target;
    internal int X,Y,Width,Height,End;
    internal double Error;
}

// 单帧识别，左右窄条均为原屏幕方向，BGRA 像素的 A 通道不参与比对。
public static class Matcher
{
    internal struct PointSample
    {
        public int Y, Strip, Icon;
    }

    // 只缓存相对偏移。图像始终取自传入的数组，无头像、屏幕或命中历史副本。
    internal sealed class Grid
    {
        public readonly int X, W, H, Stride;
        public readonly PointSample[] Rough, Fine;
        public readonly PointSample[] Blocks;
        public Grid(Avatar t, int w)
        {
            X=t.X; W=t.W; H=t.H; Stride=w;
            Rough=new PointSample[24];
            int n=Math.Min(23,Math.Min(W,H));
            Fine=new PointSample[n*n];
            for(int i=0;i<Rough.Length;i++)
            {
                // 先探测头像中间，再交错检查上、下边缘。允许上下截断。
                int x=(2*((i*7+3)%11)+1)*W/22, y=(2*((i*5+4)%8)+1)*H/16;
                Rough[i]=At(x,y);
            }
            for(int y=0;y<n;y++)
            for(int x=0;x<n;x++)
                Fine[y*n+x]=At((2*x+1)*W/(2*n),(2*y+1)*H/(2*n));
            // 同一头像在旧截图和本次聊天中可能使用不同的重采样方式。
            // 只对导入图建立 8×8 小块的采样位置，去掉最容易出现圆角的四个角。
            if(t.Imported)
            {
                Blocks=new PointSample[60*9];int next=0;
                for(int k=0;k<64;k++)
                {
                    int block=(k*29+27)%64,bx=block%8,by=block/8;
                    if((bx==0 || bx==7) && (by==0 || by==7))continue;
                    for(int j=0;j<3;j++)for(int i=0;i<3;i++)
                        Blocks[next++]=At((bx*6+2*i+1)*W/48,(by*6+2*j+1)*H/48);
                }
            }
        }
        private PointSample At(int x,int y)
        {
            return new PointSample { Y=y, Strip=4*(y*Stride+X+x), Icon=4*(y*W+x) };
        }
    }

    // 用两侧边距采样的分量中位数，对亮暗主题、少量噪点和头像边缘不敏感。
    [ThreadStatic] private static int[] histogram;
    private static int Median(int[] bins,int start,int middle)
    {
        int i=start;
        while(i<start+255 && (middle-=bins[i])>=0)i++;
        return i-start;
    }
    internal static int[] Background(byte[] left,byte[] right,int w,int h,Avatar t)
    {
        if(histogram==null) histogram=new int[768];
        int[] bins=histogram;
        int count=0;
        // 每侧取两列边距和一列内侧。高分辨率屏幕限制总采样次数。
        int step=4*w*Math.Max(3,h/210);
        for(int side=0;side<2;side++)
        {
            byte[] p=side==0?left:right;
            for(int k=0;k<3;k++)
            {
                int x=k==0?Math.Min(2,w-1):k==1?t.X/2:w-2;
                if(side==1)x=w-1-x;
                for(int i=x*4;i<4*w*h;i+=step)
                {
                    bins[p[i]]++; bins[256+p[i+1]]++; bins[512+p[i+2]]++; count++;
                }
            }
        }
        int[] bg={Median(bins,0,count/2),Median(bins,256,count/2),Median(bins,512,count/2)};
        Array.Clear(bins,0,bins.Length);
        return bg;
    }

    // 从高于背景的连续色块中找下一头像，所有目标共用一次行扫描。
    private static void Scan(byte[] p,int w,int h,Avatar t,int[] bg,double cx,List<int> rows,int margin=-1,int trim=0)
    {
        // 左侧被移出名单的头像仍然是下一条消息的起点。中间近似底色时，
        // 同时检测头像两边的图案，且不把气泡、边栏和滚动条当作头像。
        bool edges=margin>=0 && trim==0;
        int a=Math.Max(0,(int)Math.Round(cx-t.W*.32));
        int b=Math.Min(w-trim,(int)Math.Round(cx+t.W*.32));
        if(b-a<t.W*.35)return;
        // 浅色头像可能只有中间的小图案。仅对标定的中心列放宽横向门槛，
        // 偏移的两条辅助扫描仍需要足够宽的连续图像。
        int step=Math.Max(1,(b-a)/14), need=(int)Math.Ceiling((b-a)*(margin>=0?.24:.38)/step);
        int weak=(int)Math.Ceiling((b-a)*.63/step),gap=Math.Max(1,(int)Math.Round(t.H*.09));
        int start=-1,last=-1,count=0;
        for(int y=0;y<=h;y++)
        {
            int active=0;
            if(y<h)
            {
                int stop=4*(y*w+b),faint=0;
                for(int i=4*(y*w+a);i<stop;i+=4*step)
                {
                    if((uint)(p[i]-bg[0]+9)>18 || (uint)(p[i+1]-bg[1]+9)>18 ||
                       (uint)(p[i+2]-bg[2]+9)>18)active++;
                    if(margin>=0 && ((uint)(p[i]-bg[0]+4)>8 || (uint)(p[i+1]-bg[1]+4)>8 ||
                       (uint)(p[i+2]-bg[2]+4)>8))faint++;
                    if(active>=need)break;
                }
                // 淡色头像可只比底色深 5 到 9 级。要求中心列大部连续变化，
                // 且边缘仍接近底色，以免把整行背景渐变当头像。
                if(active<need && faint>=weak)
                {
                    int i=4*(y*w+margin);
                    if(Math.Abs(p[i]-bg[0])+Math.Abs(p[i+1]-bg[1])+Math.Abs(p[i+2]-bg[2])<=9)
                        active=need;
                }
                if(active<need && edges)
                {
                    int both=0,side=Math.Max(2,t.W/6);
                    int offset=4*(y*w+t.X);
                    for(int k=1;k<=side;k++)
                    {
                        int i=offset+4*k,j=offset+4*(t.W-1-k);
                        if(Math.Abs(p[i]-bg[0])+Math.Abs(p[i+1]-bg[1])+Math.Abs(p[i+2]-bg[2])>30 &&
                           Math.Abs(p[j]-bg[0])+Math.Abs(p[j+1]-bg[1])+Math.Abs(p[j+2]-bg[2])>30 &&
                           ++both>=(side+2)/3){active=need;break;}
                    }
                }
            }
            if(active>=need)
            {
                if(start<0)start=y;
                last=y; count++;
            }
            else if(start>=0 && (y==h || y-last>gap || last-start+1>=t.H*.9))
            {
                int size=last-start+1;
                bool clipped=start<3 || last>=h-3;
                // 窗口底部刚进入的头像仅用作上一条消息的边界，不凭这一行认人。
                bool entering=last==h-1 && margin>=0 && t.X>=2;
                if(entering)
                {
                    int i=4*(last*w+margin);
                    entering=Math.Abs(p[i]-bg[0])+Math.Abs(p[i+1]-bg[1])+Math.Abs(p[i+2]-bg[2])<=27;
                }
                double needHeight=entering?1:clipped?Math.Max(5,Math.Ceiling(t.H*.12)):t.H*.48;
                if(size>=needHeight && size<=t.H*1.55 && count>=size*.68)rows.Add(start);
                start=-1; count=0;
            }
        }
    }

    // 边界上的半个头像也按实际可见位置返回。左右两列共用一套行坐标。
    internal static List<int> AvatarRows(byte[] left,byte[] right,int width,int height,Avatar layout)
    {
        if(layout==null || layout.X<0 || layout.W<5 || layout.H<5 || width<5 || height<1 ||
           layout.X>width-layout.W || left==null || right==null ||
           left.Length<4L*width*height || right.Length<4L*width*height)return new List<int>();
        return Rows(left,right,width,height,layout,Background(left,right,width,height,layout));
    }

    private static List<int> Rows(byte[] left,byte[] right,int w,int h,Avatar t,int[] bg)
    {
        var rows=new List<int>(24);
        Scan(left,w,h,t,bg,t.X+t.W*.5,rows,t.X/2);
        // 窄侧边距下最右的辅助探针可能完全落在滚动条上。即使滑块高度
        // 和头像相同，也不准它把一条消息从中间截断。
        int trim=(int)Math.Ceiling(t.W*.34);
        Scan(right,w,h,t,bg,w-t.X-t.W*.5,rows,w-1-t.X/2,trim);
        Scan(right,w,h,t,bg,w-t.X-t.W*.1,rows,-1,trim);
        Scan(right,w,h,t,bg,w-t.X-t.W*.9,rows,-1,trim);
        rows.Sort();
        int n=0;
        for(int i=0;i<rows.Count;i++)
            if(n==0 || rows[i]-rows[n-1]>t.H*.55)rows[n++]=rows[i];
        if(rows.Count>n)rows.RemoveRange(n,rows.Count-n);
        return rows;
    }

    // 普通头像刚进入视口时逐渐留出上边距，避免只滚动 1px 就跳过整段边距。
    internal static int BeforeRow(int row,int height,int iconHeight)
    {
        return row-Math.Min(Math.Max(0,height-row),(int)Math.Ceiling(iconHeight*.13));
    }

    // 当分散的探测点明显不同，跳过后续数百个采样点。
    private static bool Possible(byte[] p,byte[] icon,int offset,int y,int h,PointSample[] points,int[] bg)
    {
        int bad=0;
        bool visible=false;
        for(int k=0;k<points.Length;k++)
        {
            if((uint)(points[k].Y+y)>=(uint)h)continue;
            int i=offset+points[k].Strip,j=points[k].Icon;
            if((uint)(p[i]-icon[j]+54)>108 || (uint)(p[i+1]-icon[j+1]+54)>108 ||
               (uint)(p[i+2]-icon[j+2]+54)>108)
                if(++bad>2)return false;
            if(!visible && ((uint)(p[i]-bg[0]+4)>8 || (uint)(p[i+1]-bg[1]+4)>8 ||
                (uint)(p[i+2]-bg[2]+4)>8))visible=true;
        }
        return visible;
    }

    // 在总误差中扣除统一的亮度变化，限制残差与局部大偏差，防止近似头像误命中。
    private static double Score(byte[] p,byte[] icon,int offset,int y,int h,PointSample[] points,int[] bg)
    {
        int sum=0,squares=0,n=0,bad=0,contrast=0,absolute=0;
        int blue=0,green=0,red=0,energy=0;
        for(int k=0;k<points.Length;k++)
        {
            if((uint)(points[k].Y+y)>=(uint)h)continue;
            int i=offset+points[k].Strip,j=points[k].Icon;
            int b=p[i]-icon[j],g=p[i+1]-icon[j+1],r=p[i+2]-icon[j+2];
            if((uint)(b+38)>76 || (uint)(g+38)>76 || (uint)(r+38)>76)bad++;
            sum+=b+g+r; squares+=b*b+g*g+r*r;
            absolute+=Math.Abs(b)+Math.Abs(g)+Math.Abs(r);
            blue+=p[i]; green+=p[i+1]; red+=p[i+2];
            energy+=p[i]*p[i]+p[i+1]*p[i+1]+p[i+2]*p[i+2];
            contrast+=Math.Abs(p[i]-bg[0])+Math.Abs(p[i+1]-bg[1])+Math.Abs(p[i+2]-bg[2]);
            n+=3;
        }
        if(n==0 || contrast<n*5 || Math.Abs(sum)>n*26)return -1;
        double bias=(double)sum/n;
        double residual=(double)squares/n-bias*bias;
        bool edge=n<points.Length;
        double texture=((double)energy-3.0*((long)blue*blue+(long)green*green+(long)red*red)/n)/n;
        // 很短的残片必须有辨识度。相同的纯色边缘不能说明来自同一头像。
        if(edge && (n<36 || texture<64))return -1;
        if(residual<=72 && bad*180<=n)return residual+bias*bias*.035;
        // DPI 插值带来的误差一般分散，局部图案不同造成的误差则较集中。
        if(residual>225 || bad*21>n || residual>texture*.19 ||
           absolute<n*(Math.Abs(bias)+.48*Math.Sqrt(residual)))return -1;
        return residual+bias*bias*.035;
    }

    // 只在完整头像候选行上进行二次比对。低纹理、局部明显不同或误差过大时放弃。
    private static double ImportedScore(byte[] p,byte[] icon,int offset,PointSample[] blocks)
    {
        int sq=0,absolute=0,blue=0,green=0,red=0,energy=0,large=0;
        int rawEnergy=0,rawB=0,rawG=0,rawR=0;
        for(int start=0;start<blocks.Length;start+=9)
        {
            int b=0,g=0,r=0,ib=0,ig=0,ir=0;
            for(int k=start;k<start+9;k++)
            {
                int i=offset+blocks[k].Strip,j=blocks[k].Icon;
                rawEnergy+=p[i]*p[i]+p[i+1]*p[i+1]+p[i+2]*p[i+2];
                b+=p[i];g+=p[i+1];r+=p[i+2];ib+=icon[j];ig+=icon[j+1];ir+=icon[j+2];
            }
            rawB+=b;rawG+=g;rawR+=r;
            b=(b+4)/9;g=(g+4)/9;r=(r+4)/9;
            blue+=b;green+=g;red+=r;energy+=b*b+g*g+r*r;
            b-=(ib+4)/9;g-=(ig+4)/9;r-=(ir+4)/9;
            int err=b*b+g*g+r*r;
            if(err>14500 || (err>4800 && ++large>3))return -1;
            sq+=err;absolute+=Math.Abs(b)+Math.Abs(g)+Math.Abs(r);
            if(sq>180*240 || absolute>180*10)return -1;
        }
        double variation=energy-(blue*blue+green*green+red*red)/60.0;
        // 降采样后主要细节消失时只接受原先的逐像素匹配，避免相似纹理误判。
        double raw=rawEnergy-((double)rawB*rawB+(double)rawG*rawG+(double)rawR*rawR)/540.0;
        if(variation<180*100 || variation*9<raw*.23 || sq>variation*.24)return -1;
        return 300+sq/180.0; // 精确像素匹配优先。
    }

    // 用运行时同一套评分判断剩余样本是否也能命中刚移除的图，只作提示，不连带删除。
    internal static bool AlsoMatches(Avatar sample,Avatar image)
    {
        var t=new Avatar{W=sample.W,H=sample.H,Imported=sample.Imported};
        var grid=new Grid(t,t.W);
        var dark=new int[3];var light=new[]{255,255,255};
        if((Possible(image.Pixels,sample.Pixels,0,0,t.H,grid.Rough,dark) ||
            Possible(image.Pixels,sample.Pixels,0,0,t.H,grid.Rough,light)) &&
            (Score(image.Pixels,sample.Pixels,0,0,t.H,grid.Fine,dark)>=0 ||
            Score(image.Pixels,sample.Pixels,0,0,t.H,grid.Fine,light)>=0))return true;
        return grid.Blocks!=null && ImportedScore(image.Pixels,sample.Pixels,0,grid.Blocks)>=0;
    }
    // 兼容旧接口，topGuard 不再产生与实际头像无关的遮罩。
    public static List<Band> Find(byte[] left,byte[] right,int width,int height,
                                  List<Avatar> targets,bool topGuard)
    {
        List<int> rows;int[] bg;
        return Match(left,right,width,height,targets,null,out rows,out bg);
    }

    internal static List<Band> FindDetailed(byte[] left,byte[] right,int width,int height,
                                           List<Avatar> targets,out List<AvatarHit> hits)
    {
        List<int> rows;int[] bg;
        return FindDetailed(left,right,width,height,targets,out hits,out rows,out bg);
    }

    internal static List<Band> FindDetailed(byte[] left,byte[] right,int width,int height,
                                           List<Avatar> targets,out List<AvatarHit> hits,
                                           out List<int> rows,out int[] bg)
    {
        hits=new List<AvatarHit>();
        return Match(left,right,width,height,targets,hits,out rows,out bg);
    }

    // 同一个头像可能在名单中有原图和缩放图。保留误差较小的一份。
    // 判断依据是头像框的重叠，不是相邻遮挡带是否相接。
    private static void CompactHits(List<AvatarHit> hits)
    {
        int used=0;
        for(int i=0;i<hits.Count;i++)
        {
            AvatarHit hit=hits[i];
            int n=0;
            for(;n<used;n++)
            {
                AvatarHit prev=hits[n];
                int dy=Math.Min(hit.Y+hit.Height,prev.Y+prev.Height)-Math.Max(hit.Y,prev.Y);
                if(dy*2<=Math.Min(hit.Height,prev.Height))continue;
                int dx=Math.Min(hit.X+hit.Width,prev.X+prev.Width)-Math.Max(hit.X,prev.X);
                if(dx*2<=Math.Min(hit.Width,prev.Width))continue;
                if(hit.Error<prev.Error)hits[n]=hit;
                break;
            }
            if(n==used)hits[used++]=hit;
        }
        if(used<hits.Count)hits.RemoveRange(used,hits.Count-used);
        if(used>1)hits.Sort((a,b)=>a.Y.CompareTo(b.Y));
    }

    // 先合并登记头像的位置与普通头像的候选行，再统一计算各条消息的独立下沿。
    // 匹配可以命中不满足通用色块阈值的头像，不能只用通用扫描的结果分段。
    private static void Boundaries(List<AvatarHit> hits,List<int> rows,int height,List<Band> bands)
    {
        if(hits.Count==0)return;
        int used=0,index=0;
        for(int i=0;i<rows.Count;i++)
        {
            int r=rows[i];
            while(index<hits.Count && hits[index].Y+hits[index].Height<=r)index++;
            if(index<hits.Count)
            {
                var hit=hits[index];
                // 头像内的小图案或靠近顶部的误检不能与已确认的头像重复分行。
                if(r>=hit.Y || (r>0 && hit.Y-r<=hit.Height*.46))continue;
            }
            rows[used++]=r;
        }
        if(rows.Count>used)rows.RemoveRange(used,rows.Count-used);
        foreach(var hit in hits)rows.Add(Math.Max(0,hit.Y));
        rows.Sort();
        int cursor=0;AvatarHit prior=null;
        foreach(var hit in hits)
        {
            int y=hit.Y,d=hit.Height,visible=Math.Max(5,(int)Math.Ceiling(d*.12));
            while(cursor<rows.Count && rows[cursor]<=Math.Max(0,y))cursor++;
            // 刚能认出底部目标时先盖住可见头像，再随滚动展开上边距。
            int pad=Math.Min((int)Math.Ceiling(d*.29),Math.Max(0,height-y-visible));
            int start=Math.Max(0,y-pad),end=height;
            if(cursor>=2)
            {
                int previous=rows[cursor-2];
                if(prior!=null && Math.Max(0,prior.Y)==previous)
                {
                    // 紧接上一条命中时，即使新头像在下沿刚被认出、上边距尚未展开，
                    // 两条遮挡带也要接上。保留各自的 End 供动效独立裁切。
                    start=Math.Min(start,prior.End);
                }
                else start=Math.Max(start,Math.Min(y,previous+d));
            }
            if(cursor<rows.Count)
            {
                int next=rows[cursor];
                // 两条头像几乎相贴时只用真实空隙做留白，不能裁掉已命中的头像。
                end=Math.Min(next,Math.Max(y+d,BeforeRow(next,height,d)));
            }
            hit.End=end;prior=hit;
            if(start<end)bands.Add(new Band{Start=start,End=end});
        }
    }

    private static List<Band> Match(byte[] left,byte[] right,int width,int height,
                                    List<Avatar> targets,List<AvatarHit> hits,out List<int> rows,out int[] bg)
    {
        var result=new List<Band>();
        bg=null;rows=null;
        long length=4L*width*height;
        if(width<5 || height<=0 || left==null || right==null || targets==null ||
           left.Length<length || right.Length<length){rows=new List<int>();return result;}
        if(hits==null)hits=new List<AvatarHit>();
        foreach(Avatar t in targets)
        {
            if(t==null || t.Pixels==null || t.W<5 || t.H<5 || t.X<0 ||
               t.X>width-t.W || t.Pixels.Length!=4L*t.W*t.H)continue;
            if(bg==null)
            {
                bg=Background(left,right,width,height,t);
                rows=Rows(left,right,width,height,t,bg);
            }
            Grid grid=t.Geometry;
            if(grid==null || grid.X!=t.X || grid.W!=t.W || grid.H!=t.H || grid.Stride!=width)
                t.Geometry=grid=new Grid(t,width);
            int visible=Math.Max(5,(int)Math.Ceiling(t.H*.12));
            int lastY=0,stop=height-visible,cursor=0,radius=Math.Max(4,t.H/6);
            double best=-1;
            for(int y=visible-t.H;y<=stop;y++)
            {
                // 每行都查标定位置；在检测出的头像附近额外纠正左右 4 像素。
                while(cursor<rows.Count && rows[cursor]<y-radius)cursor++;
                bool near=cursor<rows.Count && rows[cursor]<=Math.Max(3,y+radius);
                int offset=4*y*width,bestDx=0;
                double error=-1;
                for(int k=0;k<=(near?8:0);k++)
                {
                    int dx=(k%2==0?k/2:-(k+1)/2);
                    if(t.X+dx<0 || t.X+dx+t.W>width)continue;
                    int index=offset+4*dx;
                    if(!Possible(left,t.Pixels,index,y,height,grid.Rough,bg))continue;
                    double score=Score(left,t.Pixels,index,y,height,grid.Fine,bg);
                    if(score>=0 && (error<0 || score<error)){error=score;bestDx=dx;}
                    if(error==0)break;
                }
                if(error<0 && grid.Blocks!=null && y>=0 && y<=height-t.H &&
                   cursor<rows.Count && rows[cursor]==y)
                {
                    for(int k=0;k<=8;k++)
                    {
                        int dx=(k%2==0?k/2:-(k+1)/2);
                        if(t.X+dx<0 || t.X+dx+t.W>width)continue;
                        double score=ImportedScore(left,t.Pixels,offset+4*dx,grid.Blocks);
                        if(score>=0 && (error<0 || score<error)){error=score;bestDx=dx;}
                    }
                }
                if(error<0)continue;
                if(best>=0 && y-lastY<t.H*.85)
                {
                    if(error>=best)continue;
                    hits.RemoveAt(hits.Count-1);
                }
                lastY=y; best=error;
                hits.Add(new AvatarHit{Target=t,X=t.X+bestDx,Y=y,Width=t.W,Height=t.H,Error=error});
            }
        }
        if(rows==null)rows=new List<int>();
        if(hits.Count>1)CompactHits(hits);
        Boundaries(hits,rows,height,result);
        if(result.Count<2)return result;
        result.Sort((a,b)=>a.Start.CompareTo(b.Start));
        int used=1;
        for(int i=1;i<result.Count;i++)
        {
            Band last=result[used-1],next=result[i];
            if(next.Start<=last.End)last.End=Math.Max(last.End,next.End);
            else result[used++]=next;
        }
        if(used<result.Count)result.RemoveRange(used,result.Count-used);
        return result;
    }
}
