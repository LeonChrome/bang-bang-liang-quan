using System;
using System.Drawing;

// 所有画面均在内存里独立绘制。虚拟句柄只存入 Room，不传给窗口 API。
internal static class PhotoTests
{
    private static void Check(bool ok,string what)
    {
        if(!ok)throw new InvalidOperationException("Photo test failed: "+what);
    }
    private static Room Mock()
    {
        byte[] title=new byte[24*14*4];
        using(var image=new Bitmap(24,14))
        {
            using(var g=Graphics.FromImage(image))
            {
                g.Clear(Color.White);
                g.FillRectangle(Brushes.Black,5,3,14,2);
                g.FillRectangle(Brushes.Black,11,4,2,7);
            }
            Strip.Read(image,new Rectangle(0,0,24,14),title);
        }
        return new Room(1,new IntPtr(4711),96,new Size(640,440),
            new Rectangle(24,10,24,14),new Rectangle(14,46,610,320),title);
    }
    private static void Icon(Graphics g,int x,int y,int n,bool target)
    {
        g.FillRectangle(target?Brushes.SteelBlue:Brushes.OrangeRed,x,y,n,n);
        g.FillRectangle(target?Brushes.CadetBlue:Brushes.Gold,x+n/8,y+n/4,n/2,n/2);
        g.FillRectangle(target?Brushes.LightSteelBlue:Brushes.Salmon,x+n/2,y+n/8,n/4,3*n/4);
    }
    private static void CheckStrip(Room room,bool target,bool noise)
    {
        const int w=60,h=180;
        byte[] left=new byte[4*w*h],right=new byte[left.Length];
        using(var image=new Bitmap(w,h))
        {
            using(var g=Graphics.FromImage(image))g.Clear(Color.WhiteSmoke);
            Strip.Read(image,new Rectangle(0,0,w,h),right);
            using(var g=Graphics.FromImage(image))
            {
                Icon(g,15,21,32,target);
                Icon(g,15,104,32,false);
            }
            Strip.Read(image,new Rectangle(0,0,w,h),left);
        }
        if(noise)
        {
            var random=new Random(1234);
            for(int i=0;i<left.Length;i++)if(i%4!=3)
                left[i]=(byte)Math.Max(0,Math.Min(255,left[i]+random.Next(-4,5)));
        }
        var bands=Matcher.Find(left,right,w,h,room.Members,false);
        Check(target ? bands.Count==1 && bands[0].Start<=21 && bands[0].End>=53 && bands[0].End<=104 :
            bands.Count==0,"left strip, target="+target+", noise="+noise);
    }
    private static void Import(int n)
    {
        using(var screen=new Bitmap(180,130))
        using(var bound=Mock())
        {
            var marker=new Rectangle(15,60,32,32);
            byte[] draftPixels;
            using(var draft=new Room(1,"合成图"))
            {
                using(var g=Graphics.FromImage(screen))
                {
                    g.Clear(Color.Magenta);
                    Icon(g,71,33,n,true);
                }
                using(var crop=PhotoPicker.Crop(screen,new Rectangle(71,33,n,n)))
                {
                    Check(crop.Size==new Size(n,n),"crop dimensions");
                    for(int y=0;y<n;y++)for(int x=0;x<n;x++)
                        Check(crop.GetPixel(x,y)==screen.GetPixel(71+x,33+y),"crop coordinates");
                    Check(AvatarLibrary.Add(draft,crop,"蓝色")==null,"add to draft");
                    Check(AvatarLibrary.Add(draft,crop,"重复")!=null && draft.Members.Count==1,"duplicate");
                }
                draftPixels=draft.Members[0].Pixels;
                Check(draft.Members[0].X==0 && draft.Marker.IsEmpty,"no window data in draft");
                AvatarLibrary.BindMembers(draft,bound,marker);
                Check(bound.Marker==marker && bound.Label==draft.Label && bound.Members.Count==1,"binding");
                var icon=bound.Members[0];
                Check(icon.X==15 && icon.Y==60 && icon.W==32 && icon.H==32 &&
                    icon.Note=="蓝色" && icon.Imported,"marker and note");
                Check(!Object.ReferenceEquals(icon.Pixels,draftPixels),"independent storage");
                if(n==32)Check(PixelBytes.Equal(draftPixels,icon.Pixels),"no resampling at 1:1");
                var duplicate=new Avatar{W=32,H=32,X=16,Pixels=(byte[])icon.Pixels.Clone()};
                for(int i=3;i<duplicate.Pixels.Length;i+=4)duplicate.Pixels[i]=0;
                Check(!AvatarLibrary.AddUnique(bound,duplicate) && bound.Members.Count==1,"ignore alpha");
                Check(Array.TrueForAll(duplicate.Pixels,b=>b==0),"clear rejected duplicate");
            }
            Check(Array.TrueForAll(draftPixels,b=>b==0),"clear draft");
            CheckStrip(bound,true,false);
            CheckStrip(bound,true,true);
            CheckStrip(bound,false,true);
        }
    }
    internal static void Run()
    {
        var screen=new Rectangle(-1920,-140,4480,1580);
        Check(RegionGrab.Selection(new Point(-300,55),new Point(-350,22),screen,true)==
            new Rectangle(-333,22,33,33),"reverse square, second monitor");
        Check(RegionGrab.Selection(new Point(-2000,-150),new Point(-1800,100),screen,false)==
            new Rectangle(-1920,-140,120,240),"clamp to desktop");
        Check(RegionGrab.Selection(Point.Empty,Point.Empty,screen,false).IsEmpty,"no click capture");
        Check(RegionGrab.Selection(new Point(7,12),new Point(55,2),screen,false)==
            new Rectangle(7,2,48,10),"rectangular area");
        Check(PhotoPicker.InitialBox(new Size(36,32))==new Rectangle(2,0,32,32),"center near square");
        Check(PhotoPicker.InitialBox(new Size(180,130)).IsEmpty,"no automatic screenshot crop");
        Import(32);
        Import(64);
        Import(16);
        using(var draft=new Room(1,"容量"))
        using(var crop=new Bitmap(24,24))
        {
            for(int i=0;i<=12;i++)
            {
                using(var g=Graphics.FromImage(crop))g.Clear(Color.FromArgb(50+15*i,80,180));
                Check((AvatarLibrary.Add(draft,crop,"")==null)==(i<12),"12 member cap");
            }
            Check(draft.Members.Count==12,"limit preserved");
        }
        Console.WriteLine("PASS screenshot selection, crop, 16/32/64 px binding, target, negative, noise, de-duplication, 12 member limit");
        using(var one=Mock())
        using(var blank=new Room(2,"空名单"))
        using(var crop=new Bitmap(32,32))
        {
            one.Marker=new Rectangle(15,60,32,32);
            using(var g=Graphics.FromImage(crop))Icon(g,0,0,32,true);
            Check(AvatarLibrary.Add(one,crop,"蓝色")==null,"add to existing room");
            CheckStrip(one,true,false);
            byte[] file=ListArchive.Encode(new System.Collections.Generic.List<Room>{one,blank});
            var items=ListArchive.Decode(file);
            try
            {
                Check(items.Count==2 && items[0].Owner==IntPtr.Zero && items[0].Header.IsEmpty &&
                    items[0].Marker.IsEmpty && items[1].Members.Count==0 && items[1].Label=="空名单","drafts only");
                Check(items[0].Members[0].Note=="蓝色" && items[0].Members[0].X==0,"notes without coordinates");
                using(var dest=Mock())
                {
                    AvatarLibrary.BindMembers(items[0],dest,one.Marker);
                    CheckStrip(dest,true,true);
                }
            }
            finally{foreach(var r in items)r.Dispose();}
            file[file.Length-1]^=1;
            bool rejected=false;
            try{ListArchive.Decode(file);}catch(System.IO.InvalidDataException){rejected=true;}
            Check(rejected,"corrupted file must fail");
        }
        Console.WriteLine("PASS encrypted lists, tamper rejection, rebind and use (in memory)");
        Console.WriteLine("Borderless capture API available: "+CaptureBorder.Supported()+" (no permission request)");
    }
}
