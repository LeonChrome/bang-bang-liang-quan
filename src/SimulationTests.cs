using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
internal static class Sim3
{
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    // Exercise memory-to-memory GDI rebinding. Neither DC is a desktop or window DC.
    static void BufferedBitmapTest()
    {
        const int w=120,h=46;
            using(var source=new Bitmap(w+6,h+3,PixelFormat.Format32bppRgb))
            using(var dest=new Strip(w,h))
            using(var sg=Graphics.FromImage(source))
            {
                for(int i=10;i<250;i++)
                {
                    sg.Clear(Color.FromArgb(61,91,i));
                    using(var brush=new SolidBrush(Color.FromArgb(44,62,17)))sg.FillRectangle(brush,4,2,1,1);
                    sg.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
                    IntPtr bitmap=source.GetHbitmap(),from=CreateCompatibleDC(IntPtr.Zero),old=SelectObject(from,bitmap);
                    try{dest.CopyDC(from,4,2);}
                    finally{SelectObject(from,old);DeleteObject(bitmap);DeleteDC(from);}
                    var data=dest.Data;
                    Assert(data[0]==17 && data[4]==i && data[5]==91 && data[6]==61 && data[data.Length-4]==i,"stale DIB "+i+" "+data[0]+" "+data[4]+" "+data[5]+" "+data[6]);
                }
            }
        Console.WriteLine("PASS 240 purely in-memory GDI refreshes");
    }
    const BindingFlags priv=BindingFlags.NonPublic|BindingFlags.Instance;
    static int dpi;
    static int U(int n){return (int)Math.Round(n*dpi/96.0);}
    static byte[] Part(Bitmap b,Rectangle r)
    {
        byte[] bytes=new byte[4*r.Width*r.Height]; Strip.Read(b,r,bytes);return bytes;
    }
    static Bitmap Render(Practice p)
    {
        var bmp=new Bitmap(p.ClientSize.Width,p.ClientSize.Height,PixelFormat.Format32bppRgb);
        using(var g=Graphics.FromImage(bmp))
        {
            g.Clear(Color.White);
            using(var args=new PaintEventArgs(g,new Rectangle(Point.Empty,bmp.Size)))
                typeof(Practice).GetMethod("OnPaint",priv).Invoke(p,new object[]{args});
        }
        return bmp;
    }
    static void Assert(bool c,string text){ if(!c)throw new Exception(text);}
    static void Run()
    {
        using(var mock=new Practice())
        using(var probe=new HeaderProbe())
        {
            var rooms=new List<Room>();
            var bounds=new Rectangle(U(14),U(4),U(104),U(29));
            var list=new Rectangle(0,U(64),U(560),U(444));
            var av=new Rectangle(U(20),U(168),U(44),U(44));
            var id=new IntPtr(991);
            typeof(Practice).GetMethod("ScalePractice",priv).Invoke(mock,new object[]{dpi});
            for(int group=0;group<=1;group++)
            {
                typeof(Practice).GetField("group",priv).SetValue(mock,group);
                using(var b=Render(mock))
                {
                    var room=new Room(group,id,dpi,b.Size,bounds,list,Part(b,bounds));
                    room.Members.Add(new Avatar{X=av.X,W=av.Width,H=av.Height,Pixels=Part(b,av)});
                    rooms.Add(room);
                }
            }
            probe.Reset(rooms,id,mock.ClientSize,dpi);
            foreach(int page in new int[]{0,1,2,3,0})
            {
                int group=page%2;
                typeof(Practice).GetField("group",priv).SetValue(mock,group);
                typeof(Practice).GetField("alternate",priv).SetValue(mock,page>1);
                using(var b=Render(mock))
                {
                    var chosen=probe.Resolve(Part(b,bounds));
                    Assert(chosen==rooms[group],"wrong title");
                    int w=chosen.SideWidth;
                    var l=Part(b,new Rectangle(0,list.Y,w,list.Height));
                    var r=Part(b,new Rectangle(b.Width-w,list.Y,w,list.Height));
                    var f=new FrameFilter();
                    var hit=f.Filter(l,r,w,list.Height,chosen.Members);
                    Assert(hit.Count==(page<2?2:0),"mask count "+hit.Count);
                    if(page<2)Assert(hit[0].Start>=U(85)&&hit[0].End<=U(188),"wrong visible user");
                    f.Clear();
                }
            }
            foreach(var room in rooms)room.Dispose();
            Assert(!mock.IsHandleCreated,"test must stay offscreen");
            Console.WriteLine("PASS synthetic practice: DPI "+dpi+", first group / other group / empty / return");
        }
    }
    static void CrossScale()
    {
        int cases=0,hits=0,wrong=0;
        int[] scales={96,120,144,168,192};
        using(var mock=new Practice())
        foreach(int from in scales)
        using(var source=new Room(0,"旧截图"))
        {
            dpi=from;
            typeof(Practice).GetMethod("ScalePractice",priv).Invoke(mock,new object[]{dpi});
            typeof(Practice).GetField("group",priv).SetValue(mock,0);
            typeof(Practice).GetField("alternate",priv).SetValue(mock,false);
            using(var b=Render(mock))
            using(var crop=PhotoPicker.Crop(b,new Rectangle(U(20),U(168),U(44),U(44))))
                Assert(AvatarLibrary.Add(source,crop,"旧图")==null,"source");
            foreach(int to in scales)
            {
                dpi=to;
                typeof(Practice).GetMethod("ScalePractice",priv).Invoke(mock,new object[]{dpi});
                var a=AvatarLibrary.Fit(source.Members[0],new Rectangle(U(20),0,U(44),U(44)));
                for(int group=0;group<=1;group++)
                {
                    typeof(Practice).GetField("alternate",priv).SetValue(mock,group==1);
                    using(var b=Render(mock))
                    {
                        int w=U(72),h=U(444);
                        var l=Part(b,new Rectangle(0,U(64),w,h));
                        var r=Part(b,new Rectangle(b.Width-w,U(64),w,h));
                        var found=Matcher.Find(l,r,w,h,new List<Avatar>{a},false);
                        if(group==0){cases++; if(found.Count==2)hits++;}
                        else if(found.Count>0)wrong++;
                    }
                }
            }
        }
        Console.WriteLine("Image import at different source and chat DPIs: "+hits+"/"+cases+", false hits on no-target page: "+wrong);
        Assert(hits==cases && wrong==0,"cross-scale image import");
    }
    [STAThread] public static int Main()
    {
        try {
            PointLayoutTests.Run();CrossScale();BufferedBitmapTest();ResizeTests.Run();
            foreach(int n in new[]{96,120,144,168,192}) {dpi=n;Run();}
            return 0;
        } catch(Exception e) {Console.WriteLine(e);return 1;}
    }
}
