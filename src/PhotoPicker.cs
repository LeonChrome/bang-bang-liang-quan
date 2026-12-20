using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

// 只在明确点选后读取图片。原图归本对话框所有，回调只在调用期间借用裁剪结果。
internal sealed class PhotoPicker : Form
{
    private readonly Func<Bitmap,string,string> add;
    private readonly Color paper=Theme.Paper,ink=Theme.Ink,accent=Theme.Red,muted=Theme.Sub;
    private readonly Button open=new QButton(), paste=new QButton(), fit=new QButton(), all=new QButton(),
        append=new QButton(), done=new QButton();
    private readonly Label heading=new Label(), info=new Label(), size=new Label(), caption=new Label(),
        status=new Label();
    private readonly TextBox note=new TextBox {MaxLength=24,AccessibleName="头像备注"};
    private readonly Canvas view=new Canvas();
    private Font normal,bold,title;
    private int total;

    public PhotoPicker(Func<Bitmap,string,string> add)
    {
        if(add==null)throw new ArgumentNullException("add");
        this.add=add;
        AutoScaleMode=AutoScaleMode.None;
        Text="爱与和平  ·  从图片添加头像";Icon=Theme.AppIcon;DoubleBuffered=true;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        StartPosition=FormStartPosition.CenterParent;
        MinimizeBox=MaximizeBox=ShowInTaskbar=false;
        BackColor=paper;
        ForeColor=ink;
        foreach(var l in new[]{heading,info,size,caption,status})
        {
            l.UseMnemonic=false;
            l.TextAlign=ContentAlignment.MiddleLeft;
            l.AutoEllipsis=true;
            l.ForeColor=l==heading?ink:muted;
            Controls.Add(l);
        }
        foreach(var b in new[]{open,paste,fit,all,append,done})
        {
            b.FlatStyle=FlatStyle.Flat;
            b.FlatAppearance.BorderColor=b==append?accent:Theme.Line;
            b.BackColor=b==append?accent:Color.White;
            b.ForeColor=b==append?Color.White:ink;
            b.Cursor=Cursors.Hand;
            Controls.Add(b);
        }
        Controls.Add(note);
        Controls.Add(view);
        heading.Text="添加头像";((QButton)open).Symbol="photo";((QButton)paste).Symbol="paste";
        ((QButton)append).Symbol="plus";((QButton)done).Symbol="check";
        info.Text="直接点头像，或拖选正方形。滚轮缩放，右键平移，方向键微调。";
        open.Text="选择图片";
        paste.Text="粘贴图片";
        fit.Text="适应窗口";
        all.Text="使用整图";
        append.Text="添加到名单";
        done.Text="完成";
        caption.Text="备注（可选）";
        open.Click+=delegate{Choose();};
        paste.Click+=delegate{LoadClipboardPhoto();};
        fit.Click+=delegate{view.Fit();view.Focus();};
        all.Click+=delegate{view.Whole();view.Focus();};
        append.Click+=delegate{Submit();};
        done.DialogResult=DialogResult.OK;
        CancelButton=done;
        view.Changed=UpdateSelection;
        view.Feedback=delegate(bool hit){Message(hit?"已选中头像，确认后点「添加到名单」。":"未找到完整头像。请拖选头像，或放大后重试。",!hit);};
        Message("可选本地 PNG、JPG 或 BMP，也可按 Ctrl + V 粘贴图片。",false);
        UpdateSelection();
        LayoutControls(96);
    }

    private int dpi;
    private int U(int n){return (int)Math.Round(n*dpi/96.0);}
    private void Place(Control c,int x,int y,int w,int h,Font f)
    {
        c.Font=f;
        c.SetBounds(U(x),U(y),U(w),U(h));
    }
    private void LayoutControls(int scale)
    {
        SuspendLayout();
        var old=new[]{normal,bold,title};
        dpi=Math.Max(72,scale);
        normal=new Font("Microsoft YaHei UI",U(13),FontStyle.Regular,GraphicsUnit.Pixel);
        bold=new Font("Microsoft YaHei UI",U(14),FontStyle.Bold,GraphicsUnit.Pixel);
        title=new Font("Microsoft YaHei UI",U(21),FontStyle.Bold,GraphicsUnit.Pixel);
        int height=Math.Min(560,Math.Max(390,(Screen.FromControl(this).WorkingArea.Height-U(68))*96/dpi));
        ClientSize=new Size(U(662),U(height));
        Place(heading,64,12,280,36,title);
        Place(open,408,14,112,34,bold);
        Place(paste,528,14,114,34,bold);
        Place(info,20,53,622,26,normal);
        Place(view,20,84,622,height-225,bold);
        Place(size,20,height-136,370,34,normal);
        Place(fit,426,height-134,104,30,normal);
        Place(all,538,height-134,104,30,normal);
        Place(caption,20,height-92,91,34,normal);
        Place(note,111,height-87,280,28,normal);
        Place(append,408,height-93,126,36,bold);
        Place(done,542,height-93,100,36,bold);
        Place(status,20,height-49,622,33,normal);
        foreach(var f in old)if(f!=null)f.Dispose();
        ResumeLayout(false);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Brand.Mark(e.Graphics,new Rectangle(U(19),U(12),U(37),U(37)));
    }
    protected override void OnLoad(EventArgs e)
    {
        LayoutControls(DeviceDpi);
        base.OnLoad(e);
        if(view.Photo!=null)ActiveControl=view;
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
    {
        if(keyData==(Keys.Control|Keys.V) && !note.ContainsFocus)
        {
            LoadClipboardPhoto();
            return true;
        }
        return base.ProcessCmdKey(ref msg,keyData);
    }
    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        LayoutControls(e.DeviceDpiNew);
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if(disposing)foreach(var f in new[]{normal,bold,title})if(f!=null)f.Dispose();
    }
    private void Message(string text,bool error)
    {
        status.ForeColor=error?Theme.Red:Theme.Sub;
        status.Text=text;
    }
    private void UpdateSelection()
    {
        var p=view.Photo;
        int w=view.Box.Width;
        fit.Enabled=p!=null;
        all.Enabled=p!=null && !InitialBox(p.Size).IsEmpty;
        all.Text=p!=null && p.Width!=p.Height?"居中方框":"使用整图";
        append.Enabled=w>=10;
        size.Text=p==null?"等待选择图片":Math.Round(view.Zoom*100)+"%   ·   "+
            (w==0?"请框选头像":w+" × "+w+" 像素"+(w<10?"   ·   选区太小":""));
    }
    // 由调用方在 ShowDialog 之前交付截图。无论是否通过尺寸检查，所有权都移交给本对话框。
    internal void SetInitialPhoto(Bitmap photo)
    {
        if(photo==null)throw new ArgumentNullException("photo");
        try{CheckSize(photo.Width,photo.Height);}
        catch(InvalidDataException ex){photo.Dispose();Message(ex.Message,true);return;}
        catch{photo.Dispose();throw;}
        ShowPhoto(photo);
    }
    internal static Rectangle InitialBox(Size size)
    {
        int n=Math.Min(size.Width,size.Height);
        if(n<10 || Math.Abs(size.Width-size.Height)>4)return Rectangle.Empty;
        return new Rectangle((size.Width-n)/2,(size.Height-n)/2,n,n);
    }
    private void ShowPhoto(Bitmap image)
    {
        view.SetPhoto(image);
        Message(image.Width==image.Height?"已选整张方图。若图中还有其他内容，请重新框选头像。":
            !view.Box.IsEmpty?"已按较短一边居中选取正方形。可用方向键微调后添加。":
            "点一下画面中的完整头像。也可以拖选头像四边。",false);
        if(Visible)view.Focus();
    }
    internal void Choose()
    {
        using(var dialog=new OpenFileDialog{Title="选择本地头像或截图",Filter="图片|*.png;*.jpg;*.jpeg;*.bmp",
            RestoreDirectory=true,CheckFileExists=true,Multiselect=false})
        {
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            try{ShowPhoto(ReadLocal(dialog.FileName));}
            catch(InvalidDataException ex){Message(ex.Message,true);}
            catch(Exception){Message("无法打开图片，请选择可读取的本地 PNG、JPG 或 BMP 文件。",true);}
        }
    }
    // 只响应用户点击粘贴按钮或显式按 Ctrl + V，支持管理窗口在 ShowDialog 前调用。
    internal void LoadClipboardPhoto()
    {
        try
        {
            using(Image im=Clipboard.GetImage())
            {
                if(im==null){Message("剪贴板中没有图片。请先复制图片或截图。",true);return;}
                CheckSize(im.Width,im.Height);
                ShowPhoto(new Bitmap(im));
            }
        }
        catch(InvalidDataException ex){Message(ex.Message,true);}
        catch(Exception){Message("无法读取剪贴板中的图片。可将图片保存到本地后选择。",true);}
    }
    private void Submit()
    {
        if(view.Photo==null || view.Box.Width<10)return;
        string error;
        try
        {
            using(var crop=Crop(view.Photo,view.Box))error=add(crop,note.Text.Trim());
        }
        catch(Exception){Message("无法添加这个选区，请重新框选。",true);return;}
        if(!string.IsNullOrEmpty(error)){Message(error,true);return;}
        total++;
        note.Clear();
        view.ClearBox();
        Message("本次已添加 "+total+" 个头像。可在这张图中继续框选，或换一张图片。",false);
        view.Focus();
    }

    private static void CheckSize(int width,int height)
    {
        if(width<10 || height<10 || width>16384 || height>16384 || (long)width*height>32000000)
            throw new InvalidDataException("图片每边须在 10 至 16384 像素之间，总像素数不超过 3200 万。");
    }
    private static int Big16(BinaryReader b){return (b.ReadByte()<<8)|b.ReadByte();}
    private static int Big32(BinaryReader b){return (Big16(b)<<16)|Big16(b);}
    // 在调用解码器之前限制像素数，不依靠文件扩展名。
    private static Size Dimensions(BinaryReader b)
    {
        Stream s=b.BaseStream;
        int format=Big16(b);
        if(format==0x8950 && Big16(b)==0x4e47 && Big32(b)==0x0d0a1a0a &&
            Big32(b)==13 && Big32(b)==0x49484452)return new Size(Big32(b),Big32(b));
        if(format==0x424d)
        {
            s.Position=14;
            if(b.ReadInt32()>=40)return new Size(b.ReadInt32(),Math.Abs(b.ReadInt32()));
        }
        if(format==0xffd8)
        {
            while(s.Position<s.Length && b.ReadByte()==0xff)
            {
                int id;
                do{id=b.ReadByte();}while(id==0xff);
                if(id==0xda || id==0xd9)break;
                int length=Big16(b);
                if(length<2 || s.Position+length-2>s.Length)break;
                if(id>=0xc0 && id<=0xc2 && length>=8)
                {
                    b.ReadByte();
                    int height=Big16(b);
                    return new Size(Big16(b),height);
                }
                s.Position+=length-2;
            }
        }
        throw new InvalidDataException("不支持此图片格式，请使用 PNG、JPG 或 BMP。");
    }
    internal static Bitmap ReadLocal(string file)
    {
        string path=Path.GetFullPath(file);
        if(path.StartsWith(@"\\") || new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network)
            throw new InvalidDataException("请先将图片保存到本地磁盘。");
        using(var s=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))
        using(var b=new BinaryReader(s))
        {
            if(s.Length>32*1024*1024)throw new InvalidDataException("请选择不超过 32 MB 的图片。");
            var size=Dimensions(b);
            CheckSize(size.Width,size.Height);
            s.Position=0;
            using(var image=Image.FromStream(s,false,false))
            {
                if(image.Size!=size)throw new InvalidDataException("图片尺寸异常。");
                return new Bitmap(image);
            }
        }
    }
    internal static Bitmap Crop(Bitmap source,Rectangle square)
    {
        if(source==null || square.Width<=0 || square.Width!=square.Height ||
            !new Rectangle(Point.Empty,source.Size).Contains(square))throw new ArgumentException("选区超出图片范围。");
        int n=Math.Min(square.Width,1024);
        Bitmap output=new Bitmap(n,n,PixelFormat.Format32bppArgb);
        try
        {
            using(var g=Graphics.FromImage(output))
            {
                g.Clear(Color.White);
                g.InterpolationMode=n==square.Width?InterpolationMode.NearestNeighbor:InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.DrawImage(source,new Rectangle(0,0,n,n),square,GraphicsUnit.Pixel);
            }
            return output;
        }
        catch{output.Dispose();throw;}
    }

    private sealed class Canvas : Control
    {
        internal Bitmap Photo;
        internal Rectangle Box {get;private set;}
        internal double Zoom=1;
        internal Action Changed;
        private double x,y,min;
        private Point origin,down;
        internal Action<bool> Feedback;
        private MouseButtons drag;
        internal Canvas()
        {
            DoubleBuffered=true;
            ResizeRedraw=true;
            BackColor=Theme.Fog;
            Cursor=Cursors.Cross;
            AccessibleName="头像框选区";
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing && Photo!=null){Photo.Dispose();Photo=null;}
            base.Dispose(disposing);
        }
        internal void SetPhoto(Bitmap p)
        {
            if(Photo!=null)Photo.Dispose();
            Photo=p;
            Box=InitialBox(p.Size);
            Fit();
        }
        internal void Whole(){Box=InitialBox(Photo.Size);Fit();}
        internal void ClearBox(){Box=Rectangle.Empty;RefreshView();}
        protected override void OnResize(EventArgs e){base.OnResize(e);if(Photo!=null)Fit();}
        internal void Fit()
        {
            // 小尺寸头像按画布可用空间放大，选框值保持原始像素。
            min=Math.Max(.001,Math.Min(32,Math.Min((double)(Width-12)/Photo.Width,(double)(Height-12)/Photo.Height)));
            Zoom=min;
            RefreshView();
        }
        private void RefreshView()
        {
            double dx=Width-Photo.Width*Zoom,dy=Height-Photo.Height*Zoom;
            x=dx>0?dx/2:Math.Min(0,Math.Max(dx,x));
            y=dy>0?dy/2:Math.Min(0,Math.Max(dy,y));
            Invalidate();
            Changed();
        }
        private Point Pixel(Point p)
        {
            return new Point(Math.Max(0,Math.Min(Photo.Width,(int)Math.Round((p.X-x)/Zoom))),
                Math.Max(0,Math.Min(Photo.Height,(int)Math.Round((p.Y-y)/Zoom))));
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if(Photo==null || drag!=MouseButtons.None)return;
            double next=Math.Max(min,Math.Min(32,Zoom*Math.Pow(1.35,e.Delta/120.0)));
            x=e.X-(e.X-x)*next/Zoom;
            y=e.Y-(e.Y-y)*next/Zoom;
            Zoom=next;
            RefreshView();
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if(Photo==null || (e.Button!=MouseButtons.Left && e.Button!=MouseButtons.Right))return;
            Focus();Capture=true;drag=e.Button;
            if(drag==MouseButtons.Right){origin=e.Location;Cursor=Cursors.SizeAll;}
            else{down=e.Location;origin=Pixel(e.Location);ClearBox();}
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if(drag==MouseButtons.None || Photo==null)return;
            if(drag==MouseButtons.Right)
            {
                x+=e.X-origin.X;y+=e.Y-origin.Y;
                origin=e.Location;
            }
            else
            {
                Point p=Pixel(e.Location);
                int dx=p.X-origin.X,dy=p.Y-origin.Y;
                int n=Math.Max(Math.Abs(dx),Math.Abs(dy));
                n=Math.Min(n,dx<0?origin.X:Photo.Width-origin.X);
                n=Math.Min(n,dy<0?origin.Y:Photo.Height-origin.Y);
                Box=new Rectangle(origin.X-(dx<0?n:0),origin.Y-(dy<0?n:0),n,n);
            }
            RefreshView();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if(e.Button!=drag)return;
            bool click=drag==MouseButtons.Left && Math.Abs(e.X-down.X)<5 && Math.Abs(e.Y-down.Y)<5;
            if(click)
            {
                Capture=false;
                try{Box=IconFinder.Find(Photo,origin,DeviceDpi);}
                catch(Exception){Box=Rectangle.Empty;}
                RefreshView();Feedback(!Box.IsEmpty);
            }
            else{OnMouseMove(e);Capture=false;}
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            drag=MouseButtons.None;Cursor=Cursors.Cross;
            base.OnMouseCaptureChanged(e);
        }
        protected override bool IsInputKey(Keys key)
        {
            return (key>=Keys.Left && key<=Keys.Down) || base.IsInputKey(key);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if(Photo==null || Box.Width<1)return;
            var next=Box;
            next.Offset(e.KeyCode==Keys.Left?-1:e.KeyCode==Keys.Right?1:0,
                e.KeyCode==Keys.Up?-1:e.KeyCode==Keys.Down?1:0);
            if(new Rectangle(Point.Empty,Photo.Size).Contains(next)){Box=next;RefreshView();}
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            if(Photo==null)
            {
                TextRenderer.DrawText(g,"选择头像文件，或粘贴一张带有头像的截图",Font,ClientRectangle,
                    Theme.Sub,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
                return;
            }
            g.InterpolationMode=Zoom>=1?InterpolationMode.NearestNeighbor:InterpolationMode.Bilinear;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            var dest=new RectangleF((float)x,(float)y,(float)(Photo.Width*Zoom),(float)(Photo.Height*Zoom));
            g.DrawImage(Photo,dest,new RectangleF(0,0,Photo.Width,Photo.Height),GraphicsUnit.Pixel);
            if(Box.Width==0)return;
            var r=Rectangle.FromLTRB((int)Math.Round(x+Box.Left*Zoom),(int)Math.Round(y+Box.Top*Zoom),
                (int)Math.Round(x+Box.Right*Zoom),(int)Math.Round(y+Box.Bottom*Zoom));
            using(var mask=new Region(ClientRectangle))
            using(var brush=new SolidBrush(Color.FromArgb(105,Theme.Ink)))
            {
                mask.Exclude(r);g.FillRegion(brush,mask);
            }
            r.Inflate(1,1);g.DrawRectangle(Pens.White,r);
            r.Inflate(1,1);
            using(var pen=new Pen(Theme.Red,2))g.DrawRectangle(pen,r);
        }
    }
}
