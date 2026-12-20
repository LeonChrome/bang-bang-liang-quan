using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Windows.Forms;

// 只在未显示的窗体内，用模拟数据绘制预览图。
internal static class Render8
{
    static void Prepare(Room r,string label,int n)
    {
        if(label!=null)
        {
            r.Owner=new IntPtr(1);
            using(var title=new Bitmap(129,27))
            {
                using(var g=Graphics.FromImage(title))
                {
                    g.Clear(Color.WhiteSmoke);
                    DemoScene.Text(g,label,6,13,120,15,false,0x242425,false);
                }
                r.Header=new Rectangle(Point.Empty,title.Size);
                r.TitlePixels=new byte[4*title.Width*title.Height];
                Strip.Read(title,r.Header,r.TitlePixels);
            }
        }
        for(int k=0;k<n;k++)
        using(var icon=new Bitmap(46,46))
        {
            using(var g=Graphics.FromImage(icon))
            {
                g.Clear(Color.White);
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                DemoScene.Avatar(g,0,0,k);
            }
            string e=AvatarLibrary.Add(r,icon,new[]{"小橘子","乌云","阿青"}[k]);
            if(e!=null)throw new Exception(e);
        }
    }
    static void Lists85()
    {
        using(var a=new Room(1,"周末骑行"))
        using(var b=new Room(2,"球友群"))
        using(var c=new Room(3,"读书会"))
        {
            Prepare(a,"周末骑行群 (23)",3);
            Prepare(b,"周三羽毛球 (26)",1);
            Prepare(c,null,2);
            a.Members[1].PassUntil=Pass85.Until(15);
            b.PassUntil=Pass85.Until(0);
            using(var lists=new Manage(new System.Collections.Generic.List<Room>{a,b,c},delegate{},delegate{return 4;},
                null,a,null,delegate(Room r){return "匹配 2 段";}))
            {
                lists.Text+="（模拟数据）";
                var right=(ListBox)typeof(Manage).GetField("right",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(lists);
                right.SelectedIndex=1;
                Save(lists,"manage85");
                var resize=typeof(Manage).GetMethod("SetSizes",BindingFlags.NonPublic|BindingFlags.Instance);
                resize.Invoke(lists,new object[]{120});Save(lists,"manage85-125");
                resize.Invoke(lists,new object[]{144});Save(lists,"manage85-150");
                if(right.SelectedItem!=a.Members[1])throw new Exception("DPI change lost selection");
            }
        }
    }
    static void Sheet()
    {
        string[] captions={"图文连发","多人长句","深色文件","窄窗引用"};
        using(var page=new Bitmap(1278,1062))
        using(var g=Graphics.FromImage(page))
        using(var title=Theme.Font(19,true))
        using(var hint=Theme.Font(14))
        using(var line=new Pen(Theme.Line))
        {
            g.Clear(Theme.Paper);
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            for(int j=0;j<4;j++)
            {
                int x=30+(j%2)*624,y=22+j/2*518;
                var demo=new SceneDemo82(j);
                using(var tile=demo.Render(j==1?4800:10500,Mood.Dim,0))
                {
                    int inset=(594-tile.Width)/2;
                    x+=inset;
                    using(var red=new SolidBrush(Theme.Red))g.FillRectangle(red,x,y+5,5,20);
                    using(var ink=new SolidBrush(Theme.Ink))g.DrawString(captions[j],title,ink,x+12,y+1);
                    using(var gray=new SolidBrush(Theme.Sub))
                    using(var right=new StringFormat{Alignment=StringAlignment.Far,LineAlignment=StringAlignment.Center})
                        g.DrawString("爱与和平 8.6   /   模拟群聊",hint,gray,new RectangleF(x,y,tile.Width,32),right);
                    g.DrawRectangle(line,x-1,y+43,tile.Width+1,tile.Height+1);
                    g.DrawImageUnscaled(tile,x,y+44);
                }
            }
            page.Save("sheet82.png",ImageFormat.Png);
        }
    }
    static void Save(Form f,string name)
    {
        if(f.Visible)throw new Exception("not offscreen");
        using(Bitmap b=new Bitmap(f.Width,f.Height))
        {
            f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
            var origin=f.PointToScreen(Point.Empty);
            var getState=typeof(Control).GetMethod("GetState",BindingFlags.NonPublic|BindingFlags.Instance);
            Control[] children=new Control[f.Controls.Count];f.Controls.CopyTo(children,0);
            for(int k=children.Length-1;k>=0;k--)
            {
                Control child=children[k];
                if(getState!=null && !(bool)getState.Invoke(child,new object[]{2}))continue;
                var r=child.Bounds;
                r.Offset(origin.X-f.Left,origin.Y-f.Top);
                child.DrawToBitmap(b,r);
            }
            b.Save(name+".png",ImageFormat.Png);
        }
    }
    [STAThread] public static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        PressActors.WarmUp();
        if(args.Length>0 && args[0]=="chain")
        {
            var scene=new SceneDemo82(0);
            GifExport7.Write("chain82.gif",594,440,230,5,i=>{
                if(i==0)scene.Reset();
                return scene.Render(i*50,Mood.Dim,scene.Auto(i*50-PressDemo.Lead));
            });
            using(var gif=Image.FromFile("chain82.gif"))Console.WriteLine("GIF frames: "+gif.GetFrameCount(FrameDimension.Time));
            return;
        }
        if(args.Length>0 && args[0]=="scenes")
        {
            Sheet();
            for(int i=0;i<4;i++)
            foreach(Mood mode in new[]{Mood.Dim,Mood.Hide})
            {
                var scene=new SceneDemo82(i);
                foreach(int t in new[]{0,1890,4800,8300,10500})
                    using(var f=scene.Render(t,mode,0))
                       f.Save("case"+i+mode+t+".png",ImageFormat.Png);
                if(mode==Mood.Dim)
                {
                    Console.WriteLine("scene "+i+" rows "+String.Join(",",scene.Filter.Rows));
                    for(int j=0;j<scene.Stage.Hits.Count;j++)
                    {
                        var hit=scene.Stage.Hits[j];
                        var row=scene.Canvas.Layout.Get(j);
                        Console.WriteLine("  y="+hit.Y+" end="+hit.End+" body="+row.Right+"x"+row.Bottom+" group "+row.Lead+"-"+row.Tail+" div "+row.Separator);
                    }
                }
            }
            return;
        }
        var demo=new PressDemo();
        if(args.Length>0 && args[0]=="gif")
        {
            GifExport7.Write("scroll8.gif",640,390,232,5,i=>demo.Render(i*50,Mood.Dim,PressDemo.Offset(i*50-PressDemo.Lead)));
            using(var gif=Image.FromFile("scroll8.gif"))Console.WriteLine("GIF frames: "+gif.GetFrameCount(FrameDimension.Time));
            return;
        }
        using(var q=new Quiet())
        {
            Save(q,"main8");
            using(var key=new KeyDialog86(Hotkey86.Default,null,"",delegate{return null;},96))
            {
                Save(key,"shortcut86");
                key.SelectChord(Keys.Control|Keys.Alt|Keys.F9);Save(key,"reserved86");
            }
            using(var conflict=new KeyDialog86(Hotkey86.Default,null,"",delegate(Keys key){
                return Hotkey86.Format(key)+" 已被占用或 Windows 不允许注册。";},144))
            {
                conflict.SelectChord(Keys.Control|Keys.Alt|Keys.Shift|Keys.B);conflict.Commit();
                Save(conflict,"conflict86");
            }
            using(var live=new HealthView84(delegate{return new Health84{
                Uptime="01:28:06",Title="2 个窗口正在工作",Help="当前匹配 3 段消息。画面静止时会减少轮询。",
                Mode="同帧显示   ·   前后台   ·   出击 · 灰显",Lists="2 份已绑定   ·   1 份待绑定   ·   放行 整群 1 份，个人 1 项",
                Storage="名单已记住   ·   显示偏好仅本次",Keys="新增 Ctrl + Alt + F7   ·   Ctrl + Alt + F8 ～ F10",
                Frames="12,396",Work="2.18 ms",Recovery="1 / 1",Error="窗口捕获   0x80004005   ·   00:18:30 前"
            };},delegate{},96)){live.Text+="（模拟数据）";Save(live,"health84");}
            var arrange=typeof(Quiet).GetMethod("Arrange",BindingFlags.Instance|BindingFlags.NonPublic);
            arrange.Invoke(q,new object[]{120});Save(q,"panel125");
            arrange.Invoke(q,new object[]{144});Save(q,"panel150");
        }
        using(var r=new Room(1,"周末骑行群"))
        using(var lists=new Manage(new System.Collections.Generic.List<Room>{r},delegate{},delegate{return 2;}))
        using(var add=new PhotoPicker(delegate(Bitmap crop,string note){return AvatarLibrary.Add(r,crop,note);}))
        {
            Save(lists,"manage81");
            add.SetInitialPhoto(DemoScene.Create());Save(add,"photo81");
        }
        Lists85();Identity81.Save();
        using(var master=Brand.Master(512))master.Save("glove.png",ImageFormat.Png);
        Console.WriteLine("App: "+Theme.AppIcon.Size+", tray: "+Theme.TrayIcon.Size);
        using(var p=new CowPreview(Mood.Dim,96))Save(p,"preview8");
        foreach(var mode in new[]{Mood.Dim,Mood.Hide})
        {
            demo.Reset();
            foreach(int ms in new[]{0,800,1250,1900,2340,2680,3210,4190,5050,6340,7530,8100,8390,8920,9600,10100})
            using(var b=demo.Render(ms+PressDemo.Lead,mode,PressDemo.Offset(ms)))b.Save(mode+ms.ToString()+".png",ImageFormat.Png);
        }
        var single=new DemoShot();
        foreach(int ms in new[]{1350,2650,4210,6210,8310,10000})
            using(var b=single.Render(ms+DemoShot.Lead,Mood.Dim))b.Save("short"+ms+".png",ImageFormat.Png);
        Console.WriteLine("PASS synthetic UI, action and scrolling frames");
    }
}
