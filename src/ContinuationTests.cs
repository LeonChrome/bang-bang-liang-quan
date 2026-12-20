using System;
using System.Collections.Generic;
using System.Drawing;

internal static class ContinuationTests
{
    private static readonly Rectangle Area=new Rectangle(17,12,176,188);
    private const int Stride=212, Side=28;
    private static byte[] Frame(int shift,int salt=0,int rows=999)
    {
        var data=new byte[Stride*213*4];
        for(int y=0;y<Area.Height;y++)
        for(int x=0;x<Area.Width;x++)
        {
            int k=4*((y+Area.Y)*Stride+x+Area.X);
            int line=y+shift;
            int value=244;
            if(y<rows && x>Side+3 && x<Area.Width-Side-6 && (line%18)<12)
                value=(x%6<3?30:166)+(line*13+x*line+salt)%65;
            data[k]=data[k+1]=data[k+2]=(byte)value;
            data[k+3]=255;
        }
        return data;
    }
    private static List<Band> Call(Continuation c,byte[] frame,List<Band> direct,params int[] starts)
    {
        return c.Protect(frame,Stride,Area,Side,direct,new List<int>(starts));
    }
    private static void Check(bool ok,string label)
    {
        if(!ok) throw new InvalidOperationException("Continuation failed: "+label);
    }
    public static void Run()
    {
        var c=new Continuation();
        var source=new List<Band>{new Band{Start=20,End=175}};
        var next=new List<Band>{new Band{Start=151,End=183}};
        Check(Call(c,Frame(0),null,37).Count==0,"no source");
        Call(c,Frame(0),source,32,182);
        var b=Call(c,Frame(76),next,106,160);
        Check(b.Count==2 && b[0].Start==0 && b[0].End==99 && b[1].Start==151,"shift and direct");
        Check(b[1]!=next[0] && source[0].Start==20 && next[0].End==183,"no input mutation");
        for(int n=0;n<25;n++)
        {
            b=Call(c,Frame(76),null,106);
            Check(b.Count==1 && b[0].End==99,"stationary");
        }
        b=Call(c,Frame(104),null,65);
        Check(b.Count==1 && b[0].End==65,"first avatar cap");
        Check(Call(c,Frame(104,9),null,65).Count==0,"different content");
        Check(Call(c,Frame(104),null,65).Count==0,"no delayed reappearance");
        Call(c,Frame(0),source,32,182);
        Check(Call(c,Frame(76,0,2),null,106).Count==0,"two rows only");
        Call(c,Frame(0),source,32,182);
        Check(Call(c,Frame(76),null,0,106).Count==0,"clipped avatar");
        Call(c,Frame(0),source,32,182);
        c.Clear();
        Check(Call(c,Frame(76),null,106).Count==0,"reset");
        Call(c,Frame(0),new List<Band>{new Band{Start=10,End=Area.Height}},20);
        b=Call(c,Frame(96),null);
        Check(b.Count==1 && b[0].End==Area.Height,"message taller than viewport");
        b=Call(c,Frame(126),null,160);
        Check(b.Count==1 && b[0].End==160,"next avatar enters");
        Check(Call(c,Frame(366,0,0),null).Count==0,"uniform background");
        Call(c,Frame(0),source,32,182);
        var scrambled=Frame(76);
        var shifted=Frame(103);
        for(int y=1;y<106;y+=2)
            Buffer.BlockCopy(shifted,(Area.Y+y)*Stride*4,scrambled,(Area.Y+y)*Stride*4,Stride*4);
        Check(Call(c,scrambled,null,106).Count==0,"conflicting translations");
        c.Clear();
    }
}
