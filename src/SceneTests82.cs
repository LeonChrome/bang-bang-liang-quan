using System;
using System.Drawing;

internal static class SceneTests82
{
    private static void Check(bool ok,string message)
    {
        if(!ok)throw new Exception("Scenes82: "+message);
    }
    private static readonly int[][] Starts={new[]{11,67,123,236,292,348},new[]{11,301},new[]{11,151,334},new[]{11,165,293}};
    private static readonly int[] StampY={418,274,250,267};
    private static readonly Rectangle[][] Others={
        new[]{new Rectangle(582,96,11,112)},
        new[]{new Rectangle(1,129,590,56),new Rectangle(1,205,590,36)},
        new[]{new Rectangle(1,278,590,36),new Rectangle(1,390,590,36)},
        new[]{new Rectangle(1,109,358,36),new Rectangle(1,370,358,36)}
    };
    private static void Same(Bitmap a,Bitmap b,Rectangle r,string name)
    {
        for(int y=r.Top;y<r.Bottom;y++)
        for(int x=r.Left;x<r.Right;x++)
            if(a.GetPixel(x,y).ToArgb()!=b.GetPixel(x,y).ToArgb())
                throw new Exception(name+" at "+x+","+y);
    }
    private static void Layout(int kind,Mood mode)
    {
        var s=new SceneDemo82(kind);
        using(var raw=Scenes82.Create(kind))
        using(var after=s.Render(10550,mode,0))
        {
            int count=Starts[kind].Length;
            Check(s.Stage.Hits.Count==count,"count in "+kind);
            for(int j=0;j<count;j++)
            {
                var hit=s.Stage.Hits[j];var r=s.Canvas.Layout.Get(j);
                Check(r.Y==Starts[kind][j],"anchor in "+kind);
                Check(r.Bottom>=36 && r.Right<=raw.Width-13,"content extent in "+kind);
                Check(j==0 || r.Start>=s.Canvas.Layout.Get(j-1).End,"overlap in "+kind);
                if(kind==0)Check(r.Lead==0 && r.Tail==5 && r.Right<=372 && r.Bottom<97,"thread or bound in six posts");
                if(kind==1 || kind==3)Check(r.Lead==j && r.Tail==j,"crossed speaker or separator");
                if(mode==Mood.Hide)
                    for(int y=hit.Y;y<Math.Min(hit.Y+r.Bottom,hit.End);y+=2)
                    for(int x=56;x<raw.Width-17;x+=3)
                        Check(s.Canvas.Pixels[y*raw.Width+x]==s.Stage.Tone,"visible hide pixel in "+kind);
            }
            if(mode==Mood.Dim)Same(raw,after,new Rectangle(raw.Width/2-48,StampY[kind]-10,96,20),"timestamp "+kind);
            foreach(var box in Others[kind])if(mode==Mood.Dim || kind!=0)Same(raw,after,box,"neighbour "+kind);
            if(kind==0)
            {
                Check(s.Filter.Rows.Count==6,"scrollbar became avatar");
                if(mode==Mood.Dim)
                {
                    int bg=raw.GetPixel(0,0).ToArgb();
                    for(int y=0;y<439;y++)
                    for(int x=385;x<570;x+=4)Check(after.GetPixel(x,y).ToArgb()==bg,"stacked wash at "+x+","+y);
                    for(int j=1;j<6;j++)
                        Check(after.GetPixel(14,Starts[0][j]+15).ToArgb()==bg,"repeat tomb");
                }
            }
        }
    }
    private static int Ink(Bitmap b,Rectangle area)
    {
        int bg=b.GetPixel(b.Width-1,0).ToArgb(),sum=0;
        for(int y=area.Y;y<area.Bottom;y++)
        for(int x=area.X;x<area.Right;x++)if(b.GetPixel(x,y).ToArgb()!=bg)sum++;
        return sum;
    }
    // Replay on the photo, followed by a file by the same member.
    // Both actions have to spare the file, image, time label and surrounding replies.
    private static void CheckLanding()
    {
        var scene=new SceneDemo82(2);
        using(var settled=scene.Render(10510,Mood.Dim,0))
        {
            scene.Reset();
            int previous=-1;
            foreach(int ms in new[]{0,750,1210,2150,2270,2760,4510,7320,8100,8890,9400,9610,9790,9900,10000})
            using(var img=scene.Render(PressDemo.Lead+ms,Mood.Dim,0))
            {
                Same(settled,img,new Rectangle(60,15,215,110),"photo under action "+ms);
                Same(settled,img,new Rectangle(60,153,235,64),"file under action "+ms);
                Same(settled,img,new Rectangle(0,230,594,90),"time & neighbour during action "+ms);
                if(ms<9400)continue;
                int top=Ink(img,new Rectangle(290,7,290,128));
                int tail=Ink(img,new Rectangle(307,150,180,76));
                Check(top==0 || tail==0,"two landing characters at "+ms);
                if(ms==9400)Check(top>20,"missing early landing");
                if(ms==9610)Check(top>0 && top<previous,"early landing failed to shrink");
                if(ms==9900)Check(tail>0,"end marker failed to appear");
                if(ms==10000)Check(tail>previous,"end marker failed to grow");
                previous=ms<9780?top:tail;
            }
        }
    }
    internal static void Run()
    {
        CheckLanding();
        int n=0;
        foreach(var mode in new[]{Mood.Dim,Mood.Hide})
        {
            for(int kind=0;kind<4;kind++)Layout(kind,mode);
            var run=new SceneDemo82(0);
            using(var reference=run.Render(4700,mode,0))
            foreach(int shift in new[]{1,9,55,56,65,112,180,234,270,290,295,349,364,388,399,279,230,177,65,23,0,-23,-46,-52,-78,-113,-51,-12,0})
            using(var view=run.Render(4700,mode,shift))
            {
                n++;
                var stage=run.Stage;
                int y=348-shift;
                Check(stage.Serial==1,"restarted after scroll");
                if(y>=440 || y< -60){Check(!stage.Playing,"detached sprite at "+shift);continue;}
                Check(stage.Playing && stage.Star.Y==y,"wrong repeated message at "+shift);
                int diff=0,total=0;
                for(int j=0;j<36;j+=2)if(y+j>=1 && y+j<439)
                for(int x=60;x<380;x+=2)
                {
                    Color a=reference.GetPixel(x,348+j),b=view.GetPixel(x,y+j);
                    total++;
                    if(Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B)>35)diff++;
                }
                Check(diff<=Math.Max(4,total/90),"jitter on return at "+shift+" "+diff+"/"+total);
            }
        }
        Console.WriteLine("PASS 4 chat layouts, both modes, original timestamp & rail in dim, intact replies, one continuous thread, "+n+" scrolling/reversal frames");
    }
}
