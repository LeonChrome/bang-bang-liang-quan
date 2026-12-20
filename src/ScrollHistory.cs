using System;
using System.Collections.Generic;
using System.Drawing;

// 快速回滚时，长消息的尾巴可能先于头像重新进入顶部。
// 每窗口只在内存保留至多三屏的单向行指纹、遮挡标记，不保留离屏画面。
// 只有整页确实发生了垂直平移，且重新出现的内容逐行吻合，才恢复那一小段。
internal sealed class ScrollHistory
{
    private struct Entry
    {
        public ulong Hash;
        public bool Hidden;
        public AvatarHit Icon;
        public int IconLine;
        public AvatarHit Message;
        public int MessageLine;
    }
    private Entry[] span;
    private ulong[] current;
    private int[] votes;
    private int origin,sideWidth;
    private Rectangle prior;
    private readonly Dictionary<ulong,int> lookup=new Dictionary<ulong,int>();
    private bool ready;
    internal List<AvatarHit> Visible {get;private set;}
    // Shift 是屏幕坐标系中的位移，向下为正。空值表示无充分证据，不等同于静止。
    // 同一帧可能因切换模式被再次提交。Revision 使动画只消费一次位移。
    internal int? Shift {get;private set;}
    internal long Revision {get;private set;}
    private ulong[] lines;
    internal ulong Line(int y){return lines==null || y<0 || y>=lines.Length ? 0 : lines[y];}
    internal void Clear()
    {
        if(span!=null)
        {
            Array.Clear(span,0,span.Length);
            Array.Clear(current,0,current.Length);
        }
        if(lines!=null)Array.Clear(lines,0,lines.Length);
        lookup.Clear();ready=false;Visible=null;Shift=null;
    }
    // 仅取头像右边一小段正文的边缘分布。窗口右边界移动不影响这段指纹。
    // 忽略空白、纯色气泡及只有边框的行，不保存聊天图像。
    private void Measure(byte[] frame,int stride,Rectangle area)
    {
        if(lines==null || lines.Length!=area.Height)lines=new ulong[area.Height];
        else Array.Clear(lines,0,lines.Length);
        if(Visible==null)return;
        foreach(var hit in Visible)
        {
            int x=Math.Max(0,hit.X+hit.Width);
            int length=Math.Min(3*hit.Width,area.Width-x-10);
            if(length<12)continue;
            int start=Math.Max(0,hit.Y+hit.Height*2/5);
            int end=Math.Min(area.Height,hit.Y+2*hit.Height);
            if(hit.End>hit.Y)end=Math.Min(end,hit.End);
            for(int y=start;y<end;y++)
            {
                int at=4*((y+area.Y)*stride+area.X+x);
                int last=0,edges=0;
                ulong hash=14695981039346656037UL;
                for(int j=0;j<length;j+=2,at+=8)
                {
                    int light=frame[at]+(frame[at+1]<<1)+frame[at+2];
                    int change=light-last;last=light;
                    if(j==0 || Math.Abs(change)<150)continue;
                    edges++;
                    hash=unchecked((hash^(uint)(j+(change>0?1:0)))*1099511628211UL);
                }
                // 0 表示不可见，1 表示确实读到了一行空白。空白不提供正面证据。
                lines[y]=edges>=3?hash:1;
            }
        }
    }
    private static ulong Fingerprint(byte[] frame,int at,int width,int side)
    {
        ulong hash=14695981039346656037UL;
        int step=4*Math.Max(1,(width-12)/128);
        int end=at+4*(width-Math.Min(width/6,Math.Max(14,side/3)));
        for(int i=at+8;i<end;i+=step)
        {
            uint pixel=(uint)(frame[i]+(frame[i+1]<<8)+(frame[i+2]<<16));
            hash=unchecked((hash^pixel)*1099511628211UL);
        }
        return hash;
    }
    private int Motion(int h)
    {
        lookup.Clear();Array.Clear(votes,0,votes.Length);
        int peak=0,second=0,result=0;
        for(int y=0;y<h;y++)
        {
            ulong hash=span[origin+y].Hash;
            int row;
            if(!lookup.TryGetValue(hash,out row))lookup[hash]=y;
            else if(row!=-1)lookup[hash]=-1;
        }
        for(int y=0;y<h;y++)
        {
            int old;
            if(!lookup.TryGetValue(current[y],out old) || old<0)continue;
            int delta=old-y;
            int v=++votes[h+delta];
            if(v>peak){if(delta!=result)second=peak;peak=v;result=delta;}
            else if(delta!=result && v>second)second=v;
        }
        if(peak<4 || peak<second*2 || Math.Abs(result)>h*4/5)return int.MaxValue;
        int overlap=h-Math.Abs(result),matched=0;
        for(int y=Math.Max(0,-result);y<Math.Min(h,h-result);y++)
            if(current[y]==span[origin+y+result].Hash)matched++;
        return matched*10>=overlap*9?result:int.MaxValue;
    }
    internal void Align(byte[] frame,int stride,Rectangle area,int side,List<Band> masks,List<int> rows,List<AvatarHit> hits)
    {
        ++Revision;Shift=null;
        if(ready && (prior!=area || sideWidth!=side))Clear();
        Visible=hits;
        if(!ready && masks.Count==0)return;
        int h=area.Height;
        if(span==null || current.Length!=h)
        {
            origin=Math.Min(4096,2*h);
            span=new Entry[origin+h];current=new ulong[h];votes=new int[2*h];
        }
        prior=area;sideWidth=side;
        bool same=ready;
        for(int y=0;y<h;y++)
        {
            current[y]=Fingerprint(frame,4*((y+area.Y)*stride+area.X),area.Width,side);
            if(current[y]!=span[origin+y].Hash)same=false;
        }
        int delta=!ready || same?0:Motion(h);
        if(ready && delta!=int.MaxValue)Shift=-delta;
        if(delta==int.MaxValue)
        {
            Array.Clear(span,0,span.Length);
            ready=false;
        }
        else if(delta>0)
        {
            Array.Copy(span,delta,span,0,span.Length-delta);
            Array.Clear(span,span.Length-delta,delta);
        }
        else if(delta<0)
        {
            Array.Copy(span,0,span,-delta,span.Length+delta);
            Array.Clear(span,0,-delta);
        }

        // 只补最上方的已知消息。遇到新头像、任何不相同的内容或新布局就放手。
        if(ready && (delta!=0 || same) && span[origin].Hidden)
        {
            int end=0;
            while(end<h && span[origin+end].Hidden && current[end]==span[origin+end].Hash)end++;
            if(rows!=null)foreach(int row in rows)
            {
                if(row<0 || row>=end)continue;
                if(row==0 && span[origin].Icon!=null && span[origin].IconLine>0)continue;
                end=row;break;
            }
            // 若候选在中途变成无关内容，不能把前面相似的几行当作证据。
            if(end>0 && end<h && span[origin+end].Hidden && current[end]!=span[origin+end].Hash)end=0;
            int messageEnd=end;
            if(rows!=null)foreach(int top in rows)if(top>0 && top<=messageEnd)
            {messageEnd=Math.Min(messageEnd,Matcher.BeforeRow(top,h,span[origin].Message!=null?span[origin].Message.Height:0));break;}
            if(end>0 && (masks.Count==0 || masks[0].Start>0) &&
                (hits==null || hits.Count==0 || hits[0].Y>0))
            {
                int i=0;
                while(i<masks.Count && masks[i].Start<=end)
                {end=Math.Max(end,masks[i].End);i++;}
                if(i>0)masks.RemoveRange(0,i);
                masks.Insert(0,new Band{Start=0,End=end});
            }
            // 头像已完全越过顶边时，只在逐行验证过的同一条正文内继续绘制。
            // 不添加新遮挡，只提供剪裁后的角色位置和原有的屏幕边界。
            var head=span[origin];
            if(end>0 && head.Message!=null && head.MessageLine>=head.Message.Height && hits!=null &&
                masks.Count>0 && masks[0].Start==0 && (hits.Count==0 || hits[0].Y>0))
            {
                var message=head.Message;
                int limit=Math.Min(messageEnd,masks[0].End),valid=0;
                if(hits.Count>0)limit=Math.Min(limit,hits[0].Y);
                while(valid<limit && span[origin+valid].Message!=null && span[origin+valid].Message.Target==message.Target &&
                    span[origin+valid].MessageLine==head.MessageLine+valid &&
                    span[origin+valid].Hash==current[valid])valid++;
                if(valid>0)
                {
                    Visible=new List<AvatarHit>(hits.Count+1);
                    Visible.Add(new AvatarHit{Target=message.Target,X=message.X,Y=-head.MessageLine,
                        Width=message.Width,Height=message.Height,End=valid});
                    Visible.AddRange(hits);
                }
            }
            // 顶部只剩几行头像时也同步裁剪原有图标。此残片不可用于启动动画。
            AvatarHit icon=span[origin].Icon;
            int clipped=span[origin].IconLine;
            if(icon!=null && clipped>0 && icon.Height-clipped<=end && hits!=null &&
                (hits.Count==0 || hits[0].Y>=icon.Height-clipped))
            {
                Visible=new List<AvatarHit>(hits.Count+1);
                Visible.Add(new AvatarHit{Target=icon.Target,X=icon.X,Y=-clipped,Width=icon.Width,Height=icon.Height,End=Math.Max(icon.Height-clipped,messageEnd)});
                Visible.AddRange(hits);
            }
        }
        // 已确认的头像向下移出窗口时，即使最后只剩一像素也沿用同一裁切。
        // 未曾确认的头像仍遵守正常匹配器的最低可见高度，不能凭残片开始新动作。
        if(ready && (delta<0 || same) && Visible!=null)
        {
            var tail=span[origin+h-1];
            AvatarHit icon=tail.Icon;
            int top=h-1-tail.IconLine;
            if(icon!=null && top>=0 && top+icon.Height>h &&
                (Visible.Count==0 || Visible[Visible.Count-1].Y+Visible[Visible.Count-1].Height<=top))
            {
                bool verified=true;
                for(int y=top;y<h;y++)
                {
                    var old=span[origin+y];
                    if(!old.Hidden || old.Icon!=icon || old.Hash!=current[y]){verified=false;break;}
                }
                if(verified)
                {
                    if(Visible==hits)Visible=new List<AvatarHit>(hits);
                    Visible.Add(new AvatarHit{Target=icon.Target,X=icon.X,Y=top,Width=icon.Width,Height=icon.Height,End=h});
                    int last=masks.Count-1;
                    if(last>=0 && masks[last].End>=top)masks[last]=new Band{Start=masks[last].Start,End=h};
                    else masks.Add(new Band{Start=top,End=h});
                }
            }
        }
        for(int y=0;y<h;y++)span[origin+y]=new Entry{Hash=current[y]};
        foreach(var band in masks)
            for(int y=Math.Max(0,band.Start);y<Math.Min(band.End,h);y++)span[origin+y].Hidden=true;
        if(Visible!=null)foreach(var hit in Visible)
            for(int y=Math.Max(0,hit.Y);y<Math.Min(h,hit.Y+hit.Height);y++)
            {
                span[origin+y].Icon=hit;
                span[origin+y].IconLine=y-hit.Y;
            }
        if(Visible!=null)foreach(var hit in Visible)
            for(int y=Math.Max(0,hit.Y);y<Math.Min(h,hit.End);y++)
            {
                if(!span[origin+y].Hidden)continue;
                span[origin+y].Message=hit;span[origin+y].MessageLine=y-hit.Y;
            }
        ready=masks.Count>0;
        if(!ready)for(int i=origin-1;i>=0;i--)if(span[i].Hidden){ready=true;break;}
        if(!ready)
        {
            int? shift=Shift;
            Clear();Visible=hits;Shift=shift;
        }
        else Measure(frame,stride,area);
    }
}
