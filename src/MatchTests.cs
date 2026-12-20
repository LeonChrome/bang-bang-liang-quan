using System;
using System.Collections.Generic;
using System.Diagnostics;

// 离线合成 BGRA 画面，不连接窗口，不读取屏幕。
static class MatchTests
{
    private const int Width=99, Height=960, Size=60, X=33;
    private static byte[] Image(int id)
    {
        byte[] data=new byte[4*Size*Size];
        var r=new Random(64037+id);
        for(int i=0;i<data.Length;i+=4)
            for(int c=0;c<3;c++)data[i+c]=(byte)r.Next(28,223);
        return data;
    }

    private static byte[] Empty()
    {
        byte[] data=new byte[4*Width*Height];
        for(int i=0;i<data.Length;i++)data[i]=245;
        return data;
    }

    private static void Draw(byte[] strip,byte[] pixels,int y,int shift=0,bool right=false,int dx=0)
    {
        int x=(right?Width-X-Size:X)+dx;
        for(int j=Math.Max(0,-y);j<Size && j+y<Height;j++)
        for(int i=0;i<Size;i++)
        for(int c=0;c<3;c++)
            strip[4*((j+y)*Width+i+x)+c]=(byte)(pixels[4*(j*Size+i)+c]+shift);
    }

    private static List<Avatar> Targets(int n)
    {
        var rules=new List<Avatar>();
        for(int i=0;i<n;i++)
            rules.Add(new Avatar { X=X, W=Size, H=Size, Pixels=Image(i) });
        return rules;
    }

    private static void Check(bool result,string description)
    {
        if(!result)throw new InvalidOperationException("Matcher: "+description);
    }

    // 从同一张 48 px 原图放大到 60 px，模拟两个渲染器的小数坐标差。
    private static byte[] Scaled(byte[] source,double delta)
    {
        var output=new byte[Size*Size*4];
        for(int y=0;y<Size;y++)
        for(int x=0;x<Size;x++)
        {
            double xx=x*.8+delta, yy=y*.8+delta*.4;
            int tx=(int)xx,ty=(int)yy;
            double u=xx-tx,v=yy-ty;
            for(int c=0;c<3;c++)
            {
                int k=4*(ty*Size+tx)+c,j=k+4*Size;
                output[4*(y*Size+x)+c]=(byte)Math.Round(
                    (1-v)*((1-u)*source[k]+u*source[k+4])+v*((1-u)*source[j]+u*source[j+4]));
            }
        }
        return output;
    }

    private static void Edges()
    {
        var targets=Targets(1);
        byte[] icon=targets[0].Pixels,blank=Empty(),right=Empty();
        Draw(right,Image(28),330,0,true,-3);
        Check(Matcher.AvatarRows(blank,blank,Width,Height,targets[0]).Count==0,"empty rows");
        for(int dx=-4;dx<=4;dx++)
        foreach(int visible in new[]{8,13,20,30,60})
        {
            byte[] strip=Empty();
            Draw(strip,icon,visible-Size,0,false,dx);
            Draw(strip,icon,Height-visible,0,false,dx);
            var rows=Matcher.AvatarRows(strip,right,Width,Height,targets[0]);
            Check(rows.Count==3 && rows[0]==0 && rows[1]==330 && rows[2]==Height-visible,"avatar rows");
            var match=Matcher.Find(strip,right,Width,Height,targets,false);
            Check(match.Count==2 && match[0].Start==0 && match[0].End<=330 && match[0].End>300 &&
                match[1].Start<=Height-visible && match[1].End==Height,"partial avatar "+dx+" "+visible);
            Draw(strip,Image(43),visible-Size,0,false,dx);
            Draw(strip,Image(45),Height-visible,0,false,dx);
            Check(Matcher.Find(strip,right,Width,Height,targets,true).Count==0,"other partial avatars");
        }
        byte[] shifted=Empty();
        Draw(shifted,Scaled(icon,.16),168,0,false,4);
        targets[0].Pixels=Scaled(icon,0);
        var result=Matcher.Find(shifted,right,Width,Height,targets,false);
        Check(result.Count==1 && result[0].Start>=145 && result[0].Start<168,"DPI interpolation");
        // 只露出一块相同的纯色底边时，不能确定头像身份。
        byte[] border=Empty();
        for(int i=4*Size*(Size-10);i<icon.Length;i++)icon[i]=71;
        Draw(border,icon,10-Size);
        targets[0].Pixels=icon;
        Check(Matcher.Find(border,blank,Width,Height,targets,true).Count==0,"indistinct border");
        Console.WriteLine("PASS 45 edge/offset pairs, other members, shared rows, DPI sampling, featureless border");
    }

    public static void Benchmark()
    {
        byte[] left=Empty(),right=Empty();
        for(int i=0;i<9;i++)
        {
            int y=15+i*104;
            if(i%3==2)Draw(right,Image(70),y,0,true);
            else Draw(left,Image(i%3==0?0:i+1),y);
        }
        foreach(int count in new[]{1,2,12})
        {
            var targets=Targets(count);
            if(count==12)foreach(var avatar in targets)avatar.Imported=true;
            int total=0;
            for(int i=0;i<10;i++)Matcher.Find(left,right,Width,Height,targets,false);
            const int rounds=120;
            var sw=Stopwatch.StartNew();
            for(int i=0;i<rounds;i++)total+=Matcher.Find(left,right,Width,Height,targets,false).Count;
            sw.Stop();
            Check(total>0,"benchmark empty");
            Console.WriteLine("Matcher 99x960 x2, {0} target(s), {1} frames: {2:F3} ms/frame",count,rounds,sw.Elapsed.TotalMilliseconds/rounds);
        }
    }

    public static void Run()
    {
        byte[] blank=Empty(),left=Empty(),right=Empty();
        var targets=Targets(12);
        byte[] icon=targets[11].Pixels;
        Check(Matcher.Find(blank,blank,Width,Height,targets,true).Count==0,"blank with guard");
        Draw(left,Image(17),9);
        Check(Matcher.Find(left,right,Width,Height,targets,true).Count==0,"other member with guard");
        Draw(right,Image(30),400,0,true);
        foreach(int shift in new[]{0,-20,20})
        {
            Draw(left,icon,240,shift);
            var bands=Matcher.Find(left,right,Width,Height,targets,true);
            Check(bands.Count==1 && bands[0].Start>190 && bands[0].Start<=240 &&
                bands[0].End>=390 && bands[0].End<400,"brightness or row split");
            Check(Matcher.Find(blank,blank,Width,Height,targets,true).Count==0,"immediate release");
        }
        byte[] near=(byte[])icon.Clone();
        for(int y=20;y<34;y++)
        for(int x=28;x<42;x++)
        for(int c=0;c<3;c++)
        {
            int i=4*(y*Size+x)+c;
            near[i]=(byte)(near[i]<128?near[i]+60:near[i]-60);
        }
        Draw(left,near,240);
        Check(Matcher.Find(left,right,Width,Height,targets,false).Count==0,"local change in similar avatar");
        var imported=new List<Avatar>{new Avatar{X=X,W=Size,H=Size,Imported=true,Pixels=icon}};
        Check(Matcher.Find(left,right,Width,Height,imported,false).Count==0,"local change in imported avatar");
        // 每次跃迁直接匹配新位置，不留前一帧遮罩。
        for(int frame=0;frame<120;frame++)
        {
            Buffer.BlockCopy(blank,0,left,0,blank.Length);
            int y=40+(frame*29)%810;
            Draw(left,icon,y);
            var bands=Matcher.Find(left,blank,Width,Height,targets,false);
            Check(bands.Count==1 && bands[0].Start==y-(int)Math.Ceiling(Size*.29),"scroll position");
        }
        targets[11].Pixels=Image(88);
        Check(Matcher.Find(left,blank,Width,Height,targets,false).Count==0,"stale sample data");
        Console.WriteLine("PASS no top mask, instant release, brightness, similar avatar, 120 moving frames, template change");
        Edges();
        Benchmark();
    }
}
