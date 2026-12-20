using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Forms;

// Exemptions are session-only. The archive always receives the full list.
internal static class Pass85
{
    private static readonly Stopwatch timer=Stopwatch.StartNew();
    internal static long Now {get{return timer.ElapsedMilliseconds;}}
    internal static long Until(int minutes)
    {
        if(minutes<0)throw new ArgumentOutOfRangeException("minutes");
        return minutes==0?long.MaxValue:Now+minutes*60000L;
    }
    internal static string Text(long until)
    {
        if(until==long.MaxValue)return "放行中";
        long left=until-Now;
        return left<=0?"":"放行至 "+DateTime.Now.AddMilliseconds(left).ToString("HH:mm");
    }
    internal static bool Check(ref long until,long now,ref long next)
    {
        if(until<=now){until=0;return false;}
        next=Math.Min(next,until);return true;
    }
}

internal sealed partial class Room
{
    internal long PassUntil;
    private List<Avatar> eligible;
    internal List<Avatar> ActiveMembers {get{return eligible??Members;}}
    internal int RefreshMembers(long now,ref long next)
    {
        bool group=Pass85.Check(ref PassUntil,now,ref next);
        int count=0;
        if(eligible!=null)eligible.Clear();
        for(int i=0;i<Members.Count;i++)
        {
            var m=Members[i];
            bool skip=Pass85.Check(ref m.PassUntil,now,ref next);
            if(skip)count++;
            if(group || skip)
            {
                if(eligible==null)
                {
                    eligible=new List<Avatar>(Members.Count);
                    for(int j=0;j<i;j++)eligible.Add(Members[j]);
                }
            }
            else if(eligible!=null)eligible.Add(m);
        }
        if(!group && count==0)eligible=null;
        return count;
    }
}

internal sealed partial class Quiet
{
    private long nextPassAt=long.MaxValue;
    private int passes,passedGroups;
    private bool HasPasses {get{return passes+passedGroups>0;}}
    private string PassSummary
    {
        get
        {
            if(!HasPasses)return "";
            return (passedGroups>0?"整群 "+passedGroups+" 份":"")+(passedGroups>0 && passes>0?"，":"")+
                (passes>0?"个人 "+passes+" 项":"");
        }
    }
    private void RecountPasses(long now)
    {
        long next=long.MaxValue;
        passes=passedGroups=0;
        foreach(var r in rooms)
        {
            passes+=r.RefreshMembers(now,ref next);
            if(r.PassUntil!=0)passedGroups++;
        }
        nextPassAt=next;
    }
    private void UpdatePasses()
    {
        RecountPasses(Pass85.Now);
        lastHeading=lastDetail=null;
        RefreshCounts();UpdateActions();TrayState();
        Tick(null,EventArgs.Empty);
    }
    private void RestorePasses()
    {
        foreach(var room in rooms)
        {
            room.PassUntil=0;
            foreach(var icon in room.Members)icon.PassUntil=0;
        }
        UpdatePasses();
    }
    private string ListStatus(Room room)
    {
        if(room.Owner==IntPtr.Zero || room.Members.Count==0)return "";
        if(room.ActiveMembers.Count==0)return "已放行";
        if(paused)return "全局暂停";
        if(RestRequired)return "系统暂停";
        WindowSession s;
        if(!sessions.TryGetValue(room.Owner,out s))return mirror.Checked && follow.Checked?"等待显示":"等待前台";
        if(s.Error)return "等待重试";
        if(!s.Displaying)return s.StatusLabel;
        if(s.Active!=room)return "等待切群";
        return s.Count>0?"匹配 "+s.Count+" 段":"当前无命中";
    }
}
