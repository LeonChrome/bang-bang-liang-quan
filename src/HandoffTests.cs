using System;
using System.Drawing;
using System.Collections.Generic;

internal static class HandoffTests
{
    private static void Check(bool ok,string text)
    {
        if(!ok)throw new Exception("Scroll handoff: "+text);
    }
    private static void CheckMemory()
    {
        const int W=319,H=240;
        var area=new Rectangle(0,0,W,H);
        var tape=new byte[4*W*H*2];
        new Random(123456).NextBytes(tape);
        var history=new ScrollHistory();
        var frame=new byte[4*W*H];
        var avatar=new Avatar{W=36,H=36,X=14};
        var hits=new List<AvatarHit>();
        int n=0;
        foreach(int offset in new[]{0,42,84,126,168,210,175,150,142,129,120,96,66,45,27,0})
        {
            Buffer.BlockCopy(tape,4*offset*W,frame,0,frame.Length);
            var masks=new List<Band>();var rows=new List<int>();
            hits.Clear();
            if(offset<=95)
            {
                hits.Add(new AvatarHit{Target=avatar,X=14,Y=65-offset,Width=36,Height=36});
                masks.Add(new Band{Start=Math.Max(0,55-offset),End=142-offset});
            }
            if(offset<101)rows.Add(Math.Max(0,65-offset));
            if(offset<150)rows.Add(150-offset);
            history.Align(frame,W,area,55,masks,rows,hits);
            Check(offset>=142?masks.Count==0:masks.Count==1 && masks[0].End==142-offset,"reverse history at "+offset);
            if(offset==96)Check(history.Visible.Count==1 && history.Visible[0].Y==-31,"clipped badge recovered");
            n++;
        }
        var none=new List<Band>();hits.Clear();
        history.Clear();
        history.Align(frame,W,area,55,none,new List<int>(),hits);
        Check(none.Count==0 && history.Visible.Count==0 && n==16,"group change");
    }
    private static void CheckIdle()
    {
        var stage=new CowStage();
        var avatar=new Avatar{W=36,H=36,X=14};
        var signatures=new List<Avatar>{avatar};
        var size=new Size(600,400);
        for(int i=0;i<90;i++)
        {
            var list=new List<AvatarHit>{new AvatarHit{Target=avatar,X=14,Y=200-i,Width=36,Height=36}};
            stage.Feed(i*16,Mood.Dim,size,0,list,signatures,signatures,true);
            Check(stage.Time<0 && !avatar.Celebrated,"animation triggered while scrolling");
        }
        Check(stage.Advance(1600,true) && stage.Time>=0,"animation not resumed");
    }
    private static void CheckComposition()
    {
        var random=new Random(713);
        for(int i=0;i<120;i++)
        {
            int w=1+random.Next(361),h=5+random.Next(215),x=1+random.Next(18),y=random.Next(8),stride=x+w+random.Next(25);
            var canvas=new CanvasPixels(w,h);
            var bg=new byte[4*stride*(h+y)];random.NextBytes(bg);
            var marks=new List<Band>();
            var stage=new CowStage();
            var avatars=new List<Avatar>();
            foreach(var mode in new[]{Mood.Dim,Mood.Quiet,Mood.Hide})
            {
                int color=Color.Silver.ToArgb();
                stage.Feed(i,mode,new Size(w,h),color,new List<AvatarHit>(),avatars,avatars,false);
                marks.Clear();
                for(int j=0;j<h;j+=59)marks.Add(new Band{Start=j-4,End=j+22});
                canvas.Compose(bg,stride,x,y,marks,color,stage);
                for(int j=0;j<h;j++)
                {
                    bool hidden=marks.Exists(b=>b.Start<=j && j<b.End);
                    for(int k=0;k<w;k++)
                    {
                        int given=BitConverter.ToInt32(bg,4*((j+y)*stride+x+k))|unchecked((int)0xff000000);
                        int expect=!hidden?given:mode==Mood.Dim?CowStage.Shade(given,color):CowStage.Ground(color,mode);
                        Check(canvas.Pixels[j*w+k]==expect,"odd stride or changed row");
                    }
                }
                marks.Clear();
                canvas.Compose(bg,stride,x,y,marks,color,stage);
                for(int j=0;j<h;j++)
                    Check(canvas.Pixels[j*w+w-1]==(BitConverter.ToInt32(bg,4*((j+y)*stride+x+w-1))|unchecked((int)0xff000000)),"release");
            }
            bool thrown=false;
            try{canvas.Compose(bg,stride,x,y+1,marks,0);}catch(ArgumentException){thrown=true;}
            Check(thrown,"crop size");
        }
    }
    internal static void Run()
    {
        CheckMemory();CheckIdle();CheckComposition();
        Console.WriteLine("PASS forward and reverse history, partial tombstones, slow motion, 360 odd/even mixed compositions and release");
    }
}
