using System;
using System.Drawing;
using System.Collections.Generic;
using System.Runtime.InteropServices;

internal sealed partial class Room : IDisposable
{
    public int Number;
    public string Label;
    public string Caption {get{return String.IsNullOrWhiteSpace(Label)?"群聊 "+Number:Label;}}
    // 列位置单独保存，删除最后一个成员后仍可从外部图片再次添加。
    public Rectangle Marker;
    public Room(int number,string label)
    {
        Number=number;Label=label;Dpi=96;
        TitlePixels=probe=new byte[0];
    }
    public IntPtr Owner;
    public ulong WindowId;
    public int Dpi;
    public Size Baseline;
    public Rectangle Header, Area;
    public byte[] TitlePixels;
    public readonly List<Avatar> Members=new List<Avatar>();
    private TitleKey key;
    private byte[] probe;
    public Room(int n,IntPtr handle,int dpi,Size baseline,Rectangle header,Rectangle area,byte[] title)
    {
        Number=n; Owner=handle; Dpi=dpi; Baseline=baseline; Header=header; Area=area;
        key=TitleKey.Make(title,header.Width,header.Height);
        if(key==null) throw new ArgumentException("未识别到完整群名。");
        TitlePixels=(byte[])title.Clone();
        probe=new byte[title.Length];
    }
    public int SideWidth
    {
        get { int w=0; foreach(var a in Members)w=Math.Max(w,a.X+a.W+Math.Max(1,a.W/18)); return w; }
    }
    public Rectangle Bounds(Size current)
    {
        int w=Area.Width+current.Width-Baseline.Width,h=Area.Height+current.Height-Baseline.Height;
        if(w<2*SideWidth+66 || h<65)return Rectangle.Empty;
        return new Rectangle(Area.X,Area.Y,w,h);
    }
    public bool SameTitle(byte[] test)
    {
        return key!=null && key.Matches(test,Header.Width,Header.Height);
    }
    // origin 是缓冲区左上角在原窗口客户区内的位置。
    public bool InFrame(byte[] frame,int stride,Point origin)
    {
        int x=Header.X-origin.X,y=Header.Y-origin.Y,w=Header.Width,h=Header.Height;
        if(x<0 || y<0 || x+w>stride || 4L*stride*(y+h)>frame.Length)return false;
        for(int i=0;i<h;i++)
            Buffer.BlockCopy(frame,4*((y+i)*stride+x),probe,4*i*w,4*w);
        return SameTitle(probe);
    }
    public void Dispose()
    {
        foreach(Avatar t in Members)Array.Clear(t.Pixels,0,t.Pixels.Length);
        Members.Clear();eligible=null;PassUntil=0;
        Array.Clear(TitlePixels,0,TitlePixels.Length);
        Array.Clear(probe,0,probe.Length);
        if(key!=null)key.Clear();
    }
}

// 对同一窗口的所有群名一次取样。标题未变化时直接复用上一个判定。
internal sealed class HeaderProbe : IDisposable
{
    private static readonly List<Room> none=new List<Room>();
    private List<Room> choices=none;
    private Rectangle rect;
    private Strip strip;
    private byte[] previous;
    private Room last;
    private bool initialized;
    public Rectangle Area {get{return rect;}}
    public bool HasChoices {get{return choices.Count!=0;}}
    public void Reset(List<Room> rooms,IntPtr owner,Size size,int dpi)
    {
        Dispose();
        choices=new List<Room>();
        foreach(Room r in rooms)
        {
            if(r.Owner!=owner || r.Dpi!=dpi || !new Rectangle(Point.Empty,size).Contains(r.Header))continue;
            rect=rect.IsEmpty?r.Header:Rectangle.Union(rect,r.Header);
            choices.Add(r);
        }
        if(rect.IsEmpty)return;
        strip=new Strip(rect.Width,rect.Height);
        previous=new byte[strip.Data.Length];
    }
    public Room Read(Point client)
    {
        if(strip==null)return null;
        strip.Update(rect.X+client.X,rect.Y+client.Y);
        return Resolve(strip.Data);
    }
    public Room Resolve(byte[] header)
    {
        if(previous==null || header==null || header.Length!=previous.Length)return null;
        if(initialized && PixelBytes.Equal(header,previous)) return last;
        Buffer.BlockCopy(header,0,previous,0,header.Length);
        initialized=true;last=null;
        foreach(var room in choices)
        {
            if(!room.InFrame(header,rect.Width,rect.Location))continue;
            // 同一组像素同时命中两个候选时，不猜测使用哪份名单。
            if(last!=null){last=null;return null;}
            last=room;
        }
        return last;
    }
    public void Dispose()
    {
        if(strip!=null){strip.Dispose();strip=null;}
        if(previous!=null){Array.Clear(previous,0,previous.Length);previous=null;}
        rect=Rectangle.Empty;initialized=false;last=null;choices=none;
    }
}

internal static class PixelBytes
{
    [DllImport("msvcrt.dll",CallingConvention=CallingConvention.Cdecl)]
    private static extern int memcmp([In] byte[] a,[In] byte[] b,UIntPtr size);
    internal static bool Equal(byte[] a,byte[] b)
    {
        return a.Length==b.Length && memcmp(a,b,(UIntPtr)a.Length)==0;
    }
}
