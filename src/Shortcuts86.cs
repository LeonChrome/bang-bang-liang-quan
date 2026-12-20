using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed partial class Quiet
{
    private Hotkey86 addKey;
    private Button configureKey;
    private IntPtr keyWindow;
    private string AddChord {get{return Hotkey86.Format(addKey==null?Hotkey86.Default:addKey.Chord);}}
    private string FixedIssues()
    {
        string s="";
        for(int i=2;i<=(effect==Mood.Quiet?3:4);i++)if(!keys[i])s+=(s.Length==0?"":" / ")+"F"+(6+i);
        return s;
    }
    private string ShortcutReport()
    {
        if(!hotkeysStarted)return "未注册";
        string failed=FixedIssues();
        return "新增 "+(keys[1]?AddChord:"不可用，点「快捷键设置」重试")+
            (failed.Length!=0?"   ·   未注册 "+failed:"   ·   Ctrl + Alt + F8 ～ "+(effect==Mood.Quiet?"F9":"F10"));
    }
    private void ShortcutLabel()
    {
        if(configureKey==null)return;
        keys[1]=addKey!=null && addKey.Active;
        bool failed=hotkeysStarted && !keys[1];
        string fixedKeys=hotkeysStarted?FixedIssues():"";
        shortcuts.Text=failed?"新增快捷键不可用，请更换组合或重试":
            fixedKeys.Length!=0?"新增 "+AddChord+"   ·   "+fixedKeys+" 不可用":"新增拉黑   "+AddChord;
        shortcuts.ForeColor=failed || fixedKeys.Length>0?Theme.Red:Theme.Sub;
        configureKey.BackColor=failed?Theme.Gold:Color.White;
    }
    private void RegisterShortcuts(IntPtr hwnd)
    {
        if(hwnd==IntPtr.Zero || keyWindow!=IntPtr.Zero || exiting)return;
        keyWindow=hwnd;
        addKey=new Hotkey86(hwnd);addKey.Start();
        RetryFixedKeys();
    }
    private void RetryFixedKeys()
    {
        for(int i=2;i<=(effect==Mood.Quiet?3:4);i++)
            if(!keys[i])keys[i]=Native.RegisterHotKey(keyWindow,i,0x4003,(uint)((int)Keys.F6+i));
        ShortcutLabel();
    }
    private void ReleaseShortcuts()
    {
        if(addKey!=null){addKey.Dispose();addKey=null;}
        if(keyWindow!=IntPtr.Zero)for(int i=2;i<keys.Length;i++)if(keys[i])Native.UnregisterHotKey(keyWindow,i);
        Array.Clear(keys,0,keys.Length);keyWindow=IntPtr.Zero;
    }
    private void ConfigureShortcut()
    {
        if(!CommandsReady || addKey==null)return;
        inControlDialog=true;
        try
        {
            using(var dlg=new KeyDialog86(addKey.Chord,addKey.Error,FixedIssues(),delegate(Keys selected){
                if(exiting || addKey==null || RestRequired)return "系统暂停中，请稍后再试。";
                string message=addKey.TrySave(selected);
                if(message==null){RetryFixedKeys();UpdateMoodControls();}
                return message;
            },factor))
            {
                if(Visible)dlg.ShowDialog(this);
                else{dlg.StartPosition=FormStartPosition.CenterScreen;dlg.ShowDialog();}
            }
        }
        finally{inControlDialog=false;if(!exiting)ShortcutLabel();}
    }
}

// A chooser works even when Windows sends a pressed combination directly
// to another application. No low-level keyboard listener is needed.
internal sealed class KeyDialog86 : Form
{
    private readonly QButton ctrl,alt,shift,apply;
    private readonly Label preview,info;
    private readonly Func<Keys,string> save;
    private readonly System.Collections.Generic.List<Font> fonts=new System.Collections.Generic.List<Font>();
    private readonly System.Collections.Generic.Dictionary<Keys,QButton> caps=new System.Collections.Generic.Dictionary<Keys,QButton>();
    private readonly float scale;
    private Keys selected;
    private int U(int n){return (int)Math.Round(n*scale);}
    private Rectangle R(int x,int y,int w,int h){return new Rectangle(U(x),U(y),U(w),U(h));}
    private Font Face(int size,bool bold)
    {
        var f=Theme.Font(U(size),bold);fonts.Add(f);return f;
    }
    private Label Line(string text,int x,int y,int width,int height,int size,bool bold,Color ink)
    {
        var c=new Label{Text=text,UseMnemonic=false,ForeColor=ink,BackColor=Color.Transparent,
            TextAlign=ContentAlignment.MiddleLeft,Bounds=R(x,y,width,height),Font=Face(size,bold),AutoEllipsis=true};
        Controls.Add(c);return c;
    }
    private QButton ActionButton(string label,int x,int y,int w)
    {
        var b=new QButton{Text=label,Bounds=R(x,y,w,36),Font=Face(14,true),ForeColor=Theme.Ink,BackColor=Color.White};
        Controls.Add(b);return b;
    }
    private QButton Toggle(string label,int x,Keys value)
    {
        var b=ActionButton(label,x,149,152);
        b.Click+=delegate{SelectChord(selected^value);};
        return b;
    }
    private static void Mark(QButton b,bool on)
    {
        b.BackColor=on?Theme.Ink:Color.White;b.ForeColor=on?Color.White:Theme.Ink;
        b.AccessibleName=b.Text+(on?"，已选中":"，未选中");
    }
    private void Row(int y,string letters,Font face)
    {
        int count=letters==null?11:letters.Length,s=24+(474-(44*count-5))/2;
        for(int i=0;i<count;i++)
        {
            Keys key=letters==null?Keys.F1+i:(Keys)letters[i];
            var button=new QButton{Text=Hotkey86.Format(key),Bounds=R(s+44*i,y,39,32),Font=face,
                ForeColor=Theme.Ink,BackColor=Color.White,TabStop=false};
            button.Click+=delegate{SelectChord((selected&Keys.Modifiers)|key);};
            caps.Add(key,button);Controls.Add(button);
        }
    }
    internal KeyDialog86(Keys initial,string error,string fixedIssues,Func<Keys,string> commit,int dpi)
    {
        save=commit;
        var work=Screen.FromControl(this).WorkingArea;
        scale=Math.Max(.72f,Math.Min(dpi/96f,Math.Min((work.Width-28)/522f,(work.Height-76)/566f)));
        Icon=Theme.AppIcon;Text="爱与和平  ·  快捷键设置";
        AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.FixedDialog;
        ClientSize=new Size(U(522),U(566));MinimizeBox=MaximizeBox=ShowInTaskbar=false;
        StartPosition=FormStartPosition.CenterParent;DoubleBuffered=true;BackColor=Theme.Paper;
        Line("新增拉黑快捷键",75,15,360,34,21,true,Theme.Ink);
        Line("在已绑定的群聊按下快捷键，再点左侧头像即可加入名单。",24,53,474,26,13,false,Theme.Sub);
        preview=Line("",26,87,470,46,21,true,Theme.Gold);
        preview.BackColor=Theme.Ink;preview.TextAlign=ContentAlignment.MiddleCenter;
        ctrl=Toggle("Ctrl",24,Keys.Control);alt=Toggle("Alt",185,Keys.Alt);shift=Toggle("Shift",346,Keys.Shift);
        var font=Face(13,true);
        Row(198,null,font);Row(237,"1234567890",font);Row(274,"QWERTYUIOP",font);
        Row(311,"ASDFGHJKL",font);Row(348,"ZXCVBNM",font);
        info=Line("",24,385,474,45,13,false,Theme.Sub);
        Line("其他快捷键",24,442,120,26,14,true,Theme.Ink);
        Line("Ctrl + Alt    ·    F8 设置群聊     F9 暂停或恢复     F10 重播动画",24,469,474,26,13,false,Theme.Sub);
        Line(String.IsNullOrEmpty(fixedIssues)?"出击模式下可重播":"未注册 "+fixedIssues+"，保存时重试",206,442,292,26,12,false,
            String.IsNullOrEmpty(fixedIssues)?Theme.Sub:Theme.Red).TextAlign=ContentAlignment.MiddleRight;
        var reset=ActionButton("恢复默认",24,510,106);
        reset.Click+=delegate{SelectChord(Hotkey86.Default);};
        var cancel=ActionButton("取消",255,510,90);cancel.DialogResult=DialogResult.Cancel;CancelButton=cancel;
        apply=ActionButton("检测并保存",354,510,144);apply.BackColor=Theme.Red;apply.ForeColor=Color.White;
        apply.Click+=delegate{Commit();};AcceptButton=apply;
        SelectChord(initial);
        if(!String.IsNullOrEmpty(error))Feedback(error+" 可更换组合或重新保存。",true);
    }
    private void Feedback(string message,bool warn)
    {
        info.Text=message;info.ForeColor=warn?Theme.Red:Theme.Sub;
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
    {
        var k=keyData&Keys.KeyCode;
        if((keyData&Keys.Modifiers)==0 && caps.ContainsKey(k))
        {
            SelectChord((selected&Keys.Modifiers)|k);return true;
        }
        return base.ProcessCmdKey(ref msg,keyData);
    }
    internal void SelectChord(Keys chord)
    {
        QButton prior;
        if(caps.TryGetValue(selected&Keys.KeyCode,out prior)){prior.BackColor=Color.White;prior.TabStop=false;prior.AccessibleName=prior.Text;}
        selected=chord;
        Mark(ctrl,(chord&Keys.Control)!=0);Mark(alt,(chord&Keys.Alt)!=0);Mark(shift,(chord&Keys.Shift)!=0);
        QButton target;
        if(caps.TryGetValue(chord&Keys.KeyCode,out target))
        {
            target.BackColor=Theme.Gold;target.TabStop=true;target.AccessibleName=target.Text+"，已选中";
        }
        string reason=Hotkey86.Validate(chord);
        preview.Text=Hotkey86.Format(chord);
        apply.Enabled=reason==null;
        Feedback(reason??"点选组合键和主键。保存时检查 Windows 全局占用，冲突时保留原设置。",reason!=null);
    }
    internal void Commit()
    {
        if(!apply.Enabled || DialogResult==DialogResult.OK)return;
        string failure=save(selected);
        if(failure!=null){Feedback(failure+" 原设置未改动。",true);return;}
        DialogResult=DialogResult.OK;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Brand.Mark(e.Graphics,R(23,12,43,43));
        Theme.Box(e.Graphics,R(24,83,474,54),U(9),Theme.Ink,Theme.Ink);
        using(var pen=new Pen(Theme.Line))e.Graphics.DrawLine(pen,U(24),U(435),U(498),U(435));
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if(disposing){foreach(var f in fonts)f.Dispose();fonts.Clear();}
    }
}
