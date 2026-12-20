using System;
using System.Collections.Generic;

// Bounds use pixels of the unmodified current frame, never the decorative output.
// Each hit has a hard clipping interval, even if the matcher merged the opacity masks.
internal sealed class PressLayout
{
    internal struct Row
    {
        internal int Right,Bottom,Y,Start,End,Limit,Lead,Tail,Separator;
        internal bool Divided;
        internal Avatar Member;
    }
    private List<Row> rows=new List<Row>(),last=new List<Row>();
    private Row prior;
    private int priorSerial=-1;
    private Mood priorMode;
    internal Row Get(int i){return rows[i];}
    internal int Count {get{return rows.Count;}}
    internal static Row Base(CowStage stage,int i)
    {
        var hit=stage.Hits[i];
        int d=hit.Height,w=stage.Size.Width,h=stage.Size.Height;
        int pad=Math.Max(2,(int)Math.Round(.19*d));
        int end=hit.End>0?Math.Min(h,hit.End):h;
        if(i+1<stage.Hits.Count)
        {
            var next=stage.Hits[i+1];
            end=Math.Min(end,next.Y-Math.Max(2,(int)Math.Round(next.Height*.19)));
        }
        return new Row{Member=hit.Target,Y=hit.Y,Right=hit.X+hit.Width+1,Bottom=d,
            Start=Math.Max(0,hit.Y-pad),End=Math.Max(0,end),Lead=i,Tail=i,
            Limit=w-Math.Max(13,(int)Math.Ceiling(.40*d)),Separator=-1};
    }
    private static bool Blank(byte[] raw,int j,int bg)
    {
        return (uint)(raw[j]-(bg&255)+4)<=8 && (uint)(raw[j+1]-((bg>>8)&255)+4)<=8 &&
            (uint)(raw[j+2]-((bg>>16)&255)+4)<=8;
    }
    // Skip the scrollbar, detached centre labels and right-side replies. The current
    // fragment is accepted only up to its own content, never to the viewport floor.
    private static void Measure(ref Row row,AvatarHit hit,byte[] raw,int stride,int x0,int y0,int bg,int width)
    {
        int first=hit.X+hit.Width+1,d=hit.Height,lastX=row.Limit-1;
        int lastInk=hit.Y-1,step=Math.Max(1,d/17);
        bool seen=false;
        for(int y=Math.Max(0,hit.Y);y<row.End;y++)
        {
            int start=4*((y0+y)*stride+x0);
            int x=first;
            while(x<=lastX && Blank(raw,start+4*x,bg))x+=step;
            if(x>lastX)continue;
            int right=lastX;
            while(right>=x && Blank(raw,start+4*right,bg))right-=step;
            if(right-x<2)continue;
            int gap=y-lastInk-1;
            bool away=x>first+d && x>width*.30;
            bool centre=away && right-x<width*.47 && Math.Abs(right+x-width)<Math.Max(d,width/5);
            bool reply=away && right>width*.70;
            // Do not infer a separator from white space inside an image.
            if(y>=hit.Y+d && gap>=Math.Max(4,d/4) && (centre || reply || gap>d*.74) &&
                (seen || hit.Y>=0))
            {
                row.Divided=true;row.Separator=y;break;
            }
            if(!seen && y>hit.Y+d*.86 && centre && (hit.Y>=0 || y>3))
            {row.Divided=true;row.Separator=y;break;}
            seen=true;lastInk=y;
            row.Right=Math.Max(row.Right,Math.Min(row.Limit,right+step));
        }
        if(seen)row.Bottom=Math.Max(d,lastInk+1-hit.Y);
        if(!seen && hit.Y<0)row.Bottom=Math.Max(d,row.End-hit.Y);
    }
    private static void Continue(ref Row row,Row old)
    {
        row.Right=Math.Max(row.Right,old.Right);
        row.Bottom=Math.Max(row.Bottom,old.Bottom);
    }
    internal void Read(CanvasPixels source,CowStage stage,byte[] raw,int stride,int x0,int y0,int bg)
    {
        var swap=last;last=rows;rows=swap;rows.Clear();
        if(stage==null || stage.Mode==Mood.Quiet){prior=default(Row);last.Clear();priorSerial=-1;return;}
        int w=source.Width,h=source.Height;
        for(int i=0;i<stage.Hits.Count;i++)
        {
            var hit=stage.Hits[i];
            var row=Base(stage,i);
            Measure(ref row,hit,raw,stride,x0,y0,bg,w);
            // A partial row retains only relative dimensions and only with verified motion.
            if((hit.Y<0 || row.End==h) && stage.FrameShift.HasValue && priorMode==stage.Mode)
            foreach(var old in last)
            {
                if(old.Y+stage.FrameShift.Value!=hit.Y || old.Member!=hit.Target)continue;
                if(hit.Y<0 || hit.Y+old.Bottom>=h-1)Continue(ref row,old);break;
            }
            if(hit==stage.Star && priorSerial==stage.Serial && priorMode==stage.Mode && stage.Time>=0 &&
               (hit.Y<0 || row.End==h && hit.Y+prior.Bottom>=h-1))Continue(ref row,prior);
            // No stored size can extend an outline through a verified new message.
            if(row.End<h)row.Bottom=Math.Min(row.Bottom,Math.Max(0,row.End-hit.Y));
            if(row.Separator>=0)row.Bottom=Math.Min(row.Bottom,row.Separator-hit.Y);
            if(hit==stage.Star)
            {
                prior=row;prior.Member=null;
                priorSerial=stage.Time>=0?stage.Serial:-1;
            }
            if(i>0)
            {
                var before=rows[i-1];
                bool continuous=before.Member==row.Member && !before.Divided &&
                    hit.Y-before.End<=hit.Height*.33 && hit.Y-before.Y-before.Bottom<=hit.Height*.81;
                if(continuous)row.Lead=before.Lead;
            }
            rows.Add(row);
        }
        for(int i=rows.Count-2;i>=0;i--)
        {
            Row next=rows[i+1],here=rows[i];
            if(next.Lead==here.Lead){here.Tail=next.Tail;rows[i]=here;}
        }
        if(stage.Star==null && priorMode!=stage.Mode)priorSerial=-1;
        priorMode=stage.Mode;
    }
}
