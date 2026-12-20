using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// Optional art build. The application uses the supplied Press.png without running Blender.
// csc /nologo /r:System.Drawing.dll PackPress.cs
// PackPress.exe path-to-frames
// Rows are 9 cells wide. Keep the 4-pixel transparent gutters: GDI+ interpolates across
// the source rectangle when the character is small or rotated.
internal static class PackPress
{
    static string Name(int frame)
    {
        if(frame<26)return frame.ToString("D3");
        if(frame<28)return "t_"+(frame-26);
        if(frame<52)return "p"+((frame-28)/8)+"_"+((frame-28)%8);
        if(frame<64)return "k_"+(frame-52);
        return "w_"+(frame-64);
    }
    public static void Main(string[] args)
    {
        string dir=args.Length==0?"frames":args[0];
        using(var atlas=new Bitmap(9*208,8*188,PixelFormat.Format32bppArgb))
        {
            using(var g=Graphics.FromImage(atlas))
            {
                g.CompositingMode=CompositingMode.SourceCopy;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                for(int i=0;i<72;i++)
                using(var b=new Bitmap(Path.Combine(dir,Name(i)+".png")))
                {
                    if(b.Width!=640 || b.Height!=576)throw new InvalidDataException(Name(i));
                    var target=new Rectangle((i%9)*208+4,(i/9)*188+4,200,180);
                    g.DrawImage(b,target,0,0,b.Width,b.Height,GraphicsUnit.Pixel);
                }
            }
            atlas.Save("Press.png",ImageFormat.Png);
        }
    }
}
