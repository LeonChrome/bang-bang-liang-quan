using System;
using System.Drawing;
using System.Collections.Generic;

// 聊天区左边跟随标题，右侧与输入框按登记时的窗口边距定位。
// 极窄尺寸下宁可暂时停用，用户拉宽后自动恢复。
internal static class Geometry
{
    internal static int Round(double n){return (int)Math.Round(n,MidpointRounding.AwayFromZero);}
    internal static Rectangle ExpectedTitle(Room r,int dpi)
    {
        double k=(double)dpi/r.Dpi;
        return new Rectangle(Round(k*r.Header.X),Round(k*r.Header.Y),Round(k*r.Header.Width),Round(k*r.Header.Height));
    }
    internal static Rectangle Chat(Room room,Rectangle title,Size client,int dpi)
    {
        if(title.IsEmpty || client.Width<1 || client.Height<1)return Rectangle.Empty;
        double k=(double)dpi/room.Dpi;
        var original=room.Area;
        var expected=ExpectedTitle(room,dpi);
        int dx=title.X-expected.X,dy=title.Y-expected.Y;
        int widthDelta=client.Width-Round(room.Baseline.Width*k);
        bool centered=Math.Abs(room.Header.Left+room.Header.Right-original.Left-original.Right)<=32*room.Dpi/96;
        int shift=centered?2*dx-widthDelta:dx;
        // 同一标题轻微的像素取整误差无需改变聊天区边沿。
        if(Math.Abs(shift)<2)shift=0;
        int left=Math.Max(0,Round(original.Left*k)+shift);
        int top=Math.Max(title.Bottom,Round(original.Top*k)+dy);
        int right=client.Width-Round((room.Baseline.Width-original.Right)*k);
        int bottom=client.Height-Round((room.Baseline.Height-original.Bottom)*k);
        if(right-left<Round((2*room.SideWidth+46)*k) || bottom-top<Round(50*k))return Rectangle.Empty;
        return Rectangle.FromLTRB(left,top,right,bottom);
    }
    internal static Avatar Scale(Avatar a,double k)
    {
        if(k==1)return a;
        int w=Math.Max(6,Round(a.W*k)),h=Math.Max(6,Round(a.H*k));
        var pixels=new byte[checked(w*h*4)];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)
        {
            double u=Math.Max(0,(x+.5)*a.W/w-.5),v=Math.Max(0,(y+.5)*a.H/h-.5);
            int i=(int)u,j=(int)v,x2=Math.Min(i+1,a.W-1),y2=Math.Min(j+1,a.H-1);
            double dx=u-i,dy=v-j;
            for(int c=0;c<3;c++)
            {
                double s=(1-dx)*a.Pixels[(j*a.W+i)*4+c]+dx*a.Pixels[(j*a.W+x2)*4+c];
                double t=(1-dx)*a.Pixels[(y2*a.W+i)*4+c]+dx*a.Pixels[(y2*a.W+x2)*4+c];
                pixels[(y*w+x)*4+c]=(byte)Round(s+(t-s)*dy);
            }
            pixels[(y*w+x)*4+3]=255;
        }
        return new Avatar{X=Round(a.X*k),Y=Round(a.Y*k),W=w,H=h,Pixels=pixels,Note=a.Note,Imported=a.Imported};
    }
}

// 同一窗口只读一次标题带。完整捕获模式下取自同一帧，不能用屏幕上另一帧的群名。
internal sealed class GroupLocator : IDisposable
{
    private readonly List<Room> choices=new List<Room>();
    private readonly List<TitleTracking> keys=new List<TitleTracking>();
    private Strip stripe;
    private byte[] cache;
    private bool valid;
    private Room match;
    internal Rectangle Title {get;private set;}
    internal Rectangle Search {get;private set;}
    internal bool Ready {get{return stripe!=null;}}
    internal bool Ambiguous {get;private set;}
    internal void Reset(List<Room> rooms,IntPtr handle,Size size,int dpi,bool includeEmpty=false)
    {
        Dispose();
        int top=size.Height,bot=0,margin=Geometry.Round(11.0*dpi/96);
        foreach(var r in rooms)
        {
            if(r.Owner==IntPtr.Zero || r.Owner!=handle || (!includeEmpty && r.Members.Count==0))continue;
            var box=Geometry.ExpectedTitle(r,dpi);
            top=Math.Min(top,Math.Max(0,box.Y-margin));
            bot=Math.Max(bot,Math.Min(size.Height,box.Bottom+margin));
            choices.Add(r);keys.Add(new TitleTracking(r,dpi));
        }
        if(bot<=top || size.Width<5)return;
        Search=Rectangle.FromLTRB(0,top,size.Width,bot);
        stripe=new Strip(Search.Width,Search.Height);
        cache=new byte[stripe.Data.Length];
    }
    internal Room FromScreen(Point origin)
    {
        if(stripe==null)return null;
        stripe.Update(Search.X+origin.X,Search.Y+origin.Y);
        return Locate();
    }
    internal Room FromBuffer(byte[] frame,int stride,Point origin)
    {
        if(stripe==null)return null;
        stripe.FromBuffer(frame,stride,Search.X-origin.X,Search.Y-origin.Y);
        return Locate();
    }
    internal TitleKey Snapshot()
    {
        if(Title.IsEmpty || match==null)return null;
        byte[] pix=new byte[4*Title.Width*Title.Height];
        for(int j=0;j<Title.Height;j++)
            Buffer.BlockCopy(cache,4*((Title.Y-Search.Y+j)*Search.Width+Title.X-Search.X),pix,4*j*Title.Width,4*Title.Width);
        try{return TitleKey.Make(pix,Title.Width,Title.Height);}
        finally{Array.Clear(pix,0,pix.Length);}
    }
    private Room Locate()
    {
        if(valid && PixelBytes.Equal(stripe.Data,cache))return match;
        Buffer.BlockCopy(stripe.Data,0,cache,0,cache.Length);
        valid=true;match=null;Title=Rectangle.Empty;Ambiguous=false;
        for(int i=0;i<choices.Count;i++)
        {
            var located=keys[i].Find(cache,Search.Width,Search.Height,Search.Location);
            if(located.IsEmpty)continue;
            if(match!=null){Ambiguous=true;match=null;Title=Rectangle.Empty;break;}
            match=choices[i];Title=located;
        }
        return match;
    }
    public void Dispose()
    {
        foreach(var k in keys)k.Dispose();
        keys.Clear();choices.Clear();valid=false;match=null;Title=Search=Rectangle.Empty;Ambiguous=false;
        if(stripe!=null){stripe.Dispose();stripe=null;}
        if(cache!=null){Array.Clear(cache,0,cache.Length);cache=null;}
    }
}
