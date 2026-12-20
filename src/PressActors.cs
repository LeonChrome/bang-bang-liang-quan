using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// Painter only. The caller supplies the clock, viewport clip and a transform placing
// (160,420) over the current avatar. Nothing retains screen coordinates between paints.
internal static partial class PressActors
{
    private static readonly Lazy<Bitmap> Atlas=new Lazy<Bitmap>(LoadAtlas);
    private static readonly Lazy<Bitmap> Stamp=new Lazy<Bitmap>(MakeStamp);
    private static readonly Lazy<Dictionary<string,GraphicsPath>> Letters=
        new Lazy<Dictionary<string,GraphicsPath>>(MakeLetters);
    private static Dictionary<string,GraphicsPath> MakeLetters()
    {
        var paths=new Dictionary<string,GraphicsPath>(StringComparer.Ordinal);
        using(var font=new Font("Microsoft YaHei UI",64,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var family=font.FontFamily)
        using(var fmt=StringFormat.GenericTypographic)
        foreach(string word in new[]{"唰！","砰！","啪！","咚！","嗖！","咚"})
        {
            var path=new GraphicsPath();
            path.AddString(word,family,(int)FontStyle.Bold,64,PointF.Empty,fmt);
            paths.Add(word,path);
        }
        return paths;
    }
    private static Bitmap LoadAtlas()
    {
        using(var stream=typeof(PressActors).Assembly.GetManifestResourceStream("Press.png"))
        using(var image=new Bitmap(stream))
        {
            var bitmap=new Bitmap(image.Width,image.Height,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(bitmap))
            {
                g.CompositingMode=CompositingMode.SourceCopy;
                g.DrawImageUnscaled(image,0,0);
            }
            return bitmap;
        }
    }
    // Optional preload for a background thread or before opening the preview.
    internal static void WarmUp()
    {
        GC.KeepAlive(Atlas.Value);
        GC.KeepAlive(Stamp.Value);
        GC.KeepAlive(Letters.Value);
    }

    // A wink and a wave from the bow sequence, sharing the in-app texture.
    internal static void Badge(Graphics graphics,Rectangle box)
    {
        if(box.Width<1 || box.Height<1)return;
        var image=Atlas.Value;
        var state=graphics.Save();
        try
        {
            using(var clip=new GraphicsPath())
            {
                clip.AddEllipse(box);
                graphics.SetClip(clip,CombineMode.Intersect);
            }
            graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode=PixelOffsetMode.Half;
            lock(image)graphics.DrawImage(image,box,1304,1327,120,120,GraphicsUnit.Pixel);
        }
        finally{graphics.Restore(state);}
    }

    internal static void Paint(Graphics graphics,int ms,float travel,float stageTop=0)
    {
        if(ms<720)return;
        if(ms>=10000){Rest(graphics,travel,490,1);return;}
        var state=graphics.Save();
        try
        {
            graphics.SmoothingMode=SmoothingMode.AntiAlias;
            graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode=PixelOffsetMode.Half;
            new Scene(graphics,ms,travel,stageTop).Draw();
        }
        finally{graphics.Restore(state);}
    }
    // Many visible resting characters share a single transparent, premultiplied stamp.
    private static Bitmap MakeStamp()
    {
        var b=new Bitmap(480,360,PixelFormat.Format32bppPArgb);
        using(var ctx=Graphics.FromImage(b))
        {
            ctx.SmoothingMode=SmoothingMode.AntiAlias;
            ctx.PixelOffsetMode=PixelOffsetMode.Half;
            ctx.ScaleTransform(2,2);
            ctx.TranslateTransform(120-1135,90-490);
            new Scene(ctx,10000,1135).Draw();
        }
        return b;
    }
    internal static void Rest(Graphics graphics,float x,float y,float scale)
    {
        if(scale<=0)return;
        var image=Stamp.Value;
        var dst=new RectangleF(x-120*scale,y-90*scale,240*scale,180*scale);
        lock(image)graphics.DrawImage(image,dst,new RectangleF(0,0,image.Width,image.Height),GraphicsUnit.Pixel);
    }

    sealed partial class Scene
    {
        readonly Graphics g;
        readonly float t,landing,shortRow,arcHeight;
        internal Scene(Graphics graphics,int ms,float travel,float stageTop=0)
        {
            g=graphics;t=ms*.001f;landing=travel;
            // Use the message's own top, never the viewport's clip. Preserve the
            // same path when the row scrolls across a window edge.
            shortRow=S((stageTop-16)/160);
            arcHeight=244-88*shortRow;
        }
        internal void Draw()
        {
            Prop();PropsInAir();Speaker();Bovine();FX();
        }
        void Cow(int frame,float x,float feet,float scale,float angle=0,bool flip=false)
        {
            var atlas=Atlas.Value;
            var state=At(x,feet-100*scale,angle,flip?-scale:scale,scale);
            lock(atlas)g.DrawImage(atlas,new Rectangle(-186,-154,320,288),
                (frame%9)*208+4,(frame/9)*188+4,200,180,GraphicsUnit.Pixel);
            Back(state);
        }
        void Prop(){
            if(t<3.53f || t>8.89f)return;
            float q=F(3.53f,3.91f),end=Q(8.49f,8.86f);
            float xx=263-215*q-85*end,yy=442-(303-176*shortRow)*Sin(q*Pi)+134*q+107*end;
            float angle=-72*(1-q)-7*q+5*Sin(83*(t-3.91f))*(1-Q(3.91f,4.37f))*q-43*end;
            if(q==1)Shadow(xx,575,45,1-end);
            var s=At(xx,yy,angle,1-.65f*end);
            B(0xe8f5fc,2.2f,0x3c535e,0,0,10,-15,15,-92,9,-150,6,-154,-1,-154,-5,-150,-1,-97,1,-49,0,0);
            B(0x8aa5ba,0,K,0,0,2,-38,0,-88,-4,-151,-2,-151,2,-149,3,-150,7,-94,7,-37,0,0);
            Box(0x234853,-5,-215,14,66,5,2);
            for(int i=0;i<5;i++)Poly(0x65b6be,0,K,1,-207+i*10,-3,-203+i*10,1,-198+i*10,6,-203+i*10);
            Box(Gold,-6,-217,15,7,3,1.4f);
            Oval(0xf6b441,2,-153,22,6,2);Line(Paper,2,-14,-154,7,-155);
            Back(s);
            if(q>=1)Puffs(47,571,3.9f,.34f,50,8);
        }
        void PropsInAir(){
            if(t>=3.22f && t<4.06f){
                float u=F(3.22f,4.06f),size=1.28f*(1-u*.39f);
                float x=151+740*u,y=312-370*Sin(Pi*u*.52f)-91*u;
                var s=At(x,y,-520*u,size);g.TranslateTransform(0,47);Wig();Back(s);
            }
            if(t>=4.505f && t<5.43f){
                float u=F(4.51f,5.43f),size=1.3f*(1-u*u*.94f);
                float x=164+277*u,y=369-270*Sin(Pi*u)+202*u;
                var s=At(x,y,690*u,size);Glass(-11,0,0);Back(s);
            }
        }
        void Bovine(){
            if(t<2.31f)return;
            if(t<3.55f){
                float r=F(2.31f,3.22f),step=F(2.31f,2.99f);
                float x=433+(landing+15)*(1-step)*(1-.58f*step);
                float entry=316+188*shortRow;
                float feet=L(entry,472,Q(2.91f,3.23f))+97*Q(3.22f,3.55f)
                    -(25-14*shortRow)*Sin(Pi*F(2.75f,3.21f));
                float size=1.06f+.37f*Q(2.46f,3.14f);
                int i=t<2.9f?(int)((t-2.31f)*31)%12:Math.Min(25,12+(int)((t-2.90f)*25+.03f));
                if(t>=3.193f && t<3.264f)i=20;
                if(t<=3.2f)for(int j=0;j<4;j++){
                    float px=x+size*(86+60*(.5f+.5f*Sin(t*45+j))),py=feet-70-j*27;
                    Line(j==3?Gold:0x546955,4,px,py,px+68+10*j,py,1-r);
                }
                Shadow(x,entry-12,121,1-Q(2.70f,2.96f));
                Shadow(x,571,116,Q(3.04f,3.52f));
                Cow(i,x,feet,size);
            }else if(t<4.05f){
                Shadow(433,571,113,1);
                if(t<3.85f)Cow(t<3.65f?27:26,433,569,1.42f);
                else Cow(28,433,569,1.42f);
                Puffs(371,453,3.79f,.32f,126);
            }else if(t<7.335f){
                int near=0;
                for(int j=1;j<Hits.Length;j++)if(Math.Abs(t-Hits[j])<Math.Abs(t-Hits[near]))near=j;
                float d=t-Hits[near],dt=Math.Abs(d);
                float early=near>0?Math.Min(.133f,(Hits[near]-Hits[near-1])*.5f):.135f;
                float late=near+1<Hits.Length?Math.Min(.114f,(Hits[near+1]-Hits[near])*.50f):.12f;
                int idx=d<0?(int)Math.Round(4*S(1+d/early)):4+(int)Math.Round(3*S(d/late));
                float reach=1-E(dt/(d<0?early:late));
                float x=455-reach*31-20*F(7.19f,7.335f);
                float baseLine=567+4*Cos(t*28);
                Shadow(x,571,119,1);
                Cow(28+Types[near]*8+idx,x,baseLine,1.41f);
            }else if(t<7.88f){
                float jump=F(7.335f,7.60f);
                float x=L(428,188,E(jump)),y=567-22*Sin(jump*Pi);
                int k=(int)Math.Round((t-7.61f)*25)+6;
                k=Math.Max(0,Math.Min(11,k));
                Shadow(x,571,114,1-.54f*Sin(Pi*jump));
                Cow(52+k,x,y,1.4f,-360*E(jump),true);
            }else if(t<9.78f){
                float end=F(9.18f,9.76f);
                float x=188+166*Q(7.88f,8.41f)+680*end*end;
                float y=568-49*Sin(Pi*F(7.88f,8.41f))-187*Sin(Pi*end);
                float size=(1.4f-.30f*Q(7.91f,8.43f))*(1-.997f*E(end));
                int i=Math.Min(7,(int)(F(8.18f,9.19f)*8));
                Shadow(x,571,109,1-end);
                Cow(64+i,x,y,size,-15*Sin(Pi*F(7.88f,8.41f))-18*end,true);
                if(t>=8.98f && t<9.48f)Star(x+95,y-137,17*Sin(Pi*F(8.98f,9.48f)),6,Gold,4,1.6f);
            }
        }
        void Burst(float x,float y,float when,float radius,int i){
            float v=F(when,when+.233f);
            if(t<when-.006f || v>=1)return;
            float q=Out(v),rad=radius*(1-v*v);
            if(v<.51f){
                var s=At(x,y,19*i);
                var pts=new float[40];
                for(int j=0;j<20;j++){
                    float l=rad*(j%2==0?1.12f+.33f*Sin(j*9+i):.46f)*(1-v);
                    pts[j*2]=Sin(j*Pi/10)*l;pts[j*2+1]=Cos(j*Pi/10)*l;
                }
                Poly(i%3==0?Gold:0xffdd70,2.3f,K,pts);
                Star(0,0,radius*(1-v)*.84f,18,White,7,0);
                Back(s);
            }
            for(int j=0;j<10;j++){
                float a=j*.6283f+i*1.444f,d=radius*(.65f+.92f*q+.2f*Sin(2*j+7*i));
                float px=x+Cos(a)*d,py=y+Sin(a)*d;
                if(j%3==0)Star(px,py,rad*.19f,300*v+j,i%2==0?Gold:0xf56b35,5,1.6f*(1-v));
                else Line(K,2.7f*(1-v),px,py,px+rad*.4f*Cos(a),py+rad*.4f*Sin(a),.87f);
            }
        }
        void Letter(string word,float x,float y,float size,float angle,float life){
            if(life<=0 || life>=1)return;
            float k=(.8f+.3f*Sin(6*life))*(1-E((life-.66f)/.34f));
            if(k<.015f)return;
            float ratio=64/size;
            var s=At(x,y-life*27,angle,k/ratio);
            var path=Letters.Value[word];
            lock(path){
                using(var pen=PenOf(Color.White,12*ratio))g.DrawPath(pen,path);
                Paint(path,Gold,4.5f*ratio,K);
                g.TranslateTransform(-2*ratio,-3*ratio);Paint(path,0xffce4d,2.1f*ratio,K);
            }
            Back(s);
        }
        void FX(){
            if(t<3.14f)return;
            if(t<=3.44f){
                float k=F(3.14f,3.43f);
                var s=At(167,315,-12);
                float l=Sin(k*Pi);
                if(l>.04f){
                    g.ScaleTransform(1,l);
                    B(0xffcb40,2,K,-145,13,-91,-15,76,-55,205,13,126,-16,9,-12,-145,13);
                    B(White,0,K,-139,12,21,-35,109,-28,203,12,108,-11,43,-19,-139,12);
                }
                Back(s);
            }
            if(t>=3.2f && t<=3.65f){
                for(int i=0;i<7;i++){
                    float u=F(3.22f,3.65f);
                    Star(106+24*i,317-(50+i*5)*Sin(u*Pi),10*(1-u),158*u+i*25,Gold,4,1);
                }
                Letter("唰！",654,175+30*shortRow,56,-11,F(3.19f,3.58f));
            }
            for(int i=0;i<Hits.Length;i++){
                Burst(210,400+11*Sin(4*i),Hits[i],Types[i]==2?56:46,i);
                if(i==0||i==3||i==5||i==7||i==9||i==11)Letter(i%3==0?"砰！":i%3==1?"啪！":"咚！",134+(i%3)*38,236,48+i,-19+i%3*5,F(Hits[i]-.014f,Hits[i]+.301f));
            }
            if(t>7.26f && t<7.55f)Puffs(230,426,7.265f,.29f,110);
            Burst(411,444,7.61f,106,10);
            Letter("嗖！",366,256,79,-17,F(7.606f,8.04f));
            if(t>=7.71f && t<8.36f){
                float u=F(7.61f,8.35f);
                for(int j=0;j<4;j++){
                    float m=u-.16f-j*.018f,n=u-.04f;
                    float ya=421+81*m-4*arcHeight*m*(1-m),yb=421+81*n-4*arcHeight*n*(1-n);
                    Line(0x2b3034,2.5f,436+(landing-455)*m,ya+19*j,436+(landing-455)*n,yb+19*j,.6f*Sin(Pi*u));
                }
            }
            Puffs(landing,556,8.33f,.37f,108);
            Letter("咚",landing+100,432,58,12,F(8.31f,8.69f));
        }
    }
}
