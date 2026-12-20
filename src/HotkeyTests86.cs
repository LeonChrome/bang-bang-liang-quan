using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

// No system hotkeys, UI windows, clipboard access, or real settings in these tests.
internal static class HotkeyTests86
{
    private static void Check(bool ok,string reason)
    {
        if(!ok)throw new Exception("Hotkey86: "+reason);
    }
    private sealed class Fake
    {
        internal readonly Dictionary<int,IntPtr> bound=new Dictionary<int,IntPtr>();
        internal IntPtr occupied;
        internal int calls,releaseFailure;
        internal bool Register(int id,uint mods,uint key)
        {
            calls++;
            Check((id==1 || id==5) && !bound.ContainsKey(id),"duplicate or reserved id");
            Check((mods&0x4000)!=0 && (mods&~0x4007U)==0,"repeat protection");
            var message=Param(key,mods&7);
            if(message==occupied || bound.ContainsValue(message))return false;
            bound.Add(id,message);return true;
        }
        internal bool Unregister(int id)
        {
            if(releaseFailure==id){releaseFailure=0;return false;}
            Check(bound.Remove(id),"unregister missing id");return true;
        }
    }
    private static IntPtr Param(uint key,uint mods){return new IntPtr((key<<16)|mods);}
    private static void Rules()
    {
        const Keys both=Keys.Alt|Keys.Control;
        foreach(Keys chord in new[]{Keys.None,Keys.G,Keys.Shift|Keys.B,Keys.Alt|Keys.Tab,
            Keys.Control|Keys.V,Keys.Control|Keys.W,Keys.Alt|Keys.F4,Keys.Control|Keys.F4,
            both|Keys.F8,both|Keys.F9,both|Keys.F10,both|Keys.F12,both|Keys.LWin,both|Keys.Delete,
            Keys.Control|Keys.NumPad1,Keys.Control|Keys.J|(Keys)0x080000})
            Check(Hotkey86.Validate(chord)!=null,"accepted "+chord);
        foreach(Keys chord in new[]{Hotkey86.Default,Keys.Control|Keys.K,Keys.Alt|Keys.Q,
            Keys.Control|Keys.Shift|Keys.D0,both|Keys.Shift|Keys.F11,both|Keys.F1})
            Check(Hotkey86.Validate(chord)==null,"rejected "+chord);
        Check(Hotkey86.Format(Hotkey86.Default)=="Ctrl + Alt + F7" &&
            Hotkey86.Format(Keys.Alt|Keys.Shift|Keys.D9)=="Alt + Shift + 9","key labels");
    }
    private static void Settings(string file)
    {
        var os=new Fake();
        const Keys newKey=Keys.Control|Keys.Shift|Keys.K;
        var defaultParam=Param((uint)Keys.F7,3);
        var newParam=Param((uint)Keys.K,6);
        using(var h=new Hotkey86(file,os.Register,os.Unregister))
        {
            Check(os.calls==0 && !h.Active && h.TrySave(newKey)!=null,"constructor side effects");
            h.Start();h.Start();
            Check(h.Active && h.Chord==Hotkey86.Default && h.Error==null && h.Accepts(1,defaultParam) && h.Accepts(1,Param((uint)Keys.F7,0x4003)),"default");
            Check(!h.Accepts(2,defaultParam) && !h.Accepts(1,IntPtr.Zero) &&
                !h.Accepts(1,Param((uint)Keys.F7,7)) && !h.Accepts(1,newParam),"unrelated notifications");
            Check(h.TrySave(Hotkey86.Default)==null && h.TrySave(Keys.Control|Keys.Alt|Keys.F10)!=null &&
                os.calls==1 && !File.Exists(file),"unchanged or reserved shortcut");
            os.occupied=newParam;
            Check(h.TrySave(newKey)!=null && h.Accepts(1,defaultParam) && os.bound.Count==1 &&
                h.Chord==Hotkey86.Default && !File.Exists(file),"conflict must preserve original");
            os.occupied=IntPtr.Zero;
            Check(h.TrySave(newKey)==null && h.Chord==newKey && h.Accepts(5,newParam) &&
                !h.Accepts(1,defaultParam) && os.bound.Count==1 && File.Exists(file),"switch without restart");
            byte[] prior=File.ReadAllBytes(file);
            // Exclusive lock fails before staging. A read-only share permits the
            // comparison and temp file, then blocks replacement on Windows.
            foreach(var access in new[]{FileShare.None,FileShare.Read})
            using(var locked=new FileStream(file,FileMode.Open,FileAccess.Read,access))
            {
                Check(h.TrySave(Hotkey86.Default)!=null && h.Accepts(5,newParam) &&
                    os.bound.Count==1 && os.bound[5]==newParam,"rollback after save failure");
            }
            Check(Convert.ToBase64String(prior)==Convert.ToBase64String(File.ReadAllBytes(file)),
                "rollback must preserve saved value");
            Check(Directory.GetFiles(Path.GetDirectoryName(file)).Length==1,"orphan temp file");
        }
        Check(os.bound.Count==0,"release on dispose");
        os.occupied=newParam;
        using(var h=new Hotkey86(file,os.Register,os.Unregister))
        {
            h.Start();
            Check(!h.Active && h.Chord==newKey && h.Error!=null && !h.Accepts(1,newParam),"in-use after restart");
            os.occupied=IntPtr.Zero;
            Check(h.TrySave(newKey)==null && h.Active && h.Error==null && h.Accepts(1,newParam),"retry startup conflict");
            os.releaseFailure=1;
            Check(h.TrySave(Hotkey86.Default)==null && h.Accepts(5,defaultParam) &&
                !h.Accepts(1,newParam),"ignore stale key when release failed");
            Check(h.TrySave(Keys.Alt|Keys.J)==null && !h.Accepts(1,newParam) &&
                h.Accepts(1,Param((uint)Keys.J,1)) && os.bound.Count==1,"reused id");
            h.Dispose();h.Start();
            Check(!h.Active && h.TrySave(newKey)!=null && os.bound.Count==0,"disposed lifecycle");
        }
        using(var h=new Hotkey86(file,os.Register,os.Unregister))
        {
            h.Start();
            Check(h.Active && h.Chord==(Keys.Alt|Keys.J),"restart persisted key");
            File.WriteAllBytes(file,new byte[]{4,5,6});
            Check(h.TrySave(newKey)!=null && h.Chord==(Keys.Alt|Keys.J) &&
                File.ReadAllBytes(file).Length==3,"don't overwrite changed file");
        }
        using(var h=new Hotkey86(file,os.Register,os.Unregister))
        {
            h.Start();
            Check(!h.Active && h.Error!=null && os.bound.Count==0,"invalid settings auto-registered");
            Check(h.TrySave(Hotkey86.Default)==null && h.Active,"explicit repair");
        }
        using(var h=new Hotkey86(file,os.Register,os.Unregister))
        {
            using(var locked=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.None))h.Start();
            Check(!h.Active && h.Error!=null && h.TrySave(newKey)==null && h.Active,"transient settings failure");
        }
        Check(os.bound.Count==0,"leaked registrations");
    }
    internal static void Run()
    {
        Rules();
        string folder=Path.Combine(Path.GetTempPath(),"lp86-key-"+Guid.NewGuid().ToString("N"));
        string file=Path.Combine(folder,"test.qvk");
        try{Settings(file);}
        finally{File.Delete(file);if(Directory.Exists(folder))Directory.Delete(folder);}
        Console.WriteLine("PASS custom add shortcut: reserved keys, simulated conflicts, rollback, restart, retry and stale messages");
    }
}
