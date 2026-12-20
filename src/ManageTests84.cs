using System;
using System.Collections.Generic;
using System.Windows.Forms;

// Uses only synthetic lists and unshown controls. No real account or clipboard.
internal static class ManageTests84
{
    internal static void Run(){Manage.CheckEditor84();}
}

internal sealed partial class Manage
{
    private static void Check84(bool ok,string why)
    {
        if(!ok)throw new Exception("Editor 8.4: "+why);
    }
    private static Avatar Example84(int n,string label)
    {
        byte[] pixels=new byte[16*16*4];new Random(n).NextBytes(pixels);
        return new Avatar{X=7,Y=23,W=16,H=16,Pixels=pixels,Note=label,Imported=true,Celebrated=true};
    }
    internal static void CheckEditor84()
    {
        using(var first=new Room(1,"周末骑行"))
        using(var second=new Room(2,"Friday"))
        {
            var lists=new List<Room>{first,second};
            var a=Example84(4,"山雀");var b=Example84(8,"橘子");var c=Example84(10,"blue");
            var source=(byte[])b.Pixels.Clone();
            first.Members.Add(Example84(9,"蓝天"));second.Members.AddRange(new[]{a,b,c});
            int commits=0;
            Action<Room,Avatar> removeOne=delegate(Room r,Avatar item)
            {
                Check84(r.Members.Remove(item),"selection mismatch");
                Array.Clear(item.Pixels,0,item.Pixels.Length);
            };
            byte[] pending;
            using(var form=new Manage(lists,removeOne,delegate{return 3;},delegate{commits++;return true;}))
            {
                form.search.Text="  FrI ";
                Check84(form.SelectedRoom==second && form.left.Items.Count==1,"name search");
                form.search.Text="橘";
                Check84(form.SelectedAvatar==b && form.dropIcon.Enabled,"note selection");
                form.DeleteSelection(false);
                Check84(commits==1 && form.undo.Enabled && form.SelectedRoom==second &&
                    first.Members.Count==1 && second.Members.Count==2 && !form.dropIcon.Enabled &&
                    Array.TrueForAll(b.Pixels,v=>v==0),"filtered removal and clearing");
                Message msg=new Message();
                form.ProcessCmdKey(ref msg,Keys.Control|Keys.Z);
                var restored=second.Members[1];
                Check84(commits==2 && second.Members.Count==3 && second.Members[0]==a && second.Members[2]==c &&
                    restored.Note==b.Note && restored.Celebrated && restored.Imported && restored.X==7 && restored.Y==23 &&
                    PixelBytes.Equal(restored.Pixels,source) && !form.undo.Enabled,"undo metadata and index");
                form.search.Text="missing";
                Check84(form.SelectedRoom==null && !form.paste.Enabled && !form.dropRoom.Enabled && !form.snap.Enabled && !form.align.Enabled,"no selection on empty filter");
                form.ProcessCmdKey(ref msg,Keys.Escape);
                Check84(form.SelectedRoom==second && form.left.Items.Count==2,"clear filter");
                form.search.Text="BLU";form.DeleteSelection(false);
                pending=form.undoAvatar.Pixels;
                form.left.SelectedItem=first;
                Check84(!form.undo.Enabled && Array.TrueForAll(pending,v=>v==0),"switch clears undo");
                form.left.SelectedItem=second;form.right.SelectedIndex=0;form.DeleteSelection(false);
                pending=form.undoAvatar.Pixels;
                form.right.SelectedIndex=0;form.DeleteSelection(false);
                Check84(Array.TrueForAll(pending,v=>v==0) && second.Members.Count==0,"single undo slot");
                form.UndoRemoval();
                Check84(second.Members.Count==1 && second.Members[0].Note=="橘子","undo last");
                form.DeleteSelection(false);
                for(int j=0;j<12;j++)second.Members.Add(Example84(88+j,"full"));
                form.UndoRemoval();
                Check84(second.Members.Count==12 && !form.undo.Enabled,"no undo into full list");
                form.SelectRoom();form.right.SelectedIndex=2;form.DeleteSelection(false);
                pending=form.undoAvatar.Pixels;
                lists.Remove(second);form.UndoRemoval();
                Check84(second.Members.Count==11 && Array.TrueForAll(pending,v=>v==0),"removed room rejected");
                lists.Add(second);form.Reload(1);
                form.right.SelectedIndex=0;form.DeleteSelection(false);
                pending=form.undoAvatar.Pixels;
            }
            Check84(Array.TrueForAll(pending,v=>v==0),"dispose clears undo");
        }
        Console.WriteLine("PASS list search, filtered removal, Ctrl+Z, last member, stale/full list refusal, temporary pixel wipe");
    }
}
