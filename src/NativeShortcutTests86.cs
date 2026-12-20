using System;
using System.IO;
using System.Windows.Forms;

internal static class NativeShortcutTests86
{
    private static void Check(bool ok,string step)
    {
        if(!ok)throw new Exception("Shortcut check failed at "+step);
    }
    // Two offscreen test handles. Neither keyboard input nor application data is used.
    internal static void Run(IntPtr owner,IntPtr peer)
    {
        const Keys mods=Keys.Control|Keys.Alt|Keys.Shift;
        const int id=103;
        Keys first=Keys.None,second=Keys.None;
        string folder=Path.Combine(Path.GetTempPath(),"lp86-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path=Path.Combine(folder,"hotkey.qvk");
        bool held=false;
        try
        {
            for(int i=0;i<11;i++)
            {
                Keys key=Keys.F11-i;
                if(!Native.RegisterHotKey(peer,id,0x4007,(uint)key))
                {
                    int code=System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                    if(i==0)Console.WriteLine("Win32 probe result: "+code);
                    continue;
                }
                held=true;
                if(first==Keys.None)
                {
                    first=mods|key;
                    Check(Native.UnregisterHotKey(peer,id),"release initial probe");held=false;
                }
                else{second=mods|key;break;}
            }
            if(second==Keys.None){Console.WriteLine("SKIP Windows did not allow two test registrations (restricted desktop or occupied shortcuts)");return;}
            using(var seed=new Hotkey86(path,delegate{return true;},delegate{return true;}))
            {
                seed.Start();Check(seed.TrySave(first)==null,"prepare isolated profile");
            }
            using(var hot=new Hotkey86(owner,path))
            {
                hot.Start();
                Check(hot.Active && hot.Chord==first,"register from isolated file");
                int attempts=0;
                using(var form=new KeyDialog86(first,null,"",delegate(Keys k){attempts++;return hot.TrySave(k);},96))
                {
                    form.SelectChord(Keys.Control|Keys.Alt|Keys.F9);form.Commit();
                    Check(attempts==0 && form.DialogResult==DialogResult.None,"reject built-in shortcut");
                    form.SelectChord(second);form.Commit();
                    Check(attempts==1 && form.DialogResult==DialogResult.None && hot.Active && hot.Chord==first,"native collision");
                    if(Native.RegisterHotKey(peer,id+1,0x4007,(uint)(first&Keys.KeyCode)))
                    {
                        Native.UnregisterHotKey(peer,id+1);
                        throw new Exception("The conflicting shortcut replaced the original.");
                    }
                    Check(Native.UnregisterHotKey(peer,id),"release conflicting registration");held=false;
                    form.Commit();
                    Check(attempts==2 && form.DialogResult==DialogResult.OK && hot.Chord==second,"retry in same dialog");
                    Check(Native.RegisterHotKey(peer,id,0x4007,(uint)(first&Keys.KeyCode)),"old registration freed");held=true;
                }
            }
            using(var again=new Hotkey86(owner,path))
            {
                again.Start();Check(again.Active && again.Chord==second,"persist after restart");
            }
            Console.WriteLine("PASS Win32 RegisterHotKey: two offscreen windows, reserved key, native collision, retain previous, retry, release and reload");
        }
        finally
        {
            if(held)Native.UnregisterHotKey(peer,id);
            if(File.Exists(path))File.Delete(path);
            Directory.Delete(folder);
        }
    }
}
