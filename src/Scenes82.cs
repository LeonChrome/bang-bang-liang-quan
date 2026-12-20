using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

// 纯内存测试画面。第一个头像在 (7,11)，边长 36。没有标题栏，也没有预绘的遮罩。
internal static class Scenes82
{
    internal static Bitmap Create(int kind)
    {
        if(kind<0 || kind>3)throw new ArgumentOutOfRangeException("kind");
        var b=new Bitmap(kind==3?360:594,440,PixelFormat.Format32bppRgb);
        using(var g=Graphics.FromImage(b))
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            new Scene(g,b.Width,kind==2).Draw(kind);
        }
        return b;
    }

    private sealed class Scene
    {
        private readonly Graphics g;
        private readonly int width,ink,sub,bg,paper;
        private readonly bool dark;
        internal Scene(Graphics graphics,int w,bool night)
        {
            g=graphics;width=w;dark=night;
            bg=night?0x191919:0xf5f5f5;paper=night?0x303030:0xffffff;
            ink=night?0xe3e3e3:0x202020;sub=night?0x969696:0x919191;
        }
        private static Color C(int n){return Color.FromArgb(unchecked((int)0xff000000)|n);}
        private static GraphicsPath Box(float x,float y,float w,float h,float r)
        {
            var path=new GraphicsPath();float d=r*2;
            path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);
            path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);
            path.CloseFigure();return path;
        }
        private void Rect(int c,float x,float y,float w,float h,float r)
        {
            using(var p=Box(x,y,w,h,r))using(var b=new SolidBrush(C(c)))g.FillPath(b,p);
        }
        private void Disc(int c,float x,float y,float r)
        {
            using(var b=new SolidBrush(C(c)))g.FillEllipse(b,x-r,y-r,r+r,r+r);
        }
        private void Poly(int c,params float[] xy)
        {
            var pts=new PointF[xy.Length/2];
            for(int i=0;i<pts.Length;i++)pts[i]=new PointF(xy[i*2],xy[i*2+1]);
            using(var b=new SolidBrush(C(c)))g.FillPolygon(b,pts);
        }
        private void Line(int c,float weight,float x,float y,float u,float v)
        {
            using(var p=new Pen(C(c),weight))g.DrawLine(p,x,y,u,v);
        }
        private void Text(string s,int x,int y,int color,int px=14,bool bold=false,bool center=false)
        {
            using(var font=new Font("Microsoft YaHei UI",px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var brush=new SolidBrush(C(color)))
            using(var format=new StringFormat(StringFormat.GenericTypographic))
            {
                format.LineAlignment=StringAlignment.Center;
                format.Alignment=center?StringAlignment.Center:StringAlignment.Near;
                g.DrawString(s,font,brush,new PointF(x,y),format);
            }
        }
        private void Avatar(int y,int who)
        {
            var state=g.Save();
            g.TranslateTransform(who==2?width-43:7,y);
            using(var path=Box(0,0,36,36,5))g.SetClip(path,CombineMode.Intersect);
            if(who==0)
            {
                using(var b=new LinearGradientBrush(new Point(0,0),new Point(28,36),C(0xffda67),C(0xf4942b)))
                    g.FillRectangle(b,0,0,36,36);
                Disc(0xffef9c,28,7,4);
                Poly(0x222536,4,21,5,6,14,12,22,12,30,6,31,21);
                Disc(0x222536,18,24,14);
                Poly(0xa46c6b,7,14,7,10,10,13);
                Poly(0xa46c6b,25,13,28,10,28,14);
                for(int i=0;i<2;i++)
                {
                    int x=12+i*12;
                    Disc(0xffeca6,x,21,3.45f);Disc(0x192030,x+.6f,21,1.9f);
                    Disc(0xffffff,x+1.6f,20,.65f);
                }
                Poly(0xffaa8d,16,25,20,25,18,27);
                Line(0xfff3c0,.8f,8,24,2,23);Line(0xfff3c0,.8f,8,26,2,27);
                Line(0xfff3c0,.8f,28,24,34,23);Line(0xfff3c0,.8f,28,26,34,27);
                Rect(0xe35344,8,31,20,2.5f,1);
                Disc(0xffcf41,18,34,2.5f);
            }
            else if(who==1)
            {
                using(var b=new LinearGradientBrush(new Point(0,0),new Point(0,35),C(0x4ba2c6),C(0xffddb5)))
                    g.FillRectangle(b,0,0,36,36);
                Disc(0xffefb0,25,10,5);
                Poly(0x6c8598,0,22,6,17,11,19,16,12,31,25,37,22,37,37,0,37);
                Poly(0xf2ebe4,10,20,16,12,23,18,17,16,15,17,14,16);
                Poly(0x264259,0,21,9,24,15,27,27,22,36,19,36,36,0,36);
                Poly(0x112f3a,0,27,10,26,22,32,36,27,36,36,0,36);
                Poly(0xe8ac65,15,36,21,28,28,36);Line(0xffefb0,1,21,28,24,36);
            }
            else
            {
                Rect(0x7cc7ac,-1,-1,39,39,1);
                Disc(0x178271,12,31,14);Disc(0x20453e,30,34,15);
                for(int i=0;i<7;i++)
                {
                    double a=i*Math.PI*2/7;
                    Disc(0xfff7df,18+(float)Math.Cos(a)*9,17+(float)Math.Sin(a)*9,4.8f);
                }
                Disc(0xffac2f,18,17,6);Disc(0xffdb55,17,16,4);
            }
            g.Restore(state);
        }
        private void Chat(int y,int who,string label,int w,params string[] lines)
        {
            Avatar(y,who);
            bool mine=who==2;
            if(!String.IsNullOrEmpty(label))
            {
                Text(label,57,y+7,sub,12);y+=20;
            }
            int x=mine?width-57-w:57;int c=mine?(dark?0x419768:0x95ec69):paper;
            int tip=mine?x+w:x,dir=mine?1:-1;
            Rect(c,x,y,w,36+21*(lines.Length-1),6);
            Poly(c,tip-dir,y+12,tip+dir*5,y+17,tip-dir,y+22);
            for(int i=0;i<lines.Length;i++)
                Text(lines[i],x+12,y+18+21*i,mine?0x162d1f:ink);
        }
        private void Time(int y,string s){Text(s,width/2,y,sub,12,false,true);}

        // 两款旅行相机的原创建模示意。大块留白、暗镜片和细线用于测试图片边界。
        private void Camera(int ox,int oy,bool rear)
        {
            var state=g.Save();g.TranslateTransform(ox,oy);
            using(var b=new SolidBrush(Color.FromArgb(24,19,37,56)))g.FillEllipse(b,-34,20,72,8);
            g.RotateTransform(rear?3:-6);
            Rect(0x34414b,-34,-16,68,40,4);
            Rect(0x1c2a33,-33,-11,66,31,2);
            Rect(0xb3c6cc,-34,-16,68,10,3);
            Rect(0x4e6572,-24,-19,15,4,1);Rect(0x72909b,17,-18,10,3,1);
            for(int i=0;i<7;i++)Line(0xa0bbc5,.6f,-23+i*2,-18,-23+i*2,-16);
            if(rear)
            {
                Rect(0x111c21,-29,-6,44,26,2);
                Rect(0x89adb8,-27,-4,40,22,1);
                Disc(0xffecae,2,3,4);
                Poly(0x517879,-27,11,-13,2,1,13,12,8,12,17,-27,17);
                Poly(0x284650,-27,9,-9,15,13,8,13,18,-27,18);
                Disc(0x9bafb6,24,9,6);Disc(0x3e525b,24,9,4);Disc(0x899799,24,9,2);
                Disc(0xec6349,22,-1,1.7f);Disc(0x879699,28,-1,1.7f);
                Rect(0x30434e,-30,-14,13,6,1);
            }
            else
            {
                Rect(0x43525b,-34,-9,13,31,3);
                for(int i=0;i<6;i++)Line(0x627581,.6f,-32+i*2,-6,-32+i*2,19);
                Rect(0xf8fcfb,-14,-13,10,4,1);Rect(0x25333d,17,-13,11,5,1);
                Disc(0xd7e0e4,6,6,19);Disc(0x30424f,6,6,17);Disc(0x7f9299,6,6,14);
                Disc(0x172630,6,6,12);Disc(0x355971,6,6,8);Disc(0x1b2c39,6,6,5);
                Disc(0x95c2cc,2,2,2.7f);Disc(0xd1f6ee,9,9,1.1f);
                Disc(0xfe6849,-15,3,1.6f);
            }
            g.Restore(state);
        }
        private void Comparison(int y)
        {
            Avatar(y,0);
            Rect(0xe1e4e6,57,y,246,93,6);
            Rect(0xfdfefe,58,y+1,121,91,5);
            Rect(0xfdfefe,181,y+1,121,91,5);
            Camera(118,y+37,false);Camera(241,y+37,true);
            Text("机身正面",118,y+79,0x537080,10,false,true);
            Text("取景屏",241,y+79,0x537080,10,false,true);
        }
        private void Lake(int y)
        {
            Avatar(y,0);
            var save=g.Save();g.TranslateTransform(57,y);
            using(var mask=Box(0,0,221,120,6))g.SetClip(mask,CombineMode.Intersect);
            using(var b=new LinearGradientBrush(new Point(0,0),new Point(0,83),C(0x619bbd),C(0xffcb9c)))
                g.FillRectangle(b,0,0,221,120);
            Disc(0xffefb8,144,36,15);
            Poly(0x648898,0,62,27,32,43,45,79,13,131,63,166,51,199,36,221,63,221,87,0,87);
            Poly(0xefd6c0,47,42,79,13,111,44,81,28,76,32,71,27);
            Poly(0x3f6779,0,32,39,56,64,52,127,74,158,60,177,55,221,26,221,86,0,86);
            Poly(0x194859,0,45,38,62,83,75,159,74,186,61,221,51,221,84,0,82);
            using(var b=new LinearGradientBrush(new Point(0,74),new Point(0,120),C(0x69acb8),C(0x267086)))
                g.FillRectangle(b,0,75,221,50);
            for(int i=0;i<22;i++)
            {
                float dx=(float)Math.Cos(i*6.19)*9;
                Line(i%2==0?0xf8d29e:0xf2af7d,1,140+dx-i/3,76+i*1.7f,150+dx+i/3,76+i*1.7f);
                Line(0x8fc8c8,.7f,45+(int)(i*37%77),77+i*2,56+(int)(i*37%77),77+i*2);
            }
            Poly(0x122f34,0,83,28,90,58,109,96,120,0,120);
            Poly(0x122f34,221,75,206,87,198,108,171,119,221,120);
            foreach(int pos in new[]{4,18,28,38,211,218})
            {
                int root=pos<50?92+pos/3:99;
                int h=36+pos*3%40;
                for(int j=0;j<4;j++)Poly(0x123237,pos,root-h+j*h/5,pos-6-j*2,root-h+j*h/5+h*2/5,pos+6+j*2,root-h+j*h/5+h*2/5);
            }
            g.Restore(save);
        }
        private void Attachment(int y)
        {
            Avatar(y,0);Rect(paper,57,y,241,70,6);
            Poly(paper,58,y+12,52,y+17,58,y+22);
            Text("拍摄路线和机位.pdf",70,y+22,ink);
            Text("2.6 MB",70,y+46,sub,12);
            Rect(0xd44939,247,y+13,36,44,4);
            Poly(paper,270,y+13,283,y+13,283,y+26);
            Poly(0xffaa92,270,y+13,270,y+26,283,y+26);
            Text("PDF",265,y+40,0xfff7eb,12,true,true);
        }
        internal void Draw(int kind)
        {
            g.Clear(C(bg));
            switch(kind)
            {
                case 0:
                    Chat(11,0,null,308,"周末出去拍照，带这台小相机应该就够了吧？");
                    Chat(67,0,null,150,"我试了下新镜头");
                    Comparison(123);
                    Chat(236,0,null,136,"比旧款轻了不少");
                    Chat(292,0,null,312,"这次打算只带一块电池，再带个小三脚架。");
                    Chat(348,0,null,136,"有人一起吗？");
                    Time(418,"16:32");
                    Rect(0xbcbcbc,584,111,8,48,4);break;
                case 1:
                    Chat(11,0,"阿团",396,"路线已经看过了，山脚到观景台大约要走两个小时。",
                         "如果想赶上日出，最好四点半就在路口集合。","前面那段石阶比较滑，记得穿防滑的鞋。");
                    Chat(129,1,"山雀",248,"可以，山脚的停车场开着吗？");
                    Chat(205,2,null,180,"我去问问值班室。");
                    Time(274,"周五  20:40");
                    Chat(301,0,"阿团",207,"我把集合地点发群里了。");
                    Chat(379,1,"山雀",137,"好，明早见。");break;
                case 2:
                    Lake(11);
                    Attachment(151);
                    Time(250,"昨天  19:45");
                    Chat(278,1,null,237,"这张湖边的照片光线真好！");
                    Chat(334,0,null,270,"山顶背着风，可以在那里拍全景。");
                    Chat(390,2,null,150,"好，我带广角。");break;
                case 3:
                    Chat(11,0,null,248,"北门那个停车场现在还在施工，","导航可能会让你绕远路。","到路口看一下蓝色的指示牌。");
                    Chat(109,1,null,152,"直接走东门吗？");
                    Chat(165,0,null,224,"对，走东门，过桥就到了。");
                    Rect(0xe8e8e8,57,207,201,31,4);
                    Text("山雀：直接走东门吗？",67,222,0x717171,12);
                    Time(267,"07:50");
                    Chat(293,0,null,243,"我在入口旁边的长椅上等大家。","出门前记得带水。");
                    Chat(370,2,null,137,"已经到了。");break;
            }
        }
    }
}
