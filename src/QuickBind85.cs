using System;
using System.Drawing;
using System.Drawing.Imaging;

// Only called for a user-initiated title click in the rebind picker. No screen,
// window or clipboard access. The returned rectangle uses Preview coordinates.
internal static class QuickBind85
{
    private static int U(int n,int dpi){return Geometry.Round(n*dpi/96.0);}
    private static int Distance(byte[] p,int i,int j)
    {
        return Math.Max(Math.Abs(p[i]-p[j]),Math.Max(Math.Abs(p[i+1]-p[j+1]),Math.Abs(p[i+2]-p[j+2])));
    }
    // Compare interior details in both directions. A rounded coloured tile,
    // smooth gradient, plain frame or a few isolated dust pixels cannot bind.
    private static bool Detailed(Avatar icon)
    {
        int d=icon.W,pad=d/8,step=Math.Max(1,d/20),horizontal=0,vertical=0,samples=0;
        for(int y=pad;y<d-pad-step;y++)
        for(int x=pad;x<d-pad-step;x++)
        {
            int offset=4*(y*d+x);samples++;
            if(Distance(icon.Pixels,offset,offset+4*step)>38)horizontal++;
            if(Distance(icon.Pixels,offset,offset+4*step*d)>38)vertical++;
        }
        return samples>0 && Math.Min(horizontal,vertical)*32>=samples;
    }
    private static bool Matches(Bitmap slice,Rectangle r,Room room)
    {
        var observed=new Avatar{W=r.Width,H=r.Height,Pixels=new byte[4*r.Width*r.Height]};
        try
        {
            Strip.Read(slice,r,observed.Pixels);
            if(!Detailed(observed))return false;
            int hits=0;
            foreach(var a in room.Members)
            {
                if(Math.Min(a.W,a.H)<16)continue;
                var fit=a.W==r.Width && a.H==r.Height?a:AvatarLibrary.Fit(a,r);
                try
                {
                    // Require agreement with both the runtime matcher and
                    // a denser full-image comparison. Similar candidates fail closed.
                    if(!Matcher.AlsoMatches(fit,observed))continue;
                    long sum=0,large=0;int n=fit.Pixels.Length/4;
                    for(int i=0;i<fit.Pixels.Length;i+=4)
                    for(int c=0;c<3;c++)
                    {
                        int e=Math.Abs(observed.Pixels[i+c]-fit.Pixels[i+c]);
                        sum+=e;if(e>32)large++;
                    }
                    if(sum<=n*18 && large*20<=n)hits++;
                }
                finally{if(fit!=a)Array.Clear(fit.Pixels,0,fit.Pixels.Length);}
            }
            return hits==1;
        }
        finally{Array.Clear(observed.Pixels,0,observed.Pixels.Length);}
    }

    // A compact visual context check keeps standalone icons and menu labels out.
    private static bool Row(byte[] p,int w,int h,int bg,Rectangle r)
    {
        int d=r.Width,space=Math.Max(2,d/16);
        if(r.Top<space || r.Left<space+1 || r.Bottom+space>h || r.Right+d*5/4>=w)return false;
        int marginErrors=0;
        for(int j=0;j<d;j++)
        {
            if(Distance(p,4*((r.Top+j)*w+r.Left-space),bg)>7)marginErrors++;
            if(Distance(p,4*((r.Top+j)*w+r.Right+space-1),bg)>7)marginErrors++;
            if(Distance(p,4*((r.Top-space)*w+r.Left+j),bg)>7)marginErrors++;
            if(Distance(p,4*((r.Bottom+space-1)*w+r.Left+j),bg)>7)marginErrors++;
        }
        if(marginErrors>d/5)return false;
        int rows=0,solid=0;
        for(int y=r.Top;y<Math.Min(h,r.Bottom+d/3);y++)
        {
            // A light or dark neutral bubble has a broad, even interior.
            // Menu glyphs and textured image attachments lack this fill.
            int changed=0,fill=0,previous=-1;
            for(int x=r.Right+d/2;x<r.Right+5*d/4;x++)
            {
                int i=4*(y*w+x);
                if(Distance(p,i,bg)>=5)
                {
                    changed++;
                    if(previous>=0 && Distance(p,i,previous)<=4 &&
                        Math.Abs(p[i]-p[i+1])<16 && Math.Abs(p[i+2]-p[i+1])<16)fill++;
                }
                previous=i;
            }
            if(changed*2<d){rows=solid=0;continue;}
            rows++;
            if(fill*2>=d)solid++;
            if(rows*5>=d*2 && solid*6>=d)return true;
        }
        return false;
    }

    internal static Rectangle Find(Bitmap preview,Rectangle area,int dpi,Room room)
    {
        if(room==null || room.Members.Count==0 || preview==null || dpi<72 || dpi>384 ||
            area.Width<230 || area.Height<110 || !new Rectangle(Point.Empty,preview.Size).Contains(area))
            return Rectangle.Empty;
        int w=Math.Min(U(174,dpi),area.Width),h=area.Height;
        if((long)w*h>3200000 || w<U(74,dpi))return Rectangle.Empty;
        // Location and dimensions are inferred anew at the target DPI. Stored
        // images can be crops of any supported size, and carry no screen origin.
        using(var slice=preview.Clone(new Rectangle(area.Location,new Size(w,h)),PixelFormat.Format32bppRgb))
        {
            byte[] p=new byte[4*w*h];
            try
            {
                Strip.Read(slice,new Rectangle(Point.Empty,slice.Size),p);
                int bg=4*(w*(h/2)+U(2,dpi)),same=0;
                for(int y=0;y<h;y++)if(Distance(p,4*(y*w+U(2,dpi)),bg)<=5)same++;
                if(same<h*.9)return Rectangle.Empty;
                Rectangle column=Rectangle.Empty,match=Rectangle.Empty;
                int start=-1,end=-1,checks=0,seed=U(29,dpi);
                for(int y=0;y<=h;y++)
                {
                    int changed=0;
                    if(y<h)for(int x=U(21,dpi);x<=U(37,dpi);x++)
                        if(Distance(p,4*(y*w+x),bg)>9)changed++;
                    if(changed>=U(4,dpi)){if(start<0)start=y;end=y;continue;}
                    if(start<0 || (y<h && y-end<=U(3,dpi)))continue;
                    int top=start;start=-1;
                    if(end-top<U(22,dpi) || end-top>U(57,dpi))continue;
                    if(++checks>36)return Rectangle.Empty;
                    var r=IconFinder.Find(slice,new Point(seed,(top+end)/2),dpi,U(40,dpi));
                    if(r.Width<U(28,dpi) || r.Width>U(54,dpi) || r.Width!=r.Height ||
                        r.X>U(28,dpi) || r.X<U(4,dpi) || !Row(p,w,h,bg,r))continue;
                    if(column.IsEmpty)column=r;
                    if(Math.Abs(r.X-column.X)>1 || Math.Abs(r.Width-column.Width)>1)return Rectangle.Empty;
                    if(match.IsEmpty && Matches(slice,r,room))match=r;
                }
                if(match.IsEmpty)return Rectangle.Empty;
                match.Offset(area.Location);return match;
            }
            finally{Array.Clear(p,0,p.Length);}
        }
    }
}
