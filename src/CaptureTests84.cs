using System;
using System.Threading;

// No WinRT calls, windows or screen content: only a single producer and
// consumer of synthetic buffers and two numeric IDs for the drain counter.
internal static class CaptureTests84
{
    private static void Check(bool value,string reason)
    {
        if(!value)throw new InvalidOperationException("Frame exchange: "+reason);
    }
    private static void Lifecycle()
    {
        var slots=new FrameExchange84();
        try
        {
            byte[] work=new byte[]{1,2,3,4},view,unused;
            int w,h;
            Check(slots.Publish(ref work,1,1) && work==null,"first offer");
            Check(slots.TryRead(out view,out w,out h) && w==1 && h==1,"first read");
            for(int i=0;i<500;i++)
                Check(!slots.TryRead(out unused,out w,out h) && unused==null && !slots.Stopped,"still window");
            work=new byte[]{5,6,7,8};var obsolete=work;
            slots.Publish(ref work,1,1);
            slots.Resize();
            Check(view[0]==1 && obsolete[0]==0 && !slots.TryRead(out unused,out w,out h),"resize invalidation");
            work=new byte[]{9,8,7,6,5,4,3,2};
            Check(slots.Publish(ref work,2,1) && slots.TryRead(out unused,out w,out h) && w==2 && h==1,
                "resize restart");
            var error=new TimeoutException();
            Check(slots.Fail(error) && !slots.Fail(new Exception()) && slots.Stopped,"one-shot fault");
            try{slots.TryRead(out unused,out w,out h);throw new Exception("lost fault");}
            catch(InvalidOperationException ex){Check(ex.InnerException==error,"original reason");}
            slots.Dispose();slots.Dispose();
            Check(view[0]==0 && !slots.TryRead(out unused,out w,out h) && !slots.Publish(ref work,1,1),"retire leases");
        }
        finally{slots.Dispose();}
    }
    private static void ParallelReads()
    {
        const int Count=12000;
        using(var slots=new FrameExchange84())
        {
            int allocated=0;
            Exception failure=null;
            var writer=new Thread(delegate()
            {
                byte[] work=null;
                try
                {
                    for(int i=1;i<=Count;i++)
                    {
                        if(work==null){work=new byte[256];allocated++;}
                        for(int j=0;j<work.Length;j++)work[j]=(byte)i;
                        if(!slots.Publish(ref work,i,1))break;
                        if(i%31==0)Thread.Yield();
                    }
                }
                catch(Exception ex){failure=ex;}
                finally{FrameExchange84.Erase(ref work);}
            }){IsBackground=true};
            writer.Start();
            int latest=0;
            var clock=System.Diagnostics.Stopwatch.StartNew();
            while(latest<Count && clock.ElapsedMilliseconds<5000)
            {
                byte[] view;int sequence,h;
                if(!slots.TryRead(out view,out sequence,out h)){Thread.Yield();continue;}
                Check(sequence>latest,"stale frame");
                latest=sequence;
                Thread.Yield();
                for(int j=0;j<view.Length;j++)Check(view[j]==(byte)sequence,"leased buffer overwritten");
            }
            Check(writer.Join(5000) && failure==null && latest==Count && allocated<=3,"buffer budget and final delivery");
        }
    }
    private static void CancelLimit()
    {
        var first=new IntPtr(41);var second=new IntPtr(42);
        CaptureDrain84.Enter(first);
        try
        {
            Check(CaptureDrain84.Available(first),"one replacement");
            CaptureDrain84.Enter(first);
            try{Check(!CaptureDrain84.Available(first) && CaptureDrain84.Available(second),"cancel bound");}
            finally{CaptureDrain84.Leave(first);}
        }
        finally{CaptureDrain84.Leave(first);}
        Check(CaptureDrain84.Available(first),"cancel recovery");
    }
    internal static void Run()
    {
        Lifecycle();ParallelReads();CancelLimit();
        Console.WriteLine("PASS synthetic capture queue: 12000 publications, at most 3 buffers, lease, resize, idle, fault and cancellation guard");
    }
}
