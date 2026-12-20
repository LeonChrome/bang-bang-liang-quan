using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// 文件、剪贴板和区域截图走同一条路径。未绑定的名单不包含窗口坐标。
internal static class AvatarLibrary
{
    internal static string Add(Room room,Bitmap crop,string note)
    {
        if(room.Members.Count>=12)return "这份名单已有 12 个头像，请先移除一个。";
        if(crop==null || crop.Width!=crop.Height || crop.Width<10 || crop.Width>1024)
            return "请紧贴一个完整头像框选。";
        Rectangle target=room.Marker;
        if(target.IsEmpty)
        {
            int n=Math.Min(crop.Width,256);
            target=new Rectangle(0,0,n,n);
        }
        var item=Render(crop,target,note);
        if(!AddUnique(room,item))return "这张头像已在该名单中，请选择其他头像。";
        return null;
    }
    internal static bool AddUnique(Room room,Avatar item)
    {
        foreach(var old in room.Members)
        {
            if(item==old)return false;
            if(!Similar(old,item,true))continue;
            if(old.Pixels!=item.Pixels)Array.Clear(item.Pixels,0,item.Pixels.Length);
            return false;
        }
        room.Members.Add(item);
        return true;
    }
    internal static bool Similar(Avatar sample,Avatar other,bool strict)
    {
        var image=other;
        if(other.W!=sample.W || other.H!=sample.H)
            image=Fit(other,new Rectangle(0,0,sample.W,sample.H));
        try
        {
            if(!strict)return Matcher.AlsoMatches(sample,image);
            // 拒绝相同图像的微小压缩或亮度噪声。局部明显不同仍允许用户独立登记。
            long error=0,limit=(long)sample.W*sample.H*3*16;
            for(int i=0;i<sample.Pixels.Length;i+=4)
            for(int c=0;c<3;c++)
            {
                int d=sample.Pixels[i+c]-image.Pixels[i+c];
                if(Math.Abs(d)>24 || (error+=d*d)>limit)return false;
            }
            return true;
        }
        finally{if(image!=other)Array.Clear(image.Pixels,0,image.Pixels.Length);}
    }
    private static Avatar Render(Bitmap source,Rectangle target,string note)
    {
        int w=target.Width,h=target.Height;
        var result=new Avatar{X=target.X,Y=target.Y,W=w,H=h,Note=note,Imported=true,Pixels=new byte[checked(w*h*4)]};
        var box=new Rectangle(0,0,w,h);
        if(source.Size==box.Size) Strip.Read(source,box,result.Pixels);
        else
        {
            using(var scaled=new Bitmap(w,h,PixelFormat.Format32bppRgb))
            using(var attr=new ImageAttributes())
            {
                attr.SetWrapMode(WrapMode.TileFlipXY);
                using(var g=Graphics.FromImage(scaled))
                {
                    g.Clear(Color.White);
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode=PixelOffsetMode.Half;
                    g.DrawImage(source,box,0,0,source.Width,source.Height,GraphicsUnit.Pixel,attr);
                }
                Strip.Read(scaled,box,result.Pixels);
            }
        }
        for(int i=3;i<result.Pixels.Length;i+=4)result.Pixels[i]=255;
        return result;
    }
    internal static Avatar Fit(Avatar icon,Rectangle target)
    {
        if(icon.W==target.Width && icon.H==target.Height)
            return new Avatar{X=target.X,Y=target.Y,W=icon.W,H=icon.H,Note=icon.Note,Imported=icon.Imported,
                Pixels=(byte[])icon.Pixels.Clone()};
        var pin=GCHandle.Alloc(icon.Pixels,GCHandleType.Pinned);
        try
        {
            using(var bmp=new Bitmap(icon.W,icon.H,icon.W*4,PixelFormat.Format32bppRgb,pin.AddrOfPinnedObject()))
                return Render(bmp,target,icon.Note);
        }
        finally{pin.Free();}
    }
    internal static void BindMembers(Room source,Room destination,Rectangle marker)
    {
        destination.Marker=marker;
        destination.Label=source.Label;destination.PassUntil=source.PassUntil;
        foreach(var icon in source.Members)
        {
            var copy=Fit(icon,marker);
            copy.Celebrated=icon.Celebrated;copy.PassUntil=icon.PassUntil;
            destination.Members.Add(copy);
        }
    }
}
