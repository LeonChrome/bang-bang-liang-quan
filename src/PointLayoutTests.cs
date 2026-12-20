using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Windows.Forms;

// 仅画到内存位图。既不创建可见窗口，也不用任何真实窗口的画面。
internal static class PointLayoutTests
{
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    private static int U(int n,int dpi){return (int)Math.Round(n*dpi/96.0);}
    private static void Check(bool ok,string text)
    {
        if(!ok)throw new InvalidOperationException("Point layout: "+text);
    }
    private static void Demo(int dpi,bool sidebar)
    {
        using(var mock=new Practice())
        {
            typeof(Practice).GetMethod("ScalePractice",Hidden).Invoke(mock,new object[]{dpi});
            typeof(Practice).GetField("sidebar",Hidden).SetValue(mock,sidebar);
            using(var image=new Bitmap(mock.ClientSize.Width,mock.ClientSize.Height,PixelFormat.Format32bppRgb))
            {
                using(var g=Graphics.FromImage(image))
                using(var args=new PaintEventArgs(g,new Rectangle(Point.Empty,image.Size)))
                {
                    g.Clear(Color.White);
                    typeof(Practice).GetMethod("OnPaint",Hidden).Invoke(mock,new object[]{args});
                }
                int left=sidebar?U(64,dpi):0;
                var expected=Rectangle.FromLTRB(left,U(64,dpi),image.Width,U(508,dpi));
                using(var layout=new PointLayout(image,dpi))
                {
                    foreach(int p in new[]{26,44,85,103})
                    {
                        var title=layout.Title(new Point(left+U(p,dpi),U(18,dpi)));
                        string note="demo "+dpi+" sidebar="+sidebar+" x="+p+" title="+title;
                        Check(!title.IsEmpty && title.Left<=left+U(21,dpi) &&
                            title.Right>=left+U(104,dpi) && title.Right<left+U(140,dpi),note);
                        var area=layout.Messages(title);
                        Check(area==expected,note+" area="+area+" want "+expected);
                        if(p==44)Connect(image,dpi,title,expected);
                    }
                }
            }
            Check(!mock.IsHandleCreated,"unexpected window");
        }
    }
    // 用离屏渲染的窗口代替可见画面，依次走过点群名、点头像、再次定位和匹配。
    private static void Connect(Bitmap image,int dpi,Rectangle header,Rectangle list)
    {
        var fake=new IntPtr(1080);
        using(var choose=new Picker(fake,new Rectangle(Point.Empty,image.Size),Rectangle.Empty,Rectangle.Empty,dpi,false,null,0))
        {
            var frame=(Bitmap)image.Clone();
            typeof(Picker).GetProperty("Preview").SetValue(choose,frame,null);
            typeof(Picker).GetField("layout",Hidden).SetValue(choose,new PointLayout(frame,dpi));
            typeof(Picker).GetMethod("ChooseTitle",Hidden).Invoke(choose,
                new object[]{new Point(list.Left+U(44,dpi),U(18,dpi)),Rectangle.Empty});
            Check(choose.Area==list && choose.Header==header,"clicked group");
            typeof(Picker).GetMethod("ChooseAvatar",Hidden).Invoke(choose,
                new object[]{new Point(list.Left+U(39,dpi),U(183,dpi)),Rectangle.Empty});
            Check(choose.DialogResult==DialogResult.OK && !choose.IsHandleCreated,"avatar selection (no display)");
            var local=choose.Result;
            Check(local==new Rectangle(U(20,dpi),U(104,dpi),U(44,dpi),U(44,dpi)),"selected icon "+local);
            var box=local;box.Offset(list.Location);
            byte[] icon=new byte[local.Width*local.Height*4];
            Strip.Read(frame,box,icon);
            using(var room=new Room(1,fake,dpi,frame.Size,header,list,choose.TitlePixels))
            using(var groups=new GroupLocator())
            {
                room.Marker=local;
                room.Members.Add(new Avatar{X=local.X,Y=local.Y,W=local.Width,H=local.Height,Pixels=icon});
                byte[] buffer=new byte[frame.Width*frame.Height*4];
                Strip.Read(frame,new Rectangle(Point.Empty,frame.Size),buffer);
                groups.Reset(new System.Collections.Generic.List<Room>{room},fake,frame.Size,dpi);
                Check(groups.FromBuffer(buffer,image.Width,Point.Empty)==room,"tracked after click");
                Check(Geometry.Chat(room,groups.Title,image.Size,dpi)==list,"area after click");
                int width=room.SideWidth+8;
                using(var l=new Strip(width,list.Height))
                using(var r=new Strip(width,list.Height))
                {
                    l.FromBuffer(buffer,image.Width,list.Left,list.Top);
                    r.FromBuffer(buffer,image.Width,list.Right-width,list.Top);
                    var bands=Matcher.Find(l.Data,r.Data,width,list.Height,room.Members,false);
                    Check(bands.Count==2 && bands[0].Start<local.Top && bands[0].End>=local.Bottom,"mask after click");
                }
            }
        }
    }
    private static void Layout(int dpi,bool dark,bool line,string suffix,bool borderless=false)
    {
        int w=U(880,dpi),h=U(622,dpi),l=U(236,dpi),r=U(803,dpi),t=U(69,dpi),b=U(483,dpi);
        var expected=Rectangle.FromLTRB(l,t,r,b);
        var background=dark?Color.FromArgb(33,33,33):Color.FromArgb(251,251,251);
        var wall=dark?Color.FromArgb(55,55,55):Color.FromArgb(231,231,231);
        var fg=dark?Color.WhiteSmoke:Color.Black;
        using(var image=new Bitmap(w,h,PixelFormat.Format32bppRgb))
        {
            using(var g=Graphics.FromImage(image))
            using(var bg=new SolidBrush(background))
            using(var chat=new SolidBrush(dark?Color.FromArgb(30,30,30):Color.FromArgb(244,244,244)))
            using(var rule=new Pen(wall))
            using(var font=new Font("Microsoft YaHei UI",U(17,dpi),FontStyle.Regular,GraphicsUnit.Pixel))
            {
                g.Clear(borderless?background:wall);
                g.FillRectangle(bg,l,0,r-l,h);
                if(!line)g.FillRectangle(chat,expected);
                else
                {
                    g.DrawLine(rule,l,t-1,r-1,t-1);
                    g.DrawLine(rule,l,b,r-1,b);
                }
                for(int y=110;y<420;y+=90)
                {
                    g.FillRectangle(Brushes.SteelBlue,l+U(18,dpi),U(y,dpi),U(40,dpi),U(40,dpi));
                    g.FillRectangle(Brushes.CadetBlue,l+U(80,dpi),U(y,dpi),U(195,dpi),U(45,dpi));
                }
                TextRenderer.DrawText(g,"旅行计划群"+suffix,font,new Point(l+U(19,dpi),U(20,dpi)),fg,TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g,"···",font,new Point(r-U(40,dpi),U(20,dpi)),fg,TextFormatFlags.NoPadding);
            }
            using(var layout=new PointLayout(image,dpi))
            {
                var title=layout.Title(new Point(l+U(53,dpi),U(31,dpi)));
                var note="synthetic "+dpi+" dark="+dark+" line="+line+" title="+title+" suffix="+suffix;
                Check(!title.IsEmpty && title.Left<=l+U(20,dpi) && title.Right>=l+U(99,dpi) &&
                      title.Right<l+U(116,dpi),note);
                var area=layout.Messages(title);
                Check(area==expected,note+" area="+area+" want "+expected);
                Check(layout.Title(new Point(l+U(180,dpi),U(30,dpi))).IsEmpty,"blank space");
            }
        }
    }
    internal static void Run()
    {
        using(var blank=new Bitmap(600,500))
        using(var probe=new PointLayout(blank,96))
        {
            Check(probe.Title(new Point(0,0)).IsEmpty && probe.Title(new Point(-2,50)).IsEmpty,"bad click");
            Check(probe.Messages(new Rectangle(10,10,80,25)).IsEmpty,"unknown separator");
        }
        foreach(int dpi in new[]{96,120,144,168,192})
        {
            foreach(bool side in new[]{false,true})Demo(dpi,side);
            foreach(bool dark in new[]{false,true})foreach(bool line in new[]{false,true})
                foreach(string suffix in new[]{" (128)","（128）","(128)"})Layout(dpi,dark,line,suffix);
            Layout(dpi,false,true," (128)",true);
            Layout(dpi,true,true," (128)",true);
        }
        Console.WriteLine("PASS point selection, complete title / count, 110 layout checks, blank fallback, 10 click-to-mask journeys");
    }
}
