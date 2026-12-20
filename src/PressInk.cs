using System;
using System.Drawing;
using System.Drawing.Drawing2D;

internal static partial class PressActors
{
    sealed partial class Scene
    {
        const float Pi=(float)Math.PI;
        const int K=0x202129,Paper=0xfff9e9,White=0xffffff,Red=0xc83e2d,Gold=0xffbb2f;
        static Color C(int v){return Color.FromArgb(v|unchecked((int)0xff000000));}
        static Color A(int v,float a){return Color.FromArgb((int)(255*S(a)),C(v));}
        static float S(float n){return n<0?0:n>1?1:n;}
        float F(float a,float b){return S((t-a)/(b-a));}
        static float E(float n){n=S(n);return n*n*(3-2*n);}
        float Q(float a,float b){return E(F(a,b));}
        static float L(float a,float b,float k){return a+(b-a)*k;}
        static float Out(float v){return 1-(1-v)*(1-v)*(1-v);}
        static float Pop(float z){float p=S(z)-1;return 1+2.65f*p*p*p+1.65f*p*p;}
        static float Sin(float k){return (float)Math.Sin(k);}
        static float Cos(float k){return (float)Math.Cos(k);}
        static PointF P(float x,float y){return new PointF(x,y);}
        GraphicsState At(float x,float y,float a=0,float sx=1,float sy=0){
            var st=g.Save();g.TranslateTransform(x,y);if(a!=0)g.RotateTransform(a);
            if(sy==0)sy=sx;
            if(sx!=1||sy!=1)g.ScaleTransform(sx,sy);
            return st;
        }
        void Back(GraphicsState s){g.Restore(s);}
        static Pen PenOf(Color color,float thickness){return new Pen(color,thickness){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};}
        void Line(int col,float w,float x,float y,float bx,float by,float alpha=1){
            using(var p=PenOf(A(col,alpha),w))g.DrawLine(p,x,y,bx,by);
        }
        void Oval(int c,float cx,float cy,float rx,float ry,float stroke=0,int border=K,float alpha=1){
            var r=new RectangleF(cx-rx,cy-ry,2*rx,2*ry);
            if(c>=0)using(var b=new SolidBrush(A(c,alpha)))g.FillEllipse(b,r);
            if(stroke>0)using(var p=PenOf(A(border,alpha),stroke))g.DrawEllipse(p,r);
        }
        void Paint(GraphicsPath path,int fill,float weight=0,int border=K,float opacity=1){
            if(fill>=0)using(var b=new SolidBrush(A(fill,opacity)))g.FillPath(b,path);
            if(weight>0)using(var p=PenOf(A(border,opacity),weight))g.DrawPath(p,path);
        }
        void Box(int c,float x,float y,float w,float h,float rad,float weight=0,int border=K,float opacity=1){
            using(var path=Round(x,y,w,h,rad))Paint(path,c,weight,border,opacity);
        }
        static GraphicsPath Round(float x,float y,float w,float h,float r){
            var path=new GraphicsPath();r=Math.Min(Math.Min(w,h)/2,r);
            if(r<.1f){path.AddRectangle(new RectangleF(x,y,w,h));return path;}
            float d=2*r;path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);
            path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);path.CloseFigure();return path;
        }
        void Poly(int c,float sw,int border,params float[] xy){
            PointF[] pts=new PointF[xy.Length/2];
            for(int i=0;i<pts.Length;i++)pts[i]=P(xy[2*i],xy[2*i+1]);
            using(var path=new GraphicsPath()){path.AddPolygon(pts);Paint(path,c,sw,border);}
        }
        static GraphicsPath Bezier(float[] a,bool close){
            var p=new GraphicsPath();PointF prev=P(a[0],a[1]);
            for(int i=2;i+5<a.Length;i+=6){
                var next=P(a[i+4],a[i+5]);
                p.AddBezier(prev,P(a[i],a[i+1]),P(a[i+2],a[i+3]),next);prev=next;
            }
            if(close)p.CloseFigure();
            return p;
        }
        void B(int c,float sw,int border,params float[] pts){
            using(var p=Bezier(pts,true))Paint(p,c,sw,border);
        }
        void Arc(int c,float sw,params float[] pts){
            using(var p=Bezier(pts,false))Paint(p,-1,sw,c);
        }
        void Star(float x,float y,float radius,float rot,int color=Gold,int points=5,float sw=1.5f){
            if(radius<.2f)return;
            var st=At(x,y,rot);var pts=new float[4*points];
            for(int i=0;i<points*2;i++){
                float k=i*Pi/points,r=radius*(i%2==0?1:.44f);pts[2*i]=r*Sin(k);pts[2*i+1]=-r*Cos(k);
            }
            Poly(color,sw,K,pts);Back(st);
        }
        void Puffs(float x,float y,float time,float duration,float radius,int count=12){
            float q=(t-time)/duration;if(q<0||q>1)return;
            for(int i=0;i<count;i++){
                float a=i*6.28318f/count+.4f,r=radius*(.62f+.45f*Sin(i*36.2f))*Out(q);
                float px=x+Cos(a)*r,py=y+Sin(a)*r*.69f-26*q*q;
                float s=(.26f+.08f*Cos(i*8))*radius*(1-q*q);
                Oval(0xfffdf6,px,py,s,s*.82f,1.6f,0x917961,.98f*(1-q*q*q));
            }
        }
        void Shadow(float x,float y,float rx,float op){
            for(int i=0;i<6;i++)Oval(0x32271e,x,y,rx*(1-i*.11f),rx*(.125f-i*.012f),0,K,.048f*op);
        }
    }
}
