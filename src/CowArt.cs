using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

internal static class CowArt
{
    private static readonly Bitmap Stone=ReadStone();
    private static Bitmap ReadStone()
    {
        var stone=new Bitmap(192,192,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(stone))GraveArt.Draw(g,new Rectangle(0,0,192,192));
        return stone;
    }
    internal static void Badge(Graphics g,Rectangle r){PressActors.Badge(g,r);}
    private static float Unit(float f){return Math.Max(0,Math.Min(1,f));}
    private static float Ease(float f){float p=Unit(f);return p*p*(3-2*p);}
    private static float Mix(float a,float b,float f){return a+(b-a)*f;}
    private static float Sin(float a){return (float)Math.Sin(a);}
    private static float Pop(float f){float p=Unit(f)-1;return 1+2.65f*p*p*p+1.65f*p*p;}
    private static void Tomb(Graphics g,AvatarHit h,int ms)
    {
        float grow=Pop((ms-8460)/300f);
        if(grow<.01f)return;
        float y=h.Y-h.Height*(1-Ease((ms-8460)/310f))*.73f
            -h.Height*.10f*Sin(Unit((ms-8770)/260f)*3.14159f);
        float w=h.Width*grow,d=h.Height*grow;
        g.DrawImage(Stone,new RectangleF(h.X+(h.Width-w)*.5f,y+h.Height-d,w,d));
    }
    private static void Dots(Graphics g,float x,float y,float d,bool light)
    {
        using(var b=new SolidBrush(light?Color.FromArgb(87,107,119):Color.WhiteSmoke))
        for(int j=0;j<3;j++)g.FillEllipse(b,x+j*d*.24f,y,d*.103f,d*.103f);
    }
    // 背面是一个撕开的纸洞。飞出的碎片只使用登记的头像，不把原消息贴回来。
    private static void Tear(Graphics g,AvatarHit hit,int ms)
    {
        float d=hit.Height,tear=Unit((ms-540)/500f),pull=Ease((ms-770)/640f);
        float x=hit.X+hit.Width*.5f,y=hit.Y+d*.5f;
        if(ms>=670 && ms<8740)
        {
            float r=d*.45f*Ease((ms-670)/340f)*(1-Ease((ms-8400)/340f));
            if(r>.5f)
            {
                var p=new PointF[34];
                for(int j=0;j<p.Length;j++)
                {
                    float a=j*6.283185f/p.Length,l=r*(j%2==0?1.11f+.1f*Sin(j*4):.83f);
                    p[j]=new PointF(x+l*Sin(a),y+l*Sin(a+1.5708f));
                }
                using(var brush=new LinearGradientBrush(new PointF(x,y-d*.5f),new PointF(x,y+d*.5f),Color.FromArgb(255,195,68),Color.FromArgb(255,233,165)))
                using(var pen=new Pen(Color.WhiteSmoke,d*.045f))
                {g.FillPolygon(brush,p);g.DrawPolygon(pen,p);}
                if(ms>=2100)Dots(g,x-d*.29f,y-d*.051f,d,true);
            }
        }
        if(ms>=1400)return;
        var a0=hit.Target;
        if(a0.Pixels==null || a0.Pixels.Length<4L*a0.W*a0.H)return;
        using(var icon=new Bitmap(a0.W,a0.H,PixelFormat.Format32bppRgb))
        {
            var data=icon.LockBits(new Rectangle(0,0,a0.W,a0.H),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
            try{Marshal.Copy(a0.Pixels,0,data.Scan0,4*a0.W*a0.H);}finally{icon.UnlockBits(data);}
            if(ms<355){g.DrawImage(icon,new Rectangle(hit.X,hit.Y,hit.Width,hit.Height),0,0,a0.W,a0.H,GraphicsUnit.Pixel);return;}
            float s=d/110f*(1+.31f*Pop((ms-355)/260f))*(1-.98f*pull);
            for(int half=-1;half<=1;half+=2)
            {
                var save=g.Save();
                g.TranslateTransform(x+half*d*.91f*pull,y+d*(.67f*pull*pull-.24f*Sin(pull*3.14159f)));
                g.RotateTransform(half*pull*81f);g.ScaleTransform(s,s);
                using(var path=new GraphicsPath())
                {
                    var pts=new PointF[15];pts[0]=new PointF(half*65,-65);pts[14]=new PointF(half*65,65);
                    for(int i=0;i<13;i++)
                    {
                        float k=i/12f,u=Unit((tear-k)*6);
                        pts[i+1]=new PointF(u*(7*Sin(i*2.73f)+half*(3+7*(1-k))),-65+130*k);
                    }
                    path.AddPolygon(pts);g.SetClip(path,CombineMode.Intersect);
                    using(var box=Theme.Round(new Rectangle(-60,-60,120,120),14))g.FillPath(Brushes.White,box);
                    g.DrawImage(icon,new Rectangle(-55,-55,110,110),0,0,a0.W,a0.H,GraphicsUnit.Pixel);
                    using(var pen=new Pen(Color.FloralWhite,5))for(int i=1;i<13;i++)if(tear>(i-1)/12f)g.DrawLine(pen,pts[i],pts[i+1]);
                }
                g.Restore(save);
            }
        }
    }
    private static void Outline(Graphics g,float x,float top,float right,float bottom,float d,bool light,float fraction,bool hide,float opacity=1)
    {
        if(fraction<=0 || right-x<d*.8f || bottom-top<8)return;
        float r=Math.Min((bottom-top)*.30f,d*.41f);
        float tip=top+Math.Min((bottom-top)*.5f,d*.68f);
        float mouth=Math.Min(r*.48f,d*.17f);
        using(var p=new GraphicsPath())
        using(var ink=new Pen(Color.FromArgb((int)(opacity*(light?104:127)),light?Color.FromArgb(50,59,68):Color.FromArgb(220,232,234)),Math.Max(1,d*.024f)))
        {
            p.AddBezier(x-d*.19f,tip,x-d*.05f,tip,x,tip-mouth*.77f,x,tip-mouth);
            p.AddBezier(x,tip-mouth,x,top,x+r*.37f,top,x+r*1.7f,top);
            p.AddBezier(x+r*1.7f,top,x+(right-x)*.4f,top-d*.04f,right-r*2,top+d*.03f,right-r,top);
            p.AddBezier(right-r,top,right-r*.28f,top,right,top+r*.45f,right,top+r);
            p.AddBezier(right,top+r,right+d*.03f,top+r,right,bottom-r,right,bottom-r);
            p.AddBezier(right,bottom-r,right,bottom-r*.25f,right-r*.24f,bottom,right-r,bottom);
            p.AddBezier(right-r,bottom,right-r*3,bottom-d*.03f,x+r*2,bottom+d*.04f,x+r,bottom);
            p.AddBezier(x+r,bottom,x,bottom,x,bottom-r*.43f,x,tip+mouth);
            p.AddBezier(x,tip+mouth,x,tip+mouth*.57f,x-d*.12f,tip+mouth*.20f,x-d*.19f,tip);
            p.CloseFigure();
            if(hide)using(var b=new SolidBrush(Color.FromArgb((int)(fraction*144),light?Color.White:Color.FromArgb(63,70,77))))g.FillPath(b,p);
            ink.LineJoin=LineJoin.Round;ink.StartCap=ink.EndCap=LineCap.Round;
            if(fraction>=1)g.DrawPath(ink,p);
            else
            {
                p.Flatten(null,.38f);
                var pts=p.PathPoints;
                float length=0;
                for(int i=1;i<pts.Length;i++)length+=Distance(pts[i-1],pts[i]);
                float left=length*fraction;
                for(int i=1;i<pts.Length;i++)
                {
                    PointF a=pts[i-1],b=pts[i];float s=Distance(a,b);
                    if(left<s){g.DrawLine(ink,a.X,a.Y,Mix(a.X,b.X,left/s),Mix(a.Y,b.Y,left/s));break;}
                    g.DrawLine(ink,a,b);left-=s;
                }
            }
        }
    }
    private static float Distance(PointF a,PointF b){float x=a.X-b.X,y=a.Y-b.Y;return (float)Math.Sqrt(x*x+y*y);}

    internal static void Paint(Graphics g,CowStage stage,PressLayout layout=null)
    {
        if(stage.Mode==Mood.Quiet || stage.Hits==null || stage.Hits.Count==0)return;
        var saved=g.Save();
        try
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            int star=stage.Star==null?-1:stage.Hits.IndexOf(stage.Star);
            bool light=(stage.Tone&255)>120;
            // A single thread in the avatar lane links consecutive posts. Never
            // connect through an intervening speaker or a detached time label.
            if(layout!=null)for(int i=0;i<stage.Hits.Count;i++)
            {
                var row=layout.Get(i);
                if(row.Lead!=i || row.Tail==i)continue;
                var first=stage.Hits[i];var last=stage.Hits[row.Tail];
                using(var pen=new Pen(Color.FromArgb(light?106:132,light?Color.FromArgb(122,137,151):Color.FromArgb(167,174,186)),
                    Math.Max(1.25f,first.Width*.04f)))
                    g.DrawLine(pen,first.X+first.Width*.5f,first.Y+first.Height*.6f,last.X+last.Width*.5f,last.Y+last.Height*.5f);
            }
            for(int i=0;i<stage.Hits.Count;i++)
            {
                var h=stage.Hits[i];
                var row=layout==null?PressLayout.Base(stage,i):layout.Get(i);
                int end=row.Separator<0?row.End:Math.Min(row.End,row.Separator);
                if(end<=row.Start || row.Limit<=0)continue;
                var local=g.Save();
                g.SetClip(new Rectangle(0,row.Start,row.Limit,end-row.Start),CombineMode.Intersect);
                bool active=star==i,groupPlaying=star>=row.Lead && star<=row.Tail;
                bool handoff=groupPlaying && star!=row.Tail && stage.Time>=9780;
                bool feature=active || ((!groupPlaying || handoff) && i==row.Tail);
                int ms=active?Math.Max(0,stage.Time):CowStage.Duration;
                if(active || row.Lead==i)
                {
                    var lane=g.Save();
                    g.SetClip(new Rectangle(0,0,h.X+h.Width+Math.Max(1,h.Width/6),stage.Size.Height),CombineMode.Intersect);
                    if(active)Tear(g,h,ms);
                    if(row.Lead==i)Tomb(g,h,ms);
                    g.Restore(lane);
                }
                if(row.Lead!=i && (!active || ms>=8450))
                {
                    float x=h.X+h.Width*.5f,y=h.Y+h.Height*.5f;
                    float dot=Math.Max(2.7f,h.Height*.077f);
                    using(var b=new SolidBrush(Color.FromArgb(stage.Tone)))g.FillEllipse(b,x-dot-2,y-dot-2,dot*2+4,dot*2+4);
                    using(var b=new SolidBrush(light?Color.FromArgb(128,142,153):Color.FromArgb(162,174,182)))
                        g.FillEllipse(b,x-dot,y-dot,2*dot,2*dot);
                }
                if(feature || stage.Mode==Mood.Hide)
                {
                    // One medal per run, even after a replay on a non-final post.
                    // Retire in place and reveal at the tail without crossing a reply.
                    float weight=active && i!=row.Tail?1-Ease((ms-9440)/340f):
                        !active && handoff?Ease((stage.Time-9780)/220f):1;
                    DrawRow(g,stage,h,row,active,feature,light,ms,weight);
                }
                g.Restore(local);
            }
        }
        finally{g.Restore(saved);}
    }
    private static void DrawRow(Graphics g,CowStage stage,AvatarHit h,PressLayout.Row row,bool active,bool feature,bool light,int ms,float weight)
    {
        bool hide=stage.Mode==Mood.Hide;
        float d=h.Height,cx=h.X+h.Width*.5f,cy=h.Y+d*.5f;
        float x=h.X+h.Width+d*.15f,top=h.Y-d*.108f;
        float extent=hide?d:row.Bottom;
        float bottom=h.Y+Math.Max(d,extent)+d*.112f;
        if(row.End<stage.Size.Height)bottom=Math.Min(bottom,row.End-1.5f);
        if(row.Separator>=0)bottom=Math.Min(bottom,row.Separator-2);
        if(bottom<=top+3)return;
        // Keep the right-hand stage strictly in the free space beside this message.
        // It never translates a piece of a chat screenshot or covers the text.
        float edge=hide?x+1.18f*d:Math.Max(row.Right+.13f*d,x+1.1f*d);
        float limit=row.Limit-3;
        float baseK=Math.Min(d/146f,(bottom-top)/387f);
        float k=Math.Min(baseK,(limit-edge)/784f);
        bool small=k<d/355f;
        float mini=Math.Min(d/204f,(limit-edge)/268f);
        float finish=Ease((ms-9140)/830f);
        if(!small)k=Mix(k,mini,finish);
        float floor=Math.Min(bottom-1,h.Y+d*2.93f);
        float p=Ease((ms-7620)/730f);
        floor=Mix(floor,bottom-1,p);
        float origin=edge+176*k;
        float grow=Ease((ms-1410)/820f)*(1-Ease((ms-9040)/940f));
        float right=Math.Min(limit,edge+Math.Max(.30f*d,feature && !small?(286+935*grow)*k:.36f*d));
        float form=Ease((ms-1070)/720f);
        // Native message bubbles stay intact. The single comic outline draws in
        // during the performance, then fades instead of stacking permanent boxes.
        if(hide)
        {
            right=Mix(x+d*1.49f,right,feature?weight:0);
            Outline(g,x,top,Math.Min(limit,right),bottom,d,light,1,true);
            Dots(g,x+d*.41f,cy-d*.04f,d,light);
        }
        else if(active && !small && ms<9600)
        {
            float alpha=1-Ease((ms-8810)/780f);
            if(alpha>0)Outline(g,x,top,right,bottom,d,light,form,false,alpha);
        }
        if(!feature || weight<=0)return;
        if(!active || small && ms>=8720)
        {
            float stamp=weight*mini*(active?Pop((ms-8720)/280f):1);
            if(mini>=d/363f && stamp>.001f)
            {
                float stampX=Math.Min(limit-139*mini,edge+147*mini),stampY=floor-86*mini;
                if(!light)
                {
                    using(var glow=new SolidBrush(Color.FromArgb(47,231,238,247)))
                        g.FillEllipse(glow,stampX-124*stamp,stampY-87*stamp,248*stamp,174*stamp);
                }
                PressActors.Rest(g,stampX,stampY,stamp);
            }
            return;
        }
        if(ms<720)return;
        // The presenter pops out at the avatar. A quick squash-and-pop handoff to
        // the free lane avoids crossing letters or attachments. In a very narrow
        // window the entire action stays inside the avatar column.
        bool entry=ms<2180;
        float scale,actorX,actorY,travel;
        var clip=g.Save();
        if(entry || small)
        {
            float lane=h.X+h.Width+.15f*d;
            g.SetClip(new RectangleF(0,0,lane,stage.Size.Height),CombineMode.Intersect);
            float f=small?Ease((ms-1900)/460f):0;
            float full=Math.Min(d/214f,(bottom-top)/353f);
            scale=Mix(full,Math.Min(lane/668f,baseK),f);
            if(!small)scale*=1-.95f*Ease((ms-1960)/220f);
            actorX=Mix(cx,166*scale,f);
            actorY=Mix(Math.Max(cy,top+188*scale),cy+64*scale,f);
            travel=550;
            if(small && ms>=8330)scale*=1-.999f*Ease((ms-8330)/390f);
        }
        else
        {
            g.SetClip(new RectangleF(edge,0,limit-edge+2,stage.Size.Height),CombineMode.Intersect);
            scale=k*(.045f+.955f*Pop((ms-2180)/280f));
            actorX=origin;actorY=floor-156*k;
            // Hide-mode bubbles close independently of the retiring character.
            float landing=weight<1?Math.Min(limit,edge+286*k):right;
            travel=160+(landing-139*k-origin)/k;
            actorX+=(travel-160)*scale*(1-weight);
            actorY+=70*scale*(1-weight);
            scale*=weight;
        }
        if(scale>.001f)
        {
            g.TranslateTransform(actorX,actorY);g.ScaleTransform(scale,scale);g.TranslateTransform(-160,-420);
            PressActors.Paint(g,ms,travel,420+(top-actorY)/scale);
        }
        g.Restore(clip);
    }
}
