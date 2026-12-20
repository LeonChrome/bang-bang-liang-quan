using System;
using System.IO;

internal static class PreferencesTests84
{
    private static void Check(bool ok,string reason)
    {
        if(!ok)throw new Exception("Preferences84: "+reason);
    }
    private static void Refuses(Action action)
    {
        try{action();}
        catch(IOException){return;}
        catch(InvalidDataException){return;}
        throw new Exception("Preferences84: unexpected write");
    }
    private static bool Defaults(Preferences84 p)
    {
        return !p.Enabled && p.Mirror && p.Follow && p.Mode==Mood.Quiet;
    }
    private static void Verify(string file)
    {
        var initial=Preferences84.Load(file);
        Check(initial.Available && Defaults(initial),"fresh install");
        initial.Save(false,false,false,Mood.Dim);
        Check(!Directory.Exists(Path.GetDirectoryName(file)),"opt-out must not create a directory");
        var other=Preferences84.Load(file);
        initial.Save(true,true,false,Mood.Dim);
        Refuses(delegate{other.Save(true,true,true,Mood.Hide);});
        Check(Defaults(other),"failed first save");
        foreach(bool mirror in new[]{true,false})
        foreach(bool follow in new[]{true,false})
        foreach(Mood mode in new[]{Mood.Quiet,Mood.Dim,Mood.Hide})
        {
            initial.Save(true,mirror,follow,mode);
            var loaded=Preferences84.Load(file);
            Check(loaded.Available && loaded.Enabled && loaded.Mirror==mirror && loaded.Follow==follow &&
                loaded.Mode==(mirror?mode:Mood.Quiet),"round trip");
        }
        initial.Save(true,true,true,Mood.Hide);
        using(var locked=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.None))
        {
            Check(!Preferences84.Load(file).Available,"exclusive lock");
            Refuses(delegate{initial.Save(true,true,false,Mood.Dim);});
            Refuses(delegate{initial.Save(false,true,true,Mood.Quiet);});
            Check(initial.Enabled && initial.Mode==Mood.Hide && initial.Follow,"failed write retained old state");
        }
        Check(Directory.GetFiles(Path.GetDirectoryName(file)).Length==1,"temp file leaked");
        var newer=Preferences84.Load(file);
        newer.Save(true,true,false,Mood.Quiet);
        Refuses(delegate{initial.Save(true,true,false,Mood.Dim);});
        Refuses(delegate{initial.Save(false,true,true,Mood.Quiet);});
        Check(initial.Enabled && initial.Mode==Mood.Hide && !Preferences84.Load(file).Follow,"changed file");
        newer.Save(false,true,true,Mood.Dim);
        Check(Defaults(newer) && !File.Exists(file),"disable");
        newer.Save(true,true,true,Mood.Hide);
        var edited=File.ReadAllBytes(file);edited[edited.Length-1]^=1;
        foreach(byte[] data in new[]{edited,new byte[0],new byte[64],new byte[16385]})
        {
            File.WriteAllBytes(file,data);
            var bad=Preferences84.Load(file);
            Check(!bad.Available && Defaults(bad),"safe fallback for invalid data");
            Refuses(delegate{bad.Save(true,true,true,Mood.Quiet);});
            Refuses(delegate{bad.Save(false,true,true,Mood.Quiet);});
            Check(Convert.ToBase64String(data)==Convert.ToBase64String(File.ReadAllBytes(file)),"invalid file overwritten");
        }
        File.Delete(file);
        Refuses(delegate{newer.Save(true,true,true,Mood.Hide);});
        newer.Save(false,true,true,Mood.Quiet);
        Check(Defaults(newer),"disable after external removal");
    }
    internal static void Run()
    {
        string folder=Path.Combine(Path.GetTempPath(),"lp84-view-"+Guid.NewGuid().ToString("N"));
        string file=Path.Combine(folder,"test.qvp");
        try{Verify(file);}
        finally{File.Delete(file);if(Directory.Exists(folder))Directory.Delete(folder);}
        Console.WriteLine("PASS isolated display preferences: opt-in, 12 combinations, lock, changed file, integrity, remove and disable");
    }
}
