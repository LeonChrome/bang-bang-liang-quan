using System;
using System.Collections.Generic;
using System.Drawing;

// 只保留遮挡区域内的正文行散列、行范围及名单命中位置，不保存原始帧。
internal sealed class Continuation
{
    private ulong[] previous,current;
    private int[] votes;
    private readonly Dictionary<ulong,int> index=new Dictionary<ulong,int>();
    private readonly List<Band> saved=new List<Band>();
    private Rectangle prior;
    private int edge;
    private List<AvatarHit> priorHits;
    private AvatarHit carried;
    private int iconHeight;

    public void Clear()
    {
        if(previous!=null)
        {
            Array.Clear(previous,0,previous.Length);
            Array.Clear(current,0,current.Length);
            Array.Clear(votes,0,votes.Length);
        }
        previous=current=null; votes=null;
        saved.Clear(); index.Clear(); prior=Rectangle.Empty;
        priorHits=null;carried=null;iconHeight=0;
    }

    // 两侧头像列、透明度、纯背景与只有气泡左右边缘的行均不作为证据。
    private static ulong Row(byte[] data,int start,int width)
    {
        ulong hash=14695981039346656037UL;
        int changes=0,last=0,step=Math.Max(1,width/420);
        for(int x=0;x<width;x+=step)
        {
            int i=start+4*x;
            int color=data[i]+(data[i+1]<<8)+(data[i+2]<<16);
            int light=data[i]+2*data[i+1]+data[i+2];
            if(x!=0 && Math.Abs(light-last)>56) changes++;
            last=light;
            hash=unchecked((hash^(uint)color)*1099511628211UL);
        }
        return changes>=4 ? hash : 0;
    }

    // 头像与正文使用同一个已验证的位移。只跟踪上一帧已经确认的目标，
    // 不把低纹理残片单独当作名单命中，也不由此触发新动画。
    private AvatarHit ShiftedHit(int delta)
    {
        AvatarHit a=carried;
        if(priorHits!=null)foreach(var hit in priorHits)
            if(hit.Y<=delta && (a==null || hit.Y>a.Y))a=hit;
        if(a==null || a.Y>delta)return null;
        if(delta==0)return a;
        return new AvatarHit{Target=a.Target,X=a.X,Y=a.Y-delta,Width=a.Width,Height=a.Height};
    }
    private static bool EdgeAgrees(AvatarHit a,byte[] frame,int stride,Rectangle area,int sideWidth)
    {
        if(a==null || a.Y>=0 || a.X<0 || a.Width<5 || a.X+a.Width>sideWidth ||
            a.Target==null || a.Target.Pixels==null || a.Width!=a.Target.W || a.Height!=a.Target.H ||
            a.Target.Pixels.Length!=4L*a.Width*a.Height)return false;
        int visible=a.Height+a.Y,below=visible+Math.Max(2,a.Height/10);
        if(visible<5 || below>=area.Height)return false;
        int n=0,bad=0,clear=0,columns=0;
        int line=4*(stride*(area.Y+below)+area.X);
        for(int x=a.Width/6;x<a.Width-a.Width/6;x+=Math.Max(1,a.Width/16))
        {
            // 预测的下边缘之后应回到底色，避免把另一个同色但更高的头像误认作残片。
            int p=line+4*(a.X+x),q=line+4*(a.X/2);
            if(Math.Abs(frame[p]-frame[q])+Math.Abs(frame[p+1]-frame[q+1])+Math.Abs(frame[p+2]-frame[q+2])<=42)clear++;
            columns++;
            for(int y=0;y<visible;y++)
            {
                int i=4*(stride*(area.Y+y)+area.X+a.X+x),j=4*((y-a.Y)*a.Width+x);
                for(int c=0;c<3;c++)if(Math.Abs(frame[i+c]-a.Target.Pixels[j+c])>34)bad++;
                n+=3;
            }
        }
        return clear*3>=columns*2 && bad*12<=n;
    }

    private int ContinuedEnd(int stop,out int shift)
    {
        shift=0;
        int h=previous.Length;
        if(stop<4 || saved.Count==0) return 0;
        // 重复出现的纹理不能提供可靠的位移。至少三种不同的行应给出同一位移。
        Array.Clear(votes,0,votes.Length);
        for(int y=0;y<stop;y++)
        {
            int old;
            if(current[y]!=0 && index.TryGetValue(current[y],out old) && old>=0)
                votes[h+old-y]++;
        }
        int best=2,answer=0;
        for(int i=1;i<votes.Length;i++)
        {
            if(votes[i]<best) continue;
            int delta=i-h;
            foreach(Band source in saved)
            {
                if(source.Start>0 && source.Start>delta || source.End<=delta) continue;
                int end=source.End==h ? stop : Math.Min(stop,source.End-delta);
                int pad=(int)Math.Ceiling(iconHeight*.13);
                if(delta<0 && stop>h-2*pad && stop-end<=pad)end=stop;
                int begin=Math.Max(0,source.Start-delta),limit=Math.Min(end,h-delta);
                // 很短的重叠只能证明重叠部分，不能由几行重复的字或表情推断整屏。
                bool extending=end-limit>8;
                if(extending && limit-begin<Math.Min(24,Math.Max(8,h/8)))continue;
                int matches=0,total=0,unique=0;
                for(int y=begin;y<limit;y++)
                {
                    ulong a=previous[y+delta],b=current[y];
                    if(a==0 && b==0) continue;
                    total++;
                    if(a==b)
                    {
                        matches++;
                        if(index[a]>=0) unique++;
                    }
                }
                // 反查整个重叠区，防止一条重复的短语误遮新的正文。
                if(unique<best || matches*4<total*3 || extending && unique<6) continue;
                if(unique==best) answer=0;
                else { best=unique; answer=end; shift=delta; }
            }
        }
        return answer;
    }

    public List<Band> Protect(byte[] frame,int stride,Rectangle area,int sideWidth,
                              List<Band> direct,List<int> avatarRows,List<AvatarHit> hits=null)
    {
        int h=area.Height;
        var result=new List<Band>();
        if(direct!=null) foreach(Band b in direct)
            if(b!=null && b.Start<b.End && b.Start<h && b.End>0)
                result.Add(new Band {Start=Math.Max(0,b.Start),End=Math.Min(h,b.End)});
        if(frame==null || stride<=0 || area.X<0 || area.Y<0 || h<1 || sideWidth<0 ||
           area.Width<=2L*sideWidth || area.Width>stride-area.X || (long)area.Y+h>frame.Length/4/stride)
        { Clear(); return result; }
        if(prior!=area || edge!=sideWidth)
        {
            Clear(); prior=area; edge=sideWidth;
            previous=new ulong[h]; current=new ulong[h]; votes=new int[2*h];
        }
        if(hits!=null && hits.Count!=0)iconHeight=hits[0].Height;
        int stop=h;
        bool verifyTop=false;
        if(avatarRows!=null) foreach(int y in avatarRows) if(y>=0 && y<h)
        {
            if(y==0 && (carried!=null || priorHits!=null && priorHits.Count!=0))verifyTop=true;
            else stop=Math.Min(stop,Math.Max(0,Matcher.BeforeRow(y,h,iconHeight)));
        }
        if(index.Count<3) stop=0;
        foreach(Band b in result) stop=Math.Min(stop,b.Start);
        int width=area.Width-2*sideWidth;
        int pos=4*(area.Y*stride+area.X+sideWidth);
        for(int y=0;y<stop;y++) current[y]=Row(frame,pos+y*stride*4,width);
        int delta;
        int end=ContinuedEnd(stop,out delta);
        AvatarHit projected=end>0?ShiftedHit(delta):null;
        if(verifyTop && !EdgeAgrees(projected,frame,stride,area,sideWidth))end=0;
        priorHits=hits;
        carried=end>0?projected:null;
        if(end>0) result.Add(new Band {Start=0,End=end});
        result.Sort((a,b)=>a.Start.CompareTo(b.Start));
        int count=0;
        for(int i=0;i<result.Count;i++)
        {
            Band b=result[i];
            if(count>0 && result[count-1].End>=b.Start)
                result[count-1].End=Math.Max(result[count-1].End,b.End);
            else result[count++]=b;
        }
        if(result.Count>count)result.RemoveRange(count,result.Count-count);
        index.Clear(); saved.Clear();
        Array.Clear(previous,0,h);
        foreach(Band b in result)
        {
            saved.Add(new Band {Start=b.Start,End=b.End});
            for(int y=b.Start;y<b.End;y++)
            {
                ulong k=y<stop?current[y]:Row(frame,pos+y*stride*4,width);
                if(k==0) continue;
                previous[y]=k;
                index[k]=index.ContainsKey(k)?-1:y;
            }
        }
        Array.Clear(current,0,h);
        return result;
    }
}
