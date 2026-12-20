using System;
using System.Drawing;
using System.Drawing.Drawing2D;

internal static partial class PressActors
{
    sealed partial class Scene
    {
        const int Skin=0xffe1b9,Shade=0xe8ae8b,Blush=0xd8654a,Smoke=0x5a5860,Coal=0x292c38;
        void Wig(){
            B(0xf6f1df,2.7f,K,-48,-3, -65,-30,-48,-59,-25,-63, 0,-73,19,-51,45,-71, 51,-75,53,-82,52,-86,
              76,-75,73,-56,60,-47, 68,-51,73,-54,76,-59, 82,-42,66,-31,47,-32,
              14,-28,-17,-57,-31,-18, -36,-5,-35,-3,-39,1, -41,-5,-43,-6,-48,-3);
            B(0xb1b0ab,0,K,-50,-20,-49,-32,-38,-38,-30,-41, -6,-52,39,-16,67,-41, 38,-21,-3,-51,-25,-28, -29,-24,-32,-10,-36,-5, -43,-16,-44,-15,-50,-10);
            for(int i=0;i<6;i++){
                float s=i*3.1f;
                Arc(0x545159,i==0?1.5f:.85f,-49+s*.38f,-21-s, -36,-82+s*1.15f,46,-26+s*.38f,57+s*.53f,-80+s*.7f);
            }
            Arc(K,1.3f,64,-50,59,-40,46,-39,33,-43);
            Arc(0x656370,1.1f,-48,-36,-56,-72,4,-78,22,-70);
            Arc(K,1.6f,-52,-22,-65,-48,-45,-58,-33,-56);
            Arc(White,3,-41,-42,-26,-64,-6,-56,16,-54);
            Arc(K,.85f,-39,-34,-26,-50,-6,-47,6,-44);
            Arc(K,.9f,26,-39,44,-33,62,-32,71,-47);
        }
        void Eye(float x,float y,float scale,float mood,float strike,float shut,float panic, bool ko){
            var st=At(x,y,0,scale);
            if(ko){
                Line(K,2.6f,-5,-4,5,5);Line(K,2.6f,-5,5,5,-4);
            }else if(shut>.75f || strike>.32f){
                Arc(K,2.6f,-9,4,-3,-3,1,-4,8,-2);
                Arc(K,1.5f,-5,5,-1,3,3,3,7,3);
            }else{
                float r=5+5*panic+1.2f*Sin(18*t);
                Oval(White,0,1,8.8f,r,1.55f,K);
                Oval(K,3+panic,1,2.9f,3.6f);Oval(White,3.8f,-.2f,1.05f,.95f);
            }
            if(!ko){
                var sb=At(0,-7-5*panic+1.6f*Sin(t*17),mood*(28-59*panic));
                B(K,1,K,-13,-4,-3,-5,5,-2,12,-.3f, 9,4,4,4,-1,1, -5,-.6f,-9,-1,-13,-4);
                Back(sb);
            }
            Back(st);
        }
        void Head(float talking,float strike,float panic,bool ko,float side){
            // Oversized head: the folds, brows, eyes and moving jaw are all drawn separately.
            B(Skin,2.6f,K,-40,3,-55,-43,-23,-58,12,-51, 35,-49,47,-35,45,-12,
              48,5,62,18,55,32, 50,41,42,42,37,49, 20,67,-24,53,-34,38, -41,28,-40,24,-40,3);
            B(Shade,0,K,-37,1,-33,-17,-25,-28,-17,-38,-28,13,-20,47,30,48, 12,60,-22,51,-31,39,-34,34,-42,18,-37,1);
            Arc(K,1.2f,-31,26,-24,48,9,47,21,48);
            Arc(0xb17d65,.8f,-13,47,-4,54,10,53,19,51);
            for(int i=0;i<8;i++)Line(0x8a6957,.8f,-32+i*2,30+i*1.5f,-28+i*2.6f,40+i*.9f);
            Oval(Skin,-40,5,11,14,2);Oval(Shade,-41,6,7,9);
            Arc(K,1.4f,-47,5,-47,-4,-37,-2,-37,3,-37,7,-46,4,-40,11);
            Arc(K,1.1f,-30,-27,-20,-34,-16,-37,-14,-45);
            for(int i=0;i<8;i++)Line(Smoke,.9f,-45+i*.9f,-5,-41+i,-17+i*.8f);
            if(t<3.22f)Wig();
            else {
                // Two lonely strands remain after the toupee departs.
                Arc(K,1.6f,-13,-49,-17,-63,-28,-62,-30,-59);
                Arc(K,1.3f,-14,-50,-11,-64,4,-58,1,-55);
                Oval(White,15,-40,9,3.1f,0,K,.81f);
                Oval(White,4,-37,2.6f,1.9f);
                if(t>4.19f)for(int i=0;i<3;i++)Line(0x594633,1.1f,-25+4*i,-29,-21+4*i,-39);
            }
            for(int i=0;i<2;i++)Arc(0x976550,1.05f,-9,-24-i*4,3,-28-i*4,10,-22-i*4,23,-25-i*4);
            Oval(Blush,-10,10,14,8,0,K,.29f+.25f*strike);
            Oval(Blush,46,9,6,5,0,K,.35f);
            for(int j=0;j<6;j++)Line(0xb06550,.82f,-20+j*3,8,-23+j*3,13);
            float blink=(Sin(t*7.6f)>0.963f)?1:0;
            Eye(2,-8,1.1f,1,strike,blink,panic,ko);
            Eye(35,-9,.87f,-1,strike,blink,panic,ko);
            Arc(K,1.4f,-15,-1,-12,1,-8,3,-3,3);
            Arc(K,.9f,-11,3,-7,6,-5,6,2,6);
            // Wobbling pince-nez.
            if(t<4.51f){
                float j=(float)Math.Exp(-Math.Abs(t-4.235f)*14)*Sin((t-4.2f)*54);
                Glass(1,-6-j*11,j*13);
            }
            float m=talking*12;
            if(ko){
                Arc(K,2,10,28,26,35,40,28,48,20);
                B(0xee8977,1.6f,K,29,30,32,45,51,42,43,26,38,28,33,29,29,30);
                Line(0x9e584c,1,37,30,38,34);
            }else if(strike>.35f){
                float x=24-6*side;
                Arc(K,3,x-11,28,x-1,17,x,35,x+17,23);
                Arc(K,1.3f,x-5,32,x-1,29,x+5,33,x+11,30);
            }else if(panic>.6f){
                Oval(0x3c2029,28,26,9,11,2);
                Oval(0xe48a7d,27,32,5,2.9f);
            }else{
                var sm=At(27,16+m*.34f,-9,1, .54f+m*.047f);
                B(0x3c2029,2.3f,K,-22,1,-13,-9,12,-7,21,-1,25,6,22,21,13,25, -1,28,-21,23,-22,1);
                B(White,1.2f,K,-20,1,-10,-7,16,-6,20,0, 18,4,8,5,1,5,-10,6,-14,5,-20,1);
                B(0xe06f68,1,K,-13,18,-8,14,5,12,16,20,14,26,-5,28,-13,18);
                Arc(Shade,1.25f,-14,28,-7,32,7,32,14,29);
                Back(sm);
            }
            // Whiskers and bulbous nose.
            B(K,1.2f,K,27,9,12,4,6,16,-7,12, 1,25,18,17,27,13, 38,21,48,18,51,15, 39,17,40,10,27,9);
            B(0xf4af83,2,K,17,2,19,-8,23,-16,26,-12, 31,-5,57,-6,59,4,
              62,15,37,14,28,9, 19,14,12,7,17,2);
            Oval(White,46,1,5,1.9f,0,K,.85f);
            Arc(K,1.4f,18,8,21,5,24,5,27,8);
            if(!ko && panic>.35f){
                B(0x81cbe5,1.3f,K,-25,-20,-28,-14,-36,-4,-30,0,-24,6,-18,0,-25,-20);
                Line(White,1.6f,-29,-5,-28,-8);
            }
        }
        void Glass(float x,float y,float rot){
            var s=At(x,y,rot);Oval(-1,0,0,13,11,2,0x423637);Oval(-1,34,-1,11,10,1.9f,0x423637);
            Arc(0x433638,2,12,0,15,-4,19,-3,23,-1);Line(0x44383c,1.9f,-13,-1,-36,-6);
            Line(White,1.4f,-9,-4,-5,-7);Line(White,1.25f,28,-6,30,-8);Back(s);
        }
        static readonly float[] Hits={4.20f,4.51f,4.79f,5.11f,5.35f,5.65f,5.96f,6.22f,6.47f,6.67f,6.94f,7.19f};
        static readonly int[] Types={0,1,0,2,0,1,2,0,1,0,1,2};
        static int Recent(float time){
            int n=-1;
            for(int i=0;i<Hits.Length;i++)if(time>=Hits[i]-.005f)n=i;
            return n;
        }
        void Fist(bool point){
            if(point){
                B(Skin,1.9f,K,-7,9, -9,4,-11,-6,-7,-9, -7,-16,-8,-26,-3,-25, 1,-25,0,-16,0,-10,
                  11,-11,12,2,8,6, 5,10,-3,11,-7,9);
                Arc(K,1.4f,-6,2,-11,-6,-1,-12,4,-4, 3,-1,-1,-2,-3,-3);
                Line(K,1.2f,4,-7,4,-4);
            }else{
                Oval(Skin,0,0,10,11,1.9f);
                Arc(K,1.7f,3,-8,6,-1,0,-4,-3,-1, -8,4,-1,6,2,4);
                Line(K,1.2f,1,0,8,0);Line(K,1.2f,2,4,7,4);
            }
        }
        void Leg(float x,float angle,float bend){
            var st=At(x,62,angle);
            Line(K,19,0,0,0,25);Line(Coal,15,0,0,0,25);
            Line(0x606271,1,-5,7,-5,24);
            var q=At(0,24,bend);
            Box(Coal,-9,-5,18,24,4,2,K);
            B(0x191a1f,1.8f,K,-10,16,-6,13,11,13,18,18,27,22,24,29,18,29,12,30,-7,30,-10,27,-11,24,-11,20,-10,16);
            Line(0x75737a,1.5f,5,18,13,19);Line(K,2,-10,27,20,28);
            Back(q);Back(st);
        }
        void Arm(int sign,float rot,float bend,bool point){
            var st=At(sign*29,15,rot);
            Line(K,22,0,1,0,29);Line(Coal,18,0,1,0,29);Line(0x4f5261,1,-7,5,-7,22);
            var fore=At(0,28,bend);
            Line(K,18,0,0,0,24);Line(Coal,14,0,0,0,23);
            Box(Paper,-7,21,14,7,1,1.7f,K);
            var hand=At(0,34,point?180:0);
            Fist(point);
            Back(hand);Back(fore);Back(st);
        }
        void Suit(float wind){
            B(Coal,2.6f,K,-34,10,-24,-4,23,-4,33,7, 38,36,51,60,29,72,
                 5,76,-30,75,-41,65, -36,40,-43,30,-34,10);
            Poly(Paper,1.7f,K,-17,7,19,5,17,54);
            Poly(0xb82c22,1.2f,K,2,13,15,13,14,24,10,27,6,24);
            Poly(Red,1.45f,K,7,22,14,21,21+wind,46,16+wind,52,10+wind,45);
            Poly(0x424552,1.55f,K,-29,8,-13,2,16,54,-20,32,-15,27,-31,21);
            Poly(0x494a56,1.55f,K,20,5,29,7,32,19,26,21,34,24,17,54);
            Oval(0xcda773,16,59,2.5f,2.5f,1.1f);
            Line(0x848593,1,-29,52,-9,55);Line(K,1.4f,-29,55,-10,58);
            for(int i=0;i<4;i++)Line(0x5a5d6a,.8f,-32+4*i,33+i*3,-35+4*i,47+i);
        }
        void Mic(float x,float y,float slope){
            var a=At(x,y,slope);
            Line(0x171c23,4,0,0,0,49);Line(0x898890,1,-1,0,-1,47);
            Box(0x393b42,-6,-13,12,25,6,1.6f,K);
            for(int i=0;i<5;i++)Line(0xc3c1b9,1.25f,-4,-10+i*3,4,-10+i*3);
            Box(0x242533,-8,3,16,10,2,1.3f,K);
            Back(a);
        }
        void Stand(){
            if(t<1.02f||t>3.91f)return;
            float r=Pop(F(1.03f,1.41f)),fall=Q(3.34f,3.87f);
            if(r<=0 ||fall>=1)return;
            var st=At(146-70*fall,570+50*fall,-23*fall,1.34f*(1-fall),r*1.34f*(1-fall));
            Mic(-30,-60,-24);Mic(4,-58,4);Mic(36,-64,27);
            Poly(0x353642,2,K,-52,-30,52,-30,43,0,-43,0);
            Box(0x494857,-55,-33,110,8,2,1.9f);
            Oval(0xc99e58,0,-14,9,9,1.6f);Star(0,-14,6,0,Paper,5,.6f);
            Back(st);
        }
        void Speaker(){
            if(t<.72f)return;
            float emerge=Pop(F(.72f,1.22f));
            if(emerge<.01f)return;
            int hit=Recent(t);
            float dt=hit<0?99:t-Hits[hit],p=hit<0?0:F(Hits[hit],Hits[hit]+.205f);
            float impact=dt<.22f?1-E(p):0;
            float side=hit%2==0?1:-1;
            bool upper=hit>=0 && Types[hit]==2;
            float recoil=dt<.215f?Sin(Pi*(float)Math.Pow(p,.67)):0;
            float loud=Q(1.09f,1.31f)*(1-Q(2.43f,2.81f));
            float talk=(.17f+.83f*Math.Abs(Sin(t*15.3f)*Cos(t*4.5f)))*loud;
            float gap=F(7.2f,7.61f),fly=F(7.61f,8.35f);
            float cx=148+talk*6-recoil*26+287*E(gap);
            float cy=421+3*Sin(t*9)-39*(1-emerge)-(upper?42:10)*recoil-(176-77*shortRow)*Sin(gap*Pi);
            float sc=1.3f*emerge,rot=-recoil*(upper?25:14)+gap*367;
            float panic=Q(2.6f,3.09f);
            if(t>=7.61f){
                float bounce=F(8.35f,8.565f),last=F(8.565f,8.74f);
                float skid=Math.Max(0,Math.Min(1,(landing-435)/700));
                // Keep the settled pose centred on the stamp as the speech bubble shrinks.
                cx=L(435,landing+11-54*skid,fly)+46*skid*bounce+8*skid*last;
                cy=L(421,502,fly)-arcHeight*4*fly*(1-fly)-32*Sin(bounce*Pi)-8*Sin(last*Pi);
                sc=L(1.29f,.96f,E(fly));
                rot=7+803*fly+16*Sin(bounce*Pi)-6*Sin(last*Pi);
            }
            Shadow(cx,t>=8.1f?560:572,75*sc,(1-.82f*Sin(Pi*fly))*(1-.5f*Sin(gap*Pi)));
            var a=At(cx,cy,rot,sc);
            float down=Q(8.24f,8.38f);
            float flail=Sin(t*28)*(gap>0&&fly<1?35:recoil*22);
            Leg(-15,10+flail+down*16,-6+down*5);
            Leg(16,-10-flail-down*6,6-flail*.4f);
            bool point=t<2.83f;
            Arm(1,point?-58+talk*19:-22-43*panic-39*recoil+flail+down*60,point?-111+talk*14:-36+flail-down*8,point);
            Suit(-5*recoil-12*gap+flail*.28f);
            Arm(-1,point?25+11*talk:18+48*panic+33*recoil-flail-down*45,point?-73:62+flail-down*50,false);
            var head=At(1-17*recoil,-31-4*talk+3*Sin(t*7)*(1-down),
                -5*talk+side*4*Sin(t*10)*(1-down)+impact*side*16-recoil*7+down*10,
                1-.16f*impact+.04f*talk,1+.13f*impact-.04f*talk);
            Head(talk,impact,panic,t>=7.61f,side);
            Back(head);
            if(loud>.1f)for(int i=-1;i<=1;i++){
                float l=10+12*talk+4*Sin(t*40+i);
                Line(K,2.5f,65,-11+8*i,65+l,-11+17*i,loud);
            }
            Back(a);
            Stand();
            if(t>=8.33f){
                for(int j=0;j<4;j++){
                    float u=(t-8.33f)*4.4f+j*Pi/2;
                    Star(cx+34+52*Cos(u),431+9*Sin(u),8+3*Sin(u),t*145+90*j,Gold,5,1.6f);
                }
                Arc(0x594233,1.5f,cx-20,431,cx-8,419,cx+70,417,cx+88,430);
            }
        }
    }
}
