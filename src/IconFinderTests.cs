using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// 单击识别只使用内存合成的图像，不访问屏幕、窗口或剪贴板。
internal static class IconFinderTests
{
    private static int cases;
    private static void Check(Bitmap image,Point click,int dpi,Rectangle expected,int size=0,int tolerance=0)
    {
        var actual=IconFinder.Find(image,click,dpi,size);
        if(Math.Abs(expected.X-actual.X)>tolerance || Math.Abs(expected.Y-actual.Y)>tolerance ||
           Math.Abs(expected.Width-actual.Width)>tolerance || actual.Width!=actual.Height)
            throw new Exception("IconFinder at "+click+" expected "+expected+" got "+actual);
        cases++;
    }
    private static void Paint(Graphics g,Rectangle r,Color color,int corner)
    {
        using(var path=new GraphicsPath())
        using(var brush=new SolidBrush(color))
        {
            int d=2*corner;
            path.AddArc(r.Left,r.Top,d,d,180,90);
            path.AddArc(r.Right-d,r.Top,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            path.CloseFigure();
            g.FillPath(brush,path);
        }
    }
    internal static void Run()
    {
        cases=0;
        foreach(int dpi in new[]{96,120,144,168,192})
        foreach(bool dark in new[]{true,false})
        {
            int n=44*dpi/96;
            using(var image=new Bitmap(n*6,n*4,dark?PixelFormat.Format32bppRgb:PixelFormat.Format32bppArgb))
            {
                var r=new Rectangle(n/2,n*2,n,n);
                using(var g=Graphics.FromImage(image))
                {
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    var bg=dark?Color.FromArgb(38,38,38):Color.FromArgb(242,245,244);
                    g.Clear(bg);
                    Paint(g,new Rectangle(r.X,n/2,n,n),Color.CadetBlue,n/6);
                    Paint(g,r,Color.FromArgb(232,108,27),n/6);
                    g.FillRectangle(Brushes.SteelBlue,r.Right+n/4,r.Y,n*2,n/6);
                    g.FillRectangle(dark?Brushes.DimGray:Brushes.White,r.Right+n/4,r.Y+n/3,n*3,n*2/3);
                    using(var b=new SolidBrush(bg))g.FillEllipse(b,r.X+n/3,r.Y+n/3,n/3,n/3);
                }
                Check(image,new Point(r.X+n/2,r.Y+n/2),dpi,r);
                Check(image,new Point(r.X+n/8,r.Y+n/3),dpi,r,n);
                Check(image,new Point(r.Right-3,r.Bottom-n/3),dpi,r);
                Check(image,new Point(r.X-4,r.Y+n/3),dpi,Rectangle.Empty);
                Check(image,new Point(r.Right+n,r.Y+n/2),dpi,Rectangle.Empty);
            }
        }
        foreach(int n in new[]{16,24,32,64,120,164})
        using(var image=new Bitmap(n*4,n*3,PixelFormat.Format24bppRgb))
        {
            var r=new Rectangle(n+1,n+2,n,n);
            using(var g=Graphics.FromImage(image))
            {
                g.Clear(Color.White);
                using(var noise=new LinearGradientBrush(r,Color.LightBlue,Color.SlateBlue,33f))g.FillRectangle(noise,r);
                g.FillEllipse(Brushes.LightPink,r.X+n/4,r.Y+n/4,n/2,n/2);
            }
            Check(image,new Point(r.X+n/2,r.Y+n/2),96,r);
            Check(image,new Point(r.Right,r.Bottom),96,Rectangle.Empty);
        }
        using(var image=new Bitmap(64,64))
        {
            Check(image,new Point(21,30),120,Rectangle.Empty);
            using(var g=Graphics.FromImage(image))
            using(var ramp=new LinearGradientBrush(new Rectangle(0,0,64,64),Color.Orange,Color.CornflowerBlue,0f))
                g.FillRectangle(ramp,0,0,64,64);
            Check(image,new Point(21,30),120,new Rectangle(0,0,64,64));
            Check(image,new Point(-1,30),120,Rectangle.Empty);
        }
        using(var image=new Bitmap(200,200))
        {
            using(var g=Graphics.FromImage(image))
            {
                g.Clear(Color.White);
                g.FillRectangle(Brushes.SlateGray,0,0,60,200);
            }
            Check(image,new Point(110,57),96,Rectangle.Empty);
        }
        using(var image=new Bitmap(400,230))
        {
            var box=new Rectangle(137,61,48,48);
            using(var g=Graphics.FromImage(image))
            {
                g.Clear(Color.FromArgb(235,237,242));
                g.FillRectangle(Brushes.DarkSlateGray,0,0,120,image.Height);
                for(int i=0;i<4;i++)
                {
                    g.FillRectangle(Brushes.CadetBlue,box.X+56*i,box.Y,48,48);
                    g.FillRectangle(Brushes.DarkOrange,box.X+56*i,box.Y+56,48,48);
                    g.FillEllipse(Brushes.LemonChiffon,box.X+56*i+10,box.Y+8,24,24);
                }
                g.FillRectangle(Brushes.PeachPuff,0,14,64,64);
            }
            Check(image,new Point(17,34),96,new Rectangle(0,14,64,64));
            Check(image,new Point(146,91),96,box);
            Check(image,new Point(190,86),96,Rectangle.Empty);
            Check(image,new Point(307,129),96,new Rectangle(305,117,48,48));
            using(var stream=new System.IO.MemoryStream())
            {
                image.Save(stream,ImageFormat.Jpeg);
                stream.Position=0;
                using(var jpeg=new Bitmap(stream))
                    Check(jpeg,new Point(150,84),96,box,48,2);
            }
        }
        Console.WriteLine("PASS "+cases+" avatar clicks, blank areas, rounded corners, edge clicks, DPI, light and dark");
    }
}
