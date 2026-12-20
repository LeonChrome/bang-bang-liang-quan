using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

// UI thread only. Retain a fixed number of timings, never a frame or a window identifier.
internal sealed class Meter84
{
    private readonly long[] recent=new long[60];
    private int index;
    private long sum;
    internal long Frames,Failures,Recovered,LastErrorAt;
    internal string LastError="";
    internal void Frame(long started)
    {
        long ticks=Math.Max(0,Stopwatch.GetTimestamp()-started);
        sum+=ticks-recent[index];recent[index]=ticks;
        index=(index+1)%recent.Length;Frames++;
    }
    internal double Average
    {
        get{return Frames==0?0:1000.0*sum/Stopwatch.Frequency/Math.Min(Frames,recent.Length);}
    }
    internal void Fail(string step,int code,long now)
    {
        LastError=step+"   0x"+code.ToString("X8");LastErrorAt=now;Failures++;
    }
}

internal sealed partial class Quiet
{
    private readonly Meter84 metrics=new Meter84();
    private HealthView84 health;
    private Preferences84 display;
    private CheckBox saveDisplay;
    private Label displayHint;
    private bool readingDisplay,displayFailed;
    private const string DisplayHint="保存同帧显示、后台遮挡和遮挡模式。";
    private Button pauseMore;
    private long pauseUntil;
    private string pauseDetail,pauseClock;
#if CHECKLAYERS
    private Action<IntPtr> testDraw;
#endif

    private void InitializeDisplay(Preferences84 store)
    {
        display=store;readingDisplay=true;
        try
        {
            saveDisplay.Enabled=store.Available;
            saveDisplay.Checked=store.Enabled;
            if(!store.Available){displayHint.Text="本机偏好无法读取，已使用默认值。";return;}
            if(!store.Enabled)return;
            follow.Checked=store.Follow;
            mirror.Checked=store.Mirror;
            SetMood(store.Mode);
            displayHint.Text="已保存。启动时音效仍然关闭。";
        }
        finally{readingDisplay=false;}
    }
    private void PersistDisplay(bool changeSwitch=false)
    {
        if(readingDisplay || display==null || exiting || !display.Available ||
            (!changeSwitch && !saveDisplay.Checked))return;
        if(!changeSwitch && !displayFailed && display.Enabled && display.Mirror==mirror.Checked &&
            display.Follow==follow.Checked && display.Mode==effect)return;
        readingDisplay=true;
        try
        {
            display.Save(saveDisplay.Checked,mirror.Checked,follow.Checked,effect);
            displayFailed=false;
            displayHint.ForeColor=Theme.Sub;
            displayHint.Text=display.Enabled?"已保存。启动时音效仍然关闭。":DisplayHint;
        }
        catch(Exception)
        {
            displayFailed=true;
            saveDisplay.Checked=display.Enabled;
            displayHint.ForeColor=Theme.Red;
            displayHint.Text="偏好未更新，原有设置文件保持不变。";
        }
        finally{readingDisplay=false;}
    }
    private void FillPauseMenu(ToolStripItemCollection items)
    {
        foreach(int time in new[]{5,15,60,0})
        {
            int minutes=time;
            var item=new ToolStripMenuItem(time==0?"暂停至手动恢复":time==60?"暂停 1 小时":"暂停 "+time+" 分钟");
            item.Click+=delegate{if(CommandsReady && CanToggle)PauseFor(minutes);};
            items.Add(item);
        }
    }
    private void PauseMenu()
    {
        if(!CommandsReady || !CanToggle)return;
        var menu=pauseMore.ContextMenuStrip;
        if(menu==null)
        {
            menu=new ContextMenuStrip{ShowImageMargin=false};
            FillPauseMenu(menu.Items);pauseMore.ContextMenuStrip=menu;
        }
        menu.Show(pauseMore,new Point(0,pauseMore.Height));
    }
    private void PauseFor(int minutes)
    {
        if(!CanToggle)return;
        paused=true;Detach();
        pauseUntil=minutes==0?0:elapsed.ElapsedMilliseconds+60000L*minutes;
        pauseClock=DateTime.Now.AddMinutes(minutes).ToString("HH:mm:ss");
        pauseDetail=pauseClock+" 自动恢复。也可以提前点「恢复遮挡」。";
        State("已暂停","点「恢复遮挡」或按 Ctrl + Alt + F9 即可继续。");
        Speed(minutes==0?1000:500);
    }
    private void EndPause()
    {
        pauseUntil=0;paused=false;
        State("准备就绪",Hint);
    }
    private void RetryFailed()
    {
        if(exiting || busy || paused || selecting || inControlDialog)return;
        bool any=false;
        foreach(var s in sessions.Values)if(s.Error){s.RetryNow();any=true;}
        if(any)Tick(null,EventArgs.Empty);
    }
    private Health84 HealthSnapshot()
    {
        var s=new Health84();
        long now=elapsed.ElapsedMilliseconds;
        int linked=0,waiting=0,online=0,hits=0,failures=0;
        long next=long.MaxValue;
        foreach(var r in rooms)
        {
            if(r.Members.Count==0)continue;
            if(r.Owner!=IntPtr.Zero)linked++;else waiting++;
        }
        WindowSession example=null;
        foreach(var item in sessions.Values)
        {
            if(item.Error){failures++;next=Math.Min(next,item.RetryAt);continue;}
            if(item.Displaying){online++;hits+=Math.Max(item.Count,0);}
            else if(example==null)example=item;
        }
        s.CanRetry=failures>0 && !paused;
        s.Warn=s.CanRetry || rememberPending || displayFailed || !remember.Enabled || !saveDisplay.Enabled;
        s.Uptime=Health84.Span(now);
        s.Frames=metrics.Frames.ToString("N0");
        s.Work=metrics.Frames==0?"—":metrics.Average.ToString("0.00")+" ms";
        s.Recovery=metrics.Recovered+" / "+metrics.Failures;
        s.Mode=(mirror.Checked?"同帧显示":"兼容模式")+"   ·   "+(mirror.Checked && follow.Checked?"前后台":"仅前台")+"   ·   "+MoodNames[(int)effect];
        s.Lists=linked+" 份已绑定   ·   "+waiting+" 份待绑定   ·   "+(rooms.Count-linked-waiting)+" 份为空";
        if(HasPasses)s.Lists=linked+" 份已绑定   ·   "+waiting+" 份待绑定   ·   放行 "+PassSummary;
        s.Storage=(rememberPending?"名单未保存":!remember.Enabled?"名单读取失败":remember.Checked?"名单已记住":"名单仅本次")+
            "   ·   "+(displayFailed?"显示偏好未更新":!saveDisplay.Enabled?"偏好读取失败":saveDisplay.Checked?"显示偏好已记住":"显示偏好仅本次");
        s.Keys=ShortcutReport();
        if(hotkeysStarted && (!keys[1] || FixedIssues().Length!=0))s.Warn=true;
        s.Error=metrics.Failures==0?"本次运行未记录异常":metrics.LastError+"   ·   "+Health84.Span(now-metrics.LastErrorAt)+" 前";
        if(RestRequired)
        {
            s.Title="系统暂停中";s.Help="已停止取帧，等待桌面恢复。";
        }
        else if(paused)
        {
            s.Title=pauseUntil>0?"定时暂停中":"已暂停遮挡";
            s.Help=pauseUntil>0?pauseDetail:"点主面板「恢复遮挡」或通过托盘恢复。";
        }
        else if(failures>0)
        {
            s.Title=failures+" 个窗口正在恢复";
            s.Help=(next>now?((next-now+999)/1000)+" 秒内自动重试":"正在重试")+"，其余 "+online+" 个正常窗口不受影响。";
        }
        else if(linked>0 && !rooms.Exists(r=>r.Owner!=IntPtr.Zero && r.ActiveMembers.Count>0))
        {
            s.Title="已绑定的头像均已放行";
            s.Help="没有正在取帧的窗口。可从托盘结束全部临时放行。";
        }
        else if(online>0)
        {
            s.Title=online+" 个窗口正在工作";
            s.Help=(hits>0?"当前匹配 "+hits+" 段消息。":"当前画面没有匹配的头像。")+
                (example==null?"画面静止时会减少轮询。":"另有窗口正在等待匹配。");
        }
        else if(!CanToggle)
        {
            s.Title=waiting>0?"等待绑定群聊":rooms.Count==0?"等待设置群聊":"等待添加头像";
            s.Help=waiting>0?"在「管理名单」中选中已有名单，点「绑定群聊」。":
                rooms.Count==0?"从主面板设置群聊，或先用模拟群聊试一试。":"空名单不会启动过滤。请在「管理名单」中添加头像。";
        }
        else if(example!=null)
        {
            s.Title=example.Heading;
            s.Help=example.Detail;
        }
        else
        {
            s.Title=mirror.Checked && follow.Checked?"等待窗口恢复显示":"等待群聊回到前台";
            s.Help="已保留绑定。最小化或不可见的窗口暂停取帧。";
        }
        return s;
    }
    private void OpenHealth()
    {
        if(!CommandsReady)return;
        if(health==null || health.IsDisposed)
        {
            health=new HealthView84(HealthSnapshot,RetryFailed,factor);
            health.Show();
        }
        else
        {
            if(health.WindowState==FormWindowState.Minimized)health.WindowState=FormWindowState.Normal;
            health.Activate();
        }
    }
}
