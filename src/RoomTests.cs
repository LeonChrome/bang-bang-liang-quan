using System;
using System.Collections.Generic;
using System.Drawing;

// 仅使用内存合成的像素，两个虚构句柄只用于比较数值。
internal static class RoomTests
{
    private static readonly Size Client = new Size(620,480);
    private static readonly Rectangle Chat = new Rectangle(12,54,594,346);
    private static void Check(bool result,string test)
    {
        if(!result) throw new InvalidOperationException("Room test failed: "+test);
    }

    // 按窗口内坐标画同一段字形，模拟不同尺寸和位置的群名选框。
    private static byte[] Title(Rectangle box,int id)
    {
        byte[] p=new byte[4*box.Width*box.Height];
        for(int y=0;y<box.Height;y++)
        for(int x=0;x<box.Width;x++)
        {
            int u=x+box.X-26,v=y+box.Y-15;
            bool ink=false;
            if(id!=0 && u>=0 && u<36 && v>=0 && v<14)
            {
                int col=u%13;
                ink=col<10 && (col<2 || col>7 || v<2 || v>11 ||
                    (u<26 && v==6) || (u>=26 && id==2 && v==6) ||
                    (u>=26 && id==3 && col==4));
            }
            int k=4*(y*box.Width+x);
            p[k]=p[k+1]=p[k+2]=(byte)(ink?30:243);
            p[k+3]=255;
        }
        return p;
    }
    private static Avatar Icon(bool blue)
    {
        var icon=new Avatar { X=12,Y=0,W=28,H=28,Pixels=new byte[28*28*4] };
        for(int i=0;i<28*28;i++)
        {
            int j=4*i;
            icon.Pixels[j]=(byte)(blue?207:50);
            icon.Pixels[j+1]=(byte)(70+i%83);
            icon.Pixels[j+2]=(byte)(blue?48:211);
            icon.Pixels[j+3]=255;
        }
        return icon;
    }
    private static bool Masked(List<Band> ranges,int y)
    {
        foreach(var r in ranges) if(y>=r.Start && y<r.End) return true;
        return false;
    }
    private static void CheckLists(HeaderProbe probe,Room a,Room b)
    {
        var first=Icon(true);
        var second=Icon(false);
        a.Members.Add(first);
        b.Members.Add(second);
        Check(a.Members.Count==1 && b.Members.Count==1 && a.Members[0]!=b.Members[0],"independent lists");
        int w=a.SideWidth,h=236;
        var left=new byte[4*w*h];
        var right=new byte[left.Length];
        for(int i=0;i<left.Length;i++) left[i]=right[i]=242;
        // 两个群都显示相同的三条消息，发言人依次是蓝、橙、蓝。
        for(int row=0;row<3;row++)
        {
            Avatar av=row==1?second:first;
            for(int y=0;y<av.H;y++)
                Buffer.BlockCopy(av.Pixels,4*y*av.W,left,4*((18+row*74+y)*w+av.X),4*av.W);
        }
        foreach(int id in new[]{1,2,1,2})
        {
            Room selected=probe.Resolve(Title(probe.Area,id));
            Check(selected==(id==1?a:b),"active list");
            var masks=Matcher.Find(left,right,w,h,selected.Members,false);
            Check(Masked(masks,42)==(id==1) && Masked(masks,116)==(id==2) &&
                  Masked(masks,190)==(id==1),"same avatars, different room rules");
        }
    }

    public static void Run()
    {
        var owner=new IntPtr(1001);
        var other=new IntPtr(1002);
        var small=new Rectangle(20,11,49,22);
        var wide=new Rectangle(18,8,55,28);
        using(var a=new Room(1,owner,96,Client,small,Chat,Title(small,1)))
        using(var b=new Room(2,owner,96,Client,wide,Chat,Title(wide,2)))
        using(var c=new Room(3,other,96,Client,wide,Chat,Title(wide,1)))
        using(var dup=new Room(4,owner,96,Client,wide,Chat,Title(wide,1)))
        using(var probe=new HeaderProbe())
        {
            var rooms=new List<Room>{a,b,c};
            probe.Reset(rooms,owner,Client,96);
            Check(probe.HasChoices && probe.Area==Rectangle.Union(small,wide),"union of header boxes");
            byte[] shared=Title(probe.Area,0);
            for(int round=0;round<8;round++)
            foreach(int id in new[]{1,2,3,1,0,2,1})
            {
                Room expected=id==1?a:id==2?b:null;
                Buffer.BlockCopy(Title(probe.Area,id),0,shared,0,shared.Length);
                Check(probe.Resolve(shared)==expected,"rapid switch");
                Check(probe.Resolve(shared)==expected && probe.Resolve((byte[])shared.Clone())==expected,"cached result");
            }
            Check(probe.Resolve(null)==null && probe.Resolve(new byte[shared.Length-4])==null,"incomplete pixels");
            CheckLists(probe,a,b);
            Check(probe.Resolve(shared)==a,"original owner");
            probe.Reset(rooms,other,Client,96);
            Check(probe.Resolve(shared)==c && probe.Resolve(Title(wide,2))==null,"owner and cache isolation");
            probe.Reset(rooms,owner,Client,144);
            Check(!probe.HasChoices && probe.Resolve(shared)==null,"DPI change");
            probe.Reset(rooms,owner,new Size(70,35),96);
            Check(probe.Area==small && probe.Resolve(Title(small,1))==a && probe.Resolve(shared)==null,"smaller visible box");
            probe.Reset(rooms,owner,Client,96);
            Check(probe.Resolve(shared)==a,"restored size");
            rooms.Add(dup);
            probe.Reset(rooms,owner,Client,96);
            Check(probe.Resolve(shared)==null && probe.Resolve(shared)==null,"ambiguous title");
            Check(probe.Resolve(Title(wide,2))==b,"unambiguous after duplicate");
            rooms.Remove(dup);
            probe.Reset(rooms,owner,Client,96);
            Check(probe.Resolve(shared)==a,"duplicate removed");
            probe.Reset(new List<Room>(),owner,Client,96);
            Check(!probe.HasChoices && probe.Area.IsEmpty && probe.Resolve(shared)==null,"empty configuration");
        }
    }
}
