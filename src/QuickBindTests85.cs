using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class QuickBindTests85
{
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static int U(int n,int dpi){return (int)Math.Round(n*dpi/96.0);}
    static void Check(bool ok,string text)
    {
        if(!ok)throw new InvalidOperationException("QuickBind85 "+text);
    }
    static Avatar Pattern(int seed)
    {
        var rng=new Random(seed);
        var icon=new Avatar{W=36,H=36,Pixels=new byte[36*36*4]};
        for(int k=0;k<icon.Pixels.Length;k++)
            icon.Pixels[k]=(byte)(k%4==3?255:seed==0?123:rng.Next(24,185));
        return icon;
    }
    static Rectangle Row(Bitmap image,Rectangle area,Avatar a,int dpi,int x,int y,bool bubble)
    {
        var box=new Rectangle(area.X+U(x,dpi),area.Y+U(y,dpi),U(36,dpi),U(36,dpi));
        var fit=AvatarLibrary.Fit(a,box);
        var bits=image.LockBits(box,ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
        try
        {
            for(int j=0;j<box.Height;j++)
                Marshal.Copy(fit.Pixels,j*4*fit.W,IntPtr.Add(bits.Scan0,bits.Stride*j),4*fit.W);
        }
        finally{image.UnlockBits(bits);}
        if(bubble)using(var g=Graphics.FromImage(image))
            g.FillRectangle(Brushes.White,box.Right+U(9,dpi),box.Y+U(3,dpi),U(138,dpi),U(35,dpi));
        return box;
    }
    static void Synthetic(int dpi)
    {
        var area=new Rectangle(45,62,U(560,dpi),U(330,dpi));
        using(var image=new Bitmap(area.Right,area.Bottom+U(90,dpi),PixelFormat.Format32bppRgb))
        using(var room=new Room(1,"test"))
        {
            using(var g=Graphics.FromImage(image))g.Clear(Color.WhiteSmoke);
            var good=Pattern(1);var solid=Pattern(0);
            var want=Row(image,area,good,dpi,8,50,true);
            Check(QuickBind85.Find(image,area,dpi,room).IsEmpty,"empty");
            room.Members.Add(Pattern(2));
            Check(QuickBind85.Find(image,area,dpi,room).IsEmpty,"different");
            room.Members.Add(good);
            var got=QuickBind85.Find(image,area,dpi,room);
            Check(got==want,"dpi="+dpi+" got "+got+" want "+want);
            Row(image,area,good,dpi,8,115,true);
            Check(QuickBind85.Find(image,area,dpi,room)==want,"repeat");
            room.Members.Add(Pattern(1));
            Check(QuickBind85.Find(image,area,dpi,room).IsEmpty,"duplicate");
            room.Members.RemoveAt(2);
            Row(image,area,good,dpi,22,190,true);
            Check(QuickBind85.Find(image,area,dpi,room).IsEmpty,"ambiguous");
            using(var g=Graphics.FromImage(image))g.Clear(Color.WhiteSmoke);
            Row(image,area,good,dpi,8,-8,true);
            Row(image,area,good,dpi,8,338,true);
            Row(image,area,good,dpi,105,70,true);
            Row(image,area,good,dpi,8,140,false);
            Row(image,area,solid,dpi,8,210,true);
            room.Members.Add(solid);
            Check(QuickBind85.Find(image,area,dpi,room).IsEmpty,"clipped / outside / attachment / isolated / plain");
            using(var g=Graphics.FromImage(image))g.Clear(Color.WhiteSmoke);
            var smooth=Pattern(0);
            for(int i=0;i<36*36;i++)
                for(int c=0;c<3;c++)smooth.Pixels[i*4+c]=(byte)(31+2*(i/36+i%36));
            room.Members.Add(smooth);
            Row(image,area,smooth,dpi,8,50,true);
            Row(image,area,good,dpi,8,140,false);
            Row(image,area,Pattern(7),dpi,56,140,false);
            Check(QuickBind85.Find(image,area,dpi,room).IsEmpty,"smooth gradient / textured attachment");
        }
    }
    static void Demo(int dpi)
    {
        using(var mock=new Practice())
        using(var room=new Room(1,"test"))
        {
            typeof(Practice).GetMethod("ScalePractice",Hidden).Invoke(mock,new object[]{dpi});
            typeof(Practice).GetField("sidebar",Hidden).SetValue(mock,true);
            using(var image=new Bitmap(mock.ClientSize.Width,mock.ClientSize.Height,PixelFormat.Format32bppRgb))
            {
                using(var g=Graphics.FromImage(image))
                using(var args=new PaintEventArgs(g,new Rectangle(Point.Empty,image.Size)))
                {
                    g.Clear(Color.White);
                    typeof(Practice).GetMethod("OnPaint",Hidden).Invoke(mock,new object[]{args});
                }
                var local=new Rectangle(U(20,dpi),U(104,dpi),U(44,dpi),U(44,dpi));
                var abs=local;abs.Offset(U(64,dpi),U(64,dpi));
                var a=new Avatar{W=abs.Width,H=abs.Height,Pixels=new byte[4*abs.Width*abs.Height]};
                Strip.Read(image,abs,a.Pixels);room.Members.Add(a);
                for(int i=0;i<5;i++)
                using(var picker=new Picker(new IntPtr(1080),new Rectangle(Point.Empty,image.Size),
                    Rectangle.Empty,Rectangle.Empty,dpi,i!=1,null,0,i==2?null:room))
                {
                    if(i==4)room.Members[0]=Pattern(9);
                    var frame=(Bitmap)image.Clone();var layout=new PointLayout(frame,dpi);
                    typeof(Picker).GetProperty("Preview").SetValue(picker,frame,null);
                    typeof(Picker).GetField("layout",Hidden).SetValue(picker,layout);
                    var click=new Point(U(108,dpi),U(18,dpi));
                    typeof(Picker).GetMethod("ChooseTitle",Hidden).Invoke(picker,
                        new object[]{click,i==3?layout.Title(click):Rectangle.Empty});
                    Check(!picker.IsHandleCreated && !picker.Area.IsEmpty,"offscreen");
                    if(i==0)Check(picker.AutoBound && picker.Result==local && picker.DialogResult==DialogResult.OK,
                        "picker "+dpi+" got "+picker.Result);
                    else Check(!picker.AutoBound && picker.DialogResult==DialogResult.None,"opt-in only");
                    if(i==4)
                    {
                        typeof(Picker).GetMethod("ChooseAvatar",Hidden).Invoke(picker,
                            new object[]{new Point(abs.X+abs.Width/2,abs.Y+abs.Height/2),Rectangle.Empty});
                        Check(!picker.AutoBound && picker.Result==local && picker.DialogResult==DialogResult.OK,
                            "manual fallback");
                    }
                }
            }
            Check(!mock.IsHandleCreated,"unexpected handle");
        }
    }
    internal static void Run()
    {
        foreach(int dpi in new[]{96,120,144,168,192})Synthetic(dpi);
        foreach(int dpi in new[]{96,120,144,192})Demo(dpi);
    }
}
