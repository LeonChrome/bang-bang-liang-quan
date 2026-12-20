using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

// 离线合成群聊。位移只用于移动源画面，所有遮罩与图标均来自产品的逐帧结果。
internal static class ScrollMovie71
{
    private const int W=640,H=390,Header=64,Body=H-Header,Side=80;
    private const int Travel=400,Leg=73,Pause=10,Delay=3;
    private const int Frames=(Leg+Pause)*2;
    private static readonly Rectangle Area=new Rectangle(0,Header,W,Body);

    internal static void Export(string path,Mood mode)
    {
        using(var scene=DemoScene.Create())
        using(var tape=MakeTape(scene))
        {
            var movie=new Movie(tape,mode);
            GifExport7.Write(path,W,H,Frames,Delay,movie.Render);
        }
    }

    private static int Scroll(int frame)
    {
        int leg=Leg+Pause;
        double t=Math.Min(1,Math.Max(0,(frame%leg-Pause/2)/(double)Leg));
        int shift=(int)Math.Round(.5*Travel*(1-Math.Cos(Math.PI*t)));
        return frame<leg?shift:Travel-shift;
    }

    private sealed class Movie
    {
        private readonly Mood mode;
        private readonly byte[] source,frame=new byte[4*W*H];
        private readonly byte[] left=new byte[4*Body*Side],right=new byte[4*Body*Side];
        private readonly List<Avatar> members=new List<Avatar>();
        private readonly FrameFilter filter=new FrameFilter();
        private readonly Continuation trail=new Continuation();
        private readonly ScrollHistory history=new ScrollHistory();
        private readonly CowStage stage=new CowStage();
        private readonly CanvasPixels canvas=new CanvasPixels(W,Body);
        internal Movie(Bitmap tape,Mood mode)
        {
            this.mode=mode;
            source=new byte[4*W*tape.Height];
            var data=tape.LockBits(new Rectangle(0,0,W,tape.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            try
            {
                for(int y=0;y<tape.Height;y++)
                    Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),source,4*y*W,4*W);
            }
            finally{tape.UnlockBits(data);}
            Buffer.BlockCopy(source,0,frame,0,4*Header*W);
            var cloud=new Avatar {X=24,W=46,H=46,Pixels=new byte[4*46*46],Celebrated=true};
            for(int y=0;y<46;y++)
                Buffer.BlockCopy(source,4*(W*(191+y)+cloud.X),cloud.Pixels,4*y*46,4*46);
            members.Add(cloud);
        }
        internal Bitmap Render(int n)
        {
            int shift=Scroll(n);
            Buffer.BlockCopy(source,4*(Header+shift)*W,frame,4*Header*W,4*Body*W);
            for(int y=0;y<Body;y++)
            {
                int start=4*W*(Header+y);
                Buffer.BlockCopy(frame,start,left,4*Side*y,4*Side);
                Buffer.BlockCopy(frame,start+4*(W-Side),right,4*Side*y,4*Side);
            }
            var direct=filter.Filter(left,right,Side,Body,members);
            var rows=filter.Rows;
            var bands=trail.Protect(frame,W,Area,Side,direct,rows,filter.Hits);
            history.Align(frame,W,Area,Side,bands,rows,filter.Hits);
            stage.Feed(n*Delay*10L,mode,Area.Size,filter.Color,history.Visible,members,members,false,history);
            canvas.Compose(frame,W,0,Header,bands,filter.Color,stage);
#if CHECKSCROLL71
            ScrollCheck71.Verify(n,shift,mode,bands,frame,canvas.Pixels,filter.Color);
#endif

            var output=new Bitmap(W,H,PixelFormat.Format32bppRgb);
            var bits=output.LockBits(new Rectangle(0,0,W,H),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
            try
            {
                Marshal.Copy(frame,0,bits.Scan0,4*Header*W);
                Marshal.Copy(canvas.Pixels,0,IntPtr.Add(bits.Scan0,4*Header*W),canvas.Pixels.Length);
            }
            finally{output.UnlockBits(bits);}
            using(var g=Graphics.FromImage(output))
            {
                g.SetClip(Area);
                g.TranslateTransform(0,Header);
                CowArt.Paint(g,stage,canvas.Layout);
            }
            return output;
        }
    }

    private static Bitmap MakeTape(Bitmap scene)
    {
        var tape=new Bitmap(W,H+Travel,PixelFormat.Format32bppRgb);
        using(var g=Graphics.FromImage(tape))
        {
            g.Clear(Color.FromArgb(242,245,244));
            g.DrawImageUnscaled(scene,0,0);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            Message(g,scene,391,3,"山雀","10:27","大树下有空位，野餐垫铺好了。");
            Message(g,scene,491,0,"小橘子","10:28","我去东门接你吧！");
            Message(g,scene,591,1,"乌云","10:29","这次可别又走错门了。");
            Message(g,scene,691,2,"我","10:30","看见你们了，树下见！");
        }
        return tape;
    }
    private static Color C(int rgb){return Color.FromArgb(unchecked((int)0xff000000)|rgb);}
    private static void Text(Graphics g,string value,int x,int cy,int size,bool bold,int color)
    {
        using(var font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(C(color)))
        using(var fmt=new StringFormat(StringFormat.GenericTypographic))
        {
            fmt.LineAlignment=StringAlignment.Center;
            g.DrawString(value,font,brush,new RectangleF(x,cy-16,350,32),fmt);
        }
    }
    private static GraphicsPath Round(float x,float y,float w,float h)
    {
        var path=new GraphicsPath();
        path.AddArc(x,y,24,24,180,90);path.AddArc(x+w-24,y,24,24,270,90);
        path.AddArc(x+w-24,y+h-24,24,24,0,90);path.AddArc(x,y+h-24,24,24,90,90);
        path.CloseFigure();return path;
    }
    private static void Bird(Graphics g,int top)
    {
        var state=g.Save();
        g.TranslateTransform(24,top);
        using(var path=Round(.2f,.2f,45.6f,45.6f))
        using(var sky=new LinearGradientBrush(new Point(7,0),new Point(35,46),C(0xcbeeff),C(0x8dc7ed)))
            g.FillPath(sky,path);
        using(var shadow=new SolidBrush(C(0x75b0da)))g.FillEllipse(shadow,9,35,26,4);
        using(var wing=new SolidBrush(C(0x345379)))
        using(var feather=new SolidBrush(C(0x577da8)))
        using(var belly=new SolidBrush(C(0xfff8de)))
        using(var beak=new SolidBrush(C(0xe69c39)))
        {
            g.FillPolygon(wing,new[]{new Point(5,25),new Point(20,30),new Point(12,34)});
            g.FillEllipse(feather,10,9,26,28);
            g.FillEllipse(belly,14,16,22,20);
            g.FillEllipse(wing,9,21,13,9);
            g.FillEllipse(wing,27,18,3.5f,4);
            g.FillPolygon(beak,new[]{new Point(34,20),new Point(41,23),new Point(34,25)});
        }
        g.Restore(state);
    }
    private static void Message(Graphics g,Bitmap scene,int top,int kind,string name,string time,string line)
    {
        bool mine=kind==2;
        int avatarX=mine?570:24;
        if(kind==3)Bird(g,top);
        else g.DrawImage(scene,new Rectangle(avatarX,top,46,46),avatarX,91+100*kind,46,46,GraphicsUnit.Pixel);
        Text(g,name,mine?540:85,top+8,14,true,0x536b64);
        Text(g,time,mine?487:96+name.Length*14,top+8,13,false,0x879991);
        int w=32+line.Length*17,x=mine?554-w:86,y=top+23,tip=mine?554:86,dir=mine?1:-1;
        using(var shadow=new SolidBrush(Color.FromArgb(13,19,75,55)))
        using(var path=Round(x,y+1.7f,w,44))g.FillPath(shadow,path);
        using(var brush=new SolidBrush(C(mine?0xbbefcf:0xffffff)))
        using(var path=Round(x,y,w,44))
        {
            g.FillPolygon(brush,new[]{new Point(tip-dir*3,y+10),new Point(tip+dir*8,y+15),new Point(tip-dir*2,y+23)});
            g.FillPath(brush,path);
        }
        Text(g,line,x+16,top+45,17,false,mine?0x154b3b:0x20322e);
    }
}
