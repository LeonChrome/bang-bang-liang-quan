using System;
using System.Collections.Generic;
using System.Drawing;

// Synthetic members, no capture, no visible forms, no archive writes.
internal static class PassEditorTests85
{
    internal static void Run(){Manage.CheckPass85();}
}

internal sealed partial class Manage
{
    private static void PassAssert(bool ok,string why)
    {
        if(!ok)throw new Exception("Editor 8.5: "+why);
    }
    internal static void CheckPass85()
    {
        using(var draft=new Room(1,"未绑定"))
        using(var room=new Room(2,"骑行"))
        using(var empty=new Room(3,"空名单"))
        {
            room.Owner=new IntPtr(11);empty.Owner=new IntPtr(12);
            var a=Example84(16,"山雀");
            room.Members.Add(a);draft.Members.Add(Example84(17,"橘子"));
            int saves=0,updates=0;
            using(var d=new Manage(new List<Room>{draft,room,empty},
                delegate(Room r,Avatar x){r.Members.Remove(x);Array.Clear(x.Pixels,0,x.Pixels.Length);},
                delegate{return 4;},delegate{saves++;return true;},null,delegate{updates++;}))
            {
                d.right.SelectedIndex=0;
                PassAssert(!d.passRoom.Enabled && !d.passIcon.Enabled,"unbound");
                d.left.SelectedItem=empty;
                PassAssert(!d.passRoom.Enabled && !d.passIcon.Enabled,"empty");
                d.search.Text="山雀";
                PassAssert(d.passRoom.Enabled && d.passIcon.Enabled && d.SelectedAvatar==a,"filtered");
                d.ChangePass(room,a,5);
                PassAssert(a.PassUntil>Pass85.Now && room.PassUntil==0 && d.passIcon.BackColor==Theme.Gold,"personal");
                d.ChangePass(room,null,0);
                d.ChangePass(room,a,-1);
                PassAssert(room.PassUntil==long.MaxValue && a.PassUntil==0 && d.passRoom.BackColor==Theme.Gold,"group independent");
                d.ChangePass(room,a,60);
                long until=a.PassUntil;
                d.ChangePass(room,null,-1);
                PassAssert(room.PassUntil==0 && a.PassUntil==until && until>Pass85.Now && updates==5 && saves==0,"no archive write");
                d.DeleteSelection(false);
                PassAssert(d.undo.Enabled && !d.passIcon.Enabled && !d.passRoom.Enabled,"empty after removal");
                d.UndoRemoval();
                var restored=room.Members[0];
                d.ChangePass(room,a,-1);
                PassAssert(restored!=a && restored.PassUntil==until && saves==2 && updates==5,"undo and stale menu");
                restored.PassUntil=0;d.RefreshPass(false);
                PassAssert(d.passIcon.BackColor==Color.White && !d.hint.Text.Contains("放行至"),"expiry refresh");
                d.ChangePass(room,restored,15);
                d.DeleteSelection(false);d.undoAvatar.PassUntil=-1;d.UndoRemoval();
                PassAssert(room.Members[0].PassUntil==0,"expired undo");
                d.search.Text="missing";
                PassAssert(!d.passIcon.Enabled && !d.passRoom.Enabled,"no search results");
            }
        }
        Console.WriteLine("Pass editor 8.5 OK");
    }
}
