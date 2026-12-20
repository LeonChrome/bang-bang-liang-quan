using System;
using System.Collections.Generic;
using System.Diagnostics;

// Only synthetic BGRA strips. No window, clipboard, network or capture calls.
static class Tests
{
    // IDs 0-3 are incoming, ID 4 is outgoing. Height includes the entire bubble.
    struct Row
    {
        public int Id, Y, Height;
        public Row(int id, int y, int h = 54) { Id = id; Y = y; Height = h; }
    }

    static readonly byte[,] Palette = {
        { 80, 57, 179 }, { 196, 124, 56 }, { 105, 158, 76 }, { 48, 144, 209 }, { 174, 61, 118 }
    };
    static byte[] Icon(int id, int size, int inset)
    {
        int w = size - 2 * inset;
        byte[] pixels = new byte[4 * w * w];
        for (int y = inset; y < size - inset; ++y)
        for (int x = inset; x < size - inset; ++x)
        {
            int tone = (id + 4 * x / size + (id + 2) * y / size) % 5;
            int i = 4 * ((y - inset) * w + x - inset);
            for (int k = 0; k < 3; ++k)
                pixels[i+k] = (byte)(Palette[tone, k] + 18 * Math.Sin((x + k + id * y) / 9.0));
            pixels[i+3] = 255;
        }
        return pixels;
    }

    static bool Check(string label, Row[] rows, int[] ids, bool dark = false,
        int size = 40, int height = 650, int inset = 0, bool noisy = false,
        bool guard = false, int guardUntil = 0, bool measure = false)
    {
        int x = size * 11 / 20, width = x + size + size / 10, w = size - inset * 2;
        byte[] left = new byte[4 * width * height], right = new byte[left.Length];
        for (int i = 0; i < left.Length; ++i)
            if ((i & 3) != 3) left[i] = right[i] = (byte)(dark ? 27 : 245);
        foreach (Row row in rows)
        {
            bool mine = row.Id == 4;
            byte[] pixels = Icon(row.Id, size, 0);
            int startX = mine ? width - x - size : x;
            for (int y = Math.Max(0, -row.Y); y < size && row.Y + y < height; ++y)
                Buffer.BlockCopy(pixels, 4*y*size, mine ? right : left, 4*((row.Y+y)*width+startX), 4*size);
        }
        for (int i = 0; i < left.Length; ++i)
        {
            if ((i & 3) == 3) left[i] = right[i] = 0; // Simulate unused capture alpha.
            else if (noisy) left[i] = (byte)(left[i] + (i * 13 % 17) - 8);
        }
        var targets = new List<Avatar>();
        foreach (int id in ids)
            targets.Add(new Avatar { X=x+inset, Y=87, W=w, H=w, Pixels=Icon(id,size,inset) });

        List<Band> bands = Matcher.Find(left, right, width, height, targets, guard);
        int prev = 0;
        bool[] covered = new bool[height];
        foreach (Band band in bands)
        {
            if (band.Start < prev || band.End <= band.Start || band.End > height)
                throw new InvalidOperationException(label + " invalid or overlapping bands");
            for (int y = band.Start; y < band.End; ++y) covered[y] = true;
            prev = band.End;
        }
        bool any = guardUntil > 0;
        // Ignore the margins between rows, which may include a mask safety buffer.
        for (int y = 0; y < guardUntil; ++y)
            if (!covered[y]) { Console.WriteLine("FAIL {0}: guard missed {1}", label, y); return false; }
        foreach (Row row in rows)
        {
            bool expected = Array.IndexOf(ids, row.Id) >= 0;
            any |= expected;
            int end = Math.Min(height, row.Y + Math.Max(size,row.Height) - 3);
            for (int y = Math.Max(0, row.Y+3); y < end; ++y)
                if (covered[y] != expected)
                {
                    Console.WriteLine("FAIL {0}: row {1}, y={2}, expected masked={3}", label, row.Id, y, expected);
                    return false;
                }
        }
        if (!any && bands.Count != 0) { Console.WriteLine("FAIL {0}: spurious bands", label); return false; }
        Console.WriteLine("PASS {0} ({1} bands)", label, bands.Count);
        if (measure)
        {
            Stopwatch sw = Stopwatch.StartNew();
            for (int i = 0; i < 30; ++i) Matcher.Find(left, right, width, height, targets, guard);
            sw.Stop();
            Console.WriteLine("Matching only, two {0}x{1} strips, 2 targets: {2:F2} ms/frame", width,height,sw.Elapsed.TotalMilliseconds/30);
        }
        return true;
    }

    static void Assert(bool condition,string message)
    {
        if(!condition)throw new InvalidOperationException(message);
    }
    static void CheckSizeTransition()
    {
        int fill=unchecked((int)0xffedf0f1);
        var pixels=new byte[4*340*193];
        for(int i=0;i<pixels.Length;i+=4){pixels[i]=41;pixels[i+1]=82;pixels[i+2]=176;}
        var prior=new CanvasPixels(320,180);
        prior.Compose(pixels,340,7,5,new List<Band>{new Band{Start=45,End=112}},fill);
        for(int n=0;n<100;n++)
        {
            int w=275+n*67%211,h=158+n*19%90;
            var next=new CanvasPixels(w,h);
            next.CopySafe(prior);
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                int given=next.Pixels[y*w+x];
                int expected=x<prior.Width && y<prior.Height?prior.Pixels[y*prior.Width+x]:fill;
                Assert(given==expected && (given>>24)==-1,"resize transition exposed a row");
            }
            prior=next;
        }
        Console.WriteLine("PASS 100 successive resize transitions with previously processed pixels");
    }
    static void CheckStability()
    {
        const int size=40, w=66, h=320, width=164;
        byte[] left=new byte[w*h*4],right=new byte[left.Length],icon=Icon(0,size,0);
        byte[] body=new byte[(width+14)*(h+15)*4];
        for(int i=0;i<right.Length;i++)right[i]=245;
        for(int i=0;i<body.Length;i+=4){body[i]=83; body[i+1]=82; body[i+2]=81;}
        var targets=new List<Avatar>{new Avatar{X=22,Y=95,W=size,H=size,Pixels=icon}};
        var filter=new FrameFilter();
        var canvas=new CanvasPixels(width,h);
        List<Band> last=null;
        int commits=0,rechecks=0,leaks=0;
        // 测试静止、目标真正离开及滚动。只使用内存。
        for(int i=0;i<600;i++)
        {
            Buffer.BlockCopy(right,0,left,0,right.Length);
            bool miss=i>=240 && i<400;
            if(!miss)
            {
                for(int j=0;j<size;j++)Buffer.BlockCopy(icon,j*size*4,left,4*((95+j)*w+22),size*4);
            }
            var bands=filter.Filter(left,right,w,h,targets);
            Assert((bands.Count==0)==miss,"instant presence or absence");
            if(filter.Changed)rechecks++;
            if(!CanvasPixels.Same(bands,last))
            {
                commits++;
                canvas.Compose(null,0,0,0,bands,filter.Color);
            }
            for(int y=95;y<156;y++)if(((canvas.Pixels[y*width+30]>>24)==0)!=miss){leaks++;break;}
            Assert(canvas.Pixels[20*width+30]==0,"unrelated row should be transparent");
            last=bands;
        }
        Console.WriteLine("Static, disappear, return: 600 frames, {0} matches, {1} draws, {2} incorrect frames",rechecks,commits,leaks);
        Assert(rechecks==3 && commits==3 && leaks==0,"static or no target");
        filter.Clear();
        for(int i=0;i<240;i++)
        {
            int y=55+Math.Abs(i%120-60)*2;
            Buffer.BlockCopy(right,0,left,0,right.Length);
            for(int j=0;j<size;j++)Buffer.BlockCopy(icon,j*size*4,left,4*((y+j)*w+22),size*4);
            var bands=filter.Filter(left,right,w,h,targets);
            Assert(bands.Count==1 && bands[0].Start==y-12,"mask follows scrolling without trailing edge");
            canvas.Compose(body,width+14,6,5,bands,filter.Color);
            Assert(canvas.Pixels[width*20+10]==unchecked((int)0xff515253),"normal content failed");
            for(int row=y;row<y+65;row++)
            {
                int pixel=canvas.Pixels[row*width+35];
                Assert(pixel!=unchecked((int)0xff515253) && ((uint)pixel>>24)==255,"unmasked in buffered frame");
            }
        }
        Console.WriteLine("PASS 240 moving, precomposed frames, all tested rows opaque");
        filter.Clear();
        var stable=new Stability();
        var first=new List<Band>{new Band{Start=22,End=87}, new Band{Start=123,End=165}};
        stable.Apply(first);
        for(int i=1;i<=180;i++)
        {
            var raw=new List<Band>{new Band{Start=22+i%3,End=87-i%2}};
            if(i%5==0)raw.Add(first[1]);
            var res=stable.Apply(raw);
            Assert(res[0].Start>=22 && res[0].Start<=22+i%3 && res[0].End>=87-i%2 && res.Count==(i%5==0?2:1),"boundary or partial dropout");
        }
        var empty=stable.Apply(new List<Band>());
        canvas.Compose(body,width+14,6,5,empty,filter.Color);
        Assert(empty.Count==0 && Array.TrueForAll(canvas.Pixels,k=>k==unchecked((int)0xff515253)),"no-hit mirror must show verified frame");
        canvas.Compose(null,0,0,0,empty,0);
        Assert(Array.TrueForAll(canvas.Pixels,k=>k==0),"empty compatibility layer");
        Console.WriteLine("PASS 180 jitter and partial-loss frames, no stale mask, opaque mirror");
    }
    public static int Run()
    {
        try
        {
            Row[] basic = { new Row(1,14), new Row(0,98), new Row(4,177), new Row(2,267), new Row(0,352), new Row(3,439) };
            int[] one = { 0 };
            bool ok = Check("blank", new Row[0], one);
            ok &= Check("no rules", basic, new int[0]);
            ok &= Check("unseen", new[] { new Row(1,32), new Row(4,132), new Row(2,232), new Row(3,332) }, one);
            ok &= Check("light, repeated", basic, one);
            ok &= Check("dark, adjacent targets", basic, new[] { 0,2 }, dark:true);
            ok &= Check("long and final", new[] { new Row(1,17), new Row(0,94,313), new Row(2,430), new Row(0,520,130) }, one);
            ok &= Check("inset, slight noise", basic, one, inset:2, noisy:true);
            ok &= Check("partial target", new[] { new Row(0,-14), new Row(3,69), new Row(0,625) }, one);
            ok &= Check("no top guard", new[] { new Row(1,-29,108), new Row(2,114), new Row(0,199), new Row(4,301) }, one, guard:true);
            ok &= Check("scaled", new[] { new Row(0,31,76), new Row(2,130,70), new Row(4,230,65), new Row(1,340,88),
                new Row(0,455,130), new Row(3,620,80), new Row(1,750,86), new Row(4,870,65) },
                new[] { 0,1 }, size:60, height:960, measure:true);
            CheckStability();CheckSizeTransition();PhotoTests.Run();ArchiveTests83.Run();PreferencesTests84.Run();ManageTests84.Run();QuickBindTests85.Run();PassEditorTests85.Run();HotkeyTests86.Run();
            Console.WriteLine("PASS quick bind, 96-192 DPI, manual fallback, empty lists, member and group passes, editor undo and expiry");
            CaptureTests84.Run();IconFinderTests.Run();TrayTests.Run();
            TitleTests.Run();Console.WriteLine("PASS 15 title tests");
            RoomTests.Run();Console.WriteLine("PASS 56 fast group switches, independent lists, unknown or ambiguous group");
            MatchTests.Run();HitTests.Run();CowTests.Run();FollowTests.Run();PressTests.Run();DenseTests.Run();SceneTests82.Run();EdgeScrollTests.Run();HandoffTests.Run();
            TrackingTests.Run();ContinuationTests.Run();ScrollTests.Run();
            Console.WriteLine("PASS 72 high-motion frames, 4773600 pixel comparisons");
            Console.WriteLine("PASS title relocation and continuation of clipped messages");
            return ok ? 0 : 1;
        }
        catch (Exception ex) { Console.WriteLine(ex.ToString()); return 1; }
    }
}
