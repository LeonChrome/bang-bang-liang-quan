using System;
using System.Drawing;
using System.Security.Principal;
using System.Windows.Forms;
using Microsoft.Win32;
using Threads = System.Threading;

internal sealed partial class Quiet
{
    private NotifyIcon trayIcon;
    private ContextMenuStrip trayMenu;
    private ToolStripMenuItem trayToggle,traySound;
    private bool quitRequested;
    private StartupLink launchSetting;
    private const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    // 沿用旧版启动项的内部键名，便于用户确认后在原项更新路径，避免双份自启动。
    private const string RunName="静读 QuietView";
    private static string LaunchCommand { get { return "\""+Application.ExecutablePath+"\" /tray"; } }

    // 同一 Windows 用户、同一登录会话中只运行一份。再次双击程序只唤回已有面板。
    private static int RunDesktop(bool silent)
    {
        string key;
        using(var id=WindowsIdentity.GetCurrent())key=@"Local\QuietView.Desktop."+id.User.Value;
        using(var wake=new Threads.EventWaitHandle(false,Threads.EventResetMode.AutoReset,key+".Open"))
        using(var gate=new Threads.Mutex(false,key+".Running"))
        {
            bool first;
            try{first=gate.WaitOne(0);}catch(Threads.AbandonedMutexException){first=true;}
            if(!first){if(!silent)wake.Set();return 0;}
            try
            {
                // 无主窗体的消息循环避免 /tray 启动时先闪出窗口再隐藏。
                using(var context=new ApplicationContext())
                using(var panel=new Quiet())
                {
                    panel.FormClosed+=delegate{context.ExitThread();};
                    panel.InitTray();
                    var registration=Threads.ThreadPool.RegisterWaitForSingleObject(wake,delegate{
                        try{panel.BeginInvoke((Action)panel.RestorePanel);}
                        catch(InvalidOperationException){} // 已退出
                    },null,Threads.Timeout.Infinite,false);
                    try
                    {
                        if(!silent)panel.RestorePanel();
                        Application.Run(context);
                    }
                    finally{registration.Unregister(null);panel.DisposeTray();}
                }
                return 0;
            }
            finally{gate.ReleaseMutex();}
        }
    }

    private bool TrayReady
    {
        get{return trayIcon!=null && CommandsReady;}
    }
    private bool TrayCanReplay()
    {
        if(!TrayReady || paused || !mirror.Checked || effect==Mood.Quiet)return false;
        foreach(var session in sessions.Values)
            if(session.CanReplay && session.Current(rooms))return true;
        return false;
    }
    private ToolStripMenuItem AddTrayAction(string title,Action run)
    {
        var item=new ToolStripMenuItem(title){ForeColor=Theme.Ink};
        item.Click+=delegate{if(TrayReady)run();};
        trayMenu.Items.Add(item);
        return item;
    }
    private void InitTray()
    {
        // 创建消息句柄即可注册快捷键，无须显示主面板。
        if(Handle==IntPtr.Zero)throw new InvalidOperationException("无法创建「爱与和平」窗口。");
        listenSession=true;TryListen();
        InitializeDisplay(Preferences84.Load());
        InitializeRemember();
        trayMenu=new ContextMenuStrip{ShowImageMargin=false,ShowCheckMargin=true,BackColor=Color.White,
            Renderer=new ToolStripProfessionalRenderer(new TrayColors())};
        AddTrayAction("打开爱与和平",RestorePanel);
        AddTrayAction("管理名单",delegate{RestorePanel();if(TrayReady && Visible)ManageRooms();});
        var shortcut=AddTrayAction("新增拉黑快捷键",ConfigureShortcut);
        AddTrayAction("运行状态",OpenHealth);
        var clearPass=AddTrayAction("结束全部临时放行",RestorePasses);
        trayToggle=AddTrayAction("暂停遮挡",Toggle);
        var timed=new ToolStripMenuItem("定时暂停"){ForeColor=Theme.Ink};
        FillPauseMenu(timed.DropDownItems);trayMenu.Items.Add(timed);
        var menuMood=new ToolStripMenuItem("遮挡模式"){ForeColor=Theme.Ink};
        trayMenu.Items.Add(menuMood);
        var choices=new ToolStripMenuItem[MoodNames.Length];
        for(int i=0;i<choices.Length;i++)
        {
            Mood mode=(Mood)i;
            var item=new ToolStripMenuItem(MoodNames[i]){ForeColor=Theme.Ink};
            item.Click+=delegate{if(TrayReady && mirror.Checked)SetMood(mode);};
            menuMood.DropDownItems.Add(item);
            choices[i]=item;
        }
        menuMood.DropDownItems.Add(new ToolStripSeparator());
        var replay=new ToolStripMenuItem("重播群聊发布会"){ForeColor=Theme.Ink};
        // The target may disappear between opening the main menu and clicking
        // its submenu. Check the same live state again at both points.
        menuMood.DropDownOpening+=delegate{replay.Enabled=TrayCanReplay();};
        replay.Click+=delegate{if(TrayCanReplay())ReplayCow();};
        menuMood.DropDownItems.Add(replay);
        traySound=AddTrayAction("动画音效",ToggleSound);
        traySound.Checked=ShowSound;
        var menuStartup=new ToolStripMenuItem("静默自启动"){ForeColor=Theme.Ink};
        trayMenu.Items.Add(menuStartup);
        launchSetting=new StartupLink(startup,startupHint,menuStartup,LaunchCommand,ReadStartup,WriteStartup,
            delegate(string error){
                if(!Visible && trayIcon!=null)
                    trayIcon.ShowBalloonTip(4500,"爱与和平 · 静默自启动",error,ToolTipIcon.Warning);
            },delegate{return TrayReady;});
        launchSetting.Refresh();
        Activated+=delegate{if(!exiting && launchSetting!=null)launchSetting.Refresh();};
        trayMenu.Items.Add(new ToolStripSeparator());
        AddTrayAction("退出爱与和平",delegate{quitRequested=true;Close();});
        trayMenu.Opening+=delegate(object sender,System.ComponentModel.CancelEventArgs e)
        {
            if(!TrayReady){e.Cancel=true;return;}
            launchSetting.Refresh();
            shortcut.Text="新增拉黑快捷键   ·   "+(keys[1]?AddChord:"未注册");
            clearPass.Visible=HasPasses;
            clearPass.Text="结束全部临时放行（"+(passes+passedGroups)+" 项）";
            timed.Enabled=trayToggle.Enabled=CanToggle;
            timed.Text=paused && pauseUntil>0?"暂停至 "+pauseClock:"定时暂停";
            trayToggle.Text=paused?"恢复遮挡":"暂停遮挡";
            menuMood.Enabled=mirror.Checked;
            menuMood.Text=mirror.Checked?"遮挡模式  ·  "+MoodNames[(int)effect]:"奶牛出击需开启同帧显示";
            for(int i=0;i<choices.Length;i++)choices[i].Checked=effect==(Mood)i;
            replay.ShortcutKeyDisplayString=keys[4]?"Ctrl+Alt+F10":"";
            replay.Enabled=TrayCanReplay();
        };
        trayIcon=new NotifyIcon{Icon=Theme.TrayIcon,ContextMenuStrip=trayMenu,Text="爱与和平"};
        trayIcon.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)RestorePanel();};
        trayIcon.MouseDoubleClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)RestorePanel();};
        TrayState();
        trayIcon.Visible=true;
        StartHotkeys();
    }
    private void TrayState()
    {
        if(trayIcon==null || exiting)return;
        string status=RestRequired?"系统暂停":paused?(pauseUntil>0?"暂停至 "+pauseClock:"已暂停"):rooms.Count==0?"等待设置":
            !rooms.Exists(r=>r.Members.Count!=0)?"等待添加头像":
            !CanToggle?"等待绑定":!rooms.Exists(r=>r.Owner!=IntPtr.Zero && r.ActiveMembers.Count!=0)?"已放行":active==null?"等待群聊":
            active.Members.Count==0?"等待群聊":"正在过滤";
        string tip="爱与和平  ·  "+status+(rooms.Count==0?"":"  ·  "+rooms.Count+" 份名单")+
            (effect==Mood.Quiet?"":"  ·  "+MoodNames[(int)effect])+(HasPasses?"  ·  临时放行 "+(passes+passedGroups)+" 项":"");
        if(trayIcon.Text!=tip)trayIcon.Text=tip;
    }
    private void HideInTray()
    {
        if(trayIcon!=null && trayIcon.Visible && !exiting)Hide();
    }
    private void RestorePanel()
    {
        if(!TrayReady)return;
        if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
        if(!Visible)Show();
        Activate();
    }
    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if(trayIcon!=null && WindowState==FormWindowState.Minimized)HideInTray();
    }
    private bool ShouldHideOnClose(FormClosingEventArgs e)
    {
        if(quitRequested || exiting || trayIcon==null || e.CloseReason!=CloseReason.UserClosing)return false;
        e.Cancel=true;HideInTray();return true;
    }
    private void DisposeTray()
    {
        launchSetting=null;
        if(trayIcon!=null){trayIcon.Visible=false;trayIcon.Dispose();trayIcon=null;}
        if(trayMenu!=null){trayMenu.Dispose();trayMenu=null;traySound=null;}
    }

    private static string StartupValue(RegistryKey key)
    {
        object value=key==null?null:key.GetValue(RunName,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
        return value==null?null:(value as string??String.Empty);
    }
    private static string ReadStartup()
    {
        using(var key=Registry.CurrentUser.OpenSubKey(RunKey,false))
            return StartupValue(key);
    }
    // 只改本应用的当前用户启动项，若外部修改了该项则放弃本次写入。
    private static bool WriteStartup(string expected,string next)
    {
        using(var key=next==null?Registry.CurrentUser.OpenSubKey(RunKey,true):Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if(key==null || !String.Equals(StartupValue(key),expected,StringComparison.OrdinalIgnoreCase))return false;
            if(next==null)key.DeleteValue(RunName,false);
            else key.SetValue(RunName,next,RegistryValueKind.String);
            return true;
        }
    }
    private void ChangeStartup(object sender,EventArgs e)
    {
        if(!exiting && launchSetting!=null)launchSetting.Apply();
    }
    private sealed class TrayColors : ProfessionalColorTable
    {
        public override Color CheckBackground {get{return Theme.Gold;}}
        public override Color CheckSelectedBackground {get{return Theme.Gold;}}
        public override Color CheckPressedBackground {get{return Theme.Gold;}}
        public override Color MenuItemSelected {get{return Theme.Wash;}}
        public override Color MenuItemBorder {get{return MenuItemSelected;}}
        public override Color MenuBorder {get{return Theme.Line;}}
        public override Color ToolStripDropDownBackground {get{return Color.White;}}
    }
}

// 托盘和面板走同一个 CheckedChanged 事件。读取时只刷新显示，点击后再写入并回读。
internal sealed class StartupLink
{
    private readonly CheckBox panel;
    private readonly Label hint;
    private readonly ToolStripMenuItem menu;
    private readonly string command;
    private readonly Func<string> read;
    private readonly Func<string,string,bool> write;
    private readonly Action<string> notify;
    private string previous;
    private bool syncing;
    internal StartupLink(CheckBox panel,Label hint,ToolStripMenuItem menu,string command,Func<string> read,
        Func<string,string,bool> write,Action<string> notify,Func<bool> ready=null)
    {
        this.panel=panel;this.hint=hint;this.menu=menu;this.command=command;
        this.read=read;this.write=write;this.notify=notify;
        menu.CheckOnClick=false;
        menu.Click+=delegate{if(!syncing && panel.Enabled && (ready==null || ready()))panel.Checked=!panel.Checked;};
    }
    private static bool ReleaseName(string file,string stem)
    {
        if(file.Equals(stem,StringComparison.OrdinalIgnoreCase))return true;
        if(!file.StartsWith(stem+"-",StringComparison.OrdinalIgnoreCase))return false;
        // A shared prefix is insufficient evidence that another executable
        // owns one of this app's legacy launch commands.
        bool digit=false;
        for(int i=stem.Length+1;i<file.Length;i++)
        {
            char c=file[i];
            if(c>='0' && c<='9')digit=true;
            else if(c=='.' && digit)digit=false;
            else return false;
        }
        return digit;
    }
    private static bool OlderCopy(string entry)
    {
        // 旧版生成的形式为带引号的绝对路径，后接 /tray。其他程序的同名值不覆盖。
        const string tail=".exe\" /tray";
        if(!entry.StartsWith("\"",StringComparison.Ordinal) || !entry.EndsWith(tail,StringComparison.OrdinalIgnoreCase))return false;
        int len=entry.Length-tail.Length-1;
        if(len<1)return false;
        string path=entry.Substring(1,len);
        if(path.IndexOfAny(System.IO.Path.GetInvalidPathChars())>=0 || !System.IO.Path.IsPathRooted(path))return false;
        string root=System.IO.Path.GetPathRoot(path);
        if(root.Length<3)return false;
        string file=System.IO.Path.GetFileName(path);
        return ReleaseName(file,"QuietView") || ReleaseName(file,"爱与和平");
    }
    internal void Refresh()
    {
        if(syncing)return;
        syncing=true;
        try
        {
            previous=read();
            bool current=String.Equals(previous,command,StringComparison.OrdinalIgnoreCase);
            bool other=previous!=null && !current;
            bool stale=other && OlderCopy(previous);
            panel.Enabled=menu.Enabled=!other || stale;
            panel.Checked=menu.Checked=current;
            menu.Text=!panel.Enabled?"静默自启动（启动项冲突）":stale?"静默自启动（更新旧路径）":"静默自启动";
            hint.Text=current?"已设置，登录后仅显示托盘图标。":
                stale?"旧路径仍在使用，勾选可更新为本程序。":
                other?"启动项名称已被占用，未更改。":"登录 Windows 后在托盘运行。";
        }
        catch(Exception)
        {
            previous=null;
            panel.Enabled=menu.Enabled=false;
            panel.Checked=menu.Checked=false;
            menu.Text="静默自启动（无法读取）";
            hint.Text="系统未允许读取当前账户的启动项。";
        }
        finally{syncing=false;}
    }
    internal void Apply()
    {
        if(syncing || !panel.Enabled)return;
        string next=panel.Checked?command:null,error=null;
        try
        {
            if(next!=null && next.Length>260)error="路径过长，请放到较短的本地目录。";
            else if(!write(previous,next))error="启动项已变化，请确认后重试。";
        }
        catch(Exception){error="无法修改启动项，请检查 Windows 设置。";}
        Refresh();
        if(error==null && (!panel.Enabled || !String.Equals(previous,next,StringComparison.OrdinalIgnoreCase)))
            error="未能确认启动设置，请检查 Windows 设置。";
        if(error!=null){hint.Text=error;notify(error);}
    }
}
