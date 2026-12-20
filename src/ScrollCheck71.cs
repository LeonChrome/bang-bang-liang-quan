using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
public static class ScrollCheck71
{
    private static int checkedFrames,issues;
    private static int Solid(byte[] src,int y,int x)
    {
        int i=4*((64+y)*640+x);
        return unchecked((int)0xff000000)|src[i]|(src[i+1]<<8)|(src[i+2]<<16);
    }
    internal static void Verify(int n,int shift,Mood mode,List<Band> bands,byte[] frame,int[] pixels,int background)
    {
        checkedFrames++;
        foreach(int top in new[]{127-shift,527-shift}){
            int begin=Math.Max(0,top+36),end=Math.Min(326,top+53);
            for(int y=begin;y<end;y++) {
                 if(!bands.Exists(b=>b.Start<=y && b.End>y)){Console.WriteLine("Unmasked "+mode+" frame "+n+" shift "+shift+" target "+top+" at y="+y);issues++;break;}
                 for(int x=90;x<490;x++){
                     int target=mode==Mood.Dim?CowStage.Shade(Solid(frame,y,x),background):CowStage.Ground(background,mode);
                     if(pixels[640*y+x]!=target){Console.WriteLine("Unfiltered pixel in frame "+n+" at "+x+","+y);issues++;break;}
                 }
            }
        }
        foreach(int top in new[]{27-shift,227-shift,327-shift,427-shift,627-shift}){
            int begin=Math.Max(0,top+2),end=Math.Min(326,top+66);
            for(int y=begin;y<end;y++) {
                 if(bands.Exists(b=>b.Start<=y && b.End>y)){Console.WriteLine("Overshot "+mode+" frame "+n+" shift "+shift+" normal "+top+" at y="+y);issues++;break;}
                 for(int x=0;x<640;x++){
                     if(pixels[640*y+x]!=Solid(frame,y,x)){Console.WriteLine("Modified normal pixel in frame "+n+" at "+x+","+y);issues++;break;}
                 }
            }
        }
    }
    static int Main()
    {
        int total=0;
        foreach(Mood mode in new[]{Mood.Hide,Mood.Dim}){
            string path=mode==Mood.Hide?"testScroll71hide.gif":"testScroll71dim.gif";
            ScrollMovie71.Export(path,mode);
            using(var img=Image.FromFile(path)){
                int count=img.GetFrameCount(FrameDimension.Time);
                Console.WriteLine(path+" GIF frame count = "+count+", size = "+img.Width+"x"+img.Height);
                total+=count;
                img.SelectActiveFrame(FrameDimension.Time,0);
                using(var first=new Bitmap(img)){
                    img.SelectActiveFrame(FrameDimension.Time,count-1);
                    using(var last=new Bitmap(img)){
                        for(int y=0;y<390;y++)for(int x=0;x<640;x++)
                            if(first.GetPixel(x,y)!=last.GetPixel(x,y))throw new Exception("GIF loop seam");
                    }
                }
                using(var output=new Bitmap(1280,1170))
                using(var g=Graphics.FromImage(output)){
                    int j=0;
                    foreach(int i in new[]{0,40,82,110,128,160}){
                        img.SelectActiveFrame(FrameDimension.Time,i);
                        g.DrawImageUnscaled(img,640*(j%2),390*(j/2));j++;
                    }
                    output.Save("testScroll71"+mode+".png",ImageFormat.Png);
                }
            }
        }
        Console.WriteLine("Verified frames = "+checkedFrames+", issues = "+issues);
        return (checkedFrames==total && issues==0)?0:1;
    }
}
