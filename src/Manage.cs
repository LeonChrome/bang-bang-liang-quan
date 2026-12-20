using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed partial class Manage : Form
{
    private readonly List<Room> rooms;
    private readonly Action<Room,Avatar> remove;
    private readonly Func<int> serial;
    private readonly Func<bool> changed;
    private readonly Action updated;
    private readonly Func<Room,string> runtime;
    private readonly Dictionary<Room,string> paintedStatus=new Dictionary<Room,string>();
    private readonly QButton passRoom=new QButton(),passIcon=new QButton();
    private readonly Timer passClock=new Timer{Interval=500};
    private ContextMenuStrip passMenu;
    private int previousPassCount,previousBindings;
    private long nextPassEnd=long.MaxValue;
    private string passNotice;
    private bool failedSave;
    private readonly Color paper=Theme.Paper,ink=Theme.Ink,accent=Theme.Red,muted=Theme.Sub,tint=Theme.Wash,line=Theme.Line;
    private readonly Label heading=new Label(), hint=new Label(), groups=new Label(), members=new Label(), footer=new Label();
    private readonly ListBox left=new ListBox(), right=new ListBox();
    private readonly TextBox search=new TextBox{BorderStyle=BorderStyle.None,MaxLength=48,AccessibleName="搜索名单名称或头像备注"};
    private readonly QButton erase=new QButton{Text="×",AccessibleName="清除搜索",Outside=Color.White},
        undo=new QButton{Text="撤销移除  Ctrl+Z",AccessibleName="撤销上一次移除头像",Enabled=false};
    private readonly EmptyPane noMatch=new EmptyPane("people","没有找到匹配的名单","请更换关键词，或按 Esc 清除搜索");
    private Room lastSelection;
    private const string Tips="Ctrl + F 搜索名单或备注。也可用 Ctrl + V 粘贴头像截图。";
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr window,int message,IntPtr param,string text);
    private readonly EmptyPane noLists=new EmptyPane("people","还没有名单","新建名单，或先添加一个头像"),
        noIcons=new EmptyPane("user","添加第一个头像","可以点选、导入或粘贴图片");
    private readonly Button dropRoom=new QButton(), dropIcon=new QButton(), done=new QButton(),align=new QButton(),
        create=new QButton(),rename=new QButton(),snap=new QButton(),photo=new QButton(),paste=new QButton(),
        load=new QButton(),save=new QButton(),edit=new QButton();
    public Room Rebind {get;private set;}
    private readonly List<Font> fonts=new List<Font>();
    private int dpi=96;
    private bool loading,taking;

    public Manage(List<Room> rooms,Action<Room,Avatar> remove,Func<int> serial,Func<bool> changed=null,Room initial=null,Action updated=null,Func<Room,string> runtime=null)
    {
        this.rooms=rooms;this.remove=remove;this.serial=serial;this.changed=changed;this.updated=updated;this.runtime=runtime;
        Text="爱与和平  ·  管理名单";Icon=Theme.AppIcon;DoubleBuffered=true;
        AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.CenterParent;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MinimizeBox=MaximizeBox=ShowInTaskbar=false;
        BackColor=paper;
        heading.Text="管理名单";
        Controls.Add(noLists);Controls.Add(noIcons);Controls.Add(noMatch);
        search.BackColor=Color.White;search.ForeColor=ink;
        // EM_SETCUEBANNER 只发给本对话框自己的搜索框。
        search.HandleCreated+=delegate{SendMessage(search.Handle,0x1501,new IntPtr(1),"名单名或备注");};
        search.TextChanged+=delegate{if(!loading)RefreshList(SelectedRoom??lastSelection,true);};
        search.GotFocus+=delegate{Invalidate();};search.LostFocus+=delegate{Invalidate();};
        Controls.Add(search);
        foreach(var label in new[] {heading,hint,groups,members,footer})
        {
            label.TextAlign=ContentAlignment.MiddleLeft;
            label.ForeColor=label==hint || label==footer ? muted : ink;
            label.UseMnemonic=false;label.AutoEllipsis=true;
            Controls.Add(label);
        }
        foreach(var box in new[]{left,right})
        {
            box.IntegralHeight=false;box.BorderStyle=BorderStyle.None;
            box.DrawMode=DrawMode.OwnerDrawFixed;box.BackColor=Color.White;
            box.DrawItem+=DrawRow;Controls.Add(box);
        }
        left.AccessibleName="群聊名单";
        right.AccessibleName="名单中的头像";
        left.SelectedIndexChanged+=delegate{if(!loading && SelectedRoom!=lastSelection)SelectRoom();};
        right.SelectedIndexChanged+=delegate{
            dropIcon.Enabled=edit.Enabled=SelectedAvatar!=null;
            if(!loading)RefreshPass(true);
        };
        left.DoubleClick+=delegate{Rename(false);};
        right.DoubleClick+=delegate{Rename(true);};
        foreach(var button in new[]{create,load,save,done,align,passRoom,rename,dropRoom,snap,photo,paste,passIcon,edit,dropIcon,undo,erase})
        {
            bool primary=button==snap;
            button.FlatStyle=FlatStyle.Flat;button.Cursor=Cursors.Hand;
            button.BackColor=primary?accent:Color.White;button.ForeColor=primary?Color.White:ink;
            button.FlatAppearance.BorderColor=primary?accent:line;
            Controls.Add(button);
        }
        dropRoom.ForeColor=dropIcon.ForeColor=Theme.Red;
        erase.Visible=false;erase.ForeColor=muted;
        erase.Click+=delegate{search.Clear();search.Focus();};
        undo.BackColor=Theme.Gold;undo.Click+=delegate{UndoRemoval();};
        ((QButton)create).Symbol="plus";((QButton)snap).Symbol="scope";((QButton)photo).Symbol="photo";
        ((QButton)paste).Symbol="paste";((QButton)done).Symbol="check";((QButton)align).Symbol="box";
        create.Text="新建名单";create.Click+=delegate{NewRoom();};
        save.Text="加密导出";save.Click+=delegate{Archive(true);};
        load.Text="导入名单";load.Click+=delegate{Archive(false);};
        rename.Text="改名";rename.Click+=delegate{Rename(false);};
        edit.Text="编辑备注";edit.Click+=delegate{Rename(true);};
        snap.Text="点选加人";snap.Click+=delegate{CapturePhoto();};
        photo.Text="选择图片";photo.Click+=delegate{Pictures(null,false);};
        paste.Text="粘贴图片";paste.Click+=delegate{Pictures(null,true);};
        dropRoom.Text="删除名单";dropRoom.Click+=delegate{DeleteSelection(true);};
        dropIcon.Text="移除头像";dropIcon.Click+=delegate{DeleteSelection(false);};
        passRoom.Click+=delegate{ShowPass(true);};
        passIcon.Click+=delegate{ShowPass(false);};
        passClock.Tick+=delegate{RefreshPass(false);RefreshRuntime();};
        Shown+=delegate{RefreshPass(true);passClock.Start();};
        align.Click+=delegate{
            Room chosen=SelectedRoom;
            if(chosen==null)return;
            Rebind=chosen;DialogResult=DialogResult.OK;
        };
        done.Text="完成";done.DialogResult=DialogResult.OK;CancelButton=done;
        footer.Text=Tips;
        SetSizes(96);Reload(initial==null?0:rooms.IndexOf(initial));
        // 只有用户主动进入搜索框时 Ctrl+V 才用于文字，初始焦点留给名单操作。
        ActiveControl=SelectedRoom==null?(Control)create:left;
    }
    private void Commit(bool keepUndo=false)
    {
        if(!keepUndo)ForgetRemoval();
        if(changed==null)return;
        failedSave=!changed();
        footer.ForeColor=failedSave?Theme.Red:muted;
        footer.Text=failedSave?"自动保存失败。请加密导出，避免重启后恢复旧名单。":Tips;
    }
    private int U(int n){return (int)Math.Round(n*dpi/96.0);}
    private void Place(Control control,int x,int y,int w,int h,int size,bool bold)
    {
        var f=new Font("Microsoft YaHei UI",U(size),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        control.Font=f;fonts.Add(f);control.SetBounds(U(x),U(y),U(w),U(h));
    }
    private void SetSizes(int scale)
    {
        // Recreating an owner-drawn list on DPI changes can fire a spurious
        // selection change. Preserve object identity and both scroll offsets.
        bool previous=loading;
        Room chosen=SelectedRoom;Avatar icon=SelectedAvatar;
        int groupsTop=left.TopIndex,iconsTop=right.TopIndex;
        loading=true;
        try
        {
            LayoutLists(scale);
            if(chosen!=null && left.Items.Contains(chosen))left.SelectedItem=chosen;
            if(icon!=null && right.Items.Contains(icon))right.SelectedItem=icon;
            if(groupsTop>=0 && groupsTop<left.Items.Count)left.TopIndex=groupsTop;
            if(iconsTop>=0 && iconsTop<right.Items.Count)right.TopIndex=iconsTop;
        }
        finally{loading=previous;}
        if(!loading && chosen!=null)RefreshPass(true);
    }
    private void LayoutLists(int scale)
    {
        SuspendLayout();
        var area=Screen.FromControl(this).WorkingArea;
        int fit=Math.Min((area.Width-32)*96/700,(area.Height-72)*96/395);
        dpi=Math.Min(scale>0?scale:96,Math.Max(72,fit));
        var old=fonts.ToArray();fonts.Clear();
        int h=Math.Min(510,Math.Max(395,(Screen.FromControl(this).WorkingArea.Height-U(68))*96/dpi));
        ClientSize=new Size(U(700),U(h));
        Place(heading,68,12,102,40,22,true);
        Place(search,208,22,111,22,14,false);search.Top=U(15)+(U(35)-search.Height)/2;
        Place(erase,323,19,26,27,17,false);
        Place(save,365,15,104,35,14,true);Place(load,478,15,104,35,14,true);
        Place(done,591,15,85,35,14,true);
        Place(hint,24,57,652,26,13,false);
        Place(groups,24,87,284,26,14,true);Place(members,329,87,347,26,14,true);
        Place(create,24,120,130,35,14,true);Place(align,163,120,145,35,14,true);
        Place(snap,329,120,109,35,14,true);Place(photo,447,120,110,35,14,true);Place(paste,566,120,110,35,14,true);
        Place(left,25,169,282,h-279,14,false);Place(right,330,169,345,h-279,14,false);
        noLists.Bounds=left.Bounds;noIcons.Bounds=right.Bounds;
        noMatch.Bounds=Rectangle.Union(left.Bounds,right.Bounds);
        left.ItemHeight=right.ItemHeight=Math.Min(255,U(64));
        Place(passRoom,24,h-96,114,35,14,true);Place(rename,146,h-96,64,35,14,true);
        Place(dropRoom,218,h-96,90,35,14,true);
        Place(passIcon,329,h-96,119,35,14,true);Place(edit,456,h-96,106,35,14,true);
        Place(dropIcon,570,h-96,106,35,14,true);
        Place(footer,24,h-51,480,35,13,false);
        Place(undo,525,h-51,151,35,13,true);
        foreach(var f in old)f.Dispose();
        ResumeLayout(false);Invalidate(true);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Brand.Mark(e.Graphics,new Rectangle(U(22),U(13),U(38),U(38)));
        Theme.Box(e.Graphics,new Rectangle(U(175),U(15),U(180),U(35)),U(6),Color.White,search.Focused?accent:line);
        var state=e.Graphics.Save();e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using(var p=new Pen(search.Focused?accent:muted,Math.Max(1,1.55f*dpi/96)))
        {
            e.Graphics.DrawEllipse(p,U(186),U(25),U(11),U(11));
            e.Graphics.DrawLine(p,U(195),U(34),U(201),U(40));
        }
        e.Graphics.Restore(state);
        foreach(var box in new[]{left,right})
        {
            var r=box.Bounds;r.Inflate(1,U(5));
            Theme.Box(e.Graphics,r,U(7),Color.White,Theme.Line);
        }
    }
    protected override void OnLoad(EventArgs e){if(DeviceDpi!=dpi)SetSizes(DeviceDpi);base.OnLoad(e);}
    protected override void OnDpiChanged(DpiChangedEventArgs e){base.OnDpiChanged(e);SetSizes(e.DeviceDpiNew);}
    protected override void OnFormClosed(FormClosedEventArgs e){passClock.Stop();ForgetRemoval();base.OnFormClosed(e);}
    protected override void Dispose(bool disposing)
    {
        if(disposing)
        {
            passClock.Dispose();
            if(passMenu!=null){passMenu.Dispose();passMenu=null;}
            ForgetRemoval();
        }
        base.Dispose(disposing);
        if(disposing){foreach(var f in fonts)f.Dispose();fonts.Clear();}
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keys)
    {
        if(taking)return true;
        if(keys==(Keys.Control|Keys.F)){search.Focus();search.SelectAll();return true;}
        if(keys==Keys.Escape && search.TextLength!=0){search.Clear();return true;}
        if(search.Focused && keys==Keys.Enter)
        {
            if(SelectedAvatar!=null)right.Focus();else if(SelectedRoom!=null)left.Focus();
            return true;
        }
        if(!search.Focused && keys==(Keys.Control|Keys.Z) && undo.Enabled){UndoRemoval();return true;}
        if(!search.Focused && keys==(Keys.Control|Keys.V)){if(paste.Enabled)Pictures(null,true);return true;}
        return base.ProcessCmdKey(ref msg,keys);
    }
    private Room SelectedRoom {get{return left.SelectedItem as Room;}}
    private Avatar SelectedAvatar {get{return right.SelectedItem as Avatar;}}
    private static int CountPasses(Room room,long now)
    {
        int count=0;foreach(var a in room.Members)if(a.PassUntil>now)count++;
        return count;
    }
    private static void PassButton(QButton button,string name,bool active,bool canStart)
    {
        button.Enabled=active || canStart;
        button.Text=name+(active?"放行中 ▾":"放行 ▾");
        button.AccessibleName=name+"放行，"+(active?"可结束放行或更改时长":"选择时长");
        button.BackColor=active?Theme.Gold:Color.White;
    }
    // 放行时钟与过滤引擎共用。窗口空闲时只比较状态，不反复重绘头像或重建列表。
    private string CurrentStatus(Room room)
    {
        if(runtime==null || room.Owner==IntPtr.Zero || room.PassUntil>Pass85.Now)return "";
        return runtime(room)??"";
    }
    private void RefreshRuntime()
    {
        if(runtime==null || !left.IsHandleCreated || left.Items.Count==0)return;
        for(int i=Math.Max(0,left.TopIndex);i<left.Items.Count;i++)
        {
            var bounds=left.GetItemRectangle(i);
            if(bounds.Top>=left.ClientSize.Height)break;
            var r=(Room)left.Items[i];string previous;
            if(r.Owner==IntPtr.Zero)continue;
            if(!paintedStatus.TryGetValue(r,out previous) || previous!=CurrentStatus(r))left.Invalidate(bounds);
        }
    }
    private void RefreshPass(bool force)
    {
        if(IsDisposed || Disposing)return;
        long now=Pass85.Now,next=long.MaxValue;
        int total=0,bound=0;
        foreach(var r in rooms)
        {
            if(r.Owner!=IntPtr.Zero)bound++;
            if(r.PassUntil>now){total++;next=Math.Min(next,r.PassUntil);}
            foreach(var a in r.Members)if(a.PassUntil>now){total++;next=Math.Min(next,a.PassUntil);}
        }
        if(!force && next==nextPassEnd && total==previousPassCount && bound==previousBindings)return;
        previousPassCount=total;previousBindings=bound;nextPassEnd=next;
        var room=SelectedRoom;var item=SelectedAvatar;
        bool linked=room!=null && room.Owner!=IntPtr.Zero;
        align.Text=linked?"重新定位此群":"绑定群聊";
        PassButton(passRoom,"整群",room!=null && room.PassUntil>now,linked && room.Members.Count>0);
        PassButton(passIcon,"个人",item!=null && item.PassUntil>now,linked && item!=null);
        if(room!=null && hint.Text==passNotice)
            hint.Text=passNotice=PassSummary(room,item,now);
        left.Invalidate();right.Invalidate();
    }
    private static string PassSummary(Room room,Avatar item,long now)
    {
        if(room.Owner==IntPtr.Zero)return "名单待绑定。绑定后才会应用过滤和放行设置。";
        if(room.Members.Count==0)return "名单中没有头像，当前未过滤此群。";
        bool group=room.PassUntil>now,personal=item!=null && item.PassUntil>now;
        if(personal)return "个人"+Pass85.Text(item.PassUntil)+"。"+
            (group?"整群也在放行，两个时限独立。":"其他成员的设置保持不变。");
        int count=CountPasses(room,now);
        if(group)return "整群"+Pass85.Text(room.PassUntil)+"。"+
            (count==0?"放行期间原文可见，名单仍保留。":"另有 "+count+" 人单独放行，整群放行结束后仍按各自的时限执行。");
        return count==0?"本名单没有临时放行。头像、备注和排序保持不变。":
            "本名单有 "+count+" 人单独放行。选中头像后可更改放行时长。";
    }
    private void ShowPass(bool whole)
    {
        var room=SelectedRoom;var icon=whole?null:SelectedAvatar;
        if(taking || room==null || (!whole && icon==null))return;
        if(passMenu!=null)passMenu.Dispose();
        passMenu=new ContextMenuStrip{ShowImageMargin=false};
        bool active=(whole?room.PassUntil:icon.PassUntil)>Pass85.Now;
        bool canStart=room.Owner!=IntPtr.Zero && room.Members.Count>0;
        if(active)
        {
            passMenu.Items.Add(whole?"结束整群放行":"结束个人放行",null,delegate{ChangePass(room,icon,-1);});
            if(canStart)passMenu.Items.Add(new ToolStripSeparator());
        }
        if(canStart)
        {
            foreach(int value in new[]{5,15,60,0})
            {
                int minutes=value;
                string text=minutes==0?"持续至手动恢复或退出程序":minutes==60?"放行 1 小时":"放行 "+minutes+" 分钟";
                passMenu.Items.Add(text,null,delegate{ChangePass(room,icon,minutes);});
            }
        }
        if(passMenu.Items.Count==0){RefreshPass(true);return;}
        var owner=whole?passRoom:passIcon;
        passMenu.Show(owner,new Point(0,owner.Height));
    }
    // 菜单可保持打开直到过滤状态已过期。只更改打开时选中的对象，不沿用列表索引。
    private void ChangePass(Room room,Avatar icon,int minutes)
    {
        if(IsDisposed || Disposing || taking || room==null || room!=SelectedRoom || !rooms.Contains(room) ||
            (icon!=null && (SelectedAvatar!=icon || !room.Members.Contains(icon))))return;
        if(minutes>=0 && (room.Owner==IntPtr.Zero || room.Members.Count==0))
        {
            RefreshPass(true);hint.Text=passNotice=PassSummary(room,icon,Pass85.Now);return;
        }
        long until=minutes<0?0:Pass85.Until(minutes);
        if(icon==null)room.PassUntil=until;else icon.PassUntil=until;
        // 临时状态不改动存档，也不清掉仍有效的撤销副本。
        if(updated!=null)updated();
        RefreshPass(true);
        hint.Text=passNotice=(minutes<0?(icon==null?"已结束整群放行。":"已结束个人放行。"):"")+
            PassSummary(room,icon,Pass85.Now);
    }
    private static bool ContainsTerm(string text,string term)
    {
        return !String.IsNullOrEmpty(text) && text.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;
    }
    private static bool Matches(Room room,string term)
    {
        return term.Length==0 || ContainsTerm(room.Caption,term) || room.Members.Exists(a=>ContainsTerm(a.Note,term));
    }
    private void Reload(int index)
    {
        Room chosen=rooms.Count==0?null:rooms[Math.Max(0,Math.Min(index,rooms.Count-1))];
        RefreshList(chosen,false);
    }
    private void RefreshList(Room preferred,bool filtering)
    {
        loading=true;left.BeginUpdate();
        string term=search.Text.Trim();
        try
        {
            // 编辑和移除可能令当前名单退出筛选，保留对象本身，绝不按筛选后的下标跳到别的群。
            if(!filtering && (preferred==null || !Matches(preferred,term)))
            {search.Clear();term="";}
            paintedStatus.Clear();left.Items.Clear();
            foreach(var r in rooms)if(Matches(r,term))left.Items.Add(r);
            if(left.Items.Count>0)
                left.SelectedItem=preferred!=null && left.Items.Contains(preferred)?preferred:left.Items[0];
        }
        finally{left.EndUpdate();loading=false;}
        erase.Visible=search.TextLength>0;
        groups.Text="群聊  ·  "+(term.Length>0?left.Items.Count+" / ":"")+rooms.Count+" 份名单";
        save.Enabled=rooms.Count>0;
        SelectRoom(filtering);
    }
    private void SelectRoom(bool locate=true)
    {
        Room room=SelectedRoom;
        if(room!=null)lastSelection=room;
        else if(rooms.Count==0)lastSelection=null;
        if(undoRoom!=null && room!=undoRoom)ForgetRemoval();
        string term=search.Text.Trim();
        bool noResult=room==null && term.Length!=0;
        right.BeginUpdate();right.Items.Clear();
        if(room!=null)foreach(var a in room.Members)right.Items.Add(a);
        right.SelectedIndex=-1;right.EndUpdate();
        members.Text=room==null?"添加头像":room.Caption+"   ·   "+room.Members.Count+" / 12";
        rename.Enabled=dropRoom.Enabled=align.Enabled=room!=null;
        dropIcon.Enabled=edit.Enabled=false;
        if(locate && room!=null && term.Length!=0)
        {
            var match=room.Members.Find(a=>ContainsTerm(a.Note,term));
            if(match!=null)right.SelectedItem=match;
        }
        snap.Enabled=paste.Enabled=photo.Enabled=!noResult && (room==null || room.Members.Count<12);
        align.Text=room==null || room.Owner==IntPtr.Zero?"绑定群聊":"重新定位此群";
        hint.Text=room==null?"点选头像或导入图片即可创建名单，也可以先点「新建名单」起个名字。":
            room.Owner==IntPtr.Zero?"请先点「绑定群聊」，再点群名。没有自动定位时，点任意一个完整的左侧头像校准。":
            "选中头像可单独放行，也可以放行整群。放行期间原文可见，退出程序后自动结束。";
        if(noResult)hint.Text="没有匹配的名单或备注。清除搜索后可继续添加头像。";
        else if(!snap.Enabled)hint.Text="此名单已有 12 个头像。可以移除旧头像，或新建另一份群聊名单。";
        noLists.Visible=!noResult && rooms.Count==0;noIcons.Visible=!noResult && (room==null || room.Members.Count==0);
        noLists.BringToFront();noIcons.BringToFront();
        noMatch.Visible=noResult;if(noResult)noMatch.BringToFront();
        RefreshPass(true);
    }
    private string Ask(string title,string value)
    {
        using(var dialog=new Form{Icon=Theme.AppIcon,Text=title,ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false,
            FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(U(385),U(126)),Font=left.Font,BackColor=paper,AutoScaleMode=AutoScaleMode.None})
        {
            var box=new TextBox{MaxLength=24,Text=value,AccessibleName=title,ForeColor=ink};
            var ok=new QButton{Text="确定",DialogResult=DialogResult.OK,BackColor=accent,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
            var cancel=new QButton{Text="取消",DialogResult=DialogResult.Cancel,BackColor=Color.White,ForeColor=ink,FlatStyle=FlatStyle.Flat};
            box.SetBounds(U(18),U(21),U(349),U(32));
            cancel.SetBounds(U(169),U(70),U(94),U(34));ok.SetBounds(U(273),U(70),U(94),U(34));
            dialog.Controls.AddRange(new Control[]{box,cancel,ok});
            dialog.AcceptButton=ok;dialog.CancelButton=cancel;
            dialog.Shown+=delegate{box.Focus();box.SelectAll();};
            return dialog.ShowDialog(this)==DialogResult.OK?box.Text.Trim():null;
        }
    }
    private void Rename(bool avatar)
    {
        Room r=SelectedRoom;Avatar a=SelectedAvatar;
        if(r==null || (avatar && a==null))return;
        var value=Ask(avatar?"头像备注（只用于管理）":"名单名称（只用于管理）",avatar?a.Note:r.Caption);
        if(value==null)return;
        string old=avatar?a.Note:r.Label;
        if(old==value)return;
        if(avatar)a.Note=value;else r.Label=value;
        try{ListArchive.Validate(rooms);}
        catch(Exception ex){if(avatar)a.Note=old;else r.Label=old;hint.Text=ex.Message;return;}
        Reload(rooms.IndexOf(r));if(avatar)right.SelectedItem=a;
        Commit();
    }
    private void NewRoom()
    {
        if(rooms.Count>=ListArchive.MaxRooms){hint.Text="已达 64 份名单上限。请先整理已有名单。";return;}
        string text=Ask("新建名单（名称可留空）","");
        if(text==null)return;
        var added=new Room(serial(),text);
        rooms.Add(added);
        try{ListArchive.Validate(rooms);}
        catch(Exception ex){rooms.Remove(added);added.Dispose();hint.Text=ex.Message;return;}
        Reload(rooms.Count-1);Commit();
    }
    private Room undoRoom;
    private Avatar undoAvatar;
    private Avatar[] undoPeers;
    private int undoIndex;
    private Rectangle undoMarker;
    private void ForgetRemoval()
    {
        if(undoAvatar==null)return;
        Array.Clear(undoAvatar.Pixels,0,undoAvatar.Pixels.Length);
        undoAvatar=null;undoPeers=null;undoRoom=null;undo.Enabled=false;
    }
    private bool CanUndoRemoval()
    {
        if(undoAvatar==null || undoRoom==null || !rooms.Contains(undoRoom) || SelectedRoom!=undoRoom ||
            undoRoom.Marker!=undoMarker || undoRoom.Members.Count>=12 || undoRoom.Members.Count!=undoPeers.Length ||
            undoIndex<0 || undoIndex>undoPeers.Length)return false;
        for(int i=0;i<undoPeers.Length;i++)if(undoRoom.Members[i]!=undoPeers[i])return false;
        return true;
    }
    private void UndoRemoval()
    {
        if(!CanUndoRemoval())
        {
            ForgetRemoval();hint.Text="名单已经变化，无法撤销此次移除。";return;
        }
        var room=undoRoom;var restored=undoAvatar;
        if(restored.PassUntil<=Pass85.Now)restored.PassUntil=0;
        room.Members.Insert(undoIndex,restored);
        try{ListArchive.Validate(rooms);}
        catch(Exception ex)
        {
            room.Members.RemoveAt(undoIndex);ForgetRemoval();hint.Text=ex.Message;return;
        }
        // 将唯一的像素副本交回名单。关闭管理页时不能再擦除该头像。
        undoAvatar=null;undoRoom=null;undoPeers=null;undo.Enabled=false;
        Commit();Reload(rooms.IndexOf(room));right.SelectedItem=restored;
        hint.Text="已恢复头像和备注，保留原来的顺序。";
        if(restored.PassUntil>Pass85.Now || room.PassUntil>Pass85.Now)
            hint.Text=passNotice="已恢复头像和备注。"+PassSummary(room,restored,Pass85.Now);
    }
    private void DeleteSelection(bool whole)
    {
        Room r=SelectedRoom;Avatar a=whole?null:SelectedAvatar;
        int index=rooms.IndexOf(r);
        if(r==null || !rooms.Contains(r) || (!whole && (a==null || !r.Members.Contains(a))))return;
        if(whole && MessageBox.Show(this,"删除「"+r.Caption+"」及其中的 "+r.Members.Count+
            " 个头像？已启用记住名单时，本机副本会同步更新。","确认删除",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        Avatar similar=whole?null:r.Members.Find(x=>x!=a && AvatarLibrary.Similar(x,a,false));
        ForgetRemoval();
        if(!whole)
        {
            // remove 会清零原像素。仅在本次管理窗口中临时保留最后一次删除。
            undoRoom=r;undoMarker=r.Marker;undoIndex=r.Members.IndexOf(a);
            undoAvatar=AvatarLibrary.Fit(a,new Rectangle(a.X,a.Y,a.W,a.H));
            undoAvatar.Celebrated=a.Celebrated;
            undoAvatar.PassUntil=a.PassUntil;
        }
        try{remove(r,a);}
        catch{ForgetRemoval();throw;}
        if(!whole)
        {
            if(r.Members.Contains(a)){ForgetRemoval();hint.Text="未能移除选中的头像。";return;}
            undoPeers=r.Members.ToArray();undo.Enabled=true;
        }
        Commit(!whole);Reload(index);
        if(whole)hint.Text="已删除所选名单，其他名单保留。";
        else if(similar!=null)
        {
            right.SelectedItem=similar;
            hint.Text="已移除。选中的另一张头像也可能匹配到同一人，确认后可再移除。";
        }
        else hint.Text=r.Members.Count==0?"最后一个头像已移除。空名单已停止过滤，仍可继续加人。":
            "头像已移除。本名单还剩 "+r.Members.Count+" 个头像。";
    }
    private void Archive(bool export)
    {
        const string filter="爱与和平加密名单 (*.qvl)|*.qvl";
        try
        {
            if(export)
            {
                using(var dialog=new SaveFileDialog{Title="导出全部名单 · 仅供本机当前账户使用",Filter=filter,
                    FileName="爱与和平名单.qvl",DefaultExt="qvl",RestoreDirectory=true,OverwritePrompt=true})
                {
                    if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                    ListArchive.Save(dialog.FileName,rooms);
                    hint.Text="已导出全部名单和头像。当前 Windows 账户可重新导入，导入后需要绑定群聊。";
                }
            }
            else
            {
                using(var dialog=new OpenFileDialog{Title="导入爱与和平名单",Filter=filter,RestoreDirectory=true})
                {
                    if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                    var added=ListArchive.ReadForAppend(dialog.FileName,rooms);
                    int first=rooms.Count;
                    foreach(var r in added){r.Number=serial();rooms.Add(r);}
                    Reload(first);Commit();hint.Text="已追加 "+added.Count+" 份独立名单。请逐一选中后点「绑定群聊」，原有名单不变。";
                }
            }
        }
        catch(Exception ex){MessageBox.Show(this,ex.Message,export?"导出失败":"导入失败",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
    private void Pictures(Bitmap image,bool clipboard)
    {
        Room selected=SelectedRoom;
        int count=selected==null?0:selected.Members.Count;
        using(var dialog=new PhotoPicker(delegate(Bitmap crop,string note){
            var room=selected??new Room(0,"");
            string error=AvatarLibrary.Add(room,crop,note);
            if(selected==null)
            {
                if(error!=null){room.Dispose();return error;}
                room.Number=serial();rooms.Add(room);
            }
            if(error!=null)return error;
            try{ListArchive.Validate(rooms);}
            catch(Exception ex)
            {
                if(selected==null){rooms.Remove(room);room.Dispose();}
                else remove(room,room.Members[room.Members.Count-1]);
                return ex.Message;
            }
            selected=room;Commit();return null;
        }))
        {
            dialog.Text="添加头像  ·  "+(selected==null?"新名单":selected.Caption);
            if(image!=null)dialog.SetInitialPhoto(image);
            else if(clipboard)dialog.LoadClipboardPhoto();
            else dialog.Shown+=delegate{dialog.Choose();};
            dialog.ShowDialog(this);
        }
        if(selected!=null && selected.Members.Count!=count)
        {
            Reload(rooms.IndexOf(selected));right.SelectedIndex=right.Items.Count-1;
            hint.Text="已添加 "+(selected.Members.Count-count)+" 个头像。"+
                (selected.Owner==IntPtr.Zero?"点「绑定群聊」校准后生效。":"已更新此群的过滤规则。");
        }
    }
    private async void CapturePhoto()
    {
        if(taking)return;
        taking=true;Bitmap shot=null;
        var parent=Owner;
        string failure=null;
        try
        {
            Opacity=0;if(parent!=null)parent.Opacity=0;
            await Task.Delay(160);
            if(IsDisposed || !Visible)return;
            using(var region=new RegionGrab())
            {
                if(region.ShowDialog(this)==DialogResult.OK)shot=region.Take();
                failure=region.Failure;
            }
        }
        catch(Exception ex){failure=ex.Message;}
        finally
        {
            if(parent!=null && !parent.IsDisposed)parent.Opacity=1;
            if(!IsDisposed){Opacity=1;Activate();}
            taking=false;
        }
        if(shot!=null)Pictures(shot,false);
        else if(failure!=null)hint.Text=failure;
        else hint.Text="已取消截图，名单保持不变。";
    }
    // 绘制期间才临时复制数据并补足不透明度，不改动原名单。
    private static void Picture(Graphics g,Rectangle slot,byte[] data,int w,int h)
    {
        if (w<1 || h<1 || slot.Width<1 || slot.Height<1 || data==null || (long)w*h*4!=data.Length) return;
        double scale=Math.Min((double)slot.Width/w,(double)slot.Height/h);
        int dw=Math.Max(1,(int)Math.Round(w*scale)), dh=Math.Max(1,(int)Math.Round(h*scale));
        var dst=new Rectangle(slot.Left,slot.Top+(slot.Height-dh)/2,dw,dh);
        byte[] copy=(byte[])data.Clone();
        for (int i=3; i<copy.Length; i+=4) copy[i]=255;
        GCHandle pin=GCHandle.Alloc(copy,GCHandleType.Pinned);
        try
        {
            using (var image=new Bitmap(w,h,4*w,PixelFormat.Format32bppArgb,pin.AddrOfPinnedObject()))
            {
                var previous=g.InterpolationMode;
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.DrawImage(image,dst,0,0,w,h,GraphicsUnit.Pixel);
                g.InterpolationMode=previous;
            }
        }
        finally { pin.Free(); Array.Clear(copy,0,copy.Length); }
    }
    private void DrawRow(object sender,DrawItemEventArgs e)
    {
        var box=(ListBox)sender;
        if (e.Index<0 || e.Index>=box.Items.Count) return;
        bool selected=(e.State & DrawItemState.Selected)!=0;
        Rectangle b=e.Bounds;
        var g=e.Graphics;
        using (var bg=new SolidBrush(selected?tint:Color.White)) g.FillRectangle(bg,b);
        if (selected) using (var bar=new SolidBrush(accent)) g.FillRectangle(bar,b.X,b.Y,U(4),b.Height);
        int x=b.X+U(13), y=b.Y;
        const TextFormatFlags flags=TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        if (box==left)
        {
            Room r=(Room)box.Items[e.Index];
            long now=Pass85.Now;
            int people=CountPasses(r,now);
            string status=r.PassUntil>now?Pass85.Text(r.PassUntil):people==0?"":people+" 人放行";
            int reserve=0;
            if(status.Length>0)
            {
                int width=Math.Max(U(72),TextRenderer.MeasureText(g,status,box.Font,
                    new Size(U(148),U(22)),flags).Width+U(14));
                var tag=new Rectangle(b.Right-U(10)-width,y+U(5),width,U(22));
                Theme.Box(g,tag,U(6),Color.FromArgb(255,235,169),Color.Transparent);
                TextRenderer.DrawText(g,status,box.Font,tag,ink,flags|TextFormatFlags.HorizontalCenter);
                reserve=width+U(5);
            }
            TextRenderer.DrawText(g,r.Caption+"   ·   "+r.Members.Count+" 个头像",box.Font,
                new Rectangle(x,y+U(4),Math.Max(1,b.Width-U(25)-reserve),U(22)),selected?accent:muted,flags);
            if(r.Owner==IntPtr.Zero)TextRenderer.DrawText(g,"待绑定群聊",box.Font,
                new Rectangle(x,y+U(26),b.Width-U(25),b.Height-U(32)),muted,flags);
            else
            {
                string live=CurrentStatus(r);paintedStatus[r]=live;
                int gap=live.Length==0?0:U(98);
                Picture(g,new Rectangle(x,y+U(26),b.Width-U(25)-gap,b.Height-U(32)),
                    r.TitlePixels,r.Header.Width,r.Header.Height);
                if(gap>0)TextRenderer.DrawText(g,live,box.Font,new Rectangle(b.Right-gap-U(11),y+U(26),gap,b.Height-U(32)),
                    muted,flags|TextFormatFlags.Right);
            }
        }
        else
        {
            Avatar a=(Avatar)box.Items[e.Index];
            Picture(g,new Rectangle(x,y+U(8),U(48),b.Height-U(16)),a.Pixels,a.W,a.H);
            var room=SelectedRoom;
            long now=Pass85.Now;
            bool group=room!=null && room.PassUntil>now,personal=a.PassUntil>now;
            string status=personal?("个人"+Pass85.Text(a.PassUntil)+(group?"  ·  整群也在放行":"")):
                group?"随整群"+Pass85.Text(room.PassUntil):"";
            if(status.Length>0)TextRenderer.DrawText(g,status,box.Font,
                new Rectangle(x+U(65),y+U(32),b.Width-U(92),U(24)),Color.FromArgb(131,83,3),flags);
            TextRenderer.DrawText(g,String.IsNullOrWhiteSpace(a.Note)?"头像 "+(e.Index+1):a.Note,box.Font,
                new Rectangle(x+U(65),y,b.Width-U(92),status.Length>0?U(38):b.Height),selected?accent:ink,flags);
        }
        if ((e.State & DrawItemState.Focus)!=0) e.DrawFocusRectangle();
    }
}
