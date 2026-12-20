using System;
using System.Collections.Generic;
using System.Threading;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using ApiInformation = Windows.Foundation.Metadata.ApiInformation;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;

// 单窗口采集。界面只收取已完成的帧，后台独占捕获会话。
internal interface IWindowFrames : IDisposable
{
    Action FrameReady {get;set;}
    bool BorderRejected {get;}
    bool TryRead(out byte[] pixels,out int width,out int height);
}

// One consumer leases its last successful read. The producer may replace
// unread frames, but must never recycle that lease until the next read.
internal sealed class FrameExchange84 : IDisposable
{
    private readonly object gate=new object();
    private byte[] leased,latest,spare;
    private int width,height;
    private volatile bool closing;
    private volatile Exception fault;
    internal bool Closing {get{return closing;}}
    internal bool Stopped {get{return closing || fault!=null;}}
    internal static void Erase(ref byte[] p)
    {
        if(p!=null){Array.Clear(p,0,p.Length);p=null;}
    }
    internal bool Publish(ref byte[] work,int w,int h)
    {
        lock(gate)
        {
            if(Stopped)return false;
            var recycle=latest??spare;
            if(latest==null)spare=null;
            latest=work;work=recycle;width=w;height=h;
            return true;
        }
    }
    internal bool TryRead(out byte[] pixels,out int w,out int h)
    {
        pixels=null;w=h=0;
        lock(gate)
        {
            if(closing)return false;
            if(fault!=null)throw new InvalidOperationException("无法继续获取窗口画面。"+fault.Message,fault);
            if(latest==null)return false;
            spare=leased;pixels=leased=latest;latest=null;w=width;h=height;
            return true;
        }
    }
    internal bool Fail(Exception reason)
    {
        lock(gate)
        {
            if(Stopped)return false;
            fault=reason;return true;
        }
    }
    // Large clears happen outside the lock, in particular during live resize.
    internal void Resize()
    {
        byte[] a,b;
        lock(gate){a=latest;b=spare;latest=spare=null;}
        Erase(ref a);Erase(ref b);
    }
    public void Dispose()
    {
        byte[] a,b,c;
        lock(gate)
        {
            if(closing)return;
            closing=true;a=leased;b=latest;c=spare;leased=latest=spare=null;
        }
        Erase(ref a);Erase(ref b);Erase(ref c);
    }
}

// Cancellation can itself be delayed by a hung driver. Allow one replacement
// session but bound outstanding cancellations per HWND until Windows completes.
internal static class CaptureDrain84
{
    private static readonly Dictionary<IntPtr,int> pending=new Dictionary<IntPtr,int>();
    internal static bool Available(IntPtr handle)
    {
        lock(pending){int n;return !pending.TryGetValue(handle,out n) || n<2;}
    }
    internal static void Enter(IntPtr handle)
    {
        lock(pending){int n;pending.TryGetValue(handle,out n);pending[handle]=n+1;}
    }
    internal static void Leave(IntPtr handle)
    {
        lock(pending){if(pending[handle]==1)pending.Remove(handle);else pending[handle]--;}
    }
}

internal sealed class WindowFrames : IWindowFrames
{
    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IGraphicsCaptureItemInterop
    {
        [PreserveSig] int CreateForWindow(IntPtr window, ref Guid iid, out IntPtr item);
    }
    [ComImport, Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMemoryBufferByteAccess
    {
        void GetBuffer(out IntPtr data, out uint capacity);
    }

    [DllImport("d3d11.dll", ExactSpelling=true)]
    private static extern int D3D11CreateDevice(IntPtr adapter, int driver, IntPtr software,
        uint flags, IntPtr levels, uint count, uint sdk, out IntPtr device, IntPtr level, IntPtr context);
    [DllImport("d3d11.dll", ExactSpelling=true)]
    private static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi, out IntPtr device);

    private static GraphicsCaptureItem ForWindow(IntPtr hwnd)
    {
        var factory = (IGraphicsCaptureItemInterop)WindowsRuntimeMarshal.GetActivationFactory(typeof(GraphicsCaptureItem));
        Guid iid = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
        IntPtr item;
        Marshal.ThrowExceptionForHR(factory.CreateForWindow(hwnd,ref iid,out item));
        try { return (GraphicsCaptureItem)Marshal.GetObjectForIUnknown(item); }
        finally { Marshal.Release(item); }
    }

    private static IDirect3DDevice NewDevice()
    {
        IntPtr native=IntPtr.Zero, dxgi=IntPtr.Zero, projected=IntPtr.Zero;
        try
        {
            // D3D_DRIVER_TYPE_HARDWARE, D3D11_CREATE_DEVICE_BGRA_SUPPORT, D3D11_SDK_VERSION
            Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero,1,IntPtr.Zero,0x20,
                IntPtr.Zero,0,7,out native,IntPtr.Zero,IntPtr.Zero));
            Guid iid=new Guid("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(native,ref iid,out dxgi));
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi,out projected));
            return (IDirect3DDevice)Marshal.GetObjectForIUnknown(projected);
        }
        finally
        {
            if(projected!=IntPtr.Zero) Marshal.Release(projected);
            if(dxgi!=IntPtr.Zero) Marshal.Release(dxgi);
            if(native!=IntPtr.Zero) Marshal.Release(native);
        }
    }

    private const DirectXPixelFormat Format = DirectXPixelFormat.B8G8R8A8UIntNormalized;
    private const int Depth=2;
    private readonly object gate=new object();
    private readonly AutoResetEvent arrived=new AutoResetEvent(false);
    private readonly ManualResetEvent finished=new ManualResetEvent(false);
    private readonly ManualResetEvent stop=new ManualResetEvent(false);
    private readonly WaitHandle[] waitCopy;
    private GraphicsCaptureItem item;
    private readonly FrameExchange84 exchange=new FrameExchange84();
    private readonly IntPtr target;
    // 在后台调用。订阅者只异步通知界面，不在回调中等待界面线程。
    private volatile Action frameReady;
    public Action FrameReady { get { return frameReady; } set { frameReady=value; } }

    private readonly bool hideBorder;
    private volatile bool borderRejected;
    public bool BorderRejected {get{return borderRejected;}}
    public WindowFrames(IntPtr hwnd,bool hideBorder=false)
    {
        this.hideBorder=hideBorder;
        target=hwnd;
        waitCopy=new WaitHandle[]{finished,stop};
        try
        {
            if(hwnd==IntPtr.Zero) throw new ArgumentException("请选择一个窗口。");
            if(!CaptureDrain84.Available(hwnd))throw new InvalidOperationException("正在等待系统完成上次窗口复制。");
            if(!GraphicsCaptureSession.IsSupported()) throw new NotSupportedException("此系统不支持窗口捕获。");
            // 先绑定给定的窗口，再启动后台线程，避免延后用已失效的句柄创建会话。
            item=ForWindow(hwnd);
            var worker=new Thread(Run) { IsBackground=true, Name="爱与和平 · 窗口画面" };
            worker.SetApartmentState(ApartmentState.MTA);
            worker.Start();
        }
        catch { ReleaseSignals(); throw; }
    }

    private void Wake(Direct3D11CaptureFramePool sender,object args)
    {
        // 捕获池可能在内部线程触发通知。这里不调用 WinRT，不等锁或重建缓冲池。
        try { arrived.Set(); } catch(ObjectDisposedException) {}
    }
    private void Notify()
    {
        Action callback=FrameReady;
        if(callback!=null && !exchange.Closing)
        {
            try { callback(); }
            catch(InvalidOperationException) {} // 订阅者的窗口已经关闭
        }
    }
    private void Fail(Exception reason)
    {
        if(!exchange.Fail(reason))return;
        SignalStop();
        try{Notify();}catch(Exception){}
    }
    private void ItemClosed(GraphicsCaptureItem sender,object args)
    {
        Fail(new InvalidOperationException("窗口画面源已关闭。"));
    }
    private void SignalStop()
    {
        lock(gate)
        {
            try{stop.Set();arrived.Set();}catch(ObjectDisposedException){}
        }
    }

    private static Direct3D11CaptureFrame Newest(Direct3D11CaptureFramePool pool)
    {
        var frame=pool.TryGetNextFrame();
        if(frame==null) return null;
        try
        {
            // 最多取满池深，丢掉陈旧帧。限制次数，避免新帧不断进入导致饿死。
            for(int i=1;i<Depth;i++)
            {
                var next=pool.TryGetNextFrame();
                if(next==null) break;
                var older=frame;
                frame=next;
                older.Dispose();
            }
            return frame;
        }
        catch { frame.Dispose(); throw; }
    }

    private void Run()
    {
        try
        {
            if(exchange.Stopped)return;
            item.Closed+=ItemClosed;
            try{Collect();}
            finally{item.Closed-=ItemClosed;}
        }
        catch(Exception ex){Fail(ex);}
        finally{item=null;ReleaseSignals();}
    }
    private void Collect()
    {
        byte[] work=null;
        try
        {
            if(exchange.Stopped)return;
            SizeInt32 size=item.Size;
            if(size.Width<=0 || size.Height<=0) throw new InvalidOperationException("请先还原窗口。");
            using(var device=NewDevice())
            using(var pool=Direct3D11CaptureFramePool.CreateFreeThreaded(device,Format,Depth,size))
            using(var session=pool.CreateCaptureSession(item))
            {
                if(ApiInformation.IsPropertyPresent("Windows.Graphics.Capture.GraphicsCaptureSession","IsCursorCaptureEnabled"))
                    session.IsCursorCaptureEnabled=false;
                if(hideBorder)
                {
                    try{borderRejected=!CaptureBorder.Apply(session);}
                    catch(Exception){borderRejected=true;}
                }
                pool.FrameArrived+=Wake;
                try
                {
                    if(exchange.Stopped) return;
                    session.StartCapture();
                    while(!exchange.Stopped)
                    {
                        var frame=Newest(pool);
                        if(frame==null) { arrived.WaitOne(); continue; }
                        SizeInt32 actual;
                        bool resize;
                        using(frame)
                        {
                            if(exchange.Stopped) break;
                            actual=frame.ContentSize;
                            if(actual.Width<=0 || actual.Height<=0) continue;
                            resize=actual.Width!=size.Width || actual.Height!=size.Height;
                            if(!resize && !ReadSurface(frame,size,ref work)) continue;
                        }
                        // 归还旧帧后才能重建。未被界面取走的旧尺寸画面不能继续发布。
                        if(resize)
                        {
                            exchange.Resize();
                            FrameExchange84.Erase(ref work);
                            if(exchange.Stopped) break;
                            pool.Recreate(device,Format,Depth,actual);
                            size=actual;
                            continue;
                        }
                        if(!exchange.Publish(ref work,size.Width,size.Height))break;
                        Notify();
                    }
                }
                finally { pool.FrameArrived-=Wake; }
            }
        }
        finally{FrameExchange84.Erase(ref work);}
    }

    private bool ReadSurface(Direct3D11CaptureFrame frame,SizeInt32 size,ref byte[] work)
    {
        // 始终在 MTA 发起和收尾，完成通知仅唤醒该线程。持有帧直到复制确实结束。
        finished.Reset();
        using(var surface=frame.Surface) return CopySurface(surface,size,ref work);
    }

    private bool CopySurface(IDirect3DSurface surface,SizeInt32 size,ref byte[] work)
    {
        var op=SoftwareBitmap.CreateCopyFromSurfaceAsync(surface);
        try
        {
            op.Completed=delegate(IAsyncOperation<SoftwareBitmap> sender,AsyncStatus status) {
                try { finished.Set(); } catch(ObjectDisposedException) {}
            };
            // Only an in-flight copy has a deadline. A still window can safely
            // go without FrameArrived indefinitely. Never release its surface
            // before the operation reaches a terminal state.
            int done=WaitHandle.WaitAny(waitCopy,2500);
            if(done!=0)
            {
                CaptureDrain84.Enter(target);
                try
                {
                    // The work buffer belongs only to this worker. Do not
                    // retain pixels from a previous frame during cancellation.
                    FrameExchange84.Erase(ref work);
                    if(done==WaitHandle.WaitTimeout)
                        Fail(new TimeoutException("系统复制窗口画面超时。"));
                    try{op.Cancel();}catch(COMException){}
                    while(!finished.WaitOne(1000) && op.Status==AsyncStatus.Started){}
                }
                finally{CaptureDrain84.Leave(target);}
            }
            if(op.Status==AsyncStatus.Canceled)
            {
                if(exchange.Stopped)return false;
                throw new InvalidOperationException("系统中止了窗口画面复制。");
            }
            using(var bitmap=op.GetResults())
            {
                if(exchange.Stopped) return false;
                if(bitmap.BitmapPixelFormat!=BitmapPixelFormat.Bgra8 ||
                   bitmap.PixelWidth!=size.Width || bitmap.PixelHeight!=size.Height)
                    throw new InvalidOperationException("窗口画面与选区尺寸不一致。");
                using(var locked=bitmap.LockBuffer(BitmapBufferAccessMode.Read))
                using(var memory=locked.CreateReference())
                {
                    var layout=locked.GetPlaneDescription(0);
                    IntPtr data; uint capacity;
                    ((IMemoryBufferByteAccess)memory).GetBuffer(out data,out capacity);
                    int row=checked(size.Width*4), length=checked(row*size.Height);
                    long end=layout.StartIndex+(long)layout.Stride*(size.Height-1)+row;
                    if(data==IntPtr.Zero || layout.StartIndex<0 || layout.Stride<row || end>capacity || end>int.MaxValue)
                        throw new InvalidOperationException("无法读取窗口画面。");
                    if(work!=null && work.Length!=length) FrameExchange84.Erase(ref work);
                    if(work==null) work=new byte[length];
                    data=IntPtr.Add(data,layout.StartIndex);
                    if(layout.Stride==row) Marshal.Copy(data,work,0,length);
                    else for(int y=0; y<size.Height; y++) Marshal.Copy(IntPtr.Add(data,y*layout.Stride),work,y*row,row);
                }
                return true;
            }
        }
        finally { op.Close(); }
    }

    // 由同一界面线程调用 TryRead 和 Dispose。返回数组仅在下次成功读取或释放前有效。
    public bool TryRead(out byte[] pixels,out int width,out int height)
    {
        return exchange.TryRead(out pixels,out width,out height);
    }
    private void ReleaseSignals()
    {
        lock(gate)
        {
            stop.Dispose(); finished.Dispose(); arrived.Dispose();
        }
    }
    public void Dispose()
    {
        if(exchange.Closing)return;
        FrameReady=null;exchange.Dispose();SignalStop();
        // 不阻塞窗口关闭。工作线程在复制回调完成后依次释放帧、会话、缓冲池和设备。
    }
}
