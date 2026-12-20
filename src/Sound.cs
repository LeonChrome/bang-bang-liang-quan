using System;
using System.IO;
using M=System.Math;
class Sound
{
    const int R=48000, N=R*10;
    const double P=2*M.PI;
    static Random random=new Random(391);
    static double[] l=new double[N],r=new double[N];
    static double Noise(){return 2*random.NextDouble()-1;}
    static double S(double a){return M.Sin(P*a);}
    static double D(double t,double a){return M.Exp(-t/a);}
    static double Limit(double x){return M.Min(1,M.Max(0,x));}
    static double Sq(double x){return x*x;}
    static double Gaussian(double x){return M.Exp(-x*x*.5);}
    // Constant-power stereo source and a safety ramp at either edge.
    static void Add(double start,double duration,double amp,double pan,Func<double,double,double> sample)
    {
        int p=(int)M.Round(start*R),n=(int)M.Round(duration*R);
        double left=amp*M.Sqrt(1-pan),right=amp*M.Sqrt(1+pan);
        for(int j=0;j<n && p+j<N;j++){
            double t=j/(double)R,u=t/duration;
            double x=sample(t,u)*Limit(t/.0016)*Limit((duration-t)/.008);
            l[p+j]+=left*x;r[p+j]+=right*x;
        }
    }
    static void Tone(double at,double dur,double a,double pos,double f,double fEnd,double decay,double pitchTime){
        Add(at,dur,a,pos,(t,u)=>S(fEnd*t+(f-fEnd)*pitchTime*(1-D(t,pitchTime)))*D(t,decay));
    }
    static void Bell(double at,double a,double pan,double hz,double decay){
        double[] modes={1,1.005,1.514,2.41,3.055,4.24};
        double[] volume={.63,.3,.31,.21,.22,.05};
        for(int j=0;j<modes.Length;j++){
            double f=hz*modes[j];
            Tone(at,.68,a*volume[j],pan,f*1.015,f,decay/(1+.28*j),.004);
        }
        Hiss(at,.018,.09*a,pan,2600,1.1,.003);
    }
    // Unit variance bandpass noise. No recorded material.
    static void Band(double at,double dur,double a,double pan,double hz,double q,Func<double,double,double> amp){
        double w=P*hz/R,alpha=M.Sin(w)/(2*q);
        double k=alpha/(1+alpha),b=2*M.Cos(w)/(1+alpha),c=(alpha-1)/(1+alpha);
        double a1=0,a2=0,z1=0,z2=0,g=M.Sqrt(3/k);
        Add(at,dur,a,pan,(t,u)=>{
            double x=Noise(),y=k*(x-a2)+b*z1+c*z2;
            z2=z1;z1=y;a2=a1;a1=x;return y*g*amp(t,u);
        });
    }
    static void Hiss(double at,double dur,double a,double pos,double hz,double q,double tau){
        Band(at,dur,a,pos,hz,q,(t,u)=>D(t,tau));
    }
    static void Wind(double at,double dur,double a,double pan,double hz){
        Band(at,dur,a,pan,hz,.92,(t,u)=>Sq(S(.5*u)));
        Band(at,dur,a*.18,pan,hz*3,1.2,(t,u)=>Sq(S(.5*u)));
    }
    static void Whistle(double at,double dur,double a,double pan,Func<double,double> hz){
        double phase=0;
        Add(at,dur,a,pan,(t,u)=>{
            phase+=hz(u)/R;return S(.5*u)*(S(phase)+.13*S(phase*2));
        });
    }
    static void Blab(double at,double dur,double pitch,double rise,double vowel){
        double phase=0;
        Add(at,dur,.09,-.27,(t,u)=>{
            double f=pitch+rise*(u-.5)+29*S(.5*u)+6*S(t*11);
            phase+=f/R;
            double m=0;
            for(int h=1;h<=12;h++){
                double hz=h*f;
                double v=.16+vowel*.7+.1*S(u*.5);
                double g=Gaussian((hz-420-v*390)/155)+.57*Gaussian((hz-1950+v*750)/235)
                      +.19*Gaussian((hz-2450)/240)+.28/h;
                m+=S(phase*h)*g;
            }
            return m*Limit(t/.011)*Limit((dur-t)/.025);
        });
        Hiss(at-.004,.024,.024,-.28,1900,.95,.009);
    }
    static void Hoof(double at,double gain,double pan,double f){
        Tone(at,.083,.17*gain,pan,f*1.22,f,.015,.004);
        Tone(at,.052,.095*gain,pan,f*2.33,f*2.2,.009,.005);
        Hiss(at,.038,.062*gain,pan,1180,.85,.011);
        Tone(at+.003,.08,.13*gain,pan,190,87,.035,.015);
    }
    static void Glove(double at,int n,double gain,bool big){
        int v=n%4;
        double f=(new double[]{154,201,128,228})[v]*(big?.72:1);
        double pos=big?-.12:(n%2==1?-.21:-.29);
        double size=big?1.65:1;
        Wind(at-.089*size,.104*size,.048*gain,pos+0.14,520+v*94);
        // Inflating bass drum and short woody rim, followed by a rubbery overtone.
        Tone(at,.185*size,.65*gain,pos,f*1.55,big?48:68+v*8,.044*size,.020*size);
        Tone(at+.002,.116,.29*gain,pos,2.9*f,f*1.21,.026,.012);
        Hiss(at,.064,.14*gain,pos,540+83*v,.87,.017);
        Hiss(at+.001,.055,.082*gain,pos,1590+128*v,1.2,.011);
        if(v==2||v==0)Tone(at+.007,.127,.153*gain,pos,f*2.8,127,.035,.024);
        if(v==1)Whistle(at+.012,.08,.063*gain,pos,u=>440+228*u);
        if(v==3)Tone(at+.005,.119,.109*gain,pos,720,351,.031,.028);
        if(big){
            Tone(at,.33,.35,pos,135,55,.119,.03);
            Tone(at+.011,.23,.17,pos,718,166,.055,.074);
        }
    }
    static void Main(){
        Tone(.38,.124,.35,-.3,414,111,.036,.024);
        Hiss(.38,.059,.065,-.29,730,.96,.015);
        Band(.555,.521,.024,-.3,2760,.91,(t,u)=>S(.5*u)*(.72+.33*S(t*21)));
        for(double t=.56;t<1.07;t+=.005+.012*random.NextDouble()){
            double amp=.065*(1+.4*Noise());
            Hiss(t,.026,amp,-.36+.17*(t-.56),1240+1270*random.NextDouble(),1.53,.0057);
            Hiss(t,.023,.40*amp,-.3,4120,1.2,.004);
        }
        Tone(1.074,.14,.31,-.27,104,418,.048,.033);
        Add(1.104,.46,.18,-.27,(t,u)=>{
            double ph=345*t+4.7*D(t,.17)*S(t*7.6-.25);
            return D(t,.167)*(S(ph)+.36*S(ph*2.03));
        });
        for(int j=0;j<4;j++)
            Band(1.267+j*.16,.137,.012,-.26+j*.16,2820,1.61,(t,u)=>S(.5*u)*(.87+.32*S(t*44)));
        Blab(1.439,.126,208,68,.71);
        Blab(1.59,.119,251,-64,.08);
        Blab(1.734,.087,179,58,.83);
        Blab(1.851,.102,228,95,.22);
        Blab(1.983,.078,248,-67,.71);
        Blab(2.088,.082,268,46,.11);
        Blab(2.194,.189,215,-134,.94);
        double[] steps={2.32,2.401,2.538,2.61,2.729,2.799,2.91,2.972,3.051};
        for(int j=0;j<steps.Length;j++)
            Hoof(steps[j],.48+.069*j,.7-j*.11,j%2==0?354:463);
        Wind(3.031,.307,.113,-.09,651);
        Whistle(3.124,.252,.123,-.21,u=>277+1127*u*u);
        Hiss(3.218,.068,.086,-.22,2960,.91,.021);
        Bell(3.222,.118,-.19,1238,.087);
        Whistle(3.415,.447,.097,.12,u=>759+291*S(.82*u)+26*S(3.5*u));
        Wind(3.444,.388,.026,.16,1270);
        Bell(3.91,.28,.18,776,.183);
        Tone(3.91,.167,.25,.18,242,128,.046,.011);
        double[] times={4.20,4.51,4.79,5.11,5.35,5.65,5.96,6.22,6.47,6.67,6.94,7.19};
        double[] power={.93,.69,.87,1,.73,.92,.76,.97,.69,.8,.92,1.08};
        for(int j=0;j<12;j++) Glove(times[j],j,power[j],false);
        Glove(7.61,2,1.18,true);
        for(int j=0;j<6;j++)
            Wind(7.66+j*.079,.181,.018,-.21+j*.094,850-j*75);
        double ph2=0;
        for(int i=0;i<30000;i++){
            double t=i/(double)R,u=t/.625,pan=-.22+.62*u;
            ph2+=(392+709*S(.55*u)+36*S(5.6*u))/R;
            double x=.123*S(.5*u)*(S(ph2)+.12*S(2*ph2));
            l[369600+i]+=x*M.Sqrt(1-pan);r[369600+i]+=x*M.Sqrt(1+pan);
        }
        Tone(8.35,.247,.57,.36,222,62,.073,.02);
        Hiss(8.35,.118,.107,.36,450,.7,.038);
        Tone(8.355,.17,.18,.36,666,214,.043,.022);
        Tone(8.54,.143,.28,.32,338,139,.037,.023);
        Hiss(8.54,.044,.067,.32,856,1,.016);
        Tone(8.76,.31,.43,-.24,230,88,.08,.016);
        Tone(8.765,.26,.176,-.25,314,284,.066,.018);
        Hiss(8.761,.08,.092,-.22,614,1,.028);
        Bell(9.20,.14,-.16,652,.19);
        Bell(9.344,.142,-.16,822,.174);
        Bell(9.528,.177,-.16,980,.174);
        Bell(9.691,.091,-.13,1312,.124);
        Render();
    }
    static void Render(){
        // Small-room early reflections, high pass, soft knee.
        double[] a=(double[])l.Clone(),b=(double[])r.Clone();
        double lastL=0,lastR=0,peak=0,energy=0;
        for(int i=0;i<N;i++){
            if(i>739){l[i]+=.083*b[i-739];r[i]+=.058*a[i-739];}
            if(i>1193){r[i]+=.083*a[i-1193];l[i]+=.055*b[i-1193];}
            if(i>1951){l[i]+=.043*a[i-1951];r[i]+=.04*b[i-1951];}
            if(i>3350){r[i]+=.028*l[i-3350];l[i]+=.028*r[i-3350];}
            lastL+=.0032*(l[i]-lastL);lastR+=.0032*(r[i]-lastR);
            double f=Limit((N-i-1)/(R*.051));
            l[i]=M.Tanh((l[i]-lastL)*1.58)*.86*f;r[i]=M.Tanh((r[i]-lastR)*1.58)*.86*f;
            peak=M.Max(peak,M.Max(M.Abs(l[i]),M.Abs(r[i])));
            energy+=Sq(l[i])+Sq(r[i]);
        }
        Console.WriteLine("Peak {0:F2} dBFS / RMS {1:F2} dBFS",20*M.Log10(peak),10*M.Log10(energy/(2*N)));
        using(var w=new BinaryWriter(File.Create("gag.wav"))){
            w.Write(0x46464952);w.Write(36+N*4);w.Write(0x45564157);
            w.Write(0x20746d66);w.Write(16);w.Write((short)1);w.Write((short)2);
            w.Write(R);w.Write(R*4);w.Write((short)4);w.Write((short)16);
            w.Write(0x61746164);w.Write(N*4);
            for(int i=0;i<N;i++){w.Write((short)M.Round(l[i]*32767));w.Write((short)M.Round(r[i]*32767));}
        }
    }
}
