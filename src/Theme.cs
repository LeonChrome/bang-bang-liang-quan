using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal static class Theme
{
    internal static readonly Color Ink=Color.FromArgb(32,33,41), Sub=Color.FromArgb(97,99,114),
        Red=Color.FromArgb(207,41,42), Gold=Color.FromArgb(255,204,64),
        Wash=Color.FromArgb(255,239,234), Paper=Color.FromArgb(247,246,244),
        Line=Color.FromArgb(222,222,225), Fog=Color.FromArgb(239,239,241);
    private static Icon shared,tray;
    private static Icon AtSize(int px)
    {
        using(var stream=typeof(Theme).Assembly.GetManifestResourceStream("Quiet.ico"))
            return stream==null?Icon.ExtractAssociatedIcon(Application.ExecutablePath):new Icon(stream,px,px);
    }
    internal static Icon AppIcon
    {
        get{return shared??(shared=AtSize(32));}
    }
    internal static Icon TrayIcon
    {
        get{return tray??(tray=AtSize(Math.Max(16,SystemInformation.SmallIconSize.Width)));}
    }
    internal static Font Font(int px,bool bold=false)
    {
        return new Font("Microsoft YaHei UI",Math.Max(9,px),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
    }
    internal static GraphicsPath Round(Rectangle r,int radius)
    {
        var p=new GraphicsPath();int d=Math.Min(radius*2,Math.Min(r.Width,r.Height));
        if(d<=1){p.AddRectangle(r);return p;}
        p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();
        return p;
    }
    internal static void Box(Graphics g,Rectangle rect,int radius,Color bg,Color border)
    {
        if(rect.Width<=1 || rect.Height<=1)return;
        var prior=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;
        rect.Width--;rect.Height--;
        using(var p=Round(rect,radius))
        {
            using(var b=new SolidBrush(bg))g.FillPath(b,p);
            if(border.A!=0)using(var pen=new Pen(border))g.DrawPath(pen,p);
        }
        g.SmoothingMode=prior;
    }
    internal const TextFormatFlags Center=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|
        TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis;
    internal static void Bubble(Graphics g,Rectangle r,string title,string hint,int dpi,bool warn)
    {
        Box(g,r,8*dpi/96,Ink,Gold);
        using(var big=Font(15*dpi/96,true))
        using(var sub=Font(12*dpi/96))
        {
            TextRenderer.DrawText(g,title,big,new Rectangle(r.X+4,r.Y+4,r.Width-8,r.Height/2),Color.White,Center);
            TextRenderer.DrawText(g,hint,sub,new Rectangle(r.X+4,r.Y+r.Height/2-2,r.Width-8,r.Height/2-3),
                warn?Gold:Color.WhiteSmoke,Center);
        }
    }
    internal static void Glyph(Graphics g,string kind,Rectangle r,Color color)
    {
        var saved=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TranslateTransform(r.X,r.Y);g.ScaleTransform(r.Width/24f,r.Height/24f);
        using(var pen=new Pen(color,1.85f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
        {
            switch(kind)
            {
                case "scope":
                    g.DrawLine(pen,3,8,3,4);g.DrawLine(pen,3,4,8,4);
                    g.DrawLine(pen,16,4,21,4);g.DrawLine(pen,21,4,21,8);
                    g.DrawLine(pen,3,16,3,20);g.DrawLine(pen,3,20,8,20);
                    g.DrawLine(pen,16,20,21,20);g.DrawLine(pen,21,20,21,16);
                    g.DrawEllipse(pen,8,8,8,8);break;
                case "people":
                    g.DrawEllipse(pen,4,4,8,8);g.DrawArc(pen,1,14,14,12,180,180);
                    g.DrawArc(pen,12,4,7,8,280,167);g.DrawArc(pen,11,14,11,12,279,81);break;
                case "user":
                    g.DrawEllipse(pen,5,4,8,8);g.DrawArc(pen,2,14,14,12,180,180);
                    g.DrawLine(pen,16,11,22,11);g.DrawLine(pen,19,8,19,14);break;
                case "play":g.DrawPolygon(pen,new[]{new Point(6,4),new Point(20,12),new Point(6,20)});break;
                case "pause":g.DrawLine(pen,8,5,8,19);g.DrawLine(pen,16,5,16,19);break;
                case "sound":
                case "mute":
                    g.DrawPolygon(pen,new[]{new Point(2,9),new Point(6,9),new Point(12,4),new Point(12,20),new Point(6,15),new Point(2,15)});
                    if(kind=="mute"){g.DrawLine(pen,16,9,22,15);g.DrawLine(pen,16,15,22,9);}
                    else{g.DrawArc(pen,10,7,8,10,-53,106);g.DrawArc(pen,7,3,15,18,-55,110);}
                    break;
                case "tray":
                    g.DrawLine(pen,12,3,12,15);g.DrawLines(pen,new[]{new Point(7,10),new Point(12,15),new Point(17,10)});
                    g.DrawLines(pen,new[]{new Point(3,15),new Point(3,20),new Point(21,20),new Point(21,15)});break;
                case "box":
                    using(var outline=Round(new Rectangle(2,4,20,16),3))g.DrawPath(pen,outline);
                    g.DrawLine(pen,3,9,21,9);g.DrawLine(pen,6,6.5f,7,6.5f);break;
                case "layers":
                    g.DrawPolygon(pen,new[]{new Point(2,7),new Point(12,2),new Point(22,7),new Point(12,12)});
                    g.DrawLines(pen,new[]{new Point(2,12),new Point(12,17),new Point(22,12)});
                    g.DrawLines(pen,new[]{new Point(2,17),new Point(12,22),new Point(22,17)});break;
                case "shield":
                    g.DrawLines(pen,new[]{new Point(12,2),new Point(4,5),new Point(4,12)});
                    g.DrawBezier(pen,4,12,4,17,9,20,12,22);g.DrawBezier(pen,12,22,15,20,20,17,20,12);
                    g.DrawLines(pen,new[]{new Point(20,12),new Point(20,5),new Point(12,2)});
                    g.DrawLines(pen,new[]{new Point(8,12),new Point(11,15),new Point(16,9)});break;
                case "pulse":
                    g.DrawLines(pen,new[]{new Point(2,12),new Point(7,12),new Point(10,4),new Point(14,20),new Point(17,12),new Point(22,12)});break;
                case "tune":
                    g.DrawLine(pen,3,7,6,7);g.DrawEllipse(pen,6,4,6,6);g.DrawLine(pen,12,7,21,7);
                    g.DrawLine(pen,3,17,12,17);g.DrawEllipse(pen,12,14,6,6);g.DrawLine(pen,18,17,21,17);break;
                case "power":g.DrawLine(pen,12,2,12,11);g.DrawArc(pen,3,3,18,18,-55,290);break;
                case "delete":
                    g.DrawLine(pen,3,6,21,6);g.DrawLine(pen,9,3,15,3);
                    g.DrawLines(pen,new[]{new Point(5,6),new Point(7,21),new Point(17,21),new Point(19,6)});
                    g.DrawLine(pen,10,10,10,17);g.DrawLine(pen,14,10,14,17);break;
                case "plus":g.DrawLine(pen,4,12,20,12);g.DrawLine(pen,12,4,12,20);break;
                case "photo":
                    using(var outline=Round(new Rectangle(2,3,20,18),3))g.DrawPath(pen,outline);
                    g.DrawEllipse(pen,6,7,4,4);
                    g.DrawLines(pen,new[]{new Point(4,19),new Point(9,14),new Point(12,17),new Point(17,11),new Point(21,15)});break;
                case "paste":
                    using(var outline=Round(new Rectangle(4,5,16,16),2))g.DrawPath(pen,outline);
                    g.DrawRectangle(pen,9,2,6,5);g.DrawLine(pen,8,12,16,12);g.DrawLine(pen,8,16,13,16);break;
                case "check":g.DrawLines(pen,new[]{new Point(4,12),new Point(10,18),new Point(20,6)});break;
            }
        }
        g.Restore(saved);
    }
}

internal sealed class QButton : Button
{
    internal string Symbol;
    internal Color Outside=Color.Empty;
    private bool over,pressed;
    internal QButton()
    {
        FlatStyle=FlatStyle.Flat;Cursor=Cursors.Hand;
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
    }
    protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){over=pressed=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){pressed=true;Invalidate();base.OnMouseDown(e);}
    protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;int em=(int)Font.Size;
        g.Clear(Outside.IsEmpty?(Parent==null?Theme.Paper:Parent.BackColor):Outside);
        Color bg=Enabled?BackColor:Theme.Fog,fg=Enabled?ForeColor:Color.FromArgb(133,134,142);
        if(Enabled && over)bg=pressed?ControlPaint.Dark(bg,.1f):
            (BackColor==Color.White?Theme.Wash:ControlPaint.Light(bg,.12f));
        var line=Enabled && Focused && ShowFocusCues?Theme.Red:bg==Color.White?Theme.Line:Color.Transparent;
        Theme.Box(g,ClientRectangle,Math.Max(4,em*2/5),bg,line);
        if(Enabled && Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-3,-3),fg,bg);
        string glyph=Text=="恢复遮挡"?"play":Symbol;
        Rectangle r=ClientRectangle;
        int w=TextRenderer.MeasureText(g,Text,Font,new Size(2000,2000),TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width;
        if(!String.IsNullOrEmpty(glyph) && w+em*2<Width)
        {
            int icon=em*13/10,pad=em/2;
            Theme.Glyph(g,glyph,new Rectangle((Width-w-icon-pad)/2,(Height-icon)/2,icon,icon),fg);
            r.X+=icon+pad;r.Width-=icon+pad;
        }
        TextRenderer.DrawText(g,Text,Font,r,fg,Theme.Center);
    }
}

internal sealed class SwitchButton : CheckBox
{
    internal SwitchButton()
    {
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        BackColor=Color.White;Cursor=Cursors.Hand;
    }
    protected override void OnCheckedChanged(EventArgs e){Invalidate();base.OnCheckedChanged(e);}
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;g.Clear(BackColor);
        int h=Height-4,w=Width-4;
        var bg=!Enabled?Theme.Fog:Checked?Theme.Red:Color.FromArgb(174,176,186);
        Theme.Box(g,new Rectangle(2,2,w,h),h/2,bg,Color.Transparent);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        int gap=Math.Max(2,h/8),d=h-2*gap-1;
        g.FillEllipse(Brushes.White,(Checked?2+w-d-1-gap:2+gap),2+gap,d,d);
        if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
    }
}
