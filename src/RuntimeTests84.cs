using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Drawing;

internal sealed partial class Quiet
{
    internal static bool LongTest84;
    [DllImport("user32.dll")]private static extern int GetGuiResources(IntPtr currentProcess,int flags);
    private static void CheckPreferencePanel84()
    {
        string path=Path.Combine(Path.GetTempPath(),"lp84-"+Guid.NewGuid().ToString("N")+".qvp");
        try
        {
            using(var app=new Quiet())
            {
                app.InitializeDisplay(Preferences84.Load(path));
                app.follow.Checked=false;app.SetMood(Mood.Dim);
                Expect(!File.Exists(path),"preference write without opt-in");
                app.saveDisplay.Checked=true;
                app.SetMood(Mood.Hide);
            }
            using(var app=new Quiet())
            {
                app.InitializeDisplay(Preferences84.Load(path));
                Expect(!app.follow.Checked && app.mirror.Checked && app.effect==Mood.Hide && !app.ShowSound &&
                    !app.noBorder && !app.remember.Checked && !app.startup.Checked,"restored extra settings");
                app.mirror.Checked=false;
            }
            using(var app=new Quiet())
            {
                app.InitializeDisplay(Preferences84.Load(path));
                Expect(!app.mirror.Checked && app.effect==Mood.Quiet && !app.follow.Enabled,"compatibility mode persisted");
                app.saveDisplay.Checked=false;
                Expect(!File.Exists(path) && !app.mirror.Checked,"disable preferences changed current options");
            }
        }
        finally{if(File.Exists(path))File.Delete(path);}
        Console.WriteLine("PASS preference panel: opt-in, 2 restarts, mirror fallback, independent switches, delete copy");
    }
    internal static void RunRuntime84(IntPtr a,IntPtr b)
    {
        CheckPreferencePanel84();
        using(var app=new Quiet())
        using(var proc=Process.GetCurrentProcess())
        {
            var feeds=new Dictionary<IntPtr,TestFeed>();
            try
            {
                int opened=0;
                app.openFrames=delegate(IntPtr h,bool border){
                    Expect(h==a || h==b,"only synthetic frames");
                    opened++;return feeds[h]=new TestFeed();
                };
                app.foregroundWindow=delegate{return a;};
                Action tick=delegate{app.Tick(null,EventArgs.Empty);};
                tick();Expect(app.clock.Interval==1000,"empty polling");
                var mock=new TestFeed();
                var first=mock.Registration(1,a);var second=mock.Registration(2,b);
                first.Label="SensitiveGroup";first.Members[0].Note="PRIVATE NOTE";
                app.rooms.Add(first);app.rooms.Add(second);
                app.ApplyListChanges();
                var s=app.sessions[a];var other=app.sessions[b];
                Expect(s.Displaying && other.Displaying && app.metrics.Frames==2,"static frame count");
                long now=app.elapsed.ElapsedMilliseconds;
                s.Refresh(now+900);
                Expect(s.Interval==40 && s.Displaying && app.metrics.Frames==2,"static idle throttle");
                feeds[a].newFrame=true;s.Refresh(now+915);
                Expect(s.Interval==16 && app.metrics.Frames==3,"active sample");
                app.requestingBorder=true;app.UpdateActions();
                feeds[b].newFrame=true;tick();
                Expect(app.metrics.Frames==4 && !app.manage.Enabled && !app.add.Enabled,"border wait interrupted capture");
                app.requestingBorder=false;app.UpdateActions();
                app.testDraw=delegate(IntPtr h){if(h==a)throw new IOException("NO-LOG-CONTENT");};
                feeds[a].newFrame=true;tick();
                Expect(s.Error && app.metrics.Failures==1 && other.Displaying,"isolated presentation failure");
                tick();
                Expect(s.Error && s.RetryAt>0 && !s.Displaying && other.Displaying && app.metrics.Failures==2,"backoff after repeated failure");
                int before=opened;
                for(int i=0;i<30;i++)s.Refresh(s.RetryAt-1);
                Expect(opened==before,"retry storm");
                string report=app.HealthSnapshot().Plain();
                Expect(app.HealthSnapshot().CanRetry && !report.Contains(first.Label) && !report.Contains(first.Members[0].Note) &&
                       !report.Contains("NO-LOG-CONTENT") && report.Contains("图层合成"),"diagnostic disclosure or missing stage");
                for(int i=0;i<7;i++)
                {
                    long retry=s.RetryAt;s.Refresh(retry);
                    Expect(s.RetryAt>retry && s.RetryAt-retry<=30000 && s.Error,"bounded retry");
                }
                app.testDraw=null;app.RetryFailed();
                Expect(s.Displaying && !s.Error && app.metrics.Recovered==1 && app.sessions[b]==other &&
                    other.Displaying && !s.Heading.Contains("恢复") && !app.HealthSnapshot().CanRetry,"manual recovery & stale heading");
                // After one more transient failure, leave the band count unchanged.
                app.testDraw=delegate(IntPtr h){if(h==a)throw new IOException();};
                feeds[a].newFrame=true;tick();app.testDraw=null;tick();
                Expect(!s.Error && s.Displaying && s.Heading.Contains("已遮挡") && app.metrics.Recovered==2,"single retry status");
                app.PauseFor(5);tick();
                Expect(app.paused && app.sessions.Count==0 && app.pauseUntil>0 && app.clock.Interval==500,"timed pause did not detach");
                app.PauseFor(0);tick();Expect(app.paused && app.pauseUntil==0 && app.clock.Interval==1000,"manual override");
                app.Toggle();Expect(app.sessions.Count==2 && !app.paused,"manual immediate resume");
                app.PauseFor(15);app.pauseUntil=1;tick();
                Expect(!app.paused && app.pauseUntil==0 && app.sessions.Count==2 && app.sessions[b].Displaying,"expiry");
                Console.WriteLine("PASS timed pause, foreground recovery, draw faults, backoff & early retry, privacy and idle scheduling");
                // Only the two offscreen synthetic message sources can run here. An
                // accelerated endurance test exercises teardown and re-creation too.
                for(int i=0;i<5;i++){app.Toggle();app.Toggle();}
                int gdi=GetGuiResources(proc.Handle,0),user=GetGuiResources(proc.Handle,1);
                var sw=Stopwatch.StartNew();
                long start=app.metrics.Frames;
                int cycles=LongTest84?32000:1600;
                for(int n=0;n<cycles;n++)
                {
                    if(n%32==0){app.Toggle();app.Toggle();}
                    if(n%100==0)app.SetMood((Mood)((n/100)%3));
                    feeds[a].newFrame=feeds[b].newFrame=true;
                    tick();
                    Expect(app.sessions.Count==2 && app.sessions[a].Displaying && app.sessions[b].Displaying,"lost target "+n);
                }
                int dg=GetGuiResources(proc.Handle,0)-gdi,du=GetGuiResources(proc.Handle,1)-user;
                Console.WriteLine("Two windows, "+(cycles/32)+" pause cycles, "+(cycles/100)+" mode selections, "+(app.metrics.Frames-start)+" fresh frames in "+sw.ElapsedMilliseconds+" ms; GDI delta "+dg+", USER delta "+du);
                Expect(dg<=12 && du<=6 && app.metrics.Frames-start>=2*cycles,"resource or delivery regression");
                app.PauseFor(60);app.Forget();tick();
                Expect(!app.paused && app.pauseUntil==0 && app.sessions.Count==0,"clear cancels pending auto-resume");
            }
            finally{app.Forget();}
        }
    }
}
