using System;
using System.Collections.Generic;
using System.Drawing;

internal enum Mood { Quiet, Dim, Hide }

// 画面始终锚定当前帧的实际命中，绝不把预测坐标画上去。单调时钟不依赖新帧。
internal sealed class CowStage
{
    internal const int Duration=10000, Impact=7800;
    internal Mood Mode {get;private set;}
    internal Size Size {get;private set;}
    internal AvatarHit Star {get;private set;}
    internal List<AvatarHit> Hits {get;private set;}
    internal int Time {get;private set;}
    internal int Tone {get;private set;}
    internal int Serial {get;private set;}
    internal int? FrameShift {get;private set;}
    internal bool Playing {get{return playing && Star!=null;}}
    private List<Avatar> samples,originals;
    private long begin,available;
    private int replayIndex;
    private bool playing;
    private ScrollHistory history;
    private long revision;
    private Anchor anchor;

    // 同一位成员可以有多条消息。全局滚动量决定去哪里找，正文的行指纹用于
    // 否决同一位置的新消息，或在快速跳动、重排后重新确认唯一的一条消息。
    private sealed class Anchor
    {
        internal readonly Avatar Member;
        internal int X,Y;
        internal bool Located;
        private readonly ulong[] lines;
        internal Anchor(Avatar member,AvatarHit h,ScrollHistory data)
        {
            Member=member;
            lines=new ulong[h.Height*2];
            Remember(h,data);
        }
        internal void Remember(AvatarHit h,ScrollHistory data)
        {
            X=h.X;Y=h.Y;Located=true;
            if(data==null)return;
            for(int i=0;i<lines.Length && (h.End<=h.Y || Y+i<h.End);i++)
                if(lines[i]==0)lines[i]=data.Line(Y+i);
        }
        // +1 有足够证据，0 正文尚不够长，-1 确实是其他正文。
        internal int Compare(AvatarHit h,ScrollHistory data)
        {
            if(data==null || h.Height*2!=lines.Length)return 0;
            int same=0,seen=0;
            for(int i=0;i<lines.Length && (h.End<=h.Y || h.Y+i<h.End);i++)
            {
                if(lines[i]==0)continue;
                ulong row=data.Line(h.Y+i);
                if(row==0 || row==1 && lines[i]==1)continue;
                if(lines[i]==row)same++;
                seen++;
            }
            if(same>=3 && same*3>=seen*2)return 1;
            return seen>=4 && same*3<seen ? -1 : 0;
        }
    }

    internal void Reset()
    {
        Mode=Mood.Quiet; Hits=null; Star=null; samples=originals=null;
        replayIndex=0; playing=false; available=0; Time=0;
        anchor=null;history=null;revision=0;FrameShift=null;
    }
    internal static int Shade(int pixel,int background)
    {
        if(((pixel^background)&0xffffff)==0)return background|unchecked((int)0xff000000);
        // 近似 sRGB 亮度。灰显保留明暗对比，略带冷色调。
        int luma=((pixel&255)*29+((pixel>>8)&255)*150+((pixel>>16)&255)*77)>>8;
        int v=41+((luma*187)>>8);
        return unchecked((int)0xff000000) | (v<<16) | ((v+5)<<8) | (v+8);
    }
    internal static int Ground(int bg,Mood mode)
    {
        // 覆盖色取本窗口实测底色。正文用独立的灰阶，避免整行染色。

        return bg|unchecked((int)0xff000000);
    }
    private Avatar Original(AvatarHit h)
    {
        int index=samples.IndexOf(h.Target);
        return index<0 || index>=originals.Count?null:originals[index];
    }
    private bool Full(AvatarHit h)
    {
        return h.Y>=0 && h.Y+h.Height<=Size.Height && h.X>=0 && h.X+h.Width<=Size.Width
            && Size.Width-h.X>=h.Width*2 && Size.Height>=72;
    }
    private AvatarHit Follow(int? shift,int resizeY)
    {
        bool projected=anchor.Located && shift.HasValue;
        if(projected)anchor.Y+=shift.Value;
        AvatarHit local=null,match=null;
        bool ambiguous=false;
        foreach(var h in Hits)
        {
            if(Original(h)!=anchor.Member || (h.Y+h.Height<=0 && h.End<=0) || h.Y>=Size.Height ||
                h.X<0 || h.X+h.Width>Size.Width || (!playing && !Full(h)))continue;
            bool near=Math.Abs(h.X-anchor.X)<=4 && (Math.Abs(h.Y-anchor.Y)<=3 ||
                (resizeY!=0 && Math.Abs(h.Y-anchor.Y-resizeY)<=3));
            if(projected && !near)continue;
            int evidence=anchor.Compare(h,history);
            if(evidence<0)continue;
            if(projected)return h;
            if(near && Star!=null)local=h;
            if(evidence>0)
            {
                if(match!=null)ambiguous=true;
                match=h;
            }
        }
        if(!projected)anchor.Located=false;
        if(ambiguous)return null;
        return match??local;
    }
    internal void Feed(long now,Mood mode,Size size,int bg,List<AvatarHit> hits,List<Avatar> scaled,List<Avatar> members,bool focused,ScrollHistory source=null)
    {
        if(mode==Mood.Quiet){Reset();return;}
        if(anchor!=null && !members.Contains(anchor.Member))Reset();
        int? shift=null;
        if(source!=null && source==history && size==Size)
        {
            if(source.Revision==revision)shift=0;
            else if(source.Revision==revision+1)shift=source.Shift;
        }
        int resizeY=size.Height-Size.Height;
        FrameShift=shift;
        history=source;revision=source==null?0:source.Revision;
        Mode=mode;Size=size;Tone=Ground(bg,mode);Hits=hits;samples=scaled;originals=members;
        if(anchor!=null)
        {
            AvatarHit next=Follow(shift,resizeY);
            if(next==null)
            {
                // 离屏立即停止绘制。已开始的这一次继续计时，滚回且证实是同一条
                // 时从当前进度接上；不能确认的其他消息不借用它的角色或声音。
                Star=null;
                if(!playing || history==null){anchor=null;playing=false;available=now+120;}
            }
            else
            {
                // 仅开场等待停稳。开场以后无论位移多大都不重置动作时间。
                if(!playing && (Star.Y!=next.Y || Star.X!=next.X))begin=now+120;
                Star=next;anchor.Remember(next,history);
            }
        }
        Advance(now,focused);
    }
    private void Begin(AvatarHit hit,long now,bool manual)
    {
        anchor=new Anchor(Original(hit),hit,history);
        Star=hit;begin=manual?now:now+120; Time=manual?0:-120; playing=manual;
        if(manual)Serial++;
    }
    internal bool Advance(long now,bool focused)
    {
        if(Mode==Mood.Quiet || Hits==null)return false;
        if(anchor!=null)
        {
            if(!playing && !focused){Star=null;anchor=null;return true;}
            if(now<begin)return false;
            if(now-begin>=Impact)anchor.Member.Celebrated=true;
            if(now-begin>=Duration)
            {
                Star=null;anchor=null;playing=false;available=now+360;return true;
            }
            int t=(int)(now-begin);
            if(playing && t/16==Time/16)return false;
            if(!playing)Serial++;
            playing=true;
            Time=t;return Star!=null;
        }
        if(!focused || now<available)return false;
        for(int i=Hits.Count-1;i>=0;i--)
        {
            var h=Hits[i];Avatar member=Original(h);
            if(member==null || member.Celebrated || !Full(h))continue;
            Begin(h,now,false);return true;
        }
        return false;
    }
    internal bool CanReplay
    {
        get
        {
            if(Mode!=Mood.Quiet && Hits!=null)
                foreach(var h in Hits)if(Full(h) && Original(h)!=null)return true;
            return false;
        }
    }
    internal bool Replay(long now)
    {
        if(Mode==Mood.Quiet || Hits==null)return false;
        for(int i=0;i<Hits.Count;i++)
        {
            replayIndex%=Hits.Count;
            AvatarHit h=Hits[Hits.Count-1-replayIndex++];
            if(!Full(h) || Original(h)==null)continue;
            Begin(h,now,true);return true;
        }
        return false;
    }
}
