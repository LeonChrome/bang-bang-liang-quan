using System;
using System.Drawing;
using System.Collections.Generic;

internal sealed partial class Quiet
{
    internal static void RunRuntime85(IntPtr a,IntPtr b)
    {
        foreach(Mood mode in new[]{Mood.Quiet,Mood.Dim,Mood.Hide})
        using(var app=new Quiet())
        {
            var feeds=new Dictionary<IntPtr,TestFeed>();
            app.foregroundWindow=delegate{return a;};
            int opens=0;
            app.openFrames=delegate(IntPtr h,bool border)
            {
                Expect(h==a || h==b,"only synthetic 85 feeds");
                var src=new TestFeed();if(h==a)src.Second();
                opens++;return feeds[h]=src;
            };
            Action tick=delegate{app.Tick(null,EventArgs.Empty);};
            try
            {
                var mock=new TestFeed();
                var one=mock.Registration(1,a);var two=mock.Registration(2,b);
                Avatar A=one.Members[0],B=mock.Second();one.Members.Add(B);
                var before=(byte[])A.Pixels.Clone();
                app.rooms.Add(one);app.rooms.Add(two);
                app.SetMood(mode);app.ApplyListChanges();
                var s=app.sessions[a];var other=app.sessions[b];
                int raw=Color.FromArgb(170,84,37).ToArgb();
                Expect(app.ListStatus(one).StartsWith("匹配") && s.TestPixel(60,69)!=raw,"initial status");
                A.PassUntil=Pass85.Until(5);app.UpdatePasses();
                Expect(app.passes==1 && one.ActiveMembers.Count==1 && one.ActiveMembers[0]==B,"pass eligibility");
                Expect(s.Displaying && s.TestPixel(60,27)==raw && s.TestPixel(60,69)!=raw,"static single pass "+mode);
                Expect(opens==2 && s.Count==1 && PixelBytes.Equal(A.Pixels,before),"do not wipe exempt pixels");
                if(mode!=Mood.Quiet)Expect(s.TestStage.Hits.Count==1 && s.TestStage.Hits[0].Target==B,"actor drift");
                one.PassUntil=Pass85.Until(0);app.UpdatePasses();
                Expect(!app.sessions.ContainsKey(a) && feeds[a].disposed && app.sessions[b]==other && other.Displaying,"isolate fully exempt window");
                Expect(app.ListStatus(one)=="已放行" && app.HealthSnapshot().Lists.Contains("放行"),"pass diagnostic");
                var saved=ListArchive.Decode(ListArchive.Encode(app.rooms));
                try
                {
                    Expect(saved[0].Members.Count==2 && saved[0].PassUntil==0 && saved[0].Members[0].PassUntil==0 &&
                        saved[0].Owner==IntPtr.Zero,"passes must never survive restart");
                }
                finally{foreach(var copy in saved)copy.Dispose();}
                using(var moved=new Room(3,"DPI"))
                {
                    AvatarLibrary.BindMembers(one,moved,new Rectangle(14,18,36,36));
                    Expect(moved.PassUntil==one.PassUntil && moved.Members[0].PassUntil==A.PassUntil &&
                        moved.Members[0].W==36,"rebinding must retain live passes");
                }
                one.PassUntil=0;app.UpdatePasses();s=app.sessions[a];
                Expect(s.TestPixel(60,27)==raw && s.TestPixel(60,69)!=raw && opens==3,"independent pass lifetimes");
                A.PassUntil=1;app.nextPassAt=0;tick();
                Expect(!app.HasPasses && s.TestPixel(60,27)!=raw && s.TestPixel(60,69)!=raw && opens==3,"pass expiry static repaint");
                B.PassUntil=Pass85.Until(5);app.UpdatePasses();
                Expect(s.TestPixel(60,27)!=raw && s.TestPixel(60,69)==raw,"second exemption");
                app.PauseFor(0);app.RestorePasses();app.State("setting","updated");
                Expect(app.sessions.Count==0 && app.paused && app.state.Text=="已暂停" && !app.HasPasses,"pass cleared during pause");
                app.Toggle();
                int stable=opens;
                for(int n=0;n<160;n++)
                {
                    var who=(n&1)==0?A:B;who.PassUntil=Pass85.Until(15);app.UpdatePasses();
                    app.RestorePasses();
                }
                Expect(stable==opens && PixelBytes.Equal(A.Pixels,before) && app.sessions[a].Displaying,"exemption churn");
            }
            finally{app.Forget();}
        }
        Console.WriteLine("PASS 3 modes, static individual / group passes, expiry, no archive leakage, DPI rebind, 480 pass/restore cycles");
        CheckLifecycle85(a,b);
        CheckBinding85(a);
    }
    private static void CheckLifecycle85(IntPtr a,IntPtr b)
    {
        using(var app=new Quiet())
        {
            var feeds=new Dictionary<IntPtr,TestFeed>();
            var hide=new Dictionary<IntPtr,bool>();
            app.foregroundWindow=delegate{return a;};
            int opens=0;
            app.openFrames=delegate(IntPtr h,bool border)
            {
                Expect(h==a || h==b,"lifecycle only synthetic");
                hide[h]=border;opens++;return feeds[h]=new TestFeed();
            };
            Action tick=delegate{app.Tick(null,EventArgs.Empty);};
            try
            {
                var mock=new TestFeed();app.rooms.Add(mock.Registration(1,a));app.rooms.Add(mock.Registration(2,b));
                app.noBorder=true;app.ApplyListChanges();
                var old=feeds[a];feeds[b].reject=true;tick();tick();
                Expect(!app.noBorder && old.disposed && !hide[a] && !hide[b] && opens==4,"per-window border correction");
                app.OnSystemChange(SessionChange,7);app.OnSystemChange(PowerChange,4);tick();
                Expect(app.sessions.Count==0 && feeds[a].disposed && feeds[b].disposed && !app.CommandsReady,"system suspend must release");
                app.OnSystemChange(PowerChange,18);app.OnSystemChange(PowerChange,7);tick();
                Expect(app.RestRequired && opens==4 && app.HealthSnapshot().Title=="系统暂停中","sleep resume while locked");
                app.OnSystemChange(SessionChange,8);app.OnSystemChange(SessionChange,8);
                Expect(!app.RestRequired && app.sessions[a].Displaying && opens==6,"resume once after unlock");
                app.PauseFor(0);app.OnSystemChange(SessionChange,7);app.OnSystemChange(SessionChange,8);
                Expect(app.paused && app.sessions.Count==0 && opens==6,"unlock overrides user pause");
                app.Toggle();feeds[a].duringRead=delegate{app.OnSystemChange(PowerChange,4);};tick();
                Expect(app.RestRequired && app.sessions.Count==0 && opens==8,"reentrant suspend");
                app.rooms[0].WindowId=0;app.OnSystemChange(PowerChange,18);
                Expect(app.rooms[0].Owner==IntPtr.Zero && !app.sessions.ContainsKey(a) && app.sessions[b].Displaying,"stale window after resume");
            }
            finally{app.Forget();}
        }
        Console.WriteLine("PASS synthetic lock/sleep overlap, manual pause, reentrant suspend, stale handle and two-window border fallback");
    }
    private static void CheckBinding85(IntPtr handle)
    {
        using(var app=new Quiet())
        using(var img=new Bitmap(200,140))
        {
            var mock=new TestFeed();
            var bound=mock.Registration(1,handle);app.rooms.Add(bound);
            try
            {
                using(var g=Graphics.FromImage(img))
                {
                    g.Clear(Color.WhiteSmoke);g.FillRectangle(Brushes.Black,14,6,22,2);g.FillRectangle(Brushes.Black,22,6,2,10);
                }
                Expect(app.CheckBindingFrame(bound,handle,bound.Dpi,img)==null,"refresh same room");
                bool refused=false;
                try{app.CheckBindingFrame(null,handle,bound.Dpi,img);}catch(InvalidOperationException){refused=true;}
                Expect(refused,"a changed preview may not duplicate a binding");
                app.RemoveMember(bound,bound.Members[0]);
                using(var pending=new Room(2,"pending"))
                {
                    Expect(app.CheckBindingFrame(pending,handle,bound.Dpi,img)==bound,"confirm empty title");
                    using(var g=Graphics.FromImage(img))g.Clear(Color.WhiteSmoke);
                    Expect(app.CheckBindingFrame(pending,handle,bound.Dpi,img)==null,"changed title may not evict previous one");
                }
                app.RemoveMember(bound,null);
                var first=mock.Registration(3,handle);first.Owner=IntPtr.Zero;
                app.rooms.Add(first);app.UpdateActions();
                Expect(app.add.Enabled && app.add.Text=="绑定群聊","one unbound list shortcut");
                app.rooms.Add(new Room(4,"empty"));app.UpdateActions();
                Expect(app.add.Enabled && app.add.Text=="选择绑定","multiple lists must stay explicit");
                first.Owner=handle;app.UpdateActions();
                Expect(app.add.Enabled && app.add.Text=="添加头像","linked has add action");
            }
            finally{app.Forget();}
        }
        Console.WriteLine("PASS frozen preview revalidation and vacant list protection");
    }
}
