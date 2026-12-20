using System;
using System.Collections.Generic;
using System.IO;

// All files in this suite are synthetic, and live under a unique test directory.
internal static class ArchiveTests83
{
    private static void Check(bool ok,string why)
    {
        if(!ok)throw new Exception("Archive83: "+why);
    }
    private static void Reject<T>(Action action,string why) where T:Exception
    {
        try{action();}catch(T){return;}
        throw new Exception("Archive83 accepted "+why);
    }
    private static Avatar Icon(string label,byte color)
    {
        var pix=new byte[16*16*4];
        for(int i=0;i<pix.Length;i+=4){pix[i]=color;pix[i+3]=255;}
        return new Avatar{Note=label,W=16,H=16,Pixels=pix};
    }
    private static void ExpectFile(string path,int count,string first)
    {
        var read=ListArchive.Read(path);
        try
        {
            Check(read.Count==1 && read[0].Members.Count==count,"saved count");
            if(count>0)Check(read[0].Members[0].Note==first,"saved identity");
        }
        finally{foreach(var r in read)r.Dispose();}
    }
    private static void Verify(string file,string backup)
    {
        using(var room=new Room(1,"测试群"))
        {
            room.Members.Add(Icon("甲",11));
            room.Members.Add(Icon("乙",22));
            var lists=new List<Room>{room};
            string key=Quiet.CommitRemembered(file,lists,null);
            ListArchive.Save(backup,lists);
            room.Members.RemoveAt(0);
            using(var opened=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.None))
                Reject<IOException>(delegate{Quiet.CommitRemembered(file,lists,key);},"locked file");
            ExpectFile(file,2,"甲");
            key=Quiet.CommitRemembered(file,lists,key);
            ExpectFile(file,1,"乙");
            ExpectFile(backup,2,"甲");
            room.Members.Clear();
            key=Quiet.CommitRemembered(file,lists,key);
            ExpectFile(file,0,null);
            room.Members.Add(Icon("丙",33));
            key=Quiet.CommitRemembered(file,lists,key);
            ExpectFile(file,1,"丙");
            key=Quiet.CommitRemembered(file,new List<Room>(),key);
            Check(System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(file))=="QVEMPTY1","empty marker");
            // External replacement must never be overwritten or silently deleted.
            ListArchive.Save(file,lists);
            Reject<IOException>(delegate{Quiet.CommitRemembered(file,lists,key);},"external overwrite");
            Reject<IOException>(delegate{Quiet.RemoveRemembered(file,key);},"external delete");
            ExpectFile(file,1,"丙");
            File.Delete(file);
            Quiet.RemoveRemembered(file,key);
            key=Quiet.CommitRemembered(file,lists,null);
            Quiet.RemoveRemembered(file,key);
            Check(!File.Exists(file),"disable remember");
            var merged=ListArchive.ReadForAppend(backup,lists);
            Check(merged.Count==1 && merged[0].Members.Count==2 && lists.Count==1,"draft append");
            foreach(var r in merged)r.Dispose();
            while(lists.Count<ListArchive.MaxRooms)lists.Add(room);
            ListArchive.Validate(lists);
            Reject<InvalidDataException>(delegate{ListArchive.ReadForAppend(backup,lists);},"append beyond capacity");
            Check(lists.Count==ListArchive.MaxRooms && room.Members.Count==1,"rejected append touched existing lists");
            room.Label="群\uD800";
            Reject<InvalidDataException>(delegate{ListArchive.Validate(lists);},"split surrogate");
            room.Label="群";
            var large=new Avatar{W=640,H=640,Pixels=new byte[640*640*4]};
            room.Members.Add(large);
            Reject<InvalidDataException>(delegate{ListArchive.Validate(lists);},"oversize archive");
        }
    }
    internal static void Run()
    {
        string folder=Path.Combine(Path.GetTempPath(),"lp83-"+Guid.NewGuid().ToString("N"));
        string file=Path.Combine(folder,"auto.qvl"),backup=Path.Combine(folder,"backup.qvl");
        Directory.CreateDirectory(folder);
        try
        {
            Verify(file,backup);
            Check(Directory.GetFiles(folder).Length==1,"unused recovery file");
        }
        finally{File.Delete(file);File.Delete(backup);Directory.Delete(folder);}
        Console.WriteLine("PASS synthetic archive: remove one/last, re-add, clear, locked retry, external replacement, disable, append and capacity");
    }
#if ARCHIVE83
    public static void Main(){Run();}
#endif
}
