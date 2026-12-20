using System;
using System.Drawing;

// 人工生成的标题带，不访问任何窗口。
internal static class TrackingTests
{
    private static readonly Rectangle Box=new Rectangle(180,14,60,24);
    private static void Check(bool ok,string label)
    {
        if(!ok)throw new InvalidOperationException("Tracking test failed: "+label);
    }
    private static byte[] Canvas(int w,int h,bool dark=false)
    {
        var data=new byte[w*h*4];
        for(int i=0;i<data.Length;i++) data[i]=(byte)(dark?29:245);
        return data;
    }
    private static void Paint(byte[] data,int width,int left,int top,int variant=0,int dpi=96,bool dark=false)
    {
        int w=Box.Width*dpi/96,h=Box.Height*dpi/96;
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int col=x*Box.Width/w-5, row=y*Box.Height/h-5;
            if(col<0 || row<0 || row>=14) continue;
            int cell=col/13,u=col%13;
            if(variant==2 && col>=52 || (cell<4 && u<10 &&
                (u<2 || u>=8 || row<2 || row>=12 || (cell==1 && row==5) ||
                 (cell==3 && variant==1 && row==7))))
            {
                int i=4*((top+y)*width+left+x);
                data[i]=data[i+1]=data[i+2]=(byte)(dark?218:34);
            }
        }
    }
    public static void Run()
    {
        var title=Canvas(60,24);
        Paint(title,60,0,0);
        using(var room=new Room(1,new IntPtr(23),96,new Size(800,540),Box,new Rectangle(160,55,640,360),title))
        {
            using(var tracker=new TitleTracking(room,96))
            {
                const int w=970,h=44;
                Point origin=new Point(5,5);
                foreach(int x in new[]{180,396,732,186,75})
                {
                    byte[] data=Canvas(w,h);
                    Paint(data,w,x-origin.X,12);
                    var expected=new Rectangle(x,17,60,24);
                    Check(tracker.Find(data,w,h,origin)==expected,"horizontal move");
                    Check(tracker.Find(data,w,h,origin)==expected,"unchanged");
                }
                foreach(int variant in new[]{1,2})
                {
                    var data=Canvas(w,h);
                    Paint(data,w,91,10,variant);
                    Check(tracker.Find(data,w,h,origin).IsEmpty,"different title");
                }
                byte[] both=Canvas(w,h);
                Paint(both,w,133,9); Paint(both,w,513,9);
                Check(tracker.Find(both,w,h,origin).IsEmpty,"ambiguous");
                Check(tracker.Find(Canvas(w,h),w,h,origin).IsEmpty,"blank");
                Check(tracker.Find(title,w,h,origin).IsEmpty,"truncated frame");
                byte[] full=Canvas(w,400);
                Paint(full,w,240,110);
                Check(tracker.Find(full,w,400,Point.Empty).IsEmpty,"body ignored");
                Paint(full,w,330,14);
                Check(tracker.Find(full,w,400,Point.Empty)==new Rectangle(330,14,60,24),"full frame");
            }
            foreach(int dpi in new[]{120,144,192})
            using(var scaled=new TitleTracking(room,dpi))
            {
                byte[] data=Canvas(930,90,true);
                int top=14*dpi/96+2;
                Paint(data,930,418,top,0,dpi,true);
                Check(scaled.Find(data,930,90,Point.Empty)==new Rectangle(418,top,60*dpi/96,24*dpi/96),"DPI and theme");
            }
        }
    }
}
