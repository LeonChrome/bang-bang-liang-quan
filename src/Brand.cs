using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// 同一套贝塞尔轮廓用于窗口、通知区域、程序图标和横幅。
// 以目标像素数决定细节，在 16 和 20 像素下单独加重轮廓、去掉细缝。
internal static class Brand
{
    private const int Ink=0x191923, Red=0xf32b2b, Garnet=0xb40f23, Shade=0x781126;
    private const int Light=0xff7252, Ivory=0xfff9ee, Gold=0xffca38;
    private static Color C(int rgb){return Color.FromArgb(unchecked((int)0xff000000)|rgb);}
    private static PointF P(float x,float y){return new PointF(x,y);}
    private static void Draw(Graphics g,GraphicsPath p,int col,float line=0,int stroke=Ink)
    {
        if(col>=0)using(var b=new SolidBrush(C(col)))g.FillPath(b,p);
        if(line>0)using(var pen=new Pen(C(stroke),line){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})g.DrawPath(pen,p);
    }
    private static void Bezier(Graphics g,int fill,float weight,int line,params float[] a)
    {
        using(var path=new GraphicsPath())
        {
            for(int j=2;j<a.Length;j+=6)path.AddBezier(a[j-2],a[j-1],a[j],a[j+1],a[j+2],a[j+3],a[j+4],a[j+5]);
            if(fill>=0)path.CloseFigure();
            Draw(g,path,fill,weight,line);
        }
    }
    private static void Shape(Graphics g,int fill,float weight,int line,params float[] a)
    {
        using(var p=new GraphicsPath())
        {
            var v=new PointF[a.Length/2];
            for(int i=0;i<v.Length;i++)v[i]=P(a[2*i],a[2*i+1]);
            p.AddPolygon(v);Draw(g,p,fill,weight,line);
        }
    }
    private static void Star(Graphics g,float x,float y,float r,int color)
    {
        var p=new PointF[10];
        for(int i=0;i<10;i++)
        {
            double t=i*Math.PI/5;float a=(i%2==0?1:.46f)*r;
            p[i]=P(x+a*(float)Math.Sin(t),y-a*(float)Math.Cos(t));
        }
        using(var b=new SolidBrush(C(color)))g.FillPolygon(b,p);
    }
    private static GraphicsPath Glove()
    {
        var p=new GraphicsPath();
        p.AddBezier(-21,19,-24,10,-32,7,-33,-12);
        p.AddBezier(-33,-12,-35,-33,-28,-45,-9,-47);
        p.AddBezier(-9,-47,10,-49,27,-46,30,-31);
        p.AddBezier(30,-31,32,-23,31,-17,29,-12);
        p.AddBezier(29,-12,38,-8,38,5,32,11);
        p.AddBezier(32,11,28,16,22,18,19,22);
        p.AddBezier(19,22,8,25,-13,25,-21,19);p.CloseFigure();
        return p;
    }
    private static GraphicsPath Cuff()
    {
        var p=new GraphicsPath();
        p.AddBezier(-22,16,-10,18,10,18,21,16);
        p.AddBezier(21,16,25,16,25,20,24,24);
        p.AddLine(24,24,23,38);
        p.AddBezier(23,38,23,43,20,44,15,44);
        p.AddBezier(15,44,2,45,-16,44,-21,43);
        p.AddBezier(-21,43,-24,42,-25,41,-25,38);
        p.AddLine(-25,38,-25,20);p.AddBezier(-25,20,-25,18,-24,16,-22,16);p.CloseFigure();
        return p;
    }
    private static void Leather(Graphics g,int pixels,bool outline)
    {
        bool tiny=pixels<=24,large=pixels>=44;
        float w=tiny?5.3f:pixels<40?4.3f:3.4f;
        using(var glove=Glove())
        using(var cuff=Cuff())
        {
            if(outline)
            {
                Draw(g,glove,Ivory,w+(tiny?5:3.6f),Ivory);
                Draw(g,cuff,Ivory,w+(tiny?5:3.6f),Ivory);
            }
            Draw(g,glove,Red);
            var saved=g.Save();g.SetClip(glove,CombineMode.Intersect);
            Bezier(g,Garnet,0,Ink, -34,-15,-29,7,-3,8,10,-10,21,-26,18,-36,12,-50,
                63,-44,43,17,30,32,11,38,-32,33,-34,-15);
            Bezier(g,Shade,0,Ink, -18,6,-5,11,8,5,12,-5,18,-19,28,-13,34,-31,42,6,33,16,18,22,-2,30,-20,20,-18,6);
            Bezier(g,Light,0,Ink, -31,-9,-35,-42,-20,-47,0,-46,8,-46,12,-43,15,-41,-6,-42,-24,-37,-31,-9);
            // 拳峰上的大块反光，在缩小后仍清楚。
            Bezier(g,Ivory,0,Ink,-26,-24,-25,-35,-13,-42,-5,-39,-4,-33,-17,-36,-24,-21,-25,-20,-27,-21,-26,-24);
            if(large)
            {
                Bezier(g,Ivory,0,Ink,0,-40,7,-42,9,-37,4,-37,0,-37,-2,-38,0,-40);
                Bezier(g,Light,0,Ink,-26,-14,-26,-19,-22,-20,-22,-16,-22,-12,-25,-11,-26,-14);
                Bezier(g,Ink,0,Ink,24,-30,24,-24,22,-21,17,-17,23,-19,26,-24,24,-30);
                Bezier(g,Garnet,0,Ink,-28,-5,-20,-3,-14,-5,-8,-7,-16,-1,-23,-1,-28,-5);
                Bezier(g,Ink,0,Ink,-25,2,-15,10,-10,8,-6,14,-13,12,-21,10,-25,2);
                Bezier(g,Ink,0,Ink,-7,12,1,11,3,6,6,5,5,10,-1,13,-7,12);
            }
            // 分开的拇指和掌心折线决定拳套的轮廓。
            Bezier(g,Red,0,Ink, 3,15,13,9,12,-8,22,-12,30,-16,36,-10,37,-5,42,7,34,19,15,20,7,20,5,20,3,15);
            Bezier(g,Garnet,0,Ink, 4,16,20,15,36,7,32,-10,46,-1,35,18,18,23,7,22,3,21,4,16);
            Bezier(g,Light,0,Ink,13,5,14,-4,22,-15,29,-11,31,-10,31,-7,26,-7,20,-6,16,1,13,5);
            Bezier(g,-1,tiny?5:3,Ink, 5,13,14,9,12,-8,22,-12,25,-13,28,-13,31,-11);
            if(!tiny)Bezier(g,-1,2.2f,Ivory,19,-5,20,-8,24,-10,26,-10);
            g.Restore(saved);Draw(g,glove,-1,w);
            Draw(g,cuff,Red);
            saved=g.Save();g.SetClip(cuff,CombineMode.Intersect);
            Shape(g,Garnet,0,Ink,9,14,28,14,27,47,-21,47,5,40);
            Shape(g,Shade,0,Ink,15,14,28,14,28,48,13,48,18,31);
            if(!tiny)Bezier(g,-1,2.2f,Light,-20,21,-12,21,-8,22,-3,22);
            using(var strap=new GraphicsPath())
            {
                strap.AddBezier(-28,22,-18,24,-8,24,3,23);
                strap.AddBezier(3,23,8,23,8,26,8,30);
                strap.AddBezier(8,30,8,36,8,39,4,39);
                strap.AddBezier(4,39,-8,40,-21,39,-28,37);strap.CloseFigure();
                Draw(g,strap,Ivory,tiny?0:2);
            }
            if(!tiny)Star(g,-4,31,6.8f,Ink);
            if(large)
            {
                Bezier(g,-1,1.5f,Garnet,-21,29,-18,29,-17,29,-14,29);
                Bezier(g,-1,1.5f,Garnet,-21,33,-17,33,-16,33,-14,33);
            }
            g.Restore(saved);Draw(g,cuff,-1,w);
        }
    }
    private static void Paint(Graphics g,Rectangle box,int pixels,bool poster)
    {
        var st=g.Save();
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TranslateTransform(box.X,box.Y);g.ScaleTransform(box.Width/100f,box.Height/100f);
        if(!poster && pixels>24)
        {
            Shape(g,Gold,1.85f,Ink,2,35,37,14,29,25,43,27,9,47,19,35);
            Shape(g,Red,1.5f,Ink,5,53,28,39,24,47);
            if(pixels>=44)
            {
                Shape(g,Gold,1.45f,Ink,81,16,87,3,92,6);
                Shape(g,Gold,1.45f,Ink,88,22,97,14,99,19);
                Shape(g,Gold,1.45f,Ink,71,12,72,3,77,3);
                Shape(g,Gold,1.75f,Ink,57,90,75,78,73,84,93,75,75,92,77,87);
            }
        }
        g.TranslateTransform(49.5f,53f);
        g.RotateTransform(poster?64f:46f);g.ScaleTransform(poster?1f:.912f,poster?1f:.912f);
        Leather(g,pixels,true);
        g.Restore(st);
    }
    internal static void Mark(Graphics g,Rectangle box){Paint(g,box,box.Width,false);}
    internal static void Hero(Graphics g,Rectangle box){Paint(g,box,box.Width,true);}
    internal static Bitmap Master(int n)
    {
        var target=new Bitmap(n,n,PixelFormat.Format32bppArgb);
        int s=n<=32?8:4;
        using(var large=new Bitmap(n*s,n*s,PixelFormat.Format32bppArgb))
        {
            using(var g=Graphics.FromImage(large))Paint(g,new Rectangle(0,0,n*s,n*s),n,false);
            using(var g=Graphics.FromImage(target))
            {
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.Half;
                g.DrawImage(large,new Rectangle(0,0,n,n),0,0,n*s,n*s,GraphicsUnit.Pixel);
            }
        }
        return target;
    }
#if MAKEICON
    public static void Main()
    {
        int[] sizes={16,20,24,32,40,48,64,96,128,256};
        var frames=new byte[sizes.Length][];
        for(int i=0;i<sizes.Length;i++)
        using(var small=Master(sizes[i]))
        using(var stream=new MemoryStream())
        {
            small.Save(stream,ImageFormat.Png);frames[i]=stream.ToArray();
        }
        using(var f=new BinaryWriter(File.Create("Quiet.ico")))
        {
            f.Write((short)0);f.Write((short)1);f.Write((short)sizes.Length);
            int off=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++)
            {
                f.Write((byte)sizes[i]);f.Write((byte)sizes[i]);f.Write((short)0);
                f.Write((short)1);f.Write((short)32);f.Write(frames[i].Length);f.Write(off);off+=frames[i].Length;
            }
            foreach(var frame in frames)f.Write(frame);
        }
    }
#endif
}
