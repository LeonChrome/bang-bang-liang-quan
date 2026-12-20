using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

// 仅用于构建预览页，图标和颜色使用程序中的同一份资源。
internal static class Identity81
{
    private static void Text(Graphics g,string value,string family,float size,Color c,float x,float y,bool bold)
    {
        using(var font=new Font(family,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(c))
        using(var style=StringFormat.GenericTypographic)g.DrawString(value,font,brush,x,y,style);
    }
    private static void Slash(Graphics g,Color c,int x,int y,int w,int h)
    {
        int d=h/3;
        using(var b=new SolidBrush(c))g.FillPolygon(b,new Point[]{new Point(x+d,y),new Point(x+w+d,y),new Point(x+w,y+h),new Point(x,y+h)});
    }
    private static void IconAt(Graphics g,int x,int y,int n)
    {
        using(var img=Brand.Master(n))g.DrawImageUnscaled(img,x-n/2,y-n/2);
    }
    public static void Save()
    {
        const string zh="Microsoft YaHei UI",en="Arial",mono="Consolas";
        var vivid=Color.FromArgb(243,43,43);
        using(var image=new Bitmap(1184,520,PixelFormat.Format32bppRgb))
        using(var g=Graphics.FromImage(image))
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            g.Clear(Theme.Ink);
            using(var b=new SolidBrush(Theme.Paper))g.FillRectangle(b,0,0,696,360);
            g.FillRectangle(Brushes.White,0,360,1184,160);
            IconAt(g,179,180,272);
            Slash(g,Theme.Ink,360,84,7,26);
            Slash(g,Theme.Red,371,84,9,26);
            Slash(g,Theme.Gold,384,84,98,26);
            Text(g,"VER.  8.6",mono,17,Theme.Ink,397,87,true);
            Text(g,"爱与和平",zh,67,Theme.Ink,355,129,true);
            Text(g,"L O V E   &   P E A C E",en,23,Theme.Ink,361,233,true);
            Text(g,"红拳套",zh,26,Color.White,754,59,true);
            Slash(g,Theme.Gold,1062,64,28,19);
            Slash(g,vivid,1095,64,20,19);
            Slash(g,Color.White,1120,64,9,19);
            using(var p=new Pen(Color.FromArgb(76,76,87)))g.DrawLine(p,754,119,1132,119);
            int[] sizes={96,64,32,16},xs={804,932,1032,1112};
            for(int i=0;i<sizes.Length;i++)
            {
                IconAt(g,xs[i],205,sizes[i]);
                Text(g,sizes[i]+" px",mono,17,Color.FromArgb(215,215,219),xs[i]-22,280,false);
            }
            string[] names={"拳套红","墨黑","闪电金","暖白"},codes={"#F32B2B","#202129","#FFCC40","#F7F6F4"};
            Color[] colors={vivid,Theme.Ink,Theme.Gold,Theme.Paper};
            for(int i=0;i<4;i++)
            {
                int x=66+280*i;
                Slash(g,colors[i],x,407,64,64);
                Text(g,names[i],zh,22,Theme.Ink,x+107,409,true);
                Text(g,codes[i],mono,18,Theme.Sub,x+107,446,false);
            }
            image.Save("identity81.png",ImageFormat.Png);
        }
    }
}
