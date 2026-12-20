using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int L,T,R,B; }
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr h, out Rect r);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr h, ref Point p);
    [DllImport("user32.dll",SetLastError=true)] public static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mod, uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("dwmapi.dll")] public static extern int DwmFlush();
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h,int attr,out Rect r,int bytes);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]
    private static extern int CloakAttribute(IntPtr hwnd,int attr,out int value,int bytes);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    internal static ulong Identity(IntPtr h)
    {
        uint pid;uint tid=GetWindowThreadProcessId(h,out pid);
        return tid==0?0:((ulong)pid<<32)|tid;
    }
    internal static bool Displayable(IntPtr h)
    {
        if(h==IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h))return false;
        int cloak;
        return CloakAttribute(h,14,out cloak,4)==0 && cloak==0;
    }
    public static bool TryOrigin(IntPtr hwnd,Rectangle client,int width,int height,out Point point)
    {
        point=Point.Empty;
        Rect r;
        if(DwmGetWindowAttribute(hwnd,9,out r,16)==0 && width==r.R-r.L && height==r.B-r.T)
            {point=new Point(r.L,r.T);return true;}
        if(GetWindowRect(hwnd,out r) && width==r.R-r.L && height==r.B-r.T)
            {point=new Point(r.L,r.T);return true;}
        if(width==client.Width && height==client.Height){point=client.Location;return true;}
        return false;
    }
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int GetClassName(IntPtr h,System.Text.StringBuilder text,int size);
    internal static IntPtr WindowAt(Point p)
    {
        var h=GetAncestor(WindowFromPoint(p),2);
        var name=new System.Text.StringBuilder(128);
        if(h==IntPtr.Zero || GetClassName(h,name,128)==0)return IntPtr.Zero;
        switch(name.ToString())
        {
            case "WorkerW":case "Progman":case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":return IntPtr.Zero;
        }
        return h;
    }
    public static int Dpi(IntPtr h)
    {
        try { return Math.Max(96, (int)GetDpiForWindow(h)); }
        catch (EntryPointNotFoundException) { return 96; }
    }
    public static Rectangle Client(IntPtr h)
    {
        Rect r; Point p = Point.Empty;
        if (h == IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h) ||
            !GetClientRect(h,out r) || !ClientToScreen(h,ref p)) return Rectangle.Empty;
        return new Rectangle(p.X,p.Y,r.R-r.L,r.B-r.T);
    }
    public static bool OnScreen(Rectangle r)
    {
        foreach (Screen s in Screen.AllScreens) if (s.Bounds.Contains(r)) return true;
        if(r.Width<=0 || r.Height<=0)return false;
        using(var remaining=new Region(r))
        using(var unit=new Matrix())
        {
            foreach(Screen s in Screen.AllScreens)remaining.Exclude(s.Bounds);
            return remaining.GetRegionScans(unit).Length==0;
        }
    }
}

// 只复制用户选择的屏幕像素。没有进程句柄、输入转发、网络或文件操作。
internal sealed class Strip : IDisposable
{
    public readonly int Width,Height;
    [StructLayout(LayoutKind.Sequential)] private struct Info
    {
        public int Size,Width,Height;
        public short Planes,Bits;
        public int Compression,Bytes,X,Y,Used,Important;
    }
    private IntPtr dc,dib,original,bits;
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window,IntPtr device);
    [DllImport("gdi32.dll",SetLastError=true)] private static extern IntPtr CreateCompatibleDC(IntPtr source);
    [DllImport("gdi32.dll",SetLastError=true)] private static extern IntPtr CreateDIBSection(IntPtr dc,ref Info head,uint mode,out IntPtr data,IntPtr section,uint offset);
    [DllImport("gdi32.dll",SetLastError=true)] private static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll",SetLastError=true)] private static extern bool BitBlt(IntPtr dst,int x,int y,int w,int h,IntPtr src,int sx,int sy,int mode);
    [DllImport("gdi32.dll")] private static extern bool GdiFlush();
    public readonly byte[] Data;
    public Strip(int width, int height)
    {
        Width=width;Height=height;
        Data = new byte[checked(4*width*height)];
    }
    public static void Grab(Bitmap b, Point p)
    {
        using (Graphics g = Graphics.FromImage(b))
            g.CopyFromScreen(p,Point.Empty,b.Size,CopyPixelOperation.SourceCopy);
    }
    public static void Read(Bitmap b, Rectangle rect, byte[] bytes)
    {
        BitmapData d = b.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
        try {
            for(int y=0; y<rect.Height; y++)
                Marshal.Copy(IntPtr.Add(d.Scan0,d.Stride*y),bytes,y*rect.Width*4,rect.Width*4);
        } finally { b.UnlockBits(d); }
    }
    public void Update(int x,int y)
    {
        IntPtr source=GetDC(IntPtr.Zero);
        if(source==IntPtr.Zero)throw new InvalidOperationException("无法读取当前显示区域。");
        try {CopyDC(source,x,y);}
        finally{ReleaseDC(IntPtr.Zero,source);}
    }
    internal void CopyDC(IntPtr source,int x,int y)
    {
        // 固定的顶向下 DIB，提交 GDI 操作后按整块读取，不依赖 GDI+ 缓冲回写。
        if(dc==IntPtr.Zero)
        {
            try
            {
                var info=new Info{Size=40,Width=Width,Height=-Height,Planes=1,Bits=32};
                dc=CreateCompatibleDC(source);
                if(dc==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
                dib=CreateDIBSection(dc,ref info,0,out bits,IntPtr.Zero,0);
                if(dib==IntPtr.Zero || bits==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
                original=SelectObject(dc,dib);
                if(original==IntPtr.Zero || original==new IntPtr(-1))throw new System.ComponentModel.Win32Exception();
            }
            catch{Dispose();throw;}
        }
        if(!BitBlt(dc,0,0,Width,Height,source,x,y,0x00CC0020) || !GdiFlush())
            throw new System.ComponentModel.Win32Exception();
        Marshal.Copy(bits,Data,0,Data.Length);
    }
    public void FromBuffer(byte[] frame,int stride,int x,int y)
    {
        int w=Width,h=Height;
        if(x<0 || y<0 || x+w>stride || 4L*(y+h)*stride>frame.Length)
            throw new InvalidOperationException("捕获尺寸变化，请重新框选。");
        for(int line=0;line<h;line++)
            Buffer.BlockCopy(frame,4*((line+y)*stride+x),Data,4*line*w,4*w);
    }
    public void Dispose()
    {
        if(original!=IntPtr.Zero && original!=new IntPtr(-1))SelectObject(dc,original);
        if(dib!=IntPtr.Zero)DeleteObject(dib);
        if(dc!=IntPtr.Zero)DeleteDC(dc);
        original=dc=dib=bits=IntPtr.Zero;
        Array.Clear(Data,0,Data.Length);
    }
}
