using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

[assembly:System.Reflection.AssemblyTitle("爱与和平")]
[assembly:System.Reflection.AssemblyProduct("爱与和平")]
[assembly:System.Reflection.AssemblyVersion("8.6.0.0")]
[assembly:System.Reflection.AssemblyFileVersion("8.6.0.0")]

internal sealed partial class Quiet : Form
{
    private readonly Timer clock = new Timer {Interval=50};
    private readonly Stopwatch elapsed=Stopwatch.StartNew();
    private readonly List<Room> rooms=new List<Room>();
    private Room relocating,active;
    private int serial;
    private bool busy,selecting,paused,exiting;
    private readonly bool[] keys=new bool[5];
    private bool hotkeysStarted;
    private Mood effect=Mood.Quiet;
    internal bool ShowSound { get; private set; }
    private Label state,note,shortcuts,rememberHint,startupHint;
    private Button start,add,pause,stop,manage;
    private CheckBox mirror,remember,startup,follow;
    private Practice demo;
    private int factor;
    private const string Hint="点顶部群名，再点左侧头像。切群时自动匹配名单。";

    [STAThread]
    public static int Main(string[] args)
    {
        if(args.Length==1 && args[0]=="/selftest") return Tests.Run();
#if CHECKLAYERS
        if(args.Length==1 && (args[0]=="/layers" || args[0]=="/soak"))
        {
            try{LongTest84=args[0]=="/soak";LayerTests.Run();return 0;}catch(Exception e){Console.WriteLine(e);return 1;}
        }
#endif
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        return RunDesktop(Array.Exists(args,s=>String.Equals(s,"/tray",StringComparison.OrdinalIgnoreCase)));
    }
    public Quiet()
    {
        BuildPanel();
        System.Threading.ThreadPool.QueueUserWorkItem(delegate{PressActors.WarmUp();});
        clock.Tick+=Tick;
    }
    private void StartHotkeys()
    {
        if(hotkeysStarted || exiting)return;
        hotkeysStarted=true;
        RegisterShortcuts(Handle);
        SetMood(effect);
        clock.Start();
    }
    private void SetMood(Mood mode)
    {
        if(exiting)return;
        if(!mirror.Checked)mode=Mood.Quiet;
        bool changed=effect!=mode;
        effect=mode;
        if(hotkeysStarted)
        {
            if(mode!=Mood.Quiet && !keys[4])
                keys[4]=Native.RegisterHotKey(Handle,4,0x4003,(uint)Keys.F10);
            else if(mode==Mood.Quiet && keys[4])
            {
                Native.UnregisterHotKey(Handle,4);
                keys[4]=false;
            }
        }
        if(hotkeysStarted)ShortcutLabel();
        UpdateMoodControls();
        if(changed){RefreshMood();TrayState();PersistDisplay();}
    }
    protected override void WndProc(ref Message m)
    {
        if(m.Msg==SessionChange || m.Msg==PowerChange)OnSystemChange(m.Msg,m.WParam.ToInt32());
        if(m.Msg==FrameNotice){ReceiveFrame();return;}
        if(m.Msg==0x0312)
        {
            if(!CommandsReady)return;
            int key=m.WParam.ToInt32();
            if(addKey!=null && addKey.Accepts(key,m.LParam))Pick(true);
            else if(key==4 && keys[4] && effect!=Mood.Quiet)ReplayCow();
            else if(key==3 && keys[3])Toggle();
            else if(key==2 && keys[2])Pick(false);
            return;
        }
        base.WndProc(ref m);
    }
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if(ShouldHideOnClose(e))return;
        TryFinishRemember();
        if(health!=null)health.Dispose();
        exiting=true;StopListening();DisposeTray();clock.Stop();clock.Dispose();
        ReleaseShortcuts();
        Forget();
        if(demo!=null)demo.Dispose();
        base.OnFormClosing(e);
    }
    private void State(string text,string detail)
    {
        if(RestRequired){text="系统暂停中";detail="已停止取帧，等待桌面恢复。";}
        else if(paused && pauseUntil>0){text="定时暂停中";detail=pauseDetail;}
        else if(paused){text="已暂停";detail="点「恢复遮挡」或按 Ctrl + Alt + F9 即可继续。";}
        if(state.Text!=text)state.Text=text;
        if(note.Text!=detail)note.Text=detail;
        UpdateActions();
        string cap=paused?"恢复遮挡":"暂停遮挡";
        if(pause.Text!=cap)pause.Text=cap;
        RefreshCounts();TrayState();
    }
    private void UpdateActions()
    {
        start.Enabled=manage.Enabled=!requestingBorder;
        bool linked=rooms.Exists(r=>r.Owner!=IntPtr.Zero);
        bool restore=!linked && rooms.Exists(r=>r.Members.Count>0);
        add.Enabled=!requestingBorder && (linked || restore);
        string label=!restore?"添加头像":rooms.Count==1?"绑定群聊":"选择绑定";
        if(add.Text!=label)
        {
            ((QButton)add).Symbol=restore?"box":"user";add.Text=label;
            add.BackColor=restore?Theme.Gold:Color.White;
        }
        pause.Enabled=CanToggle;stop.Enabled=rooms.Count>0;
        if(pauseMore!=null)pauseMore.Enabled=CanToggle;
    }
    private void Forget()
    {
        Detach();
        foreach(var room in rooms)room.Dispose();
        rooms.Clear();RecountPasses(Pass85.Now);serial=0;paused=false;pauseUntil=0;
    }
    private void Reset()
    {
        if(MessageBox.Show(this,"清空全部 "+rooms.Count+" 份名单？"+(remember.Checked?"本机自动记住的名单也会清空。":"")+
            "手动导出的文件将保留。","清空名单",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        relocating=null;Forget();
        if(RememberChanges())State("已停止并清空",Hint);
        else State("已停止，本次名单已清空","自动副本未更新，重启可能恢复旧名单。可再次尝试关闭「记住名单」。");
    }
    private void RemoveMember(Room room,Avatar target)
    {
        if(target!=null && room.Members.Remove(target))Array.Clear(target.Pixels,0,target.Pixels.Length);
        if(target==null){rooms.Remove(room);room.Dispose();}
    }
    private bool ApplyListChanges()
    {
        RecountPasses(Pass85.Now);
        if(rooms.Count==0){paused=false;pauseUntil=0;Detach();}
        lastHeading=lastDetail=null;
        RefreshCounts();UpdateActions();TrayState();
        Tick(null,EventArgs.Empty);
        return RememberChanges();
    }
    private void AddOrBind()
    {
        if(!CommandsReady)return;
        if(rooms.Exists(r=>r.Owner!=IntPtr.Zero)){Arm(true);return;}
        if(rooms.Count==1 && rooms[0].Members.Count>0)
        {
            relocating=rooms[0];Arm(false);return;
        }
        ManageRooms();
    }
    private void ManageRooms()
    {
        if(!CommandsReady)return;
        inControlDialog=true;
        try{using(var dlg=new Manage(rooms,RemoveMember,delegate{return ++serial;},ApplyListChanges,active,UpdatePasses,ListStatus))
            {dlg.ShowDialog(this);relocating=dlg.Rebind;}}
        finally
        {
            inControlDialog=false;
            if(rooms.Count==0){paused=false;pauseUntil=0;Detach();}
            if(rememberPending)RememberChanges();
            int unbound=rooms.FindAll(r=>r.Owner==IntPtr.Zero).Count;
            State(rooms.Count==0?"尚未设置群聊":paused?"已暂停":"名单已更新",unbound==0?Hint:
                unbound+" 份名单尚未绑定。请在「管理名单」里选中后点「绑定群聊」。");
            if(relocating!=null)Arm(false);
        }
    }
    private void Toggle()
    {
        if(!CanToggle)return;
        if(paused){EndPause();Tick(null,EventArgs.Empty);}
        else PauseFor(0);
    }
    private void Arm(bool append)
    {
        if(selecting || busy || requestingBorder || rememberSync)return;
        HideInTray();Detach();selecting=true;
        Point? clicked=null;
        try
        {
            using(var aim=new RegionGrab(append?"点一下要添加的左侧头像":"点一下目标窗口顶部的群名"))
                if(aim.ShowDialog()==DialogResult.OK)clicked=aim.Clicked;
                else if(aim.Failure!=null)Alert(aim.Failure);
        }
        finally {selecting=false;}
        if(!clicked.HasValue){relocating=null;RestorePanel();return;}
        Native.DwmFlush();Pick(append,clicked);
    }
    private void Alert(string s)
    {
        State("未更改名单","请回到目标群聊重新操作。");
        MessageBox.Show(s,"爱与和平",MessageBoxButtons.OK,MessageBoxIcon.Information);
    }
    private void Pick(bool append,Point? clicked=null)
    {
        selecting=true;Detach();Room restore=relocating;relocating=null;
        TitleKey check=null;bool changed=false;
        try
        {
            IntPtr h=clicked.HasValue?Native.WindowAt(clicked.Value):Native.GetForegroundWindow();
            Rectangle win=Native.Client(h);
            if(h==Handle || win.Width<230 || win.Height<150 || (clicked.HasValue && !win.Contains(clicked.Value)))
            {Alert("请先让群聊完整显示，再按 Ctrl + Alt + F8。");return;}
            ulong identity=Native.Identity(h);
            int currentDpi=Native.Dpi(h);
            Room old=null,vacant=null; Rectangle marked=Rectangle.Empty;
            using(var probe=new GroupLocator())
            {
                probe.Reset(rooms,h,win.Size,currentDpi,true);
                var bounds=probe.Search;bounds.Offset(win.Location);
                if(probe.Ready && Native.OnScreen(bounds) && (clicked.HasValue || Native.GetForegroundWindow()==h))
                {
                    old=probe.FromScreen(win.Location);marked=probe.Title;
                    if(probe.Ambiguous){Alert("当前标题匹配到多份名单。请先在「管理名单」中整理重复绑定。");return;}
                    if(old!=null)check=probe.Snapshot();
                }
            }
            if(restore!=null && old!=null && old!=restore)
            {
                if(old.Members.Count!=0){Alert("这个群已有另一份名单。请回到要重新定位的群再试一次。");return;}
            }
            if(restore==null && old!=null && check==null){Alert("无法核对原群名，本次没有修改。");return;}
            bool directAvatar=append && clicked.HasValue;
            if(restore==null && old!=null && check!=null)append=true;
            if(append && (old==null || check==null))
            {Alert("没有认出当前群。新群请按 Ctrl + Alt + F8 设置，旧群请检查标题及窗口缩放。");return;}
            if(append && old.Members.Count>=12)
            {Alert("这个群已选 12 个头像，请先到「管理名单」移除不需要的头像。");return;}
            if(restore==null && !append && rooms.Count>=ListArchive.MaxRooms)
            {Alert("已达 64 份名单上限，请先整理已有名单。");return;}
            if(!append)old=null;
            Rectangle prev=old==null?Rectangle.Empty:Geometry.Chat(old,marked,win.Size,currentDpi);
            if(old!=null && prev.IsEmpty){Alert("当前消息区域太小，请恢复窗口或重新设置该群。");return;}
            Point? initial=clicked.HasValue ? new Point(clicked.Value.X-win.X,clicked.Value.Y-win.Y) : (Point?)null;
            if(append && !directAvatar)initial=null;
            using(var p=new Picker(h,win,prev,old==null?Rectangle.Empty:marked,currentDpi,restore!=null,initial,
                old==null?0:Geometry.Round((double)old.Marker.Width*currentDpi/old.Dpi),restore))
            {
                if(p.ShowDialog()!=DialogResult.OK)
                {
                    if(p.Failure!=null)Alert(p.Failure);
                    else State("已取消选择",Hint);
                    return;
                }
                Rectangle a=p.Result,pick=p.Area;
                if(identity==0 || Native.Identity(h)!=identity || Native.Client(h)!=win || Native.Dpi(h)!=currentDpi || p.Preview==null)
                {Alert("窗口位置或缩放变化，请重新选择。");return;}
                if(!append)vacant=CheckBindingFrame(restore,h,currentDpi,p.Preview);
                if(old!=null)
                {
                    if(!check.Matches(p.TitlePixels,marked.Width,marked.Height)){Alert("群名已变化，本次没有加人。");return;}
                    var t=old.Marker; double k=(double)currentDpi/old.Dpi;
                    if(Math.Abs((a.Left+a.Right)-(2*t.X+t.Width)*k)>t.Width*k*.58 || Math.Abs(a.Height-t.Height*k)>t.Height*k*.35)
                    {Alert("请在原头像列中加人，选择相近大小的完整头像。");return;}
                }
                int width=a.Right+Math.Max(1,a.Width/18);
                if(2*width+66>=pick.Width){Alert("左右边距太大。请重新选择消息列表。");return;}
                if(restore!=null)
                {
                    var aligned=new Room(restore.Number,h,currentDpi,win.Size,p.Header,pick,p.TitlePixels){WindowId=identity};
                    try
                    {
                        AvatarLibrary.BindMembers(restore,aligned,a);
                        ReplaceBinding(restore,aligned,vacant);
                    }
                    catch{aligned.Dispose();throw;}
                    changed=true;
                    State("名单 "+aligned.Number+(p.AutoBound?" 已自动校准   ·   ":" 已绑定   ·   ")+aligned.Members.Count+" 个头像",paused?"仍在暂停中，恢复后生效。":aligned.Members.Count==0?
                        (keys[1]?"请从「管理名单」添加头像，或在该群按 "+AddChord+" 加人。":"请从「管理名单」添加头像。"):Hint);
                    return;
                }
                byte[] pix=new byte[4*a.Width*a.Height];var local=a;local.Offset(pick.Location);
                Strip.Read(p.Preview,local,pix);
                var av=new Avatar{X=a.X,Y=a.Y,W=a.Width,H=a.Height,Pixels=pix};
                Room r=old;
                if(r==null)
                {
                    r=new Room(++serial,h,currentDpi,win.Size,p.Header,pick,p.TitlePixels){WindowId=identity};
                    r.Marker=a;
                }
                if(r.Dpi!=currentDpi)
                {
                    av=Geometry.Scale(av,(double)r.Dpi/currentDpi);
                    Array.Clear(pix,0,pix.Length);
                }
                if(!AvatarLibrary.AddUnique(r,av)){State("这个头像已在名单里",Hint);return;}
                if(old==null)rooms.Add(r);
                try{ListArchive.Validate(rooms);}
                catch{RemoveMember(r,old==null?null:av);throw;}
                changed=true;State("群 "+r.Number+" 已设置   ·   "+r.Members.Count+" 个头像",paused?"仍在暂停中，恢复后生效。":Hint);
            }
        }
        catch(Exception ex){Alert("本次选择没有完成。"+ex.Message);}
        finally
        {
            if(check!=null)check.Clear();
            selecting=false;
            if(changed)ApplyListChanges();
            else if(clicked.HasValue)RestorePanel();
        }
    }
    private void ReplaceBinding(Room old,Room next,Room vacant)
    {
        int i=rooms.IndexOf(old);
        if(i<0 || vacant!=null && (vacant.Members.Count!=0 || !rooms.Contains(vacant)))
            throw new InvalidOperationException("名单发生变化，请重新绑定。");
        var proposed=new List<Room>(rooms);proposed[i]=next;
        ListArchive.Validate(proposed);
        rooms[i]=next;old.Dispose();
        if(vacant!=null){vacant.Owner=IntPtr.Zero;vacant.WindowId=0;}
    }

}
