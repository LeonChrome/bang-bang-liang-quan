using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

// 固定尺寸的本地演示，角色、图案和聊天内容均为虚构。
internal static class DemoScene
{
    internal static Bitmap Create()
    {
        var canvas=new Bitmap(640,390,PixelFormat.Format32bppRgb);
        using(var g=Graphics.FromImage(canvas))
        {
            g.Clear(C(0xf2f5f4));
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            using(var bar=new SolidBrush(C(0xffffff)))g.FillRectangle(bar,0,0,640,63);
            using(var line=new Pen(C(0xe1e9e5)))g.DrawLine(line,0,63,640,63);
            Text(g,"周末野餐群",23,31,180,21,true,0x1c3731,false);
            Text(g,"(8)",137,32,60,16,false,0x748b83,false);
            Rect(g,516,17,100,29,14,0xe5f5ed);
            Oval(g,530,28,7,7,0x188560);
            Text(g,"本地演示",546,31,69,13,true,0x176548,false);

            Avatar(g,24,91,0);
            Text(g,"小橘子",85,99,80,14,true,0x536b64,false);
            Text(g,"10:24",138,99,60,13,false,0x879991,false);
            Bubble(g,86,114,272,false);
            Text(g,"公园东门见，我带了三明治！",102,136,232,17,false,0x20322e,false);
            Sandwich(g,322,126);

            // 中间消息完整落在 y = [171, 266)，头像为 24,191,46,46。
            Avatar(g,24,191,1);
            Text(g,"乌云",85,199,80,14,true,0x536b64,false);
            Text(g,"10:25",124,199,60,13,false,0x879991,false);
            Bubble(g,86,214,183,false);
            Text(g,"怎么又是你迟到啊？",102,236,166,17,false,0x20322e,false);

            Avatar(g,570,291,2);
            Text(g,"10:26",467,299,54,13,false,0x879991,true);
            Text(g,"我",526,299,28,14,true,0x536b64,true);
            Bubble(g,313,314,241,true);
            Text(g,"我带了冰西瓜，马上到！",330,336,198,17,false,0x154b3b,false);
            Melon(g,517,325);
        }
        return canvas;
    }

    private static Color C(int rgb){return Color.FromArgb(unchecked((int)0xff000000)|rgb);}
    private static GraphicsPath Rounded(float x,float y,float w,float h,float radius)
    {
        var p=new GraphicsPath();
        float d=2*radius;
        p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
        p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);
        p.CloseFigure();return p;
    }
    internal static void Rect(Graphics g,float x,float y,float w,float h,float radius,int rgb)
    {
        using(var p=Rounded(x,y,w,h,radius))
        using(var b=new SolidBrush(C(rgb)))g.FillPath(b,p);
    }
    internal static void Oval(Graphics g,float x,float y,float w,float h,int rgb)
    {
        using(var b=new SolidBrush(C(rgb)))g.FillEllipse(b,x,y,w,h);
    }
    internal static void Poly(Graphics g,int rgb,params float[] xy)
    {
        PointF[] points=new PointF[xy.Length/2];
        for(int i=0;i<points.Length;i++)points[i]=new PointF(xy[2*i],xy[2*i+1]);
        using(var b=new SolidBrush(C(rgb)))g.FillPolygon(b,points);
    }
    private static void Stroke(Graphics g,int rgb,float weight,params float[] xy)
    {
        using(var p=new Pen(C(rgb),weight))
        {
            p.StartCap=p.EndCap=LineCap.Round;
            if(xy.Length==4)g.DrawLine(p,xy[0],xy[1],xy[2],xy[3]);
            else g.DrawBezier(p,xy[0],xy[1],xy[2],xy[3],xy[4],xy[5],xy[6],xy[7]);
        }
    }
    internal static void Text(Graphics g,string s,int x,int center,int w,int size,bool bold,int rgb,bool right)
    {
        using(var font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(C(rgb)))
        using(var f=new StringFormat(StringFormat.GenericTypographic))
        {
            f.LineAlignment=StringAlignment.Center;
            f.Alignment=right?StringAlignment.Far:StringAlignment.Near;
            f.FormatFlags|=StringFormatFlags.NoWrap;
            g.DrawString(s,font,b,new RectangleF(x,center-16,w,32),f);
        }
    }
    internal static void Bubble(Graphics g,int x,int y,int w,bool mine)
    {
        int fill=mine?0xbbefcf:0xffffff;
        using(var p=Rounded(x,y+1.7f,w,44,12))
        using(var shadow=new SolidBrush(Color.FromArgb(13,19,75,55)))g.FillPath(shadow,p);
        int edge=mine?x+w:x,k=mine?1:-1;
        Poly(g,fill,edge-k*3,y+10,edge+k*8,y+15,edge-k*2,y+23);
        Rect(g,x,y,w,44,12,fill);
    }
    internal static void Avatar(Graphics g,int x,int y,int kind)
    {
        GraphicsState s=g.Save();
        g.SetClip(new Rectangle(x,y,46,46),CombineMode.Intersect);
        g.TranslateTransform(x,y);
        int top=kind==0?0xffe7b4:kind==1?0xe1d6ff:0xb5eedc;
        int low=kind==0?0xffc271:kind==1?0xa091dd:0x67c9af;
        using(var p=Rounded(.2f,.2f,45.6f,45.6f,12))
        using(var grad=new LinearGradientBrush(new Point(8,0),new Point(39,46),C(top),C(low)))
        {
            g.FillPath(grad,p);g.SetClip(p,CombineMode.Intersect);
        }
        if(kind==0)
        {
            Oval(g,10,36,26,4,0xebb067);
            Oval(g,7,12,32,26,0xe88429);
            Oval(g,7.5f,11,30.5f,25,0xff9f27);
            Stroke(g,0x78562b,2,23,14,22,8);
            Stroke(g,0x3e8251,4,22,11,25,6,29,6,32,7);
            Stroke(g,0x72a74f,3,23,11,26,12,30,10,33,7);
            Oval(g,12,16,5,3,0xffdb8a);
            Oval(g,15.5f,22,2.9f,4,0x5d3a28);Oval(g,27.5f,22,2.9f,4,0x5d3a28);
            Oval(g,12,26,5,2.6f,0xf26d42);Oval(g,29,26,5,2.6f,0xf26d42);
            Stroke(g,0x623b26,1.5f,20,26,21,29,25,29,26,26);
        }
        else if(kind==1)
        {
            Oval(g,5,16,16,14,0x494570);
            Oval(g,13,8,22,22,0x494570);
            Oval(g,27,16,14,14,0x494570);
            Rect(g,10,22,26,9,4.5f,0x494570);
            Oval(g,6,15,15,13,0x656296);
            Oval(g,13,7,21,20,0x656296);
            Oval(g,26,14,14,14,0x656296);
            Rect(g,10,19,26,9,4.5f,0x656296);
            Stroke(g,0x9692c2,2,18,12,19,11,21,10,24,10);
            Stroke(g,0xfff8ee,2,14,18,19,20);
            Stroke(g,0xfff8ee,2,27,20,32,18);
            Stroke(g,0xfff8ee,1.5f,20,25,21,22,25,22,26,25);
            Poly(g,0xffdc61,21,29,28,29,24,33,28,33,18,42,21,35,17,35);
            Stroke(g,0xe9e8ff,1.6f,12,32,10,35);Stroke(g,0xe9e8ff,1.6f,35,32,33,35);
        }
        else
        {
            Oval(g,26,6,12,12,0xffe18e);
            Poly(g,0x60b7a7,0,27,11,12,24,25,32,18,46,28,46,46,0,46);
            Oval(g,-8,25,61,35,0x257f70);
            Poly(g,0xfff4d6,8,36,22,14,37,36);
            Poly(g,0xffba65,22,14,36,36,40,33,28,14);
            Poly(g,0x24645b,15,36,22,23,29,36);
            Stroke(g,0xcf784a,1.5f,20,11,23,16);
            Stroke(g,0xcf784a,1.5f,24,11,21,16);
            Oval(g,4,37,3,2,0xffdfa0);Oval(g,35,39,2,2,0xffdfa0);
        }
        g.Restore(s);
    }
    private static void Sandwich(Graphics g,int x,int y)
    {
        var s=g.Save();g.TranslateTransform(x,y);
        Poly(g,0xbc783e,0,10,18,11,18,17,1,17);
        Poly(g,0xf1b75c,0,7,18,7,18,14,1,14);
        Stroke(g,0xd76446,2.2f,2,12,16,12);
        Stroke(g,0x79ab4b,3,1,10,5,7,10,13,18,10);
        Poly(g,0xe39b46,0,10,9,1,19,9,19,11,0,11);
        Poly(g,0xffdb8b,0,9,9,1,19,9);
        g.Restore(s);
    }
    private static void Melon(Graphics g,int x,int y)
    {
        var s=g.Save();g.TranslateTransform(x+10,y+10);g.RotateTransform(-18);
        using(var b=new SolidBrush(C(0x27785b)))g.FillPie(b,-11,-9,22,19,0,180);
        using(var b=new SolidBrush(C(0xf2f6ba)))g.FillPie(b,-9.6f,-9,19.2f,17.6f,0,180);
        using(var b=new SolidBrush(C(0xef6c59)))g.FillPie(b,-9,-8,18,15,0,180);
        Oval(g,-5,1,1.4f,2,0x713d43);Oval(g,0,3,1.4f,2,0x713d43);Oval(g,4,1,1.4f,2,0x713d43);
        g.Restore(s);
    }
}
