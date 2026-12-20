using System;
using System.Drawing;
using System.Diagnostics;

internal static class PressTests
{
    private static void Check(bool ok,string name)
    {
        if(!ok)throw new Exception("Press: "+name);
    }
    private static void VerifyClipping(Mood mode)
    {
        var demo=new PressDemo();
        int ms=4550;
        // 冻结表演时钟，只移动输入画面。测试连击经过视口两端时的最终像素，
        // 包括仅剩正文、完整离屏、滚回和反向滚动。
        using(var still=demo.Render(ms,mode,0))
        foreach(int shift in new[]{7,55,104,116,129,147,152,165,180,198,216,254,275,228,193,155,129,90,0,-65,-142,-192,-220,-225,-245,-177,-112,-18,0})
        using(var scrolled=demo.Render(ms,mode,shift))
        {
            bool visible=shift<250 && shift> -226;
            var stage=demo.Stage;
            Check(stage.Serial==1 && stage.Playing==visible,"visibility "+shift+" in "+mode);
            if(!visible)continue;
            Check(stage.Star.Y==PressDemo.AvatarTop-shift,"exact anchor "+shift);
            int errors=0,count=0;
            for(int y=166;y<=287;y+=2)
            {
                if(y-shift<PressDemo.Header+1 || y-shift>=PressDemo.H-1)continue;
                for(int x=12;x<620;x+=3)
                {
                    var a=still.GetPixel(x,y);var b=scrolled.GetPixel(x,y-shift);
                    if(Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B)>27)errors++;
                    count++;
                }
            }
            // 视口边缘的路径抗锯齿允许微小舍入差异。
            Check(errors<=Math.Max(3,count/200),"art drift "+shift+" in "+mode+" end "+stage.Star.End+" expected "+(310-shift)+" errors "+errors+"/"+count);
        }
    }
    internal static void Run()
    {
        PressActors.WarmUp();
        byte[] pcm=PressSound.From(0),part=PressSound.From(6200);
        Check(BitConverter.ToInt32(part,40)==3800*192 && BitConverter.ToInt32(part,4)==3800*192+36,"sound duration");
        for(int i=0;i<3800*192;i+=89)Check(pcm[44+6200*192+i]==part[44+i],"sound resume");
        int n=0;
        var sw=Stopwatch.StartNew();
        foreach(var mode in new[]{Mood.Dim,Mood.Hide})
        {
            VerifyClipping(mode);
            var demo=new PressDemo();
            using(var reference=demo.Render(0,mode,0))
            for(int ms=0;ms<=10000;ms+=40)
            {
                int shift=PressDemo.Offset(ms);
                using(var result=demo.Render(PressDemo.Lead+ms,mode,shift))
                {
                    var stage=demo.Stage;
                    Check(stage.Serial==1,"serial at "+ms);
                    if(ms<CowStage.Duration)
                    {
                        Check(stage.Playing && stage.Star.Y==PressDemo.AvatarTop-shift && stage.Time==ms,"scroll time "+ms+" at "+shift);
                    }
                    else Check(stage.Star==null,"rest frame");
                    for(int x=12;x<640;x+=19)
                    {
                        Check(result.GetPixel(x,28)==reference.GetPixel(x,28),"header");
                        foreach(int y in new[]{117,351})
                            if(y-shift>=PressDemo.Header && y-shift<PressDemo.H)
                                Check(result.GetPixel(x,y-shift)==reference.GetPixel(x,y),"unrelated row at "+ms);
                    }
                    n++;
                }
            }
        }
        Console.WriteLine("PASS two 10s real renderer timelines, scroll lock, neighbour rows, sound resume: {0} frames {1}ms",n,sw.ElapsedMilliseconds);
    }
}
