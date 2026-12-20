using System;
using System.Drawing;
using System.Collections.Generic;
using System.IO;

internal sealed partial class Manage
{
    internal bool RemoveForTest(Room room,Avatar item)
    {
        if(SelectedRoom!=room || !right.Items.Contains(item))return false;
        right.SelectedItem=item;DeleteSelection(false);
        return !right.Items.Contains(item) && SelectedRoom==room;
    }
    internal Avatar Suggested {get{return SelectedAvatar;}}
    internal bool SaveFailed {get{return failedSave;}}
}

internal sealed partial class Quiet
{
    // 只对 /layers 的两个离屏测试窗口运行，输入是内存像素，禁止创建真实捕获。
    private sealed class TestFeed : IWindowFrames
    {
        public Action FrameReady {get;set;}
        internal bool reject;
        public bool BorderRejected {get{return reject;}}
        internal bool disposed,newFrame=true;
        internal Action duringRead;
        internal readonly byte[] frame=new byte[200*140*4];
        internal static readonly Rectangle Title=new Rectangle(10,2,40,18);
        internal static readonly Rectangle RegionBox=new Rectangle(1,23,198,104);
        internal static readonly Rectangle IconBox=new Rectangle(10,17,24,24);
        internal TestFeed(){Render(true,true);}
        internal Avatar Second()
        {
            const int y=82;
            var random=new Random(11);
            for(int row=y;row<y+24;row++)
            for(int col=11;col<35;col++)
            {
                if(col>=15 && col<31)continue;
                int i=4*(row*200+col);
                for(int c=0;c<3;c++)frame[i+c]=(byte)random.Next(15,215);
            }
            for(int row=90;row<97;row++)
            for(int col=53;col<92;col++)
            {
                int i=4*(row*200+col);
                frame[i]=37;frame[i+1]=84;frame[i+2]=170;
                Buffer.BlockCopy(frame,i,frame,i-4*200*42,4);
            }
            newFrame=true;
            return new Avatar{W=24,H=24,X=10,Y=59,Pixels=Part(new Rectangle(11,y,24,24))};
        }
        internal void Render(bool known,bool match)
        {
            using(var b=new Bitmap(200,140))
            {
                using(var g=Graphics.FromImage(b))
                {
                    g.Clear(Color.WhiteSmoke);
                    if(known)
                    {
                        g.FillRectangle(Brushes.Black,14,6,22,2);
                        g.FillRectangle(Brushes.Black,22,6,2,10);
                    }
                    g.FillRectangle(match?Brushes.SteelBlue:Brushes.Red,11,40,24,24);
                    g.FillRectangle(Brushes.Gold,17,49,9,12);
                }
                Strip.Read(b,new Rectangle(Point.Empty,b.Size),frame);
            }
            newFrame=true;
        }
        public bool TryRead(out byte[] p,out int w,out int h)
        {
            if(disposed)throw new InvalidOperationException();
            w=200;h=140;p=frame;bool has=newFrame;newFrame=false;
            if(duringRead!=null){var once=duringRead;duringRead=null;once();}
            return has;
        }
        public void Dispose(){disposed=true;}
        private byte[] Part(Rectangle r)
        {
            byte[] result=new byte[r.Width*r.Height*4];
            for(int y=0;y<r.Height;y++)
                Buffer.BlockCopy(frame,4*((r.Y+y)*200+r.X),result,4*y*r.Width,4*r.Width);
            return result;
        }
        internal Room Registration(int number,IntPtr handle)
        {
            var room=new Room(number,handle,Native.Dpi(handle),new Size(200,140),Title,RegionBox,Part(Title));
            room.WindowId=Native.Identity(handle);room.Marker=IconBox;
            var icon=IconBox;icon.Offset(RegionBox.Location);
            room.Members.Add(new Avatar{W=24,H=24,X=10,Y=17,Pixels=Part(icon)});
            return room;
        }
    }
    private static void Expect(bool valid,string name)
    {
        if(!valid)throw new Exception("Session check failed: "+name);
    }
    internal static void RunListTests(IntPtr a,IntPtr b,Action move)
    {
        CheckRememberedEditor();
        CheckSharedWindow(a);
        foreach(Mood mode in new[]{Mood.Quiet,Mood.Dim,Mood.Hide})
        using(var app=new Quiet())
        {
            try
            {
                var sources=new Dictionary<IntPtr,TestFeed>();
                int opened=0;
                app.foregroundWindow=delegate{return a;};
                app.openFrames=delegate(IntPtr handle,bool border)
                {
                    Expect(handle==a || handle==b,"unexpected source");
                    var src=new TestFeed();if(handle==a)src.Second();
                    opened++;return sources[handle]=src;
                };
                var mock=new TestFeed();
                var room=mock.Registration(2,a);
                var icon=mock.Second();
                room.Members.Add(icon);
                var other=mock.Registration(1,b);
                app.rooms.Add(other);app.rooms.Add(room);
                app.SetMood(mode);app.ApplyListChanges();
                var first=app.sessions[a];var second=app.sessions[b];var source=sources[a];
                var raw=Color.FromArgb(170,84,37).ToArgb();
                Expect(first.Displaying && first.TestPixel(60,69)!=raw && app.active==room,"initial masks");
                if(mode==Mood.Dim)
                {
                    first.Replay(app.elapsed.ElapsedMilliseconds);
                    first.Replay(app.elapsed.ElapsedMilliseconds);
                    Expect(first.TestStage.Star.Y==17,"replay remaining member");
                }
                int serial=first.TestStage.Serial;
                app.inControlDialog=true;
                Expect(!app.CommandsReady,"modal allows nested command");
                using(var editor=new Manage(app.rooms,app.RemoveMember,delegate{return 3;},app.ApplyListChanges,app.active))
                {
                    Expect(editor.RemoveForTest(room,icon),"remove second in active list");
                    Expect(!source.newFrame && !source.disposed && opened==2 && first.Displaying,"static frame reuse");
                    Expect(first.Count==1 && first.TestPixel(60,69)==raw,"removed pale neighbour still masked "+mode);
                    Expect(first.TestPixel(60,27)!=raw,"previous member must remain covered "+mode);
                    Expect(app.sessions[b]==second && second.Count==1 && second.Displaying,"unrelated window reset");
                    Expect(Array.TrueForAll(icon.Pixels,v=>v==0),"deleted pixels not retired");
                    if(mode!=Mood.Quiet)
                        Expect(first.TestStage.Hits.Count==1 && first.TestStage.Hits[0].Y==17,"stale animation");
                    if(mode==Mood.Dim)
                        Expect(first.TestStage.Playing && first.TestStage.Serial==serial && first.TestStage.Star.Y==17,
                            "removing someone else restarted current performance");
                    Expect(editor.RemoveForTest(room,room.Members[0]),"delete last in active list");
                    Expect(!app.sessions.ContainsKey(a) && source.disposed && app.sessions[b]==second,"empty bound list release");
                }
                app.inControlDialog=false;
                var again=mock.Second();
                room.Members.Add(again);app.ApplyListChanges();
                first=app.sessions[a];source=sources[a];
                Expect(first.Displaying && first.TestPixel(60,69)!=raw && first.TestPixel(12,25)==Color.SteelBlue.ToArgb(),
                    "empty list repopulated, only second matched");
                var dup=AvatarLibrary.Fit(again,room.Marker);
                for(int i=0;i<dup.Pixels.Length;i+=4)dup.Pixels[i]++;
                Expect(!AvatarLibrary.AddUnique(room,dup) && room.Members.Count==1,"nearly identical duplicate");
                // Legacy archives could hold two samples of the same avatar.
                dup=AvatarLibrary.Fit(again,room.Marker);room.Members.Add(dup);app.ApplyListChanges();
                using(var editor=new Manage(app.rooms,app.RemoveMember,delegate{return 3;},app.ApplyListChanges,room))
                {
                    Expect(editor.RemoveForTest(room,dup) && editor.Suggested==again,"warn about existing duplicate");
                }
                source.Render(true,false);source.Second();source.duringRead=move;
                app.Tick(null,EventArgs.Empty);
                Expect(first.Displaying && first.TestPixel(12,25)==Color.Red.ToArgb(),"translation lost a static frame");
                if(mode==Mood.Quiet)app.SetMood(Mood.Hide);
                Expect(first.CanReplay,"last frame is replayable after movement");
                source.Render(true,false);app.Tick(null,EventArgs.Empty);
                app.ReplayCow();
                Expect(!first.CanReplay && second.TestStage.Star!=null,"fallback to remaining target");
                app.Toggle();
                app.RemoveMember(room,again);app.ApplyListChanges();
                Expect(app.paused && app.sessions.Count==0 && app.pause.Enabled,"edit while paused");
                var draft=new Room(3,"测试");app.rooms.Add(draft);
                var replacement=mock.Registration(3,a);
                app.ReplaceBinding(draft,replacement,room);app.ApplyListChanges();
                Expect(room.Owner==IntPtr.Zero && app.paused && app.sessions.Count==0,"vacant rebind and pause");
                app.Toggle();app.Tick(null,EventArgs.Empty);
                Expect(app.sessions.Count==2 && app.sessions[a].Active==replacement,"resumed with new binding");
                app.RemoveMember(replacement,null);app.ApplyListChanges();
                Expect(app.sessions.Count==1 && app.sessions[b].Active==other,"whole list delete");
                app.RemoveMember(other,null);app.ApplyListChanges();
                Expect(app.sessions.Count==0 && !app.pause.Enabled && !app.add.Enabled,"only unbound drafts");
            }
            finally{app.Forget();}
        }
        Console.WriteLine("PASS all three modes: management deletion on static frame, pale neighbour released, last member, re-add, duplicates, move, replay, pause, rebind and whole list removal");
    }
    private static void CheckSharedWindow(IntPtr handle)
    {
        using(var app=new Quiet())
        {
            try
            {
                var src=new TestFeed();
                var one=src.Registration(1,handle);
                // Mirror the title pixels to create a second distinct synthetic label.
                var alt=new TestFeed();
                for(int y=2;y<20;y++)for(int x=10;x<50;x++)
                    Buffer.BlockCopy(src.frame,4*(200*y+x),alt.frame,4*(200*(21-y)+x),4);
                var two=alt.Registration(2,handle);
                app.foregroundWindow=delegate{return handle;};
                int opens=0;
                app.openFrames=delegate(IntPtr h,bool border){opens++;return src;};
                app.rooms.Add(one);app.rooms.Add(two);
                app.ApplyListChanges();var s=app.sessions[handle];
                Expect(s.Active==one && s.Count==1,"first title");
                one.PassUntil=Pass85.Until(15);app.UpdatePasses();
                Expect(!s.Displaying && opens==1 && !src.disposed,"shared window: keep other groups live");
                app.RestorePasses();
                Expect(s.Displaying && s.Active==one && s.Count==1 && opens==1,"restore shared group with no new frame");
                app.RemoveMember(one,one.Members[0]);app.ApplyListChanges();
                Expect(!s.Displaying && !src.disposed && opens==1,"release on shared handle");
                Buffer.BlockCopy(alt.frame,0,src.frame,0,src.frame.Length);
                src.newFrame=true;app.Tick(null,EventArgs.Empty);
                Expect(s.Displaying && s.Active==two && s.Count==1,"switch to surviving list");
                app.RemoveMember(one,null);app.ApplyListChanges();
                Expect(s.Displaying && s.Active==two && opens==1,"delete inactive list");
                src.Render(true,true);app.Tick(null,EventArgs.Empty);
                Expect(!s.Displaying && opens==1,"deleted group must not return");
            }
            finally{app.Forget();}
        }
        Console.WriteLine("PASS static shared window: delete active member, switch to other group, delete inactive list, return");
    }
    private static void CheckRememberedEditor()
    {
        string folder=Path.Combine(Path.GetTempPath(),"lp83-ui-"+Guid.NewGuid().ToString("N"));
        string file=Path.Combine(folder,"synthetic.qvl");
        Directory.CreateDirectory(folder);
        try
        {
            using(var app=new Quiet{sandboxListFile=file})
            {
                try
                {
                    app.InitializeRemember();
                    var room=new Room(1,"demo");
                    var a=new Avatar{W=16,H=16,Pixels=new byte[1024],Note="alpha"};
                    var b=new TestFeed().Second();b.Note="beta";
                    room.Members.Add(a);room.Members.Add(b);app.rooms.Add(room);
                    app.remember.Checked=true;
                    Expect(File.Exists(file),"synthetic auto-save");
                    using(var editor=new Manage(app.rooms,app.RemoveMember,delegate{return 2;},app.ApplyListChanges,room))
                    {
                        Expect(editor.RemoveForTest(room,a) && !editor.SaveFailed,"editor save");
                        using(var read=new Quiet{sandboxListFile=file})
                        {
                            read.InitializeRemember();
                            Expect(read.rooms.Count==1 && read.rooms[0].Members.Count==1 && read.rooms[0].Members[0].Note=="beta","reload before editor closes");
                            read.Forget();
                        }
                        using(var locked=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.None))
                            Expect(editor.RemoveForTest(room,b) && editor.SaveFailed && app.rememberPending,"locked failure not surfaced");
                        app.TryFinishRemember();
                        Expect(!app.rememberPending,"retry pending save");
                    }
                }
                finally{app.Forget();}
            }
            using(var read=new Quiet{sandboxListFile=file})
            {
                read.InitializeRemember();
                Expect(read.rooms.Count==1 && read.rooms[0].Members.Count==0 && read.remember.Checked,"no resurrection after retry");
                read.Forget();read.RememberChanges();read.remember.Checked=false;
                Expect(!File.Exists(file),"disable empty remember");
            }
        }
        finally{File.Delete(file);Directory.Delete(folder);}
        Console.WriteLine("PASS isolated management auto-save, reload while editor open, locked failure notice, retry, restart and disable");
    }
    internal static void RunSchedulerTests(IntPtr a,IntPtr b,IntPtr other,Action<bool> setAVisible)
    {
        using(var app=new Quiet())
        {
            try
            {
                var sources=new Dictionary<IntPtr,TestFeed>();
                int opened=0;IntPtr front=a;
                app.foregroundWindow=delegate{return front;};
                app.openFrames=delegate(IntPtr target,bool border)
                {
                    Expect(target==a || target==b,"unexpected capture");
                    opened++;return sources[target]=new TestFeed();
                };
                var mock=new TestFeed();
                app.rooms.Add(mock.Registration(1,a));
                app.rooms.Add(mock.Registration(2,b));
                Action step=delegate{app.Tick(null,EventArgs.Empty);};
                step();
                Expect(app.sessions.Count==2 && opened==2,"two bound targets");
                var first=app.sessions[a];var second=app.sessions[b];
                Expect(first.Displaying && second.Displaying && first.Count==1 && second.Count==1,"initial masks");
                Expect(app.Handle!=IntPtr.Zero && !app.Visible,"hidden test message queue");
                var source=sources[a];
                source.duringRead=delegate{
                    source.Render(true,false);
                    for(int j=0;j<20;j++)source.FrameReady();
                };
                source.FrameReady();
                System.Windows.Forms.Application.DoEvents();
                Expect(!source.newFrame && first.Count==0 && app.postPending==0,"last frame during update delivered without timer");
                source.Render(true,true);step();
                Console.WriteLine("PASS final frame notification during draw, 20 notices coalesced, no timer fallback");
                int quiet=first.TestPixel(160,80);
                app.SetMood(Mood.Dim);
                Expect(first.Displaying && second.Displaying && first.TestStage.Mode==Mood.Dim && second.TestStage.Mode==Mood.Dim &&
                    first.TestStage.Star!=null && second.TestStage.Star==null && opened==2,"static mode update and focus");
                Expect(first.TestPixel(160,80)==quiet,"preserve background");
                long now=app.elapsed.ElapsedMilliseconds;
                first.Refresh(now+1040);
                Expect(first.Displaying && first.TestStage.Time>=920 && first.TestStage.Star!=null,"animated static DIB");
                first.Refresh(now+CowStage.Duration+320);
                Expect(first.TestStage.Star==null && first.TestPixel(22,25)!=quiet,"resting grave");
                app.ReplayCow();step();
                Expect(first.TestStage.Star!=null && second.TestStage.Star==null,"manual replay foreground");
                app.SetMood(Mood.Hide);
                Expect(first.Displaying && second.Displaying && first.TestPixel(160,80)==CowStage.Ground(quiet,Mood.Hide),"opaque after switch");
                app.SetMood(Mood.Quiet);
                Expect(first.TestStage.Star==null && first.TestPixel(160,80)==quiet && opened==2,"no new session on mode changes");
                Console.WriteLine("PASS cow mode changes, inactive view, DIB animation without capture frames, replay and restoration");
                app.SetMood(Mood.Hide);
                front=other;
                for(int i=0;i<90;i++)step();
                Expect(first.Displaying && second.Displaying && opened==2,"unrelated foreground, static frames");
                sources[a].Render(true,false);step();
                Expect(first.Displaying && first.Count==0 && second.Count==1,"independent background updates");
                Expect(first.TestStage.Hits.Count==0 && first.TestStage.Star==null && first.TestPixel(160,80)==quiet,"no leftover effects");
                app.SetMood(Mood.Quiet);
                sources[a].Render(false,true);step();
                Expect(!first.Displaying && second.Displaying,"unknown title released only A");
                sources[a].Render(true,true);step();
                Expect(first.Displaying && first.Count==1 && opened==2,"title returns");
                var prior=sources[a];
                setAVisible(false);step();
                Expect(!app.sessions.ContainsKey(a) && prior.disposed && second.Displaying,"hidden target");
                setAVisible(true);step();
                Expect(app.sessions[a].Displaying && opened==3,"restore");
                app.follow.Checked=false;step();
                Expect(app.sessions.Count==0,"foreground-only opted in");
                front=b;step();
                Expect(app.sessions.Count==1 && app.sessions[b].Displaying,"foreground only B");
                app.follow.Checked=true;step();
                Expect(app.sessions.Count==2,"background opt-in");
                app.rooms[0].WindowId=1;step();
                Expect(app.rooms[0].Owner==IntPtr.Zero && app.sessions.Count==1 && app.sessions[b].Displaying,"identity change");
                app.Toggle();step();
                Expect(sources[a].disposed && sources[b].disposed && app.sessions.Count==0,"pause clears all");
                Console.WriteLine("PASS two-window scheduler: focus loss, background frames, independent titles, hide, restore, foreground mode, identity, pause");
            }
            finally{app.Forget();}
        }
    }
}
