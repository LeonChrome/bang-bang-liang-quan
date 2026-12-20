using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Windows.Forms;

// 只调用模拟窗体的绘制函数，画布始终在内存中。没有窗口句柄、输入或桌面取样。
internal static class ResizeTests
{
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly MethodInfo Paint = typeof(Practice).GetMethod("OnPaint",Private);
    private static readonly MethodInfo Scale = typeof(Practice).GetMethod("ScalePractice",Private);
    private static readonly FieldInfo Group = typeof(Practice).GetField("group",Private);
    private static readonly FieldInfo Alternate = typeof(Practice).GetField("alternate",Private);
    private static readonly FieldInfo Sidebar = typeof(Practice).GetField("sidebar",Private);

    private static void Expect(bool ok,string details)
    {
        if(!ok)throw new InvalidOperationException("ResizeTests: "+details);
    }

    private static byte[] Render(Practice p,int group,bool sidebar,bool empty)
    {
        Expect(!p.IsHandleCreated,"unexpected handle before paint");
        Group.SetValue(p,group); Sidebar.SetValue(p,sidebar); Alternate.SetValue(p,empty);
        var rect=new Rectangle(Point.Empty,p.ClientSize);
        using(var bmp=new Bitmap(rect.Width,rect.Height,PixelFormat.Format32bppRgb))
        {
            using(var g=Graphics.FromImage(bmp))
            using(var args=new PaintEventArgs(g,rect))
            {
                g.Clear(Color.White);
                Paint.Invoke(p,new object[]{args});
            }
            Expect(!p.IsHandleCreated,"unexpected handle after paint");
            byte[] pixels=new byte[rect.Width*rect.Height*4];
            Strip.Read(bmp,rect,pixels);
            return pixels;
        }
    }

    private static byte[] Part(byte[] pixels,int stride,Rectangle r)
    {
        byte[] p=new byte[r.Width*r.Height*4];
        for(int i=0;i<r.Height;i++)
            Buffer.BlockCopy(pixels,4*((r.Y+i)*stride+r.X),p,4*i*r.Width,4*r.Width);
        return p;
    }

    private static bool Covered(List<Band> bands,int y)
    {
        foreach(var b in bands)if(b.Start<=y && y<b.End)return true;
        return false;
    }

    private static void AtDpi(int dpi)
    {
        Func<int,int> u=n=>(int)Math.Round(n*dpi/96.0);
        var owner=new IntPtr(1976);
        var rooms=new List<Room>();
        using(var p=new Practice())
        using(var locator=new GroupLocator())
        try
        {
            Scale.Invoke(p,new object[]{dpi});
            var title=new Rectangle(u(14),u(4),u(104),u(29));
            var original=Rectangle.FromLTRB(0,u(64),u(560),u(508));
            var avatar=new Rectangle(u(20),u(168),u(44),u(44));
            for(int group=0;group<2;group++)
            {
                byte[] data=Render(p,group,false,false);
                var room=new Room(group+1,owner,dpi,p.ClientSize,title,original,Part(data,p.ClientSize.Width,title));
                rooms.Add(room);
                room.Members.Add(new Avatar { X=avatar.X, Y=avatar.Y-original.Top, W=avatar.Width,
                    H=avatar.Height, Pixels=Part(data,p.ClientSize.Width,avatar) });
            }
            int frames=0;
            foreach(int width in new[]{560,768,512,560})
            {
                p.ClientSize=new Size(u(width),u(564));
                Expect(!p.IsHandleCreated && p.ClientSize.Width==u(width),"offscreen width "+width);
                locator.Reset(rooms,owner,p.ClientSize,dpi);
                Expect(locator.Ready,"locator not ready");
                // 同一尺寸不重建定位器，依次改变侧栏、群聊和消息内容。
                for(int i=0;i<7;i++)
                {
                    int group=i==2 || i==3 || i==4 ? 1 : 0;
                    bool sidebar=i>=1 && i<=3, empty=i==3 || i==5;
                    string stage="dpi="+dpi+" width="+width+" frame="+i;
                    int stride=p.ClientSize.Width;
                    var frame=Render(p,group,sidebar,empty);
                    Room found=locator.FromBuffer(frame,stride,Point.Empty);
                    Expect(found==rooms[group] && !locator.Ambiguous,"room "+stage);
                    Expect(locator.FromBuffer(frame,stride,Point.Empty)==found,"cached title "+stage);
                    Rectangle chat=Geometry.Chat(found,locator.Title,p.ClientSize,dpi);
                    Expect(chat==Rectangle.FromLTRB(sidebar?u(64):0,u(64),stride,u(508)),"chat "+chat+" "+stage);
                    int side=found.SideWidth+8;
                    byte[] left=Part(frame,stride,new Rectangle(chat.Left,chat.Top,side,chat.Height));
                    byte[] right=Part(frame,stride,new Rectangle(chat.Right-side,chat.Top,side,chat.Height));
                    var bands=Matcher.Find(left,right,side,chat.Height,found.Members,false);
                    Expect(bands.Count==(empty?0:2),"masks="+bands.Count+" "+stage);
                    for(int row=0;row<5;row++)
                    {
                        bool target=!empty && (row==1 || row==4);
                        int y=u(84+row*84)-chat.Top;
                        Expect(Covered(bands,y+u(28))==target && Covered(bands,y+u(50))==target,
                            "wrong bubble "+row+" "+stage);
                    }
                    frames++;
                }
            }
            Expect(!p.IsHandleCreated,"test created a handle");
            Console.WriteLine("PASS resize, sidebar, both groups, no targets, restored layout: DPI {0}, {1} frames",dpi,frames);
        }
        finally {foreach(var room in rooms)room.Dispose();}
    }

    public static void Run()
    {
        foreach(int dpi in new[]{96,120,144,168,192})AtDpi(dpi);
    }
}
