using System;
using System.Windows.Forms;

// 控件不挂到任何窗口，启动项仅为测试内存中的字符串。
internal static class TrayTests
{
    private static void Check(bool ok,string caseName)
    {
        if(!ok)throw new InvalidOperationException("Control test failed: "+caseName);
    }
    private static void PauseEligibility()
    {
        var rooms=new System.Collections.Generic.List<Room>();
        using(var room=new Room(1,"待绑定"))
        {
            Check(!Quiet.CanPause(rooms,false),"no lists");
            rooms.Add(room);
            room.Members.Add(new Avatar{Pixels=new byte[4]});
            Check(!Quiet.CanPause(rooms,false),"unbound target");
            room.Owner=new IntPtr(23);
            Check(Quiet.CanPause(rooms,false),"bound target");
            room.Members.Clear();
            Check(!Quiet.CanPause(rooms,false),"last target removed");
            Check(Quiet.CanPause(rooms,true),"resume after last target removed");
        }
    }
    private static void ScrollControls()
    {
        var s=new PreviewScroll();
        for(int i=0;i<8;i++)s.Step(1,true);
        Check(!s.Automatic && s.Position==-3,"precision wheel");
        s.Follow(150,true);
        Check(s.Position==-3,"manual takeover");
        s.Step(-1200,true);
        Check(s.Position==178,"upper bound");
        s.Toggle(true,-57);
        s.Follow(-57,true);
        Check(s.AutoActive(true) && s.Position==178,"resume here");
        s.Follow(81,true);
        Check(s.Position==178,"resume stays inside");
        s.Step(120,true);
        Check(s.Position==133,"first step after overflow");
        s.Rewind();
        s.Step(1200,false);
        Check(s.Position==-240,"main scene lower bound");
        s.Toggle(true,45);
        s.Follow(-57,false);
        Check(s.Position==-240,"main scene resume");
        Check(!s.AutoActive(false),"end has no rolling");
        s.Toggle(false,0);
        s.Rewind();s.Follow(42,true);
        Check(s.Position==42 && s.AutoActive(true),"single click restart after end");
    }
    internal static void Run()
    {
        PauseEligibility();ScrollControls();
        const string command="\"C:\\App Folder\\QuietView-6.1.exe\" /tray";
        const string old="\"D:\\tools\\QuietView-6.exe\" /tray";
        string stored=null;
        int calls=0,errors=0;
        bool refuse=false,failRead=false,ignore=false,ready=false;
        using(var panel=new CheckBox())
        using(var hint=new Label())
        using(var item=new ToolStripMenuItem())
        {
            var setting=new StartupLink(panel,hint,item,command,
                delegate{if(failRead)throw new UnauthorizedAccessException();return stored;},
                delegate(string before,string after){
                    calls++;
                    if(stored!=before)return false;
                    if(refuse)throw new UnauthorizedAccessException();
                    if(!ignore)stored=after;
                    return true;
                },delegate{errors++;},delegate{return ready;});
            panel.CheckedChanged+=delegate{setting.Apply();};
            setting.Refresh();setting.Refresh();
            Check(!item.Checked && !panel.Checked && calls==0 && stored==null,"default, no writes");
            item.PerformClick();
            Check(calls==0 && stored==null,"ignore click while editing");
            ready=true;
            item.PerformClick();
            Check(item.Checked && panel.Checked && stored==command && calls==1,"enable via menu");
            panel.Checked=false;
            Check(!item.Checked && !panel.Checked && stored==null && calls==2,"disable via panel");
            panel.Checked=true;item.PerformClick();
            Check(!item.Checked && !panel.Checked && stored==null && calls==4,"disable via menu");
            stored=old;setting.Refresh();
            Check(item.Enabled && !item.Checked && item.Text.Contains("旧路径") && stored==old && calls==4,"older path");
            item.PerformClick();
            Check(item.Checked && panel.Checked && stored==command && calls==5,"replace explicit");
            stored="unrelated";item.PerformClick();
            Check(stored=="unrelated" && !item.Enabled && !panel.Enabled && errors==1,"external edit");
            stored=null;setting.Refresh();refuse=true;item.PerformClick();
            Check(!panel.Checked && !item.Checked && stored==null && errors==2,"write denied");
            refuse=false;ignore=true;panel.Checked=true;
            Check(!item.Checked && !panel.Checked && errors==3,"write not persisted");
            failRead=true;setting.Refresh();
            Check(!item.Enabled && !panel.Enabled && calls==8,"read denied");
            failRead=false;stored=command;setting.Refresh();
            Check(item.Enabled && panel.Enabled && item.Checked && panel.Checked && calls==8,"refresh recovery");
            foreach(string path in new[]{@"C:\Downloads\爱与和平-8.2",@"C:\Apps\爱与和平",@"D:\other\QuietView-7"})
            {
                stored="\""+path+".exe\" /tray";setting.Refresh();
                Check(item.Enabled && !item.Checked && item.Text.Contains("旧路径") && calls==8,"legacy update: "+path);
            }
            foreach(string path in new[]{@"D:\external\QuietView-other",@"C:\apps\爱与和平-8..1",@"C:QuietView-8.2",@"\QuietView"})
            {
                stored="\""+path+".exe\" /tray";setting.Refresh();item.PerformClick();
                Check(!item.Enabled && !item.Checked && calls==8,"unrelated or relative path: "+path);
            }
            Check(!panel.IsHandleCreated && !hint.IsHandleCreated,"no UI handles");
        }
        Console.WriteLine("PASS pause eligibility, preview wheel and restart, tray startup sync, older paths, conflicts and recovery (fake store)");
    }
}
