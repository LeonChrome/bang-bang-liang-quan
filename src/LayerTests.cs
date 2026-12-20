using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// 只在 /layers 显式运行。全部 HWND 由本测试创建，所有图像都是合成数据。
// 不截屏、不激活窗口、不枚举应用。先检查虚拟屏幕外的坐标，然后才允许显示。
internal static class LayerTests
{
    private const int ToolNoActivate=0x08000000|0x80, Topmost=0x08, ExStyle=-20;
    private const uint Previous=3, Fixed=0x0010|0x0200|0x0001;
    private const uint NoMove=2, NoZOrder=4, Show=0x0040;
    private static readonly IntPtr Pin=new IntPtr(-1), Unpin=new IntPtr(-2);
    private const int W=160,H=96;
    [StructLayout(LayoutKind.Sequential)] private struct Bounds { public int L,T,R,B; }
    [DllImport("user32.dll",SetLastError=true)] private static extern bool GetWindowRect(IntPtr hwnd,out Bounds rect);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd,uint command);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] private static extern int GetStyle(IntPtr hwnd,int index);
    [DllImport("user32.dll",SetLastError=true)] private static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,
        int x,int y,int width,int height,uint flags);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    private static void Check(bool value,string what)
    {
        if(!value)throw new InvalidOperationException("Layer test: "+what);
    }
    private static void Win(bool ok)
    {
        if(!ok)throw new Win32Exception(Marshal.GetLastWin32Error());
    }
    private static Rectangle Offscreen(IntPtr handle)
    {
        Bounds b;
        Win(GetWindowRect(handle,out b));
        var r=Rectangle.FromLTRB(b.L,b.T,b.R,b.B);
        Check(r.Width>0 && r.Height>0 && !SystemInformation.VirtualScreen.IntersectsWith(r),"offscreen bounds");
        return r;
    }
    private sealed class Sample : NativeWindow,IDisposable
    {
        internal Sample(Point origin)
        {
            var r=new Rectangle(origin,new Size(200,140));
            Check(!SystemInformation.VirtualScreen.IntersectsWith(r),"unsafe initial position");
            CreateHandle(new CreateParams{Caption="QuietView synthetic",Style=unchecked((int)0x80000000),
                ExStyle=ToolNoActivate,X=r.X,Y=r.Y,Width=r.Width,Height=r.Height});
            try
            {
                Check(!IsWindowVisible(Handle) && Offscreen(Handle)==r,"hidden dummy window");
                Win(SetWindowPos(Handle,IntPtr.Zero,0,0,0,0,Fixed|NoMove|Show));
                Check(IsWindowVisible(Handle) && Offscreen(Handle)==r,"dummy placement");
            }
            catch{Dispose();throw;}
        }
        internal Point MaskPoint
        {
            get{var r=Offscreen(Handle);return new Point(r.Left+14,r.Top+20);}
        }
        internal void Stack(IntPtr after)
        {
            Offscreen(Handle);
            Win(SetWindowPos(Handle,after,0,0,0,0,Fixed|NoMove));
        }
        internal void Shift(int dx,int dy)
        {
            var r=Offscreen(Handle);r.Offset(dx,dy);
            Check(!SystemInformation.VirtualScreen.IntersectsWith(r),"unsafe destination");
            Win(SetWindowPos(Handle,IntPtr.Zero,r.Left,r.Top,0,0,Fixed|NoZOrder));
            Check(Offscreen(Handle)==r,"dummy move");
        }
        internal void SetVisible(bool value)
        {
            Offscreen(Handle);
            Win(SetWindowPos(Handle,IntPtr.Zero,0,0,0,0,Fixed|NoMove|NoZOrder|(value?Show:0x80u)));
        }
        public void Dispose(){if(Handle!=IntPtr.Zero)DestroyHandle();}
    }
    private static void Verify(Layer mask,Sample target,bool pinned,string scenario)
    {
        int style=GetStyle(mask.Handle,ExStyle);
        Check(IsWindowVisible(mask.Handle),scenario+" hidden mask");
        Check((style&(ToolNoActivate|0x20))==(ToolNoActivate|0x20),scenario+" noninteractive style");
        Check(((GetStyle(target.Handle,ExStyle)&Topmost)!=0)==pinned,scenario+" target band");
        Check(((style&Topmost)!=0)==pinned,scenario+" mask band");
        Check(GetWindow(target.Handle,Previous)==mask.Handle,scenario+" Z adjacency");
        Check(Offscreen(mask.Handle)==new Rectangle(target.MaskPoint,new Size(W,H)),scenario+" alignment");
    }
    internal static void Run()
    {
        Check(Thread.CurrentThread.GetApartmentState()==ApartmentState.STA,"requires STA");
        var bounds=SystemInformation.VirtualScreen;
        int x=Math.Min(-12000,checked(bounds.Left-1200)),y=Math.Min(-8000,checked(bounds.Top-800));
        Check(x>=-30000 && y>=-30000,"no safe negative test coordinates");
        var bands=new List<Band>{new Band{Start=12,End=61}};
        var frame=new byte[W*H*4];
        for(int i=0;i<frame.Length;i+=4){frame[i]=38;frame[i+1]=92;frame[i+2]=129;}
        using(var a=new Sample(new Point(x,y)))
        using(var b=new Sample(new Point(x+60,y+25)))
        using(var cover=new Sample(new Point(x+105,y+48)))
        using(var first=new Layer(W,H,a.Handle))
        using(var second=new Layer(W,H,b.Handle))
        {
            Check(!IsWindowVisible(first.Handle) && !IsWindowVisible(second.Handle),"hidden before first frame");
            a.Stack(cover.Handle);b.Stack(a.Handle);
            first.Draw(a.MaskPoint,bands,0x567890,frame,W,0,0);
            second.Draw(b.MaskPoint,bands,0x649182,frame,W,0,0);
            Verify(first,a,false,"first");
            Verify(second,b,false,"second");
            var cut=Rectangle.Intersect(Offscreen(first.Handle),Offscreen(cover.Handle));
            Check(cut.Width>0 && cut.Width<W && cut.Height>0 && cut.Height<H,"partial overlap");
            Check(GetWindow(first.Handle,Previous)==cover.Handle,"cover above mask");

            // 模拟弹窗插在遮罩和目标之间。无新帧、无位移也必须重新排序。
            cover.Stack(first.Handle);
            Check(GetWindow(a.Handle,Previous)==cover.Handle,"inserted popup");
            first.Move(a.MaskPoint);
            Verify(first,a,false,"popup");
            Check(GetWindow(first.Handle,Previous)==cover.Handle,"popup still above");

            // 交换两个目标的层次，模拟用户切换窗口。此处仅对离屏样例使用 SetWindowPos。
            for(int i=0;i<24;i++)
            {
                Sample raised=(i%2==0)?b:a;
                Layer upper=(i%2==0)?second:first;
                raised.Stack(cover.Handle);
                first.Move(a.MaskPoint);second.Move(b.MaskPoint);
                Verify(first,a,false,"alternating A "+i);
                Verify(second,b,false,"alternating B "+i);
                Check(GetWindow(upper.Handle,Previous)==cover.Handle,"pair order "+i);
            }
            a.Shift(175,-10);
            first.Move(a.MaskPoint);
            Verify(first,a,false,"moving A");
            Verify(second,b,false,"stationary B");
            // 只改变模拟目标的置顶状态，弹窗仍在它和遮罩上方。
            b.Stack(Pin);second.Move(b.MaskPoint);
            Verify(second,b,true,"pin");
            cover.Stack(Pin);b.Stack(cover.Handle);
            second.Move(b.MaskPoint);
            Verify(second,b,true,"pinned popup");
            Check(GetWindow(second.Handle,Previous)==cover.Handle,"pinned cover above mask");
            b.Stack(Unpin);
            second.Move(b.MaskPoint);
            Verify(second,b,false,"unpin beneath topmost band");
            Verify(first,a,false,"other pair unchanged");
            cover.Stack(Unpin);a.Stack(cover.Handle);
            first.Draw(a.MaskPoint,bands,0x567890,null,0,0,0);
            a.Stack(cover.Handle);
            first.Draw(a.MaskPoint,bands,0x567890,null,0,0,0);
            Verify(first,a,false,"cached mask");
            Check(GetWindow(first.Handle,Previous)==cover.Handle,"normal cover restored");
        }
        Console.WriteLine("PASS native offscreen layers: overlap, popup, 24 order swaps, motion, topmost, cached mask");
        using(var a=new Sample(new Point(x,y)))
        using(var b=new Sample(new Point(x+60,y+25)))
        using(var other=new Sample(new Point(x+105,y+48)))
        {
            Quiet.RunSchedulerTests(a.Handle,b.Handle,other.Handle,a.SetVisible);
            Quiet.RunListTests(a.Handle,b.Handle,delegate{a.Shift(2,1);});
            Quiet.RunRuntime85(a.Handle,b.Handle);
            NativeShortcutTests86.Run(a.Handle,b.Handle);
            Quiet.RunRuntime84(a.Handle,b.Handle);
        }
    }
}
