using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// 画面先在内存中合成。无论同时遮几条消息，每次只提交一张完整的图。
internal sealed class CanvasPixels
{
    internal readonly int Width, Height;
    internal readonly int[] Pixels;
    internal readonly PressLayout Layout=new PressLayout();
    private readonly int[] row;
    private int color;
    internal CanvasPixels(int w,int h)
    {
        Width=w; Height=h; Pixels=new int[checked(w*h)]; row=new int[w];
    }
    internal void Compose(byte[] bgra, int stridePixels, int x, int y, List<Band> bands, int tone, CowStage stage=null)
    {
        Mood mode=stage==null?Mood.Quiet:stage.Mode;
        int c=CowStage.Ground(tone,mode)|unchecked((int)0xff000000);
        if(c!=color){color=c; for(int j=0;j<Width;j++) row[j]=c;}
        if(bgra==null)
        {
            Array.Clear(Pixels,0,Pixels.Length);
            foreach(var b in bands)
                for(int line=Math.Max(0,b.Start);line<Math.Min(Height,b.End);line++)
                    Array.Copy(row,0,Pixels,line*Width,Width);
            return;
        }
        if(x<0 || y<0 || stridePixels<Width || (long)x+Width>stridePixels ||
            (long)y+Height>bgra.LongLength/4/stridePixels)
            throw new ArgumentException("窗口画面与选区不一致。");
        ComposeRows(bgra,stridePixels,x,y,bands,mode,c);
        // 动画之前先去掉原头像，静帧、半透明边缘和过渡帧不会透出下一层。
        if(mode==Mood.Dim)foreach(var h in stage.Hits)
        {
            int x0=Math.Max(0,h.X),x1=Math.Min(Width,h.X+h.Width);
            if(x0>=x1)continue;
            for(int j=Math.Max(0,h.Y);j<Math.Min(Height,h.Y+h.Height);j++)
                Array.Copy(row,0,Pixels,j*Width+x0,x1-x0);
        }
        Layout.Read(this,stage,bgra,stridePixels,x,y,tone);
        // 居中时间戳等分隔信息只在可阅读模式原样保留。遮挡模式绝不把源像素贴回。
        if(mode==Mood.Dim && Layout.Count>0)
        {
            int limit=Layout.Get(0).Limit;
            for(int j=0;j<Layout.Count;j++)
            {
                var r=Layout.Get(j);
                for(int line=r.Start;line<r.End;line++)
                {
                    int start=r.Separator>=0 && line>=r.Separator?0:Math.Max(0,limit);
                    int offset=((y+line)*stridePixels+x)*4+start*4;
                    for(int i=start;i<Width;i++,offset+=4)
                        Pixels[line*Width+i]=unchecked((int)0xff000000)|bgra[offset]|(bgra[offset+1]<<8)|(bgra[offset+2]<<16);
                }
            }
        }
    }
    // 上面验证裁剪矩形完整位于托管数组。仅固定两块本地内存，按 64 位复制相邻两像素。
    // 对每行一次性决定原色、灰显或纯色。正常行直接来自这一帧，完全不借用上次的像素。
    private unsafe void ComposeRows(byte[] frame,int stride,int x,int y,List<Band> bands,Mood mode,int fill)
    {
        const ulong opaque=0xff000000ff000000UL;
        ulong pair=(uint)fill|((ulong)(uint)fill<<32);
        fixed(byte* source=frame)
        fixed(int* dst=Pixels)
        {
            int next=0;
            for(int j=0;j<Height;j++)
            {
                while(next<bands.Count && bands[next].End<=j)next++;
                bool covered=next<bands.Count && bands[next].Start<=j;
                int* from=(int*)source+(y+j)*stride+x;
                int* dest=dst+j*Width;
                if(covered && mode==Mood.Dim)
                {
                    for(int i=0;i<Width;i++)dest[i]=CowStage.Shade(from[i],fill);
                    continue;
                }
                ulong* output=(ulong*)dest;
                if(covered)
                {
                    for(int i=0;i<Width/2;i++)output[i]=pair;
                    if((Width&1)!=0)dest[Width-1]=fill;
                }
                else
                {
                    ulong* input=(ulong*)from;
                    for(int i=0;i<Width/2;i++)output[i]=input[i]|opaque;
                    if((Width&1)!=0)dest[Width-1]=from[Width-1]|unchecked((int)0xff000000);
                }
            }
        }
    }
    internal void CopySafe(CanvasPixels prior)
    {
        // 窗口改变尺寸而新帧尚未抵达，只使用已经处理过的画面。
        int w=Math.Min(prior.Width,Width),h=Math.Min(prior.Height,Height);
        int bg=prior.color==0?unchecked((int)0xffecf0ed):prior.color;
        for(int x=0;x<Width;x++)row[x]=bg;
        for(int y=0;y<Height;y++)
        {
            if(y<h)Array.Copy(prior.Pixels,y*prior.Width,Pixels,y*Width,w);
            if(y>=h || w<Width)
            {
                int start=y>=h?0:w;
                Array.Copy(row,0,Pixels,y*Width+start,Width-start);
            }
        }
        color=bg;
    }
    internal static bool Same(List<Band> a,List<Band> b)
    {
        if(a==null || b==null || a.Count!=b.Count)return false;
        for(int i=0;i<a.Count;i++)
            if(a[i].Start!=b[i].Start || a[i].End!=b[i].End)return false;
        return true;
    }
}

// 每个已绑定窗口使用一张独立图层。只移动自己的 HWND，既不激活也不接收输入。
internal sealed class Layer : NativeWindow, IDisposable
{
    [StructLayout(LayoutKind.Sequential)] private struct Header
    {
        public int Size,Width,Height;
        public short Planes,BitCount;
        public int Compression,SizeImage,X,Y,Used,Important;
    }
    [StructLayout(LayoutKind.Sequential,Pack=1)] private struct Blend
    {
        public byte Operation,Flags,Opacity,Alpha;
    }
    [DllImport("gdi32.dll",SetLastError=true)] static extern IntPtr CreateCompatibleDC(IntPtr h);
    [DllImport("gdi32.dll",SetLastError=true)] static extern IntPtr CreateDIBSection(IntPtr dc,ref Header head,uint mode,out IntPtr bits,IntPtr section,uint offset);
    [DllImport("gdi32.dll",SetLastError=true)] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dest,ref Point position,ref Size size,
        IntPtr src,ref Point start,uint key,ref Blend blend,uint flags);
    [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int ht,uint flags);
    private IntPtr dc,dib,original,bits;
    private readonly CanvasPixels canvas;
    private List<Band> last;
    private Point position;
    private bool shown,wasFrame;
    private int lastColor;
    internal Size SurfaceSize {get{return new Size(canvas.Width,canvas.Height);}}
    private readonly IntPtr target;
    internal bool Visible {get{return shown;}}
    private const uint NoSize=1,NoMove=2,NoOrder=4,ShowFlag=64,HideFlag=128;
    private const uint Keep=0x0010 | 0x0200 | NoSize; // SWP_NOACTIVATE | SWP_NOOWNERZORDER
    private static readonly IntPtr Topmost=new IntPtr(-1),NotTopmost=new IntPtr(-2);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr handle,uint cmd);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] private static extern int WindowStyle(IntPtr handle,int index);
    private static bool Pinned(IntPtr window){return (WindowStyle(window,-20)&8)!=0;}
    private static IntPtr Before(IntPtr window){return GetWindow(window,3);}
    internal Layer(int w,int h,IntPtr target)
    {
        if(target==IntPtr.Zero)throw new ArgumentException("需要绑定窗口。");
        this.target=target;
        canvas=new CanvasPixels(w,h);
        try
        {
            Header header=new Header{Size=40,Width=w,Height=-h,Planes=1,BitCount=32};
            dc=CreateCompatibleDC(IntPtr.Zero); Check(dc!=IntPtr.Zero);
            dib=CreateDIBSection(dc,ref header,0,out bits,IntPtr.Zero,0);
            Check(dib!=IntPtr.Zero && bits!=IntPtr.Zero);
            original=SelectObject(dc,dib); Check(original!=IntPtr.Zero && original!=new IntPtr(-1));
            CreateHandle(new CreateParams{
                Caption="爱与和平 · 画面层",Style=unchecked((int)0x80000000),
                ExStyle=0x08000000 | 0x00080000 | 0x80 | 0x20, Width=w, Height=h
            });
        }
        catch{Dispose();throw;}
    }
    private static void Check(bool ok){if(!ok)throw new Win32Exception(Marshal.GetLastWin32Error());}
    protected override void WndProc(ref Message m)
    {
        if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}
        if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
        if(m.Msg==0x14){m.Result=new IntPtr(1);return;}
        base.WndProc(ref m);
    }
    internal void Draw(Point p,List<Band> masks,int tone,byte[] frame,int stride,int x,int y,CowStage stage=null)
    {
        if(shown && !wasFrame && frame==null && tone==lastColor && CanvasPixels.Same(last,masks))
        { Move(p);return; }
        canvas.Compose(frame,stride,x,y,masks,tone,stage);
        Present(p,stage);
        last=masks;lastColor=tone;wasFrame=frame!=null;
    }
    internal void Hold(Point p,Layer prior)
    {
        canvas.CopySafe(prior.canvas);Present(p);wasFrame=true;last=null;
    }
    internal void Present(Point p,CowStage stage=null)
    {
        Marshal.Copy(canvas.Pixels,0,bits,canvas.Pixels.Length);
        if(stage!=null && stage.Mode!=Mood.Quiet && stage.Hits.Count!=0)
            using(var bmp=new Bitmap(canvas.Width,canvas.Height,canvas.Width*4,System.Drawing.Imaging.PixelFormat.Format32bppPArgb,bits))
            using(var g=Graphics.FromImage(bmp))CowArt.Paint(g,stage,canvas.Layout);
        var size=new Size(canvas.Width,canvas.Height);
        var blend=new Blend{Opacity=255,Alpha=1};
        Point start=Point.Empty;
        Check(UpdateLayeredWindow(Handle,IntPtr.Zero,ref p,ref size,dc,ref start,0,ref blend,2));
        position=p;
        Sync(p);
    }
    private void Conceal()
    {
        if(shown && Handle!=IntPtr.Zero)
            Check(SetWindowPos(Handle,IntPtr.Zero,0,0,0,0,Keep|HideFlag|NoOrder|NoMove));
        shown=false;
    }
    internal void Hide()
    {
        Conceal();last=null;wasFrame=false;
        Array.Clear(canvas.Pixels,0,canvas.Pixels.Length);
        Marshal.Copy(canvas.Pixels,0,bits,canvas.Pixels.Length);
    }
    // Windows 负责实际剪裁，其他应用和弹出菜单保持在原窗口及遮罩之上。
    // 当前驱正好处于置顶区时，普通窗口只移到普通区首位，不能一并升为置顶。
    private void Sync(Point p)
    {
        if(!Native.Displayable(target)){Conceal();return;}
        bool pin=Pinned(target),own=Pinned(Handle);
        IntPtr above=Before(target);
        if(above==Handle && pin==own && shown)
        {
            if(p!=position)
            {
                Check(SetWindowPos(Handle,IntPtr.Zero,p.X,p.Y,0,0,Keep|NoOrder));
                position=p;
            }
            return;
        }
        // 静态画面同样重新校验层级。换置顶分区前先隐藏，避免经过其他窗口的上方。
        if(pin!=own)
        {
            Conceal();
            if(!SetWindowPos(Handle,pin?Topmost:NotTopmost,0,0,0,0,Keep|NoMove))return;
        }
        for(int attempt=0;attempt<2;attempt++)
        {
            above=Before(target);
            if(above!=Handle)
            {
                IntPtr anchor=above;
                if(!pin && (above==IntPtr.Zero || Pinned(above)))anchor=IntPtr.Zero;
                if(pin && above==IntPtr.Zero)anchor=Topmost;
                if(!SetWindowPos(Handle,anchor,p.X,p.Y,0,0,Keep))continue;
                position=p;
            }
            if(Before(target)!=Handle || !Native.Displayable(target) || Pinned(Handle)!=Pinned(target))continue;
            if(!shown || p!=position)
            {
                if(!SetWindowPos(Handle,IntPtr.Zero,p.X,p.Y,0,0,Keep|NoOrder|ShowFlag))continue;
                shown=true;position=p;
            }
            if(Before(target)==Handle && Pinned(target)==Pinned(Handle))return;
        }
        // 窗口销毁、菜单开合等竞态不允许退回全局置顶。下一次同步重试。
        Conceal();
    }
#if CHECKLAYERS
    internal int TestPixel(int x,int y){return Marshal.ReadInt32(bits,4*(y*canvas.Width+x));}
#endif
    internal void Move(Point p){Sync(p);}
    public void Dispose()
    {
        if(Handle!=IntPtr.Zero)DestroyHandle();
        if(original!=IntPtr.Zero && original!=new IntPtr(-1))SelectObject(dc,original);
        if(dib!=IntPtr.Zero) DeleteObject(dib);
        if(dc!=IntPtr.Zero)DeleteDC(dc);
        dc=dib=original=bits=IntPtr.Zero;
        Array.Clear(canvas.Pixels,0,canvas.Pixels.Length);
    }
}
