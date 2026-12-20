using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

internal sealed partial class Quiet
{
    // 调度与 UI 共享同一线程。每个窗口保留独立的帧、匹配缓存和遮罩。
    private readonly Dictionary<IntPtr,WindowSession> sessions=new Dictionary<IntPtr,WindowSession>();
    private readonly List<IntPtr> pending=new List<IntPtr>();
    private readonly HashSet<IntPtr> wanted=new HashSet<IntPtr>();
    private Func<IntPtr,bool,IWindowFrames> openFrames=(h,b)=>new WindowFrames(h,b);
    private Func<IntPtr> foregroundWindow=Native.GetForegroundWindow;
    private int postPending;
    private IntPtr panelHandle;
    private const int FrameNotice=0x8000+0x511;
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="PostMessageW")]
    private static extern bool NotifyPanel(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Interlocked.Exchange(ref panelHandle,Handle);TryListen();
        if(hotkeysStarted && !exiting)RegisterShortcuts(Handle);
    }
    protected override void OnHandleDestroyed(EventArgs e)
    {
        ReleaseShortcuts();StopListening();Interlocked.Exchange(ref panelHandle,IntPtr.Zero);
        Interlocked.Exchange(ref postPending,0);
        base.OnHandleDestroyed(e);
    }
    private string lastHeading,lastDetail;
    private void Speed(int ms){if(clock.Interval!=ms)clock.Interval=ms;}
    private void FrameArrived()
    {
        // 始终只通知自己的消息循环，至多有一条待取通知。只读取各窗口最新帧。
        IntPtr panel=Interlocked.CompareExchange(ref panelHandle,IntPtr.Zero,IntPtr.Zero);
        if(panel==IntPtr.Zero || exiting || Interlocked.Exchange(ref postPending,1)!=0)return;
        if(!NotifyPanel(panel,FrameNotice,IntPtr.Zero,IntPtr.Zero))Interlocked.Exchange(ref postPending,0);
    }
    private void ReceiveFrame()
    {
        // 先允许下一帧排队。旧做法在 Tick 返回时才解锁，绘制期间到达的末帧会多等一次轮询。
        Interlocked.Exchange(ref postPending,0);
        if(!exiting && sessions.Count!=0)Tick(null,EventArgs.Empty);
    }
    private void RefreshMood()
    {
        // 沿用当前捕获会话。模式在下一次 tick 直接作用于同一帧，不撤下图层。
        if(!exiting && sessions.Count>0)Tick(null,EventArgs.Empty);
    }
    private void ReplayCow()
    {
        if(effect==Mood.Quiet || paused || selecting || busy || exiting)return;
        var foreground=foregroundWindow();
        WindowSession chosen;
        if(!sessions.TryGetValue(foreground,out chosen) || !chosen.CanReplay || !chosen.Current(rooms))
        {
            chosen=null;
            foreach(var s in sessions.Values)
                if(s.CanReplay && s.Current(rooms) && (chosen==null || s.Active==active))chosen=s;
        }
        if(chosen!=null)chosen.Replay(elapsed.ElapsedMilliseconds);
    }
    private void Detach()
    {
        foreach(var session in sessions.Values)session.Dispose();
        sessions.Clear();active=null;lastHeading=lastDetail=null;
    }
    private void Report(string heading,string detail)
    {
        if(heading==lastHeading && detail==lastDetail && state.Text==heading && note.Text==detail)return;
        lastHeading=heading;lastDetail=detail;
        State(heading,detail);
    }
    private void Tick(object sender,EventArgs e)
    {
        if(exiting || selecting || busy)return;
        if(listenSession && listening==IntPtr.Zero)TryListen();
        long check=Pass85.Now;
        if(check>=nextPassAt)
        {
            RecountPasses(check);RefreshCounts();UpdateActions();TrayState();
        }
        if(RestRequired){Speed(1000);return;}
        if(paused && pauseUntil>0 && elapsed.ElapsedMilliseconds>=pauseUntil)EndPause();
        if(paused || rooms.Count==0)
        {
            if(sessions.Count!=0)Detach();
            Speed(paused && pauseUntil>0?500:1000);return;
        }
        busy=true;
        try
        {
            long now=elapsed.ElapsedMilliseconds;
            if(!rooms.Exists(r=>r.Owner!=IntPtr.Zero))
            {
                if(sessions.Count!=0)Detach();
                Speed(1000);return;
            }
            IntPtr foreground=foregroundWindow();
            bool background=mirror.Checked && follow.Checked;
            wanted.Clear();pending.Clear();
            bool closed=false,hasOwners=false;
            foreach(var room in rooms)
            {
                IntPtr id=room.Owner;
                if(id==IntPtr.Zero)continue;
                if(!Native.IsWindow(id) || room.WindowId==0 || Native.Identity(id)!=room.WindowId)
                {
                    room.Owner=IntPtr.Zero;closed=true;continue;
                }
                if(room.ActiveMembers.Count==0)continue;
                hasOwners=true;
                if((background || id==foreground) && Native.Displayable(id))wanted.Add(id);
            }
            if(closed)UpdateActions();
            foreach(var pair in sessions)
                if(!wanted.Contains(pair.Key) || !pair.Value.SyncLists(rooms))pending.Add(pair.Key);
            foreach(var key in pending){sessions[key].Dispose();sessions.Remove(key);}
            if(wanted.Count==0)
            {
                active=null;Speed(hasOwners?65:500);
                if(closed)Report("已保留关闭窗口的名单","在「管理名单」里点「绑定群聊」即可恢复。");
                else if(hasOwners)Report(background?"等待窗口恢复显示":"等待群聊回到前台","名单仍然保留，窗口恢复后自动继续。");
                else if(rooms.Exists(r=>r.Owner!=IntPtr.Zero && r.Members.Count>0))Report("已绑定的头像均已放行","从「管理名单」或托盘可提前结束放行。");
                else if(rooms.Exists(r=>r.Owner!=IntPtr.Zero))Report("已绑定，暂无过滤对象","可添加头像，空名单不会遮挡消息。");
                else TrayState();
                return;
            }
            WindowSession focus=null,first=null;
            int displays=0,total=0,delay=500,errors=0;
            foreach(var h in wanted)
            {
                WindowSession session;
                if(!sessions.TryGetValue(h,out session))
                {
                    session=new WindowSession(this,h);
                    sessions.Add(h,session);
                }
                session.Refresh(now);
                delay=Math.Min(delay,session.Interval);
                if(first==null || session.Error)first=session;
                if(session.Error)errors++;
                if(session.Displaying)
                {
                    displays++;total+=Math.Max(0,session.Count);
                    if(focus==null || h==foreground || (focus.Target!=foreground && session.Active==active))focus=session;
                }
            }
            Speed(delay);
            active=focus==null?null:focus.Active;
            if(errors>0 && first!=null && first.Error && displays<=1 && (focus==null || focus.Error))
                Report(first.Heading,first.Detail);
            else if(displays>1)
                Report(displays+" 个窗口   ·   "+(effect==Mood.Dim?"已灰显 ":"已遮挡 ")+total+" 段",errors==0?"每个遮罩只跟随对应窗口，切换焦点后继续。":errors+" 个窗口正在恢复。");
            else if(focus!=null)
                Report(focus.Heading,errors!=0?errors+" 个窗口正在恢复。":
                    focus.Target!=foreground?"图层跟随已绑定窗口，其他应用可正常覆盖。":Hint);
            else if(first!=null)Report(first.Heading,first.Detail);
        }
        finally{busy=false;if(restPending && !exiting)ApplySystemChange();}
    }

    private sealed class WindowSession : IDisposable
    {
        private readonly Quiet app;
        private readonly List<Room> assigned=new List<Room>();
        private readonly List<Avatar> registered=new List<Avatar>();
        private readonly IntPtr observing;
        private readonly ulong identity;
        private readonly GroupLocator headers=new GroupLocator();
        private readonly FrameFilter filter=new FrameFilter();
        private readonly CowStage stage=new CowStage();
        // 仅借用 IWindowFrames 已锁定的那一帧。在下一次成功读取或释放前撤销引用。
        private byte[] borrowed;
        private List<Band> savedBands;
        private int savedStride,savedHeight;
        private Rectangle savedCrop;
#if CHECKLAYERS
        internal CowStage TestStage {get{return stage;}}
        internal int TestPixel(int x,int y){return layer.TestPixel(x,y);}
#endif
        internal bool CanReplay
        {
            get{return Displaying && awaitingSince<0 && borrowed!=null && stage.Mode==app.effect && stage.CanReplay;}
        }
        internal bool Replay(long now)
        {
            if(!CanReplay || !stage.Replay(now))return false;
            // 下个 tick 从相同的画面开始。动画时钟和新帧互相独立。
            replayPending=true;return true;
        }
        private bool replayPending;
        private void CancelStage(bool reset=true)
        {
            borrowed=null;savedBands=null;replayPending=false;if(reset){PressSound.Stop(stage);stage.Reset();}
        }
        private Room active;
        private Size layout;
        private int dots;
        private Rectangle area;
        private Strip left,right;
        private Layer layer;
        private IWindowFrames capture;
        private bool gotFrame,covered,captureHidden;
        private long captureStart,lastMotion,retryAt;
        private Point priorPosition;
        private string stepName="初始化";
        internal long RetryAt {get{return retryAt;}}
        internal void RetryNow(){if(Error)retryAt=0;}
        private void Success()
        {
            if(attempts>0)app.metrics.Recovered++;
            attempts=0;retryAt=0;
        }
        private int priorCount=-1,attempts;
        internal IntPtr Target {get{return observing;}}
        internal int Count {get{return priorCount;}}
        internal Room Active {get{return active;}}
        internal bool Displaying {get{return active!=null && (priorCount==0 && !app.mirror.Checked || covered && layer!=null && layer.Visible);}}
        internal bool Error {get{return attempts>0;}}
        internal string Heading {get;private set;}
        internal string StatusLabel
        {
            get
            {
                if(!headers.Ready || awaitingSince>=0)return "等待尺寸";
                if(headers.Ambiguous)return "群名不唯一";
                if(!gotFrame && app.mirror.Checked)return "连接中";
                if(Heading=="等待窗口拉宽")return "窗口过窄";
                return "等待切群";
            }
        }
        internal string Detail {get;private set;}
        internal int Interval {get;private set;}
        internal WindowSession(Quiet owner,IntPtr h)
        {
            app=owner;observing=h;
            foreach(var r in owner.rooms)if(r.Owner==h && r.Members.Count>0)
            {
                identity=r.WindowId;assigned.Add(r);registered.AddRange(r.ActiveMembers);
            }
            Interval=32;State("正在匹配群名",Hint);
        }
        internal bool Current(List<Room> source)
        {
            int i=0,j=0;
            foreach(var r in source)if(r.Owner==observing && r.Members.Count>0)
            {
                if(i>=assigned.Count || assigned[i++]!=r || r.WindowId!=identity)return false;
                foreach(var a in r.ActiveMembers)if(j>=registered.Count || registered[j++]!=a)return false;
            }
            return i==assigned.Count && j==registered.Count;
        }
        // 只在这个窗口的名单变动时更新。静止窗口不会一直产生帧，立即用仍由
        // 当前会话持有的原始画面重新匹配，不能沿用旧遮罩、旧行指纹或已删除角色。
        internal bool SyncLists(List<Room> source)
        {
            if(Current(source))return true;
            if(!app.mirror.Checked || borrowed==null || awaitingSince>=0 || attempts!=0 ||
               !gotFrame || capture==null || !Eligible() ||
               Native.Client(observing).Size!=layout || Native.Dpi(observing)!=dots)return false;
            try
            {
                var frame=borrowed;
                assigned.Clear();registered.Clear();
                foreach(var r in source)if(r.Owner==observing && r.Members.Count>0)
                {
                    if(r.WindowId!=identity)return false;
                    assigned.Add(r);registered.AddRange(r.ActiveMembers);
                }
                if(assigned.Count==0)return false;
                headers.Reset(assigned,observing,layout,dots);
                if(!headers.Ready)return false;
                if(!assigned.Contains(active))FreeSampling();
                else if(!SameActiveSamples())
                {
                    // 编辑其他成员时保留正在表演的原成员与时间轴。重新匹配后
                    // 仍须由 CowStage 的正文特征校验来确认是同一条消息。
                    int star=stage.Star==null?-1:samples.IndexOf(stage.Star.Target);
                    bool keep=star>=0 && star<activeSamples.Count && active.ActiveMembers.Contains(activeSamples[star]);
                    Room previous=active;
                    FreeSampling(!keep);
                    if(keep)active=previous;
                }
                borrowed=frame;recheck=true;
                return true;
            }
            catch(Exception){return false;}
        }
        private readonly List<Avatar> activeSamples=new List<Avatar>();
        private bool recheck;
        private bool SameActiveSamples()
        {
            if(activeSamples.Count!=active.ActiveMembers.Count)return false;
            for(int i=0;i<activeSamples.Count;i++)if(activeSamples[i]!=active.ActiveMembers[i])return false;
            return true;
        }
        private bool Eligible()
        {
            return (app.mirror.Checked && app.follow.Checked || app.foregroundWindow()==observing)
                && Native.Displayable(observing) && Native.Identity(observing)==identity;
        }
        private void State(string text,string detail){Heading=text;Detail=detail;}
        private void Speed(int ms){Interval=ms;}
        private Point heldPosition;
        private readonly Continuation trail=new Continuation();
        private readonly ScrollHistory history=new ScrollHistory();
        private readonly List<Avatar> samples=new List<Avatar>();
        private long awaitingSince=-1;
        private Size priorClient;
        private int priorDpi;
        private bool fullDisplay;
        private void StopFrames()
        {
            CancelStage();
            IWindowFrames c=capture;capture=null;
            if(c!=null)
            {
                c.FrameReady=null;
                try{c.Dispose();}catch(Exception){}
            }
            gotFrame=false;awaitingSince=-1;recheck=false;
        }
        private void FreeSampling(bool reset=true)
        {
            if(left!=null){left.Dispose();left=null;}
            if(right!=null){right.Dispose();right=null;}
            foreach(var t in samples)if(active==null || !active.Members.Contains(t)) Array.Clear(t.Pixels,0,t.Pixels.Length);
            CancelStage(reset);
            samples.Clear();activeSamples.Clear();trail.Clear();history.Clear();filter.Clear();
            active=null;area=Rectangle.Empty;priorCount=-1;
        }
        private void DropDisplay()
        {
            StopFrames();FreeSampling();
            if(layer!=null){layer.Dispose();layer=null;}
            covered=fullDisplay=false;
        }
        public void Dispose()
        {
            DropDisplay();headers.Dispose();
        }
        private void Configure(Room r,Rectangle target,long now)
        {
            priorClient=layout;priorDpi=dots;
            if(active==r && area==target && left!=null)return;
            FreeSampling(active!=r);
            active=r;area=target;
            activeSamples.AddRange(r.ActiveMembers);
            int w=0;
            foreach(var t in r.ActiveMembers)
            {
                var sample=Geometry.Scale(t,(double)dots/r.Dpi);
                samples.Add(sample);
                w=Math.Max(w,sample.X+sample.W+Math.Max(2,sample.W/18));
            }
            // 整窗模式可以多看几列，兼容模式不让自己的遮罩落入采样区。
            w+=app.mirror.Checked?8:3;
            left=new Strip(w,target.Height);right=new Strip(w,target.Height);
            lastMotion=now;
        }
        private void StartFrames(long now)
        {
            captureStart=now;gotFrame=false;
            captureHidden=app.noBorder;
            capture=app.openFrames(observing,captureHidden);
            capture.FrameReady=app.FrameArrived;
            Speed(32);
        }
        private void HoldOnResize(Rectangle win,Rectangle next)
        {
            if(!fullDisplay || !covered || layer==null || next.IsEmpty)return;
            var pos=new Point(win.X+next.X,win.Y+next.Y);heldPosition=next.Location;
            if(layer.SurfaceSize==next.Size){layer.Move(pos);return;}
            Layer replacement=new Layer(next.Width,next.Height,observing);
            try{replacement.Hold(pos,layer);}
            catch{replacement.Dispose();throw;}
            Layer old=layer;layer=replacement;old.Dispose();
        }
        private void ClearMask()
        {
            if(layer!=null && covered)layer.Hide();
            fullDisplay=covered=false;
        }
        private void Present(Point pos,Size size,List<Band> bands,int tone,byte[] pixels,int stride,int x,int y)
        {
            if(pixels==null && bands.Count==0){ClearMask();return;}
            if(layer!=null && layer.SurfaceSize==size) layer.Draw(pos,bands,tone,pixels,stride,x,y,pixels==null?null:stage);
            else
            {
                // 先提交新图，再撤下旧图，中间不显示尚未判定的原窗口。
                var replacement=new Layer(size.Width,size.Height,observing);
                try{replacement.Draw(pos,bands,tone,pixels,stride,x,y,pixels==null?null:stage);}
                catch{replacement.Dispose();throw;}
                Layer old=layer;layer=replacement;
                if(old!=null)old.Dispose();
            }
            covered=true;fullDisplay=pixels!=null;
            if(fullDisplay)heldPosition=area.Location;
        }
        internal void Refresh(long now)
        {
            if(retryAt>now){Speed((int)Math.Min(500,retryAt-now));return;}
            stepName="窗口检查";
            try
            {
                Rectangle win=Native.Client(observing);
                if(win.IsEmpty || !Eligible()){DropDisplay();return;}
                int dpi=Native.Dpi(observing);
                if(priorPosition!=win.Location){lastMotion=now;priorPosition=win.Location;}
                if(win.Size!=layout || dpi!=dots)
                {
                    if(active!=null && fullDisplay)
                    {
                        double ratio=(double)dpi/priorDpi;
                        var predicted=Rectangle.FromLTRB(Geometry.Round(area.Left*ratio),Geometry.Round(area.Top*ratio),
                            win.Width-Geometry.Round((priorClient.Width-area.Right)*ratio),
                            win.Height-Geometry.Round((priorClient.Height-area.Bottom)*ratio));
                        if(predicted.Width<50 || predicted.Height<30 || !new Rectangle(Point.Empty,win.Size).Contains(predicted))
                        {ClearMask();predicted=Rectangle.Empty;}
                        HoldOnResize(win,predicted);
                    }
                    if(dpi!=dots || !fullDisplay)FreeSampling();
                    if(!fullDisplay)ClearMask();
                    headers.Reset(assigned,observing,win.Size,dpi);
                    layout=win.Size;dots=dpi;
                    if(capture!=null){awaitingSince=now;captureStart=now;}
                }
                if(!headers.Ready){DropDisplay();Success();Speed(120);State("等待窗口恢复","标题区域太小。");return;}
                if(app.mirror.Checked)WholeWindow(win,now);
                else Compatibility(win,now);
                PressSound.Sync(stage,stage.Serial,stage.Time,app.ShowSound && stage.Playing && awaitingSince<0 &&
                    Displaying && app.foregroundWindow()==observing);
            }
            catch(Exception ex)
            {
                app.metrics.Fail(stepName,ex.GetBaseException().HResult,now);
                priorCount=-1;
                if(recheck){DropDisplay();recheck=false;}
                if(app.mirror.Checked && attempts==0)
                {
                    if(app.noBorder && stepName=="窗口捕获")app.KeepBorder("捕获异常，已恢复默认边框后重试。");
                    StopFrames();FreeSampling();attempts=1;Speed(25);
                    State("正在恢复窗口捕获","其他窗口不受影响。");
                }
                else
                {
                    DropDisplay();attempts=Math.Min(6,attempts+1);
                    int seconds=Math.Min(30,2<<Math.Max(0,attempts-2));
                    retryAt=now+seconds*1000L;Speed(500);
                    State("此窗口捕获中断",seconds+" 秒后自动重试。也可点「运行状态」立即重试。");
                }
            }
        }
        private Room Probe(Rectangle win)
        {
            var header=headers.Search;header.Offset(win.Location);
            if(!Native.OnScreen(header))return null;
            return headers.FromScreen(win.Location);
        }
        private void NoRoom()
        {
            // 未命中只撤销显示，沿用已绑定窗口的单窗口帧，以免误读挡住标题的其他程序。
            if(active!=null || layer!=null)
            {
                FreeSampling();
                if(layer!=null){layer.Dispose();layer=null;}
                fullDisplay=covered=false;
            }
            Speed(app.mirror.Checked?120:40);
            State(headers.Ambiguous?"群名不唯一，已撤罩":"未识别到已设置的群",
                "新群按 Ctrl + Alt + F8。已设置的群可在「管理名单」中重新定位。");
        }
        private void WholeWindow(Rectangle win,long now)
        {
            stepName="窗口捕获";
            // 前后台都只取目标 HWND 的画面。绝不从桌面截图复核被其他程序覆盖的标题。
            // 即使捕获在重建、尚未给出匹配尺寸，窗口层级也可能已发生变化。
            if(covered && layer!=null && (awaitingSince>=0 || !gotFrame))
                layer.Move(new Point(win.Left+heldPosition.X,win.Top+heldPosition.Y));
            if(capture!=null && captureHidden!=app.noBorder)StopFrames();
            if(capture==null)StartFrames(now);
            if(app.noBorder && capture.BorderRejected)app.KeepBorder("本次捕获无法隐藏边框，继续同帧显示。");
            byte[] frame;int stride,height;
            bool received=capture.TryRead(out frame,out stride,out height);
            if(!received && recheck && borrowed!=null && awaitingSince<0)
            {
                frame=borrowed;stride=savedStride;height=savedHeight;
            }
            else if(!received)
            {
                // WGC 的静止窗口可能长期没有新帧。保持已处理的画面，不回退到透明模式。
                if(gotFrame && active!=null && layer!=null && covered && awaitingSince<0)
                {
                    var pos=new Point(win.Left+area.Left,win.Top+area.Top);
                    if(borrowed!=null && stage.Mode!=app.effect)
                    {
                        stage.Feed(now,app.effect,area.Size,filter.Color,history.Visible,samples,activeSamples,app.foregroundWindow()==observing,history);
                        Present(pos,area.Size,savedBands,filter.Color,borrowed,savedStride,savedCrop.X,savedCrop.Y);
                        priorCount=-1;DisplayCount(savedBands.Count);
                    }
                    else if(borrowed!=null && stage.Mode!=Mood.Quiet && (stage.Advance(now,app.foregroundWindow()==observing) || replayPending))
                        layer.Present(pos,stage);
                    else layer.Move(pos);
                    replayPending=false;
                }
                if((!gotFrame && now-captureStart>2800) || (awaitingSince>=0 && now-awaitingSince>(attempts==0?320:1800)))
                    throw new InvalidOperationException("窗口尚未提供新尺寸的画面。");
                // 帧到达时由 FrameNotice 立即刷新；轮询只负责动画、移动和层级。
                Speed(!gotFrame || awaitingSince>=0 ? 32 :
                    stage.Playing || stage.Star!=null || now-lastMotion<650 ? 16 : covered ? 40 : 120);
                return;
            }
            long started=System.Diagnostics.Stopwatch.GetTimestamp();
            if(received)lastMotion=now;
            stepName="窗口定位";
            borrowed=null;
            Point origin;
            // 仅移动窗口时，捕获尺寸不变。使用读帧后的客户区原点计算边框偏移。
            var current=Native.Client(observing);
            if(current.Size!=win.Size || Native.Dpi(observing)!=dots)
            {
                if(recheck)ClearMask();
                if(awaitingSince<0)awaitingSince=now;return;
            }
            win=current;
            if(!Native.TryOrigin(observing,win,stride,height,out origin))
            {
                if(recheck)ClearMask();
                if(awaitingSince<0)awaitingSince=now;
                if(now-awaitingSince>(attempts==0?320:1800))throw new InvalidOperationException("新窗口尺寸尚未对齐。");
                return;
            }
            gotFrame=true;awaitingSince=-1;
            stepName="群名匹配";
            Point relative=new Point(origin.X-win.X,origin.Y-win.Y);
            Room found=headers.FromBuffer(frame,stride,relative);
            if(found==null || found.ActiveMembers.Count==0)
            {
                NoRoom();recheck=false;Success();
                if(found!=null)
                {
                    // A shared window can stay perfectly still until the pass expires.
                    borrowed=frame;savedStride=stride;savedHeight=height;
                    State("当前群已放行","此窗口的其他群仍按各自的名单过滤。");
                }
                return;
            }
            var rect=Geometry.Chat(found,headers.Title,win.Size,dots);
            if(rect.IsEmpty){ClearMask();FreeSampling();recheck=false;Success();State("等待窗口拉宽","聊天区过小，拉宽后自动恢复。");return;}
            var crop=rect;crop.Offset(-relative.X,-relative.Y);
            if(!new Rectangle(0,0,stride,height).Contains(crop))
            {
                // 边框变化期间丢弃几何信息不一致的帧。
                if(Native.Client(observing)!=win)return;
                throw new InvalidOperationException("聊天区超出可用画面。");
            }
            stepName="头像与行边界";
            Configure(found,rect,now);
            int w=left.Width;
            left.FromBuffer(frame,stride,crop.Left,crop.Top);
            right.FromBuffer(frame,stride,crop.Right-w,crop.Top);
            var direct=filter.Filter(left.Data,right.Data,w,rect.Height,samples);
            var bands=trail.Protect(frame,stride,crop,w,direct,filter.Rows,filter.Hits);
            history.Align(frame,stride,crop,w,bands,filter.Rows,filter.Hits);
            if(!Eligible()){DropDisplay();return;}
            var actual=Native.Client(observing);
            if(actual.Size!=win.Size || Native.Dpi(observing)!=dots)
            {
                if(recheck)ClearMask();
                awaitingSince=now;return;
            }
            win=actual;
            if(stage.Mode!=app.effect)priorCount=-1;
            stage.Feed(now,app.effect,rect.Size,filter.Color,history.Visible,samples,activeSamples,app.foregroundWindow()==observing,history);
            stepName="图层合成";
#if CHECKLAYERS
            if(app.testDraw!=null)app.testDraw(observing);
#endif
            Present(new Point(win.X+rect.X,win.Y+rect.Y),rect.Size,bands,filter.Color,frame,stride,crop.X,crop.Y);
            borrowed=frame;savedBands=bands;savedStride=stride;savedHeight=height;savedCrop=crop;replayPending=false;recheck=false;
            Speed(16);
            DisplayCount(bands.Count);
            Success();
            if(received)app.metrics.Frame(started);
        }
        private void Compatibility(Rectangle win,long now)
        {
            stepName="兼容模式";
            long started=System.Diagnostics.Stopwatch.GetTimestamp();
            Room r=Probe(win);
            if(r==null || r.ActiveMembers.Count==0)
            {
                NoRoom();Success();
                if(r!=null)State("当前群已放行","此窗口的其他群仍按各自的名单过滤。");
                return;
            }
            var rect=Geometry.Chat(r,headers.Title,win.Size,dots);
            var current=rect;current.Offset(win.Location);
            if(rect.IsEmpty || !Native.OnScreen(current))
            {
                DropDisplay();Success();Speed(48);State("等待消息列表完整显示","请将消息列表移回可见屏幕。");return;
            }
            Configure(r,rect,now);
            int w=left.Width;
            left.Update(current.Left,current.Top);right.Update(current.Right-w,current.Top);
            var bands=filter.Filter(left.Data,right.Data,w,current.Height,samples);
            if(filter.Changed)lastMotion=now;
            Speed(now-lastMotion<650?15:30);
            if(!Eligible()){DropDisplay();return;}
            if(Native.Client(observing)!=win){ClearMask();return;}
            Present(new Point(current.Left+w,current.Top),new Size(current.Width-2*w,current.Height),bands,filter.Color,null,0,0,0);
            DisplayCount(bands.Count);
            Success();if(filter.Changed)app.metrics.Frame(started);
        }
        private void DisplayCount(int count)
        {
            if(priorCount==count)return;
            State((app.mirror.Checked?"同帧显示":"兼容模式")+"   ·   群 "+active.Number+"   ·   "+(count==0?"无命中":(app.effect==Mood.Dim?"已灰显 ":"已遮挡 ")+count+" 段"),Hint);
            priorCount=count;
        }
    }
}
