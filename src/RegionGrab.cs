using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// 在虚拟桌面的物理像素坐标中拖选。绘制提示时不读屏，松开左键后才复制该矩形。
internal sealed class RegionGrab : Form
{
    private readonly Rectangle desktop;
    private bool dragging,finishing;
    private Point start,end;
    private Rectangle box;
    private string problem;
    private Bitmap image;
    public string Failure {get;private set;}

    private readonly string targetPrompt;
    public Point Clicked {get;private set;}
    public RegionGrab(string prompt=null)
    {
        targetPrompt=prompt;
        desktop=SystemInformation.VirtualScreen;
        Text="爱与和平  ·  框选图片";
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;TopMost=true;KeyPreview=true;
        StartPosition=FormStartPosition.Manual;
        BackColor=Theme.Ink;
        Opacity=.42;Cursor=Cursors.Cross;DoubleBuffered=true;
        Bounds=desktop;
    }
    public Bitmap Take()
    {
        Bitmap result=image;image=null;return result;
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing && image!=null){image.Dispose();image=null;}
        base.Dispose(disposing);
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Bounds=desktop;
        Activate();
        if(RectangleToScreen(ClientRectangle)!=desktop)
            Cancel("未能覆盖所有显示器，请检查显示器布局后重试。");
    }
    private static Point Clamp(Point p,Rectangle r)
    {
        return new Point(Math.Max(r.Left,Math.Min(r.Right,p.X)),
                         Math.Max(r.Top,Math.Min(r.Bottom,p.Y)));
    }
    internal static Rectangle Selection(Point origin,Point current,Rectangle bounds,bool square)
    {
        if(bounds.Width<=0 || bounds.Height<=0)return Rectangle.Empty;
        Point a=Clamp(origin,bounds),b=Clamp(current,bounds);
        int dx=b.X-a.X,dy=b.Y-a.Y;
        if(dx==0 || dy==0)return Rectangle.Empty;
        if(square)
        {
            int side=Math.Min(Math.Abs(dx),Math.Abs(dy));
            b=new Point(a.X+Math.Sign(dx)*side,a.Y+Math.Sign(dy)*side);
        }
        return Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y));
    }
    private void Cancel(string reason)
    {
        if(DialogResult!=DialogResult.None)return;
        Failure=reason;dragging=false;finishing=true;Capture=false;
        DialogResult=DialogResult.Cancel;
    }
    protected override void OnDeactivate(EventArgs e)
    {
        if(Visible)Cancel(null);
        base.OnDeactivate(e);
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if(e.KeyCode==Keys.Escape){Cancel(null);e.Handled=true;return;}
        if(dragging && e.KeyCode==Keys.ShiftKey)RefreshBox(true);
        base.OnKeyDown(e);
    }
    protected override void OnKeyUp(KeyEventArgs e)
    {
        if(dragging && e.KeyCode==Keys.ShiftKey)RefreshBox(false);
        base.OnKeyUp(e);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if(e.Button==MouseButtons.Right){Cancel(null);return;}
        if(finishing || dragging || e.Button!=MouseButtons.Left)return;
        start=end=PointToScreen(e.Location);box=Rectangle.Empty;problem=null;
        dragging=true;Capture=true;Invalidate();
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if(dragging && !Capture)Cancel(null);
        base.OnMouseCaptureChanged(e);
    }
    private void RefreshBox(bool shift)
    {
        Rectangle next=Selection(start,end,desktop,shift);
        if(next==box)return;
        Rectangle dirty=box.IsEmpty?next:next.IsEmpty?box:Rectangle.Union(box,next);
        box=next;
        dirty.Offset(-desktop.X,-desktop.Y);
        dirty.Inflate(12,12);Invalidate(dirty);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if(!dragging)return;
        end=PointToScreen(e.Location);RefreshBox((ModifierKeys & Keys.Shift)!=0);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if(!dragging || finishing || e.Button!=MouseButtons.Left)return;
        dragging=false;Capture=false;
        box=Selection(start,PointToScreen(e.Location),desktop,(ModifierKeys & Keys.Shift)!=0);
        if(targetPrompt!=null)
        {
            Clicked=start;finishing=true;DialogResult=DialogResult.OK;return;
        }
        bool single=Math.Abs(start.X-PointToScreen(e.Location).X)<6 && Math.Abs(start.Y-PointToScreen(e.Location).Y)<6;
        if(single)
        {
            int pad=175*Math.Max(96,DeviceDpi)/96;
            box=Rectangle.Intersect(Screen.FromPoint(start).Bounds,new Rectangle(start.X-pad,start.Y-pad+8,pad*2,pad*2-16));
        }
        if(box.Width<10 || box.Height<10)problem="选区太小，请至少框选 10 × 10 像素。";
        else if(box.Width>16384 || box.Height>16384 || (long)box.Width*box.Height>32000000)
            problem="选区过大，请缩小范围后重试。";
        else if(!Native.OnScreen(box))problem="选区跨过了屏幕间的空隙，请在可见区域内重新选择。";
        if(problem!=null){box=Rectangle.Empty;Invalidate();return;}
        if(DialogResult!=DialogResult.None || !Visible)return;
        finishing=true;
        try
        {
            // 保留焦点以检测意外切换，等桌面合成器移除提示层后只复制选区。
            Opacity=0;Update();
            Marshal.ThrowExceptionForHR(Native.DwmFlush());
            if(DialogResult!=DialogResult.None || Native.GetForegroundWindow()!=Handle){Cancel(null);return;}
            if(SystemInformation.VirtualScreen!=desktop || RectangleToScreen(ClientRectangle)!=desktop || !Native.OnScreen(box))
            {Cancel("显示器布局变化，请重新框选。");return;}
            image=new Bitmap(box.Width,box.Height,PixelFormat.Format32bppRgb);
            Strip.Grab(image,box.Location);
            if(DialogResult!=DialogResult.None || Native.GetForegroundWindow()!=Handle){Cancel(null);return;}
            if(single)
            {
                var point=new Point(start.X-box.X,start.Y-box.Y);
                var found=IconFinder.Find(image,point,DeviceDpi);
                if(found.IsEmpty)
                {
                    image.Dispose();image=null;problem="未识别到完整头像。请点头像中间，或直接拖选。";
                    box=Rectangle.Empty;finishing=false;Opacity=.42;Invalidate();return;
                }
                Bitmap crop=PhotoPicker.Crop(image,found);image.Dispose();image=crop;
            }
            DialogResult=DialogResult.OK;
        }
        catch(Exception ex){Cancel("未能读取选区。"+ex.Message);}
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if(finishing)return;
        if(dragging && targetPrompt==null)
        {
            if(box.IsEmpty)return;
            Rectangle r=box;r.Offset(-desktop.X,-desktop.Y);
            using(var p=new Pen(Theme.Ink,5))e.Graphics.DrawRectangle(p,r);
            using(var p=new Pen(Theme.Gold,3))e.Graphics.DrawRectangle(p,r);
            e.Graphics.DrawRectangle(Pens.White,r);
            return;
        }
        foreach(Screen screen in Screen.AllScreens)
        {
            var r=screen.Bounds;
            int factor=DeviceDpi;
            try
            {
                uint x,y;
                IntPtr monitor=MonitorFromPoint(new Point(r.Left+r.Width/2,r.Top+r.Height/2),0);
                if(monitor!=IntPtr.Zero && GetDpiForMonitor(monitor,0,out x,out y)==0 && x>0)factor=(int)x;
            }
            catch(DllNotFoundException){}
            catch(EntryPointNotFoundException){}
            r.Offset(-desktop.X,-desktop.Y);
            int h=74*factor/96,w=Math.Min(r.Width,395*factor/96);
            var tip=new Rectangle(r.Left+(r.Width-w)/2,r.Bottom-h-50*factor/96,w,h);
            Theme.Bubble(e.Graphics,tip,targetPrompt??"点一下头像，或拖选区域批量加人",
                problem??(targetPrompt!=null?"Esc 或右键取消":"Shift 拖出正方形   ·   Esc 取消"),factor,problem!=null);
        }
    }
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(Point point,uint flags);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
}
