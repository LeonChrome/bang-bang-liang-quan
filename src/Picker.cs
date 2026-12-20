using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

// 始终从同一张静止的客户区图像读取群名、消息区和头像。关闭选择器即释放原图。
internal sealed class Picker : Form
{
    private readonly Rectangle client;
    private readonly int dpi,expected;
    private readonly bool calibration,append;
    private readonly Room binding;
    public bool AutoBound {get;private set;}
    private readonly Point? initial;
    private readonly IntPtr target;
    private PointLayout layout;
    private string problem;
    private bool dragging,manual;
    private Point first,cursor;
    private Rectangle gesture,hover;
    private readonly Timer settle=new Timer{Interval=70};
    public Rectangle Area {get;private set;}
    public Rectangle Header {get;private set;}
    public Rectangle Result {get;private set;}
    public Bitmap Preview {get;private set;}
    public byte[] TitlePixels {get;private set;}
    public string Failure {get;private set;}
    private int U(int value){return Geometry.Round(value*dpi/96.0);}
    public Picker(IntPtr window,Rectangle bounds,Rectangle previous,Rectangle marked,int scale,bool align,Point? clicked,int expectedWidth,Room binding=null)
    {
        client=bounds;dpi=scale;target=window;initial=clicked;expected=expectedWidth;
        calibration=align;Area=previous;Header=marked;append=!previous.IsEmpty;
        this.binding=align && !append?binding:null;
        AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
        ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;TopMost=true;KeyPreview=true;
        DoubleBuffered=true;Cursor=Cursors.Cross;Opacity=0;Bounds=bounds;
        settle.Tick+=delegate{
            settle.Stop();
            if(Preview==null || dragging || Area.IsEmpty || manual)return;
            var next=FindAvatar(cursor);
            if(hover!=next){hover=next;Invalidate();}
        };
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        try
        {
            Bounds=client;Activate();Update();Native.DwmFlush();
            if(!Native.OnScreen(client) || Native.Client(target)!=client || Native.Dpi(target)!=dpi ||
               (long)client.Width*client.Height>32000000 || RectangleToScreen(ClientRectangle)!=client)
                throw new InvalidOperationException("请将群聊完整移到屏幕内，保持窗口大小不变。");
            Preview=new Bitmap(client.Width,client.Height,PixelFormat.Format32bppRgb);
            Strip.Grab(Preview,client.Location);
            if(append)
            {
                if(!ReadTitle(marked:Header))throw new InvalidOperationException("群名发生变化，请重新选择。");
            }
            else
            {
                layout=new PointLayout(Preview,dpi);
                if(initial.HasValue)ChooseTitle(initial.Value,Rectangle.Empty);
            }
            if(Native.Client(target)!=client){DialogResult=DialogResult.Cancel;return;}
            if(DialogResult!=DialogResult.None)return;
            if(append && initial.HasValue)
            {
                ChooseAvatar(initial.Value,Rectangle.Empty);
                if(DialogResult!=DialogResult.None)return;
            }
            Invalidate();Update();Opacity=1;Activate();
        }
        catch(Exception ex){Failure=ex.Message;DialogResult=DialogResult.Cancel;}
    }
    protected override void OnDeactivate(EventArgs e)
    {
        if(Visible && Opacity>0 && DialogResult==DialogResult.None)DialogResult=DialogResult.Cancel;
        base.OnDeactivate(e);
    }
    private void DropTitle()
    {
        if(TitlePixels!=null)Array.Clear(TitlePixels,0,TitlePixels.Length);
        TitlePixels=null;Header=Area=hover=Rectangle.Empty;manual=false;AutoBound=false;
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing)
        {
            settle.Dispose();DropTitle();
            if(layout!=null){layout.Dispose();layout=null;}
            if(Preview!=null){Preview.Dispose();Preview=null;}
        }
        base.Dispose(disposing);
    }
    private bool ReadTitle(Rectangle marked)
    {
        if(marked.Width<6 || marked.Height<7 || marked.Width>U(1100) || marked.Height>U(95) ||
            !ClientRectangle.Contains(marked))return false;
        byte[] title=new byte[4*marked.Width*marked.Height];Strip.Read(Preview,marked,title);
        var test=TitleKey.Make(title,marked.Width,marked.Height);
        if(test==null){Array.Clear(title,0,title.Length);return false;}
        test.Clear();
        if(TitlePixels!=null)Array.Clear(TitlePixels,0,TitlePixels.Length);
        TitlePixels=title;Header=marked;return true;
    }
    private bool ValidArea(Rectangle box)
    {
        return box.Top>=Header.Bottom && box.Width>=230 && box.Height>=110 && ClientRectangle.Contains(box);
    }
    private void ChooseTitle(Point click,Rectangle selection)
    {
        DropTitle();
        Rectangle rect=selection;
        try{if(rect.IsEmpty)rect=layout.Title(click);}
        catch(Exception){rect=Rectangle.Empty;}
        if(!ReadTitle(rect))
        {problem="未找到群名。点文字中间，或留一点空白拖选群名。";return;}
        try{var box=layout.Messages(Header);if(ValidArea(box))Area=box;}
        catch(Exception){Area=Rectangle.Empty;}
        manual=Area.IsEmpty;
        problem=manual?"没有找到完整分隔线，请拖选消息列表。":null;
        // 只有点群名才尝试自动校准。拖选群名始终保留手工校准路径。
        if(!manual && selection.IsEmpty && binding!=null && binding.Members.Count>0)
        {
            Rectangle found=Rectangle.Empty;
            try{found=QuickBind85.Find(Preview,Area,dpi,binding);}
            catch(Exception){found=Rectangle.Empty;}
            if(ValidAvatar(found))
            {
                AutoBound=true;
                ChooseAvatar(Point.Empty,found);
            }
        }
    }
    private Rectangle FindAvatar(Point at)
    {
        if(!Area.Contains(at) || at.X>=Area.Left+Area.Width/3)return Rectangle.Empty;
        try
        {
            Rectangle box=IconFinder.Find(Preview,at,dpi,expected);
            return ValidAvatar(box)?box:Rectangle.Empty;
        }
        catch(Exception){return Rectangle.Empty;}
    }
    private bool ValidAvatar(Rectangle box)
    {
        int w=box.Width,h=box.Height;
        return w>=14 && h>=14 && w<=U(130) && h<=U(130) && Math.Abs(w-h)<=Math.Max(5,Math.Max(w,h)/4)
            && Area.Contains(box) && (box.Right-Area.Left+Math.Max(1,w/18))*2+66<Area.Width;
    }
    private void ChooseAvatar(Point click,Rectangle selected)
    {
        var icon=selected.IsEmpty?FindAvatar(click):selected;
        if(!ValidAvatar(icon))
        {problem="请点击左侧完整头像，或贴紧四边拖选。";return;}
        icon.Offset(-Area.Left,-Area.Top);
        Result=icon;DialogResult=DialogResult.OK;
    }
    private void Modify()
    {
        if(Header.IsEmpty || append)return;
        manual=!manual || Area.IsEmpty;hover=Rectangle.Empty;problem=null;Invalidate();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key)
    {
        if(key==Keys.Escape){DialogResult=DialogResult.Cancel;return true;}
        if(key==Keys.Tab || key==Keys.M){Modify();return true;}
        if(key==Keys.Back && !append){DropTitle();problem=null;Invalidate();return true;}
        return base.ProcessCmdKey(ref msg,key);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if(e.Button==MouseButtons.Right){DialogResult=DialogResult.Cancel;return;}
        if(e.Button!=MouseButtons.Left || Preview==null)return;
        settle.Stop();first=e.Location;hover=gesture=Rectangle.Empty;problem=null;
        dragging=true;Capture=true;Invalidate();
    }
    private Rectangle Box(Point p)
    {
        return RegionGrab.Selection(first,p,ClientRectangle,false);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if(Preview==null)return;
        bool move=(cursor.Y>=ClientSize.Height-U(81))!=(e.Y>=ClientSize.Height-U(81));
        cursor=e.Location;
        if(move)Invalidate();
        if(dragging){gesture=Box(cursor);Invalidate();return;}
        if(manual || Area.IsEmpty)return;
        if(!hover.IsEmpty && !hover.Contains(cursor)){hover=Rectangle.Empty;Invalidate();}
        if(!settle.Enabled && Area.Contains(cursor))settle.Start();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if(!dragging || e.Button!=MouseButtons.Left)return;
        dragging=false;Capture=false;
        var rect=Box(e.Location);
        if(rect.Width<U(5) || rect.Height<U(5))rect=Rectangle.Empty;
        gesture=Rectangle.Empty;
        if(Header.IsEmpty)ChooseTitle(first,rect);
        else if(!append && first.Y<Header.Bottom+U(4))ChooseTitle(first,rect);
        else if(manual || (!append && rect.Width>=230 && rect.Height>=110))
        {
            if(!ValidArea(rect))problem="从群名下方拖到输入框上方，包含两侧头像。";
            else{Area=rect;manual=false;problem=null;}
        }
        else ChooseAvatar(first,rect);
        Invalidate();
    }
    private void Outline(Graphics g,Rectangle box,Color color,int size)
    {
        if(box.IsEmpty)return;
        var r=box;r.Inflate(1,1);r.Width--;r.Height--;
        using(var pen=new Pen(color,Math.Max(1,U(size))))g.DrawRectangle(pen,r);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if(Preview==null)return;
        Graphics g=e.Graphics;
        g.DrawImageUnscaled(Preview,0,0);
        using(var shade=new Region(ClientRectangle))
        using(var brush=new SolidBrush(Color.FromArgb(68,Theme.Ink)))
        {
            if(!Header.IsEmpty)shade.Exclude(Header);
            if(!Area.IsEmpty && !manual)shade.Exclude(Area);
            if(!gesture.IsEmpty)shade.Exclude(gesture);
            g.FillRegion(brush,shade);
        }
        if(!manual)Outline(g,Area,Theme.Red,2);
        Outline(g,Header,Theme.Red,2);
        Outline(g,hover,Theme.Ink,5);
        Outline(g,hover,Theme.Gold,3);
        if(dragging)
        {
            Outline(g,gesture,Theme.Ink,4);
            Outline(g,gesture,Theme.Gold,2);return;
        }
        string action=Header.IsEmpty?"点一下群名":manual?"拖选消息列表":calibration?"点任意左侧头像校准":"点击要遮挡的左侧头像";
        string hint=Header.IsEmpty?"也可以直接拖选群名，避开人数":manual?"包括左右头像列，避开输入框":
            append?"也可手动拖选头像":"Tab 调整消息区   ·   退格重选群名";
        if(calibration && !manual && !Header.IsEmpty)action+="（不加人）";
        int w=Math.Min(ClientSize.Width-U(12),U(366)),h=Math.Min(U(67),ClientSize.Height/2);
        int x=Math.Max(U(4),ClientSize.Width-w-U(14)),y=ClientSize.Height-h-U(10);
        if(cursor.Y>=y-U(4))y=U(10);
        Theme.Bubble(g,new Rectangle(x,y,w,h),action,problem??(hint+"   ·   Esc 取消"),dpi,problem!=null);
    }
}
