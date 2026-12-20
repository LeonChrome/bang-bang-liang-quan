using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;

internal static class CowTests
{
    private static void Check(bool ok,string text)
    {
        if(!ok)throw new InvalidOperationException("Cow: "+text);
    }
    internal static void Run()
    {
        // 由模拟聊天生成一份真实匹配器可用的头像样本。
        const int W=640,H=390,S=83;
        var area=new Size(W,H);
        var left=new byte[S*H*4];var right=new byte[S*H*4];var raw=new byte[W*H*4];
        var a=new Avatar{X=24,W=46,H=46,Pixels=new byte[46*46*4]};
        using(var b=DemoScene.Create())
        {
            Strip.Read(b,new Rectangle(0,0,S,H),left);
            Strip.Read(b,new Rectangle(W-S,0,S,H),right);
            Strip.Read(b,new Rectangle(24,191,46,46),a.Pixels);
            Strip.Read(b,new Rectangle(0,0,W,H),raw);
        }
        var samples=new List<Avatar>{a};var filter=new FrameFilter();
        var bands=filter.Filter(left,right,S,H,samples);
        Check(bands.Count==1 && filter.Hits.Count==1 && Math.Abs(filter.Hits[0].Y-191)<=1,"sample capture");
        var origin=new Avatar();var members=new List<Avatar>{origin};
        var stage=new CowStage();var bg=filter.Color;
        stage.Feed(0,Mood.Dim,area,bg,filter.Hits,samples,members,false);
        Check(stage.Star==null && !origin.Celebrated,"no unattended intro");
        Check(stage.Advance(125,true) && stage.Star!=null && stage.Time<0,"settle on focus");
        Check(stage.Advance(245,true) && stage.Time==0,"start");
        var moved=new List<AvatarHit>{new AvatarHit{X=24,Y=290,Target=a,Width=46,Height=46,End=370}};
        stage.Feed(420,Mood.Dim,area,bg,moved,samples,members,true);
        Check(stage.Star==null && !origin.Celebrated,"abort on movement before impact");
        stage.Feed(650,Mood.Dim,area,bg,filter.Hits,samples,members,true);
        stage.Advance(770+CowStage.Impact,true);
        Check(stage.Time==CowStage.Impact && origin.Celebrated && !a.Celebrated,"time and registration identity");
        stage.Advance(770+CowStage.Duration,true);
        for(int i=0;i<90;i++)Check(!stage.Advance(12000+16*i,true) && stage.Star==null,"idle must not loop");
        stage.Reset();
        stage.Feed(6000,Mood.Hide,area,bg,filter.Hits,samples,members,true);
        Check(stage.Star==null && stage.Replay(6100) && stage.Time==0,"replay only on request");
        var empty=new List<AvatarHit>();
        stage.Feed(6500,Mood.Dim,area,bg,empty,samples,members,true);
        Check(stage.Star==null && !stage.Replay(6600),"no stale target");
        var canvas=new CanvasPixels(W,H);
        canvas.Compose(raw,W,0,0,new List<Band>(),bg,stage);
        int[] original=(int[])canvas.Pixels.Clone();
        for(int i=0;i<original.Length;i++)Check(original[i]==(BitConverter.ToInt32(raw,4*i)|unchecked((int)0xff000000)),"untouched unfiltered pixels");
        stage.Feed(7000,Mood.Dim,area,bg,filter.Hits,samples,members,true);
        canvas.Compose(raw,W,0,0,bands,bg,stage);
        Check(canvas.Pixels[215*W+42]==bg,"old icon removed");
        Check(canvas.Pixels[225*W+210]==CowStage.Shade(original[225*W+210],bg),"dim text");
        stage.Feed(7300,Mood.Hide,area,bg,filter.Hits,samples,members,true);
        canvas.Compose(raw,W,0,0,bands,bg,stage);
        for(int i=0;i<original.Length;i++)
        {
            bool inside=i/W>=bands[0].Start && i/W<bands[0].End;
            Check(canvas.Pixels[i]==(inside?stage.Tone:original[i]),"opaque row or untouched neighbour");
        }
        var demo=new DemoShot();
        using(var result=demo.Render(CowStage.Duration+DemoShot.Lead+80,Mood.Hide))
        using(var gray=demo.Render(CowStage.Duration+DemoShot.Lead+80,Mood.Dim))
        {
            Check(result.GetPixel(44,200)==gray.GetPixel(44,200) && result.GetPixel(44,200)!=result.GetPixel(440,200),"resting badge");
            Check(result.GetPixel(222,238)!=gray.GetPixel(222,238),"mode difference");
            Check(result.GetPixel(225,128).ToArgb()==original[W*128+225],"neighbour after animation");
        }
        // 各个动作均经过同一个 32bpp 合成器，覆盖顶边、底边及透明通道。
        using(var image=new Bitmap(W,H,PixelFormat.Format32bppPArgb))
        using(var g=Graphics.FromImage(image))
        {
            foreach(int y in new[]{1,191,H-46})
            {
                moved[0].Y=y;
                stage.Feed(8000,Mood.Hide,area,bg,moved,samples,members,true);
                Check(stage.Replay(8000),"edge replay");
                for(int ms=0;ms<=CowStage.Duration;ms+=20)
                {
                    stage.Advance(8000+ms,true);g.Clear(Color.White);CowArt.Paint(g,stage);
                    Check(image.GetPixel(47,y+15).A==255,"opaque animation");
                }
            }
        }
        Console.WriteLine("PASS cow timing, original identity, replay, unverified jump cancellation, 249600 matched and untouched pixels, edge poses");
    }
}
