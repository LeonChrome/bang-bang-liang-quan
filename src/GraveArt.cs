using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// 生成本地替换头像。刻字由几何路径绘制，不依赖系统字体。
internal static class GraveArt
{
    internal static void Draw(Graphics g,Rectangle box)
    {
        if (box.Width<=0 || box.Height<=0) return;
        GraphicsState save=g.Save();
        try
        {
            g.SetClip(box,CombineMode.Intersect);
            int n=Math.Max(192,Math.Min(768,Math.Max(box.Width,box.Height)*3));
            using (var art=new Bitmap(n,n,PixelFormat.Format32bppPArgb))
            {
                using (var p=Graphics.FromImage(art))
                {
                    p.SmoothingMode=SmoothingMode.AntiAlias;
                    p.ScaleTransform(n/100f,n/100f);
                    Paint(p);
                }
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.DrawImage(art,box,0,0,n,n,GraphicsUnit.Pixel);
            }
        }
        finally{g.Restore(save);}
    }

    private static Color C(int rgb){return Color.FromArgb(unchecked((int)0xff000000)|rgb);}
    private static void Oval(Graphics g,int rgb,float x,float y,float w,float h)
    {
        using (var b=new SolidBrush(C(rgb))) g.FillEllipse(b,x,y,w,h);
    }
    private static void Fill(Graphics g,GraphicsPath p,int rgb)
    {
        using (var b=new SolidBrush(C(rgb))) g.FillPath(b,p);
    }
    private static void Shade(Graphics g,GraphicsPath p,int a,int b,float angle)
    {
        using (var brush=new LinearGradientBrush(p.GetBounds(),C(a),C(b),angle))g.FillPath(brush,p);
    }
    private static void Trace(Graphics g,GraphicsPath p,int rgb,float weight)
    {
        using (var pen=new Pen(C(rgb),weight))
        {
            pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
            g.DrawPath(pen,p);
        }
    }
    private static GraphicsPath Round(float x,float y,float w,float h,float radius)
    {
        var p=new GraphicsPath();
        float d=radius*2;
        p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
        p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);
        p.CloseFigure();return p;
    }
    private static GraphicsPath Slab(float x,float y,float w,float foot)
    {
        var p=new GraphicsPath();
        p.AddLine(x,foot,x,y+w/2);p.AddArc(x,y,w,w,180,180);
        p.AddLine(x+w,y+w/2,x+w,foot);p.CloseFigure();return p;
    }
    private static void Spark(Graphics g,float x,float y,float d)
    {
        using(var p=new GraphicsPath())
        {
            p.AddBezier(x,y-d,x+1,y-1,x+1,y-1,x+d*.8f,y);
            p.AddBezier(x+d*.8f,y,x+1,y+1,x+1,y+1,x,y+d);
            p.AddBezier(x,y+d,x-1,y+1,x-1,y+1,x-d*.8f,y);
            p.AddBezier(x-d*.8f,y,x-1,y-1,x-1,y-1,x,y-d);
            Fill(g,p,0xffedb3);
        }
    }
    private static void Leaf(Graphics g,float x,float y,float angle,float length,int rgb)
    {
        var s=g.Save();g.TranslateTransform(x,y);g.RotateTransform(angle);
        using(var p=new GraphicsPath())
        {
            p.AddBezier(0,1,-6,-3,-5,-length*.7f,0,-length);
            p.AddBezier(0,-length,6,-length*.78f,4,-5,0,1);
            Fill(g,p,rgb);
        }
        g.Restore(s);
    }
    private static void Letters(Graphics g)
    {
        using(var p=new GraphicsPath())
        {
            p.AddLine(28,55,28,37);p.AddLine(28,37,33,37);
            p.AddBezier(33,37,41,37,41,47,33,47);p.AddLine(33,47,28,47);
            p.StartFigure();p.AddLine(33,47,39,55);
            p.StartFigure();p.AddLine(47.5f,37,47.5f,55);
            p.StartFigure();p.AddLine(55.5f,55,55.5f,37);
            p.AddLine(55.5f,37,61,37);p.AddBezier(61,37,69,37,69,48,61,48);
            p.AddLine(61,48,56,48);
            var saved=g.Save();g.TranslateTransform(0,1.65f);
            Trace(g,p,0xf6ffff,4.8f);g.Restore(saved);
            Trace(g,p,0x384e62,4.8f);
        }
    }
    private static void Paint(Graphics g)
    {
        using(var tile=Round(.3f,.3f,99.4f,99.4f,18))
        {
            Shade(g,tile,0x456776,0x152537,70);
            g.SetClip(tile,CombineMode.Intersect);
        }
        Spark(g,13,24,5.8f);Spark(g,83,13,5);Spark(g,91,29,2.7f);
        Oval(g,0x98bbc6,22,11,2.6f,2.6f);
        Oval(g,0x1c3e45,-4,78,108,28);
        Oval(g,0x477a65,2,74,97,23);
        Oval(g,0x6da37c,4,75,81,17);
        Oval(g,0x254b4f,13,79,78,13);
        using(var edge=Slab(24,11,59,79))
        {
            Shade(g,edge,0x9db8c8,0x48637c,90);
            Trace(g,edge,0x1e3848,2.2f);
        }
        using(var rim=Slab(17,8.3f,60,76))
        {
            Shade(g,rim,0xffffff,0x98afc4,70);
            Trace(g,rim,0x2a495b,1.4f);
        }
        using(var face=Slab(20.2f,12,53.6f,75))
            Shade(g,face,0xf0f7f5,0xb2c9d9,65);
        using(var p=new GraphicsPath())
        {
            p.AddArc(25,16,44,44,214,112);
            Trace(g,p,0x9db7c5,1.4f);
            p.Reset();p.AddLine(38,63,56,63);Trace(g,p,0x8ca7b7,1.8f);
        }
        Letters(g);
        Oval(g,0x9cb5c4,25,65,2.9f,2.9f);Oval(g,0x9cb5c4,29,68,1.4f,1.4f);
        using(var foot=Round(13,73,74,13,3))
        {
            Fill(g,foot,0x526d81);Trace(g,foot,0x253e51,1.6f);
        }
        using(var foot=Round(13,72,67,11,2))
            Shade(g,foot,0xc6d8e0,0x8ea7b9,90);
        using(var lip=Round(13,72,67,3,1.4f)) Fill(g,lip,0xe2eef0);
        Leaf(g,19,85,-45,18,0x86bd75);
        Leaf(g,21,84,-15,20,0xb3df86);
        Leaf(g,20,85,39,13,0x69b277);
        Leaf(g,80,85,48,16,0x8cc880);
        Leaf(g,80,84,-57,13,0x9dd47c);
        using(var pen=new Pen(C(0x467752),3.8f))g.DrawBezier(pen,79,85,83,78,83,71,80,65);
        using(var pen=new Pen(C(0xb9e78c),2.2f))g.DrawBezier(pen,79,85,83,78,83,71,80,65);
        Oval(g,0x528e6d,70,82,19,7);Oval(g,0x81bb68,22,82,12,6);
        Oval(g,0x92b27e,40,88,8,2.4f);Oval(g,0x96c183,56,87,6,1.8f);
        var saved=g.Save();g.TranslateTransform(80,62);
        for(int k=0;k<5;k++)
        {
            g.RotateTransform(72);
            Oval(g,0xffe272,-4,-11,8,11);
        }
        Oval(g,0xd68828,-4.6f,-4.6f,9.2f,9.2f);
        Oval(g,0xffba34,-3.5f,-3.6f,6,5.7f);
        g.Restore(saved);
    }
}
