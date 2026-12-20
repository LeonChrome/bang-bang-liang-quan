using System;

// 固定点阵模拟字形。仅构造内存数组，不接触窗口、文件或屏幕。
internal static class TitleTests
{
    private static readonly int[][] Shapes={
        new[]{31,17,17,31,17,17,31}, // 8
        new[]{31,17,17,31, 1, 1,31}, // 9
        new[]{31,17,17,17,17,17,31}, // 0
        new[]{31, 4, 4,31, 4, 4,31},
        new[]{31, 4, 4,31, 4, 6,31}
    };
    private static byte[] Paint(string ids,int w,int h,int dx=0,int dy=0,bool dark=false,int scale=2,bool noise=false)
    {
        var buf=new byte[4*w*h];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int xx=x-5-dx, yy=y-5-dy;
            int index=xx/(6*scale);
            bool on=xx>=0 && yy>=0 && index<ids.Length && yy<7*scale && (xx/scale)%6<5 &&
                (Shapes[ids[index]-'0'][yy/scale] & (16>>((xx/scale)%6)))!=0;
            int v=dark ? (on?219:29) : (on?38:247);
            int k=4*(y*w+x);
            for(int c=0;c<3;c++) buf[k+c]=(byte)(v+(noise?(k+c*3)%13-6:0));
            buf[k+3]=(byte)(dark?255:0);
        }
        return buf;
    }
    private static void Check(bool ok,string label)
    {
        if(!ok) throw new InvalidOperationException("Title test failed: "+label);
    }
    public static void Run()
    {
        const string name="3030303030303030303030303030";
        const int w=6*2*28+10, h=24;
        byte[] p=Paint(name,w,h);
        var key=TitleKey.Make(p,w,h);
        Check(key!=null && key.Matches(p,w,h),"same");
        Check(key.Matches(Paint(name,w,h,2,-2,true,2,true),w,h),"inverted, noise, offset");
        Check(key.Matches(Paint(name,w,h,-2,1,false,2,true),w,h),"noise");
        Check(!key.Matches(Paint(name,w,h,3),w,h),"excess offset");
        Check(!key.Matches(Paint(name.Remove(14,1).Insert(14,"4"),w,h),w,h),"one extra stroke");
        Check(!key.Matches(Paint(name.Substring(0,27)+"1",w,h),w,h),"8 vs 9");
        Check(!key.Matches(Paint(name.Substring(0,27)+"2",w,h),w,h),"8 vs 0");
        Check(!key.Matches(Paint(name.Substring(0,27),w,h),w,h),"shorter");
        Check(!key.Matches(Paint(name+"0",w,h),w,h),"longer enters right margin");
        Check(!key.Matches(Paint("",w,h),w,h),"blank");
        Check(!key.Matches(p,w-1,h) && !key.Matches(new byte[4],w,h),"invalid size");
        Check(TitleKey.Make(Paint("",w,h,0,0,false,2,true),w,h)==null,"blank noise");
        Check(TitleKey.Make(null,w,h)==null && TitleKey.Make(p,0,h)==null,"invalid input");
        key.Clear();
        Check(!key.Matches(p,w,h),"cleared");
        var tiny=TitleKey.Make(Paint("3",15,17,0,0,false,1),15,17);
        Check(tiny!=null && !tiny.Matches(Paint("4",15,17,0,0,false,1),15,17),"one pixel");
        tiny.Clear();
    }
}
