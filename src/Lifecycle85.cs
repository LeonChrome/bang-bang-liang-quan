using System;
using System.Drawing;
using System.Runtime.InteropServices;

internal sealed partial class Quiet
{
    private const int SessionChange=0x02b1, PowerChange=0x0218;
    private bool sessionLocked,systemAsleep,listenSession,restPending;
    private long retryListener;
    private IntPtr listening;
    private bool RestRequired{get{return sessionLocked || systemAsleep;}}
    [DllImport("wtsapi32.dll",ExactSpelling=true)]
    private static extern bool WTSRegisterSessionNotification(IntPtr window,int flags);
    [DllImport("wtsapi32.dll",ExactSpelling=true)]
    private static extern bool WTSUnRegisterSessionNotification(IntPtr window);
    private void TryListen()
    {
        if(!listenSession || exiting || listening!=IntPtr.Zero || !IsHandleCreated || elapsed.ElapsedMilliseconds<retryListener)return;
        retryListener=elapsed.ElapsedMilliseconds+30000;
        try{if(WTSRegisterSessionNotification(Handle,0))listening=Handle;}
        catch(DllNotFoundException){listenSession=false;}
        catch(EntryPointNotFoundException){listenSession=false;}
    }
    private void StopListening()
    {
        if(listening==IntPtr.Zero)return;
        WTSUnRegisterSessionNotification(listening);
        listening=IntPtr.Zero;retryListener=0;
    }
    // Keep system suspension separate from both global pause and list exceptions.
    private void OnSystemChange(int message,int code)
    {
        if(exiting || IsDisposed)return;
        bool previous=RestRequired;
        if(message==SessionChange && (code==7 || code==8))sessionLocked=code==7;
        else if(message==PowerChange && (code==4 || code==7 || code==18))systemAsleep=code==4;
        else return;
        if(previous==RestRequired)return;
        restPending=true;
        if(!busy)ApplySystemChange();
    }
    private void ApplySystemChange()
    {
        restPending=false;
        Detach();
        if(RestRequired)
        {
            Speed(1000);State("系统暂停中","已停止取帧，等待桌面恢复。");return;
        }
        State(rooms.Count==0?"尚未设置群聊":rooms.Exists(r=>r.Owner!=IntPtr.Zero)?"正在重新核对群名":"请先绑定群聊",Hint);
        Tick(null,EventArgs.Empty);
    }

    // Only the frozen frame used for the selection can authorize replacing
    // a vacant binding. The group may have changed since the first click.
    private Room CheckBindingFrame(Room restore,IntPtr owner,int dpi,Bitmap preview)
    {
        using(var probe=new GroupLocator())
        {
            probe.Reset(rooms,owner,preview.Size,dpi,true);
            if(!probe.Ready)return null;
            var search=probe.Search;
            var buf=new byte[checked(4*search.Width*search.Height)];
            try
            {
                Strip.Read(preview,search,buf);
                var seen=probe.FromBuffer(buf,search.Width,search.Location);
                if(probe.Ambiguous)throw new InvalidOperationException("群名对应多份名单，请先在「管理名单」中整理。");
                if(seen==null || seen==restore)return null;
                if(restore==null || seen.Members.Count!=0)
                    throw new InvalidOperationException("所选群聊已有名单，请先核对群名，或直接在对应名单里加人。");
                return seen;
            }
            finally{Array.Clear(buf,0,buf.Length);}
        }
    }
}
