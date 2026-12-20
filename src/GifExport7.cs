using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

// Offline encoder only. One adaptive palette for the entire sequence prevents
// static UI colors from shifting. Index zero represents unchanged pixels.
internal static class GifExport7
{
    private const int Bins=1<<18;
    private static int Key(int pixel)
    {
        return ((pixel>>6)&0x3f000)|((pixel>>4)&0xfc0)|((pixel>>2)&63);
    }
    private struct Sample
    {
        internal int Count;
        internal long Red,Green,Blue;
    }
    private struct PointRgb
    {
        internal int R,G,B,Key;
        internal double Weight;
        internal int Get(int channel){return channel==0?R:channel==1?G:B;}
    }
    private struct Sum
    {
        internal double R,G,B,W;
        internal void Add(PointRgb p)
        {
            R+=p.R*p.Weight;G+=p.G*p.Weight;B+=p.B*p.Weight;W+=p.Weight;
        }
        internal void Merge(Sum a){R+=a.R;G+=a.G;B+=a.B;W+=a.W;}
    }
    private static double Metric(double r,double g,double b)
    {
        return 3*r*r+5*g*g+2*b*b;
    }
    // Pick the partition that gives the greatest reduction in weighted error.
    private sealed class Bucket
    {
        internal readonly List<PointRgb> Values;
        internal readonly int R,G,B;
        internal int Axis,Edge;
        internal double Benefit;
        internal Bucket(List<PointRgb> values)
        {
            Values=values;
            Sum total=new Sum();
            foreach(var p in values)total.Add(p);
            R=(int)(total.R/total.W+.5);
            G=(int)(total.G/total.W+.5);
            B=(int)(total.B/total.W+.5);
            if(values.Count<2)return;
            Sum[] bins=new Sum[256];
            for(int ch=0;ch<3;ch++)
            {
                Array.Clear(bins,0,256);
                foreach(var p in values)bins[p.Get(ch)].Add(p);
                Sum a=new Sum();
                for(int i=0;i<255;i++)
                {
                    if(bins[i].W==0)continue;
                    a.Merge(bins[i]);
                    double right=total.W-a.W;
                    if(right<.1)break;
                    double gain=a.W*right/total.W*Metric(
                        a.R/a.W-(total.R-a.R)/right,
                        a.G/a.W-(total.G-a.G)/right,
                        a.B/a.W-(total.B-a.B)/right);
                    if(gain>Benefit){Benefit=gain;Axis=ch;Edge=i;}
                }
            }
        }
    }
    private static List<Bucket> Quantize(Sample[] hist,byte[] lookup)
    {
        var occupied=new List<PointRgb>();
        for(int i=0;i<Bins;i++)
        {
            var h=hist[i];int n=h.Count;
            if(n==0)continue;
            occupied.Add(new PointRgb{R=(int)((h.Red+n/2)/n),G=(int)((h.Green+n/2)/n),
                B=(int)((h.Blue+n/2)/n),Weight=Math.Pow(n,.65),Key=i});
        }
        var palette=new List<Bucket>{new Bucket(occupied)};
        while(palette.Count<255)
        {
            int index=0;
            for(int i=1;i<palette.Count;i++)if(palette[i].Benefit>palette[index].Benefit)index=i;
            Bucket bucket=palette[index];if(bucket.Benefit<=0)break;
            var a=new List<PointRgb>();var b=new List<PointRgb>();
            foreach(var p in bucket.Values)(p.Get(bucket.Axis)<=bucket.Edge?a:b).Add(p);
            palette[index]=new Bucket(a);palette.Add(new Bucket(b));
        }
        foreach(var p in occupied)
        {
            double min=double.MaxValue;
            for(int i=0;i<palette.Count;i++)
            {
                var c=palette[i];
                double cost=Metric(c.R-p.R,c.G-p.G,c.B-p.B);
                if(cost<min){min=cost;lookup[p.Key]=(byte)(i+1);}
            }
        }
        return palette;
    }
    private static int[] Read(Bitmap image,int w,int h,Sample[] hist)
    {
        if(image==null||image.Width!=w||image.Height!=h)throw new ArgumentException("Unexpected preview frame size");
        var pixels=new int[checked(w*h)];
        BitmapData data=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try
        {
            if(data.Stride==w*4)Marshal.Copy(data.Scan0,pixels,0,pixels.Length);
            else for(int y=0;y<h;y++)Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),pixels,y*w,w);
        }
        finally{image.UnlockBits(data);}
        for(int i=0;i<pixels.Length;i++)
        {
            int c=pixels[i],k=Key(c);
            hist[k].Count++;
            hist[k].Red+=(c>>16)&255;hist[k].Green+=(c>>8)&255;hist[k].Blue+=c&255;
            pixels[i]=k;
        }
        return pixels;
    }
    private sealed class Codes
    {
        private readonly BinaryWriter file;
        private readonly byte[] block=new byte[255];
        private int bits,count,size;
        internal Codes(BinaryWriter output){file=output;}
        private void FlushBlock()
        {
            if(size==0)return;
            file.Write((byte)size);file.Write(block,0,size);size=0;
        }
        internal void Put(int code,int width)
        {
            bits|=code<<count;count+=width;
            while(count>=8)
            {
                block[size++]=(byte)bits;
                if(size==255)FlushBlock();
                bits>>=8;count-=8;
            }
        }
        internal void End()
        {
            if(count>0)block[size++]=(byte)bits;
            FlushBlock();file.Write((byte)0);
        }
    }
    private static void Lzw(BinaryWriter output,byte[] data,int width,int x0,int y0,int x1,int y1)
    {
        const int clear=256,stop=257;
        output.Write((byte)8);
        var codes=new Codes(output);var dict=new Dictionary<int,int>(4096);
        int prefix=-1,next=258,bits=9;
        codes.Put(clear,bits);
        for(int y=y0;y<=y1;y++)
        for(int i=y*width+x0,end=y*width+x1;i<=end;i++)
        {
            int c=data[i];
            if(prefix<0){prefix=c;continue;}
            int key=(prefix<<8)|c,found;
            if(dict.TryGetValue(key,out found)){prefix=found;continue;}
            codes.Put(prefix,bits);
            if(next==(1<<bits)&&bits<12)bits++;
            if(next<4096)dict.Add(key,next++);
            else{codes.Put(clear,12);dict.Clear();next=258;bits=9;}
            prefix=c;
        }
        codes.Put(prefix,bits);
        if(next==(1<<bits)&&bits<12)bits++;
        codes.Put(stop,bits);codes.End();
    }
    internal static void Write(string path,int width,int height,int frameCount,int delayCs,Func<int,Bitmap> render)
    {
        if(width<1||height<1||width>65535||height>65535||frameCount<1||delayCs<1||delayCs>65535)
            throw new ArgumentOutOfRangeException();
        var histogram=new Sample[Bins];
        var frames=new int[frameCount][];
        for(int i=0;i<frameCount;i++)
            using(var img=render(i))frames[i]=Read(img,width,height,histogram);
        var lookup=new byte[Bins];var palette=Quantize(histogram,lookup);
        byte[] canvas=new byte[width*height],delta=new byte[canvas.Length];
        using(var output=new BinaryWriter(File.Create(path)))
        {
            output.Write(Encoding.ASCII.GetBytes("GIF89a"));
            output.Write((ushort)width);output.Write((ushort)height);
            output.Write(new byte[]{0xf7,0,0});
            for(int i=0;i<256;i++)
            {
                var c=i>0&&i<=palette.Count?palette[i-1]:palette[0];
                output.Write((byte)c.R);output.Write((byte)c.G);output.Write((byte)c.B);
            }
            output.Write(new byte[]{0x21,0xff,11});
            output.Write(Encoding.ASCII.GetBytes("NETSCAPE2.0"));
            output.Write(new byte[]{3,1,0,0,0});
            for(int i=0;i<frameCount;i++)
            {
                int x0=width,y0=height,x1=-1,y1=-1;
                int[] frame=frames[i];frames[i]=null;
                for(int y=0,j=0;y<height;y++)
                for(int x=0;x<width;x++,j++)
                {
                    byte c=lookup[frame[j]];
                    if(c==canvas[j]){delta[j]=0;continue;}
                    delta[j]=canvas[j]=c;
                    if(x<x0)x0=x;if(y<y0)y0=y;if(x>x1)x1=x;if(y>y1)y1=y;
                }
                if(x1<0)x0=y0=x1=y1=0;
                output.Write(new byte[]{0x21,0xf9,4,5});output.Write((ushort)delayCs);
                output.Write(new byte[]{0,0,0x2c});
                output.Write((ushort)x0);output.Write((ushort)y0);
                output.Write((ushort)(x1-x0+1));output.Write((ushort)(y1-y0+1));output.Write((byte)0);
                Lzw(output,delta,width,x0,y0,x1,y1);
            }
            output.Write((byte)0x3b);
        }
    }
}
