using System;
using System.Collections.Generic;

// 只平滑同一帧仍有匹配的边缘，避免上一条消息的灰块追着滚动。
internal sealed class Stability
{
    private List<Band> last;
    public void Clear(){last=null;}
    public List<Band> Apply(List<Band> current)
    {
        if(current.Count==0) { Clear(); return current; }
        if(last!=null && current.Count==last.Count)
        {
            for(int i=0;i<current.Count;i++)
            {
                Band a=last[i],b=current[i];
                // 仅在原位置有不超过 2 像素的收缩时保持边缘。任何真实位移直接跟随。
                if(b.Start>a.Start && b.Start-a.Start<=2 && b.End<a.End && a.End-b.End<=2)
                { b.Start=a.Start; b.End=a.End; }
            }
        }
        last=current; return current;
    }
}

// 只有头像列像素发生变化才重新查找，空结果与命中结果都可以复用。
internal sealed class FrameFilter
{
    private byte[] a,b;
    private List<Band> previous;
    private readonly Stability motion=new Stability();
    private readonly List<Avatar> samples=new List<Avatar>();
    private List<AvatarHit> hits=new List<AvatarHit>();
    private List<int> rows;
    internal List<int> Rows { get{return rows;} }
    internal List<AvatarHit> Hits {get{return hits;}}
    public bool Changed {get;private set;}
    public int Color {get;private set;}
    private bool SameTargets(List<Avatar> members)
    {
        if(members.Count!=samples.Count)return false;
        for(int i=0;i<members.Count;i++)if(members[i]!=samples[i])return false;
        return true;
    }
    public List<Band> Filter(byte[] left,byte[] right,int w,int h,List<Avatar> members)
    {
        bool reset=previous==null || a.Length!=left.Length || b.Length!=right.Length || !SameTargets(members);
        Changed=reset || !PixelBytes.Equal(a,left) || !PixelBytes.Equal(b,right);
        if(!Changed)return previous;
        if(reset)
        {
            Clear(); a=new byte[left.Length]; b=new byte[right.Length];
            samples.AddRange(members);
        }
        Buffer.BlockCopy(left,0,a,0,a.Length); Buffer.BlockCopy(right,0,b,0,b.Length);
        int[] bg;
        previous=motion.Apply(Matcher.FindDetailed(left,right,w,h,members,out hits,out rows,out bg));
        // 无命中时同样记住底色，窗口拉宽等待期间不能补出一段黑边。
        if(bg!=null)
        {
            int color=unchecked((int)0xff000000) | bg[0] | (bg[1]<<8) | (bg[2]<<16);
            if(Color==0 || Math.Abs((Color&255)-bg[0])+Math.Abs(((Color>>8)&255)-bg[1])+Math.Abs(((Color>>16)&255)-bg[2])>14)
                Color=color;
        }
        return previous;
    }
    public void Clear()
    {
        if(a!=null){Array.Clear(a,0,a.Length);Array.Clear(b,0,b.Length);}
        samples.Clear();hits=new List<AvatarHit>();
        a=b=null;rows=null;previous=null;motion.Clear();Color=0;
    }
}
