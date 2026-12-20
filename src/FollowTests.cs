using System;
using System.Collections.Generic;
using System.Drawing;

// 模拟同一个人隔 90 像素发一条消息，使用真实头像匹配、续遮和运动估计。
// 探针只读合成的内存像素，不连接任何窗口。
internal sealed class FollowTests
{
    private const int X=12,N=32,S=47;
    private readonly Avatar member=new Avatar();
    private readonly List<Avatar> members=new List<Avatar>(),scaled=new List<Avatar>();
    private readonly CowStage stage=new CowStage();
    private readonly ScrollHistory history=new ScrollHistory();
    private readonly Continuation continuation=new Continuation();
    private Rectangle area=new Rectangle(7,3,326,252);
    private int time;

    private static void Check(bool valid,string reason)
    {
        if(!valid)throw new InvalidOperationException("Follow: "+reason);
    }
    private static Avatar Sample()
    {
        var a=new Avatar{X=X,W=N,H=N,Pixels=new byte[4*N*N]};
        new Random(734).NextBytes(a.Pixels);
        return a;
    }
    private FollowTests(){members.Add(member);scaled.Add(Sample());}
    private void Frame(int top,int bg=239,bool replace=false)
    {
        int w=area.Width,h=area.Height,stride=w+19;
        byte[] raw=new byte[4*stride*(area.Bottom+8)];
        byte[] left=new byte[4*S*h],right=new byte[4*S*h];
        for(int i=0;i<raw.Length;i++)raw[i]=(byte)bg;
        for(int n=-6;n<=6;n++)
        {
            int y=top+90*n;
            if(y>=h || y+60<=0)continue;
            var rng=new Random(472+n+(replace?80:0));
            for(int j=0;j<60;j++)
            {
                int pos=4*((y+j+area.Top)*stride+area.Left);
                bool inside=y+j>=0 && y+j<h;
                if(inside && j<N)Buffer.BlockCopy(scaled[0].Pixels,4*N*j,raw,pos+4*X,4*N);
                if(j<16)continue;
                for(int x=58;x<177;x+=2)
                {
                    byte value=rng.Next(2)==0?(byte)18:(byte)180;
                    if(!inside)continue;
                    int k=pos+x*4;
                    raw[k]=raw[k+1]=raw[k+2]=value;
                }
            }
        }
        for(int i=0;i<h;i++)
        {
            int pos=4*((area.Top+i)*stride+area.Left);
            Buffer.BlockCopy(raw,pos,left,i*S*4,S*4);
            Buffer.BlockCopy(raw,pos+4*(w-S),right,i*S*4,S*4);
        }
        List<int> rows;List<AvatarHit> hits;int[] tone;
        var direct=Matcher.FindDetailed(left,right,S,h,scaled,out hits,out rows,out tone);
        var bands=continuation.Protect(raw,stride,area,S,direct,rows,hits);
        history.Align(raw,stride,area,S,bands,rows,hits);
        stage.Feed(time,Mood.Dim,area.Size,0,history.Visible,scaled,members,true,history);
    }
    private void Verify(int top)
    {
        bool visible=top+85>0 && top<area.Height;
        Check(stage.Playing==visible && stage.Serial==1,"timeline at "+top+" shift "+history.Shift);
        if(!visible){Check(stage.Star==null,"offscreen "+top);return;}
        Check(stage.Star.Y==top && history.Visible.Contains(stage.Star),"wrong message at "+top);
        Check(stage.Time==time-120,"restarted at "+top);
        // 原地切换遮挡模式不能把同一帧的位移再叠加一次。
        stage.Feed(time,Mood.Hide,area.Size,0,history.Visible,scaled,members,true,history);
        Check(stage.Playing && stage.Star.Y==top && stage.Serial==1,"reused capture at "+top);
    }
    private void Sequence()
    {
        Frame(177);
        Check(!stage.Playing && stage.Serial==0 && stage.Star.Y==177,"initial settling");
        time=120;
        Check(stage.Advance(time,true),"start");
        Verify(177);
        foreach(int y in new[]{176,170,87,86,6,-6,-19,-30,-35,-89,-144,-26,26,119,191,230,249,251,251,
                              257,280,340,245,156,104,14,13,12,11,7,6,5,4,3,2,1,0,-1,-4,171})
        {
            time+=96;
            Frame(y);Verify(y);
        }
        // 旧位置由相同头像的另一条消息占用；背景整体变化，无法得到整屏位移。
        time+=96;Frame(81,227);Verify(81);
        Check(!history.Shift.HasValue,"expected local fingerprint path");
        // 重建同一群的缩放样本。原始登记身份不变，宽度及高度同时调整。
        history.Clear();continuation.Clear();scaled.Clear();scaled.Add(Sample());
        area=new Rectangle(14,5,391,284);
        time+=96;Frame(113);Verify(113);
        time+=96;Frame(113,239,true);
        Check(!stage.Playing && stage.Star==null,"same avatar at same position with replaced text");
        time+=96;Frame(113);Verify(113);
        time=CowStage.Impact+120;Frame(102);
        Check(member.Celebrated && !scaled[0].Celebrated,"original member at impact");
        stage.Advance(120+CowStage.Duration,true);
        Check(!stage.Playing && stage.Star==null,"end");
        Check(stage.Replay(11000) && stage.Playing && stage.Serial==2,"manual replay");
        stage.Reset();history.Clear();continuation.Clear();
        time=11200;Frame(102);
        Check(!stage.Playing && stage.Star==null,"no cross-room carry");
        Check(stage.Replay(11210) && stage.Serial==3,"monotonic sound token");
        stage.Feed(11220,Mood.Quiet,area.Size,0,history.Visible,scaled,members,true,history);
        Check(!stage.Playing && !stage.CanReplay && stage.Star==null,"mode release");
    }
    internal static void Run()
    {
        new FollowTests().Sequence();
        Console.WriteLine("PASS live animation scroll, repeats, both clipped edges, re-entry, resize, mode switches, sound token and reset");
    }
}
